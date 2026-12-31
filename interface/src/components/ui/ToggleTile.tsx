import { Lock } from "lucide-react";
import { toggleIcon } from "@/config/icones";
import { inGame } from "@/data/mockData";
import type { ToggleItem } from "@/data/types";
import { useAppState } from "@/hooks/useAppState";
import { cn } from "@/lib/cn";
import { Switch } from "./Switch";

export function ToggleTile({ item }: { item: ToggleItem }) {
  const { toggles, setToggle, isPro, pending } = useAppState();
  const locked = Boolean(item.pro) && !isPro;
  const value = toggles[item.id];
  const on = !locked && Boolean(value);
  const waiting = pending.has(item.id);
  const Icon = item.icon ?? toggleIcon(item.id);
  const state = waiting ? inGame.pending : value == null ? inGame.unknown : on ? inGame.on : inGame.off;
  return (
    <div className="flex min-w-0 flex-col justify-between gap-4 rounded-xl bg-tuile p-3.5">
      <div className="flex items-start justify-between gap-2">
        <Icon className={cn("size-5 transition-colors duration-200", on ? "text-accent" : "text-discret")} aria-hidden="true" />
        {locked ? (
          <button
            type="button"
            onClick={() => setToggle(item, true)}
            aria-label={inGame.locked(item.label)}
            className="relative grid size-6 place-items-center rounded-full bg-accent/12 text-accent before:absolute before:-inset-2 before:content-['']"
          >
            <Lock className="size-3.5" aria-hidden="true" />
          </button>
        ) : (
          <Switch checked={on} disabled={waiting} onChange={(v) => setToggle(item, v)} label={item.label} />
        )}
      </div>
      <div>
        <p className="text-sm leading-snug font-semibold">{item.label}</p>
        {item.description && <p className="mt-1 text-xs leading-relaxed text-doux">{item.description}</p>}
        <p className={cn("mt-1 text-xs", on ? "text-accent" : "text-discret")}>{locked ? "Pro" : state}</p>
      </div>
    </div>
  );
}
