/** Méthode PSA (Perfect Sensitivity Approximation) : sept comparaisons basse / haute, de plus en plus serrées. */
export const ECARTS_PSA = [0.5, 0.5, 0.4, 0.3, 0.2, 0.1, 0.05] as const;
export const MANCHES_PSA = ECARTS_PSA.length;

export type Cote = "basse" | "haute";

export interface EtatPsa {
  depart: number;
  base: number;
  choix: Cote[];
}

export const debutPsa = (sens: number): EtatPsa => ({ depart: sens, base: sens, choix: [] });
export const finiePsa = (e: EtatPsa): boolean => e.choix.length >= MANCHES_PSA;

/** Les deux sensibilités de la manche en cours. Rien n'est arrondi : l'arrondi ne sert qu'à l'affichage. */
export function candidats(e: EtatPsa): Record<Cote, number> {
  const ecart = ECARTS_PSA[Math.min(e.choix.length, MANCHES_PSA - 1)]!;
  return { basse: e.base * (1 - ecart), haute: e.base * (1 + ecart) };
}

export function choisis(e: EtatPsa, cote: Cote): EtatPsa {
  if (finiePsa(e)) return e;
  return { ...e, base: (e.base + candidats(e)[cote]) / 2, choix: [...e.choix, cote] };
}

export function reviens(e: EtatPsa): EtatPsa {
  return e.choix.slice(0, -1).reduce<EtatPsa>((s, c) => choisis(s, c), debutPsa(e.depart));
}

/** Ce que mesure un essai : tir (flick) puis suivi. En pour cent ; null quand rien n'a pu être mesuré. */
export interface MesurePsa {
  precision: number;
  suivi: number;
  depassement: number | null;
}

/** Note d'un essai, 0 à 100 : précision 45 %, temps sur la cible 35 %, absence de dépassement 20 %. */
export const notePsa = (m: MesurePsa): number => m.precision * 0.45 + m.suivi * 0.35 + (100 - (m.depassement ?? 50)) * 0.2;

/** « serre » : moins de 3 points d'écart, la mesure ne tranche pas et le ressenti décide. */
export function compare(basse: MesurePsa, haute: MesurePsa): { meilleur: Cote; ecart: number; serre: boolean } {
  const d = notePsa(haute) - notePsa(basse);
  return { meilleur: d > 0 ? "haute" : "basse", ecart: Math.abs(d), serre: Math.abs(d) < 3 };
}
