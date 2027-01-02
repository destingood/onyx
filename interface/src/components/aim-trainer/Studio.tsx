import { Copy, Download, Play, Save } from "lucide-react";
import { type ReactNode, useEffect, useMemo, useRef, useState } from "react";
import { AimEngine } from "@/aim/AimEngine";
import { RANGS } from "@/aim/analyse";
import { donnees, nouvelId, useDonnees } from "@/aim/base";
import { paliersDuMode } from "@/aim/paliers";
import { codeDuMode, fichierMode, nomFichier, verifieMode } from "@/aim/plugins";
import { regle } from "@/aim/simulation";
import type { Categorie, Deplacement, Forme, Mode, Paliers } from "@/aim/types";
import { lance, useAim } from "@/aim/useAim";
import { Choice } from "@/components/ui/Choice";
import { PillButton } from "@/components/ui/PillButton";
import { Slider } from "@/components/ui/Slider";
import { SplitAction } from "@/components/ui/SplitAction";
import { Switch } from "@/components/ui/Switch";
import { CATEGORIES, MODE_NEUTRE } from "@/data/modesVisee";
import { useAppState } from "@/hooks/useAppState";
import { useIsAwake } from "@/hooks/useIsAwake";
import { enregistre } from "@/lib/fichier";
import { t } from "@/lib/langue";
import { copie } from "@/lib/presse";
import { useOptionsMoteur } from "./Arene";
import { Bloc, champ, Champ, Ligne } from "./Bloc";
import { Nombre } from "./ProfilJeu";
import { dureeCourte, nombre, nomRang } from "./textes";

const HOMME = { forme: "mannequin", rayonMin: 0.13, rayonMax: 0.13, zoneV: 0, hauteur: 0 } as const;
const BASE: Partial<Mode> = { tir: "clic", couvert: "aucun", pv: 1, cadence: 10, vie: 0, attenteMin: 0, attenteMax: 0, teteSeule: false, unTir: false, retrecit: false, vague: false, alterne: false, placement: "zone" };
/** Ce que chaque type pose d'un coup ; tout reste modifiable ensuite. */
const TYPES: Record<Categorie, Partial<Mode>> = {
  clics: { ...BASE, nombre: 3, deplacement: "fixe", vitesse: 0 },
  suivi: { ...BASE, tir: "maintenu", cadence: 20, nombre: 1, deplacement: "sinus", vitesse: 3.5, pv: 0 },
  changement: { ...BASE, tir: "maintenu", cadence: 20, nombre: 6, deplacement: "lineaire", vitesse: 1.2, pv: 6 },
  reaction: { ...BASE, nombre: 1, deplacement: "fixe", vitesse: 0, attenteMin: 0.9, attenteMax: 2.6, vie: 1.2 },
  decalages: { ...BASE, ...HOMME, nombre: 1, couvert: "mur", distance: 10, deplacement: "fixe", vitesse: 4.2, vie: 1.1, pv: 2, cadence: 8 },
  precision: { ...BASE, ...HOMME, nombre: 3, deplacement: "fixe", vitesse: 0, teteSeule: true, cadence: 6 },
};
const FORMES: [Forme, string, Partial<Mode>][] = [
  ["sphere", t("Sphère"), { rayonMin: 0.35, rayonMax: 0.35 }],
  ["tete", t("Tête"), { rayonMin: 0.17, rayonMax: 0.17 }],
  ["mannequin", t("Mannequin"), HOMME],
];

/** Le vrai moteur, où ONYX joue seul. Un seul contexte 3D vit à la fois : l'arène ferme celui-ci en s'ouvrant. */
function ApercuLive({ mode }: { mode: Mode }) {
  const profil = useAim((s) => s.profil);
  const options = useOptionsMoteur(profil);
  const boite = useRef<HTMLDivElement>(null);
  const moteur = useRef<AimEngine | null>(null);
  const [echec, setEchec] = useState(false);
  const eveille = useIsAwake(boite);
  const vus = useRef({ mode, options });
  useEffect(() => void (vus.current = { mode, options }));

  useEffect(() => {
    const toile = document.createElement("canvas");
    toile.className = "block size-full";
    boite.current!.append(toile);
    try {
      moteur.current = new AimEngine(toile, vus.current.mode, { ...vus.current.options, barres: true }, {}, { surEtat: () => {}, surFin: () => {} });
    } catch {
      setEchec(true);
    }
    return () => {
      moteur.current?.dispose();
      moteur.current = null;
      toile.remove();
    };
  }, []);
  const cle = JSON.stringify(mode);
  useEffect(() => {
    // Un curseur tiré envoie une valeur par image : l'aperçu attend qu'il se pose.
    const id = setTimeout(() => {
      moteur.current?.charge(vus.current.mode);
      if (eveille) moteur.current?.demontre();
      else moteur.current?.arreteDemo();
    }, 180);
    return () => clearTimeout(id);
  }, [cle, eveille]);

  return (
    <div ref={boite} className="relative aspect-video w-full overflow-hidden rounded-xl bg-[#1c2026]">
      {echec && <p className="absolute inset-0 grid place-items-center p-6 text-center text-sm text-[#d5d2c8]">{t("Ce PC n'affiche pas la 3D dans cette fenêtre. Le mode reste enregistrable.")}</p>}
    </div>
  );
}

const Deux = ({ children }: { children: ReactNode }) => <div className="grid gap-x-6 gap-y-4 @xl:grid-cols-2">{children}</div>;

export function Studio() {
  const brouillon = useAim((s) => s.brouillon);
  const modes = useDonnees((s) => s.modes);
  const { notify } = useAppState();
  const m = brouillon ?? { ...MODE_NEUTRE, ...TYPES.clics, id: "mode-neuf" };
  const change = (p: Partial<Mode>) => useAim.setState({ brouillon: { ...m, id: m.id === "mode-neuf" ? nouvelId("mode") : m.id, ...p } });
  /** Une borne qui en croise une autre la pousse, au lieu d'être refusée. */
  const borne = (min: "rayonMin" | "strafeMin" | "ecartMin" | "attenteMin", max: "rayonMax" | "strafeMax" | "ecartMax" | "attenteMax") => ({
    bas: (v: number) => change({ [min]: v, [max]: Math.max(v, m[max]) }),
    haut: (v: number) => change({ [max]: v, [min]: Math.min(v, m[min]) }),
  });
  const taille = borne("rayonMin", "rayonMax");
  const strafe = borne("strafeMin", "strafeMax");
  const attente = borne("attenteMin", "attenteMax");
  const garde = modes.some((x) => x.id === m.id);
  const nomme = { ...m, nom: m.nom.trim(), description: m.description.trim() };
  const fautes = verifieMode({ ...nomme, nom: nomme.nom || "x" });
  const pret = fautes.length === 0 && nomme.nom !== "";
  const joue = useMemo(() => regle(m, "moyen", 60), [m]);
  const bouge = m.deplacement !== "fixe" || m.couvert !== "aucun";
  const sauve = () => {
    donnees.mode(nomme);
    useAim.setState({ brouillon: nomme, choisi: nomme.id });
  };
  const partage = (fait: (x: Mode) => void) => (pret ? fait(nomme) : notify(t("Donne un nom au mode et corrige les erreurs avant de le partager.")));

  return (
    <div className="grid items-start gap-4 @4xl:grid-cols-[1fr_1.05fr]">
      <div className="flex flex-col gap-4 @4xl:sticky @4xl:top-0 @4xl:order-2">
        <Bloc>
          <ApercuLive mode={joue} />
          <Champ label={t("Nom du mode")}>
            <input className={champ} value={m.nom} maxLength={60} onChange={(e) => change({ nom: e.target.value })} aria-label={t("Nom du mode")} placeholder={t("Mon mode")} />
          </Champ>
          <input className={champ} value={m.description} maxLength={240} onChange={(e) => change({ description: e.target.value })} aria-label={t("Description")} placeholder={t("À quoi il sert, en une phrase")} />
          {fautes.length > 0 && (
            <ul role="alert" className="rounded-xl border border-erreur/40 bg-erreur/10 px-4 py-3 font-mono text-xs">
              {fautes.map((f) => <li key={f}>{f}</li>)}
            </ul>
          )}
          <SplitAction label={garde ? t("Enregistrer et jouer") : t("Créer et jouer")} icon={Play} tone={pret ? "accent" : "veille"} onClick={() => { if (!pret) return notify(t("Donne un nom au mode.")); sauve(); lance(nomme, "moyen", nomme.duree); }} />
          <div className="flex flex-wrap gap-2">
            <PillButton onClick={() => { if (!pret) return notify(t("Donne un nom au mode.")); sauve(); notify(t("Mode enregistré dans Mes modes.")); }}><Save className="size-3.5" aria-hidden="true" />{t("Enregistrer")}</PillButton>
            <PillButton onClick={() => partage((x) => void copie(codeDuMode(x), t("Code du mode copié.")).then(notify))}><Copy className="size-3.5" aria-hidden="true" />{t("Copier le code")}</PillButton>
            <PillButton onClick={() => partage((x) => void enregistre(`${nomFichier(x.nom)}.onyxmode.json`, fichierMode(x)).then((r) => r && notify(r)))}><Download className="size-3.5" aria-hidden="true" />{t("Exporter")}</PillButton>
          </div>
        </Bloc>
        <Bloc titre={t("Mes modes")} aside={<PillButton onClick={() => useAim.setState({ brouillon: null })}>{t("Nouveau mode")}</PillButton>}>
          {modes.length === 0 ? (
            <p className="text-sm text-doux">{t("Aucun mode à toi pour l'instant.")}</p>
          ) : (
            <div className="flex flex-wrap gap-2">
              {modes.map((x) => (
                <PillButton key={x.id} tone={x.id === m.id ? "accent" : "neutre"} onClick={() => useAim.setState({ brouillon: x })}>{x.nom}</PillButton>
              ))}
            </div>
          )}
        </Bloc>
      </div>

      <div className="flex flex-col gap-4">
        <Bloc titre={t("Type et cibles")}>
          <Champ label={t("Type")} aide={t("Changer de type remet les réglages qui vont avec.")}>
            <Choice label={t("Type")} value={m.categorie} onChange={(c) => change({ categorie: c as Categorie, ...TYPES[c as Categorie] })} options={CATEGORIES.map((c) => ({ id: c.id, label: c.nom }))} />
          </Champ>
          <Champ label={t("Mode de tir")}>
            <Choice label={t("Mode de tir")} value={m.tir} onChange={(v) => change({ tir: v as Mode["tir"] })} options={[{ id: "clic", label: t("Un clic par tir") }, { id: "maintenu", label: t("Bouton tenu") }]} />
          </Champ>
          <Champ label={t("Forme")}>
            <Choice label={t("Forme")} value={m.forme} onChange={(f) => change({ forme: f as Forme, ...FORMES.find((x) => x[0] === f)![2] })} options={FORMES.map(([id, label]) => ({ id, label }))} />
          </Champ>
          <Champ label={t("Durée")}>
            <Choice label={t("Durée")} value={String(m.duree)} onChange={(d) => change({ duree: Number(d) })} options={[30, 60, 90, 120, 0].map((d) => ({ id: String(d), label: dureeCourte(d) }))} />
          </Champ>
          <Deux>
            <Slider label={t("Cibles à l'écran")} min={1} max={12} value={m.nombre} text={String(m.nombre)} onChange={(v) => change({ nombre: v })} />
            <Slider label={t("Distance")} min={3} max={40} value={m.distance} text={`${nombre(m.distance)} m`} onChange={(v) => change({ distance: v })} />
            <Slider label={t("Taille minimale")} min={0.05} max={1.5} step={0.01} value={m.rayonMin} text={`${nombre(m.rayonMin * 200)} cm`} onChange={taille.bas} />
            <Slider label={t("Taille maximale")} min={0.05} max={1.5} step={0.01} value={m.rayonMax} text={`${nombre(m.rayonMax * 200)} cm`} onChange={taille.haut} />
          </Deux>
          {m.forme !== "sphere" && (
            <Ligne label={t("Seule la tête compte")}>
              <Switch checked={m.teteSeule} onChange={(teteSeule) => change({ teteSeule })} label={t("Seule la tête compte")} />
            </Ligne>
          )}
        </Bloc>

        <Bloc titre={t("Mouvement")}>
          <Champ label={t("Déplacement")}>
            <Choice
              label={t("Déplacement")}
              value={m.deplacement}
              onChange={(d) => change({ deplacement: d as Deplacement, vitesse: d === "fixe" && m.couvert === "aucun" ? 0 : m.vitesse || 3 })}
              options={[{ id: "fixe", label: t("Immobile") }, { id: "lineaire", label: t("Linéaire") }, { id: "sinus", label: t("Sinus") }, { id: "aleatoire", label: t("Aléatoire") }, { id: "vertical", label: t("Vertical") }]}
            />
          </Champ>
          {bouge && (
            <Deux>
              <Slider label={t("Vitesse")} min={0} max={15} step={0.1} value={m.vitesse} text={`${nombre(m.vitesse, 1)} m/s`} onChange={(v) => change({ vitesse: v })} />
              {m.deplacement !== "fixe" && (
                <>
                  <Slider label={t("Change de sens après, au plus tôt")} min={0.05} max={5} step={0.05} value={m.strafeMin} text={`${nombre(m.strafeMin, 2)} s`} onChange={strafe.bas} />
                  <Slider label={t("Change de sens après, au plus tard")} min={0.05} max={5} step={0.05} value={m.strafeMax} text={`${nombre(m.strafeMax, 2)} s`} onChange={strafe.haut} />
                </>
              )}
            </Deux>
          )}
          <Champ label={t("Murs et angles")} aide={m.couvert === "aucun" ? undefined : t("La cible passe derrière : un tir dans le mur ne la touche pas.")}>
            <Choice
              label={t("Murs et angles")}
              value={m.couvert}
              onChange={(c) => change(c === "aucun" ? { couvert: "aucun" } : { couvert: c as Mode["couvert"], vitesse: m.vitesse || 4, vie: m.vie || 1.1, ...(m.forme === "mannequin" ? {} : HOMME) })}
              options={[{ id: "aucun", label: t("Aucun") }, { id: "mur", label: t("Un mur") }, { id: "passage", label: t("Une ouverture") }, { id: "angles", label: t("Trois angles") }, { id: "caisses", label: t("Des caisses") }]}
            />
          </Champ>
        </Bloc>

        <Bloc titre={t("Apparition")}>
          <Deux>
            <Slider label={t("Zone, en largeur")} min={0} max={150} value={m.zoneH} text={`${nombre(m.zoneH)}°`} onChange={(v) => change({ zoneH: v })} />
            <Slider label={t("Zone, en hauteur")} min={0} max={70} value={m.zoneV} text={`${nombre(m.zoneV)}°`} onChange={(v) => change({ zoneV: v })} />
            <Slider label={t("Hauteur du centre")} min={-1.5} max={6} step={0.1} value={m.hauteur} text={`${nombre(m.hauteur, 1)} m`} onChange={(v) => change({ hauteur: v })} />
            <Slider label={t("Écart minimal avec la précédente")} min={0} max={90} value={m.ecartMin} text={`${nombre(m.ecartMin)}°`} onChange={(v) => change({ ecartMin: v, ecartMax: Math.max(v, m.ecartMax) })} />
            <Slider label={t("Attente minimale")} min={0} max={5} step={0.1} value={m.attenteMin} text={`${nombre(m.attenteMin, 1)} s`} onChange={attente.bas} />
            <Slider label={t("Attente maximale")} min={0} max={5} step={0.1} value={m.attenteMax} text={`${nombre(m.attenteMax, 1)} s`} onChange={attente.haut} />
            <Slider label={t("Temps d'exposition")} min={0} max={10} step={0.1} value={m.vie} text={m.vie === 0 ? t("Sans limite") : `${nombre(m.vie, 1)} s`} onChange={(v) => change({ vie: v, retrecit: v > 0 && m.retrecit })} />
          </Deux>
          <Ligne label={t("Tout le groupe d'un coup")} aide={t("Les cibles suivantes attendent que la série soit vidée.")}>
            <Switch checked={m.vague} onChange={(vague) => change({ vague })} label={t("Tout le groupe d'un coup")} />
          </Ligne>
          {m.vie > 0 && (
            <Ligne label={t("La cible rétrécit")}>
              <Switch checked={m.retrecit} onChange={(retrecit) => change({ retrecit })} label={t("La cible rétrécit")} />
            </Ligne>
          )}
        </Bloc>

        <Bloc titre={t("Tirs et médailles")}>
          <Deux>
            <Slider label={t("Touches pour abattre")} min={0} max={60} value={m.pv} text={m.pv === 0 ? t("Ne tombe jamais") : String(m.pv)} onChange={(v) => change({ pv: v })} />
            <Slider label={t("Cadence")} min={1} max={30} value={m.cadence} text={t("{0} tirs/s", String(m.cadence))} onChange={(v) => change({ cadence: v })} />
          </Deux>
          <Ligne label={t("Seuils choisis par toi")} aide={t("Sinon, ONYX les calcule en faisant jouer un joueur simulé. En points par minute.")}>
            <Switch checked={!!m.paliers} onChange={(on) => change({ paliers: on ? paliersDuMode({ ...m, paliers: undefined }, "moyen") : undefined })} label={t("Seuils choisis par toi")} />
          </Ligne>
          {m.paliers && (
            <div className="grid grid-cols-3 gap-3">
              {RANGS.map((_, i) => (
                <Champ key={i} label={nomRang(i as 0)}>
                  <Nombre label={nomRang(i as 0)} value={m.paliers![i]!} min={0} max={1_000_000} onChange={(v) => change({ paliers: m.paliers!.map((p, j) => (j === i ? Math.round(v) : p)) as unknown as Paliers })} />
                </Champ>
              ))}
            </div>
          )}
        </Bloc>
      </div>
    </div>
  );
}
