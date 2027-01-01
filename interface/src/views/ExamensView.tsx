import { Activity, CircleCheck, CircleHelp, Cpu, Gauge, HardDrive, type LucideIcon, Play, Settings2, TriangleAlert, Wifi, Zap } from "lucide-react";
import { useState } from "react";
import { ArcGauge } from "@/components/ui/ArcGauge";
import { BentoCard } from "@/components/ui/BentoCard";
import { PillButton } from "@/components/ui/PillButton";
import { Skeleton } from "@/components/ui/Skeleton";
import { SplitAction } from "@/components/ui/SplitAction";
import type { PageExamens } from "@/data/pages";
import type { ViewContent } from "@/data/types";
import { useAppState } from "@/hooks/useAppState";
import { usePage } from "@/hooks/usePage";
import { cn } from "@/lib/cn";
import { t } from "@/lib/langue";
import { Failure, Section } from "./SectionView";
import { ViewShell } from "./ViewShell";

const icones: Record<string, LucideIcon> = { debit: Wifi, "latence-direct": Activity, disques: HardDrive, "pilote-gpu": Zap, bios: Settings2, "fps-direct": Cpu };

export function ExamensView({ content }: { content: ViewContent | undefined }) {
  const { run } = useAppState();
  const { donnees, echec, relire } = usePage<PageExamens>("examens");
  const [choix, setChoix] = useState("bilan");
  const diagnostic = donnees?.diagnostics.find((d) => d.id === choix);

  return (
    <ViewShell title={content?.title ?? t("Examens")} subtitle={content?.subtitle ?? ""}>
      {echec ? (
        <Failure text={echec} onRetry={relire} />
      ) : !donnees ? (
        <>
          <Skeleton className="h-80 rounded-2xl" />
          <Skeleton className="h-64 rounded-2xl" />
        </>
      ) : (
        <>
          <BentoCard title={t("Diagnostic du PC")} aside={<span className="text-[0.8125rem] text-discret">{donnees.quand ? t("Dernier bilan : {0}", donnees.quand) : t("Pas encore de bilan")}</span>}>
            <div className="grid items-center gap-6 @4xl:grid-cols-12">
              <div className="grid grid-cols-2 justify-items-center gap-4 @4xl:col-span-5">
                <ArcGauge value={donnees.note} max={100} label={t("Note du bilan")}>
                  <p className="font-display text-3xl font-extrabold tabular-nums">{donnees.note ?? "—"}</p>
                  <p className="text-xs text-doux">{t("Bilan, sur 100")}</p>
                </ArcGauge>
                <ArcGauge value={donnees.actifs} max={donnees.total ?? 0} label={t("Réglages conseillés en place")}>
                  <p className="font-display text-3xl font-extrabold tabular-nums">{donnees.actifs ?? "—"}</p>
                  <p className="text-xs text-doux">{t("Réglages, sur {0}", donnees.total ?? "—")}</p>
                </ArcGauge>
              </div>
              <ul className="grid gap-2.5 @2xl:grid-cols-2 @4xl:col-span-7">
                {donnees.etats.map((e) => {
                  const Icone = e.sain === null ? CircleHelp : e.sain ? CircleCheck : TriangleAlert;
                  return (
                    <li key={e.id} className="flex items-center gap-3 rounded-xl bg-tuile px-4 py-3">
                      <Icone className={cn("size-5 shrink-0", e.sain === null ? "text-discret" : e.sain ? "text-ok" : "text-alerte")} aria-hidden="true" />
                      <span className="min-w-0 flex-1">
                        <span className="block text-sm font-semibold">{e.nom}</span>
                        <span className="block text-xs text-doux">{e.preuve}</span>
                      </span>
                      <span className={cn("text-xs font-semibold", e.sain === null ? "text-discret" : e.sain ? "text-ok" : "text-alerte")}>
                        {e.sain === null ? t("Inconnu") : e.sain ? t("Sain") : t("À revoir")}
                      </span>
                    </li>
                  );
                })}
              </ul>
            </div>
            <div className="mt-6 grid grid-cols-2 gap-2.5 @4xl:grid-cols-4" role="radiogroup" aria-label={t("Type de diagnostic")}>
              {donnees.diagnostics.map((d) => (
                <button
                  key={d.id}
                  type="button"
                  role="radio"
                  aria-checked={d.id === choix}
                  onClick={() => setChoix(d.id)}
                  className={cn("rounded-xl border p-4 text-left transition-colors duration-200", d.id === choix ? "border-accent/35 bg-accent/12" : "border-transparent bg-tuile hover:border-accent/35")}
                >
                  <span className="block text-sm font-semibold">{d.titre}</span>
                  <span className="mt-1 block text-xs leading-relaxed text-doux">{d.aide}</span>
                </button>
              ))}
            </div>
            <SplitAction label={t("Lancer le diagnostic")} icon={Play} shimmer onClick={() => diagnostic && run({ type: "host", cmd: diagnostic.cmd, nom: diagnostic.nom })} className="mt-4 w-full @2xl:w-80" />
          </BentoCard>
          <section aria-label={t("Le carnet d'examens")} className="mt-2">
            <h2 className="titre-carte mb-3">{t("Le carnet d'examens")}</h2>
            <ul className="grid gap-4 @2xl:grid-cols-2 @4xl:grid-cols-3">
              {donnees.carnet.map((e) => {
                const Icone = icones[e.outil] ?? Gauge;
                return (
                  <li key={e.outil} className="flex flex-col rounded-2xl border border-texte/[0.07] bg-carte p-5">
                    <div className="flex items-start gap-3">
                      <span className="grid size-10 shrink-0 place-items-center rounded-xl bg-accent/12 text-accent">
                        <Icone className="size-5" aria-hidden="true" />
                      </span>
                      <div className="min-w-0">
                        <h3 className="text-sm font-semibold">{e.nom}</h3>
                        <p className="mt-1 text-[0.8125rem] leading-relaxed text-doux">{e.aide}</p>
                      </div>
                    </div>
                    <div className="mt-auto flex items-end justify-between gap-3 pt-4">
                      {e.resultat ? (
                        <p className="min-w-0">
                          <span className="block font-mono text-sm font-semibold tabular-nums">{e.resultat}</span>
                          <span className="block text-xs text-discret">{e.quand}</span>
                        </p>
                      ) : (
                        <p className="text-xs text-discret">{t("Aucun résultat gardé")}</p>
                      )}
                      <PillButton onClick={() => run({ type: "host", cmd: "outil", nom: e.outil })}>{e.resultat ? t("Refaire") : t("Ouvrir")}</PillButton>
                    </div>
                  </li>
                );
              })}
            </ul>
          </section>
        </>
      )}
      {content?.sections.map((s, i) => <Section key={i} section={s} />)}
    </ViewShell>
  );
}
