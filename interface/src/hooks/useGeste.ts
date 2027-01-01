import { useCallback } from "react";
import { ask, inOnyx } from "@/lib/host";
import { t } from "@/lib/langue";
import { useAppState } from "./useAppState";

/** Envoie un geste (« favori|… ») à ONYX, qui l'accepte ou le refuse puis renvoie l'état de la page. Ailleurs, la démonstration l'imite. */
export function useGeste<T>(cmd: "bon-plan" | "actu", setDonnees: (maj: (avant: T | null) => T | null) => void) {
  const { notify } = useAppState();
  return useCallback(
    (...morceaux: (string | number)[]) => {
      const nom = morceaux.join("|");
      if (inOnyx) {
        ask(cmd, { nom }).catch((e: Error) => notify(e.message));
        return;
      }
      import("@/data/boutiqueDemo").then((m) =>
        setDonnees((avant) => {
          const apres = avant && (m.imite(cmd, avant as never, nom) as T | null);
          if (!apres) notify(t("Démonstration : rien n'est ouvert ni enregistré."));
          return apres ?? avant;
        }),
      );
    },
    [cmd, notify, setDonnees],
  );
}
