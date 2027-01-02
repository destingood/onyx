import type { Categorie, Difficulte, Mode, Paliers, Partie } from "./types";
import { JoueurSimule } from "./joueurSimule";
import { PORTEE_IMPACT, regle, Simulation } from "./simulation";

export const RANGS = ["Bronze", "Argent", "Or", "Platine", "Diamant", "Onyx"] as const;
/** -1 : pas encore classé. */
export type Rang = -1 | 0 | 1 | 2 | 3 | 4 | 5;

export const parMinute = (score: number, secondes: number): number => (secondes > 0 ? (score * 60) / secondes : 0);

export function rangDe(score: number, secondes: number, paliers: Paliers): Rang {
  const s = parMinute(score, secondes);
  let r = -1;
  for (const p of paliers) if (s >= p) r++;
  return r as Rang;
}

/** Chemin vers le palier suivant : points à atteindre pour cette durée, et part déjà parcourue. */
export function prochainPalier(score: number, secondes: number, paliers: Paliers): { rang: Rang; suivant: Rang | null; cible: number; part: number } {
  const rang = rangDe(score, secondes, paliers);
  const s = parMinute(score, secondes);
  if (rang === 5) return { rang, suivant: null, cible: Math.round((paliers[5] * secondes) / 60), part: 1 };
  const suite: readonly number[] = paliers;
  const bas = suite[rang] ?? 0;
  const haut = suite[rang + 1]!;
  return { rang, suivant: (rang + 1) as Rang, cible: Math.ceil((haut * secondes) / 60), part: haut > bas ? Math.max(0, Math.min(1, (s - bas) / (haut - bas))) : 0 };
}

/** 0 à 100 d'après les paliers : Bronze atteint = 17, Onyx atteint = 100. */
export function noteSur100(score: number, secondes: number, paliers: Paliers): number {
  const p = prochainPalier(score, secondes, paliers);
  return Math.round(Math.min(100, ((p.rang + 1 + (p.suivant === null ? 0 : p.part)) * 100) / 6));
}

/** Niveau du joueur simulé qui atteint tout juste chaque palier. */
const NIVEAUX_PALIERS = [0.05, 0.25, 0.45, 0.65, 0.82, 0.97] as const;

const PART_MIN = [0.1, 0.22, 0.37, 0.55, 0.77, 1] as const;

/** Paliers d'un mode, d'après des parties simulées. Ils ne viennent pas d'autres joueurs : l'interface le dit. */
export function calibre(mode: Mode, difficulte: Difficulte, parties = 2): Paliers {
  const m = regle(mode, difficulte, 30);
  const notes = NIVEAUX_PALIERS.map((niveau, n) => {
    let somme = 0;
    for (let i = 0; i < parties; i++) {
      const sim = new Simulation(m, 1000 + n * 97 + i * 13);
      const joueur = new JoueurSimule(niveau, 77 + n * 31 + i * 7);
      while (!sim.fini) joueur.joue(sim, 1 / 120);
      somme += parMinute(sim.score, sim.temps);
    }
    return somme / parties;
  });
  // Le hasard peut inverser deux niveaux voisins : chaque palier dépasse le précédent d'au moins 4 %. Et un seul tir heureux ne donne pas Platine.
  const haut = Math.max(...notes);
  let bas = 0;
  return notes.map((n, i) => {
    bas = Math.max(Math.round(Math.max(n, haut * PART_MIN[i]!) / 10) * 10, Math.ceil((bas * 1.04 + 10) / 10) * 10);
    return bas;
  }) as unknown as Paliers;
}

export interface Impact2D {
  x: number;
  y: number;
  bon: boolean;
}

/** Écarts au centre, en rayons de cible : x positif à droite, y positif vers le haut. */
export function lisImpacts(base64: string): Impact2D[] {
  let brut: string;
  try {
    brut = atob(base64);
  } catch {
    return [];
  }
  const points: Impact2D[] = [];
  const valeur = (i: number) => (brut.charCodeAt(i) / 254) * 2 * PORTEE_IMPACT - PORTEE_IMPACT;
  for (let i = 0; i + 2 < brut.length; i += 3) points.push({ x: valeur(i), y: valeur(i + 1), bon: brut.charCodeAt(i + 2) === 1 });
  return points;
}

export interface Biais {
  x: number;
  y: number;
  nombre: number;
  sens: "droite" | "gauche" | "haut" | "bas" | null;
}

/** Décalage moyen. Un sens n'est nommé qu'à partir de 12 tirs et d'un quart de rayon. */
export function biais(points: readonly Impact2D[]): Biais {
  const n = points.length;
  const x = n ? points.reduce((s, p) => s + p.x, 0) / n : 0;
  const y = n ? points.reduce((s, p) => s + p.y, 0) / n : 0;
  const net = n >= 12 && Math.max(Math.abs(x), Math.abs(y)) > 0.25;
  const sens = !net ? null : Math.abs(x) >= Math.abs(y) ? (x > 0 ? "droite" : "gauche") : y > 0 ? "haut" : "bas";
  return { x, y, nombre: n, sens };
}

export type Defaut = "aucune-donnee" | "depasse" | "court" | "devant" | "derriere" | "droite" | "gauche" | "haut" | "bas" | "imprecis" | "aucun";

/** Le défaut qui pèse le plus dans cette partie. Un écart faible n'en est pas un. */
export function defaut(p: Pick<Partie, "depasse" | "court" | "precision" | "impacts" | "tirs">, suivi: boolean): Defaut {
  if (p.tirs < 12) return "aucune-donnee";
  const d = p.depasse ?? 0;
  const c = p.court ?? 0;
  const seuil = suivi ? 15 : 30;
  if (Math.max(d, c) >= seuil && Math.abs(d - c) >= 8) return d > c ? (suivi ? "devant" : "depasse") : suivi ? "derriere" : "court";
  const b = biais(lisImpacts(p.impacts));
  if (b.sens) return b.sens;
  return p.precision < 65 ? "imprecis" : "aucun";
}

export const AXES: readonly Categorie[] = ["clics", "suivi", "changement", "reaction", "decalages", "precision"];
export type NotesAxes = Record<Categorie, number | null>;
export type PaliersDe = (modeId: string, difficulte: Difficulte) => Paliers | null;

const JOUR = 86_400_000;
/** À note égale, une difficulté plus haute vaut plus. */
const POIDS: Record<Difficulte, number> = { facile: 0.8, moyen: 1, difficile: 1.1, cauchemar: 1.2 };

/** Moyenne, par axe, de la meilleure partie de chaque mode depuis « jours » jours. Axe non joué : null, pas zéro. */
export function notesAxes(parties: readonly Partie[], paliersDe: PaliersDe, maintenant: number, jours = 30): NotesAxes {
  const meilleures = new Map<string, { axe: Categorie; note: number }>();
  for (const p of parties) {
    if (!p.complete || p.date < maintenant - jours * JOUR) continue;
    const paliers = paliersDe(p.modeId, p.difficulte);
    if (!paliers) continue;
    const note = Math.min(100, noteSur100(p.score, p.secondes, paliers) * POIDS[p.difficulte]);
    const avant = meilleures.get(p.modeId);
    if (!avant || note > avant.note) meilleures.set(p.modeId, { axe: p.categorie, note });
  }
  const notes = {} as NotesAxes;
  for (const axe of AXES) {
    const n = [...meilleures.values()].filter((m) => m.axe === axe).map((m) => m.note);
    notes[axe] = n.length ? Math.round(n.reduce((a, b) => a + b, 0) / n.length) : null;
  }
  return notes;
}

/** L'axe à travailler et le point fort. Il faut au moins deux axes joués pour comparer. */
export function faibleEtFort(notes: NotesAxes): { faible: Categorie; fort: Categorie } | null {
  const joues = AXES.filter((a) => notes[a] !== null).sort((a, b) => notes[a]! - notes[b]!);
  return joues.length < 2 ? null : { faible: joues[0]!, fort: joues[joues.length - 1]! };
}

/** Meilleure partie complète d'un mode à cette difficulté et pour cette durée ; les durées ne se mélangent pas. */
export function record(parties: readonly Partie[], modeId: string, difficulte: Difficulte, duree: number): Partie | null {
  let mieux: Partie | null = null;
  for (const p of parties) if (p.complete && p.modeId === modeId && p.difficulte === difficulte && p.duree === duree && (!mieux || p.score > mieux.score)) mieux = p;
  return mieux;
}

export const jourDe = (date: number): string => {
  const d = new Date(date);
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
};

/** Jours d'affilée avec au moins une partie. Aujourd'hui pas encore joué ne casse pas la série. */
export function serieJours(parties: readonly Partie[], maintenant: number): number {
  const jours = new Set(parties.map((p) => jourDe(p.date)));
  const d = new Date(maintenant);
  d.setHours(12, 0, 0, 0);
  if (!jours.has(jourDe(d.getTime()))) d.setDate(d.getDate() - 1);
  let n = 0;
  while (jours.has(jourDe(d.getTime()))) {
    n++;
    d.setDate(d.getDate() - 1);
  }
  return n;
}

export const secondesDuJour = (parties: readonly Partie[], maintenant: number): number =>
  parties.reduce((s, p) => (jourDe(p.date) === jourDe(maintenant) ? s + p.secondes : s), 0);
