import { useEffect, useMemo, useRef, useState } from "react";
import { tinte } from "@/components/mascot/son";
import { PillTabs } from "@/components/ui/PillTabs";
import { useAppState } from "@/hooks/useAppState";
import { avancement, echauffementPropose, type Mode, verrous } from "@/installer/phase";
import { resolvePack } from "@/installer/releasePack/resolve";
import { etatCourt } from "@/installer/scene";
import { t } from "@/lib/langue";
import { useDropStore } from "@/store/dropStore";
import { useMascotStore } from "@/store/mascotStore";
import { useUpdateStore } from "@/store/updateStore";
import { DropFrame } from "./DropFrame";
import { DropRail } from "./DropRail";
import { Apercu, Nouveautes } from "./DropTabs";
import { HandoffPanel } from "./HandoffPanel";
import { MiniDrill } from "./MiniDrill";
import { SetupPanel } from "./SetupPanel";
import { TechDrawer } from "./TechDrawer";

type Onglet = "apercu" | "nouveautes" | "drill";

/** La scène d'une version : mise à jour, premier lancement ou passage à l'installateur. Elle affiche ce qu'ONYX annonce, rien de plus. */
export function PatchDropStage({ mode, onClose }: { mode: Mode; onClose: () => void }) {
  const { notify } = useAppState();
  const s = useUpdateStore((u) => u.snapshot);
  const { eco, sound } = useDropStore();
  const enJeu = useMascotStore((m) => m.gameMode || m.partie);
  const [onglet, setOnglet] = useState<Onglet>("apercu");
  const [inspecteur, setInspecteur] = useState(false);
  const version = mode === "install" ? s.currentVersion : (s.latestVersion ?? s.currentVersion);
  const { pack } = useMemo(() => resolvePack(mode === "install" ? null : s.pack, version, s.releaseNotes ?? []), [mode, s.pack, version, s.releaseNotes]);
  const v = verrous(s, enJeu);

  const avant = useRef(s.state);
  useEffect(() => {
    if (avant.current !== s.state && (s.state === "ready" || s.state === "error") && sound && !enJeu) tinte();
    avant.current = s.state;
  }, [s.state, sound, enJeu]);

  if (mode === "install")
    return (
      <DropFrame pack={pack} label={t("Premier lancement d'ONYX")} state={t("Premier lancement")} progress={1} closeLabel={t("Passer")} onClose={onClose}>
        <SetupPanel onDone={onClose} />
      </DropFrame>
    );
  if (mode === "handoff")
    return (
      <DropFrame pack={pack} label={t("Installation d'ONYX")} state={etatCourt(s)} grave={s.state === "error"} progress={s.state === "error" ? 0 : 1} closeLabel={t("Masquer")} onClose={onClose}>
        <HandoffPanel pack={pack} enJeu={enJeu} onClose={onClose} />
      </DropFrame>
    );

  const onglets = [
    { id: "apercu", label: t("Aperçu du drop") },
    { id: "nouveautes", label: t("Nouveautés") },
    ...(v.drill || onglet === "drill" ? [{ id: "drill", label: t("Échauffement (15 s)") }] : []),
  ];
  return (
    <DropFrame
      pack={pack}
      label={t("Mise à jour d'ONYX")}
      state={etatCourt(s)}
      grave={s.state === "error"}
      progress={avancement(s)}
      closeLabel={t("Masquer")}
      onClose={onClose}
      onEscape={() => {
        if (inspecteur) setInspecteur(false);
        return inspecteur;
      }}
      footer={<DropRail variant={pack.theme.mascotVariant} enJeu={enJeu} inspecteur={inspecteur} onInspecteur={() => setInspecteur(!inspecteur)} onClose={onClose} />}
    >
      <div className="flex h-full min-h-0 flex-col gap-3 px-5 pb-4">
        <PillTabs tabs={onglets} value={onglet} onChange={(id) => setOnglet(id as Onglet)} label={t("Contenu de la version")} className="bg-carte/95" />
        <div role="tabpanel" className="mx-auto min-h-0 w-full max-w-6xl flex-1">
          {onglet === "apercu" && <Apercu pack={pack} s={s} calme={eco || enJeu} drill={v.drill && echauffementPropose(s)} onDrill={() => setOnglet("drill")} />}
          {onglet === "nouveautes" && <Nouveautes pack={pack} />}
          {onglet === "drill" && <MiniDrill permis={v.drill} accent={pack.theme.accentHex} />}
        </div>
      </div>
      {inspecteur && <TechDrawer s={s} onClose={() => setInspecteur(false)} notify={notify} />}
    </DropFrame>
  );
}
