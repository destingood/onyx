import { ChevronDown, Download, Play } from "lucide-react";
import { useMemo, useState } from "react";
import { Area, AreaChart, PolarAngleAxis, PolarGrid, PolarRadiusAxis, Radar, RadarChart, ResponsiveContainer, Tooltip, YAxis } from "recharts";
import { AXES, noteSur100, notesAxes, rangDe } from "@/aim/analyse";
import { donnees, useDonnees } from "@/aim/base";
import { routineDuJour } from "@/aim/routine";
import type { Partie } from "@/aim/types";
import { lanceSuite, modeDe, paliersDe } from "@/aim/useAim";
import { Choice } from "@/components/ui/Choice";
import { IconButton } from "@/components/ui/IconButton";
import { SplitAction } from "@/components/ui/SplitAction";
import { nomCategorie, nomDifficulte } from "@/data/modesVisee";
import { BENCHMARK } from "@/data/packsVisee";
import { useAppState } from "@/hooks/useAppState";
import { cn } from "@/lib/cn";
import { t } from "@/lib/langue";
import { Bloc, champ } from "./Bloc";
import { Carte } from "./Carte";
import { Courbe } from "./Courbe";
import { Rang } from "./Rang";
import { fichierPartie } from "./Resultats";
import { Supprime } from "./Supprime";
import { date, dureeCourte, minutes, ms, nombre, phraseDefaut, pourcent } from "./textes";

const PERIODES = [{ id: "7", label: t("7 jours") }, { id: "30", label: t("30 jours") }, { id: "365", label: t("1 an") }];
const note = (p: Partie): number | null => {
  const paliers = paliersDe(p.modeId, p.difficulte);
  return paliers ? Math.round(noteSur100(p.score, p.secondes, paliers)) : null;
};

function LigneRun({ p }: { p: Partie }) {
  const [ouvert, setOuvert] = useState(false);
  const { notify } = useAppState();
  const paliers = paliersDe(p.modeId, p.difficulte);
  const maintenu = modeDe(p.modeId)?.tir === "maintenu";
  return (
    <>
      <tr className="border-t border-texte/[0.07]">
        <td className="py-2.5 pr-3">
          <button type="button" aria-expanded={ouvert} onClick={() => setOuvert(!ouvert)} className="flex items-center gap-2 text-left font-medium hover:text-accent">
            <ChevronDown className={cn("size-4 shrink-0 text-doux transition-transform", ouvert && "rotate-180")} aria-hidden="true" />
            {p.modeNom}
          </button>
        </td>
        <td className="pr-3 text-doux">{nomDifficulte(p.difficulte)} · {p.complete ? dureeCourte(p.duree) : t("arrêtée")}</td>
        <td className="pr-3 text-right font-mono tabular-nums">{nombre(p.score)}</td>
        <td className="pr-3 text-right font-mono tabular-nums">{pourcent(p.precision)}</td>
        <td className="pr-3 pl-5">{p.complete && paliers ? <Rang rang={rangDe(p.score, p.secondes, paliers)} /> : <span className="text-discret">–</span>}</td>
        <td className="text-right font-mono text-xs text-doux tabular-nums">{date(p.date)}</td>
      </tr>
      {ouvert && (
        <tr>
          <td colSpan={6} className="pb-5">
            <div className="grid items-start gap-5 rounded-xl bg-tuile p-4 @3xl:grid-cols-[16rem_1fr]">
              <Carte impacts={p.impacts} />
              <div className="flex min-w-0 flex-col gap-4">
                <p className="text-sm font-medium text-pretty">{phraseDefaut(p, maintenu)}</p>
                <dl className="grid grid-cols-2 gap-3 text-sm @2xl:grid-cols-4">
                  {[[t("Temps pour abattre"), ms(p.ttk)], [t("Réaction"), ms(p.reaction)], [t("Meilleure série"), nombre(p.serie)], [t("Réglage joué"), `${p.jeu}, ${p.cm.toFixed(1)} cm`]].map(([n, v]) => (
                    <div key={n}>
                      <dt className="text-xs text-doux">{n}</dt>
                      <dd className="mt-0.5 font-mono tabular-nums">{v}</dd>
                    </div>
                  ))}
                </dl>
                <Courbe rythme={p.rythme} maintenu={maintenu} />
                <IconButton icon={Download} label={t("Exporter cette partie")} onClick={() => void fichierPartie(p).then((m) => m && notify(m))} className="self-end" />
              </div>
            </div>
          </td>
        </tr>
      )}
    </>
  );
}

export function Stats() {
  const parties = useDonnees((s) => s.parties);
  const [modeId, setModeId] = useState("");
  const [jours, setJours] = useState("30");
  const [mesure, setMesure] = useState("note");
  const [nombreVu, setNombreVu] = useState(12);
  const maintenant = Date.now();
  const notes = useMemo(() => notesAxes(parties, paliersDe, Date.now(), Number(jours)), [parties, jours]);
  const routine = useMemo(() => routineDuJour(parties, Date.now()), [parties]);
  const choix = parties.filter((p) => p.date >= maintenant - Number(jours) * 86_400_000 && (!modeId || p.modeId === modeId)).sort((a, b) => b.date - a.date);
  const points = choix
    .filter((p) => p.complete)
    .map((p) => ({ v: mesure === "note" ? note(p) : Math.round(p.precision), quand: date(p.date), nom: p.modeNom }))
    .filter((p) => p.v !== null)
    .reverse();
  const joues = [...new Map(parties.map((p) => [p.modeId, p.modeNom])).entries()].sort((a, b) => a[1].localeCompare(b[1]));
  const axes = AXES.map((a) => ({ axe: nomCategorie(a), v: notes[a] ?? 0 }));
  const mesures = AXES.filter((a) => notes[a] !== null).length;
  const chiffres = [
    [t("Parties"), nombre(choix.length)],
    [t("Temps joué"), minutes(choix.reduce((s, p) => s + p.secondes, 0))],
    [t("Précision moyenne"), choix.length ? pourcent(choix.reduce((s, p) => s + p.precision, 0) / choix.length) : "–"],
  ];

  return (
    <div className="flex flex-col gap-4">
      <div className="flex flex-wrap items-center gap-3">
        <Choice label={t("Période")} value={jours} onChange={setJours} options={PERIODES} />
        <select value={modeId} onChange={(e) => setModeId(e.target.value)} aria-label={t("Mode")} className={champ + " h-8! w-60! rounded-full! text-xs!"}>
          <option value="" className="bg-carte">{t("Tous les modes")}</option>
          {joues.map(([id, nom]) => (
            <option key={id} value={id} className="bg-carte">{nom}</option>
          ))}
        </select>
      </div>

      <div className="grid gap-4 @4xl:grid-cols-[1fr_1.35fr]">
        <Bloc titre={t("Profil de visée")}>
          <div className="h-80 min-w-0" role="img" aria-label={AXES.map((a) => `${nomCategorie(a)} : ${notes[a] ?? "–"}`).join(", ")}>
            <ResponsiveContainer width="100%" height="100%">
              <RadarChart data={axes} outerRadius="72%">
                <PolarGrid stroke="var(--color-trait)" />
                <PolarAngleAxis dataKey="axe" tick={{ fill: "var(--color-doux)", fontSize: 11 }} />
                <PolarRadiusAxis domain={[0, 100]} tick={false} axisLine={false} />
                <Radar dataKey="v" stroke="var(--color-accent)" strokeWidth={2} fill="var(--color-accent)" fillOpacity={0.16} isAnimationActive={false} />
              </RadarChart>
            </ResponsiveContainer>
          </div>
          <p className="text-xs text-pretty text-doux">
            {mesures < 6 ? t("{0} axes mesurés sur 6. Un axe jamais joué reste au centre : il n'est pas mauvais, il est inconnu.", String(mesures)) : t("Ta meilleure partie de chaque mode, comparée aux paliers. 100 = rang Onyx.")}
          </p>
        </Bloc>
        <div className="flex min-w-0 flex-col gap-4">
          <Bloc titre={t("À travailler ensuite")}>
            <p className="text-sm text-pretty text-doux">
              {routine
                ? t("Ton axe le plus faible : {0}. « {1} » le travaille.", nomCategorie(routine.axe), routine.playlist.nom)
                : t("Il faut au moins deux axes joués pour comparer. Le benchmark mesure les six d'un coup.")}
            </p>
            <div className="flex flex-wrap gap-3">
              {routine && <SplitAction size="sm" label={routine.playlist.nom} icon={Play} onClick={() => lanceSuite(routine.playlist)} />}
              <SplitAction size="sm" tone={routine ? "veille" : "accent"} label={BENCHMARK.nom} icon={Play} onClick={() => lanceSuite(BENCHMARK)} />
            </div>
          </Bloc>
          <Bloc titre={t("Progression")} className="flex-1" aside={<Choice label={t("Mesure")} value={mesure} onChange={setMesure} options={[{ id: "note", label: t("Note sur 100") }, { id: "precision", label: t("Précision") }]} />}>
            {points.length > 1 ? (
              <div className="h-44 min-w-0" role="img" aria-label={t("Progression, partie après partie")}>
                <ResponsiveContainer width="100%" height="100%">
                  <AreaChart data={points} margin={{ top: 6, right: 4, bottom: 2, left: 0 }}>
                    <YAxis domain={[0, 100]} width={30} tick={{ fill: "var(--color-discret)", fontSize: 11 }} axisLine={false} tickLine={false} />
                    <Tooltip
                      cursor={{ stroke: "var(--color-trait)" }}
                      content={({ active, payload }) => {
                        const p = payload?.[0]?.payload as (typeof points)[number] | undefined;
                        return active && p ? (
                          <div className="rounded-lg border border-texte/10 bg-tuile px-3 py-2 text-xs">
                            <p className="font-mono text-sm font-semibold">{p.v}</p>
                            <p className="text-doux">{p.nom}, {p.quand}</p>
                          </div>
                        ) : null;
                      }}
                    />
                    <Area dataKey="v" type="monotone" stroke="var(--color-accent)" strokeWidth={2} fill="var(--color-accent)" fillOpacity={0.12} isAnimationActive={false} dot={points.length < 30 ? { r: 2.5, fill: "var(--color-accent)", strokeWidth: 0 } : false} />
                  </AreaChart>
                </ResponsiveContainer>
              </div>
            ) : (
              <p className="text-sm text-doux">{t("La courbe apparaît à partir de deux parties terminées.")}</p>
            )}
            <dl className="grid grid-cols-3 gap-4">
              {chiffres.map(([n, v]) => (
                <div key={n}>
                  <dt className="text-xs text-doux">{n}</dt>
                  <dd className="mt-0.5 font-mono text-lg font-semibold tabular-nums">{v}</dd>
                </div>
              ))}
            </dl>
          </Bloc>
        </div>
      </div>

      <Bloc titre={t("Dernières parties")} aside={parties.length > 0 && <Supprime nom={t("tout l'historique")} surConfirme={() => donnees.videHistorique()} />}>
        {choix.length === 0 ? (
          <p className="text-sm text-doux">{t("Aucune partie sur cette période.")}</p>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full min-w-[44rem] text-sm">
              <thead>
                <tr className="text-left text-xs text-doux">
                  <th className="pb-2 font-medium">{t("Mode")}</th>
                  <th className="pb-2 font-medium">{t("Réglage")}</th>
                  <th className="pr-3 pb-2 text-right font-medium">{t("Score")}</th>
                  <th className="pr-3 pb-2 text-right font-medium">{t("Précision")}</th>
                  <th className="pb-2 pl-5 font-medium">{t("Rang")}</th>
                  <th className="pb-2 text-right font-medium">{t("Date")}</th>
                </tr>
              </thead>
              <tbody>{choix.slice(0, nombreVu).map((p) => <LigneRun key={p.id} p={p} />)}</tbody>
            </table>
            {choix.length > nombreVu && (
              <button type="button" onClick={() => setNombreVu(nombreVu + 30)} className="mt-3 text-sm font-medium text-accent">{t("Afficher la suite")}</button>
            )}
          </div>
        )}
      </Bloc>
    </div>
  );
}
