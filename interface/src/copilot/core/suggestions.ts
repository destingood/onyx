import { t } from "@/lib/langue";
import { DISQUE_PLEIN } from "@/store/mascotStore";
import { enJeu } from "./gameAware";

/** Ce que la page a déjà lu. `null` : pas lu, donc rien à en dire. */
export interface Lus {
  partie: boolean;
  modeJeu: boolean;
  disques: readonly { nom: string; occupe: number }[];
  /** Date de la dernière partie de visée, en ms. */
  visee: number | null;
  majPrete: boolean;
  /** Un jeu est connu et peut se relancer. */
  jeu: boolean;
}

export interface Suggestion {
  id: string;
  /** La phrase envoyée, mot pour mot : elle se comprend sans IA. */
  phrase: string;
  /** Vient d'un état lu, pas de la liste de départ. */
  raison: string | null;
}

const RECENT = 3_600_000;
const MAX = 4;

export function suggere(l: Lus, maintenant: number): Suggestion[] {
  const s: Suggestion[] = [];
  if (enJeu(l)) {
    if (l.modeJeu && !l.partie) s.push({ id: "jeu-off", phrase: t("Coupe le mode jeu"), raison: t("Le Mode Jeu est actif") });
    s.push({ id: "etat", phrase: t("État de mon PC"), raison: null });
    return s;
  }
  const plein = l.disques.find((d) => d.occupe > DISQUE_PLEIN);
  if (plein) s.push({ id: "nettoie", phrase: t("Nettoie les fichiers temporaires"), raison: t("Disque {0} rempli à {1} %", plein.nom, plein.occupe) });
  if (l.visee !== null && maintenant - l.visee < RECENT) s.push({ id: "visee", phrase: t("Analyse ma visée"), raison: t("Tu viens de t'entraîner") });
  if (l.majPrete) s.push({ id: "maj", phrase: t("Où en est la mise à jour ?"), raison: t("Une version est prête") });
  if (l.jeu) s.push({ id: "jeu-on", phrase: t("Active le mode jeu"), raison: t("Avant ta partie") });
  const depart: Suggestion[] = [
    { id: "etat", phrase: t("État de mon PC"), raison: null },
    { id: "place", phrase: t("Combien de place reste-t-il sur mes disques ?"), raison: null },
    { id: "sensi", phrase: t("Convertis ma sensi vers CS2"), raison: null },
    { id: "gratuits", phrase: t("Quels jeux sont gratuits ?"), raison: null },
  ];
  return [...s, ...depart].slice(0, MAX);
}
