import { ArrowLeft, Check, Gamepad2, Heart, Play, Plus, Search, SlidersHorizontal, X } from "lucide-react";
import { useState } from "react";
import { Area, AreaChart, ResponsiveContainer, YAxis } from "recharts";
import { Badge } from "@/components/ui/Badge";
import { BentoCard } from "@/components/ui/BentoCard";
import { HatchGauge } from "@/components/ui/HatchGauge";
import { PillButton } from "@/components/ui/PillButton";
import { Skeleton } from "@/components/ui/Skeleton";
import { SplitAction } from "@/components/ui/SplitAction";
import type { FicheJeu, Jeu, PageJeux } from "@/data/pages";
import type { ViewContent } from "@/data/types";
import { useAppState } from "@/hooks/useAppState";
import { usePage } from "@/hooks/usePage";
import { cn } from "@/lib/cn";
import { ask, inOnyx } from "@/lib/host";
import { t } from "@/lib/langue";
import { Failure, Section } from "./SectionView";
import { ViewShell } from "./ViewShell";

const sansAccent = (s: string) => s.normalize("NFD").replace(/\p{M}/gu, "").toLowerCase();

/** Jaquette d'ONYX. Sans image, une tuile avec l'initiale : jamais un cadre cassé. */
function Jaquette({ jeu, className }: { jeu: Jeu; className?: string }) {
  const [absente, setAbsente] = useState(!inOnyx);
  return (
    <span className={cn("relative block aspect-[2/3] overflow-hidden rounded-xl bg-tuile", className)}>
      {absente ? (
        <span aria-hidden="true" className="grid size-full place-items-center font-display text-4xl font-extrabold text-trait">{jeu.nom.charAt(0).toUpperCase()}</span>
      ) : (
        <img src={`/jaquette/${encodeURIComponent(jeu.cle)}.jpg`} alt="" loading="lazy" decoding="async" onError={() => setAbsente(true)} className="size-full object-cover transition-transform duration-300 ease-sortie group-hover:scale-[1.03]" />
      )}
    </span>
  );
}

function Favori({ jeu, onChange, className }: { jeu: Jeu; onChange: (on: boolean) => void; className?: string }) {
  return (
    <button
      type="button"
      aria-pressed={jeu.favori}
      aria-label={t("Favori : {0}", jeu.nom)}
      onClick={() => onChange(!jeu.favori)}
      className={cn("grid size-9 place-items-center rounded-full bg-fond/85 transition-colors duration-200", jeu.favori ? "text-accent" : "text-doux hover:text-texte", className)}
    >
      <Heart className={cn("size-4", jeu.favori && "fill-current")} aria-hidden="true" />
    </button>
  );
}

function Fiche({ jeu, onRetour, onFavori }: { jeu: Jeu; onRetour: () => void; onFavori: (on: boolean) => void }) {
  const { run, notify } = useAppState();
  const { donnees: f, echec, relire } = usePage<FicheJeu>("jeu", jeu.cle);
  const demande = (cmd: "jouer" | "options-jeu") => {
    if (!inOnyx) return notify(t("Démonstration : rien n'est lancé."));
    ask(cmd, { nom: jeu.cle }).catch((e: Error) => notify(e.message));
  };
  return (
    <ViewShell
      title={jeu.nom}
      subtitle={[jeu.boutique, jeu.temps && t("{0} de jeu suivies par ONYX", jeu.temps)].filter(Boolean).join(" · ")}
      aside={
        <PillButton className="h-10 px-5 text-[0.8125rem]" onClick={onRetour}>
          <ArrowLeft className="size-4 text-accent" aria-hidden="true" />
          {t("Mes jeux")}
        </PillButton>
      }
    >
      <div className="grid items-start gap-4 @2xl:grid-cols-[14rem_1fr]">
        <div className="group flex flex-col gap-3">
          <Jaquette jeu={jeu} className="mx-auto w-full max-w-56" />
          <div className="flex items-center gap-2">
            <SplitAction label={t("Jouer")} icon={Play} size="sm" shimmer onClick={() => demande("jouer")} className="flex-1" />
            <Favori jeu={jeu} onChange={onFavori} className="size-10 bg-tuile" />
          </div>
          <PillButton className="h-10" onClick={() => demande("options-jeu")}>
            <SlidersHorizontal className="size-3.5" aria-hidden="true" />
            {t("Options et jaquette")}
          </PillButton>
        </div>
        {echec ? (
          <Failure text={echec} onRetry={relire} />
        ) : !f ? (
          <div className="flex flex-col gap-4">
            <Skeleton className="h-52 rounded-2xl" />
            <Skeleton className="h-52 rounded-2xl" />
          </div>
        ) : (
          <div className="flex min-w-0 flex-col gap-4">
            <BentoCard title={t("Préparation du jeu")} aside={<span className="font-mono text-sm tabular-nums">{f.points}/{f.surPoints}</span>}>
              <HatchGauge value={(f.points / f.surPoints) * 100} label={t("Points vérifiés")} />
              <ul className="mt-4 grid gap-2.5 @4xl:grid-cols-2">
                {f.sante.map((p) => (
                  <li key={p.id} className="flex min-h-12 items-center gap-3 rounded-xl bg-tuile px-4 py-2 text-[0.8125rem]">
                    {p.ok ? <Check className="size-4 shrink-0 text-ok" aria-hidden="true" /> : <X className="size-4 shrink-0 text-alerte" aria-hidden="true" />}
                    <span className="flex-1">{p.texte}</span>
                    {!p.ok && (
                      <PillButton className="bg-carte" onClick={() => run(p.outil ? { type: "host", cmd: "outil", nom: p.outil } : { type: "view", view: "optimiser" })}>{t("Ouvrir")}</PillButton>
                    )}
                  </li>
                ))}
              </ul>
            </BentoCard>
            <BentoCard title={t("Performances en jeu")}>
              {f.fps === null ? (
                <div className="flex flex-wrap items-center justify-between gap-4">
                  <p className="text-sm text-doux">{t("Aucune partie mesurée. Le compteur d'ONYX relève les FPS pendant que tu joues.")}</p>
                  <PillButton tone="accent" onClick={() => run({ type: "host", cmd: "outil", nom: "fps-direct" })}>{t("Ouvrir le compteur")}</PillButton>
                </div>
              ) : (
                <div className="grid items-center gap-5 @4xl:grid-cols-[auto_1fr]">
                  <dl className="flex gap-8">
                    <div>
                      <dt className="text-xs text-doux">{t("FPS moyens")}</dt>
                      <dd className="mt-1 font-mono text-2xl font-semibold tabular-nums">{f.fps}</dd>
                    </div>
                    <div>
                      <dt className="text-xs text-doux">{t("1 % les plus bas")}</dt>
                      <dd className="mt-1 font-mono text-2xl font-semibold tabular-nums">{f.fpsBas ?? "—"}</dd>
                    </div>
                  </dl>
                  {f.courbe.length > 1 && (
                    <div className="h-24 min-w-0" role="img" aria-label={t("FPS moyens, partie après partie")}>
                      <ResponsiveContainer width="100%" height="100%">
                        <AreaChart data={f.courbe.map((v) => ({ v }))} margin={{ top: 4, right: 2, bottom: 2, left: 2 }}>
                          <YAxis hide domain={["dataMin - 10", "dataMax + 10"]} />
                          <Area dataKey="v" type="monotone" stroke="var(--color-accent)" strokeWidth={2} fill="var(--color-accent)" fillOpacity={0.12} isAnimationActive={false} />
                        </AreaChart>
                      </ResponsiveContainer>
                    </div>
                  )}
                </div>
              )}
            </BentoCard>
            {f.parties.length > 0 && (
              <BentoCard title={t("Dernières parties")}>
                <ul className="flex flex-col divide-y divide-texte/[0.07]">
                  {f.parties.map((p, i) => (
                    <li key={i} className="flex justify-between gap-4 py-2.5 text-[0.8125rem]">
                      <span className="text-doux">{p.texte}</span>
                      <span className="shrink-0 font-mono tabular-nums">{p.duree}</span>
                    </li>
                  ))}
                </ul>
              </BentoCard>
            )}
          </div>
        )}
      </div>
    </ViewShell>
  );
}

export function JeuxView({ content }: { content: ViewContent | undefined }) {
  const { run, notify } = useAppState();
  const { donnees, setDonnees, echec, relire } = usePage<PageJeux>("jeux");
  const [filtre, setFiltre] = useState<"tous" | "favoris" | "profil">("tous");
  const [cherche, setCherche] = useState("");
  const [ouvert, setOuvert] = useState<string | null>(null);
  const jeux = donnees?.jeux ?? [];
  const fiche = jeux.find((j) => j.cle === ouvert);

  const favori = async (jeu: Jeu, on: boolean) => {
    try {
      const r = inOnyx ? await ask<{ on: boolean }>("favori", { nom: jeu.cle, on }) : { on };
      setDonnees((d) => d && { jeux: d.jeux.map((j) => (j.cle === jeu.cle ? { ...j, favori: r.on } : j)) });
    } catch (e) {
      notify((e as Error).message);
    }
  };

  if (fiche) return <Fiche key={fiche.cle} jeu={fiche} onRetour={() => setOuvert(null)} onFavori={(on) => void favori(fiche, on)} />;

  const filtres = [
    { id: "tous", nom: t("Tous"), liste: jeux },
    { id: "favoris", nom: t("Favoris"), liste: jeux.filter((j) => j.favori) },
    { id: "profil", nom: t("Avec profil"), liste: jeux.filter((j) => j.profil) },
  ] as const;
  const requete = sansAccent(cherche.trim());
  const visibles = (filtres.find((f) => f.id === filtre)?.liste ?? []).filter((j) => sansAccent(j.nom).includes(requete));

  return (
    <ViewShell
      title={content?.title ?? t("Mes jeux")}
      subtitle={content?.subtitle ?? ""}
      aside={
        <PillButton tone="accent" className="h-10 px-5 text-[0.8125rem]" onClick={() => run({ type: "host", cmd: "outil", nom: "mes-jeux" })}>
          <Plus className="size-4" aria-hidden="true" />
          {t("Ajouter un jeu")}
        </PillButton>
      }
    >
      {echec ? (
        <Failure text={echec} onRetry={relire} />
      ) : !donnees ? (
        <div className="grid grid-cols-3 gap-4 @2xl:grid-cols-4 @4xl:grid-cols-5">
          {Array.from({ length: 10 }, (_, i) => (
            <Skeleton key={i} className="aspect-[2/3]" />
          ))}
        </div>
      ) : (
        <>
          <div className="flex flex-wrap items-center gap-2">
            {filtres.map((f) => (
              <button
                key={f.id}
                type="button"
                aria-pressed={f.id === filtre}
                onClick={() => setFiltre(f.id)}
                className={cn("flex h-10 items-center gap-2 rounded-full px-4 text-[0.8125rem] font-semibold transition-colors duration-200", f.id === filtre ? "bg-accent text-encre" : "bg-carte text-doux hover:text-texte")}
              >
                {f.nom}
                <span className={cn("font-mono text-xs tabular-nums", f.id === filtre ? "text-encre" : "text-discret")}>{f.liste.length}</span>
              </button>
            ))}
            <label className="ml-auto flex h-10 min-w-56 items-center gap-2 rounded-full border border-texte/10 bg-carte px-4 focus-within:border-accent/35">
              <Search className="size-4 text-discret" aria-hidden="true" />
              <input value={cherche} onChange={(e) => setCherche(e.target.value)} aria-label={t("Chercher un jeu")} placeholder={t("Chercher un jeu")} className="w-full bg-transparent text-[0.8125rem] outline-none placeholder:text-discret" />
            </label>
          </div>
          {visibles.length === 0 ? (
            <div className="flex flex-col items-center gap-3 rounded-2xl bg-carte p-10 text-center">
              <Gamepad2 className="size-8 text-discret" aria-hidden="true" />
              <p className="text-sm text-doux">{jeux.length === 0 ? t("Aucun jeu trouvé sur ce PC. Ajoute le dossier d'un jeu pour commencer.") : t("Aucun jeu ne correspond.")}</p>
            </div>
          ) : (
            <ul className="grid grid-cols-3 gap-x-4 gap-y-6 @2xl:grid-cols-4 @4xl:grid-cols-5">
              {visibles.map((j) => (
                <li key={j.cle} className="group relative min-w-0">
                  <button type="button" data-jeu={j.cle} onClick={() => setOuvert(j.cle)} className="block w-full rounded-xl text-left">
                    <Jaquette jeu={j} />
                    <span className="mt-2.5 block truncate text-sm font-semibold">{j.nom}</span>
                    <span className="block truncate text-xs text-discret">{j.temps ?? j.boutique ?? ""}</span>
                  </button>
                  <Favori jeu={j} onChange={(on) => void favori(j, on)} className="absolute top-2 right-2" />
                  {j.profil && <span className="absolute top-2 left-2"><Badge tone="accent">{t("Profil")}</Badge></span>}
                </li>
              ))}
            </ul>
          )}
        </>
      )}
      {content?.sections.map((s, i) => <Section key={i} section={s} />)}
    </ViewShell>
  );
}
