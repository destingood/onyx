import { create } from "zustand";
import { persist } from "zustand/middleware";
import type { BootChoice } from "@/installer/boot/bootMovies";
import type { BootId } from "@/installer/releasePack/releasePackSchema";

export interface Vote {
  version: string;
  pour: boolean;
}

/** Choix du joueur pour la scène de mise à jour. Gardés sur ce PC, jamais envoyés. */
interface DropPrefs {
  sound: boolean;
  eco: boolean;
  bootChoice: BootChoice;
  bootEachLaunch: boolean;
  /** Dernière version dont la « Première mission » a été montrée. */
  missionSeen: string | null;
  setupSeen: boolean;
  vote: Vote | null;
  /** Habillage publié avec la dernière mise à jour : la version installée n'est plus annoncée par le serveur. */
  lastPack: string | null;
}

interface DropStore extends DropPrefs {
  /** Ouverture d'ONYX : l'animation a été jouée, ou il a été décidé de ne pas la jouer. */
  bootDone: boolean;
  /** Le joueur a reporté le téléchargement à la fin de sa partie. */
  afterGame: boolean;
  /** Animation demandée depuis les réglages. */
  preview: BootId | null;
  set: (p: Partial<DropPrefs>) => void;
  finishBoot: () => void;
  show: (id: BootId) => void;
  postpone: (afterGame: boolean) => void;
}

export const useDropStore = create<DropStore>()(
  persist(
    (set) => ({
      sound: false,
      eco: false,
      bootChoice: "aleatoire",
      bootEachLaunch: false,
      missionSeen: null,
      setupSeen: false,
      vote: null,
      lastPack: null,
      bootDone: false,
      afterGame: false,
      preview: null,
      set: (p) => set(p),
      finishBoot: () => set({ bootDone: true, preview: null }),
      show: (preview) => set({ preview }),
      postpone: (afterGame) => set({ afterGame }),
    }),
    {
      name: "onyx-drop",
      version: 1,
      partialize: ({ sound, eco, bootChoice, bootEachLaunch, missionSeen, setupSeen, vote, lastPack }) => ({ sound, eco, bootChoice, bootEachLaunch, missionSeen, setupSeen, vote, lastPack }),
    },
  ),
);
