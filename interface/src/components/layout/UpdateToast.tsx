import { AnimatePresence, motion } from "framer-motion";
import { Download, RotateCw, Sparkles, X } from "lucide-react";
import { SplitAction } from "@/components/ui/SplitAction";
import { cn } from "@/lib/cn";
import { t } from "@/lib/langue";
import { useMascotStore } from "@/store/mascotStore";
import { useRetentionStore } from "@/store/retentionStore";
import { summarize, toastKey, type UpdateGesture, useUpdateStore } from "@/store/updateStore";

/** Le bandeau lit updateStore, comme la mascotte et la page « Mises à jour » : même titre, même pourcentage, même bouton. */
export function UpdateToast() {
  const { snapshot, connected, dismissed, dismiss, gesture, openNotes, openScene } = useUpdateStore();
  const enJeu = useMascotStore((s) => s.gameMode || s.partie);
  const key = toastKey(snapshot);
  const fini = key?.startsWith("success-") ?? false;
  const s = summarize(snapshot);
  const agit = (g: UpdateGesture) => {
    // Fermer la scène laisse le bandeau suivre le téléchargement.
    if (g === "download") openScene();
    void gesture(g);
  };
  const action = fini ? { label: t("Quoi de neuf ?"), icon: Sparkles, faire: openNotes } : s.action && { label: s.action.label, icon: s.action.gesture === "download" ? Download : s.action.gesture === "cancel" ? X : RotateCw, faire: () => agit(s.action!.gesture) };
  // En jeu, seule l'étape « téléchargée, prête dès que tu fermes ton jeu » se dit, et sans bouton.
  const visible = connected && key !== null && key !== dismissed && (!enJeu || snapshot.state === "deferred-in-game");

  return (
    <AnimatePresence>
      {visible && (
        <motion.aside
          aria-label={t("Mise à jour")}
          initial={{ opacity: 0, y: 24 }}
          animate={{ opacity: 1, y: 0, transition: { delay: 0.4, duration: 0.45, ease: [0.16, 1, 0.3, 1] } }}
          exit={{ opacity: 0, y: 24, transition: { duration: 0.2 } }}
          className="absolute inset-x-0 bottom-5 z-20 mx-auto flex w-fit max-w-[calc(100%-13rem)] items-center gap-4 overflow-hidden rounded-full border border-texte/10 bg-carte/80 py-2 pr-2.5 pl-5 shadow-xl shadow-black/40 backdrop-blur-md"
        >
          <span role="status" className="flex min-w-0 items-center gap-2 text-[0.8125rem]">
            <span aria-hidden="true" className={cn("size-1.5 shrink-0 rounded-full", s.grave ? "bg-erreur" : fini || snapshot.state === "ready" ? "bg-ok" : "bg-accent")} />
            <span className={cn("font-semibold whitespace-nowrap tabular-nums", s.grave ? "text-erreur" : "text-texte")}>{s.title}</span>
            {s.detail && <span className="truncate text-doux tabular-nums">{s.detail}</span>}
          </span>
          {action && <SplitAction size="sm" label={action.label} icon={action.icon} tone={s.action?.gesture === "cancel" ? "veille" : "accent"} onClick={action.faire} className="shrink-0" />}
          {!fini && !enJeu && (
            <button type="button" onClick={openScene} className="shrink-0 text-xs font-semibold text-doux underline-offset-4 hover:text-texte hover:underline">
              {t("Voir")}
            </button>
          )}
          <button
            type="button"
            onClick={() => {
              if (fini) useRetentionStore.getState().seenVersion(snapshot.currentVersion);
              dismiss();
            }}
            aria-label={t("Masquer la mise à jour")}
            className="grid size-8 shrink-0 place-items-center rounded-full text-doux transition-colors hover:bg-tuile hover:text-texte"
          >
            <X className="size-4" aria-hidden="true" />
          </button>
          {s.percent !== null && (
            <span aria-hidden="true" data-percent={s.percent} className="absolute inset-x-0 bottom-0 h-0.5 origin-left bg-accent transition-transform duration-300 ease-linear" style={{ transform: `scaleX(${s.percent / 100})` }} />
          )}
        </motion.aside>
      )}
    </AnimatePresence>
  );
}
