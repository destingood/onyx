import { create } from "zustand";
import { DEPART, debit, type ReleaseNotes, reste, taille, type UpdateAdapter, type UpdateOption, type UpdateSnapshot } from "@/services/updater/contract";
import { t } from "@/lib/langue";

export type UpdateGesture = "check" | "download" | "pause" | "install" | "cancel" | "rollback";

/** Le même résumé sert au bandeau, à la mascotte, au tiroir et à la page : ils ne peuvent pas se contredire. */
export interface UpdateSummary {
  title: string;
  detail: string;
  action: { label: string; gesture: UpdateGesture } | null;
  /** Une jauge exacte, ou rien. */
  percent: number | null;
  grave: boolean;
}

const suite = (...bouts: (string | null)[]) => bouts.filter(Boolean).join(" • ");

export function summarize(s: UpdateSnapshot): UpdateSummary {
  const v = s.latestVersion ?? "";
  const base = { action: null, percent: null, grave: false };
  switch (s.state) {
    case "checking":
      return { ...base, title: t("Recherche d'une mise à jour"), detail: t("Version installée : {0}", s.currentVersion) };
    case "up-to-date":
      return { ...base, title: t("ONYX est à jour"), detail: t("Version installée : {0}", s.currentVersion) };
    case "available":
      return {
        ...base,
        title: t("Version {0} disponible", v),
        detail: suite(s.mandatory ? t("Correctif de sécurité") : null, s.totalBytes > 0 ? taille(s.totalBytes) : null),
        action: { label: t("Mettre à jour"), gesture: "download" },
      };
    case "downloading":
      return {
        ...base,
        title: t("Téléchargement : {0} %", s.percent),
        detail: s.message ?? suite(s.totalBytes > 0 ? t("{0} sur {1}", taille(s.transferredBytes), taille(s.totalBytes)) : null, debit(s.bytesPerSecond), reste(s.etaSeconds)),
        action: { label: t("Annuler"), gesture: "cancel" },
        percent: s.percent,
      };
    case "paused":
      return {
        ...base,
        title: t("Téléchargement en pause : {0} %", s.percent),
        detail: s.totalBytes > 0 ? t("{0} sur {1}", taille(s.transferredBytes), taille(s.totalBytes)) : "",
        action: { label: t("Reprendre"), gesture: "download" },
        percent: s.percent,
      };
    case "verifying":
      return { ...base, title: t("Contrôle du fichier"), detail: s.signed ? t("Empreinte et signature") : t("Empreinte SHA-256"), percent: 100 };
    case "ready":
      return { ...base, title: t("Version {0} prête", v), detail: t("ONYX se ferme, s'installe et se rouvre."), action: { label: t("Installer"), gesture: "install" } };
    case "deferred-in-game":
      return { ...base, title: t("Mise à jour téléchargée"), detail: t("Prête dès que tu fermes ton jeu.") };
    case "installing":
      return { ...base, title: t("Installation de la version {0}", v), detail: s.waitingForUac ? t("Windows attend ton accord.") : t("ONYX va se fermer, puis se rouvrir.") };
    case "error":
      return {
        ...base,
        title: t("Mise à jour interrompue"),
        detail: s.message ?? "",
        action: { label: t("Réessayer"), gesture: v ? "download" : "check" },
        grave: true,
      };
    default:
      return { ...base, title: t("Version installée : {0}", s.currentVersion || "—"), detail: "", action: null };
  }
}

/** Ce que le joueur a fermé : il ne le revoit pas, mais l'étape suivante se montre. */
export function toastKey(s: UpdateSnapshot): string | null {
  switch (s.state) {
    case "available":
    case "ready":
    case "deferred-in-game":
      return `${s.state}-${s.latestVersion}`;
    case "downloading":
    case "paused":
    case "verifying":
    case "installing":
      return `cours-${s.latestVersion}`;
    case "error":
      return `error-${s.errorCode}-${s.latestVersion}`;
    default:
      return s.previousVersion ? `success-${s.currentVersion}` : null;
  }
}

interface UpdateStore {
  snapshot: UpdateSnapshot;
  /** Faux tant qu'ONYX n'a pas répondu, et pour toujours dans la démonstration : rien n'est alors affiché. */
  connected: boolean;
  dismissed: string | null;
  notesOpen: boolean;
  history: ReleaseNotes[] | null;
  /** La scène « Patch Drop » par-dessus l'application. */
  sceneOpen: boolean;
  /** Une demande refusée par ONYX, en clair. */
  failure: string | null;
  connect: (adapter: UpdateAdapter) => () => void;
  gesture: (g: UpdateGesture) => Promise<void>;
  skip: () => Promise<void>;
  option: (name: UpdateOption, on: boolean) => Promise<void>;
  dismiss: () => void;
  openScene: () => void;
  closeScene: () => void;
  openNotes: () => void;
  closeNotes: () => void;
  loadHistory: () => Promise<void>;
}

let adaptateur: UpdateAdapter | null = null;

export const useUpdateStore = create<UpdateStore>()((set, get) => {
  const essaie = async (f: (a: UpdateAdapter) => Promise<unknown>) => {
    if (!adaptateur) return;
    set({ failure: null });
    try {
      await f(adaptateur);
    } catch (e) {
      set({ failure: (e as Error).message });
    }
  };
  return {
    snapshot: DEPART,
    connected: false,
    dismissed: null,
    notesOpen: false,
    sceneOpen: false,
    history: null,
    failure: null,
    connect: (adapter) => {
      adaptateur = adapter;
      let recu = false;
      const coupe = adapter.listen((snapshot) => {
        recu = true;
        set({ snapshot, connected: true });
      });
      // Un changement arrivé pendant la lecture est plus frais que la réponse.
      adapter.snapshot().then(
        (snapshot) => adaptateur === adapter && !recu && set({ snapshot, connected: true }),
        (e: Error) => set({ failure: e.message }),
      );
      return () => {
        coupe();
        if (adaptateur === adapter) adaptateur = null;
      };
    },
    gesture: (g) => essaie((a) => a[g]()),
    skip: () => essaie((a) => a.skip()),
    option: (name, on) => essaie(async (a) => set({ snapshot: await a.option(name, on) })),
    dismiss: () => {
      const { snapshot } = get();
      const key = toastKey(snapshot);
      set({ dismissed: key });
      if (key?.startsWith("success-")) void essaie((a) => a.notesSeen());
    },
    openScene: () => set({ sceneOpen: true }),
    closeScene: () => set({ sceneOpen: false }),
    openNotes: () => {
      set({ notesOpen: true });
      void get().loadHistory();
    },
    closeNotes: () => {
      set({ notesOpen: false });
      if (get().snapshot.previousVersion) void essaie((a) => a.notesSeen());
    },
    loadHistory: () => essaie(async (a) => set({ history: await a.history() })),
  };
});
