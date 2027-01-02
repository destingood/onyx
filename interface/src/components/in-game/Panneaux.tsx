import type { ReactNode } from "react";
import { Choice } from "@/components/ui/Choice";
import { PillButton } from "@/components/ui/PillButton";
import { Slider } from "@/components/ui/Slider";
import { Switch } from "@/components/ui/Switch";
import type { PageEnJeu } from "@/data/pages";
import type { Regle } from "@/hooks/useEnJeu";
import { cn } from "@/lib/cn";
import { APERCU_NEUTRE, type Apercu } from "@/lib/filtre";
import { t } from "@/lib/langue";
import type { ProfilSon } from "@/lib/sonArene";
import { BORNES, ecrisViseur, lisViseur, type Viseur } from "@/lib/viseur";
import { ViseurApercu } from "./ViseurApercu";

const indices = (noms: string[]) => noms.map((n, i) => ({ id: String(i), label: n.replace(/ \(.*\)$/, "") }));

function Groupe({ titre, children }: { titre: string; children: ReactNode }) {
  return (
    <div>
      <p className="mb-2 text-xs text-doux">{titre}</p>
      {children}
    </div>
  );
}

function Ligne({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="flex items-center justify-between gap-3 text-[0.8125rem]">
      <span>{label}</span>
      {children}
    </div>
  );
}

const TEINTES = ["#00E676", "#FFFFFF", "#00E5FF", "#FFE94A", "#FF2BD6", "#FF3B30"];
const formes = () => [t("Croix"), t("Croix et point"), t("Point"), t("Cercle"), t("Cercle et point")].map((label, i) => ({ id: String(i), label }));

export function PanneauViseur({ page, regle }: { page: PageEnJeu; regle: Regle }) {
  const v = lisViseur(page.viseur);
  const pose = (code: string) => regle("viseur", code, { viseur: code });
  const change = (p: Partial<Viseur>) => pose(ecrisViseur({ ...v, ...p }));
  const regles: { cle: keyof typeof BORNES; label: string; unite: string }[] = [
    { cle: "taille", label: t("Taille"), unite: "px" },
    { cle: "epaisseur", label: t("Épaisseur"), unite: "px" },
    { cle: "ecart", label: t("Écart"), unite: "px" },
    { cle: "point", label: t("Point central"), unite: "px" },
    { cle: "opacite", label: t("Opacité"), unite: "%" },
  ];
  return (
    <>
      <div className="grid grid-cols-3 gap-2">
        {page.modeles.map((m) => (
          <button
            key={m.nom}
            type="button"
            aria-pressed={m.code === page.viseur}
            onClick={() => pose(m.code)}
            className={cn("overflow-hidden rounded-xl bg-tuile pb-2 text-center transition-colors", m.code === page.viseur ? "outline-2 -outline-offset-2 outline-accent" : "hover:bg-accent/12")}
          >
            <span className="relative block h-14 overflow-hidden">
              <ViseurApercu viseur={lisViseur(m.code)} className="absolute top-1/2 left-1/2 -translate-1/2" />
            </span>
            <span className="block px-1 text-[0.6875rem] leading-tight text-doux">{m.nom}</span>
          </button>
        ))}
      </div>
      <Groupe titre={t("Forme")}>
        <Choice label={t("Forme")} options={formes()} value={String(v.forme)} onChange={(id) => change({ forme: Number(id) })} />
      </Groupe>
      <Groupe titre={t("Couleur")}>
        <div className="flex flex-wrap items-center gap-2">
          {TEINTES.map((c) => (
            <button
              key={c}
              type="button"
              aria-label={c}
              aria-pressed={v.couleur.toUpperCase() === c}
              onClick={() => change({ couleur: c })}
              className={cn("size-7 rounded-full border border-black/40", v.couleur.toUpperCase() === c && "outline-2 outline-offset-2 outline-accent")}
              style={{ background: c }}
            />
          ))}
          <input type="color" aria-label={t("Autre couleur")} value={v.couleur.toLowerCase()} onChange={(e) => change({ couleur: e.target.value })} className="h-7 w-10 cursor-pointer rounded-lg border border-texte/10 bg-tuile p-0.5" />
        </div>
      </Groupe>
      {regles.map(({ cle, label, unite }) => (
        <Slider key={cle} label={label} min={BORNES[cle][0]} max={BORNES[cle][1]} value={v[cle]} text={`${v[cle]} ${unite}`} onChange={(n) => change({ [cle]: n })} />
      ))}
      <Ligne label={t("Contour noir")}>
        <Switch checked={v.lisere} onChange={(lisere) => change({ lisere })} label={t("Contour noir")} />
      </Ligne>
    </>
  );
}

export function PanneauCompteur({ page, regle }: { page: PageEnJeu; regle: Regle }) {
  const c = page.compteur;
  const change = (p: Partial<PageEnJeu["compteur"]>) => {
    const n = { ...c, ...p };
    // L'ordre de la liste d'ONYX, pas celui des clics.
    n.lignes = page.mesures.map((m) => m.id).filter((id) => n.lignes.includes(id));
    regle("compteur", [n.position, n.taille, n.couleur, n.style, n.lignes.join(",")].join(";"), { compteur: n });
  };
  const choix = [
    { cle: "position", label: t("Position"), noms: page.positions },
    { cle: "style", label: t("Style"), noms: page.styles },
    { cle: "taille", label: t("Taille"), noms: page.tailles },
    { cle: "couleur", label: t("Couleur"), noms: page.couleurs },
  ] as const;
  return (
    <>
      {choix.map(({ cle, label, noms }) => (
        <Groupe key={cle} titre={label}>
          <Choice label={label} options={indices(noms)} value={String(c[cle])} onChange={(id) => change({ [cle]: Number(id) })} />
        </Groupe>
      ))}
      <Groupe titre={t("Mesures affichées")}>
        <ul className="flex flex-col gap-1">
          {page.mesures.map((m) => (
            <li key={m.id}>
              <label className="flex cursor-pointer items-center gap-2.5 rounded-lg px-1 py-1 text-[0.8125rem] hover:bg-tuile">
                <input
                  type="checkbox"
                  checked={c.lignes.includes(m.id)}
                  onChange={(e) => change({ lignes: e.target.checked ? [...c.lignes, m.id] : c.lignes.filter((x) => x !== m.id) })}
                  className="size-4 accent-accent"
                />
                {m.nom}
              </label>
            </li>
          ))}
        </ul>
      </Groupe>
    </>
  );
}

interface FiltreProps {
  page: PageEnJeu;
  regle: Regle;
  apercu: Apercu;
  setApercu: (a: Apercu) => void;
  compare: boolean;
  setCompare: (v: boolean) => void;
  /** Le filtre corrige déjà tout l'écran : l'arène ne le rejoue pas par-dessus. */
  reel: boolean;
}

export function PanneauFiltre({ page, regle, apercu, setApercu, compare, setCompare, reel }: FiltreProps) {
  const f = page.filtre;
  const change = (p: Partial<PageEnJeu["filtre"]>) => {
    const n = { ...f, ...p };
    regle("filtre", [n.index, n.intensite, n.vif ? 1 : 0].join(";"), { filtre: n });
  };
  const visions: { id: Apercu["daltonisme"]; label: string }[] = [
    { id: "aucun", label: t("Aucune") },
    { id: "protanopie", label: t("Protanopie") },
    { id: "deuteranopie", label: t("Deutéranopie") },
    { id: "tritanopie", label: t("Tritanopie") },
  ];
  return (
    <>
      <PillButton tone={compare ? "accent" : "neutre"} aria-pressed={compare} onClick={() => setCompare(!compare)} className="self-start">
        {t("Comparer avant et après")}
      </PillButton>
      {reel && <p className="rounded-xl bg-tuile p-3 text-xs leading-relaxed text-doux">{t("Le filtre est allumé : il corrige déjà tout ton écran, arène comprise. Éteins-le pour comparer avant et après.")}</p>}
      <Choice label={t("Filtre")} options={page.filtres.map((x) => ({ id: String(x.id), label: x.nom }))} value={String(f.index)} onChange={(id) => change({ index: Number(id) })} />
      <Slider label={t("Intensité")} min={0} max={100} value={f.intensite} text={`${f.intensite} %`} onChange={(intensite) => change({ intensite })} />
      <Ligne label={t("Contraste renforcé")}>
        <Switch checked={f.vif} onChange={(vif) => change({ vif })} label={t("Contraste renforcé")} />
      </Ligne>
      <div className="flex flex-col gap-4 border-t border-trait pt-4">
        <div>
          <p className="text-sm font-semibold">{t("Dans l'arène seulement")}</p>
          <p className="mt-1 text-xs leading-relaxed text-doux">
            {t("ONYX ne peut pas appliquer ces trois réglages à un jeu. Pour le daltonisme sur tout l'écran : Paramètres Windows, Accessibilité, Filtres de couleur.")}
          </p>
        </div>
        <Slider label={t("Vibrance")} min={0} max={100} value={apercu.vibrance} text={`${apercu.vibrance} %`} onChange={(vibrance) => setApercu({ ...apercu, vibrance })} />
        <Slider label={t("Netteté")} min={0} max={100} value={apercu.nettete} text={`${apercu.nettete} %`} onChange={(nettete) => setApercu({ ...apercu, nettete })} />
        <Groupe titre={t("Correction du daltonisme")}>
          <Choice label={t("Correction du daltonisme")} options={visions} value={apercu.daltonisme} onChange={(id) => setApercu({ ...apercu, daltonisme: id as Apercu["daltonisme"] })} />
        </Groupe>
        <PillButton className="self-start" onClick={() => setApercu(APERCU_NEUTRE)}>
          {t("Remettre à zéro")}
        </PillButton>
      </div>
    </>
  );
}

export function PanneauSon({ profil, setProfil, boost, setBoost }: { profil: ProfilSon; setProfil: (p: ProfilSon) => void; boost: number; setBoost: (b: number) => void }) {
  const profils: { id: ProfilSon; label: string }[] = [
    { id: "neutre", label: t("Neutre") },
    { id: "pas", label: t("Bruits de pas") },
    { id: "nuit", label: t("Nuit") },
  ];
  return (
    <>
      <p className="text-xs leading-relaxed text-doux">{t("Ces sons n'existent que dans l'arène. ONYX ne modifie pas le son de tes jeux : un égaliseur se règle dans le logiciel de ton casque.")}</p>
      <Choice label={t("Profil sonore")} options={profils} value={profil} onChange={(id) => setProfil(id as ProfilSon)} />
      <Slider label={t("Boost des aigus")} min={0} max={12} value={boost} text={`+${boost} dB`} onChange={setBoost} />
      <p className="text-xs leading-relaxed text-doux">{t("Les bords de l'arène s'allument du côté d'où viennent les pas.")}</p>
    </>
  );
}
