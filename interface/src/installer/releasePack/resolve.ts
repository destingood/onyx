import { t } from "@/lib/langue";
import type { ReleaseNote } from "@/services/updater/contract";
import { ACCENT, type Changement, CONTRASTE_DECOR, ensureReadableAccent, type ReleasePack, releasePackSchema, ROUTES, SECOND } from "./releasePackSchema";

const RUBRIQUES: Record<ReleaseNote["category"], string> = { nouveau: t("Nouveauté"), perf: t("Performances"), correctif: t("Correctif") };

/** « v1.0.0 » et « 1.00 » désignent la même version. */
export function memeVersion(a: string, b: string): boolean {
  const lit = (v: string) => {
    const m = /^v?(\d+)\.(\d+)(?:\.(\d+))?/.exec(v);
    return m && `${Number(m[1])}.${Number(m[2])}.${Number(m[3] ?? 0)}`;
  };
  const x = lit(a);
  return x !== null && x === lit(b);
}

/** Obsidian et Or, avec les vraies notes de la version : rien n'est inventé pour remplir. */
export function packDeRepli(version: string, notes: readonly ReleaseNote[]): ReleasePack {
  return {
    schemaVersion: 1,
    version: version || "0.0",
    codename: "OBSIDIAN",
    tagline: notes[0]?.title ?? t("Cette version améliore ONYX."),
    theme: { accentHex: ACCENT, secondaryHex: SECOND, bgPattern: "hex", mascotVariant: "standard" },
    changes: notes.slice(0, 3).map((n) => ({ category: RUBRIQUES[n.category], title: n.title, text: n.text || undefined })),
  };
}

export interface PackRetenu {
  pack: ReleasePack;
  origine: "pack" | "repli";
}

/** Une page que cette version d'ONYX n'a pas : la nouveauté reste, sans bouton. */
function sansPageInconnue(c: Changement): Changement {
  if (!c.actionRoute || (ROUTES as readonly string[]).includes(c.actionRoute)) return c;
  return { ...c, actionRoute: undefined, actionLabel: undefined };
}

/** Le pack publié s'il est bon et de cette version ; sinon le repli, sans message d'erreur. */
export function resolvePack(json: string | null, version: string, notes: readonly ReleaseNote[] | null): PackRetenu {
  const repli = (): PackRetenu => ({ pack: packDeRepli(version, notes ?? []), origine: "repli" });
  if (!json) return repli();
  let brut: unknown;
  try {
    brut = JSON.parse(json);
  } catch {
    return repli();
  }
  const lu = releasePackSchema.safeParse(brut);
  if (!lu.success || !memeVersion(lu.data.version, version)) return repli();
  const { theme } = lu.data;
  const accentHex = ensureReadableAccent(theme.accentHex);
  return {
    origine: "pack",
    pack: { ...lu.data, theme: { ...theme, accentHex, secondaryHex: ensureReadableAccent(theme.secondaryHex, accentHex, CONTRASTE_DECOR) }, changes: lu.data.changes.map(sansPageInconnue) },
  };
}
