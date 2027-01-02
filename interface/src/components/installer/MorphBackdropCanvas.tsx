import { useReducedMotion } from "framer-motion";
import { useEffect, useRef } from "react";
import { useIsAwake } from "@/hooks/useIsAwake";
import type { Motif } from "@/installer/releasePack/releasePackSchema";
import { cn } from "@/lib/cn";

interface MorphBackdropProps {
  /** Part réellement reçue, de 0 (plan filaire instable) à 1 (surface finie). */
  progress: number;
  pattern: Motif;
  accent: string;
  second: string;
  /** Une seule image, redessinée quand le pourcentage change : éco, partie en cours. */
  still?: boolean;
  className?: string;
}

const IMAGE_MS = 1000 / 30;
/** Le plan tremble six fois par seconde, pas à chaque image : la trame coûte plus cher que les faisceaux. */
const TREMBLE_MS = 160;
const TOUR = Math.PI * 2;

/** Bruit fixe de 0 à 1 : la même case a toujours la même place dans la construction. */
const bruit = (i: number, j: number) => {
  const v = Math.sin(i * 127.1 + j * 311.7) * 43758.5453;
  return v - Math.floor(v);
};

interface Trame {
  c: CanvasRenderingContext2D;
  l: number;
  h: number;
  p: number;
  accent: string;
  second: string;
  graine: number;
}

/** Construit d'abord en bas à gauche, là où se trouve la jauge. */
const rang = (x: number, y: number, t: Trame, n: number) => 0.72 * (x / t.l) * 0.6 + 0.72 * (1 - y / t.h) * 0.4 + 0.28 * n;
const tremble = (t: Trame, n: number) => (1 - t.p) * 5 * Math.sin(n * 40 + t.graine);

function trace(t: Trame, chemin: Path2D, pose: boolean) {
  t.c.setLineDash(pose ? [] : [3, 7]);
  t.c.lineWidth = pose ? 1.1 : 0.8;
  t.c.globalAlpha = pose ? 0.34 : 0.2;
  t.c.strokeStyle = pose ? t.accent : t.second;
  t.c.stroke(chemin);
}

/** Cases pleines : hexagones ou carrés. */
function cases(t: Trame, cotes: 4 | 6, rayon: number) {
  const pas = cotes === 6 ? { x: rayon * Math.sqrt(3), y: rayon * 1.5 } : { x: rayon * 1.5, y: rayon * 1.5 };
  const pose = new Path2D();
  const plan = new Path2D();
  const pleins = new Path2D();
  const r = cotes === 6 ? rayon : (rayon * 1.5) / Math.SQRT2;
  const depart = cotes === 6 ? Math.PI / 6 : Math.PI / 4;
  for (let j = 0; j * pas.y < t.h + rayon * 2; j++) {
    for (let i = 0; i * pas.x < t.l + rayon * 2; i++) {
      const n = bruit(i, j);
      const x = i * pas.x + (cotes === 6 && j % 2 ? pas.x / 2 : 0);
      const y = j * pas.y;
      const ok = rang(x, y, t, n) <= t.p;
      const d = ok ? 0 : tremble(t, n);
      const cibles = ok && n < 0.25 + t.p * 0.3 ? [pose, pleins] : [ok ? pose : plan];
      for (const chemin of cibles) {
        for (let k = 0; k < cotes; k++) {
          const a = depart + (k * TOUR) / cotes;
          const px = x + d + Math.cos(a) * r * 0.96;
          const py = y - d + Math.sin(a) * r * 0.96;
          if (k) chemin.lineTo(px, py);
          else chemin.moveTo(px, py);
        }
        chemin.closePath();
      }
    }
  }
  trace(t, plan, false);
  t.c.globalAlpha = 0.05 + 0.06 * t.p;
  t.c.fillStyle = t.accent;
  t.c.fill(pleins);
  trace(t, pose, true);
}

function ondes(t: Trame) {
  const pose = new Path2D();
  const plan = new Path2D();
  const front = t.l * t.p;
  for (let j = 0; j < 16; j++) {
    const base = (t.h * (j + 1)) / 17;
    for (let x = 0; x <= t.l; x += 12) {
      const ok = x <= front && t.p > 0;
      const y = base + Math.sin(x / 130 + j * 0.55) * (14 + j * 1.4) + (ok ? 0 : tremble(t, bruit(x, j)));
      const chemin = ok ? pose : plan;
      if (x === 0 || (!ok && x - 12 <= front && x > front)) chemin.moveTo(x, y);
      else chemin.lineTo(x, y);
    }
  }
  trace(t, plan, false);
  trace(t, pose, true);
}

function relief(t: Trame) {
  const pose = new Path2D();
  const plan = new Path2D();
  const centres = [
    { x: t.l * 0.18, y: t.h * 0.78 },
    { x: t.l * 0.82, y: t.h * 0.26 },
  ];
  const courbes = 15;
  for (const [c, { x, y }] of centres.entries()) {
    for (let k = 1; k <= courbes; k++) {
      const ok = k / courbes <= t.p;
      const chemin = ok ? pose : plan;
      for (let a = 0; a <= 72; a++) {
        const angle = (a * TOUR) / 72;
        const r = k * 30 * (1 + 0.16 * Math.sin(angle * 3 + c * 2 + k * 0.18) + 0.08 * Math.cos(angle * 5 - k * 0.3)) + (ok ? 0 : tremble(t, bruit(a, k)) * 0.5);
        const px = x + Math.cos(angle) * r * 1.35;
        const py = y + Math.sin(angle) * r;
        if (a) chemin.lineTo(px, py);
        else chemin.moveTo(px, py);
      }
    }
  }
  trace(t, plan, false);
  trace(t, pose, true);
}

function points(t: Trame) {
  const pas = 74;
  const liens = new Path2D();
  const vus = new Path2D();
  const plan = new Path2D();
  const lieu = (i: number, j: number) => ({ x: (i + 0.15 + bruit(i, j) * 0.7) * pas, y: (j + 0.15 + bruit(j + 50, i) * 0.7) * pas });
  for (let j = -1; j * pas < t.h; j++) {
    for (let i = -1; i * pas < t.l; i++) {
      const n = bruit(i, j);
      const { x, y } = lieu(i, j);
      const ok = rang(x, y, t, n) <= t.p;
      const d = ok ? 0 : tremble(t, n);
      const r = 1.2 + n * 1.6;
      const chemin = ok ? vus : plan;
      chemin.moveTo(x + d + r, y + d);
      chemin.arc(x + d, y + d, r, 0, TOUR);
      if (!ok) continue;
      for (const v of [lieu(i + 1, j), lieu(i, j + 1)]) {
        liens.moveTo(x, y);
        liens.lineTo(v.x, v.y);
      }
    }
  }
  trace(t, plan, false);
  t.c.globalAlpha = 0.75;
  t.c.fillStyle = t.accent;
  t.c.fill(vus);
  trace(t, liens, true);
}

const DESSINS: Record<Motif, (t: Trame) => void> = { hex: (t) => cases(t, 6, 34), grid: (t) => cases(t, 4, 40), waves: ondes, topo: relief, particles: points };

function dessineTrame(t: Trame, pattern: Motif) {
  t.c.clearRect(0, 0, t.l, t.h);
  DESSINS[pattern](t);
  t.c.setLineDash([]);
}

function lueur(c: CanvasRenderingContext2D, l: number, h: number, p: number, accent: string) {
  const g = c.createRadialGradient(l * 0.3, h * 1.1, 0, l * 0.3, h * 1.1, l * 0.75);
  g.addColorStop(0, accent);
  g.addColorStop(1, `${accent}00`);
  c.globalAlpha = 0.04 + 0.2 * p * p;
  c.fillStyle = g;
  c.fillRect(0, 0, l, h);
  c.globalAlpha = 1;
}

/** Deux faisceaux qui n'éclairent que ce qui est déjà construit. */
function faisceaux(c: CanvasRenderingContext2D, l: number, h: number, p: number, accent: string, temps: number) {
  const force = Math.min(1, p * 2);
  if (force === 0) return;
  c.globalCompositeOperation = "source-atop";
  for (const [i, vitesse] of [9000, 14000].entries()) {
    const x = ((temps / vitesse + i * 0.45) % 1) * (l + 500) - 250;
    const g = c.createLinearGradient(x - 130, 0, x + 130, 90);
    g.addColorStop(0, `${accent}00`);
    g.addColorStop(0.5, accent);
    g.addColorStop(1, `${accent}00`);
    c.globalAlpha = 0.75 * force;
    c.fillStyle = g;
    c.fillRect(Math.max(0, x - 260), 0, 520, h);
  }
  c.globalCompositeOperation = "source-over";
  c.globalAlpha = 1;
}

/** Le décor se construit avec ce qui est reçu. Un canvas, 30 images par seconde au plus, arrêté dès que personne ne regarde. */
export function MorphBackdropCanvas({ progress, pattern, accent, second, still = false, className }: MorphBackdropProps) {
  const toile = useRef<HTMLCanvasElement>(null);
  const eveille = useIsAwake(toile);
  const calme = useReducedMotion();
  const anime = eveille && !still && !calme;

  useEffect(() => {
    const canvas = toile.current;
    const c = canvas?.getContext("2d");
    const fond = document.createElement("canvas");
    const cf = fond.getContext("2d");
    if (!canvas || !c || !cf) return;
    let l = 0;
    let h = 0;
    let derniere = -Infinity;
    let tremblee = -Infinity;
    let image = 0;

    const construit = (temps: number) => dessineTrame({ c: cf, l, h, p: progress, accent, second, graine: temps / 260 }, pattern);
    const montre = (temps: number) => {
      c.clearRect(0, 0, l, h);
      if (l > 0 && h > 0) c.drawImage(fond, 0, 0, l, h);
      if (anime) faisceaux(c, l, h, progress, accent, temps);
      lueur(c, l, h, progress, accent);
    };
    const taille = () => {
      const echelle = Math.min(1.5, window.devicePixelRatio || 1);
      l = canvas.clientWidth;
      h = canvas.clientHeight;
      for (const [x, ctx] of [[canvas, c], [fond, cf]] as const) {
        x.width = Math.round(l * echelle);
        x.height = Math.round(h * echelle);
        ctx.setTransform(echelle, 0, 0, echelle, 0, 0);
      }
      construit(0);
      montre(performance.now());
    };
    const boucle = (temps: number) => {
      image = requestAnimationFrame(boucle);
      if (temps - derniere < IMAGE_MS - 2) return;
      derniere = temps;
      if (progress < 0.5 && temps - tremblee > TREMBLE_MS) {
        tremblee = temps;
        construit(temps);
      }
      montre(temps);
    };
    const observe = new ResizeObserver(taille);
    observe.observe(canvas);
    taille();
    if (anime) image = requestAnimationFrame(boucle);
    return () => {
      observe.disconnect();
      cancelAnimationFrame(image);
    };
  }, [progress, pattern, accent, second, anime]);

  return <canvas ref={toile} aria-hidden="true" data-decor={pattern} data-progress={Math.round(progress * 100)} data-anime={anime || undefined} className={cn("pointer-events-none absolute inset-0 size-full", className)} />;
}
