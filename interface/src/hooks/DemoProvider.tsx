import { Power } from "lucide-react";
import { type ReactNode, useCallback, useMemo, useState } from "react";
import { health, inGameToggles, plan, planActions, pro as proText, resume, user, views } from "@/data/mockData";
import type { AppCommand, ToggleItem, ViewId } from "@/data/types";
import { t } from "@/lib/langue";
import { AppContext, type AppState } from "./appContext";
import { useNotice } from "./useNotice";

const nothing: ReadonlySet<string> = new Set();

function initialToggles(): Record<string, boolean> {
  const items = [
    ...inGameToggles,
    ...Object.values(views).flatMap((v) => v.sections.flatMap((s) => (s.kind === "toggles" ? s.items : []))),
  ];
  return Object.fromEntries(items.map((i) => [i.id, Boolean(i.defaultOn)]));
}

/** Démonstration hors d'ONYX : rien n'est lu ni modifié. */
export function DemoProvider({ children }: { children: ReactNode }) {
  const [view, setView] = useState<ViewId>("accueil");
  const [active, setActive] = useState(true);
  const [gameMode, setGameMode] = useState(false);
  const [isPro, setIsPro] = useState(false);
  const [applied, setApplied] = useState<readonly string[]>([]);
  const [toggles, setToggles] = useState(initialToggles);
  const [paletteOpen, setPaletteOpen] = useState(false);
  const [proOpen, setProOpen] = useState(false);
  const [assistantOpen, setAssistantOpen] = useState(false);
  const [collapsed, setCollapsed] = useState(false);
  const { notice, notify } = useNotice();

  const remaining = useMemo(() => planActions.filter((a) => !applied.includes(a.id)), [applied]);
  const score = useMemo(
    () => Math.min(100, health.baseScore + planActions.reduce((sum, a) => sum + (applied.includes(a.id) ? (a.points ?? 0) : 0), 0)),
    [applied],
  );

  const applyAction = useCallback(
    (id: string) => {
      const action = remaining.find((a) => a.id === id);
      if (!action) return;
      setApplied((list) => (list.includes(id) ? list : [...list, id]));
      notify(plan.applied(action.title, action.points ?? 0));
    },
    [remaining, notify],
  );

  const setPro = useCallback(
    (value: boolean) => {
      setIsPro(value);
      if (!value) {
        // Une fonction Pro ne reste pas affichée « active » une fois l'offre quittée.
        setToggles((t) => {
          const next = { ...t };
          for (const v of Object.values(views))
            for (const s of v.sections) if (s.kind === "toggles") for (const i of s.items) if (i.pro) next[i.id] = false;
          return next;
        });
      }
      notify(value ? proText.activated : proText.deactivated);
    },
    [notify],
  );

  const setToggle = useCallback(
    (item: ToggleItem, value: boolean) => {
      if (item.pro && !isPro) setProOpen(true);
      else setToggles((t) => ({ ...t, [item.id]: value }));
    },
    [isPro],
  );

  const run = useCallback(
    (command: AppCommand) => {
      switch (command.type) {
        case "view":
          setView(command.view);
          break;
        case "applyNext": {
          const next = remaining[0];
          if (next) applyAction(next.id);
          else notify(plan.allDone);
          break;
        }
        case "revertAll":
          notify(applied.length > 0 ? plan.reverted : plan.nothingToRevert);
          setApplied([]);
          break;
        case "toggleActive":
          setActive((v) => !v);
          break;
        case "toggleGameMode":
          setGameMode((v) => !v);
          break;
        case "openPro":
          setProOpen(true);
          break;
        case "openPalette":
          setPaletteOpen(true);
          break;
        case "openAssistant":
          setAssistantOpen(true);
          break;
        case "play":
          notify(resume.launched);
          break;
        case "host":
          notify(t("Démonstration : rien n'est lancé."));
          break;
        case "notice":
          notify(command.text);
          break;
      }
    },
    [remaining, applied, applyAction, notify],
  );

  const value: AppState = {
    demo: true,
    view,
    native: false,
    content: views[view],
    failure: null,
    active,
    gameMode,
    isPro,
    proOffered: !isPro,
    planName: isPro ? user.proPlan : user.freePlan,
    health: {
      score,
      line: health.activeLabel(health.baseActive + applied.length),
      hint: health.activeHint,
      button: { label: active ? health.buttonOn : health.buttonOff, icon: Power, command: { type: "toggleActive" }, pressed: active },
    },
    steps: remaining,
    revert: applied.length > 0 ? { label: plan.revert, command: { type: "revertAll" } } : null,
    applyAction,
    inGameToggles,
    session: resume,
    progress: null,
    tools: [],
    toggles,
    pending: nothing,
    setToggle,
    busy: null,
    collapsed,
    collapseForced: false,
    setCollapsed,
    retry: () => undefined,
    paletteOpen,
    setPaletteOpen,
    proOpen,
    setProOpen,
    setPro,
    assistantOpen,
    setAssistantOpen,
    notice,
    notify,
    run,
  };

  return <AppContext.Provider value={value}>{children}</AppContext.Provider>;
}
