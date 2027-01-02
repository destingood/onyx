import { useEffect, useRef } from "react";
import { MANNEQUIN } from "@/aim/hitbox";
import { JoueurSimule } from "@/aim/joueurSimule";
import type { Theme } from "@/aim/plugins";
import { OEIL, Simulation } from "@/aim/simulation";
import type { Mode } from "@/aim/types";
import { cn } from "@/lib/cn";

const DEG = 180 / Math.PI;

/** Vue fixe de toute la zone, à plat : l'aperçu montre le principe du mode, pas l'image en jeu. Les cibles y sont grossies. */
function dessine(g: CanvasRenderingContext2D, l: number, h: number, sim: Simulation, theme: Theme, couleur: string) {
  const m = sim.mode;
  const pied = m.forme === "mannequin";
  const large = Math.max(30, m.zoneH) + 14;
  const haut = Math.max(18, m.zoneV) + 10;
  const k = Math.min(l / large, h / haut);
  const rayon = (Math.atan2(m.rayonMin, m.distance) * DEG + Math.atan2(m.rayonMax, m.distance) * DEG) / 2;
  const grossi = Math.max(1, (pied ? 5.5 : 8) / (rayon * k));
  const centre = pied ? Math.atan2(-OEIL + m.hauteur + MANNEQUIN.yTete * 0.55 * (m.rayonMax / MANNEQUIN.tete), m.distance) * DEG : Math.atan2(m.hauteur, m.distance) * DEG;
  const px = (azimut: number) => l / 2 + azimut * k;
  const py = (angle: number) => h / 2 - (angle - centre) * k;
  const angle = (y: number, d: number) => Math.atan2(y, d) * DEG;

  g.fillStyle = theme.murs;
  g.fillRect(0, 0, l, h);
  const sol = pied ? Math.min(h - 4, py(angle(-OEIL + m.hauteur, m.distance)) + 2) : h * 0.82;
  g.fillStyle = theme.sol;
  g.fillRect(0, sol, l, h - sol);
  g.fillStyle = theme.lignes;
  g.fillRect(0, sol, l, 1);

  for (const c of sim.cibles) {
    if (!c.active || (c.poste >= 0 && !c.visible && c.avancee < 0.05)) continue;
    const x = px(c.azimut * DEG);
    const r = sim.rayonDe(c) * k * grossi;
    const boule = (bx: number, by: number, br: number, teinte: string) => {
      g.fillStyle = teinte;
      g.beginPath();
      g.arc(bx, by, br, 0, 7);
      g.fill();
    };
    if (pied) {
      const e = ((c.rayon / MANNEQUIN.tete) * DEG * k * Math.min(grossi, 1.35)) / m.distance;
      const base = py(angle(c.y, c.distance));
      g.strokeStyle = couleur;
      g.globalAlpha = m.teteSeule ? 0.28 : 0.55;
      g.lineCap = "round";
      g.lineWidth = MANNEQUIN.corps * 2 * e;
      g.beginPath();
      g.moveTo(x, base - MANNEQUIN.basCorps * e);
      g.lineTo(x, base - MANNEQUIN.hautCorps * e);
      g.stroke();
      g.globalAlpha = 1;
      boule(x, base - MANNEQUIN.yTete * e, Math.max(3, MANNEQUIN.tete * 1.15 * e), couleur);
    } else {
      const y = py(angle(c.y, c.distance));
      if (m.forme === "tete") {
        g.strokeStyle = couleur;
        g.lineCap = "round";
        g.lineWidth = r * 2;
        g.beginPath();
        g.moveTo(x, y - r * 0.3);
        g.lineTo(x, y + r * 0.3);
        g.stroke();
      } else boule(x, y, r, couleur);
      if (c.pvMax > 1 && c.pv < c.pvMax) {
        const w = Math.max(18, r * 2);
        g.fillStyle = "rgb(0 0 0 / 0.55)";
        g.fillRect(x - w / 2, y - r - 7, w, 3);
        g.fillStyle = "#F3EDE2";
        g.fillRect(x - w / 2, y - r - 7, w * Math.max(0, c.pv / c.pvMax), 3);
      }
    }
  }

  g.fillStyle = theme.lignes;
  for (const b of sim.murs) {
    const d = -(b.z0 + b.z1) / 2;
    const x0 = px(Math.atan2(b.x0, d) * DEG);
    const x1 = px(Math.atan2(b.x1, d) * DEG);
    const y0 = py(angle(b.y1, d));
    g.fillRect(x0, y0, x1 - x0, sol - y0 + 2);
  }

  const vx = px(sim.lacet);
  const vy = py(sim.tangage);
  g.lineCap = "butt";
  for (const [teinte, trait] of [["rgb(0 0 0 / 0.6)", 4], ["#F3EDE2", 1.6]] as const) {
    g.strokeStyle = teinte;
    g.lineWidth = trait;
    g.beginPath();
    for (const [dx, dy] of [[1, 0], [-1, 0], [0, 1], [0, -1]] as const) {
      g.moveTo(vx + dx * 3, vy + dy * 3);
      g.lineTo(vx + dx * 8, vy + dy * 8);
    }
    g.stroke();
  }
}

interface ApercuProps {
  mode: Mode;
  theme: Theme;
  couleur: string;
  /** Faux : une image fixe. */
  anime: boolean;
  className?: string;
}

/** Le vrai scénario, joué par ONYX, dans un canvas 2D : autant de cartes que voulu, un seul contexte 3D reste pour la partie. */
export function ApercuMode({ mode, theme, couleur, anime, className }: ApercuProps) {
  const toile = useRef<HTMLCanvasElement>(null);
  const partie = useRef<{ mode: Mode; sim: Simulation; joueur: JoueurSimule } | null>(null);
  const teinte = theme.cible ?? couleur;

  useEffect(() => {
    const c = toile.current;
    const g = c?.getContext("2d");
    if (!c || !g) return;
    if (partie.current?.mode !== mode) {
      const sim = new Simulation({ ...mode, duree: 0 }, 7);
      const joueur = new JoueurSimule(0.55, 11);
      for (let i = 0; i < 66; i++) joueur.joue(sim, 1 / 60);
      partie.current = { mode, sim, joueur };
    }
    const { sim, joueur } = partie.current;
    let image = 0;
    let avant = 0;
    const peint = () => {
      const d = Math.min(2, window.devicePixelRatio);
      const l = c.clientWidth;
      const h = c.clientHeight;
      if (!l || !h) return;
      if (c.width !== Math.round(l * d) || c.height !== Math.round(h * d)) {
        c.width = Math.round(l * d);
        c.height = Math.round(h * d);
      }
      g.setTransform(d, 0, 0, d, 0, 0);
      dessine(g, l, h, sim, theme, teinte);
    };
    const boucle = (t: number) => {
      if (avant) joueur.joue(sim, Math.min(0.05, (t - avant) / 1000));
      sim.evenement = 0;
      avant = t;
      peint();
      image = requestAnimationFrame(boucle);
    };
    const observe = new ResizeObserver(peint);
    observe.observe(c);
    peint();
    if (anime) image = requestAnimationFrame(boucle);
    return () => {
      cancelAnimationFrame(image);
      observe.disconnect();
    };
  }, [mode, theme, teinte, anime]);

  return <canvas ref={toile} aria-hidden="true" className={cn("block", className ?? "size-full")} />;
}
