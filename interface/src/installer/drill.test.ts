import { describe, expect, it } from "vitest";
import { arrete, avance, CIBLES, commence, DUREE_MS, moyenne, NEUF, RAYON, reprend, suspend, tire } from "./drill";

const des = () => 0.5;
const joue = (ms: number) => {
  let d = commence(des);
  for (let i = 0; i < CIBLES; i++) d = tire(avance(d, ms), d.cible!.x, d.cible!.y, des);
  return d;
};

describe("échauffement", () => {
  it("dix cibles, puis la moyenne des temps de réaction", () => {
    const d = joue(400);
    expect(d.phase).toBe("fini");
    expect(d.temps).toHaveLength(10);
    expect(moyenne(d)).toBe(400);
  });
  it("s'arrête à quinze secondes, même sans tir", () => {
    const d = avance(commence(des), DUREE_MS + 500);
    expect(d.phase).toBe("fini");
    expect(moyenne(d)).toBeNull();
  });
  it("un tir à côté compte comme raté et laisse la cible", () => {
    const d = commence(des);
    const r = tire(avance(d, 100), d.cible!.x + RAYON * 3, d.cible!.y, des);
    expect(r.rates).toBe(1);
    expect(r.cible).toEqual(d.cible);
  });
  it("une pause ne compte pas", () => {
    let d = suspend(avance(commence(des), 200));
    d = reprend(avance(d, 60_000));
    d = tire(avance(d, 100), d.cible!.x, d.cible!.y, des);
    expect(d.temps).toEqual([300]);
  });
  it("arrêt automatique : le résultat obtenu reste, plus rien ne se tire", () => {
    let d = commence(des);
    d = arrete(tire(avance(d, 250), d.cible!.x, d.cible!.y, des));
    expect(d.phase).toBe("fini");
    expect(moyenne(d)).toBe(250);
    expect(tire(d, 0.5, 0.5, des)).toBe(d);
    expect(arrete(NEUF)).toBe(NEUF);
  });
});
