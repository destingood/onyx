import { t } from "@/lib/langue";
import { conversationDe, useCopilote } from "@/store/copilotStore";
import { AvisCard, Suggestions, useSuggestions } from "./Depart";
import { Messages } from "./Messages";
import { Saisie } from "./Saisie";

/** Le même fil partout : tiroir de NIX et page Copilote. */
export default function Discussion({ autoFocus }: { autoFocus?: boolean }) {
  const vide = useCopilote((s) => conversationDe(s).messages.length === 0);
  const panne = useCopilote((s) => s.panne);
  const liste = useSuggestions();
  return (
    <div className="flex h-full min-h-0 flex-col gap-3">
      {vide ? (
        <div className="min-h-0 flex-1 space-y-4 overflow-y-auto">
          <p className="text-sm leading-relaxed text-doux">{t("Demande l'état de ton PC, convertis une sensibilité, cherche un jeu offert. NIX lit, te montre ce qui changerait, et n'écrit rien sans ton accord.")}</p>
          <AvisCard />
          <Suggestions liste={liste} />
        </div>
      ) : (
        <>
          <Messages />
          <Suggestions liste={liste.filter((s) => s.raison).slice(0, 2)} />
        </>
      )}
      {panne && <p className="text-xs text-erreur">{panne}</p>}
      <Saisie autoFocus={autoFocus} />
    </div>
  );
}
