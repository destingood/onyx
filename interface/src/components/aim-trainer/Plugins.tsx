import { FileUp, Upload } from "lucide-react";
import { useRef, useState } from "react";
import { accueille } from "@/aim/accueil";
import { donnees, nouvelId, type PackPose, packLivre, useDonnees } from "@/aim/base";
import { lisPlugin, type Pack, TAILLE_MAX } from "@/aim/plugins";
import { tousLesModes } from "@/aim/useAim";
import { PillButton } from "@/components/ui/PillButton";
import { Switch } from "@/components/ui/Switch";
import { cn } from "@/lib/cn";
import { t } from "@/lib/langue";
import { Bloc } from "./Bloc";
import { Supprime } from "./Supprime";

const apporte = (p: Pack): string =>
  [
    p.modes?.length ? t("{0} modes", String(p.modes.length)) : "",
    p.playlists?.length ? p.playlists.length === 1 ? t("1 playlist") : t("{0} playlists", String(p.playlists.length)) : "",
    p.sons ? t("sons") : "",
    p.hitmarker ? t("hitmarker") : "",
    p.theme ? t("thème d'arène") : "",
  ].filter(Boolean).join(", ");

type Retour = { bon: boolean; lignes: string[] };

/** Vérifie puis range une extension. Le fichier ne contient que des réglages : rien n'y est exécuté. */
function importe(texte: string, source: string): Retour {
  const lu = lisPlugin(texte);
  if (!lu.ok) return { bon: false, lignes: [t("« {0} » est refusé :", source), ...lu.erreurs] };
  const { modes, playlists, packs } = useDonnees.getState();
  const a = accueille(lu.plugin, tousLesModes(modes, packs), playlists, nouvelId);
  if (a.pack) {
    if (packLivre(a.pack.id)) return { bon: false, lignes: [t("Ce pack porte l'identifiant d'un pack livré avec ONYX. Change son champ « id ».")] };
    const pose: PackPose = { id: a.pack.id, pack: a.pack, actif: true };
    const remplace = packs.some((p) => p.id === pose.id);
    donnees.pack(pose);
    return { bon: true, lignes: [remplace ? t("Pack « {0} » mis à jour et activé.", a.pack.nom) : t("Pack « {0} » ajouté et activé.", a.pack.nom)] };
  }
  if (a.viseur) {
    donnees.viseur({ id: nouvelId("viseur"), nom: a.viseur.nom, viseur: a.viseur.viseur });
    return { bon: true, lignes: [t("Viseur « {0} » ajouté à Mes viseurs.", a.viseur.nom)] };
  }
  a.modes.forEach((m) => donnees.mode(m));
  a.playlists.forEach((p) => donnees.playlist(p));
  const lignes = [...a.modes.map((m) => t("Mode « {0} » ajouté à Mes modes.", m.nom)), ...a.playlists.map((p) => t("Playlist « {0} » ajoutée.", p.nom))];
  if (a.absents.length) lignes.push(t("{0} étapes visent un mode absent : elles seront sautées.", String(a.absents.length)));
  return { bon: true, lignes: lignes.length ? lignes : [t("Tu as déjà ce mode.")] };
}

export function Plugins() {
  const { packs, modes } = useDonnees();
  const fichier = useRef<HTMLInputElement>(null);
  const [texte, setTexte] = useState("");
  const [retours, setRetours] = useState<Retour[]>([]);
  const [survol, setSurvol] = useState(false);

  const lisFichiers = async (fichiers: FileList | null) => {
    const r: Retour[] = [];
    for (const f of [...(fichiers ?? [])].slice(0, 10))
      r.push(f.size > TAILLE_MAX ? { bon: false, lignes: [t("« {0} » est trop lourd : 256 Ko au plus.", f.name)] } : importe(await f.text(), f.name));
    setRetours(r);
  };

  return (
    <div className="grid items-start gap-4 @4xl:grid-cols-[1.2fr_1fr]">
      <Bloc titre={t("Packs")}>
        <ul className="flex flex-col gap-2">
          {packs.map((p) => (
            <li key={p.id} className="flex items-center gap-4 rounded-xl bg-tuile px-4 py-3.5">
              <div className="min-w-0 flex-1">
                <p className="text-sm font-semibold">{p.pack.nom}</p>
                <p className="mt-0.5 text-xs text-pretty text-doux">{p.pack.description}</p>
                <p className="mt-1.5 text-xs text-discret">{t("Apporte : {0}", apporte(p.pack))}</p>
              </div>
              {packLivre(p.id) ? <span className="text-xs text-discret">{t("Livré avec ONYX")}</span> : <Supprime nom={p.pack.nom} surConfirme={() => donnees.otePack(p.id)} />}
              <Switch checked={p.actif} onChange={(actif) => donnees.pack({ ...p, actif })} label={p.pack.nom} />
            </li>
          ))}
        </ul>
        <p className="text-xs text-pretty text-doux">{t("Deux packs qui changent la même chose (sons, hitmarker ou thème) ne restent pas actifs ensemble : le dernier activé gagne.")}</p>
        {modes.length > 0 && (
          <>
            <h3 className="mt-2 text-sm font-semibold">{t("Modes à toi")}</h3>
            <ul className="flex flex-col divide-y divide-texte/[0.07]">
              {modes.map((m) => (
                <li key={m.id} className="flex items-center justify-between gap-4 py-2 text-sm">
                  <span className="truncate">{m.nom}</span>
                  <Supprime nom={m.nom} surConfirme={() => donnees.oteMode(m.id)} />
                </li>
              ))}
            </ul>
          </>
        )}
      </Bloc>

      <Bloc titre={t("Importer")}>
        <button
          type="button"
          onClick={() => fichier.current?.click()}
          onDragOver={(e) => { e.preventDefault(); setSurvol(true); }}
          onDragLeave={() => setSurvol(false)}
          onDrop={(e) => { e.preventDefault(); setSurvol(false); void lisFichiers(e.dataTransfer.files); }}
          className={cn("flex flex-col items-center gap-3 rounded-xl border border-dashed px-6 py-9 text-center transition-colors", survol ? "border-accent bg-accent/12" : "border-texte/20 bg-tuile hover:border-accent/50")}
        >
          <FileUp className="size-6 text-doux" aria-hidden="true" />
          <span className="text-sm font-medium">{t("Choisir un fichier, ou le déposer ici")}</span>
          <span className="font-mono text-xs text-doux">.onyxmode.json · .onyxlist.json · .onyxch.json · .onyxpack.json</span>
        </button>
        <input ref={fichier} type="file" multiple accept=".json,application/json" hidden onChange={(e) => { void lisFichiers(e.target.files); e.target.value = ""; }} />
        <label className="flex flex-col gap-2 text-xs text-doux">
          {t("Ou coller un code de mode")}
          <textarea value={texte} onChange={(e) => setTexte(e.target.value)} rows={3} spellCheck={false} placeholder="ONYXM1.…" className="w-full resize-y rounded-xl border border-texte/10 bg-fond px-3.5 py-2.5 font-mono text-xs text-texte outline-none placeholder:text-discret focus:border-accent/50" />
        </label>
        <PillButton tone="accent" className="h-10 self-start px-5 disabled:opacity-50" disabled={!texte.trim()} onClick={() => { const r = importe(texte, t("Code collé")); setRetours([r]); if (r.bon) setTexte(""); }}>
          <Upload className="size-4" aria-hidden="true" />
          {t("Importer le code")}
        </PillButton>
        <div role="status" className="flex flex-col gap-2">
          {retours.map((r, i) => (
            <ul key={i} className={cn("rounded-xl border px-4 py-3 text-sm", r.bon ? "border-ok/35 bg-ok/10" : "border-erreur/40 bg-erreur/10")}>
              {r.lignes.map((l, j) => <li key={j} className={cn(j > 0 && !r.bon && "mt-1 font-mono text-xs")}>{l}</li>)}
            </ul>
          ))}
        </div>
        <p className="text-xs text-pretty text-doux">{t("Une extension ne contient que des réglages : ONYX vérifie chaque valeur et n'exécute aucun code.")}</p>
      </Bloc>
    </div>
  );
}
