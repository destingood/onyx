import { Copy, Download, KeyRound, LoaderCircle, Pencil, Plug, Trash2, Undo2 } from "lucide-react";
import { type ReactNode, useEffect, useState } from "react";
import { Ligne } from "@/components/mascot/PreferencesNix";
import { Badge } from "@/components/ui/Badge";
import { BentoCard } from "@/components/ui/BentoCard";
import { Choice } from "@/components/ui/Choice";
import { PillButton } from "@/components/ui/PillButton";
import { Switch } from "@/components/ui/Switch";
import { type Essai, type EtatCopilote, hote, type Ligne as LigneJournal, rangeMoteurs } from "@/copilot/core/host";
import { NOMS_INTERDITS } from "@/copilot/core/safety";
import { adresse, MANIFESTE } from "@/copilot/mcp/onyxMcpManifest";
import { corrige, exporteMemoire, oublie, oublieTout, PLAFONDS, useMemoire } from "@/copilot/memory/memoryStore";
import { langue, t } from "@/lib/langue";
import { useCopilotePrefs } from "@/store/copilotPrefs";
import { useCopilote } from "@/store/copilotStore";
import { Croix } from "./ActionCards";

const dit = (e: unknown) => (e instanceof Error && e.message ? e.message : t("ONYX n'a pas répondu."));
const date = (d: number | string) => new Date(d).toLocaleString(langue, { day: "2-digit", month: "2-digit", hour: "2-digit", minute: "2-digit" });
const MODELES_CLAUDE = ["claude-opus-5-6", "claude-sonnet-5-6", "claude-haiku-5-5"];
const champ = "h-8 min-w-0 rounded-lg border border-texte/10 bg-tuile px-2.5 text-xs outline-none focus:border-accent/45";

/** Un geste à la fois, et ce qu'ONYX répond quand il refuse. */
function useGeste() {
  const [souci, setSouci] = useState<string | null>(null);
  const [encours, setEncours] = useState(false);
  const fais = async (geste: () => Promise<unknown>) => {
    setSouci(null);
    setEncours(true);
    try {
      const r = await geste();
      if (typeof r === "string") setSouci(r);
    } catch (e) {
      setSouci(dit(e));
    } finally {
      setEncours(false);
    }
  };
  return { souci: souci && <p role="alert" className="pt-2 text-xs text-erreur">{souci}</p>, encours, fais };
}

function Carte({ titre, aside, children }: { titre: string; aside?: ReactNode; children: ReactNode }) {
  return (
    <BentoCard title={titre} aside={aside}>
      <div className="divide-y divide-texte/[0.06]">{children}</div>
    </BentoCard>
  );
}

const PANNES_ESSAI: Record<string, string> = {
  reseau: t("Injoignable"),
  delai: t("Trop lent à répondre"),
  cle: t("Aucune clé enregistrée"),
  adresse: t("Adresse non permise"),
};
function Resultat({ essai }: { essai: Essai | "encours" | undefined }) {
  if (essai === undefined) return <Badge>{t("Non testé")}</Badge>;
  if (essai === "encours")
    return (
      <Badge>
        <LoaderCircle className="size-3.5 animate-spin" aria-hidden="true" />
        {t("Essai…")}
      </Badge>
    );
  if (essai.ok) return <Badge tone="ok">{t("Répond en {0} ms", essai.ms ?? 0)}</Badge>;
  const quoi = essai.statut === 401 || essai.statut === 403 ? t("Clé refusée") : essai.statut ? t("Refus (code {0})", essai.statut) : (PANNES_ESSAI[essai.erreur ?? ""] ?? t("Échec"));
  return <Badge tone="alerte" title={essai.detail ?? undefined}>{quoi}</Badge>;
}

function Modele({ nom, valeur, choix }: { nom: "modeleLocal" | "modeleCloud"; valeur: string | null; choix: string[] }) {
  const { regle } = useCopilote.getState();
  const { souci, fais } = useGeste();
  const liste = [...new Set([...(valeur ? [valeur] : []), ...choix])];
  return (
    <div className="py-2.5">
      <label className="flex items-center justify-between gap-4 text-sm font-medium">
        {t("Modèle")}
        {liste.length > 0 ? (
          <select value={valeur ?? ""} onChange={(e) => void fais(() => regle(nom, e.target.value))} className={`${champ} max-w-60`}>
            {!valeur && <option value="">{t("À choisir")}</option>}
            {liste.map((m) => (
              <option key={m}>{m}</option>
            ))}
          </select>
        ) : (
          <span className="text-xs font-normal text-doux">{t("Teste la connexion pour voir la liste")}</span>
        )}
      </label>
      {souci}
    </div>
  );
}

function Moteurs({ etat }: { etat: EtatCopilote }) {
  const { essais, essaie, pose, regle } = useCopilote();
  const { telemetrie, change } = useCopilotePrefs();
  const { souci, encours, fais } = useGeste();
  const oui = (nom: string) => (v: boolean) => void fais(() => regle(nom, v ? "oui" : "non"));
  const modeles = (id: string) => {
    const e = essais[id];
    return e && e !== "encours" ? (e.modeles ?? []) : [];
  };
  const { locaux, enLigne } = rangeMoteurs(etat.moteurs);
  const rangee = (m: EtatCopilote["moteurs"][number], nom: "moteurLocal" | "moteurCloud") => (
    <div key={m.id} className="flex flex-wrap items-center gap-x-3 gap-y-2 py-2.5">
      <label className="flex min-w-36 flex-1 items-center gap-2.5 text-sm font-medium">
        <input type="radio" name={nom} checked={etat[nom] === m.id} onChange={() => void fais(() => regle(nom, m.id))} className="size-4 accent-accent" />
        <span>
          {m.nom}
          {m.hote && <span className="block font-mono text-[0.6875rem] font-normal text-discret">{m.hote}</span>}
        </span>
      </label>
      <Resultat essai={essais[m.id]} />
      {(m.cle || m.id === "perso") && (
        <PillButton disabled={encours} onClick={() => void fais(async () => pose(await hote.cle(m.id)))}>
          <KeyRound className="size-3.5" aria-hidden="true" />
          {m.id === "perso" ? t("Adresse et clé") : m.pret ? t("Changer la clé") : t("Enregistrer une clé")}
        </PillButton>
      )}
      {m.pret && (m.cle || m.id === "perso") && (
        <PillButton disabled={encours} onClick={() => void fais(async () => pose(await hote.oublieCle(m.id)))}>
          {t("Oublier")}
        </PillButton>
      )}
      <PillButton aria-label={t("Tester la connexion")} title={t("Tester la connexion")} disabled={!m.pret || essais[m.id] === "encours"} onClick={() => void essaie(m.id)}>
        {t("Tester")}
      </PillButton>
    </div>
  );
  return (
    <>
      <Carte titre={t("Qui répond")}>
        <div className="space-y-2 pb-3">
          <Choice
            label={t("Qui répond")}
            value={etat.mode}
            onChange={(v) => void fais(() => regle("mode", v))}
            options={[
              { id: "direct", label: t("ONYX seul, sans IA") },
              { id: "auto", label: t("Automatique") },
              { id: "local", label: t("IA locale") },
              { id: "cloud", label: t("IA en ligne") },
            ]}
          />
          <p className="text-xs leading-relaxed text-doux">
            {t("Les commandes simples passent toujours par ONYX, sans IA. Automatique essaie l'IA locale, puis l'IA en ligne, puis revient à ONYX si rien ne répond. Sans IA, une question générale peut chercher sur le web : écris « coupe internet » pour l'empêcher.")}
          </p>
        </div>
        <div className="space-y-2 py-3">
          <p className="text-sm font-medium">{t("Réflexion de l'IA")}</p>
          <Choice
            label={t("Réflexion de l'IA")}
            value={etat.effort}
            onChange={(v) => void fais(() => regle("effort", v))}
            options={[
              { id: "low", label: t("Rapide") },
              { id: "medium", label: t("Équilibrée") },
              { id: "high", label: t("Poussée") },
            ]}
          />
        </div>
        <Ligne label={t("Détail sous chaque réponse")} detail={t("Qui a répondu, en combien de temps, et les jetons comptés par le fournisseur")}>
          <Switch label={t("Détail sous chaque réponse")} checked={telemetrie} onChange={(v) => change({ telemetrie: v })} />
        </Ligne>
        {souci}
      </Carte>

      <Carte titre={t("IA locale")}>
        <p className="pb-3 text-xs leading-relaxed text-doux">{t("Elle tourne sur ce PC : rien ne part sur Internet. Ollama ou LM Studio doit être installé et ouvert. Elle s'arrête dès qu'une partie commence.")}</p>
        {locaux.map((m) => rangee(m, "moteurLocal"))}
        <Modele nom="modeleLocal" valeur={etat.modeleLocal} choix={modeles(etat.moteurLocal)} />
        <Ligne label={t("Rendre la mémoire après chaque réponse")} detail={t("Le modèle quitte la carte graphique ; la réponse suivante met plus longtemps à démarrer")}>
          <Switch label={t("Rendre la mémoire après chaque réponse")} checked={etat.decharge} onChange={oui("decharge")} />
        </Ligne>
      </Carte>

      <Carte titre={t("IA en ligne")}>
        <p className="pb-3 text-xs leading-relaxed text-doux">
          {t("Avec ta propre clé, payée par toi au fournisseur. Ta question, le fil en cours, ce que les outils ont lu et un résumé de ta mémoire partent chez lui. Anthropic garde les échanges 30 jours avec Claude Opus 5.6. La clé reste dans le coffre de Windows : cette page ne la voit jamais.")}
        </p>
        {enLigne.map((m) => rangee(m, "moteurCloud"))}
        {enLigne.some((m) => m.id === "perso") && <p className="py-2.5 text-xs text-discret">{t("Une adresse personnelle qui mène à ce PC passe dans « IA locale ».")}</p>}
        <Modele nom="modeleCloud" valeur={etat.modeleCloud} choix={etat.moteurCloud === "anthropic" ? MODELES_CLAUDE : modeles(etat.moteurCloud)} />
      </Carte>

      <Carte titre={t("Voix et nettoyage")}>
        <Ligne label={t("Parler à NIX")} detail={t("Le micro ne s'ouvre que tant que tu gardes le bouton enfoncé. La dictée est celle de Windows.")}>
          <Switch label={t("Parler à NIX")} checked={etat.micro} onChange={oui("micro")} />
        </Ligne>
        <Ligne label={t("Lire les réponses à voix haute")} detail={t("Avec une voix installée sur ce PC, jamais en partie")}>
          <Switch label={t("Lire les réponses à voix haute")} checked={etat.lecture} onChange={oui("lecture")} />
        </Ligne>
        <Ligne label={t("Nettoyer sans passer par la Corbeille")} detail={t("La place est rendue tout de suite, mais le nettoyage ne s'annule plus")}>
          <Switch label={t("Nettoyer sans passer par la Corbeille")} checked={etat.cachesDirects} onChange={oui("cachesDirects")} />
        </Ligne>
      </Carte>
    </>
  );
}

function Connexions({ etat }: { etat: EtatCopilote }) {
  const { mcp, pose, regle } = useCopilote();
  const { souci, encours, fais } = useGeste();
  const [nom, setNom] = useState("");
  const [ou, setOu] = useState("");
  const [copie, setCopie] = useState(false);
  const geste = (g: string, ...v: string[]) => fais(async () => pose(await hote.mcp(g, ...v)));
  return (
    <Carte titre={t("Connexions MCP")}>
      <p className="pb-3 text-xs leading-relaxed text-doux">{t("Des logiciels de ce PC peuvent prêter leurs outils à NIX. Seulement ceux que tu ajoutes, à une adresse locale. Chaque outil demande ton accord, sauf ceux que tu classes « lecture ».")}</p>
      {etat.serveurs.map((s) => {
        const l = mcp.find((x) => x.id === s.id);
        return (
          <div key={s.id} className="py-2.5">
            <div className="flex items-center gap-3">
              <Plug className="size-4 shrink-0 text-accent" aria-hidden="true" />
              <p className="min-w-0 flex-1 truncate text-sm font-medium">
                {s.nom} <span className="font-mono text-[0.6875rem] font-normal text-discret">{s.adresse}</span>
              </p>
              <Switch label={t("Activer {0}", s.nom)} checked={s.actif} onChange={() => void geste("bascule", s.id)} />
              <Croix label={t("Retirer {0}", s.nom)} onClick={() => void geste("retire", s.id)} />
            </div>
            {s.actif && l?.erreur && <p className="mt-1.5 text-xs text-alerte">{l.erreur}</p>}
            {s.actif && l && l.outils.length > 0 && (
              <ul className="mt-2 space-y-1.5 pl-7">
                {l.outils.map((o) => (
                  <li key={o.nom} className="flex items-center gap-3 text-xs">
                    <span className="min-w-0 flex-1 truncate text-doux" title={o.description ?? undefined}>{o.nom}</span>
                    {o.bloque ? (
                      <span className="text-erreur">{t("Bloqué")}</span>
                    ) : (
                      <button type="button" aria-pressed={o.lecture} onClick={() => void geste("lecture", s.id, o.nom)} className="font-semibold text-accent underline-offset-4 hover:underline">
                        {o.lecture ? t("Lecture : sans accord") : t("Accord à chaque fois")}
                      </button>
                    )}
                  </li>
                ))}
              </ul>
            )}
          </div>
        );
      })}
      <form
        className="flex flex-wrap gap-2 py-3"
        onSubmit={(e) => {
          e.preventDefault();
          void fais(async () => {
            pose(await hote.mcp("ajoute", nom.trim(), ou.trim()));
            setNom("");
            setOu("");
          });
        }}
      >
        <input value={nom} onChange={(e) => setNom(e.target.value)} maxLength={40} aria-label={t("Nom du serveur")} placeholder={t("Nom")} className={`${champ} w-28`} />
        <input value={ou} onChange={(e) => setOu(e.target.value)} maxLength={200} aria-label={t("Adresse du serveur")} placeholder="http://127.0.0.1:3000/mcp" className={`${champ} flex-1`} />
        <PillButton type="submit" disabled={encours || !nom.trim() || !ou.trim()}>{t("Ajouter")}</PillButton>
      </form>
      <Ligne label={t("Ouvrir ONYX aux autres logiciels de ce PC")} detail={t("Lecture seule : {0}. Derrière un jeton, sur {1}", MANIFESTE.outils.map((o) => o.dit.toLowerCase()).join(", "), adresse(etat.portMcp))}>
        <Switch label={t("Ouvrir ONYX aux autres logiciels de ce PC")} checked={etat.serveurMcp} onChange={(v) => void fais(() => regle("serveurMcp", v ? "oui" : "non"))} />
      </Ligne>
      {etat.serveurMcp && (
        <div className="py-2.5">
          <PillButton onClick={() => void fais(async () => { pose(await hote.mcp("jeton")); setCopie(true); })}>
            <Copy className="size-3.5" aria-hidden="true" />
            {copie ? t("Configuration copiée") : t("Copier la configuration")}
          </PillButton>
        </div>
      )}
      {souci}
    </Carte>
  );
}

const STATUTS: Record<LigneJournal["statut"], { dit: string; ton: "ok" | "alerte" | "erreur" | "neutre" }> = {
  fait: { dit: t("Fait"), ton: "ok" },
  partiel: { dit: t("En partie"), ton: "alerte" },
  echec: { dit: t("Échec"), ton: "erreur" },
  refuse: { dit: t("Refusé"), ton: "neutre" },
  bloque: { dit: t("Bloqué"), ton: "erreur" },
  annule: { dit: t("Annulé"), ton: "neutre" },
};

function Journal() {
  const { journal, annule } = useCopilote();
  const { souci, fais } = useGeste();
  return (
    <Carte
      titre={t("Journal des actions")}
      aside={journal.length > 0 && <PillButton onClick={() => void fais(async () => useCopilote.setState({ journal: await hote.videJournal() }))}>{t("Vider")}</PillButton>}
    >
      {journal.length === 0 && <p className="text-sm text-doux">{t("NIX n'a encore rien changé sur ce PC.")}</p>}
      {journal.slice(0, 30).map((l) => (
        <div key={l.id} className="flex flex-wrap items-center gap-x-3 gap-y-1.5 py-2.5">
          <div className="min-w-0 flex-1 basis-48">
            <p className="text-sm font-medium">{refus(l.outil) ?? l.titre}</p>
            <p className="mt-0.5 text-xs break-words text-doux">{[date(l.quand), l.avant && l.apres && `${l.avant} → ${l.apres}`, !refus(l.outil) && l.detail].filter(Boolean).join(" · ")}</p>
          </div>
          <Badge tone={STATUTS[l.statut].ton}>{STATUTS[l.statut].dit}</Badge>
          {l.annulable && (
            <PillButton onClick={() => void fais(() => annule({ id: l.id, ou: "onyx" }))}>
              <Undo2 className="size-3.5" aria-hidden="true" />
              {t("Annuler")}
            </PillButton>
          )}
        </div>
      ))}
      {souci}
    </Carte>
  );
}

const refus = (outil: string): string | undefined => (NOMS_INTERDITS as Record<string, string>)[outil];

function Souvenir({ texte, valeur = texte, detail, change, retire }: { texte: string; /** Ce qui se corrige, quand ce n'est pas toute la ligne. */ valeur?: string; detail: string; change?: (s: string) => Promise<void>; retire: () => void }) {
  const [edite, setEdite] = useState<string | null>(null);
  const { souci, fais } = useGeste();
  return (
    <li className="py-2">
      <div className="flex items-center gap-2">
        {edite === null ? (
          <p className="min-w-0 flex-1 text-[0.8125rem] break-words">
            {texte}
            <span className="block text-[0.6875rem] text-discret">{detail}</span>
          </p>
        ) : (
          <form
            className="flex min-w-0 flex-1 gap-2"
            onSubmit={(e) => {
              e.preventDefault();
              void fais(async () => {
                await change?.(edite);
                setEdite(null);
              });
            }}
          >
            <input autoFocus value={edite} onChange={(e) => setEdite(e.target.value)} maxLength={300} aria-label={t("Corriger ce souvenir")} className={`${champ} flex-1`} />
            <PillButton type="submit" disabled={!edite.trim()}>{t("Garder")}</PillButton>
          </form>
        )}
        {change && edite === null && (
          <button type="button" aria-label={t("Corriger")} title={t("Corriger")} onClick={() => setEdite(valeur)} className="grid size-7 place-items-center rounded-lg text-discret hover:bg-fond/60 hover:text-texte">
            <Pencil className="size-3.5" aria-hidden="true" />
          </button>
        )}
        <Croix label={edite === null ? t("Oublier") : t("Fermer")} onClick={edite === null ? retire : () => setEdite(null)} />
      </div>
      {souci}
    </li>
  );
}

const AVIS = { utile: t("t'a aidé"), neutre: t("aucune différence"), regression: t("c'était pire") } as const;

function Memoire() {
  const m = useMemoire();
  const { souci, fais } = useGeste();
  const [sur, setSur] = useState(false);
  const total = m.user_preferences.length + m.hardware_snapshot.length + m.tweak_ledger.length + m.insights_summary.length;
  const groupe = (titre: string, plein: number, plafond: number, lignes: ReactNode) =>
    plein > 0 && (
      <div className="py-3">
        <p className="flex justify-between text-xs font-semibold text-doux">
          {titre}
          <span className="font-normal text-discret tabular-nums">{t("{0} sur {1}", plein, plafond)}</span>
        </p>
        <ul className="mt-1 divide-y divide-texte/[0.06]">{lignes}</ul>
      </div>
    );
  return (
    <Carte
      titre={t("Ce que NIX sait de toi")}
      aside={
        total > 0 && (
          <span className="flex gap-2">
            <PillButton onClick={() => void fais(() => hote.exporte(exporteMemoire()).then(() => undefined))}>
              <Download className="size-3.5" aria-hidden="true" />
              {t("Exporter")}
            </PillButton>
            <PillButton className={sur ? "border-erreur/40 text-erreur" : undefined} onBlur={() => setSur(false)} onClick={() => (sur ? void fais(oublieTout).then(() => setSur(false)) : setSur(true))}>
              <Trash2 className="size-3.5" aria-hidden="true" />
              {sur ? t("Confirmer l'effacement") : t("Tout oublier")}
            </PillButton>
          </span>
        )
      }
    >
      <p className="pb-3 text-xs leading-relaxed text-doux">
        {t("Gardé sur ce PC : ce que tu lui as dit, ce qu'ONYX a lu et ce que tu as accepté. Une IA en reçoit au plus 1 500 caractères, choisis selon ta question. Les conversations, elles, s'effacent à la fermeture d'ONYX.")}
      </p>
      {m.volatile && <p className="py-2 text-xs text-alerte">{t("Cette mémoire ne peut pas s'écrire sur ce PC : elle s'effacera à la fermeture.")}</p>}
      {total === 0 && <p className="py-3 text-sm text-doux">{t("Rien pour l'instant. Dis par exemple « Retiens que mon DPI est 800 ».")}</p>}
      {groupe(t("Ce que tu as dit"), m.user_preferences.length, PLAFONDS.user_preferences.max, m.user_preferences.map((p) => (
        <Souvenir key={p.id} texte={`${p.id} : ${p.valeur}`} valeur={p.valeur} detail={date(p.date)} change={(s) => corrige("user_preferences", p.id, s)} retire={() => void oublie("user_preferences", p.id)} />
      )))}
      {groupe(t("Ton PC"), m.hardware_snapshot.length, PLAFONDS.hardware_snapshot.max, m.hardware_snapshot.map((h) => (
        <Souvenir key={h.id} texte={h.resume} detail={t("Lu le {0}", date(h.date))} retire={() => void oublie("hardware_snapshot", h.id)} />
      )))}
      {groupe(t("Réglages acceptés"), m.tweak_ledger.length, PLAFONDS.tweak_ledger.max, m.tweak_ledger.map((r) => (
        <Souvenir key={r.id} texte={`${r.titre}, ${r.avant} → ${r.apres}`} detail={[date(r.date), r.statut === "annule" && t("annulé"), r.avis && AVIS[r.avis]].filter(Boolean).join(" · ")} retire={() => void oublie("tweak_ledger", r.id)} />
      )))}
      {groupe(t("Constats"), m.insights_summary.length, PLAFONDS.insights_summary.max, m.insights_summary.map((c) => (
        <Souvenir key={c.id} texte={c.texte} detail={`${c.source}, ${date(c.date)}`} change={(s) => corrige("insights_summary", c.id, s)} retire={() => void oublie("insights_summary", c.id)} />
      )))}
      {souci}
    </Carte>
  );
}

export function Transparence() {
  const { etat, panne, essaie } = useCopilote();
  // Un essai local ne sort pas du PC : il dit tout de suite si Ollama ou LM Studio est ouvert.
  const local = etat?.moteurs.filter((m) => m.local && m.pret).map((m) => m.id).join(" ") ?? "";
  useEffect(() => {
    const { essais } = useCopilote.getState();
    for (const id of local.split(" ").filter(Boolean)) if (!essais[id]) void essaie(id);
  }, [local, essaie]);
  return (
    <div className="grid items-start gap-4 @[52rem]:grid-cols-2">
      <div className="space-y-4">{etat ? <Moteurs etat={etat} /> : <p className="text-sm text-doux">{panne ?? t("Lecture des réglages du Copilote…")}</p>}</div>
      <div className="space-y-4">
        <Memoire />
        <Journal />
        {etat && <Connexions etat={etat} />}
      </div>
    </div>
  );
}
