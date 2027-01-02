import { afterEach, describe, expect, it, vi } from "vitest";
import { DEPART, debit, estime, messageDe, plusRecente, reste, taille, type UpdateAdapter, type UpdateSnapshot } from "@/services/updater/contract";
import { summarize, toastKey, useUpdateStore } from "./updateStore";

const MO = 1024 * 1024;
const photo = (p: Partial<UpdateSnapshot>): UpdateSnapshot => ({ ...DEPART, currentVersion: "16.34", latestVersion: "16.35", ...p });

describe("nombres affichés", () => {
  it("débit, taille, reste", () => {
    expect(debit(14.2 * MO)).toBe("14,2 Mo/s");
    expect(debit(0)).toBeNull();
    expect(taille(74 * MO)).toBe("74,0 Mo");
    expect(taille(2.5 * 1024 * MO)).toBe("2,5 Go");
    expect([reste(null), reste(0.2), reste(42), reste(61)]).toEqual([null, "1 s", "42 s", "2 min"]);
  });
  it("temps restant d'après le débit, jamais inventé", () => {
    expect(estime(64 * MO, 100 * MO, 12 * MO)).toBe(3);
    expect(estime(0, 100 * MO, 0)).toBeNull();
    expect(estime(5, 0, 10)).toBeNull();
  });
  it("versions", () => {
    expect(plusRecente("v16.35", "16.34")).toBe(true);
    expect(plusRecente("16.4", "16.34")).toBe(false);
    expect(plusRecente("16.34.1", "16.34")).toBe(true);
    expect(plusRecente("16.34", "16.34.0")).toBe(false);
    expect(plusRecente("bientôt", "16.34")).toBe(false);
  });
});

describe("résumé partagé", () => {
  it("téléchargement : pourcentage et débit exacts, bouton Annuler", () => {
    const r = summarize(photo({ state: "downloading", percent: 64, transferredBytes: 64 * MO, totalBytes: 100 * MO, bytesPerSecond: 12 * MO, etaSeconds: 3 }));
    expect(r.title).toBe("Téléchargement : 64 %");
    expect(r.detail).toBe("64,0 Mo sur 100 Mo • 12,0 Mo/s • 3 s");
    expect([r.percent, r.action?.gesture]).toEqual([64, "cancel"]);
  });
  it("en jeu : aucun bouton d'installation", () => expect(summarize(photo({ state: "deferred-in-game" })).action).toBeNull());
  it("erreur : message humain et nouvel essai adapté", () => {
    const r = summarize(photo({ state: "error", errorCode: "empreinte", message: messageDe("empreinte") }));
    expect([r.grave, r.action?.gesture]).toEqual([true, "download"]);
    expect(r.detail).not.toMatch(/Error|undefined/);
    expect(summarize(photo({ state: "error", latestVersion: null })).action?.gesture).toBe("check");
  });
  it("fermer une étape ne cache pas la suivante", () => {
    expect(toastKey(photo({ state: "available" }))).not.toBe(toastKey(photo({ state: "ready" })));
    expect(toastKey(photo({ state: "downloading" }))).toBe(toastKey(photo({ state: "verifying" })));
    expect(toastKey(photo({ state: "up-to-date" }))).toBeNull();
    expect(toastKey(photo({ state: "up-to-date", previousVersion: "16.33" }))).toBe("success-16.34");
  });
});

describe("store", () => {
  let coupe = () => {};
  afterEach(() => coupe());
  const faux = (p: Partial<UpdateAdapter> = {}) => {
    let envoie: (s: UpdateSnapshot) => void = () => {};
    const a = { snapshot: async () => photo({}), listen: (f: typeof envoie) => ((envoie = f), () => {}), notesSeen: vi.fn(async () => {}), check: vi.fn(async () => {}), ...p } as unknown as UpdateAdapter;
    coupe = useUpdateStore.getState().connect(a);
    return { a, envoie: (s: UpdateSnapshot) => envoie(s) };
  };

  it("suit les photos dans l'ordre et garde la plus fraîche", async () => {
    let repond: (s: UpdateSnapshot) => void = () => {};
    const { envoie } = faux({ snapshot: () => new Promise((ok) => (repond = ok)) });
    envoie(photo({ state: "downloading", percent: 10 }));
    repond(photo({ state: "available" }));
    await Promise.resolve();
    expect(useUpdateStore.getState().snapshot.state).toBe("downloading");
  });
  it("un refus s'affiche en clair", async () => {
    faux({ check: async () => Promise.reject(new Error("Refusé")) });
    await useUpdateStore.getState().gesture("check");
    expect(useUpdateStore.getState().failure).toBe("Refusé");
  });
  it("fermer les nouveautés le dit à ONYX une fois", async () => {
    const { a, envoie } = faux();
    envoie(photo({ state: "up-to-date", previousVersion: "16.33" }));
    useUpdateStore.getState().closeNotes();
    expect(a.notesSeen).toHaveBeenCalledTimes(1);
    envoie(photo({ state: "up-to-date" }));
    useUpdateStore.getState().closeNotes();
    expect(a.notesSeen).toHaveBeenCalledTimes(1);
  });
});
