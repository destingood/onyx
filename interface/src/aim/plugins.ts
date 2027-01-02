import { z } from "zod";
import { MODE_NEUTRE } from "@/data/modesVisee";
import { t } from "@/lib/langue";
import { BORNES, type Viseur } from "@/lib/viseur";
import type { Mode } from "./types";

// La CSP de la page interdit « new Function » : zod doit valider sans générer de code.
z.config({ jitless: true });

export const VERSION_SCHEMA = 1;
export const TAILLE_MAX = 256 * 1024;

const nb = (min: number, max: number) => z.number().min(min).max(max);
const entier = (min: number, max: number) => z.number().int().min(min).max(max);
const couleur = z.string().regex(/^#[0-9a-fA-F]{6}$/);
const nom = z.string().trim().min(1).max(48);
const id = z.string().regex(/^[a-zA-Z0-9_-]{1,64}$/);
const difficulte = z.enum(["facile", "moyen", "difficile", "cauchemar"]);
const palier = nb(0, 1_000_000);

export const schemaMode = z
  .strictObject({
    id,
    nom,
    description: z.string().max(240),
    categorie: z.enum(["clics", "suivi", "changement", "reaction", "decalages", "precision"]),
    tir: z.enum(["clic", "maintenu"]),
    forme: z.enum(["sphere", "tete", "mannequin"]),
    nombre: entier(1, 12),
    duree: z.union([z.literal(0), entier(10, 600)]),
    rayonMin: nb(0.05, 2),
    rayonMax: nb(0.05, 2),
    distance: nb(3, 40),
    zoneH: nb(0, 150),
    zoneV: nb(0, 70),
    hauteur: nb(-1.5, 6),
    ecartMin: nb(0, 120),
    ecartMax: nb(1, 180),
    placement: z.enum(["zone", "grille"]),
    vague: z.boolean(),
    alterne: z.boolean(),
    deplacement: z.enum(["fixe", "lineaire", "sinus", "aleatoire", "vertical"]),
    vitesse: nb(0, 15),
    strafeMin: nb(0.05, 10),
    strafeMax: nb(0.05, 10),
    pv: entier(0, 500),
    cadence: nb(1, 30),
    vie: nb(0, 30),
    retrecit: z.boolean(),
    attenteMin: nb(0, 10),
    attenteMax: nb(0, 10),
    teteSeule: z.boolean(),
    unTir: z.boolean(),
    couvert: z.enum(["aucun", "mur", "passage", "angles", "caisses"]),
    paliers: z.tuple([palier, palier, palier, palier, palier, palier]).optional(),
  })
  .check((c) => {
    const m = c.value;
    const faute = (path: string, message: string) => c.issues.push({ code: "custom", message, path: [path], input: m });
    if (m.rayonMin > m.rayonMax) faute("rayonMin", t("plus grand que le maximum"));
    if (m.ecartMin > m.ecartMax) faute("ecartMin", t("plus grand que le maximum"));
    if (m.strafeMin > m.strafeMax) faute("strafeMin", t("plus grand que le maximum"));
    if (m.attenteMin > m.attenteMax) faute("attenteMin", t("plus grand que le maximum"));
    if (m.retrecit && m.vie <= 0) faute("vie", t("une cible qui rétrécit a besoin d'une durée de vie"));
    if (m.tir === "clic" && m.pv < 1) faute("pv", t("au moins 1 quand on tire au clic"));
    if (m.teteSeule && m.forme === "sphere") faute("teteSeule", t("une sphère n'a pas de tête"));
    if (m.couvert !== "aucun" && m.vitesse <= 0) faute("vitesse", t("une cible cachée doit bouger pour sortir"));
    if (m.paliers?.some((p, i) => i > 0 && p <= m.paliers![i - 1]!)) faute("paliers", t("chaque palier doit dépasser le précédent"));
  });

const schemaEtape = z.strictObject({ mode: id, difficulte, secondes: entier(10, 600) });
export const schemaPlaylist = z.strictObject({ id, nom, description: z.string().max(240), etapes: z.array(schemaEtape).min(1).max(30) });

const borne = (b: readonly [number, number]) => nb(b[0], b[1]);
export const schemaViseur = z.strictObject({
  forme: entier(0, 4),
  couleur,
  taille: borne(BORNES.taille),
  epaisseur: borne(BORNES.epaisseur),
  ecart: borne(BORNES.ecart),
  point: borne(BORNES.point),
  opacite: borne(BORNES.opacite),
  lisere: z.boolean(),
});

/** Un son est une recette, jamais un fichier. */
export const schemaSon = z.strictObject({
  onde: z.enum(["sine", "triangle", "square", "sawtooth", "bruit"]),
  freq: nb(40, 12000),
  freqFin: nb(40, 12000),
  duree: nb(0.01, 0.6),
  volume: nb(0, 1),
});
export const schemaSons = z.strictObject({ corps: schemaSon, tete: schemaSon, abattue: schemaSon, rate: schemaSon });
export const schemaHitmarker = z.strictObject({ forme: z.enum(["croix", "point", "cercle"]), taille: nb(4, 40), couleur, couleurTete: couleur, ms: nb(30, 400) });
export const schemaTheme = z.strictObject({ nom, murs: couleur, sol: couleur, lignes: couleur, cible: couleur.optional() });

const entete = { schemaVersion: z.literal(VERSION_SCHEMA) };
const schemaPack = z.strictObject({
  ...entete,
  type: z.literal("pack"),
  id,
  nom,
  description: z.string().max(240),
  sons: schemaSons.optional(),
  hitmarker: schemaHitmarker.optional(),
  theme: schemaTheme.optional(),
  modes: z.array(schemaMode).max(40).optional(),
  playlists: z.array(schemaPlaylist).max(20).optional(),
});

const schemaPlugin = z.discriminatedUnion("type", [
  z.strictObject({ ...entete, type: z.literal("mode"), mode: schemaMode }),
  z.strictObject({ ...entete, type: z.literal("playlist"), playlist: schemaPlaylist, modes: z.array(schemaMode).max(30).optional() }),
  z.strictObject({ ...entete, type: z.literal("viseur"), nom, viseur: schemaViseur }),
  schemaPack,
]);

export type Etape = z.infer<typeof schemaEtape>;
export type Playlist = z.infer<typeof schemaPlaylist>;
export type RecetteSon = z.infer<typeof schemaSon>;
export type Sons = z.infer<typeof schemaSons>;
export type Hitmarker = z.infer<typeof schemaHitmarker>;
export type Theme = z.infer<typeof schemaTheme>;
export type Pack = z.infer<typeof schemaPack>;
export type Plugin = z.infer<typeof schemaPlugin>;
export type Lecture = { ok: true; plugin: Plugin } | { ok: false; erreurs: string[] };

const refuse = (...erreurs: string[]): Lecture => ({ ok: false, erreurs });

type Souci = z.core.$ZodIssue;

/** La raison, en clair ; zod parle anglais par défaut. */
function raison(s: Souci): string {
  switch (s.code) {
    case "too_big":
      return t("{0} au plus", String(s.maximum));
    case "too_small":
      return t("{0} au moins", String(s.minimum));
    case "unrecognized_keys":
      return t("champ inconnu : {0}", s.keys.join(", ").slice(0, 80));
    case "invalid_type":
      return s.input === undefined ? t("manquant ou d'un autre type que {0}", s.expected) : t("type attendu : {0}", s.expected);
    case "invalid_value":
      return t("valeurs admises : {0}", s.values.map(String).join(", "));
    case "invalid_union":
      return t("valeur non admise");
    case "invalid_format":
      return t("format non admis");
    case "custom":
      return s.message;
    default:
      return t("valeur non admise");
  }
}

const dis = (soucis: readonly Souci[]): string[] => soucis.slice(0, 6).map((s) => `${s.path.join(".") || t("fichier")} : ${raison(s)}`);

const enOctets = (s: string) => new TextEncoder().encode(s);

function versBase64Url(s: string): string {
  let b = "";
  for (const o of enOctets(s)) b += String.fromCharCode(o);
  return btoa(b).replaceAll("+", "-").replaceAll("/", "_").replace(/=+$/, "");
}

function deBase64Url(s: string): string {
  const b = atob(s.replaceAll("-", "+").replaceAll("_", "/"));
  return new TextDecoder("utf-8", { fatal: true }).decode(Uint8Array.from(b, (c) => c.charCodeAt(0)));
}

const PREFIXE = "ONYXM1.";

/** Code à copier : le mode en Base64 URL, sans les champs laissés à leur valeur neutre. */
export function codeDuMode(m: Mode): string {
  const court: Record<string, unknown> = {};
  for (const [cle, v] of Object.entries(m)) if (v !== undefined && JSON.stringify(v) !== JSON.stringify(MODE_NEUTRE[cle as keyof Mode])) court[cle] = v;
  return PREFIXE + versBase64Url(JSON.stringify(court));
}

/** Lit un fichier ou un code collé. Ne lève jamais, n'enregistre rien. */
export function lisPlugin(texte: string): Lecture {
  const brut = texte.trim();
  if (!brut) return refuse(t("Rien à lire : colle un code ou choisis un fichier."));
  if (brut.length > TAILLE_MAX) return refuse(t("Fichier trop lourd : 256 Ko au plus."));
  let donnees: unknown;
  try {
    if (brut.startsWith(PREFIXE)) {
      const court: unknown = JSON.parse(deBase64Url(brut.slice(PREFIXE.length)));
      if (typeof court !== "object" || court === null || Array.isArray(court)) return refuse(t("Code abîmé : recopie-le en entier."));
      donnees = { schemaVersion: VERSION_SCHEMA, type: "mode", mode: { ...MODE_NEUTRE, ...court } };
    } else donnees = JSON.parse(brut);
  } catch {
    return refuse(brut.startsWith("{") ? t("Ce fichier n'est pas un JSON valide.") : t("Code abîmé : recopie-le en entier."));
  }
  if (typeof donnees !== "object" || donnees === null) return refuse(t("Ce fichier n'est pas une extension ONYX."));
  const version = (donnees as { schemaVersion?: unknown }).schemaVersion;
  if (typeof version === "number" && version > VERSION_SCHEMA) return refuse(t("Cette extension demande une version plus récente d'ONYX."));
  const r = schemaPlugin.safeParse(donnees);
  return r.success ? { ok: true, plugin: r.data } : { ok: false, erreurs: dis(r.error.issues) };
}

/** Vérifie un mode du studio avec les mêmes règles qu'un import. */
export function verifieMode(m: Mode): string[] {
  const r = schemaMode.safeParse(m);
  return r.success ? [] : dis(r.error.issues);
}

const ecris = (p: Plugin) => JSON.stringify(p, null, 2);
export const fichierMode = (mode: Mode): string => ecris({ schemaVersion: 1, type: "mode", mode: { ...mode } } as Plugin);
export const fichierPlaylist = (playlist: Playlist, modes: Mode[]): string =>
  ecris({ schemaVersion: 1, type: "playlist", playlist, ...(modes.length ? { modes } : {}) } as Plugin);
export const fichierViseur = (nom: string, viseur: Viseur): string => ecris({ schemaVersion: 1, type: "viseur", nom, viseur });

/** « Mon mode ! » → « mon-mode » : nom de fichier sûr sous Windows. */
export const nomFichier = (nom: string): string =>
  nom
    .normalize("NFD")
    .replace(/[\u0300-\u036f]/g, "")
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, "-")
    .replace(/^-|-$/g, "")
    .slice(0, 40) || "onyx";
