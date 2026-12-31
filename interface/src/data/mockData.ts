/**
 * Textes de l'interface et contenu de la démonstration.
 * `t` : texte affiché dans ONYX, à traduire dans langues/en.json (le banc le vérifie).
 * Sans `t` : démonstration dans un navigateur, aucune valeur n'est lue sur le PC, aucun réglage n'est écrit.
 */
import {
  Activity,
  AppWindow,
  Bell,
  Cpu,
  Crosshair,
  Eye,
  Gauge,
  MemoryStick,
  Monitor,
  Mouse,
  Palette,
  Power,
  RefreshCw,
  Thermometer,
  Volume2,
  Wifi,
  Zap,
} from "lucide-react";
import { t } from "@/lib/langue";
import type {
  AssistantTopic,
  CommandButton,
  GameSession,
  MediaSource,
  PlanAction,
  TelemetryCard,
  ToggleItem,
  ViewContent,
  ViewId,
} from "./types";

export const app = {
  name: "ONYX",
  tagline: "Windows / Gaming",
  demoLabel: "Démo",
  demoHint: "Valeurs simulées : rien n'est lu ni modifié sur ce PC.",
};

export const user = {
  pseudo: "Lucas",
  initials: "L",
  freePlan: "Offre gratuite",
  proPlan: "ONYX Pro",
};

export const ui = {
  hello: t("Bonjour"),
  statusOn: "ONYX est actif sur ton PC.",
  status: t("Ce que ton PC attend, et ce qu'il fait maintenant."),
  account: t("Mon compte"),
  mainNav: t("Navigation principale"),
  statusOff: "ONYX est en veille : tes réglages restent en place.",
  search: t("Rechercher"),
  shortcut: "Ctrl K",
  loading: t("Lecture de ton PC…"),
  retry: t("Réessayer"),
  online: t("En ligne"),
  offline: t("Hors ligne"),
  gameMode: t("Mode jeu"),
  unlock: t("Tout débloquer"),
  unlocked: t("ONYX Pro actif"),
  minimize: t("Réduire"),
  maximize: t("Agrandir ou restaurer"),
  close: t("Fermer"),
  windowDemo: "Dans l'application, ce bouton agit sur la fenêtre. Ici, tu es dans un navigateur.",
  collapse: t("Replier le menu"),
  expand: t("Déplier le menu"),
};

/* ---------- Santé du PC ---------- */

export const health = {
  title: t("Santé du PC"),
  baseScore: 27,
  baseActive: 7,
  activeLabel: (n: number) => `${n} optimisations actives`,
  activeHint: "Relues sur le PC après écriture",
  advancedLabel: t("Options avancées"),
  advancedHint: t("Chaque réglage, ce qu'il change et son annulation"),
  buttonOn: "ONYX est actif",
  buttonOff: "ONYX est en veille",
  /** Le premier palier atteint donne l'état affiché : il suit la note, il n'est pas écrit en dur. */
  levels: [
    { from: 75, label: t("En forme"), tone: "ok" },
    { from: 50, label: t("Correct"), tone: "accent" },
    { from: 0, label: t("À améliorer"), tone: "alerte" },
  ] as const,
};

/* ---------- Plan d'action ---------- */

export const plan = {
  title: t("Plan d'action"),
  visibleCount: 3,
  counter: (n: number) => (n === 0 ? t("Terminé") : t("{0} à faire", n)),
  points: (n: number) => `+${n} pts`,
  emptyTitle: t("Tout est fait"),
  emptyText: t("Rien d'autre à conseiller pour ce PC aujourd'hui."),
  applied: (title: string, gain: number) => `${title} : appliqué en démo, note +${gain}.`,
  revert: t("Tout rétablir"),
  reverted: "Réglages de la démo rétablis.",
  nothingToRevert: "Rien à rétablir : aucun réglage n'a été appliqué.",
  allDone: "Le plan d'action est déjà terminé.",
};

export const planActions: PlanAction[] = [
  {
    id: "mode_jeu",
    title: "Mode jeu de Windows",
    description: "Donne la priorité au jeu affiché au premier plan.",
    points: 3,
    buttonLabel: "Voir",
  },
  {
    id: "plan_alimentation",
    title: "Plan d'alimentation",
    description: "Prends celui qui convient à ton processeur.",
    points: 2,
    buttonLabel: "Choisir",
  },
  {
    id: "capture_fond",
    title: "Capture en arrière-plan",
    description: "Coupe l'enregistrement permanent si tu ne t'en sers pas.",
    points: 3,
    buttonLabel: "Voir",
  },
  {
    id: "demarrage",
    title: "Applications au démarrage",
    description: "Garde seulement celles que tu utilises chaque jour.",
    points: 2,
    buttonLabel: "Choisir",
  },
];

/* ---------- ONYX Pro ---------- */

export const pro = {
  title: "ONYX Pro",
  intro: "ONYX s'occupe de tes réglages à chaque partie. Le diagnostic, les mesures et « Rétablir » restent gratuits.",
  locked: (n: number) => `${n} fonctions à débloquer`,
  lockedHint: t("Profils par jeu, mode jeu automatique, préréglage eSport"),
  features: [
    "Préréglage eSport",
    "Préréglage Benchmark",
    "Optimisation mesurée avant et après",
    "Profils par jeu",
    "Mode jeu automatique",
    "Mode compétition",
    "Overclocking de la carte graphique",
    "Réglages remis après une mise à jour",
  ],
  prices: [
    { value: "29 €", label: "par an" },
    { value: "59 €", label: "à vie" },
  ],
  activate: "Activer dans la démo",
  deactivate: "Revenir à l'offre gratuite",
  note: "Démonstration : aucun paiement n'est demandé.",
  close: "Fermer",
  activated: "ONYX Pro est actif dans la démo.",
  deactivated: "Retour à l'offre gratuite.",
};

/* ---------- En jeu ---------- */

export const inGame = {
  title: t("En jeu"),
  more: { label: t("Voir plus"), command: { type: "view", view: "jeux" } } satisfies CommandButton,
  on: t("Actif"),
  off: t("Coupé"),
  unknown: t("Non lu"),
  pending: t("Application…"),
  locked: (label: string) => t("{0} : fonction ONYX Pro, voir l'offre", label),
};

export const inGameToggles: ToggleItem[] = [
  { id: "viseur", label: "Viseur", icon: Crosshair, defaultOn: false },
  { id: "compteur_fps", label: "Compteur FPS", icon: Gauge, defaultOn: true },
  { id: "filtre_couleur", label: "Filtre de couleur", icon: Palette, defaultOn: false },
  { id: "son_jeu", label: "Son de jeu", icon: Volume2, defaultOn: false },
];

/* ---------- Reprendre ---------- */

/** Ajoute `videoUrl` (WebM ou MP4) pour remplacer le visuel animé. */
export const resume: GameSession & { kicker: string; launched: string; emptyTitle: string; emptyText: string; library: string } = {
  kicker: t("Reprendre"),
  emptyTitle: t("Aucune partie pour l'instant"),
  emptyText: t("Lance un jeu : ONYX notera la partie et tes FPS."),
  library: t("Voir mes jeux"),
  title: "Fortnite",
  subtitle: "Dernière partie hier soir",
  posterUrl: "./media/reprendre.svg",
  metrics: [
    { value: "100", label: "FPS moyens" },
    { value: "1h06", label: "Aujourd'hui" },
  ],
  button: { label: "Jouer", command: { type: "play" } },
  launched: "Dans l'application, Fortnite se lancerait maintenant.",
};

/* ---------- En direct ---------- */

export const live = { title: t("En direct"), hint: t("Relevé toutes les 1,5 s") };

export const telemetryCards: TelemetryCard[] = [
  { key: "cpu", label: t("Processeur"), unit: "%", detail: "8 cœurs, 16 threads", max: 100, icon: Cpu },
  { key: "gpu", label: t("Carte graphique"), unit: "%", detail: "12 Go de mémoire vidéo", max: 100, icon: Activity },
  { key: "ram", label: t("Mémoire"), unit: "%", detail: "32 Go installés", max: 100, icon: MemoryStick },
  { key: "ping", label: "Ping", unit: "ms", detail: "Vers le serveur de jeu", max: 60, icon: Wifi },
  { key: "temp", label: t("Température carte graphique"), unit: "°C", max: 100, icon: Thermometer },
];

/* ---------- Mise à jour ---------- */

export const update = {
  label: t("Mise à jour"),
  version: (v: string) => t("Version {0} disponible", v),
  available: "Version 16.30 disponible",
  downloading: "Téléchargement en cours",
  ready: "Version 16.30 prête, redémarre ONYX",
  button: t("Mettre à jour"),
  restart: "Redémarrer",
  restarted: "Dans l'application, ONYX redémarrerait maintenant.",
  dismiss: t("Masquer la mise à jour"),
};

/* ---------- Mascotte et assistant ---------- */

/** `videoUrl` : WebM avec transparence. `lottieData` : animation Lottie (JSON). Sinon, le logo animé. */
export const mascot: MediaSource & { lottieData?: object; label: string } = {
  label: t("Ouvrir l'assistant"),
};

export const assistant = {
  title: t("Assistant ONYX"),
  hello: t("Une question sur ton PC ? Choisis un sujet."),
  back: t("Autres sujets"),
  ask: t("Poser ma question"),
  close: t("Fermer l'assistant"),
};

export const assistantTopics: AssistantTopic[] = [
  {
    id: "commencer",
    question: t("Par quoi commencer ?"),
    answer: t("Par la première ligne du plan d'action, puis la suivante."),
    button: { label: t("Commencer"), command: { type: "applyNext" } },
  },
  {
    id: "saccades",
    question: t("Mon jeu saccade"),
    answer: t("Regarde d'abord le processeur et la carte graphique en direct : celui qui reste à 100 % limite ton jeu."),
    button: { label: t("Voir le matériel"), command: { type: "view", view: "materiel" } },
  },
  {
    id: "annuler",
    question: t("Puis-je tout annuler ?"),
    answer: t("Oui. L'état d'avant est noté pour chaque réglage, et « Tout rétablir » le remet."),
    button: { label: t("Tout rétablir"), command: { type: "revertAll" } },
  },
  {
    id: "match",
    question: t("Je joue dans cinq minutes"),
    answer: t("Le contrôle d'avant-match vérifie l'écran, le réseau et ce qui tourne en fond."),
    button: { label: t("Vérifier mon PC"), command: { type: "view", view: "match" } },
  },
];

/* ---------- Pages ---------- */

export const views: Partial<Record<ViewId, ViewContent>> = {
  optimiser: {
    title: "Optimiser Windows",
    subtitle: "Les réglages utiles à ce PC, chacun annulable.",
    sections: [
      {
        kind: "toggles",
        title: "Réglages courants",
        items: [
          { id: "animations", label: "Animations réduites", description: "Fenêtres et menus plus directs.", icon: AppWindow, defaultOn: true },
          { id: "notifications", label: "Notifications en jeu", description: "Muettes tant que le jeu est au premier plan.", icon: Bell, defaultOn: true },
          { id: "souris", label: "Accélération de la souris", description: "Coupée : même geste, même distance.", icon: Mouse, defaultOn: true },
          { id: "esport", label: "Préréglage eSport", description: "Tous les réglages de latence en une fois.", icon: Zap, defaultOn: false, pro: true },
        ],
      },
      {
        kind: "rows",
        title: "Tout remettre",
        items: [
          {
            id: "retablir",
            title: "Remettre ce PC comme avant ONYX",
            description: "Défait ce qu'ONYX a changé, et rien d'autre.",
            button: { label: "Rétablir", command: { type: "revertAll" } },
          },
        ],
      },
    ],
  },
  sante: {
    title: "Santé & entretien",
    subtitle: "Ce qui va bien, et ce qu'il faut surveiller.",
    sections: [
      {
        kind: "stats",
        items: [
          { label: "Écrans bleus", value: "0", hint: "sur 30 jours" },
          { label: "Température", value: "61 °C", hint: "maximum en jeu" },
          { label: "Disque principal", value: "96 %", hint: "de vie restante" },
        ],
      },
      {
        kind: "rows",
        title: "Contrôles",
        items: [
          { id: "stabilite", title: "Stabilité et plantages", description: "Écrans bleus, erreurs graphiques et arrêts inattendus.", meta: "Rien à signaler" },
          { id: "programmes", title: "Ce qui ralentit le PC", description: "Programmes qui consomment des ressources en fond.", meta: "2 à examiner", button: { label: "Examiner", command: { type: "view", view: "materiel" } } },
          { id: "disques", title: "Santé des disques", description: "Informations SMART et espace disponible.", meta: "Correcte", button: { label: "Ouvrir", command: { type: "view", view: "stockage" } } },
        ],
      },
    ],
  },
  stockage: {
    title: "Nettoyage & disques",
    subtitle: "Libère de l'espace sans toucher à tes fichiers.",
    sections: [
      {
        kind: "stats",
        items: [
          { label: "Disque C", value: "412 Go", hint: "libres sur 1 To" },
          { label: "Fichiers temporaires", value: "3,8 Go", hint: "récupérables" },
          { label: "Jeux installés", value: "286 Go", hint: "répartis sur 9 jeux" },
        ],
      },
      {
        kind: "rows",
        title: "Opérations",
        items: [
          { id: "temporaires", title: "Fichiers temporaires", description: "Ceux de Windows et des applications.", button: { label: "Nettoyer", command: { type: "notice", text: "Démo : aucun fichier n'a été supprimé." } } },
          { id: "trim", title: "Optimisation des disques", description: "TRIM sur les SSD, défragmentation sur les disques durs.", button: { label: "Lancer", command: { type: "notice", text: "Démo : l'outil de Windows n'a pas été lancé." } } },
        ],
      },
    ],
  },
  jeux: {
    title: "Mes jeux",
    subtitle: "Ta bibliothèque et ce qui s'affiche pendant la partie.",
    sections: [
      { kind: "toggles", title: "Pendant la partie", items: inGameToggles },
      {
        kind: "rows",
        title: "Bibliothèque",
        items: [
          { id: "fortnite", title: "Fortnite", description: "Epic Games", meta: "1 h 06 aujourd'hui", button: { label: "Jouer", command: { type: "play" } } },
          { id: "cyberpunk", title: "Cyberpunk 2077", description: "Steam", meta: "Il y a 4 jours", button: { label: "Mesurer", command: { type: "view", view: "performances" } } },
          { id: "bo6", title: "Black Ops 6", description: "Battle.net", meta: "Il y a 9 jours", button: { label: "Mesurer", command: { type: "view", view: "performances" } } },
        ],
      },
    ],
  },
  visee: {
    title: "Entraînement visée",
    subtitle: "Une minute par exercice, tes records gardés.",
    sections: [
      {
        kind: "stats",
        items: [
          { label: "Cibles", value: "84", hint: "touchées, ton record" },
          { label: "Suivi", value: "71 %", hint: "du temps sur la cible" },
          { label: "Réflexes", value: "212 ms", hint: "temps médian" },
        ],
      },
      {
        kind: "rows",
        title: "Exercices",
        items: [
          { id: "cibles", title: "Cibles", description: "Touche chaque point avant qu'il disparaisse.", button: { label: "Lancer", command: { type: "notice", text: "L'exercice s'ouvre dans l'application ONYX." } } },
          { id: "suivi", title: "Suivi", description: "Garde le viseur sur une cible en mouvement.", button: { label: "Lancer", command: { type: "notice", text: "L'exercice s'ouvre dans l'application ONYX." } } },
        ],
      },
    ],
  },
  match: {
    title: "Prêt pour le match",
    subtitle: "Le contrôle rapide à faire avant de jouer.",
    sections: [
      {
        kind: "rows",
        title: "Vérifications",
        items: [
          { id: "ecran", title: "Fréquence de l'écran", description: "Réglée au maximum de ton écran.", meta: "240 Hz" },
          { id: "reseau", title: "Réseau", description: "Connexion filaire, aucune perte.", meta: "En ordre" },
          { id: "fond", title: "Programmes en fond", description: "Le mode jeu ferme ceux que tu as choisis.", meta: "2 ouverts", button: { label: "Mode jeu", command: { type: "toggleGameMode" } } },
        ],
      },
      { kind: "telemetry", title: "Ton PC maintenant" },
    ],
  },
  performances: {
    title: "Performances",
    subtitle: "Avant, après, sans deviner.",
    sections: [
      {
        kind: "stats",
        items: [
          { label: "FPS moyens", value: "100", hint: "dernière partie" },
          { label: "1 % les plus bas", value: "74", hint: "ce que tu ressens" },
          { label: "Temps d'image", value: "10,0 ms", hint: "en moyenne" },
        ],
      },
      {
        kind: "rows",
        title: "Mesures",
        items: [
          { id: "mesure", title: "Mesurer une partie", description: "Même scène, même durée, pour une comparaison honnête.", button: { label: "Mesurer", command: { type: "notice", text: "Démo : aucune mesure n'a été lancée." } } },
          { id: "preuve", title: "Optimiser et mesurer", description: "Garde ce qui aide, annule ce qui fait perdre.", meta: "Pro", button: { label: "Découvrir", command: { type: "openPro" } } },
        ],
      },
    ],
  },
  materiel: {
    title: "Mon PC",
    subtitle: "La fiche de ton matériel, en direct.",
    sections: [
      {
        kind: "rows",
        title: "Aller plus loin",
        items: [
          { id: "releves", title: "Courbes et mémoire automatique", description: "Processeur, carte graphique et mémoire sur deux minutes.", button: { label: "Ouvrir", command: { type: "view", view: "releves" } } },
        ],
      },
    ],
  },
  releves: {
    title: "Courbes et mémoire automatique",
    subtitle: "Ce que fait ton PC, seconde après seconde.",
    sections: [{ kind: "telemetry", title: "En direct" }],
  },
  "bons-plans": {
    title: "Bons plans",
    subtitle: "Les prix des jeux que tu suis.",
    sections: [
      {
        kind: "rows",
        title: "Jeux suivis",
        items: [
          { id: "suivi1", title: "Cyberpunk 2077", description: "Alerte sous 25 €", meta: "Alerte posée", button: { label: "Modifier", command: { type: "notice", text: "Le seuil se règle dans l'application ONYX." } } },
          { id: "suivi2", title: "Black Ops 6", description: "Alerte sous 40 €", meta: "Alerte posée", button: { label: "Modifier", command: { type: "notice", text: "Le seuil se règle dans l'application ONYX." } } },
        ],
      },
    ],
  },
  outils: {
    title: "Outils avancés",
    subtitle: "Pour aller plus loin, réglage par réglage.",
    sections: [
      {
        kind: "toggles",
        title: "Affichage",
        items: [
          { id: "detail_registre", label: "Clés de registre", description: "Montre ce que chaque réglage écrit.", icon: Eye, defaultOn: false },
          { id: "surimpression", label: "Fenêtre par-dessus le jeu", description: "Sans injection : l'anticheat ne voit qu'une fenêtre.", icon: Monitor, defaultOn: true },
          { id: "reapplication", label: "Réglages remis", description: "Après une mise à jour de Windows.", icon: RefreshCw, defaultOn: false, pro: true },
        ],
      },
      {
        kind: "rows",
        title: "Raccourcis",
        items: [
          { id: "palette", title: "Recherche rapide", description: "Toutes les pages et actions au clavier.", meta: "Ctrl K", button: { label: "Ouvrir", command: { type: "openPalette" } } },
        ],
      },
    ],
  },
  assistant: {
    title: "Assistant / Guide",
    subtitle: "Les réponses courtes aux questions fréquentes.",
    sections: [
      {
        kind: "rows",
        title: "Questions fréquentes",
        items: assistantTopics.map((t) => ({ id: t.id, title: t.question, description: t.answer, button: t.button })),
      },
      {
        kind: "rows",
        title: "Poser une question",
        items: [{ id: "bulle", title: "Ouvrir la bulle", description: "Elle reste disponible en bas à droite, sur chaque page.", button: { label: "Ouvrir", command: { type: "openAssistant" } } }],
      },
    ],
  },
  collection: {
    title: "Collection",
    subtitle: "Tes badges, gagnés en jouant.",
    sections: [
      {
        kind: "stats",
        items: [
          { label: "Niveau", value: "7", hint: "Challenger" },
          { label: "Badges", value: "12", hint: "sur 40" },
          { label: "Série", value: "3", hint: "semaines actives" },
        ],
      },
      {
        kind: "rows",
        title: "Défis de la semaine",
        items: [
          { id: "jours", title: "Joue 3 jours différents", description: "Des parties d'au moins 10 minutes.", meta: "2 / 3" },
          { id: "record", title: "Bats un record de visée", description: "Fais mieux que ton meilleur score.", meta: "0 / 1", button: { label: "S'entraîner", command: { type: "view", view: "visee" } } },
          { id: "bilan", title: "Fais le bilan de ton PC", description: "Une note sur 100 et ce qu'il faut surveiller.", meta: "1 / 1", button: { label: "Revoir", command: { type: "view", view: "sante" } } },
        ],
      },
    ],
  },
  compte: {
    title: "Mon compte",
    subtitle: "Ton offre et l'état d'ONYX.",
    sections: [
      {
        kind: "rows",
        title: "Offre",
        items: [
          { id: "offre", title: "ONYX Pro", description: "29 € par an ou 59 € à vie.", button: { label: "Voir l'offre", command: { type: "openPro" } } },
        ],
      },
      {
        kind: "toggles",
        title: "Application",
        items: [
          { id: "demarrage_auto", label: "Ouvrir avec Windows", description: "Réduit dans la zone de notification.", icon: Power, defaultOn: false },
          { id: "resume_hebdo", label: "Résumé de la semaine", description: "Une notification le dimanche.", icon: Bell, defaultOn: true },
        ],
      },
    ],
  },
};
