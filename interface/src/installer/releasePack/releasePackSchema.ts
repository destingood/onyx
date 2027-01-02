import { z } from "zod";

// Zod seul, sans alias « @/ » : scripts/validate-release-pack.mjs lit ce fichier directement avec Node.
// La CSP de la page interdit « new Function » : zod doit valider sans générer de code.
z.config({ jitless: true });

/** Obsidian et Or : l'habillage quand une version n'en a pas, ou pas de lisible. */
export const FOND = "#070908";
export const ACCENT = "#F5B942";
export const SECOND = "#8A6A2A";

/** Pages d'ONYX vers lesquelles une nouveauté peut mener. */
export const ROUTES = ["accueil", "optimiser", "sante", "stockage", "examens", "jeux", "en-jeu", "visee", "performances", "materiel", "bons-plans", "actus", "outils", "collection", "maj", "assistant"] as const;
export type Route = (typeof ROUTES)[number];

export const MOTIFS = ["grid", "topo", "particles", "waves", "hex"] as const;
export type Motif = (typeof MOTIFS)[number];
export const MASCOTTES = ["standard", "overdrive", "stealth", "celebration"] as const;
export type VarianteNix = (typeof MASCOTTES)[number];
export const BOOT_IDS = ["default-obsidian", "overclock-pulse", "night-shift", "veteran-gold", "aim-ace"] as const;
export type BootId = (typeof BOOT_IDS)[number];

const HEX = /^#[0-9a-f]{6}$/i;
const couleur = z.string().regex(HEX, "couleur attendue sous la forme #RRGGBB");
const texte = (max: number) => z.string().trim().min(1).max(max);

const media = (extensions: RegExp, quoi: string) =>
  z
    .string()
    .max(500)
    .refine((v) => {
      try {
        const u = new URL(v);
        return u.protocol === "https:" && !u.username && extensions.test(u.pathname);
      } catch {
        return false;
      }
    }, `${quoi}, en HTTPS seulement`);
const image = media(/\.(webp|avif|png|jpe?g)$/i, "image WebP, AVIF, PNG ou JPEG");

const changement = z
  .strictObject({
    category: texte(18),
    title: texte(60),
    text: z.string().trim().max(160).optional(),
    metricBefore: texte(14).optional(),
    metricAfter: texte(14).optional(),
    /** D'où vient la mesure : banc, date, nombre de relevés. */
    metricSource: texte(80).optional(),
    actionRoute: texte(24).optional(),
    actionLabel: texte(24).optional(),
  })
  .refine((c) => Boolean(c.metricBefore) === Boolean(c.metricAfter), "metricBefore et metricAfter vont ensemble")
  .refine((c) => !/fps|i\/s|images\/s/i.test(`${c.metricBefore} ${c.metricAfter} ${c.title}`) || c.metricSource, "un chiffre en FPS exige metricSource : ONYX n'annonce que du mesuré")
  .refine((c) => Boolean(c.actionRoute) === Boolean(c.actionLabel), "actionRoute et actionLabel vont ensemble");

/** Des données, jamais du code : un champ inconnu fait refuser le pack entier. */
export const releasePackSchema = z.strictObject({
  $schema: z.string().max(200).optional(),
  schemaVersion: z.literal(1),
  version: z.string().regex(/^v?\d{1,4}\.\d{1,4}(\.\d{1,4})?$/, "version attendue sous la forme 1.2.0"),
  codename: texte(14),
  tagline: texte(90),
  theme: z.strictObject({
    accentHex: couleur,
    secondaryHex: couleur,
    bgPattern: z.enum(MOTIFS),
    mascotVariant: z.enum(MASCOTTES),
  }),
  media: z
    .strictObject({
      heroVideoUrl: media(/\.webm$/i, "vidéo WebM").optional(),
      heroPosterUrl: image.optional(),
      beforeImageUrl: image.optional(),
      afterImageUrl: image.optional(),
    })
    .optional(),
  changes: z.array(changement).min(1).max(3),
  unlockableBootId: z.enum(BOOT_IDS).optional(),
});
export type ReleasePack = z.infer<typeof releasePackSchema>;
export type Changement = ReleasePack["changes"][number];
export type ChampMedia = keyof NonNullable<ReleasePack["media"]>;

/** Contraste WCAG 2.x entre deux couleurs #RRGGBB, de 1 à 21. */
export function contraste(a: string, b: string): number {
  const luminance = (hex: string) => {
    const [r, v, bl] = [1, 3, 5].map((i) => {
      const c = Number.parseInt(hex.slice(i, i + 2), 16) / 255;
      return c <= 0.04045 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4;
    }) as [number, number, number];
    return 0.2126 * r + 0.7152 * v + 0.0722 * bl;
  };
  const [x, y] = [luminance(a), luminance(b)];
  return (Math.max(x, y) + 0.05) / (Math.min(x, y) + 0.05);
}

export const CONTRASTE_MIN = 4.5;
/** La seconde couleur ne sert qu'au décor et aux traits : seuil WCAG des éléments graphiques. */
export const CONTRASTE_DECOR = 3;

const lisible = (hex: string, seuil: number) => HEX.test(hex) && contraste(hex, FOND) >= seuil;

/** La couleur de la version si elle se lit sur le fond, sinon l'or. */
export function ensureReadableAccent(hex: string, repli: string = ACCENT, seuil: number = CONTRASTE_MIN): string {
  return lisible(hex, seuil) ? hex : repli;
}

/** Avant publication, rien n'est rattrapé : couleur illisible ou page inconnue = refus. */
export const strictReleasePackSchema = releasePackSchema.superRefine((p, ctx) => {
  const refuse = (path: (string | number)[], message: string) => ctx.addIssue({ code: "custom", path, message });
  const c = contraste(p.theme.accentHex, FOND);
  if (c < CONTRASTE_MIN) refuse(["theme", "accentHex"], `contraste ${c.toFixed(2)}:1 sur ${FOND}, ${CONTRASTE_MIN}:1 demandé`);
  const s = contraste(p.theme.secondaryHex, FOND);
  if (s < CONTRASTE_DECOR) refuse(["theme", "secondaryHex"], `contraste ${s.toFixed(2)}:1 sur ${FOND}, ${CONTRASTE_DECOR}:1 demandé`);
  p.changes.forEach((ch, i) => {
    if (ch.actionRoute && !(ROUTES as readonly string[]).includes(ch.actionRoute)) refuse(["changes", i, "actionRoute"], `page inconnue ; au choix : ${ROUTES.join(", ")}`);
  });
});

/** Les raisons du refus, une par ligne ; vide si le pack est publiable. */
export function controle(pack: unknown): string[] {
  const lu = strictReleasePackSchema.safeParse(pack);
  return lu.success ? [] : lu.error.issues.map((i) => `${i.path.join(".") || "pack"} : ${i.message}`);
}
