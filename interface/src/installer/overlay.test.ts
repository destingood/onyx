import { describe, expect, it } from "vitest";
import { DEPART, type UpdateSnapshot } from "@/services/updater/contract";
import { chooseOverlay, type FaitsOverlay, repriseApresPartie, vientDAvancer } from "./overlay";

const faits = (s: Partial<UpdateSnapshot> = {}, p: Partial<FaitsOverlay> = {}): FaitsOverlay => ({
  snapshot: { ...DEPART, currentVersion: "1.1", ...s },
  connected: true,
  enJeu: false,
  boot: false,
  sceneOpen: false,
  missionSeen: null,
  setupSeen: false,
  ...p,
});

describe("écran par-dessus ONYX", () => {
  it("rien à l'ouverture ordinaire", () => expect(chooseOverlay(faits())).toBeNull());
  it("rien tant qu'ONYX n'a pas répondu", () => expect(chooseOverlay(faits({ firstRun: true }, { connected: false }))).toBeNull());
  it("animation, puis mission, après une mise à jour", () => {
    expect(chooseOverlay(faits({ previousVersion: "1.0" }, { boot: true }))).toBe("boot");
    expect(chooseOverlay(faits({ previousVersion: "1.0" }))).toBe("mission");
  });
  it("mission une seule fois par version", () => expect(chooseOverlay(faits({ previousVersion: "1.0" }, { missionSeen: "1.1" }))).toBeNull());
  it("ni mission ni animation après un retour en arrière", () => {
    const s = { currentVersion: "1.0", previousVersion: "1.1" };
    expect(vientDAvancer(s)).toBe(false);
    expect(chooseOverlay(faits(s))).toBeNull();
  });
  it("rien ne s'ouvre seul pendant une partie", () => {
    expect(chooseOverlay(faits({ previousVersion: "1.0" }, { boot: true, enJeu: true }))).toBeNull();
    expect(chooseOverlay(faits({ firstRun: true }, { enJeu: true }))).toBeNull();
  });
  it("premier lancement : réglages de départ, une fois", () => {
    expect(chooseOverlay(faits({ firstRun: true }))).toBe("install");
    expect(chooseOverlay(faits({ firstRun: true }, { setupSeen: true }))).toBeNull();
  });
  it("installation en cours ou ratée : vue compacte", () => {
    expect(chooseOverlay(faits({ state: "installing" }))).toBe("handoff");
    expect(chooseOverlay(faits({ state: "error", errorCode: "installation" }, { sceneOpen: true }))).toBe("handoff");
    expect(chooseOverlay(faits({ state: "error", errorCode: "reseau" }, { sceneOpen: true }))).toBe("update");
  });
  it("reporté : repart à la fin de la partie, jamais pendant", () => {
    expect(repriseApresPartie({ state: "paused" }, true, true)).toBe(false);
    expect(repriseApresPartie({ state: "paused" }, true, false)).toBe(true);
    expect(repriseApresPartie({ state: "paused" }, false, false)).toBe(false);
    expect(repriseApresPartie({ state: "ready" }, true, false)).toBe(false);
  });
});
