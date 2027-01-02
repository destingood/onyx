import * as THREE from "three";
import { JoueurSimule } from "./joueurSimule";
import type { Hitmarker, Theme } from "./plugins";
import { ABATTUE, AUCUN, CIBLES_MAX, type Cible, OEIL, RATE, Simulation, TOUCHE, TOUCHE_TETE } from "./simulation";
import { type ReglageSons, SonsVisee } from "./sons";
import type { Mode, Resultat } from "./types";

/** attente : avant le premier clic. arme : souris prise, la partie part au premier tir. */
export type EtatMoteur = "attente" | "compte" | "arme" | "jeu" | "pause" | "fini";

export interface OptionsMoteur {
  theme: Theme;
  couleur: string;
  contour: boolean;
  hitmarker: Hitmarker;
  sons: ReglageSons;
  /** Degrés par point de souris. */
  parPoint: number;
  /** FOV vertical, et rapport de l'image quand le joueur étire son jeu. */
  fov: number;
  ratio: number;
  zoom: number;
  cap: number;
  brute: boolean;
  depart: "compte" | "clic";
  barres: boolean;
  touches: { tir: string; ads: string; relance: string; muet: string; pause: string };
}

/** Éléments où le moteur écrit tout seul. Aucun rendu React pendant la partie. */
export interface Affichage {
  temps?: HTMLElement | null;
  score?: HTMLElement | null;
  precision?: HTMLElement | null;
  serie?: HTMLElement | null;
  ips?: HTMLElement | null;
  compte?: HTMLElement | null;
  corps?: HTMLElement | null;
  tete?: HTMLElement | null;
}

export interface Retours {
  surEtat: (etat: EtatMoteur, brute: boolean) => void;
  surFin: (resultat: Resultat) => void;
  surMuet?: () => void;
}

const RAD = Math.PI / 180;
/** Points : au-delà, c'est un pic de Chromium à la reprise, pas un geste. */
export const SAUT_MAX = 700;
/** Déplacements ignorés juste après la prise de la souris. */
const A_IGNORER = 2;
const ECLATS = 10;
const GERBES = 6;
const DUREE_GERBE = 0.24;
const ANTICRENELAGE = 2;

interface Corps {
  groupe: THREE.Group;
  sphere: THREE.Mesh;
  tete: THREE.Mesh;
  mannequin: THREE.Group;
  contours: THREE.Object3D[];
  matiere: THREE.MeshLambertMaterial;
  matiereCorps: THREE.MeshLambertMaterial;
  barre: THREE.Group;
  niveau: THREE.Mesh;
  x: number;
  y: number;
  z: number;
  r: number;
  numero: number;
}

export class AimEngine {
  private rendu: THREE.WebGLRenderer;
  private scene = new THREE.Scene();
  private camera = new THREE.PerspectiveCamera(70, 16 / 9, 0.05, 400);
  private jetables: { dispose: () => void }[] = [];
  private salle!: THREE.Mesh;
  private sol!: THREE.Mesh;
  private toileSol = document.createElement("canvas");
  private textureSol!: THREE.CanvasTexture;
  private murs: THREE.Mesh[] = [];
  private matiereMur!: THREE.MeshLambertMaterial;
  private matiereSalle!: THREE.MeshLambertMaterial;
  private corps: Corps[] = [];
  private gerbes!: THREE.InstancedMesh;
  private departs = new Float32Array(GERBES * 4);
  private vols = new Float32Array(GERBES * ECLATS * 3);
  private gerbe = 0;
  private gerbesVives = false;
  private matrice = new THREE.Matrix4();
  private teinte = new THREE.Color();
  private blanc = new THREE.Color("#ffffff");
  private sombre = new THREE.Color();

  private sim: Simulation;
  private joueur: JoueurSimule | null = null;
  private sons: SonsVisee;
  private etat: EtatMoteur = "attente";
  private brute = false;
  private boucle = 0;
  private horloge = 0;
  private dernierDessin = 0;
  private images = 0;
  private depuis = 0;
  private dernierTexte = 0;
  private finCompte = 0;
  private chiffre = -1;
  private ignore = 0;
  private vise = false;
  private animCorps: Animation | null = null;
  private animTete: Animation | null = null;
  private observateur: ResizeObserver;
  private libere = new AbortController();
  private mort = false;
  private salit = true;

  constructor(
    private toile: HTMLCanvasElement,
    private mode: Mode,
    private options: OptionsMoteur,
    private affichage: Affichage,
    private retours: Retours,
  ) {
    this.sim = new Simulation(mode, graine());
    this.sons = new SonsVisee(options.sons);
    this.rendu = new THREE.WebGLRenderer({ canvas: toile, antialias: true, alpha: false, stencil: false, powerPreference: "high-performance" });
    this.rendu.setPixelRatio(Math.min(window.devicePixelRatio, ANTICRENELAGE));
    this.camera.rotation.order = "YXZ";
    this.construis();
    this.installe();
    this.regle(options);
    this.observateur = new ResizeObserver(() => this.taille());
    this.observateur.observe(toile);
    this.taille();
    this.ecoute();
  }

  // ------------------------------------------------------------------ scène
  private garde<T extends { dispose: () => void }>(x: T): T {
    this.jetables.push(x);
    return x;
  }

  private construis() {
    this.scene.add(new THREE.HemisphereLight(0xffffff, 0xa6abb3, 3.5));
    const soleil = new THREE.DirectionalLight(0xffffff, 0.9);
    soleil.position.set(3, 8, 6);
    this.scene.add(soleil);

    this.matiereSalle = this.garde(new THREE.MeshLambertMaterial({ side: THREE.BackSide }));
    this.salle = new THREE.Mesh(this.garde(new THREE.BoxGeometry(1, 1, 1)), this.matiereSalle);
    this.scene.add(this.salle);

    this.toileSol.width = this.toileSol.height = 256;
    this.textureSol = this.garde(new THREE.CanvasTexture(this.toileSol));
    this.textureSol.wrapS = this.textureSol.wrapT = THREE.RepeatWrapping;
    this.textureSol.colorSpace = THREE.SRGBColorSpace;
    this.textureSol.anisotropy = this.rendu.capabilities.getMaxAnisotropy();
    this.sol = new THREE.Mesh(this.garde(new THREE.PlaneGeometry(1, 1)), this.garde(new THREE.MeshLambertMaterial({ map: this.textureSol })));
    this.sol.rotation.x = -Math.PI / 2;
    this.scene.add(this.sol);

    this.matiereMur = this.garde(new THREE.MeshLambertMaterial());
    const boite = this.garde(new THREE.BoxGeometry(1, 1, 1));
    for (let i = 0; i < 8; i++) {
      const mur = new THREE.Mesh(boite, this.matiereMur);
      mur.visible = false;
      this.murs.push(mur);
      this.scene.add(mur);
    }

    const sphere = this.garde(new THREE.SphereGeometry(1, 40, 24));
    const tete = this.garde(new THREE.CapsuleGeometry(1, 0.6, 12, 32));
    const torse = this.garde(new THREE.CapsuleGeometry(0.23, 1.04, 10, 28));
    const crane = this.garde(new THREE.SphereGeometry(0.13, 28, 18));
    const plan = this.garde(new THREE.PlaneGeometry(1, 1));
    const noir = this.garde(new THREE.MeshBasicMaterial({ color: 0x050607, side: THREE.BackSide }));
    const fondBarre = this.garde(new THREE.MeshBasicMaterial({ color: 0x0b0d10 }));
    const pleinBarre = this.garde(new THREE.MeshBasicMaterial({ color: 0xf3ede2 }));
    for (let i = 0; i < CIBLES_MAX; i++) {
      const matiere = this.garde(new THREE.MeshLambertMaterial());
      const matiereCorps = this.garde(new THREE.MeshLambertMaterial());
      const contours: THREE.Object3D[] = [];
      const avecContour = (m: THREE.Mesh, grossi: number) => {
        const c = new THREE.Mesh(m.geometry, noir);
        c.scale.setScalar(grossi);
        m.add(c);
        contours.push(c);
        return m;
      };
      const groupe = new THREE.Group();
      const s = avecContour(new THREE.Mesh(sphere, matiere), 1.07);
      const t = avecContour(new THREE.Mesh(tete, matiere), 1.07);
      const mannequin = new THREE.Group();
      const haut = avecContour(new THREE.Mesh(crane, matiere), 1.14);
      haut.position.y = 1.67;
      const bas = avecContour(new THREE.Mesh(torse, matiereCorps), 1.05);
      bas.position.y = 0.75;
      mannequin.add(haut, bas);
      const barre = new THREE.Group();
      const niveau = new THREE.Mesh(plan, pleinBarre);
      niveau.position.z = 0.01;
      barre.add(new THREE.Mesh(plan, fondBarre), niveau);
      groupe.add(s, t, mannequin);
      groupe.visible = barre.visible = false;
      this.scene.add(groupe, barre);
      this.corps.push({ groupe, sphere: s, tete: t, mannequin, contours, matiere, matiereCorps, barre, niveau, x: 0, y: 0, z: 0, r: 0.3, numero: 0 });
    }

    this.gerbes = new THREE.InstancedMesh(this.garde(new THREE.TetrahedronGeometry(1)), this.garde(new THREE.MeshBasicMaterial()), GERBES * ECLATS);
    this.gerbes.frustumCulled = false;
    this.garde(this.gerbes);
    this.scene.add(this.gerbes);
    for (let i = 0; i < this.departs.length; i += 4) this.departs[i + 3] = -1;
    this.videGerbes();
  }

  /** Place salle, sol et couverts pour le mode en cours. */
  private installe() {
    const m = this.mode;
    const demiV = Math.tan((m.zoneV * RAD) / 2) * m.distance;
    const libre = m.forme !== "mannequin" && m.couvert === "aucun";
    // Des cibles peuvent passer plus bas que le sol : le joueur est alors sur une plateforme, comme devant un vide.
    const sol = libre ? Math.min(-OEIL, m.hauteur - demiV - m.rayonMax * 1.35 - 0.6) : -OEIL;
    const plafond = Math.max(7, m.hauteur + demiV + m.rayonMax * 1.35 + 2);
    const cote = (m.distance + 5) * 2;
    this.salle.scale.set(cote, plafond - sol, cote);
    this.salle.position.y = (plafond + sol) / 2;
    this.sol.scale.set(cote, cote, 1);
    this.sol.position.y = sol + 0.002;
    this.textureSol.repeat.set(cote / 2, cote / 2);
    this.murs.forEach((mur, i) => {
      const b = this.sim.murs[i];
      mur.visible = Boolean(b);
      if (!b) return;
      mur.scale.set(b.x1 - b.x0, b.y1 - b.y0, b.z1 - b.z0);
      mur.position.set((b.x0 + b.x1) / 2, (b.y0 + b.y1) / 2, (b.z0 + b.z1) / 2);
    });
    for (const c of this.corps) {
      c.sphere.visible = m.forme === "sphere";
      c.tete.visible = m.forme === "tete";
      c.mannequin.visible = m.forme === "mannequin";
      c.numero = 0;
    }
  }

  regle(options: OptionsMoteur) {
    const avant = this.options;
    this.options = options;
    const { theme } = options;
    const g = this.toileSol.getContext("2d")!;
    g.fillStyle = theme.sol;
    g.fillRect(0, 0, 256, 256);
    g.strokeStyle = theme.lignes;
    g.lineWidth = 4;
    g.strokeRect(0, 0, 256, 256);
    this.textureSol.needsUpdate = true;
    this.matiereSalle.color.set(theme.murs);
    this.matiereMur.color.set(theme.murs).lerp(this.blanc, 0.16);
    const couleur = theme.cible ?? options.couleur;
    this.teinte.set(couleur);
    // Torse plus sombre que la tête : la zone qui compte se voit d'un coup d'œil.
    this.sombre.copy(this.teinte).lerp(new THREE.Color("#3a3f47"), this.mode.teteSeule ? 1 : 0.62);
    (this.gerbes.material as THREE.MeshBasicMaterial).color.copy(this.teinte);
    for (const c of this.corps) {
      c.matiere.color.copy(this.teinte);
      c.matiereCorps.color.copy(this.sombre);
      for (const o of c.contours) o.visible = options.contour;
    }
    this.sons.regle(options.sons);
    if (avant.hitmarker !== options.hitmarker || !this.animCorps) this.prepareMarque();
    this.taille();
  }

  private prepareMarque() {
    this.animCorps?.cancel();
    this.animTete?.cancel();
    const anime = (e: HTMLElement | null | undefined) => {
      if (!e) return null;
      const a = e.animate([{ opacity: 1, transform: "scale(1.12)" }, { opacity: 1, transform: "scale(1)", offset: 0.5 }, { opacity: 0, transform: "scale(1)" }], { duration: this.options.hitmarker.ms, fill: "none" });
      a.cancel();
      return a;
    };
    this.animCorps = anime(this.affichage.corps);
    this.animTete = anime(this.affichage.tete);
  }

  private taille() {
    const l = this.toile.clientWidth;
    const h = this.toile.clientHeight;
    if (!l || !h) return;
    this.rendu.setSize(l, h, false);
    const ecran = window.screen.width / window.screen.height;
    // Ratio d'image différent de l'écran (4:3 étiré) : l'arène s'étire comme le jeu.
    const etire = Math.abs(this.options.ratio - ecran) > 0.06 && !this.joueur;
    this.camera.aspect = (l / h) * (etire ? this.options.ratio / ecran : 1);
    this.champ();
    this.salis();
  }

  /** Une image de plus, même si rien ne bouge. */
  private salis() {
    this.salit = true;
    this.lance();
  }

  private champ() {
    const v = this.options.fov;
    this.camera.fov = this.vise ? (2 * Math.atan(Math.tan((v * RAD) / 2) / this.options.zoom)) / RAD : v;
    this.camera.updateProjectionMatrix();
  }

  // ------------------------------------------------------------------ partie
  /** Autre mode, même arène : ni rendu ni matières ne sont recréés. */
  charge(mode: Mode) {
    this.mode = mode;
    this.sim = new Simulation(mode, graine());
    this.installe();
    this.regle(this.options);
    this.videGerbes();
    if (this.joueur) this.joueur = new JoueurSimule(0.75, graine());
    else this.repart();
  }

  relance() {
    this.sim.relance(graine());
    this.videGerbes();
    for (const c of this.corps) c.numero = 0;
    this.repart();
  }

  /** Aperçu du studio : ONYX joue seul, sans souris ni son. */
  demontre() {
    this.joueur = new JoueurSimule(0.75, graine());
    this.taille();
    this.lance();
  }
  arreteDemo() {
    cancelAnimationFrame(this.boucle);
    this.boucle = 0;
  }

  private repart() {
    this.ecrisTextes();
    // En pleine partie, pas de nouveau décompte : la partie suivante part au premier tir.
    if (this.prise) this.prepareDepart(true);
    else this.passe("attente");
    this.salis();
  }

  private get prise() {
    return document.pointerLockElement === this.toile;
  }

  /** À appeler depuis un clic ou une touche. */
  async capture() {
    if (this.mort || this.prise) return;
    this.sons.reveille();
    try {
      if (!this.options.brute) throw new Error("souris Windows demandée");
      await this.toile.requestPointerLock({ unadjustedMovement: true });
      this.brute = true;
    } catch {
      this.brute = false;
      try {
        await this.toile.requestPointerLock();
      } catch {
        // Chromium refuse pendant environ une seconde après Échap : l'écran de pause reste, un clic de plus suffit.
        return;
      }
    }
  }

  private prepareDepart(tout = false) {
    this.ignore = A_IGNORER;
    this.horloge = performance.now();
    if (tout || this.options.depart === "clic") this.passe(this.sim.temps > 0 ? "jeu" : "arme");
    else {
      this.finCompte = this.horloge + 3000;
      this.chiffre = -1;
      this.passe("compte");
    }
    this.lance();
  }

  pause() {
    if (this.etat === "fini" || this.etat === "pause" || this.etat === "attente") return;
    this.sim.relache();
    this.leveVisee();
    this.passe("pause");
    if (this.prise) document.exitPointerLock();
    if (this.affichage.compte) this.affichage.compte.textContent = "";
  }

  /** Arrêt voulu par le joueur : la partie compte comme non finie. */
  arrete(): Resultat {
    if (this.prise) document.exitPointerLock();
    this.passe("fini");
    return this.sim.resultat();
  }

  private passe(etat: EtatMoteur) {
    this.etat = etat;
    if (etat !== "compte" && this.affichage.compte) this.affichage.compte.textContent = "";
    this.retours.surEtat(etat, this.brute);
  }

  // ------------------------------------------------------------------ souris et clavier
  private ecoute() {
    const o = { signal: this.libere.signal };
    document.addEventListener("pointerlockchange", () => (this.prise ? this.prepareDepart() : this.pause()), o);
    document.addEventListener("mousemove", (e) => this.bouge(e), o);
    document.addEventListener("mousedown", (e) => this.touche(`souris:${e.button}`, true, e), o);
    document.addEventListener("mouseup", (e) => this.touche(`souris:${e.button}`, false, e), o);
    document.addEventListener("keydown", (e) => !e.repeat && this.touche(e.code, true, e), o);
    document.addEventListener("keyup", (e) => this.touche(e.code, false, e), o);
    document.addEventListener("visibilitychange", () => document.hidden && this.pause(), o);
    window.addEventListener("blur", () => this.pause(), o);
    this.toile.addEventListener("contextmenu", (e) => e.preventDefault(), o);
  }

  private bouge(e: MouseEvent) {
    if (!this.prise || this.etat === "fini") return;
    const { movementX: dx, movementY: dy } = e;
    if (this.ignore > 0) {
      this.ignore--;
      return;
    }
    if (Math.abs(dx) > SAUT_MAX || Math.abs(dy) > SAUT_MAX) return;
    // À l'écran, un même geste doit déplacer l'image d'autant, visée ou non.
    const v = this.options.parPoint * (this.vise ? 1 / this.options.zoom : 1);
    this.sim.tourne(dx * v, -dy * v);
    this.salit = true;
  }

  private touche(code: string, appui: boolean, e: Event) {
    if (!this.prise) return;
    const t = this.options.touches;
    if (code === t.tir) {
      if (!appui) this.sim.relache();
      else if (this.etat === "arme" || this.etat === "jeu") {
        if (this.etat === "arme") {
          this.horloge = e.timeStamp;
          this.passe("jeu");
        }
        // La partie avance jusqu'à l'instant du clic : la précision du temps ne dépend pas des images.
        this.avance(e.timeStamp);
        this.sim.appuie();
        this.reagis();
      }
    } else if (code === t.ads) {
      if (appui) {
        this.vise = true;
        this.champ();
      } else this.leveVisee();
    } else if (!appui) return;
    else if (code === t.relance) this.relance();
    else if (code === t.pause) this.pause();
    else if (code === t.muet) this.retours.surMuet?.();
    else return;
    e.preventDefault();
  }

  private leveVisee() {
    this.vise = false;
    this.champ();
  }

  // ------------------------------------------------------------------ boucle
  private lance() {
    if (this.boucle || this.mort) return;
    this.horloge = this.dernierDessin = this.depuis = performance.now();
    this.images = 0;
    this.boucle = requestAnimationFrame(this.image);
  }

  private avance(maintenant: number) {
    const dt = (maintenant - this.horloge) / 1000;
    if (dt <= 0) return;
    this.horloge = maintenant;
    this.sim.avance(Math.min(dt, 0.1));
  }

  private image = (maintenant: number) => {
    this.boucle = 0;
    if (this.mort) return;
    const vivant = this.joueur || this.etat === "jeu" || this.etat === "compte" || this.etat === "arme";
    if (vivant || this.salit) this.boucle = requestAnimationFrame(this.image);
    const { cap } = this.options;
    if (cap > 0 && !this.joueur) {
      const pas = 1000 / cap;
      if (maintenant - this.dernierDessin < pas - 0.6) return;
      this.dernierDessin = Math.max(this.dernierDessin + pas, maintenant - pas);
    }
    if (this.joueur) {
      const dt = Math.min(0.05, Math.max(0, (maintenant - this.horloge) / 1000));
      this.horloge = maintenant;
      this.joueur.joue(this.sim, dt);
      this.reagis();
      if (this.sim.fini) this.sim.relance(graine());
    } else if (this.etat === "compte") this.decompte(maintenant);
    else if (this.etat === "jeu") {
      this.avance(maintenant);
      this.reagis();
      this.mesure(maintenant);
      if (maintenant - this.dernierTexte >= 100) {
        this.dernierTexte = maintenant;
        this.ecrisTextes();
      }
      if (this.sim.fini) this.termine();
    }
    this.dessine();
    this.salit = false;
  };

  private decompte(maintenant: number) {
    const reste = Math.ceil((this.finCompte - maintenant) / 1000);
    if (reste <= 0) {
      this.horloge = maintenant;
      this.passe("jeu");
    } else if (reste !== this.chiffre) {
      this.chiffre = reste;
      if (this.affichage.compte) this.affichage.compte.textContent = String(reste);
    }
  }

  private termine() {
    this.ecrisTextes();
    this.passe("fini");
    if (this.prise) document.exitPointerLock();
    this.retours.surFin(this.sim.resultat());
  }

  private mesure(maintenant: number) {
    this.images++;
    const ecoule = maintenant - this.depuis;
    if (ecoule < 500) return;
    this.sim.ipsMesure = Math.round((this.images * 1000) / ecoule);
    this.images = 0;
    this.depuis = maintenant;
    if (this.affichage.ips) this.affichage.ips.textContent = String(this.sim.ipsMesure);
  }

  private ecrisTextes() {
    const { sim, affichage: a } = this;
    const reste = this.mode.duree > 0 ? Math.max(0, this.mode.duree - sim.temps) : sim.temps;
    if (a.temps) a.temps.textContent = `${Math.floor(reste / 60)}:${String(Math.floor(reste % 60)).padStart(2, "0")}`;
    if (a.score) a.score.textContent = String(Math.round(sim.score));
    if (a.serie) a.serie.textContent = String(sim.serie);
    if (a.precision) a.precision.textContent = sim.tirs > 0 ? `${Math.round((sim.touches / sim.tirs) * 100)} %` : "–";
  }

  /** Son et marque partent tout de suite, sans attendre l'image suivante. */
  private reagis() {
    const e = this.sim.evenement;
    if (e === AUCUN) return;
    this.sim.evenement = AUCUN;
    if (e & ABATTUE) this.eclate();
    if (this.joueur) return;
    if (e & (TOUCHE | TOUCHE_TETE | ABATTUE)) {
      const tete = (e & TOUCHE_TETE) !== 0;
      this.sons.joue(e & ABATTUE ? "abattue" : tete ? "tete" : "corps");
      if (e & ABATTUE && tete) this.sons.joue("tete");
      const anim = tete ? this.animTete : this.animCorps;
      if (anim) {
        anim.currentTime = 0;
        anim.play();
      }
    } else if (e & RATE) this.sons.joue("rate");
  }

  // ------------------------------------------------------------------ dessin
  private eclate() {
    for (let i = 0; i < CIBLES_MAX; i++) {
      const c = this.sim.cibles[i];
      const o = this.corps[i]!;
      if (!o.numero || (c?.active && c.numero === o.numero)) continue;
      const g = this.gerbe;
      this.gerbe = (g + 1) % GERBES;
      this.departs.set([o.x, o.y, o.z, performance.now()], g * 4);
      for (let k = 0; k < ECLATS * 3; k++) this.vols[g * ECLATS * 3 + k] = (Math.random() - 0.5) * 9 * o.r;
      o.numero = 0;
      this.gerbesVives = true;
    }
  }

  private videGerbes() {
    this.matrice.makeScale(0, 0, 0);
    for (let i = 0; i < GERBES * ECLATS; i++) this.gerbes.setMatrixAt(i, this.matrice);
    this.gerbes.instanceMatrix.needsUpdate = true;
    this.gerbesVives = false;
  }

  private bougeGerbes(maintenant: number) {
    if (!this.gerbesVives) return;
    let vives = false;
    for (let g = 0; g < GERBES; g++) {
      const t = (maintenant - this.departs[g * 4 + 3]!) / 1000;
      const vive = this.departs[g * 4 + 3]! > 0 && t < DUREE_GERBE;
      vives ||= vive;
      for (let k = 0; k < ECLATS; k++) {
        const i = g * ECLATS + k;
        if (!vive) this.matrice.makeScale(0, 0, 0);
        else {
          const r = 0.045 * (1 - t / DUREE_GERBE);
          const d = t * 4;
          this.matrice.makeScale(r, r, r).setPosition(this.departs[g * 4]! + this.vols[i * 3]! * d, this.departs[g * 4 + 1]! + this.vols[i * 3 + 1]! * d, this.departs[g * 4 + 2]! + this.vols[i * 3 + 2]! * d);
        }
        this.gerbes.setMatrixAt(i, this.matrice);
      }
    }
    this.gerbes.instanceMatrix.needsUpdate = true;
    this.gerbesVives = vives;
  }

  private pose(o: Corps, c: Cible | undefined) {
    const present = Boolean(c?.active);
    o.groupe.visible = present;
    o.barre.visible = false;
    if (!c || !present) return;
    const mannequin = this.mode.forme === "mannequin";
    const echelle = mannequin ? c.rayon / 0.13 : c.rayon;
    o.groupe.position.set(c.x, c.y, c.z);
    o.groupe.scale.setScalar(echelle);
    o.x = c.x;
    o.y = c.yVise;
    o.z = c.z;
    o.r = Math.max(0.2, c.rayon);
    o.numero = c.numero;
    const touche = c.touchee >= 0 && this.sim.temps - c.touchee < 0.06;
    o.matiere.emissive.copy(this.teinte).multiplyScalar(touche ? 0.55 : 0);
    o.matiereCorps.emissive.copy(o.matiere.emissive).multiplyScalar(0.6);
    if (this.options.barres && c.pvMax > 1 && c.pv < c.pvMax) {
      const haut = mannequin ? 1.67 * echelle + 0.3 : this.mode.forme === "tete" ? c.rayon * 1.3 + 0.14 : c.rayon + 0.14;
      const largeur = Math.max(0.5, c.rayon * 1.6);
      const part = Math.max(0, c.pv / c.pvMax);
      o.barre.visible = true;
      o.barre.position.set(c.x, c.y + haut, c.z);
      o.barre.quaternion.copy(this.camera.quaternion);
      o.barre.children[0]!.scale.set(largeur, 0.07, 1);
      o.niveau.scale.set(Math.max(0.001, (largeur - 0.02) * part), 0.05, 1);
      o.niveau.position.x = (-(largeur - 0.02) * (1 - part)) / 2;
    }
  }

  private dessine() {
    this.camera.rotation.set(this.sim.tangage * RAD, -this.sim.lacet * RAD, 0);
    // Avant le départ, l'arène se voit mais pas les cibles : personne n'aligne le premier tir pendant le décompte.
    const cache = this.etat === "compte" && this.sim.temps === 0;
    for (let i = 0; i < CIBLES_MAX; i++) this.pose(this.corps[i]!, cache ? undefined : this.sim.cibles[i]);
    this.bougeGerbes(performance.now());
    this.rendu.render(this.scene, this.camera);
  }

  /** Ce que le moteur garde en mémoire vidéo : sert à vérifier qu'une session fermée ne laisse rien. */
  get memoire() {
    return { ...this.rendu.info.memory };
  }

  dispose() {
    if (this.mort) return;
    this.mort = true;
    cancelAnimationFrame(this.boucle);
    this.libere.abort();
    this.observateur.disconnect();
    this.animCorps?.cancel();
    this.animTete?.cancel();
    if (this.prise) document.exitPointerLock();
    this.sons.ferme();
    for (const j of this.jetables) j.dispose();
    this.jetables.length = 0;
    this.scene.clear();
    this.rendu.dispose();
    this.rendu.forceContextLoss();
  }
}

const graine = () => (Math.random() * 2 ** 31) | 0;
