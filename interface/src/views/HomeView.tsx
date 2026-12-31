import { HealthCard } from "@/components/home/HealthCard";
import { InGameCard } from "@/components/home/InGameCard";
import { PlanCard } from "@/components/home/PlanCard";
import { ProgressCard } from "@/components/home/ProgressCard";
import { ResumeCard } from "@/components/home/ResumeCard";
import { TelemetryRow } from "@/components/home/TelemetryRow";
import { live, ui, user } from "@/data/mockData";
import { useAppState } from "@/hooks/useAppState";
import { Failure } from "./SectionView";
import { ViewShell } from "./ViewShell";

export function HomeView() {
  const { demo, active, failure } = useAppState();
  return (
    <ViewShell
      title={
        demo ? (
          <>
            {ui.hello} <span className="text-accent">{user.pseudo}</span>.
          </>
        ) : (
          <>
            {ui.hello}
            <span className="text-accent">.</span>
          </>
        )
      }
      subtitle={demo ? (active ? ui.statusOn : ui.statusOff) : ui.status}
    >
      {failure && <Failure text={failure} />}
      <div className="grid gap-4 @4xl:grid-cols-12">
        <HealthCard className="@4xl:col-span-5" />
        <PlanCard className="@4xl:col-span-7" />
        <InGameCard className="@4xl:col-span-7" />
        <ResumeCard className="@4xl:col-span-5" />
        <ProgressCard className="@4xl:col-span-12" />
      </div>
      <TelemetryRow title={live.title} />
    </ViewShell>
  );
}
