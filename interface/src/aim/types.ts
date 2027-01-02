export type Categorie = "clics" | "suivi" | "changement" | "reaction" | "decalages" | "precision";
export type Difficulte = "facile" | "moyen" | "difficile" | "cauchemar";
export type Forme = "sphere" | "tete" | "mannequin";
export type Deplacement = "fixe" | "lineaire" | "sinus" | "aleatoire" | "vertical";
export type Couvert = "aucun" | "mur" | "passage" | "angles" | "caisses";

/** Six paliers, en points par minute : Bronze, Argent, Or, Platine, Diamant, Onyx. */
export type Paliers = [number, number, number, number, number, number];

/** Tout ce qui définit un scénario. Distances en mètres, angles en degrés, temps en secondes. */
export interface Mode {
  id: string;
  nom: string;
  description: string;
  categorie: Categorie;
  /** clic : un tir par appui. maintenu : tirs continus tant que le bouton est tenu. */
  tir: "clic" | "maintenu";
  forme: Forme;
  nombre: number;
  /** 0 = sans fin. */
  duree: number;
  /** Rayon de la cible ; pour un mannequin, rayon de sa tête (0,13 = taille réelle). */
  rayonMin: number;
  rayonMax: number;
  distance: number;
  /** Zone d'apparition, largeur et hauteur totales. */
  zoneH: number;
  zoneV: number;
  /** Centre de la zone par rapport aux yeux ; pour un mannequin, sol sous ses pieds par rapport au sol. */
  hauteur: number;
  /** Écart à la cible précédente. */
  ecartMin: number;
  ecartMax: number;
  placement: "zone" | "grille";
  /** Toutes les cibles d'un coup, puis les suivantes quand la série est vidée. */
  vague: boolean;
  /** Une grande cible loin, puis une petite tout près. */
  alterne: boolean;
  deplacement: Deplacement;
  vitesse: number;
  /** Temps entre deux changements de direction. */
  strafeMin: number;
  strafeMax: number;
  /** Touches pour abattre ; 0 = la cible ne tombe jamais. */
  pv: number;
  /** Tirs par seconde, au plus. */
  cadence: number;
  /** Temps d'exposition ; 0 = la cible reste. */
  vie: number;
  retrecit: boolean;
  attenteMin: number;
  attenteMax: number;
  /** Seule la tête compte. */
  teteSeule: boolean;
  /** Un seul tir par cible : raté, elle disparaît. */
  unTir: boolean;
  couvert: Couvert;
  /** Modes du joueur seulement ; ceux d'ONYX sont dans data/paliers.json. */
  paliers?: Paliers;
}

export interface Rythme {
  /** Un point par seconde. */
  ips: number[];
  serie: number[];
  /** Millisecondes entre deux tirs, 300 au plus. */
  ecarts: number[];
}

export interface Resultat {
  score: number;
  secondes: number;
  precision: number;
  tirs: number;
  touches: number;
  perdues: number;
  abattues: number;
  /** null : sans objet pour ce mode, ou pas assez mesuré. */
  tetes: number | null;
  ttk: number | null;
  reaction: number | null;
  serie: number;
  depasse: number | null;
  court: number | null;
  /** Degrés parcourus par cible. */
  chemin: number | null;
  /** Écarts au centre de la cible, 3 octets par tir, en base64. */
  impacts: string;
  rythme: Rythme;
}

export interface Partie extends Resultat {
  id: string;
  date: number;
  modeId: string;
  modeNom: string;
  categorie: Categorie;
  difficulte: Difficulte;
  duree: number;
  /** Jouée jusqu'au bout : la seule qui peut faire un record. */
  complete: boolean;
  jeu: string;
  cm: number;
}
