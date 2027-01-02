import { describe, expect, it } from "vitest";
import { extraPages, navFooter, navGroups, parentView } from "./navigation";

describe("menu", () => {
  const menu = [...navGroups.flatMap((g) => g.items), ...navFooter].map((i) => i.id);

  it("l'entraînement à la visée s'ouvre depuis « En jeu », pas depuis le menu", () => {
    expect(menu).toContain("en-jeu");
    expect(menu).not.toContain("visee");
    expect(parentView.visee).toBe("en-jeu");
    expect(extraPages.map((p) => p.id)).toContain("visee"); // la recherche rapide la trouve encore
  });

  it("une page hors du menu ne se rattache qu'à une page du menu", () => {
    for (const parent of Object.values(parentView)) expect(menu).toContain(parent);
  });
});
