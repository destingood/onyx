import { create } from "zustand";
import { persist } from "zustand/middleware";

/** Un seul choix d'affichage. Aucune clé, aucune conversation : elles ne passent jamais par ici. */
interface Prefs {
  telemetrie: boolean;
  /** L'avertissement sur les fournisseurs en ligne a été lu. */
  cloudVu: boolean;
  change: (p: Partial<Pick<Prefs, "telemetrie" | "cloudVu">>) => void;
}
export const useCopilotePrefs = create<Prefs>()(persist((set) => ({ telemetrie: true, cloudVu: false, change: (p) => set(p) }), { name: "onyx-copilote-affichage" }));
