import { ArrowDown, ArrowUp, Copy, Download, Pencil, Play, Plus, X } from "lucide-react";
import { useMemo, useState } from "react";
import { donnees, nouvelId, useDonnees } from "@/aim/base";
import { type Etape, fichierPlaylist, nomFichier, type Playlist } from "@/aim/plugins";
import type { Difficulte } from "@/aim/types";
import { lanceSuite, modeDe, tousLesModes, toutesLesPlaylists } from "@/aim/useAim";
import { Dialog } from "@/components/ui/Dialog";
import { IconButton } from "@/components/ui/IconButton";
import { PillButton } from "@/components/ui/PillButton";
import { SplitAction } from "@/components/ui/SplitAction";
import { NIVEAUX, nomDifficulte } from "@/data/modesVisee";
import { useAppState } from "@/hooks/useAppState";
import { enregistre } from "@/lib/fichier";
import { t } from "@/lib/langue";
import { Bloc, champ, Champ } from "./Bloc";
import { Supprime } from "./Supprime";
import { date, dureeCourte, minutes } from "./textes";

const total = (p: Playlist) => p.etapes.reduce((s, e) => s + e.secondes, 0);

function Editeur({ depart, onClose }: { depart: Playlist; onClose: () => void }) {
  const [p, setP] = useState(depart);
  const { modes: persos, packs } = useDonnees();
  const modes = useMemo(() => tousLesModes(persos, packs), [persos, packs]);
  const change = (i: number, e: Partial<Etape>) => setP({ ...p, etapes: p.etapes.map((x, j) => (j === i ? { ...x, ...e } : x)) });
  const deplace = (i: number, pas: number) => {
    const etapes = [...p.etapes];
    [etapes[i], etapes[i + pas]] = [etapes[i + pas]!, etapes[i]!];
    setP({ ...p, etapes });
  };
  const nom = p.nom.trim();
  return (
    <div className="flex max-h-[80vh] flex-col gap-5 p-6">
      <h2 className="font-display text-lg font-bold">{depart.etapes.length ? t("Modifier la playlist") : t("Nouvelle playlist")}</h2>
      <Champ label={t("Nom")}>
        <input autoFocus value={p.nom} maxLength={60} onChange={(e) => setP({ ...p, nom: e.target.value })} className={champ} aria-label={t("Nom")} />
      </Champ>
      <ol className="flex min-h-0 flex-col gap-2 overflow-y-auto pr-1">
        {p.etapes.map((e, i) => (
          <li key={i} className="flex items-center gap-2 rounded-xl bg-tuile p-2">
            <span className="w-6 text-center font-mono text-xs text-doux">{i + 1}</span>
            <select aria-label={t("Mode de l'étape {0}", String(i + 1))} value={e.mode} onChange={(ev) => change(i, { mode: ev.target.value })} className={champ + " flex-1"}>
              {!modes.some((m) => m.id === e.mode) && <option value={e.mode}>{modeDe(e.mode)?.nom ?? t("Mode supprimé")}</option>}
              {modes.map((m) => (
                <option key={m.id} value={m.id} className="bg-carte">{m.nom}</option>
              ))}
            </select>
            <select aria-label={t("Difficulté de l'étape {0}", String(i + 1))} value={e.difficulte} onChange={(ev) => change(i, { difficulte: ev.target.value as Difficulte })} className={champ + " w-32!"}>
              {NIVEAUX.map((n) => (
                <option key={n.id} value={n.id} className="bg-carte">{n.nom}</option>
              ))}
            </select>
            <select aria-label={t("Durée de l'étape {0}", String(i + 1))} value={e.secondes} onChange={(ev) => change(i, { secondes: Number(ev.target.value) })} className={champ + " w-24!"}>
              {[...new Set([30, 45, 60, 90, 120, 180, e.secondes])].sort((a, b) => a - b).map((s) => (
                <option key={s} value={s} className="bg-carte">{dureeCourte(s)}</option>
              ))}
            </select>
            <IconButton icon={ArrowUp} label={t("Monter l'étape {0}", String(i + 1))} onClick={() => i > 0 && deplace(i, -1)} className={i === 0 ? "invisible" : ""} />
            <IconButton icon={ArrowDown} label={t("Descendre l'étape {0}", String(i + 1))} onClick={() => i < p.etapes.length - 1 && deplace(i, 1)} className={i === p.etapes.length - 1 ? "invisible" : ""} />
            <IconButton icon={X} label={t("Retirer l'étape {0}", String(i + 1))} onClick={() => setP({ ...p, etapes: p.etapes.filter((_, j) => j !== i) })} />
          </li>
        ))}
      </ol>
      <div className="flex flex-wrap items-center justify-between gap-3">
        <PillButton disabled={p.etapes.length >= 30} onClick={() => setP({ ...p, etapes: [...p.etapes, { mode: modes[0]!.id, difficulte: "moyen", secondes: 60 }] })}>
          <Plus className="size-3.5" aria-hidden="true" />
          {t("Ajouter une étape")}
        </PillButton>
        <div className="flex gap-2">
          <PillButton onClick={onClose}>{t("Annuler")}</PillButton>
          <PillButton tone="accent" disabled={!nom || p.etapes.length === 0} className="disabled:opacity-50" onClick={() => { donnees.playlist({ ...p, nom }); onClose(); }}>{t("Enregistrer")}</PillButton>
        </div>
      </div>
    </div>
  );
}

export function Playlists() {
  const { playlists: persos, packs, suivis, modes } = useDonnees();
  const { notify } = useAppState();
  const [edite, setEdite] = useState<Playlist | null>(null);
  const listes = useMemo(() => toutesLesPlaylists(persos, packs), [persos, packs]);
  const recents = useMemo(() => [...suivis].sort((a, b) => b.date - a.date).slice(0, 12), [suivis]);

  const exporte = (p: Playlist) => {
    const joints = modes.filter((m) => p.etapes.some((e) => e.mode === m.id));
    void enregistre(`${nomFichier(p.nom)}.onyxlist.json`, fichierPlaylist(p, joints)).then((m) => m && notify(m));
  };

  return (
    <div className="flex flex-col gap-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <p className="text-sm text-doux">{t("Les modes s'enchaînent seuls. Le bilan s'affiche entre deux étapes.")}</p>
        <PillButton tone="accent" onClick={() => setEdite({ id: nouvelId("liste"), nom: "", description: "", etapes: [] })}>
          <Plus className="size-3.5" aria-hidden="true" />
          {t("Nouvelle playlist")}
        </PillButton>
      </div>
      <div className="grid gap-4 @3xl:grid-cols-2 @6xl:grid-cols-3">
        {listes.map((p) => {
          const aMoi = persos.some((x) => x.id === p.id);
          const finies = suivis.filter((s) => s.playlistId === p.id && s.etapes >= p.etapes.length).length;
          return (
            <Bloc key={p.id}>
              <div className="flex items-start justify-between gap-3">
                <div className="min-w-0">
                  <h2 className="text-base font-semibold text-balance">{p.nom}</h2>
                  <p className="mt-1 min-h-8 text-xs text-pretty text-doux">{p.description || t("{0} étapes, {1}", String(p.etapes.length), minutes(total(p)))}</p>
                </div>
                {aMoi && (
                  <div className="flex shrink-0">
                    <IconButton icon={Pencil} label={t("Modifier {0}", p.nom)} onClick={() => setEdite(p)} className="bg-transparent" />
                    <Supprime nom={p.nom} surConfirme={() => donnees.otePlaylist(p.id)} />
                  </div>
                )}
              </div>
              <ol className="flex flex-1 flex-col gap-1.5 text-sm">
                {p.etapes.slice(0, 7).map((e, i) => (
                  <li key={i} className="flex items-baseline justify-between gap-3">
                    <span className="truncate" title={nomDifficulte(e.difficulte)}>{modeDe(e.mode)?.nom ?? t("Mode supprimé")}</span>
                    <span className="shrink-0 font-mono text-xs text-doux tabular-nums">{dureeCourte(e.secondes)}</span>
                  </li>
                ))}
                {p.etapes.length > 7 && <li className="text-xs text-doux">{t("et {0} autres", String(p.etapes.length - 7))}</li>}
              </ol>
              <div className="flex items-center gap-2">
                <SplitAction size="sm" label={t("Lancer")} icon={Play} onClick={() => !lanceSuite(p) && notify(t("Aucun mode de cette playlist n'existe encore."))} className="min-w-36" />
                <span className="flex-1 text-right text-xs text-doux">{finies > 0 && t("Finie {0} fois", String(finies))}</span>
                <IconButton icon={Copy} label={t("Dupliquer {0}", p.nom)} onClick={() => setEdite({ ...p, id: nouvelId("liste"), nom: t("{0} (copie)", p.nom).slice(0, 60) })} />
                <IconButton icon={Download} label={t("Exporter {0}", p.nom)} onClick={() => exporte(p)} />
              </div>
            </Bloc>
          );
        })}
      </div>

      <Bloc titre={t("Dernières séances")}>
        {recents.length === 0 ? (
          <p className="text-sm text-doux">{t("Aucune playlist jouée. La première s'inscrira ici.")}</p>
        ) : (
          <ul className="divide-y divide-texte/[0.07] text-sm">
            {recents.map((s) => {
              const p = s.playlistId === "benchmark" ? null : listes.find((x) => x.id === s.playlistId);
              const nom = s.playlistId === "benchmark" ? t("Benchmark ONYX 6 min") : (p?.nom ?? t("Playlist supprimée"));
              return (
                <li key={s.id} className="flex items-center justify-between gap-4 py-2.5">
                  <span className="truncate">{nom}</span>
                  <span className="flex shrink-0 gap-6 font-mono text-xs text-doux tabular-nums">
                    <span>{t("{0} étapes finies", String(s.etapes))}</span>
                    <span>{minutes(s.secondes)}</span>
                    <span>{date(s.date)}</span>
                  </span>
                </li>
              );
            })}
          </ul>
        )}
      </Bloc>
      <Dialog open={edite !== null} onClose={() => setEdite(null)} label={t("Playlist")} className="w-[52rem] max-w-[94vw]">
        {edite && <Editeur key={edite.id} depart={edite} onClose={() => setEdite(null)} />}
      </Dialog>
    </div>
  );
}
