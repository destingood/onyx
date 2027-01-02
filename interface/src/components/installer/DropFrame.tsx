import { Leaf, Volume2, VolumeX, X } from "lucide-react";
import { type ReactNode, useEffect, useRef } from "react";
import { OnyxMark } from "@/components/brand/OnyxMascotLogo";
import { WindowControls } from "@/components/layout/WindowControls";
import { sansV, teinte } from "@/installer/releasePack/theme";
import type { ReleasePack } from "@/installer/releasePack/releasePackSchema";
import { cn } from "@/lib/cn";
import { t } from "@/lib/langue";
import { useDropStore } from "@/store/dropStore";
import { useMascotStore } from "@/store/mascotStore";
import { MorphBackdropCanvas } from "./MorphBackdropCanvas";

interface DropFrameProps {
  pack: ReleasePack;
  label: string;
  /** L'état en deux ou trois mots. */
  state: string;
  grave?: boolean;
  /** Construction du décor, de 0 à 1. */
  progress: number;
  closeLabel: string;
  onClose: () => void;
  /** Échap ferme d'abord ce qui est ouvert par-dessus ; rend vrai si c'était le cas. */
  onEscape?: () => boolean;
  children: ReactNode;
  footer?: ReactNode;
}

const bouton = "flex h-8 items-center gap-1.5 rounded-full border px-3 text-xs font-semibold whitespace-nowrap transition-colors duration-200";

/** Le cadre commun des écrans de version : couleurs du pack, décor, son, éco, fermeture et boutons de fenêtre. */
export function DropFrame({ pack, label, state, grave = false, progress, closeLabel, onClose, onEscape, children, footer }: DropFrameProps) {
  const cadre = useRef<HTMLDivElement>(null);
  const { sound, eco, set } = useDropStore();
  const enJeu = useMascotStore((s) => s.gameMode || s.partie);
  const { accentHex, secondaryHex, bgPattern } = pack.theme;

  useEffect(() => cadre.current?.focus(), []);
  useEffect(() => {
    const clavier = (e: KeyboardEvent) => {
      if (e.key !== "Escape" || document.querySelector("dialog[open]")) return;
      if (!onEscape?.()) onClose();
    };
    window.addEventListener("keydown", clavier);
    return () => window.removeEventListener("keydown", clavier);
  }, [onClose, onEscape]);

  return (
    <div ref={cadre} role="dialog" aria-modal="true" aria-label={label} tabIndex={-1} data-drop={pack.codename} style={teinte(pack)} className="fixed inset-0 z-40 flex flex-col overflow-hidden bg-fond text-texte outline-none">
      <MorphBackdropCanvas progress={progress} pattern={bgPattern} accent={accentHex} second={secondaryHex} still={eco || enJeu} />
      {/* Plus le motif est construit, plus il brille : ce voile garde les textes lisibles par-dessus. */}
      <div aria-hidden="true" className="pointer-events-none absolute inset-0 bg-fond" style={{ opacity: 0.6 * progress }} />
      <header className="zone-glisser relative flex h-13 shrink-0 items-center gap-3 px-4">
        <OnyxMark petit className="size-6 shrink-0" />
        <p className="truncate font-mono text-[0.8125rem] font-bold whitespace-nowrap">
          v{sansV(pack.version)} <span className="text-accent">{"//"} {pack.codename}</span>
        </p>
        <p role="status" className={cn("flex min-w-0 items-center gap-2 text-xs font-medium whitespace-nowrap", grave ? "text-erreur" : "text-doux")}>
          <span aria-hidden="true" className={cn("size-1.5 shrink-0 rounded-full", grave ? "bg-erreur" : "bg-accent")} />
          <span className="truncate">{state}</span>
        </p>
        <div className="zone-fixe ml-auto flex items-center gap-1.5">
          <button type="button" aria-pressed={!sound} onClick={() => set({ sound: !sound })} className={cn(bouton, "border-texte/10 bg-carte/90 text-doux hover:text-texte")}>
            {sound ? <Volume2 className="size-3.5" aria-hidden="true" /> : <VolumeX className="size-3.5" aria-hidden="true" />}
            {sound ? t("Son activé") : t("Muet")}
          </button>
          <button type="button" aria-pressed={eco} onClick={() => set({ eco: !eco })} title={t("Décor fixe et vidéo coupée")} className={cn(bouton, eco ? "border-accent/35 bg-accent/12 text-accent" : "border-texte/10 bg-carte/90 text-doux hover:text-texte")}>
            <Leaf className="size-3.5" aria-hidden="true" />
            {t("Éco GPU")}
          </button>
          <button type="button" onClick={onClose} className={cn(bouton, "border-texte/10 bg-tuile text-texte hover:border-accent/35")}>
            <X className="size-3.5" aria-hidden="true" />
            {closeLabel}
          </button>
          <WindowControls />
        </div>
      </header>
      <div className="relative min-h-0 flex-1">{children}</div>
      {footer}
    </div>
  );
}
