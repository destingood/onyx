import { ArrowRight, ThumbsDown, ThumbsUp } from "lucide-react";
import { useEffect, useMemo, useState } from "react";
import { DropFrame } from "@/components/installer/DropFrame";
import { TechDrawer } from "@/components/installer/TechDrawer";
import { PillButton } from "@/components/ui/PillButton";
import { useAppState } from "@/hooks/useAppState";
import { verrous } from "@/installer/phase";
import { memeVersion, resolvePack } from "@/installer/releasePack/resolve";
import { type Changement, type Route, ROUTES } from "@/installer/releasePack/releasePackSchema";
import { cn } from "@/lib/cn";
import { langue, t } from "@/lib/langue";
import { taille } from "@/services/updater/contract";
import { useDropStore } from "@/store/dropStore";
import { useRetentionStore } from "@/store/retentionStore";
import { useUpdateStore } from "@/store/updateStore";

/** La page demandée par le pack, seulement si cette version d'ONYX la connaît. */
const page = (c: Changement): Route | undefined => ROUTES.find((r) => r === c.actionRoute);

export function rangMaj(n: number): string {
  if (langue === "en") return `${n}${n % 100 > 10 && n % 100 < 14 ? "th" : (["th", "st", "nd", "rd"][n % 10] ?? "th")} ONYX update`;
  return n === 1 ? "1re mise à jour ONYX" : `${n}e mise à jour ONYX`;
}

/** Après une mise à jour, une seule fois : trois nouveautés à essayer. Les compteurs viennent de ce PC et y restent. */
export function FirstMission({ onClose }: { onClose: () => void }) {
  const { run, notify } = useAppState();
  const { snapshot: s, history, loadHistory, gesture, openScene, openNotes } = useUpdateStore();
  const { lastPack, vote, set } = useDropStore();
  const { updatesInstalled, totalBytesCleaned } = useRetentionStore();
  const [inspecteur, setInspecteur] = useState(false);
  const version = s.currentVersion;
  const avis = vote?.version === version ? vote.pour : null;
  const retour = verrous(s, false).revenir;

  useEffect(() => void loadHistory(), [loadHistory]);
  const { pack } = useMemo(() => {
    const notes = history?.find((h) => memeVersion(h.version, version));
    return resolvePack(lastPack, version, notes ? (notes.highlights.length > 0 ? notes.highlights : notes.notes) : []);
  }, [history, lastPack, version]);

  const essaie = (c: Changement) => {
    onClose();
    const view = page(c);
    if (view) run({ type: "view", view });
    else openNotes();
  };
  const reviens = () => {
    onClose();
    openScene();
    void gesture("rollback");
  };
  const capsule = [t("v{0} active", version), rangMaj(Math.max(1, updatesInstalled)), totalBytesCleaned > 0 ? t("{0} libérés au total", taille(totalBytesCleaned)) : null].filter(Boolean).join(" • ");
  const pouce = "grid size-8 place-items-center rounded-full border transition-colors";

  return (
    <DropFrame
      pack={pack}
      label={t("Première mission")}
      state={t("Installée")}
      progress={1}
      closeLabel={t("Passer")}
      onClose={onClose}
      onEscape={() => {
        if (inspecteur) setInspecteur(false);
        return inspecteur;
      }}
    >
      <div className="mx-auto flex h-full min-h-0 max-w-5xl flex-col justify-center gap-6 px-8 pb-6" data-mission={version}>
        <div>
          <p className="w-fit rounded-full border border-accent/35 bg-carte/95 px-4 py-1.5 font-mono text-xs font-semibold text-accent tabular-nums">{capsule}</p>
          <h2 className="mt-4 line-clamp-2 font-display text-3xl leading-tight font-bold text-balance">{pack.tagline}</h2>
        </div>
        {pack.changes.length > 0 && (
          <ul className="grid auto-cols-fr grid-flow-col gap-4">
            {pack.changes.map((c) => (
              <li key={c.title} className="flex flex-col rounded-2xl border border-texte/[0.08] bg-carte/95 p-5">
                <p className="text-xs font-semibold text-accent">{c.category}</p>
                <h3 className="mt-1 line-clamp-3 font-display text-base leading-snug font-bold">{c.title}</h3>
                {c.text && <p className="mt-2 mb-4 line-clamp-3 text-[0.8125rem] leading-relaxed text-doux">{c.text}</p>}
                <PillButton tone="accent" className="mt-auto max-w-full self-start" onClick={() => essaie(c)}>
                  <span className="truncate">{page(c) ? c.actionLabel : t("En savoir plus")}</span>
                  <ArrowRight className="size-3.5 shrink-0" aria-hidden="true" />
                </PillButton>
              </li>
            ))}
          </ul>
        )}
        <div className="flex flex-wrap items-center gap-x-5 gap-y-2 text-xs text-doux">
          <span className="flex items-center gap-2">
            {t("Cette version te plaît ?")}
            {[true, false].map((pour) => (
              <button
                key={String(pour)}
                type="button"
                aria-pressed={avis === pour}
                aria-label={pour ? t("Oui") : t("Non")}
                onClick={() => set({ vote: { version, pour } })}
                className={cn(pouce, avis === pour ? "border-accent/50 bg-accent/12 text-accent" : "border-texte/10 bg-tuile hover:text-texte")}
              >
                {pour ? <ThumbsUp className="size-3.5" aria-hidden="true" /> : <ThumbsDown className="size-3.5" aria-hidden="true" />}
              </button>
            ))}
            {avis !== null && <span className="text-discret">{t("Noté sur ce PC, rien n'est envoyé.")}</span>}
          </span>
          {avis === false && <PillButton onClick={() => setInspecteur(true)}>{t("Ouvrir l'inspecteur technique")}</PillButton>}
          <span className="ml-auto flex items-center gap-4">
            {retour && (
              <button type="button" onClick={reviens} className="underline-offset-4 hover:text-texte hover:underline">
                {t("Revenir à v{0}", s.rollbackVersion ?? "")}
              </button>
            )}
            <button
              type="button"
              onClick={() => {
                onClose();
                openNotes();
              }}
              className="font-semibold text-texte underline-offset-4 hover:underline"
            >
              {t("Voir tout le changelog")}
            </button>
          </span>
        </div>
      </div>
      {inspecteur && <TechDrawer s={s} onClose={() => setInspecteur(false)} notify={notify} />}
    </DropFrame>
  );
}
