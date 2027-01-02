import { Minus, Square, X } from "lucide-react";
import { ui } from "@/data/mockData";
import { useAppState } from "@/hooks/useAppState";
import { tell } from "@/lib/host";

/** Réduire, agrandir, fermer ONYX : la fenêtre n'a pas de barre Windows. */
export function WindowControls() {
  const { demo, notify } = useAppState();

  const windowAction = (nom: "minimize" | "maximize" | "close") => {
    if (demo) notify(ui.windowDemo);
    else tell("fenetre", { nom });
  };

  return (
    <>
      <button
        type="button"
        onClick={() => windowAction("minimize")}
        aria-label={ui.minimize}
        className="ml-1 grid size-8 place-items-center rounded-lg text-doux transition-colors hover:bg-tuile hover:text-texte"
      >
        <Minus className="size-4" aria-hidden="true" />
      </button>
      <button
        type="button"
        onClick={() => windowAction("maximize")}
        aria-label={ui.maximize}
        className="grid size-8 place-items-center rounded-lg text-doux transition-colors hover:bg-tuile hover:text-texte"
      >
        <Square className="size-3.5" aria-hidden="true" />
      </button>
      <button
        type="button"
        onClick={() => windowAction("close")}
        aria-label={ui.close}
        className="grid size-8 place-items-center rounded-lg text-doux transition-colors hover:bg-erreur hover:text-encre"
      >
        <X className="size-4" aria-hidden="true" />
      </button>
    </>
  );
}
