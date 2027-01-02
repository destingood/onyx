import type { NomSon } from "@/aim/sons";
import { ARENES, type AreneId, COULEURS_CIBLE } from "@/aim/themes";
import { themeActif, useAim } from "@/aim/useAim";
import { useDonnees } from "@/aim/base";
import { Choice } from "@/components/ui/Choice";
import { PillButton } from "@/components/ui/PillButton";
import { Slider } from "@/components/ui/Slider";
import { Switch } from "@/components/ui/Switch";
import { MODES } from "@/data/modesVisee";
import { useAppState } from "@/hooks/useAppState";
import { cn } from "@/lib/cn";
import { langue, t } from "@/lib/langue";
import { ApercuMode } from "./ApercuMode";
import { Bloc, Champ, Ligne, Teintes } from "./Bloc";

const SONS: [NomSon, string][] = [
  ["corps", t("Corps touché")],
  ["tete", t("Tête touchée")],
  ["abattue", t("Cible abattue")],
  ["rate", t("Tir manqué")],
];

export function ReglagesVisee() {
  const { reglages: r, regle } = useAim();
  const packs = useDonnees((s) => s.packs);
  const { run } = useAppState();
  const themePack = packs.find((p) => p.actif && p.pack.theme);
  const arenes: [AreneId, string][] = [["obsidian", ARENES.obsidian.nom], ["argile", ARENES.argile.nom], ["ardoise", ARENES.ardoise.nom], ["perso", t("Personnalisée")]];

  return (
    <div className="grid items-start gap-4 @4xl:grid-cols-2">
      <Bloc titre={t("Arène et cibles")}>
        <ApercuMode mode={MODES[0]!} theme={themeActif(r, packs)} couleur={r.couleur} anime={false} className="h-44 w-full rounded-xl" />
        <Champ label={t("Murs et sol")} aide={themePack ? t("« {0} » impose son thème. Désactive-le dans Plugins & imports pour reprendre le tien.", themePack.pack.nom) : undefined}>
          <div className="grid grid-cols-4 gap-2">
            {arenes.map(([id, nom]) => {
              const a = id === "perso" ? r.perso : ARENES[id];
              return (
                <button key={id} type="button" aria-pressed={r.arene === id} onClick={() => regle({ arene: id })} className={cn("overflow-hidden rounded-xl border bg-tuile text-left transition-colors", r.arene === id ? "border-accent" : "border-texte/10 hover:border-texte/25")}>
                  <span className="block h-8" style={{ background: a.murs }} />
                  <span className="block h-4" style={{ background: a.sol }} />
                  <span className="block truncate px-2.5 py-2 text-xs">{nom}</span>
                </button>
              );
            })}
          </div>
        </Champ>
        {r.arene === "perso" && (
          <div className="flex gap-6">
            {([["murs", t("Murs")], ["sol", t("Sol")], ["lignes", t("Lignes du sol")]] as const).map(([cle, nom]) => (
              <label key={cle} className="flex items-center gap-2.5 text-xs text-doux">
                <input type="color" value={r.perso[cle].toLowerCase()} onChange={(e) => regle({ perso: { ...r.perso, [cle]: e.target.value.toUpperCase() } })} className="h-7 w-10 cursor-pointer rounded-lg border border-texte/10 bg-tuile" />
                {nom}
              </label>
            ))}
          </div>
        )}
        <Champ label={t("Couleur des cibles")}>
          <Teintes label={t("Couleur des cibles")} value={r.couleur} options={COULEURS_CIBLE} onChange={(couleur) => regle({ couleur })} />
        </Champ>
        <Ligne label={t("Contour net")} aide={t("Un trait sombre autour de la cible, utile sur les murs clairs.")}>
          <Switch checked={r.contour} onChange={(contour) => regle({ contour })} label={t("Contour net")} />
        </Ligne>
      </Bloc>

      <div className="flex flex-col gap-4">
        <Bloc titre={t("Partie")}>
          <Champ label={t("Départ")}>
            <Choice label={t("Départ")} value={r.depart} onChange={(d) => regle({ depart: d as "compte" | "clic" })} options={[{ id: "compte", label: "3-2-1" }, { id: "clic", label: t("Au premier tir") }]} />
          </Champ>
          <Ligne label={t("Plein écran")}>
            <Switch checked={r.pleinEcran} onChange={(pleinEcran) => regle({ pleinEcran })} label={t("Plein écran")} />
          </Ligne>
          <Ligne label={t("Compteur de FPS")} aide={t("Les images dessinées par l'arène, pas celles de tes jeux.")}>
            <Switch checked={r.ips} onChange={(ips) => regle({ ips })} label={t("Compteur de FPS")} />
          </Ligne>
          <Ligne label={t("Compteur de série")}>
            <Switch checked={r.serie} onChange={(serie) => regle({ serie })} label={t("Compteur de série")} />
          </Ligne>
          <Ligne label={t("Barre de vie")} aide={t("Sous les cibles qui demandent plusieurs touches.")}>
            <Switch checked={r.vie} onChange={(vie) => regle({ vie })} label={t("Barre de vie")} />
          </Ligne>
        </Bloc>

        <Bloc titre={t("Souris et images")}>
          <Ligne label={t("Entrée brute")} aide={t("La souris est lue sans l'accélération de Windows. L'arène dit si ce PC le refuse.")}>
            <Switch checked={r.brute} onChange={(brute) => regle({ brute })} label={t("Entrée brute")} />
          </Ligne>
          <Champ label={t("Limite de FPS")} aide={t("L'arène ne dépasse jamais la fréquence de l'écran : une limite plus haute ne change rien.")}>
            <Choice label={t("Limite de FPS")} value={String(r.cap)} onChange={(c) => regle({ cap: Number(c) })} options={[{ id: "0", label: t("Écran") }, ...[60, 120, 144, 240].map((n) => ({ id: String(n), label: String(n) }))]} />
          </Champ>
          <Slider label={t("Zoom de la visée secondaire")} min={1} max={4} step={0.05} value={r.zoom} text={`× ${r.zoom.toFixed(2)}`} onChange={(zoom) => regle({ zoom })} />
        </Bloc>

        <Bloc titre={t("Sons")}>
          <Ligne label={t("Couper tous les sons")}>
            <Switch checked={r.muet} onChange={(muet) => regle({ muet })} label={t("Couper tous les sons")} />
          </Ligne>
          <Slider label={t("Volume")} min={0} max={100} value={Math.round(r.volume * 100)} text={`${Math.round(r.volume * 100)} %`} onChange={(v) => regle({ volume: v / 100 })} />
          <div className="grid grid-cols-2 gap-x-8 gap-y-3">
            {SONS.map(([id, nom]) => (
              <Ligne key={id} label={nom}>
                <Switch checked={r.sons[id]} onChange={(on) => regle({ sons: { ...r.sons, [id]: on } })} label={nom} />
              </Ligne>
            ))}
          </div>
        </Bloc>

        <Bloc titre={t("Langue")} aside={<PillButton onClick={() => run({ type: "host", cmd: "action", nom: "langue" })}>{t("Changer la langue")}</PillButton>}>
          <p className="text-sm text-doux">{t("L'arène parle la langue d'ONYX : {0}. En changer redémarre ONYX.", langue === "en" ? "English" : "français")}</p>
        </Bloc>
      </div>
    </div>
  );
}
