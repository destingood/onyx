import { AnimatePresence, motion, useReducedMotion } from "framer-motion";
import { cn } from "@/lib/cn";
import type { Anneau as Genre } from "./etats";

const R = 47;
const TOUR = 2 * Math.PI * R;

/** L'anneau porte l'état : jauge exacte pendant un téléchargement ou une série, radar pendant une recherche, pulsation quand c'est prêt. */
export function Anneau({ genre, part, awake }: { genre: Genre; part: number; awake: boolean }) {
  const jauge = genre === "jauge" || genre === "serie";
  const pause = !awake && "en-pause";
  return (
    <span aria-hidden="true" className="absolute inset-0" data-anneau={genre} data-part={jauge ? Math.round(part * 100) : undefined}>
      {/* Les ombres sont fixes, seule leur opacité bouge : rien n'est repeint à chaque image. */}
      {(genre === "repos" || genre === "pulsation") && <span className={cn("anime-respire absolute inset-0 rounded-full opacity-50 shadow-[0_0_22px_2px_currentColor]", pause)} />}
      {genre === "pulsation" && <span className={cn("anime-pulse absolute inset-0 rounded-full border-2 border-current", pause)} />}
      <svg viewBox="0 0 100 100" className="absolute inset-0 size-full -rotate-90" fill="none" stroke="currentColor" strokeWidth="5">
        <circle cx="50" cy="50" r={R} strokeWidth="2" opacity={genre === "aucun" ? 0.25 : 0.3} />
        {(genre === "plein" || genre === "pulsation") && <circle cx="50" cy="50" r={R} strokeWidth="3.5" />}
        {jauge && <circle cx="50" cy="50" r={R} className="transition-[stroke-dashoffset] duration-300 ease-linear" strokeDasharray={TOUR} strokeDashoffset={TOUR * (1 - Math.min(1, Math.max(0, part)))} />}
      </svg>
      {genre === "radar" && (
        <svg viewBox="0 0 100 100" className={cn("anime-radar absolute inset-0 size-full", pause)} fill="none" stroke="currentColor" strokeWidth="5" strokeLinecap="round">
          <circle cx="50" cy="50" r={R} strokeDasharray={`${TOUR * 0.24} ${TOUR * 0.76}`} />
          <circle cx="50" cy="50" r={R} strokeDasharray={`${TOUR * 0.06} ${TOUR * 0.94}`} strokeDashoffset={-TOUR * 0.5} opacity="0.5" />
        </svg>
      )}
    </span>
  );
}

const ECLATS = Array.from({ length: 10 }, (_, i) => ({ angle: (i * Math.PI) / 5, loin: i % 2 ? 44 : 54 }));

/** Dix éclats d'or, une seule fois. Rien en mouvement réduit. */
export function Eclats({ cle, actif }: { cle: string; actif: boolean }) {
  const calme = useReducedMotion();
  return (
    <AnimatePresence>
      {actif && !calme && (
        <span key={cle} aria-hidden="true" className="pointer-events-none absolute inset-0 grid place-items-center">
          {ECLATS.map(({ angle, loin }, i) => (
            <motion.span
              key={angle}
              className={cn("col-start-1 row-start-1 size-1.5 rotate-45", i % 2 ? "bg-accent" : "bg-accent-vif")}
              initial={{ x: 0, y: 0, opacity: 0, scale: 0.4 }}
              animate={{ x: Math.cos(angle) * loin, y: Math.sin(angle) * loin, opacity: [0, 1, 0], scale: [0.4, 1, 0.5] }}
              transition={{ duration: 0.9, ease: [0.16, 1, 0.3, 1] }}
            />
          ))}
        </span>
      )}
    </AnimatePresence>
  );
}
