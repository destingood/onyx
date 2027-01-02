/** Règles du mini-échauffement. Coordonnées de 0 à 1 dans la zone de jeu, temps en millisecondes. */
export const CIBLES = 10;
export const DUREE_MS = 15_000;
/** Rayon de la cible, en part de la hauteur. */
export const RAYON = 0.085;
const MARGE = 0.14;

export interface Cible {
  x: number;
  y: number;
}
export interface Drill {
  phase: "pret" | "joue" | "pause" | "fini";
  cible: Cible | null;
  /** Temps de jeu écoulé, pauses exclues. */
  ecoule: number;
  /** Moment où la cible en cours est apparue. */
  depuis: number;
  temps: readonly number[];
  rates: number;
}

export const NEUF: Drill = { phase: "pret", cible: null, ecoule: 0, depuis: 0, temps: [], rates: 0 };

const place = (des: () => number): Cible => ({ x: MARGE / 2 + des() * (1 - MARGE), y: MARGE + des() * (1 - 2 * MARGE) });

export function commence(des: () => number = Math.random): Drill {
  return { ...NEUF, phase: "joue", cible: place(des) };
}

export function avance(d: Drill, ms: number): Drill {
  if (d.phase !== "joue") return d;
  const ecoule = d.ecoule + Math.max(0, ms);
  return ecoule >= DUREE_MS ? { ...d, ecoule: DUREE_MS, phase: "fini", cible: null } : { ...d, ecoule };
}

/** `ratio` : largeur sur hauteur de la zone, pour que la cible reste ronde. */
export function tire(d: Drill, x: number, y: number, des: () => number = Math.random, ratio = 1): Drill {
  if (d.phase !== "joue" || !d.cible) return d;
  if (Math.hypot((x - d.cible.x) * ratio, y - d.cible.y) > RAYON) return { ...d, rates: d.rates + 1 };
  const temps = [...d.temps, d.ecoule - d.depuis];
  if (temps.length >= CIBLES) return { ...d, temps, phase: "fini", cible: null };
  return { ...d, temps, depuis: d.ecoule, cible: place(des) };
}

export const suspend = (d: Drill): Drill => (d.phase === "joue" ? { ...d, phase: "pause" } : d);
export const reprend = (d: Drill): Drill => (d.phase === "pause" ? { ...d, phase: "joue" } : d);
/** Le téléchargement est fini : la partie s'arrête, le résultat obtenu reste. */
export const arrete = (d: Drill): Drill => (d.phase === "joue" || d.phase === "pause" ? { ...d, phase: "fini", cible: null } : d);

export function moyenne(d: Drill): number | null {
  return d.temps.length === 0 ? null : Math.round(d.temps.reduce((a, b) => a + b, 0) / d.temps.length);
}
