import { Stethoscope, TrendingUp, X } from "lucide-react";
import { useState } from "react";
import { type Froid, PcFicheCard } from "@/components/pc/PcFicheCard";
import { PcStage } from "@/components/pc/PcStage";
import { BentoCard } from "@/components/ui/BentoCard";
import { Dialog } from "@/components/ui/Dialog";
import { PillButton } from "@/components/ui/PillButton";
import { Skeleton } from "@/components/ui/Skeleton";
import type { AppCommand, PcScene, ViewContent } from "@/data/types";
import { useAppState } from "@/hooks/useAppState";
import { usePc } from "@/hooks/usePc";
import { cn } from "@/lib/cn";
import { inOnyx } from "@/lib/host";
import { t } from "@/lib/langue";
import { Failure, Section } from "./SectionView";
import { ViewShell } from "./ViewShell";

const CLE_FROID = "onyx-refroidissement";
const outil = (nom: string): AppCommand => ({ type: "host", cmd: "outil", nom });

function Conseils({ conseils, onClose }: { conseils: PcScene["conseils"]; onClose: () => void }) {
  const { run } = useAppState();
  return (
    <div className="flex max-h-[80vh] w-[min(34rem,90vw)] flex-col p-6">
      <header className="flex items-start justify-between gap-4">
        <div>
          <h2 className="titre-carte">{t("Conseil d'upgrade")}</h2>
          <p className="mt-1 text-[0.8125rem] text-doux">{t("D'après ce que Windows voit et ta dernière mesure en jeu. Aucun gain n'est promis.")}</p>
        </div>
        <button type="button" onClick={onClose} aria-label={t("Fermer")} className="grid size-9 shrink-0 place-items-center rounded-full bg-tuile text-doux hover:text-texte">
          <X className="size-4" aria-hidden="true" />
        </button>
      </header>
      <ol className="mt-5 flex flex-col gap-3 overflow-y-auto">
        {conseils.map(({ id, titre, detail, bouton }) => (
          <li key={id} className="rounded-xl bg-tuile p-4">
            <p className="text-sm font-semibold">{titre}</p>
            <p className="mt-1 text-[0.8125rem] leading-relaxed text-doux">{detail}</p>
            {bouton && (
              <PillButton
                tone="accent"
                className="mt-3"
                onClick={() => {
                  onClose();
                  run(bouton.command);
                }}
              >
                {bouton.label}
              </PillButton>
            )}
          </li>
        ))}
      </ol>
    </div>
  );
}

/** « Mon PC » : la maquette, la fiche de la pièce choisie et, dessous, les outils liés. */
export function MaterielView({ content }: { content: ViewContent | undefined }) {
  const { run } = useAppState();
  const { scene, releve, courbes, echec, relire } = usePc();
  const [onglet, setOnglet] = useState("processeur");
  const [conseils, setConseils] = useState(false);
  const [froid, setFroid] = useState<Froid>(() => (localStorage.getItem(CLE_FROID) === "watercooling" ? "watercooling" : "ventirad"));
  const fiche = releve?.fiches.find((f) => f.id === onglet);
  const hauteur = "h-[27rem] @2xl:h-[33rem] @4xl:h-[36rem]";

  return (
    <ViewShell
      title={content?.title ?? t("Mon PC")}
      subtitle={content?.subtitle ?? ""}
      aside={
        <>
          <PillButton className="h-10 px-5 text-[0.8125rem]" disabled={!scene} onClick={() => setConseils(true)}>
            <TrendingUp className="size-4 text-accent" aria-hidden="true" />
            {t("Conseil d'upgrade")}
          </PillButton>
          <PillButton tone="accent" className="h-10 px-5 text-[0.8125rem]" onClick={() => run(outil("sante"))}>
            <Stethoscope className="size-4" aria-hidden="true" />
            {t("Lancer un diagnostic")}
          </PillButton>
        </>
      }
    >
      {echec && <Failure text={echec} onRetry={relire} />}
      {!echec && (
        <div className="grid gap-4 @2xl:grid-cols-12">
          {scene ? (
            <BentoCard className={cn("p-4 @2xl:col-span-7", hauteur)}>
              <div role="group" aria-label={t("Pièces du PC")} className="flex flex-wrap gap-1 @min-[70rem]:gap-1.5">
                {scene.onglets.map(({ id, nom }) => (
                  <button
                    key={id}
                    type="button"
                    aria-pressed={onglet === id}
                    onClick={() => setOnglet(id)}
                    className={cn(
                      "h-8 rounded-full px-2 text-xs font-semibold transition-colors duration-200 @min-[70rem]:px-2.5",
                      onglet === id ? "bg-accent text-encre" : "bg-tuile text-doux hover:text-texte",
                    )}
                  >
                    {nom}
                  </button>
                ))}
              </div>
              <PcStage scene={scene} froid={froid} onglet={onglet} releve={releve} onChoix={setOnglet} />
              <p className="text-xs text-discret">
                {!inOnyx && <strong className="mr-2 text-accent">{t("Démo")}</strong>}
                {scene.portable
                  ? t("Glisse pour tourner, clique une pièce. Leur place est indicative.")
                  : t("Glisse pour tourner, clique une pièce. Boîtier, écran et ventilateurs sont indicatifs.")}
              </p>
            </BentoCard>
          ) : (
            <Skeleton className={cn("rounded-2xl @2xl:col-span-7", hauteur)} />
          )}
          {fiche ? (
            <PcFicheCard
              key={onglet}
              className="@2xl:col-span-5"
              fiche={fiche}
              courbe={courbes[onglet] ?? []}
              froid={onglet === "processeur" && !scene?.portable ? froid : undefined}
              onFroid={(f) => {
                setFroid(f);
                localStorage.setItem(CLE_FROID, f);
              }}
              onVentilation={() => run(outil("applis"))}
            />
          ) : (
            <Skeleton className={cn("rounded-2xl @2xl:col-span-5", hauteur)} />
          )}
        </div>
      )}
      {content?.sections.map((section, i) => <Section key={i} section={section} />)}
      <Dialog open={conseils} onClose={() => setConseils(false)} label={t("Conseil d'upgrade")}>
        {scene && <Conseils conseils={scene.conseils} onClose={() => setConseils(false)} />}
      </Dialog>
    </ViewShell>
  );
}
