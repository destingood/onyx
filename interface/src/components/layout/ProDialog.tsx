import { Check, Sparkles, X } from "lucide-react";
import { Dialog } from "@/components/ui/Dialog";
import { PillButton } from "@/components/ui/PillButton";
import { SplitAction } from "@/components/ui/SplitAction";
import { pro } from "@/data/mockData";
import { useAppState } from "@/hooks/useAppState";

export function ProDialog() {
  const { proOpen, setProOpen, isPro, setPro } = useAppState();
  const choose = (value: boolean) => {
    setProOpen(false);
    setPro(value);
  };
  return (
    <Dialog open={proOpen} onClose={() => setProOpen(false)} label={pro.title} className="w-[560px]">
      <div className="p-6">
        <div className="flex items-start justify-between gap-4">
          <h2 className="font-display text-2xl font-extrabold text-accent uppercase">{pro.title}</h2>
          <button
            type="button"
            onClick={() => setProOpen(false)}
            aria-label={pro.close}
            className="grid size-8 place-items-center rounded-lg text-doux transition-colors hover:bg-tuile hover:text-texte"
          >
            <X className="size-4" aria-hidden="true" />
          </button>
        </div>
        <p className="mt-2 text-sm leading-relaxed text-doux">{pro.intro}</p>
        <ul className="mt-5 grid grid-cols-2 gap-x-5 gap-y-2.5">
          {pro.features.map((feature) => (
            <li key={feature} className="flex gap-2.5 text-[0.8125rem]">
              <Check className="mt-0.5 size-4 shrink-0 text-accent" aria-hidden="true" />
              {feature}
            </li>
          ))}
        </ul>
        <div className="mt-5 grid grid-cols-2 gap-3">
          {pro.prices.map((price) => (
            <p key={price.label} className="rounded-xl bg-tuile p-4">
              <span className="block font-mono text-2xl font-semibold tabular-nums">{price.value}</span>
              <span className="text-xs text-doux">{price.label}</span>
            </p>
          ))}
        </div>
        <div className="mt-5 flex items-center justify-between gap-4">
          <p className="text-xs text-discret">{pro.note}</p>
          {isPro ? (
            <PillButton onClick={() => choose(false)}>{pro.deactivate}</PillButton>
          ) : (
            <SplitAction size="sm" label={pro.activate} icon={Sparkles} onClick={() => choose(true)} />
          )}
        </div>
      </div>
    </Dialog>
  );
}
