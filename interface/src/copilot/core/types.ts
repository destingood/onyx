import type { z } from "zod";
import type { ViewId } from "@/data/types";

/** Mêmes noms que `Copilote.Code` en C#, qui a le dernier mot. */
export type ToolRiskTier = "read" | "reversible-write" | "privileged-write" | "blocked";
export type Niveau = "direct" | "local" | "cloud";

export interface ApprovalRequest {
  /** Ticket à usage unique rendu par ONYX, ou numéro d'une écriture propre à la page. */
  ticket: string;
  outil: string;
  titre: string;
  avant: string;
  apres: string;
  detail: string | null;
  risque: ToolRiskTier;
  /** Une annulation existe vraiment. */
  retour: boolean;
  /** Date limite, en ms. */
  expire: number;
  /** La demande vient d'un tour où un texte externe a été lu. */
  externe: boolean;
  etat: "attente" | "encours" | "fait" | "partiel" | "echec" | "refuse" | "annule" | "expire";
  bilan: string | null;
  /** Ligne du journal à citer pour annuler. */
  rollback: RollbackToken | null;
  /** Page à montrer une fois l'action faite. */
  ouvre?: ViewId;
}

export interface RollbackToken {
  id: string;
  /** « page » : écriture propre à la page (routine, profil de souris) ; « onyx » : journal tenu par C#. */
  ou: "page" | "onyx";
  /** Écriture de la page : l'état d'avant, pour annuler même après un redémarrage. */
  donnees?: string;
}

export interface DisqueLu {
  nom: string;
  libreGo: number;
  totalGo: number;
  pris: number;
  type: string | null;
  systeme: boolean;
}

export interface OffreLue {
  id: string;
  nom: string;
  prix: string;
  gratuit: boolean;
  boutique: string;
  /** Nature du vendeur, établie par ONYX ; « inconnu » se dit, il ne se devine pas. */
  vendeur: "officiel" | "agree" | "inconnu";
  remise: number;
  suivable: boolean;
}

export interface ConversionSensi {
  de: string;
  vers: string;
  dpi: number;
  sens: number;
  resultat: number;
  cm: number;
}

export type CopilotBlock =
  | { type: "texte"; texte: string }
  | { type: "accord"; demande: ApprovalRequest }
  | { type: "disques"; disques: DisqueLu[] }
  | { type: "sensi"; conversion: ConversionSensi }
  | { type: "visee"; faible: string | null; fort: string | null; notes: { axe: string; note: number | null }[]; parties: number }
  | { type: "offres"; offres: OffreLue[] }
  | { type: "actus"; titres: { titre: string; source: string; age: string | null }[] }
  | { type: "maj"; etat: string; actuelle: string; proposee: string | null }
  | { type: "bloque"; quoi: string; raison: string }
  | { type: "systeme"; lignes: { nom: string; valeur: string }[] }
  | { type: "bouton"; libelle: string; vue: ViewId };

export interface Telemetrie {
  niveau: Niveau;
  moteur: string | null;
  ms: number;
  /** Jetons facturés : donnés par le fournisseur, jamais estimés. */
  jetons: { entree: number; sortie: number } | null;
  /** L'IA n'a pas répondu, le niveau 0 a pris la suite : pourquoi. */
  repli: string | null;
}

export interface CopilotMessage {
  id: string;
  role: "joueur" | "nix";
  date: number;
  blocs: CopilotBlock[];
  telemetrie: Telemetrie | null;
  /** Réponse encore en train d'arriver. */
  flux: boolean;
}

export interface CopilotContextSnapshot {
  partie: boolean;
  modeJeu: boolean;
  vue: string;
  langue: "fr" | "en";
}

/** Ce qu'un outil rend : un texte court pour l'IA, des cartes pour le joueur. */
export interface Resultat {
  /** « indisponible » : la source n'a pas répondu. Le texte dit laquelle, aucune valeur ne la remplace. */
  etat: "ok" | "indisponible" | "bloque";
  /** Pour le joueur, dans sa langue. */
  phrase: string;
  /** Pour l'IA : les valeurs lues. Absent : la phrase suffit. */
  donnees?: string;
  blocs: CopilotBlock[];
  /** Contient du texte écrit hors d'ONYX. */
  externe?: boolean;
}

export interface ToolDefinition<S extends z.ZodType = z.ZodType> {
  nom: string;
  description: string;
  risque: ToolRiskTier;
  schema: S;
  /** Schéma déjà prêt (outil d'un serveur MCP) ; sinon il est tiré de zod. */
  jsonSchema?: Record<string, unknown>;
  /** Faux : réservé au niveau 0, jamais montré à une IA. */
  pourIA?: boolean;
  execute: (entree: z.infer<S>, c: CopilotContextSnapshot & { externe: boolean }) => Promise<Resultat>;
}
