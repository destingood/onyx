import { Copy, Download, Save, Trash2 } from "lucide-react";
import { useState } from "react";
import { donnees, nouvelId, useDonnees } from "@/aim/base";
import { fichierViseur, nomFichier } from "@/aim/plugins";
import { ARENES, COULEURS_CIBLE } from "@/aim/themes";
import { themeActif, useAim } from "@/aim/useAim";
import { ViseurApercu } from "@/components/in-game/ViseurApercu";
import { Choice } from "@/components/ui/Choice";
import { IconButton } from "@/components/ui/IconButton";
import { PillButton } from "@/components/ui/PillButton";
import { Slider } from "@/components/ui/Slider";
import { Switch } from "@/components/ui/Switch";
import { useAppState } from "@/hooks/useAppState";
import { cn } from "@/lib/cn";
import { enregistre } from "@/lib/fichier";
import { t } from "@/lib/langue";
import { copie } from "@/lib/presse";
import { BORNES, ecrisViseur, lisViseur, type Viseur } from "@/lib/viseur";
import { Bloc, champ, Champ, Ligne, Teintes } from "./Bloc";

const vif = (v: Partial<Viseur>): Viseur => ({ forme: 0, couleur: "#00FF7F", taille: 6, epaisseur: 2, ecart: 3, point: 2, opacite: 100, lisere: true, ...v });
const MODELES: [string, Viseur][] = [
  [t("Croix courte"), vif({})],
  [t("Croix et point"), vif({ forme: 1, couleur: "#FFFFFF", taille: 5, ecart: 4 })],
  [t("Point seul"), vif({ forme: 2, couleur: "#00E5FF", point: 5 })],
  [t("Cercle"), vif({ forme: 4, couleur: "#F4FF3B", taille: 8, ecart: 4, point: 3 })],
  [t("Croix fine"), vif({ couleur: "#FF2E93", taille: 9, epaisseur: 1, ecart: 2, lisere: false })],
  [t("Croix large"), vif({ couleur: "#FFFFFF", taille: 14, epaisseur: 3, ecart: 7 })],
];
const COULEURS = [{ id: "#00FF7F", nom: t("Vert") }, { id: "#FFFFFF", nom: t("Blanc") }, ...COULEURS_CIBLE];
const CODE = /^ONYX-V1-[0-4]-[0-9A-Fa-f]{6}(-\d{1,3}){5}-[01]$/;

export function EditeurViseur() {
  const { viseur: v, reglages } = useAim();
  const { viseurs, packs } = useDonnees();
  const { notify } = useAppState();
  const [code, setCode] = useState("");
  const [fond, setFond] = useState("arene");
  const change = (p: Partial<Viseur>) => useAim.setState({ viseur: { ...v, ...p } });
  const theme = themeActif(reglages, packs);
  const fonds: Record<string, string> = { arene: theme.murs, clair: ARENES.argile.murs, blanc: "#E9E6DF" };
  const curseurs = [["taille", t("Taille"), "px"], ["epaisseur", t("Épaisseur"), "px"], ["ecart", t("Écart"), "px"], ["point", t("Point central"), "px"], ["opacite", t("Opacité"), "%"]] as const;

  const lis = () => {
    const c = code.trim();
    if (!CODE.test(c)) return notify(t("Ce n'est pas un code de viseur ONYX."));
    const lu = lisViseur(c);
    const borne = (cle: keyof typeof BORNES) => Math.min(BORNES[cle][1], Math.max(BORNES[cle][0], lu[cle]));
    useAim.setState({ viseur: { ...lu, taille: borne("taille"), epaisseur: borne("epaisseur"), ecart: borne("ecart"), point: borne("point"), opacite: borne("opacite") } });
    setCode("");
    notify(t("Viseur importé."));
  };
  const nom = t("Viseur {0}", String(viseurs.length + 1));

  return (
    <div className="grid items-start gap-4 @4xl:grid-cols-[1.25fr_1fr]">
      <div className="flex flex-col gap-4">
        <Bloc
          titre={t("Aperçu en direct")}
          aside={<Choice label={t("Fond de l'aperçu")} value={fond} onChange={setFond} options={[{ id: "arene", label: t("Arène") }, { id: "clair", label: t("Mur clair") }, { id: "blanc", label: t("Blanc") }]} />}
        >
          <div className="relative h-80 overflow-hidden rounded-xl" style={{ background: fonds[fond] }}>
            <span className="absolute top-1/2 left-[22%] size-12 -translate-y-1/2 rounded-full" style={{ background: reglages.couleur }} />
            <span className="absolute top-1/2 left-1/2 size-16 -translate-1/2 rounded-full" style={{ background: reglages.couleur }} />
            <ViseurApercu viseur={v} className="absolute top-1/2 left-1/2 -translate-1/2" />
            <ViseurApercu viseur={v} className="absolute top-1/2 left-[78%] -translate-1/2 scale-[2.4]" />
            <span className="absolute right-3 bottom-2.5 rounded-md bg-black/60 px-2 py-0.5 font-mono text-[0.6875rem] text-white">× 2,4</span>
          </div>
          <div className="grid grid-cols-3 gap-2 @2xl:grid-cols-6">
            {MODELES.map(([n, m]) => (
              <button key={n} type="button" aria-pressed={ecrisViseur(m) === ecrisViseur(v)} onClick={() => useAim.setState({ viseur: m })} className={cn("overflow-hidden rounded-xl border bg-tuile pb-2", ecrisViseur(m) === ecrisViseur(v) ? "border-accent" : "border-transparent hover:border-texte/25")}>
                <span className="relative block h-14 overflow-hidden">
                  <ViseurApercu viseur={m} className="absolute top-1/2 left-1/2 -translate-1/2" />
                </span>
                <span className="block truncate px-1.5 text-center text-xs text-doux">{n}</span>
              </button>
            ))}
          </div>
        </Bloc>
        <Bloc titre={t("Mes viseurs")} aside={<PillButton onClick={() => { donnees.viseur({ id: nouvelId("viseur"), nom, viseur: v }); notify(t("Viseur gardé.")); }}><Save className="size-3.5" aria-hidden="true" />{t("Garder celui-ci")}</PillButton>}>
          {viseurs.length === 0 ? (
            <p className="text-sm text-doux">{t("Garde un viseur pour le retrouver ici.")}</p>
          ) : (
            <ul className="grid gap-2 @2xl:grid-cols-2">
              {viseurs.map((x) => (
                <li key={x.id} className="flex items-center gap-3 rounded-xl bg-tuile p-2 pr-3">
                  <button type="button" onClick={() => useAim.setState({ viseur: x.viseur })} className="flex min-w-0 flex-1 items-center gap-3 text-left text-sm">
                    <span className="relative size-12 shrink-0 overflow-hidden rounded-lg" style={{ background: theme.murs }}>
                      <ViseurApercu viseur={x.viseur} className="absolute top-1/2 left-1/2 -translate-1/2" />
                    </span>
                    <span className="truncate">{x.nom}</span>
                  </button>
                  <IconButton icon={Trash2} label={t("Supprimer {0}", x.nom)} onClick={() => donnees.oteViseur(x.id)} />
                </li>
              ))}
            </ul>
          )}
        </Bloc>
      </div>

      <Bloc titre={t("Réglages du viseur")}>
        <Champ label={t("Forme")}>
          <Choice label={t("Forme")} value={String(v.forme)} onChange={(f) => change({ forme: Number(f) })} options={[t("Croix"), t("Croix et point"), t("Point"), t("Cercle"), t("Cercle et point")].map((label, i) => ({ id: String(i), label }))} />
        </Champ>
        <Champ label={t("Couleur")}>
          <Teintes label={t("Couleur")} value={v.couleur} options={COULEURS} onChange={(couleur) => change({ couleur })} />
        </Champ>
        {curseurs.map(([cle, label, unite]) => (
          <Slider key={cle} label={label} min={BORNES[cle][0]} max={BORNES[cle][1]} value={v[cle]} text={`${v[cle]} ${unite}`} onChange={(n) => change({ [cle]: n })} />
        ))}
        <Ligne label={t("Contour noir")}>
          <Switch checked={v.lisere} onChange={(lisere) => change({ lisere })} label={t("Contour noir")} />
        </Ligne>
        <Champ label={t("Code à partager")} aide={t("Le même code que la fenêtre Viseur d'ONYX, pour l'utiliser par-dessus tes jeux.")}>
          <div className="flex gap-2">
            <input className={champ + " font-mono text-xs"} value={code} onChange={(e) => setCode(e.target.value)} onKeyDown={(e) => e.key === "Enter" && lis()} placeholder={ecrisViseur(v)} aria-label={t("Code de viseur à importer")} spellCheck={false} />
            <PillButton className="h-10" disabled={!code.trim()} onClick={lis}>{t("Importer")}</PillButton>
          </div>
          <div className="flex gap-2">
            <PillButton onClick={() => void copie(ecrisViseur(v), t("Code du viseur copié.")).then(notify)}><Copy className="size-3.5" aria-hidden="true" />{t("Copier le code")}</PillButton>
            <PillButton onClick={() => void enregistre(`${nomFichier(nom)}.onyxch.json`, fichierViseur(nom, v)).then((m) => m && notify(m))}><Download className="size-3.5" aria-hidden="true" />{t("Exporter")}</PillButton>
          </div>
        </Champ>
      </Bloc>
    </div>
  );
}
