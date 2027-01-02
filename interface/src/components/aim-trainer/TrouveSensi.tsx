import { Check, Play, Undo2 } from "lucide-react";
import { useEffect, useMemo, useRef, useState } from "react";
import { create } from "zustand";
import type { AimEngine } from "@/aim/AimEngine";
import { cmPar360, convertit, EQUIVALENCES, eDpi, jeuDe, type Profil } from "@/aim/balistique";
import { candidats, choisis, compare, type Cote, debutPsa, type EtatPsa, finiePsa, MANCHES_PSA, type MesurePsa, reviens } from "@/aim/psa";
import { regle } from "@/aim/simulation";
import type { Resultat } from "@/aim/types";
import { modeDe, useAim } from "@/aim/useAim";
import { Choice } from "@/components/ui/Choice";
import { PillButton } from "@/components/ui/PillButton";
import { SplitAction } from "@/components/ui/SplitAction";
import { useAppState } from "@/hooks/useAppState";
import { cn } from "@/lib/cn";
import { t } from "@/lib/langue";
import { Arene } from "./Arene";
import { Bloc } from "./Bloc";
import { ChampsProfil, Mesures } from "./ProfilJeu";
import { date, nombre, pourcent } from "./textes";

interface Seance {
  etat: EtatPsa;
  /** Profil du départ : en changer pendant la séance fausserait les comparaisons. */
  profil: Profil;
  condense: boolean;
}
/** Gardé hors du composant : changer d'onglet au milieu des sept manches ne perd rien. */
const useSeance = create<{ seance: Seance | null }>(() => ({ seance: null }));

interface Etape {
  cote: Cote;
  tir: boolean;
}
const COTES: Record<Cote, string> = { basse: t("Sensi basse"), haute: t("Sensi haute") };
/** Mesure absente (mode condensé) : la même des deux côtés, elle ne pèse pas dans la comparaison. */
const NEUTRE: MesurePsa = { precision: 50, suivi: 50, depassement: null };

/** L'ordre change à chaque manche : sinon l'échauffement avantagerait toujours le second essai. */
function etapesDe(manche: number, condense: boolean): Etape[] {
  const cotes: Cote[] = manche % 2 ? ["haute", "basse"] : ["basse", "haute"];
  return cotes.flatMap((cote) => (condense ? [{ cote, tir: manche % 2 === 0 }] : [{ cote, tir: true }, { cote, tir: false }]));
}

function Comparaison({ mesures, sens, condense, tir, surChoix }: { mesures: Record<Cote, MesurePsa>; sens: Record<Cote, number>; condense: boolean; tir: boolean; surChoix: (c: Cote) => void }) {
  const avis = compare(mesures.basse, mesures.haute);
  const lignes: [string, (m: MesurePsa) => string][] = [
    ...(!condense || tir ? ([[t("Précision des tirs"), (m) => pourcent(m.precision)], [t("Gestes trop longs"), (m) => pourcent(m.depassement)]] as [string, (m: MesurePsa) => string][]) : []),
    ...(!condense || !tir ? ([[t("Temps sur la cible"), (m) => pourcent(m.suivi)]] as [string, (m: MesurePsa) => string][]) : []),
  ];
  return (
    <div className="grid w-full max-w-3xl grid-cols-2 gap-4">
      {(["basse", "haute"] as const).map((c) => {
        const mieux = !avis.serre && avis.meilleur === c;
        return (
          <div key={c} className={cn("flex flex-col gap-4 rounded-2xl border bg-carte p-6", mieux ? "border-accent/50" : "border-texte/10")}>
            <div className="flex items-start justify-between gap-3">
              <div>
                <h3 className="text-base font-semibold">{COTES[c]}</h3>
                <p className="mt-0.5 font-mono text-sm text-doux tabular-nums">{nombre(sens[c], 3)}</p>
              </div>
              {mieux && <span className="rounded-full bg-accent/12 px-3 py-1 text-xs font-semibold text-accent">{t("Mieux mesurée")}</span>}
            </div>
            <dl className="flex flex-col gap-2">
              {lignes.map(([nom, lis]) => (
                <div key={nom} className="flex items-baseline justify-between gap-4 text-sm">
                  <dt className="text-doux">{nom}</dt>
                  <dd className="font-mono font-semibold tabular-nums">{lis(mesures[c])}</dd>
                </div>
              ))}
            </dl>
            <PillButton tone={mieux ? "accent" : "neutre"} className="h-11 text-sm" onClick={() => surChoix(c)}>{c === "basse" ? t("Garder la basse") : t("Garder la haute")}</PillButton>
          </div>
        );
      })}
    </div>
  );
}

/** Une manche après l'autre, dans la même arène. */
function Manches({ seance, surQuitte }: { seance: Seance; surQuitte: () => void }) {
  const { etat, profil, condense } = seance;
  const manche = etat.choix.length;
  const sens = useMemo(() => candidats(etat), [etat]);
  const etapes = useMemo(() => etapesDe(manche, condense), [manche, condense]);
  const [rang, setRang] = useState(0);
  const [attente, setAttente] = useState(false);
  const [mesures, setMesures] = useState<Record<Cote, MesurePsa>>({ basse: NEUTRE, haute: NEUTRE });
  const moteur = useRef<AimEngine | null>(null);

  const etape = etapes[Math.min(rang, etapes.length - 1)]!;
  // « passage » change à chaque essai : le moteur recharge même quand le mode reste le même.
  const passage = `${manche}:${Math.min(rang, etapes.length - 1)}`;
  const mode = useMemo(() => {
    void passage;
    return regle(modeDe(etape.tir ? "grille-3" : "suivi-fluide")!, "moyen", condense ? 10 : 18);
  }, [passage, etape.tir, condense]);
  const finie = rang >= etapes.length;

  const premier = useRef(true);
  useEffect(() => {
    if (premier.current) premier.current = false;
    else if (!finie && !attente) void moteur.current?.capture();
  }, [passage, finie, attente]);

  const fin = (r: Resultat, complete: boolean) => {
    if (!complete) return surQuitte();
    const c = etape.cote;
    setMesures((m) => ({ ...m, [c]: { ...m[c], ...(etape.tir ? { precision: r.precision, depassement: r.depasse } : { suivi: r.precision }) } }));
    setAttente(etapes[rang + 1] !== undefined && etapes[rang + 1]!.cote !== c);
    setRang(rang + 1);
  };
  const choix = (c: Cote) => {
    const suite = choisis(etat, c);
    setMesures({ basse: NEUTRE, haute: NEUTRE });
    setRang(0);
    setAttente(false);
    useSeance.setState({ seance: { ...seance, etat: suite } });
  };

  const couvert = (finie || attente) && (
    <div className="absolute inset-0 flex flex-col items-center justify-center gap-7 overflow-y-auto bg-fond/96 p-8" role="dialog" aria-label={t("Trouve ta sensi")}>
      <p className="text-sm text-doux">{t("Manche {0} sur {1}", String(manche + 1), String(MANCHES_PSA))}</p>
      {finie ? (
        <>
          <h2 className="font-display text-2xl font-extrabold text-balance">{t("Laquelle t'a paru la plus naturelle ?")}</h2>
          <Comparaison mesures={mesures} sens={sens} condense={condense} tir={etape.tir} surChoix={choix} />
          <p className="max-w-xl text-center text-sm text-pretty text-doux">
            {compare(mesures.basse, mesures.haute).serre ? t("Les deux essais se valent : suis ton ressenti.") : t("La mesure penche d'un côté, mais un essai est court : en cas de doute, suis ton ressenti.")}
          </p>
        </>
      ) : (
        <>
          <h2 className="font-display text-2xl font-extrabold">{COTES[etape.cote]}</h2>
          <SplitAction label={t("Lancer l'essai")} icon={Play} onClick={() => setAttente(false)} className="min-w-64" />
        </>
      )}
      <PillButton onClick={surQuitte}>{t("Mettre en pause et sortir")}</PillButton>
    </div>
  );

  return (
    <Arene
      mode={mode}
      profil={{ ...profil, sens: sens[etape.cote] }}
      moteurRef={moteur}
      titre={COTES[etape.cote]}
      detail={`${t("Manche {0} sur {1}", String(manche + 1), String(MANCHES_PSA))} · ${etape.tir ? t("tirs") : t("suivi")}`}
      surFin={fin}
      surQuitte={surQuitte}
      couvert={couvert || undefined}
    />
  );
}

function Bilan({ seance }: { seance: Seance }) {
  const { profil, etat } = seance;
  const { notify } = useAppState();
  const actuel = useAim((s) => s.profil);
  const jeu = jeuDe(profil.jeu);
  const cm = cmPar360(profil.dpi, etat.base, jeu.yaw);
  const sens = Number(etat.base.toFixed(Math.max(jeu.decimales, 2)));
  const applique = actuel.jeu === profil.jeu && actuel.dpi === profil.dpi && actuel.sens === sens;
  const ecart = (etat.base / etat.depart - 1) * 100;
  return (
    <div className="grid items-start gap-4 @4xl:grid-cols-[1fr_1.1fr]">
      <Bloc titre={t("Ta sensibilité")}>
        <div>
          <p className="font-mono text-6xl font-bold tracking-tight text-accent tabular-nums">{nombre(sens, Math.max(jeu.decimales, 2))}</p>
          <p className="mt-2 text-sm text-doux">{t("{0}, à {1} DPI", profil.jeu, String(profil.dpi))}</p>
        </div>
        <dl className="grid grid-cols-3 gap-px overflow-hidden rounded-xl bg-texte/[0.07]">
          {[["cm/360°", cm.toFixed(1)], ["eDPI", nombre(eDpi(profil.dpi, etat.base), 1)], [t("Écart au départ"), `${ecart > 0 ? "+" : ""}${nombre(ecart)} %`]].map(([n, v]) => (
            <div key={n} className="bg-tuile px-4 py-3">
              <dt className="text-xs text-doux">{n}</dt>
              <dd className="mt-0.5 font-mono text-base font-semibold tabular-nums">{v}</dd>
            </div>
          ))}
        </dl>
        <SplitAction
          label={applique ? t("Appliquée au profil ONYX") : t("Appliquer au profil ONYX")}
          icon={Check}
          onClick={() => {
            useAim.setState({ profil: { ...profil, sens }, psa: { date: Date.now(), jeu: profil.jeu, dpi: profil.dpi, sens } });
            notify(t("L'arène utilise ta nouvelle sensibilité. Recopie-la aussi dans ton jeu."));
          }}
        />
        <p className="text-xs text-pretty text-doux">{t("ONYX ne touche pas aux réglages de ton jeu : la valeur est à recopier dans ses options. Garde-la quelques jours avant de juger.")}</p>
        <div className="flex gap-2">
          <PillButton onClick={() => useSeance.setState({ seance: { ...seance, etat: reviens(etat) } })}><Undo2 className="size-3.5" aria-hidden="true" />{t("Refaire la dernière manche")}</PillButton>
          <PillButton onClick={() => useSeance.setState({ seance: null })}>{t("Nouvelle recherche")}</PillButton>
        </div>
      </Bloc>
      <Bloc titre={t("La même dans tes autres jeux")}>
        <table className="w-full text-sm">
          <thead>
            <tr className="text-left text-xs text-doux">
              <th className="pb-2 font-medium">{t("Jeu")}</th>
              <th className="pb-2 text-right font-medium">{t("Sensibilité")}</th>
            </tr>
          </thead>
          <tbody>
            {EQUIVALENCES.map((nom) => {
              const j = jeuDe(nom);
              return (
                <tr key={nom} className="border-t border-texte/[0.07]">
                  <td className="py-2.5">{nom}</td>
                  <td className="py-2.5 text-right font-mono font-semibold tabular-nums">{nombre(convertit(etat.base, jeu.yaw, j.yaw), j.decimales)}</td>
                </tr>
              );
            })}
          </tbody>
        </table>
        <p className="text-xs text-pretty text-doux">{t("Même distance de souris pour un tour complet, à {0} DPI et sans visée secondaire.", String(profil.dpi))}</p>
      </Bloc>
    </div>
  );
}

export function TrouveSensi() {
  const { profil, psa } = useAim();
  const seance = useSeance((s) => s.seance);
  const [duree, setDuree] = useState("complet");
  const [joue, setJoue] = useState(false);
  const finie = seance !== null && finiePsa(seance.etat);
  const commence = () => {
    if (!seance) useSeance.setState({ seance: { etat: debutPsa(profil.sens), profil, condense: duree === "condense" } });
    setJoue(true);
  };

  if (finie) return <Bilan seance={seance} />;
  return (
    <div className="grid items-start gap-4 @4xl:grid-cols-[1.1fr_1fr]">
      <Bloc titre={t("Ton point de départ")}>
        {seance ? (
          <p className="text-sm text-doux">{t("Recherche en cours : {0}, {1} DPI, départ à {2}.", seance.profil.jeu, String(seance.profil.dpi), nombre(seance.etat.depart, 3))}</p>
        ) : (
          <ChampsProfil profil={profil} change={(p) => useAim.setState({ profil: { ...profil, ...p } })} />
        )}
        <Mesures profil={seance?.profil ?? profil} />
      </Bloc>
      <Bloc titre={t("Sept duels")}>
        <p className="text-sm text-pretty text-doux">{t("À chaque manche, tu joues une sensi basse puis une haute, ou l'inverse. ONYX mesure les deux, tu gardes celle qui te va, et l'écart se resserre jusqu'à 5 %.")}</p>
        <ol className="flex gap-1.5" aria-label={t("Manches jouées")}>
          {Array.from({ length: MANCHES_PSA }, (_, i) => (
            <li key={i} className={cn("grid h-10 flex-1 place-items-center rounded-lg font-mono text-xs", i < (seance?.etat.choix.length ?? 0) ? "bg-accent/15 text-accent" : "bg-tuile text-discret")}>
              {seance?.etat.choix[i] ? (seance.etat.choix[i] === "basse" ? "−" : "+") : i + 1}
            </li>
          ))}
        </ol>
        {!seance && (
          <Choice label={t("Durée de la recherche")} value={duree} onChange={setDuree} options={[{ id: "complet", label: t("Complète, 36 s par sensi") }, { id: "condense", label: t("Condensée, 10 s par sensi") }]} />
        )}
        {!seance && duree === "condense" && <p className="text-xs text-pretty text-doux">{t("Environ 2 min 20 de tir au total. Chaque manche ne mesure que les tirs ou que le suivi : le résultat est moins sûr.")}</p>}
        <SplitAction label={seance ? t("Reprendre la manche {0}", String(seance.etat.choix.length + 1)) : t("Commencer")} icon={Play} onClick={commence} />
        {seance && (
          <div className="flex gap-2">
            {seance.etat.choix.length > 0 && <PillButton onClick={() => useSeance.setState({ seance: { ...seance, etat: reviens(seance.etat) } })}><Undo2 className="size-3.5" aria-hidden="true" />{t("Refaire la dernière manche")}</PillButton>}
            <PillButton onClick={() => useSeance.setState({ seance: null })}>{t("Abandonner")}</PillButton>
          </div>
        )}
        {psa && <p className="text-xs text-doux">{t("Dernière recherche : {0} sur {1}, le {2}.", nombre(psa.sens, 3), psa.jeu, date(psa.date))}</p>}
      </Bloc>
      {seance && joue && <Manches seance={seance} surQuitte={() => setJoue(false)} />}
    </div>
  );
}
