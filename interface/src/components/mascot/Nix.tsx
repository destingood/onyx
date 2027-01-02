import { AnimatePresence, motion, useReducedMotion, useSpring } from "framer-motion";
import { useEffect, useId, useRef, useState } from "react";
import nix from "@/components/brand/nix.json";
import { cn } from "@/lib/cn";
import type { MascotState } from "@/store/mascotStore";
import { ALLURES, type Yeux } from "./etats";

const forme = (points: string) => `M${points.replaceAll(" ", "L")}z`;
const VISIERE = forme(nix.grand.visiere);
const OEIL_G = forme(nix.grand.oeilG);
const OEIL_D = forme(nix.grand.oeilD);
/** La coque du logo, coupée en trois : deux crêtes qui pivotent et le crâne. Au repos, leur réunion est exactement le logo. */
const CRANE = "M4 17L13 12H51L60 17V47L46 60H18L4 47z";
const CRETE_G = "M4 4L18 12L13 21L4 24z";
const CRETE_D = "M60 4L46 12L51 21L60 24z";

const AMPLITUDE = 2.2;
const ressort = { type: "spring", stiffness: 260, damping: 18 } as const;

function Regard({ yeux }: { yeux: Yeux }) {
  const trait = { fill: "none", stroke: "currentColor", strokeWidth: 3, strokeLinecap: "square", strokeLinejoin: "miter" } as const;
  switch (yeux) {
    case "heureux":
      return <path {...trait} d="M17 41l5-6 5 6M37 41l5-6 5 6" />;
    case "clos":
      return <path {...trait} strokeWidth={2} d="M17 39h9M38 39h9" />;
    case "alerte":
      return <path fill="currentColor" d="M15 33l13 5v3H18zM49 33l-13 5v3h10z" />;
    case "croix":
      return <path {...trait} strokeWidth={2.6} d="M18 35l7 7M25 35l-7 7M39 35l7 7M46 35l-7 7" />;
    case "onde":
      return (
        <g fill="currentColor">
          {[17, 22, 27, 32, 37, 42].map((x, i) => (
            <rect key={x} className="anime-onde" style={{ animationDelay: `${(i * 137) % 600}ms` }} x={x} y="33" width="3" height="11" />
          ))}
        </g>
      );
    case "chevrons":
      return <path className="anime-descend" {...trait} d="M17 34l5 4 5-4M37 34l5 4 5-4M17 40l5 4 5-4M37 40l5 4 5-4" strokeWidth={2.4} />;
    case "losanges":
      return <path fill="currentColor" d="M22 32l6 6-6 6-6-6zM42 32l6 6-6 6-6-6z" />;
    case "clin":
      return (
        <>
          <path fill="currentColor" d={OEIL_G} />
          <path {...trait} d="M37 40l5-4 5 4" />
        </>
      );
    case "cible":
      return (
        <g {...trait} strokeWidth={1.8}>
          <path d="M22 31v4M22 41v4M15 38h4M25 38h4M42 31v4M42 41v4M35 38h4M45 38h4" />
          <path fill="currentColor" stroke="none" d="M20.5 36.5h3v3h-3zM40.5 36.5h3v3h-3z" />
        </g>
      );
    case "grands":
      return <path fill="currentColor" d="M15 31l13 4v8H19l-4-5zM49 31l-13 4v8h9l4-5z" />;
    default:
      return <path fill="currentColor" d={OEIL_G + OEIL_D} />;
  }
}

/** Clignement à intervalle irrégulier : une boucle fixe se remarque. */
function useCligne(actif: boolean): boolean {
  const [clos, setClos] = useState(false);
  useEffect(() => {
    if (!actif) return setClos(false);
    let fin: ReturnType<typeof setTimeout>;
    const attend = () => {
      fin = setTimeout(
        () => {
          setClos(true);
          fin = setTimeout(() => {
            setClos(false);
            attend();
          }, 110);
        },
        2200 + Math.random() * 4200,
      );
    };
    attend();
    return () => clearTimeout(fin);
  }, [actif]);
  return clos;
}

/**
 * NIX vivant : le casque du logo, articulé. N'anime que des transformations et l'opacité.
 * `awake` faux (fenêtre en arrière-plan, partie, animations coupées) : tout s'arrête et le curseur n'est plus suivi.
 */
export function Nix({ state, awake, hover = false, className }: { state: MascotState; awake: boolean; hover?: boolean; className?: string }) {
  const id = useId();
  const calme = useReducedMotion();
  const svg = useRef<SVGSVGElement>(null);
  const x = useSpring(0, { stiffness: 150, damping: 20 });
  const y = useSpring(0, { stiffness: 150, damping: 20 });
  const allure = ALLURES[state];
  const curieux = hover && state === "idle";
  const yeux = curieux ? "grands" : allure.yeux;
  const vif = awake && !calme;
  const clos = useCligne(vif && (yeux === "normal" || yeux === "grands"));

  useEffect(() => {
    if (!vif) {
      x.set(0);
      y.set(0);
      return;
    }
    const vers = (e: PointerEvent) => {
      const r = svg.current?.getBoundingClientRect();
      if (!r) return;
      const dx = e.clientX - (r.left + r.width / 2);
      const dy = e.clientY - (r.top + r.height / 2);
      const d = Math.hypot(dx, dy);
      const force = Math.min(1, d / 160) * AMPLITUDE;
      x.set(d ? (dx / d) * force : 0);
      y.set(d ? (dy / d) * force * 0.6 : 0);
    };
    window.addEventListener("pointermove", vers, { passive: true });
    return () => window.removeEventListener("pointermove", vers);
  }, [vif, x, y]);

  const cretes = allure.cretes + (curieux ? 9 : 0);
  return (
    <svg ref={svg} viewBox="0 0 64 64" className={cn("overflow-visible", !awake && "en-pause-dedans", className)} style={{ color: allure.teinte }} aria-hidden="true" data-nix={state}>
      <defs>
        <linearGradient id={`${id}c`} x1="0" y1="0" x2="0" y2="1">
          <stop offset="0" stopColor="#3d3b35" />
          <stop offset="0.5" stopColor="#22221e" />
          <stop offset="1" stopColor="#131311" />
        </linearGradient>
        <linearGradient id={`${id}o`} x1="0" y1="0" x2="0" y2="1">
          <stop offset="0" stopColor="#f2cf85" />
          <stop offset="1" stopColor="#b98a3a" />
        </linearGradient>
        <clipPath id={`${id}v`}>
          <path d={VISIERE} />
        </clipPath>
      </defs>
      <g className="anime-flotte">
        <motion.g initial={false} animate={{ rotate: allure.tete + (curieux ? -5 : 0) }} transition={ressort} style={{ transformBox: "view-box", transformOrigin: "32px 52px" }}>
          <motion.path d={CRETE_G} fill={`url(#${id}o)`} initial={false} animate={{ rotate: cretes }} transition={ressort} style={{ transformBox: "view-box", transformOrigin: "11px 19px" }} />
          <motion.path d={CRETE_D} fill={`url(#${id}o)`} initial={false} animate={{ rotate: -cretes }} transition={ressort} style={{ transformBox: "view-box", transformOrigin: "53px 19px" }} />
          <path d={CRANE} fill={`url(#${id}c)`} stroke={`url(#${id}o)`} strokeWidth="1.8" strokeLinejoin="miter" />
          <path d="M13.5 13.5H50.5L32 21z" fill="#fff" opacity="0.07" />
          <path d="M25 53h14l-3 4h-8z" fill={`url(#${id}o)`} opacity="0.85" />
          <path d={VISIERE} fill="#070706" stroke="currentColor" strokeOpacity="0.5" strokeWidth="1.2" />
          <g clipPath={`url(#${id}v)`}>
            {yeux === "scan" && <rect className="anime-scan" x="12" y="22" width="9" height="28" fill="currentColor" opacity="0.35" />}
            <motion.g style={{ x, y }}>
              <AnimatePresence mode="wait" initial={false}>
                <motion.g key={yeux} initial={{ opacity: 0, scaleY: 0.2 }} animate={{ opacity: 1, scaleY: clos ? 0.1 : 1 }} exit={{ opacity: 0, scaleY: 0.2 }} transition={{ duration: 0.09 }}>
                  <Regard yeux={yeux} />
                </motion.g>
              </AnimatePresence>
            </motion.g>
            <path d="M8 22h13L11 50H2z" fill="#fff" opacity="0.06" />
          </g>
        </motion.g>
      </g>
    </svg>
  );
}
