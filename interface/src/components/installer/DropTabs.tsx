import { ArrowRight } from "lucide-react";
import { VideoBackdrop } from "@/components/ui/VideoBackdrop";
import { Nix } from "@/components/mascot/Nix";
import { PillButton } from "@/components/ui/PillButton";
import { type ReleasePack } from "@/installer/releasePack/releasePackSchema";
import { adresseMedia } from "@/installer/releasePack/theme";
import { visage } from "@/installer/scene";
import { t } from "@/lib/langue";
import type { UpdateSnapshot } from "@/services/updater/contract";
import { BeforeAfterSlider } from "./BeforeAfterSlider";

/** Vidéo ou affiche de la version ; sans média, NIX dans l'allure de la version. */
function Illustration({ pack, s, calme }: { pack: ReleasePack; s: UpdateSnapshot; calme: boolean }) {
  const video = calme ? undefined : adresseMedia(pack, "heroVideoUrl");
  const affiche = adresseMedia(pack, "heroPosterUrl");
  return (
    <div className="relative min-h-20 flex-1 overflow-hidden rounded-2xl border border-texte/[0.08] bg-carte/90">
      {video || affiche ? (
        <VideoBackdrop videoUrl={video} posterUrl={affiche} />
      ) : (
        <span className="absolute inset-0 grid place-items-center text-accent">
          <Nix state={visage({ ...s, state: "available" }, pack.theme.mascotVariant)} awake={false} className="h-[78%] max-h-32" />
        </span>
      )}
    </div>
  );
}

export function Apercu({ pack, s, calme, drill, onDrill }: { pack: ReleasePack; s: UpdateSnapshot; calme: boolean; drill: boolean; onDrill: () => void }) {
  const chiffres = pack.changes.filter((c) => c.metricAfter);
  return (
    <div className="grid h-full min-h-0 grid-cols-[minmax(0,1.35fr)_minmax(0,1fr)] gap-4">
      <BeforeAfterSlider pack={pack} before={s.currentVersion || "—"} />
      <div className="flex min-h-0 flex-col gap-3">
        <h2 className="line-clamp-3 font-display text-lg leading-snug font-bold text-balance">{pack.tagline}</h2>
        {chiffres.length > 0 && (
          <dl className="space-y-1.5">
            {chiffres.map((c) => (
              <div key={c.title} className="flex items-baseline justify-between gap-3 border-b border-texte/[0.08] pb-1.5">
                <dt className="truncate text-xs text-doux">{c.title}</dt>
                <dd className="shrink-0 font-mono text-sm font-bold text-accent tabular-nums">{c.metricAfter}</dd>
              </div>
            ))}
          </dl>
        )}
        <Illustration pack={pack} s={s} calme={calme} />
        {drill && (
          <PillButton tone="accent" onClick={onDrill}>
            {t("Un échauffement en attendant ?")}
            <ArrowRight className="size-3.5" aria-hidden="true" />
          </PillButton>
        )}
      </div>
    </div>
  );
}

/** Trois cartes au plus. Un gain en FPS sans source ne passe pas le contrôle du pack. */
export function Nouveautes({ pack }: { pack: ReleasePack }) {
  if (pack.changes.length === 0) return <p className="grid h-full place-items-center text-sm text-doux">{t("Les notes de cette version ne sont pas encore publiées.")}</p>;
  return (
    <ul className="grid h-full min-h-0 auto-cols-fr grid-flow-col content-center gap-4">
      {pack.changes.map((c) => (
        <li key={c.title} className="flex min-h-60 flex-col overflow-hidden rounded-2xl border border-texte/[0.08] bg-carte/95 p-5">
          <p className="text-xs font-semibold text-accent">{c.category}</p>
          <h3 className="mt-1.5 line-clamp-3 font-display text-[0.9375rem] leading-snug font-bold">{c.title}</h3>
          {c.text && <p className="mt-2 line-clamp-5 text-[0.8125rem] leading-relaxed text-doux">{c.text}</p>}
          {c.metricAfter && (
            <div className="mt-auto pt-3">
              <p className="flex flex-wrap items-baseline gap-x-2 font-mono font-bold tabular-nums">
                {c.metricBefore && (
                  <>
                    <span className="text-sm text-discret">{c.metricBefore}</span>
                    <ArrowRight className="size-3.5 self-center text-discret" aria-hidden="true" />
                  </>
                )}
                <span className="text-2xl text-accent">{c.metricAfter}</span>
              </p>
              {c.metricSource && <p className="mt-1 line-clamp-2 text-[0.6875rem] text-discret">{c.metricSource}</p>}
            </div>
          )}
        </li>
      ))}
    </ul>
  );
}
