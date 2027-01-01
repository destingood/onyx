/** Réponses d'ONYX pour les pages dessinées une par une (src/InterfaceWebPages.cs). null = pas lu, jamais « zéro ». */
export interface Reglage {
  id: string;
  onglet: string;
  nom: string;
  texte: string;
  on: boolean | null;
  groupe: "conseille" | "autre" | "pro";
  gain: string;
  mesure: boolean;
  contrepartie: string;
  redemarrage: boolean;
  pour: string | null;
  contre: string | null;
  source: string | null;
}

export interface PageOptimisations {
  onglets: { id: string; nom: string; phrase: string }[];
  reglages: Reglage[];
  horsPortee: number;
  proteges: number;
}

export interface Routine {
  id: number;
  nom: string;
  aide: string;
  quand: string;
  expire: boolean;
  dansTout: boolean;
}

export interface PageEntretien {
  routines: Routine[];
  aJour: number;
  jours: number;
  points: number | null;
  dernierPoint: string | null;
  suivi: boolean;
}

export interface PageExamens {
  note: number | null;
  quand: string | null;
  actifs: number | null;
  total: number | null;
  etats: { id: string; nom: string; sain: boolean | null; preuve: string }[];
  diagnostics: { id: string; titre: string; aide: string; cmd: "outil" | "page"; nom: string }[];
  carnet: { outil: string; nom: string; aide: string; resultat: string | null; quand: string | null }[];
}

export interface Jeu {
  cle: string;
  nom: string;
  boutique: string | null;
  favori: boolean;
  profil: boolean;
  temps: string | null;
}

export interface PageJeux {
  jeux: Jeu[];
}

export interface FicheJeu extends Jeu {
  points: number;
  surPoints: number;
  sante: { id: string; texte: string; ok: boolean; outil: string | null }[];
  fps: number | null;
  fpsBas: number | null;
  courbe: number[];
  parties: { texte: string; duree: string }[];
}
