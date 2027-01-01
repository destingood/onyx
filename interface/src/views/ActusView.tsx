import { ArrowUpRight, Gamepad2, RotateCw, Star, Tag } from "lucide-react";
import { motion } from "framer-motion";
import { type ReactNode, useEffect, useMemo, useState } from "react";
import { BentoCard, staggerItem } from "@/components/ui/BentoCard";
import { CardImage, ImageTag } from "@/components/ui/CardImage";
import { Choice } from "@/components/ui/Choice";
import { IconButton } from "@/components/ui/IconButton";
import { PillButton } from "@/components/ui/PillButton";
import { PillTabs } from "@/components/ui/PillTabs";
import { SearchField } from "@/components/ui/SearchField";
import { Skeleton } from "@/components/ui/Skeleton";
import { SplitAction } from "@/components/ui/SplitAction";
import type { Actu, PageActus } from "@/data/pages";
import type { ViewContent } from "@/data/types";
import { useAppState } from "@/hooks/useAppState";
import { useGeste } from "@/hooks/useGeste";
import { usePage } from "@/hooks/usePage";
import { cn } from "@/lib/cn";
import { ask, inOnyx } from "@/lib/host";
import { t } from "@/lib/langue";
import { Failure } from "./SectionView";
import { ViewShell } from "./ViewShell";

const PAR_LOT = 24;
const themes: Record<NonNullable<Actu["theme"]>, string> = {
  patch: t("Patch & Perf"),
  pilotes: t("Drivers GPU"),
  materiel: t("Hardware"),
  sorties: t("Sorties"),
  promos: t("Bons plans"),
};
const langues = [
  { id: "fr", label: "FR" },
  { id: "en", label: "EN" },
  { id: "toutes", label: t("Toutes") },
];
const sansAccent = (s: string) => s.normalize("NFD").replace(/\p{M}/gu, "").toLowerCase();

/** Ce qu'on peut faire d'un titre qui parle d'un jeu : voir son prix, ou l'ouvrir s'il est installé. */
function ActionsJeu({ a }: { a: Actu }) {
  const { run, notify } = useAppState();
  if (!a.jeu) return null;
  const jeu = a.jeu;
  const offre = async () => {
    if (!inOnyx) return notify(t("Démonstration : rien n'est ouvert ni enregistré."));
    try {
      await ask("bon-plan", { nom: "onglet|0" });
      await ask("bon-plan", { nom: `cherche|${jeu.slice(0, 80)}` });
      run({ type: "view", view: "bons-plans" });
    } catch (e) {
      notify((e as Error).message);
    }
  };
  return (
    <div className="flex flex-wrap gap-1.5">
      {a.installe && (
        <PillButton onClick={() => run({ type: "view", view: "jeux" })}>
          <Gamepad2 className="size-3.5" aria-hidden="true" />
          {t("Ouvrir dans Mes jeux")}
        </PillButton>
      )}
      {!a.installe && (
        <PillButton onClick={offre}>
          <Tag className="size-3.5" aria-hidden="true" />
          {t("Voir le bon plan")}
        </PillButton>
      )}
    </div>
  );
}

function Badges({ a }: { a: Actu }) {
  return (
    <>
      {a.nouveau && <ImageTag accent>{t("Nouveau")}</ImageTag>}
      {a.theme && <ImageTag>{themes[a.theme]}</ImageTag>}
      {a.langue && <ImageTag>{a.langue.toUpperCase()}</ImageTag>}
    </>
  );
}

function Provenance({ a, children }: { a: Actu; children?: ReactNode }) {
  return (
    <p className="flex min-w-0 items-center gap-2 text-xs text-doux">
      <span aria-hidden="true" className={cn("size-1.5 shrink-0 rounded-full", a.suivi ? "bg-accent" : "bg-discret")} />
      <span className="truncate font-semibold">{a.source}</span>
      {a.age && <span className="shrink-0 text-discret">{a.age}</span>}
      {children}
    </p>
  );
}

function ALaUne({ a, onOuvre, onFavori }: { a: Actu; onOuvre: () => void; onFavori: () => void }) {
  return (
    <BentoCard className="group overflow-hidden p-0">
      <div className="grid @3xl:grid-cols-[1.15fr_1fr]">
        <div className="p-3">
          <CardImage path={a.image ? `actu/${a.id}` : null} name={a.jeu ?? a.source} />
        </div>
        <div className="flex flex-col items-start gap-4 p-5 @3xl:pl-3">
          <div className="flex flex-wrap gap-1.5">
            <ImageTag accent>{t("À la une")}</ImageTag>
            <Badges a={a} />
          </div>
          <h2 className="line-clamp-4 text-[clamp(1.125rem,2.2cqw,1.625rem)] leading-snug font-semibold text-balance" title={a.titre}>{a.titre}</h2>
          <Provenance a={a} />
          <div className="mt-auto flex flex-wrap items-center gap-2">
            <SplitAction label={t("Lire l'article")} icon={ArrowUpRight} size="sm" className="min-w-48" onClick={onOuvre} />
            <IconButton icon={Star} label={t("Favori : {0}", a.titre)} pressed={a.favori} onClick={onFavori} className="size-10" />
            <ActionsJeu a={a} />
          </div>
        </div>
      </div>
    </BentoCard>
  );
}

function CarteActu({ a, onOuvre, onFavori }: { a: Actu; onOuvre: () => void; onFavori: () => void }) {
  return (
    <motion.article variants={staggerItem} className="group flex min-w-0 flex-col rounded-2xl border border-texte/[0.07] bg-carte p-3 transition-colors duration-200 hover:border-accent/35">
      <button type="button" onClick={onOuvre} className="rounded-xl text-left" aria-label={t("Lire : {0}", a.titre)}>
        <CardImage path={a.image ? `actu/${a.id}` : null} name={a.jeu ?? a.source}>
          <span className="absolute inset-x-2 top-2 flex flex-wrap gap-1.5">
            <Badges a={a} />
          </span>
        </CardImage>
        <span className="mt-3 line-clamp-3 min-h-[3.75rem] px-1 text-sm leading-5 font-semibold" title={a.titre}>{a.titre}</span>
      </button>
      <div className="mt-auto flex flex-col gap-2.5 px-1 pt-3">
        <ActionsJeu a={a} />
        <div className="flex items-center justify-between gap-2">
          <Provenance a={a} />
          <IconButton icon={Star} label={t("Favori : {0}", a.titre)} pressed={a.favori} onClick={onFavori} className="bg-transparent" />
        </div>
      </div>
    </motion.article>
  );
}

export function ActusView(_: { content: ViewContent | undefined }) {
  const { run } = useAppState();
  const { donnees: d, setDonnees, echec, relire } = usePage<PageActus>("actus");
  const geste = useGeste<PageActus>("actu", setDonnees);
  const [onglet, setOnglet] = useState("toutes");
  const [theme, setTheme] = useState("tous");
  const [source, setSource] = useState("");
  const [texte, setTexte] = useState("");
  const [montrees, setMontrees] = useState(PAR_LOT);

  useEffect(() => setMontrees(PAR_LOT), [onglet, theme, source, texte, d?.langue]);
  // Un site de l'autre langue n'est plus lu : le filtre ne doit pas vider la page sans le dire.
  useEffect(() => setSource(""), [d?.langue]);

  const sources = useMemo(() => [...new Set((d?.cartes ?? []).map((a) => a.source))].sort((a, b) => a.localeCompare(b)), [d]);
  const visibles = useMemo(() => {
    if (!d) return [];
    const mots = sansAccent(texte).split(/\s+/).filter(Boolean);
    const base = onglet === "favoris" ? d.favoris : onglet === "moi" ? d.cartes.filter((a) => a.jeu !== null) : d.cartes;
    return base.filter((a) => (theme === "tous" || a.theme === theme) && (!source || a.source === source) && mots.every((m) => sansAccent(`${a.titre} ${a.source}`).includes(m)));
  }, [d, onglet, theme, source, texte]);

  const entete = (
    <>
      <SearchField value={texte} onChange={setTexte} label={t("Chercher dans les titres")} />
      <div className="flex items-center gap-3">
        <PillButton className="h-10 px-5 text-[0.8125rem]" disabled={!d || d.occupe} onClick={() => geste("actualiser")}>
          <RotateCw className={cn("size-4 text-accent", d?.occupe && "animate-spin")} aria-hidden="true" />
          {d?.occupe ? t("Mise à jour…") : t("Actualiser")}
        </PillButton>
        {d?.maj && <span className="text-xs text-discret">{d.maj}</span>}
      </div>
    </>
  );
  const titre = { title: t("Actus"), subtitle: t("Les titres du jour, et les nouvelles de tes jeux."), aside: entete };
  if (!d) return <ViewShell {...titre}>{echec ? <Failure text={echec} onRetry={relire} /> : <Attente />}</ViewShell>;

  const filtree = theme !== "tous" || source !== "" || texte !== "";
  const une = onglet !== "favoris" && !filtree ? (visibles.find((a) => a.id === d.une) ?? visibles[0]) : undefined;
  const grille = visibles.filter((a) => a !== une);
  const actions = (a: Actu) => ({ a, onOuvre: () => geste("ouvrir", a.id), onFavori: () => geste("favori", a.id) });

  return (
    <ViewShell {...titre}>
      <div className="flex flex-wrap items-center justify-between gap-3">
        <PillTabs
          label={t("Actus")}
          tabs={[
            { id: "moi", label: t("Pour toi") },
            { id: "toutes", label: t("Toutes") },
            { id: "favoris", label: t("Favoris"), count: d.favoris.length },
          ]}
          value={onglet}
          onChange={setOnglet}
        />
        <div className="flex flex-wrap items-center gap-3">
          <Choice label={t("Langue")} options={langues} value={d.langue} onChange={(l) => geste("langue", l)} />
          <select
            aria-label={t("Site")}
            value={source}
            onChange={(e) => setSource(e.target.value)}
            className="h-8 max-w-48 rounded-full border border-texte/10 bg-tuile px-3 text-xs font-semibold text-texte [color-scheme:dark] outline-none focus-visible:border-accent"
          >
            <option value="">{t("Tous les sites")}</option>
            {sources.map((s) => (
              <option key={s} value={s}>{s}</option>
            ))}
          </select>
        </div>
      </div>
      <Choice label={t("Catégorie")} options={[{ id: "tous", label: t("Tous les thèmes") }, ...Object.entries(themes).map(([id, label]) => ({ id, label }))]} value={theme} onChange={setTheme} />

      {echec && <Failure text={echec} onRetry={relire} />}
      {d.occupe && d.cartes.length === 0 && onglet !== "favoris" ? (
        <Attente />
      ) : visibles.length === 0 ? (
        <BentoCard className="items-center gap-4 py-12 text-center">
          <p className="max-w-[48ch] text-sm leading-relaxed text-doux">
            {d.erreur && onglet !== "favoris"
              ? t("Aucun site n'a répondu. Vérifie ta connexion, puis actualise.")
              : filtree
                ? t("Aucun titre ne correspond à ces filtres.")
                : onglet === "favoris"
                  ? t("Touche l'étoile d'un titre pour le retrouver ici.")
                  : t("Aucun titre ne parle de tes jeux aujourd'hui. Suis un jeu dans Bons plans pour recevoir ses nouvelles officielles.")}
          </p>
          {filtree ? (
            <PillButton
              onClick={() => {
                setTheme("tous");
                setSource("");
                setTexte("");
              }}
            >
              {t("Effacer les filtres")}
            </PillButton>
          ) : (
            onglet === "moi" && <PillButton tone="accent" onClick={() => run({ type: "view", view: "bons-plans" })}>{t("Ouvrir Bons plans")}</PillButton>
          )}
        </BentoCard>
      ) : (
        <>
          {une && <ALaUne key={une.id} {...actions(une)} />}
          <div className="grid gap-4 @md:grid-cols-2 @3xl:grid-cols-3 @5xl:grid-cols-4">
            {grille.slice(0, montrees).map((a) => (
              <CarteActu key={a.id} {...actions(a)} />
            ))}
          </div>
          {grille.length > montrees && (
            <div className="flex items-center justify-center gap-4 border-t border-texte/[0.07] pt-5">
              <PillButton className="h-10 px-5" onClick={() => setMontrees((n) => n + PAR_LOT)}>{t("Charger plus")}</PillButton>
              <span className="font-mono text-xs text-discret tabular-nums">{montrees} / {grille.length}</span>
            </div>
          )}
        </>
      )}
    </ViewShell>
  );
}

function Attente() {
  return (
    <div role="status" aria-label={t("Chargement")} className="grid gap-4 @md:grid-cols-2 @3xl:grid-cols-3 @5xl:grid-cols-4">
      <Skeleton className="col-span-full h-64 rounded-2xl" />
      {Array.from({ length: 8 }, (_, i) => (
        <Skeleton key={i} className="h-64 rounded-2xl" />
      ))}
    </div>
  );
}
