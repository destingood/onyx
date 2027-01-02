import { useCallback, useEffect, useRef } from "react";
import type { PageEnJeu } from "@/data/pages";
import { ask, inOnyx } from "@/lib/host";
import { useAppState } from "./useAppState";
import { usePage } from "./usePage";

/** Assez long pour ne pas écrire à chaque cran d'un curseur, assez court pour suivre la main. */
const ATTENTE_MS = 220;

/**
 * La page « En jeu ». Un réglage s'affiche tout de suite, part une fois la main posée, puis la réponse d'ONYX (relue sur le PC) fait foi.
 */
export function useEnJeu() {
  const { notify } = useAppState();
  const { donnees, setDonnees, echec, relire } = usePage<PageEnJeu>("en-jeu");
  const file = useRef(new Map<string, string>());
  const attente = useRef<ReturnType<typeof setTimeout>>(undefined);
  const dernier = useRef(0);

  const envoie = useCallback(async () => {
    clearTimeout(attente.current);
    const gestes = [...file.current].map(([quoi, valeur]) => `${quoi}|${valeur}`);
    file.current.clear();
    const tour = ++dernier.current;
    try {
      let page: PageEnJeu | null = null;
      for (const nom of gestes) {
        if (inOnyx) page = await ask<PageEnJeu>("en-jeu-regle", { nom });
        else await import("@/data/enJeuDemo").then((m) => setDonnees((d) => d && m.imiteEnJeu(d, nom)));
      }
      // Une réponse en retard ne doit pas ramener un curseur que le joueur tient encore.
      if (page && tour === dernier.current && file.current.size === 0) setDonnees(page);
    } catch (e) {
      notify((e as Error).message);
      relire();
    }
  }, [notify, relire, setDonnees]);

  const regle = useCallback(
    (quoi: "viseur" | "compteur" | "filtre", valeur: string, local: Partial<PageEnJeu>) => {
      setDonnees((d) => d && { ...d, ...local });
      file.current.set(quoi, valeur);
      clearTimeout(attente.current);
      attente.current = setTimeout(envoie, ATTENTE_MS);
    },
    [envoie, setDonnees],
  );

  /** Le profil part après les réglages en attente : ils appartiennent au profil quitté. */
  const changeProfil = useCallback(
    (id: string) => {
      file.current.set("profil", id);
      void envoie();
    },
    [envoie],
  );

  // Page quittée avant la fin de l'attente : le dernier réglage part quand même.
  useEffect(() => () => void (file.current.size > 0 && envoie()), [envoie]);

  return { page: donnees, echec, relire, regle, changeProfil };
}

export type Regle = ReturnType<typeof useEnJeu>["regle"];
