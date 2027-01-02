import type { MascotState } from "@/store/mascotStore";
import { t } from "@/lib/langue";

export type Yeux = "normal" | "heureux" | "clos" | "alerte" | "croix" | "onde" | "scan" | "chevrons" | "losanges" | "clin" | "cible" | "grands";
export type Anneau = "repos" | "radar" | "jauge" | "pulsation" | "plein" | "serie" | "aucun";

export interface Allure {
  humeur: string;
  teinte: string;
  yeux: Yeux;
  anneau: Anneau;
  /** Inclinaison de la tête et ouverture des crêtes, en degrés. */
  tete: number;
  cretes: number;
  /** Petit saut à l'arrivée, avec éclats. */
  fete?: boolean;
}

const or = "var(--color-accent-vif)";
const vert = "var(--color-ok)";
const ambre = "var(--color-alerte)";
const rouge = "var(--color-erreur)";
const gris = "var(--color-discret)";

export const ALLURES: Record<MascotState, Allure> = {
  "game-mode": { humeur: t("En veille pendant la partie"), teinte: gris, yeux: "clos", anneau: "aucun", tete: 0, cretes: -8 },
  thinking: { humeur: t("Je réfléchis"), teinte: or, yeux: "onde", anneau: "radar", tete: -6, cretes: 6 },
  "tool-running": { humeur: t("Je lis ton PC"), teinte: or, yeux: "scan", anneau: "radar", tete: 0, cretes: 8 },
  "awaiting-approval": { humeur: t("J'attends ton accord"), teinte: or, yeux: "grands", anneau: "pulsation", tete: 5, cretes: 10 },
  alert: { humeur: t("Je n'ai pas pu le faire"), teinte: rouge, yeux: "alerte", anneau: "plein", tete: 0, cretes: -10 },
  "update-checking": { humeur: t("Recherche d'une mise à jour"), teinte: or, yeux: "scan", anneau: "radar", tete: 0, cretes: 6 },
  "update-available": { humeur: t("Nouvelle version"), teinte: or, yeux: "grands", anneau: "repos", tete: -5, cretes: 10 },
  "update-downloading": { humeur: t("Téléchargement en cours"), teinte: or, yeux: "chevrons", anneau: "jauge", tete: 0, cretes: 0 },
  "update-verifying": { humeur: t("Contrôle du fichier"), teinte: or, yeux: "scan", anneau: "radar", tete: 0, cretes: 4 },
  "update-ready": { humeur: t("Mise à jour prête"), teinte: vert, yeux: "heureux", anneau: "pulsation", tete: 4, cretes: 8 },
  "update-deferred-in-game": { humeur: t("Prête dès que tu fermes ton jeu."), teinte: vert, yeux: "clos", anneau: "plein", tete: 0, cretes: -4 },
  "update-success": { humeur: t("ONYX est à jour"), teinte: vert, yeux: "heureux", anneau: "plein", tete: 0, cretes: 12, fete: true },
  "update-error": { humeur: t("Mise à jour interrompue"), teinte: rouge, yeux: "croix", anneau: "plein", tete: 6, cretes: -14 },
  scanning: { humeur: t("Travail en cours"), teinte: or, yeux: "scan", anneau: "radar", tete: 0, cretes: 4 },
  success: { humeur: t("C'est en place"), teinte: vert, yeux: "heureux", anneau: "plein", tete: 0, cretes: 12, fete: true },
  speaking: { humeur: t("À l'écoute"), teinte: or, yeux: "onde", anneau: "repos", tete: 0, cretes: 5 },
  "disk-alert": { humeur: t("Un disque est presque plein"), teinte: ambre, yeux: "alerte", anneau: "plein", tete: 0, cretes: -10 },
  "free-game": { humeur: t("Un jeu est offert"), teinte: or, yeux: "losanges", anneau: "repos", tete: -5, cretes: 12 },
  "deal-alert": { humeur: t("Une alerte prix est tombée"), teinte: or, yeux: "losanges", anneau: "repos", tete: 5, cretes: 8 },
  "welcome-back": { humeur: t("Content de te revoir"), teinte: or, yeux: "clin", anneau: "repos", tete: -7, cretes: 10 },
  "streak-milestone": { humeur: t("Belle série"), teinte: or, yeux: "heureux", anneau: "serie", tete: 0, cretes: 12, fete: true },
  "new-pb": { humeur: t("Record battu"), teinte: or, yeux: "cible", anneau: "plein", tete: 0, cretes: 14, fete: true },
  "daily-nudge": { humeur: t("Une idée"), teinte: or, yeux: "grands", anneau: "repos", tete: 6, cretes: 6 },
  idle: { humeur: t("Prêt"), teinte: or, yeux: "normal", anneau: "repos", tete: 0, cretes: 0 },
};
