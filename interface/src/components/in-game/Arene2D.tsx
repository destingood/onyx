import { useEffect, useId, useRef } from "react";
import { trajectoire } from "@/hooks/useEchauffement";
import { cn } from "@/lib/cn";
import { type Courbe, matriceDaltonisme, table } from "@/lib/filtre";
import type { SceneProps } from "./types";

function Silhouette({ x, echelle }: { x: number; echelle: number }) {
  return (
    <g transform={`translate(${x} 292) scale(${echelle})`}>
      <ellipse rx="44" ry="7" fill="#000" opacity="0.45" />
      <path d="M-24-4l4-62 4-48h32l4 48 4 62h-15l-7-58h-4l-7 58z" fill="#2c2a25" />
      <path d="M-30-182l12-8h36l12 8-8 70h-44z" fill="#454239" />
      <path d="M-31-181l-12 8-5 44 9 2 12-34zM31-181l12 8 5 44-9 2-12-34z" fill="#38352e" />
      <path d="M0-166l16 13v8L0-158l-16 13v-8z" fill="var(--neon)" />
      <path d="M-12-226h24l7 9v18l-9 9h-20l-9-9v-18z" fill="#4a473f" />
      <path d="M-14-213h28v7h-28z" fill="var(--neon)" />
    </g>
  );
}

function Decor() {
  return (
    <svg viewBox="0 0 1000 360" preserveAspectRatio="xMidYMid slice" className="absolute inset-0 size-full" aria-hidden="true">
      <path d="M0 0h1000v232H0z" fill="#1c1a16" />
      {[0, 1, 2, 3, 4].map((i) => (
        <path key={i} d={`M${i * 200 + 6} 0h188v226h-188z`} fill={i % 2 ? "#26241f" : "#2c2a24"} />
      ))}
      {[200, 400, 600, 800].map((x) => (
        <path key={x} d={`M${x - 1.5} 18h3v196h-3z`} fill="var(--neon)" />
      ))}
      <path d="M0 232h1000v128H0z" fill="#161512" />
      <path d="M0 231h1000v2H0z" fill="var(--neon)" opacity="0.7" />
      <path d="M330 233h340l150 127H180z" fill="#201e1a" />
      <g transform="translate(452 62) scale(1.5)" fill="var(--neon)" opacity="0.35">
        <path fillRule="evenodd" d="M18 4h28l14 14v28L46 60H18L4 46V18z M32 15 12 35v9l20-20 20 20v-9z M32 33 21 44l6 6h10l6-6z" />
      </g>
    </svg>
  );
}

const neutre = (c: Courbe) => c.dose === 0;

/** L'arène sans 3D : un dessin fixe, les mêmes cibles, les mêmes réglages. La boucle ne tourne que pendant l'exercice de suivi. */
export function Arene2D({ eveille, calme, strafe, ambiance, cibles, exercice, courbe, apercu, partage, depuis, suis, onTir }: SceneProps) {
  const id = useId();
  const cadre = useRef<HTMLDivElement>(null);
  const mobile = useRef<HTMLSpanElement>(null);
  const souris = useRef({ x: -999, y: -999 });
  const suivi = exercice === "suivi";
  const filtre = !neutre(courbe) || apercu.vibrance !== 0 || apercu.daltonisme !== "aucun";

  useEffect(() => {
    if (!suivi || !eveille) return;
    let suite = 0;
    let avant = performance.now();
    const tour = (a: number) => {
      suite = requestAnimationFrame(tour);
      const r = cadre.current?.getBoundingClientRect();
      const c = cibles[0];
      if (!r || !c || !mobile.current) return;
      const [x, y] = trajectoire(depuis());
      const px = ((x + 1) / 2) * r.width;
      const py = ((1 - y) / 2) * r.height;
      mobile.current.style.transform = `translate(${px}px, ${py}px) translate(-50%, -50%)`;
      suis(Math.hypot(souris.current.x - px, souris.current.y - py) < c.r * r.height, (a - avant) / 1000);
      avant = a;
    };
    suite = requestAnimationFrame(tour);
    return () => cancelAnimationFrame(suite);
  }, [suivi, eveille, cibles, depuis, suis]);

  const tir = (e: React.PointerEvent<HTMLDivElement>) => {
    if (e.button !== 0) return;
    const r = e.currentTarget.getBoundingClientRect();
    const px = e.clientX - r.left;
    const py = e.clientY - r.top;
    const touchee = cibles.find((c) => Math.hypot(px - ((c.x + 1) / 2) * r.width, py - ((1 - c.y) / 2) * r.height) < c.r * r.height);
    onTir({ px, py, id: touchee?.id });
  };

  const scene = (
    <>
      <Decor />
      <svg viewBox="0 0 1000 360" preserveAspectRatio="xMidYMid slice" className="absolute inset-0 size-full" aria-hidden="true">
        <g className={cn(strafe && !calme && partage === 0 && "anime-strafe", !eveille && "en-pause")}>
          <Silhouette x={330} echelle={1} />
        </g>
        <g className={cn(strafe && !calme && partage === 0 && "anime-strafe", !eveille && "en-pause")} style={{ animationDelay: "-1.3s" }}>
          <Silhouette x={690} echelle={0.86} />
        </g>
      </svg>
      {cibles.map((c) => (
        <span
          key={c.id}
          ref={suivi ? mobile : undefined}
          className="absolute aspect-square rounded-full bg-[radial-gradient(circle_at_35%_30%,#ffe3a6,#e0922a_60%,#7d4d12)] outline-2 outline-offset-4 outline-accent-vif"
          style={suivi ? { left: 0, top: 0, height: `${c.r * 200}%` } : { left: `${(c.x + 1) * 50}%`, top: `${(1 - c.y) * 50}%`, height: `${c.r * 200}%`, transform: "translate(-50%, -50%)" }}
        />
      ))}
    </>
  );

  const m = matriceDaltonisme(apercu.daltonisme);
  return (
    <div
      ref={cadre}
      data-arene="2d"
      onPointerDown={tir}
      onPointerMove={(e) => {
        const r = e.currentTarget.getBoundingClientRect();
        souris.current = { x: e.clientX - r.left, y: e.clientY - r.top };
      }}
      className="absolute inset-0 overflow-hidden"
      style={{ "--neon": ambiance.neon } as React.CSSProperties}
    >
      {filtre && (
        <svg className="absolute size-0" aria-hidden="true">
          <filter id={id} x="0" y="0" width="1" height="1">
            <feColorMatrix colorInterpolationFilters="linearRGB" values={[0, 3, 6].map((i) => `${m[i]} ${m[i + 1]} ${m[i + 2]} 0 0`).join(" ") + " 0 0 0 1 0"} />
            <feColorMatrix colorInterpolationFilters="sRGB" type="saturate" values={String(1 + apercu.vibrance / 100)} />
            <feComponentTransfer colorInterpolationFilters="sRGB">
              <feFuncR type="table" tableValues={table(courbe, 0)} />
              <feFuncG type="table" tableValues={table(courbe, 1)} />
              <feFuncB type="table" tableValues={table(courbe, 2)} />
            </feComponentTransfer>
          </filter>
        </svg>
      )}
      <div className="absolute inset-0" style={filtre ? { filter: `url(#${CSS.escape(id)})` } : undefined}>
        {scene}
      </div>
      {filtre && partage > 0 && (
        <div className="absolute inset-0" style={{ clipPath: `inset(0 ${(1 - partage) * 100}% 0 0)` }}>
          <Decor />
          <svg viewBox="0 0 1000 360" preserveAspectRatio="xMidYMid slice" className="absolute inset-0 size-full" aria-hidden="true">
            <Silhouette x={330} echelle={1} />
            <Silhouette x={690} echelle={0.86} />
          </svg>
        </div>
      )}
    </div>
  );
}
