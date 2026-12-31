import { AnimatePresence, motion } from "framer-motion";
import { ArrowRight, RotateCw, X } from "lucide-react";
import { useEffect, useState } from "react";
import { SplitAction } from "@/components/ui/SplitAction";
import { update } from "@/data/mockData";
import { useAppState } from "@/hooks/useAppState";

const DOWNLOAD_S = 2.6;

export function UpdateToast() {
  const { demo, update: version, run, notify } = useAppState();
  const [dismissed, setDismissed] = useState<string | null>(null);
  const [phase, setPhase] = useState<"available" | "downloading" | "ready" | "hidden">("available");

  useEffect(() => {
    if (phase !== "downloading") return;
    const timer = window.setTimeout(() => setPhase("ready"), DOWNLOAD_S * 1000);
    return () => window.clearTimeout(timer);
  }, [phase]);

  const visible = demo ? phase !== "hidden" : version !== null && version !== dismissed;

  return (
    <AnimatePresence>
      {visible && (
        <motion.aside
          aria-label={update.label}
          initial={{ opacity: 0, y: 24 }}
          animate={{ opacity: 1, y: 0, transition: { delay: 0.6, duration: 0.45, ease: [0.16, 1, 0.3, 1] } }}
          exit={{ opacity: 0, y: 24, transition: { duration: 0.2 } }}
          className="absolute inset-x-0 bottom-5 z-20 mx-auto flex w-fit max-w-[calc(100%-13rem)] items-center gap-4 overflow-hidden rounded-full border border-texte/10 bg-carte/80 py-2 pr-2.5 pl-5 shadow-xl shadow-black/40 backdrop-blur-md"
        >
          <span className="flex items-center gap-2 text-[0.8125rem] font-semibold whitespace-nowrap text-accent">
            <span aria-hidden="true" className="size-1.5 rounded-full bg-accent" />
            {update.label}
          </span>
          <span role="status" className="truncate text-[0.8125rem] text-doux">
            {demo ? phase !== "hidden" && update[phase] : version && update.version(version)}
          </span>
          {phase === "available" && (
            <SplitAction size="sm" label={update.button} icon={ArrowRight} onClick={() => (demo ? setPhase("downloading") : run({ type: "host", cmd: "action", nom: "maj" }))} />
          )}
          {phase === "ready" && (
            <SplitAction
              size="sm"
              label={update.restart}
              icon={RotateCw}
              onClick={() => {
                setPhase("hidden");
                notify(update.restarted);
              }}
            />
          )}
          <button
            type="button"
            onClick={() => (demo ? setPhase("hidden") : setDismissed(version))}
            aria-label={update.dismiss}
            className="grid size-8 shrink-0 place-items-center rounded-full text-doux transition-colors hover:bg-tuile hover:text-texte"
          >
            <X className="size-4" aria-hidden="true" />
          </button>
          {phase === "downloading" && (
            <motion.span
              aria-hidden="true"
              initial={{ scaleX: 0 }}
              animate={{ scaleX: 1 }}
              transition={{ duration: DOWNLOAD_S, ease: "linear" }}
              className="absolute inset-x-0 bottom-0 h-0.5 origin-left bg-accent"
            />
          )}
        </motion.aside>
      )}
    </AnimatePresence>
  );
}
