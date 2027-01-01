import { BellRing, ChevronDown, ChevronLeft, ChevronRight, ExternalLink, EyeOff, Heart, RotateCw, SlidersHorizontal, Star, Target, X } from "lucide-react";
import { motion } from "framer-motion";
import { type ReactNode, useEffect, useRef, useState } from "react";
import { Badge } from "@/components/ui/Badge";
import { BentoCard, staggerItem } from "@/components/ui/BentoCard";
import { CardImage, ImageTag } from "@/components/ui/CardImage";
import { Choice } from "@/components/ui/Choice";
import { Dialog } from "@/components/ui/Dialog";
import { IconButton } from "@/components/ui/IconButton";
import { PillButton } from "@/components/ui/PillButton";
import { PillTabs } from "@/components/ui/PillTabs";
import { SearchField } from "@/components/ui/SearchField";
import { Skeleton } from "@/components/ui/Skeleton";
import { SplitAction } from "@/components/ui/SplitAction";
import type { Offre, PageOffres } from "@/data/pages";
import type { ViewContent } from "@/data/types";
import { useGeste } from "@/hooks/useGeste";
import { usePage } from "@/hooks/usePage";
import { cn } from "@/lib/cn";
import { t } from "@/lib/langue";
import { Failure } from "./SectionView";
import { ViewShell } from "./ViewShell";

const SUIVIS = 3;
type Geste = (...morceaux: (string | number)[]) => void;

const choix = (noms: string[]) => noms.map((label, i) => ({ id: String(i), label }));
const marchands: Record<string, string> = { officielle: t("Boutique officielle"), agreee: t("Revendeur agréé") };

function CarteOffre({ o, masquable, geste, onObjectif, onMasquer }: { o: Offre; masquable: boolean; geste: Geste; onObjectif: () => void; onMasquer: () => void }) {
  return (
    <motion.article variants={staggerItem} aria-label={o.nom} className="group flex min-w-0 flex-col rounded-2xl border border-texte/[0.07] bg-carte p-3 transition-colors duration-200 hover:border-accent/35">
      <CardImage path={o.image ? `offre/${o.id}` : null} name={o.nom}>
        <span className="absolute inset-x-2 top-2 flex items-start justify-between gap-2">
          <ImageTag>{o.boutique}</ImageTag>
          {o.remise > 0 && (
            <ImageTag accent>
              <span className="font-mono tabular-nums">−{o.remise} %</span>
            </ImageTag>
          )}
        </span>
      </CardImage>
      <div className="flex flex-1 flex-col px-1 pt-3">
        <h3 className="line-clamp-2 min-h-10 text-sm leading-5 font-semibold" title={o.nom}>{o.nom}</h3>
        <p className="mt-2 flex items-baseline gap-2 font-mono tabular-nums">
          <span className={cn("font-semibold", o.prix.length > 10 ? "text-sm" : "text-xl", o.gratuit && "text-accent")}>{o.prix}</span>
          {o.barre && <s className="text-xs text-discret">{o.barre}</s>}
        </p>
        <p className={cn("mt-1 min-h-4 text-xs", o.urgent ? "font-semibold text-alerte" : "text-doux")}>{o.detail !== o.boutique && o.detail}</p>
        {o.marchand && <p className="mt-1 text-xs text-discret">{marchands[o.marchand]}</p>}
        {o.revendeur && (
          <button type="button" onClick={() => geste("revendeur", o.id)} className="mt-1 w-fit max-w-full truncate rounded text-left text-xs text-discret underline-offset-4 transition-colors hover:text-texte hover:underline">
            {t("Voir chez un revendeur de clés ↗")}
          </button>
        )}
        {o.objectif && (
          <p className={cn("mt-2 flex items-center gap-1.5 text-xs font-semibold", o.atteint ? "text-ok" : "text-accent")}>
            <Target className="size-3.5" aria-hidden="true" />
            {o.atteint ? t("Objectif atteint : {0}", o.objectif) : t("Alerte à {0}", o.objectif)}
          </p>
        )}
        <div className="mt-auto pt-3">
          {o.lien && <SplitAction label={o.gratuit ? t("Récupérer") : t("Voir l'offre")} icon={ExternalLink} size="sm" className="w-full" onClick={() => geste("ouvrir", o.id)} />}
          <div className="mt-2 flex items-center gap-1.5">
            <PillButton className="h-9 min-w-0 flex-1 px-2" onClick={() => geste("comparer", o.id)}>
              {t("Comparer")}
            </PillButton>
            {o.suivable && <IconButton icon={BellRing} label={t("Alerte prix : {0}", o.nom)} pressed={o.suivi} onClick={onObjectif} />}
            <IconButton icon={Star} label={t("Favori : {0}", o.nom)} pressed={o.favori} onClick={() => geste("favori", o.id)} />
            {masquable && <IconButton icon={EyeOff} label={t("Masquer : {0}", o.nom)} onClick={onMasquer} />}
          </div>
        </div>
      </div>
    </motion.article>
  );
}

/** Alerte prix : suivre le jeu, et si on veut un prix visé. ONYX prévient quand le prix Steam y descend. */
function DialogueObjectif({ o, geste, onClose }: { o: Offre; geste: Geste; onClose: () => void }) {
  const [texte, setTexte] = useState(o.objectifCts > 0 ? String(o.objectifCts / 100).replace(".", ",") : "");
  const cts = Math.round(Number(texte.replace(",", ".")) * 100);
  const valable = texte.trim() !== "" && Number.isFinite(cts) && cts > 0 && cts <= 100_000;
  const fin = (...g: (string | number)[]) => {
    geste(...g);
    onClose();
  };
  return (
    <form
      className="w-96 p-6"
      onSubmit={(e) => {
        e.preventDefault();
        if (valable) fin("objectif", o.id, cts);
      }}
    >
      <h2 className="titre-carte">{t("Alerte prix")}</h2>
      <p className="mt-1 truncate text-sm text-doux">{o.nom}</p>
      <label className="mt-5 block text-[0.8125rem] font-semibold" htmlFor="objectif">{t("Me prévenir à ce prix ou moins, sur Steam")}</label>
      <div className="mt-2 flex items-center gap-2 rounded-xl border border-texte/10 bg-tuile px-4 focus-within:border-accent/35">
        <input id="objectif" autoFocus inputMode="decimal" value={texte} maxLength={7} onChange={(e) => setTexte(e.target.value.replace(/[^\d.,]/g, ""))} placeholder="9,99" className="h-12 w-full bg-transparent font-mono text-xl tabular-nums outline-none placeholder:text-discret" />
        <span className="font-mono text-doux">€</span>
      </div>
      <p className="mt-2 text-xs leading-relaxed text-discret">{t("Sans prix, ONYX te prévient à chaque nouvelle promotion. Il vérifie quand il est ouvert ou en veille.")}</p>
      <div className="mt-5 flex flex-wrap items-center gap-2">
        <button type="submit" disabled={!valable} className="h-10 rounded-full bg-accent px-5 text-[0.8125rem] font-semibold text-encre transition-opacity disabled:opacity-40">{t("Poser l'alerte")}</button>
        {!o.suivi && <PillButton className="h-10" onClick={() => fin("suivi", o.id)}>{t("Toute promotion")}</PillButton>}
        {o.objectifCts > 0 && <PillButton className="h-10" onClick={() => fin("objectif", o.id, 0)}>{t("Retirer le prix visé")}</PillButton>}
        {o.suivi && <PillButton className="h-10" onClick={() => fin("suivi", o.id)}>{t("Ne plus suivre")}</PillButton>}
      </div>
    </form>
  );
}

function Filtre({ titre, children }: { titre: string; children: ReactNode }) {
  return (
    <div className="grid gap-2 @2xl:grid-cols-[7.5rem_1fr]">
      <h3 className="pt-1.5 text-[0.8125rem] font-semibold text-doux">{titre}</h3>
      <div className="min-w-0">{children}</div>
    </div>
  );
}

function Filtres({ d, geste }: { d: PageOffres; geste: Geste }) {
  return (
    <BentoCard className="gap-5">
      {d.boutiques && (
        <Filtre titre={t("Boutiques")}>
          <div className="flex flex-wrap gap-1.5">
            {d.boutiques.map((b) => (
              <button
                key={b.cle}
                type="button"
                aria-pressed={b.active}
                onClick={() => geste("boutique", b.cle)}
                className={cn("h-8 rounded-full border px-3 text-xs font-semibold transition-colors duration-200", b.active ? "border-accent/35 bg-accent/12 text-accent" : "border-texte/[0.07] bg-tuile text-doux hover:text-texte")}
              >
                {b.nom}
                {b.us && <span className="ml-1.5 font-normal opacity-75">{t("prix US")}</span>}
              </button>
            ))}
          </div>
          <div className="mt-2.5 flex gap-4 text-xs font-semibold text-accent">
            <button type="button" className="hover:underline" onClick={() => geste("boutiques", "toutes")}>{t("Tout cocher")}</button>
            <button type="button" className="hover:underline" onClick={() => geste("boutiques", "aucune")}>{t("Tout décocher")}</button>
          </div>
        </Filtre>
      )}
      {d.categories && (
        <Filtre titre={t("Catégorie")}>
          <Choice label={t("Catégorie")} options={choix(d.categories)} value={String(d.categorie)} onChange={(i) => geste("categorie", i)} />
        </Filtre>
      )}
      {d.plateformes && (
        <Filtre titre={t("Plateforme")}>
          <Choice label={t("Plateforme")} options={choix(d.plateformes)} value={String(d.plateforme)} onChange={(i) => geste("plateforme", i)} />
        </Filtre>
      )}
      {d.tris && (
        <Filtre titre={t("Tri")}>
          <Choice label={t("Tri")} options={choix(d.tris)} value={String(d.tri)} onChange={(i) => geste("tri", i)} />
        </Filtre>
      )}
      {d.modes && (
        <Filtre titre={t("Offres")}>
          <Choice label={t("Offres")} options={choix(d.modes)} value={String(d.mode)} onChange={(i) => geste("mode", i)} />
        </Filtre>
      )}
      {d.masques.length > 0 && (
        <Filtre titre={t("Jeux masqués")}>
          <ul className="flex flex-wrap gap-1.5">
            {d.masques.map((m) => (
              <li key={m.id}>
                <PillButton title={m.raison} aria-label={t("Réafficher {0}", m.nom)} onClick={() => geste("demasquer", m.id)}>
                  <span className="max-w-48 truncate">{m.nom}</span>
                  <X className="size-3.5" aria-hidden="true" />
                </PillButton>
              </li>
            ))}
            <li>
              <PillButton tone="accent" onClick={() => geste("demasquer-tout")}>{t("Tout réafficher")}</PillButton>
            </li>
          </ul>
        </Filtre>
      )}
    </BentoCard>
  );
}

export function BonsPlansView(_: { content: ViewContent | undefined }) {
  const { donnees: d, setDonnees, echec, relire } = usePage<PageOffres>("bons-plans");
  const geste = useGeste<PageOffres>("bon-plan", setDonnees);
  const [texte, setTexte] = useState("");
  const [ouvert, setOuvert] = useState(false);
  const [dialogue, setDialogue] = useState<{ genre: "objectif" | "masquer"; o: Offre } | null>(null);
  const envoye = useRef("");
  const haut = useRef<HTMLDivElement>(null);

  // La recherche peut changer depuis une autre page (« Voir le bon plan ») ; la réponse à notre propre frappe, elle, n'écrase rien.
  const recherche = d?.recherche;
  useEffect(() => {
    if (recherche === undefined || recherche === envoye.current) return;
    envoye.current = recherche;
    setTexte(recherche);
  }, [recherche]);
  useEffect(() => {
    if (!d || texte === envoye.current) return;
    const attente = setTimeout(() => {
      envoye.current = texte;
      geste("cherche", texte);
    }, 450);
    return () => clearTimeout(attente);
  }, [texte, d, geste]);

  const recherchePage = <SearchField value={texte} onChange={setTexte} label={t("Chercher un jeu")} />;
  const titre = { title: t("Bons plans"), subtitle: t("Repère les offres, compare les prix et garde tes jeux à l'œil."), aside: recherchePage };

  if (!d)
    return (
      <ViewShell {...titre}>
        {echec ? <Failure text={echec} onRetry={relire} /> : <Attente />}
      </ViewShell>
    );

  const actives = d.boutiques?.filter((b) => b.active) ?? [];
  const officielles = d.boutiques ? actives.length > 0 && actives.every((b) => b.type === "officielle") && d.revendeurs !== true : d.revendeurs === false;
  const filtresActifs = (d.boutiques && actives.length < d.boutiques.length ? 1 : 0) + [d.categories && d.categorie, d.plateformes && d.plateforme, d.tris && d.tri, d.modes && d.mode].filter(Boolean).length;
  const aFiltres = Boolean(d.boutiques || d.categories || d.plateformes || d.tris || d.masques.length);
  const page = (sens: "prec" | "suiv") => {
    geste("page", sens);
    haut.current?.scrollIntoView({ block: "start" });
  };

  return (
    <ViewShell {...titre}>
      <div ref={haut} className="flex scroll-mt-4 flex-wrap items-center justify-between gap-3">
        <PillTabs label={t("Bons plans")} tabs={d.onglets.map((o, i) => ({ id: String(i), label: o.nom, count: o.nombre }))} value={String(d.onglet)} onChange={(i) => geste("onglet", i)} />
        {d.onglet === SUIVIS && (
          <div className="flex flex-wrap gap-2">
            <PillButton tone="accent" disabled={d.verifie} onClick={() => geste("verifier")}>
              <RotateCw className={cn("size-3.5", d.verifie && "animate-spin")} aria-hidden="true" />
              {t("Vérifier les prix")}
            </PillButton>
            <PillButton onClick={() => geste("installes")}>{t("Mes jeux installés")}</PillButton>
            <PillButton onClick={() => geste("souhaits")}>{t("Souhaits Steam")}</PillButton>
            <PillButton onClick={() => geste("souhaits-gog")}>{t("Souhaits GOG")}</PillButton>
          </div>
        )}
      </div>

      {(d.tranches || aFiltres || d.revendeurs !== null) && (
        <div className="flex flex-wrap items-center gap-x-4 gap-y-2">
          {d.tranches && <Choice label={t("Budget")} options={choix(d.tranches)} value={String(d.tranche)} onChange={(i) => geste("tranche", i)} />}
          <div className="ml-auto flex flex-wrap gap-2">
            {(d.boutiques || d.revendeurs !== null) && (
              <PillButton
                aria-pressed={officielles}
                tone={officielles ? "accent" : "neutre"}
                title={officielles ? t("Cliquer pour inclure les revendeurs de clés") : t("Cliquer pour ne garder que les boutiques officielles")}
                onClick={() => {
                  geste("revendeurs", officielles ? 1 : 0);
                  if (d.boutiques) geste("boutiques", officielles ? "toutes" : "officielles");
                }}
              >
                {officielles ? t("Boutiques officielles uniquement") : t("Revendeurs de clés inclus")}
              </PillButton>
            )}
            {aFiltres && (
              <PillButton aria-expanded={ouvert} tone={filtresActifs ? "accent" : "neutre"} onClick={() => setOuvert(!ouvert)}>
                <SlidersHorizontal className="size-3.5" aria-hidden="true" />
                {t("Filtres")}
                {d.boutiques && <span className="font-mono font-normal tabular-nums opacity-80">{actives.length}/{d.boutiques.length}</span>}
                {filtresActifs > 0 && <span className="grid size-4.5 place-items-center rounded-full bg-accent font-mono text-[0.625rem] text-encre tabular-nums">{filtresActifs}</span>}
                <ChevronDown className={cn("size-3.5 transition-transform duration-200", ouvert && "rotate-180")} aria-hidden="true" />
              </PillButton>
            )}
          </div>
        </div>
      )}
      {ouvert && aFiltres && <Filtres d={d} geste={geste} />}

      {d.info && <p role="status" className="text-[0.8125rem] text-doux">{d.info}</p>}
      {echec && <Failure text={echec} onRetry={relire} />}

      {d.occupe ? (
        <Attente />
      ) : d.cartes.length === 0 ? (
        <BentoCard className="items-center gap-4 py-12 text-center">
          <p className="max-w-[48ch] text-sm leading-relaxed text-doux">{d.vide ?? t("Aucune offre ne correspond.")}</p>
          {d.erreur ? (
            <PillButton tone="accent" onClick={() => geste("reessayer")}>{t("Réessayer")}</PillButton>
          ) : (
            texte !== "" && <PillButton onClick={() => setTexte("")}>{t("Effacer la recherche")}</PillButton>
          )}
        </BentoCard>
      ) : (
        <div key={`${d.onglet}-${d.page}`} className="grid gap-4 @md:grid-cols-2 @3xl:grid-cols-3 @5xl:grid-cols-4">
          {d.cartes.map((o) => (
            <CarteOffre key={o.id} o={o} masquable={d.masquable} geste={geste} onObjectif={() => setDialogue({ genre: "objectif", o })} onMasquer={() => setDialogue({ genre: "masquer", o })} />
          ))}
        </div>
      )}

      {(d.precedente || d.suivante) && (
        <nav aria-label={t("Pages")} className="flex items-center justify-center gap-4 border-t border-texte/[0.07] pt-5">
          <PillButton className="h-10 px-4 disabled:opacity-35" disabled={!d.precedente} onClick={() => page("prec")}>
            <ChevronLeft className="size-4" aria-hidden="true" />
            {t("Précédent")}
          </PillButton>
          <span className="font-mono text-[0.8125rem] text-doux tabular-nums">{t("Page {0}", d.page)}</span>
          <PillButton className="h-10 px-4 disabled:opacity-35" disabled={!d.suivante} onClick={() => page("suiv")}>
            {t("Suivant")}
            <ChevronRight className="size-4" aria-hidden="true" />
          </PillButton>
        </nav>
      )}

      {d.sponsor && (
        <BentoCard className="flex-row items-center gap-4">
          <div className="min-w-0 flex-1">
            <p className="text-[0.6875rem] font-semibold text-discret uppercase">{t("Sponsorisé")} · {d.sponsor.annonceur}</p>
            <p className="mt-1 text-sm font-semibold">{d.sponsor.titre}</p>
            <p className="mt-0.5 text-[0.8125rem] text-doux">{d.sponsor.texte}</p>
          </div>
          <PillButton onClick={() => geste("partenaire")}>{t("Découvrir")}</PillButton>
          <IconButton icon={X} label={t("Masquer")} onClick={() => geste("sponsor-masquer")} />
        </BentoCard>
      )}

      <footer className="flex flex-wrap items-center gap-x-4 gap-y-2 text-xs text-discret">
        <span>{t("Prix relevés par :")}</span>
        {d.sources.map((s, i) => (
          <button key={s} type="button" onClick={() => geste("source", i)} className="underline-offset-4 transition-colors hover:text-texte hover:underline">{s}</button>
        ))}
        {d.mention && <Badge>{d.mention}</Badge>}
        {d.soutien && (
          <PillButton onClick={() => geste("soutenir")}>
            <Heart className="size-3.5 text-accent" aria-hidden="true" />
            {t("Soutenir ONYX")}
          </PillButton>
        )}
      </footer>

      <Dialog open={dialogue !== null} onClose={() => setDialogue(null)} label={dialogue?.genre === "masquer" ? t("Masquer") : t("Alerte prix")}>
        {dialogue?.genre === "objectif" && <DialogueObjectif o={dialogue.o} geste={geste} onClose={() => setDialogue(null)} />}
        {dialogue?.genre === "masquer" && (
          <div className="w-96 p-6">
            <h2 className="titre-carte">{t("Masquer")}</h2>
            <p className="mt-1 truncate text-sm text-doux">{dialogue.o.nom}</p>
            <p className="mt-4 text-[0.8125rem] leading-relaxed text-doux">{t("Le jeu ne sera plus proposé. Tu peux le réafficher depuis « Filtres ».")}</p>
            <div className="mt-5 flex flex-wrap gap-2">
              {(["deja", "pas"] as const).map((raison) => (
                <PillButton
                  key={raison}
                  className="h-10"
                  onClick={() => {
                    geste("masquer", dialogue.o.id, raison);
                    setDialogue(null);
                  }}
                >
                  {raison === "deja" ? t("Je l'ai déjà") : t("Pas pour moi")}
                </PillButton>
              ))}
            </div>
          </div>
        )}
      </Dialog>
    </ViewShell>
  );
}

function Attente() {
  return (
    <div role="status" aria-label={t("Chargement")} className="grid gap-4 @md:grid-cols-2 @3xl:grid-cols-3 @5xl:grid-cols-4">
      {Array.from({ length: 8 }, (_, i) => (
        <Skeleton key={i} className="h-80 rounded-2xl" />
      ))}
    </div>
  );
}
