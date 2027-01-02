import { motion, useReducedMotion } from "framer-motion";
import { useId } from "react";
import nix from "@/components/brand/nix.json";
import { APP_NAME } from "@/config/brand";
import { cn } from "@/lib/cn";

export type LogoVariant = "mark" | "horizontal" | "mono" | "splash";

type Trace = typeof nix.grand;
const chemin = (points: string) => `M${points.replaceAll(" ", "L")}z`;
const entier = (t: Trace) => chemin(t.coque) + chemin(t.visiere) + chemin(t.oeilG) + chemin(t.oeilD);

const LETTRES = "M11 4h18l7 7v18l-7 7H11l-7-7V11zM53 36V4l32 32V4M101 4l16 17 16-17M117 21v15";
const LETTRE_X = "M149 4l29 32M178 4l-29 32";

/** La tête de NIX en creux, d'une seule couleur : celle du texte autour. `petit` : tracé calé sur la grille de pixels, pour 16 à 24 px. */
export function OnyxMark({ petit = false, className }: { petit?: boolean; className?: string }) {
  return (
    <svg viewBox="0 0 64 64" fill="currentColor" aria-hidden="true" className={cn("text-accent", className)}>
      <path fillRule="evenodd" d={entier(petit ? nix.petit : nix.grand)} />
    </svg>
  );
}

/** ONYX en lettres larges tracées : trois claires, le X dans la couleur d'accent. */
export function OnyxWordmark({ mono = false, className }: { mono?: boolean; className?: string }) {
  return (
    <svg viewBox="0 0 182 40" className={className} role="img" aria-label={APP_NAME} fill="none" strokeWidth="5.5" strokeLinecap="square" strokeLinejoin="bevel">
      <path stroke={mono ? "currentColor" : "var(--color-texte)"} d={LETTRES} />
      <path stroke={mono ? "currentColor" : "var(--color-accent)"} d={LETTRE_X} />
    </svg>
  );
}

const sortie = [0.16, 1, 0.3, 1] as const;

/** Allumage : la coque arrive, les diodes s'ouvrent, l'anneau se ferme, le nom apparaît. Joué une fois ; fixe en mouvement réduit. */
function Splash({ className }: { className?: string }) {
  const calme = useReducedMotion();
  const id = useId();
  const t = nix.grand;
  const de = <T,>(etat: T) => (calme ? false : etat);
  return (
    <span role="img" aria-label={APP_NAME} className={cn("inline-flex flex-col items-center gap-5", className)}>
      <svg viewBox="0 0 96 96" className="size-28 overflow-visible" aria-hidden="true">
        <motion.circle
          cx="48"
          cy="48"
          r="45"
          pathLength="1"
          fill="none"
          stroke="var(--color-accent)"
          strokeWidth="2"
          strokeLinecap="round"
          strokeDasharray="1 1"
          transform="rotate(-90 48 48)"
          initial={de({ strokeDashoffset: 1, opacity: 0.2 })}
          animate={{ strokeDashoffset: 0, opacity: 0.7 }}
          transition={{ duration: 0.9, delay: 0.25, ease: "easeInOut" }}
        />
        <g transform="translate(19.2 18) scale(0.9)">
          <mask id={id} maskUnits="userSpaceOnUse" x="0" y="0" width="64" height="64">
            <path fill="#fff" d={chemin(t.coque)} />
            <path fill="#000" d={chemin(t.visiere)} />
          </mask>
          <motion.path
            mask={`url(#${id})`}
            fill="var(--color-accent)"
            d={chemin(t.coque)}
            initial={de({ opacity: 0 })}
            animate={{ opacity: 1 }}
            transition={{ duration: 0.35, ease: sortie }}
          />
          {[t.oeilG, t.oeilD].map((o) => (
            <motion.path
              key={o}
              fill="var(--color-accent-vif)"
              d={chemin(o)}
              style={{ transformBox: "fill-box", transformOrigin: "center" }}
              initial={de({ scaleY: 0, opacity: 0 })}
              animate={{ scaleY: 1, opacity: 1 }}
              transition={{ duration: 0.28, delay: 0.55, ease: sortie }}
            />
          ))}
        </g>
      </svg>
      <motion.span initial={de({ opacity: 0, y: 6 })} animate={{ opacity: 1, y: 0 }} transition={{ duration: 0.4, delay: 0.8, ease: sortie }}>
        <OnyxWordmark className="h-6" />
      </motion.span>
    </span>
  );
}

/**
 * L'unique logo d'ONYX : la tête de NIX. `mark` : symbole seul ; `horizontal` : symbole et nom ; `mono` : une couleur, celle du texte ;
 * `splash` : allumage au lancement. `petit` pour un affichage jusqu'à 24 px.
 */
export function OnyxMascotLogo({ variant = "horizontal", petit, className }: { variant?: LogoVariant; petit?: boolean; className?: string }) {
  if (variant === "mark") return <OnyxMark petit={petit} className={className} />;
  if (variant === "splash") return <Splash className={className} />;
  const mono = variant === "mono";
  return (
    <span className={cn("inline-flex h-8 items-center gap-[0.35em]", className)}>
      <OnyxMark petit={petit} className={cn("h-full w-auto", mono && "text-current")} />
      <OnyxWordmark mono={mono} className="h-[52%] w-auto" />
    </span>
  );
}
