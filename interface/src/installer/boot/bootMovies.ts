import { t } from "@/lib/langue";
import type { Retention } from "@/store/retentionStore";
import { BOOT_IDS, type BootId } from "../releasePack/releasePackSchema";

export interface BootMovie {
  id: BootId;
  nom: string;
  /** Comment l'obtenir, en clair. */
  condition: string;
  teinte: string;
  ms: number;
  obtenue: (r: Retention) => boolean;
}

export const BOOTS: readonly BootMovie[] = [
  { id: "default-obsidian", nom: "Default Obsidian", condition: t("Toujours disponible"), teinte: "#F5B942", ms: 1800, obtenue: () => true },
  { id: "overclock-pulse", nom: "Overclock Pulse", condition: t("Après ta première mise à jour"), teinte: "#22D3EE", ms: 2000, obtenue: (r) => r.updatesInstalled >= 1 },
  { id: "night-shift", nom: "Night Shift", condition: t("Après une partie entre minuit et 5 h"), teinte: "#8EA2FF", ms: 2200, obtenue: (r) => r.playedAtNight },
  { id: "veteran-gold", nom: "Veteran Gold", condition: t("Après trois mises à jour"), teinte: "#FFD76A", ms: 2400, obtenue: (r) => r.updatesInstalled >= 3 },
  { id: "aim-ace", nom: "Aim Ace", condition: t("En battant un de tes records de visée"), teinte: "#FF6B5E", ms: 1600, obtenue: (r) => r.aimRecords >= 1 },
];

export type BootChoice = BootId | "aleatoire" | "aucune";

export function debloquees(r: Retention): BootId[] {
  return BOOTS.filter((b) => b.obtenue(r) || r.bootsOffered.includes(b.id)).map((b) => b.id);
}

/** Aléatoire : tiré de la version, donc le même à chaque ouverture jusqu'à la mise à jour suivante. */
export function choisit(choix: BootChoice, libres: readonly BootId[], version: string): BootId | null {
  if (choix === "aucune") return null;
  if (choix !== "aleatoire") return libres.includes(choix) ? choix : BOOT_IDS[0];
  let h = 0;
  for (const c of version) h = (h * 31 + c.charCodeAt(0)) >>> 0;
  return libres[h % libres.length] ?? BOOT_IDS[0];
}

export function joueAuDemarrage(o: { miseAJour: boolean; chaqueOuverture: boolean; enJeu: boolean; reduit: boolean }): boolean {
  return (o.miseAJour || o.chaqueOuverture) && !o.enJeu && !o.reduit;
}
