import { Check, Gauge, Sparkles, Wrench, X } from "lucide-react";
import { OnyxMascotLogo } from "@/components/brand/OnyxMascotLogo";
import { Badge } from "@/components/ui/Badge";
import { Dialog } from "@/components/ui/Dialog";
import { SplitAction } from "@/components/ui/SplitAction";
import { t } from "@/lib/langue";
import type { ReleaseNote, ReleaseNotes } from "@/services/updater/contract";
import { useRetentionStore } from "@/store/retentionStore";
import { useUpdateStore } from "@/store/updateStore";

const rubriques = [
  { id: "nouveau", label: t("Nouveautés"), icon: Sparkles },
  { id: "perf", label: t("Performances"), icon: Gauge },
  { id: "correctif", label: t("Correctifs"), icon: Wrench },
] as const;

export function Notes({ notes }: { notes: readonly ReleaseNote[] }) {
  return (
    <div className="space-y-5">
      {rubriques.map(({ id, label, icon: Icon }) => {
        const l = notes.filter((n) => n.category === id);
        return (
          l.length > 0 && (
            <section key={id}>
              <h3 className="titre-carte flex items-center gap-2">
                <Icon className="size-4 text-accent" aria-hidden="true" />
                {label}
              </h3>
              <ul className="mt-2.5 space-y-2.5">
                {l.map((n) => (
                  <li key={n.title + n.text} className="text-sm">
                    <p className="font-semibold">{n.title}</p>
                    {n.text && <p className="mt-0.5 leading-relaxed text-doux">{n.text}</p>}
                  </li>
                ))}
              </ul>
            </section>
          )
        );
      })}
    </div>
  );
}

/** « Quoi de neuf ? » : les points à retenir d'abord, le reste replié. S'ouvre sur demande, jamais d'office. */
export function QuoiDeNeufDialog() {
  const { notesOpen, closeNotes, history, snapshot, failure } = useUpdateStore();
  const version: ReleaseNotes | undefined = history?.find((n) => n.version === snapshot.currentVersion) ?? history?.[0];
  const ferme = () => {
    if (snapshot.currentVersion) useRetentionStore.getState().seenVersion(snapshot.currentVersion);
    closeNotes();
  };
  const reste = version ? version.notes.filter((n) => !version.highlights.some((h) => h.title === n.title)) : [];
  return (
    <Dialog open={notesOpen} onClose={ferme} label={t("Quoi de neuf ?")} className="w-[min(36rem,calc(100vw-3rem))]">
      <div className="max-h-[calc(100vh-6rem)] overflow-y-auto p-6">
        <header className="flex items-start gap-4">
          <OnyxMascotLogo variant="mark" className="size-12 shrink-0" />
          <div className="min-w-0 flex-1">
            <h2 className="font-display text-2xl font-extrabold">{t("Quoi de neuf ?")}</h2>
            {version && (
              <div className="mt-2 flex flex-wrap gap-2">
                <Badge tone="accent">{t("Version {0}", version.version)}</Badge>
                <Badge>{t("{0} s de lecture", version.seconds)}</Badge>
              </div>
            )}
          </div>
          <button type="button" onClick={ferme} aria-label={t("Fermer")} className="grid size-8 place-items-center rounded-lg text-doux transition-colors hover:bg-tuile hover:text-texte">
            <X className="size-4" aria-hidden="true" />
          </button>
        </header>
        <div className="mt-6">
          {version ? (
            <>
              <Notes notes={version.highlights} />
              {reste.length > 0 && (
                <details className="group mt-5 rounded-xl bg-tuile p-4">
                  <summary className="cursor-pointer text-sm font-semibold">{t("Voir tous les changements ({0})", version.notes.length)}</summary>
                  <div className="mt-4">
                    <Notes notes={reste} />
                  </div>
                </details>
              )}
            </>
          ) : (
            <p className="text-sm text-doux">{failure ?? t("Lecture des notes…")}</p>
          )}
        </div>
        <SplitAction size="sm" label={t("C'est vu")} icon={Check} onClick={ferme} className="mt-6 ml-auto" />
      </div>
    </Dialog>
  );
}
