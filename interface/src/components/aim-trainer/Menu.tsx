import { BarChart3, Crosshair, Keyboard, ListVideo, LogOut, type LucideIcon, Play, Puzzle, Ruler, Settings2, Shapes } from "lucide-react";
import { motion } from "framer-motion";
import { resumeProfil } from "@/aim/balistique";
import { type Onglet, useAim } from "@/aim/useAim";
import { cn } from "@/lib/cn";
import { t } from "@/lib/langue";

const ENTREES: readonly (readonly { id: Onglet; label: string; icon: LucideIcon }[])[] = [
  [
    { id: "jouer", label: t("Jouer"), icon: Play },
    { id: "playlists", label: t("Playlists"), icon: ListVideo },
    { id: "psa", label: t("Trouve ta sensi"), icon: Ruler },
    { id: "studio", label: t("Créer un mode"), icon: Shapes },
  ],
  [
    { id: "stats", label: t("Benchmarks & stats"), icon: BarChart3 },
    { id: "plugins", label: t("Plugins & imports"), icon: Puzzle },
  ],
  [
    { id: "viseur", label: t("Viseur"), icon: Crosshair },
    { id: "reglages", label: t("Réglages"), icon: Settings2 },
    { id: "touches", label: t("Touches"), icon: Keyboard },
  ],
];

/** Menu de la visée. Sous 1180 px, il ne garde que ses icônes. */
export function Menu({ surProfil, surQuitte }: { surProfil: () => void; surQuitte: () => void }) {
  const { onglet, va, profil, fovVertical } = useAim();
  const r = resumeProfil(profil);
  return (
    <nav aria-label={t("Entraînement à la visée")} className="flex w-16 shrink-0 flex-col bg-rail px-2.5 pt-1 pb-3 min-[1180px]:w-56 min-[1180px]:px-3">
      <div className="flex min-h-0 flex-1 flex-col gap-4 overflow-y-auto">
        {ENTREES.map((groupe, i) => (
          <ul key={i} className="flex flex-col gap-0.5">
            {groupe.map(({ id, label, icon: Icon }) => {
              const on = id === onglet;
              return (
                <li key={id}>
                  <button
                    type="button"
                    title={label}
                    aria-current={on ? "page" : undefined}
                    onClick={() => va(id)}
                    className={cn("relative isolate flex h-10 w-full items-center gap-3 rounded-lg px-3 text-left text-sm font-medium transition-colors", on ? "text-accent" : "text-doux hover:bg-texte/[0.04] hover:text-texte")}
                  >
                    {on && <motion.span layoutId="menu-visee" aria-hidden="true" transition={{ type: "spring", stiffness: 480, damping: 38 }} className="absolute inset-0 -z-10 rounded-lg border border-accent/35 bg-accent/12" />}
                    <Icon className="size-[1.125rem] shrink-0" aria-hidden="true" />
                    <span className="truncate max-[1179px]:sr-only">{label}</span>
                  </button>
                </li>
              );
            })}
          </ul>
        ))}
      </div>
      <div className="mt-3 flex shrink-0 flex-col gap-2 border-t border-texte/[0.07] pt-3">
        <div className="rounded-xl bg-carte p-3 max-[1179px]:hidden">
          <button type="button" onClick={surProfil} className="block w-full text-left">
            <span className="block truncate text-xs text-doux">{r.jeu.nom}</span>
            <span className="mt-0.5 block font-mono text-sm font-semibold tabular-nums">{r.cm.toFixed(1)} cm/360°</span>
          </button>
          <button type="button" onClick={() => useAim.setState({ fovVertical: !fovVertical })} title={t("Passer du champ horizontal au vertical")} className="mt-1.5 font-mono text-xs text-doux tabular-nums transition-colors hover:text-texte">
            {fovVertical ? `${r.v.toFixed(0)}° VFOV` : `${r.h.toFixed(0)}° HFOV`}
          </button>
        </div>
        <button type="button" onClick={surQuitte} title={t("Quitter")} className="flex h-10 items-center gap-3 rounded-lg px-3 text-sm font-medium text-doux transition-colors hover:bg-texte/[0.04] hover:text-texte">
          <LogOut className="size-[1.125rem] shrink-0" aria-hidden="true" />
          <span className="max-[1179px]:sr-only">{t("Quitter")}</span>
        </button>
      </div>
    </nav>
  );
}
