import { Effect } from "postprocessing";
import { Matrix3, Uniform, Vector3 } from "three";
import { type Apercu, COURBE_NEUTRE, type Courbe, matriceDaltonisme } from "@/lib/filtre";

/** La courbe se calcule en sRGB, comme la rampe de la carte graphique ; le daltonisme en lumière linéaire. */
const SHADER = /* glsl */ `
uniform float uContraste;
uniform float uDose;
uniform float uVibrance;
uniform float uNettete;
uniform float uPartage;
uniform vec3 uGamma;
uniform vec3 uGain;
uniform mat3 uDalton;

vec3 enS(vec3 c) {
  return mix(c * 12.92, 1.055 * pow(max(c, vec3(0.0)), vec3(1.0 / 2.4)) - 0.055, step(0.0031308, c));
}
vec3 enL(vec3 c) {
  return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c));
}

void mainImage(const in vec4 inputColor, const in vec2 uv, out vec4 outputColor) {
  vec3 autour = 0.25 * (texture2D(inputBuffer, uv + vec2(texelSize.x, 0.0)).rgb + texture2D(inputBuffer, uv - vec2(texelSize.x, 0.0)).rgb
    + texture2D(inputBuffer, uv + vec2(0.0, texelSize.y)).rgb + texture2D(inputBuffer, uv - vec2(0.0, texelSize.y)).rgb);
  vec3 c = inputColor.rgb + clamp(texture2D(inputBuffer, uv).rgb - autour, -0.2, 0.2) * uNettete * 1.5;
  c = clamp(uDalton * clamp(c, 0.0, 1.0), 0.0, 1.0);
  vec3 s = enS(c);
  float ecart = max(s.r, max(s.g, s.b)) - min(s.r, min(s.g, s.b));
  s = clamp(mix(vec3(dot(s, vec3(0.2126, 0.7152, 0.0722))), s, 1.0 + uVibrance * (1.0 - ecart)), 0.0, 1.0);
  vec3 y = clamp((s - 0.5) * uContraste + 0.5, 0.0, 1.0);
  y = clamp(pow(y, 1.0 / uGamma) * uGain, 0.0, 1.0);
  vec3 f = enL(mix(s, y, uDose));
  outputColor = vec4(uv.x < uPartage ? inputColor.rgb : f, inputColor.a);
}
`;

export class FiltreEffet extends Effect {
  constructor() {
    super("FiltreOnyx", SHADER, {
      uniforms: new Map<string, Uniform>([
        ["uContraste", new Uniform(COURBE_NEUTRE.contraste)],
        ["uDose", new Uniform(0)],
        ["uVibrance", new Uniform(0)],
        ["uNettete", new Uniform(0)],
        ["uPartage", new Uniform(0)],
        ["uGamma", new Uniform(new Vector3(1, 1, 1))],
        ["uGain", new Uniform(new Vector3(1, 1, 1))],
        ["uDalton", new Uniform(new Matrix3())],
      ]),
    });
  }

  regle(c: Courbe, a: Apercu, partage: number) {
    const u = (nom: string) => this.uniforms.get(nom)!;
    u("uContraste").value = c.contraste;
    u("uDose").value = c.dose;
    u("uVibrance").value = a.vibrance / 100;
    u("uNettete").value = a.nettete / 100;
    u("uPartage").value = partage;
    (u("uGamma").value as Vector3).fromArray(c.gamma);
    (u("uGain").value as Vector3).fromArray(c.gain);
    (u("uDalton").value as Matrix3).set(...(matriceDaltonisme(a.daltonisme) as [number, number, number, number, number, number, number, number, number]));
  }
}
