import { useState } from "react";
import { PillButton } from "@/components/ui/PillButton";
import { ETATS, type UpdateState } from "@/services/updater/contract";
import { montre } from "@/services/updater/simulator";
import { ETATS_MASCOTTE, useMascotStore } from "@/store/mascotStore";
import { useRetentionStore } from "@/store/retentionStore";
import { useUpdateStore } from "@/store/updateStore";
import { PatchDropDevBar } from "./PatchDropDevBar";

/** Outil de développement : chargé derrière __DEV_SIMULATOR__, absent de la page livrée. Ses textes ne se traduisent pas. */
export default function DevPanel() {
  const [ouvert, setOuvert] = useState(false);
  const force = useMascotStore((s) => s.force);
  const etape = (e: UpdateState | "success") => {
    force(null);
    useUpdateStore.setState({ dismissed: null });
    if (e === "success") useRetentionStore.setState({ lastSeenVersion: null });
    useMascotStore.getState().source({ partie: e === "deferred-in-game" });
    montre(e);
  };
  return (
    <div className="fixed top-2 left-1/2 z-50 -translate-x-1/2 text-center" data-dev-panel>
      <PillButton onClick={() => setOuvert(!ouvert)}>Dev Panel</PillButton>
      {ouvert && (
        <div className="mt-2 w-[44rem] max-w-[90vw] space-y-3 rounded-xl border border-accent/35 bg-carte p-3 text-left shadow-2xl shadow-black/60">
          <PatchDropDevBar />
          <p className="text-xs font-semibold text-doux">Cycle de mise à jour (simulé)</p>
          <div className="flex flex-wrap gap-1.5">
            {[...ETATS, "success" as const].map((e) => (
              <PillButton key={e} data-etape={e} onClick={() => etape(e)}>
                {e}
              </PillButton>
            ))}
          </div>
          <p className="text-xs font-semibold text-doux">États de NIX</p>
          <div className="flex flex-wrap gap-1.5">
            <PillButton tone="accent" onClick={() => force(null)}>
              automatique
            </PillButton>
            {ETATS_MASCOTTE.map((e) => (
              <PillButton key={e} data-etat={e} onClick={() => force(e)}>
                {e}
              </PillButton>
            ))}
          </div>
        </div>
      )}
    </div>
  );
}
