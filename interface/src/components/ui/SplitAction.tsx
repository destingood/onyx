import type { LucideIcon } from "lucide-react";
import { cn } from "@/lib/cn";

interface SplitActionProps {
  label: string;
  icon: LucideIcon;
  onClick: () => void;
  tone?: "accent" | "veille";
  size?: "md" | "sm";
  /** Reflet diagonal toutes les 5 s : réservé au bouton principal de l'écran. */
  shimmer?: boolean;
  pressed?: boolean;
  className?: string;
}

/** Pilule pleine et pastille noire ronde : l'action principale d'une carte. */
export function SplitAction({
  label,
  icon: Icon,
  onClick,
  tone = "accent",
  size = "md",
  shimmer = false,
  pressed,
  className,
}: SplitActionProps) {
  const on = tone === "accent";
  return (
    <button
      type="button"
      onClick={onClick}
      aria-pressed={pressed}
      className={cn(
        "group relative isolate flex items-center justify-between gap-3 overflow-hidden rounded-full font-display font-bold uppercase transition-transform duration-200 ease-sortie active:scale-[0.98]",
        size === "md" ? "h-13 pr-1.5 pl-6 text-[0.8125rem]" : "h-10 pr-1 pl-4 text-[0.6875rem]",
        on ? "bg-accent text-encre shadow-accent" : "bg-tuile text-doux",
        className,
      )}
    >
      <span
        aria-hidden="true"
        className={cn(
          "absolute inset-0 -z-10 opacity-0 transition-opacity duration-200 group-hover:opacity-100",
          on ? "bg-accent-vif" : "bg-trait",
        )}
      />
      {shimmer && on && (
        <span aria-hidden="true" className="anime-reflet absolute inset-y-0 left-0 -z-10 w-1/5 bg-white/35" />
      )}
      <span className="truncate">{label}</span>
      <span
        className={cn(
          "grid shrink-0 place-items-center rounded-full bg-encre transition-transform duration-300 ease-sortie group-hover:scale-105",
          size === "md" ? "size-10" : "size-8",
          on ? "text-accent" : "text-doux",
        )}
      >
        <Icon className={size === "md" ? "size-[1.125rem]" : "size-4"} strokeWidth={2.4} aria-hidden="true" />
      </span>
    </button>
  );
}
