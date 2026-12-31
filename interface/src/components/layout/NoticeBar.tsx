import { AnimatePresence, motion } from "framer-motion";
import { LoaderCircle } from "lucide-react";
import { useAppState } from "@/hooks/useAppState";
import { cn } from "@/lib/cn";

/** Travail en cours, ou retour court après une action. Annoncé aussi aux lecteurs d'écran. */
export function NoticeBar() {
  const { notice, busy, native } = useAppState();
  const text = busy ?? notice?.text;
  return (
    <div
      role="status"
      // Une page d'ONYX couvre tout sous la barre du haut : le message monte dans la barre.
      className={cn("pointer-events-none absolute left-0 z-30 flex px-6", native ? "top-2.5 right-72" : "top-16 right-0 justify-center")}
    >
      <AnimatePresence mode="wait">
        {text && (
          <motion.p
            key={busy ? "travail" : notice?.id}
            initial={{ opacity: 0, y: -10 }}
            animate={{ opacity: 1, y: 0 }}
            exit={{ opacity: 0, y: -10 }}
            transition={{ duration: 0.2 }}
            className={cn(
              "flex min-w-0 items-center gap-2.5 rounded-full border border-accent/35 bg-tuile px-5 text-[0.8125rem] font-medium shadow-xl shadow-black/40",
              native ? "py-1.5" : "py-2.5",
            )}
          >
            {busy && <LoaderCircle className="size-4 shrink-0 animate-spin text-accent" aria-hidden="true" />}
            <span className={native ? "truncate" : undefined}>{text}</span>
          </motion.p>
        )}
      </AnimatePresence>
    </div>
  );
}
