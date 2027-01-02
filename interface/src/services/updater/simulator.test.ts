import { describe, expect, it } from "vitest";
import { MARQUE } from "./simulator";

const scripts = Object.entries(import.meta.glob<string>("../../../dist/**/*.js", { query: "?raw", import: "default", eager: true }));
const contient = (texte: string) => scripts.filter(([, code]) => code.includes(texte)).map(([nom]) => nom);

/** Ne dit quelque chose que de la dernière page construite : lancer « npm run build » avant. */
describe.skipIf(scripts.length === 0)("page livrée", () => {
  it("n'embarque pas le simulateur de mise à jour", () => expect(contient(MARQUE)).toEqual([]));
  it("n'embarque pas le Dev Panel", () => expect(contient("data-dev-panel")).toEqual([]));
});
