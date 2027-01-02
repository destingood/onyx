import { Play, RotateCcw } from "lucide-react";
import { useCallback, useEffect, useRef, useState } from "react";
import { PillButton } from "@/components/ui/PillButton";
import { useIsAwake } from "@/hooks/useIsAwake";
import { arrete, avance, CIBLES, commence, type Drill, DUREE_MS, moyenne, NEUF, RAYON, reprend, suspend, tire } from "@/installer/drill";
import { cn } from "@/lib/cn";
import { t } from "@/lib/langue";

const HORLOGE_MS = 100;

/** Dix cibles pendant que le fichier arrive. `permis` passe à faux : la partie s'arrête, le résultat reste. */
export function MiniDrill({ permis, accent }: { permis: boolean; accent: string }) {
  const zone = useRef<HTMLDivElement>(null);
  const toile = useRef<HTMLCanvasElement>(null);
  const eveille = useIsAwake(zone);
  const [d, setD] = useState<Drill>(NEUF);
  const etat = useRef(d);
  const vu = useRef(0);

  const change = useCallback((suivant: Drill) => {
    etat.current = suivant;
    setD(suivant);
  }, []);
  /** Temps réellement passé depuis la dernière lecture de l'horloge. */
  const passe = useCallback(() => {
    const maintenant = performance.now();
    const ecart = maintenant - vu.current;
    vu.current = maintenant;
    return ecart;
  }, []);

  useEffect(() => {
    if (!permis) change(arrete(etat.current));
  }, [permis, change]);
  useEffect(() => {
    if (!eveille) change(suspend(etat.current));
  }, [eveille, change]);

  const enCours = d.phase === "joue";
  useEffect(() => {
    if (!enCours) return;
    vu.current = performance.now();
    const horloge = setInterval(() => change(avance(etat.current, passe())), HORLOGE_MS);
    return () => clearInterval(horloge);
  }, [enCours, change, passe]);

  const { cible } = d;
  useEffect(() => {
    const canvas = toile.current;
    const c = canvas?.getContext("2d");
    if (!canvas || !c) return;
    const dessine = () => {
      const echelle = window.devicePixelRatio || 1;
      const l = canvas.clientWidth;
      const h = canvas.clientHeight;
      canvas.width = Math.round(l * echelle);
      canvas.height = Math.round(h * echelle);
      c.setTransform(echelle, 0, 0, echelle, 0, 0);
      if (!cible) return;
      const r = RAYON * h;
      for (const [part, alpha] of [[1, 0.22], [0.62, 0.5], [0.26, 1]] as const) {
        c.globalAlpha = alpha;
        c.fillStyle = accent;
        c.beginPath();
        c.arc(cible.x * l, cible.y * h, r * part, 0, Math.PI * 2);
        c.fill();
      }
    };
    const observe = new ResizeObserver(dessine);
    observe.observe(canvas);
    return () => observe.disconnect();
  }, [cible, accent]);

  const vise = (e: React.PointerEvent<HTMLCanvasElement>) => {
    if (etat.current.phase !== "joue") return;
    const r = e.currentTarget.getBoundingClientRect();
    change(tire(avance(etat.current, passe()), (e.clientX - r.left) / r.width, (e.clientY - r.top) / r.height, Math.random, r.width / r.height));
  };
  const lance = () => {
    vu.current = performance.now();
    change(commence());
  };
  const ms = moyenne(d);
  const reste = Math.ceil((DUREE_MS - d.ecoule) / 1000);

  return (
    <div ref={zone} className="relative h-full min-h-0 overflow-hidden rounded-2xl border border-texte/[0.08] bg-carte/90" data-drill={d.phase}>
      <canvas ref={toile} onPointerDown={vise} aria-label={t("Zone d'échauffement")} className={cn("absolute inset-0 size-full touch-none", enCours && "cursor-crosshair")} />
      {enCours && (
        <p className="pointer-events-none absolute inset-x-4 top-3 flex justify-between font-mono text-xs text-doux tabular-nums">
          <span>{t("{0} sur {1}", d.temps.length, CIBLES)}</span>
          <span>{t("{0} s", reste)}</span>
        </p>
      )}
      {!enCours && (
        <div className="absolute inset-0 grid place-content-center justify-items-center gap-3 px-6 text-center">
          {d.phase === "fini" ? (
            <>
              <p className="font-mono text-4xl font-bold text-accent tabular-nums" role="status">
                {ms === null ? "—" : t("{0} ms", ms)}
              </p>
              <p className="text-sm text-doux">
                {ms === null ? t("Aucune cible touchée.") : t("en moyenne par cible, {0} sur {1} touchées, {2} à côté", d.temps.length, CIBLES, d.rates)}
              </p>
            </>
          ) : (
            <>
              <p className="font-display text-base font-bold">{d.phase === "pause" ? t("En pause") : t("Dix cibles, quinze secondes")}</p>
              <p className="max-w-sm text-sm text-doux">{t("Le téléchargement continue. Ce résultat ne compte pas dans tes records de visée.")}</p>
            </>
          )}
          {permis ? (
            <PillButton tone="accent" onClick={() => (d.phase === "pause" ? change(reprend(etat.current)) : lance())}>
              {d.phase === "fini" ? <RotateCcw className="size-3.5" aria-hidden="true" /> : <Play className="size-3.5" aria-hidden="true" />}
              {d.phase === "pause" ? t("Reprendre") : d.phase === "fini" ? t("Rejouer") : t("Commencer")}
            </PillButton>
          ) : (
            <p className="text-xs text-discret">{t("Téléchargement terminé : l'échauffement s'arrête là.")}</p>
          )}
        </div>
      )}
    </div>
  );
}
