import type { LucideIcon } from "lucide-react";
import { createContext } from "react";
import type { AppCommand, CommandButton, GameSession, PlanAction, ToggleItem, ViewContent, ViewId } from "@/data/types";

export interface Notice {
  id: number;
  text: string;
}

export interface Health {
  /** null : aucun bilan encore fait. */
  score: number | null;
  line: string;
  hint: string;
  button: CommandButton & { icon: LucideIcon; pressed?: boolean };
}

export interface Progress {
  numero: number;
  rang: string;
  xp: number;
  taille: number;
  serie: number;
  defis: { titre: string; detail: string; fait: number; but: number; xp: number }[];
}

export interface SearchTool {
  id: string;
  nom: string;
  aide: string;
  mots: string;
  bascule: boolean;
}

/** Même forme pour ONYX (HostProvider) et pour la démonstration (DemoProvider) : les composants ne voient pas la différence. */
export interface AppState {
  demo: boolean;
  view: ViewId;
  /** La page affichée est dessinée par ONYX, par-dessus celle-ci. */
  native: boolean;
  /** Contenu de la page en cours ; undefined tant qu'il se lit. */
  content: ViewContent | undefined;
  /** La lecture a échoué : ce qu'ONYX en dit. */
  failure: string | null;
  retry: () => void;
  active: boolean;
  gameMode: boolean;
  isPro: boolean;
  /** Montrer l'offre Pro : jamais quand la vente est fermée. */
  proOffered: boolean;
  planName: string;
  health: Health | undefined;
  steps: PlanAction[] | undefined;
  revert: CommandButton | null;
  applyAction: (id: string) => void;
  inGameToggles: ToggleItem[] | undefined;
  /** null : aucune partie enregistrée. */
  session: GameSession | null | undefined;
  progress: Progress | null;
  tools: SearchTool[];
  toggles: Record<string, boolean | null | undefined>;
  pending: ReadonlySet<string>;
  setToggle: (item: ToggleItem, value: boolean) => void;
  /** Version prête à installer. */
  update: string | null;
  /** Travail en cours dans ONYX. */
  busy: string | null;
  collapsed: boolean;
  /** Menu replié faute de place : le bouton n'y changerait rien. */
  collapseForced: boolean;
  setCollapsed: (value: boolean) => void;
  paletteOpen: boolean;
  setPaletteOpen: (value: boolean) => void;
  proOpen: boolean;
  setProOpen: (value: boolean) => void;
  setPro: (value: boolean) => void;
  assistantOpen: boolean;
  setAssistantOpen: (value: boolean) => void;
  notice: Notice | null;
  notify: (text: string) => void;
  run: (command: AppCommand) => void;
}

/**
 * Séparé de useAppState.ts et sans import de mockData : sinon, modifier mockData.ts pendant « npm run dev »
 * recréerait le contexte et la page perdrait son fournisseur.
 */
export const AppContext = createContext<AppState | null>(null);
