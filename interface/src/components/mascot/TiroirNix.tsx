import { ArrowLeft, Crosshair, Eraser, type LucideIcon, MemoryStick, Rocket, Sparkles, Tag, Target, X } from "lucide-react";
import { type Ref, useState } from "react";
import { EtatMaj } from "@/components/updates/EtatMaj";
import { MASCOT_NAME } from "@/config/brand";
import { PillButton } from "@/components/ui/PillButton";
import { PillTabs } from "@/components/ui/PillTabs";
import { assistant, assistantTopics } from "@/data/mockData";
import type { AppCommand } from "@/data/types";
import { useAppState } from "@/hooks/useAppState";
import { cn } from "@/lib/cn";
import { t } from "@/lib/langue";
import { taille } from "@/services/updater/contract";
import { useRetentionStore } from "@/store/retentionStore";
import { toastKey, useUpdateStore } from "@/store/updateStore";
import { ALLURES } from "./etats";
import { Nix } from "./Nix";
import { PreferencesNix } from "./PreferencesNix";
import type { Mascotte } from "./useMascotte";

type Onglet = "maintenant" | "recents" | "raccourcis" | "preferences";

const raccourcis: { id: string; label: string; detail: string; icon: LucideIcon; command: AppCommand }[] = [
  { id: "partie", label: t("Optimiser avant partie"), detail: t("Mode Jeu : ferme ce qui tourne pour rien"), icon: Rocket, command: { type: "toggleGameMode" } },
  { id: "ram", label: t("Libérer la RAM"), detail: t("Dit combien a vraiment été rendu"), icon: MemoryStick, command: { type: "host", cmd: "action", nom: "memoire" } },
  { id: "nettoyer", label: t("Nettoyer"), detail: t("Fichiers inutiles, disque par disque"), icon: Eraser, command: { type: "view", view: "stockage" } },
  { id: "echauffement", label: t("M'échauffer"), detail: t("Trente secondes de visée"), icon: Target, command: { type: "view", view: "en-jeu" } },
  { id: "visee", label: t("Ouvrir l'entraînement visée"), detail: t("Sensibilité et exercices"), icon: Crosshair, command: { type: "view", view: "visee" } },
  { id: "plans", label: t("Bons plans"), detail: t("Jeux offerts et prix suivis"), icon: Tag, command: { type: "view", view: "bons-plans" } },
];

const tuile = "rounded-xl bg-tuile p-3";

function Maintenant({ mascotte, act }: { mascotte: Mascotte; act: (c: AppCommand) => void }) {
  const [topicId, setTopicId] = useState<string | null>(null);
  const { snapshot, connected } = useUpdateStore();
  const topic = assistantTopics.find((item) => item.id === topicId);
  const maj = connected && (snapshot.state === "checking" || (toastKey(snapshot) !== null && snapshot.state !== "up-to-date"));

  if (topic)
    return (
      <div>
        <p className="text-sm font-semibold text-accent">{topic.question}</p>
        <p className="mt-2 text-sm leading-relaxed text-doux">{topic.answer}</p>
        <div className="mt-4 flex flex-wrap gap-2">
          {topic.button && (
            <PillButton tone="accent" onClick={() => topic.button && act(topic.button.command)}>
              {topic.button.label}
            </PillButton>
          )}
          <PillButton onClick={() => setTopicId(null)}>
            <ArrowLeft className="size-3.5" aria-hidden="true" />
            {assistant.back}
          </PillButton>
        </div>
      </div>
    );
  return (
    <div className="space-y-2.5">
      {maj && (
        <div className={tuile}>
          <EtatMaj />
        </div>
      )}
      {mascotte.alertes.map(({ id, texte, grave, bonne, icon: Icon, button }) => (
        <div key={id} className={cn("flex items-center gap-2.5 rounded-xl px-3 py-2.5", bonne ? "bg-accent/12 text-accent" : grave ? "bg-erreur/12 text-erreur" : "bg-alerte/12 text-alerte")}>
          <Icon className="size-4 shrink-0" aria-hidden="true" />
          <p className="min-w-0 flex-1 text-[0.8125rem] font-medium">{texte}</p>
          <button type="button" onClick={() => act(button.command)} className="shrink-0 text-xs font-semibold text-texte underline-offset-4 hover:underline">
            {button.label}
          </button>
        </div>
      ))}
      {!maj && mascotte.alertes.length === 0 && <p className="py-1 text-sm text-doux">{t("Rien à signaler. Tu peux jouer tranquille.")}</p>}
      <div className="flex flex-wrap gap-1.5 pt-1">
        {assistantTopics.map((item) => (
          <PillButton key={item.id} onClick={() => setTopicId(item.id)}>
            {item.question}
          </PillButton>
        ))}
        <PillButton tone="accent" onClick={() => act({ type: "view", view: "assistant" })}>
          {assistant.ask}
        </PillButton>
      </div>
    </div>
  );
}

function Recents({ act, ferme }: { act: (c: AppCommand) => void; ferme: () => void }) {
  const r = useRetentionStore();
  const { snapshot, connected, openNotes } = useUpdateStore();
  const chiffres = [
    { label: t("Jours d'affilée"), valeur: String(r.streakDays) },
    { label: t("Meilleure série"), valeur: String(r.bestStreakDays) },
    { label: t("Espace libéré"), valeur: r.totalBytesCleaned > 0 ? taille(r.totalBytesCleaned) : "—" },
  ];
  return (
    <div className="space-y-2.5">
      <dl className="grid grid-cols-3 gap-2">
        {chiffres.map((c) => (
          <div key={c.label} className={cn(tuile, "flex flex-col-reverse justify-end gap-1")}>
            <dt className="text-[0.6875rem] leading-snug text-doux">{c.label}</dt>
            <dd className="font-display text-lg font-extrabold whitespace-nowrap tabular-nums">{c.valeur}</dd>
          </div>
        ))}
      </dl>
      {connected && (
        <div className={cn(tuile, "flex items-center justify-between gap-3")}>
          <p className="text-sm font-medium">{t("Version {0}", snapshot.currentVersion)}</p>
          <PillButton
            tone="accent"
            onClick={() => {
              ferme();
              openNotes();
            }}
          >
            <Sparkles className="size-3.5" aria-hidden="true" />
            {t("Quoi de neuf ?")}
          </PillButton>
        </div>
      )}
      <PillButton onClick={() => act({ type: "view", view: "maj" })}>{t("Toutes les versions")}</PillButton>
      <p className="text-[0.6875rem] leading-snug text-discret">{t("Ces chiffres restent sur ce PC. Un jour sans ONYX ne fait rien perdre d'autre que le compte en cours.")}</p>
    </div>
  );
}

export function TiroirNix({ mascotte, awake, ferme, ref }: { mascotte: Mascotte; awake: boolean; ferme: () => void; ref?: Ref<HTMLDivElement> }) {
  const { run, busy, gameMode } = useAppState();
  const [onglet, setOnglet] = useState<Onglet>("maintenant");
  const act = (command: AppCommand) => {
    ferme();
    run(command);
  };
  return (
    <div
      ref={ref}
      tabIndex={-1}
      role="dialog"
      aria-label={assistant.title}
      className="flex max-h-[calc(100vh-10rem)] w-[25.5rem] flex-col rounded-2xl border border-texte/10 bg-carte shadow-2xl shadow-black/60 outline-none"
    >
      <div className="flex items-center gap-3 p-4 pb-3">
        <Nix state={mascotte.state} awake={awake} className="size-11 shrink-0" />
        <div className="min-w-0 flex-1">
          <h2 className="titre-carte">{MASCOT_NAME}</h2>
          <p className="mt-0.5 truncate text-xs text-doux">{busy ?? ALLURES[mascotte.state].humeur}</p>
        </div>
        <button type="button" onClick={ferme} aria-label={assistant.close} className="grid size-8 place-items-center rounded-lg text-doux transition-colors hover:bg-tuile hover:text-texte">
          <X className="size-4" aria-hidden="true" />
        </button>
      </div>
      <div className="px-4">
        <PillTabs
          label={MASCOT_NAME}
          value={onglet}
          onChange={(id) => setOnglet(id as Onglet)}
          className="flex-nowrap [&>button]:h-8 [&>button]:px-2.5 [&>button]:gap-1.5 [&>button]:text-xs"
          tabs={[
            { id: "maintenant", label: t("Maintenant"), count: mascotte.alertes.length },
            { id: "recents", label: t("Récents") },
            { id: "raccourcis", label: t("Raccourcis") },
            { id: "preferences", label: t("Préférences") },
          ]}
        />
      </div>
      <div role="tabpanel" className="min-h-0 overflow-y-auto p-4">
        {onglet === "maintenant" && <Maintenant mascotte={mascotte} act={act} />}
        {onglet === "recents" && <Recents act={act} ferme={ferme} />}
        {onglet === "raccourcis" && (
          <ul className="grid grid-cols-2 gap-2">
            {raccourcis.map(({ id, label, detail, icon: Icon, command }) => (
              <li key={id}>
                <button type="button" onClick={() => act(command)} className="flex h-full w-full flex-col gap-1.5 rounded-xl bg-tuile p-3 text-left transition-colors hover:bg-accent/12">
                  <Icon className="size-4.5 text-accent" aria-hidden="true" />
                  <span className="text-[0.8125rem] leading-tight font-semibold">{id === "partie" && gameMode ? t("Éteindre le Mode Jeu") : label}</span>
                  <span className="text-[0.6875rem] leading-snug text-doux">{detail}</span>
                </button>
              </li>
            ))}
          </ul>
        )}
        {onglet === "preferences" && <PreferencesNix />}
      </div>
    </div>
  );
}
