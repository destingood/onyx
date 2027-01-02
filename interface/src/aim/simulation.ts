import { SuiviGeste } from "./geste";
import { type Boite, type Impact, MANNEQUIN, RIEN, rayonBoite, rayonCapsule, rayonMannequin, rayonSphere, TETE } from "./hitbox";
import { type Couvert, type Difficulte, type Mode, type Resultat } from "./types";

/**
 * Les règles d'une partie, sans écran ni souris : mêmes entrées, même partie. Le moteur 3D, les aperçus et les tests jouent tous celle-ci.
 * L'œil est à l'origine ; lacet 0 regarde vers -z, positif à droite ; tangage positif vers le haut ; angles en degrés.
 */

export const CIBLES_MAX = 12;
export const OEIL = 1.65;
export const IMPACTS_MAX = 400;
/** Écart au centre le plus grand qui soit noté, en rayons de cible. */
export const PORTEE_IMPACT = 3;
const RAD = Math.PI / 180;
/** Accélération d'un joueur qui change de sens : 0 à 5 m/s en 0,14 s. */
const ACCELERATION = 36;
const ANTICIPATION = 0.08;
const BASE64 = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";

export const AUCUN = 0;
export const TOUCHE = 1;
export const TOUCHE_TETE = 2;
export const ABATTUE = 4;
export const RATE = 8;
export const PERDUE = 16;

export const DIFFICULTES: Record<Difficulte, { taille: number; vitesse: number; delai: number }> = {
  facile: { taille: 1.35, vitesse: 0.75, delai: 1.35 },
  moyen: { taille: 1, vitesse: 1, delai: 1 },
  difficile: { taille: 0.8, vitesse: 1.2, delai: 0.8 },
  cauchemar: { taille: 0.65, vitesse: 1.4, delai: 0.68 },
};

/** Le mode tel qu'il se joue à cette difficulté : taille, vitesse et délais changent vraiment. */
export function regle(mode: Mode, difficulte: Difficulte, duree = mode.duree): Mode {
  const c = DIFFICULTES[difficulte];
  return {
    ...mode,
    duree,
    rayonMin: mode.rayonMin * c.taille,
    rayonMax: mode.rayonMax * c.taille,
    vitesse: mode.vitesse * c.vitesse,
    vie: mode.vie * c.delai,
    strafeMin: mode.strafeMin * c.delai,
    strafeMax: mode.strafeMax * c.delai,
  };
}

export class Hasard {
  constructor(private graine: number) {}
  /** mulberry32 : 0 à 1, même suite pour la même graine. */
  tire(): number {
    this.graine = (this.graine + 0x6d2b79f5) | 0;
    let t = Math.imul(this.graine ^ (this.graine >>> 15), 1 | this.graine);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  }
  entre(a: number, b: number): number {
    return a + (b - a) * this.tire();
  }
  signe(): number {
    return this.tire() < 0.5 ? -1 : 1;
  }
}

/** Où se cache et où sort une cible derrière un couvert. Azimuts en radians. */
interface Poste {
  cache: number;
  gauche: number;
  droite: number;
  distance: number;
  pied: number;
  /** Sort par le haut au lieu des côtés. */
  monte: boolean;
}

export class Cible {
  active = false;
  /** Présente mais derrière un couvert : ni touchable au travers, ni comptée comme vue. */
  visible = false;
  azimut = 0;
  y = 0;
  distance = 10;
  rayon = 0.3;
  rayonNeuf = 0.3;
  /** Mètres par seconde, à l'horizontale et à la verticale. */
  vx = 0;
  vy = 0;
  pv = 1;
  pvMax = 1;
  nee = 0;
  vue = 0;
  touchee = -1;
  x = 0;
  z = 0;
  /** Point à viser et son rayon : la tête d'un mannequin quand on tire au clic, son torse en suivi, sinon le centre. */
  yVise = 0;
  rayonVise = 0.3;
  /** Change à chaque apparition : le dessin y repère une nouvelle cible. */
  numero = 0;
  reapparait = 0;
  butX = 0;
  butY = 0;
  change = 0;
  phase = 0;
  poste = -1;
  etape = 0;
  cote = 1;
  attend = 0;
  avancee = 0;
}

const boite = (azimut: number, distance: number, demi: number, bas: number, haut: number): Boite => {
  const x = Math.sin(azimut) * distance;
  const z = -Math.cos(azimut) * distance;
  return { x0: x - demi, x1: x + demi, y0: bas, y1: haut, z0: z - 0.15, z1: z + 0.15 };
};

/** Azimuts des bords d'une boîte vue de l'œil. */
function bords(b: Boite): [number, number] {
  const a = [Math.atan2(b.x0, -b.z0), Math.atan2(b.x0, -b.z1), Math.atan2(b.x1, -b.z0), Math.atan2(b.x1, -b.z1)];
  return [Math.min(...a), Math.max(...a)];
}

function decor(couvert: Couvert, mode: Mode): { murs: Boite[]; postes: Poste[] } {
  const murs: Boite[] = [];
  const postes: Poste[] = [];
  const d = mode.distance;
  const echelle = mode.rayonMax / MANNEQUIN.tete;
  const sol = -OEIL;
  const demiCorps = mode.forme === "mannequin" ? MANNEQUIN.corps * echelle : mode.rayonMax;
  // Sortie franche : tout le corps, plus un petit jour.
  const marge = (demiCorps + 0.12) / d;
  const poste = (azimut: number, demi: number) => {
    const b = boite(azimut, d * 0.7, demi, sol, sol + 2.6);
    const [g, dr] = bords(b);
    murs.push(b);
    postes.push({ cache: (g + dr) / 2, gauche: g - marge, droite: dr + marge, distance: d, pied: sol + mode.hauteur, monte: false });
  };
  if (couvert === "mur") poste(0, Math.max(0.75, demiCorps * 1.6));
  if (couvert === "angles") for (const a of [-1, 0, 1]) poste((a * mode.zoneH * RAD) / 2, Math.max(0.65, demiCorps * 1.5));
  if (couvert === "passage") {
    const demi = (mode.zoneH * RAD) / 2;
    const gauche = boite(-demi - 0.14, d * 0.7, 1, sol, sol + 2.6);
    const droite = boite(demi + 0.14, d * 0.7, 1, sol, sol + 2.6);
    murs.push(gauche, droite);
    const [g0, g1] = bords(gauche);
    const [d0, d1] = bords(droite);
    postes.push({ cache: (g0 + g1) / 2, gauche: (g0 + g1) / 2, droite: (d0 + d1) / 2, distance: d, pied: sol + mode.hauteur, monte: false });
  }
  if (couvert === "caisses") {
    const marches = [0, 0.55, 1.05, 0.3];
    for (let i = 0; i < 4; i++) {
      const azimut = ((i - 1.5) / 1.5) * ((mode.zoneH * RAD) / 2);
      const pied = sol + mode.hauteur + marches[i]!;
      const dist = d * (0.85 + 0.1 * i);
      const proche = dist * 0.82;
      // La ligne qui part de l'œil et rase le bord de la caisse passe juste sous la tête.
      const bordCible = pied + (MANNEQUIN.yTete - MANNEQUIN.tete * 2.2) * echelle;
      const haut = bordCible * (proche / dist);
      murs.push(boite(azimut, proche, 0.6, Math.min(sol, haut - 1.1), haut));
      postes.push({ cache: azimut, gauche: azimut, droite: azimut, distance: dist, pied, monte: true });
    }
  }
  return { murs, postes };
}

export class Simulation {
  readonly cibles: Cible[] = Array.from({ length: CIBLES_MAX }, () => new Cible());
  murs: Boite[] = [];
  temps = 0;
  lacet = 0;
  tangage = 0;
  tient = false;
  score = 0;
  tirs = 0;
  touches = 0;
  tetes = 0;
  abattues = 0;
  perdues = 0;
  serie = 0;
  meilleure = 0;
  /** Ce qui vient d'arriver, en drapeaux ; le moteur le lit puis le remet à AUCUN. */
  evenement = AUCUN;
  fini = false;
  private postes: Poste[] = [];
  private hasard: Hasard;
  private dernierTir = -10;
  private numero = 0;
  private derniereAbattue = 0;
  private parite = 0;
  private dernierLacet = 0;
  private dernierTangage = 0;
  private dernierPoste = -1;
  private readonly geste = new SuiviGeste();
  private readonly impact: Impact & { cible: number } = { zone: RIEN, distance: -1, cible: -1 };
  private readonly essai: Impact = { zone: RIEN, distance: -1 };
  private sommeTtk = 0;
  private sommeReaction = 0;
  private reactions = 0;
  private apparition = -1;
  private gestes = 0;
  private depasses = 0;
  private courts = 0;
  private sommeChemin = 0;
  private chemins = 0;
  private devant = 0;
  private derriere = 0;

  private tics = 0;
  private attendus = 0;
  private readonly octets = new Uint8Array(IMPACTS_MAX * 3);
  private nbImpacts = 0;
  private seconde = 0;
  private ips: number[] = [];
  private series: number[] = [];
  private ecarts: number[] = [];
  /** Images par seconde du moment, données par le moteur ; 0 = non mesuré. */
  ipsMesure = 0;

  constructor(
    public mode: Mode,
    graine: number,
  ) {
    this.hasard = new Hasard(graine);
    this.installe();
  }

  /** Nouvelle partie dans la même arène. */
  relance(graine: number) {
    this.hasard = new Hasard(graine);
    this.temps = this.lacet = this.tangage = this.score = this.tirs = this.touches = this.tetes = this.abattues = this.perdues = 0;
    this.serie = this.meilleure = this.evenement = this.parite = this.dernierLacet = this.dernierTangage = 0;
    this.derniereAbattue = this.sommeTtk = this.sommeReaction = this.reactions = this.gestes = this.depasses = this.courts = this.sommeChemin = this.chemins = 0;
    this.devant = this.derriere = this.tics = this.attendus = this.nbImpacts = this.seconde = 0;
    this.tient = this.fini = false;
    this.dernierTir = -10;
    this.dernierPoste = this.apparition = -1;
    this.ips = [];
    this.series = [];
    this.ecarts = [];
    this.geste.fini = true;
    for (const c of this.cibles) c.active = c.visible = false;
    this.installe();
  }

  private installe() {
    const d = decor(this.mode.couvert, this.mode);
    this.murs = d.murs;
    this.postes = d.postes;
    const n = this.nombre();
    for (let i = 0; i < n; i++) {
      const attente = this.mode.attenteMax > 0 ? this.hasard.entre(this.mode.attenteMin, this.mode.attenteMax) : 0;
      if (attente > 0) this.cibles[i]!.reapparait = attente;
      else this.pose(this.cibles[i]!);
    }
  }

  private nombre(): number {
    const n = Math.min(CIBLES_MAX, Math.max(1, this.mode.nombre));
    return this.postes.length > 0 ? Math.min(n, this.postes.length) : n;
  }

  tourne(dLacet: number, dTangage: number) {
    this.lacet += dLacet;
    this.tangage = Math.max(-89, Math.min(89, this.tangage + dTangage));
  }

  appuie() {
    this.tient = true;
    if (this.mode.tir === "clic" && !this.fini && this.temps - this.dernierTir >= 1 / this.mode.cadence - 1e-6) this.tire();
  }

  relache() {
    this.tient = false;
  }

  avance(dt: number) {
    if (this.fini || dt <= 0) return;
    // Pas de 8 ms au plus : à 60 comme à 240 images par seconde, une cible fait le même trajet.
    const pas = Math.ceil(dt / 0.008);
    for (let i = 0; i < pas && !this.fini; i++) this.pas(dt / pas);
  }

  private pas(dt: number) {
    this.temps += dt;
    const m = this.mode;
    const n = this.nombre();
    let vivantes = 0;
    for (let i = 0; i < n; i++) {
      const c = this.cibles[i]!;
      if (!c.active) {
        if (!m.vague && this.temps >= c.reapparait) this.pose(c);
        if (c.active) vivantes++;
        continue;
      }
      vivantes++;
      if (c.poste >= 0) this.sort(c, dt);
      else this.bouge(c, dt);
      if (!c.active) continue;
      if (m.vie > 0 && c.poste < 0) {
        const reste = 1 - (this.temps - c.nee) / m.vie;
        if (reste <= 0) {
          this.perd(c);
          continue;
        }
        if (m.retrecit) c.rayon = c.rayonNeuf * reste;
      }
    }
    if (m.vague && vivantes === 0) for (let i = 0; i < n; i++) this.pose(this.cibles[i]!);
    this.observe(dt);
    if (m.tir === "maintenu") {
      this.attendus += dt * m.cadence;
      if (this.tient && this.temps - this.dernierTir >= 1 / m.cadence) this.tire();
    }
    if (this.temps >= this.seconde + 1) {
      this.seconde++;
      if (this.series.length < 600) {
        this.series.push(this.serie);
        this.ips.push(Math.round(this.ipsMesure));
      }
    }
    if (m.duree > 0 && this.temps >= m.duree - 1e-9) this.fini = true;
  }

  // ------------------------------------------------------------------ apparitions
  private pose(c: Cible) {
    const m = this.mode;
    c.active = true;
    c.numero = ++this.numero;
    c.nee = this.temps;
    c.pv = c.pvMax = m.pv;
    c.touchee = -1;
    c.vx = c.vy = c.butX = c.butY = 0;
    c.change = 0;
    c.phase = this.hasard.tire() * Math.PI * 2;
    c.distance = m.distance;
    const petite = m.alterne && this.parite++ % 2 === 1;
    c.rayon = c.rayonNeuf = m.alterne ? (petite ? m.rayonMin : m.rayonMax) : this.hasard.entre(m.rayonMin, m.rayonMax);
    c.poste = -1;
    if (this.postes.length > 0) {
      this.posePoste(c);
      return;
    }
    c.visible = true;
    c.vue = this.temps;
    if (m.forme === "mannequin") c.y = -OEIL + m.hauteur;
    this.choisisPlace(c, petite);
    if (m.deplacement === "lineaire") {
      const pente = m.zoneV > 4 && m.forme !== "mannequin" ? this.hasard.entre(-0.45, 0.45) : 0;
      const v = m.vitesse * this.hasard.entre(0.8, 1.2);
      c.vx = this.hasard.signe() * v * Math.cos(pente);
      c.vy = v * Math.sin(pente);
    }
    this.place(c);
    this.apparait();
  }

  /** Loin des autres, et à la bonne distance de la dernière. Cent essais au plus : une zone trop pleine garde le meilleur. */
  private choisisPlace(c: Cible, petite: boolean) {
    const m = this.mode;
    const mannequin = m.forme === "mannequin";
    const demiH = m.zoneH / 2;
    const demiV = m.zoneV / 2;
    const centre = mannequin ? 0 : Math.atan2(m.hauteur, m.distance) / RAD;
    const min = petite ? 1.6 : m.ecartMin;
    const max = petite ? 4 : m.ecartMax;
    let mieux = -1;
    let meilleurA = 0;
    let meilleurT = centre;
    for (let essai = 0; essai < 100; essai++) {
      let a: number;
      let t: number;
      if (m.placement === "grille") {
        a = (Math.floor(this.hasard.tire() * 5) - 2) * (m.zoneH / 5);
        t = centre + (mannequin ? 0 : (Math.floor(this.hasard.tire() * 3) - 1) * (m.zoneV / 3));
      } else {
        a = this.hasard.entre(-demiH, demiH);
        t = centre + (mannequin ? 0 : this.hasard.entre(-demiV, demiV));
      }
      const ecart = Math.hypot(a - this.dernierLacet, mannequin ? 0 : t - this.dernierTangage);
      let libre = 90;
      for (const autre of this.cibles) {
        if (autre === c || !autre.active) continue;
        const place = ((autre.rayon + c.rayon) * 1.5) / m.distance / RAD;
        libre = Math.min(libre, Math.hypot(a - autre.azimut / RAD, mannequin ? 0 : t - Math.atan2(autre.y, m.distance) / RAD) - place);
      }
      const faute = Math.max(0, min - ecart) + Math.max(0, ecart - max) + Math.max(0, -libre) * 4;
      if (mieux < 0 || faute < mieux) {
        mieux = faute;
        meilleurA = a;
        meilleurT = t;
      }
      if (faute === 0) break;
    }
    c.azimut = meilleurA * RAD;
    if (!mannequin) c.y = Math.tan(meilleurT * RAD) * m.distance;
  }

  private posePoste(c: Cible) {
    const libres = this.postes.length;
    let i: number;
    // « Prefire » : les angles se suivent dans l'ordre, le joueur sait où regarder.
    if (this.mode.couvert === "angles") i = (this.dernierPoste + 1) % libres;
    else {
      i = Math.floor(this.hasard.tire() * libres);
      for (let n = 0; n < libres && (this.occupe(i, c) || (libres > 1 && i === this.dernierPoste)); n++) i = (i + 1) % libres;
    }
    this.dernierPoste = i;
    const p = this.postes[i]!;
    c.poste = i;
    c.distance = p.distance;
    c.cote = this.hasard.signe();
    c.azimut = p.monte ? p.cache : this.mode.couvert === "passage" ? (c.cote > 0 ? p.gauche : p.droite) : p.cache;
    c.avancee = 0;
    c.etape = 0;
    c.attend = this.temps + this.hasard.entre(0.25, 0.7);
    c.visible = false;
    c.vue = -1;
    this.hauteurPoste(c, p);
    this.place(c);
  }

  private occupe(poste: number, sauf: Cible): boolean {
    for (const c of this.cibles) if (c !== sauf && c.active && c.poste === poste) return true;
    return false;
  }

  private hauteurPoste(c: Cible, p: Poste) {
    const echelle = c.rayon / MANNEQUIN.tete;
    if (this.mode.forme === "mannequin") c.y = p.pied - (p.monte ? (1 - c.avancee) * 0.85 * echelle : 0);
    else c.y = p.pied + MANNEQUIN.yTete - (p.monte ? (1 - c.avancee) * 0.85 : 0);
  }

  /** Caché, sort, tient, rentre. Une sortie non punie compte comme une cible perdue. */
  private sort(c: Cible, dt: number) {
    const m = this.mode;
    const p = this.postes[c.poste]!;
    const passage = m.couvert === "passage";
    const but = passage ? (c.cote > 0 ? p.droite : p.gauche) : p.monte ? p.cache : c.cote > 0 ? p.droite : p.gauche;
    const depart = passage ? (c.cote > 0 ? p.gauche : p.droite) : p.cache;
    const trajet = p.monte ? 0.85 : Math.max(0.2, Math.abs(but - depart) * p.distance);
    const avant = c.azimut;
    if (c.etape === 0) {
      if (this.temps >= c.attend) c.etape = 1;
    } else if (c.etape === 1) {
      c.avancee = Math.min(1, c.avancee + (m.vitesse * dt) / trajet);
      if (c.avancee >= 1) {
        c.etape = 2;
        c.attend = this.temps + (passage ? 0 : m.vie);
      }
    } else if (c.etape === 2) {
      if (passage) {
        this.perd(c);
        return;
      }
      if (this.temps >= c.attend) c.etape = 3;
    } else {
      c.avancee = Math.max(0, c.avancee - (m.vitesse * dt) / trajet);
      if (c.avancee <= 0) {
        this.perd(c);
        return;
      }
    }
    c.azimut = depart + (but - depart) * c.avancee;
    c.vx = ((c.azimut - avant) * c.distance) / dt;
    this.hauteurPoste(c, p);
    this.place(c);
    const vu = this.degagee(c);
    if (vu && !c.visible && c.vue < 0) {
      c.vue = this.temps;
      this.apparait();
    }
    c.visible = vu;
  }

  private apparait() {
    this.geste.commence(this.lacet, this.tangage);
    this.apparition = this.temps;
  }

  // ------------------------------------------------------------------ déplacements
  private bouge(c: Cible, dt: number) {
    const m = this.mode;
    if (m.deplacement === "fixe" || m.vitesse <= 0) return;
    const mannequin = m.forme === "mannequin";
    const demi = (m.zoneH * RAD) / 2;
    const milieu = mannequin ? c.y : m.hauteur;
    const demiY = mannequin ? 0 : Math.tan((m.zoneV * RAD) / 2) * m.distance;
    if (m.deplacement === "sinus") {
      const amplitude = Math.max(0.1, demi * m.distance);
      const w = m.vitesse / (amplitude * 1.15);
      const t = this.temps * w + c.phase;
      const avant = c.azimut;
      const avantY = c.y;
      c.azimut = demi * (0.8 * Math.sin(t) + 0.2 * Math.sin(t * 2.7));
      if (!mannequin) c.y = milieu + demiY * 0.85 * Math.sin(t * 1.37 + c.phase);
      c.vx = ((c.azimut - avant) * m.distance) / dt;
      c.vy = (c.y - avantY) / dt;
      this.place(c);
      return;
    }
    if (m.deplacement !== "lineaire") {
      if (this.temps >= c.change) {
        c.change = this.temps + this.hasard.entre(m.strafeMin, m.strafeMax);
        const v = m.vitesse * this.hasard.entre(0.75, 1.15);
        const sens = this.hasard.tire() < 0.72 ? -1 : 1;
        if (m.deplacement === "vertical") {
          c.butY = (c.butY === 0 ? this.hasard.signe() : Math.sign(c.butY) * sens) * v;
          c.butX = this.hasard.entre(-0.3, 0.3) * v;
        } else {
          c.butX = (c.butX === 0 ? this.hasard.signe() : Math.sign(c.butX) * sens) * v;
          c.butY = demiY > 0.3 ? this.hasard.entre(-0.35, 0.35) * v : 0;
        }
      }
      const saut = ACCELERATION * dt;
      c.vx += Math.max(-saut, Math.min(saut, c.butX - c.vx));
      c.vy += Math.max(-saut, Math.min(saut, c.butY - c.vy));
    }
    c.azimut += (c.vx * dt) / m.distance;
    c.y += c.vy * dt;
    if (Math.abs(c.azimut) > demi) {
      const s = Math.sign(c.azimut);
      c.azimut = s * demi;
      c.vx = -s * Math.abs(c.vx);
      c.butX = -s * Math.abs(c.butX);
    }
    if (Math.abs(c.y - milieu) > demiY && !mannequin) {
      const s = Math.sign(c.y - milieu);
      c.y = milieu + s * demiY;
      c.vy = -s * Math.abs(c.vy);
      c.butY = -s * Math.abs(c.butY);
    }
    this.place(c);
  }

  private place(c: Cible) {
    c.x = Math.sin(c.azimut) * c.distance;
    c.z = -Math.cos(c.azimut) * c.distance;
    const e = c.rayon / MANNEQUIN.tete;
    const mannequin = this.mode.forme === "mannequin";
    const torse = mannequin && this.mode.tir === "maintenu" && !this.mode.teteSeule;
    c.yVise = torse ? c.y + 1.05 * e : mannequin ? c.y + MANNEQUIN.yTete * e : c.y;
    c.rayonVise = torse ? MANNEQUIN.corps * e : c.rayon;
  }

  // ------------------------------------------------------------------ tirs
  private touche(c: Cible, dx: number, dy: number, dz: number, sortie: Impact) {
    if (this.mode.forme === "mannequin") {
      rayonMannequin(0, 0, 0, dx, dy, dz, c.x, c.y, c.z, c.rayon / MANNEQUIN.tete, sortie);
      return;
    }
    const demi = c.rayon * 0.3;
    sortie.distance =
      this.mode.forme === "tete" ? rayonCapsule(0, 0, 0, dx, dy, dz, c.x, c.y - demi, c.y + demi, c.z, c.rayon) : rayonSphere(0, 0, 0, dx, dy, dz, c.x, c.y, c.z, c.rayon);
    sortie.zone = sortie.distance < 0 ? RIEN : this.mode.forme === "tete" ? TETE : 1;
  }

  private mur(dx: number, dy: number, dz: number): number {
    let proche = Number.POSITIVE_INFINITY;
    for (const b of this.murs) {
      const t = rayonBoite(0, 0, 0, dx, dy, dz, b);
      if (t >= 0 && t < proche) proche = t;
    }
    return proche;
  }

  /** La tête, ou le centre, est-elle en vue ? */
  private degagee(c: Cible): boolean {
    const d = Math.hypot(c.x, c.yVise, c.z);
    return this.mur(c.x / d, c.yVise / d, c.z / d) > d;
  }

  /** Ce que touche un tir dans la direction regardée. L'objet rendu est réutilisé : le lire tout de suite. */
  vise(): Readonly<Impact & { cible: number }> {
    const ct = Math.cos(this.tangage * RAD);
    const dx = Math.sin(this.lacet * RAD) * ct;
    const dy = Math.sin(this.tangage * RAD);
    const dz = -Math.cos(this.lacet * RAD) * ct;
    const r = this.impact;
    r.zone = RIEN;
    r.distance = -1;
    r.cible = -1;
    const mur = this.mur(dx, dy, dz);
    for (let i = 0; i < CIBLES_MAX; i++) {
      const c = this.cibles[i]!;
      if (!c.active) continue;
      this.touche(c, dx, dy, dz, this.essai);
      if (this.essai.zone === RIEN || this.essai.distance > mur || (r.cible >= 0 && this.essai.distance >= r.distance)) continue;
      r.zone = this.essai.zone;
      r.distance = this.essai.distance;
      r.cible = i;
    }
    return r;
  }

  /** La cible en vue la plus proche du viseur ; -1 s'il n'y en a pas. */
  plusProche(): number {
    let mieux = -1;
    let ecart = Number.POSITIVE_INFINITY;
    for (let i = 0; i < CIBLES_MAX; i++) {
      const c = this.cibles[i]!;
      if (!c.active || !c.visible) continue;
      const e = Math.hypot(this.lacetDe(c) - this.lacet, this.tangageDe(c) - this.tangage);
      if (e < ecart) {
        ecart = e;
        mieux = i;
      }
    }
    return mieux;
  }

  lacetDe(c: Cible): number {
    return c.azimut / RAD;
  }
  tangageDe(c: Cible): number {
    return Math.atan2(c.yVise, c.distance) / RAD;
  }
  rayonDe(c: Cible): number {
    return Math.atan2(c.rayonVise, c.distance) / RAD;
  }

  private tire() {
    const m = this.mode;
    const avant = this.dernierTir;
    this.dernierTir = this.temps;
    this.tirs++;
    if (m.tir === "clic" && avant >= 0 && this.ecarts.length < 300) this.ecarts.push(Math.round((this.temps - avant) * 1000));
    const proche = this.plusProche();
    const r = this.vise();
    const bonne = r.cible >= 0 && (!m.teteSeule || r.zone === TETE);
    if (m.tir === "clic" || this.tirs % 6 === 0) this.noteImpact(proche, bonne);
    if (m.tir === "clic" && this.geste.tir()) this.noteGeste(proche);
    if (!bonne) {
      this.rate(r.cible >= 0 ? r.cible : proche);
      return;
    }
    const c = this.cibles[r.cible]!;
    this.touches++;
    this.serie++;
    this.meilleure = Math.max(this.meilleure, this.serie);
    const tete = r.zone === TETE;
    if (tete) this.tetes++;
    this.evenement |= tete && m.forme === "mannequin" ? TOUCHE | TOUCHE_TETE : TOUCHE;
    c.touchee = this.temps;
    if (m.tir === "maintenu") this.score += 200 / m.cadence;
    if (m.pv <= 0) return;
    c.pv -= tete && m.forme === "mannequin" && m.tir === "clic" ? m.pv : 1;
    if (c.pv > 0) {
      if (m.tir === "clic") this.score += 10;
      return;
    }
    this.abat(c, tete);
  }

  private abat(c: Cible, tete: boolean) {
    const m = this.mode;
    // Plusieurs cibles déjà là : le temps court depuis la dernière abattue, pas depuis l'apparition.
    const duree = this.temps - Math.max(c.vue, this.derniereAbattue);
    this.derniereAbattue = this.temps;
    this.abattues++;
    this.sommeTtk += duree;
    const vitesse = Math.max(0, 1 - duree / (m.categorie === "reaction" ? 0.9 : 2));
    const base = 100 * (1 + vitesse * (m.categorie === "reaction" ? 1.5 : 0.6));
    this.score += tete && m.forme === "mannequin" ? base * 1.4 : base;
    this.evenement |= ABATTUE;
    this.finDeCible(c);
  }

  private rate(cible: number) {
    const m = this.mode;
    this.serie = 0;
    this.evenement |= RATE;
    if (m.tir === "clic") this.score = Math.max(0, this.score - 15);
    if (m.unTir && cible >= 0) this.perd(this.cibles[cible]!);
  }

  private perd(c: Cible) {
    this.perdues++;
    this.serie = 0;
    this.score = Math.max(0, this.score - 10);
    this.evenement |= PERDUE;
    this.finDeCible(c);
  }

  private finDeCible(c: Cible) {
    const m = this.mode;
    if (this.geste.chemin > 0) {
      this.sommeChemin += this.geste.chemin;
      this.chemins++;
    }
    this.dernierLacet = this.lacetDe(c);
    this.dernierTangage = this.tangageDe(c);
    c.active = c.visible = false;
    c.reapparait = this.temps + (m.attenteMax > 0 ? this.hasard.entre(m.attenteMin, m.attenteMax) : 0);
    if (m.vague) this.apparait();
    // Sans attente, la suivante est là à l'image même : aucun trou entre deux cibles.
    else if (m.attenteMax <= 0) this.pose(c);
  }

  // ------------------------------------------------------------------ mesures
  private surgit(): boolean {
    return (this.mode.nombre === 1 && this.mode.tir === "clic") || this.postes.length > 0;
  }

  private noteReaction() {
    const delai = this.temps - this.apparition;
    this.apparition = -1;
    if (!this.surgit() || delai < ANTICIPATION || delai > 2) return;
    this.sommeReaction += delai;
    this.reactions++;
  }

  private observe(dt: number) {
    if (this.geste.avance(this.lacet, this.tangage, dt)) this.noteGeste(this.plusProche());
    if (this.apparition >= 0 && this.geste.chemin > 0.35) this.noteReaction();
  }

  private noteGeste(proche: number) {
    if (this.mode.tir === "maintenu" && this.mode.pv <= 0) return;
    if (proche < 0) return;
    const c = this.cibles[proche]!;
    const a = this.geste.classe(this.lacetDe(c), this.tangageDe(c), this.rayonDe(c));
    if (a === "ignore") return;
    this.gestes++;
    if (a === "apres") this.depasses++;
    if (a === "avant") this.courts++;
  }

  private noteImpact(proche: number, bonne: boolean) {
    if (this.apparition >= 0 && this.mode.tir === "clic") this.noteReaction();
    if (proche < 0) return;
    const c = this.cibles[proche]!;
    const r = this.rayonDe(c);
    const x = ((this.lacet - this.lacetDe(c)) * Math.cos(this.tangage * RAD)) / r;
    const y = (this.tangage - this.tangageDe(c)) / r;
    if (this.mode.tir === "maintenu") {
      this.tics++;
      if (!bonne && Math.abs(c.vx) > 0.3 && Math.abs(x) > 0.3) {

        if (Math.sign(x) === Math.sign(c.vx)) this.devant++;
        else this.derriere++;
      }
    }
    if (this.nbImpacts >= IMPACTS_MAX) return;
    const code = (v: number) => Math.round(((Math.max(-PORTEE_IMPACT, Math.min(PORTEE_IMPACT, v)) + PORTEE_IMPACT) / (2 * PORTEE_IMPACT)) * 254);
    const i = this.nbImpacts++ * 3;
    this.octets[i] = code(x);
    this.octets[i + 1] = code(y);
    this.octets[i + 2] = bonne ? 1 : 0;
  }

  resultat(): Resultat {
    const m = this.mode;
    const suivi = m.tir === "maintenu";
    // En suivi, ne pas tirer compte comme rater : lâcher le bouton hors de la cible ne gonfle pas la précision.
    const essais = suivi ? Math.max(this.tirs, Math.floor(this.attendus)) : this.tirs;
    const part = (n: number, total: number, min = 1) => (total >= min ? Math.round((1000 * n) / total) / 10 : null);
    const sansFin = suivi && m.pv <= 0;
    return {
      score: Math.round(this.score),
      secondes: Math.round(this.temps * 10) / 10,
      precision: part(this.touches, essais) ?? 0,
      tirs: this.tirs,
      touches: this.touches,
      perdues: this.perdues,
      abattues: this.abattues,
      tetes: m.forme === "mannequin" ? part(this.tetes, this.touches) : null,
      ttk: this.abattues > 0 ? Math.round((1000 * this.sommeTtk) / this.abattues) : null,
      reaction: this.reactions > 0 ? Math.round((1000 * this.sommeReaction) / this.reactions) : null,
      serie: this.meilleure,
      depasse: sansFin ? part(this.devant, this.tics, 12) : part(this.depasses, this.gestes, 3),
      court: sansFin ? part(this.derriere, this.tics, 12) : part(this.courts, this.gestes, 3),
      chemin: this.chemins > 0 ? Math.round((10 * this.sommeChemin) / this.chemins) / 10 : null,
      impacts: enBase64(this.octets, this.nbImpacts * 3),
      rythme: { ips: this.ips, serie: this.series, ecarts: this.ecarts },
    };
  }
}

/** La longueur est toujours un multiple de 3 : pas de remplissage. */
function enBase64(o: Uint8Array, longueur: number): string {
  let s = "";
  for (let i = 0; i < longueur; i += 3) {
    const n = (o[i]! << 16) | (o[i + 1]! << 8) | o[i + 2]!;
    s += BASE64[n >> 18]! + BASE64[(n >> 12) & 63]! + BASE64[(n >> 6) & 63]! + BASE64[n & 63]!;
  }
  return s;
}
