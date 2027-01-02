import { useState } from "react";
import { Area, AreaChart, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import type { Rythme } from "@/aim/types";
import { PillTabs } from "@/components/ui/PillTabs";
import { t } from "@/lib/langue";
import { nombre } from "./textes";

type Serie = "ecarts" | "serie" | "ips";

/** Le rythme de la partie : temps entre deux tirs, série en cours, FPS de l'arène. */
export function Courbe({ rythme, maintenu }: { rythme: Rythme; maintenu: boolean }) {
  const [serie, setSerie] = useState<Serie>(maintenu ? "serie" : "ecarts");
  const valeurs = rythme[serie];
  const unite = serie === "ecarts" ? " ms" : serie === "ips" ? " FPS" : "";
  const tabs = [
    ...(maintenu ? [] : [{ id: "ecarts", label: t("Temps entre tirs") }]),
    { id: "serie", label: t("Série") },
    { id: "ips", label: t("FPS de l'arène") },
  ];
  return (
    <div className="flex min-w-0 flex-col gap-3">
      <PillTabs label={t("Courbe affichée")} value={serie} onChange={(v) => setSerie(v as Serie)} tabs={tabs} />
      <div className="h-36">
        {valeurs.length > 1 ? (
          <ResponsiveContainer>
            <AreaChart data={valeurs.map((v, i) => ({ i: i + 1, v }))} margin={{ top: 6, right: 4, bottom: 0, left: 0 }}>
              <XAxis dataKey="i" hide />
              <YAxis width={44} tickLine={false} axisLine={false} tick={{ fill: "var(--color-doux)", fontSize: 11 }} tickCount={3} allowDecimals={false} domain={[0, "auto"]} />
              <Tooltip
                cursor={{ stroke: "var(--color-discret)" }}
                content={({ active, payload }) =>
                  active && payload?.[0] ? (
                    <span className="rounded-lg border border-texte/10 bg-carte px-2.5 py-1.5 font-mono text-xs text-texte">
                      {nombre(Number(payload[0].value))}
                      {unite}
                    </span>
                  ) : null
                }
              />
              <Area dataKey="v" type="monotone" stroke="var(--color-accent)" strokeWidth={2} fill="var(--color-accent)" fillOpacity={0.12} isAnimationActive={false} dot={false} />
            </AreaChart>
          </ResponsiveContainer>
        ) : (
          <p className="grid h-full place-items-center text-xs text-doux">{t("Pas assez de points pour tracer une courbe.")}</p>
        )}
      </div>
    </div>
  );
}
