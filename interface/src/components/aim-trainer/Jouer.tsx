import { useCallback, useEffect, useMemo, useState } from "react";
import { type Rang as R, rangDe } from "@/aim/analyse";
import { useDonnees } from "@/aim/base";
import type { Mode } from "@/aim/types";
import { lance, paliersDe, themeActif, tousLesModes, useAim } from "@/aim/useAim";
import { PillButton } from "@/components/ui/PillButton";
import { PillTabs } from "@/components/ui/PillTabs";
import { SearchField } from "@/components/ui/SearchField";
import { CATEGORIES } from "@/data/modesVisee";
import { t } from "@/lib/langue";
import { Banniere } from "./Banniere";
import { CarteMode } from "./CarteMode";
import { Inspecteur } from "./Inspecteur";

const simple = (s: string) => s.normalize("NFD").replace(/[\u0300-\u036f]/g, "").toLowerCase();

const joue = (m: Mode) => {
  const { difficulte, duree } = useAim.getState();
  lance(m, difficulte, duree ?? m.duree);
};

export function Jouer() {
  const { modes: persos, packs, parties } = useDonnees();
  const { choisi, difficulte, favoris, reglages, etoile } = useAim();
  const [filtre, setFiltre] = useState("tous");
  const [cherche, setCherche] = useState("");
  const modes = useMemo(() => tousLesModes(persos, packs), [persos, packs]);
  const theme = themeActif(reglages, packs);

  const garde = useCallback(
    (m: Mode, f: string) => f === "tous" || (f === "favoris" ? favoris.includes(m.id) : f === "perso" ? persos.some((p) => p.id === m.id) : m.categorie === f),
    [favoris, persos],
  );
  const onglets = useMemo(
    () =>
      [{ id: "tous", label: t("Tous") }, ...CATEGORIES.map((c) => ({ id: c.id as string, label: c.nom })), { id: "favoris", label: t("Favoris") }, { id: "perso", label: t("Mes modes") }].map((o) => ({
        ...o,
        count: modes.filter((m) => garde(m, o.id)).length,
      })),
    [modes, garde],
  );
  const q = simple(cherche.trim());
  const vus = modes.filter((m) => garde(m, filtre) && (!q || simple(`${m.nom} ${m.description}`).includes(q)));

  const rangs = useMemo(() => {
    const r = new Map<string, R>();
    for (const p of parties) {
      const paliers = p.complete ? paliersDe(p.modeId, p.difficulte) : null;
      if (paliers) r.set(p.modeId, Math.max(r.get(p.modeId) ?? -1, rangDe(p.score, p.secondes, paliers)) as R);
    }
    return r;
  }, [parties]);

  const mode = modes.find((m) => m.id === choisi) ?? modes[0]!;
  useEffect(() => {
    const clavier = (e: KeyboardEvent) => {
      if (e.code !== "Enter" || e.repeat || e.defaultPrevented || useAim.getState().session) return;
      // Entrée sur un bouton garde son sens, sauf sur la carte déjà choisie.
      const el = (e.target as HTMLElement).closest("button, input, select, textarea, dialog, a");
      if (el && !(el.closest("article") && el.getAttribute("aria-label") === mode.nom && el.getAttribute("aria-pressed") === "true")) return;
      e.preventDefault();
      joue(mode);
    };
    window.addEventListener("keydown", clavier);
    return () => window.removeEventListener("keydown", clavier);
  }, [mode]);

  const choisit = useCallback((id: string) => useAim.setState({ choisi: id }), []);

  return (
    <div className="flex min-h-0 flex-1">
      <div className="@container min-w-0 flex-1 overflow-y-auto px-6 pt-1 pb-24">
        <div className="flex flex-col gap-4">
          <Banniere />
          <div className="flex flex-wrap items-center justify-between gap-3">
            <PillTabs label={t("Filtrer les modes")} tabs={onglets} value={filtre} onChange={setFiltre} className="[&_button]:gap-1 [&_button]:px-2 [&_button]:text-xs [&_button>span]:px-1" />
            <SearchField value={cherche} onChange={setCherche} label={t("Chercher un mode")} />
          </div>
          {vus.length > 0 ? (
            <div className="grid grid-cols-1 gap-4 @md:grid-cols-2 @2xl:grid-cols-3 @5xl:grid-cols-4 @7xl:grid-cols-5">
              {vus.map((m) => (
                <CarteMode key={m.id} mode={m} choisi={m.id === mode.id} favori={favoris.includes(m.id)} difficulte={difficulte} rang={rangs.get(m.id) ?? -1} theme={theme} couleur={reglages.couleur} surChoisit={choisit} surLance={joue} surEtoile={etoile} />
              ))}
            </div>
          ) : (
            <div className="grid place-items-center gap-4 rounded-2xl border border-texte/10 bg-carte px-6 py-14 text-center">
              <p className="max-w-sm text-sm text-doux">
                {q ? t("Aucun mode ne correspond à « {0} ».", cherche.trim()) : filtre === "favoris" ? t("Aucun favori. L'étoile d'une carte l'ajoute ici.") : t("Aucun mode à toi. Crée le premier dans le studio.")}
              </p>
              {q ? <PillButton onClick={() => { setCherche(""); setFiltre("tous"); }}>{t("Tout afficher")}</PillButton> : filtre === "perso" && <PillButton tone="accent" onClick={() => useAim.setState({ onglet: "studio" })}>{t("Créer un mode")}</PillButton>}
            </div>
          )}
        </div>
      </div>
      <Inspecteur mode={mode} className="mr-4 mb-4 flex w-80 shrink-0 flex-col overflow-hidden rounded-2xl border border-texte/10 bg-carte min-[1600px]:w-96" />
    </div>
  );
}
