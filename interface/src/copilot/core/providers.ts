/** Corps des requêtes et lecture du flux, par famille de moteur. Pur : aucun réseau ici. */
export type Famille = "anthropic" | "openai";
export type IdMoteur = "ollama" | "lmstudio" | "anthropic" | "openai" | "perso";

export interface OutilIA {
  nom: string;
  description: string;
  schema: Record<string, unknown>;
  /** Faux : schéma écrit ailleurs (serveur MCP), que le mode strict pourrait refuser. */
  strict: boolean;
}

export interface Appel {
  id: string;
  nom: string;
  /** undefined : paramètres illisibles, l'outil ne doit pas partir. */
  entree: unknown;
}

/** Historique en ajout seulement : réécrire un tour invaliderait les blocs de réflexion et le cache. */
export type Tour =
  | { qui: "joueur"; texte: string; image?: { type: string; donnees: string } }
  | { qui: "ia"; texte: string; appels: Appel[]; /** Message d'origine, rendu tel quel au même moteur. */ brut: unknown }
  | { qui: "outils"; resultats: { id: string; texte: string; erreur: boolean }[] };

export interface Consigne {
  systeme: string;
  tours: readonly Tour[];
  outils: readonly OutilIA[];
  modele: string;
  effort: "low" | "medium" | "high";
  /** En partie : réponse courte. */
  court: boolean;
  /** LM Studio : secondes avant que le modèle quitte la mémoire. */
  ttl?: number;
}

export type Fin = "fini" | "outils" | "coupe" | "refus" | "abime" | "erreur";

export interface Reponse {
  texte: string;
  appels: Appel[];
  fin: Fin;
  /** Erreur écrite par le fournisseur au milieu du flux. */
  erreur: string | null;
  jetons: { entree: number; sortie: number } | null;
  brut: unknown;
}

export interface Lecteur {
  /** Une ligne « data: » ; rend le texte nouveau à afficher. */
  lit: (ligne: string) => string;
  fini: () => Reponse;
}

const objet = (v: unknown): Record<string, unknown> => (typeof v === "object" && v !== null && !Array.isArray(v) ? (v as Record<string, unknown>) : {});
const chaine = (v: unknown): string => (typeof v === "string" ? v : "");
const entier = (v: unknown): number => (typeof v === "number" && Number.isFinite(v) ? v : 0);

function parametres(json: string): unknown {
  if (json.trim() === "") return {};
  try {
    return JSON.parse(json) as unknown;
  } catch {
    return undefined;
  }
}

/** Mots-clés que les schémas stricts refusent : retirés de l'envoi, vérifiés par zod au retour. */
const HORS_SCHEMA = new Set(["$schema", "minimum", "maximum", "exclusiveMinimum", "exclusiveMaximum", "multipleOf", "minLength", "maxLength", "minItems", "maxItems", "pattern", "default", "format"]);
export function schemaSimple(s: unknown): unknown {
  if (Array.isArray(s)) return s.map(schemaSimple);
  if (typeof s !== "object" || s === null) return s;
  const o = s as Record<string, unknown>;
  const net: Record<string, unknown> = {};
  for (const [cle, v] of Object.entries(o)) {
    if (cle === "properties") net[cle] = Object.fromEntries(Object.entries(objet(v)).map(([nom, x]) => [nom, schemaSimple(x)]));
    else if (!HORS_SCHEMA.has(cle)) net[cle] = schemaSimple(v);
  }
  if (net.type === "object") net.additionalProperties = false;
  return net;
}

const JETONS = 8000;
const JETONS_COURT = 2000;

function corpsAnthropic(c: Consigne): Record<string, unknown> {
  const messages = c.tours.flatMap((x): unknown[] => {
    if (x.qui === "joueur") {
      const image = x.image && { type: "image", source: { type: "base64", media_type: x.image.type, data: x.image.donnees } };
      return [{ role: "user", content: [...(image ? [image] : []), { type: "text", text: x.texte }] }];
    }
    if (x.qui === "ia") return Array.isArray(x.brut) && x.brut.length > 0 ? [{ role: "assistant", content: x.brut }] : x.texte ? [{ role: "assistant", content: [{ type: "text", text: x.texte }] }] : [];
    return [{ role: "user", content: x.resultats.map((r) => ({ type: "tool_result", tool_use_id: r.id, content: r.texte, ...(r.erreur ? { is_error: true } : {}) })) }];
  });
  return {
    model: c.modele,
    max_tokens: c.court ? JETONS_COURT : JETONS,
    stream: true,
    system: [{ type: "text", text: c.systeme }],
    messages,
    ...(c.outils.length > 0 ? { tools: c.outils.map((o) => ({ name: o.nom, description: o.description, input_schema: o.schema, ...(o.strict ? { strict: true } : {}), eager_input_streaming: true })) } : {}),
    output_config: { effort: c.court ? "low" : c.effort },
    cache_control: { type: "ephemeral" },
    // Un refus à tort repart sur un autre modèle côté serveur. Haiku ne connaît pas ce champ.
    ...(c.modele.includes("haiku") ? {} : { fallbacks: "default" }),
  };
}

function lecteurAnthropic(): Lecteur {
  interface Bloc { brut: Record<string, unknown>; json: string }
  const blocs: Bloc[] = [];
  let arret = "";
  let erreur: string | null = null;
  let complet = false;
  const jetons = { entree: 0, sortie: 0 };
  let compte = false;
  const mesure = (u: unknown) => {
    const x = objet(u);
    if (Object.keys(x).length === 0) return;
    compte = true;
    const entree = entier(x.input_tokens) + entier(x.cache_creation_input_tokens) + entier(x.cache_read_input_tokens);
    if (entree > 0) jetons.entree = entree;
    if (entier(x.output_tokens) > 0) jetons.sortie = entier(x.output_tokens);
  };
  return {
    lit(ligne) {
      const e = objet(parametres(ligne));
      switch (e.type) {
        case "message_start":
          mesure(objet(e.message).usage);
          return "";
        case "content_block_start":
          blocs[entier(e.index)] = { brut: { ...objet(e.content_block) }, json: "" };
          return "";
        case "content_block_delta": {
          const b = blocs[entier(e.index)];
          const d = objet(e.delta);
          if (!b) return "";
          if (d.type === "text_delta") {
            b.brut.text = chaine(b.brut.text) + chaine(d.text);
            return chaine(d.text);
          }
          if (d.type === "input_json_delta") b.json += chaine(d.partial_json);
          if (d.type === "thinking_delta") b.brut.thinking = chaine(b.brut.thinking) + chaine(d.thinking);
          if (d.type === "signature_delta") b.brut.signature = chaine(b.brut.signature) + chaine(d.signature);
          return "";
        }
        case "message_delta":
          arret = chaine(objet(e.delta).stop_reason) || arret;
          mesure(e.usage);
          return "";
        case "message_stop":
          complet = true;
          return "";
        case "error":
          erreur = chaine(objet(e.error).message) || "erreur";
          return "";
        default:
          return "";
      }
    },
    fini() {
      const presents = blocs.filter(Boolean);
      for (const b of presents) if (b.brut.type === "tool_use") b.brut.input = b.json ? parametres(b.json) : (b.brut.input ?? {});
      const texte = presents.map((b) => (b.brut.type === "text" ? chaine(b.brut.text) : "")).join("");
      const fin: Fin = erreur ? "erreur" : !complet ? "coupe" : arret === "tool_use" ? "outils" : arret === "refusal" ? "refus" : arret === "schema_enforcement_failed" ? "abime" : arret === "max_tokens" || arret === "model_context_window_exceeded" ? "coupe" : "fini";
      const appels = fin === "outils" ? presents.filter((b) => b.brut.type === "tool_use").map((b) => ({ id: chaine(b.brut.id), nom: chaine(b.brut.name), entree: b.brut.input })) : [];
      // Un bloc vide, ou un appel d'outil jamais exécuté, ferait refuser la demande suivante.
      const brut = presents.map((b) => (b.brut.type === "tool_use" && b.brut.input === undefined ? { ...b.brut, input: {} } : b.brut)).filter((b) => !(b.type === "text" && chaine(b.text) === "") && (fin === "outils" || b.type !== "tool_use"));
      return { texte, appels, fin, erreur, jetons: compte ? jetons : null, brut };
    },
  };
}

function corpsOpenAI(c: Consigne, moteur: IdMoteur): Record<string, unknown> {
  const messages = c.tours.flatMap((x): unknown[] => {
    if (x.qui === "joueur")
      return [{ role: "user", content: x.image ? [{ type: "text", text: x.texte }, { type: "image_url", image_url: { url: `data:${x.image.type};base64,${x.image.donnees}` } }] : x.texte }];
    if (x.qui === "ia")
      return x.appels.length === 0 && !x.texte
        ? []
        : [{ role: "assistant", content: x.texte || null, ...(x.appels.length > 0 ? { tool_calls: x.appels.map((a) => ({ id: a.id, type: "function", function: { name: a.nom, arguments: JSON.stringify(a.entree ?? {}) } })) } : {}) }];
    return x.resultats.map((r) => ({ role: "tool", tool_call_id: r.id, content: r.erreur ? `Erreur : ${r.texte}` : r.texte }));
  });
  const local = moteur === "ollama" || moteur === "lmstudio";
  return {
    model: c.modele,
    stream: true,
    messages: [{ role: "system", content: c.systeme }, ...messages],
    // Les modèles récents d'OpenAI refusent « max_tokens », les serveurs locaux ignorent souvent l'autre nom.
    [moteur === "openai" ? "max_completion_tokens" : "max_tokens"]: c.court ? JETONS_COURT : JETONS,
    ...(c.outils.length > 0 ? { tools: c.outils.map((o) => ({ type: "function", function: { name: o.nom, description: o.description, parameters: o.schema } })) } : {}),
    ...(local ? {} : { stream_options: { include_usage: true } }),
    ...(moteur === "lmstudio" && c.ttl ? { ttl: c.ttl } : {}),
  };
}

function lecteurOpenAI(): Lecteur {
  const appels: { id: string; nom: string; json: string }[] = [];
  let texte = "";
  let arret = "";
  let erreur: string | null = null;
  let jetons: Reponse["jetons"] = null;
  return {
    lit(ligne) {
      if (ligne.trim() === "[DONE]") return "";
      const e = objet(parametres(ligne));
      if (e.error) {
        erreur = chaine(objet(e.error).message) || chaine(e.error) || "erreur";
        return "";
      }
      const u = objet(e.usage);
      if (entier(u.prompt_tokens) + entier(u.completion_tokens) > 0) jetons = { entree: entier(u.prompt_tokens), sortie: entier(u.completion_tokens) };
      const choix = objet(Array.isArray(e.choices) ? e.choices[0] : null);
      arret = chaine(choix.finish_reason) || arret;
      const d = objet(choix.delta);
      for (const brut of Array.isArray(d.tool_calls) ? d.tool_calls : []) {
        const x = objet(brut);
        const f = objet(x.function);
        // Ollama envoie chaque appel entier, parfois sans numéro de rang.
        const rang = typeof x.index === "number" ? x.index : appels.length;
        const a = (appels[rang] ??= { id: "", nom: "", json: "" });
        a.id ||= chaine(x.id);
        a.nom ||= chaine(f.name);
        a.json += typeof f.arguments === "object" && f.arguments ? JSON.stringify(f.arguments) : chaine(f.arguments);
      }
      const neuf = chaine(d.content);
      texte += neuf;
      return neuf;
    },
    fini() {
      const presents = appels.filter(Boolean);
      const fin: Fin = erreur ? "erreur" : arret === "length" ? "coupe" : arret === "content_filter" ? "refus" : arret === "" ? "coupe" : presents.length > 0 ? "outils" : "fini";
      return { texte, appels: fin === "outils" ? presents.map((a, i) => ({ id: a.id || `appel_${i}`, nom: a.nom, entree: parametres(a.json) })) : [], fin, erreur, jetons, brut: null };
    },
  };
}

export const familleDe = (moteur: IdMoteur): Famille => (moteur === "anthropic" ? "anthropic" : "openai");
export const corps = (moteur: IdMoteur, c: Consigne): string => JSON.stringify(familleDe(moteur) === "anthropic" ? corpsAnthropic(c) : corpsOpenAI(c, moteur));
export const lecteur = (moteur: IdMoteur): Lecteur => (familleDe(moteur) === "anthropic" ? lecteurAnthropic() : lecteurOpenAI());

/** Passer à un autre moteur, ou dépasser la taille : on repart du texte seul, sans appels d'outils ni réflexion. */
export const texteSeul = (tours: readonly Tour[], garde: number): Tour[] => {
  const nets = tours.flatMap((x): Tour[] => (x.qui === "joueur" ? [{ qui: "joueur", texte: x.texte }] : x.qui === "ia" && x.texte ? [{ qui: "ia", texte: x.texte, appels: [], brut: null }] : []));
  const fin = nets.slice(-garde);
  while (fin[0]?.qui === "ia") fin.shift();
  return fin;
};
