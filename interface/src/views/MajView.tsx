import { Maximize2, RefreshCw, Sparkles, Undo2 } from "lucide-react";
import { useEffect } from "react";
import { Ligne, PreferencesNix } from "@/components/mascot/PreferencesNix";
import { MASCOT_NAME } from "@/config/brand";
import { Badge } from "@/components/ui/Badge";
import { BentoCard } from "@/components/ui/BentoCard";
import { Choice } from "@/components/ui/Choice";
import { PillButton } from "@/components/ui/PillButton";
import { Skeleton } from "@/components/ui/Skeleton";
import { Switch } from "@/components/ui/Switch";
import { EtatMaj } from "@/components/updates/EtatMaj";
import { Notes } from "@/components/updates/QuoiDeNeufDialog";
import type { ViewContent } from "@/data/types";
import { BootPreferences } from "@/installer/boot/BootPreferences";
import { verrous } from "@/installer/phase";
import { t } from "@/lib/langue";
import { useMascotStore } from "@/store/mascotStore";
import { useUpdateStore } from "@/store/updateStore";
import { ViewShell } from "./ViewShell";

const EN_COURS = new Set(["checking", "downloading", "paused", "verifying", "installing"]);
const SANS_SCENE = new Set(["idle", "checking", "up-to-date"]);

export function MajView({ content }: { content: ViewContent | undefined }) {
  const { snapshot: s, connected, history, loadHistory, gesture, option, skip, openNotes, openScene, failure } = useUpdateStore();
  const enJeu = useMascotStore((m) => m.gameMode || m.partie);
  const retour = verrous(s, enJeu).revenir;

  useEffect(() => {
    if (connected) void loadHistory();
  }, [connected, loadHistory]);

  return (
    <ViewShell title={content?.title ?? t("Mises à jour")} subtitle={content?.subtitle ?? t("Ta version, la suivante et ce qui a changé.")}>
      {!connected ? (
        <BentoCard>
          <p className="text-sm text-doux">{failure ?? t("Les mises à jour se gèrent dans l'application ONYX.")}</p>
        </BentoCard>
      ) : (
        <div className="grid gap-4 @4xl:grid-cols-12">
          <BentoCard title={t("Version")} className="@4xl:col-span-7" aside={<Badge tone={s.channel === "beta" ? "alerte" : "neutre"}>{s.channel === "beta" ? t("Canal bêta") : t("Canal stable")}</Badge>}>
            <EtatMaj grand />
            {s.state === "available" && s.releaseNotes && s.releaseNotes.length > 0 && (
              <div className="mt-5 rounded-xl bg-tuile p-4">
                <Notes notes={s.releaseNotes} />
              </div>
            )}
            <div className="mt-5 flex flex-wrap items-center gap-2 border-t border-texte/[0.06] pt-4">
              <PillButton onClick={() => void gesture("check")} disabled={EN_COURS.has(s.state)} className="disabled:opacity-50">
                <RefreshCw className="size-3.5" aria-hidden="true" />
                {t("Rechercher maintenant")}
              </PillButton>
              {s.latestVersion && !SANS_SCENE.has(s.state) && (
                <PillButton tone="accent" onClick={openScene}>
                  <Maximize2 className="size-3.5" aria-hidden="true" />
                  {t("Ouvrir la scène")}
                </PillButton>
              )}
              {retour && (
                <PillButton
                  onClick={() => {
                    openScene();
                    void gesture("rollback");
                  }}
                >
                  <Undo2 className="size-3.5" aria-hidden="true" />
                  {t("Revenir à v{0}", s.rollbackVersion ?? "")}
                </PillButton>
              )}
              <PillButton onClick={openNotes}>
                <Sparkles className="size-3.5" aria-hidden="true" />
                {t("Quoi de neuf ?")}
              </PillButton>
              {s.state === "available" && !s.mandatory && <PillButton onClick={() => void skip()}>{t("Ignorer cette version")}</PillButton>}
              <p className="ml-auto text-xs text-discret">{s.lastCheckedAt ? t("Dernière recherche : {0}", s.lastCheckedAt) : t("Pas encore de recherche")}</p>
            </div>
            <p className="mt-3 text-xs text-discret">
              {s.signed ? t("Chaque fichier est contrôlé avant l'installation : empreinte et signature d'ONYX.") : t("Chaque fichier est contrôlé avant l'installation : empreinte publiée avec la version.")}
            </p>
          </BentoCard>

          <BentoCard title={t("Réglages")} className="@4xl:col-span-5">
            <div className="divide-y divide-texte/[0.06]">
              <div className="space-y-2 pb-3">
                <p className="text-sm font-medium">{t("Canal")}</p>
                <Choice
                  label={t("Canal")}
                  value={s.channel}
                  onChange={(id) => void option("beta", id === "beta")}
                  options={[
                    { id: "stable", label: t("Stable") },
                    { id: "beta", label: t("Bêta") },
                  ]}
                />
                <p className="text-xs text-doux">{t("La bêta arrive plus tôt et peut contenir des défauts.")}</p>
              </div>
              <Ligne label={t("Télécharger en arrière-plan")} detail={t("L'installation attend toujours ton accord.")}>
                <Switch label={t("Télécharger en arrière-plan")} checked={s.options.background} onChange={(on) => void option("fond", on)} />
              </Ligne>
              <Ligne label={t("Reporter le téléchargement en jeu")} detail={t("Rien ne s'installe pendant une partie, dans tous les cas.")}>
                <Switch label={t("Reporter le téléchargement en jeu")} checked={s.options.deferInGame} onChange={(on) => void option("jeu", on)} />
              </Ligne>
              <Ligne label={t("Installer sans me demander")} detail={t("Seulement fenêtre réduite et sans jeu ouvert.")}>
                <Switch label={t("Installer sans me demander")} checked={s.options.autoInstall} onChange={(on) => void option("auto", on)} />
              </Ligne>
            </div>
          </BentoCard>

          <BentoCard title={t("Animations de démarrage")} className="@4xl:col-span-12">
            <BootPreferences />
          </BentoCard>

          <BentoCard title={t("Historique des versions")} className="@4xl:col-span-7">
            {history === null ? (
              <Skeleton className="h-40 rounded-xl" />
            ) : (
              <div className="space-y-2">
                {history.slice(0, 12).map((n) => (
                  <details key={n.version} className="rounded-xl bg-tuile px-4 py-3">
                    <summary className="cursor-pointer text-sm">
                      <span className="font-mono font-semibold text-accent">{n.version}</span>
                      <span className="ml-3">{n.title}</span>
                    </summary>
                    <div className="mt-4">
                      <Notes notes={n.notes} />
                    </div>
                  </details>
                ))}
              </div>
            )}
          </BentoCard>

          <BentoCard title={MASCOT_NAME} className="@4xl:col-span-5">
            <PreferencesNix />
          </BentoCard>
        </div>
      )}
    </ViewShell>
  );
}
