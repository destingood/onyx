import { useCallback, useEffect, useState } from "react";
import type { PcReleve, PcScene } from "@/data/types";
import { ask, inOnyx } from "@/lib/host";

const INTERVALLE_MS = 1500;
/** Une minute de courbe. */
const POINTS = 40;

export interface Pc {
  scene: PcScene | null;
  releve: PcReleve | null;
  courbes: Record<string, { v: number | null }[]>;
  echec: string | null;
  relire: () => void;
}

interface Demo {
  scene: PcScene;
  releve: PcReleve;
}

let demo: Promise<Demo> | undefined;
const lisDemo = () => (demo ??= import("@/data/pcDemo.json").then((m) => m.default as unknown as Demo));

/** Démonstration : la valeur principale respire autour de l'exemple ; dans ONYX, tout vient du PC. */
async function fichesDemo(): Promise<PcReleve> {
  const { releve } = await lisDemo();
  return {
    ...releve,
    fiches: releve.fiches.map((f) => {
      if (f.point == null) return f;
      const v = Math.max(0, f.point * (0.85 + Math.random() * 0.3));
      return { ...f, point: v, grand: v.toLocaleString("fr-FR", { maximumFractionDigits: f.max ? 0 : 1 }) };
    }),
  };
}

export function usePc(): Pc {
  const [scene, setScene] = useState<PcScene | null>(null);
  const [releve, setReleve] = useState<PcReleve | null>(null);
  const [courbes, setCourbes] = useState<Pc["courbes"]>({});
  const [echec, setEchec] = useState<string | null>(null);
  const [essai, setEssai] = useState(0);

  useEffect(() => {
    let vivant = true;
    let occupe = false;
    let minuterie = 0;
    const lis = async () => {
      // Fenêtre masquée ou lecture en cours : ce tour est sauté.
      if (occupe || document.hidden) return;
      occupe = true;
      try {
        const r = inOnyx ? await ask<PcReleve | null>("fiches") : await fichesDemo();
        if (!vivant || !r) return;
        setReleve(r);
        setCourbes((c) => Object.fromEntries(r.fiches.map((f) => [f.id, [...(c[f.id] ?? []).slice(1 - POINTS), { v: f.point }]])));
      } catch (erreur) {
        console.warn("Relevé du matériel impossible", erreur);
      } finally {
        occupe = false;
      }
    };
    (inOnyx ? ask<PcScene>("pc") : lisDemo().then((d) => d.scene)).then(
      (s) => {
        if (!vivant) return;
        setScene(s);
        void lis();
        minuterie = window.setInterval(() => void lis(), INTERVALLE_MS);
      },
      (e: Error) => vivant && setEchec(e.message),
    );
    return () => {
      vivant = false;
      window.clearInterval(minuterie);
    };
  }, [essai]);

  const relire = useCallback(() => {
    setEchec(null);
    setEssai((n) => n + 1);
  }, []);
  return { scene, releve, courbes, echec, relire };
}
