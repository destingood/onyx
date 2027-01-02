import { AnimatePresence, MotionConfig, motion } from "framer-motion";
import { lazy, type ReactNode, Suspense, useEffect, useRef } from "react";
import { CommandPalette } from "@/components/layout/CommandPalette";
import { NativeZone } from "@/components/layout/NativeZone";
import { NoticeBar } from "@/components/layout/NoticeBar";
import { ProDialog } from "@/components/layout/ProDialog";
import { Sidebar } from "@/components/layout/Sidebar";
import { Topbar } from "@/components/layout/Topbar";
import { UpdateToast } from "@/components/layout/UpdateToast";
import { OnyxMascotCompanion } from "@/components/mascot/OnyxMascotCompanion";
import { OnyxMascotLogo } from "@/components/brand/OnyxMascotLogo";
import { QuoiDeNeufDialog } from "@/components/updates/QuoiDeNeufDialog";
import { mascot } from "@/data/mockData";
import type { ViewContent, ViewId } from "@/data/types";
import { useAppState } from "@/hooks/useAppState";
import { TelemetryProvider } from "@/hooks/useLiveTelemetry";
import { useMascotSources } from "@/hooks/useMascotSources";
import { useOverlay } from "@/hooks/useOverlay";
import { cn } from "@/lib/cn";
import { inOnyx } from "@/lib/host";
import { HomeView } from "@/views/HomeView";
import { ActusView } from "@/views/ActusView";
import { BonsPlansView } from "@/views/BonsPlansView";
import { EnJeuView } from "@/views/EnJeuView";
import { EntretienView } from "@/views/EntretienView";
import { ExamensView } from "@/views/ExamensView";
import { JeuxView } from "@/views/JeuxView";
import { MaterielView } from "@/views/MaterielView";
import { MajView } from "@/views/MajView";
import { OptimiserView } from "@/views/OptimiserView";
import { SectionView } from "@/views/SectionView";
import { StockageView } from "@/views/StockageView";

/** Chargé seul : la démonstration n'entre jamais dans la fenêtre d'ONYX. */
const Provider = inOnyx
  ? lazy(() => import("@/hooks/HostProvider").then((m) => ({ default: m.HostProvider })))
  : lazy(() => import("@/hooks/DemoProvider").then((m) => ({ default: m.DemoProvider })));

/** L'arène, son moteur et sa base pèsent lourd : chargés à la première visite. Elle prend toute la largeur, sans menu d'ONYX ni mascotte. */
const ViseeView = lazy(() => import("@/views/ViseeView"));

/** Copilote : son fil, ses outils et sa mémoire arrivent après la page. */
const CopiloteView = lazy(() => import("@/views/CopiloteView"));
const SourcesCopilote = lazy(() => import("@/components/copilot/SourcesCopilote"));

/** Mise à jour, animation de démarrage et « Première mission » : chargées après la page. */
const DropHost = lazy(() => import("@/components/installer/DropHost"));

/** Faux à la construction : ni le panneau ni le simulateur n'entrent dans la page livrée. */
const DevPanel = __DEV_SIMULATOR__ && !inOnyx ? lazy(() => import("@/components/dev/DevPanel")) : null;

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
  "en-jeu": EnJeuView,
  maj: MajView,
};

/* La marge de droite laisse sa colonne à la bulle de l'assistant : elle ne couvre ni carte ni bouton. */
function Content() {
  const { view, content, failure } = useAppState();
  const Dediee = dediees[view];
  const copilote = view === "assistant";
  const scroller = useRef<HTMLElement>(null);

  useEffect(() => {
    scroller.current?.scrollTo({ top: 0 });
  }, [view]);

  return (
    <main ref={scroller} className={cn("@container relative min-h-0 flex-1 overflow-y-auto px-7 pt-2 pb-28 min-[1240px]:pr-[5.5rem]", copilote && "min-[1240px]:pb-6")}>
      <AnimatePresence mode="wait" initial={false}>
        <motion.div key={view} className={copilote ? "h-full" : undefined} exit={{ opacity: 0, y: -6 }} transition={{ duration: 0.14 }}>
          {view === "accueil" ? (
            <HomeView />
          ) : copilote ? (
            <Suspense fallback={null}>
              <CopiloteView />
            </Suspense>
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
  const { native, view } = useAppState();
  return (
    <TelemetryProvider host={inOnyx} paused={native || view === "visee"}>
      {children}
    </TelemetryProvider>
  );
}

function Shell() {
  const { view, native, active, demo } = useAppState();
  const visee = view === "visee";
  const overlay = useOverlay();
  useMascotSources();
  return (
    <div className="flex h-screen w-screen overflow-hidden bg-fond text-texte">
      {/* `inert` : sous un écran de version, le clavier et les clics ne touchent pas la page. */}
      <div inert={overlay !== null} className="contents">
        {!visee && <Sidebar />}
      </div>
      <div inert={overlay !== null} className="relative flex min-w-0 flex-1 flex-col">
        {!visee && <Halos active={active} />}
        <Topbar />
        {visee ? (
          <Suspense fallback={null}>
            <ViseeView />
          </Suspense>
        ) : native ? (
          <NativeZone view={view} />
        ) : (
          <Content />
        )}
        <NoticeBar />
        <Suspense fallback={null}>
          <SourcesCopilote />
        </Suspense>
        {!native && !visee && !overlay && (
          <>
            <UpdateToast />
            <OnyxMascotCompanion lottieData={mascot.lottieData} glbUrl={mascot.glbUrl} />
          </>
        )}
      </div>
      <CommandPalette />
      <QuoiDeNeufDialog />
      <Suspense fallback={null}>
        <DropHost />
      </Suspense>
      {DevPanel && (
        <Suspense fallback={null}>
          <DevPanel />
        </Suspense>
      )}
      {demo && <ProDialog />}
    </div>
  );
}

export function App() {
  return (
    <MotionConfig reducedMotion="user">
      <Suspense
        fallback={
          <div className="grid h-screen w-screen place-items-center bg-fond">
            <OnyxMascotLogo variant="splash" />
          </div>
        }
      >
        <Provider>
          <LiveTelemetry>
            <Shell />
          </LiveTelemetry>
        </Provider>
      </Suspense>
    </MotionConfig>
  );
}
