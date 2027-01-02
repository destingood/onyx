import { beforeEach, describe, expect, it } from "vitest";
import { chooseState, type Faits, PREFS, useMascotStore } from "./mascotStore";

const calme: Faits = { enJeu: false, update: { state: "idle" }, updateClosed: false, updated: false, busy: false, open: false, moment: null, disks: [], freeGames: [], deals: 0, seen: [], nudge: null, copilote: "repos", accord: false };
const etat = (p: Partial<Faits>, prefs = PREFS) => chooseState({ ...calme, ...p }, prefs);
const plein = { id: "disque-D:", nom: "D:", occupe: 94, systeme: false };

describe("hiérarchie des états", () => {
  it("repos quand il n'y a rien à dire", () => expect(etat({})).toBe("idle"));
  it("le mode jeu bloque suggestions, alertes et fêtes", () =>
    expect(etat({ enJeu: true, nudge: "echauffement", disks: [plein], moment: { genre: "new-pb", texte: "" }, deals: 3 })).toBe("game-mode"));
  it("un téléchargement passe devant le repos, une alerte et le tiroir", () => {
    expect(etat({ update: { state: "downloading" } })).toBe("update-downloading");
    expect(etat({ update: { state: "downloading" }, disks: [plein], open: true })).toBe("update-downloading");
  });
  it("prête : reportée si un jeu tourne, de nouveau prête ensuite", () => {
    expect(etat({ update: { state: "ready" }, enJeu: true })).toBe("update-deferred-in-game");
    expect(etat({ update: { state: "ready" } })).toBe("update-ready");
  });
  it("un téléchargement en cours ne sort pas le joueur de sa partie", () => expect(etat({ update: { state: "downloading" }, enJeu: true })).toBe("game-mode"));
  it("annonce fermée : plus d'agitation, mais le téléchargement demandé se voit", () => {
    expect(etat({ update: { state: "available" }, updateClosed: true })).toBe("idle");
    expect(etat({ update: { state: "downloading" }, updateClosed: true })).toBe("update-downloading");
  });
  it("version changée", () => expect(etat({ update: { state: "up-to-date" }, updated: true })).toBe("update-success"));
  it("alerte avant fête, fête avant suggestion", () => {
    const moment = { genre: "streak-milestone", texte: "" } as const;
    expect(etat({ disks: [plein], moment })).toBe("disk-alert");
    expect(etat({ disks: [plein], seen: [plein.id], moment })).toBe("streak-milestone");
    expect(etat({ moment, nudge: "nettoyage" })).toBe("streak-milestone");
    expect(etat({ nudge: "nettoyage" })).toBe("daily-nudge");
  });
  it("une catégorie coupée se tait", () => {
    const sans = (c: keyof typeof PREFS.categories) => ({ ...PREFS, categories: { ...PREFS.categories, [c]: false } });
    expect(etat({ disks: [plein] }, sans("disques"))).toBe("idle");
    expect(etat({ deals: 2 }, sans("bonsPlans"))).toBe("idle");
    expect(etat({ nudge: "echauffement" }, sans("suggestions"))).toBe("idle");
    expect(etat({ update: { state: "available" } }, sans("maj"))).toBe("idle");
  });
});

describe("mémoire de la mascotte", () => {
  beforeEach(() => useMascotStore.setState(useMascotStore.getInitialState(), true));
  it("une fête attend que l'alerte soit vue, puis ne se joue qu'une fois", () => {
    const s = () => useMascotStore.getState();
    s().setDisks([plein]);
    s().celebrate("new-pb", "Record");
    s().see();
    expect(s().seen).toEqual([plein.id]);
    expect(s().moment?.genre).toBe("new-pb");
    s().played("new-pb");
    expect(s().moment).toBeNull();
  });
  it("un disque vidé puis rempli à nouveau se signale encore", () => {
    const s = () => useMascotStore.getState();
    s().setDisks([plein]);
    s().see();
    s().setDisks([]);
    s().setDisks([plein]);
    expect(s().seen).toEqual([]);
  });
  it("une alerte prix vue ne se répète pas ; une de plus se signale", () => {
    const s = () => useMascotStore.getState();
    const vu = () => etat({ deals: s().deals, seen: s().seen });
    s().source({ deals: 1 });
    expect(vu()).toBe("deal-alert");
    s().see();
    s().source({ deals: 1 });
    expect(vu()).toBe("idle");
    s().source({ deals: 2 });
    expect(vu()).toBe("deal-alert");
    s().source({ deals: 0 });
    s().source({ deals: 1 });
    expect(vu()).toBe("deal-alert");
  });
});
