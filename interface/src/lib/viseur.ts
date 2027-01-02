/** Le viseur d'ONYX, lu et écrit dans le même code que la fenêtre « Viseur » (src/CodeViseur.cs). */
export interface Viseur {
  /** 0 croix, 1 croix et point, 2 point, 3 cercle, 4 cercle et point. */
  forme: number;
  couleur: string;
  taille: number;
  epaisseur: number;
  ecart: number;
  point: number;
  opacite: number;
  lisere: boolean;
}

export const BORNES = { taille: [1, 40], epaisseur: [1, 8], ecart: [0, 30], point: [0, 12], opacite: [10, 100] } as const;

export function lisViseur(code: string): Viseur {
  const p = code.split("-");
  const n = (i: number) => Number(p[i]);
  return { forme: n(2), couleur: `#${p[3]}`, taille: n(4), epaisseur: n(5), ecart: n(6), point: n(7), opacite: n(8), lisere: p[9] === "1" };
}

export const ecrisViseur = (v: Viseur): string =>
  ["ONYX", "V1", v.forme, v.couleur.slice(1).toUpperCase(), v.taille, v.epaisseur, v.ecart, v.point, v.opacite, v.lisere ? 1 : 0].join("-");
