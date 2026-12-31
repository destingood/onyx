import { CircuitBoard, Cpu, Fan, Gpu, HardDrive, type LucideIcon, MemoryStick, Monitor, Network } from "lucide-react";
import { useId } from "react";
import { Area, AreaChart, ResponsiveContainer, YAxis } from "recharts";
import { BentoCard } from "@/components/ui/BentoCard";
import { PillButton } from "@/components/ui/PillButton";
import type { PcFiche } from "@/data/types";
import { cn } from "@/lib/cn";
import { t } from "@/lib/langue";

const ICONES: Record<string, LucideIcon> = {
  processeur: Cpu,
  graphique: Gpu,
  memoire: MemoryStick,
  stockage: HardDrive,
  cartemere: CircuitBoard,
  reseau: Network,
  systeme: Monitor,
};

export type Froid = "ventirad" | "watercooling";
const FROIDS: [Froid, string][] = [
  ["ventirad", t("Ventirad")],
  ["watercooling", t("Watercooling")],
];

interface PcFicheCardProps {
  fiche: PcFiche;
  courbe: { v: number | null }[];
  /** Absent : pas de refroidisseur à dessiner (portable, autre pièce). */
  froid?: Froid;
  onFroid: (froid: Froid) => void;
  onVentilation: () => void;
  className?: string;
}

export function PcFicheCard({ fiche, courbe, froid, onFroid, onVentilation, className }: PcFicheCardProps) {
  const degrade = useId();
  const Icone = ICONES[fiche.id] ?? Monitor;
  return (
    <BentoCard className={className}>
      <div className="flex items-center gap-3.5">
        <span className="grid size-11 shrink-0 place-items-center rounded-full bg-accent/12 text-accent">
          <Icone className="size-5" aria-hidden="true" />
        </span>
        <div className="min-w-0">
          <h2 className="titre-carte">{fiche.titre}</h2>
          <p className="mt-0.5 text-[0.8125rem] leading-snug text-doux">{fiche.nom ?? t("Modèle non lu")}</p>
        </div>
      </div>

      {fiche.courbe && (
        <>
          <div className="mt-5 flex items-baseline justify-between gap-3 font-mono tabular-nums">
            <p className="flex items-baseline gap-1.5">
              <span className="text-[2.75rem] leading-none font-semibold">{fiche.grand ?? "—"}</span>
              <span className="text-base text-discret">{fiche.unite}</span>
            </p>
            {fiche.second && <p className="text-lg text-doux">{fiche.second}</p>}
          </div>
          <p className="mt-4 text-xs text-discret">{fiche.courbe}</p>
          <div className="mt-1.5 h-16 overflow-hidden rounded-xl bg-tuile/60" aria-hidden="true">
            <ResponsiveContainer width="100%" height="100%">
              <AreaChart data={courbe} margin={{ top: 6, right: 0, bottom: 0, left: 0 }} accessibilityLayer={false}>
                <defs>
                  <linearGradient id={degrade} x1="0" y1="0" x2="0" y2="1">
                    <stop offset="0%" stopColor="var(--color-accent)" stopOpacity={0.32} />
                    <stop offset="100%" stopColor="var(--color-accent)" stopOpacity={0} />
                  </linearGradient>
                </defs>
                <YAxis hide domain={[0, fiche.max ?? ((haut: number) => Math.max(1, haut * 1.15))]} />
                <Area type="monotone" dataKey="v" hide={courbe.length < 2} stroke="var(--color-accent)" strokeWidth={1.75} fill={`url(#${degrade})`} isAnimationActive={false} dot={false} activeDot={false} />
              </AreaChart>
            </ResponsiveContainer>
          </div>
        </>
      )}

      <dl className="mt-4 divide-y divide-texte/[0.07] text-[0.8125rem]">
        {fiche.lignes.map(([nom, valeur], i) => (
          <div key={i} className="flex items-baseline justify-between gap-4 py-2.5">
            <dt className="shrink-0 text-doux">{nom}</dt>
            <dd className="text-right font-medium tabular-nums">{valeur}</dd>
          </div>
        ))}
      </dl>

      {froid && (
        <div className="mt-auto border-t border-texte/[0.07] pt-4">
          <h3 className="text-[0.8125rem] font-semibold">{t("Refroidissement")}</h3>
          <p className="mt-0.5 text-xs text-discret">{t("Windows ne le voit pas : choisis celui de ton PC pour le dessin.")}</p>
          <div className="mt-3 flex flex-wrap items-center gap-2">
            <div role="group" aria-label={t("Refroidissement")} className="flex rounded-full bg-tuile p-1">
              {FROIDS.map(([id, nom]) => (
                <button
                  key={id}
                  type="button"
                  aria-pressed={froid === id}
                  onClick={() => onFroid(id)}
                  className={cn("h-7 rounded-full px-3 text-xs font-semibold transition-colors duration-200", froid === id ? "bg-accent text-encre" : "text-doux hover:text-texte")}
                >
                  {nom}
                </button>
              ))}
            </div>
            <PillButton onClick={onVentilation} className="ml-auto h-9">
              <Fan className="size-3.5" aria-hidden="true" />
              {t("Ventilation")}
            </PillButton>
          </div>
        </div>
      )}
    </BentoCard>
  );
}
