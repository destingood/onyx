import type { LucideIcon } from "lucide-react";
import { cn } from "@/lib/cn";

interface IconButtonProps {
  icon: LucideIcon;
  label: string;
  onClick: () => void;
  /** Absent : simple action, sans état allumé ou éteint. */
  pressed?: boolean;
  className?: string;
}

export function IconButton({ icon: Icon, label, onClick, pressed, className }: IconButtonProps) {
  return (
    <button
      type="button"
      title={label}
      aria-label={label}
      aria-pressed={pressed}
      onClick={onClick}
      className={cn("grid size-9 shrink-0 place-items-center rounded-full transition-colors duration-200", pressed ? "bg-accent/12 text-accent" : "bg-tuile text-doux hover:text-texte", className)}
    >
      <Icon className={cn("size-4", pressed && "fill-current")} aria-hidden="true" />
    </button>
  );
}
