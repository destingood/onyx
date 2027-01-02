import { ArrowRight } from "lucide-react";
import { PillButton } from "@/components/ui/PillButton";
import { t } from "@/lib/langue";
import { useCopilote } from "@/store/copilotStore";
import { Messages } from "./Messages";

/** La réponse, dans la palette : une lecture rapide, ou une proposition à valider d'un clic. */
export function ReponsePalette({ continuer }: { continuer: () => void }) {
  const { occupe, stop } = useCopilote();
  return (
    <div className="flex max-h-[52vh] flex-col gap-3 p-4">
      <Messages dernier />
      <div className="flex shrink-0 justify-end gap-2">
        {occupe && <PillButton onClick={stop}>{t("Arrêter")}</PillButton>}
        <PillButton tone="accent" onClick={continuer}>
          {t("Continuer avec NIX")}
          <ArrowRight className="size-3.5" aria-hidden="true" />
        </PillButton>
      </div>
    </div>
  );
}
