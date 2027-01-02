import { t } from "@/lib/langue";
import type { PageEnJeu } from "./pages";

/** Exemple pour un simple navigateur. Dans ONYX, tout vient de src/EnJeu.cs. */
export const enJeuDemo: PageEnJeu = {
  viseur: "ONYX-V1-1-00E676-12-2-4-3-90-1",
  modeles: [
    { nom: "Polyvalent", code: "ONYX-V1-1-00E676-12-2-4-3-90-1" },
    { nom: "Petit point", code: "ONYX-V1-2-FFFFFF-1-1-0-4-100-1" },
    { nom: "Croix serrée", code: "ONYX-V1-0-00E5FF-5-2-2-0-100-1" },
    { nom: "Croix ouverte", code: "ONYX-V1-0-FFE94A-9-2-9-0-95-1" },
    { nom: "Fusil à pompe", code: "ONYX-V1-4-FFFFFF-14-2-8-3-85-1" },
    { nom: "Très visible", code: "ONYX-V1-1-FF2BD6-14-4-5-6-100-1" },
  ],
  profil: "defaut",
  profils: [
    { id: "defaut", nom: "Par défaut" },
    { id: "cs2", nom: "Counter-Strike 2" },
    { id: "valorant", nom: "Valorant" },
    { id: "warzone", nom: "Warzone" },
    { id: "apex", nom: "Apex Legends" },
    { id: "fortnite", nom: "Fortnite" },
  ],
  compteur: { position: 1, taille: 1, couleur: 0, style: 0, lignes: ["cpu", "gpu", "ram"] },
  positions: ["Haut gauche", "Haut droit", "Bas gauche", "Bas droit", "Haut centre", "Bas centre"],
  tailles: ["Petit", "Moyen", "Grand"],
  couleurs: ["Automatique (vert, orange, rouge selon la valeur)", "Blanc", "Or", "Vert", "Bleu clair"],
  styles: ["Bloc (FPS en grand, une mesure par ligne)", "En ligne (bandeau fin, sans la courbe)"],
  mesures: [
    { id: "low", nom: "Images les plus lentes (1% low)" },
    { id: "cpu", nom: "Processeur (charge)" },
    { id: "gpu", nom: "Carte graphique (charge)" },
    { id: "gputemp", nom: "Température de la carte graphique" },
    { id: "ram", nom: "Mémoire (RAM)" },
    { id: "heure", nom: "Heure" },
  ],
  filtre: { index: 1, intensite: 60, vif: false },
  filtres: [
    { id: 1, nom: "Vif", courbe: [1.16, 0.92, 0.92, 0.92, 1.04, 1.02, 1] },
    { id: 2, nom: "eSport", courbe: [1.28, 0.88, 0.88, 0.9, 1.06, 1.02, 0.98] },
    { id: 3, nom: "Chaud", courbe: [1.06, 0.95, 0.98, 1.06, 1.06, 1, 0.92] },
    { id: 4, nom: "Froid", courbe: [1.06, 1.06, 0.99, 0.94, 0.94, 1, 1.07] },
    { id: 5, nom: "Nuit", courbe: [1.02, 1.02, 1, 1.14, 1.02, 0.99, 0.8] },
    { id: 6, nom: "Contraste +", courbe: [1.34, 1, 1, 1, 1, 1, 1] },
  ],
  jeux: [
    { nom: "Counter-Strike 2", degres: 0.022, decimales: 2 },
    { nom: "Valorant", degres: 0.07, decimales: 3 },
    { nom: "Apex Legends", degres: 0.022, decimales: 2 },
  ],
};

const viseurs: Record<string, string> = { cs2: enJeuDemo.modeles[2]!.code, valorant: enJeuDemo.modeles[2]!.code, warzone: enJeuDemo.modeles[3]!.code, apex: enJeuDemo.viseur, fortnite: enJeuDemo.modeles[4]!.code };

/** Rejoue un geste en mémoire, comme le ferait ONYX. */
export function imiteEnJeu(avant: PageEnJeu, nom: string): PageEnJeu {
  const i = nom.indexOf("|");
  const quoi = nom.slice(0, i);
  const valeur = nom.slice(i + 1);
  const n = valeur.split(";");
  switch (quoi) {
    case "viseur":
      return { ...avant, viseur: valeur };
    case "profil":
      viseurs[avant.profil] = avant.viseur;
      return { ...avant, profil: valeur, viseur: viseurs[valeur] ?? avant.viseur };
    case "compteur":
      return { ...avant, compteur: { position: +n[0]!, taille: +n[1]!, couleur: +n[2]!, style: +n[3]!, lignes: n[4]!.split(",").filter(Boolean) } };
    case "filtre":
      return { ...avant, filtre: { index: +n[0]!, intensite: +n[1]!, vif: n[2] === "1" } };
    default:
      throw new Error(t("Geste inconnu."));
  }
}
