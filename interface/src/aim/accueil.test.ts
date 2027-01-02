import { expect, test } from "vitest";
import { MODE_NEUTRE, MODES } from "@/data/modesVisee";
import { BENCHMARK, PLAYLISTS, ROUTINE } from "@/data/packsVisee";
import { accueille } from "./accueil";
import { AXES } from "./analyse";
import type { Plugin } from "./plugins";

const neuf = (p: string) => `${p}-neuf`;
const mode = (id: string, nom = "A") => ({ ...MODE_NEUTRE, id, nom });

test("un mode dont l'identifiant est pris reçoit un identifiant neuf, le même mode n'est pas doublé", () => {
  const p = { schemaVersion: 1, type: "mode", mode: mode("x") } as Plugin;
  expect(accueille(p, [], [], neuf).modes[0]!.id).toBe("x");
  expect(accueille(p, [mode("x", "B")], [], neuf).modes[0]!.id).toBe("mode-neuf");
  expect(accueille(p, [mode("x")], [], neuf).modes).toEqual([]);
});

test("les étapes d'une playlist suivent le nouvel identifiant, un mode absent est nommé", () => {
  const etape = (m: string) => ({ mode: m, difficulte: "moyen" as const, secondes: 60 });
  const p = { schemaVersion: 1, type: "playlist", playlist: { id: "l", nom: "L", description: "", etapes: [etape("x"), etape("inconnu")] }, modes: [mode("x")] } as Plugin;
  const a = accueille(p, [mode("x", "B")], [{ id: "l", nom: "L", description: "", etapes: [] }], neuf);
  expect(a.playlists[0]!.etapes.map((e) => e.mode)).toEqual(["mode-neuf", "inconnu"]);
  expect(a.playlists[0]!.id).toBe("liste-neuf");
  expect(a.absents).toEqual(["inconnu"]);
});

test("le benchmark mesure chacun des six axes, et chaque étape livrée existe", () => {
  const de = (id: string) => MODES.find((m) => m.id === id);
  expect(BENCHMARK.etapes.map((e) => de(e.mode)?.categorie).sort()).toEqual([...AXES].sort());
  for (const p of PLAYLISTS) for (const e of p.etapes) expect(de(e.mode), e.mode).toBeDefined();
  for (const a of AXES) expect(PLAYLISTS.some((p) => p.id === ROUTINE[a])).toBe(true);
});
