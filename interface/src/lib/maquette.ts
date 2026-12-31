/**
 * Dessin de la maquette du PC en WebGL 2, sans bibliothèque : des boîtes calculées par ONYX (src/MonPc.cs), dont le
 * détail (pales, ailettes, pistes, arêtes adoucies) se dessine dans le nuanceur. Rien ne tourne tout seul : chaque image est demandée.
 */
import type { PcBoite } from "@/data/types";

type Vec = [number, number, number];

export const LACET_MAX = 55;
export const TANGAGE = { min: -8, max: 55 };
const RAD = Math.PI / 180;

export interface Camera {
  lacet: number;
  tangage: number;
}

export interface Point {
  x: number;
  y: number;
}

const SOMMETS = `#version 300 es
precision highp float;
layout(location=0) in vec3 aCoin; layout(location=1) in vec3 aNormale;
layout(location=2) in vec3 iMin; layout(location=3) in vec3 iMax;
layout(location=4) in vec4 iAspect; layout(location=5) in vec2 iEtat;
uniform mat4 uVue; uniform float uGonfle; uniform bool uChoisies;
out vec3 vP; out vec3 vN; flat out vec3 vMin; flat out vec3 vMax; flat out vec4 vAspect; flat out vec2 vEtat;
void main() {
  vec3 p = mix(iMin - uGonfle, iMax + uGonfle, aCoin);
  // Le contour ne reprend que les pièces choisies : les autres s'effondrent en un point.
  if (uChoisies && iEtat.x < 0.9) p = vec3(0.0, -500.0, 0.0);
  vP = p; vN = aNormale; vMin = iMin; vMax = iMax; vAspect = iAspect; vEtat = iEtat;
  gl_Position = uVue * vec4(p, 1.0);
}`;

const COULEUR = `#version 300 es
precision highp float;
in vec3 vP; in vec3 vN; flat in vec3 vMin; flat in vec3 vMax; flat in vec4 vAspect; flat in vec2 vEtat;
uniform vec3 uOeil; uniform float uTemps; uniform vec4 uContour;
out vec4 sortie;
const vec3 OR = vec3(0.89, 0.718, 0.361);

float alea(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }

// Coordonnées sur la face, et taille de la face, selon son axe.
void face(vec3 n, out vec2 uv, out vec2 t) {
  vec3 p = vP - vMin, s = vMax - vMin; vec3 a = abs(n);
  if (a.x > .5) { uv = p.zy; t = s.zy; } else if (a.y > .5) { uv = p.xz; t = s.xz; } else { uv = p.xy; t = s.xy; }
}

void main() {
  if (uContour.a > 0.0) { sortie = vec4(uContour.rgb * uContour.a, uContour.a); return; }
  vec3 n = normalize(vN), taille = vMax - vMin;
  vec2 uv, t; face(n, uv, t);
  float clarte = vAspect.x, ventilos = vAspect.y; int matiere = int(vAspect.z + .5);

  // Arêtes adoucies : la normale tourne près du bord, la lumière y accroche.
  float mince = min(taille.x, min(taille.y, taille.z));
  float biseau = min(.35, mince * .3);
  vec3 bas = vP - vMin, haut = vMax - vP;
  vec3 bord = (1.0 - smoothstep(0.0, biseau, haut)) - (1.0 - smoothstep(0.0, biseau, bas));
  vec3 nn = normalize(n + bord * (1.0 - abs(n)) * .9);

  vec3 base = mix(vec3(.050, .048, .044), vec3(.235, .228, .210), clarte);
  float brillance = .22, eclat = 24.0; vec3 emis = vec3(0.0);

  if (matiere == 1) {                                  // circuit : quelques pistes parallèles, jamais croisées (pas de quadrillage)
    base = mix(vec3(.062, .064, .058), vec3(.105, .103, .092), clarte);
    float gx = uv.x * .95, col = floor(gx), long_ = (uv.y + alea(vec2(col, 1.0)) * 16.0) / 16.0;
    float la = step(.52, alea(vec2(col, floor(long_) + 3.0))) * smoothstep(.04, .12, fract(long_)) * (1.0 - smoothstep(.70, .86, fract(long_)));
    float larg = fwidth(gx) + .03;
    base += OR * .10 * la * (1.0 - smoothstep(larg * .5, larg * 1.6, abs(fract(gx) - .5)));
    float puce = step(.90, alea(floor(uv * .45) + 7.0));
    base = mix(base, vec3(.03), puce * .8);
  } else if (matiere == 2) {                           // ailettes : lames d'aluminium
    float axe = taille.z > taille.x && taille.z > taille.y * .5 ? vP.z : (t.x > t.y ? uv.x : uv.y);
    float pas = axe * 2.1, larg = fwidth(pas);
    float lame = smoothstep(.0, .18 + larg, fract(pas)) * (1.0 - smoothstep(.62 - larg, .62 + larg, fract(pas)));
    lame = mix(lame, .52, smoothstep(.35, .9, larg));
    base = mix(vec3(.045), mix(vec3(.17, .165, .152), vec3(.52, .505, .47), clarte), lame);
    brillance = .5 * lame; eclat = 36.0;
  } else if (matiere == 5) {                           // métal brossé
    float grain = alea(vec2(floor(uv.y * 26.0), 3.0)) * .05;
    base = mix(vec3(.16, .155, .145), vec3(.56, .545, .51), clarte) + grain;
    brillance = .65; eclat = 46.0;
  }

  // Ventilateurs, sur les deux grandes faces : cadre, pales, moyeu et anneau lumineux.
  float axeMince = abs(n.x) > .5 ? taille.x : abs(n.y) > .5 ? taille.y : taille.z;
  if (ventilos > .5 && axeMince <= mince + .001) {
    vec2 q = t.x >= t.y ? uv : uv.yx, d = t.x >= t.y ? t : t.yx;
    float pas = d.x / ventilos; vec2 c = vec2(mod(q.x, pas) - pas * .5, q.y - d.y * .5);
    float r = length(c) / (min(pas, d.y) * .5), aa = fwidth(r) * 1.2;
    float a = atan(c.y, c.x) + r * 1.5 - uTemps * 3.4;
    float pale = smoothstep(-.25, .25, sin(a * 9.0));
    float dedans = 1.0 - smoothstep(.86 - aa, .86 + aa, r);
    vec3 fond = mix(vec3(.018), mix(vec3(.10, .098, .09), vec3(.17, .165, .15), r), pale);
    base = mix(base, fond, dedans); brillance = mix(brillance, .3 * pale, dedans);
    float moyeu = 1.0 - smoothstep(.27 - aa, .27 + aa, r);
    base = mix(base, vec3(.085, .082, .075), moyeu);
    float anneau = smoothstep(.86 - aa, .88, r) * (1.0 - smoothstep(.93, .95 + aa, r));
    emis += OR * anneau * .95 + OR * dedans * (1.0 - moyeu) * smoothstep(.45, .9, r) * .10;
  }

  if (matiere == 4) { emis += OR * (.70 + .18 * clarte); base = OR * .06; }
  if (matiere == 3) {                                  // dalle : dégradé chaud et courbe calme, rien qui imite une mesure
    vec2 e = uv / t;
    if (n.z > .5) {
      float onde = .42 + .10 * sin(e.x * 7.0 + 1.0) + .05 * sin(e.x * 17.0);
      float ligne = 1.0 - smoothstep(.004, .004 + fwidth(e.y) * 2.0, abs(e.y - onde));
      vec3 dalle = mix(vec3(.055, .050, .042), vec3(.13, .10, .055), e.y) + OR * .30 * smoothstep(.9, .0, distance(e, vec2(.75, .15)));
      dalle += OR * .20 * step(e.y, onde) * (e.y / onde);
      emis += dalle + OR * ligne * .8; base = vec3(.02); brillance = .1;
    }
  }

  vec3 oeil = normalize(uOeil - vP), cle = normalize(vec3(.35, .75, .85)), appoint = normalize(vec3(-.8, .15, .55));
  float creux = mix(.55, 1.0, smoothstep(-1.0, 15.0, vP.z));
  if (vP.z < -6.0) creux = .8;
  float dif = max(dot(nn, cle), 0.0), dif2 = max(dot(nn, appoint), 0.0);
  float spec = pow(max(dot(nn, normalize(cle + oeil)), 0.0), eclat) * brillance;
  float contre = pow(1.0 - max(dot(nn, oeil), 0.0), 3.0) * .16;
  vec3 lum = vec3(.34, .335, .33) + vec3(1.75, 1.68, 1.55) * dif + vec3(.38, .40, .44) * dif2;
  // Lueur du bandeau, en haut du boîtier.
  float loin = distance(vP, vec3(clamp(vP.x, 4.0, 38.0), 45.5, 2.0));
  lum += OR * 2.6 * exp(-loin * .13) * step(-1.0, vP.z);
  vec3 c = base * lum * creux + (spec + contre) * vec3(1.0, .96, .88) * creux + emis;

  if (vEtat.y > 1.5) c = mix(c, vec3(.91, .353, .314), .34); else if (vEtat.y > .5) c = mix(c, vec3(.941, .58, .212), .26);
  c += OR * vEtat.x * (.045 + .10 * contre);
  sortie = vec4(c / (1.0 + max(c - .85, 0.0) * .6), 1.0);
}`;

const SOL_SOMMETS = `#version 300 es
layout(location=0) in vec3 aCoin; uniform mat4 uVue; uniform vec4 uCadre; out vec2 vC;
void main() { vC = aCoin.xz * 2.0 - 1.0; gl_Position = uVue * vec4(uCadre.x + vC.x * uCadre.z, -1.4, uCadre.y + vC.y * uCadre.w, aCoin.y > .5 ? 0.0 : 1.0); }`;
const SOL_COULEUR = `#version 300 es
precision highp float; in vec2 vC; out vec4 sortie;
void main() { float r = length(vC); float o = smoothstep(1.0, .15, r) * .55; sortie = vec4(vec3(.89, .718, .361) * .05 * smoothstep(1.0, .0, r), o); }`;

/** Cube unité : 6 faces de 2 triangles, position et normale. */
function cube(): Float32Array {
  const d: number[] = [];
  for (let axe = 0; axe < 3; axe++)
    for (const cote of [0, 1]) {
      const u = (axe + 1) % 3;
      const v = (axe + 2) % 3;
      const tour = [[0, 0], [1, 0], [1, 1], [0, 0], [1, 1], [0, 1]] as const;
      for (const [a, b] of cote ? tour : [...tour].reverse()) {
        const p: Vec = [0, 0, 0];
        const n: Vec = [0, 0, 0];
        p[axe] = cote;
        p[u] = a;
        p[v] = b;
        n[axe] = cote ? 1 : -1;
        d.push(...p, ...n);
      }
    }
  return new Float32Array(d);
}

function programme(gl: WebGL2RenderingContext, sommets: string, couleur: string): WebGLProgram {
  const p = gl.createProgram();
  for (const [type, source] of [[gl.VERTEX_SHADER, sommets], [gl.FRAGMENT_SHADER, couleur]] as const) {
    const s = gl.createShader(type);
    if (!s) throw new Error("WebGL");
    gl.shaderSource(s, source);
    gl.compileShader(s);
    gl.attachShader(p, s);
    gl.deleteShader(s);
  }
  gl.linkProgram(p);
  if (!gl.getProgramParameter(p, gl.LINK_STATUS)) throw new Error(gl.getProgramInfoLog(p) ?? "WebGL");
  return p;
}

const PAR_BOITE = 12;
/** Écart, en unités, entre une pièce choisie et son contour. */
const CONTOUR = 0.45;

export class Maquette {
  private readonly gl: WebGL2RenderingContext;
  private readonly boites: WebGLProgram;
  private readonly sol: WebGLProgram;
  private readonly instances: WebGLBuffer;
  private readonly lieux = new Map<string, WebGLUniformLocation | null>();
  private liste: PcBoite[] = [];
  private centre: Vec = [0, 0, 0];
  private portee = 1;
  private zoom = 1;
  private decalage: Point = { x: 0, y: 0 };
  private emprise = { x: 0, z: 0, l: 1, p: 1 };
  private l = 1;
  private h = 1;

  constructor(private readonly toile: HTMLCanvasElement) {
    const gl = toile.getContext("webgl2", { antialias: true, stencil: true, alpha: true, premultipliedAlpha: true });
    if (!gl) throw new Error("WebGL 2 absent");
    this.gl = gl;
    this.boites = programme(gl, SOMMETS, COULEUR);
    this.sol = programme(gl, SOL_SOMMETS, SOL_COULEUR);

    const forme = gl.createBuffer();
    gl.bindVertexArray(gl.createVertexArray());
    gl.bindBuffer(gl.ARRAY_BUFFER, forme);
    gl.bufferData(gl.ARRAY_BUFFER, cube(), gl.STATIC_DRAW);
    for (const [lieu, debut] of [[0, 0], [1, 12]] as const) {
      gl.enableVertexAttribArray(lieu);
      gl.vertexAttribPointer(lieu, 3, gl.FLOAT, false, 24, debut);
    }
    this.instances = gl.createBuffer();
    gl.bindBuffer(gl.ARRAY_BUFFER, this.instances);
    for (const [lieu, taille, debut] of [[2, 3, 0], [3, 3, 3], [4, 4, 6], [5, 2, 10]] as const) {
      gl.enableVertexAttribArray(lieu);
      gl.vertexAttribPointer(lieu, taille, gl.FLOAT, false, PAR_BOITE * 4, debut * 4);
      gl.vertexAttribDivisor(lieu, 1);
    }
  }

  /** choix : 0 à 1 par pièce ; niveau : 0 normal, 1 à surveiller, 2 trop haut. */
  charge(liste: PcBoite[], choix: (piece: number) => number, niveau: (piece: number) => number): void {
    const { gl } = this;
    this.liste = liste;
    const d = new Float32Array(liste.length * PAR_BOITE);
    liste.forEach((b, i) => {
      d.set([b[1], b[2], b[3], b[4], b[5], b[6], b[7], b[8], b[9], b[10], choix(b[0]), niveau(b[0])], i * PAR_BOITE);
    });
    gl.bindBuffer(gl.ARRAY_BUFFER, this.instances);
    gl.bufferData(gl.ARRAY_BUFFER, d, gl.DYNAMIC_DRAW);
  }

  /** Taille de la toile et volume à montrer. */
  cadre(liste: PcBoite[], camera: Camera, l: number, h: number, dpr: number): void {
    this.liste = liste;
    this.l = l;
    this.h = h;
    this.toile.width = Math.round(l * dpr);
    this.toile.height = Math.round(h * dpr);
    const bas: Vec = [Infinity, Infinity, Infinity];
    const haut: Vec = [-Infinity, -Infinity, -Infinity];
    for (const b of liste)
      for (const i of [0, 1, 2] as const) {
        bas[i] = Math.min(bas[i], b[1 + i] as number);
        haut[i] = Math.max(haut[i], b[4 + i] as number);
      }
    this.centre = [(bas[0] + haut[0]) / 2, (bas[1] + haut[1]) / 2, (bas[2] + haut[2]) / 2];
    this.portee = Math.hypot(haut[0] - bas[0], haut[1] - bas[1], haut[2] - bas[2]) / 2;
    this.emprise = { x: this.centre[0], z: this.centre[2], l: (haut[0] - bas[0]) * 0.72, p: Math.max(26, (haut[2] - bas[2]) * 1.1) };
    this.tourne(camera);
  }

  /** Recadre pour cet angle : tournée, la maquette remplit toujours sa place sans en sortir. */
  tourne(camera: Camera): void {
    this.zoom = 1;
    this.decalage = { x: 0, y: 0 };
    let x1 = Infinity, x2 = -Infinity, y1 = Infinity, y2 = -Infinity;
    for (const b of this.liste)
      for (let i = 0; i < 8; i++) {
        const p = this.projette([b[i & 1 ? 4 : 1], b[i & 2 ? 5 : 2], b[i & 4 ? 6 : 3]], camera, true);
        x1 = Math.min(x1, p.x);
        x2 = Math.max(x2, p.x);
        y1 = Math.min(y1, p.y);
        y2 = Math.max(y2, p.y);
      }
    this.zoom = Math.min((1.88 * this.l) / this.h / (x2 - x1), 1.8 / (y2 - y1));
    this.decalage = { x: (-(x1 + x2) / 2) * this.zoom, y: (-(y1 + y2) / 2) * this.zoom };
  }

  private repere({ lacet, tangage }: Camera) {
    const a = lacet * RAD;
    const t = tangage * RAD;
    const vers: Vec = [Math.sin(a) * Math.cos(t), Math.sin(t), Math.cos(a) * Math.cos(t)];
    const droite: Vec = [Math.cos(a), 0, -Math.sin(a)];
    const haut: Vec = [-Math.sin(a) * Math.sin(t), Math.cos(t), -Math.cos(a) * Math.sin(t)];
    const loin = this.portee * 3.4;
    const oeil: Vec = [this.centre[0] + vers[0] * loin, this.centre[1] + vers[1] * loin, this.centre[2] + vers[2] * loin];
    return { vers, droite, haut, loin, oeil };
  }

  /** Point de l'espace vers l'écran : unités de vue (brut) ou pixels de la page. */
  projette(p: Vec, camera: Camera, brut = false): Point {
    const { vers, droite, haut, loin } = this.repere(camera);
    const d: Vec = [p[0] - this.centre[0], p[1] - this.centre[1], p[2] - this.centre[2]];
    const w = (loin - dot(vers, d)) / loin;
    const x = (dot(droite, d) / w / this.portee) * this.zoom + this.decalage.x;
    const y = (dot(haut, d) / w / this.portee) * this.zoom + this.decalage.y;
    return brut ? { x, y } : { x: ((x * this.h) / this.l + 1) * 0.5 * this.l, y: (1 - y) * 0.5 * this.h };
  }

  /** Pièce sous le pointeur (pixels de la toile) ; -1 dans le vide. */
  sous({ x, y }: Point, camera: Camera): number {
    const { vers, droite, haut, loin, oeil } = this.repere(camera);
    const vx = ((((x / this.l) * 2 - 1) * this.l) / this.h - this.decalage.x) / this.zoom;
    const vy = (1 - (y / this.h) * 2 - this.decalage.y) / this.zoom;
    const k = this.portee / loin;
    const vise = (i: 0 | 1 | 2) => (droite[i] * vx + haut[i] * vy) * k - vers[i];
    const rayon: Vec = [vise(0), vise(1), vise(2)];
    let piece = -1;
    let pres = Infinity;
    for (const b of this.liste) {
      let entre = 0;
      let sort = Infinity;
      for (const i of [0, 1, 2] as const) {
        const a = ((b[1 + i] as number) - oeil[i]) / rayon[i];
        const c = ((b[4 + i] as number) - oeil[i]) / rayon[i];
        entre = Math.max(entre, Math.min(a, c));
        sort = Math.min(sort, Math.max(a, c));
      }
      if (entre <= sort && entre < pres) {
        pres = entre;
        piece = b[0];
      }
    }
    return piece;
  }

  dessine(camera: Camera, temps: number): void {
    const { gl } = this;
    const { vers, droite, haut, loin, oeil } = this.repere(camera);
    const large = this.l / this.h;
    const f = (loin / this.portee) * this.zoom;
    const { x: dx, y: dy } = this.decalage;
    const pres = Math.max(1, loin - this.portee * 1.4);
    const fond = loin + this.portee * 1.8;
    const ligne = (v: Vec) => -dot(v, oeil);
    // clip.w est la profondeur ; le décalage de cadrage s'y multiplie pour rester constant à l'écran.
    const w: Vec = [-vers[0], -vers[1], -vers[2]];
    const ww = dot(vers, oeil);
    const m = new Float32Array(16);
    const za = (fond + pres) / (fond - pres);
    const zb = (-2 * fond * pres) / (fond - pres);
    for (const i of [0, 1, 2] as const) {
      m[i * 4] = (droite[i] * f + w[i] * dx) / large;
      m[i * 4 + 1] = haut[i] * f + w[i] * dy;
      m[i * 4 + 2] = w[i] * za;
      m[i * 4 + 3] = w[i];
    }
    m[12] = (ligne(droite) * f + ww * dx) / large;
    m[13] = ligne(haut) * f + ww * dy;
    m[14] = ww * za + zb;
    m[15] = ww;

    gl.viewport(0, 0, this.toile.width, this.toile.height);
    gl.clearColor(0, 0, 0, 0);
    gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT | gl.STENCIL_BUFFER_BIT);
    gl.enable(gl.BLEND);
    gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA);

    gl.useProgram(this.sol);
    gl.disable(gl.DEPTH_TEST);
    gl.uniformMatrix4fv(this.lieu(this.sol, "uVue"), false, m);
    gl.uniform4f(this.lieu(this.sol, "uCadre"), this.emprise.x, this.emprise.z, this.emprise.l, this.emprise.p);
    // Faces du dessous du cube unité : un seul carré posé au sol.
    gl.drawArrays(gl.TRIANGLES, 12, 6);

    const n = this.liste.length;
    gl.useProgram(this.boites);
    gl.enable(gl.DEPTH_TEST);
    gl.uniformMatrix4fv(this.lieu(this.boites, "uVue"), false, m);
    gl.uniform3f(this.lieu(this.boites, "uOeil"), ...oeil);
    gl.uniform1f(this.lieu(this.boites, "uTemps"), temps);
    const passe = (gonfle: number, contour: [number, number, number, number]) => {
      gl.uniform1i(this.lieu(this.boites, "uChoisies"), contour[3] > 0 ? 1 : 0);
      gl.uniform1f(this.lieu(this.boites, "uGonfle"), gonfle);
      gl.uniform4f(this.lieu(this.boites, "uContour"), ...contour);
      gl.drawArraysInstanced(gl.TRIANGLES, 0, 36, n);
    };
    passe(0, [0, 0, 0, 0]);

    // Contour : la silhouette de la pièce est notée au pochoir, puis sa version élargie ne peint que ce qui dépasse.
    gl.disable(gl.DEPTH_TEST);
    gl.enable(gl.STENCIL_TEST);
    gl.stencilOp(gl.KEEP, gl.KEEP, gl.REPLACE);
    gl.stencilFunc(gl.ALWAYS, 1, 255);
    gl.colorMask(false, false, false, false);
    passe(0, [1, 1, 1, 1]);
    gl.colorMask(true, true, true, true);
    gl.stencilFunc(gl.NOTEQUAL, 1, 255);
    passe(CONTOUR, [0.949, 0.812, 0.522, 1]);
    passe(CONTOUR * 2.6, [0.89, 0.718, 0.361, 0.22]);
    gl.disable(gl.STENCIL_TEST);
  }

  private lieu(p: WebGLProgram, nom: string): WebGLUniformLocation | null {
    const cle = (p === this.sol ? "s:" : "b:") + nom;
    let l = this.lieux.get(cle);
    if (l === undefined) {
      l = this.gl.getUniformLocation(p, nom);
      this.lieux.set(cle, l);
    }
    return l;
  }

  libere(): void {
    this.gl.deleteBuffer(this.instances);
    this.gl.deleteProgram(this.boites);
    this.gl.deleteProgram(this.sol);
  }
}

const dot = (a: Vec, b: Vec) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
