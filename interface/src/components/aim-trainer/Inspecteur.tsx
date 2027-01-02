import { Copy, ListPlus, Play, Plus, SlidersHorizontal } from "lucide-react";
import { useMemo, useState } from "react";
import { prochainPalier, rangDe, record } from "@/aim/analyse";
import { donnees, nouvelId, useDonnees } from "@/aim/base";
import { paliersDuMode } from "@/aim/paliers";
import { codeDuMode, type Etape } from "@/aim/plugins";
import { regle } from "@/aim/simulation";
import type { Difficulte, Mode } from "@/aim/types";
import { lance, themeActif, useAim } from "@/aim/useAim";
import { Choice } from "@/components/ui/Choice";
import { Dialog } from "@/components/ui/Dialog";
import { HatchGauge } from "@/components/ui/HatchGauge";
import { PillButton } from "@/components/ui/PillButton";
import { SplitAction } from "@/components/ui/SplitAction";
import { nomCategorie, NIVEAUX } from "@/data/modesVisee";
import { useAppState } from "@/hooks/useAppState";
import { t } from "@/lib/langue";
import { copie } from "@/lib/presse";
import { ApercuMode } from "./ApercuMode";
import { Champ } from "./Bloc";
import { Rang } from "./Rang";
import { dureeCourte, nombre, nomRang, pills, pourcent } from "./textes";

function AjouteAPlaylist({ etape, open, onClose }: { etape: Etape; open: boolean; onClose: () => void }) {
  const playlists = useDonnees((s) => s.playlists);
  const { notify } = useAppState();
  const ajoute = (p: (typeof playlists)[number]) => {
    donnees.playlist({ ...p, etapes: [...p.etapes, etape] });
    notify(t("Ajouté à « {0} ».", p.nom));
    onClose();
  };
  return (
    <Dialog open={open} onClose={onClose} label={t("Ajouter à une playlist")} className="w-96">
      <div className="flex flex-col gap-2 p-5">
        <h2 className="mb-2 font-display text-base font-bold">{t("Ajouter à une playlist")}</h2>
        {playlists.map((p) => (
          <button key={p.id} type="button" disabled={p.etapes.length >= 30} onClick={() => ajoute(p)} className="flex items-center justify-between gap-3 rounded-xl bg-tuile px-4 py-3 text-left text-sm font-medium hover:bg-accent/12 disabled:opacity-50">
            <span className="truncate">{p.nom}</span>
            <span className="shrink-0 font-mono text-xs text-doux">{p.etapes.length}</span>
          </button>
        ))}
        <PillButton tone="accent" className="mt-2 h-10" onClick={() => ajoute({ id: nouvelId("liste"), nom: t("Ma playlist {0}", String(playlists.length + 1)), description: "", etapes: [] })}>
          <Plus className="size-4" aria-hidden="true" />
          {t("Nouvelle playlist")}
        </PillButton>
      </div>
    </Dialog>
  );
}

export function Inspecteur({ mode, className }: { mode: Mode; className?: string }) {
  const { difficulte, duree: choix, reglages } = useAim();
  const { parties, packs, modes } = useDonnees();
  const aMoi = modes.some((m) => m.id === mode.id);
  const { notify } = useAppState();
  const [ajoute, setAjoute] = useState(false);
  const duree = choix ?? mode.duree;
  const joue = regle(mode, difficulte, duree);
  const paliers = useMemo(() => paliersDuMode(mode, difficulte), [mode, difficulte]);
  const meilleur = useMemo(() => record(parties, mode.id, difficulte, duree), [parties, mode.id, difficulte, duree]);
  const palier = prochainPalier(meilleur?.score ?? 0, duree || 60, paliers);
  const durees = [...new Set([30, 60, 90, mode.duree])].filter(Boolean).sort((a, b) => a - b);

  const details: [string, string][] = [
    [t("Rayon de cible"), `${nombre(joue.rayonMin * 100)}${joue.rayonMax > joue.rayonMin ? `–${nombre(joue.rayonMax * 100)}` : ""} cm`],
    [t("Distance"), `${nombre(joue.distance)} m`],
    ...(joue.deplacement === "fixe" || !joue.vitesse ? [] : ([[t("Vitesse"), `${nombre(joue.vitesse, 1)} m/s`]] as [string, string][])),
    ...(joue.vie > 0 ? ([[t("Temps pour tirer"), `${nombre(joue.vie, 2)} s`]] as [string, string][]) : []),
  ];

  return (
    <aside className={className} aria-label={t("Détail du mode")}>
      <div className="flex min-h-0 flex-1 flex-col gap-5 overflow-y-auto p-5">
        <ApercuMode key={mode.id} mode={joue} theme={themeActif(reglages, packs)} couleur={reglages.couleur} anime className="aspect-video w-full rounded-xl" />
        <div>
          <p className="text-xs text-doux">{nomCategorie(mode.categorie)}</p>
          <h2 className="mt-1 font-display text-lg leading-tight font-bold text-balance">{mode.nom}</h2>
          <p className="mt-2 text-sm text-pretty text-doux">{mode.description}</p>
          <ul className="mt-3 flex flex-wrap gap-1.5">
            {pills(mode).map((p) => (
              <li key={p} className="rounded-full bg-tuile px-2.5 py-1 text-xs text-texte">{p}</li>
            ))}
          </ul>
        </div>

        <Champ label={t("Difficulté")}>
          <Choice label={t("Difficulté")} value={difficulte} onChange={(d) => useAim.setState({ difficulte: d as Difficulte })} options={NIVEAUX.map((n) => ({ id: n.id, label: n.nom }))} />
          <dl className="mt-1 grid grid-cols-2 gap-x-4 gap-y-1.5 text-xs">
            {details.map(([nom, v]) => (
              <div key={nom} className="flex justify-between gap-2">
                <dt className="text-doux">{nom}</dt>
                <dd className="shrink-0 font-mono whitespace-nowrap tabular-nums">{v}</dd>
              </div>
            ))}
          </dl>
        </Champ>
        <Champ label={t("Durée")} aide={duree === 0 ? t("Sans fin : la partie s'arrête quand tu veux et ne compte pas pour les records.") : undefined}>
          <Choice label={t("Durée")} value={String(duree)} onChange={(d) => useAim.setState({ duree: Number(d) })} options={[...durees, 0].map((d) => ({ id: String(d), label: dureeCourte(d) }))} />
        </Champ>

        {duree > 0 && (
          <div className="rounded-xl bg-tuile p-4">
            <div className="flex items-start justify-between gap-3">
              <div>
                <p className="text-xs text-doux">{t("Ton record")}</p>
                <p className="mt-0.5 font-mono text-2xl font-bold tabular-nums">{meilleur ? nombre(meilleur.score) : "–"}</p>
                {meilleur && <p className="text-xs text-doux">{t("{0} de précision", pourcent(meilleur.precision))}</p>}
              </div>
              <Rang rang={meilleur ? rangDe(meilleur.score, meilleur.secondes, paliers) : -1} />
            </div>
            <div className="mt-3 [&_[role=meter]]:px-1">
              <HatchGauge value={palier.part * 100} segments={24} label={t("Progression vers le palier suivant")} />
            </div>
            <p className="mt-2 text-xs text-doux">{palier.suivant === null ? t("Dernier palier atteint.") : t("{0} à {1} pts", nomRang(palier.suivant), nombre(palier.cible))}</p>
          </div>
        )}

        <div className="flex flex-wrap gap-2">
          <PillButton onClick={() => useAim.setState({ brouillon: aMoi ? mode : { ...mode, id: nouvelId("mode"), nom: t("{0} (perso)", mode.nom).slice(0, 60) }, onglet: "studio" })}>
            <SlidersHorizontal className="size-3.5" aria-hidden="true" />
            {t("Personnaliser")}
          </PillButton>
          <PillButton onClick={() => setAjoute(true)}>
            <ListPlus className="size-3.5" aria-hidden="true" />
            {t("Playlist")}
          </PillButton>
          <PillButton onClick={() => void copie(codeDuMode(mode), t("Code du mode copié.")).then(notify)}>
            <Copy className="size-3.5" aria-hidden="true" />
            {t("Partager")}
          </PillButton>
        </div>
      </div>
      <div className="shrink-0 border-t border-texte/[0.07] p-4">
        <SplitAction label={t("Jouer")} icon={Play} onClick={() => lance(mode, difficulte, duree)} className="w-full" />
      </div>
      <AjouteAPlaylist open={ajoute} onClose={() => setAjoute(false)} etape={{ mode: mode.id, difficulte, secondes: duree || 60 }} />
    </aside>
  );
}
