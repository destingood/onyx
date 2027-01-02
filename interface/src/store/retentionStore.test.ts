import { beforeEach, describe, expect, it } from "vitest";
import { ouvre, suggestion, useRetentionStore, VIDE, vientDeChanger } from "./retentionStore";

const J = 86_400_000;
const midi = new Date(2027, 0, 10, 12).getTime();
const jours = (n: number) => midi + n * J;
const depuis = (n: number) => ({ ...VIDE, firstLaunchAt: jours(-n), lastCleanedAt: jours(-1), lastLaunchAt: jours(-1) });

describe("série de jours", () => {
  it("premier jour, même jour, lendemain", () => {
    let r = ouvre(VIDE, midi).etat;
    expect([r.streakDays, r.firstLaunchAt]).toEqual([1, midi]);
    r = ouvre(r, midi + 3_600_000).etat;
    expect(r.streakDays).toBe(1);
    r = ouvre(r, jours(1)).etat;
    expect([r.streakDays, r.bestStreakDays]).toEqual([2, 2]);
  });
  it("23 h 50 puis 0 h 10 : deux jours de calendrier", () => {
    const r = ouvre(VIDE, new Date(2027, 0, 10, 23, 50).getTime()).etat;
    expect(ouvre(r, new Date(2027, 0, 11, 0, 10).getTime()).etat.streakDays).toBe(2);
  });
  it("un jour sauté repart à 1, garde la meilleure série et ne dit rien", () => {
    const o = ouvre({ ...VIDE, lastLaunchAt: midi, streakDays: 6, bestStreakDays: 6 }, jours(2));
    expect([o.etat.streakDays, o.etat.bestStreakDays, o.evenement]).toEqual([1, 6, null]);
  });
  it("fête 3, 7, 14 et 30 jours, une seule fois", () => {
    const fetes: number[] = [];
    let r = VIDE;
    for (let i = 0; i < 40; i++)
      for (const h of [0, 2]) {
        const o = ouvre(r, jours(i) + h * 3_600_000);
        r = o.etat;
        if (o.evenement) fetes.push(o.evenement.jours);
      }
    expect(fetes).toEqual([3, 7, 14, 30]);
  });
  it("retour après une semaine ou plus", () => {
    expect(ouvre({ ...VIDE, lastLaunchAt: midi, streakDays: 2 }, jours(9)).evenement).toEqual({ genre: "welcome-back", jours: 9 });
    expect(ouvre({ ...VIDE, lastLaunchAt: midi, streakDays: 2 }, jours(4)).evenement).toBeNull();
  });
  it("horloge reculée : rien ne change", () => {
    const r = { ...VIDE, lastLaunchAt: midi, streakDays: 5 };
    expect(ouvre(r, jours(-3)).etat).toBe(r);
  });
});

describe("suggestions", () => {
  it("une par jour au plus", () => {
    useRetentionStore.setState(depuis(5));
    const s = useRetentionStore.getState();
    expect(s.nudge("jour", false, midi)).toBe("echauffement");
    expect(s.nudge("jour", false, midi + 3_600_000)).toBeNull();
    expect(s.nudge("jour", false, jours(1))).toBe("echauffement");
  });
  it("jamais en jeu, ni le premier jour, ni si c'est coupé", () => {
    expect(suggestion(depuis(5), "jour", true, midi)).toBeNull();
    expect(suggestion(depuis(0), "jour", false, midi)).toBeNull();
    expect(suggestion(depuis(5), "jamais", false, midi)).toBeNull();
  });
  it("une par semaine", () => {
    expect(suggestion({ ...depuis(50), lastNudgeAt: jours(-6) }, "semaine", false, midi)).toBeNull();
    expect(suggestion({ ...depuis(50), lastNudgeAt: jours(-7) }, "semaine", false, midi)).toBe("echauffement");
  });
  it("« Ne plus montrer » est définitif, et rien de déjà fait n'est suggéré", () => {
    useRetentionStore.setState({ ...depuis(5), dismissedNudges: [], lastNudgeAt: null });
    useRetentionStore.getState().dismissNudge("echauffement");
    expect(useRetentionStore.getState().nudge("jour", false, midi)).toBeNull();
    useRetentionStore.setState({ dismissedNudges: [] });
    useRetentionStore.getState().warmup(midi);
    expect(useRetentionStore.getState().nudge("jour", false, midi)).toBeNull();
  });
  it("nettoyage après un mois", () => expect(suggestion({ ...depuis(60), lastCleanedAt: jours(-30) }, "jour", false, midi)).toBe("nettoyage"));
});

describe("records et versions", () => {
  beforeEach(() => useRetentionStore.setState(VIDE));
  it("record de nettoyage : 1 Go au moins, et mieux qu'avant", () => {
    const go = 1024 ** 3;
    const { cleaned } = useRetentionStore.getState();
    expect([cleaned(go / 2), cleaned(3 * go), cleaned(2 * go), cleaned(4 * go)]).toEqual([false, true, false, true]);
    expect(useRetentionStore.getState().totalBytesCleaned).toBe(9.5 * go);
  });
  it("nouveautés montrées une fois par version", () => {
    expect(vientDeChanger("16.35", "16.34", null)).toBe(true);
    expect(vientDeChanger("16.35", "16.34", "16.35")).toBe(false);
    expect(vientDeChanger("16.35", null, "16.34")).toBe(false);
    expect(vientDeChanger("", "16.34", null)).toBe(false);
  });
});
