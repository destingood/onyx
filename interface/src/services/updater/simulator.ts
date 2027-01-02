import { DEPART, type ReleaseNotes, type UpdateAdapter, type UpdateSnapshot, type UpdateState, estime, messageDe } from "./contract";

/**
 * Faux cycle de mise à jour, pour le Dev Panel. Chargé seulement derrière __DEV_SIMULATOR__ : le code est absent de la page livrée
 * (vérifié par simulator.test.ts sur le dossier dist).
 */
export const MARQUE = "onyx-simulateur-de-mise-a-jour";

const TOTAL = 74 * 1024 * 1024;
const DEBIT = 14.2 * 1024 * 1024;
const notes: UpdateSnapshot["releaseNotes"] = [
  { category: "nouveau", title: "Exemple de nouveauté", text: "Texte d'exemple du simulateur." },
  { category: "perf", title: "Exemple de performance", text: "Texte d'exemple du simulateur." },
  { category: "correctif", title: "Exemple de correctif", text: "Texte d'exemple du simulateur." },
];

let etat: UpdateSnapshot = { ...DEPART, currentVersion: "1.00", lastCheckedAt: "2027-01-02 12:00" };
let horloge: ReturnType<typeof setInterval> | undefined;
const ecoute = new Set<(s: UpdateSnapshot) => void>();

const change = (p: Partial<UpdateSnapshot>) => {
  etat = { ...etat, ...p };
  for (const f of ecoute) f(etat);
};
const avance = (pourcent: number): Partial<UpdateSnapshot> => {
  const fait = (TOTAL * pourcent) / 100;
  return { percent: pourcent, transferredBytes: fait, totalBytes: TOTAL, bytesPerSecond: DEBIT, etaSeconds: estime(fait, TOTAL, DEBIT) };
};
const calme = { percent: 0, transferredBytes: 0, bytesPerSecond: 0, etaSeconds: null, errorCode: null, message: null, previousVersion: null } as const;
const trouvee = { latestVersion: "1.01", totalBytes: TOTAL, releaseDate: "2027-01-02", releaseNotes: notes };

/** Montre un état figé. « success » : la version vient de changer. */
export function montre(state: UpdateState | "success") {
  clearInterval(horloge);
  if (state === "success") change({ ...calme, state: "up-to-date", currentVersion: "1.01", latestVersion: null, previousVersion: "1.00" });
  else if (state === "downloading") change({ ...calme, ...trouvee, ...avance(64), state, currentVersion: "1.00" });
  else if (state === "error") change({ ...calme, ...trouvee, state, currentVersion: "1.00", errorCode: "empreinte", message: messageDe("empreinte") });
  else if (state === "idle" || state === "checking" || state === "up-to-date") change({ ...calme, state, currentVersion: "1.00", latestVersion: null });
  else change({ ...calme, ...trouvee, state, currentVersion: "1.00", percent: state === "available" ? 0 : 100 });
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
  download: async () => {
    montre("available");
    change({ ...avance(0), state: "downloading" });
    horloge = setInterval(() => {
      if (etat.percent < 100) return change(avance(Math.min(100, etat.percent + 2)));
      montre("verifying");
      horloge = setTimeout(() => montre("ready"), 1200);
    }, 120);
  },
  cancel: async () => montre("available"),
  install: async () => {
    montre("installing");
    horloge = setTimeout(() => montre("success"), 1500);
  },
  skip: async () => montre("idle"),
  notesSeen: async () => change({ previousVersion: null }),
  option: async (nom, on) => {
    if (nom === "beta") change({ channel: on ? "beta" : "stable" });
    else change({ options: { ...etat.options, [nom === "fond" ? "background" : nom === "jeu" ? "deferInGame" : "autoInstall"]: on } });
    return etat;
  },
  history: async (): Promise<ReleaseNotes[]> => [{ version: "1.01", title: MARQUE, seconds: 15, highlights: notes ?? [], notes: notes ?? [] }],
};
