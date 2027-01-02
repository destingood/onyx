import { HeartPulse } from "lucide-react";
import { type ReactNode, useCallback, useEffect, useMemo, useRef, useState } from "react";
import { isNativeView } from "@/config/navigation";
import type { AppCommand, CommandButton, GameSession, PlanAction, ToggleItem, ViewContent, ViewId } from "@/data/types";
import { ask, onHost, tell } from "@/lib/host";
import { t } from "@/lib/langue";
import { AppContext, type AppState, type Health, type Progress, type SearchTool } from "./appContext";
import { useNotice } from "./useNotice";
import { useOverlay } from "@/hooks/useOverlay";

interface Pro {
  permis: boolean;
  proposee: boolean;
  formule: string;
}
interface Ready {
  vue: ViewId;
  pro: Pro;
  modeJeu: boolean;
  outils: SearchTool[];
}
interface Home {
  note: number | null;
  graves: number | null;
  quand: string;
  dernierLot: number;
  bascules: ToggleItem[];
  pro: Pro;
  modeJeu: boolean;
  niveau: Progress | null;
}
interface Plan {
  etapes: PlanAction[];
  actifs: number | null;
  total: number | null;
}
interface Game {
  jeu: string;
  quand: string;
  bilan: string;
  comparaison: string | null;
  sens: number;
  image: string | null;
  rejouable: boolean;
}

/** Sous cette largeur, une page d'ONYX n'a pas la place à côté du menu ouvert : il se replie. */
const NARROW = 1240;

/** Commandes communes aux deux fournisseurs, dites dans les mots d'ONYX. */
const hostCommands: Partial<Record<AppCommand["type"], string>> = {
  revertAll: "tout-retablir",
  toggleGameMode: "mode-jeu",
  openPro: "offre",
  play: "rejouer",
};

function toSession(game: Game): GameSession {
  return {
    title: game.jeu,
    subtitle: game.quand,
    text: game.bilan,
    note: game.comparaison ?? undefined,
    trend: game.sens,
    posterUrl: game.image ?? undefined,
    button: game.rejouable
      ? { label: t("Rejouer"), command: { type: "play" } }
      : { label: t("Voir mes jeux"), command: { type: "view", view: "jeux" } },
  };
}

export function HostProvider({ children }: { children: ReactNode }) {
  const [view, setView] = useState<ViewId>("accueil");
  const [contents, setContents] = useState<Partial<Record<ViewId, ViewContent>>>({});
  const [failure, setFailure] = useState<string | null>(null);
  const [home, setHome] = useState<Home>();
  const [plan, setPlan] = useState<Plan>();
  const [game, setGame] = useState<Game | null>();
  const [pro, setProState] = useState<Pro>();
  const [gameMode, setGameMode] = useState(false);
  const [tools, setTools] = useState<SearchTool[]>([]);
  const [busy, setBusy] = useState<string | null>(null);
  const [toggles, setToggles] = useState<Record<string, boolean | null | undefined>>({});
  const [pending, setPending] = useState<ReadonlySet<string>>(new Set());
  const [collapsed, setCollapsed] = useState(false);
  const [narrow, setNarrow] = useState(window.innerWidth < NARROW);
  const [paletteOpen, setPaletteOpen] = useState(false);
  const [assistantOpen, setAssistantOpen] = useState(false);
  const { notice, notify } = useNotice();
  const current = useRef<ViewId>("accueil");
  const opening = useRef(0);
  const native = isNativeView(view);

  const keepToggles = useCallback((items: ToggleItem[]) => {
    setToggles((known) => ({ ...known, ...Object.fromEntries(items.map((i) => [i.id, i.on])) }));
  }, []);

  const load = useCallback(
    (target: ViewId) => {
      // Le Copilote lit ce qu'il lui faut lui-même.
      if (isNativeView(target) || target === "assistant") return;
      // Une réponse arrivée après un changement de page garde son contenu, sans toucher à l'écran.
      const fail = (error: Error) => {
        if (current.current === target) setFailure(error.message);
      };
      setFailure(null);
      if (target !== "accueil") {
        ask<ViewContent>("vue", { nom: target }).then((content) => {
          setContents((known) => ({ ...known, [target]: content }));
          keepToggles(content.sections.flatMap((s) => (s.kind === "toggles" ? s.items : [])));
        }, fail);
        return;
      }
      ask<Home>("accueil").then((data) => {
        setHome(data);
        setProState(data.pro);
        setGameMode(data.modeJeu);
        keepToggles(data.bascules);
      }, fail);
      ask<Plan>("plan").then(setPlan, fail);
      ask<Game | null>("partie").then(setGame, fail);
    },
    [keepToggles],
  );

  const show = useCallback(
    (target: ViewId) => {
      current.current = target;
      setView(target);
      load(target);
    },
    [load],
  );

  const open = useCallback(
    (target: ViewId) => {
      if (isNativeView(target)) {
        opening.current++;
        ask("page", { nom: target })
          .catch((e: Error) => notify(e.message))
          .finally(() => opening.current--);
      } else tell("web");
      show(target);
    },
    [show, notify],
  );

  useEffect(() => {
    const stop = onHost((evt, data) => {
      switch (evt) {
        case "change":
          load(current.current);
          break;
        case "vue":
          // Pendant une ouverture demandée d'ici, l'écho peut arriver après un autre clic : le dernier clic gagne.
          if (opening.current === 0 && data !== current.current) show(data as ViewId);
          break;
        case "travail":
          setBusy(data as string | null);
          break;
        case "notice":
          notify(data as string);
          break;
        case "mode-jeu":
          setGameMode(data as boolean);
          break;
        case "palette":
          setPaletteOpen((v) => data === true || !v); // true : ONYX vient de passer devant, la palette s'ouvre toujours
          break;
        case "rail":
          setCollapsed((v) => !v);
          break;
      }
    });
    ask<Ready>("pret").then(
      (ready) => {
        setProState(ready.pro);
        setGameMode(ready.modeJeu);
        setTools(ready.outils);
        open(ready.vue);
      },
      (error: Error) => setFailure(error.message),
    );
    return stop;
  }, [load, show, open, notify]);

  // La recherche s'ouvre par-dessus une page d'ONYX : la fenêtre la cache le temps du choix.
  const couvert = useOverlay() !== null;
  useEffect(() => tell("voile", { on: paletteOpen || couvert }), [paletteOpen, couvert]);

  useEffect(() => {
    const onResize = () => setNarrow(window.innerWidth < NARROW);
    const onKey = (e: KeyboardEvent) => {
      if (e.key === "F11") tell("action", { nom: "console" });
      else if (e.ctrlKey && e.key.toLowerCase() === "b") setCollapsed((v) => !v);
      else return;
      e.preventDefault();
    };
    window.addEventListener("resize", onResize);
    window.addEventListener("keydown", onKey);
    return () => {
      window.removeEventListener("resize", onResize);
      window.removeEventListener("keydown", onKey);
    };
  }, []);

  const steps = plan?.etapes;
  const run = useCallback(
    (command: AppCommand) => {
      const send = (cmd: "action" | "outil", nom: string) => ask(cmd, { nom }).catch((e: Error) => notify(e.message));
      switch (command.type) {
        case "view":
          open(command.view);
          break;
        case "host":
          if (command.cmd === "page") open(command.nom as ViewId);
          else void send(command.cmd, command.nom);
          break;
        case "applyNext": {
          const next = steps?.[0]?.command;
          if (next) run(next);
          else if (!steps) open("accueil");
          else notify(t("Rien d'autre à conseiller pour ce PC aujourd'hui."));
          break;
        }
        case "openPalette":
          setPaletteOpen(true);
          break;
        case "openAssistant":
          open("assistant");
          break;
        case "notice":
          notify(command.text);
          break;
        default: {
          const action = hostCommands[command.type];
          if (action) void send("action", action);
        }
      }
    },
    [open, notify, steps],
  );

  const setToggle = useCallback(
    (item: ToggleItem, value: boolean) => {
      setPending((ids) => new Set(ids).add(item.id));
      ask<{ on: boolean | null }>("bascule", { nom: item.id, on: value })
        .then(
          ({ on }) => setToggles((known) => ({ ...known, [item.id]: on })),
          (e: Error) => notify(e.message),
        )
        .finally(() => setPending((ids) => new Set([...ids].filter((id) => id !== item.id))));
    },
    [notify],
  );

  const health = useMemo<Health | undefined>(() => {
    if (!home) return undefined;
    return {
      score: home.note,
      line: plan?.actifs != null && plan.total != null ? t("{0} réglages en place sur {1}", plan.actifs, plan.total) : t("Réglages en place : lecture…"),
      hint: home.quand,
      button: {
        label: home.note === null ? t("Vérifier mon PC") : t("Refaire le point"),
        icon: HeartPulse,
        command: { type: "host", cmd: "outil", nom: "sante" },
      },
    };
  }, [home, plan]);

  const revert: CommandButton | null = home?.dernierLot
    ? { label: t("Annuler le dernier lot"), command: { type: "host", cmd: "action", nom: "dernier-lot" } }
    : null;

  const value: AppState = {
    demo: false,
    view,
    native,
    content: contents[view],
    failure,
    active: true,
    gameMode,
    isPro: pro?.permis ?? true,
    proOffered: pro?.proposee ?? false,
    planName: pro?.formule ?? "",
    health,
    steps,
    revert,
    applyAction: (id) => {
      const command = steps?.find((s) => s.id === id)?.command;
      if (command) run(command);
    },
    inGameToggles: home?.bascules,
    session: game && toSession(game),
    progress: home?.niveau ?? null,
    tools,
    toggles,
    pending,
    setToggle,
    busy,
    collapsed: collapsed || (native && narrow),
    collapseForced: native && narrow,
    setCollapsed,
    paletteOpen,
    setPaletteOpen,
    retry: () => load(view),
    proOpen: false,
    setProOpen: () => run({ type: "openPro" }),
    setPro: () => undefined,
    assistantOpen,
    setAssistantOpen,
    notice,
    notify,
    run,
  };

  return <AppContext.Provider value={value}>{children}</AppContext.Provider>;
}
