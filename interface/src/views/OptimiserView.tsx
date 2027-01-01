import { Info, Lock, LockOpen, RotateCcw, Search, SlidersHorizontal, X } from "lucide-react";
import { useMemo, useState } from "react";
import { Badge } from "@/components/ui/Badge";
import { Dialog } from "@/components/ui/Dialog";
import { PillButton } from "@/components/ui/PillButton";
import { Skeleton } from "@/components/ui/Skeleton";
import { Switch } from "@/components/ui/Switch";
import type { PageOptimisations, Reglage } from "@/data/pages";
import type { ViewContent } from "@/data/types";
import { useAppState } from "@/hooks/useAppState";
import { usePage } from "@/hooks/usePage";
import { cn } from "@/lib/cn";
import { ask, inOnyx } from "@/lib/host";
import { t } from "@/lib/langue";
import { Failure, Section } from "./SectionView";
import { ViewShell } from "./ViewShell";

const sansAccent = (s: string) => s.normalize("NFD").replace(/\p{M}/gu, "").toLowerCase();

function Carte({ reglage, occupe, onChange, onInfo }: { reglage: Reglage; occupe: boolean; onChange: (on: boolean) => void; onInfo: () => void }) {
  const { nom, texte, on, groupe, gain, mesure, contrepartie } = reglage;
  const verrou = groupe === "pro";
  return (
    <li className={cn("flex flex-col rounded-2xl border p-4 transition-colors duration-200", on ? "border-accent/35 bg-accent/12" : "border-texte/[0.07] bg-carte")}>
      <div className="flex items-start gap-2">
        <h3 className="min-w-0 flex-1 text-sm leading-snug font-semibold text-balance">{nom}</h3>
        <button type="button" onClick={onInfo} aria-label={t("Détail : {0}", nom)} className="relative grid size-6 shrink-0 place-items-center rounded-full text-discret before:absolute before:-inset-1.5 before:content-[''] hover:text-accent">
          <Info className="size-4" aria-hidden="true" />
        </button>
        {verrou ? (
          <button type="button" onClick={() => onChange(true)} aria-label={t("Débloquer : {0}", nom)} className="grid h-6 w-11 shrink-0 place-items-center rounded-full bg-tuile text-accent">
            <Lock className="size-3.5" aria-hidden="true" />
          </button>
        ) : (
          <Switch checked={on === true} onChange={onChange} label={nom} disabled={occupe} />
        )}
      </div>
      <div className="mt-2 flex-1">
        <p className="line-clamp-3 text-[0.8125rem] leading-relaxed text-doux">{texte}</p>
      </div>
      <p className="mt-3 text-xs text-discret">
        <span className={cn(mesure && "text-ok")}>{t("Gain : {0}", gain)}</span>
        {on === null && <span className="block">{t("État non lu")}</span>}
        {contrepartie && <span className="block text-alerte">{t("Contrepartie : {0}", contrepartie)}</span>}
      </p>
    </li>
  );
}

function Detail({ reglage, onClose }: { reglage: Reglage; onClose: () => void }) {
  const lignes = [
    [t("Pour"), reglage.pour],
    [t("Contre"), reglage.contre ?? reglage.contrepartie],
    [t("Gain"), reglage.gain],
    [t("Redémarrage"), reglage.redemarrage ? t("nécessaire") : t("inutile")],
    [t("Source"), reglage.source],
  ].filter(([, v]) => v);
  return (
    <div className="flex max-h-[80vh] w-[min(34rem,90vw)] flex-col overflow-y-auto p-6">
      <header className="flex items-start justify-between gap-4">
        <h2 className="text-lg font-semibold text-balance">{reglage.nom}</h2>
        <button type="button" onClick={onClose} aria-label={t("Fermer")} className="grid size-9 shrink-0 place-items-center rounded-full bg-tuile text-doux hover:text-texte">
          <X className="size-4" aria-hidden="true" />
        </button>
      </header>
      <p className="mt-3 text-sm leading-relaxed whitespace-pre-line text-doux">{reglage.texte}</p>
      <dl className="mt-5 flex flex-col gap-3 rounded-xl bg-tuile p-4 text-[0.8125rem]">
        {lignes.map(([nom, valeur]) => (
          <div key={nom} className="grid grid-cols-[6.5rem_1fr] gap-3">
            <dt className="text-discret">{nom}</dt>
            <dd className="leading-relaxed">{valeur}</dd>
          </div>
        ))}
      </dl>
    </div>
  );
}

/** Chaque réglage utile à ce PC, un interrupteur par réglage. L'état affiché est toujours celui qu'ONYX relit. */
export function OptimiserView({ content }: { content: ViewContent | undefined }) {
  const { run, notify } = useAppState();
  const { donnees, setDonnees, echec, relire } = usePage<PageOptimisations>("optimisations");
  const [choix, setChoix] = useState<string | null>(null);
  const [cherche, setCherche] = useState("");
  const [occupe, setOccupe] = useState<string | null>(null);
  const [detail, setDetail] = useState<Reglage | null>(null);

  const onglet = donnees?.onglets.find((o) => o.id === choix) ?? donnees?.onglets[0];
  const requete = sansAccent(cherche.trim());
  const visibles = useMemo(
    () => (donnees?.reglages ?? []).filter((r) => (requete ? sansAccent(`${r.nom} ${r.texte} ${r.id}`).includes(requete) : r.onglet === onglet?.id)),
    [donnees, onglet, requete],
  );
  const actifs = donnees?.reglages.filter((r) => r.on).length ?? 0;

  const regle = async (r: Reglage, on: boolean) => {
    setOccupe(r.id);
    try {
      const retour = inOnyx ? await ask<{ on: boolean | null; message: string | null }>("reglage", { nom: r.id, on }) : { on, message: null };
      setDonnees((d) => d && { ...d, reglages: d.reglages.map((x) => (x.id === r.id ? { ...x, on: retour.on } : x)) });
      if (retour.message) notify(retour.message);
    } catch (e) {
      notify((e as Error).message);
    } finally {
      setOccupe(null);
    }
  };

  const groupes = [
    { id: "conseille", titre: t("Conseillés pour ce PC"), aide: t("Choisis d'après ton matériel et ta version de Windows.") },
    { id: "autre", titre: t("Les autres réglages"), aide: t("Utiles selon tes goûts ou ton matériel : lis le détail avant.") },
    { id: "pro", titre: t("Avec ONYX Pro"), aide: t("Les retirer reste toujours gratuit.") },
  ];

  return (
    <ViewShell
      title={content?.title ?? t("Optimiser Windows")}
      subtitle={donnees ? t("{0} actifs sur {1}. Chaque réglage se retire en un clic.", actifs, donnees.reglages.length) : echec ? "" : t("Lecture de l'état de chaque réglage…")}
      aside={
        <>
          <PillButton className="h-10 px-5 text-[0.8125rem]" onClick={() => run({ type: "host", cmd: "outil", nom: "restauration" })}>
            <RotateCcw className="size-4 text-accent" aria-hidden="true" />
            {t("Restauration")}
          </PillButton>
          <PillButton className="h-10 px-5 text-[0.8125rem]" onClick={() => run({ type: "view", view: "reglages" })}>
            <SlidersHorizontal className="size-4 text-accent" aria-hidden="true" />
            {t("Tous les réglages")}
          </PillButton>
        </>
      }
    >
      {echec ? (
        <Failure text={echec} onRetry={relire} />
      ) : !donnees ? (
        <>
          <Skeleton className="h-11 rounded-full" />
          <div className="grid gap-4 @2xl:grid-cols-2 @4xl:grid-cols-3">
            {Array.from({ length: 6 }, (_, i) => (
              <Skeleton key={i} className="h-40 rounded-2xl" />
            ))}
          </div>
        </>
      ) : (
        <>
          <div className="flex flex-wrap items-center gap-2">
            {donnees.onglets.map((o) => {
              const l = donnees.reglages.filter((r) => r.onglet === o.id);
              const choisi = !requete && o.id === onglet?.id;
              return (
                <button
                  key={o.id}
                  type="button"
                  aria-pressed={choisi}
                  onClick={() => {
                    setChoix(o.id);
                    setCherche("");
                  }}
                  className={cn("flex h-10 items-center gap-2 rounded-full px-4 text-[0.8125rem] font-semibold transition-colors duration-200", choisi ? "bg-accent text-encre" : "bg-carte text-doux hover:text-texte")}
                >
                  {o.nom}
                  <span className={cn("font-mono text-xs tabular-nums", choisi ? "text-encre" : "text-discret")}>
                    {l.filter((r) => r.on).length}/{l.length}
                  </span>
                </button>
              );
            })}
            <label className="ml-auto flex h-10 min-w-56 items-center gap-2 rounded-full border border-texte/10 bg-carte px-4 focus-within:border-accent/35">
              <Search className="size-4 text-discret" aria-hidden="true" />
              <input
                value={cherche}
                onChange={(e) => setCherche(e.target.value)}
                aria-label={t("Chercher un réglage")}
                placeholder={t("Chercher un réglage")}
                className="w-full bg-transparent text-[0.8125rem] outline-none placeholder:text-discret"
              />
            </label>
          </div>
          {!requete && onglet && <p className="text-sm text-doux">{onglet.phrase}</p>}
          {groupes.map((g) => {
            const l = visibles.filter((r) => r.groupe === g.id);
            if (l.length === 0) return null;
            return (
              <section key={g.id} aria-label={g.titre} className="mt-2">
                <header className="mb-3 flex flex-wrap items-center gap-3">
                  <h2 className="titre-carte">{g.titre}</h2>
                  <Badge tone={g.id === "conseille" ? "accent" : "neutre"}>{l.length}</Badge>
                  <p className="text-[0.8125rem] text-discret">{g.aide}</p>
                  {g.id === "pro" && (
                    <PillButton tone="accent" className="ml-auto" onClick={() => run({ type: "openPro" })}>
                      <LockOpen className="size-3.5" aria-hidden="true" />
                      {t("Voir ONYX Pro")}
                    </PillButton>
                  )}
                </header>
                <ul className="grid gap-4 @2xl:grid-cols-2 @4xl:grid-cols-3">
                  {l.map((r) => (
                    <Carte key={r.id} reglage={r} occupe={occupe !== null} onChange={(on) => void regle(r, on)} onInfo={() => setDetail(r)} />
                  ))}
                </ul>
              </section>
            );
          })}
          {visibles.length === 0 && <p className="rounded-2xl bg-carte p-6 text-sm text-doux">{t("Aucun réglage ne correspond.")}</p>}
          <p className="text-xs text-discret">
            {t("{0} réglages sans effet sur ce Windows et {1} qui réduisent une protection ne sont pas proposés ici. Ils restent visibles dans « Tous les réglages ».", donnees.horsPortee, donnees.proteges)}
          </p>
        </>
      )}
      {content?.sections.map((s, i) => <Section key={i} section={s} />)}
      <Dialog open={detail !== null} onClose={() => setDetail(null)} label={detail?.nom ?? ""}>
        {detail && <Detail reglage={detail} onClose={() => setDetail(null)} />}
      </Dialog>
    </ViewShell>
  );
}
