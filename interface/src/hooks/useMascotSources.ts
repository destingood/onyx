import { useEffect, useRef } from "react";
import { z } from "zod";
import type { ViewContent } from "@/data/types";
import { ask, inOnyx, onHost } from "@/lib/host";
import { t } from "@/lib/langue";
import { taille } from "@/services/updater/contract";
import { chooseAdapter } from "@/services/updater";
import { DISQUE_PLEIN, useMascotStore } from "@/store/mascotStore";
import { type Ouverture, useRetentionStore } from "@/store/retentionStore";
import { useUpdateStore } from "@/store/updateStore";
import { useAppState } from "./useAppState";

const nouvellesSchema = z.object({ partie: z.boolean(), alertes: z.number(), gratuits: z.array(z.object({ id: z.string(), nom: z.string() })) });
const RELECTURE_MS = 60_000;
const CALME_MS = 20_000;

const lisStockage = (): Promise<ViewContent | undefined> => (inOnyx ? ask<ViewContent>("vue", { nom: "stockage" }) : import("@/data/mockData").then((m) => m.views.stockage));

const phrase = (e: NonNullable<Ouverture["evenement"]>) =>
  e.genre === "welcome-back" ? t("Content de te revoir. Tout est resté comme tu l'avais laissé.") : t("{0} jours d'affilée avec ONYX.", e.jours);

/** Branche la mascotte et la mise à jour sur ce qu'ONYX sait vraiment. Appelé une seule fois, dans Shell. */
export function useMascotSources() {
  const { gameMode, busy, assistantOpen, steps, health } = useAppState();
  const avant = useRef<{ steps: number; score: number | null } | null>(null);
  const { source } = useMascotStore.getState();

  useEffect(() => source({ gameMode }), [gameMode, source]);
  useEffect(() => source({ busy: busy !== null }), [busy, source]);
  useEffect(() => {
    source({ open: assistantOpen });
    // « Vu » à la fermeture : les alertes restent lisibles tant que le tiroir est ouvert.
    if (assistantOpen) return () => useMascotStore.getState().see();
  }, [assistantOpen, source]);

  useEffect(() => {
    let coupe: (() => void) | undefined;
    let parti = false;
    void chooseAdapter().then((a) => {
      if (a && !parti) coupe = useUpdateStore.getState().connect(a);
    });
    return () => {
      parti = true;
      coupe?.();
    };
  }, []);

  useEffect(() => {
    let vivant = true;
    const disques = () =>
      lisStockage().then(
        (v) =>
          vivant &&
          useMascotStore.getState().setDisks(
            (v?.sections.flatMap((s) => (s.kind === "disques" ? s.items : [])) ?? [])
              .filter((d) => d.occupe > DISQUE_PLEIN)
              .map((d) => ({ id: `disque-${d.nom}`, nom: d.nom, occupe: d.occupe, systeme: d.systeme })),
          ),
        () => undefined, // disques illisibles : pas d'alerte, la page Nettoyage dit pourquoi
      );
    const nouvelles = () =>
      inOnyx &&
      ask("nouvelles").then(
        (d) => {
          const n = nouvellesSchema.safeParse(d);
          if (!vivant || !n.success) return;
          source({ partie: n.data.partie, deals: n.data.alertes, freeGames: n.data.gratuits });
          if (n.data.partie) useRetentionStore.getState().played();
        },
        () => undefined, // pas de réponse : NIX garde ce qu'il savait
      );
    const ouvre = () => {
      const e = useRetentionStore.getState().open();
      if (e) useMascotStore.getState().celebrate(e.genre, phrase(e));
    };
    const retour = () => {
      ouvre();
      void nouvelles();
    };
    void disques();
    retour();
    const stop = onHost((evt, data) => {
      if (evt === "change") void disques();
      if (evt === "nouvelles") void nouvelles();
      if (evt === "libere") {
        const octets = Number(data);
        if (octets > 0 && useRetentionStore.getState().cleaned(octets)) useMascotStore.getState().celebrate("new-pb", t("{0} libérés : ton plus gros nettoyage.", taille(octets)));
        void disques();
      }
    });
    const horloge = setInterval(() => !document.hidden && void nouvelles(), RELECTURE_MS);
    window.addEventListener("focus", retour);
    return () => {
      vivant = false;
      stop();
      clearInterval(horloge);
      window.removeEventListener("focus", retour);
    };
  }, [source]);

  // Moins de conseils ou une meilleure note qu'à la lecture d'avant : c'est relu, donc ça se fête.
  useEffect(() => {
    if (!steps || !health) return;
    const a = avant.current;
    if (a && (steps.length < a.steps || (health.score !== null && a.score !== null && health.score > a.score))) useMascotStore.getState().celebrate("success", t("C'est en place"));
    avant.current = { steps: steps.length, score: health.score };
  }, [steps, health]);
}

/** Une suggestion seulement quand NIX n'a rien d'autre à dire, après vingt secondes de calme. */
export function useNudge(libre: boolean) {
  const rythme = useMascotStore((s) => s.prefs.rythme);
  const permis = useMascotStore((s) => s.prefs.categories.suggestions && s.prefs.presence === "normal");
  useEffect(() => {
    if (!libre || !permis) return;
    const attente = setTimeout(() => {
      const id = useRetentionStore.getState().nudge(rythme, false);
      if (id) useMascotStore.getState().propose(id);
    }, CALME_MS);
    return () => clearTimeout(attente);
  }, [libre, permis, rythme]);
}
