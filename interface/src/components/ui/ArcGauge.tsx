import { motion } from "framer-motion";
import type { ReactNode } from "react";

/** Jauge en demi-cercle. value null : rien n'a été mesuré, l'arc reste vide. */
export function ArcGauge({ value, max, label, children }: { value: number | null; max: number; label: string; children: ReactNode }) {
  const part = value === null || max <= 0 ? 0 : Math.min(1, value / max);
  return (
    <div role="meter" aria-label={label} aria-valuemin={0} aria-valuemax={max} aria-valuenow={value ?? undefined} className="relative w-full max-w-52">
      <svg viewBox="0 0 200 112" fill="none" strokeWidth="12" strokeLinecap="round" className="block w-full" aria-hidden="true">
        <path d="M14 104a86 86 0 0 1 172 0" className="stroke-trait" />
        {part > 0 && (
          <motion.path d="M14 104a86 86 0 0 1 172 0" className="stroke-accent" initial={{ pathLength: 0 }} animate={{ pathLength: part }} transition={{ duration: 0.9, ease: [0.16, 1, 0.3, 1] }} />
        )}
      </svg>
      <div className="absolute inset-x-0 bottom-0 text-center">{children}</div>
    </div>
  );
}
