import { useReducedMotion } from "framer-motion";
import { type KeyboardEvent, type PointerEvent, useCallback, useEffect, useMemo, useRef, useState } from "react";
import type { PcBoite, PcReleve, PcScene } from "@/data/types";
import { useIsAwake } from "@/hooks/useIsAwake";
import { cn } from "@/lib/cn";
import { t } from "@/lib/langue";
import { type Camera, LACET_MAX, Maquette, TANGAGE } from "@/lib/maquette";

interface PcStageProps {
  scene: PcScene;
  froid: "ventirad" | "watercooling";
  onglet: string;
  releve: PcReleve | null;
  onChoix: (onglet: string) => void;
}

/** Où poser chaque étiquette autour de sa pièce, en pixels : elles ne se recouvrent jamais. */
const ECARTS: Record<string, [number, number]> = { memoire: [58, -92], processeur: [-84, -46], graphique: [-40, 74] };
const NIVEAUX = ["bg-ok", "bg-alerte", "bg-erreur"];
/** Trente images par seconde suffisent aux ventilateurs ; la carte graphique reste au jeu. */
const IMAGE_MS = 32;

const borne = (v: number, min: number, max: number) => Math.min(max, Math.max(min, v));

export function PcStage({ scene, froid, onglet, releve, onChoix }: PcStageProps) {
  const cadre = useRef<HTMLDivElement>(null);
  const toile = useRef<HTMLCanvasElement>(null);
  const moteur = useRef<Maquette | null>(null);
  const etiquettes = useRef(new Map<string, { pastille: HTMLElement | null; trait: SVGLineElement | null }>());
  const depart = useMemo<Camera>(() => (scene.portable ? { lacet: 20, tangage: 40 } : { lacet: 21, tangage: 13 }), [scene.portable]);
  const camera = useRef<Camera>({ ...depart });
  const temps = useRef(0);
  const image = useRef(0);
  const [sans3d, setSans3d] = useState(false);
  const [survol, setSurvol] = useState(-1);
  const geste = useRef<{ x: number; y: number; bouge: boolean } | null>(null);
  const eveille = useIsAwake(cadre);
  const calme = useReducedMotion();

  const boites = useMemo<PcBoite[]>(() => [...scene.boites, ...scene.refroidissements[froid]], [scene, froid]);

  /** Point accroché par l'étiquette d'une pièce : le milieu de sa plus grande boîte, côté joueur. */
  const ancres = useMemo(() => {
    const m = new Map<string, [number, number, number]>();
    scene.pieces.forEach(({ cle }, piece) => {
      let grand = 0;
      for (const b of boites) {
        const v = (b[4] - b[1]) * (b[5] - b[2]) * Math.max(0.5, b[6] - b[3]);
        // Radiateur du watercooling : l'étiquette vise la pompe, posée sur le processeur.
        if (b[0] !== piece || v <= grand || (cle === "processeur" && b[4] - b[1] > 25)) continue;
        grand = v;
        m.set(cle, [(b[1] + b[4]) / 2, (b[2] + b[5]) / 2, b[6]]);
      }
    });
    return m;
  }, [scene, boites]);

  const peins = useCallback(() => {
    image.current = 0;
    const m = moteur.current;
    const boite = cadre.current;
    if (!m || !boite) return;
    m.dessine(camera.current, temps.current);
    const { clientWidth: l, clientHeight: h } = boite;
    const posees: { x: number; y: number; l: number }[] = [];
    for (const [cle, { pastille, trait }] of etiquettes.current) {
      const ancre = ancres.get(cle);
      if (!pastille || !trait || !ancre) continue;
      const p = m.projette(ancre, camera.current);
      const [dx, dy] = ECARTS[cle] ?? [0, 0];
      const { offsetWidth: large, offsetHeight: haute } = pastille;
      const x = borne(p.x + dx, large / 2 + 4, l - large / 2 - 4);
      let y = borne(p.y + dy, haute / 2 + 4, h - haute / 2 - 4);
      // Une étiquette qui en toucherait une autre descend juste dessous.
      for (const o of posees) if (Math.abs(o.x - x) < (o.l + large) / 2 + 6 && Math.abs(o.y - y) < haute + 6) y = o.y + haute + 6;
      posees.push({ x, y, l: large });
      pastille.style.transform = `translate(${x}px, ${y}px) translate(-50%, -50%)`;
      pastille.style.opacity = "1";
      for (const [nom, v] of [["x1", p.x], ["y1", p.y], ["x2", x], ["y2", y]] as const) trait.setAttribute(nom, v.toFixed(1));
    }
  }, [ancres]);
  const demande = useCallback(() => {
    if (!image.current) image.current = requestAnimationFrame(() => peinsRef.current());
  }, []);
  const peinsRef = useRef(peins);
  peinsRef.current = peins;

  useEffect(() => {
    const c = toile.current;
    if (!c) return;
    const perdu = (e: Event) => {
      e.preventDefault();
      moteur.current = null;
      setSans3d(true);
    };
    try {
      moteur.current = new Maquette(c);
    } catch (e) {
      console.warn("Maquette 3D indisponible", e);
      setSans3d(true);
      return;
    }
    c.addEventListener("webglcontextlost", perdu);
    return () => {
      c.removeEventListener("webglcontextlost", perdu);
      cancelAnimationFrame(image.current);
      image.current = 0;
      moteur.current?.libere();
      moteur.current = null;
    };
  }, []);

  useEffect(() => {
    const m = moteur.current;
    if (!m) return;
    const etats = releve?.etats ?? {};
    m.charge(
      boites,
      (p) => (scene.pieces[p]?.onglet === onglet ? 1 : p === survol ? 0.6 : 0),
      (p) => etats[scene.pieces[p]?.cle ?? ""] ?? 0,
    );
    demande();
  }, [boites, scene, onglet, survol, releve, demande]);

  useEffect(() => {
    const boite = cadre.current;
    if (!boite) return;
    const cale = () => {
      const { clientWidth: l, clientHeight: h } = boite;
      if (!l || !h) return;
      moteur.current?.cadre(boites, camera.current, l, h, Math.min(2, window.devicePixelRatio || 1));
      // Changer la taille d'une toile l'efface : elle est repeinte dans la foulée, sans clignoter.
      peinsRef.current();
    };
    const guetteur = new ResizeObserver(cale);
    guetteur.observe(boite);
    return () => guetteur.disconnect();
  }, [boites]);

  useEffect(() => {
    if (!eveille || calme || sans3d || !boites.some((b) => b[8] > 0)) return;
    let suite = 0;
    let avant = performance.now();
    const tour = (a: number) => {
      suite = requestAnimationFrame(tour);
      if (a - avant < IMAGE_MS) return;
      temps.current += Math.min(0.1, (a - avant) / 1000);
      avant = a;
      peinsRef.current();
    };
    suite = requestAnimationFrame(tour);
    return () => cancelAnimationFrame(suite);
  }, [eveille, calme, sans3d, boites]);

  const tourne = (dl: number, dt: number) => {
    const c = camera.current;
    c.lacet = borne(c.lacet + dl, -LACET_MAX, LACET_MAX);
    c.tangage = borne(c.tangage + dt, TANGAGE.min, TANGAGE.max);
    moteur.current?.tourne(c);
    demande();
  };
  const sous = (e: PointerEvent) => {
    const r = e.currentTarget.getBoundingClientRect();
    return moteur.current?.sous({ x: e.clientX - r.left, y: e.clientY - r.top }, camera.current) ?? -1;
  };
  const clavier = (e: KeyboardEvent) => {
    const pas = { ArrowLeft: [-6, 0], ArrowRight: [6, 0], ArrowUp: [0, 5], ArrowDown: [0, -5] }[e.key];
    if (!pas) return;
    e.preventDefault();
    tourne(pas[0]!, pas[1]!);
  };

  if (sans3d)
    return (
      <p className="grid flex-1 place-items-center px-8 text-center text-sm text-doux">
        {t("Ce PC n'affiche pas la 3D dans ONYX. Les onglets et les relevés fonctionnent quand même.")}
      </p>
    );

  return (
    <div ref={cadre} className="relative min-h-0 flex-1 overflow-hidden">
      <canvas
        ref={toile}
        role="img"
        tabIndex={0}
        aria-label={t("Maquette 3D de ton PC. Les flèches la font tourner.")}
        onKeyDown={clavier}
        onDoubleClick={() => {
          camera.current = { ...depart };
          tourne(0, 0);
        }}
        onPointerDown={(e) => {
          e.currentTarget.setPointerCapture(e.pointerId);
          geste.current = { x: e.clientX, y: e.clientY, bouge: false };
        }}
        onPointerMove={(e) => {
          const g = geste.current;
          if (!g) return setSurvol(sous(e));
          const dx = e.clientX - g.x;
          const dy = e.clientY - g.y;
          if (!g.bouge && Math.hypot(dx, dy) < 4) return;
          geste.current = { x: e.clientX, y: e.clientY, bouge: true };
          tourne(-dx * 0.35, dy * 0.3);
        }}
        onPointerUp={(e) => {
          const g = geste.current;
          geste.current = null;
          const piece = g && !g.bouge ? scene.pieces[sous(e)] : undefined;
          if (piece) onChoix(piece.onglet);
        }}
        onPointerCancel={() => (geste.current = null)}
        onPointerLeave={() => setSurvol(-1)}
        className={cn("absolute inset-0 size-full touch-none rounded-xl outline-offset-[-2px]", survol >= 0 ? "cursor-pointer" : "cursor-grab active:cursor-grabbing")}
      />
      <svg aria-hidden="true" className="pointer-events-none absolute inset-0 size-full">
        {releve?.etiquettes.map(({ piece }) => (
          <line
            key={piece}
            ref={(e) => void etiquettes.current.set(piece, { pastille: etiquettes.current.get(piece)?.pastille ?? null, trait: e })}
            className="stroke-texte/35"
            strokeWidth={1}
          />
        ))}
      </svg>
      {releve?.etiquettes.map(({ piece, onglet: cible, titre, valeur, niveau }) => (
        <button
          key={piece}
          type="button"
          ref={(e) => void etiquettes.current.set(piece, { trait: etiquettes.current.get(piece)?.trait ?? null, pastille: e })}
          onClick={() => onChoix(cible)}
          aria-pressed={cible === onglet}
          style={{ opacity: 0 }}
          className={cn(
            "absolute top-0 left-0 flex items-center gap-2 rounded-full border bg-fond/90 px-3 py-1.5 text-xs whitespace-nowrap",
            cible === onglet ? "border-accent text-texte" : "border-texte/15 text-doux hover:border-accent/50",
          )}
        >
          {niveau != null && <span className={cn("size-1.5 rounded-full", NIVEAUX[niveau])} />}
          {titre}
          <span className="font-mono font-semibold text-texte tabular-nums">{valeur}</span>
        </button>
      ))}
    </div>
  );
}
