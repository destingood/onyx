import type { Exercice, Cible } from "@/hooks/useEchauffement";
import type { Apercu, Courbe } from "@/lib/filtre";

export type Qualite = "haute" | "equilibree" | "eco";

/** Un tir dans l'arène, en pixels depuis son coin haut gauche. Rien : à côté. */
export interface Touche {
  px: number;
  py: number;
  id?: number;
  zone?: "tete" | "corps";
}

export interface Mesure {
  fps: number;
  ms: number;
  /** Moyenne du 1 % d'images les plus lentes, sur les dernières secondes. */
  low: number;
}

export interface Ambiance {
  /** Lumière principale, lumière de contre-jour, brouillard, néons. Toutes dans les tons d'ONYX. */
  cle: string;
  contre: string;
  brume: string;
  neon: string;
}

/** Ce que la scène 3D et sa version 2D reçoivent toutes les deux. */
export interface SceneProps {
  eveille: boolean;
  /** Mouvement réduit demandé dans Windows : plus de strafe, de respiration ni de parallaxe. */
  calme: boolean;
  strafe: boolean;
  ambiance: Ambiance;
  cibles: Cible[];
  exercice: Exercice | null;
  courbe: Courbe;
  apercu: Apercu;
  /** Part gauche laissée sans filtre, de 0 à 1. */
  partage: number;
  depuis: () => number;
  suis: (surCible: boolean, dt: number) => void;
  onTir: (t: Touche) => void;
  onPas: (pan: number, force: number) => void;
}

export const AMBIANCES: Record<string, Ambiance> = {
  defaut: { cle: "#fff1d6", contre: "#e3b75c", brume: "#131210", neon: "#e3b75c" },
  cs2: { cle: "#ffdca8", contre: "#d9a24a", brume: "#1a150e", neon: "#e8b04f" },
  valorant: { cle: "#eef2f5", contre: "#f2cf85", brume: "#121314", neon: "#f2cf85" },
  warzone: { cle: "#dcd8c6", contre: "#b08a45", brume: "#16160f", neon: "#c99b46" },
  apex: { cle: "#ffd0a6", contre: "#f0a65a", brume: "#19120d", neon: "#efb35f" },
  fortnite: { cle: "#ffffff", contre: "#f2cf85", brume: "#161513", neon: "#ffd98f" },
};
