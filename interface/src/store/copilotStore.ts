import { create } from "zustand";
import { converse, demandeRegles, type Fil, filNeuf } from "@/copilot/core/agent";
import { annule as annuleAction, demandeDe, execute, refuse as refuseAction } from "@/copilot/core/approbations";
import { enJeu, radioCourse } from "@/copilot/core/gameAware";
import { type EtatCopilote, type Essai, hote, type Ligne } from "@/copilot/core/host";
import type { IdMoteur } from "@/copilot/core/providers";
import { contientSecret } from "@/copilot/core/safety";
import { routeDirect, trajet } from "@/copilot/core/tierRouter";
import { appelle } from "@/copilot/core/toolRegistry";
import { PanneIA } from "@/copilot/core/transport";
import type { ApprovalRequest, CopilotBlock, CopilotContextSnapshot, CopilotMessage, Niveau, RollbackToken, Telemetrie } from "@/copilot/core/types";
import type { Capture } from "@/copilot/io/ScreenshotAnalyzer";
import { lisHaut, tais } from "@/copilot/io/VoiceAdapter";
import { chargeMcp, type LectureMcp } from "@/copilot/mcp/mcpHost";
import { chargeMemoire } from "@/copilot/memory/memoryStore";
import { langue, t } from "@/lib/langue";
import { type ActiviteCopilote, useMascotStore } from "./mascotStore";

/** Une seule conversation vue par le tiroir, la palette et la page. Elle vit le temps de la fenêtre : rien n'est écrit sur le disque. */
export interface Conversation {
  id: string;
  titre: string;
  date: number;
  messages: CopilotMessage[];
  fil: Fil;
}
const CONVERSATIONS = 20;
const QUESTION_MAX = 2000;

interface Copilote {
  etat: EtatCopilote | null;
  /** Ce qu'ONYX a répondu quand l'état n'a pas pu se lire. */
  panne: string | null;
  contexte: CopilotContextSnapshot;
  conversations: Conversation[];
  actuelle: string;
  occupe: boolean;
  /** Ce que NIX est en train de faire, en mots ; null : rien à dire. */
  etape: string | null;
  journal: Ligne[];
  /** Derniers essais de connexion, par moteur. */
  essais: Partial<Record<string, Essai | "encours">>;
  mcp: LectureMcp[];
  parle: boolean;
  charge: () => Promise<void>;
  situe: (c: Partial<CopilotContextSnapshot>) => void;
  /** `cloud` : le joueur accepte que cette capture parte chez le fournisseur. */
  demande: (texte: string, capture?: { image: Capture; cloud: boolean }) => Promise<void>;
  stop: () => void;
  accepte: (ticket: string) => Promise<ApprovalRequest | null>;
  refuse: (ticket: string) => Promise<void>;
  /** Rend la raison quand l'annulation n'est plus possible. */
  annule: (r: RollbackToken) => Promise<string | null>;
  /** Ajoute la carte d'une commande lancée par un bouton, sans passer par une phrase. */
  outil: (nom: string, entree: Record<string, unknown>, question: string) => Promise<void>;
  nouvelle: () => void;
  ouvre: (id: string) => void;
  supprime: (id: string) => void;
  relitJournal: () => Promise<void>;
  /** Reçoit l'état relu après un geste (clé, réglage, serveur). */
  pose: (etat: EtatCopilote) => void;
  regle: (nom: string, valeur: string) => Promise<string | null>;
  essaie: (moteur: string) => Promise<Essai>;
  tais: () => void;
}

const neuve = (): Conversation => ({ id: crypto.randomUUID(), titre: "", date: Date.now(), messages: [], fil: filNeuf() });
const dit = (e: unknown) => (e instanceof Error && e.message ? e.message : t("ONYX n'a pas répondu."));

const ETAPES: Record<string, string> = {
  get_system_snapshot: t("Je lis ton matériel"),
  get_disk_status: t("Je regarde tes disques"),
  list_cleanup_candidates: t("Je cherche ce qui peut partir"),
  propose_cleanup_plan: t("Je cherche ce qui peut partir"),
  get_aim_analytics: t("Je relis tes parties de visée"),
  propose_aim_routine: t("Je prépare ta routine"),
  search_deals: t("Je parcours Bons plans"),
  get_filtered_news: t("Je parcours Actus"),
  search_local_knowledge: t("Je cherche dans la documentation"),
};
const etapeDe = (nom: string) => ETAPES[nom] ?? t("Je consulte ONYX");

/** Pourquoi un moteur n'a pas répondu, en une phrase. */
export function panneDite(p: PanneIA): string {
  if (p.code.startsWith("prive:")) return t("ta question contient une donnée personnelle, elle n'est pas partie");
  switch (p.code) {
    case "secret": return t("ta question contient un secret ou une adresse e-mail, elle n'est pas partie");
    case "delai": return t("il a mis trop de temps");
    case "reseau": return t("il est injoignable");
    case "refus": return t("il a refusé de répondre à cette demande");
    case "partie": return t("il reste éteint pendant que tu joues");
    case "cle": return t("aucune clé n'est enregistrée");
    case "adresse": return t("son adresse n'est pas permise");
    case "taille": return t("la conversation est trop longue pour lui");
    case "http":
      if (p.statut === 401 || p.statut === 403) return t("la clé est refusée");
      if (p.statut === 429) return t("il reçoit trop de demandes, ou ton crédit est épuisé");
      if ((p.statut ?? 0) >= 500) return t("il est en panne");
      return t("il a refusé la demande (code {0})", p.statut ?? "?");
    default: return t("sa réponse est illisible");
  }
}

let arret: AbortController | null = null;
/** Niveau qui répond en ce moment : le lancement d'une partie coupe une IA locale. */
let niveauActif: Niveau | null = null;

export const useCopilote = create<Copilote>()((set, get) => {
  const premiere = neuve();
  const mascotte = (copilote: ActiviteCopilote) => useMascotStore.getState().source({ copilote });
  const attend = (cs: Conversation[]) => cs.some((c) => c.messages.some((m) => m.blocs.some((b) => b.type === "accord" && b.demande.etat === "attente")));

  const changeMessages = (fait: (m: CopilotMessage, c: Conversation) => CopilotMessage) => {
    set((s) => ({ conversations: s.conversations.map((c) => ({ ...c, messages: c.messages.map((m) => fait(m, c)) })) }));
    useMascotStore.getState().source({ accord: attend(get().conversations) });
  };
  const changeDemande = (si: (d: ApprovalRequest) => boolean, fait: (d: ApprovalRequest) => ApprovalRequest) =>
    changeMessages((m) => (m.blocs.some((b) => b.type === "accord" && si(b.demande)) ? { ...m, blocs: m.blocs.map((b) => (b.type === "accord" && si(b.demande) ? { ...b, demande: fait(b.demande) } : b)) } : m));
  const trouve = (ticket: string): ApprovalRequest | null => {
    for (const c of get().conversations) for (const m of c.messages) for (const b of m.blocs) if (b.type === "accord" && b.demande.ticket === ticket) return b.demande;
    return null;
  };

  /** Une proposition oubliée s'éteint toute seule : son ticket ne vaut plus rien. */
  const surveille = (blocs: readonly CopilotBlock[]) => {
    for (const b of blocs)
      if (b.type === "accord") {
        const { ticket, expire } = b.demande;
        setTimeout(() => changeDemande((d) => d.ticket === ticket && d.etat === "attente", (d) => ({ ...d, etat: "expire", bilan: t("Cette proposition a expiré. Redemande-la.") })), Math.max(0, expire - Date.now()));
      }
  };

  /** Pose la question et la réponse vide, puis rend de quoi la remplir. */
  function ouvreReponse(question: string) {
    const conv = get().actuelle;
    const id = crypto.randomUUID();
    const date = Date.now();
    const debut = performance.now();
    const change = (fait: (m: CopilotMessage) => CopilotMessage) => changeMessages((m) => (m.id === id ? fait(m) : m));
    set((s) => ({
      occupe: true,
      conversations: s.conversations.map((c) =>
        c.id === conv
          ? {
              ...c,
              date,
              titre: c.titre || question.slice(0, 60),
              messages: [...c.messages, { id: crypto.randomUUID(), role: "joueur", date, blocs: [{ type: "texte", texte: question }], telemetrie: null, flux: false }, { id, role: "nix", date, blocs: [], telemetrie: null, flux: true }],
            }
          : c,
      ),
    }));
    return {
      texte: (morceau: string) =>
        change((m) => {
          const dernier = m.blocs.at(-1);
          return { ...m, blocs: dernier?.type === "texte" ? [...m.blocs.slice(0, -1), { type: "texte", texte: dernier.texte + morceau }] : [...m.blocs, { type: "texte", texte: morceau }] };
        }),
      blocs: (b: CopilotBlock[]) => {
        surveille(b);
        change((m) => ({ ...m, blocs: [...m.blocs, ...b] }));
      },
      /** Un moteur a échoué : ce qu'il avait écrit s'en va, les cartes lues par ONYX restent. */
      oublieTexte: () => change((m) => ({ ...m, blocs: m.blocs.filter((b) => b.type !== "texte") })),
      ferme: (tele: Omit<Telemetrie, "ms">) => {
        change((m) => ({ ...m, flux: false, blocs: enJeu(get().contexte) ? court(m.blocs) : m.blocs, telemetrie: { ...tele, ms: Math.round(performance.now() - debut) } }));
        arret = null;
        niveauActif = null;
        set({ occupe: false, etape: null });
        mascotte("repos");
        lis(id);
      },
    };
  }

  /** « Radio Course » : deux lignes, et seulement les cartes où le joueur a une décision à prendre. */
  const court = (blocs: CopilotBlock[]): CopilotBlock[] => {
    const texte = radioCourse(blocs.flatMap((b) => (b.type === "texte" ? [b.texte] : [])).join("\n"));
    return [...(texte ? [{ type: "texte" as const, texte }] : []), ...blocs.filter((b) => b.type === "accord" || b.type === "bloque")];
  };

  function lis(id: string) {
    const { etat, contexte, conversations } = get();
    if (!etat?.lecture || enJeu(contexte)) return;
    const m = conversations.flatMap((c) => c.messages).find((x) => x.id === id);
    const texte = m?.blocs.flatMap((b) => (b.type === "texte" ? [b.texte] : [])).join(" ");
    if (texte)
      lisHaut(texte, contexte.langue, (parle) => {
        set({ parle });
        mascotte(parle ? "parle" : "repos");
      });
  }

  const etape = (nom: string | null) => {
    set({ etape: nom === null ? t("Je réfléchis") : etapeDe(nom) });
    mascotte(nom === null ? "reflechit" : "outil");
  };

  /** Lecture directe par un outil, sans IA. Le texte tapé par le joueur n'est jamais un texte externe. */
  async function direct(nom: string, entree: Record<string, unknown>, question: string) {
    const r = ouvreReponse(question);
    etape(nom);
    const x = await appelle(nom, entree, { ...get().contexte, externe: false }, "joueur");
    // La carte d'un refus dit déjà pourquoi.
    if (x.etat !== "bloque") r.texte(x.phrase);
    if (x.blocs.length > 0) r.blocs(x.blocs);
    r.ferme({ niveau: "direct", moteur: null, jetons: null, repli: null });
    if (x.etat === "bloque") void get().relitJournal();
  }

  async function parIA(question: string, capture: { image: Capture; cloud: boolean } | undefined) {
    const { etat, contexte, actuelle } = get();
    const signal = (arret = new AbortController()).signal;
    const r = ouvreReponse(question);
    etape(null);
    let repli: string | null = null;
    const nomDe = (id: string) => etat?.moteurs.find((m) => m.id === id)?.nom ?? id;
    const chemin = etat ? trajet({ mode: etat.mode, localPret: Boolean(etat.modeleLocal) && pret(etat, etat.moteurLocal), cloudPret: Boolean(etat.modeleCloud) && pret(etat, etat.moteurCloud) }, contexte) : { niveaux: ["direct" as const], note: null };
    if (chemin.note === "partie") repli = t("L'IA locale reste éteinte pendant que tu joues.");

    for (const niveau of chemin.niveaux) {
      if (niveau === "direct" || !etat) break;
      const moteur = niveau === "local" ? etat.moteurLocal : etat.moteurCloud;
      const modele = (niveau === "local" ? etat.modeleLocal : etat.modeleCloud)!;
      // Une adresse personnelle peut être sur un autre PC : ONYX dit si elle est locale.
      const surPC = etat.moteurs.find((m) => m.id === moteur)?.local ?? false;
      try {
        if (!surPC && contientSecret(question)) throw new PanneIA("secret");
        if (!surPC && capture && !capture.cloud) continue;
        niveauActif = surPC ? "local" : "cloud";
        const fil = get().conversations.find((c) => c.id === actuelle)!.fil;
        const b = await converse(fil, question, capture ? { type: capture.image.type, donnees: capture.image.donnees } : null, { moteur: moteur as IdMoteur, modele, local: surPC, effort: etat.effort, decharge: etat.decharge }, contexte, signal, { texte: r.texte, outil: etape, blocs: r.blocs });
        return r.ferme({ niveau: niveauActif, moteur: `${nomDe(moteur)}, ${modele}`, jetons: surPC ? null : b.jetons, repli });
      } catch (e) {
        const p = e instanceof PanneIA ? e : new PanneIA("flux");
        if (p.code === "arret") {
          const partie = enJeu(get().contexte) && !enJeu(contexte);
          r.texte(`\n\n${partie ? t("Ta partie commence : je m'arrête là.") : t("(arrêté)")}`);
          return r.ferme({ niveau: surPC ? "local" : "cloud", moteur: nomDe(moteur), jetons: null, repli });
        }
        repli = t("{0} : {1}.", nomDe(moteur), panneDite(p));
        r.oublieTexte();
      }
    }

    niveauActif = "direct";
    if (capture) {
      r.texte(repli ? t("Je n'ai pas pu lire ta capture.") : t("Lire une capture demande une IA. Choisis-en une dans l'onglet « Transparence, IA et mémoire »."));
      if (!repli) r.blocs([{ type: "bouton", libelle: t("Ouvrir le Copilote"), vue: "assistant" }]);
      return r.ferme({ niveau: "direct", moteur: null, jetons: null, repli });
    }
    try {
      const x = await demandeRegles(question, signal, (s) => set({ etape: s }));
      r.texte(x.texte);
      if (x.actions.length > 0) r.blocs(x.actions.map((a) => ({ type: "accord", demande: demandeDe(a, false) })));
    } catch (e) {
      r.texte(e instanceof PanneIA ? (e.code === "arret" ? t("(arrêté)") : t("ONYX n'a pas répondu à temps.")) : dit(e));
    }
    r.ferme({ niveau: "direct", moteur: null, jetons: null, repli });
  }

  const pret = (e: EtatCopilote, moteur: string) => e.moteurs.find((m) => m.id === moteur)?.pret ?? false;

  return {
    etat: null,
    panne: null,
    contexte: { partie: false, modeJeu: false, vue: "accueil", langue },
    conversations: [premiere],
    actuelle: premiere.id,
    occupe: false,
    etape: null,
    journal: [],
    essais: {},
    mcp: [],
    parle: false,

    charge: async () => {
      void chargeMemoire();
      try {
        get().pose(await hote.etat());
        await get().relitJournal();
      } catch (e) {
        set({ panne: dit(e) });
      }
    },
    situe: (c) => {
      const avant = enJeu(get().contexte);
      set((s) => ({ contexte: { ...s.contexte, ...c } }));
      if (avant || !enJeu(get().contexte)) return;
      get().tais();
      if (niveauActif === "local") arret?.abort();
    },
    demande: async (texte, capture) => {
      const question = texte.trim().slice(0, QUESTION_MAX);
      if (!question || get().occupe) return;
      get().tais();
      const d = routeDirect(question);
      if (d && (!capture || d.outil === "blocked_action")) await direct(d.outil, d.entree, question);
      else await parIA(question, capture);
    },
    outil: async (nom, entree, question) => {
      if (!get().occupe) await direct(nom, entree, question);
    },
    stop: () => arret?.abort(),

    accepte: async (ticket) => {
      const d = trouve(ticket);
      if (d?.etat !== "attente") return null;
      changeDemande((x) => x.ticket === ticket, (x) => ({ ...x, etat: "encours" }));
      const fini = await execute(d);
      changeDemande((x) => x.ticket === ticket, () => fini);
      const nix = useMascotStore.getState();
      if (fini.etat === "fait") nix.celebrate("success", t("C'est en place"));
      else if (fini.etat !== "refuse") nix.celebrate("alert", fini.bilan ?? fini.titre);
      void get().relitJournal();
      return fini;
    },
    refuse: async (ticket) => {
      const d = trouve(ticket);
      if (d?.etat !== "attente") return;
      const fini = await refuseAction(d);
      changeDemande((x) => x.ticket === ticket, () => fini);
      void get().relitJournal();
    },
    annule: async (r) => {
      try {
        await annuleAction(r);
      } catch (e) {
        return dit(e);
      }
      changeDemande((d) => d.rollback?.id === r.id, (d) => ({ ...d, etat: "annule", bilan: null, rollback: null }));
      void get().relitJournal();
      return null;
    },

    nouvelle: () => {
      const s = get();
      if (s.occupe || s.conversations.find((c) => c.id === s.actuelle)?.messages.length === 0) return;
      const c = neuve();
      set({ conversations: [c, ...s.conversations].slice(0, CONVERSATIONS), actuelle: c.id });
    },
    ouvre: (id) => !get().occupe && set({ actuelle: id }),
    supprime: (id) => {
      if (get().occupe) return;
      const reste = get().conversations.filter((c) => c.id !== id);
      if (reste.length === 0) reste.push(neuve());
      set({ conversations: reste, actuelle: reste.some((c) => c.id === get().actuelle) ? get().actuelle : reste[0]!.id });
      useMascotStore.getState().source({ accord: attend(reste) });
    },

    relitJournal: () => hote.journal().then((journal) => set({ journal }), () => undefined), // illisible : le journal affiché reste celui d'avant
    pose: (etat) => {
      const signature = (e: EtatCopilote | null) => JSON.stringify(e?.serveurs ?? []);
      const change = signature(get().etat) !== signature(etat);
      set({ etat, panne: null });
      // Le contexte suit la mascotte, que la relecture de chaque minute corrige : une seule source pour « partie en cours ».
      useMascotStore.getState().source({ partie: etat.partie });
      get().situe({ partie: etat.partie });
      if (change) void chargeMcp(etat).then((mcp) => set({ mcp }));
    },
    regle: async (nom, valeur) => {
      try {
        get().pose(await hote.regle(nom, valeur));
        return null;
      } catch (e) {
        return dit(e);
      }
    },
    essaie: async (moteur) => {
      set((s) => ({ essais: { ...s.essais, [moteur]: "encours" } }));
      const r = await hote.essaie(moteur).catch((e): Essai => ({ ok: false, erreur: "reseau", detail: dit(e) }));
      set((s) => ({ essais: { ...s.essais, [moteur]: r } }));
      // Aucun modèle choisi : le premier que ce moteur sait faire parler. Le joueur peut en changer.
      const { etat } = get();
      const modele = r.modeles?.find((m) => !/embed|rerank|whisper/i.test(m));
      if (r.ok && modele && etat?.moteurLocal === moteur && !etat.modeleLocal) await get().regle("modeleLocal", modele);
      return r;
    },
    tais: () => {
      tais();
      if (get().parle) set({ parle: false });
      if (useMascotStore.getState().copilote === "parle") mascotte("repos");
    },
  };
});

export const conversationDe = (s: Pick<Copilote, "conversations" | "actuelle">): Conversation => s.conversations.find((c) => c.id === s.actuelle) ?? s.conversations[0]!;
