import { Minus, ThumbsDown, ThumbsUp, Undo2 } from "lucide-react";
import { useState } from "react";
import { PillButton } from "@/components/ui/PillButton";
import { type Lus, suggere, type Suggestion } from "@/copilot/core/suggestions";
import { avisAttendu, changeReglage, useMemoire } from "@/copilot/memory/memoryStore";
import { useDonnees } from "@/aim/base";
import { useAppState } from "@/hooks/useAppState";
import { cn } from "@/lib/cn";
import { langue, t } from "@/lib/langue";
import { useCopilote } from "@/store/copilotStore";
import { useMascotStore } from "@/store/mascotStore";
import { useUpdateStore } from "@/store/updateStore";

export function useSuggestions(): Suggestion[] {
  const { partie, modeJeu } = useCopilote((s) => s.contexte);
  const disques = useMascotStore((s) => s.disks);
  const visee = useDonnees((s) => s.parties[0]?.date ?? null);
  const maj = useUpdateStore((s) => s.snapshot.state);
  const { session } = useAppState();
  const lus: Lus = { partie, modeJeu, disques, visee, majPrete: maj === "ready", jeu: Boolean(session) };
  return suggere(lus, Date.now());
}

export function Suggestions({ liste, className }: { liste: Suggestion[]; className?: string }) {
  const { demande, occupe } = useCopilote();
  return (
    <ul className={cn("flex flex-wrap gap-2", className)}>
      {liste.map((s) => (
        <li key={s.id}>
          <button
            type="button"
            disabled={occupe}
            onClick={() => void demande(s.phrase)}
            className="flex min-h-9 flex-col justify-center rounded-2xl border border-texte/10 bg-tuile px-3.5 py-1.5 text-left text-xs font-semibold transition-colors hover:border-accent/35 disabled:opacity-50"
          >
            {s.raison && <span className="text-[0.6875rem] font-normal text-accent">{s.raison}</span>}
            {s.phrase}
          </button>
        </li>
      ))}
    </ul>
  );
}

/** Trois jours après un réglage posé par NIX : le joueur juge, ONYX ne devine pas. */
export function AvisCard() {
  const registre = useMemoire((s) => s.tweak_ledger);
  const { annule, journal } = useCopilote();
  const [souci, setSouci] = useState<string | null>(null);
  const r = avisAttendu(registre, Date.now());
  if (!r) return null;
  const juge = (avis: "utile" | "neutre" | "regression") => void changeReglage(r.id, { avis, demande: true });
  const annulable = r.rollback && (r.rollback.ou === "page" || journal.some((l) => l.id === r.id && l.annulable));
  return (
    <section aria-label={t("Ton avis sur un réglage")} className="rounded-xl bg-accent/[0.08] p-3.5">
      <p className="text-sm font-semibold">{t("{0} : ce réglage a-t-il aidé ?", r.titre)}</p>
      <p className="mt-1 text-xs text-doux">{t("Posé le {0} : {1} → {2}", new Date(r.date).toLocaleDateString(langue), r.avant, r.apres)}</p>
      <div className="mt-3 flex flex-wrap gap-2">
        <PillButton onClick={() => juge("utile")}><ThumbsUp className="size-3.5" aria-hidden="true" />{t("Oui")}</PillButton>
        <PillButton onClick={() => juge("neutre")}><Minus className="size-3.5" aria-hidden="true" />{t("Aucune différence")}</PillButton>
        <PillButton onClick={() => juge("regression")}><ThumbsDown className="size-3.5" aria-hidden="true" />{t("C'est pire")}</PillButton>
        {annulable && (
          <PillButton onClick={async () => setSouci(await annule(r.rollback!))}><Undo2 className="size-3.5" aria-hidden="true" />{t("Annuler")}</PillButton>
        )}
        <PillButton className="border-transparent bg-transparent text-doux" onClick={() => void changeReglage(r.id, { demande: true })}>{t("Ne plus demander")}</PillButton>
      </div>
      {souci && <p className="mt-2 text-xs text-erreur">{souci}</p>}
    </section>
  );
}
