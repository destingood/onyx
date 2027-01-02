import { z } from "zod";
import { langue, t } from "@/lib/langue";

// La CSP de la page interdit « new Function » : zod doit valider sans générer de code.
z.config({ jitless: true });

/** Mêmes noms et même ordre que MajEtat.Nom (src/MajEtat.cs), vérifiés par le banc C#. */
export const ETATS = ["idle", "checking", "up-to-date", "available", "downloading", "paused", "verifying", "ready", "deferred-in-game", "installing", "error"] as const;
export type UpdateState = (typeof ETATS)[number];

export const CODES = ["annule", "reseau", "proxy", "serveur", "limite", "espace", "lien", "incomplet", "empreinte", "signature", "installation", "absente"] as const;
export type UpdateErrorCode = (typeof CODES)[number];

const note = z.object({ category: z.enum(["nouveau", "perf", "correctif"]), title: z.string(), text: z.string() });
export type ReleaseNote = z.infer<typeof note>;

export const snapshotSchema = z.object({
  state: z.enum(ETATS),
  currentVersion: z.string(),
  latestVersion: z.string().nullable(),
  channel: z.enum(["stable", "beta"]),
  percent: z.number().min(0).max(100),
  bytesPerSecond: z.number().min(0),
  transferredBytes: z.number().min(0),
  totalBytes: z.number().min(0),
  etaSeconds: z.number().min(0).nullable(),
  releaseDate: z.string().nullable(),
  releaseNotes: z.array(note).nullable(),
  mandatory: z.boolean(),
  lastCheckedAt: z.string().nullable(),
  errorCode: z.enum(CODES).nullable(),
  /** Déjà écrit pour le joueur, dans sa langue. */
  message: z.string().nullable(),
  /** Version d'avant, tant que les nouveautés de celle-ci n'ont pas été vues. */
  previousVersion: z.string().nullable(),
  /** La signature de l'auteur est exigée, en plus de l'empreinte. */
  signed: z.boolean(),
  /** Empreinte publiée, celle que le fichier reçu doit avoir. */
  sha256: z.string().nullable(),
  /** Taille de l'installateur complet et nombre de fichiers remplacés : seulement si le manifeste les donne. */
  fullBytes: z.number().min(0).nullable(),
  changedFiles: z.number().min(0).nullable(),
  diskFreeBytes: z.number().min(0).nullable(),
  /** Version précédente publiée, vers laquelle revenir ; null si elle n'existe pas ou n'a pas encore été cherchée. */
  rollbackVersion: z.string().nullable(),
  /** La version en cours de traitement est un retour en arrière. */
  rollback: z.boolean(),
  /** Windows attend l'accord de l'utilisateur ; jamais vrai si ONYX est déjà administrateur. */
  waitingForUac: z.boolean(),
  /** Tout premier lancement d'ONYX sur ce PC. */
  firstRun: z.boolean(),
  /** release-pack.json tel que publié ; contrôlé par resolvePack. */
  pack: z.string().max(8192).nullable(),
  /** Étapes franchies, de la plus ancienne à la plus récente. */
  log: z.array(z.object({ at: z.string(), state: z.enum(ETATS), version: z.string().nullable(), errorCode: z.enum(CODES).nullable() })),
  options: z.object({ background: z.boolean(), deferInGame: z.boolean(), autoInstall: z.boolean() }),
});
export type UpdateSnapshot = z.infer<typeof snapshotSchema>;
export type UpdateLogEntry = UpdateSnapshot["log"][number];

export const releaseSchema = z.object({
  version: z.string(),
  title: z.string(),
  seconds: z.number(),
  highlights: z.array(note),
  notes: z.array(note),
});
export type ReleaseNotes = z.infer<typeof releaseSchema>;

export type UpdateOption = "beta" | "fond" | "jeu" | "auto";

export class UpdateError extends Error {
  constructor(
    readonly code: UpdateErrorCode,
    message: string = messageDe(code),
  ) {
    super(message);
  }
}

export function messageDe(code: UpdateErrorCode): string {
  switch (code) {
    case "annule":
      return t("Téléchargement annulé. Rien n'a changé.");
    case "espace":
      return t("Pas assez de place sur le disque pour cette mise à jour.");
    case "empreinte":
    case "incomplet":
      return t("Le fichier reçu n'est pas celui qui a été publié. Il n'a pas été gardé.");
    case "signature":
      return t("La signature du fichier n'est pas celle d'ONYX. Il n'a pas été gardé.");
    case "lien":
      return t("L'adresse de la mise à jour n'est pas sûre. Rien n'a été téléchargé.");
    case "absente":
      return t("Aucune version publiée n'est visible pour le moment.");
    case "installation":
      return t("L'installation n'a pas démarré. Ta version actuelle est intacte.");
    default:
      return t("Le serveur de mise à jour ne répond pas. Vérifie ta connexion.");
  }
}

/** Point de départ avant la première réponse : rien n'est supposé. */
export const DEPART: UpdateSnapshot = {
  state: "idle",
  currentVersion: "",
  latestVersion: null,
  channel: "stable",
  percent: 0,
  bytesPerSecond: 0,
  transferredBytes: 0,
  totalBytes: 0,
  etaSeconds: null,
  releaseDate: null,
  releaseNotes: null,
  mandatory: false,
  lastCheckedAt: null,
  errorCode: null,
  message: null,
  previousVersion: null,
  signed: false,
  sha256: null,
  fullBytes: null,
  changedFiles: null,
  diskFreeBytes: null,
  rollbackVersion: null,
  rollback: false,
  waitingForUac: false,
  firstRun: false,
  pack: null,
  log: [],
  options: { background: false, deferInGame: true, autoInstall: false },
};

export interface UpdateAdapter {
  /** Photo actuelle, puis chaque changement passe par `listen`. */
  snapshot(): Promise<UpdateSnapshot>;
  listen(onChange: (snapshot: UpdateSnapshot) => void): () => void;
  check(): Promise<void>;
  /** Reprend aussi un téléchargement en pause. */
  download(): Promise<void>;
  /** Garde ce qui est déjà reçu. */
  pause(): Promise<void>;
  cancel(): Promise<void>;
  /** Ne fait rien de visible si un jeu tourne : l'état passe à « deferred-in-game ». */
  install(): Promise<void>;
  /** Télécharge et contrôle la version précédente ; elle s'installe ensuite comme une autre. */
  rollback(): Promise<void>;
  skip(): Promise<void>;
  notesSeen(): Promise<void>;
  option(name: UpdateOption, on: boolean): Promise<UpdateSnapshot>;
  history(): Promise<ReleaseNotes[]>;
}

const nombre = (v: number, decimales: number) => v.toLocaleString(langue === "en" ? "en-US" : "fr-FR", { minimumFractionDigits: decimales, maximumFractionDigits: decimales });

const MO = 1024 * 1024;
export function taille(octets: number): string {
  if (octets >= 1024 * MO) return t("{0} Go", nombre(octets / (1024 * MO), 1));
  return t("{0} Mo", nombre(octets / MO, octets >= 100 * MO ? 0 : 1));
}

/** « 14,2 Mo/s » ; rien tant que le débit n'est pas mesuré. */
export function debit(octetsParSeconde: number): string | null {
  return octetsParSeconde < 1 ? null : t("{0}/s", taille(octetsParSeconde));
}

/** « 12 s », « 3 min » ; null si le reste n'est pas connu. */
export function reste(secondes: number | null): string | null {
  if (secondes === null) return null;
  return secondes < 60 ? t("{0} s", Math.max(1, Math.round(secondes))) : t("{0} min", Math.ceil(secondes / 60));
}

/** Seconds restantes d'après le débit mesuré ; null sans débit ou sans taille connue. */
export function estime(fait: number, total: number, octetsParSeconde: number): number | null {
  return octetsParSeconde < 1 || total <= 0 ? null : Math.ceil(Math.max(0, total - fait) / octetsParSeconde);
}

/** Compare « 16.34 », « v16.35.1 »… champ par champ ; une version illisible n'est jamais plus récente. */
export function plusRecente(a: string, b: string): boolean {
  const lit = (v: string) => /^v?(\d+(?:\.\d+)*)/.exec(v)?.[1]?.split(".").map(Number);
  const x = lit(a);
  const y = lit(b);
  if (!x || !y) return false;
  for (let i = 0; i < Math.max(x.length, y.length); i++) {
    const d = (x[i] ?? 0) - (y[i] ?? 0);
    if (d !== 0) return d > 0;
  }
  return false;
}
