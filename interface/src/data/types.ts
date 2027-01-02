import type { LucideIcon } from "lucide-react";

export type ViewId =
  | "accueil"
  | "optimiser"
  | "sante"
  | "stockage"
  | "examens"
  | "jeux"
  | "en-jeu"
  | "visee"
  | "match"
  | "performances"
  | "materiel"
  | "bons-plans"
  | "outils"
  | "assistant"
  | "collection"
  | "compte"
  // Pages d'ONYX sans entrée dans le menu, ouvertes depuis une autre.
  | "reglages"
  | "controle"
  | "labo"
  | "disques"
  | "actus"
  | "tous-outils"
  | "releves"
  | "bibliotheque"
  | "maj";

/** Tout ce qu'un bouton, la palette ou l'assistant peut déclencher. */
export type AppCommand =
  | { type: "view"; view: ViewId }
  | { type: "applyNext" }
  | { type: "revertAll" }
  | { type: "toggleActive" }
  | { type: "toggleGameMode" }
  | { type: "openPro" }
  | { type: "openPalette" }
  | { type: "openAssistant" }
  | { type: "play" }
  | { type: "notice"; text: string }
  /** Demande envoyée telle quelle à ONYX. */
  | { type: "host"; cmd: "action" | "outil" | "page"; nom: string };

export interface CommandButton {
  label: string;
  command: AppCommand;
}

export interface PlanAction {
  id: string;
  title: string;
  description: string;
  /** Ce qu'il reste à faire, dit par ONYX. */
  gain?: string;
  /** Démonstration : points de la note de santé, jamais des FPS. */
  points?: number;
  buttonLabel: string;
  command?: AppCommand;
}

export interface ToggleItem {
  id: string;
  label: string;
  description?: string;
  icon?: LucideIcon;
  /** Démonstration : état de départ. */
  defaultOn?: boolean;
  /** ONYX : état relu sur le PC, null s'il n'a pas pu l'être. */
  on?: boolean | null;
  pro?: boolean;
}

export interface MediaSource {
  /** Vidéo WebM ou MP4, sans son. Vide : le visuel animé prend le relais. */
  videoUrl?: string;
  posterUrl?: string;
}

export interface GameSession extends MediaSource {
  title: string;
  subtitle: string;
  metrics?: { value: string; label: string }[];
  /** Résumé écrit par ONYX, et sa comparaison avec les parties d'avant (-1 plus bas, 1 plus haut). */
  text?: string;
  note?: string;
  trend?: number;
  button: CommandButton;
}

export type TelemetryKey = "cpu" | "gpu" | "ram" | "ping" | "temp";

export interface TelemetryCard {
  key: TelemetryKey;
  label: string;
  unit: string;
  detail?: string;
  /** Haut de l'échelle : fixe, pour qu'un petit écart ne ressemble pas à un pic. */
  max: number;
  icon: LucideIcon;
}

export interface Disque {
  nom: string;
  /** null : Windows ne dit pas ce que c'est. */
  type: string | null;
  systeme: boolean;
  occupe: number;
  ton: "ok" | "alerte" | "erreur";
  valeur: number;
  unite: string;
  total: string;
}

export type ViewSection =
  | { kind: "disques"; items: Disque[] }
  | { kind: "stats"; items: { label: string; value: string; hint: string }[] }
  | { kind: "toggles"; title: string; items: ToggleItem[] }
  | {
      kind: "rows";
      title: string;
      items: { id: string; title: string; description: string; meta?: string | null; pro?: boolean; button?: CommandButton | null }[];
    }
  | { kind: "telemetry"; title: string };

export interface ViewContent {
  title: string;
  subtitle: string;
  sections: ViewSection[];
}

export interface AssistantTopic {
  id: string;
  question: string;
  answer: string;
  button?: CommandButton;
}

/* ---------- Mon PC (src/MonPc.cs) ---------- */

/** pièce, coin bas (x, y, z), coin haut, clarté, ventilateurs, matière, lumineuse. */
export type PcBoite = [number, number, number, number, number, number, number, number, number, number, number];

export interface PcScene {
  portable: boolean;
  onglets: { id: string; nom: string }[];
  pieces: { cle: string; onglet: string; titre: string }[];
  boites: PcBoite[];
  refroidissements: Record<"ventirad" | "watercooling", PcBoite[]>;
  conseils: { id: string; titre: string; detail: string; bouton: CommandButton | null }[];
}

export interface PcFiche {
  id: string;
  titre: string;
  nom: string | null;
  /** Valeur principale déjà écrite ; null : ce PC ne la donne pas. */
  grand: string | null;
  unite: string | null;
  second: string | null;
  courbe: string | null;
  point: number | null;
  max: number | null;
  lignes: [string, string][];
}

export interface PcReleve {
  fiches: PcFiche[];
  /** Par pièce : 0 normal, 1 à surveiller, 2 trop haut, null inconnu. */
  etats: Record<string, number | null>;
  etiquettes: { piece: string; onglet: string; titre: string; valeur: string; niveau: number | null }[];
}
