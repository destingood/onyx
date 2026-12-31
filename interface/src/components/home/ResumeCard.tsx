import { Gamepad2, Play } from "lucide-react";
import { BentoCard } from "@/components/ui/BentoCard";
import { Skeleton } from "@/components/ui/Skeleton";
import { SplitAction } from "@/components/ui/SplitAction";
import { VideoBackdrop } from "@/components/ui/VideoBackdrop";
import { resume } from "@/data/mockData";
import { useAppState } from "@/hooks/useAppState";
import { cn } from "@/lib/cn";

const veil = "absolute inset-0 bg-linear-to-r from-carte/0 from-10% via-carte/90 via-48% to-carte to-65%";

export function ResumeCard({ className }: { className?: string }) {
  const { session, run } = useAppState();
  const button = session?.button ?? { label: resume.library, command: { type: "view", view: "jeux" } as const };
  return (
    <BentoCard className={cn("overflow-hidden", className)}>
      {session && (
        <>
          <VideoBackdrop videoUrl={session.videoUrl} posterUrl={session.posterUrl} className="right-1/4" />
          <div aria-hidden="true" className={veil} />
        </>
      )}
      <div className={cn("relative flex h-full flex-col", session && "ml-auto w-[62%]")}>
        <h2 className="text-xs font-semibold text-accent">{resume.kicker}</h2>
        {session === undefined ? (
          <Skeleton className="my-4 h-24" />
        ) : (
          <>
            <p className={cn("mt-1 font-display text-xl font-bold", session && "truncate")}>{session?.title ?? resume.emptyTitle}</p>
            <p className="mt-1 mb-4 text-xs text-doux">{session?.subtitle ?? resume.emptyText}</p>
          </>
        )}
        {session?.metrics && (
          <dl className="mb-4 flex gap-6">
            {session.metrics.map((m) => (
              <div key={m.label} className="flex flex-col-reverse justify-end">
                <dt className="text-xs text-doux">{m.label}</dt>
                <dd className="font-mono text-xl font-semibold whitespace-nowrap tabular-nums">{m.value}</dd>
              </div>
            ))}
          </dl>
        )}
        {session?.text && <p className="mb-2 text-sm font-semibold">{session.text}</p>}
        {session?.note && (
          <p className={cn("mb-4 text-xs leading-relaxed", (session.trend ?? 0) < 0 ? "text-alerte" : (session.trend ?? 0) > 0 ? "text-ok" : "text-doux")}>
            {session.note}
          </p>
        )}
        <SplitAction
          label={button.label}
          icon={button.command.type === "play" ? Play : Gamepad2}
          onClick={() => run(button.command)}
          className="mt-auto w-full"
        />
      </div>
    </BentoCard>
  );
}
