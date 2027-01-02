/** Sensibilité et champ de vision. Seule source de ces calculs ; les yaw sont ceux de src/Sensibilite.cs (égalité vérifiée par le banc). */

/** Comment un jeu note son FOV. « libre » : aucune source vérifiée, l'angle est saisi en horizontal 16:9. */
export type NotationFov = "h169" | "h43" | "vertical" | "apex" | "libre";

export interface Jeu {
  nom: string;
  /** Degrés tournés par point de souris, à sensibilité 1. */
  yaw: number;
  decimales: number;
  notation: NotationFov;
  fov: readonly [min: number, max: number, defaut: number];
}

const libre = { notation: "libre", fov: [60, 130, 103] } as const;

export const JEUX: readonly Jeu[] = [
  { nom: "Counter-Strike 2", yaw: 0.022, decimales: 2, notation: "h43", fov: [90, 90, 90] },
  { nom: "Valorant", yaw: 0.07, decimales: 3, notation: "h169", fov: [103, 103, 103] },
  { nom: "Fortnite", yaw: 0.005555, decimales: 1, notation: "h169", fov: [80, 80, 80] },
  { nom: "Apex Legends", yaw: 0.022, decimales: 2, notation: "apex", fov: [70, 110, 110] },
  { nom: "Call of Duty", yaw: 0.0066, decimales: 2, notation: "h169", fov: [60, 120, 100] },
  { nom: "Overwatch 2", yaw: 0.0066, decimales: 2, notation: "h169", fov: [80, 103, 103] },
  { nom: "Rainbow Six Siege", yaw: 0.00572958, decimales: 0, notation: "vertical", fov: [60, 90, 74] },
  { nom: "Marvel Rivals", yaw: 0.0175, decimales: 2, notation: "h169", fov: [103, 103, 103] },
  { nom: "The Finals", yaw: 0.001, decimales: 1, ...libre },
  { nom: "Deadlock", yaw: 0.044, decimales: 2, ...libre },
  { nom: "Escape from Tarkov", yaw: 0.125, decimales: 2, ...libre },
  { nom: "Rust (FOV 75)", yaw: 0.1125, decimales: 2, ...libre },
  { nom: "Rust (FOV 90)", yaw: 0.135, decimales: 2, ...libre },
  { nom: "Destiny 2", yaw: 0.0066, decimales: 0, ...libre },
  { nom: "Titanfall 2", yaw: 0.022, decimales: 2, ...libre },
  { nom: "DOOM Eternal", yaw: 0.022, decimales: 2, ...libre },
  { nom: "Quake Champions", yaw: 0.022, decimales: 2, ...libre },
  { nom: "Team Fortress 2", yaw: 0.022, decimales: 2, notation: "h43", fov: [75, 90, 90] },
  { nom: "Left 4 Dead 2", yaw: 0.022, decimales: 2, ...libre },
  { nom: "Garry's Mod", yaw: 0.022, decimales: 2, ...libre },
];

/** Les jeux du tableau d'équivalence. Warzone partage la sensibilité de Call of Duty. */
export const EQUIVALENCES = ["Valorant", "Counter-Strike 2", "Overwatch 2", "Apex Legends", "Call of Duty", "Fortnite", "Rainbow Six Siege"] as const;

export const jeuDe = (nom: string): Jeu => JEUX.find((j) => j.nom === nom) ?? JEUX[1]!;

export type RatioId = "16:9" | "16:10" | "4:3" | "21:9";
/** 21:9 : 2560 × 1080, soit 64/27. */
export const RATIOS: Record<RatioId, number> = { "16:9": 16 / 9, "16:10": 1.6, "4:3": 4 / 3, "21:9": 64 / 27 };

const CM_PAR_POUCE = 2.54;
const rad = Math.PI / 180;

export const cmPar360 = (dpi: number, sens: number, yaw: number): number => (360 / (dpi * sens * yaw)) * CM_PAR_POUCE;
export const sensPour = (cm: number, dpi: number, yaw: number): number => (360 * CM_PAR_POUCE) / (cm * dpi * yaw);
export const eDpi = (dpi: number, sens: number): number => dpi * sens;
export const convertit = (sens: number, yawDepart: number, yawArrivee: number): number => (sens * yawDepart) / yawArrivee;

/** Degrés tournés pour un point de souris. */
export const degresParPoint = (sens: number, yaw: number): number => sens * yaw;

export const fovVertical = (horizontal: number, ratio: number): number => (2 * Math.atan(Math.tan((horizontal * rad) / 2) / ratio)) / rad;
export const fovHorizontal = (vertical: number, ratio: number): number => (2 * Math.atan(Math.tan((vertical * rad) / 2) * ratio)) / rad;

/** Champ réellement affiché : le vertical du jeu ne change pas, l'horizontal suit le ratio de l'image rendue. */
export function fovDuJeu(jeu: Pick<Jeu, "notation">, reglage: number, ratio: number): { h: number; v: number } {
  let v: number;
  if (jeu.notation === "vertical") v = reglage;
  else if (jeu.notation === "h43") v = fovVertical(reglage, 4 / 3);
  else if (jeu.notation === "apex") v = fovVertical(70 * (1 + ((reglage - 70) / 40) * 0.55), 4 / 3);
  else v = fovVertical(reglage, 16 / 9);
  return { h: fovHorizontal(v, ratio), v };
}

export interface Profil {
  jeu: string;
  dpi: number;
  sens: number;
  fov: number;
  ratio: RatioId;
}

export const PROFIL_NEUF: Profil = { jeu: "Valorant", dpi: 800, sens: 0.35, fov: 103, ratio: "16:9" };

export function resumeProfil(p: Profil) {
  const jeu = jeuDe(p.jeu);
  const fov = fovDuJeu(jeu, p.fov, RATIOS[p.ratio]);
  return { jeu, cm: cmPar360(p.dpi, p.sens, jeu.yaw), edpi: eDpi(p.dpi, p.sens), h: fov.h, v: fov.v, parPoint: degresParPoint(p.sens, jeu.yaw) };
}
