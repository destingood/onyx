import { Lock, RotateCw, TriangleAlert } from "lucide-react";
import { TelemetryRow } from "@/components/home/TelemetryRow";
import { BentoCard } from "@/components/ui/BentoCard";
import { PillButton } from "@/components/ui/PillButton";
import { Skeleton } from "@/components/ui/Skeleton";
import { ToggleTile } from "@/components/ui/ToggleTile";
import { viewLabel } from "@/config/navigation";
import { ui } from "@/data/mockData";
import type { ViewContent, ViewId, ViewSection } from "@/data/types";
import { useAppState } from "@/hooks/useAppState";
import { ViewShell } from "./ViewShell";

export function Section({ section }: { section: ViewSection }) {
  const { run } = useAppState();
  switch (section.kind) {
    case "stats":
      return (
        <div className="grid grid-cols-3 gap-4">
          {section.items.map((s) => (
            <BentoCard key={s.label}>
              <p className="text-[0.8125rem] font-semibold text-doux">{s.label}</p>
              <p className="mt-2 font-mono text-2xl font-semibold tabular-nums">{s.value}</p>
              <p className="mt-1 text-xs text-discret first-letter:uppercase">{s.hint}</p>
            </BentoCard>
          ))}
        </div>
      );
    case "toggles":
      return (
        <BentoCard title={section.title}>
          <div className="grid grid-cols-2 gap-2.5 @4xl:grid-cols-4">
            {section.items.map((item) => (
              <ToggleTile key={item.id} item={item} />
            ))}
          </div>
        </BentoCard>
      );
    case "rows":
      return (
        <BentoCard title={section.title}>
          <ul className="divide-y divide-texte/[0.07]">
            {section.items.map(({ id, title, description, meta, pro, button }) => (
              <li key={id} className="flex items-center gap-4 py-3.5 first:pt-0 last:pb-0">
                <div className="min-w-0 flex-1">
                  <p className="text-sm font-semibold">{title}</p>
                  <p className="mt-0.5 text-[0.8125rem] leading-snug text-doux">{description}</p>
                </div>
                {meta && <span className="font-mono text-[0.8125rem] whitespace-nowrap text-accent">{meta}</span>}
                {pro && (
                  <span className="flex items-center gap-1.5 text-xs font-semibold text-accent">
                    <Lock className="size-3.5" aria-hidden="true" />
                    Pro
                  </span>
                )}
                {button && (
                  <PillButton onClick={() => run(button.command)} aria-label={`${button.label} : ${title}`} className="min-w-20">
                    {button.label}
                  </PillButton>
                )}
              </li>
            ))}
          </ul>
        </BentoCard>
      );
    case "disques":
      return null; // dessinés par StockageView
    case "telemetry":
      return <TelemetryRow title={section.title} />;
  }
}

/** ONYX n'a pas pu lire : ce qu'il en dit, et de quoi recommencer. */
export function Failure({ text, onRetry }: { text: string; onRetry?: () => void }) {
  const { retry } = useAppState();
  return (
    <div role="alert" className="flex items-center gap-4 rounded-2xl border border-alerte/35 bg-carte p-5">
      <TriangleAlert className="size-6 shrink-0 text-alerte" aria-hidden="true" />
      <p className="flex-1 text-sm">{text}</p>
      <PillButton onClick={onRetry ?? retry}>
        <RotateCw className="size-3.5" aria-hidden="true" />
        {ui.retry}
      </PillButton>
    </div>
  );
}

export function SectionView({ view, content, failure }: { view: ViewId; content: ViewContent | undefined; failure: string | null }) {
  if (!content)
    return (
      <ViewShell key="attente" title={viewLabel(view) || ui.account} subtitle={failure ? "" : ui.loading}>
        {failure ? (
          <Failure text={failure} />
        ) : (
          <>
            <Skeleton className="h-28 rounded-2xl" />
            <Skeleton className="h-64 rounded-2xl" />
          </>
        )}
      </ViewShell>
    );
  return (
    <ViewShell key="contenu" title={content.title} subtitle={content.subtitle}>
      {failure && <Failure text={failure} />}
      {content.sections.map((section, i) => (
        <Section key={i} section={section} />
      ))}
    </ViewShell>
  );
}
