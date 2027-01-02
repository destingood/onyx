import { JEUX } from "@/aim/balistique";
import { enJeu } from "./gameAware";
import { interdit, simplifie } from "./safety";
import type { CopilotContextSnapshot, Niveau } from "./types";

/** Une commande directe : l'outil à appeler et ses paramètres. Aucune IA, aucun réseau. */
export interface Direct {
  outil: string;
  entree: Record<string, unknown>;
}

const SURNOMS: [RegExp, string][] = [
  [/\b(?:valorant|valo)\b/, "Valorant"],
  [/\b(?:cs ?2|cs ?go|csgo|counter[- ]?strike(?: 2)?)\b/, "Counter-Strike 2"],
  [/\b(?:apex(?: legends)?)\b/, "Apex Legends"],
  [/\b(?:overwatch(?: 2)?|ow ?2?)\b/, "Overwatch 2"],
  [/\b(?:call of duty|cod|warzone|black ops(?: \d)?)\b/, "Call of Duty"],
  [/\b(?:r6|rainbow six(?: siege)?|siege)\b/, "Rainbow Six Siege"],
  [/\b(?:fortnite|fn)\b/, "Fortnite"],
  [/\b(?:marvel rivals|rivals)\b/, "Marvel Rivals"],
];

/** Jeux cités, dans l'ordre de la phrase. */
export function jeuxCites(phrase: string): string[] {
  const s = simplifie(phrase);
  const trouves: { nom: string; a: number }[] = [];
  for (const [motif, nom] of SURNOMS) {
    const m = motif.exec(s);
    if (m) trouves.push({ nom, a: m.index });
  }
  for (const j of JEUX) {
    const a = s.indexOf(simplifie(j.nom));
    if (a >= 0 && !trouves.some((x) => x.nom === j.nom)) trouves.push({ nom: j.nom, a });
  }
  return trouves.sort((x, y) => x.a - y.a).map((x) => x.nom);
}

const nombre = (s: string | undefined): number | undefined => (s === undefined ? undefined : Number(s.replace(",", ".")));

function sensibilite(s: string): Direct | null {
  if (!/\b(?:sensi\w*|sens|sensitivity|convert\w*|cm ?\/? ?360)\b/.test(s)) return null;
  const jeux = jeuxCites(s);
  if (jeux.length === 0) return null;
  const dpi = nombre(/(\d{3,5})\s*dpi/.exec(s)?.[1] ?? /dpi\s*(?:de|a|:|=|of)?\s*(\d{3,5})/.exec(s)?.[1]);
  // Les chiffres des noms de jeux (CS2, OW2, R6) ne sont pas une sensibilité.
  const nu = SURNOMS.reduce((x, [motif]) => x.replace(new RegExp(motif.source, "g"), " "), s).replace(/\d{3,5}\s*dpi|dpi\s*(?:de|a|:|=|of)?\s*\d{3,5}|360/g, " ");
  const sens = nombre(/(?<![\d.,])(\d{1,2}(?:[.,]\d{1,5})?)(?![\d.,]*\d)/.exec(nu)?.[1]);
  return { outil: "convert_sensitivity", entree: { ...(jeux.length > 1 ? { de: jeux[0], vers: jeux[1] } : { vers: jeux[0] }), ...(sens ? { sens } : {}), ...(dpi ? { dpi } : {}) } };
}

const ACTIVE = /\b(?:active|allume|lance|demarre|mets|enable|start|turn on|on)\b/;
const COUPE = /\b(?:desactive|coupe|eteins|arrete|quitte|stop|disable|turn off|off)\b/;

const REGLES: { si: RegExp; donne: (s: string) => Direct | null }[] = [
  { si: /\b(?:espace|place|disques?|stockage|ssd|disk|drive|storage|free space)\b/, donne: (s) => (/\b(?:libre|reste|combien|plein|etat|espace|place|free|left|full|space|status|check|sante)\b/.test(s) && !/nettoi|clean|vide/.test(s) ? { outil: "get_disk_status", entree: {} } : null) },
  { si: /\b(?:mode jeu|mode gaming|game mode|gaming mode)\b/, donne: (s) => (COUPE.test(s) ? { outil: "propose_profile_switch", entree: { modeJeu: false } } : ACTIVE.test(s) || s.split(" ").length <= 2 ? { outil: "propose_profile_switch", entree: { modeJeu: true } } : null) },
  { si: /\b(?:nettoi\w*|nettoy\w*|clean\w*|vide\w*)\b.*\b(?:cache|caches|temporaires?|temp|pc|disque|disk|fichiers|files)\b|^(?:nettoie|clean up|nettoyage)$/, donne: () => ({ outil: "propose_cleanup_plan", entree: {} }) },
  { si: /\b(?:bons? plans?|deals?|promos?|jeux? (?:sont |est )?gratuits?|free games?|games? (?:are|is) free|offres?)\b/, donne: (s) => {
      if (/\b(?:alerte|alert|previens)\b/.test(s)) return null;
      const budget = nombre(/(?:moins de|sous|max(?:imum)?|budget(?: de)?|under|below)\s*(\d{1,3}(?:[.,]\d{1,2})?)/.exec(s)?.[1]);
      return { outil: "search_deals", entree: { ...(/gratuit|free/.test(s) ? { gratuits: true } : {}), ...(budget ? { budget } : {}) } };
    } },
  { si: /\b(?:mises? a jour|maj|updates?|nouvelle version|new version)\b/, donne: (s) => (/\b(?:pilotes?|drivers?|windows|jeux?|games?)\b/.test(s) ? null : { outil: "get_update_status", entree: {} }) },
  { si: /\b(?:actus?|actualites?|news|nouvelles)\b/, donne: () => ({ outil: "get_filtered_news", entree: {} }) },
  { si: /\b(?:ma config|mon pc|mes specs|my specs|my pc|ma configuration|temperatures?|etat du pc|quel processeur|quelle carte graphique)\b/, donne: (s) => (s.split(" ").length <= 7 ? { outil: "get_system_snapshot", entree: {} } : null) },
  { si: /\b(?:visee|aim|precision)\b/, donne: (s) => (/\b(?:routine|entrainement|entraine|training|warm ?up|echauffement)\b/.test(s) ? { outil: "propose_aim_routine", entree: {} } : /\b(?:faiblesse|faible|stats?|progres|bilan|analy\w*|weak\w*|resultats?)\b/.test(s) ? { outil: "get_aim_analytics", entree: {} } : null) },
  { si: /\b(?:demarrage|startup)\b/, donne: (s) => (/\b(?:programmes?|applis?|apps?|programs?|liste|list|quoi|what)\b/.test(s) ? { outil: "list_startup_items", entree: {} } : null) },
  { si: /\bprofil\b.*\b(?:jeu|en jeu|actif|viseur)\b|\bin-?game profile\b/, donne: (s) => (ACTIVE.test(s) ? null : { outil: "get_in_game_profile", entree: {} }) },
];

/** « Retiens que mon DPI est 800 » : le joueur dicte lui-même ce qui entre en mémoire. */
function memoire(phrase: string): Direct | null {
  const m = /^\s*(?:retiens|note|souviens-toi|rappelle-toi|remember|keep in mind)(?:\s+bien)?\s*(?:que\s+|qu['’]|that\s+|:\s*)(.+)$/is.exec(phrase);
  const fait = m?.[1]?.trim().replace(/[.!]+$/, "");
  if (!fait) return null;
  const sujet = /^(?:mon|ma|mes|my)\s+(.{1,50}?)\s+(?:est|sont|is|are)\s+(.+)$/is.exec(fait);
  return { outil: "remember_fact", entree: sujet ? { cle: sujet[1], valeur: sujet[2]!.slice(0, 300) } : { valeur: fait.slice(0, 300) } };
}

/** Reconnaît une commande directe. Une phrase longue ou à plusieurs demandes n'en est pas une : elle va à l'IA, sinon au moteur à règles. */
export function routeDirect(phrase: string): Direct | null {
  const quoi = interdit(phrase);
  if (quoi) return { outil: "blocked_action", entree: { quoi } };
  const note = memoire(phrase);
  if (note) return note;
  const s = simplifie(phrase).replace(/[?!.]+$/g, "").trim();
  if (s.length === 0 || s.length > 110 || /\b(?:pourquoi|why|explique|explain|comment faire)\b/.test(s)) return null;
  const sensi = sensibilite(s);
  if (sensi) return sensi;
  for (const r of REGLES) {
    if (!r.si.test(s)) continue;
    const d = r.donne(s);
    if (d) return d;
  }
  return null;
}

export interface EtatMoteurs {
  mode: "direct" | "auto" | "local" | "cloud";
  localPret: boolean;
  cloudPret: boolean;
}

export interface Trajet {
  niveaux: Niveau[];
  /** Pourquoi l'IA locale est écartée, à dire au joueur. */
  note: "partie" | null;
}

/** Moteurs à essayer, dans l'ordre, une fois les commandes directes écartées. Le niveau 0 ferme toujours la liste. */
export function trajet(m: EtatMoteurs, c: Pick<CopilotContextSnapshot, "partie" | "modeJeu">): Trajet {
  const jeu = enJeu(c);
  const veutLocal = m.mode === "local" || m.mode === "auto";
  const niveaux: Niveau[] = [];
  if (veutLocal && m.localPret && !jeu) niveaux.push("local");
  if ((m.mode === "cloud" || m.mode === "auto") && m.cloudPret) niveaux.push("cloud");
  return { niveaux: [...niveaux, "direct"], note: jeu && m.mode === "local" ? "partie" : null };
}
