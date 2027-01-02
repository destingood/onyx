import { MessageSquarePlus } from "lucide-react";
import { useState } from "react";
import { Croix } from "@/components/copilot/ActionCards";
import Discussion from "@/components/copilot/Discussion";
import { Transparence } from "@/components/copilot/Transparence";
import { Nix } from "@/components/mascot/Nix";
import { ALLURES } from "@/components/mascot/etats";
import { useMascotte } from "@/components/mascot/useMascotte";
import { PillButton } from "@/components/ui/PillButton";
import { PillTabs } from "@/components/ui/PillTabs";
import { enJeu } from "@/copilot/core/gameAware";
import type { ApprovalRequest } from "@/copilot/core/types";
import { useMemoire } from "@/copilot/memory/memoryStore";
import { cn } from "@/lib/cn";
import { t } from "@/lib/langue";
import { useCopilote } from "@/store/copilotStore";
import { useMascotStore } from "@/store/mascotStore";

const MODES = { direct: t("ONYX seul, sans IA"), auto: t("Automatique"), local: t("IA locale"), cloud: t("IA en ligne") } as const;
const titrePanneau = "text-xs font-semibold text-doux";

function Historique({ className }: { className?: string }) {
  const { conversations, actuelle, occupe, nouvelle, ouvre, supprime } = useCopilote();
  const dites = conversations.filter((c) => c.messages.length > 0);
  return (
    <nav aria-label={t("Conversations")} className={cn("flex min-h-0 flex-col gap-3", className)}>
      <PillButton disabled={occupe} onClick={nouvelle}>
        <MessageSquarePlus className="size-3.5" aria-hidden="true" />
        {t("Nouvelle")}
      </PillButton>
      <ul className="min-h-0 flex-1 space-y-0.5 overflow-y-auto">
        {dites.map((c) => (
          <li key={c.id} className={cn("group flex items-center rounded-lg", c.id === actuelle ? "bg-accent/12 text-accent" : "text-doux hover:bg-tuile")}>
            <button type="button" aria-current={c.id === actuelle || undefined} disabled={occupe} onClick={() => ouvre(c.id)} title={c.titre} className="min-w-0 flex-1 truncate px-2.5 py-2 text-left text-xs">
              {c.titre}
            </button>
            <span className="opacity-0 group-focus-within:opacity-100 group-hover:opacity-100">
              <Croix label={t("Effacer cette conversation")} onClick={() => supprime(c.id)} />
            </span>
          </li>
        ))}
      </ul>
      <p className="text-[0.6875rem] leading-snug text-discret">{t("Effacées à la fermeture d'ONYX.")}</p>
    </nav>
  );
}

function Panneau({ versMemoire, className }: { versMemoire: () => void; className?: string }) {
  const { etat, contexte, conversations, ouvre } = useCopilote();
  const disques = useMascotStore((s) => s.disks);
  const { user_preferences: dits, tweak_ledger: registre, hardware_snapshot: pc } = useMemoire();
  const poses = registre.filter((r) => r.statut !== "annule");
  const attente: { conv: string; d: ApprovalRequest }[] = conversations.flatMap((c) => c.messages.flatMap((m) => m.blocs.flatMap((b) => (b.type === "accord" && b.demande.etat === "attente" ? [{ conv: c.id, d: b.demande }] : []))));
  const moteur = etat && etat.mode !== "direct" ? etat.moteurs.find((m) => m.id === (etat.mode === "cloud" ? etat.moteurCloud : etat.moteurLocal))?.nom : null;
  const lignes: [string, string][] = [
    [t("Répond"), etat ? [MODES[etat.mode], moteur].filter(Boolean).join(", ") : "—"],
    [t("Partie"), contexte.partie ? t("En cours") : t("Aucune")],
    [t("Mode Jeu"), contexte.modeJeu ? t("Actif") : t("Éteint")],
    ...disques.map((d): [string, string] => [t("Disque {0}", d.nom), t("rempli à {0} %", d.occupe)]),
  ];
  const voir = (conv: string, ticket: string) => {
    ouvre(conv);
    requestAnimationFrame(() => document.getElementById(`accord-${ticket}`)?.scrollIntoView({ block: "center" }));
  };
  return (
    <aside className={cn("min-h-0 space-y-5 overflow-y-auto", className)}>
      <section aria-labelledby="copilote-contexte">
        <h2 id="copilote-contexte" className={titrePanneau}>{t("Contexte PC")}</h2>
        <dl className="mt-2 space-y-1.5 text-xs">
          {lignes.map(([nom, valeur]) => (
            <div key={nom} className="flex justify-between gap-3">
              <dt className="shrink-0 text-discret">{nom}</dt>
              <dd className="text-right">{valeur}</dd>
            </div>
          ))}
        </dl>
        {pc[0] && <p className="mt-2 text-[0.6875rem] leading-snug text-discret">{pc[0].resume}</p>}
      </section>
      <section aria-labelledby="copilote-attente">
        <h2 id="copilote-attente" className={titrePanneau}>{t("Actions en attente")}</h2>
        {attente.length === 0 ? (
          <p className="mt-2 text-xs text-discret">{t("Aucune. NIX n'écrit rien sans ton accord.")}</p>
        ) : (
          <ul className="mt-2 space-y-2">
            {attente.map(({ conv, d }) => (
              <li key={d.ticket} className="rounded-lg bg-accent/[0.08] p-2.5 text-xs">
                <p className="font-semibold">{d.titre}</p>
                <button type="button" onClick={() => voir(conv, d.ticket)} className="mt-1 font-semibold text-accent underline-offset-4 hover:underline">
                  {t("Voir et décider")}
                </button>
              </li>
            ))}
          </ul>
        )}
      </section>
      <section aria-labelledby="copilote-sait">
        <h2 id="copilote-sait" className={titrePanneau}>{t("Ce que NIX sait de toi")}</h2>
        {dits.length + poses.length === 0 ? (
          <p className="mt-2 text-xs text-discret">{t("Rien pour l'instant.")}</p>
        ) : (
          <ul className="mt-2 space-y-1 text-xs text-doux">
            {dits.slice(0, 3).map((p) => (
              <li key={p.id} className="truncate">{p.id} : {p.valeur}</li>
            ))}
            {poses.length > 0 && <li>{poses.length > 1 ? t("{0} réglages acceptés", poses.length) : t("1 réglage accepté")}</li>}
          </ul>
        )}
        <button type="button" onClick={versMemoire} className="mt-2 text-xs font-semibold text-accent underline-offset-4 hover:underline">
          {t("Voir, corriger, oublier")}
        </button>
      </section>
    </aside>
  );
}

/** Page « Copilote NIX » : le même fil que le tiroir, avec l'historique, le contexte et tout ce que NIX garde ou peut faire. */
export default function CopiloteView() {
  const [onglet, setOnglet] = useState("discussion");
  const { state } = useMascotte();
  const joue = useCopilote((s) => enJeu(s.contexte));
  return (
    <div className="mx-auto flex h-full max-w-[1240px] flex-col gap-4">
      <header className="flex shrink-0 flex-wrap items-center justify-between gap-x-6 gap-y-3">
        <div className="flex items-center gap-3">
          <Nix state={state} awake={!joue} className="size-12 shrink-0" />
          <div>
            <h1 className="font-display text-2xl leading-tight font-extrabold tracking-tight uppercase">{t("Copilote NIX")}</h1>
            <p className="text-xs text-doux">{joue ? t("En partie : réponses en deux lignes, IA locale éteinte") : ALLURES[state].humeur}</p>
          </div>
        </div>
        <PillTabs
          label={t("Copilote NIX")}
          value={onglet}
          onChange={setOnglet}
          tabs={[
            { id: "discussion", label: t("Discussion") },
            { id: "transparence", label: t("Transparence, IA et mémoire") },
          ]}
        />
      </header>
      {onglet === "transparence" ? (
        <div className="pb-6">
          <Transparence />
        </div>
      ) : (
        <div className="grid min-h-0 flex-1 gap-5 @[46rem]:grid-cols-[minmax(0,1fr)_14rem] @[56rem]:grid-cols-[10rem_minmax(0,1fr)_14rem]">
          <Historique className="hidden @[56rem]:flex" />
          <section aria-label={t("Discussion")} className="flex min-h-0 flex-col rounded-2xl border border-texte/[0.07] bg-carte p-4">
            <Discussion autoFocus />
          </section>
          <Panneau versMemoire={() => setOnglet("transparence")} className="hidden @[46rem]:block" />
        </div>
      )}
    </div>
  );
}
