import {
  Activity,
  Bot,
  Crosshair,
  Eraser,
  FlaskConical,
  Gamepad2,
  Gauge,
  HardDrive,
  HeartPulse,
  House,
  LayoutGrid,
  Library,
  DownloadCloud,
  ListChecks,
  type LucideIcon,
  MonitorCog,
  Newspaper,
  Rocket,
  ShieldCheck,
  SlidersHorizontal,
  Stethoscope,
  Swords,
  Tag,
  Trophy,
  Wrench,
} from "lucide-react";
import type { ViewId } from "@/data/types";
import { t } from "@/lib/langue";

export interface NavItem {
  id: ViewId;
  label: string;
  icon: LucideIcon;
}

export interface NavGroup {
  /** Vide : pas d'intertitre. */
  title: string;
  items: NavItem[];
}

export const navGroups: NavGroup[] = [
  { title: "", items: [{ id: "accueil", label: t("Accueil"), icon: House }] },
  {
    title: t("Optimiser"),
    items: [
      { id: "optimiser", label: t("Optimiser Windows"), icon: Rocket },
      { id: "sante", label: t("Santé & entretien"), icon: HeartPulse },
      { id: "stockage", label: t("Nettoyage & disques"), icon: HardDrive },
    ],
  },
  {
    title: t("Jouer"),
    items: [
      { id: "jeux", label: t("Mes jeux"), icon: Gamepad2 },
      { id: "en-jeu", label: t("En jeu"), icon: Swords },
      { id: "match", label: t("Prêt pour le match"), icon: ShieldCheck },
    ],
  },
  {
    title: t("Mesurer"),
    items: [
      { id: "examens", label: t("Examens"), icon: Stethoscope },
      { id: "performances", label: t("Performances"), icon: Gauge },
      { id: "materiel", label: t("Matériel en direct"), icon: MonitorCog },
    ],
  },
  {
    title: t("Explorer"),
    items: [
      { id: "bons-plans", label: t("Bons plans"), icon: Tag },
      { id: "actus", label: t("Actus"), icon: Newspaper },
      { id: "outils", label: t("Outils avancés"), icon: Wrench },
    ],
  },
];

export const navFooter: NavItem[] = [
  { id: "assistant", label: t("Assistant / Guide"), icon: Bot },
  { id: "collection", label: t("Collection"), icon: Trophy },
];

export const allNavItems: NavItem[] = [...navGroups.flatMap((g) => g.items), ...navFooter];

/** Pages d'ONYX dessinées par l'application elle-même, posées à la place du contenu. */
const nativeViews: ReadonlySet<ViewId> = new Set<ViewId>([
  "reglages", "bibliotheque", "controle", "labo", "collection", "assistant", "releves", "disques", "tous-outils",
]);
export const isNativeView = (view: ViewId) => nativeViews.has(view);

/** Page du menu à laquelle se rattache une page qui n'y figure pas. */
export const parentView: Partial<Record<ViewId, ViewId>> = {
  reglages: "optimiser",
  controle: "sante",
  labo: "performances",
  disques: "stockage",
  releves: "materiel",
  bibliotheque: "jeux",
  visee: "en-jeu",
  "tous-outils": "outils",
};

/** Pages hors du menu, atteintes par la recherche rapide ou depuis une autre page. */
export const extraPages: NavItem[] = [
  { id: "visee", label: t("Entraînement visée"), icon: Crosshair },
  { id: "reglages", label: t("Tous les réglages"), icon: SlidersHorizontal },
  { id: "controle", label: t("Contrôle complet"), icon: ListChecks },
  { id: "disques", label: t("Centre de nettoyage"), icon: Eraser },
  { id: "labo", label: t("Laboratoire"), icon: FlaskConical },
  { id: "releves", label: t("Courbes et mémoire automatique"), icon: Activity },
  { id: "bibliotheque", label: t("Bibliothèque complète"), icon: Library },
  { id: "tous-outils", label: t("Tous les outils"), icon: LayoutGrid },
  { id: "maj", label: t("Mises à jour"), icon: DownloadCloud },
];

export const viewLabel = (view: ViewId) => [...allNavItems, ...extraPages].find((i) => i.id === view)?.label ?? "";
