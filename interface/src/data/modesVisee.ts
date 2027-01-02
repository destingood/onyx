import type { Categorie, Difficulte, Mode } from "@/aim/types";
import { t } from "@/lib/langue";

/** Point de départ du studio et des codes courts : seuls les champs qui s'en écartent y sont écrits. Ne plus changer ces valeurs. */
export const MODE_NEUTRE: Mode = {
  id: "",
  nom: "",
  description: "",
  categorie: "clics",
  tir: "clic",
  forme: "sphere",
  nombre: 1,
  duree: 60,
  rayonMin: 0.35,
  rayonMax: 0.35,
  distance: 12,
  zoneH: 60,
  zoneV: 24,
  hauteur: 0,
  ecartMin: 0,
  ecartMax: 180,
  placement: "zone",
  vague: false,
  alterne: false,
  deplacement: "fixe",
  vitesse: 0,
  strafeMin: 0.4,
  strafeMax: 1.2,
  pv: 1,
  cadence: 10,
  vie: 0,
  retrecit: false,
  attenteMin: 0,
  attenteMax: 0,
  teteSeule: false,
  unTir: false,
  couvert: "aucun",
};

const mode = (id: string, categorie: Categorie, nom: string, description: string, reste: Partial<Mode>): Mode => ({ ...MODE_NEUTRE, id, categorie, nom, description, ...reste });
const suivi = { tir: "maintenu", cadence: 20 } as const;
const debout = { forme: "mannequin", rayonMin: 0.13, rayonMax: 0.13, zoneV: 0 } as const;

/** Les modes d'ONYX. Un changement ici demande de recalculer data/paliers.json : CALIBRE=1 npx vitest run calibre. */
export const MODES: readonly Mode[] = [
  mode("grille-3", "clics", t("Grille de 3 cibles"), t("Trois cibles sur une grille. Une touchée, une autre arrive ailleurs."), { nombre: 3, placement: "grille", zoneH: 45, zoneV: 27, rayonMin: 0.42, rayonMax: 0.42 }),
  mode("flick-large", "clics", t("Flick large"), t("Une cible à la fois, toujours loin de la précédente."), { zoneH: 104, zoneV: 30, ecartMin: 32, rayonMin: 0.45, rayonMax: 0.45 }),
  mode("micro-flick", "clics", t("Micro-flick"), t("De petites cibles, tout près les unes des autres."), { zoneH: 24, zoneV: 14, ecartMin: 2, ecartMax: 8, rayonMin: 0.18, rayonMax: 0.18 }),
  mode("retrecit", "clics", t("Cibles qui rétrécissent"), t("Chaque cible fond jusqu'à disparaître. Touche-la avant."), { nombre: 3, zoneH: 50, rayonMin: 0.55, rayonMax: 0.55, vie: 1.9, retrecit: true }),
  mode("serie-5", "clics", t("Enchaînement de 5"), t("Cinq cibles d'un coup. Les suivantes n'arrivent qu'une fois la série vidée."), { nombre: 5, vague: true, zoneH: 64, zoneV: 30, rayonMin: 0.36, rayonMax: 0.36 }),
  mode("multi-vitesse", "clics", t("Multicible vitesse"), t("Six grandes cibles en même temps. Seul le rythme compte."), { nombre: 6, zoneH: 56, zoneV: 30, rayonMin: 0.58, rayonMax: 0.58 }),

  mode("suivi-fluide", "suivi", t("Suivi fluide"), t("Une cible lente et régulière. Garde le viseur dessus, bouton tenu."), { ...suivi, deplacement: "sinus", vitesse: 3.4, pv: 0, zoneH: 56, zoneV: 18, rayonMin: 0.48, rayonMax: 0.48 }),
  mode("strafe", "suivi", t("Ennemi qui strafe"), t("Un adversaire à pied qui change de sens sans prévenir."), { ...suivi, ...debout, deplacement: "aleatoire", vitesse: 4.4, pv: 0, zoneH: 54, distance: 10 }),
  mode("suivi-tete", "suivi", t("Suivi de la tête"), t("Le même adversaire, mais seule la tête compte."), { ...suivi, ...debout, deplacement: "aleatoire", vitesse: 2.6, strafeMin: 0.7, strafeMax: 1.6, pv: 0, zoneH: 44, distance: 7, teteSeule: true }),
  mode("boules", "suivi", t("Boules à vider"), t("Trois boules en mouvement, chacune avec sa vie à vider."), { ...suivi, nombre: 3, deplacement: "lineaire", vitesse: 2.8, pv: 20, zoneH: 62, zoneV: 22, rayonMin: 0.5, rayonMax: 0.5 }),
  mode("ennemis", "suivi", t("Ennemis à vider"), t("Trois adversaires qui strafent. Vide leur barre de vie avant de passer au suivant."), { ...suivi, ...debout, nombre: 3, deplacement: "aleatoire", vitesse: 3.4, pv: 24, zoneH: 66, distance: 10 }),
  mode("strafe-court", "suivi", t("Strafe réactif court"), t("Des changements de sens très rapprochés. Réagis, n'anticipe pas."), { ...suivi, ...debout, deplacement: "aleatoire", vitesse: 4.8, strafeMin: 0.18, strafeMax: 0.5, pv: 0, zoneH: 34, distance: 9 }),
  mode("vertical", "suivi", t("Tracking vertical"), t("Une cible qui monte et descend, comme un joueur en l'air."), { ...suivi, deplacement: "vertical", vitesse: 4.2, strafeMin: 0.35, strafeMax: 1, pv: 0, zoneH: 26, zoneV: 34, rayonMin: 0.46, rayonMax: 0.46 }),

  mode("target-switch", "changement", t("Changement de cible"), t("Six cibles fragiles. Vide-en une, saute sur la suivante."), { ...suivi, nombre: 6, deplacement: "lineaire", vitesse: 1.2, pv: 6, zoneH: 74, zoneV: 20, rayonMin: 0.42, rayonMax: 0.42 }),

  mode("reflexe", "reaction", t("Réflexe pur"), t("La cible surgit près du viseur après une attente imprévisible. Tire dès que tu la vois."), { attenteMin: 0.9, attenteMax: 2.6, vie: 1.2, zoneH: 7, zoneV: 5, rayonMin: 0.75, rayonMax: 0.75, distance: 10 }),
  mode("flick-eclair", "reaction", t("Flick éclair"), t("Une cible surgit quelque part et ne reste qu'un instant."), { attenteMin: 0.5, attenteMax: 1.4, vie: 1.05, zoneH: 54, zoneV: 20, rayonMin: 0.55, rayonMax: 0.55 }),

  mode("decal", "decalages", t("Décal"), t("Un adversaire sort d'un côté ou de l'autre du mur, puis rentre."), { ...debout, couvert: "mur", distance: 10, vitesse: 4.2, vie: 1.1, pv: 2, cadence: 8 }),
  mode("sortie-mur", "decalages", t("Sortie de mur"), t("Il traverse l'ouverture en courant. Une seule chance par passage."), { ...debout, couvert: "passage", distance: 11, zoneH: 48, vitesse: 4.4, pv: 2, cadence: 8 }),
  mode("prefire", "decalages", t("Prefire d'angle"), t("Trois angles, toujours dans le même ordre. Place ton viseur avant la sortie."), { ...debout, couvert: "angles", distance: 10, zoneH: 50, vitesse: 4.6, vie: 0.95, pv: 2, cadence: 8 }),
  mode("hauteur-tete", "decalages", t("Hauteur de tête"), t("Des têtes dépassent de caisses de hauteurs différentes. Seule la tête compte."), { ...debout, couvert: "caisses", distance: 9, zoneH: 46, vitesse: 3.6, vie: 1.35, teteSeule: true, cadence: 8 }),

  mode("tete-seule", "precision", t("Tête seulement"), t("Trois adversaires immobiles. Les tirs au corps sont comptés comme ratés."), { ...debout, nombre: 3, zoneH: 58, distance: 11, teteSeule: true, cadence: 8 }),
  mode("tete-un-tir", "precision", t("Tête en un tir"), t("Un tir par adversaire, pas deux. Prends le temps qu'il faut."), { ...debout, zoneH: 56, ecartMin: 8, distance: 12, vie: 2.2, teteSeule: true, unTir: true, cadence: 4 }),
  mode("micro-post-flick", "precision", t("Micro-ajustement post-flick"), t("Une grande cible au loin, puis une toute petite juste à côté."), { alterne: true, zoneH: 74, zoneV: 24, ecartMin: 22, rayonMin: 0.15, rayonMax: 0.5 }),
  mode("double-tete", "precision", t("Double tête rapide"), t("Deux têtes côte à côte. Enchaîne-les sans reposer la souris."), { forme: "tete", nombre: 2, vague: true, zoneH: 40, zoneV: 6, rayonMin: 0.17, rayonMax: 0.17, distance: 11 }),
];

export const CATEGORIES: readonly { id: Categorie; nom: string }[] = [
  { id: "clics", nom: t("Clics") },
  { id: "suivi", nom: t("Suivi") },
  { id: "changement", nom: t("Changement de cible") },
  { id: "reaction", nom: t("Réaction") },
  { id: "decalages", nom: t("Décalages") },
  { id: "precision", nom: t("Précision") },
];
export const nomCategorie = (c: Categorie): string => CATEGORIES.find((x) => x.id === c)!.nom;

export const NIVEAUX: readonly { id: Difficulte; nom: string }[] = [
  { id: "facile", nom: t("Facile") },
  { id: "moyen", nom: t("Moyen") },
  { id: "difficile", nom: t("Difficile") },
  { id: "cauchemar", nom: t("Cauchemar") },
];
export const nomDifficulte = (d: Difficulte): string => NIVEAUX.find((x) => x.id === d)!.nom;
