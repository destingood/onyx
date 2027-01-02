import { describe, expect, it } from "vitest";
import exemple from "../../../public/updates/release-pack.example.json";
import type { ViewId } from "@/data/types";
import { presets } from "./presets";
import { ACCENT, contraste, controle, ensureReadableAccent, FOND, releasePackSchema, ROUTES, strictReleasePackSchema } from "./releasePackSchema";
import { memeVersion, resolvePack } from "./resolve";

const genesis = presets[0]!;
const avec = (p: object) => ({ ...genesis, ...p });
const notes = [
  { category: "nouveau", title: "Vraie nouveauté", text: "Lue dans les notes." },
  { category: "perf", title: "Vrai gain", text: "" },
  { category: "correctif", title: "Vrai correctif", text: "" },
  { category: "correctif", title: "Quatrième", text: "" },
] as const;
const lit = (pack: string | null, version = "1.0") => resolvePack(pack, version, [...notes]);

describe("contrat du pack", () => {
  it("accepte les trois packs d'exemple et le fichier d'exemple publié", () => {
    for (const p of [...presets, exemple]) expect(controle(p)).toEqual([]);
  });
  it("refuse un média en http, et une vidéo qui n'est pas WebM", () => {
    expect(releasePackSchema.safeParse(avec({ media: { heroPosterUrl: "http://exemple.fr/a.webp" } })).success).toBe(false);
    expect(releasePackSchema.safeParse(avec({ media: { heroVideoUrl: "https://exemple.fr/a.mp4" } })).success).toBe(false);
    expect(releasePackSchema.safeParse(avec({ media: { heroVideoUrl: "https://exemple.fr/a.webm" } })).success).toBe(true);
  });
  it("refuse tout champ inconnu : ni CSS ni script venus du serveur", () => {
    expect(releasePackSchema.safeParse(avec({ css: "body{display:none}" })).success).toBe(false);
    expect(releasePackSchema.safeParse(avec({ theme: { ...genesis.theme, accentHex: "red;background:url(x)" } })).success).toBe(false);
  });
  it("refuse plus de trois nouveautés", () => {
    const c = genesis.changes[0]!;
    expect(releasePackSchema.safeParse(avec({ changes: [c, c, c, c] })).success).toBe(false);
  });
  it("refuse un chiffre en FPS sans sa source", () => {
    const c = { category: "Jeux", title: "Plus d'images", metricBefore: "120 FPS", metricAfter: "144 FPS" };
    expect(releasePackSchema.safeParse(avec({ changes: [c] })).success).toBe(false);
    expect(releasePackSchema.safeParse(avec({ changes: [{ ...c, metricSource: "Banc du 02/01/2027" }] })).success).toBe(true);
  });
  it("ne mène qu'à des pages d'ONYX", () => {
    const pages: readonly ViewId[] = ROUTES;
    expect(pages).toContain("visee");
    expect(strictReleasePackSchema.safeParse(avec({ changes: [{ category: "x", title: "y", actionRoute: "https://ailleurs.fr", actionLabel: "Voir" }] })).success).toBe(false);
  });
});

describe("couleurs", () => {
  it("le validateur refuse un accent illisible sur le fond", () => {
    expect(contraste("#333333", FOND)).toBeLessThan(4.5);
    expect(strictReleasePackSchema.safeParse(avec({ theme: { ...genesis.theme, accentHex: "#333333" } })).success).toBe(false);
  });
  it("l'application remplace un accent illisible par l'or", () => {
    expect(ensureReadableAccent("#333333")).toBe(ACCENT);
    expect(ensureReadableAccent("n'importe quoi")).toBe(ACCENT);
    expect(ensureReadableAccent("#22D3EE")).toBe("#22D3EE");
  });
  it("les trois thèmes sont lisibles", () => {
    for (const p of presets) expect(contraste(p.theme.accentHex, FOND)).toBeGreaterThanOrEqual(4.5);
  });
});

describe("choix du pack", () => {
  const brut = JSON.stringify(genesis);
  it("garde le pack de la bonne version", () => {
    expect(lit(brut).origine).toBe("pack");
    expect(memeVersion("v1.0.0", "1.00")).toBe(true);
    expect(memeVersion("1.1.0", "1.0")).toBe(false);
  });
  it.each([
    ["absent", null],
    ["illisible", "{ pas du json"],
    ["invalide", JSON.stringify({ ...genesis, schemaVersion: 2 })],
    ["d'une autre version", JSON.stringify({ ...genesis, version: "9.9.9" })],
  ])("pack %s : Obsidian et Or, avec les vraies notes", (_, pack) => {
    const r = lit(pack);
    expect(r.origine).toBe("repli");
    expect(r.pack.theme.accentHex).toBe("#F5B942");
    expect(r.pack.changes.map((c) => c.title)).toEqual(["Vraie nouveauté", "Vrai gain", "Vrai correctif"]);
    expect(r.pack.changes.every((c) => c.metricAfter === undefined)).toBe(true);
  });
  it("accent illisible : seule la couleur est remplacée", () => {
    const r = lit(JSON.stringify(avec({ theme: { ...genesis.theme, accentHex: "#222222" } })));
    expect(r.origine).toBe("pack");
    expect(r.pack.theme.accentHex).toBe(ACCENT);
    expect(r.pack.codename).toBe(genesis.codename);
  });
  it("page inconnue de cette version : la nouveauté reste, sans bouton", () => {
    const r = lit(JSON.stringify(avec({ changes: [{ category: "x", title: "Futur", actionRoute: "page-du-futur", actionLabel: "Voir" }] })));
    expect(r.origine).toBe("pack");
    expect(r.pack.changes[0]!.actionRoute).toBeUndefined();
  });
});
