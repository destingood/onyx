import { describe, expect, it } from "vitest";
import { DEPART, ETATS, type UpdateSnapshot } from "@/services/updater/contract";
import { etatCourt, phraseDelta, telemetrie, visage } from "./scene";

const MO = 1024 * 1024;
const photo = (p: Partial<UpdateSnapshot>): UpdateSnapshot => ({ ...DEPART, currentVersion: "1.0", latestVersion: "1.1", ...p });
const valeurs = (p: Partial<UpdateSnapshot>) => telemetrie(photo(p)).map((c) => c.value);

describe("rail de mise à jour", () => {
  it("un état court pour chaque étape", () => {
    for (const state of ETATS) expect(etatCourt(photo({ state })).length, state).toBeGreaterThan(0);
    expect(etatCourt(photo({ state: "installing", waitingForUac: true }))).toContain("Windows");
  });
  it("ne montre que ce qui est mesuré", () => {
    expect(valeurs({ state: "available" })).toEqual([null, null, null, null]);
    expect(valeurs({ state: "downloading", percent: 40 })).toEqual(["40 %", null, null, null]);
    expect(valeurs({ state: "paused", percent: 40, bytesPerSecond: 9 * MO, etaSeconds: 5 })).toEqual(["40 %", null, null, null]);
  });
  it("delta seulement si la taille complète est publiée", () => {
    expect(phraseDelta(photo({ totalBytes: 18 * MO }))).toBeNull();
    expect(phraseDelta(photo({ totalBytes: 18 * MO, fullBytes: 142 * MO }))).toContain("87 %");
    expect(telemetrie(photo({ totalBytes: 18 * MO, fullBytes: 142 * MO }))[2]!.value).toBe("87 %");
  });
  it("l'allure de la version ne cache jamais une erreur", () => {
    expect(visage(photo({ state: "error" }), "celebration")).toBe("update-error");
    expect(visage(photo({ state: "available" }), "stealth")).not.toBe(visage(photo({ state: "available" }), "overdrive"));
  });
});
