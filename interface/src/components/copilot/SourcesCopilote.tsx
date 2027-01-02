import { useEffect } from "react";
import { chargeDonnees, useDonnees } from "@/aim/base";
import { useAim } from "@/aim/useAim";
import { hote } from "@/copilot/core/host";
import { resumeVisee } from "@/copilot/mcp/onyxMcpManifest";
import { useAppState } from "@/hooks/useAppState";
import { useCopilote } from "@/store/copilotStore";
import { useMascotStore } from "@/store/mascotStore";

/** Branche le copilote sur ce qu'ONYX sait vraiment. Chargé une seule fois, après la page. */
export default function SourcesCopilote() {
  const { view, gameMode } = useAppState();
  const partie = useMascotStore((s) => s.partie);
  const parties = useDonnees((s) => s.parties);
  const profil = useAim((s) => s.profil);
  const serveur = useCopilote((s) => s.etat?.serveurMcp ?? false);
  const { charge, situe } = useCopilote.getState();

  useEffect(() => {
    void charge();
    void chargeDonnees();
  }, [charge]);
  useEffect(() => situe({ vue: view, modeJeu: gameMode, partie }), [view, gameMode, partie, situe]);
  // Ces notes ne servent qu'au serveur MCP d'ONYX : éteint, elles ne quittent pas la page.
  useEffect(() => {
    if (serveur) void hote.visee(resumeVisee(parties, profil)).catch(() => undefined); // non reçu : le serveur répond « pas lu »
  }, [serveur, parties, profil]);
  return null;
}
