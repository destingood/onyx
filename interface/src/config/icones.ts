import { AppWindow, ChartNoAxesColumn, Crosshair, FlaskConical, Gauge, type LucideIcon, MessageCircle, Palette, Power, RefreshCw, SlidersHorizontal, Sparkles, Wifi } from "lucide-react";

/** Icône d'un interrupteur d'ONYX, par identifiant. */
const icons: Record<string, LucideIcon> = {
  "jeu:viseur": Crosshair,
  "jeu:compteur": Gauge,
  "jeu:couleurs": Palette,
  wifi: Wifi,
  "avec-windows": Power,
  reduit: AppWindow,
  interface: AppWindow,
  animations: Sparkles,
  "maj-auto": RefreshCw,
  beta: FlaskConical,
  presence: MessageCircle,
  statistiques: ChartNoAxesColumn,
};

export const toggleIcon = (id: string): LucideIcon => icons[id] ?? SlidersHorizontal;
