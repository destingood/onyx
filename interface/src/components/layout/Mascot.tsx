import { AnimatePresence, motion, useReducedMotion } from "framer-motion";
import { ArrowLeft, X } from "lucide-react";
import { lazy, Suspense, useEffect, useRef, useState } from "react";
import { Logo } from "@/components/ui/Logo";
import { PillButton } from "@/components/ui/PillButton";
import { VideoBackdrop } from "@/components/ui/VideoBackdrop";
import { assistant, assistantTopics, mascot } from "@/data/mockData";
import type { AppCommand } from "@/data/types";
import { useAppState } from "@/hooks/useAppState";
import { useIsAwake } from "@/hooks/useIsAwake";
import { cn } from "@/lib/cn";

const MascotLottie = lazy(() => import("./MascotLottie"));

function MascotFace({ awake }: { awake: boolean }) {
  const reduced = useReducedMotion();
  if (mascot.videoUrl) return <VideoBackdrop videoUrl={mascot.videoUrl} posterUrl={mascot.posterUrl} className="rounded-full" />;
  if (mascot.lottieData && awake && !reduced)
    return (
      <Suspense fallback={<Logo className="size-9" />}>
        <MascotLottie data={mascot.lottieData} />
      </Suspense>
    );
  return <Logo className={cn("anime-flotte size-9", !awake && "en-pause")} />;
}

export function Mascot() {
  const { assistantOpen, setAssistantOpen, run } = useAppState();
  const [topicId, setTopicId] = useState<string | null>(null);
  const bubble = useRef<HTMLButtonElement>(null);
  const panel = useRef<HTMLDivElement>(null);
  const awake = useIsAwake(bubble);
  const topic = assistantTopics.find((item) => item.id === topicId);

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

  const act = (command: AppCommand) => {
    setAssistantOpen(false);
    setTopicId(null);
    run(command);
  };

  return (
    <div className="absolute right-5 bottom-4 z-20">
      <AnimatePresence>
        {assistantOpen && (
          <motion.div
            ref={panel}
            tabIndex={-1}
            role="dialog"
            aria-label={assistant.title}
            initial={{ opacity: 0, y: 16, scale: 0.96 }}
            animate={{ opacity: 1, y: 0, scale: 1 }}
            exit={{ opacity: 0, y: 12, scale: 0.97 }}
            transition={{ duration: 0.22, ease: [0.16, 1, 0.3, 1] }}
            className="absolute right-0 bottom-20 w-80 origin-bottom-right rounded-2xl border border-texte/10 bg-carte p-4 shadow-2xl shadow-black/60 outline-none"
          >
            <div className="flex items-center justify-between">
              <h2 className="titre-carte">{assistant.title}</h2>
              <button
                type="button"
                onClick={() => setAssistantOpen(false)}
                aria-label={assistant.close}
                className="grid size-8 place-items-center rounded-lg text-doux transition-colors hover:bg-tuile hover:text-texte"
              >
                <X className="size-4" aria-hidden="true" />
              </button>
            </div>
            {topic ? (
              <div className="mt-3">
                <p className="text-sm font-semibold text-accent">{topic.question}</p>
                <p className="mt-2 text-sm leading-relaxed text-doux">{topic.answer}</p>
                <div className="mt-4 flex flex-wrap gap-2">
                  {topic.button && (
                    <PillButton tone="accent" onClick={() => topic.button && act(topic.button.command)}>
                      {topic.button.label}
                    </PillButton>
                  )}
                  <PillButton onClick={() => setTopicId(null)}>
                    <ArrowLeft className="size-3.5" aria-hidden="true" />
                    {assistant.back}
                  </PillButton>
                </div>
              </div>
            ) : (
              <>
                <p className="mt-1 text-[0.8125rem] text-doux">{assistant.hello}</p>
                <div className="mt-3 flex flex-col gap-2">
                  {assistantTopics.map((item) => (
                    <button
                      key={item.id}
                      type="button"
                      onClick={() => setTopicId(item.id)}
                      className="rounded-xl bg-tuile px-3.5 py-2.5 text-left text-[0.8125rem] font-medium transition-colors hover:bg-accent/12 hover:text-accent"
                    >
                      {item.question}
                    </button>
                  ))}
                  <PillButton tone="accent" onClick={() => act({ type: "view", view: "assistant" })} className="mt-1 justify-center">
                    {assistant.ask}
                  </PillButton>
                </div>
              </>
            )}
          </motion.div>
        )}
      </AnimatePresence>
      <button
        ref={bubble}
        type="button"
        onClick={() => setAssistantOpen(!assistantOpen)}
        aria-label={mascot.label}
        aria-expanded={assistantOpen}
        className="relative grid size-15 place-items-center rounded-full border-2 border-accent bg-fond transition-transform duration-200 ease-sortie hover:scale-105 active:scale-95"
      >
        {/* L'ombre est fixe, seule son opacité respire : pas de repeinture à chaque image. */}
        <span
          aria-hidden="true"
          className={cn("anime-respire absolute -inset-0.5 rounded-full shadow-[0_0_26px_3px_rgb(227_183_92/0.5)]", !awake && "en-pause")}
        />
        <MascotFace awake={awake} />
      </button>
    </div>
  );
}
