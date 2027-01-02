import { MoveHorizontal } from "lucide-react";
import { useRef, useState } from "react";
import { adresseMedia, sansV } from "@/installer/releasePack/theme";
import type { ReleasePack } from "@/installer/releasePack/releasePackSchema";
import { t } from "@/lib/langue";
import { MorphBackdropCanvas } from "./MorphBackdropCanvas";

const borne = (v: number) => Math.min(100, Math.max(0, v));

/** Une image fournie avec la version, ou le décor de la version : plan filaire avant, surface finie après. */
function Face({ pack, apres }: { pack: ReleasePack; apres: boolean }) {
  const src = adresseMedia(pack, apres ? "afterImageUrl" : "beforeImageUrl");
  const [casse, setCasse] = useState<string>();
  if (src && casse !== src) return <img src={src} alt="" draggable={false} onError={() => setCasse(src)} className="absolute inset-0 size-full object-cover" />;
  const { accentHex, secondaryHex, bgPattern } = pack.theme;
  return <MorphBackdropCanvas progress={apres ? 1 : 0} pattern={bgPattern} accent={apres ? accentHex : "#7d8489"} second={apres ? secondaryHex : "#565d62"} still />;
}

/** Souris, doigt et clavier déplacent la séparation ; seul `clip-path` change. */
export function BeforeAfterSlider({ pack, before }: { pack: ReleasePack; before: string }) {
  const cadre = useRef<HTMLDivElement>(null);
  const [x, setX] = useState(50);
  const chiffre = pack.changes.find((c) => c.metricBefore && c.metricAfter);
  const suis = (e: React.PointerEvent) => {
    const r = cadre.current?.getBoundingClientRect();
    if (r) setX(borne(((e.clientX - r.left) / r.width) * 100));
  };
  const clavier = (e: React.KeyboardEvent) => {
    const pas = { ArrowLeft: -5, ArrowRight: 5, Home: -100, End: 100 }[e.key];
    if (pas === undefined) return;
    e.preventDefault();
    setX((v) => borne(v + pas));
  };
  const face = (apres: boolean) => (
    <>
      <Face pack={pack} apres={apres} />
      <div className={`absolute inset-x-4 bottom-3 ${apres ? "text-right" : "text-left"}`}>
        <p className={`text-[0.6875rem] font-bold uppercase ${apres ? "text-accent" : "text-doux"}`}>{apres ? t("Après") : t("Avant")}</p>
        <p className="font-mono text-2xl leading-tight font-bold tabular-nums">{chiffre ? (apres ? chiffre.metricAfter : chiffre.metricBefore) : `v${apres ? sansV(pack.version) : before}`}</p>
        {chiffre && <p className="truncate text-xs text-doux">{chiffre.title}</p>}
      </div>
    </>
  );
  return (
    <div
      ref={cadre}
      onPointerDown={(e) => {
        e.currentTarget.setPointerCapture(e.pointerId);
        suis(e);
      }}
      onPointerMove={(e) => e.currentTarget.hasPointerCapture(e.pointerId) && suis(e)}
      className="relative h-full min-h-44 cursor-ew-resize touch-none overflow-hidden rounded-2xl border border-texte/[0.08] bg-fond select-none"
    >
      {face(false)}
      <div className="absolute inset-0 bg-fond" style={{ clipPath: `inset(0 0 0 ${x}%)` }}>
        {face(true)}
      </div>
      <div
        role="slider"
        tabIndex={0}
        aria-label={t("Comparer avant et après")}
        aria-valuemin={0}
        aria-valuemax={100}
        aria-valuenow={Math.round(x)}
        onKeyDown={clavier}
        className="absolute inset-y-0 w-10 -translate-x-1/2"
        style={{ left: `${x}%` }}
      >
        <span aria-hidden="true" className="absolute inset-y-0 left-1/2 w-0.5 -translate-x-1/2 bg-accent" />
        <span aria-hidden="true" className="absolute top-1/2 left-1/2 grid size-9 -translate-1/2 place-items-center rounded-full bg-accent text-encre shadow-accent">
          <MoveHorizontal className="size-4" />
        </span>
      </div>
    </div>
  );
}
