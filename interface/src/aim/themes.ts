import { t } from "@/lib/langue";
import type { Hitmarker, Theme } from "./plugins";

export type AreneId = "obsidian" | "argile" | "ardoise" | "perso";

/** Murs et sols mats : rien ne brille, la cible est la seule chose qui attire l'œil. */
export const ARENES: Record<Exclude<AreneId, "perso">, Theme> = {
  obsidian: { nom: "Obsidian Pro", murs: "#1C2026", sol: "#121519", lignes: "#1E2329" },
  argile: { nom: "Clay Neutral", murs: "#6F6A62", sol: "#57534C", lignes: "#625D55" },
  ardoise: { nom: "Slate Blue", murs: "#2B3648", sol: "#1E2735", lignes: "#293446" },
};

export const COULEURS_CIBLE: readonly { id: string; nom: string }[] = [
  { id: "#00E5FF", nom: t("Cyan") },
  { id: "#FF2E93", nom: t("Magenta") },
  { id: "#F4FF3B", nom: t("Jaune") },
  { id: "#FF4655", nom: t("Rouge") },
  { id: "#A855F7", nom: t("Violet") },
  { id: "#F5B942", nom: t("Or") },
];

export const HITMARKER: Hitmarker = { forme: "croix", taille: 16, couleur: "#FFFFFF", couleurTete: "#FF4655", ms: 120 };
