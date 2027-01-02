import { Play, RotateCcw } from "lucide-react";
import { motion } from "framer-motion";
import { type ReactNode, type RefObject, useEffect, useLayoutEffect, useRef, useState } from "react";
import { createPortal } from "react-dom";
import { AimEngine, type EtatMoteur, type OptionsMoteur } from "@/aim/AimEngine";
import { type Profil, RATIOS, resumeProfil } from "@/aim/balistique";
import { useDonnees } from "@/aim/base";
import type { Hitmarker } from "@/aim/plugins";
import type { Mode, Resultat } from "@/aim/types";
import { hitmarkerActif, nomTouche, sonsActifs, themeActif, useAim } from "@/aim/useAim";
import { ViseurApercu } from "@/components/in-game/ViseurApercu";
import { PillButton } from "@/components/ui/PillButton";
import { SplitAction } from "@/components/ui/SplitAction";
import { cn } from "@/lib/cn";
import { rendu3D } from "@/lib/gpu";
import { t } from "@/lib/langue";

function Marque({ h, couleur, ref }: { h: Hitmarker; couleur: string; ref: RefObject<SVGSVGElement | null> }) {
  const r = h.taille;
  return (
    <svg ref={ref} viewBox="-44 -44 88 88" width="88" height="88" aria-hidden="true" className="absolute opacity-0" fill="none" stroke={couleur} strokeWidth="2.5" strokeLinecap="round">
      {h.forme === "croix" && <path d={[[1, 1], [1, -1], [-1, 1], [-1, -1]].map(([x, y]) => `M${x! * r * 0.45} ${y! * r * 0.45}L${x! * r} ${y! * r}`).join("")} />}
      {h.forme === "cercle" && <circle r={r} />}
      {h.forme === "point" && <circle r={r / 3} fill={couleur} stroke="none" />}
    </svg>
  );
}

/** Options du moteur d'après les réglages du joueur ; le studio et la partie lisent les mêmes. */
export function useOptionsMoteur(profil: Profil): OptionsMoteur {
  const { reglages: r, touches } = useAim();
  const packs = useDonnees((s) => s.packs);
  const p = resumeProfil(profil);
  return {
    theme: themeActif(r, packs),
    couleur: r.couleur,
    contour: r.contour,
    hitmarker: hitmarkerActif(packs),
    sons: { recettes: sonsActifs(packs), volume: r.volume, muet: r.muet, actifs: r.sons },
    parPoint: p.parPoint,
    fov: p.v,
    ratio: RATIOS[profil.ratio],
    zoom: r.zoom,
    cap: r.cap,
    brute: r.brute,
    depart: r.depart,
    barres: r.vie,
    touches,
  };
}

interface AreneProps {
  /** Le mode tel qu'il se joue, difficulté appliquée. */
  mode: Mode;
  profil: Profil;
  titre: string;
  detail: string;
  surFin: (r: Resultat, complete: boolean) => void;
  surQuitte: () => void;
  /** Un écran couvre l'arène (résultats, question) : la pause ne s'affiche pas. */
  couvert?: ReactNode;
  moteurRef?: RefObject<AimEngine | null>;
}

const Chiffre = ({ nom, ref, suffixe }: { nom: string; ref: RefObject<HTMLSpanElement | null>; suffixe?: string }) => (
  <div className="flex items-baseline gap-1.5 rounded-lg bg-black/45 px-3 py-1.5">
    <span className="text-[0.6875rem] font-medium text-[#d5d2c8]">{nom}</span>
    <span ref={ref} className="font-mono text-base font-semibold text-white tabular-nums">–</span>
    {suffixe}
  </div>
);

/** La partie en plein écran. React pose les éléments une fois ; AimEngine écrit dedans et dessine seul. */
export function Arene({ mode, profil, titre, detail, surFin, surQuitte, couvert, moteurRef }: AreneProps) {
  const options = useOptionsMoteur(profil);
  const reglages = useAim((s) => s.reglages);
  const viseur = useAim((s) => s.viseur);
  const touches = useAim((s) => s.touches);
  const boite = useRef<HTMLDivElement>(null);
  const moteur = useRef<AimEngine | null>(null);
  const [etat, setEtat] = useState<EtatMoteur>("attente");
  const [brute, setBrute] = useState<boolean | null>(null);
  const [commence, setCommence] = useState(false);
  const [erreur, setErreur] = useState(false);
  const temps = useRef<HTMLSpanElement>(null);
  const score = useRef<HTMLSpanElement>(null);
  const precision = useRef<HTMLSpanElement>(null);
  const serie = useRef<HTMLSpanElement>(null);
  const ips = useRef<HTMLSpanElement>(null);
  const compte = useRef<HTMLSpanElement>(null);
  const corps = useRef<SVGSVGElement>(null);
  const tete = useRef<SVGSVGElement>(null);
  const pauseA = useRef(0);
  const retours = useRef({ surFin, surQuitte });
  const depart = useRef({ mode, options });
  useLayoutEffect(() => {
    retours.current = { surFin, surQuitte };
    depart.current = { mode, options };
  });

  const entre = () => {
    void moteur.current?.capture().then(() => {
      if (useAim.getState().reglages.pleinEcran && document.pointerLockElement && !document.fullscreenElement) document.documentElement.requestFullscreen().catch(() => {});
    });
  };

  useEffect(() => {
    const toile = document.createElement("canvas");
    toile.className = "block size-full";
    boite.current!.prepend(toile);
    let m: AimEngine;
    try {
      const a = { temps: temps.current, score: score.current, precision: precision.current, serie: serie.current, ips: ips.current, compte: compte.current, corps: corps.current as unknown as HTMLElement, tete: tete.current as unknown as HTMLElement };
      m = new AimEngine(toile, depart.current.mode, depart.current.options, a, {
        surEtat: (e, b) => {
          if (e === "pause") pauseA.current = performance.now();
          if (e === "jeu") setCommence(true);
          if (e === "jeu" || e === "compte" || e === "arme") setBrute(b);
          setEtat(e);
        },
        surFin: (r) => retours.current.surFin(r, true),
        surMuet: () => useAim.getState().regle({ muet: !useAim.getState().reglages.muet }),
      });
    } catch {
      setErreur(true);
      return () => toile.remove();
    }
    moteur.current = m;
    if (moteurRef) moteurRef.current = m;
    // Un instant plus tard : deux arènes montées coup sur coup se disputeraient la souris, et le navigateur refuse la seconde.
    const prise = setTimeout(entre);
    return () => {
      clearTimeout(prise);
      m.dispose();
      toile.remove();
      moteur.current = null;
      if (moteurRef) moteurRef.current = null;
      if (document.fullscreenElement) document.exitFullscreen().catch(() => {});
    };
    // Le moteur vit aussi longtemps que l'arène : mode et options lui parviennent par les effets suivants.
  }, [moteurRef]);

  const premier = useRef(true);
  useEffect(() => {
    if (premier.current) {
      premier.current = false;
      return;
    }
    setCommence(false);
    moteur.current?.charge(mode);
  }, [mode]);
  const empreinte = JSON.stringify(options);
  useEffect(() => {
    moteur.current?.regle(depart.current.options);
  }, [empreinte]);

  const arrete = () => {
    const m = moteur.current;
    if (!m || !commence) return surQuitte();
    surFin(m.arrete(), false);
  };
  const relance = () => {
    moteur.current?.relance();
    setCommence(false);
    entre();
  };

  const enPause = !couvert && (etat === "pause" || etat === "attente");
  useEffect(() => {
    if (!enPause) return;
    const clavier = (e: KeyboardEvent) => {
      if (e.repeat || e.ctrlKey || e.altKey) return;
      if (e.code === "Enter" || e.code === "Space") entre();
      else if (e.code === touches.relance) relance();
      // Le même Échap qui met en pause ne doit pas aussi quitter.
      else if (e.code === "Escape" && performance.now() - pauseA.current > 450) surQuitte();
      else return;
      e.preventDefault();
    };
    window.addEventListener("keydown", clavier);
    return () => window.removeEventListener("keydown", clavier);
  });

  const logiciel = rendu3D() === "logiciel";
  return createPortal(
    <div className="fixed inset-0 z-50 overflow-hidden bg-[#0b0d10] text-texte" role="application" aria-label={titre}>
      <div ref={boite} className={cn("absolute inset-0", etat !== "pause" && etat !== "attente" && etat !== "fini" && "cursor-none")} onClick={enPause ? entre : undefined} />

      <div className={cn("pointer-events-none absolute inset-0 transition-opacity duration-150", couvert && "opacity-0")} aria-hidden="true">
        <div className="absolute inset-x-0 top-4 flex items-start justify-center gap-2">
          <Chiffre nom={t("Score")} ref={score} />
          <div className="grid h-12 min-w-24 place-items-center rounded-xl bg-black/55 px-4">
            <span ref={temps} className="font-mono text-2xl font-bold text-white tabular-nums">–</span>
          </div>
          <Chiffre nom={t("Précision")} ref={precision} />
        </div>
        <div className="absolute top-4 left-4 flex gap-2">
          <div className={cn(!reglages.ips && "hidden")}>
            <Chiffre nom={t("FPS de l'arène")} ref={ips} />
          </div>
          <div className={cn(!reglages.serie && "hidden")}>
            <Chiffre nom={t("Série")} ref={serie} />
          </div>
        </div>
        <div className="absolute inset-0 grid place-items-center">
          <ViseurApercu viseur={viseur} className={cn("absolute", enPause && "opacity-0!")} />
          <Marque h={options.hitmarker} couleur={options.hitmarker.couleur} ref={corps} />
          <Marque h={options.hitmarker} couleur={options.hitmarker.couleurTete} ref={tete} />
          <span ref={compte} className="absolute -translate-y-28 font-display text-7xl font-extrabold text-white" />
          {etat === "arme" && <p className="absolute translate-y-24 rounded-full bg-black/55 px-5 py-2.5 text-sm font-semibold text-white">{t("La partie part à ton premier tir")}</p>}
        </div>
      </div>

      {erreur && (
        <div className="absolute inset-0 grid place-items-center bg-fond/90">
          <div className="max-w-md rounded-2xl border border-texte/10 bg-carte p-7 text-center">
            <p className="text-sm">{t("La carte graphique a refusé d'ouvrir l'arène 3D. Mets à jour son pilote, puis relance ONYX.")}</p>
            <PillButton className="mt-5" onClick={surQuitte}>{t("Quitter")}</PillButton>
          </div>
        </div>
      )}

      {enPause && !erreur && (
        <motion.div initial={{ opacity: 0 }} animate={{ opacity: 1 }} transition={{ duration: 0.15, delay: 0.15 }} className="absolute inset-0 grid place-items-center bg-black/55" onClick={entre}>
          <div role="dialog" aria-label={titre} className="w-[26rem] rounded-2xl border border-texte/10 bg-carte p-7 shadow-2xl shadow-black/60" onClick={(e) => e.stopPropagation()}>
            <h2 className="font-display text-xl font-extrabold text-balance uppercase">{titre}</h2>
            <p className="mt-1.5 text-sm text-doux">{detail}</p>
            <SplitAction label={commence ? t("Reprendre") : t("Commencer")} icon={Play} onClick={entre} className="mt-6 w-full" />
            <div className="mt-3 grid grid-cols-2 gap-2">
              <PillButton onClick={relance} className="justify-center">
                <RotateCcw className="size-4" aria-hidden="true" />
                {t("Recommencer")}
              </PillButton>
              <PillButton onClick={arrete} className="justify-center">{commence ? t("Terminer") : t("Quitter")}</PillButton>
            </div>
            <dl className="mt-6 space-y-2 border-t border-texte/[0.07] pt-4 text-xs">
              <div className="flex justify-between gap-4">
                <dt className="text-doux">{t("Sensibilité")}</dt>
                <dd className="font-mono">{`${profil.jeu} · ${resumeProfil(profil).cm.toFixed(1)} cm/360°`}</dd>
              </div>
              <div className="flex justify-between gap-4">
                <dt className="text-doux">{t("Souris")}</dt>
                <dd className={cn(brute === false && "text-alerte")}>{brute === null ? t("prise au départ") : brute ? t("brute, sans accélération Windows") : t("réglages de Windows appliqués")}</dd>
              </div>
              <div className="flex justify-between gap-4">
                <dt className="text-doux">{t("Touches")}</dt>
                <dd>{t("{0} tirer · {1} zoom · {2} recommencer", nomTouche(touches.tir), nomTouche(touches.ads), nomTouche(touches.relance))}</dd>
              </div>
            </dl>
            {logiciel && <p className="mt-4 text-xs text-alerte">{t("Ce PC dessine l'arène avec le processeur : elle peut saccader, et tes temps en souffrir.")}</p>}
          </div>
        </motion.div>
      )}
      {couvert}
    </div>,
    document.body,
  );
}
