import { beforeEach, describe, expect, it } from "vitest";
import { useRetentionStore, VIDE } from "@/store/retentionStore";
import { BOOT_IDS } from "../releasePack/releasePackSchema";
import { BOOTS, choisit, debloquees, joueAuDemarrage } from "./bootMovies";

const etat = () => useRetentionStore.getState();
beforeEach(() => useRetentionStore.setState(VIDE));

describe("déblocage des animations", () => {
  it("au départ, la première seulement", () => expect(debloquees(etat())).toEqual(["default-obsidian"]));
  it("Overclock Pulse à la première mise à jour, Veteran Gold à la troisième", () => {
    etat().updated("16.37");
    expect(debloquees(etat())).toContain("overclock-pulse");
    etat().updated("16.37"); // relancer ONYX ne compte pas deux fois
    expect(etat().updatesInstalled).toBe(1);
    etat().updated("16.38");
    expect(debloquees(etat())).not.toContain("veteran-gold");
    etat().updated("16.39");
    expect(debloquees(etat())).toContain("veteran-gold");
  });
  it("Night Shift pour une partie entre minuit et 5 h", () => {
    etat().played(new Date(2027, 0, 2, 22, 0).getTime());
    expect(debloquees(etat())).not.toContain("night-shift");
    etat().played(new Date(2027, 0, 2, 2, 30).getTime());
    expect(debloquees(etat())).toContain("night-shift");
  });
  it("Aim Ace pour un record battu", () => {
    etat().aimRecord();
    expect(debloquees(etat())).toContain("aim-ace");
  });
  it("une version peut en offrir une", () => {
    etat().updated("16.37", "aim-ace");
    expect(debloquees(etat())).toContain("aim-ace");
  });
  it("catalogue complet, de 1,5 à 2,5 s", () => {
    expect(BOOTS.map((b) => b.id)).toEqual([...BOOT_IDS]);
    for (const b of BOOTS) expect(b.ms >= 1500 && b.ms <= 2500).toBe(true);
  });
});

describe("choix et moment", () => {
  it("une animation verrouillée n'est jamais jouée", () => {
    expect(choisit("veteran-gold", ["default-obsidian"], "16.37")).toBe("default-obsidian");
    expect(choisit("aucune", [...BOOT_IDS], "16.37")).toBeNull();
  });
  it("aléatoire : la même pour une même version, toujours débloquée", () => {
    const libres = ["default-obsidian", "overclock-pulse"] as const;
    const a = choisit("aleatoire", [...libres], "16.37");
    expect(choisit("aleatoire", [...libres], "16.37")).toBe(a);
    expect(libres).toContain(a);
  });
  it("après une mise à jour ; à chaque ouverture seulement sur demande ; jamais en partie ni en mouvement réduit", () => {
    const base = { miseAJour: true, chaqueOuverture: false, enJeu: false, reduit: false };
    expect(joueAuDemarrage(base)).toBe(true);
    expect(joueAuDemarrage({ ...base, miseAJour: false })).toBe(false);
    expect(joueAuDemarrage({ ...base, miseAJour: false, chaqueOuverture: true })).toBe(true);
    expect(joueAuDemarrage({ ...base, enJeu: true })).toBe(false);
    expect(joueAuDemarrage({ ...base, reduit: true })).toBe(false);
  });
});
