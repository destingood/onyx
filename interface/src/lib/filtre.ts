/** Couleurs de l'arène. La courbe reprend ColorFilter.cs à l'identique ; vibrance, netteté et daltonisme n'existent que dans l'aperçu. */
export type Daltonisme = "aucun" | "protanopie" | "deuteranopie" | "tritanopie";

export interface Apercu {
  vibrance: number;
  nettete: number;
  daltonisme: Daltonisme;
}

export const APERCU_NEUTRE: Apercu = { vibrance: 0, nettete: 0, daltonisme: "aucun" };

/** ColorFilter renforce le contraste de 12 % quand « Contraste renforcé » est coché. */
const VIF = 1.12;

export interface Courbe {
  contraste: number;
  gamma: [number, number, number];
  gain: [number, number, number];
  dose: number;
}

export const COURBE_NEUTRE: Courbe = { contraste: 1, gamma: [1, 1, 1], gain: [1, 1, 1], dose: 0 };

export const courbeDe = (c: number[], intensite: number, vif: boolean): Courbe => ({
  contraste: (c[0] ?? 1) * (vif ? VIF : 1),
  gamma: [c[1] ?? 1, c[2] ?? 1, c[3] ?? 1],
  gain: [c[4] ?? 1, c[5] ?? 1, c[6] ?? 1],
  dose: intensite / 100,
});

const borne = (x: number) => Math.min(1, Math.max(0, x));

export function canal(x: number, c: Courbe, i: 0 | 1 | 2): number {
  const y = borne(Math.pow(borne((x - 0.5) * c.contraste + 0.5), 1 / c.gamma[i]) * c.gain[i]);
  return x + (y - x) * c.dose;
}

/** Table d'un canal pour feComponentTransfer : l'aperçu sans 3D applique la même courbe. */
export const table = (c: Courbe, i: 0 | 1 | 2): string => Array.from({ length: 33 }, (_, n) => canal(n / 32, c, i).toFixed(4)).join(" ");

/** Vision simulée, lignes R V B en lumière linéaire. Source : Machado, Oliveira et Fernandes, 2009, sévérité 1,0. */
const VISIONS: Record<Exclude<Daltonisme, "aucun">, number[]> = {
  protanopie: [0.152286, 1.052583, -0.204868, 0.114503, 0.786281, 0.099216, -0.003882, -0.048116, 1.051998],
  deuteranopie: [0.367322, 0.860646, -0.227968, 0.280085, 0.672501, 0.047413, -0.01182, 0.04294, 0.968881],
  tritanopie: [1.255528, -0.076749, -0.178779, -0.078411, 0.930809, 0.147602, 0.004733, 0.691367, 0.3039],
};
/** Où reporter ce que l'œil ne voit pas : vers le vert et le bleu, ou vers le rouge et le vert si c'est le bleu qui manque. */
const REPORT = [0, 0, 0, 0.7, 1, 0, 0.7, 0, 1];
const REPORT_BLEU = [1, 0, 0.7, 0, 1, 0.7, 0, 0, 0];
const IDENTITE = [1, 0, 0, 0, 1, 0, 0, 0, 1];

/** Correction complète en une matrice 3×3, ligne par ligne : couleur + report × (couleur − vision simulée). */
export function matriceDaltonisme(mode: Daltonisme): number[] {
  if (mode === "aucun") return IDENTITE;
  const vision = VISIONS[mode];
  const report = mode === "tritanopie" ? REPORT_BLEU : REPORT;
  return IDENTITE.map((v, k) => {
    const l = Math.floor(k / 3);
    const c = k % 3;
    let s = v;
    for (let m = 0; m < 3; m++) s += report[l * 3 + m]! * (IDENTITE[m * 3 + c]! - vision[m * 3 + c]!);
    return s;
  });
}
