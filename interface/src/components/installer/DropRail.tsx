import { useRef } from "react";
import { Anneau } from "@/components/mascot/Anneau";
import { ALLURES } from "@/components/mascot/etats";
import { Nix } from "@/components/mascot/Nix";
import { HatchGauge } from "@/components/ui/HatchGauge";
import { PillButton } from "@/components/ui/PillButton";
import { useIsAwake } from "@/hooks/useIsAwake";
import { avancement, verrous } from "@/installer/phase";
import type { VarianteNix } from "@/installer/releasePack/releasePackSchema";
import { phraseDelta, telemetrie, visage } from "@/installer/scene";
import { cn } from "@/lib/cn";
import { t } from "@/lib/langue";
import { useDropStore } from "@/store/dropStore";
import { summarize, useUpdateStore } from "@/store/updateStore";

interface DropRailProps {
  variant: VarianteNix;
  enJeu: boolean;
  inspecteur: boolean;
  onInspecteur: () => void;
  onClose: () => void;
}

const principal = "h-9 border-accent bg-accent px-5 text-encre hover:bg-accent-vif";

/** Toujours visible en bas de la scène : ce qui est reçu, et de quoi l'arrêter. */
export function DropRail({ variant, enJeu, inspecteur, onInspecteur, onClose }: DropRailProps) {
  const { snapshot: s, gesture, failure } = useUpdateStore();
  const { eco, postpone } = useDropStore();
  const rail = useRef<HTMLElement>(null);
  const eveille = useIsAwake(rail) && !eco && !enJeu;
  const v = verrous(s, enJeu);
  const resume = summarize(s);
  const etat = visage(s, variant);
  const part = avancement(s);
  const reporte = () => {
    if (enJeu && s.state !== "ready") {
      postpone(true);
      if (v.pause) void gesture("pause");
    }
    onClose();
  };
  // Débit et temps restant ont déjà leur case dessous : les répéter ici ferait couper la phrase.
  const detail = failure ?? (resume.grave ? null : phraseDelta(s)) ?? resume.detail;

  return (
    <footer ref={rail} className="relative flex shrink-0 items-center gap-4 border-t border-texte/[0.08] bg-carte/95 px-5 py-3">
      <span className="relative grid size-16 shrink-0 place-items-center" style={{ color: ALLURES[etat].teinte }} data-nix={etat}>
        <Anneau genre={s.state === "paused" ? "jauge" : ALLURES[etat].anneau} part={part} awake={eveille} />
        <Nix state={etat} awake={eveille} className="size-10" />
      </span>
      <div className="min-w-0 flex-1">
        <p className="flex items-baseline gap-2 text-[0.8125rem]">
          <span className={cn("shrink-0 font-semibold tabular-nums", resume.grave && "text-erreur")}>{resume.title}</span>
          <span className={cn("truncate text-xs tabular-nums", failure ? "text-erreur" : "text-doux")} title={detail}>
            {detail}
          </span>
        </p>
        <div className="-mx-1.5 my-1">
          <HatchGauge value={Math.round(part * 100)} label={t("Part reçue")} tone={resume.grave ? "erreur" : "accent"} dimmed={s.state === "paused"} segments={48} />
        </div>
        <dl className="flex gap-5">
          {telemetrie(s).map((c) => (
            <div key={c.label} className="flex items-baseline gap-1.5 whitespace-nowrap">
              <dt className="text-[0.6875rem] text-discret">{c.label}</dt>
              <dd className="font-mono text-xs font-semibold tabular-nums">{c.value ?? "—"}</dd>
            </div>
          ))}
        </dl>
      </div>
      <div className="flex max-w-[21rem] shrink-0 flex-wrap items-center justify-end gap-1.5">
        {v.telecharger && (
          <PillButton className={principal} onClick={() => void gesture("download")}>
            {s.state === "error" ? t("Réessayer") : t("Mettre à jour")}
          </PillButton>
        )}
        {v.installer && (
          <PillButton className={principal} onClick={() => void gesture("install")}>
            {t("Installer")}
          </PillButton>
        )}
        {v.reprendre && (
          <PillButton className={principal} onClick={() => void gesture("download")}>
            {t("Reprendre")}
          </PillButton>
        )}
        {v.pause && <PillButton onClick={() => void gesture("pause")}>{t("Pause")}</PillButton>}
        {v.annuler && <PillButton onClick={() => void gesture("cancel")}>{t("Annuler")}</PillButton>}
        {v.reporter && <PillButton onClick={reporte}>{enJeu ? t("Reporter après ma partie") : t("Plus tard")}</PillButton>}
        {v.revenir && s.state === "error" && <PillButton onClick={() => void gesture("rollback")}>{t("Restaurer v{0}", s.rollbackVersion ?? "")}</PillButton>}
        <PillButton aria-expanded={inspecteur} onClick={onInspecteur}>
          {t("Inspecteur technique")}
        </PillButton>
      </div>
    </footer>
  );
}
