import type { LucideIcon } from "lucide-react";
import { Gift, HardDrive, Tag } from "lucide-react";
import type { CommandButton } from "@/data/types";
import { t } from "@/lib/langue";
import { chooseState, type MascotState, useMascotStore } from "@/store/mascotStore";
import { prochainPalier, useRetentionStore, vientDeChanger } from "@/store/retentionStore";
import { summarize, toastKey, type UpdateSummary, useUpdateStore } from "@/store/updateStore";
import { ALLURES } from "./etats";

export interface Alerte {
  id: string;
  texte: string;
  grave: boolean;
  /** Une bonne nouvelle ne prend pas la couleur d'une alerte. */
  bonne: boolean;
  icon: LucideIcon;
  button: CommandButton;
}

export interface Mascotte {
  state: MascotState;
  alertes: Alerte[];
  update: UpdateSummary;
  /** Ce que dit l'aperçu, au survol ou quand NIX prend la parole. */
  titre: string;
  detail: string;
  /** Remplissage de l'anneau, de 0 à 1. */
  part: number;
}

/** L'état affiché et ses textes, tirés des mêmes stores que le bandeau et la page « Mises à jour ». */
export function useMascotte(): Mascotte {
  const m = useMascotStore();
  const { snapshot, dismissed } = useUpdateStore();
  const { lastSeenVersion, streakDays } = useRetentionStore();
  const key = toastKey(snapshot);
  const state =
    m.forced ??
    chooseState(
      {
        ...m,
        enJeu: m.gameMode || m.partie,
        update: snapshot,
        updateClosed: key !== null && key === dismissed,
        updated: vientDeChanger(snapshot.currentVersion, snapshot.previousVersion, lastSeenVersion),
      },
      m.prefs,
    );

  const alertes: Alerte[] = [];
  if (m.prefs.categories.disques)
    for (const d of m.disks)
      alertes.push({
        id: d.id,
        texte: t("Disque {0} rempli à {1} %", d.nom, d.occupe),
        grave: d.systeme,
        bonne: false,
        icon: HardDrive,
        button: { label: t("Faire de la place"), command: { type: "view", view: "stockage" } },
      });
  if (m.prefs.categories.bonsPlans) {
    const voir = { label: t("Voir"), command: { type: "view", view: "bons-plans" } } as const;
    for (const g of m.freeGames) alertes.push({ id: g.id, texte: t("{0} est offert", g.nom), grave: false, bonne: true, icon: Gift, button: voir });
    if (m.deals > 0) alertes.push({ id: "alertes-prix", texte: m.deals === 1 ? t("Une alerte prix est tombée") : t("{0} alertes prix sont tombées", m.deals), grave: false, bonne: true, icon: Tag, button: voir });
  }

  const update = summarize(snapshot);
  const detailDe = (): [string, string] => {
    if (state.startsWith("update-") && state !== "update-success") return [update.title, update.detail];
    if (state === "update-success") return [t("ONYX {0} est installé", snapshot.currentVersion), t("Clique pour voir ce qui change.")];
    if (m.moment?.genre === state) return [ALLURES[state].humeur, m.moment.texte];
    if (state === "disk-alert" || state === "free-game" || state === "deal-alert") {
      const a = alertes.find((x) => (state === "disk-alert" ? !x.bonne : state === "deal-alert" ? x.id === "alertes-prix" : x.icon === Gift));
      return [ALLURES[state].humeur, a?.texte ?? ""];
    }
    if (state === "idle" && alertes[0]) return [t("{0} à regarder", alertes.length), alertes[0].texte];
    return [ALLURES[state].humeur, state === "idle" ? t("Clique pour mes raccourcis.") : ""];
  };
  const [titre, detail] = detailDe();

  return { state, alertes, update, titre, detail, part: ALLURES[state].anneau === "serie" ? streakDays / prochainPalier(streakDays) : (update.percent ?? 0) / 100 };
}
