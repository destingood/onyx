import { Copy } from "lucide-react";
import { useState } from "react";
import { BentoCard } from "@/components/ui/BentoCard";
import { PillButton } from "@/components/ui/PillButton";
import type { PageEnJeu } from "@/data/pages";
import { useAppState } from "@/hooks/useAppState";
import { langue, t } from "@/lib/langue";

const CLE = "onyx-sensibilite";
const champ = "h-9 w-full rounded-lg border border-texte/10 bg-tuile px-3 text-sm text-texte";

interface Saisie {
  de: string;
  vers: string;
  dpi: string;
  sens: string;
}

function lis(): Saisie {
  try {
    return { de: "", vers: "", dpi: "800", sens: "1", ...JSON.parse(localStorage.getItem(CLE) ?? "{}") };
  } catch {
    return { de: "", vers: "", dpi: "800", sens: "1" };
  }
}

const nombre = (s: string) => Number(s.replace(",", "."));

/** Même calcul que src/Sensibilite.cs ; les degrés par jeu viennent d'ONYX. */
export function Sensibilite({ jeux }: { jeux: PageEnJeu["jeux"] }) {
  const { run, notify } = useAppState();
  const [s, setS] = useState(lis);
  const change = (p: Partial<Saisie>) => {
    const n = { ...s, ...p };
    setS(n);
    localStorage.setItem(CLE, JSON.stringify(n));
  };
  const de = jeux.find((j) => j.nom === s.de) ?? jeux[0]!;
  const vers = jeux.find((j) => j.nom === s.vers) ?? jeux[1] ?? de;
  const dpi = nombre(s.dpi);
  const sens = nombre(s.sens);
  const juste = dpi > 0 && sens > 0;
  const cm = (360 / (de.degres * sens) / dpi) * 2.54;
  const equivalent = ((sens * de.degres) / vers.degres).toFixed(vers.decimales);
  const copie = () =>
    navigator.clipboard.writeText(equivalent).then(
      () => notify(t("Copié : {0}", equivalent)),
      () => notify(t("Copie refusée par Windows. La valeur est {0}.", equivalent)),
    );
  const liste = (label: string, valeur: string, sur: (nom: string) => void) => (
    <label className="text-xs text-doux">
      {label}
      <select value={valeur} onChange={(e) => sur(e.target.value)} className={`${champ} mt-1.5`}>
        {jeux.map((j) => (
          <option key={j.nom}>{j.nom}</option>
        ))}
      </select>
    </label>
  );
  return (
    <BentoCard title={t("Sensibilité")} className="@4xl:col-span-5" aside={<PillButton onClick={() => run({ type: "host", cmd: "outil", nom: "sensibilite" })}>{t("Module complet")}</PillButton>}>
      <div className="grid grid-cols-2 gap-3">
        {liste(t("Ton jeu"), de.nom, (nom) => change({ de: nom }))}
        {liste(t("Autre jeu"), vers.nom, (nom) => change({ vers: nom }))}
        <label className="text-xs text-doux">
          {t("DPI de la souris")}
          <input inputMode="numeric" value={s.dpi} onChange={(e) => change({ dpi: e.target.value })} className={`${champ} mt-1.5 font-mono`} />
        </label>
        <label className="text-xs text-doux">
          {t("Sensibilité en jeu")}
          <input inputMode="decimal" value={s.sens} onChange={(e) => change({ sens: e.target.value })} className={`${champ} mt-1.5 font-mono`} />
        </label>
      </div>
      {juste ? (
        <dl className="mt-4 flex flex-wrap items-end gap-x-7 gap-y-3" aria-live="polite">
          <div>
            <dt className="text-xs text-doux">{t("Pour un tour complet")}</dt>
            <dd className="mt-1 font-mono text-2xl font-bold text-accent tabular-nums">{cm.toLocaleString(langue, { maximumFractionDigits: 1 })} cm</dd>
          </div>
          <div>
            <dt className="text-xs text-doux">eDPI</dt>
            <dd className="mt-1 font-mono text-lg font-semibold tabular-nums">{Math.round(dpi * sens)}</dd>
          </div>
          <div>
            <dt className="text-xs text-doux">{vers.nom}</dt>
            <dd className="mt-1 flex items-center gap-2 font-mono text-lg font-semibold tabular-nums">
              {equivalent}
              <button type="button" onClick={copie} aria-label={t("Copier la sensibilité")} className="grid size-7 place-items-center rounded-lg text-doux hover:bg-tuile hover:text-accent">
                <Copy className="size-4" aria-hidden="true" />
              </button>
            </dd>
          </div>
        </dl>
      ) : (
        <p className="mt-4 text-sm text-doux">{t("Entre un DPI et une sensibilité plus grands que zéro.")}</p>
      )}
    </BentoCard>
  );
}
