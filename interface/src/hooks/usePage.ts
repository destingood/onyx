import { useCallback, useEffect, useState } from "react";
import { ask, type HostCommand, inOnyx, onHost } from "@/lib/host";

/** Une page lue dans ONYX, ou son exemple dans un navigateur. Relue quand ONYX signale un changement. */
export function usePage<T>(cmd: HostCommand, nom?: string) {
  const [donnees, setDonnees] = useState<T | null>(null);
  const [echec, setEchec] = useState<string | null>(null);
  const [essai, setEssai] = useState(0);

  useEffect(() => {
    let vivant = true;
    (inOnyx ? ask<T>(cmd, { nom }) : import("@/data/pagesDemo").then((m) => m.lisDemo(cmd, nom) as T)).then(
      (d) => vivant && setDonnees(d),
      (e: Error) => vivant && setEchec(e.message),
    );
    return () => {
      vivant = false;
    };
  }, [cmd, nom, essai]);

  const relire = useCallback(() => {
    setEchec(null);
    setEssai((n) => n + 1);
  }, []);
  useEffect(
    () =>
      onHost((evt, data) => {
        if (evt === "change") relire();
        // Bons plans et Actus : ONYX envoie le nouvel état dès qu'une recherche avance.
        else if (evt === cmd) setDonnees(data as T);
      }),
    [cmd, relire],
  );

  return { donnees, setDonnees, echec, relire };
}
