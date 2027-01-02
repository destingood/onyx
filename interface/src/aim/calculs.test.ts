import { describe, expect, test } from "vitest";
import { cmPar360, convertit, EQUIVALENCES, eDpi, fovDuJeu, fovHorizontal, fovVertical, JEUX, jeuDe, RATIOS, resumeProfil, sensPour } from "./balistique";
import { classeGeste, SuiviGeste } from "./geste";
import { CORPS, type Impact, RIEN, rayonBoite, rayonCapsule, rayonMannequin, rayonSphere, TETE } from "./hitbox";
import { candidats, choisis, compare, debutPsa, finiePsa, reviens } from "./psa";

describe("sensibilité", () => {
  test("cm/360 et eDPI", () => {
    expect(cmPar360(800, 0.35, 0.07)).toBeCloseTo(46.65, 2);
    expect(cmPar360(800, 1, 0.022)).toBeCloseTo(51.95, 2);
    expect(eDpi(800, 0.35)).toBe(280);
  });
  test("la conversion garde le cm/360 dans tous les jeux", () => {
    for (const j of JEUX) expect(cmPar360(1600, convertit(0.35, 0.07, j.yaw), j.yaw)).toBeCloseTo(cmPar360(1600, 0.35, 0.07), 6);
    expect(convertit(0.35, 0.07, 0.022)).toBeCloseTo(1.1136, 4);
  });
  test("sensPour est l'inverse de cmPar360", () => expect(cmPar360(1600, sensPour(32.6, 1600, 0.07), 0.07)).toBeCloseTo(32.6, 9));
  test("chaque équivalence vise un jeu connu", () => expect(EQUIVALENCES.every((n) => JEUX.some((j) => j.nom === n))).toBe(true));
});

describe("champ de vision", () => {
  test("Valorant", () => {
    const f = fovDuJeu(jeuDe("Valorant"), 103, RATIOS["16:9"]);
    expect(f.h).toBeCloseTo(103, 6);
    expect(f.v).toBeCloseTo(70.53, 2);
  });
  test("Counter-Strike 2, base 4:3, selon le ratio", () => {
    const cs = jeuDe("Counter-Strike 2");
    expect(fovDuJeu(cs, 90, RATIOS["4:3"]).h).toBeCloseTo(90, 6);
    expect(fovDuJeu(cs, 90, RATIOS["4:3"]).v).toBeCloseTo(73.74, 2);
    expect(fovDuJeu(cs, 90, RATIOS["16:9"]).h).toBeCloseTo(106.26, 2);
    expect(fovDuJeu(cs, 90, RATIOS["16:10"]).h).toBeCloseTo(100.39, 2);
    expect(fovDuJeu(cs, 90, RATIOS["21:9"]).h).toBeCloseTo(121.28, 2);
  });
  test("Rainbow Six est noté en vertical", () => expect(fovDuJeu(jeuDe("Rainbow Six Siege"), 74, RATIOS["16:9"]).v).toBe(74));
  test("aller et retour", () => {
    for (const r of Object.values(RATIOS)) for (const h of [60, 90, 103, 120]) expect(fovHorizontal(fovVertical(h, r), r)).toBeCloseTo(h, 9);
  });
  test("résumé d'un profil", () => {
    const r = resumeProfil({ jeu: "Valorant", dpi: 800, sens: 0.5, fov: 103, ratio: "16:9" });
    expect(r.cm).toBeCloseTo(32.66, 2);
    expect(r.parPoint).toBeCloseTo(0.035, 9);
  });
});

describe("PSA", () => {
  test("exemple publié par psamethod.com, base 1", () => {
    let e = debutPsa(1);
    expect(candidats(e)).toEqual({ basse: 0.5, haute: 1.5 });
    const bases: number[] = [];
    for (const c of ["basse", "haute", "haute", "basse", "haute", "haute"] as const) {
      e = choisis(e, c);
      bases.push(e.base);
    }
    [0.75, 0.9375, 1.125, 0.956, 1.052, 1.104].forEach((b, i) => expect(bases[i]).toBeCloseTo(b, 2));
    expect(finiePsa(e)).toBe(false);
    e = choisis(e, "haute");
    expect(finiePsa(e)).toBe(true);
    expect(choisis(e, "haute")).toBe(e);
  });
  test("bornes : tout en bas, tout en haut", () => {
    const tout = (c: "basse" | "haute") => Array.from({ length: 7 }).reduce<ReturnType<typeof debutPsa>>((e) => choisis(e, c), debutPsa(1)).base;
    expect(tout("basse")).toBeCloseTo(0.3189, 3);
    expect(tout("haute")).toBeCloseTo(2.5527, 3);
  });
  test("revenir d'une manche rend la base exacte", () => {
    const un = choisis(debutPsa(0.4), "haute");
    expect(reviens(choisis(un, "basse"))).toEqual(un);
  });
  test("écart faible : la mesure ne tranche pas", () => {
    const a = { precision: 80, suivi: 60, depassement: 20 };
    expect(compare(a, { ...a, precision: 82 }).serre).toBe(true);
    expect(compare(a, { ...a, precision: 95 })).toMatchObject({ meilleur: "haute", serre: false });
    expect(compare(a, { ...a, depassement: 70 }).meilleur).toBe("basse");
  });
});

describe("hitboxes", () => {
  const sortie: Impact = { zone: RIEN, distance: -1 };
  const vise = (y: number, x = 0) => {
    const d = Math.hypot(x, y, 10);
    rayonMannequin(0, 0, 0, x / d, y / d, -10 / d, 0, -1.65, -10, 1, sortie);
    return sortie.zone;
  };
  test("sphère : centre, bord, à côté, derrière, de l'intérieur", () => {
    expect(rayonSphere(0, 0, 0, 0, 0, -1, 0, 0, -10, 1)).toBeCloseTo(9);
    expect(rayonSphere(0, 0, 0, 0, 0, -1, 0.999, 0, -10, 1)).toBeGreaterThan(0);
    expect(rayonSphere(0, 0, 0, 0, 0, -1, 1.001, 0, -10, 1)).toBe(-1);
    expect(rayonSphere(0, 0, 0, 0, 0, -1, 0, 0, 10, 1)).toBe(-1);
    expect(rayonSphere(0, 0, 0, 0, 0, -1, 0, 0, 0, 1)).toBeCloseTo(1);
  });
  test("capsule : flanc, calotte, trop haut, rayon vertical", () => {
    expect(rayonCapsule(0, 0, 0, 0, 0, -1, 0, -1, 1, -10, 0.5)).toBeCloseTo(9.5);
    expect(rayonCapsule(0, 1.4, 0, 0, 0, -1, 0, -1, 1, -10, 0.5)).toBeCloseTo(9.7);
    expect(rayonCapsule(0, 1.51, 0, 0, 0, -1, 0, -1, 1, -10, 0.5)).toBe(-1);
    expect(rayonCapsule(0, 5, -10, 0, -1, 0, 0, -1, 1, -10, 0.5)).toBeCloseTo(3.5);
  });
  test("mannequin : tête, corps, entre les jambes et à côté", () => {
    expect(vise(0.02)).toBe(TETE);
    expect(vise(-0.6)).toBe(CORPS);
    expect(vise(0.3)).toBe(RIEN);
    expect(vise(-0.6, 0.3)).toBe(RIEN);
    expect(vise(0.02, 0.2)).toBe(RIEN);
  });
  test("boîte : face, à côté, parallèle dehors", () => {
    const b = { x0: -1, y0: -1, z0: -11, x1: 1, y1: 1, z1: -9 };
    expect(rayonBoite(0, 0, 0, 0, 0, -1, b)).toBeCloseTo(9);
    expect(rayonBoite(2, 0, 0, 0, 0, -1, b)).toBe(-1);
    expect(rayonBoite(0, 0, 0, 0, 0, 1, b)).toBe(-1);
  });
});

describe("premier geste", () => {
  test("avant, dessus, après, trop court", () => {
    expect(classeGeste(17, 20, 1)).toBe("avant");
    expect(classeGeste(19.5, 20, 1)).toBe("dessus");
    expect(classeGeste(22, 20, 1)).toBe("apres");
    expect(classeGeste(3, 2, 1)).toBe("ignore");
  });
  /** Un geste de « but » degrés en 150 ms, puis l'arrêt. */
  const joue = (but: number) => {
    const g = new SuiviGeste();
    g.commence(0, 0);
    for (let i = 1; i <= 60; i++) {
      const x = Math.min(1, i / 18);
      if (g.avance(but * x * x * (3 - 2 * x), 0, 1 / 120)) return g.classe(20, 0, 1);
    }
    return "jamais";
  };
  test("mesuré sur un vrai mouvement", () => {
    expect(joue(25)).toBe("apres");
    expect(joue(20)).toBe("dessus");
    expect(joue(14)).toBe("avant");
  });
  test("le tir clôt le geste une seule fois", () => {
    const g = new SuiviGeste();
    g.commence(0, 0);
    for (let i = 1; i <= 6; i++) g.avance(i, 0, 1 / 120);
    expect(g.tir()).toBe(true);
    expect(g.tir()).toBe(false);
  });
});
