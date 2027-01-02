import { useReducedMotion } from "framer-motion";
import { joueAuDemarrage } from "@/installer/boot/bootMovies";
import { chooseOverlay, type Overlay, vientDAvancer } from "@/installer/overlay";
import { useDropStore } from "@/store/dropStore";
import { useMascotStore } from "@/store/mascotStore";
import { useUpdateStore } from "@/store/updateStore";

/** Vrai si l'animation d'ouverture doit se jouer maintenant. */
export function useBootWanted(): boolean {
  const { snapshot, connected } = useUpdateStore();
  const d = useDropStore();
  const enJeu = useMascotStore((s) => s.gameMode || s.partie);
  const reduit = useReducedMotion() ?? false;
  if (d.preview) return true;
  const miseAJour = vientDAvancer(snapshot) && d.missionSeen !== snapshot.currentVersion;
  return connected && !d.bootDone && d.bootChoice !== "aucune" && joueAuDemarrage({ miseAJour, chaqueOuverture: d.bootEachLaunch, enJeu, reduit });
}

/** L'écran qui couvre ONYX en ce moment : la page, la fenêtre native et la scène lisent la même réponse. */
export function useOverlay(): Overlay | null {
  const { snapshot, connected, sceneOpen } = useUpdateStore();
  const { missionSeen, setupSeen } = useDropStore();
  const enJeu = useMascotStore((s) => s.gameMode || s.partie);
  const boot = useBootWanted();
  return chooseOverlay({ snapshot, connected, enJeu, boot, sceneOpen, missionSeen, setupSeen });
}
