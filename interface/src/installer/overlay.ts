import { plusRecente, type UpdateSnapshot } from "@/services/updater/contract";

export type Overlay = "boot" | "mission" | "install" | "handoff" | "update";

/** Vrai après une mise à jour, jamais après un retour à la version d'avant. */
export function vientDAvancer(s: Pick<UpdateSnapshot, "currentVersion" | "previousVersion">): boolean {
  return s.previousVersion !== null && plusRecente(s.currentVersion, s.previousVersion);
}

export interface FaitsOverlay {
  snapshot: UpdateSnapshot;
  connected: boolean;
  enJeu: boolean;
  /** L'animation de démarrage doit se jouer maintenant, ou a été demandée dans les réglages. */
  boot: boolean;
  sceneOpen: boolean;
  missionSeen: string | null;
  setupSeen: boolean;
}

/** L'écran qui couvre ONYX, s'il en faut un. En partie, seul ce que le joueur a ouvert lui-même reste. */
export function chooseOverlay(f: FaitsOverlay): Overlay | null {
  const s = f.snapshot;
  if (f.boot && !f.enJeu) return "boot";
  if (f.connected && s.state === "installing") return "handoff";
  if (f.sceneOpen) return s.state === "error" && s.errorCode === "installation" ? "handoff" : "update";
  if (!f.connected || f.enJeu) return null;
  if (vientDAvancer(s) && f.missionSeen !== s.currentVersion) return "mission";
  return s.firstRun && !f.setupSeen ? "install" : null;
}

/** Reporté pendant une partie : le téléchargement repart dès qu'elle est finie, pas avant. */
export function repriseApresPartie(s: Pick<UpdateSnapshot, "state">, reporte: boolean, enJeu: boolean): boolean {
  return reporte && !enJeu && (s.state === "available" || s.state === "paused");
}
