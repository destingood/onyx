import { ArrowRight, AppWindow, Brush, Copy, FileSearch, Gauge, HardDrive, HeartPulse, type LucideIcon, Moon, PackageX, Radar, Settings2, Sparkles, Trash2 } from "lucide-react";
import { useRef } from "react";
import { AnimatedNumber } from "@/components/ui/AnimatedNumber";
import { Badge } from "@/components/ui/Badge";
import { BentoCard } from "@/components/ui/BentoCard";
import { HatchGauge } from "@/components/ui/HatchGauge";
import { PillButton } from "@/components/ui/PillButton";
import { SplitAction } from "@/components/ui/SplitAction";
import type { Disque, ViewContent, ViewSection } from "@/data/types";
import { useAppState } from "@/hooks/useAppState";
import { useIsAwake } from "@/hooks/useIsAwake";
import { cn } from "@/lib/cn";
import { t } from "@/lib/langue";
import { SectionView } from "./SectionView";
import { ViewShell } from "./ViewShell";

const icones: Record<string, LucideIcon> = {
  stockage: HardDrive,
  nettoyage: Trash2,
  "nettoyage-applis": AppWindow,
  "gros-fichiers": FileSearch,
  "applis-lourdes": Copy,
  restes: PackageX,
  dormants: Moon,
  disques: HeartPulse,
  "vitesse-disques": Gauge,
  entretien: Brush,
  "reglages-stockage": Settings2,
};

function CarteDisque({ disque: d }: { disque: Disque }) {
  const { run } = useAppState();
  return (
    <BentoCard className="p-4">
      <div className="flex items-center gap-3">
        <span className="grid size-9 shrink-0 place-items-center rounded-xl bg-tuile text-accent">
          <HardDrive className="size-4" aria-hidden="true" />
        </span>
        <div className="min-w-0 flex-1">
          <h2 className="text-sm font-semibold">{t("Disque {0}", d.nom)}</h2>
          <p className="truncate text-xs text-discret">{d.type ?? t("Type inconnu")}</p>
        </div>
        <Badge tone={d.ton}>
          <span className="font-mono tabular-nums">{d.occupe} %</span>
        </Badge>
      </div>
      <p className="mt-4 flex items-baseline gap-1.5 font-mono font-semibold tabular-nums">
        {/* Le compteur défile en entiers : une valeur à virgule (To) s'écrit telle quelle. */}
        {Number.isInteger(d.valeur) ? <AnimatedNumber value={d.valeur} className="text-[1.75rem] leading-none" /> : <span className="text-[1.75rem] leading-none">{d.valeur.toLocaleString(document.documentElement.lang)}</span>}
        <span className="text-sm text-doux">{d.unite}</span>
      </p>
      <p className="mt-1.5 mb-3 text-xs text-doux">{t("Libres sur {0}", d.total)}{d.systeme && " · Windows"}</p>
      <HatchGauge value={d.occupe} label={t("Disque {0} occupé", d.nom)} tone={d.ton} segments={28} />
      {d.ton !== "ok" && (
        <PillButton className="mt-3 w-full" aria-label={t("Analyser le disque {0}", d.nom)} onClick={() => run({ type: "host", cmd: "outil", nom: "stockage" })}>
          {t("Analyser")}
        </PillButton>
      )}
    </BentoCard>
  );
}

/** Radar décoratif : deux anneaux fixes et un faisceau qui tourne (transform seul), arrêté dès que la page n'est plus regardée ou en Mode jeu. */
function Balayage() {
  const box = useRef<HTMLDivElement>(null);
  const awake = useIsAwake(box);
  return (
    <div ref={box} aria-hidden="true" className="pointer-events-none relative hidden size-44 shrink-0 @2xl:block">
      <div className="absolute inset-0 rounded-full border border-accent/20" />
      <div className="absolute inset-7 rounded-full border border-accent/20" />
      <div className="absolute inset-14 rounded-full border border-accent/35" />
      <div className={cn("anime-balayage absolute inset-0 rounded-full bg-[conic-gradient(from_0deg,transparent_72%,rgb(227_183_92/0.38))]", !awake && "en-pause")} />
      <Sparkles className="absolute inset-0 m-auto size-6 text-accent" />
    </div>
  );
}

type Lignes = Extract<ViewSection, { kind: "rows" }>;

export function StockageView({ content }: { content: ViewContent | undefined }) {
  const { run, failure } = useAppState();
  if (!content) return <SectionView view="stockage" content={content} failure={failure} />;
  const disques = content.sections.flatMap((s) => (s.kind === "disques" ? s.items : []));
  const outils = content.sections.filter((s): s is Lignes => s.kind === "rows" && !s.items.some((i) => i.button?.command.type === "host" && i.button.command.cmd === "page"));
  return (
    <ViewShell title={content.title} subtitle={content.subtitle}>
      {disques.length > 0 && (
        <div className="grid gap-4 @lg:grid-cols-2 @4xl:grid-cols-4">
          {disques.map((d) => (
            <CarteDisque key={d.nom} disque={d} />
          ))}
        </div>
      )}

      <BentoCard className="overflow-hidden p-6">
        <div aria-hidden="true" className="pointer-events-none absolute -top-40 -right-24 size-[460px] rounded-full bg-[radial-gradient(closest-side,rgb(227_183_92/0.16),transparent)]" />
        <div className="relative flex items-center justify-between gap-8">
          <div className="min-w-0">
            <div className="flex flex-wrap items-center gap-2">
              <Badge tone="accent">{t("Prêt à analyser")}</Badge>
              <Badge>{t("Aperçu avant suppression")}</Badge>
            </div>
            <h2 className="mt-4 font-display text-[clamp(1.25rem,2.6cqw,1.875rem)] leading-tight font-extrabold uppercase">{t("Centre de nettoyage")}</h2>
            <p className="mt-2 max-w-[56ch] text-sm leading-relaxed text-doux">
              {t("ONYX montre ce qui prend de la place, élément par élément. Tu coches, tu vérifies la liste, puis tu supprimes.")}
            </p>
            <div className="mt-5 flex flex-wrap items-center gap-3">
              <SplitAction label={t("Lancer l'analyse")} icon={Radar} shimmer className="min-w-60" onClick={() => run({ type: "host", cmd: "page", nom: "disques" })} />
              <PillButton className="h-11 px-5 text-[0.8125rem]" onClick={() => run({ type: "host", cmd: "outil", nom: "gros-fichiers" })}>
                {t("Gros fichiers")}
              </PillButton>
            </div>
          </div>
          <Balayage />
        </div>
      </BentoCard>

      {outils.map((section) => (
        <BentoCard key={section.title} title={section.title}>
          <ul className="-mx-2 divide-y divide-texte/[0.06]">
            {section.items.map(({ id, title, description, meta, button }) => {
              const nom = button?.command.type === "host" ? button.command.nom : id;
              const Icon = icones[nom] ?? HardDrive;
              return (
                <li key={id} className="group flex items-center gap-4 px-2 py-3 transition-colors duration-200 hover:bg-tuile/60">
                  <span className="grid size-10 shrink-0 place-items-center rounded-xl bg-tuile text-doux transition-colors duration-200 group-hover:text-accent">
                    <Icon className="size-[1.125rem]" aria-hidden="true" />
                  </span>
                  <div className="min-w-0 flex-1">
                    <p className="flex flex-wrap items-center gap-2 text-sm font-semibold">
                      {title}
                      {nom === "nettoyage-applis" && <span className="rounded-md bg-accent/12 px-1.5 py-0.5 font-mono text-[0.6875rem] text-accent">winapp2</span>}
                    </p>
                    <p className="mt-0.5 text-[0.8125rem] leading-snug text-doux">{description}</p>
                  </div>
                  {meta && <span className="font-mono text-[0.8125rem] whitespace-nowrap text-accent">{meta}</span>}
                  {button && (
                    <PillButton onClick={() => run(button.command)} aria-label={`${button.label} : ${title}`} className="min-w-24">
                      {button.label}
                      <ArrowRight className="size-3.5 transition-transform duration-200 group-hover:translate-x-0.5" aria-hidden="true" />
                    </PillButton>
                  )}
                </li>
              );
            })}
          </ul>
        </BentoCard>
      ))}
    </ViewShell>
  );
}
