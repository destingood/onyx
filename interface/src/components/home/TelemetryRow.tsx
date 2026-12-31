import { motion } from "framer-motion";
import { useId } from "react";
import { Area, AreaChart, ResponsiveContainer, YAxis } from "recharts";
import { staggerItem } from "@/components/ui/BentoCard";
import { live, telemetryCards } from "@/data/mockData";
import type { TelemetryCard } from "@/data/types";
import { useTelemetry } from "@/hooks/useLiveTelemetry";

function LiveCard({ card }: { card: TelemetryCard }) {
  const { current, history, simulated } = useTelemetry();
  const gradient = useId();
  const Icon = card.icon;
  const read = current?.[card.key];
  const value = read == null ? null : Math.round(read);
  return (
    <motion.article variants={staggerItem} className="relative overflow-hidden rounded-2xl border border-texte/[0.07] bg-carte pt-4">
      <div className="px-4">
        <h3 className="flex items-center gap-2 text-[0.8125rem] font-semibold text-doux">
          <Icon className="size-4 text-accent" aria-hidden="true" />
          {card.label}
        </h3>
        <p className="mt-2 flex items-baseline gap-1.5 font-mono tabular-nums">
          <span className="text-[1.75rem] leading-none font-semibold">{value ?? "—"}</span>
          <span className="text-sm text-discret">{card.unit}</span>
        </p>
        {card.detail && simulated && <p className="mt-1.5 truncate text-xs text-discret">{card.detail}</p>}
      </div>
      <div className="mt-2 h-12" aria-hidden="true">
        <ResponsiveContainer width="100%" height="100%">
          <AreaChart data={history} margin={{ top: 4, right: 0, bottom: 0, left: 0 }} accessibilityLayer={false}>
            <defs>
              <linearGradient id={gradient} x1="0" y1="0" x2="0" y2="1">
                <stop offset="0%" stopColor="var(--color-accent)" stopOpacity={0.32} />
                <stop offset="100%" stopColor="var(--color-accent)" stopOpacity={0} />
              </linearGradient>
            </defs>
            <YAxis hide domain={[0, card.max]} />
            <Area
              type="monotone"
              dataKey={card.key}
              stroke="var(--color-accent)"
              strokeWidth={1.75}
              fill={`url(#${gradient})`}
              isAnimationActive={false}
              dot={false}
              activeDot={false}
            />
          </AreaChart>
        </ResponsiveContainer>
      </div>
    </motion.article>
  );
}

export function TelemetryRow({ title }: { title: string }) {
  const { simulated } = useTelemetry();
  // ONYX ne mesure pas de ping en continu : il montre la température à la place.
  const cards = telemetryCards.filter((c) => c.key !== (simulated ? "temp" : "ping"));
  return (
    <section aria-label={title}>
      <motion.header variants={staggerItem} className="mb-3 flex items-center gap-3">
        <h2 className="titre-carte">{title}</h2>
        <span className="text-xs text-discret">{live.hint}</span>
      </motion.header>
      <div className="grid grid-cols-2 gap-4 @4xl:grid-cols-4">
        {cards.map((card) => (
          <LiveCard key={card.key} card={card} />
        ))}
      </div>
    </section>
  );
}
