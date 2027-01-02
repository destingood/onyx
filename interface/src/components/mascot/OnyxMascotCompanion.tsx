import { AnimatePresence, MotionConfig, motion } from "framer-motion";
import { X } from "lucide-react";
import { Component, lazy, type ReactNode, Suspense, useEffect, useRef, useState } from "react";
import { PillButton } from "@/components/ui/PillButton";
import { mascot } from "@/data/mockData";
import type { AppCommand } from "@/data/types";
import { useAppState } from "@/hooks/useAppState";
import { useIsAwake } from "@/hooks/useIsAwake";
import { useNudge } from "@/hooks/useMascotSources";
import { cn } from "@/lib/cn";
import { t } from "@/lib/langue";
import { DUREE_MS, type MascotState, useMascotStore } from "@/store/mascotStore";
import { type NudgeId, useRetentionStore } from "@/store/retentionStore";
import { useUpdateStore } from "@/store/updateStore";
import { Anneau, Eclats } from "./Anneau";
import { ALLURES } from "./etats";
import { Nix } from "./Nix";
import { tinte } from "./son";
import { TiroirNix } from "./TiroirNix";
import { useMascotte } from "./useMascotte";

const MascotLottie = lazy(() => import("./MascotLottie"));
const NixGlb = lazy(() => import("./NixGlb"));

/** Un média remplacé mais illisible ne doit jamais faire tomber la page : NIX dessiné reprend la place. */
class Repli extends Component<{ repli: ReactNode; children: ReactNode }, { casse: boolean }> {
  state = { casse: false };
  static getDerivedStateFromError() {
    return { casse: true };
  }
  render() {
    return this.state.casse ? this.props.repli : this.props.children;
  }
}

const suggestions: Record<NudgeId, { texte: string; bouton: string; command: AppCommand }> = {
  echauffement: { texte: t("Trente secondes de visée avant ta première partie ?"), bouton: t("M'échauffer"), command: { type: "view", view: "en-jeu" } },
  nettoyage: { texte: t("Ton dernier nettoyage date d'un mois ou plus."), bouton: t("Nettoyer"), command: { type: "view", view: "stockage" } },
};

/** États où NIX prend la parole de lui-même, le temps de le dire. */
const PARLE: ReadonlySet<MascotState> = new Set<MascotState>(["welcome-back", "streak-milestone", "new-pb", "daily-nudge", "update-success"]);
const SONNE: ReadonlySet<MascotState> = new Set<MascotState>(["update-ready", "update-success", "streak-milestone", "new-pb"]);

interface CompanionProps {
  /** Animation Lottie (JSON), à la place du dessin. */
  lottieData?: object;
  /** Modèle 3D embarqué, sans compression. Rive est exclu : il lui faut WebAssembly, que la CSP interdit. */
  glbUrl?: string;
}

/** La bulle en bas à droite, son aperçu et son tiroir. Tout vient des stores ; rien n'est décidé ici. */
export function OnyxMascotCompanion({ lottieData, glbUrl }: CompanionProps) {
  const { assistantOpen, setAssistantOpen, run } = useAppState();
  const mascotte = useMascotte();
  const { state, alertes, titre, detail, part } = mascotte;
  const { prefs, nudge, forced, played } = useMascotStore();
  const openNotes = useUpdateStore((s) => s.openNotes);
  const version = useUpdateStore((s) => s.snapshot.currentVersion);
  const [hover, setHover] = useState(false);
  const bubble = useRef<HTMLButtonElement>(null);
  const panel = useRef<HTMLDivElement>(null);
  const vu = useIsAwake(bubble);
  const enJeu = state === "game-mode" || state === "update-deferred-in-game";
  const awake = vu && prefs.animations && !enJeu;
  const allure = ALLURES[state];
  const discret = prefs.presence === "discret" && !assistantOpen;
  const montree = prefs.presence !== "masque" || assistantOpen;

  useNudge(vu && montree && state === "idle" && forced === null);

  // Un état passager ne se termine que s'il a été vu : fenêtre à l'arrière-plan, il attend.
  useEffect(() => {
    const duree = DUREE_MS[state];
    if (!duree || !vu || forced) return;
    const fin = setTimeout(() => {
      if (state === "update-success") useRetentionStore.getState().seenVersion(version);
      else played(state);
    }, duree);
    return () => clearTimeout(fin);
  }, [state, vu, forced, version, played]);

  useEffect(() => {
    if (prefs.sound && vu && SONNE.has(state)) tinte();
    // Seul un changement d'état sonne, pas le retour de la fenêtre.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [state]);

  useEffect(() => {
    if (!assistantOpen) return;
    panel.current?.focus();
    const onKey = (e: KeyboardEvent) => {
      // Une boîte de dialogue ouverte par-dessus se ferme d'abord.
      if (e.key !== "Escape" || document.querySelector("dialog[open]")) return;
      setAssistantOpen(false);
      bubble.current?.focus();
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [assistantOpen, setAssistantOpen]);

  if (!montree) return null;

  const dessin = <Nix state={state} awake={awake} hover={hover} className="size-full" />;
  const media = glbUrl ? <NixGlb url={glbUrl} awake={awake} /> : lottieData && awake ? <MascotLottie data={lottieData} /> : null;
  const idee = state === "daily-nudge" ? suggestions[nudge ?? "echauffement"] : null;
  const idNudge = nudge ?? "echauffement";
  const apercu = !assistantOpen && (hover || (!discret && PARLE.has(state)));
  const nombre = alertes.length;

  return (
    <MotionConfig reducedMotion={prefs.animations ? "user" : "always"}>
      <div className="absolute right-5 bottom-4 z-20" data-mascotte={state}>
        <AnimatePresence>
          {assistantOpen && (
            <motion.div
              initial={{ opacity: 0, y: 16, scale: 0.96 }}
              animate={{ opacity: 1, y: 0, scale: 1 }}
              exit={{ opacity: 0, y: 12, scale: 0.97 }}
              transition={{ duration: 0.22, ease: [0.16, 1, 0.3, 1] }}
              className="absolute right-0 bottom-20 origin-bottom-right"
            >
              <TiroirNix ref={panel} mascotte={mascotte} awake={awake} ferme={() => setAssistantOpen(false)} />
            </motion.div>
          )}
          {apercu && (
            <motion.div
              key="apercu"
              role="status"
              initial={{ opacity: 0, y: 8, scale: 0.97 }}
              animate={{ opacity: 1, y: 0, scale: 1 }}
              exit={{ opacity: 0, y: 6, scale: 0.98 }}
              transition={{ duration: 0.18, ease: [0.16, 1, 0.3, 1] }}
              className={cn("absolute right-0 bottom-20 w-max max-w-72 origin-bottom-right rounded-xl border border-texte/10 bg-carte px-4 py-3 shadow-xl shadow-black/50", !idee && "pointer-events-none")}
            >
              {idee ? (
                <>
                  <div className="flex items-start gap-3">
                    <p className="text-sm font-medium">{idee.texte}</p>
                    <button type="button" onClick={() => played("daily-nudge")} aria-label={t("Fermer")} className="-mt-1 -mr-2 grid size-7 shrink-0 place-items-center rounded-lg text-doux hover:text-texte">
                      <X className="size-3.5" aria-hidden="true" />
                    </button>
                  </div>
                  <div className="mt-2.5 flex items-center gap-3">
                    <PillButton
                      tone="accent"
                      onClick={() => {
                        played("daily-nudge");
                        run(idee.command);
                      }}
                    >
                      {idee.bouton}
                    </PillButton>
                    <button
                      type="button"
                      onClick={() => {
                        useRetentionStore.getState().dismissNudge(idNudge);
                        played("daily-nudge");
                      }}
                      className="text-xs text-doux underline-offset-4 hover:text-texte hover:underline"
                    >
                      {t("Ne plus montrer")}
                    </button>
                  </div>
                </>
              ) : (
                <>
                  <p className="text-sm font-semibold tabular-nums">{titre}</p>
                  {detail && <p className="mt-0.5 text-xs text-doux tabular-nums">{detail}</p>}
                </>
              )}
            </motion.div>
          )}
        </AnimatePresence>
        <motion.button
          ref={bubble}
          type="button"
          onClick={() => {
            setHover(false);
            if (state === "update-success") openNotes();
            else setAssistantOpen(!assistantOpen);
          }}
          onPointerEnter={() => setHover(true)}
          onPointerLeave={() => setHover(false)}
          aria-label={nombre > 0 ? t("{0}, {1} à regarder", mascot.label, nombre) : mascot.label}
          aria-expanded={assistantOpen}
          animate={{ y: allure.fete ? [0, -14, 0, -5, 0] : 0, scale: 1 }}
          initial={{ scale: 0.6 }}
          transition={{ duration: 0.7, ease: "easeOut" }}
          whileHover={{ scale: 1.06 }}
          whileTap={{ scale: 0.95 }}
          style={{ color: allure.teinte }}
          className={cn("relative grid place-items-center rounded-full bg-fond transition-opacity duration-300", discret ? "size-10" : "size-16", (state === "game-mode" || (discret && !hover && state === "idle")) && "opacity-60")}
        >
          <Anneau genre={allure.anneau} part={part} awake={awake} />
          <Eclats cle={state} actif={Boolean(allure.fete) && awake} />
          <span className={cn("relative grid place-items-center", discret ? "size-6" : "size-10")}>
            {media ? (
              <Repli repli={dessin}>
                <Suspense fallback={dessin}>{media}</Suspense>
              </Repli>
            ) : (
              dessin
            )}
          </span>
          {nombre > 0 && !enJeu && (
            <span
              aria-hidden="true"
              className={cn(
                "absolute -top-1 -right-1 grid h-5 min-w-5 place-items-center rounded-full px-1 font-mono text-[0.6875rem] font-bold text-encre",
                alertes.some((a) => a.grave) ? "bg-erreur" : alertes.some((a) => !a.bonne) ? "bg-alerte" : "bg-accent",
              )}
            >
              {nombre}
            </span>
          )}
        </motion.button>
      </div>
    </MotionConfig>
  );
}
