import { AnimatePresence, motion } from "framer-motion";
import { CircleCheck, Lock, Undo2 } from "lucide-react";
import { Badge } from "@/components/ui/Badge";
import { BentoCard } from "@/components/ui/BentoCard";
import { PillButton } from "@/components/ui/PillButton";
import { Skeleton } from "@/components/ui/Skeleton";
import { plan, pro, ui } from "@/data/mockData";
import { useAppState } from "@/hooks/useAppState";

export function PlanCard({ className }: { className?: string }) {
  const { demo, steps, applyAction, revert, proOffered, run } = useAppState();
  return (
    <BentoCard
      title={plan.title}
      className={className}
      aside={
        <div className="flex items-center gap-2">
          {revert && (
            <PillButton onClick={() => run(revert.command)}>
              <Undo2 className="size-3.5" aria-hidden="true" />
              {revert.label}
            </PillButton>
          )}
          {steps && <Badge tone={steps.length === 0 ? "ok" : "neutre"}>{plan.counter(steps.length)}</Badge>}
        </div>
      }
    >
      <ol className="relative flex-1 divide-y divide-texte/[0.07]">
        <AnimatePresence initial={false} mode="popLayout">
          {steps?.slice(0, plan.visibleCount).map((action, i) => (
            <motion.li
              key={action.id}
              layout="position"
              initial={{ opacity: 0, y: 12 }}
              animate={{ opacity: 1, y: 0 }}
              exit={{ opacity: 0, x: 24 }}
              transition={{ duration: 0.3, ease: [0.16, 1, 0.3, 1] }}
              className="flex items-center gap-4 py-3.5"
            >
              <span className="font-mono text-sm font-semibold text-accent tabular-nums">{String(i + 1).padStart(2, "0")}</span>
              <div className="min-w-0 flex-1">
                <p className="text-sm font-semibold">{action.title}</p>
                <p className="mt-0.5 text-[0.8125rem] leading-snug text-doux">{action.description}</p>
              </div>
              <span className="font-mono text-[0.8125rem] font-semibold whitespace-nowrap text-accent tabular-nums">
                {action.gain ?? plan.points(action.points ?? 0)}
              </span>
              <PillButton
                onClick={() => applyAction(action.id)}
                aria-label={`${action.buttonLabel} : ${action.title}`}
                className="min-w-18 uppercase"
              >
                {action.buttonLabel}
              </PillButton>
            </motion.li>
          ))}
        </AnimatePresence>
        {!steps &&
          [0, 1, 2].map((i) => (
            <li key={i} className="py-3">
              <Skeleton className="h-11" />
            </li>
          ))}
        {steps?.length === 0 && (
          <li className="flex items-center gap-4 py-6">
            <CircleCheck className="size-8 shrink-0 text-ok" aria-hidden="true" />
            <div>
              <p className="text-sm font-semibold">{plan.emptyTitle}</p>
              <p className="text-[0.8125rem] text-doux">{plan.emptyText}</p>
            </div>
          </li>
        )}
      </ol>
      {proOffered && (
        <div className="mt-3 flex items-center gap-3.5 rounded-xl bg-tuile p-3.5">
          <Lock className="size-5 shrink-0 text-accent" aria-hidden="true" />
          <div className="min-w-0 flex-1">
            <p className="text-sm font-semibold">{demo ? pro.locked(pro.features.length) : pro.title}</p>
            <p className="truncate text-xs text-doux">{pro.lockedHint}</p>
          </div>
          <PillButton tone="accent" onClick={() => run({ type: "openPro" })} className="uppercase">
            {ui.unlock}
          </PillButton>
        </div>
      )}
    </BentoCard>
  );
}
