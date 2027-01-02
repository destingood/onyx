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

/** Bons plans (src/PageBonsPlansWeb.cs) : les index renvoient aux listes reçues, la page n'en invente aucun. */
export interface Offre {
  id: string;
  nom: string;
  boutique: string;
  source: string;
  marchand: "officielle" | "agreee" | null;
  prix: string;
  gratuit: boolean;
  barre: string | null;
  remise: number;
  detail: string | null;
  urgent: boolean;
  image: boolean;
  lien: boolean;
  affilie: boolean;
  /** Un prix de revendeur de clés peut être ouvert pour ce jeu. */
  revendeur: boolean;
  favori: boolean;
  suivable: boolean;
  suivi: boolean;
  objectif: string | null;
  objectifCts: number;
  atteint: boolean;
}

export interface PageOffres {
  onglet: number;
  onglets: { nom: string; nombre: number }[];
  tranche: number;
  tranches: string[] | null;
  recherche: string;
  categorie: number;
  categories: string[] | null;
  plateforme: number;
  plateformes: string[] | null;
  tri: number;
  tris: string[] | null;
  mode: number;
  modes: string[] | null;
  boutiques: { cle: string; nom: string; us: boolean; type: string | null; active: boolean }[] | null;
  masques: { id: string; nom: string; raison: string }[];
  masquable: boolean;
  /** null : aucun lien de revendeur sur cette page. */
  revendeurs: boolean | null;
  occupe: boolean;
  verifie: boolean;
  erreur: boolean;
  vide: string | null;
  info: string | null;
  resultats: number;
  page: number;
  precedente: boolean;
  suivante: boolean;
  cartes: Offre[];
  sponsor: { annonceur: string; titre: string; texte: string } | null;
  soutien: boolean;
  mention: string | null;
  sources: string[];
}

/** Actus (src/PageActusWeb.cs) : titres seulement, l'article se lit chez son éditeur. */
export interface Actu {
  id: string;
  titre: string;
  source: string;
  age: string | null;
  nouveau: boolean;
  langue: "fr" | "en" | null;
  theme: "pilotes" | "promos" | "patch" | "materiel" | "sorties" | null;
  jeu: string | null;
  installe: boolean;
  image: boolean;
  favori: boolean;
  /** Nouvelle officielle d'un jeu suivi. */
  suivi: boolean;
}

export interface PageActus {
  langue: string;
  langueOnyx: string;
  occupe: boolean;
  erreur: boolean;
  maj: string | null;
  une: string | null;
  suivis: number;
  sites: string[];
  cartes: Actu[];
  favoris: Actu[];
}

/* ---------- En jeu (src/EnJeu.cs) ---------- */

export interface Filtre {
  id: number;
  nom: string;
  /** Contraste, gamma R V B, gain R V B : les nombres de ColorFilter.cs. */
  courbe: number[];
}

export interface PageEnJeu {
  /** Code du viseur : ONYX-V1-forme-RRGGBB-taille-épaisseur-écart-point-opacité-liseré. */
  viseur: string;
  modeles: { nom: string; code: string }[];
  profil: string;
  profils: { id: string; nom: string }[];
  compteur: { position: number; taille: number; couleur: number; style: number; lignes: string[] };
  positions: string[];
  tailles: string[];
  couleurs: string[];
  styles: string[];
  mesures: { id: string; nom: string }[];
  filtre: { index: number; intensite: number; vif: boolean };
  filtres: Filtre[];
  jeux: { nom: string; degres: number; decimales: number }[];
}
