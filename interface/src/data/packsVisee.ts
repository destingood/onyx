import type { Etape, Pack, Playlist, Sons } from "@/aim/plugins";
import type { Categorie } from "@/aim/types";
import { t } from "@/lib/langue";
import { MODE_NEUTRE } from "./modesVisee";

const etape = (mode: string, secondes: number): Etape => ({ mode, secondes, difficulte: "moyen" });

export const PLAYLISTS: readonly Playlist[] = [
  {
    id: "warmup-5",
    nom: t("Warm-up Express 5 min"),
    description: t("Un peu de tout avant la première partie."),
    etapes: [etape("grille-3", 60), etape("suivi-fluide", 60), etape("micro-flick", 60), etape("target-switch", 60), etape("reflexe", 60)],
  },
  {
    id: "valorant-10",
    nom: t("Aim Valorant 10 min"),
    description: t("Têtes, angles et sorties de mur, pour les jeux où un tir suffit."),
    etapes: [etape("micro-flick", 90), etape("tete-seule", 90), etape("hauteur-tete", 90), etape("decal", 90), etape("prefire", 90), etape("tete-un-tir", 90), etape("double-tete", 60)],
  },
  {
    id: "tracking-8",
    nom: t("Tracking Pure 8 min"),
    description: t("Huit minutes viseur collé à la cible."),
    etapes: [etape("suivi-fluide", 90), etape("strafe", 90), etape("vertical", 60), etape("boules", 60), etape("strafe-court", 90), etape("suivi-tete", 90)],
  },
  {
    id: "changement-6",
    nom: t("Changement de cible 6 min"),
    description: t("Vider une cible, sauter sur la suivante."),
    etapes: [etape("target-switch", 90), etape("serie-5", 60), etape("ennemis", 90), etape("multi-vitesse", 60), etape("boules", 60)],
  },
  {
    id: "reaction-5",
    nom: t("Réaction 5 min"),
    description: t("Voir, réagir, tirer. À faire reposé."),
    etapes: [etape("reflexe", 90), etape("flick-eclair", 90), etape("sortie-mur", 60), etape("decal", 60)],
  },
  {
    id: "flick-6",
    nom: t("Flick 6 min"),
    description: t("Du grand geste au petit ajustement."),
    etapes: [etape("flick-large", 90), etape("grille-3", 60), etape("micro-post-flick", 90), etape("retrecit", 60), etape("micro-flick", 60)],
  },
];

/** Un mode par axe : le radar complet en six minutes. */
export const BENCHMARK: Playlist = {
  id: "benchmark",
  nom: t("Benchmark ONYX 6 min"),
  description: t("Un mode par axe, toujours les mêmes, pour comparer dans le temps."),
  etapes: [etape("grille-3", 60), etape("suivi-fluide", 60), etape("target-switch", 60), etape("reflexe", 60), etape("decal", 60), etape("tete-seule", 60)],
};

/** La playlist qui travaille un axe. */
export const ROUTINE: Record<Categorie, string> = {
  clics: "flick-6",
  suivi: "tracking-8",
  changement: "changement-6",
  reaction: "reaction-5",
  decalages: "valorant-10",
  precision: "valorant-10",
};

/** Sons d'origine d'ONYX. */
export const SONS: Sons = {
  corps: { onde: "triangle", freq: 620, freqFin: 520, duree: 0.07, volume: 0.5 },
  tete: { onde: "triangle", freq: 1480, freqFin: 1180, duree: 0.1, volume: 0.6 },
  abattue: { onde: "sine", freq: 880, freqFin: 1320, duree: 0.12, volume: 0.5 },
  rate: { onde: "bruit", freq: 320, freqFin: 200, duree: 0.05, volume: 0.25 },
};

export const PACKS: readonly Pack[] = [
  {
    schemaVersion: 1,
    type: "pack",
    id: "pack-pro-flick",
    nom: t("Pack Pro Flick"),
    description: t("Deux modes de flick exigeants et un enchaînement de 4 min."),
    modes: [
      { ...MODE_NEUTRE, id: "pro-flick-180", nom: t("Flick d'un bord à l'autre"), description: t("La cible saute d'un côté de l'arène à l'autre."), zoneH: 120, zoneV: 12, ecartMin: 60, rayonMin: 0.45, rayonMax: 0.45 },
      { ...MODE_NEUTRE, id: "pro-flick-mini", nom: t("Flick minuscule"), description: t("Des cibles de la taille d'une tête à longue distance."), nombre: 2, zoneH: 46, zoneV: 20, rayonMin: 0.13, rayonMax: 0.17 },
    ],
    playlists: [{ id: "pro-flick-4", nom: t("Pro Flick 4 min"), description: "", etapes: [etape("pro-flick-180", 60), etape("pro-flick-mini", 90), etape("micro-post-flick", 90)] }],
  },
  {
    schemaVersion: 1,
    type: "pack",
    id: "pack-tracking-fluide",
    nom: t("Pack Tracking Fluide"),
    description: t("Deux modes de suivi et un thème d'arène bleu nuit."),
    theme: { nom: t("Nuit fluide"), murs: "#1B2230", sol: "#10151F", lignes: "#232C3D", cible: "#00E5FF" },
    modes: [
      { ...MODE_NEUTRE, id: "fluide-huit", nom: t("Grand balayage"), description: t("Une trajectoire ample, d'un bord à l'autre."), categorie: "suivi", tir: "maintenu", cadence: 20, pv: 0, deplacement: "sinus", vitesse: 5, zoneH: 90, zoneV: 30, rayonMin: 0.5, rayonMax: 0.5 },
      { ...MODE_NEUTRE, id: "fluide-duo", nom: t("Deux boules rapides"), description: t("Deux boules qui filent, à vider l'une après l'autre."), categorie: "suivi", tir: "maintenu", cadence: 20, pv: 30, nombre: 2, deplacement: "lineaire", vitesse: 4.5, zoneH: 70, zoneV: 26, rayonMin: 0.48, rayonMax: 0.48 },
    ],
  },
  {
    schemaVersion: 1,
    type: "pack",
    id: "pack-audio-crisp",
    nom: t("Pack Audio Crisp"),
    description: t("Des sons secs et courts, et un hitmarker plus fin."),
    sons: {
      corps: { onde: "square", freq: 900, freqFin: 700, duree: 0.03, volume: 0.28 },
      tete: { onde: "square", freq: 2100, freqFin: 1700, duree: 0.045, volume: 0.32 },
      abattue: { onde: "triangle", freq: 1400, freqFin: 2200, duree: 0.08, volume: 0.5 },
      rate: { onde: "bruit", freq: 1800, freqFin: 900, duree: 0.025, volume: 0.2 },
    },
    hitmarker: { forme: "croix", taille: 12, couleur: "#FFFFFF", couleurTete: "#F5B942", ms: 90 },
  },
];
