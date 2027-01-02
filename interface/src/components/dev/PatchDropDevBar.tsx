import { PillButton } from "@/components/ui/PillButton";
import { presets } from "@/installer/releasePack/presets";
import { habille, joue, type Scenario } from "@/services/updater/simulator";
import { useDropStore } from "@/store/dropStore";
import { useMascotStore } from "@/store/mascotStore";
import { useUpdateStore } from "@/store/updateStore";

const SCENARIOS: Record<Scenario, string> = {
  installation: "Install 1ʳᵉ fois",
  delta: "MAJ Delta",
  uac: "UAC en attente",
  jeu: "Jeu actif (reporté)",
  reseau: "Coupure réseau",
  empreinte: "Checksum invalide",
  espace: "Disque plein",
  boot: "Boot Intro",
  mission: "Mission Post-MAJ",
  retour: "Échec + Rollback N-1",
};
/** Ces écrans s'ouvrent seuls ; les autres ont besoin de la scène. */
const SEULS: readonly Scenario[] = ["installation", "boot", "mission"];

/** Les trois habillages et les neuf situations, sans toucher aux données réelles. Chargé avec le Dev Panel, donc absent de la page livrée. */
export function PatchDropDevBar() {
  const version = useUpdateStore((s) => s.snapshot.latestVersion ?? s.snapshot.currentVersion);
  const lance = (s: Scenario) => {
    useMascotStore.getState().force(null);
    useMascotStore.getState().source({ partie: s === "jeu" });
    useDropStore.setState({ missionSeen: null, setupSeen: false, vote: null, afterGame: false, bootDone: s !== "boot" });
    const maj = useUpdateStore.getState();
    if (SEULS.includes(s)) maj.closeScene();
    else maj.openScene();
    joue(s);
    if (s === "boot") useDropStore.getState().show("overclock-pulse");
  };
  return (
    <div className="space-y-2" data-drop-dev>
      <p className="text-xs font-semibold text-doux">Patch Drop (simulé)</p>
      <div className="flex flex-wrap gap-1.5">
        {presets.map((p) => (
          <PillButton key={p.version} tone={p.version.startsWith(version) ? "accent" : "neutre"} data-pack={p.codename} onClick={() => habille(p.version)}>
            <span aria-hidden="true" className="size-2.5 rounded-full" style={{ backgroundColor: p.theme.accentHex }} />
            {p.codename}
          </PillButton>
        ))}
      </div>
      <div className="flex flex-wrap gap-1.5">
        {(Object.keys(SCENARIOS) as Scenario[]).map((s) => (
          <PillButton key={s} data-scenario={s} onClick={() => lance(s)}>
            {SCENARIOS[s]}
          </PillButton>
        ))}
      </div>
    </div>
  );
}
