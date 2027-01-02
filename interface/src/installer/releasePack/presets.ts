import type { ReleasePack } from "./releasePackSchema";

/**
 * Trois versions imaginaires, pour le Dev Panel et les tests : absentes de la page livrée. Leurs chiffres sont des exemples, et le disent.
 */
const exemple = "Valeur d'exemple, pas une mesure";

export const presets: readonly ReleasePack[] = [
  {
    schemaVersion: 1,
    version: "1.0.0",
    codename: "GENESIS",
    tagline: "La première version : ton PC réglé, mesuré, et réversible.",
    theme: { accentHex: "#F5B942", secondaryHex: "#B5832E", bgPattern: "hex", mascotVariant: "standard" },
    changes: [
      { category: "Réglages", title: "Optimiser en un clic", text: "Chaque réglage est relu après écriture.", actionRoute: "optimiser", actionLabel: "Voir mes réglages" },
      { category: "Matériel", title: "Ton PC en 3D", text: "Températures et conseils, pièce par pièce.", metricBefore: "0 pièce", metricAfter: "8 pièces", metricSource: exemple, actionRoute: "materiel", actionLabel: "Ouvrir Mon PC" },
      { category: "Retour", title: "Tout rétablir", text: "L'état d'avant est noté avant chaque changement.", actionRoute: "sante", actionLabel: "Voir l'entretien" },
    ],
  },
  {
    schemaVersion: 1,
    version: "1.1.0",
    codename: "OVERCLOCK",
    tagline: "Des cibles plus nettes et une arène qui répond plus vite.",
    theme: { accentHex: "#22D3EE", secondaryHex: "#3B82F6", bgPattern: "grid", mascotVariant: "overdrive" },
    changes: [
      { category: "Visée", title: "Nouveaux modes d'entraînement", text: "Du suivi lent aux cibles éclair.", metricBefore: "24 modes", metricAfter: "42 modes", metricSource: exemple, actionRoute: "visee", actionLabel: "Tester maintenant" },
      { category: "FPS", title: "Arène plus fluide", text: "Moins de travail par image.", metricBefore: "118 FPS", metricAfter: "144 FPS", metricSource: exemple, actionRoute: "en-jeu", actionLabel: "Ouvrir l'arène" },
      { category: "Mesure", title: "Avant et après, côte à côte", metricBefore: "1 relevé", metricAfter: "3 relevés", metricSource: exemple, actionRoute: "performances", actionLabel: "Mesurer" },
    ],
    unlockableBootId: "overclock-pulse",
  },
  {
    schemaVersion: 1,
    version: "1.2.0",
    codename: "PHANTOM",
    tagline: "Un disque allégé, et ONYX encore plus discret en partie.",
    theme: { accentHex: "#00EB76", secondaryHex: "#0F9F8F", bgPattern: "waves", mascotVariant: "stealth" },
    changes: [
      { category: "Disque", title: "Nettoyage plus profond", text: "Tu vois chaque dossier avant d'effacer.", metricBefore: "3,2 Go", metricAfter: "11 Go", metricSource: exemple, actionRoute: "stockage", actionLabel: "Faire de la place" },
      { category: "En jeu", title: "ONYX s'efface en partie", text: "Animations et alertes se mettent en pause.", metricBefore: "2,1 %", metricAfter: "0,3 %", metricSource: exemple, actionRoute: "jeux", actionLabel: "Voir mes jeux" },
      { category: "Santé", title: "Entretien au calme", text: "Jamais pendant une partie.", actionRoute: "sante", actionLabel: "Régler l'entretien" },
    ],
    unlockableBootId: "night-shift",
  },
];
