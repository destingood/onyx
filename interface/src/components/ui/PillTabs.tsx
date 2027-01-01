import { motion } from "framer-motion";
import { useId } from "react";
import { cn } from "@/lib/cn";

export interface PillTab {
  id: string;
  label: string;
  /** Zéro ou absent : rien n'est affiché. */
  count?: number;
}

/** Onglets en pilules : la pastille or glisse d'un onglet à l'autre (transform seul). Flèches gauche et droite au clavier. */
export function PillTabs({ tabs, value, onChange, label, className }: { tabs: PillTab[]; value: string; onChange: (id: string) => void; label: string; className?: string }) {
  const group = useId();
  const move = (e: React.KeyboardEvent<HTMLDivElement>) => {
    const step = e.key === "ArrowRight" ? 1 : e.key === "ArrowLeft" ? -1 : 0;
    if (!step) return;
    e.preventDefault();
    const next = (tabs.findIndex((x) => x.id === value) + step + tabs.length) % tabs.length;
    const target = tabs[next];
    if (!target) return;
    onChange(target.id);
    (e.currentTarget.children[next] as HTMLElement | undefined)?.focus();
  };
  return (
    <div role="tablist" aria-label={label} onKeyDown={move} className={cn("flex w-fit max-w-full flex-wrap gap-1 rounded-3xl border border-texte/[0.07] bg-carte p-1", className)}>
      {tabs.map((tab) => {
        const on = tab.id === value;
        return (
          <button
            key={tab.id}
            type="button"
            role="tab"
            aria-selected={on}
            tabIndex={on ? 0 : -1}
            onClick={() => onChange(tab.id)}
            className={cn("relative isolate flex h-9 items-center gap-2 rounded-full px-4 text-[0.8125rem] font-semibold whitespace-nowrap transition-colors duration-200", on ? "text-encre" : "text-doux hover:text-texte")}
          >
            {on && <motion.span layoutId={group} aria-hidden="true" transition={{ type: "spring", stiffness: 480, damping: 36 }} className="absolute inset-0 -z-10 rounded-full bg-accent" />}
            {tab.label}
            {Boolean(tab.count) && <span className={cn("rounded-full px-1.5 font-mono text-[0.6875rem] leading-5 tabular-nums", on ? "bg-encre/15" : "bg-accent/12 text-accent")}>{tab.count}</span>}
          </button>
        );
      })}
    </div>
  );
}
