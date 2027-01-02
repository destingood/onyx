import { app, ui } from "@/data/mockData";
import { Badge } from "@/components/ui/Badge";
import { useAppState } from "@/hooks/useAppState";
import { useOnline } from "@/hooks/useOnline";
import { cn } from "@/lib/cn";
import { WindowControls } from "./WindowControls";

export function Topbar() {
  const { demo, gameMode, run } = useAppState();
  const online = useOnline();

  return (
    <header className="zone-glisser relative z-10 flex h-14 shrink-0 items-center justify-end gap-2 px-4">
      <div className="zone-fixe flex items-center gap-2">
        {demo && (
          <Badge tone="accent" title={app.demoHint}>
            {app.demoLabel}
          </Badge>
        )}
        <span
          role="status"
          className="flex h-8 items-center gap-2.5 rounded-full border border-texte/[0.07] bg-carte px-3.5 text-[0.6875rem] font-semibold uppercase"
        >
          <span aria-hidden="true" className={cn("relative size-2 rounded-full", online ? "bg-ok" : "bg-erreur")}>
            {online && <span className="anime-pouls absolute inset-0 rounded-full bg-ok" />}
          </span>
          {online ? ui.online : ui.offline}
        </span>
        <button
          type="button"
          role="switch"
          aria-checked={gameMode}
          onClick={() => run({ type: "toggleGameMode" })}
          className={cn(
            "flex h-8 items-center gap-2.5 rounded-full border px-3.5 text-[0.6875rem] font-semibold uppercase transition-colors duration-200",
            gameMode ? "border-accent/35 bg-accent/12 text-accent" : "border-texte/[0.07] bg-carte text-doux hover:text-texte",
          )}
        >
          {ui.gameMode}
          <span aria-hidden="true" className={cn("h-3.5 w-6 rounded-full p-0.5 transition-colors", gameMode ? "bg-accent" : "bg-trait")}>
            <span
              className={cn(
                "block size-2.5 rounded-full transition-transform duration-200 ease-sortie",
                gameMode ? "translate-x-2.5 bg-encre" : "bg-doux",
              )}
            />
          </span>
        </button>
        <WindowControls />
      </div>
    </header>
  );
}
