import { Nix } from "@/components/mascot/Nix";
import { PillButton } from "@/components/ui/PillButton";
import { verrous } from "@/installer/phase";
import type { ReleasePack } from "@/installer/releasePack/releasePackSchema";
import { visage } from "@/installer/scene";
import { t } from "@/lib/langue";
import { useUpdateStore } from "@/store/updateStore";

/** Vue compacte du passage de main à l'installateur. ONYX va se fermer : aucune progression n'est affichée, il n'en connaît pas. */
export function HandoffPanel({ pack, enJeu, onClose }: { pack: ReleasePack; enJeu: boolean; onClose: () => void }) {
  const { snapshot: s, gesture, failure } = useUpdateStore();
  const v = verrous(s, enJeu);
  const rate = s.state === "error";
  const titre = rate ? t("L'installation n'a pas abouti") : s.waitingForUac ? t("Windows attend ton accord") : s.rollback ? t("Retour à la version {0}", s.latestVersion ?? "") : t("Installation de la version {0}", s.latestVersion ?? "");
  const texte = rate
    ? (s.message ?? t("Ta version actuelle est intacte."))
    : s.waitingForUac
      ? t("Une fenêtre de Windows demande si ONYX peut modifier cet appareil. Si tu ne la vois pas, regarde dans la barre des tâches. Sans ton accord, rien ne change.")
      : t("ONYX se ferme, l'installateur remplace les fichiers, puis ONYX se rouvre. Tes réglages sont gardés.");
  return (
    <div className="grid h-full place-content-center justify-items-center gap-5 px-8 text-center">
      <Nix state={visage(s, pack.theme.mascotVariant)} awake={false} className="size-28" />
      <div className="max-w-xl space-y-2">
        <h2 className="font-display text-2xl font-bold text-balance">{titre}</h2>
        <p className="text-sm leading-relaxed text-doux">{texte}</p>
        {failure && <p className="text-sm text-erreur">{failure}</p>}
      </div>
      {rate && (
        <div className="flex flex-wrap justify-center gap-2">
          {v.telecharger && (
            <PillButton tone="accent" onClick={() => void gesture("download")}>
              {t("Réessayer")}
            </PillButton>
          )}
          {v.revenir && <PillButton onClick={() => void gesture("rollback")}>{t("Restaurer v{0}", s.rollbackVersion ?? "")}</PillButton>}
          <PillButton onClick={onClose}>{t("Garder ma version")}</PillButton>
        </div>
      )}
      {rate && s.rollbackVersion === null && <p className="text-xs text-discret">{t("Aucune version précédente publiée : il n'y a rien à restaurer.")}</p>}
    </div>
  );
}
