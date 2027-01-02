import { create } from "zustand";
import { persist } from "zustand/middleware";
import type { BootId } from "@/installer/releasePack/releasePackSchema";

/** Jours d'affilée fêtés. Au-delà, plus rien : une série n'a pas à devenir une obligation. */
export const PALIERS = [3, 7, 14, 30] as const;
const ABSENCE_J = 7;
const NETTOYAGE_ANCIEN_J = 30;
/** Sous 1 Go, un nettoyage n'est pas un record qui se fête. */
const RECORD_MIN = 1024 ** 3;

export type NudgeId = "echauffement" | "nettoyage";
export type NudgeRythme = "jour" | "semaine" | "jamais";

/** Tout reste sur ce PC, dans le stockage de la page. Rien n'est envoyé. */
export interface Retention {
  lastSeenVersion: string | null;
  firstLaunchAt: number | null;
  lastLaunchAt: number | null;
  streakDays: number;
  bestStreakDays: number;
  dismissedNudges: NudgeId[];
  lastNudgeAt: number | null;
  totalBytesCleaned: number;
  bestBytesCleaned: number;
  lastCleanedAt: number | null;
  dailyWarmupDone: string | null;
  /** Mises à jour installées, et la dernière comptée : relancer ONYX ne compte pas deux fois. */
  updatesInstalled: number;
  lastCountedVersion: string | null;
  playedAtNight: boolean;
  aimRecords: number;
  /** Animations de démarrage offertes par une version. */
  bootsOffered: BootId[];
}

export const VIDE: Retention = {
  lastSeenVersion: null,
  firstLaunchAt: null,
  lastLaunchAt: null,
  streakDays: 0,
  bestStreakDays: 0,
  dismissedNudges: [],
  lastNudgeAt: null,
  totalBytesCleaned: 0,
  bestBytesCleaned: 0,
  lastCleanedAt: null,
  dailyWarmupDone: null,
  updatesInstalled: 0,
  lastCountedVersion: null,
  playedAtNight: false,
  aimRecords: 0,
  bootsOffered: [],
};

export const jourDe = (ms: number): string => {
  const d = new Date(ms);
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
};

/** Jours de calendrier entre deux instants. Midi évite l'heure perdue ou gagnée au changement d'heure. */
export function joursEntre(avant: number, apres: number): number {
  const midi = (ms: number) => new Date(ms).setHours(12, 0, 0, 0);
  return Math.round((midi(apres) - midi(avant)) / 86_400_000);
}

export interface Ouverture {
  etat: Retention;
  evenement: { genre: "welcome-back"; jours: number } | { genre: "streak-milestone"; jours: number } | null;
}

/** Une ouverture d'ONYX. Un jour manqué relance la série à 1, sans un mot de reproche. */
export function ouvre(r: Retention, maintenant: number): Ouverture {
  const ecart = r.lastLaunchAt === null ? null : joursEntre(r.lastLaunchAt, maintenant);
  // Horloge reculée : on ne compte rien et on ne punit pas.
  if (ecart !== null && ecart < 0) return { etat: r, evenement: null };
  const streakDays = ecart === 0 ? Math.max(1, r.streakDays) : ecart === 1 ? r.streakDays + 1 : 1;
  const etat = { ...r, firstLaunchAt: r.firstLaunchAt ?? maintenant, lastLaunchAt: maintenant, streakDays, bestStreakDays: Math.max(r.bestStreakDays, streakDays) };
  if (ecart !== null && ecart >= ABSENCE_J) return { etat, evenement: { genre: "welcome-back", jours: ecart } };
  if (ecart === 1 && (PALIERS as readonly number[]).includes(streakDays)) return { etat, evenement: { genre: "streak-milestone", jours: streakDays } };
  return { etat, evenement: null };
}

export function prochainPalier(jours: number): number {
  return PALIERS.find((p) => p >= jours) ?? PALIERS[PALIERS.length - 1]!;
}

/** Une suggestion par jour au plus, jamais en jeu, jamais deux fois ce qui a été refusé ou déjà fait. */
export function suggestion(r: Retention, rythme: NudgeRythme, enJeu: boolean, maintenant: number): NudgeId | null {
  if (rythme === "jamais" || enJeu) return null;
  if (r.lastNudgeAt !== null && joursEntre(r.lastNudgeAt, maintenant) < (rythme === "semaine" ? 7 : 1)) return null;
  const libre = (id: NudgeId) => !r.dismissedNudges.includes(id);
  // Le premier jour, le joueur découvre ONYX : on ne lui suggère rien.
  if (r.firstLaunchAt === null || joursEntre(r.firstLaunchAt, maintenant) < 1) return null;
  const depuis = joursEntre(r.lastCleanedAt ?? r.firstLaunchAt, maintenant);
  if (libre("nettoyage") && depuis >= NETTOYAGE_ANCIEN_J) return "nettoyage";
  if (libre("echauffement") && r.dailyWarmupDone !== jourDe(maintenant)) return "echauffement";
  return null;
}

/** Vraie une seule fois par version : ONYX dit d'où il vient, la page retient ce qu'elle a montré. */
export function vientDeChanger(currentVersion: string, previousVersion: string | null, lastSeenVersion: string | null): boolean {
  return Boolean(currentVersion) && previousVersion !== null && previousVersion !== currentVersion && lastSeenVersion !== currentVersion;
}

interface RetentionStore extends Retention {
  open: (now?: number) => Ouverture["evenement"];
  nudge: (rythme: NudgeRythme, inGame: boolean, now?: number) => NudgeId | null;
  dismissNudge: (id: NudgeId) => void;
  /** Rend vrai si ce nettoyage bat le plus gros d'avant. */
  cleaned: (bytes: number, now?: number) => boolean;
  warmup: (now?: number) => void;
  seenVersion: (version: string) => void;
  /** ONYX vient de changer de version. */
  updated: (version: string, offered?: BootId) => void;
  /** Une partie est en cours à cet instant. */
  played: (now?: number) => void;
  aimRecord: () => void;
}

export const useRetentionStore = create<RetentionStore>()(
  persist(
    (set, get) => ({
      ...VIDE,
      open: (now = Date.now()) => {
        const { etat, evenement } = ouvre(get(), now);
        set(etat);
        return evenement;
      },
      nudge: (rythme, inGame, now = Date.now()) => {
        const id = suggestion(get(), rythme, inGame, now);
        if (id) set({ lastNudgeAt: now });
        return id;
      },
      dismissNudge: (id) => set((s) => ({ dismissedNudges: s.dismissedNudges.includes(id) ? s.dismissedNudges : [...s.dismissedNudges, id] })),
      cleaned: (bytes, now = Date.now()) => {
        const { totalBytesCleaned, bestBytesCleaned } = get();
        set({ totalBytesCleaned: totalBytesCleaned + bytes, bestBytesCleaned: Math.max(bestBytesCleaned, bytes), lastCleanedAt: now });
        return bytes >= RECORD_MIN && bytes > bestBytesCleaned;
      },
      warmup: (now = Date.now()) => set({ dailyWarmupDone: jourDe(now) }),
      seenVersion: (lastSeenVersion) => set({ lastSeenVersion }),
      updated: (version, offered) =>
        set((s) => {
          if (s.lastCountedVersion === version) return s;
          const bootsOffered = offered && !s.bootsOffered.includes(offered) ? [...s.bootsOffered, offered] : s.bootsOffered;
          return { updatesInstalled: s.updatesInstalled + 1, lastCountedVersion: version, bootsOffered };
        }),
      played: (now = Date.now()) => {
        if (!get().playedAtNight && new Date(now).getHours() < 5) set({ playedAtNight: true });
      },
      aimRecord: () => set((s) => ({ aimRecords: s.aimRecords + 1 })),
    }),
    { name: "onyx-retention", version: 1 },
  ),
);
