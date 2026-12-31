import { CalendarHeart, Check } from "lucide-react";
import { BentoCard } from "@/components/ui/BentoCard";
import { PillButton } from "@/components/ui/PillButton";
import { useAppState } from "@/hooks/useAppState";
import { t } from "@/lib/langue";

/** Niveau, série et défis de la semaine. Absente tant qu'ONYX n'a rien à montrer. */
export function ProgressCard({ className }: { className?: string }) {
  const { progress, run } = useAppState();
  if (!progress) return null;
  const { numero, rang, xp, taille, serie, defis } = progress;
  return (
    <BentoCard
      title={t("Ta progression")}
      className={className}
      aside={
        <PillButton onClick={() => run({ type: "host", cmd: "action", nom: "annee" })}>
          <CalendarHeart className="size-3.5" aria-hidden="true" />
          {t("Mon année")}
        </PillButton>
      }
    >
      <div className="grid gap-5 @4xl:grid-cols-12">
        <div className="@4xl:col-span-4">
          <p className="flex items-baseline gap-2.5">
            <span className="font-display text-2xl font-extrabold">{t("Niveau {0}", numero)}</span>
            <span className="text-sm font-semibold text-accent">{rang}</span>
          </p>
          <div
            role="meter"
            aria-label={t("Expérience")}
            aria-valuemin={0}
            aria-valuemax={taille}
            aria-valuenow={xp}
            className="mt-3 h-2 overflow-hidden rounded-full bg-tuile"
          >
            <span
              className="block h-full origin-left rounded-full bg-accent transition-transform duration-700 ease-sortie"
              style={{ transform: `scaleX(${taille > 0 ? Math.min(1, xp / taille) : 0})` }}
            />
          </div>
          <p className="mt-2 flex justify-between gap-3 text-xs text-doux">
            <span className="font-mono tabular-nums">
              {xp} / {taille} XP
            </span>
            <span>{serie > 1 ? t("{0} semaines d'affilée", serie) : t("Série à lancer cette semaine")}</span>
          </p>
        </div>
        <ul className="grid gap-2.5 @2xl:grid-cols-3 @4xl:col-span-8">
          {defis.map((d) => {
            const done = d.fait >= d.but;
            return (
              <li key={d.titre} className="flex flex-col justify-between gap-2 rounded-xl bg-tuile p-3.5" title={d.detail}>
                <p className="text-[0.8125rem] leading-snug font-semibold">{d.titre}</p>
                <p className="flex items-center justify-between text-xs text-doux">
                  <span className="flex items-center gap-1.5 font-mono tabular-nums">
                    {done && <Check className="size-3.5 text-ok" aria-hidden="true" />}
                    {d.fait} / {d.but}
                  </span>
                  <span className="font-mono text-accent">+{d.xp} XP</span>
                </p>
              </li>
            );
          })}
        </ul>
      </div>
    </BentoCard>
  );
}
