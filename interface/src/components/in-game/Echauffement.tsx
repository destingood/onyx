import { Crosshair, type LucideIcon, Move, Target } from "lucide-react";
import { Badge } from "@/components/ui/Badge";
import { BentoCard } from "@/components/ui/BentoCard";
import { PillButton } from "@/components/ui/PillButton";
import { useAppState } from "@/hooks/useAppState";
import { type Echauffement as Etat, type Exercice, recordDe } from "@/hooks/useEchauffement";
import { cn } from "@/lib/cn";
import { langue, t } from "@/lib/langue";

const exercices: { id: Exercice; nom: string; texte: string; icon: LucideIcon }[] = [
  { id: "flick", nom: "Flicking", texte: t("Saute d'une cible à l'autre, loin et vite."), icon: Crosshair },
  { id: "suivi", nom: "Tracking", texte: t("Garde le viseur sur la cible qui bouge."), icon: Move },
  { id: "micro", nom: "Micro", texte: t("Petites cibles, petits gestes près du centre."), icon: Target },
];

/** Trois exercices de 30 secondes joués dans l'arène, au-dessus. */
export function Echauffement({ etat, lance }: { etat: Etat; lance: (e: Exercice) => void }) {
  const { run } = useAppState();
  const { exercice, resultat, interrompu } = etat;
  const fini = resultat && exercices.find((e) => e.id === resultat.exercice);
  return (
    <BentoCard
      title={t("Échauffement (30 s)")}
      className="@4xl:col-span-7"
      aside={<PillButton onClick={() => run({ type: "view", view: "visee" })}>{t("Entraînement complet")}</PillButton>}
    >
      <ul className="grid gap-2 @2xl:grid-cols-3">
        {exercices.map(({ id, nom, texte, icon: Icon }) => (
          <li key={id}>
            <button
              type="button"
              disabled={exercice !== null}
              onClick={() => lance(id)}
              className={cn("flex h-full w-full flex-col rounded-xl bg-tuile p-3.5 text-left transition-colors", exercice === id ? "outline-2 -outline-offset-2 outline-accent" : "enabled:hover:bg-accent/12 disabled:opacity-60")}
            >
              <Icon className="size-5 text-accent" aria-hidden="true" />
              <span className="mt-2.5 text-sm font-semibold">{nom}</span>
              <span className="mt-1 text-xs leading-relaxed text-doux">{texte}</span>
              <span className="mt-2 font-mono text-xs text-discret tabular-nums">{recordDe(id) ? t("Record : {0}", recordDe(id)) : t("Pas encore joué")}</span>
            </button>
          </li>
        ))}
      </ul>
      <div className="mt-4" aria-live="polite">
        {resultat && fini ? (
          <dl className="flex flex-wrap items-end gap-x-7 gap-y-3">
            <div>
              <dt className="text-xs text-doux">{fini.nom}</dt>
              <dd className="mt-1 flex items-center gap-3 font-mono text-2xl font-bold text-accent tabular-nums">
                {resultat.score}
                {resultat.record && <Badge tone="ok">{t("Nouveau record")}</Badge>}
              </dd>
            </div>
            <div>
              <dt className="text-xs text-doux">{resultat.exercice === "suivi" ? t("Temps sur la cible") : t("Précision")}</dt>
              <dd className="mt-1 font-mono text-lg font-semibold tabular-nums">{resultat.precision === null ? "—" : `${resultat.precision.toLocaleString(langue, { maximumFractionDigits: 0 })} %`}</dd>
            </div>
            {resultat.exercice !== "suivi" && (
              <div>
                <dt className="text-xs text-doux">{t("Temps moyen par cible")}</dt>
                <dd className="mt-1 font-mono text-lg font-semibold tabular-nums">{resultat.reaction === null ? "—" : `${Math.round(resultat.reaction)} ms`}</dd>
              </div>
            )}
          </dl>
        ) : (
          <p className="text-[0.8125rem] text-doux">
            {interrompu
              ? t("Exercice interrompu : la fenêtre a perdu le premier plan. Rien n'a été compté.")
              : exercice
                ? t("C'est parti, vise dans l'arène.")
                : t("Le score, la précision et le temps par cible s'affichent à la fin.")}
          </p>
        )}
      </div>
    </BentoCard>
  );
}
