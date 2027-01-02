import { describe, expect, test } from "vitest";
import { MODE_NEUTRE, MODES } from "@/data/modesVisee";
import { biais, defaut, faibleEtFort, lisImpacts, notesAxes, noteSur100, prochainPalier, rangDe, record, serieJours } from "./analyse";
import { JoueurSimule } from "./joueurSimule";
import { paliersDuMode } from "./paliers";
import { ABATTUE, CIBLES_MAX, RATE, regle, Simulation, TOUCHE_TETE } from "./simulation";
import type { Difficulte, Mode, Paliers, Partie } from "./types";

const niveaux: Difficulte[] = ["facile", "moyen", "difficile", "cauchemar"];

function simule(mode: Mode, niveau: number, graine = 5, ips = 120) {
  const sim = new Simulation(mode, graine);
  const j = new JoueurSimule(niveau, graine + 1);
  while (!sim.fini) j.joue(sim, 1 / ips);
  return sim;
}
const neutre = (reste: Partial<Mode>) => new Simulation({ ...MODE_NEUTRE, id: "t", nom: "t", ...reste }, 3);
function viseCible(sim: Simulation, i = 0) {
  const c = sim.cibles[i]!;
  sim.tourne(sim.lacetDe(c) - sim.lacet, sim.tangageDe(c) - sim.tangage);
}

describe("les modes d'ONYX", () => {
  test("au moins 24, identifiants uniques", () => {
    expect(MODES.length).toBeGreaterThanOrEqual(24);
    expect(new Set(MODES.map((m) => m.id)).size).toBe(MODES.length);
  });
  for (const m of MODES)
    test(`${m.id} se joue à chaque difficulté`, () => {
      for (const d of niveaux) {
        const sim = simule(regle(m, d, 30), 0.97);
        const r = sim.resultat();
        expect(r.touches, d).toBeGreaterThan(3);
        expect(r.score, d).toBeGreaterThan(0);
        expect(r.secondes).toBeCloseTo(30, 1);
        expect(r.precision).toBeLessThanOrEqual(100);
        if (m.pv > 0) expect(r.abattues, d).toBeGreaterThan(1);
        for (const c of sim.cibles) expect(Number.isFinite(c.x + c.y + c.z)).toBe(true);
      }
      const p = paliersDuMode(m, "moyen");
      for (let i = 1; i < 6; i++) expect(p[i]!).toBeGreaterThan(p[i - 1]!);
    });
  test("un bon joueur simulé bat un débutant partout", () => {
    for (const m of MODES) {
      const moyenne = (n: number) => [1, 2, 3].reduce((s, g) => s + simule(regle(m, "moyen", 30), n, g).score, 0);
      expect(moyenne(0.95), m.id).toBeGreaterThan(moyenne(0.05));
    }
  });
  test("la difficulté change vraiment taille, vitesse et délai", () => {
    const m = MODES.find((x) => x.id === "flick-eclair")!;
    const f = regle(m, "facile");
    const c = regle(m, "cauchemar");
    expect(f.rayonMin).toBeGreaterThan(c.rayonMin);
    expect(f.vie).toBeGreaterThan(c.vie);
    const s = MODES.find((x) => x.id === "strafe")!;
    expect(regle(s, "facile").vitesse).toBeLessThan(regle(s, "cauchemar").vitesse);
  });
});

describe("règles", () => {
  test("même graine, même partie", () => {
    const m = regle(MODES[0]!, "moyen", 30);
    expect(simule(m, 0.6, 9).resultat()).toEqual(simule(m, 0.6, 9).resultat());
  });
  test("relance remet tout à zéro", () => {
    const m = regle(MODES[3]!, "moyen", 30);
    const sim = simule(m, 0.6, 9);
    sim.relance(21);
    expect(sim.resultat()).toEqual(new Simulation(m, 21).resultat());
    expect(sim.cibles.map((c) => [c.x, c.y])).toEqual(new Simulation(m, 21).cibles.map((c, i) => (c.active ? [c.x, c.y] : [sim.cibles[i]!.x, sim.cibles[i]!.y])));
  });
  test("tirer dans le vide casse la série et coûte des points", () => {
    const sim = neutre({ nombre: 2 });
    viseCible(sim, 0);
    sim.appuie();
    expect(sim.evenement & ABATTUE).toBeTruthy();
    expect(sim.serie).toBe(1);
    sim.evenement = 0;
    sim.relache();
    sim.avance(0.2);
    sim.tourne(0, 80);
    const avant = sim.score;
    sim.appuie();
    expect(sim.evenement & RATE).toBeTruthy();
    expect(sim.serie).toBe(0);
    expect(sim.score).toBeLessThan(avant);
  });
  test("le clic respecte la cadence", () => {
    const sim = neutre({ cadence: 5 });
    sim.appuie();
    sim.appuie();
    expect(sim.tirs).toBe(1);
  });
  test("mannequin : la tête abat d'un coup, le corps use la vie", () => {
    const sim = neutre({ forme: "mannequin", rayonMin: 0.13, rayonMax: 0.13, pv: 3, zoneV: 0 });
    viseCible(sim);
    sim.tourne(0, -3);
    sim.appuie();
    expect(sim.abattues).toBe(0);
    expect(sim.cibles[0]!.pv).toBe(2);
    sim.avance(0.2);
    viseCible(sim);
    sim.appuie();
    expect(sim.evenement & TOUCHE_TETE).toBeTruthy();
    expect(sim.abattues).toBe(1);
  });
  test("un mur arrête le tir", () => {
    const sim = new Simulation(regle(MODES.find((m) => m.id === "decal")!, "moyen"), 4);
    const c = sim.cibles[0]!;
    expect(c.active && !c.visible).toBe(true);
    viseCible(sim);
    expect(sim.vise().cible).toBe(-1);
    for (let i = 0; i < 400 && !c.visible; i++) sim.avance(0.01);
    expect(c.visible).toBe(true);
    viseCible(sim);
    expect(sim.vise().cible).toBe(0);
  });
  test("vague : rien ne réapparaît avant la fin de la série", () => {
    const sim = neutre({ nombre: 3, vague: true });
    for (let n = 2; n >= 1; n--) {
      viseCible(sim, sim.plusProche());
      sim.appuie();
      sim.avance(0.3);
      expect(sim.cibles.filter((c) => c.active).length).toBe(n);
    }
    viseCible(sim, sim.plusProche());
    sim.appuie();
    sim.avance(0.01);
    expect(sim.cibles.filter((c) => c.active).length).toBe(3);
  });
  test("cible qui rétrécit puis disparaît", () => {
    const sim = neutre({ vie: 1, retrecit: true });
    const c = sim.cibles[0]!;
    sim.avance(0.5);
    expect(c.rayon).toBeCloseTo(c.rayonNeuf / 2, 1);
    sim.avance(0.55);
    expect(sim.perdues).toBe(1);
  });
  test("60 ou 240 images par seconde : même trajet", () => {
    const m = regle(MODES.find((x) => x.id === "boules")!, "moyen", 30);
    const a = new Simulation(m, 8);
    const b = new Simulation(m, 8);
    for (let i = 0; i < 300; i++) a.avance(1 / 60);
    for (let i = 0; i < 1200; i++) b.avance(1 / 240);
    for (let i = 0; i < 3; i++) expect(Math.abs(a.cibles[i]!.x - b.cibles[i]!.x)).toBeLessThan(0.2);
  });
  test("suivi : rester dessus sans tirer ne donne pas 100 %", () => {
    const sim = neutre({ tir: "maintenu", cadence: 20, pv: 0, duree: 10 });
    viseCible(sim);
    sim.appuie();
    sim.avance(5);
    sim.relache();
    sim.avance(6);
    expect(sim.resultat().precision).toBeGreaterThan(40);
    expect(sim.resultat().precision).toBeLessThan(60);
  });
  test("valeurs extrêmes d'un mode personnel : aucune erreur", () => {
    const sim = neutre({ nombre: 99, zoneH: 0, zoneV: 0, rayonMin: 2, rayonMax: 2, distance: 3, duree: 10 });
    sim.avance(11);
    expect(sim.cibles.length).toBe(CIBLES_MAX);
    expect(sim.fini).toBe(true);
  });
});

describe("mesures", () => {
  const paliers: Paliers = [100, 200, 300, 400, 500, 600];
  const partie = (p: Partial<Partie>): Partie => ({
    ...new Simulation(MODE_NEUTRE, 1).resultat(),
    id: "1", date: 1e12, modeId: "grille-3", modeNom: "", categorie: "clics", difficulte: "moyen", duree: 60, secondes: 60, complete: true, jeu: "", cm: 30, ...p,
  });
  test("rang ramené à la minute", () => {
    expect(rangDe(99, 60, paliers)).toBe(-1);
    expect(rangDe(100, 60, paliers)).toBe(0);
    expect(rangDe(100, 30, paliers)).toBe(1);
    expect(rangDe(900, 90, paliers)).toBe(5);
    expect(rangDe(100, 0, paliers)).toBe(-1);
  });
  test("chemin vers le palier suivant", () => {
    expect(prochainPalier(125, 30, paliers)).toEqual({ rang: 1, suivant: 2, cible: 150, part: 0.5 });
    expect(prochainPalier(900, 60, paliers)).toMatchObject({ suivant: null, part: 1 });
    expect(noteSur100(600, 60, paliers)).toBe(100);
    expect(noteSur100(0, 60, paliers)).toBe(0);
  });
  test("impacts écrits puis relus", () => {
    const sim = neutre({ nombre: 1 });
    viseCible(sim);
    sim.tourne(sim.rayonDe(sim.cibles[0]!) * 0.5, 0);
    sim.appuie();
    const [p] = lisImpacts(sim.resultat().impacts);
    expect(p!.bon).toBe(true);
    expect(p!.x).toBeCloseTo(0.5, 1);
    expect(Math.abs(p!.y)).toBeLessThan(0.05);
    expect(lisImpacts("pas du base64 !")).toEqual([]);
  });
  test("un biais ne se nomme qu'avec assez de tirs", () => {
    const p = (n: number, x: number, y: number) => Array.from({ length: n }, () => ({ x, y, bon: true }));
    expect(biais(p(5, 1, 0)).sens).toBeNull();
    expect(biais(p(20, 0.1, 0.1)).sens).toBeNull();
    expect(biais(p(20, 0.6, 0.2)).sens).toBe("droite");
    expect(biais(p(20, 0.1, -0.5)).sens).toBe("bas");
  });
  test("défaut principal", () => {
    expect(defaut(partie({ tirs: 5 }), false)).toBe("aucune-donnee");
    expect(defaut(partie({ tirs: 50, depasse: 45, court: 10, precision: 80 }), false)).toBe("depasse");
    expect(defaut(partie({ tirs: 50, depasse: 10, court: 45, precision: 80 }), false)).toBe("court");
    expect(defaut(partie({ tirs: 50, depasse: 5, court: 25, precision: 80 }), true)).toBe("derriere");
    expect(defaut(partie({ tirs: 50, depasse: 10, court: 10, precision: 50 }), false)).toBe("imprecis");
    expect(defaut(partie({ tirs: 50, depasse: 10, court: 10, precision: 95 }), false)).toBe("aucun");
  });
  test("un geste trop long est vu comme un dépassement", () => {
    const sim = neutre({ zoneH: 90, ecartMin: 25, zoneV: 0 });
    for (let n = 0; n < 12; n++) {
      const but = (sim.lacetDe(sim.cibles[0]!) - sim.lacet) * 1.25;
      for (let i = 0; i < 18; i++) {
        sim.tourne(but / 18, 0);
        sim.avance(1 / 120);
      }
      sim.avance(0.2);
      viseCible(sim);
      sim.appuie();
      sim.avance(0.15);
    }
    expect(sim.resultat().depasse).toBeGreaterThan(80);
    expect(sim.resultat().court).toBe(0);
  });
  test("axes : vides sans partie, faible et fort ensuite", () => {
    const de = () => paliers;
    expect(Object.values(notesAxes([], de, 1e12))).toEqual([null, null, null, null, null, null]);
    const jeu = [partie({ score: 600 }), partie({ modeId: "strafe", categorie: "suivi", score: 100 }), partie({ modeId: "reflexe", categorie: "reaction", score: 600, complete: false })];
    const n = notesAxes(jeu, de, 1e12);
    expect(n.clics).toBe(100);
    expect(n.reaction).toBeNull();
    expect(faibleEtFort(n)).toEqual({ faible: "suivi", fort: "clics" });
    expect(notesAxes(jeu, de, 1e12 + 40 * 86_400_000).clics).toBeNull();
  });
  test("record : même mode, même difficulté, même durée, partie finie", () => {
    const jeu = [partie({ score: 50 }), partie({ score: 80, duree: 90 }), partie({ score: 90, complete: false }), partie({ score: 70, difficulte: "facile" })];
    expect(record(jeu, "grille-3", "moyen", 60)!.score).toBe(50);
    expect(record(jeu, "strafe", "moyen", 60)).toBeNull();
  });
  test("série de jours", () => {
    const j = new Date(2027, 0, 10, 15).getTime();
    const il = (n: number) => partie({ date: new Date(2027, 0, 10 - n, 20).getTime() });
    expect(serieJours([il(1), il(2), il(4)], j)).toBe(2);
    expect(serieJours([il(0), il(1)], j)).toBe(2);
    expect(serieJours([il(2)], j)).toBe(0);
  });
});
