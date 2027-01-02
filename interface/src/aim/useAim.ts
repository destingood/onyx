import { create } from "zustand";
import { persist } from "zustand/middleware";
import { MODES } from "@/data/modesVisee";
import { PLAYLISTS, SONS } from "@/data/packsVisee";
import { t } from "@/lib/langue";
import type { Viseur } from "@/lib/viseur";
import { type Profil, PROFIL_NEUF } from "./balistique";
import type { PaliersDe } from "./analyse";
import { nouvelId, type PackPose, useDonnees } from "./base";
import { paliersDuMode } from "./paliers";
import type { Hitmarker, Playlist, Sons, Theme } from "./plugins";
import type { NomSon } from "./sons";
import { ARENES, type AreneId, HITMARKER } from "./themes";
import type { Difficulte, Mode } from "./types";

export type Onglet = "jouer" | "playlists" | "psa" | "studio" | "stats" | "plugins" | "viseur" | "reglages" | "touches";
export type Geste = "tir" | "ads" | "pause" | "relance" | "muet";

export interface Reglages {
  arene: AreneId;
  perso: Theme;
  couleur: string;
  contour: boolean;
  volume: number;
  muet: boolean;
  sons: Record<NomSon, boolean>;
  depart: "compte" | "clic";
  /** 0 : autant que l'écran. */
  cap: number;
  brute: boolean;
  pleinEcran: boolean;
  /** Grossissement de la visée secondaire. */
  zoom: number;
  ips: boolean;
  serie: boolean;
  vie: boolean;
}

const REGLAGES: Reglages = {
  arene: "obsidian",
  perso: { nom: "Custom", murs: "#24211C", sol: "#171512", lignes: "#232019" },
  couleur: "#00E5FF",
  contour: false,
  volume: 0.5,
  muet: false,
  sons: { corps: true, tete: true, abattue: true, rate: true },
  depart: "compte",
  cap: 0,
  brute: true,
  pleinEcran: true,
  zoom: 1.25,
  ips: true,
  serie: true,
  vie: true,
};

/** « souris:0 » (bouton) ou un code de touche du navigateur (« KeyR »). */
export const TOUCHES: Record<Geste, string> = { tir: "souris:0", ads: "souris:2", pause: "Escape", relance: "KeyR", muet: "KeyM" };

const VISEUR: Viseur = { forme: 0, couleur: "#00FF7F", taille: 6, epaisseur: 2, ecart: 3, point: 2, opacite: 100, lisere: true };

export interface Session {
  mode: Mode;
  difficulte: Difficulte;
  duree: number;
  suite?: { playlist: Playlist; rang: number; suivi: string; faites: number };
}

interface Aim {
  profil: Profil;
  reglages: Reglages;
  touches: Record<Geste, string>;
  viseur: Viseur;
  favoris: string[];
  /** Dernière difficulté et durée choisies dans l'inspecteur. */
  difficulte: Difficulte;
  duree: number | null;
  /** Dernier réglage trouvé par « Trouve ta sensi ». */
  psa: { date: number; jeu: string; dpi: number; sens: number } | null;
  fovVertical: boolean;

  onglet: Onglet;
  choisi: string;
  brouillon: Mode | null;
  session: Session | null;

  va: (onglet: Onglet) => void;
  regle: (r: Partial<Reglages>) => void;
  etoile: (id: string) => void;
}

export const useAim = create<Aim>()(
  persist(
    (set) => ({
      profil: PROFIL_NEUF,
      reglages: REGLAGES,
      touches: TOUCHES,
      viseur: VISEUR,
      favoris: [],
      difficulte: "moyen",
      duree: null,
      psa: null,
      fovVertical: false,
      onglet: "jouer",
      choisi: MODES[0]!.id,
      brouillon: null,
      session: null,
      va: (onglet) => set({ onglet }),
      regle: (r) => set((s) => ({ reglages: { ...s.reglages, ...r } })),
      etoile: (id) => set((s) => ({ favoris: s.favoris.includes(id) ? s.favoris.filter((f) => f !== id) : [...s.favoris, id] })),
    }),
    {
      name: "onyx-visee",
      version: 1,
      partialize: ({ profil, reglages, touches, viseur, favoris, difficulte, duree, psa, fovVertical, choisi }) => ({ profil, reglages, touches, viseur, favoris, difficulte, duree, psa, fovVertical, choisi }),
      // Un réglage ajouté plus tard prend sa valeur neuve chez qui a déjà des réglages gardés.
      merge: (garde, neuf) => {
        const g = (garde ?? {}) as Partial<Aim>;
        return { ...neuf, ...g, reglages: { ...neuf.reglages, ...g.reglages, sons: { ...neuf.reglages.sons, ...g.reglages?.sons } }, touches: { ...neuf.touches, ...g.touches }, profil: { ...neuf.profil, ...g.profil } };
      },
    },
  ),
);

/** Tous les modes jouables : ceux d'ONYX, ceux du joueur, ceux des packs allumés. */
export const tousLesModes = (persos: readonly Mode[], packs: readonly PackPose[]): Mode[] => {
  const vus = new Set<string>();
  return [...MODES, ...persos, ...packs.filter((p) => p.actif).flatMap((p) => p.pack.modes ?? [])].filter((m) => !vus.has(m.id) && vus.add(m.id));
};
export const toutesLesPlaylists = (persos: readonly Playlist[], packs: readonly PackPose[]): Playlist[] => [...PLAYLISTS, ...persos, ...packs.filter((p) => p.actif).flatMap((p) => p.pack.playlists ?? [])];

export function modeDe(id: string): Mode | undefined {
  const { modes, packs } = useDonnees.getState();
  return MODES.find((m) => m.id === id) ?? modes.find((m) => m.id === id) ?? packs.flatMap((p) => p.pack.modes ?? []).find((m) => m.id === id);
}

const duPack = <C extends "sons" | "hitmarker" | "theme">(packs: readonly PackPose[], champ: C) => packs.find((p) => p.actif && p.pack[champ])?.pack[champ];

export const sonsActifs = (packs: readonly PackPose[]): Sons => duPack(packs, "sons") ?? SONS;
export const hitmarkerActif = (packs: readonly PackPose[]): Hitmarker => duPack(packs, "hitmarker") ?? HITMARKER;
export const themeActif = (r: Reglages, packs: readonly PackPose[]): Theme => duPack(packs, "theme") ?? (r.arene === "perso" ? r.perso : ARENES[r.arene]);

export function nomTouche(code: string): string {
  if (code.startsWith("souris:")) return [t("Clic gauche"), t("Clic molette"), t("Clic droit"), t("Souris 4"), t("Souris 5")][Number(code.slice(7))] ?? code;
  return code.replace(/^Key|^Digit/, "").replace("Escape", t("Échap")).replace("Space", t("Espace"));
}

export const lance = (mode: Mode, difficulte: Difficulte, duree: number) => useAim.setState({ session: { mode, difficulte, duree } });

/** Une étape dont le mode a été supprimé est sautée. Rend faux si rien n'est jouable. */
export function lanceSuite(playlist: Playlist): boolean {
  const etapes = playlist.etapes.filter((e) => modeDe(e.mode));
  const premiere = etapes[0];
  if (!premiere) return false;
  useAim.setState({ session: { mode: modeDe(premiere.mode)!, difficulte: premiere.difficulte, duree: premiere.secondes, suite: { playlist: { ...playlist, etapes }, rang: 0, suivi: nouvelId("suivi"), faites: 0 } } });
  return true;
}

export const paliersDe: PaliersDe = (id, difficulte) => {
  const m = modeDe(id);
  return m ? paliersDuMode(m, difficulte) : null;
};
