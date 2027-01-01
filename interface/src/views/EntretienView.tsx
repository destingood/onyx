import { HeartPulse, History, PackageX, Play } from "lucide-react";
import { type ReactNode, useState } from "react";
import { Badge } from "@/components/ui/Badge";
import { BentoCard } from "@/components/ui/BentoCard";
import { HatchGauge } from "@/components/ui/HatchGauge";
import { PillButton } from "@/components/ui/PillButton";
import { Skeleton } from "@/components/ui/Skeleton";
import { SplitAction } from "@/components/ui/SplitAction";
import type { PageEntretien } from "@/data/pages";
import type { ViewContent } from "@/data/types";
import { useAppState } from "@/hooks/useAppState";
import { usePage } from "@/hooks/usePage";
import { cn } from "@/lib/cn";
import { ask, inOnyx } from "@/lib/host";
import { t } from "@/lib/langue";
import { Failure, Section } from "./SectionView";
import { ViewShell } from "./ViewShell";

function Service({ icon, titre, texte, children }: { icon: ReactNode; titre: string; texte: string; children: ReactNode }) {
  return (
    <BentoCard>
      <div className="flex items-start gap-3">
        <span className="grid size-10 shrink-0 place-items-center rounded-xl bg-accent/12 text-accent">{icon}</span>
        <div className="min-w-0 flex-1">
          <h2 className="text-sm font-semibold">{titre}</h2>
          <p className="mt-1 text-[0.8125rem] leading-relaxed text-doux">{texte}</p>
        </div>
      </div>
      <div className="mt-4 flex flex-wrap gap-2">{children}</div>
    </BentoCard>
  );
}

export function EntretienView({ content }: { content: ViewContent | undefined }) {
  const { run, busy, notify } = useAppState();
  const { donnees, setDonnees, echec, relire } = usePage<PageEntretien>("entretien");
  // Tant que rien n'est touché, les routines rapides à refaire sont cochées.
  const [choix, setChoix] = useState<ReadonlySet<number> | null>(null);
  const routines = donnees?.routines ?? [];
  const aRefaire = routines.filter((r) => r.expire && r.dansTout).map((r) => r.id);
  const coches = choix ?? new Set(aRefaire);
  const expires = routines.filter((r) => r.expire).length;

  const lance = async () => {
    if (coches.size === 0) return notify(t("Coche au moins une routine."));
    if (!inOnyx) return notify(t("Démonstration : rien n'est lancé."));
    try {
      setDonnees(await ask<PageEntretien>("entretenir", { nom: [...coches].join(",") }));
      setChoix(null);
    } catch (e) {
      notify((e as Error).message);
    }
  };

  return (
    <ViewShell title={content?.title ?? t("Santé & entretien")} subtitle={content?.subtitle ?? ""}>
      {echec ? (
        <Failure text={echec} onRetry={relire} />
      ) : !donnees ? (
        <div className="grid gap-4 @4xl:grid-cols-12">
          <Skeleton className="h-96 rounded-2xl @4xl:col-span-7" />
          <Skeleton className="h-96 rounded-2xl @4xl:col-span-5" />
        </div>
      ) : (
        <div className="grid items-start gap-4 @4xl:grid-cols-12">
          <BentoCard
            title={t("Check-up")}
            aside={<Badge tone={expires > 0 ? "alerte" : "ok"} dot>{expires > 0 ? t("{0} à refaire", expires) : t("Tout est à jour")}</Badge>}
            className="@4xl:col-span-7"
          >
            <div className="mb-3 flex flex-wrap items-center gap-2 text-[0.8125rem] text-doux">
              <span>{t("Cocher :")}</span>
              <PillButton onClick={() => setChoix(new Set(routines.filter((r) => r.expire).map((r) => r.id)))}>{t("À refaire")}</PillButton>
              <PillButton onClick={() => setChoix(new Set(routines.map((r) => r.id)))}>{t("Tout")}</PillButton>
              <PillButton onClick={() => setChoix(new Set())}>{t("Rien")}</PillButton>
            </div>
            <ul className="flex flex-col divide-y divide-texte/[0.07]">
              {routines.map((r) => (
                <li key={r.id}>
                  <label className="flex cursor-pointer items-start gap-3 py-3">
                    <input
                      type="checkbox"
                      checked={coches.has(r.id)}
                      onChange={(e) => {
                        const suite = new Set(coches);
                        if (e.target.checked) suite.add(r.id);
                        else suite.delete(r.id);
                        setChoix(suite);
                      }}
                      className="mt-0.5 size-[1.125rem] shrink-0 accent-accent"
                    />
                    <span className="min-w-0 flex-1">
                      <span className="block text-sm font-semibold">{r.nom}</span>
                      <span className="mt-0.5 block text-[0.8125rem] leading-relaxed text-doux">{r.aide}</span>
                    </span>
                    <span className={cn("shrink-0 pt-0.5 text-xs", r.expire ? "text-alerte" : "text-ok")}>{r.quand}</span>
                  </label>
                </li>
              ))}
            </ul>
            <SplitAction
              label={coches.size === 0 ? t("Lancer") : t("Lancer ({0})", coches.size)}
              icon={Play}
              onClick={() => !busy && void lance()}
              tone={busy || coches.size === 0 ? "veille" : "accent"}
              shimmer
              className="mt-4 w-full"
            />
          </BentoCard>
          <div className="flex flex-col gap-4 @4xl:col-span-5">
            <BentoCard title={t("Suivi")} aside={<span className="font-mono text-sm tabular-nums">{donnees.aJour}/{routines.length}</span>}>
              <HatchGauge value={routines.length ? (donnees.aJour / routines.length) * 100 : 0} label={t("Routines à jour")} />
              <p className="mt-3 text-[0.8125rem] leading-relaxed text-doux">
                {t("Une routine est à refaire après {0} jours. C'est un repère : rien n'est bloqué ni lancé tout seul.", donnees.jours)}
              </p>
              <p className="mt-1 text-[0.8125rem] text-discret">{donnees.suivi ? t("Rappel de nettoyage : actif.") : t("Rappel de nettoyage : coupé.")}</p>
            </BentoCard>
            <Service icon={<History className="size-5" aria-hidden="true" />} titre={t("Points de restauration")} texte={
              donnees.points === null ? t("Nombre de points non lu.") : donnees.points === 0 ? t("Aucun point sur ce PC.") : t("{0} sur ce PC, le dernier : {1}.", donnees.points, donnees.dernierPoint ?? "—")
            }>
              <PillButton tone="accent" onClick={() => run({ type: "host", cmd: "outil", nom: "restauration" })}>{t("Créer ou voir les points")}</PillButton>
            </Service>
            <Service icon={<PackageX className="size-5" aria-hidden="true" />} titre={t("Restes de logiciels")} texte={t("Dossiers et entrées laissés par des logiciels désinstallés, à relire avant de supprimer.")}>
              <PillButton onClick={() => run({ type: "host", cmd: "outil", nom: "restes" })}>{t("Ouvrir")}</PillButton>
            </Service>
            <Service icon={<HeartPulse className="size-5" aria-hidden="true" />} titre={t("Examens")} texte={t("Note du PC, températures, débit et latence, avec leur date.")}>
              <PillButton onClick={() => run({ type: "view", view: "examens" })}>{t("Voir les examens")}</PillButton>
            </Service>
          </div>
        </div>
      )}
      {content?.sections.map((s, i) => <Section key={i} section={s} />)}
    </ViewShell>
  );
}
