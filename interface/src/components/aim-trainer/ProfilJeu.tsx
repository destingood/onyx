import { useState } from "react";
import { JEUX, jeuDe, type Profil, RATIOS, type RatioId, resumeProfil } from "@/aim/balistique";
import { useAim } from "@/aim/useAim";
import { Choice } from "@/components/ui/Choice";
import { Dialog } from "@/components/ui/Dialog";
import { PillButton } from "@/components/ui/PillButton";
import { t } from "@/lib/langue";
import { Champ, champ } from "./Bloc";
import { nombre } from "./textes";

/** Un nombre tapé, avec virgule ou point ; rien n'est retenu tant qu'il n'est pas dans les bornes. */
export function Nombre({ label, value, min, max, onChange }: { label: string; value: number; min: number; max: number; onChange: (n: number) => void }) {
  const [texte, setTexte] = useState(String(value));
  const [vu, setVu] = useState(value);
  if (vu !== value) {
    setVu(value);
    if (Number(texte.replace(",", ".")) !== value) setTexte(String(Number(value.toPrecision(6))));
  }
  const n = Number(texte.replace(",", "."));
  const bon = texte.trim() !== "" && n >= min && n <= max;
  return (
    <input
      aria-label={label}
      aria-invalid={!bon}
      inputMode="decimal"
      value={texte}
      onChange={(e) => {
        setTexte(e.target.value);
        const v = Number(e.target.value.replace(",", "."));
        if (e.target.value.trim() !== "" && v >= min && v <= max) onChange(v);
      }}
      onBlur={() => !bon && setTexte(String(value))}
      className={`${champ} font-mono ${bon ? "" : "border-erreur!"}`}
    />
  );
}

export function ChampsProfil({ profil, change }: { profil: Profil; change: (p: Partial<Profil>) => void }) {
  const jeu = jeuDe(profil.jeu);
  const [min, max] = jeu.fov;
  return (
    <div className="grid grid-cols-2 gap-4">
      <div className="col-span-2">
        <Champ label={t("Jeu")}>
          <select
            value={profil.jeu}
            aria-label={t("Jeu")}
            onChange={(e) => {
              // Même geste de la main d'un jeu à l'autre : la sensi est convertie, pas recopiée.
              const nouveau = jeuDe(e.target.value);
              change({ jeu: nouveau.nom, sens: Number(((profil.sens * jeu.yaw) / nouveau.yaw).toPrecision(4)), fov: nouveau.fov[2] });
            }}
            className={champ}
          >
            {JEUX.map((j) => (
              <option key={j.nom} value={j.nom} className="bg-carte">{j.nom}</option>
            ))}
          </select>
        </Champ>
      </div>
      <Champ label={t("DPI de la souris")}>
        <Nombre label={t("DPI de la souris")} value={profil.dpi} min={50} max={32000} onChange={(dpi) => change({ dpi })} />
      </Champ>
      <Champ label={t("Sensibilité en jeu")}>
        <Nombre label={t("Sensibilité en jeu")} value={profil.sens} min={0.0001} max={1000} onChange={(sens) => change({ sens })} />
      </Champ>
      {min < max && (
        <Champ label={jeu.notation === "vertical" ? t("FOV vertical du jeu") : t("FOV réglé dans le jeu")} aide={jeu.notation === "libre" ? t("Ce jeu n'a pas de notation vérifiée : entre l'angle horizontal en 16:9.") : undefined}>
          <Nombre key={jeu.nom} label={t("FOV réglé dans le jeu")} value={profil.fov} min={min} max={max} onChange={(fov) => change({ fov })} />
        </Champ>
      )}
      <Champ label={t("Format d'image")}>
        <Choice label={t("Format d'image")} value={profil.ratio} onChange={(r) => change({ ratio: r as RatioId })} options={Object.keys(RATIOS).map((r) => ({ id: r, label: r }))} />
      </Champ>
    </div>
  );
}

export function Mesures({ profil }: { profil: Profil }) {
  const r = resumeProfil(profil);
  const lignes = [
    [t("Distance pour un tour"), `${r.cm.toFixed(1)} cm/360°`],
    ["eDPI", nombre(r.edpi, r.edpi < 100 ? 1 : 0)],
    ["HFOV", `${r.h.toFixed(1)}°`],
    ["VFOV", `${r.v.toFixed(1)}°`],
  ];
  return (
    <dl className="grid grid-cols-2 gap-px overflow-hidden rounded-xl bg-texte/[0.07]">
      {lignes.map(([nom, v]) => (
        <div key={nom} className="bg-tuile px-4 py-3">
          <dt className="text-xs text-doux">{nom}</dt>
          <dd className="mt-0.5 font-mono text-base font-semibold tabular-nums">{v}</dd>
        </div>
      ))}
    </dl>
  );
}

export function DialogueProfil({ open, onClose }: { open: boolean; onClose: () => void }) {
  const profil = useAim((s) => s.profil);
  return (
    <Dialog open={open} onClose={onClose} label={t("Profil de jeu")} className="w-[30rem]">
      <div className="flex flex-col gap-5 p-6">
        <div>
          <h2 className="font-display text-lg font-bold">{t("Profil de jeu")}</h2>
          <p className="mt-1 text-sm text-doux">{t("L'arène reprend la sensibilité et le champ de vision de ton jeu.")}</p>
        </div>
        <ChampsProfil profil={profil} change={(p) => useAim.setState({ profil: { ...profil, ...p } })} />
        <Mesures profil={profil} />
        <PillButton tone="accent" className="h-10 self-end px-6" onClick={onClose}>{t("Terminé")}</PillButton>
      </div>
    </Dialog>
  );
}
