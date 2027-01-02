import { useEffect, useMemo, useRef, useState } from "react";
import { type Impact2D, lisImpacts } from "@/aim/analyse";
import { PORTEE_IMPACT } from "@/aim/simulation";
import { PillTabs } from "@/components/ui/PillTabs";
import { cn } from "@/lib/cn";
import { t } from "@/lib/langue";
import { nombre } from "./textes";

type Filtre = "tous" | "touches" | "manques";

/** Où partent les tirs autour du centre de la cible. Une unité = le rayon de la cible. */
export function Carte({ impacts, className, filtres = true }: { impacts: string; className?: string; filtres?: boolean }) {
  const points = useMemo(() => lisImpacts(impacts), [impacts]);
  const toile = useRef<HTMLCanvasElement>(null);
  const [filtre, setFiltre] = useState<Filtre>("tous");
  const [pres, setPres] = useState<Impact2D | null>(null);
  const vus = useMemo(() => points.filter((p) => filtre === "tous" || p.bon === (filtre === "touches")), [points, filtre]);

  useEffect(() => {
    const c = toile.current!;
    const g = c.getContext("2d")!;
    const peint = () => {
      const cote = c.clientWidth;
      if (!cote) return;
      const d = Math.min(2, window.devicePixelRatio);
      c.width = c.height = Math.round(cote * d);
      g.setTransform(d, 0, 0, d, 0, 0);
      const style = getComputedStyle(c);
      const jeton = (n: string) => style.getPropertyValue(`--color-${n}`).trim();
      const m = cote / 2;
      const k = m / PORTEE_IMPACT;
      g.fillStyle = jeton("tuile");
      g.beginPath();
      g.arc(m, m, k, 0, 7);
      g.fill();
      g.strokeStyle = jeton("discret");
      g.lineWidth = 1;
      g.stroke();
      g.globalAlpha = 0.35;
      g.beginPath();
      g.moveTo(m, 0);
      g.lineTo(m, cote);
      g.moveTo(0, m);
      g.lineTo(cote, m);
      g.stroke();

      // La densité se lit par superposition de halos, puis chaque tir garde son point.
      const r = Math.max(10, cote * 0.075);
      const halo = Math.min(0.3, 6 / Math.max(20, vus.length) + 0.05);
      for (const p of vus) {
        const x = m + p.x * k;
        const y = m - p.y * k;
        const f = g.createRadialGradient(x, y, 0, x, y, r);
        f.addColorStop(0, jeton(p.bon ? "accent" : "erreur"));
        f.addColorStop(1, "transparent");
        g.globalAlpha = halo;
        g.fillStyle = f;
        g.fillRect(x - r, y - r, r * 2, r * 2);
      }
      g.globalAlpha = 0.9;
      for (const p of vus) {
        const x = m + p.x * k;
        const y = m - p.y * k;
        g.beginPath();
        if (p.bon) {
          g.fillStyle = jeton("accent");
          g.arc(x, y, 1.8, 0, 7);
          g.fill();
        } else {
          // Manqué : une croix, pour ne pas dépendre de la couleur.
          g.strokeStyle = jeton("erreur");
          g.lineWidth = 1.4;
          g.moveTo(x - 2.4, y - 2.4);
          g.lineTo(x + 2.4, y + 2.4);
          g.moveTo(x + 2.4, y - 2.4);
          g.lineTo(x - 2.4, y + 2.4);
          g.stroke();
        }
      }
      if (vus.length >= 12) {
        const x = m + (vus.reduce((s, p) => s + p.x, 0) / vus.length) * k;
        const y = m - (vus.reduce((s, p) => s + p.y, 0) / vus.length) * k;
        g.globalAlpha = 1;
        g.strokeStyle = jeton("texte");
        g.lineWidth = 2;
        g.beginPath();
        g.arc(x, y, 6, 0, 7);
        g.stroke();
      }
      g.globalAlpha = 1;
    };
    const o = new ResizeObserver(peint);
    o.observe(c);
    return () => o.disconnect();
  }, [vus]);

  const survole = (e: React.PointerEvent<HTMLCanvasElement>) => {
    const b = e.currentTarget.getBoundingClientRect();
    const x = ((e.clientX - b.left) / b.width) * 2 * PORTEE_IMPACT - PORTEE_IMPACT;
    const y = PORTEE_IMPACT - ((e.clientY - b.top) / b.height) * 2 * PORTEE_IMPACT;
    let meilleur: Impact2D | null = null;
    let d = 0.3;
    for (const p of vus) {
      const e2 = Math.hypot(p.x - x, p.y - y);
      if (e2 < d) {
        d = e2;
        meilleur = p;
      }
    }
    setPres(meilleur);
  };

  return (
    <div className={cn("flex flex-col gap-3", className)}>
      {filtres && (
        <PillTabs
          label={t("Tirs affichés")}
          value={filtre}
          onChange={(v) => setFiltre(v as Filtre)}
          tabs={[
            { id: "tous", label: t("Tous") },
            { id: "touches", label: t("Touchés") },
            { id: "manques", label: t("Manqués") },
          ]}
        />
      )}
      <canvas ref={toile} onPointerMove={survole} onPointerLeave={() => setPres(null)} role="img" aria-label={t("{0} tirs autour du centre de la cible", String(vus.length))} className="aspect-square w-full rounded-xl bg-fond" />
      <p className="min-h-4 text-xs text-doux">
        {points.length === 0
          ? t("Aucun tir enregistré sur cette partie.")
          : pres
            ? t("{0} à {1} rayon du centre", pres.bon ? t("Touché") : t("Manqué"), nombre(Math.hypot(pres.x, pres.y), 2))
            : t("Le grand cercle est la cible, l'anneau clair ta moyenne.")}
      </p>
    </div>
  );
}
