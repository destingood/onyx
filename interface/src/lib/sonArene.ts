/** Sons de l'arène, fabriqués sur place. Ils ne touchent ni au son du PC ni à celui des jeux. */
export type ProfilSon = "neutre" | "pas" | "nuit";

const REGLAGES: Record<ProfilSon, { graves: number; aigus: number }> = {
  neutre: { graves: 0, aigus: 0 },
  pas: { graves: -6, aigus: 6 },
  nuit: { graves: -12, aigus: 0 },
};

export class SonArene {
  private ctx: AudioContext | null = null;
  private graves!: BiquadFilterNode;
  private aigus!: BiquadFilterNode;
  private bruit!: AudioBuffer;
  private profil: ProfilSon = "neutre";
  private boost = 0;

  /** À appeler depuis un clic : le navigateur refuse le son avant. */
  reveille() {
    if (!this.ctx) {
      const c = new AudioContext();
      this.ctx = c;
      const volume = c.createGain();
      volume.gain.value = 0.35;
      this.graves = new BiquadFilterNode(c, { type: "lowshelf", frequency: 220 });
      this.aigus = new BiquadFilterNode(c, { type: "highshelf", frequency: 2400 });
      this.graves.connect(this.aigus).connect(volume).connect(c.destination);
      this.bruit = c.createBuffer(1, c.sampleRate * 0.2, c.sampleRate);
      const d = this.bruit.getChannelData(0);
      for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1;
      this.regle(this.profil, this.boost);
    }
    void this.ctx.resume();
  }

  regle(profil: ProfilSon, boost: number) {
    this.profil = profil;
    this.boost = boost;
    if (!this.ctx) return;
    this.graves.gain.value = REGLAGES[profil].graves;
    this.aigus.gain.value = REGLAGES[profil].aigus + boost;
  }

  dort() {
    void this.ctx?.suspend();
  }

  ferme() {
    void this.ctx?.close();
    this.ctx = null;
  }

  private souffle(frequence: number, duree: number, force: number, pan: number) {
    const c = this.ctx;
    if (!c || c.state !== "running") return;
    const source = new AudioBufferSourceNode(c, { buffer: this.bruit });
    const filtre = new BiquadFilterNode(c, { type: "bandpass", frequency: frequence, Q: 0.9 });
    const gain = new GainNode(c, { gain: force });
    gain.gain.exponentialRampToValueAtTime(0.001, c.currentTime + duree);
    source.connect(filtre).connect(gain).connect(new StereoPannerNode(c, { pan })).connect(this.graves);
    source.start();
    source.stop(c.currentTime + duree);
  }

  tir() {
    this.souffle(900, 0.09, 0.9, 0);
  }

  pas(pan: number, force: number) {
    this.souffle(260, 0.11, 1.6 * force, pan);
    this.souffle(3200, 0.05, 0.35 * force, pan);
  }

  touche(pan: number) {
    const c = this.ctx;
    if (!c || c.state !== "running") return;
    const o = new OscillatorNode(c, { type: "triangle", frequency: 1180 });
    const gain = new GainNode(c, { gain: 0.5 });
    gain.gain.exponentialRampToValueAtTime(0.001, c.currentTime + 0.14);
    o.connect(gain).connect(new StereoPannerNode(c, { pan })).connect(this.aigus);
    o.start();
    o.stop(c.currentTime + 0.15);
  }
}
