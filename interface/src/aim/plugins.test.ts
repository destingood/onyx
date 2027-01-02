import { describe, expect, test } from "vitest";
import { MODE_NEUTRE, MODES } from "@/data/modesVisee";
import { PACKS, PLAYLISTS } from "@/data/packsVisee";
import { codeDuMode, fichierMode, fichierPlaylist, fichierViseur, lisPlugin, nomFichier, verifieMode } from "./plugins";
import type { Mode } from "./types";

const perso: Mode = { ...MODE_NEUTRE, id: "perso-1", nom: "Été à 30° ✓", description: "Essai", nombre: 4, rayonMin: 0.2 };
const lu = (texte: string) => {
  const r = lisPlugin(texte);
  if (!r.ok) throw new Error(r.erreurs.join(" / "));
  return r.plugin;
};
const refus = (texte: string) => {
  const r = lisPlugin(texte);
  return r.ok ? "accepté" : r.erreurs.join(" / ");
};
const avec = (champ: Partial<Record<keyof Mode, unknown>>) => JSON.stringify({ schemaVersion: 1, type: "mode", mode: { ...perso, ...champ } });

describe("extensions valides", () => {
  test("les modes d'ONYX respectent le schéma", () => {
    for (const m of MODES) expect(verifieMode(m), m.id).toEqual([]);
  });
  test("mode : fichier et code court, accents compris", () => {
    expect(lu(fichierMode(perso))).toEqual({ schemaVersion: 1, type: "mode", mode: perso });
    for (const m of [perso, ...MODES]) {
      const code = codeDuMode(m);
      expect(code).toMatch(/^ONYXM1\.[A-Za-z0-9_-]+$/);
      expect(lu(`  ${code}\n`)).toMatchObject({ type: "mode", mode: m });
    }
  });
  test("playlist et viseur", () => {
    const pl = { id: "p1", nom: "Test", description: "", etapes: [{ mode: "perso-1", difficulte: "moyen" as const, secondes: 60 }] };
    expect(lu(fichierPlaylist(pl, [perso]))).toMatchObject({ type: "playlist", playlist: pl });
    const v = { forme: 0, couleur: "#00FF7F", taille: 8, epaisseur: 2, ecart: 3, point: 2, opacite: 100, lisere: true };
    expect(lu(fichierViseur("Vert", v))).toMatchObject({ viseur: v });
  });
  test("packs et playlists livrés", () => {
    expect(PACKS.length).toBe(3);
    for (const p of PACKS) expect(lu(JSON.stringify(p)).type).toBe("pack");
    const connus = new Set([...MODES.map((m) => m.id), ...PACKS.flatMap((p) => p.modes ?? []).map((m) => m.id)]);
    for (const l of [...PLAYLISTS, ...PACKS.flatMap((p) => p.playlists ?? [])]) for (const e of l.etapes) expect(connus.has(e.mode), e.mode).toBe(true);
  });
  test("nom de fichier", () => {
    expect(nomFichier("Été : flick/rapide !")).toBe("ete-flick-rapide");
    expect(nomFichier("///")).toBe("onyx");
  });
});

describe("extensions refusées, avec la raison", () => {
  test("texte vide, abîmé, trop lourd", () => {
    expect(refus("")).toContain("Rien à lire");
    expect(refus("{pas du json")).toContain("JSON");
    expect(refus("bonjour")).toContain("abîmé");
    expect(refus("ONYXM1.@@@")).toContain("abîmé");
    expect(refus("ONYXM1.bnVsbA")).toContain("abîmé");
    expect(refus(" {" + "x".repeat(300_000))).toContain("256");
    expect(refus("null")).toContain("ONYX");
    expect(refus("[]")).not.toBe("accepté");
  });
  test("version future", () => expect(refus('{"schemaVersion":2,"type":"mode"}')).toContain("plus récente"));
  test("type inconnu, version absente", () => {
    expect(refus('{"schemaVersion":1,"type":"script"}')).toContain("type");
    expect(refus('{"type":"mode"}')).not.toBe("accepté");
  });
  test("bornes et champs", () => {
    expect(refus(avec({ nombre: 500 }))).toContain("mode.nombre : 12 au plus");
    expect(refus(avec({ rayonMin: -1 }))).toContain("0.05 au moins");
    expect(refus(avec({ vitesse: "vite" }))).toContain("vitesse");
    expect(refus(avec({ tir: "laser" }))).toContain("clic, maintenu");
    expect(refus(avec({ nom: "x".repeat(200) }))).toContain("nom");
    expect(refus(avec({ id: "../../x" }))).toContain("id");
    expect(refus(avec({ distance: null }))).toContain("distance");
    expect(refus(JSON.stringify({ schemaVersion: 1, type: "mode", mode: { ...perso, script: "alert(1)" } }))).toContain("script");
  });
  test("incohérences", () => {
    expect(refus(avec({ rayonMin: 1, rayonMax: 0.5 }))).toContain("rayonMin");
    expect(refus(avec({ retrecit: true, vie: 0 }))).toContain("vie");
    expect(refus(avec({ paliers: [1, 2, 3, 3, 5, 6] }))).toContain("paliers");
    expect(refus(avec({ teteSeule: true }))).toContain("teteSeule");
  });
  test("aucun prototype pollué", () => {
    refus('{"schemaVersion":1,"type":"mode","__proto__":{"x":1},"mode":{"__proto__":{"x":1}}}');
    expect(({} as { x?: number }).x).toBeUndefined();
  });
});
