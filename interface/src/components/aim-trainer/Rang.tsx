import type { Rang as R } from "@/aim/analyse";
import { cn } from "@/lib/cn";
import { nomRang } from "./textes";

const TEINTES = ["#C08653", "#AEB4BC", "#E3B75C", "#86C7C0", "#8DB0F2", "#F3EDE2"] as const;
export const teinteRang = (r: R): string => TEINTES[r as 0] ?? "#98958A";

/** Chevrons empilés : un de plus par palier passé, le nom toujours à côté. */
export function Rang({ rang, className, nu = false }: { rang: R; className?: string; nu?: boolean }) {
  const c = teinteRang(rang);
  const n = Math.max(1, Math.ceil((rang + 1) / 2));
  return (
    <span className={cn("inline-flex items-center gap-1.5 text-xs font-semibold whitespace-nowrap", className)} style={{ color: c }}>
      <svg viewBox="0 0 16 16" className="size-4 shrink-0" aria-hidden="true" fill="none" stroke={c} strokeWidth="2.2" strokeLinecap="square">
        {rang === 5 && <path d="M8 .9 14.6 5v6L8 15.1 1.4 11V5Z" strokeWidth="1.3" />}
        {Array.from({ length: n }, (_, i) => {
          const y = 10 + (n - 1) * 1.6 - i * 3.4;
          return <path key={i} d={`M4.4 ${y} 8 ${y - 2.8} 11.6 ${y}`} opacity={rang < 0 ? 0.4 : 1} />;
        })}
      </svg>
      {!nu && nomRang(rang)}
    </span>
  );
}
