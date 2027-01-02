import { useRetentionStore } from "@/store/retentionStore";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";

/** Cible en coordonnées d'écran de l'arène : x et y de -1 à 1, r en part de la hauteur. Les vues 3D et 2D partagent ces nombres. */
export interface Cible {
  id: number;
  x: number;
  y: number;
  r: number;
  ne: number;
}

export type Exercice = "flick" | "suivi" | "micro";
export const DUREE_S = 30;

export interface Resultat {
  exercice: Exercice;
  score: number;
  /** Part des tirs au but, ou du temps passé sur la cible pour le suivi. null : aucun tir. */
  precision: number | null;
  /** Temps moyen entre l'apparition et le tir au but. null pour le suivi, ou sans tir au but. */
  reaction: number | null;
  record: boolean;
}

const cle = (e: Exercice) => `onyx-echauffement-${e}`;
export const recordDe = (e: Exercice) => Number(localStorage.getItem(cle(e))) || 0;

const hasard = (min: number, max: number) => min + Math.random() * (max - min);
let suivant = 0;

function nouvelle(e: Exercice | null, avant?: Cible): Cible {
  const pose = (x: number, y: number, r: number): Cible => ({ id: ++suivant, x, y, r, ne: performance.now() });
  if (e === "suivi") return pose(0, 0, 0.085);
  if (e === "micro") return pose(hasard(-0.2, 0.2), hasard(-0.22, 0.22), 0.032);
  let x = 0;
  let y = 0;
  // Un flick part loin de la cible d'avant, sinon ce n'en est pas un.
  do {
    x = hasard(-0.78, 0.78);
    y = hasard(-0.55, 0.5);
  } while (avant && Math.abs(x - avant.x) < 0.3);
  return pose(x, y, e ? 0.055 : 0.065);
}

/** Trajectoire du suivi : deux sinus par axe, lisse mais sans période évidente. */
export const trajectoire = (s: number): [number, number] => [0.5 * Math.sin(s * 0.9) + 0.2 * Math.sin(s * 2.3), 0.26 * Math.sin(s * 1.3 + 1) + 0.12 * Math.sin(s * 2.9)];

export function useEchauffement(eveille: boolean, fete: () => void) {
  const [exercice, setExercice] = useState<Exercice | null>(null);
  const [cibles, setCibles] = useState<Cible[]>(() => [nouvelle(null), nouvelle(null), nouvelle(null)]);
  const [restant, setRestant] = useState(DUREE_S);
  const [resultat, setResultat] = useState<Resultat | null>(null);
  const [interrompu, setInterrompu] = useState(false);
  const mesures = useRef({ debut: 0, tirs: 0, touches: 0, somme: 0, score: 0, surCible: 0, total: 0 });

  const libre = useCallback(() => {
    setExercice(null);
    setCibles([nouvelle(null), nouvelle(null), nouvelle(null)]);
  }, []);

  const demarre = useCallback((e: Exercice) => {
    mesures.current = { debut: performance.now(), tirs: 0, touches: 0, somme: 0, score: 0, surCible: 0, total: 0 };
    setResultat(null);
    setInterrompu(false);
    setRestant(DUREE_S);
    setCibles([nouvelle(e)]);
    setExercice(e);
  }, []);

  const termine = useCallback(
    (e: Exercice) => {
      const m = mesures.current;
      const suivi = e === "suivi";
      const score = Math.round(suivi ? m.surCible * 100 : m.score);
      const record = score > recordDe(e);
      if (record) localStorage.setItem(cle(e), String(score));
      setResultat({
        exercice: e,
        score,
        precision: suivi ? (m.total > 0 ? (100 * m.surCible) / m.total : null) : m.tirs > 0 ? (100 * m.touches) / m.tirs : null,
        reaction: suivi || m.touches === 0 ? null : m.somme / m.touches,
        record,
      });
      if (record) fete();
      useRetentionStore.getState().warmup();
      libre();
    },
    [fete, libre],
  );

  useEffect(() => {
    if (!exercice) return;
    if (!eveille) {
      // Fenêtre quittée : un résultat compté pendant l'absence serait faux.
      setInterrompu(true);
      libre();
      return;
    }
    const horloge = setInterval(() => {
      const reste = DUREE_S - (performance.now() - mesures.current.debut) / 1000;
      if (reste <= 0) termine(exercice);
      else setRestant(Math.ceil(reste));
    }, 100);
    return () => clearInterval(horloge);
  }, [exercice, eveille, termine, libre]);

  /** Chaque clic dans l'arène ; `id` absent : à côté. Rend le temps de réaction en ms si la cible est touchée. */
  const tire = useCallback(
    (id?: number): number | null => {
      if (exercice === "suivi") return null;
      const m = mesures.current;
      m.tirs++;
      const cible = cibles.find((c) => c.id === id);
      if (!cible) return null;
      const ms = performance.now() - cible.ne;
      m.touches++;
      m.somme += ms;
      m.score += Math.max(20, 150 - ms / 10);
      setCibles((l) => l.map((c) => (c.id === id ? nouvelle(exercice, c) : c)));
      return ms;
    },
    [cibles, exercice],
  );

  /** Suivi : une image de plus, curseur sur la cible ou non. */
  const suis = useCallback((surCible: boolean, dt: number) => {
    mesures.current.total += dt;
    if (surCible) mesures.current.surCible += dt;
  }, []);

  const depuis = useCallback(() => (performance.now() - mesures.current.debut) / 1000, []);

  return useMemo(
    () => ({ exercice, cibles, restant, resultat, interrompu, demarre, arrete: libre, tire, suis, depuis }),
    [exercice, cibles, restant, resultat, interrompu, demarre, libre, tire, suis, depuis],
  );
}

export type Echauffement = ReturnType<typeof useEchauffement>;
