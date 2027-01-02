import { useMascotStore } from "@/store/mascotStore";
import { useRetentionStore } from "@/store/retentionStore";
import { useMemo, useRef, useState } from "react";
import { record } from "@/aim/analyse";
import type { AimEngine } from "@/aim/AimEngine";
import { resumeProfil } from "@/aim/balistique";
import { donnees, nouvelId, useDonnees } from "@/aim/base";
import { paliersDuMode } from "@/aim/paliers";
import { regle } from "@/aim/simulation";
import type { Resultat } from "@/aim/types";
import { modeDe, type Session, useAim } from "@/aim/useAim";
import { nomCategorie, nomDifficulte } from "@/data/modesVisee";
import { tell } from "@/lib/host";
import { t } from "@/lib/langue";
import { Arene } from "./Arene";
import { type Bilan, Resultats } from "./Resultats";
import { dureeCourte } from "./textes";

/** Une partie, son bilan, et la suite de la playlist. L'arène reste ouverte d'une partie à l'autre. */
export function AimSessionView({ session }: { session: Session }) {
  const { mode: choisi, difficulte, duree, suite } = session;
  const profil = useAim((s) => s.profil);
  const moteur = useRef<AimEngine | null>(null);
  const [bilan, setBilan] = useState<Bilan | null>(null);
  const mode = useMemo(() => regle(choisi, difficulte, duree), [choisi, difficulte, duree]);

  const fin = (r: Resultat, complete: boolean) => {
    const { parties } = useDonnees.getState();
    const avant = record(parties, choisi.id, difficulte, duree);
    const partie = { ...r, id: nouvelId("partie"), date: Date.now(), modeId: choisi.id, modeNom: choisi.nom, categorie: choisi.categorie, difficulte, duree, complete: complete && duree > 0, jeu: profil.jeu, cm: resumeProfil(profil).cm };
    if (r.tirs > 0 && r.secondes >= 3) {
      donnees.partie(partie);
      // ONYX tient le compte des jours d'entraînement (série, Mon année) : il reçoit la durée, pas le score comme un record.
      tell("visee-seance", { nom: `${Math.round(r.score)}|${Math.round(r.precision)}|${Math.round(r.ttk ?? 0)}|${Math.round(r.secondes)}` });
    }
    if (suite) {
      const faites = suite.faites + (partie.complete ? 1 : 0);
      useAim.setState({ session: { ...session, suite: { ...suite, faites } } });
      const dejaFait = useDonnees.getState().suivis.find((x) => x.id === suite.suivi);
      donnees.suivi({ id: suite.suivi, playlistId: suite.playlist.id, date: dejaFait?.date ?? Date.now(), secondes: (dejaFait?.secondes ?? 0) + Math.round(r.secondes), etapes: Math.min(faites, suite.playlist.etapes.length) });
    }
    if (partie.complete) useRetentionStore.getState().warmup();
    if (partie.complete && avant && r.score > avant.score) {
      useRetentionStore.getState().aimRecord();
      useMascotStore.getState().celebrate("new-pb", t("{0} : ton meilleur score.", choisi.nom));
    }
    setBilan({ partie, avant, paliers: paliersDuMode(choisi, difficulte) });
  };

  const entre = () => {
    void moteur.current?.capture();
  };
  const rejoue = () => {
    setBilan(null);
    moteur.current?.relance();
    entre();
  };

  const etapeSuivante = suite?.playlist.etapes[suite.rang + 1];
  const modeSuivant = etapeSuivante && modeDe(etapeSuivante.mode);
  const avance = () => {
    if (!suite || !etapeSuivante || !modeSuivant) return;
    setBilan(null);
    const meme = modeSuivant.id === choisi.id && etapeSuivante.difficulte === difficulte && etapeSuivante.secondes === duree;
    useAim.setState({ session: { mode: modeSuivant, difficulte: etapeSuivante.difficulte, duree: etapeSuivante.secondes, suite: { ...suite, rang: suite.rang + 1 } } });
    if (meme) moteur.current?.relance();
    entre();
  };
  const quitte = (vers?: "psa" | "stats") => useAim.setState({ session: null, ...(vers ? { onglet: vers } : {}) });

  const etape = suite ? t("{0}, étape {1} sur {2}", suite.playlist.nom, String(suite.rang + 1), String(suite.playlist.etapes.length)) : null;
  return (
    <Arene
      mode={mode}
      profil={profil}
      moteurRef={moteur}
      titre={choisi.nom}
      detail={etape ?? [nomCategorie(choisi.categorie), nomDifficulte(difficulte), dureeCourte(duree)].join(" · ")}
      surFin={fin}
      surQuitte={() => quitte()}
      couvert={bilan && <Resultats {...bilan} mode={mode} etape={etape} suivante={modeSuivant?.nom ?? null} surRejoue={rejoue} surSuivante={avance} surQuitte={quitte} />}
    />
  );
}
