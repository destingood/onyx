import type { ButtonHTMLAttributes } from "react";
import { cn } from "@/lib/cn";

interface PillButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  tone?: "neutre" | "accent";
}

export function PillButton({ tone = "neutre", className, ...props }: PillButtonProps) {
  return (
    <button
      type="button"
      className={cn(
        "inline-flex h-8 shrink-0 items-center justify-center gap-1.5 rounded-full border px-3.5 text-xs font-semibold whitespace-nowrap transition-[background-color,border-color,transform] duration-200 active:scale-[0.97]",
        tone === "accent"
          ? "border-accent/35 bg-accent/12 text-accent hover:bg-accent/20"
          : "border-texte/10 bg-tuile text-texte hover:border-accent/35",
        className,
      )}
      {...props}
    />
  );
}
