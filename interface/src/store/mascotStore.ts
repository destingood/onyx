import { create } from "zustand";
import { persist } from "zustand/middleware";
import type { UpdateSnapshot } from "@/services/updater/contract";
import type { NudgeId, NudgeRythme } from "./retentionStore";

/** Chaque état a son visage, son anneau et son mouvement dans components/mascot/etats.ts. */
export const ETATS_MASCOTTE = [
  "game-mode",
  "thinking", "tool-running", "awaiting-approval", "alert",
  "update-checking", "update-available", "update-downloading", "update-verifying", "update-ready", "update-deferred-in-game", "update-success", "update-error",
  "scanning", "success", "speaking",
  "disk-alert", "free-game", "deal-alert",
  "welcome-back", "streak-milestone", "new-pb", "daily-nudge",
  "idle",
] as const;
export type MascotState = (typeof ETATS_MASCOTTE)[number];

/** Un fait bref à fêter. Il attend son tour : une alerte ou une mise à jour passe devant, sans l'effacer. */
export interface Moment {
  genre: "success" | "alert" | "new-pb" | "streak-milestone" | "welcome-back";
  texte: string;
}

export interface DiskAlert {
  id: string;
  nom: string;
  occupe: number;
  systeme: boolean;
}

export interface FreeGame {
  id: string;
  nom: string;
}

export const DISQUE_PLEIN = 90;

export type Categorie = "maj" | "disques" | "bonsPlans" | "records" | "suggestions";
export type Presence = "normal" | "discret" | "masque";

export interface MascotPrefs {
  presence: Presence;
  animations: boolean;
  sound: boolean;
  categories: Record<Categorie, boolean>;
  rythme: NudgeRythme;
}

export const PREFS: MascotPrefs = {
  presence: "normal",
  animations: true,
  sound: false,
  categories: { maj: true, disques: true, bonsPlans: true, records: true, suggestions: true },
  rythme: "jour",
};

/** Ce que fait le copilote ; « parle » : une voix lit sa réponse. */
export type ActiviteCopilote = "repos" | "reflechit" | "outil" | "parle";

/** Tout ce dont dépend l'état : des faits lus, rien d'autre. */
export interface Faits {
  /** Mode Jeu allumé, ou partie vue par ONYX. */
  enJeu: boolean;
  update: Pick<UpdateSnapshot, "state">;
  /** Le joueur a fermé l'annonce de cette version. */
  updateClosed: boolean;
  /** La version vient de changer et NIX ne l'a pas encore fêté. */
  updated: boolean;
  busy: boolean;
  open: boolean;
  copilote: ActiviteCopilote;
  /** Une proposition attend un clic du joueur. */
  accord: boolean;
  moment: Moment | null;
  disks: readonly DiskAlert[];
  freeGames: readonly FreeGame[];
  deals: number;
  /** Alertes et jeux déjà vus dans le tiroir : la pastille reste, l'agitation cesse. */
  seen: readonly string[];
  nudge: NudgeId | null;
}

/** ONYX ne donne que le nombre d'alertes : une de plus compte comme nouvelle. */
const alertes = (n: number) => `alertes-${n}`;

function etatMaj(f: Faits): MascotState | null {
  switch (f.update.state) {
    case "checking":
      return "update-checking";
    case "downloading":
    case "paused":
      return "update-downloading";
    case "verifying":
    case "installing":
      return "update-verifying";
    case "available":
      return f.updateClosed ? null : "update-available";
    case "ready":
      return f.updateClosed ? null : "update-ready";
    case "deferred-in-game":
      return f.updateClosed ? null : "update-deferred-in-game";
    case "error":
      return f.updateClosed ? null : "update-error";
    default:
      return f.updated ? "update-success" : null;
  }
}

/** Hiérarchie : partie > réponse en cours du copilote > mise à jour > travail en cours > accord attendu > tiroir > alerte > moment à fêter > suggestion > repos. */
export function chooseState(f: Faits, prefs: MascotPrefs): MascotState {
  const c = prefs.categories;
  if (f.enJeu) return c.maj && (f.update.state === "ready" || f.update.state === "deferred-in-game") ? "update-deferred-in-game" : "game-mode";
  // Le joueur vient de poser une question : pendant ces quelques secondes, NIX montre qu'il y répond.
  if (f.copilote === "reflechit") return "thinking";
  if (f.copilote === "outil") return "tool-running";
  if (f.copilote === "parle") return "speaking";
  const maj = c.maj ? etatMaj(f) : null;
  if (maj) return maj;
  if (f.busy) return "scanning";
  if (f.moment?.genre === "success" || f.moment?.genre === "alert") return f.moment.genre;
  if (f.accord) return "awaiting-approval";
  if (f.open) return "speaking";
  if (c.disques && f.disks.some((d) => !f.seen.includes(d.id))) return "disk-alert";
  if (c.bonsPlans && f.freeGames.some((g) => !f.seen.includes(g.id))) return "free-game";
  if (c.bonsPlans && f.deals > 0 && !f.seen.includes(alertes(f.deals))) return "deal-alert";
  if (f.moment && c.records) return f.moment.genre;
  if (f.nudge && c.suggestions) return "daily-nudge";
  return "idle";
}

/** États qui se terminent seuls, et leur durée. */
export const DUREE_MS: Partial<Record<MascotState, number>> = {
  success: 2600,
  alert: 4000,
  "new-pb": 6000,
  "streak-milestone": 6000,
  "welcome-back": 6000,
  "update-success": 7000,
  "daily-nudge": 20_000,
};

type Sources = Pick<Faits, "busy" | "open" | "copilote" | "accord" | "disks" | "freeGames" | "deals"> & { gameMode: boolean; partie: boolean };

interface MascotStore extends Sources {
  prefs: MascotPrefs;
  seen: string[];
  moment: Moment | null;
  nudge: NudgeId | null;
  /** Dev Panel seulement. */
  forced: MascotState | null;
  source: (p: Partial<Sources>) => void;
  setDisks: (disks: DiskAlert[]) => void;
  celebrate: (genre: Moment["genre"], texte: string) => void;
  propose: (id: NudgeId) => void;
  /** L'état passager a été montré. */
  played: (state: MascotState) => void;
  /** Le tiroir a été ouvert : tout ce qui est listé est vu. */
  see: () => void;
  setPrefs: (p: Partial<MascotPrefs>) => void;
  setCategory: (c: Categorie, on: boolean) => void;
  force: (state: MascotState | null) => void;
}

export const useMascotStore = create<MascotStore>()(
  persist(
    (set) => ({
      gameMode: false,
      partie: false,
      busy: false,
      open: false,
      copilote: "repos",
      accord: false,
      disks: [],
      freeGames: [],
      deals: 0,
      prefs: PREFS,
      seen: [],
      moment: null,
      nudge: null,
      forced: null,
      source: (p) => set((s) => (p.deals === 0 ? { ...p, seen: s.seen.filter((id) => !id.startsWith("alertes-")) } : p)),
      // Un disque redevenu normal s'oublie : s'il se remplit encore, NIX le redira.
      setDisks: (disks) => set((s) => ({ disks, seen: s.seen.filter((id) => !id.startsWith("disque-") || disks.some((d) => d.id === id)) })),
      celebrate: (genre, texte) => set({ moment: { genre, texte } }),
      propose: (nudge) => set({ nudge }),
      played: (state) =>
        set((s) => {
          if (state === "daily-nudge") return { nudge: null };
          return s.moment?.genre === state ? { moment: null } : {};
        }),
      see: () => set((s) => ({ seen: [...new Set([...s.seen, ...s.disks.map((d) => d.id), ...s.freeGames.map((g) => g.id), ...(s.deals > 0 ? [alertes(s.deals)] : [])])].slice(-100) })),
      setPrefs: (p) => set((s) => ({ prefs: { ...s.prefs, ...p } })),
      setCategory: (c, on) => set((s) => ({ prefs: { ...s.prefs, categories: { ...s.prefs.categories, [c]: on } } })),
      force: (forced) => set({ forced }),
    }),
    {
      name: "onyx-nix",
      version: 1,
      partialize: ({ prefs, seen }) => ({ prefs, seen }),
      // Une préférence ajoutée plus tard prend sa valeur par défaut au lieu d'être absente.
      merge: (garde, neuf) => {
        const g = (garde ?? {}) as Partial<MascotStore>;
        return { ...neuf, ...g, prefs: { ...PREFS, ...g.prefs, categories: { ...PREFS.categories, ...g.prefs?.categories } } };
      },
    },
  ),
);
