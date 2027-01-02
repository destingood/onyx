/** Nom et couleurs d'ONYX. L'interface garde les jetons de index.css ; ce fichier les rend lisibles au canvas, qui ne connaît pas Tailwind. */
export const APP_NAME = "ONYX";
/** La mascotte est aussi le logo : un seul tracé, components/brand/nix.json. */
export const MASCOT_NAME = "NIX";

export const COULEURS = {
  fond: "#111110",
  carte: "#1C1C19",
  accent: "#E3B75C",
  texte: "#F3EDE2",
  doux: "#B8B5AB",
  positif: "#4CC48C",
  erreur: "#E85A50",
} as const;
