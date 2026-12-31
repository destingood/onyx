import { BentoCard } from "@/components/ui/BentoCard";
import { PillButton } from "@/components/ui/PillButton";
import { Skeleton } from "@/components/ui/Skeleton";
import { ToggleTile } from "@/components/ui/ToggleTile";
import { inGame } from "@/data/mockData";
import { useAppState } from "@/hooks/useAppState";

export function InGameCard({ className }: { className?: string }) {
  const { inGameToggles, run } = useAppState();
  return (
    <BentoCard
      title={inGame.title}
      className={className}
      aside={
        <PillButton onClick={() => run(inGame.more.command)} className="uppercase">
          {inGame.more.label}
        </PillButton>
      }
    >
      <div className="grid flex-1 grid-cols-2 gap-2.5 @2xl:grid-cols-4">
        {inGameToggles
          ? inGameToggles.map((item) => <ToggleTile key={item.id} item={item} />)
          : [0, 1, 2, 3].map((i) => <Skeleton key={i} className="min-h-28" />)}
      </div>
    </BentoCard>
  );
}
