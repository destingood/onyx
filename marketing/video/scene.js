// Stand de tir de démonstration : un décor à nous, calculé image par image. Aucun extrait d'un jeu du commerce.
// Une boucle = 1,5 s de jeu, ralentie 4 fois (6 s de vidéo).
(function () {
  var FRAG = `#version 300 es
precision highp float;
out vec4 sortie;
uniform vec2 R; uniform float T;
uniform vec3 oeil; uniform float cap, site, roulis, recul, eclair, inertie, pasv;
uniform vec4 impact;
const float L = 9.0;
const vec3 HA = vec3(-1.55, 0.0, 6.6), HB = vec3(1.6, 0.0, 11.2), HC = vec3(-0.35, 0.0, 15.6);
const float TA = 0.25, TB = 0.55, TC = 0.82;
float lueur;

mat2 rot(float a) { float c = cos(a), s = sin(a); return mat2(c, -s, s, c); }
float h21(vec2 p) { p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }
float bruit(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(h21(i), h21(i + vec2(1, 0)), f.x), mix(h21(i + vec2(0, 1)), h21(i + 1.0), f.x), f.y); }
float fbm(vec2 p) { return bruit(p) * 0.55 + bruit(p * 2.3 + 7.1) * 0.3 + bruit(p * 5.1 + 3.7) * 0.15; }
float bte(vec3 p, vec3 b, float r) { vec3 q = abs(p) - b + r; return length(max(q, 0.0)) + min(max(q.x, max(q.y, q.z)), 0.0) - r; }
float cap3(vec3 p, vec3 a, vec3 b, float r) { vec3 pa = p - a, ba = b - a; return length(pa - ba * clamp(dot(pa, ba) / dot(ba, ba), 0.0, 1.0)) - r; }
float octo(vec2 p, float r) { p = abs(p); return max(max(p.x, p.y), (p.x + p.y) * 0.7071) - r; }
vec2 plus(vec2 a, vec2 b) { return a.x < b.x ? a : b; }

// Cible : plaque octogonale sur pied, qui bascule quand elle est touchée. z0 = place dans le motif, qui se répète.
vec2 cible(vec3 p, vec3 base, float quand) {
  float k = round((p.z - base.z) / L);
  vec3 q = p - base - vec3(0, 0, k * L);
  float d = (T - (k + quand)) * 1.5;
  float a = d < 0.0 ? 0.0 : 1.42 * (1.0 - exp(-d * 11.0) * cos(d * 26.0));
  vec2 res = vec2(bte(q - vec3(0, 0.05, 0), vec3(0.26, 0.05, 0.16), 0.02), 5.0);
  q.y -= 0.32; q.yz = rot(-a) * q.yz;
  float pied = bte(q - vec3(0, 0.25, 0.02), vec3(0.035, 0.45, 0.02), 0.01);
  res = plus(res, vec2(pied, 5.0));
  vec2 c = q.xy - vec2(0, 1.12);
  float o = octo(c, 0.43);
  float plaque = max(o, abs(q.z) - 0.025) - 0.006;
  float m = 6.0;
  float an = abs(octo(c, 0.33)) - 0.028, coeur = octo(c, 0.105);
  if (min(an, coeur) < 0.0 && q.z < 0.0) m = d < 0.0 ? 7.0 : 8.0;
  return plus(res, vec2(plaque, m));
}

vec2 monde(vec3 p) {
  vec2 r = vec2(p.y, 1.0);
  r = plus(r, vec2(3.3 - p.y, 2.0));
  r = plus(r, vec2(2.9 - abs(p.x), 2.0));
  float z = mod(p.z, 4.5) - 2.25;
  vec3 s = vec3(abs(p.x), p.y, z);
  r = plus(r, vec2(bte(s - vec3(2.82, 1.65, 0), vec3(0.34, 1.7, 0.36), 0.05), 2.0));
  r = plus(r, vec2(bte(s - vec3(2.9, 0.16, 0), vec3(0.22, 0.16, 3.0), 0.02), 5.0));
  r = plus(r, vec2(bte(s - vec3(2.47, 1.6, 0), vec3(0.02, 1.15, 0.035), 0.01), 3.0));
  r = plus(r, vec2(bte(vec3(p.x, p.y - 3.24, z), vec3(1.15, 0.05, 0.09), 0.02), 4.0));
  r = plus(r, vec2(bte(vec3(abs(p.x) - 1.75, p.y - 3.05, z * 0.0), vec3(0.09, 0.09, 1.0), 0.03), 5.0));
  float zz = mod(p.z, L);
  vec3 q = vec3(p.x - 1.95, p.y - 0.42, zz - 5.3); q.xz = rot(0.28) * q.xz;
  r = plus(r, vec2(bte(q, vec3(0.42), 0.03), 9.0));
  q = vec3(p.x - 1.98, p.y - 1.08, zz - 5.36); q.xz = rot(-0.2) * q.xz;
  r = plus(r, vec2(bte(q, vec3(0.3, 0.24, 0.3), 0.03), 9.0));
  q = vec3(p.x + 2.0, p.y - 0.36, zz - 1.6); q.xz = rot(-0.35) * q.xz;
  r = plus(r, vec2(bte(q, vec3(0.5, 0.36, 0.36), 0.03), 9.0));
  r = plus(r, cible(p, HA, TA));
  r = plus(r, cible(p, HB, TB));
  r = plus(r, cible(p, HC, TC));
  return r;
}
vec3 normale(vec3 p) { vec2 e = vec2(0.0012, -0.0012); return normalize(e.xyy * monde(p + e.xyy).x + e.yyx * monde(p + e.yyx).x + e.yxy * monde(p + e.yxy).x + e.xxx * monde(p + e.xxx).x); }
float ombre(vec3 o, vec3 d, float loin) { float r = 1.0, t = 0.04; for (int i = 0; i < 64; i++) { float h = monde(o + d * t).x; r = min(r, 26.0 * h / t); t += clamp(h * 0.6, 0.02, 0.16); if (r < 0.01 || t > loin) break; } return clamp(r, 0.0, 1.0); }
float creux(vec3 p, vec3 n) { float o = 0.0, s = 1.0; for (int i = 1; i < 6; i++) { float h = 0.07 * float(i); o += (h - monde(p + n * h).x) * s; s *= 0.72; } return clamp(1.0 - 1.5 * o, 0.0, 1.0); }

vec3 matiere(float m, vec3 p, out float brille) {
  brille = 0.25;
  if (m < 1.5) { float f = fbm(p.xz * vec2(1.6, 0.7)); brille = 0.55 + 0.45 * smoothstep(0.35, 0.65, f); vec3 c = mix(vec3(0.045, 0.042, 0.04), vec3(0.085, 0.078, 0.07), f);
    float bande = smoothstep(0.045, 0.03, abs(abs(p.x) - 2.05)); return mix(c, vec3(0.55, 0.37, 0.12), bande * (0.55 + 0.45 * bruit(p.xz * 9.0))); }
  if (m < 2.5) { float f = fbm(p.zy * vec2(1.2, 1.7) + p.x); vec3 c = mix(vec3(0.058, 0.057, 0.058), vec3(0.088, 0.086, 0.086), f);
    if (abs(p.x) > 2.85) { vec2 j = abs(vec2(fract(p.z / 1.125) - 0.5, (p.y - 1.15) / 1.125)); float l = min(0.5 - j.x, j.y) * 1.125; brille = 0.4; c *= mix(0.35, 1.0, smoothstep(0.006, 0.022, l)); }
    return c; }
  if (m < 5.5) return vec3(0.06, 0.058, 0.056);
  if (m < 6.5) { brille = 0.6; return vec3(0.10, 0.095, 0.09); }
  if (m < 8.5) return vec3(0.5, 0.36, 0.14);
  float f = fbm(p.xy * 3.0 + p.z); return mix(vec3(0.055, 0.054, 0.055), vec3(0.085, 0.082, 0.08), f);
}
vec3 emet(float m) {
  if (m > 2.5 && m < 3.5) return vec3(1.0, 0.66, 0.24) * 2.6;
  if (m > 3.5 && m < 4.5) return vec3(1.0, 0.92, 0.8) * 5.0;
  if (m > 6.5 && m < 7.5) return vec3(1.0, 0.68, 0.22) * 2.1;
  if (m > 7.5 && m < 8.5) return vec3(0.35, 0.95, 0.6) * 0.75;
  return vec3(0);
}
vec3 eclaire(vec3 p, vec3 n, vec3 v, float m, bool fin) {
  float br; vec3 a = matiere(m, p, br), e = emet(m);
  vec3 c = a * vec3(0.055, 0.05, 0.05) * (0.6 + 0.4 * n.y);
  float base = floor(p.z / 4.5);
  for (int i = -1; i <= 1; i++) {
    float z = (base + float(i)) * 4.5 + 2.25;
    vec3 l = vec3(clamp(p.x, -1.1, 1.1), 3.12, z) - p; float d2 = dot(l, l); l /= sqrt(d2);
    float nl = max(dot(n, l), 0.0) * smoothstep(-0.1, 0.35, l.y);
    if (nl > 0.002) { float s = fin ? ombre(p + n * 0.01, l, sqrt(d2) - 0.15) : 1.0; vec3 hh = normalize(l - v);
      c += (a * nl + br * 0.10 * pow(max(dot(n, hh), 0.0), 48.0)) * vec3(1.0, 0.95, 0.88) * 6.6 * s / (0.6 + d2); }
    for (float k = -1.0; k < 2.0; k += 2.0) {
      vec3 g = vec3(k * 2.4, clamp(p.y, 0.5, 2.7), z) - p; float g2 = dot(g, g); g /= sqrt(g2);
      c += a * max(dot(n, g), 0.0) * vec3(1.0, 0.62, 0.22) * 0.85 / (0.35 + g2); }
  }
  vec3 f = oeil + vec3(0, -0.1, 0) - p; float f2 = dot(f, f); c += a * max(dot(n, normalize(f)), 0.0) * vec3(1.0, 0.7, 0.35) * eclair * 5.0 / (1.0 + f2);
  return c * (fin ? creux(p, n) : 0.8) + e;
}
float marche(vec3 o, vec3 d, int pas, float loin, out float m) {
  float t = 0.02; m = 0.0; lueur = 0.0;
  for (int i = 0; i < pas; i++) { vec2 h = monde(o + d * t); if ((h.y > 2.5 && h.y < 4.5) || (h.y > 6.5 && h.y < 7.5)) lueur += 0.006 / (0.02 + h.x * h.x * 22.0) * min(h.x, 0.3) * 4.0; if (h.x < 0.0008 * t + 0.0004) { m = h.y; return t; } t += h.x * 0.92; if (t > loin) break; }
  return -1.0;
}
vec3 brume(vec3 c, float t) { return mix(vec3(0.030, 0.023, 0.016), c, exp(-t * 0.062)); }

// Arme : dans le repère de la caméra, elle suit la vue avec un léger retard.
vec2 arme(vec3 p) {
  p -= vec3(0.155 + inertie * 0.05, -0.165 + pasv * 0.006 - abs(inertie) * 0.012, 0.36 - recul * 0.055);
  p.yz = rot(-recul * 0.07) * p.yz; p.xz = rot(-0.035 + inertie * 0.09) * p.xz; p.xy = rot(inertie * 0.12) * p.xy;
  vec2 r = vec2(bte(p, vec3(0.026, 0.034, 0.16), 0.008), 1.0);
  r = plus(r, vec2(bte(p - vec3(0, 0.006, 0.27), vec3(0.024, 0.024, 0.13), 0.01), 2.0));
  r = plus(r, vec2(bte(p - vec3(0, 0.04, 0.12), vec3(0.011, 0.007, 0.26), 0.002), 1.0));
  r = plus(r, vec2(cap3(p, vec3(0, 0.008, 0.38), vec3(0, 0.008, 0.52), 0.0095), 1.0));
  r = plus(r, vec2(cap3(p, vec3(0, 0.008, 0.52), vec3(0, 0.008, 0.575), 0.0165), 2.0));
  float vis = bte(p - vec3(0, 0.083, 0.03), vec3(0.027, 0.029, 0.034), 0.009); vis = max(vis, -bte(p - vec3(0, 0.085, 0.03), vec3(0.02, 0.021, 0.08), 0.007));
  r = plus(r, vec2(vis, 1.0));
  vec3 q = p - vec3(0, -0.095, 0.05); q.yz = rot(0.22) * q.yz; r = plus(r, vec2(bte(q, vec3(0.017, 0.07, 0.03), 0.006), 2.0));
  q = p - vec3(0, -0.07, -0.11); q.yz = rot(-0.38) * q.yz; r = plus(r, vec2(bte(q, vec3(0.018, 0.055, 0.022), 0.009), 2.0));
  r = plus(r, vec2(bte(p - vec3(0.0265, 0.006, 0.05), vec3(0.0015, 0.004, 0.10), 0.001), 3.0));
  r = plus(r, vec2(bte(p - vec3(-0.0265, 0.006, 0.05), vec3(0.0015, 0.004, 0.10), 0.001), 3.0));
  // Mains gantées et avant-bras.
  float g = cap3(p, vec3(0.012, -0.075, -0.115), vec3(0.02, -0.055, -0.07), 0.034); g = min(g, cap3(p, vec3(0.022, -0.095, -0.13), vec3(0.13, -0.24, -0.34), 0.043));
  g = min(g, cap3(p, vec3(-0.018, -0.028, 0.24), vec3(-0.012, -0.032, 0.31), 0.031)); g = min(g, cap3(p, vec3(-0.035, -0.055, 0.25), vec3(-0.2, -0.26, 0.02), 0.042));
  return plus(r, vec2(g, 4.0));
}
vec3 peintArme(vec3 p, vec3 d, float m) {
  vec2 e = vec2(0.0006, -0.0006); vec3 n = normalize(e.xyy * arme(p + e.xyy).x + e.yyx * arme(p + e.yyx).x + e.yxy * arme(p + e.yxy).x + e.xxx * arme(p + e.xxx).x);
  float ph = cos(6.2832 * (oeil.z / 4.5 - 0.5)); float haut = 0.55 + 0.45 * ph;
  vec3 a = m < 1.5 ? vec3(0.055, 0.053, 0.052) : m < 2.5 ? vec3(0.032, 0.031, 0.031) : m < 3.5 ? vec3(0.8, 0.55, 0.2) : mix(vec3(0.05, 0.046, 0.042), vec3(0.075, 0.068, 0.06), bruit(p.xy * 90.0 + p.z * 60.0));
  vec3 l = normalize(vec3(-0.15, 1.0, 0.25 * ph)), h = normalize(l - d);
  vec3 c = a * (0.10 + max(dot(n, l), 0.0) * vec3(1.0, 0.95, 0.88) * 1.7 * haut);
  if (m < 2.5) c += pow(max(dot(n, h), 0.0), 36.0) * vec3(1.0, 0.9, 0.75) * 0.42 * haut;
  float ph2 = cos(6.2832 * (oeil.z / 4.5 - 0.42));
  c += (a * 1.8 + (m < 2.5 ? 0.03 : 0.004)) * (pow(max(dot(n, vec3(-0.92, 0.1, 0.35)), 0.0), 2.0) + pow(max(dot(n, vec3(0.92, 0.1, 0.35)), 0.0), 2.0)) * vec3(1.0, 0.6, 0.2) * (0.40 + 0.35 * ph2);
  if (m > 2.5 && m < 3.5) c += vec3(1.0, 0.66, 0.24) * 0.5;
  c += a * max(dot(n, vec3(0, 0.25, 0.97)), 0.0) * vec3(1.0, 0.7, 0.35) * eclair * 2.4;
  return c;
}

void main() {
  vec2 u = (gl_FragCoord.xy * 2.0 - R) / R.y; vec2 u0 = u;
  u = rot(roulis) * u;
  vec3 dl = normalize(vec3(u, 1.62)), d = dl;
  d.yz = rot(site) * d.yz; d.xz = rot(cap) * d.xz;
  float m; float t = marche(oeil, d, 150, 46.0, m); float lu = lueur;
  vec3 c = vec3(0.030, 0.023, 0.016);
  if (t > 0.0) {
    vec3 p = oeil + d * t, n = normale(p); c = eclaire(p, n, d, m, true);
    if (m < 1.5 || (m > 5.5 && m < 6.5)) {
      float br; matiere(m, p, br); vec3 nr = normalize(n + (m < 1.5 ? vec3(bruit(p.xz * 11.0) - 0.5, 0, bruit(p.xz * 11.0 + 9.0) - 0.5) * 0.016 : vec3(0)));
      vec3 r = reflect(d, nr); float m2, t2 = marche(p + n * 0.012, r, 64, 24.0, m2); float lr = lueur;
      vec3 cr = vec3(0.03, 0.023, 0.016); if (t2 > 0.0) { vec3 p2 = p + r * t2; cr = brume(eclaire(p2, normale(p2), r, m2, false), t2); }
      cr = min(cr, 2.6) + lr * vec3(1.0, 0.68, 0.3) * 0.12;
      c += cr * br * mix(0.10, 0.75, pow(1.0 - max(dot(-d, n), 0.0), 3.5)); }
    c = brume(c, t);
  }
  c += lu * vec3(1.0, 0.7, 0.34) * 0.16;
  // Éclat à l'impact.
  if (impact.w > 0.0) { vec3 v = impact.xyz - oeil; float a = dot(v, d); float dist = length(v - d * a); if (t < 0.0 || a < t + 0.6) { c += vec3(1.0, 0.72, 0.3) * impact.w * (0.012 / (0.002 + dist * dist * 3.0)) * 0.35; } }
  // Arme par-dessus.
  float ta = 0.05; bool touche = false; vec2 ha = vec2(0);
  if (u0.y < 0.25 && u0.x > -0.9) for (int i = 0; i < 90; i++) { ha = arme(dl * ta); if (ha.x < 0.0003) { touche = true; break; } ta += ha.x * 0.85; if (ta > 1.6) break; }
  if (touche) c = peintArme(dl * ta, dl, ha.y);
  // Flamme au bout du canon.
  if (eclair > 0.001) { vec2 b = vec2(0.262, -0.262) * 1.0; vec2 q = u - b; float an = atan(q.y, q.x); float ray = 0.6 + 0.4 * cos(an * 5.0 + 1.3); c += vec3(1.0, 0.7, 0.32) * eclair * (0.006 / (0.0016 + dot(q, q)) * ray * 0.55 + 0.10 * exp(-dot(q, q) * 7.0)); }
  c *= 1.0 - 0.30 * dot(u0 * vec2(0.52, 0.8), u0 * vec2(0.52, 0.8));
  c *= 1.45; c = (c * (2.51 * c + 0.03)) / (c * (2.43 * c + 0.59) + 0.14);
  c = pow(clamp(c, 0.0, 1.0), vec3(1.0 / 2.2));
  // Viseur.
  vec2 v = abs(u0); float vi = step(v.x, 0.0045) * step(0.014, v.y) * step(v.y, 0.042) + step(v.y, 0.0045) * step(0.014, v.x) * step(v.x, 0.042) + step(length(v), 0.005);
  c = mix(c, vec3(1.0, 0.93, 0.78), clamp(vi, 0.0, 1.0) * 0.92);
  sortie = vec4(c + (h21(gl_FragCoord.xy) - 0.5) / 255.0, 1);
}`;

  var toile = document.createElement('canvas'), gl, prog, lieu = {};
  function prepare(w, h) {
    toile.width = w; toile.height = h;
    gl = toile.getContext('webgl2', { preserveDrawingBuffer: true, antialias: false, powerPreference: 'high-performance' });
    prog = gl.createProgram();
    [[gl.VERTEX_SHADER, '#version 300 es\nvoid main(){vec2 p=vec2(gl_VertexID==1?3.:-1.,gl_VertexID==2?3.:-1.);gl_Position=vec4(p,0,1);}'], [gl.FRAGMENT_SHADER, FRAG]].forEach(function (s) {
      var x = gl.createShader(s[0]); gl.shaderSource(x, s[1]); gl.compileShader(x); if (!gl.getShaderParameter(x, gl.COMPILE_STATUS)) throw new Error(gl.getShaderInfoLog(x)); gl.attachShader(prog, x); });
    gl.linkProgram(prog); if (!gl.getProgramParameter(prog, gl.LINK_STATUS)) throw new Error(gl.getProgramInfoLog(prog));
    gl.useProgram(prog); gl.viewport(0, 0, w, h);
    ['R', 'T', 'oeil', 'cap', 'site', 'roulis', 'recul', 'eclair', 'inertie', 'pasv', 'impact'].forEach(function (n) { lieu[n] = gl.getUniformLocation(prog, n); });
  }
  var L = 9, tirs = [0.25, 0.55, 0.82], cibles = [[-1.55, 1.44, 6.6], [1.6, 1.44, 11.2], [-0.35, 1.44, 15.6]];
  function lisse(a, b, x) { x = Math.min(1, Math.max(0, (x - a) / (b - a))); return x * x * x * (x * (x * 6 - 15) + 10); }
  // Regard à l'instant t (0 à 1) : devant soi, puis chaque cible, puis devant soi. Même valeur en 0 et en 1.
  function regard(t) {
    var z = L * t, vise = function (c) { return [Math.atan2(c[0], c[2] - z), Math.atan2(c[1] - 1.62, Math.hypot(c[0], c[2] - z))]; };
    var a = vise(cibles[0]), b = vise(cibles[1]), c = vise(cibles[2]);
    var p0 = lisse(0.10, 0.215, t), p1 = lisse(0.33, 0.50, t), p2 = lisse(0.63, 0.77, t), p3 = lisse(0.87, 1, t);
    return [0, 1].map(function (i) { var v = a[i] * p0; v += (b[i] - v) * p1; v += (c[i] - v) * p2; return v * (1 - p3); });
  }
  window.SCENE = {
    prepare: prepare, toile: toile,
    image: function (t) {
      var g = regard(t), e = 0.004, av = regard((t - e + 1) % 1), ap = regard((t + e) % 1), vit = (ap[0] - av[0]) / (2 * e);
      var recul = 0, eclair = 0, imp = [0, 0, 0, 0];
      tirs.forEach(function (s, i) { var d = (t - s) * 1.5; if (d < 0) return; recul += Math.exp(-d * 13) * Math.min(1, d * 90); eclair += Math.exp(-d * 48); if (d < 0.14) imp = cibles[i].concat([Math.exp(-d * 30) * 1.0]); });
      var b = Math.sin(4 * Math.PI * t), b2 = Math.cos(8 * Math.PI * t);
      gl.uniform2f(lieu.R, toile.width, toile.height); gl.uniform1f(lieu.T, t);
      gl.uniform3f(lieu.oeil, 0.035 * b, 1.62 + 0.018 * b2, L * t);
      gl.uniform1f(lieu.cap, g[0]); gl.uniform1f(lieu.site, g[1] + recul * 0.014); gl.uniform1f(lieu.roulis, -vit * 0.006 + 0.004 * b);
      gl.uniform1f(lieu.recul, recul); gl.uniform1f(lieu.eclair, eclair); gl.uniform1f(lieu.inertie, Math.max(-1, Math.min(1, -vit * 0.16))); gl.uniform1f(lieu.pasv, b2);
      gl.uniform4f(lieu.impact, imp[0], imp[1], imp[2], imp[3]);
      gl.drawArrays(gl.TRIANGLES, 0, 3);
      return toile;
    }
  };
})();
