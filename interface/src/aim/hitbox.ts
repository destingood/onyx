/** Rayon contre formes simples, en nombres seuls : aucune allocation. Direction normée. Rend la distance, ou -1 si rien n'est touché devant. */

export function rayonSphere(ox: number, oy: number, oz: number, dx: number, dy: number, dz: number, cx: number, cy: number, cz: number, r: number): number {
  const lx = cx - ox;
  const ly = cy - oy;
  const lz = cz - oz;
  const b = lx * dx + ly * dy + lz * dz;
  const d = lx * lx + ly * ly + lz * lz - b * b;
  const r2 = r * r;
  if (d > r2) return -1;
  const h = Math.sqrt(r2 - d);
  if (b - h >= 0) return b - h;
  return b + h >= 0 ? b + h : -1;
}

/** Capsule verticale : cylindre de bas à haut, fermé par deux demi-sphères centrées à ses extrémités. */
export function rayonCapsule(ox: number, oy: number, oz: number, dx: number, dy: number, dz: number, cx: number, bas: number, haut: number, cz: number, r: number): number {
  let proche = -1;
  const lx = ox - cx;
  const lz = oz - cz;
  const a = dx * dx + dz * dz;
  if (a > 1e-12) {
    const b = lx * dx + lz * dz;
    const delta = b * b - a * (lx * lx + lz * lz - r * r);
    if (delta >= 0) {
      const t = (-b - Math.sqrt(delta)) / a;
      const y = oy + t * dy;
      if (t >= 0 && y >= bas && y <= haut) proche = t;
    }
  }
  for (let i = 0; i < 2; i++) {
    const t = rayonSphere(ox, oy, oz, dx, dy, dz, cx, i === 0 ? bas : haut, cz, r);
    if (t >= 0 && (proche < 0 || t < proche)) proche = t;
  }
  return proche;
}

export interface Boite {
  x0: number;
  y0: number;
  z0: number;
  x1: number;
  y1: number;
  z1: number;
}

export function rayonBoite(ox: number, oy: number, oz: number, dx: number, dy: number, dz: number, b: Boite): number {
  let entree = Number.NEGATIVE_INFINITY;
  let sortie = Number.POSITIVE_INFINITY;
  for (let axe = 0; axe < 3; axe++) {
    const o = axe === 0 ? ox : axe === 1 ? oy : oz;
    const d = axe === 0 ? dx : axe === 1 ? dy : dz;
    const min = axe === 0 ? b.x0 : axe === 1 ? b.y0 : b.z0;
    const max = axe === 0 ? b.x1 : axe === 1 ? b.y1 : b.z1;
    if (Math.abs(d) < 1e-12) {
      if (o < min || o > max) return -1;
      continue;
    }
    const t0 = (min - o) / d;
    const t1 = (max - o) / d;
    entree = Math.max(entree, Math.min(t0, t1));
    sortie = Math.min(sortie, Math.max(t0, t1));
  }
  if (sortie < 0 || entree > sortie) return -1;
  return entree >= 0 ? entree : sortie;
}

export const RIEN = 0;
export const CORPS = 1;
export const TETE = 2;
export type Zone = typeof RIEN | typeof CORPS | typeof TETE;
export interface Impact {
  zone: Zone;
  distance: number;
}

/** Mannequin debout, pieds en (x, pied, z), à l'échelle e (1 = 1,80 m) : tête sphérique, corps en capsule. */
export const MANNEQUIN = { tete: 0.13, yTete: 1.67, corps: 0.23, basCorps: 0.23, hautCorps: 1.27 } as const;

/** Écrit dans « sortie » la zone touchée la plus proche ; à distance égale, la tête gagne. */
export function rayonMannequin(ox: number, oy: number, oz: number, dx: number, dy: number, dz: number, x: number, pied: number, z: number, e: number, sortie: Impact): void {
  const m = MANNEQUIN;
  const tete = rayonSphere(ox, oy, oz, dx, dy, dz, x, pied + m.yTete * e, z, m.tete * e);
  const corps = rayonCapsule(ox, oy, oz, dx, dy, dz, x, pied + m.basCorps * e, pied + m.hautCorps * e, z, m.corps * e);
  if (tete >= 0 && (corps < 0 || tete <= corps)) {
    sortie.zone = TETE;
    sortie.distance = tete;
  } else if (corps >= 0) {
    sortie.zone = CORPS;
    sortie.distance = corps;
  } else {
    sortie.zone = RIEN;
    sortie.distance = -1;
  }
}
