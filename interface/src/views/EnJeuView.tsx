import { AnimatePresence, motion } from "framer-motion";
import { Crosshair, Gauge, type LucideIcon, Palette, Volume2, X } from "lucide-react";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { Echauffement } from "@/components/in-game/Echauffement";
import { PanneauCompteur, PanneauFiltre, PanneauSon, PanneauViseur } from "@/components/in-game/Panneaux";
import { Sensibilite } from "@/components/in-game/Sensibilite";
import { TacticalArena3D } from "@/components/in-game/TacticalArena3D";
import type { Qualite } from "@/components/in-game/types";
import { Badge } from "@/components/ui/Badge";
import { Choice } from "@/components/ui/Choice";
import { BentoCard } from "@/components/ui/BentoCard";
import { PillButton } from "@/components/ui/PillButton";
import { Skeleton } from "@/components/ui/Skeleton";
import { Switch } from "@/components/ui/Switch";
import type { PageEnJeu } from "@/data/pages";
import type { ToggleItem, ViewContent } from "@/data/types";
import { useMascotStore } from "@/store/mascotStore";
import { useAppState } from "@/hooks/useAppState";
import { type Exercice, useEchauffement } from "@/hooks/useEchauffement";
import { type Regle, useEnJeu } from "@/hooks/useEnJeu";
import { useIsAwake } from "@/hooks/useIsAwake";
import { cn } from "@/lib/cn";
import { APERCU_NEUTRE, COURBE_NEUTRE, courbeDe } from "@/lib/filtre";
import { rendu3D } from "@/lib/gpu";
import { inOnyx } from "@/lib/host";
import { t } from "@/lib/langue";
import { type ProfilSon, SonArene } from "@/lib/sonArene";
import { lisViseur } from "@/lib/viseur";
import { Failure } from "./SectionView";
import { ViewShell } from "./ViewShell";

/** Hors du composant : useEchauffement attend une fonction stable. */
const fete = () => useMascotStore.getState().celebrate("new-pb", t("Nouveau record à l'échauffement."));

const CLE_QUALITE = "onyx-arene-qualite";

type Outil = "viseur" | "compteur" | "filtre" | "son";

const outils: { id: Outil; label: string; icon: LucideIcon; bascule?: string }[] = [
  { id: "viseur", label: t("Viseur"), icon: Crosshair, bascule: "jeu:viseur" },
  { id: "compteur", label: t("Compteur FPS"), icon: Gauge, bascule: "jeu:compteur" },
  { id: "filtre", label: t("Filtre de couleur"), icon: Palette, bascule: "jeu:couleurs" },
  { id: "son", label: t("Son de l'arène"), icon: Volume2 },
];

/** Choix du joueur, sinon 3D équilibrée ; 2D d'office si Windows demande moins de mouvement ou si la carte ne suit pas. */
function qualiteDepart(): Qualite {
  const q = localStorage.getItem(CLE_QUALITE);
  if (rendu3D() !== "ok") return "eco";
  if (q === "haute" || q === "equilibree" || q === "eco") return q;
  return window.matchMedia("(prefers-reduced-motion: reduce)").matches ? "eco" : "equilibree";
}

const titre = (content: ViewContent | undefined) => ({
  title: content?.title ?? t("En jeu"),
  subtitle: content?.subtitle ?? t("Essaie ton viseur, ton compteur et tes couleurs avant la partie."),
});

export function EnJeuView({ content }: { content: ViewContent | undefined }) {
  const { page, echec, relire, regle, changeProfil } = useEnJeu();
  if (page && !echec) return <Atelier content={content} page={page} regle={regle} changeProfil={changeProfil} />;
  return <ViewShell {...titre(content)}>{echec ? <Failure text={echec} onRetry={relire} /> : <Skeleton className="h-96 rounded-2xl" />}</ViewShell>;
}

interface AtelierProps {
  content: ViewContent | undefined;
  page: PageEnJeu;
  regle: Regle;
  changeProfil: (id: string) => void;
}

/** Monté une fois la page lue : l'arène doit exister dès le montage pour que useIsAwake la surveille. */
function Atelier({ content, page, regle, changeProfil }: AtelierProps) {
  const { toggles, setToggle, pending, isPro, notify, run } = useAppState();
  const scene = useRef<HTMLDivElement>(null);
  const eveille = useIsAwake(scene);
  const [qualite, setQualite] = useState(qualiteDepart);
  const [panne, setPanne] = useState(() => rendu3D() !== "ok");
  const [ouvert, setOuvert] = useState<Outil | null>(null);
  const [apercu, setApercu] = useState(APERCU_NEUTRE);
  const [compare, setCompare] = useState(false);
  const [sonOn, setSonOn] = useState(false);
  const [profilSon, setProfilSon] = useState<ProfilSon>("neutre");
  const [boost, setBoost] = useState(0);
  const echauffement = useEchauffement(eveille, fete);

  const son = useMemo(() => new SonArene(), []);
  useEffect(() => () => son.ferme(), [son]);
  useEffect(() => son.regle(profilSon, boost), [son, profilSon, boost]);
  useEffect(() => {
    if (sonOn && eveille) son.reveille();
    else son.dort();
  }, [son, sonOn, eveille]);

  const echec3D = useCallback(() => {
    setPanne(true);
    setQualite("eco");
    notify(t("La 3D s'est arrêtée. L'arène continue en 2D."));
  }, [notify]);

  const choisitQualite = (q: Qualite) => {
    setQualite(q);
    localStorage.setItem(CLE_QUALITE, q);
  };

  const lance = (e: Exercice) => {
    setCompare(false);
    scene.current?.scrollIntoView({ behavior: "smooth", block: "center" });
    echauffement.demarre(e);
  };

  const bascules = content?.sections.flatMap((s) => (s.kind === "toggles" ? s.items : [])) ?? [];
  const bascule = (id?: string): ToggleItem | undefined => bascules.find((b) => b.id === id);
  const allume = (id: string) => Boolean(toggles[id]);

  const filtreOn = allume("jeu:couleurs");
  // Dans ONYX, le filtre allumé corrige tout l'écran, arène comprise : le rejouer ici le compterait deux fois.
  const reel = filtreOn && inOnyx;
  const regleFiltre = filtreOn || ouvert === "filtre" || compare;
  const courbe = useMemo(() => {
    const f = page.filtres.find((x) => x.id === page.filtre.index);
    return f && regleFiltre && !reel ? courbeDe(f.courbe, page.filtre.intensite, page.filtre.vif) : COURBE_NEUTRE;
  }, [page.filtres, page.filtre, regleFiltre, reel]);
  const viseur = useMemo(() => lisViseur(page.viseur), [page.viseur]);

  const qualites: { id: Qualite; label: string }[] = [
    ...(panne ? [] : [{ id: "haute" as const, label: t("Haute") }, { id: "equilibree" as const, label: t("Équilibrée") }]),
    { id: "eco", label: t("Éco 2D") },
  ];

  const choixQualite = (
    <div className="flex items-center gap-2" title={panne ? t("Ce PC n'affiche pas la 3D dans ONYX : l'arène reste en 2D.") : undefined}>
      <span className="text-xs text-doux">{t("Qualité de l'arène")}</span>
      <Choice label={t("Qualité de l'arène")} options={qualites} value={qualite} onChange={(id) => choisitQualite(id as Qualite)} />
    </div>
  );

  return (
    <ViewShell {...titre(content)} aside={choixQualite}>
      <Choice label={t("Profil de jeu")} options={page.profils.map((p) => ({ id: p.id, label: p.nom }))} value={page.profil} onChange={changeProfil} />

      <div ref={scene} className={cn("grid gap-3", ouvert && "@3xl:grid-cols-[minmax(0,1fr)_19rem]")}>
        <TacticalArena3D
          qualite={qualite}
          eveille={eveille}
          profil={page.profil}
          viseur={allume("jeu:viseur") || ouvert === "viseur" ? viseur : null}
          compteur={allume("jeu:compteur") || ouvert === "compteur" ? page.compteur : null}
          courbe={courbe}
          apercu={regleFiltre ? apercu : APERCU_NEUTRE}
          compare={compare}
          son={sonOn ? son : null}
          echauffement={echauffement}
          onEchec3D={echec3D}
          onDebut={() => sonOn && son.reveille()}
        />
        <AnimatePresence mode="wait" initial={false}>
          {ouvert && (
            <motion.aside
              key={ouvert}
              aria-label={t("Régler : {0}", outils.find((o) => o.id === ouvert)!.label)}
              initial={{ opacity: 0, x: 16 }}
              animate={{ opacity: 1, x: 0 }}
              exit={{ opacity: 0, x: 8 }}
              transition={{ duration: 0.2, ease: [0.16, 1, 0.3, 1] }}
              className="flex h-[clamp(340px,46vh,380px)] flex-col overflow-hidden rounded-2xl border border-texte/10 bg-carte"
            >
              <header className="flex items-center justify-between gap-3 px-4 pt-3 pb-2">
                <h2 className="titre-carte">{outils.find((o) => o.id === ouvert)!.label}</h2>
                <button type="button" onClick={() => setOuvert(null)} aria-label={t("Fermer les réglages")} className="grid size-8 place-items-center rounded-lg text-doux hover:bg-tuile hover:text-texte">
                  <X className="size-4" aria-hidden="true" />
                </button>
              </header>
              <div className="flex min-h-0 flex-1 flex-col gap-4 overflow-y-auto px-4 pt-1 pb-4">
                {ouvert === "viseur" && <PanneauViseur page={page} regle={regle} />}
                {ouvert === "compteur" && <PanneauCompteur page={page} regle={regle} />}
                {ouvert === "filtre" && <PanneauFiltre page={page} regle={regle} apercu={apercu} setApercu={setApercu} compare={compare} setCompare={setCompare} reel={reel} />}
                {ouvert === "son" && <PanneauSon profil={profilSon} setProfil={setProfilSon} boost={boost} setBoost={setBoost} />}
              </div>
            </motion.aside>
          )}
        </AnimatePresence>
      </div>

      <ul className="grid grid-cols-2 gap-3 @3xl:grid-cols-4">
        {outils.map(({ id, label, icon: Icon, bascule: cle }) => {
          const item = bascule(cle);
          const on = cle ? allume(cle) : sonOn;
          const pro = Boolean(item?.pro) && !isPro;
          const attente = Boolean(cle && pending.has(cle));
          return (
            <li key={id} className={cn("rounded-2xl border bg-carte p-3.5 transition-colors", ouvert === id ? "border-accent/45" : "border-texte/[0.07]")}>
              <div className="flex items-center justify-between gap-2">
                <Icon className={cn("size-5", on ? "text-accent" : "text-discret")} aria-hidden="true" />
                <Switch checked={on} disabled={cle ? !item || attente : false} onChange={(v) => (cle ? item && setToggle(item, v) : setSonOn(v))} label={label} />
              </div>
              <p className="mt-3 flex items-center gap-2 text-sm font-semibold">
                {label}
                {pro && <Badge tone="accent">Pro</Badge>}
              </p>
              <div className="mt-1 flex items-center justify-between gap-2">
                <span className={cn("text-xs", on ? "text-accent" : "text-discret")}>{attente ? t("Application…") : on ? t("Actif") : t("Coupé")}</span>
                <PillButton
                  aria-expanded={ouvert === id}
                  tone={ouvert === id ? "accent" : "neutre"}
                  onClick={() => {
                    setOuvert(ouvert === id ? null : id);
                    if (id !== "filtre" || ouvert === id) setCompare(false);
                  }}
                >
                  {t("Régler")}
                </PillButton>
              </div>
            </li>
          );
        })}
      </ul>

      <h2 className="titre-carte mt-3">{t("Avant la partie")}</h2>
      <BentoCard className="flex-row flex-wrap items-center gap-4">
        <Crosshair className="size-7 shrink-0 text-accent" aria-hidden="true" />
        <div className="min-w-0 flex-1 basis-72">
          <h3 className="titre-carte">{t("Entraînement visée")}</h3>
          <p className="mt-1 text-sm text-doux">{t("Modes en 3D, benchmark, « Trouve ta sensi » et statistiques, avec la sensibilité de ton jeu.")}</p>
        </div>
        <PillButton data-visee tone="accent" className="h-9 px-4" onClick={() => run({ type: "view", view: "visee" })}>{t("S'entraîner")}</PillButton>
      </BentoCard>
      <div className="grid gap-4 @4xl:grid-cols-12">
        <Echauffement etat={echauffement} lance={lance} />
        <Sensibilite jeux={page.jeux} />
      </div>
    </ViewShell>
  );
}
