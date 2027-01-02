import type { RecetteSon, Sons } from "./plugins";

export type NomSon = keyof Sons;
const NOMS: readonly NomSon[] = ["corps", "tete", "abattue", "rate"];

/** Un son entier, calculé d'avance : glissement de fréquence, attaque de 1 ms, chute régulière. */
export function synthetise(r: RecetteSon, taux: number): Float32Array<ArrayBuffer> {
  const n = Math.max(1, Math.round(r.duree * taux));
  const sortie = new Float32Array(n);
  let phase = 0;
  let lisse = 0;
  for (let i = 0; i < n; i++) {
    const p = i / n;
    const f = r.freq * (r.freqFin / r.freq) ** p;
    phase = (phase + f / taux) % 1;
    let v: number;
    if (r.onde === "sine") v = Math.sin(phase * Math.PI * 2);
    else if (r.onde === "triangle") v = 1 - 4 * Math.abs(phase - 0.5);
    else if (r.onde === "square") v = phase < 0.5 ? 0.6 : -0.6;
    else if (r.onde === "sawtooth") v = (phase * 2 - 1) * 0.7;
    else {
      // Bruit passé dans un filtre du premier ordre : la fréquence règle sa couleur.
      lisse += (1 - Math.exp((-2 * Math.PI * f) / taux)) * (Math.random() * 2 - 1 - lisse);
      v = lisse * 2;
    }
    const attaque = Math.min(1, i / (taux * 0.001));
    sortie[i] = v * attaque * (1 - p) ** 2 * r.volume;
  }
  return sortie;
}

export interface ReglageSons {
  recettes: Sons;
  /** 0 à 1. */
  volume: number;
  muet: boolean;
  actifs: Record<NomSon, boolean>;
}

/** Web Audio seulement : un AudioBuffer par son, prêt avant la partie. */
export class SonsVisee {
  private ctx: AudioContext | null = null;
  private sortie!: GainNode;
  private tampons = new Map<NomSon, AudioBuffer>();
  private reglage: ReglageSons;

  constructor(reglage: ReglageSons) {
    this.reglage = reglage;
  }

  /** À appeler depuis un clic : le navigateur refuse le son avant. */
  reveille() {
    if (!this.ctx) {
      this.ctx = new AudioContext({ latencyHint: "interactive" });
      this.sortie = this.ctx.createGain();
      this.sortie.connect(this.ctx.destination);
      this.prepare();
    }
    void this.ctx.resume();
  }

  regle(reglage: ReglageSons) {
    const change = reglage.recettes !== this.reglage.recettes;
    this.reglage = reglage;
    if (!this.ctx) return;
    if (change) this.prepare();
    else this.sortie.gain.value = reglage.muet ? 0 : reglage.volume;
  }

  private prepare() {
    const ctx = this.ctx!;
    this.sortie.gain.value = this.reglage.muet ? 0 : this.reglage.volume;
    for (const nom of NOMS) {
      const ondes = synthetise(this.reglage.recettes[nom], ctx.sampleRate);
      const tampon = ctx.createBuffer(1, ondes.length, ctx.sampleRate);
      tampon.copyToChannel(ondes, 0);
      this.tampons.set(nom, tampon);
    }
  }

  joue(nom: NomSon) {
    if (!this.ctx || this.reglage.muet || !this.reglage.actifs[nom]) return;
    const source = this.ctx.createBufferSource();
    source.buffer = this.tampons.get(nom) ?? null;
    source.connect(this.sortie);
    source.start();
  }

  ferme() {
    void this.ctx?.close();
    this.ctx = null;
    this.tampons.clear();
  }
}
