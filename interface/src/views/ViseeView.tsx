import { Flame, Timer } from "lucide-react";
import { type ReactNode, useEffect, useMemo, useState } from "react";
import { secondesDuJour, serieJours } from "@/aim/analyse";
import { resumeProfil } from "@/aim/balistique";
import { chargeDonnees, useDonnees } from "@/aim/base";
import { nomTouche, type Onglet, useAim } from "@/aim/useAim";
import { AimSessionView } from "@/components/aim-trainer/AimSessionView";
import { EditeurViseur } from "@/components/aim-trainer/EditeurViseur";
import { Jouer } from "@/components/aim-trainer/Jouer";
import { Menu } from "@/components/aim-trainer/Menu";
import { Playlists } from "@/components/aim-trainer/Playlists";
import { Plugins } from "@/components/aim-trainer/Plugins";
import { DialogueProfil } from "@/components/aim-trainer/ProfilJeu";
import { ReglagesVisee } from "@/components/aim-trainer/ReglagesVisee";
import { Stats } from "@/components/aim-trainer/Stats";
import { Studio } from "@/components/aim-trainer/Studio";
import { minutes } from "@/components/aim-trainer/textes";
import { Touches } from "@/components/aim-trainer/Touches";
import { TrouveSensi } from "@/components/aim-trainer/TrouveSensi";
import { PillButton } from "@/components/ui/PillButton";
import { useAppState } from "@/hooks/useAppState";
import { t } from "@/lib/langue";

const PAGES: Record<Onglet, () => ReactNode> = {
  jouer: Jouer,
  playlists: Playlists,
  psa: TrouveSensi,
  studio: Studio,
  stats: Stats,
  plugins: Plugins,
  viseur: EditeurViseur,
  reglages: ReglagesVisee,
  touches: Touches,
};

const Touche = ({ nom, effet }: { nom: string; effet: string }) => (
  <span className="flex items-center gap-2">
    <kbd className="rounded-md border border-texte/10 bg-tuile px-1.5 py-0.5 font-mono text-[0.6875rem] text-texte">{nom}</kbd>
    {effet}
  </span>
);

export default function ViseeView() {
  const { run } = useAppState();
  const { onglet, session, profil, touches } = useAim();
  const { pret, volatile, parties } = useDonnees();
  const [reglage, setReglage] = useState(false);
  useEffect(() => void chargeDonnees(), []);
  // Quitter la page pendant une partie ne doit pas la rouvrir au retour.
  useEffect(() => () => void useAim.setState({ session: null }), []);

  const jour = useMemo(() => ({ serie: serieJours(parties, Date.now()), secondes: secondesDuJour(parties, Date.now()) }), [parties]);
  const r = resumeProfil(profil);
  const quitte = () => run({ type: "view", view: "accueil" });
  const Page = PAGES[onglet];

  return (
    <div className="flex min-h-0 flex-1">
      <Menu surProfil={() => setReglage(true)} surQuitte={quitte} />
      <div className="relative flex min-w-0 flex-1 flex-col">
        <header className="flex shrink-0 flex-wrap items-center justify-between gap-x-6 gap-y-3 px-6 pt-1 pb-4">
          <h1 className="font-display text-[clamp(1.25rem,1.9vw,2rem)] leading-tight font-extrabold tracking-tight uppercase">{t("Entraînement à la visée")}</h1>
          <div className="flex flex-wrap items-center gap-2">
            <button type="button" onClick={() => setReglage(true)} title={t("Changer de profil")} className="flex h-9 items-center gap-2.5 rounded-full border border-texte/10 bg-carte px-4 font-mono text-xs tabular-nums transition-colors hover:border-accent/35">
              <span className="font-sans font-semibold">{r.jeu.nom}</span>
              <span className="text-doux">{r.cm.toFixed(1)} cm/360°</span>
              <span className="text-doux max-[1400px]:hidden">{r.h.toFixed(0)}° HFOV / {r.v.toFixed(0)}° VFOV</span>
            </button>
            <span title={t("Jours d'affilée avec au moins une partie")} className="flex h-9 items-center gap-2 rounded-full border border-texte/[0.07] bg-carte px-3.5 text-xs text-doux">
              <Flame className="size-4" aria-hidden="true" />
              {jour.serie > 1 ? t("{0} jours", String(jour.serie)) : t("{0} jour", String(jour.serie))}
            </span>
            <span title={t("Temps joué aujourd'hui")} className="flex h-9 items-center gap-2 rounded-full border border-texte/[0.07] bg-carte px-3.5 text-xs text-doux">
              <Timer className="size-4" aria-hidden="true" />
              {minutes(jour.secondes)}
            </span>
            <PillButton className="h-9 px-4" onClick={quitte}>{t("Quitter")}</PillButton>
          </div>
        </header>
        {volatile && <p role="alert" className="mx-6 mb-3 rounded-xl border border-alerte/40 bg-alerte/10 px-4 py-2.5 text-sm">{t("Ce PC refuse d'enregistrer l'historique. Tu peux jouer, mais rien ne sera gardé à la fermeture.")}</p>}
        {pret && (onglet === "jouer" ? <Page /> : (
          <div key={onglet} className="@container min-h-0 flex-1 overflow-y-auto px-6 pt-1 pb-24">
            <div className="mx-auto max-w-[80rem]"><Page /></div>
          </div>
        ))}
        <footer className="flex h-10 shrink-0 items-center justify-between gap-6 border-t border-texte/[0.07] bg-rail px-6 text-xs text-doux">
          <span className="truncate font-mono tabular-nums">{r.jeu.nom} · {r.cm.toFixed(1)} cm/360° · {r.h.toFixed(0)}° HFOV</span>
          <span className="flex shrink-0 items-center gap-5">
            <Touche nom={t("Entrée")} effet={t("Jouer")} />
            <Touche nom={nomTouche(touches.relance)} effet={t("Recommencer")} />
            <Touche nom={nomTouche(touches.pause)} effet={t("Pause")} />
          </span>
        </footer>
      </div>
      <DialogueProfil open={reglage} onClose={() => setReglage(false)} />
      {session && <AimSessionView session={session} />}
    </div>
  );
}
