import { writeFileSync } from "node:fs";
import { expect, test } from "vitest";
import { MODES } from "../data/modesVisee";
import { calibre } from "./analyse";
import type { Difficulte, Paliers } from "./types";

// CALIBRE=1 npx vitest run calibre : réécrit les paliers des modes d'ONYX.
test.runIf(process.env.CALIBRE === "1")("calcule les paliers", { timeout: 600_000 }, () => {
  const tout: Record<string, Record<string, Paliers>> = {};
  for (const m of MODES) {
    tout[m.id] = {};
    for (const d of ["facile", "moyen", "difficile", "cauchemar"] as Difficulte[]) tout[m.id]![d] = calibre(m, d, 12);
  }
  writeFileSync(new URL("../data/paliers.json", import.meta.url), JSON.stringify(tout).replaceAll("},", "},\n").replaceAll("],", "],\n  ") + "\n");
  expect(Object.keys(tout).length).toBe(MODES.length);
});
