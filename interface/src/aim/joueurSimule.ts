import { Hasard, type Simulation } from "./simulation";

/**
 * Un joueur simulé, du débutant (0) à l'expert (1) : il réagit, fait un grand geste imprécis, corrige, tire. Il sert à vérifier que chaque mode se joue,
 * à caler les paliers et à animer les aperçus. Il ne représente aucun joueur réel, et l'interface le dit.
 */
export class JoueurSimule {
  private readonly hasard: Hasard;
  private etat: "regarde" | "bouge" | "verifie" = "regarde";
  private cible = -1;
  private numero = -1;
  private reste = 0;
  private duree = 0;
  private fait = 0;
  private versL = 0;
  private versT = 0;
  private derive = 0;
  private deriveT = 0;

  constructor(
    private readonly niveau: number,
    graine: number,
  ) {
    this.hasard = new Hasard(graine);
  }

  private gauss(): number {
    return (this.hasard.tire() + this.hasard.tire() + this.hasard.tire() - 1.5) * 2;
  }

  joue(sim: Simulation, dt: number) {
    if (sim.mode.tir === "maintenu") this.suit(sim, dt);
    else this.clique(sim, dt);
    sim.avance(dt);
  }

  private delai(): number {
    return 0.34 - 0.17 * this.niveau + this.hasard.tire() * 0.06;
  }

  private clique(sim: Simulation, dt: number) {
    const c = sim.cibles[this.cible];
    if (!c?.active || !c.visible || c.numero !== this.numero) {
      const n = sim.plusProche();
      if (n < 0) {
        this.cible = -1;
        this.etat = "regarde";
        this.attend(sim, dt);
        return;
      }
      const surgit = this.cible < 0 || sim.mode.nombre === 1;
      this.cible = n;
      this.numero = sim.cibles[n]!.numero;
      this.etat = "regarde";
      // Plusieurs cibles déjà visibles : la suivante est repérée d'avance, l'enchaînement est plus court.
      this.reste = surgit ? this.delai() : this.delai() * 0.35;
      return;
    }
    // L'œil suit une cible qui bouge, d'autant mieux que le joueur est bon.
    if (this.etat !== "regarde") sim.tourne((c.vx / c.distance) * DEG * dt * (0.6 + 0.39 * this.niveau), (c.vy / c.distance) * DEG * dt * (0.6 + 0.39 * this.niveau));
    if (this.etat === "regarde") {
      this.reste -= dt;
      if (this.reste <= 0) this.lance(sim);
      return;
    }
    if (this.etat === "bouge") {
      const avant = this.fait;
      this.fait = Math.min(1, this.fait + dt / this.duree);
      const pas = lisse(this.fait) - lisse(avant);
      sim.tourne(this.versL * pas, this.versT * pas);
      if (this.fait >= 1) {
        this.etat = "verifie";
        this.reste = 0.09 - 0.06 * this.niveau;
      }
      return;
    }
    this.reste -= dt;
    if (this.reste > 0) return;
    const r = sim.vise();
    const bonne = r.cible >= 0 && (!sim.mode.teteSeule || r.zone === 2);
    // Un joueur pressé tire parfois sans être dessus.
    if (bonne || this.hasard.tire() < 0.3 - 0.24 * this.niveau) {
      sim.appuie();
      sim.relache();
    }
    if (sim.cibles[this.cible]?.active) this.lance(sim);
  }

  /** Rien en vue : le viseur attend là où une tête va sortir. Seul « Prefire d'angle » dit d'avance quel angle. */
  private attend(sim: Simulation, dt: number) {
    if (sim.murs.length === 0) return;
    const cachee = sim.mode.couvert === "angles" ? sim.cibles.find((x) => x.active) : undefined;
    const k = 1 - Math.exp(-dt * (3 + 5 * this.niveau));
    sim.tourne(((cachee ? sim.lacetDe(cachee) : 0) - sim.lacet) * k, ((cachee ? sim.tangageDe(cachee) : 0) - sim.tangage) * k);
  }

  private lance(sim: Simulation) {
    const c = sim.cibles[this.cible]!;
    // Un débutant vise le torse quand il compte : plus bas et plus large.
    const torse = this.niveau < 0.5 && sim.mode.forme === "mannequin" && !sim.mode.teteSeule;
    const rayon = sim.rayonDe(c) * (torse ? 1.75 : 1);
    const dl0 = sim.lacetDe(c) - sim.lacet;
    const dt0 = sim.tangageDe(c) - sim.tangage - (torse ? rayon * 2.4 : 0);
    const d = Math.hypot(dl0, dt0);
    // Loi de Fitts : plus loin ou plus petit, plus long.
    this.duree = Math.max(0.05, (0.09 - 0.04 * this.niveau) + (0.11 - 0.055 * this.niveau) * Math.log2(d / (2 * rayon) + 1));
    const bruit = d * (0.13 - 0.085 * this.niveau) + rayon * (0.5 - 0.3 * this.niveau);
    this.versL = dl0 + this.gauss() * bruit;
    this.versT = dt0 + this.gauss() * bruit * 0.7;
    this.fait = 0;
    this.etat = "bouge";
  }

  private suit(sim: Simulation, dt: number) {
    const c0 = sim.cibles[this.cible];
    if (!c0?.active || !c0.visible || c0.numero !== this.numero) {
      const n = sim.plusProche();
      if (n < 0) {
        sim.relache();
        return;
      }
      this.cible = n;
      this.numero = sim.cibles[n]!.numero;
      this.reste = this.delai() * 0.5;
    }
    const c = sim.cibles[this.cible]!;
    sim.appuie();
    if (this.reste > 0) {
      this.reste -= dt;
      return;
    }
    const rayon = sim.rayonDe(c);
    // Tremblement lent, rapporté à la taille de la cible et à sa vitesse.
    const force = (1.5 - 1.1 * this.niveau) * (rayon + Math.abs(c.vx / c.distance) * 2.2);
    this.derive += (this.gauss() * force - this.derive) * Math.min(1, dt * 5);
    this.deriveT += (this.gauss() * force * 0.6 - this.deriveT) * Math.min(1, dt * 5);
    const k = 1 - Math.exp(-dt * (5 + 11 * this.niveau));
    sim.tourne((sim.lacetDe(c) + this.derive * 4 - sim.lacet) * k, (sim.tangageDe(c) + this.deriveT * 4 - sim.tangage) * k);
  }
}

const DEG = 180 / Math.PI;
const lisse = (t: number) => t * t * t * (10 + t * (6 * t - 15));
