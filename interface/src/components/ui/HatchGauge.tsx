import { useEffect, useState } from "react";
import { cn } from "@/lib/cn";

const tones = { accent: "bg-accent", ok: "bg-ok", alerte: "bg-alerte", erreur: "bg-erreur" } as const;

interface HatchGaugeProps {
  value: number;
  label: string;
  dimmed?: boolean;
  tone?: keyof typeof tones;
  /** Moins de segments dans une carte étroite : sous 3 px, les hachures se brouillent. */
  segments?: number;
}

/** Barre de segments inclinés, allumés l'un après l'autre jusqu'à la valeur (0 à 100). */
export function HatchGauge({ value, label, dimmed = false, tone = "accent", segments = 40 }: HatchGaugeProps) {
  const [shown, setShown] = useState(0);

  useEffect(() => {
    // Une image d'attente : sans elle, la jauge naîtrait déjà remplie, sans transition.
    const frame = requestAnimationFrame(() => setShown(value));
    return () => cancelAnimationFrame(frame);
  }, [value]);

  const lit = Math.round((shown / 100) * segments);
  return (
    <div
      role="meter"
      aria-label={label}
      aria-valuemin={0}
      aria-valuemax={100}
      aria-valuenow={value}
      className="flex h-7 gap-[3px] px-1.5"
    >
      {Array.from({ length: segments }, (_, i) => (
        <span key={i} className="relative flex-1 -skew-x-[22deg] overflow-hidden rounded-[2px] bg-tuile">
          <span
            className={cn(
              "absolute inset-0 transition-[opacity,transform] duration-300 ease-sortie",
              tones[tone],
              i < lit ? (dimmed ? "opacity-35" : "opacity-100") : "translate-y-full opacity-0",
            )}
            style={{ transitionDelay: `${i * 18}ms` }}
          />
        </span>
      ))}
    </div>
  );
}
