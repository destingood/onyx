import { Play } from "lucide-react";
import { useMemo, useRef } from "react";
import { useDonnees } from "@/aim/base";
import { routineDuJour } from "@/aim/routine";
import { lanceSuite, modeDe, themeActif, useAim } from "@/aim/useAim";
import { SplitAction } from "@/components/ui/SplitAction";
import { nomCategorie } from "@/data/modesVisee";
import { PLAYLISTS } from "@/data/packsVisee";
import { useIsAwake } from "@/hooks/useIsAwake";
import { t } from "@/lib/langue";
import { ApercuMode } from "./ApercuMode";
import { minutes } from "./textes";

/** Une seule proposition : la sensi d'abord, puis l'axe le plus faible, sinon un échauffement. */
export function Banniere() {
  const { parties, packs } = useDonnees();
  const { psa, reglages, va } = useAim();
  const boite = useRef<HTMLElement>(null);
  const eveille = useIsAwake(boite);
  const routine = useMemo(() => routineDuJour(parties, Date.now()), [parties]);
  const playlist = routine?.playlist ?? PLAYLISTS[0]!;
  const sensi = !routine && !psa;
  const apercu = modeDe(sensi ? "suivi-fluide" : playlist.etapes[0]!.mode)!;
  const duree = minutes(playlist.etapes.reduce((s, e) => s + e.secondes, 0));

  return (
    <section ref={boite} className="relative flex min-h-36 items-center gap-6 overflow-hidden rounded-2xl border border-texte/10 bg-carte">
      <div className="min-w-0 flex-1 py-5 pl-6">
        <h2 className="font-display text-lg font-bold text-balance">{sensi ? t("Trouve ta sensi") : playlist.nom}</h2>
        <p className="mt-1.5 max-w-md text-sm text-pretty text-doux">
          {sensi
            ? t("Sept duels entre une sensi basse et une haute. ONYX mesure, tu choisis.")
            : routine
              ? t("Ton axe le plus faible ces 30 derniers jours : {0}. {1} pour le travailler.", nomCategorie(routine.axe), duree)
              : t("{0} {1}, sans rien choisir.", playlist.description, duree)}
        </p>
        <SplitAction size="sm" label={sensi ? t("Commencer") : t("Lancer")} icon={Play} onClick={() => (sensi ? va("psa") : lanceSuite(playlist))} className="mt-4 w-fit min-w-40" />
      </div>
      <div className="relative hidden w-2/5 max-w-sm shrink-0 self-stretch @xl:block">
        <ApercuMode mode={apercu} theme={themeActif(reglages, packs)} couleur={reglages.couleur} anime={eveille} className="absolute inset-0 size-full" />
      </div>
    </section>
  );
}
