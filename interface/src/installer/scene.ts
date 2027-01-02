import { debit, reste, taille, type UpdateSnapshot } from "@/services/updater/contract";
import { t } from "@/lib/langue";
import type { MascotState } from "@/store/mascotStore";
import { economie } from "./phase";
import type { VarianteNix } from "./releasePack/releasePackSchema";

/** L'état en deux ou trois mots, pour l'en-tête. */
export function etatCourt(s: UpdateSnapshot): string {
  switch (s.state) {
    case "checking":
      return t("Recherche");
    case "available":
      return t("Disponible");
    case "downloading":
      return t("Téléchargement");
    case "paused":
      return t("En pause");
    case "verifying":
      return t("Contrôle du fichier");
    case "ready":
      return t("Prête à installer");
    case "deferred-in-game":
      return t("Partie en cours");
    case "installing":
      return s.waitingForUac ? t("Accord de Windows attendu") : t("Installation");
    case "error":
      return s.errorCode === "empreinte" || s.errorCode === "signature" || s.errorCode === "incomplet" ? t("Fichier refusé") : s.errorCode === "espace" ? t("Place insuffisante") : s.errorCode === "installation" ? t("Installation arrêtée") : t("Interrompue");
    default:
      return t("À jour");
  }
}

/** Au repos, NIX prend l'allure choisie par la version ; dès qu'il se passe quelque chose, il le montre. */
const AU_REPOS: Record<VarianteNix, MascotState> = { standard: "update-available", overdrive: "new-pb", stealth: "update-deferred-in-game", celebration: "streak-milestone" };

export function visage(s: UpdateSnapshot, variante: VarianteNix): MascotState {
  switch (s.state) {
    case "checking":
      return "update-checking";
    case "downloading":
      return "update-downloading";
    case "verifying":
    case "installing":
      return "update-verifying";
    case "ready":
      return "update-ready";
    case "deferred-in-game":
      return "update-deferred-in-game";
    case "error":
      return "update-error";
    case "paused":
      return "idle";
    default:
      return AU_REPOS[variante];
  }
}

export interface Cellule {
  label: string;
  /** Null : donnée que personne n'a mesurée ou fournie, affichée par un tiret. */
  value: string | null;
}

/** Les quatre relevés du rail. Aucun n'est estimé ici : tout vient de la photo envoyée par ONYX. */
export function telemetrie(s: UpdateSnapshot): Cellule[] {
  const enCours = s.state === "downloading";
  const commence = enCours || s.state === "paused" || s.state === "verifying" || s.state === "ready" || s.state === "deferred-in-game" || s.state === "installing";
  const gain = economie(s.totalBytes, s.fullBytes);
  return [
    { label: t("Reçu"), value: commence ? `${s.percent} %` : null },
    { label: t("Débit"), value: enCours ? debit(s.bytesPerSecond) : null },
    gain === null ? { label: t("Taille"), value: s.totalBytes > 0 ? taille(s.totalBytes) : null } : { label: t("Delta économisé"), value: `${gain} %` },
    { label: t("Temps restant"), value: enCours ? reste(s.etaSeconds) : null },
  ];
}

/** « 18 Mo / 142 Mo — 87 % économisés », seulement si le manifeste donne la taille complète. */
export function phraseDelta(s: UpdateSnapshot): string | null {
  const gain = economie(s.totalBytes, s.fullBytes);
  return gain === null || s.fullBytes === null ? null : t("{0} / {1} — {2} % économisés", taille(s.totalBytes), taille(s.fullBytes), gain);
}
