import { presets } from "@/installer/releasePack/presets";
import { DEPART, type ReleaseNotes, type UpdateAdapter, type UpdateErrorCode, type UpdateLogEntry, type UpdateSnapshot, type UpdateState, estime, messageDe } from "./contract";

/**
 * Faux cycle de mise à jour, pour le Dev Panel. Chargé seulement derrière __DEV_SIMULATOR__ : le code est absent de la page livrée
 * (vérifié par simulator.test.ts sur le dossier dist).
 */
export const MARQUE = "onyx-simulateur-de-mise-a-jour";

const MO = 1024 * 1024;
const TOTAL = 18 * MO;
const COMPLET = 142 * MO;
/** Assez lent pour que l'attente dépasse dix secondes : l'échauffement se propose. */
const DEBIT = 1.2 * MO;
const notes: UpdateSnapshot["releaseNotes"] = [
  { category: "nouveau", title: "Exemple de nouveauté", text: "Texte d'exemple du simulateur." },
  { category: "perf", title: "Exemple de performance", text: "Texte d'exemple du simulateur." },
  { category: "correctif", title: "Exemple de correctif", text: "Texte d'exemple du simulateur." },
];

let theme = presets[1]!;
let etat: UpdateSnapshot = { ...DEPART, currentVersion: "0.9", lastCheckedAt: "2027-01-02 12:00" };
let horloge: ReturnType<typeof setInterval> | undefined;
const ecoute = new Set<(s: UpdateSnapshot) => void>();

const change = (p: Partial<UpdateSnapshot>) => {
  const suivant = { ...etat, ...p };
  if (p.state && p.state !== etat.state) {
    const ligne: UpdateLogEntry = { at: new Date().toLocaleTimeString("fr-FR"), state: p.state, version: suivant.latestVersion, errorCode: suivant.errorCode };
    suivant.log = [...etat.log, ligne].slice(-40);
  }
  etat = suivant;
  for (const f of ecoute) f(etat);
};
const avance = (pourcent: number): Partial<UpdateSnapshot> => {
  const fait = (TOTAL * pourcent) / 100;
  return { percent: pourcent, transferredBytes: fait, totalBytes: TOTAL, bytesPerSecond: DEBIT, etaSeconds: estime(fait, TOTAL, DEBIT) };
};
const calme = { percent: 0, transferredBytes: 0, bytesPerSecond: 0, etaSeconds: null, errorCode: null, message: null, previousVersion: null, waitingForUac: false, rollback: false, rollbackVersion: null, firstRun: false } as const;
const court = (v: string) => v.replace(/\.0$/, "");
const trouvee = (): Partial<UpdateSnapshot> => ({
  latestVersion: court(theme.version),
  totalBytes: TOTAL,
  fullBytes: COMPLET,
  changedFiles: 37,
  diskFreeBytes: 212 * 1024 * MO,
  sha256: "0123456789abcdef".repeat(4),
  signed: true,
  releaseDate: "2027-01-02",
  releaseNotes: notes,
  pack: JSON.stringify(theme),
});
const ancienne = () => ({ currentVersion: "0.9" });

/** Montre un état figé. « success » : la version vient de changer. */
export function montre(state: UpdateState | "success", p: Partial<UpdateSnapshot> = {}) {
  clearInterval(horloge);
  if (state === "success") change({ ...calme, ...trouvee(), state: "up-to-date", currentVersion: court(theme.version), latestVersion: null, previousVersion: "0.9", rollbackVersion: "0.9", ...p });
  else if (state === "downloading" || state === "paused") change({ ...calme, ...trouvee(), ...ancienne(), ...avance(64), ...(state === "paused" && { bytesPerSecond: 0, etaSeconds: null }), state, ...p });
  else if (state === "error") change({ ...calme, ...trouvee(), ...ancienne(), state, errorCode: "empreinte", message: messageDe("empreinte"), ...p });
  else if (state === "idle" || state === "checking" || state === "up-to-date") change({ ...calme, ...ancienne(), state, latestVersion: null, ...p });
  else change({ ...calme, ...trouvee(), ...ancienne(), state, percent: state === "available" ? 0 : 100, ...p });
}

/** Change d'habillage sans quitter l'étape en cours. */
export function habille(version: string) {
  theme = presets.find((p) => p.version === version) ?? theme;
  const fini = etat.previousVersion !== null;
  change({ ...trouvee(), ...(fini ? { currentVersion: court(theme.version), latestVersion: null } : {}) });
}

function telecharge(depart: number, fin = 100, apres: () => void = controle) {
  clearInterval(horloge);
  change({ ...calme, ...trouvee(), ...ancienne(), ...avance(depart), state: "downloading" });
  horloge = setInterval(() => {
    if (etat.percent < fin) return change(avance(Math.min(fin, etat.percent + 1)));
    clearInterval(horloge);
    apres();
  }, 150);
}
function controle() {
  montre("verifying");
  horloge = setTimeout(() => montre("ready"), 1200);
}
const panne = (code: UpdateErrorCode, p: Partial<UpdateSnapshot> = {}) => montre("error", { errorCode: code, message: messageDe(code), ...p });

export type Scenario = "installation" | "delta" | "uac" | "jeu" | "reseau" | "empreinte" | "espace" | "boot" | "mission" | "retour";

export function joue(s: Scenario) {
  switch (s) {
    case "installation":
      return montre("idle", { firstRun: true });
    case "delta":
      return telecharge(0);
    case "uac":
      return montre("installing", { waitingForUac: true });
    case "jeu":
      return montre("deferred-in-game");
    case "reseau":
      return telecharge(12, 41, () => panne("reseau", avance(41)));
    case "empreinte":
      return telecharge(70, 100, () => {
        montre("verifying");
        horloge = setTimeout(() => panne("empreinte"), 1000);
      });
    case "espace":
      return panne("espace", { diskFreeBytes: 9 * MO });
    case "boot":
    case "mission":
      return montre("success");
    case "retour":
      return panne("installation", { rollbackVersion: "0.8" });
  }
}

export const simulatorAdapter: UpdateAdapter = {
  snapshot: async () => etat,
  listen: (f) => {
    ecoute.add(f);
    return () => void ecoute.delete(f);
  },
  check: async () => {
    montre("checking");
    horloge = setTimeout(() => montre("available"), 1500);
  },
  download: async () => telecharge(etat.state === "paused" || etat.errorCode === "reseau" ? etat.percent : 0),
  pause: async () => {
    clearInterval(horloge);
    change({ state: "paused", bytesPerSecond: 0, etaSeconds: null });
  },
  cancel: async () => montre("available"),
  install: async () => {
    montre("installing");
    horloge = setTimeout(() => montre("success"), 1500);
  },
  rollback: async () => {
    const version = etat.rollbackVersion;
    telecharge(0, 100, () => montre("ready", { rollback: true, latestVersion: version, pack: null, releaseNotes: [] }));
    change({ rollback: true, latestVersion: version, pack: null, releaseNotes: [] });
  },
  skip: async () => montre("idle"),
  notesSeen: async () => change({ previousVersion: null, firstRun: false }),
  option: async (nom, on) => {
    if (nom === "beta") change({ channel: on ? "beta" : "stable" });
    else change({ options: { ...etat.options, [nom === "fond" ? "background" : nom === "jeu" ? "deferInGame" : "autoInstall"]: on } });
    return etat;
  },
  history: async (): Promise<ReleaseNotes[]> => [{ version: "1.01", title: MARQUE, seconds: 15, highlights: notes ?? [], notes: notes ?? [] }],
};
