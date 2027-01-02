import { z } from "zod";
import type { PageActus, PageEnJeu, PageOffres } from "@/data/pages";
import { ask, type HostCommand, inOnyx, onHost } from "@/lib/host";

/** Contrat avec ONYX (src/InterfaceWebCopiloteMachine.cs). Tout ce qui entre dans la page passe par un schéma. */
const risque = z.enum(["read", "reversible-write", "privileged-write", "blocked"]);

export const etatSchema = z.object({
  mode: z.enum(["direct", "auto", "local", "cloud"]),
  moteurLocal: z.string(),
  moteurCloud: z.string(),
  modeleLocal: z.string().nullable(),
  modeleCloud: z.string().nullable(),
  effort: z.enum(["low", "medium", "high"]),
  decharge: z.boolean(),
  cachesDirects: z.boolean(),
  micro: z.boolean(),
  lecture: z.boolean(),
  serveurMcp: z.boolean(),
  portMcp: z.number(),
  partie: z.boolean(),
  /** « cle » : ce moteur demande une clé. « pret » : il en a une, ou s'en passe. */
  moteurs: z.array(z.object({ id: z.string(), nom: z.string(), local: z.boolean(), cle: z.boolean(), pret: z.boolean(), hote: z.string().nullable() })),
  serveurs: z.array(z.object({ id: z.string(), nom: z.string(), adresse: z.string(), actif: z.boolean(), lecture: z.array(z.string()) })),
});
export type EtatCopilote = z.infer<typeof etatSchema>;

/** Seul ce qui tourne sur ce PC se range sous « rien ne part sur Internet ». */
export const rangeMoteurs = (moteurs: EtatCopilote["moteurs"]) => ({ locaux: moteurs.filter((m) => m.local), enLigne: moteurs.filter((m) => !m.local) });

export const essaiSchema = z.object({
  ok: z.boolean(),
  ms: z.number().nullish(),
  modeles: z.array(z.string()).nullish(),
  erreur: z.string().nullish(),
  statut: z.number().nullish(),
  detail: z.string().nullish(),
});
export type Essai = z.infer<typeof essaiSchema>;

export const fluxSchema = z.object({
  id: z.string(),
  lignes: z.array(z.string()).nullish(),
  fin: z.boolean().nullish(),
  erreur: z.string().nullish(),
  statut: z.number().nullish(),
  detail: z.string().nullish(),
  attente: z.number().nullish(),
});
export type Flux = z.infer<typeof fluxSchema>;

export const systemeSchema = z.object({
  processeur: z.string().nullable(),
  carteGraphique: z.string().nullable(),
  memoireGo: z.number().nullable(),
  portable: z.boolean(),
  hertzMax: z.number().nullable(),
  windows: z.number(),
  chargeProcesseur: z.number().nullable(),
  chargeMemoire: z.number().nullable(),
  temperatureProcesseur: z.number().nullable(),
  temperatureCarte: z.number().nullable(),
  modeJeu: z.boolean(),
  lu: z.string(),
});
export type Systeme = z.infer<typeof systemeSchema>;

const disquesSchema = z.array(z.object({ nom: z.string(), libreGo: z.number(), totalGo: z.number(), pris: z.number(), type: z.string().nullable(), systeme: z.boolean() }));
const nettoyageSchema = z.array(z.object({ id: z.string(), nom: z.string(), mo: z.number(), nettoyable: z.boolean() }));
const demarrageSchema = z.array(z.object({ id: z.string(), nom: z.string(), actif: z.boolean() }));
const dnsSchema = z.object({ actuel: z.string().nullable(), choix: z.array(z.object({ id: z.string(), nom: z.string(), serveurs: z.array(z.string()) })) });
const savoirSchema = z.object({ texte: z.string().nullable() }).nullable();

export const billetSchema = z.object({
  ticket: z.string().min(1),
  outil: z.string(),
  titre: z.string(),
  avant: z.string().nullish().transform((s) => s ?? ""),
  apres: z.string().nullish().transform((s) => s ?? ""),
  detail: z.string().nullish().transform((s) => s ?? null),
  risque,
  retour: z.boolean(),
  expire: z.number(),
});
export type Billet = z.infer<typeof billetSchema>;

const propositionSchema = z.union([billetSchema, z.object({ resultat: z.string() })]);
const executionSchema = z.object({
  statut: z.enum(["fait", "partiel", "echec", "refuse"]),
  detail: z.string().nullish().transform((s) => s ?? null),
  ligne: z.string().nullish().transform((s) => s ?? null),
  reponse: z.string().nullish().transform((s) => s ?? null),
});
export type Execution = z.infer<typeof executionSchema>;

const reglesSchema = z.object({
  texte: z.string(),
  suite: z.string().nullish().transform((s) => s ?? null),
  outil: z.string().nullish().transform((s) => s ?? null),
  actions: z.array(billetSchema).nullish().transform((a) => a ?? []),
});
export type Regles = z.infer<typeof reglesSchema>;
export const suiteSchema = z.object({ id: z.string(), etape: z.string().nullish(), fin: z.boolean().nullish(), reponse: reglesSchema.nullish() });

export const ligneSchema = z.object({
  id: z.string(),
  outil: z.string(),
  titre: z.string(),
  avant: z.string().nullable(),
  apres: z.string().nullable(),
  detail: z.string().nullable(),
  statut: z.enum(["fait", "partiel", "echec", "refuse", "bloque", "annule"]),
  risque,
  quand: z.string(),
  annulable: z.boolean(),
});
export type Ligne = z.infer<typeof ligneSchema>;
const journalSchema = z.array(ligneSchema);

const outilsMcpSchema = z.array(z.object({ nom: z.string(), description: z.string().nullable(), schema: z.unknown(), ditLecture: z.boolean(), lecture: z.boolean() }));
export type OutilMcp = z.infer<typeof outilsMcpSchema>[number];
const nouvellesSchema = z.object({ partie: z.boolean(), alertes: z.number(), gratuits: z.array(z.object({ id: z.string(), nom: z.string() })) });
export const dicteeSchema = z.object({ texte: z.string().nullish(), fin: z.boolean().nullish(), erreur: z.enum(["accord", "micro", "langue", "silence", "panne"]).nullish() });

/** La seule porte de sortie : une commande connue d'ONYX, ou son double simulé (navigateur, tests). */
export interface Porte {
  simulee: boolean;
  demande: (cmd: HostCommand, args?: { nom?: string; texte?: string; on?: boolean }) => Promise<unknown>;
  ecoute: (suit: (evt: string, data: unknown) => void) => () => void;
}

let porte: Promise<Porte> | null = null;
export const ouvrePorte = (): Promise<Porte> =>
  (porte ??= inOnyx
    ? Promise.resolve({ simulee: false, demande: (cmd, args) => ask(cmd, args), ecoute: onHost })
    : import("./hoteSimule").then((m) => m.creeHoteSimule()));
/** Tests. */
export const posePorte = (p: Porte): void => {
  porte = Promise.resolve(p);
};

async function lit<S extends z.ZodType>(schema: S, cmd: HostCommand, args?: { nom?: string; texte?: string; on?: boolean }): Promise<z.infer<S>> {
  return schema.parse(await (await ouvrePorte()).demande(cmd, args));
}

/** ONYX répond par une erreur, jamais par du vide : l'appelant décide quoi dire. */
export const hote = {
  etat: () => lit(etatSchema, "copilote-etat"),
  regle: (nom: string, valeur: string) => lit(etatSchema, "copilote-regle", { nom, texte: valeur }),
  /** Ouvre la fenêtre de saisie de Windows : la clé ne passe jamais par la page. */
  cle: (moteur: string) => lit(etatSchema, "copilote-cle", { nom: moteur }),
  oublieCle: (moteur: string) => lit(etatSchema, "copilote-sans-cle", { nom: moteur }),
  essaie: (moteur: string) => lit(essaiSchema, "copilote-test", { nom: moteur }),
  envoie: async (moteur: string, corps: string) => (await lit(z.object({ id: z.string() }), "copilote-ia", { nom: moteur, texte: corps })).id,
  arrete: (id: string) => lit(z.unknown(), "copilote-stop", { nom: id }),
  systeme: () => lit(systemeSchema, "copilote-lit", { nom: "systeme" }),
  disques: () => lit(disquesSchema, "copilote-lit", { nom: "disques" }),
  nettoyage: () => lit(nettoyageSchema, "copilote-lit", { nom: "nettoyage" }),
  demarrage: () => lit(demarrageSchema, "copilote-lit", { nom: "demarrage" }),
  dns: () => lit(dnsSchema, "copilote-lit", { nom: "dns" }),
  savoir: (texte: string) => lit(savoirSchema, "copilote-lit", { nom: "savoir", texte }),
  demande: (texte: string) => lit(reglesSchema, "copilote-demande", { texte }),
  propose: (outil: string, parametres: Record<string, unknown>) => lit(propositionSchema, "copilote-propose", { nom: outil, texte: JSON.stringify(parametres) }),
  execute: (ticket: string) => lit(executionSchema, "copilote-execute", { nom: ticket }),
  refuse: (ticket: string) => lit(z.unknown(), "copilote-refuse", { nom: ticket }),
  annule: (ligne: string) => lit(journalSchema, "copilote-annule", { nom: ligne }),
  journal: () => lit(journalSchema, "copilote-journal"),
  noteBlocage: (quoi: string) => lit(z.unknown(), "copilote-journal", { nom: "bloque", texte: quoi }),
  videJournal: () => lit(journalSchema, "copilote-journal-vide"),
  mcp: (geste: string, ...valeurs: string[]) => lit(etatSchema, "copilote-mcp", { nom: geste, texte: valeurs.join("|") }),
  outilsMcp: (serveur: string) => lit(outilsMcpSchema, "copilote-mcp-outils", { nom: serveur }),
  dicte: (on: boolean) => lit(z.unknown(), "copilote-dictee", { on }),
  lien: (adresse: string) => lit(z.unknown(), "copilote-lien", { texte: adresse }),
  visee: (texte: string) => lit(z.unknown(), "copilote-visee", { texte }),
  exporte: (texte: string) => lit(z.unknown(), "copilote-exporte", { texte }),
  nouvelles: () => lit(nouvellesSchema, "nouvelles"),
  offres: async () => (await (await ouvrePorte()).demande("bons-plans")) as PageOffres,
  actus: async () => (await (await ouvrePorte()).demande("actus")) as PageActus,
  enJeu: async () => (await (await ouvrePorte()).demande("en-jeu")) as PageEnJeu,
};
