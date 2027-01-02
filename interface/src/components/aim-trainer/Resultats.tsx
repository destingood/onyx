import { ArrowRight, BarChart3, Copy, Download, Play, RotateCcw, SlidersHorizontal, X } from "lucide-react";
import { motion } from "framer-motion";
import { useEffect } from "react";
import { prochainPalier, type Rang as R, rangDe } from "@/aim/analyse";
import type { Mode, Paliers, Partie } from "@/aim/types";
import { useAim } from "@/aim/useAim";
import { AnimatedNumber } from "@/components/ui/AnimatedNumber";
import { HatchGauge } from "@/components/ui/HatchGauge";
import { IconButton } from "@/components/ui/IconButton";
import { PillButton } from "@/components/ui/PillButton";
import { SplitAction } from "@/components/ui/SplitAction";
import { nomDifficulte } from "@/data/modesVisee";
import { useAppState } from "@/hooks/useAppState";
import { cn } from "@/lib/cn";
import { enregistre } from "@/lib/fichier";
import { t } from "@/lib/langue";
import { copie } from "@/lib/presse";
import { Carte } from "./Carte";
import { Courbe } from "./Courbe";
import { Rang } from "./Rang";
import { ms, nombre, nomRang, phraseDefaut, pourcent } from "./textes";

export interface Bilan {
  partie: Partie;
  avant: Partie | null;
  paliers: Paliers;
}

interface ResultatsProps extends Bilan {
  mode: Mode;
  suivante: string | null;
  etape: string | null;
  surRejoue: () => void;
  surSuivante: () => void;
  surQuitte: (vers?: "psa" | "stats") => void;
}

export function resumePartie(p: Partie, rang: R): string {
  return [`ONYX · ${p.modeNom} · ${nomDifficulte(p.difficulte)}`, `${nombre(p.score)} pts · ${nomRang(rang)}`, `${t("Précision")} ${pourcent(p.precision)}`, `${p.jeu} · ${p.cm.toFixed(1)} cm/360°`].join("\n");
}

export const fichierPartie = (p: Partie) => enregistre(`onyx-${p.modeId}-${new Date(p.date).toISOString().slice(0, 10)}.json`, JSON.stringify({ schemaVersion: 1, type: "partie", partie: p }, null, 2));

/** Posé sur l'arène, sans chargement : le moteur attend derrière, « Rejouer » repart aussitôt. */
export function Resultats({ partie: p, avant, paliers, mode, suivante, etape, surRejoue, surSuivante, surQuitte }: ResultatsProps) {
  const touches = useAim((s) => s.touches);
  const { notify } = useAppState();
  const suivi = mode.tir === "maintenu";
  const diff = avant ? p.score - avant.score : null;
  const bat = p.complete && p.score > 0 && (diff === null || diff > 0);
  const rang = p.complete ? rangDe(p.score, p.secondes, paliers) : -1;
  const ancien: R = avant ? rangDe(avant.score, avant.secondes, paliers) : -1;
  const palier = prochainPalier(p.score, p.secondes, paliers);

  useEffect(() => {
    const clavier = (e: KeyboardEvent) => {
      if (e.repeat || e.ctrlKey || e.altKey) return;
      if (e.code === touches.relance) surRejoue();
      else if (e.code === "Escape") surQuitte();
      else if (e.code === "Enter" && !(document.activeElement instanceof HTMLButtonElement)) (suivante ? surSuivante : surRejoue)();
      else return;
      e.preventDefault();
    };
    window.addEventListener("keydown", clavier);
    return () => window.removeEventListener("keydown", clavier);
  });

  const chiffres: [string, string, string?][] = [
    [t("Précision"), pourcent(p.precision), suivi ? t("temps sur la cible") : t("{0} sur {1} tirs", nombre(p.touches), nombre(p.tirs))],
    ...(p.tetes === null ? [] : ([[t("Tirs à la tête"), pourcent(p.tetes)]] as [string, string][])),
    [t("Temps pour abattre"), ms(p.ttk), t("{0} cibles abattues", nombre(p.abattues))],
    [t("Réaction"), ms(p.reaction), t("jusqu'au premier geste")],
    [suivi ? t("Devant la cible") : t("Trop loin"), pourcent(p.depasse), suivi ? t("du temps hors cible") : t("des gestes dépassent")],
    [suivi ? t("Derrière la cible") : t("Trop court"), pourcent(p.court), suivi ? t("du temps hors cible") : t("des gestes s'arrêtent avant")],
    [t("Meilleure série"), nombre(p.serie)],
    [t("Trajet moyen"), p.chemin === null ? "–" : `${nombre(p.chemin, 1)}°`, t("par cible")],
  ];

  return (
    <motion.div initial={{ opacity: 0 }} animate={{ opacity: 1 }} transition={{ duration: 0.18 }} className="@container absolute inset-0 overflow-y-auto bg-fond/96" role="dialog" aria-label={t("Résultats")}>
      <div className="mx-auto flex min-h-full max-w-6xl flex-col justify-center gap-5 px-8 py-6">
        <header className="flex items-start justify-between gap-6">
          <div className="min-w-0">
            <h2 className="truncate font-display text-2xl font-extrabold uppercase">{p.modeNom}</h2>
            <p className="mt-1 text-sm text-doux">{[nomDifficulte(p.difficulte), etape, p.complete ? null : t("partie arrêtée : elle ne compte pas pour les records")].filter(Boolean).join(" · ")}</p>
          </div>
          <IconButton icon={X} label={t("Quitter")} onClick={() => surQuitte()} />
        </header>

        <div className="grid gap-5 @4xl:grid-cols-[1.15fr_1fr]">
          <section className="flex flex-col gap-5">
            <div className="rounded-2xl border border-texte/10 bg-carte p-6">
              <div className="flex flex-wrap items-end justify-between gap-x-6 gap-y-3">
                <div>
                  <p className="font-mono text-6xl font-bold tracking-tight tabular-nums"><AnimatedNumber value={Math.round(p.score)} /></p>
                  <p className={cn("mt-2 text-sm font-semibold", bat ? "text-accent" : "text-doux")}>
                    {bat
                      ? diff === null
                        ? t("Premier score sur ce réglage")
                        : t("+{0} pts · Nouveau record !", nombre(diff))
                      : diff === null
                        ? t("Pas encore de record ici")
                        : diff === 0
                          ? t("Ton record, à l'identique")
                          : t("{0} pts sous ton record", nombre(Math.abs(diff)))}
                  </p>
                </div>
                {p.complete && (
                  <p className="flex items-center gap-2 text-sm">
                    {bat && ancien >= 0 && ancien < rang && (
                      <>
                        <Rang rang={ancien} />
                        <ArrowRight className="size-4 text-doux" aria-hidden="true" />
                      </>
                    )}
                    <Rang rang={rang} className="text-base" />
                  </p>
                )}
              </div>
              {p.complete && (
                <div className="mt-5">
                  <HatchGauge value={palier.part * 100} label={t("Progression vers le palier suivant")} />
                  <p className="mt-2 text-xs text-doux">{palier.suivant === null ? t("Dernier palier atteint.") : t("{0} à {1} pts", nomRang(palier.suivant), nombre(palier.cible))}</p>
                </div>
              )}
            </div>
            <dl className="grid grid-cols-2 gap-px overflow-hidden rounded-2xl border border-texte/10 bg-texte/[0.07] @xl:grid-cols-4">
              {chiffres.map(([nom, valeur, aide]) => (
                <div key={nom} className="bg-carte px-4 py-3.5">
                  <dt className="text-xs text-doux">{nom}</dt>
                  <dd className="mt-1 font-mono text-xl font-semibold tabular-nums">{valeur}</dd>
                  <dd className="mt-0.5 min-h-4 text-[0.6875rem] text-doux">{aide}</dd>
                </div>
              ))}
              {chiffres.length % 4 !== 0 && <div className="hidden bg-carte @xl:block" />}
            </dl>
            <div className="rounded-2xl border border-texte/10 bg-carte p-5">
              <Courbe rythme={p.rythme} maintenu={suivi} />
            </div>
          </section>

          <section className="flex flex-col gap-4 rounded-2xl border border-texte/10 bg-carte p-6">
            <h3 className="titre-carte">{t("Où partent tes tirs")}</h3>
            <p className="text-sm text-pretty">{phraseDefaut(p, suivi)}</p>
            <Carte impacts={p.impacts} className="mx-auto w-full max-w-[21rem]" />
          </section>
        </div>

        <footer className="sticky bottom-0 -mb-6 flex flex-wrap items-center gap-2.5 bg-fond py-4">
          {suivante && <SplitAction label={t("Suivant : {0}", suivante)} icon={ArrowRight} onClick={surSuivante} />}
          <SplitAction label={t("Rejouer")} icon={suivante ? RotateCcw : Play} tone={suivante ? "veille" : "accent"} onClick={surRejoue} />
          <span className="flex-1" />
          <PillButton onClick={() => surQuitte("psa")}>
            <SlidersHorizontal className="size-3.5" aria-hidden="true" />
            {t("Ajuster ma sensi")}
          </PillButton>
          <PillButton onClick={() => surQuitte("stats")}>
            <BarChart3 className="size-3.5" aria-hidden="true" />
            {t("Analyser l'historique")}
          </PillButton>
          <PillButton onClick={() => void copie(resumePartie(p, rang), t("Résumé copié.")).then((m) => notify(m))}>
            <Copy className="size-3.5" aria-hidden="true" />
            {t("Copier le résumé")}
          </PillButton>
          <PillButton onClick={() => void fichierPartie(p).then((m) => m && notify(m))}>
            <Download className="size-3.5" aria-hidden="true" />
            {t("Exporter")}
          </PillButton>
        </footer>
      </div>
    </motion.div>
  );
}
