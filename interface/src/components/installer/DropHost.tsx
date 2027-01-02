import { AnimatePresence } from "framer-motion";
import { useCallback, useEffect, useState } from "react";
import { useBootWanted, useOverlay } from "@/hooks/useOverlay";
import { BootIntro } from "@/installer/boot/BootIntro";
import { choisit, debloquees } from "@/installer/boot/bootMovies";
import { FirstMission } from "@/installer/boot/FirstMission";
import { repriseApresPartie, vientDAvancer } from "@/installer/overlay";
import { resolvePack } from "@/installer/releasePack/resolve";
import { useDropStore } from "@/store/dropStore";
import { useMascotStore } from "@/store/mascotStore";
import { useRetentionStore } from "@/store/retentionStore";
import { useUpdateStore } from "@/store/updateStore";
import { PatchDropStage } from "./PatchDropStage";

/** Montre l'écran de version voulu et retient ce qui a été vu. Chargé à part : la page s'ouvre sans l'attendre. */
export default function DropHost() {
  const { snapshot: s, connected, gesture, dismiss, closeScene } = useUpdateStore();
  const { preview, bootChoice, afterGame, lastPack, finishBoot, set, postpone } = useDropStore();
  const enJeu = useMascotStore((m) => m.gameMode || m.partie);
  const acquis = useRetentionStore();
  const overlay = useOverlay();
  const boot = useBootWanted();
  const [masque, setMasque] = useState<string | null>(null);

  // Le pack n'est plus annoncé une fois la version installée : il est gardé pour la « Première mission ».
  useEffect(() => {
    if (s.pack && s.pack !== lastPack) set({ lastPack: s.pack });
  }, [s.pack, lastPack, set]);
  useEffect(() => {
    if (!connected || !vientDAvancer(s)) return;
    const { pack, origine } = resolvePack(useDropStore.getState().lastPack, s.currentVersion, []);
    useRetentionStore.getState().updated(s.currentVersion, origine === "pack" ? pack.unlockableBootId : undefined);
  }, [connected, s]);
  // Décidé une fois par ouverture : une partie qui se termine plus tard ne lance pas l'animation.
  useEffect(() => {
    if (connected && !boot) finishBoot();
  }, [connected, boot, finishBoot]);
  useEffect(() => {
    if (!repriseApresPartie(s, afterGame, enJeu)) return;
    postpone(false);
    void gesture("download");
  }, [s, afterGame, enJeu, postpone, gesture]);

  const finMission = useCallback(() => {
    set({ missionSeen: s.currentVersion });
    useRetentionStore.getState().seenVersion(s.currentVersion);
    dismiss();
  }, [s.currentVersion, set, dismiss]);

  const film = preview ?? choisit(bootChoice, debloquees(acquis), s.currentVersion) ?? "default-obsidian";
  const cle = `${s.state}-${s.latestVersion}`;
  return (
    <>
      <AnimatePresence>{overlay === "boot" && <BootIntro key={film} id={film} onDone={finishBoot} />}</AnimatePresence>
      {overlay === "mission" && <FirstMission onClose={finMission} />}
      {overlay === "install" && <PatchDropStage mode="install" onClose={() => set({ setupSeen: true })} />}
      {overlay === "update" && <PatchDropStage mode="update" onClose={closeScene} />}
      {overlay === "handoff" && masque !== cle && (
        <PatchDropStage
          mode="handoff"
          onClose={() => {
            setMasque(cle);
            closeScene();
          }}
        />
      )}
    </>
  );
}
