import { describe, expect, it } from "vitest";
import { DEPART, type UpdateSnapshot, type UpdateState } from "@/services/updater/contract";
import { avancement, echauffementPropose, economie, verrous } from "./phase";

const photo = (state: UpdateState, p: Partial<UpdateSnapshot> = {}): UpdateSnapshot => ({ ...DEPART, state, latestVersion: "16.37", ...p });

describe("économie du téléchargement", () => {
  it("compare à l'installateur complet", () => expect(economie(18, 142)).toBe(87));
  it.each([
    [0, 142],
    [18, 0],
    [18, null],
    [142, 142],
    [200, 142],
  ])("rien à annoncer pour %s sur %s", (recu, complet) => expect(economie(recu, complet)).toBeNull());
});

describe("verrous", () => {
  it("jamais d'installation pendant une partie", () => {
    expect(verrous(photo("ready"), false).installer).toBe(true);
    expect(verrous(photo("ready"), true).installer).toBe(false);
    expect(verrous(photo("deferred-in-game"), false).installer).toBe(false);
  });
  it("pause pendant le téléchargement, reprise depuis la pause, annulation dans les deux cas", () => {
    expect(verrous(photo("downloading"), false)).toMatchObject({ pause: true, reprendre: false, annuler: true });
    expect(verrous(photo("paused"), false)).toMatchObject({ pause: false, reprendre: true, annuler: true });
    expect(verrous(photo("installing"), false)).toMatchObject({ pause: false, reprendre: false, annuler: false });
  });
  it("l'échauffement s'arrête au contrôle, à l'installation et en partie", () => {
    expect(verrous(photo("downloading"), false).drill).toBe(true);
    for (const e of ["verifying", "ready", "installing", "error"] as const) expect(verrous(photo(e), false).drill).toBe(false);
    expect(verrous(photo("downloading"), true).drill).toBe(false);
  });
  it("retour N-1 : seulement si cette version est publiée, et pas en partie", () => {
    expect(verrous(photo("error", { errorCode: "installation" }), false).revenir).toBe(false);
    expect(verrous(photo("error", { errorCode: "installation", rollbackVersion: "16.35" }), false).revenir).toBe(true);
    expect(verrous(photo("up-to-date", { rollbackVersion: "16.35" }), true).revenir).toBe(false);
    expect(verrous(photo("downloading", { rollbackVersion: "16.35" }), false).revenir).toBe(false);
  });
});

describe("décor et échauffement", () => {
  it("le décor suit le pourcentage réel, sans rien inventer", () => {
    expect(avancement(photo("available"))).toBe(0);
    expect(avancement(photo("downloading", { percent: 43 }))).toBe(0.43);
    expect(avancement(photo("paused", { percent: 43 }))).toBe(0.43);
    expect(avancement(photo("ready", { percent: 100 }))).toBe(1);
    expect(avancement(photo("error", { percent: 0 }))).toBe(0);
  });
  it("proposé seulement si l'attente dépasse dix secondes", () => {
    expect(echauffementPropose(photo("downloading", { etaSeconds: 30 }))).toBe(true);
    expect(echauffementPropose(photo("downloading", { etaSeconds: 6 }))).toBe(false);
    expect(echauffementPropose(photo("downloading", { etaSeconds: null }))).toBe(false);
  });
});
