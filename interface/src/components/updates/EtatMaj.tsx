import { Download, RotateCw, X } from "lucide-react";
import { PillButton } from "@/components/ui/PillButton";
import { SplitAction } from "@/components/ui/SplitAction";
import { cn } from "@/lib/cn";
import { summarize, useUpdateStore } from "@/store/updateStore";

/** Jauge exacte : elle n'avance que de ce qui est vraiment arrivé. */
export function BarreMaj({ percent, label, className }: { percent: number; label: string; className?: string }) {
  return (
    <div role="progressbar" aria-label={label} aria-valuenow={percent} aria-valuemin={0} aria-valuemax={100} className={cn("h-1.5 overflow-hidden rounded-full bg-trait", className)}>
      <div className="h-full origin-left rounded-full bg-accent transition-transform duration-300 ease-linear" style={{ transform: `scaleX(${percent / 100})` }} />
    </div>
  );
}

/** Titre, détail, jauge et bouton de l'étape en cours : le même bloc dans le tiroir et dans la page. */
export function EtatMaj({ grand = false }: { grand?: boolean }) {
  const { snapshot, gesture, failure } = useUpdateStore();
  const s = summarize(snapshot);
  const action = s.action;
  return (
    <div className="space-y-3">
      <div role="status">
        <p className={cn("font-semibold", grand ? "font-display text-2xl font-extrabold" : "text-sm", s.grave && "text-erreur")}>{s.title}</p>
        {s.detail && <p className={cn("mt-1 text-doux tabular-nums", grand ? "text-sm" : "text-xs")}>{s.detail}</p>}
      </div>
      {s.percent !== null && <BarreMaj percent={s.percent} label={s.title} />}
      {failure && <p className="text-xs text-erreur">{failure}</p>}
      {action &&
        (action.gesture === "cancel" ? (
          <PillButton onClick={() => void gesture("cancel")}>
            <X className="size-3.5" aria-hidden="true" />
            {action.label}
          </PillButton>
        ) : (
          <SplitAction size="sm" label={action.label} icon={action.gesture === "download" ? Download : RotateCw} onClick={() => void gesture(action.gesture)} className="w-fit" />
        ))}
    </div>
  );
}
