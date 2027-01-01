import { AnimatePresence, MotionConfig, motion } from "framer-motion";
import { lazy, type ReactNode, Suspense, useEffect, useRef } from "react";
import { CommandPalette } from "@/components/layout/CommandPalette";
import { Mascot } from "@/components/layout/Mascot";
import { NativeZone } from "@/components/layout/NativeZone";
import { NoticeBar } from "@/components/layout/NoticeBar";
import { ProDialog } from "@/components/layout/ProDialog";
import { Sidebar } from "@/components/layout/Sidebar";
import { Topbar } from "@/components/layout/Topbar";
import { UpdateToast } from "@/components/layout/UpdateToast";
import type { ViewContent, ViewId } from "@/data/types";
import { useAppState } from "@/hooks/useAppState";
import { TelemetryProvider } from "@/hooks/useLiveTelemetry";
import { cn } from "@/lib/cn";
import { inOnyx } from "@/lib/host";
import { HomeView } from "@/views/HomeView";
import { ActusView } from "@/views/ActusView";
import { BonsPlansView } from "@/views/BonsPlansView";
import { EntretienView } from "@/views/EntretienView";
import { ExamensView } from "@/views/ExamensView";
import { JeuxView } from "@/views/JeuxView";
import { MaterielView } from "@/views/MaterielView";
import { OptimiserView } from "@/views/OptimiserView";
import { SectionView } from "@/views/SectionView";
import { StockageView } from "@/views/StockageView";

/** Chargé seul : la démonstration n'entre jamais dans la fenêtre d'ONYX. */
const Provider = inOnyx
  ? lazy(() => import("@/hooks/HostProvider").then((m) => ({ default: m.HostProvider })))
  : lazy(() => import("@/hooks/DemoProvider").then((m) => ({ default: m.DemoProvider })));

function Halos({ active }: { active: boolean }) {
  return (
    <div aria-hidden="true" className="pointer-events-none absolute inset-0 overflow-hidden">
      <div className="absolute -top-72 -left-40 size-[720px] rounded-full bg-[radial-gradient(closest-side,rgb(227_183_92/0.11),transparent)]" />
      <div
        className={cn(
          "absolute top-52 left-[10%] size-[640px] rounded-full bg-[radial-gradient(closest-side,rgb(227_183_92/0.11),transparent)] transition-opacity duration-700",
          active ? "opacity-100" : "opacity-0",
        )}
      />
    </div>
  );
}

/** Pages dessinées une par une ; les autres suivent les blocs de SectionView. */
const dediees: Partial<Record<ViewId, (props: { content: ViewContent | undefined }) => ReactNode>> = {
  optimiser: OptimiserView,
  sante: EntretienView,
  examens: ExamensView,
  jeux: JeuxView,
  materiel: MaterielView,
  stockage: StockageView,
  "bons-plans": BonsPlansView,
  actus: ActusView,
};

/* La marge de droite laisse sa colonne à la bulle de l'assistant : elle ne couvre ni carte ni bouton. */
function Content() {
  const { view, content, failure } = useAppState();
  const Dediee = dediees[view];
  const scroller = useRef<HTMLElement>(null);

  useEffect(() => {
    scroller.current?.scrollTo({ top: 0 });
  }, [view]);

  return (
    <main ref={scroller} className="@container relative min-h-0 flex-1 overflow-y-auto px-7 pt-2 pb-28 min-[1240px]:pr-[5.5rem]">
      <AnimatePresence mode="wait" initial={false}>
        <motion.div key={view} exit={{ opacity: 0, y: -6 }} transition={{ duration: 0.14 }}>
          {view === "accueil" ? (
            <HomeView />
          ) : Dediee ? (
            <Dediee content={content} />
          ) : (
            <SectionView view={view} content={content} failure={failure} />
          )}
        </motion.div>
      </AnimatePresence>
    </main>
  );
}

function LiveTelemetry({ children }: { children: ReactNode }) {
  const { native } = useAppState();
  return (
    <TelemetryProvider host={inOnyx} paused={native}>
      {children}
    </TelemetryProvider>
  );
}

function Shell() {
  const { view, native, active, demo } = useAppState();
  return (
    <div className="flex h-screen w-screen overflow-hidden bg-fond text-texte">
      <Sidebar />
      <div className="relative flex min-w-0 flex-1 flex-col">
        <Halos active={active} />
        <Topbar />
        {native ? <NativeZone view={view} /> : <Content />}
        <NoticeBar />
        {!native && (
          <>
            <UpdateToast />
            <Mascot />
          </>
        )}
      </div>
      <CommandPalette />
      {demo && <ProDialog />}
    </div>
  );
}

export function App() {
  return (
    <MotionConfig reducedMotion="user">
      <Suspense fallback={null}>
        <Provider>
          <LiveTelemetry>
            <Shell />
          </LiveTelemetry>
        </Provider>
      </Suspense>
    </MotionConfig>
  );
}
