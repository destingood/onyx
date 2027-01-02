/** Premier geste vers une cible : s'arrête-t-il avant, dessus ou après ? Angles en degrés. */
export type ArretGeste = "avant" | "dessus" | "apres" | "ignore";

/** avance : chemin parcouru en direction de la cible. Un geste plus court que deux rayons + 1° ne dit rien. */
export function classeGeste(avance: number, distance: number, rayon: number): ArretGeste {
  if (distance < rayon * 2 + 1) return "ignore";
  if (avance > distance + rayon) return "apres";
  if (avance < distance - rayon) return "avant";
  return "dessus";
}

const VITESSE_DEPART = 25;
const PART_ARRET = 0.18;

/**
 * Suit la vue depuis l'apparition d'une cible et repère la fin du premier geste : la vitesse a dépassé 25°/s, puis retombe sous 18 % de son pic.
 * Un seul objet par partie, remis à zéro à chaque cible.
 */
export class SuiviGeste {
  lacet0 = 0;
  tangage0 = 0;
  chemin = 0;
  fini = true;
  private x = 0;
  private y = 0;
  private vitesse = 0;
  private pic = 0;

  commence(lacet: number, tangage: number) {
    this.lacet0 = this.x = lacet;
    this.tangage0 = this.y = tangage;
    this.chemin = this.vitesse = this.pic = 0;
    this.fini = false;
  }

  /** Vrai à l'instant où le premier geste s'arrête. */
  avance(lacet: number, tangage: number, dt: number): boolean {
    const pas = Math.hypot((lacet - this.x) * Math.cos((tangage * Math.PI) / 180), tangage - this.y);
    this.x = lacet;
    this.y = tangage;
    this.chemin += pas;
    if (this.fini || dt <= 0) return false;
    // Lissage sur 15 ms : une souris à 1000 Hz n'envoie pas le même nombre de points à chaque image.
    this.vitesse += (pas / dt - this.vitesse) * Math.min(1, dt / 0.015);
    if (this.vitesse > this.pic) this.pic = this.vitesse;
    if (this.pic > VITESSE_DEPART && this.vitesse < this.pic * PART_ARRET) {
      this.fini = true;
      return true;
    }
    return false;
  }

  /** Le tir clôt aussi le premier geste. */
  tir(): boolean {
    if (this.fini || this.pic <= VITESSE_DEPART) return false;
    this.fini = true;
    return true;
  }

  classe(cibleLacet: number, cibleTangage: number, rayon: number): ArretGeste {
    const c = Math.cos((this.tangage0 * Math.PI) / 180);
    const tx = (cibleLacet - this.lacet0) * c;
    const ty = cibleTangage - this.tangage0;
    const distance = Math.hypot(tx, ty);
    if (distance < 1e-6) return "ignore";
    const avance = ((this.x - this.lacet0) * c * tx + (this.y - this.tangage0) * ty) / distance;
    return classeGeste(avance, distance, rayon);
  }
}
