import type { UpdateSnapshot } from "@/services/updater/contract";

export type Mode = "update" | "install" | "handoff";

export interface Verrous {
  telecharger: boolean;
  pause: boolean;
  reprendre: boolean;
  annuler: boolean;
  installer: boolean;
  reporter: boolean;
  revenir: boolean;
  drill: boolean;
}

/** Ce que chaque bouton peut faire maintenant. C# relit de toute façon la partie avant d'installer. */
export function verrous(s: UpdateSnapshot, enJeu: boolean): Verrous {
  const e = s.state;
  return {
    telecharger: e === "available" || (e === "error" && s.latestVersion !== null),
    pause: e === "downloading",
    reprendre: e === "paused",
    annuler: e === "downloading" || e === "paused",
    installer: e === "ready" && !enJeu,
    reporter: e === "available" || e === "downloading" || e === "ready" || e === "deferred-in-game",
    revenir: s.rollbackVersion !== null && !enJeu && (e === "idle" || e === "up-to-date" || e === "error"),
    drill: (e === "downloading" || e === "paused") && !enJeu,
  };
}

/** Part du téléchargement évitée, en %. Null si l'une des tailles manque ou s'il n'y a pas d'économie. */
export function economie(octets: number, complet: number | null): number | null {
  if (!complet || octets <= 0 || complet <= octets) return null;
  return Math.round(100 * (1 - octets / complet));
}

/** Construction du décor, de 0 à 1 : la part réellement reçue, rien d'autre. */
export function avancement(s: UpdateSnapshot): number {
  return Math.min(1, Math.max(0, s.percent / 100));
}

const ATTENTE_LONGUE_S = 10;
/** L'échauffement ne se propose que si l'attente mesurée le mérite ; le joueur peut toujours l'ouvrir lui-même. */
export function echauffementPropose(s: UpdateSnapshot): boolean {
  return s.state === "downloading" && s.etaSeconds !== null && s.etaSeconds > ATTENTE_LONGUE_S;
}
