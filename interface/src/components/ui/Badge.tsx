import type { ReactNode } from "react";
import { cn } from "@/lib/cn";

const tones = {
  accent: "bg-accent/12 text-accent",
  ok: "bg-ok/12 text-ok",
  alerte: "bg-alerte/12 text-alerte",
  erreur: "bg-erreur/12 text-erreur",
  neutre: "bg-tuile text-doux",
} as const;

interface BadgeProps {
  tone?: keyof typeof tones;
  dot?: boolean;
  title?: string;
  children: ReactNode;
}

export function Badge({ tone = "neutre", dot = false, title, children }: BadgeProps) {
  return (
    <span
      title={title}
      className={cn("inline-flex h-7 shrink-0 items-center gap-2 rounded-full px-3 text-xs font-semibold", tones[tone])}
    >
      {dot && <span aria-hidden="true" className="size-1.5 rounded-full bg-current" />}
      {children}
    </span>
  );
}
