import { Check } from "lucide-react";
import { useState } from "react";
import { Switch } from "@/components/ui/Switch";
import { PillButton } from "@/components/ui/PillButton";
import { Ligne } from "@/components/mascot/PreferencesNix";
import type { Jeu, PageJeux } from "@/data/pages";
import { useAppState } from "@/hooks/useAppState";
import { usePage } from "@/hooks/usePage";
import { cn } from "@/lib/cn";
import { ask, inOnyx } from "@/lib/host";
import { t } from "@/lib/langue";

const PROFILS = [
  { id: "esport", nom: t("Compétitif / Perf max"), texte: t("Les réglages eSport. Fonction d'ONYX Pro.") },
  { id: "recommande", nom: t("Équilibré"), texte: t("Les réglages conseillés à la plupart des PC.") },
  { id: "silencieux", nom: t("Silencieux"), texte: t("Aucun réglage appliqué. Tu choisis plus tard.") },
] as const;
type Profil = (typeof PROFILS)[number]["id"];

const carte = "flex min-h-0 flex-col overflow-hidden rounded-2xl border border-texte/[0.08] bg-carte/95 p-5";
const JEUX_MONTRES = 8;

/** Trois choix au premier lancement. Rien ne part sans clic, et aucun autre logiciel n'est proposé. */
export function SetupPanel({ onDone }: { onDone: () => void }) {
  const { run, notify } = useAppState();
  const { donnees, setDonnees, echec } = usePage<PageJeux>("jeux");
  const [profil, setProfil] = useState<Profil>("silencieux");
  const [demarrage, setDemarrage] = useState(false);
  const [notifs, setNotifs] = useState(false);
  const jeux = donnees?.jeux.slice(0, JEUX_MONTRES) ?? [];

  const favori = async (jeu: Jeu) => {
    try {
      const r = inOnyx ? await ask<{ on: boolean }>("favori", { nom: jeu.cle, on: !jeu.favori }) : { on: !jeu.favori };
      setDonnees((d) => d && { jeux: d.jeux.map((j) => (j.cle === jeu.cle ? { ...j, favori: r.on } : j)) });
    } catch (e) {
      notify((e as Error).message);
    }
  };
  const termine = async () => {
    try {
      if (inOnyx) {
        await ask("bascule", { nom: "maj:notif", on: notifs });
        if (demarrage) await ask("bascule", { nom: "avec-windows", on: true });
      }
    } catch (e) {
      notify((e as Error).message);
    }
    onDone();
    // ONYX montre la liste des réglages et demande confirmation avant d'écrire quoi que ce soit.
    if (profil !== "silencieux") run({ type: "host", cmd: "action", nom: profil });
  };

  return (
    <div className="flex h-full min-h-0 flex-col gap-4 px-6 pb-5">
      <div>
        <h2 className="font-display text-xl font-bold">{t("Trois choix, puis c'est à toi")}</h2>
        <p className="mt-1 text-sm text-doux">{t("Tout se change plus tard dans ONYX.")}</p>
      </div>
      <div className="grid min-h-0 flex-1 grid-cols-3 gap-4">
        <section className={carte}>
          <h3 className="titre-carte">{t("Tes jeux principaux")}</h3>
          <div className="mt-3 flex min-h-0 flex-wrap content-start gap-1.5 overflow-y-auto">
            {jeux.map((j) => (
              <button
                key={j.cle}
                type="button"
                aria-pressed={j.favori}
                onClick={() => void favori(j)}
                className={cn("flex h-8 max-w-full items-center gap-1.5 rounded-full border px-3 text-xs font-semibold transition-colors", j.favori ? "border-accent/35 bg-accent/12 text-accent" : "border-texte/10 bg-tuile text-doux hover:text-texte")}
              >
                {j.favori && <Check className="size-3.5 shrink-0" aria-hidden="true" />}
                <span className="truncate">{j.nom}</span>
              </button>
            ))}
            {jeux.length === 0 && <p className="text-sm text-doux">{echec ?? (donnees ? t("Aucun jeu trouvé sur ce PC pour le moment.") : t("Recherche de tes jeux…"))}</p>}
          </div>
        </section>
        <section className={carte}>
          <h3 className="titre-carte">{t("Ton profil")}</h3>
          <div role="radiogroup" aria-label={t("Ton profil")} className="mt-3 flex flex-col gap-2">
            {PROFILS.map((p) => (
              <button
                key={p.id}
                type="button"
                role="radio"
                aria-checked={p.id === profil}
                onClick={() => setProfil(p.id)}
                className={cn("rounded-xl border px-3.5 py-2.5 text-left transition-colors", p.id === profil ? "border-accent/50 bg-accent/12" : "border-texte/10 bg-tuile hover:border-texte/25")}
              >
                <span className={cn("block text-[0.8125rem] font-semibold", p.id === profil && "text-accent")}>{p.nom}</span>
                <span className="mt-0.5 block text-xs text-doux">{p.texte}</span>
              </button>
            ))}
          </div>
        </section>
        <section className={carte}>
          <h3 className="titre-carte">{t("Avec Windows")}</h3>
          <div className="mt-1 divide-y divide-texte/[0.07]">
            <Ligne label={t("Lancer ONYX au démarrage")} detail={t("Coupé tant que tu ne l'actives pas.")}>
              <Switch label={t("Lancer ONYX au démarrage")} checked={demarrage} onChange={setDemarrage} />
            </Ligne>
            <Ligne label={t("Prévenir des nouvelles versions")} detail={t("Une notification de Windows, jamais en partie.")}>
              <Switch label={t("Prévenir des nouvelles versions")} checked={notifs} onChange={setNotifs} />
            </Ligne>
          </div>
        </section>
      </div>
      <div className="flex items-center justify-between gap-4">
        <p className="text-xs text-discret">{profil === "silencieux" ? t("Aucun réglage de Windows ne sera changé.") : t("ONYX te montre la liste et attend ta confirmation avant d'appliquer.")}</p>
        <PillButton className="h-10 border-accent bg-accent px-6 text-[0.8125rem] text-encre hover:bg-accent-vif" onClick={() => void termine()}>
          {t("Terminer")}
        </PillButton>
      </div>
    </div>
  );
}
