import { ChevronRight } from "lucide-react";
import { AnimatedNumber } from "@/components/ui/AnimatedNumber";
import { Badge } from "@/components/ui/Badge";
import { BentoCard } from "@/components/ui/BentoCard";
import { HatchGauge } from "@/components/ui/HatchGauge";
import { Skeleton } from "@/components/ui/Skeleton";
import { SplitAction } from "@/components/ui/SplitAction";
import { health as text } from "@/data/mockData";
import type { Health } from "@/hooks/appContext";
import { useAppState } from "@/hooks/useAppState";
import { t } from "@/lib/langue";

function Score({ health }: { health: Health }) {
  const { active, run } = useAppState();
  const { score, line, hint, button } = health;
  return (
    <>
      <p className="flex items-baseline gap-2" aria-label={score === null ? t("Pas encore de note") : t("{0} sur 100", score)}>
        {score === null ? (
          <span className="font-mono text-[5.25rem] leading-none text-discret">–</span>
        ) : (
          <AnimatedNumber value={score} className="font-display text-[5.25rem] leading-none font-extrabold tracking-tight tabular-nums" />
        )}
        <span className="font-mono text-xl text-discret">/100</span>
      </p>
      <div className="mt-5">
        <HatchGauge value={score ?? 0} label={text.title} dimmed={!active} />
      </div>
      <div className="mt-5 mb-5 divide-y divide-texte/[0.07]">
        <div className="py-2.5">
          <p className="text-sm font-semibold">{line}</p>
          <p className="text-xs text-doux first-letter:uppercase">{hint}</p>
        </div>
        <button
          type="button"
          onClick={() => run({ type: "view", view: "optimiser" })}
          className="group flex w-full items-center justify-between gap-3 py-2.5 text-left"
        >
          <span>
            <span className="block text-sm font-semibold transition-colors group-hover:text-accent">{text.advancedLabel}</span>
            <span className="block text-xs text-doux">{text.advancedHint}</span>
          </span>
          <ChevronRight className="size-4 shrink-0 text-discret transition-transform group-hover:translate-x-0.5" aria-hidden="true" />
        </button>
      </div>
      <SplitAction
        label={button.label}
        icon={button.icon}
        onClick={() => run(button.command)}
        tone={active ? "accent" : "veille"}
        pressed={button.pressed}
        shimmer
        className="mt-auto w-full"
      />
    </>
  );
}

export function HealthCard({ className }: { className?: string }) {
  const { health } = useAppState();
  const score = health?.score ?? null;
  const level = score === null ? undefined : text.levels.find((l) => score >= l.from);
  return (
    <BentoCard
      title={text.title}
      className={className}
      aside={
        level && (
          <Badge tone={level.tone} dot>
            {level.label}
          </Badge>
        )
      }
    >
      {health ? (
        <Score health={health} />
      ) : (
        <div className="flex flex-1 flex-col gap-5">
          <Skeleton className="h-20 w-40" />
          <Skeleton className="h-7" />
          <Skeleton className="h-24" />
          <Skeleton className="mt-auto h-13 rounded-full" />
        </div>
      )}
    </BentoCard>
  );
}
