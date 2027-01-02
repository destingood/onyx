import { AXES, notesAxes } from "@/aim/analyse";
import type { Partie } from "@/aim/types";
import { paliersDe } from "@/aim/useAim";
import { t } from "@/lib/langue";

/**
 * Ce que le serveur MCP d'ONYX montre aux autres logiciels de ce PC (src/CopiloteMcp.cs). Éteint par défaut, sur
 * 127.0.0.1 seulement, derrière un jeton. Quatre lectures, aucune écriture : en ajouter une se décide côté C#.
 */
export const MANIFESTE = {
  nom: "onyx",
  hote: "127.0.0.1",
  outils: [
    { nom: "onyx_systeme", dit: t("Matériel, charge et températures") },
    { nom: "onyx_disques", dit: t("Place libre de chaque disque") },
    { nom: "onyx_visee", dit: t("Notes de visée par axe") },
    { nom: "onyx_sensibilite", dit: t("Profil de sensibilité") },
  ],
} as const;

export const adresse = (port: number): string => `http://${MANIFESTE.hote}:${port}/mcp`;

/** Visée et sensibilité vivent dans la page : elle en donne un résumé à ONYX, qui le rend au logiciel qui le demande. */
export const resumeVisee = (parties: readonly Partie[], p: { jeu: string; sens: number; dpi: number }, maintenant = Date.now()): string => {
  const notes = notesAxes(parties, paliersDe, maintenant);
  return JSON.stringify({
    visee: { parties: parties.length, notes: Object.fromEntries(AXES.map((a) => [a, notes[a] === null ? null : Math.round(notes[a])])) },
    sensibilite: { jeu: p.jeu, sens: p.sens, dpi: p.dpi },
  });
};
