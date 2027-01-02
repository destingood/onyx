import { Copy, X } from "lucide-react";
import type { ReactNode } from "react";
import { PillButton } from "@/components/ui/PillButton";
import { etatCourt } from "@/installer/scene";
import { langue, t } from "@/lib/langue";
import { copie } from "@/lib/presse";
import { taille, type UpdateLogEntry, type UpdateSnapshot } from "@/services/updater/contract";

const absent = () => t("Non fourni par cette version");

function Fait({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="py-2.5">
      <dt className="text-[0.6875rem] text-discret">{label}</dt>
      <dd className="mt-0.5 text-[0.8125rem]">{children}</dd>
    </div>
  );
}

const heure = (at: string) => {
  const d = new Date(at);
  return Number.isNaN(d.getTime()) ? at : d.toLocaleString(langue === "en" ? "en-US" : "fr-FR", { day: "2-digit", month: "2-digit", hour: "2-digit", minute: "2-digit", second: "2-digit" });
};

const etape = (s: UpdateSnapshot, l: UpdateLogEntry) => etatCourt({ ...s, state: l.state, errorCode: l.errorCode, waitingForUac: false });

/** Les faits bruts. Une donnée que le serveur n'a pas donnée est dite absente, jamais devinée. */
export function TechDrawer({ s, onClose, notify }: { s: UpdateSnapshot; onClose: () => void; notify: (texte: string) => void }) {
  const journal = s.log.slice(-40).reverse();
  return (
    <aside aria-label={t("Inspecteur technique")} className="absolute inset-y-0 right-0 z-10 flex w-[23rem] flex-col border-l border-texte/10 bg-carte">
      <div className="flex items-center justify-between px-5 pt-4 pb-1">
        <h3 className="font-display text-sm font-bold">{t("Inspecteur technique")}</h3>
        <button type="button" onClick={onClose} aria-label={t("Fermer l'inspecteur")} className="grid size-8 place-items-center rounded-full text-doux hover:bg-tuile hover:text-texte">
          <X className="size-4" aria-hidden="true" />
        </button>
      </div>
      <div className="min-h-0 flex-1 overflow-y-auto px-5 pb-4">
        <dl className="divide-y divide-texte/[0.07]">
          <Fait label={t("Empreinte SHA-256")}>
            {s.sha256 ? (
              <span className="flex items-start gap-2">
                <code className="min-w-0 flex-1 font-mono text-[0.6875rem] leading-relaxed break-all select-all">{s.sha256}</code>
                <PillButton onClick={() => void copie(s.sha256 ?? "", t("Empreinte copiée.")).then(notify)}>
                  <Copy className="size-3" aria-hidden="true" />
                  {t("Copier")}
                </PillButton>
              </span>
            ) : (
              absent()
            )}
          </Fait>
          <Fait label={t("Signature de l'éditeur")}>{s.signed ? t("Exigée : clé d'ONYX") : t("Pas encore exigée : seule l'empreinte est contrôlée")}</Fait>
          <Fait label={t("Fichiers remplacés")}>{s.changedFiles ?? absent()}</Fait>
          <Fait label={t("Espace libre sur le disque")}>{s.diskFreeBytes === null ? t("Non lu") : taille(s.diskFreeBytes)}</Fait>
          <Fait label={t("Point de retour")}>{s.rollbackVersion ? `v${s.rollbackVersion}` : t("Aucune version précédente publiée")}</Fait>
        </dl>
        <h4 className="mt-3 text-[0.6875rem] text-discret">{t("Journal")}</h4>
        {journal.length === 0 ? (
          <p className="mt-1 text-xs text-doux">{t("Rien d'enregistré pour l'instant.")}</p>
        ) : (
          <ol className="mt-1.5 space-y-1 font-mono text-[0.6875rem] leading-relaxed text-doux tabular-nums">
            {journal.map((l, i) => (
              <li key={`${l.at}-${i}`}>
                <span className="text-discret">{heure(l.at)}</span> {etape(s, l)}
                {l.version && ` v${l.version}`}
                {l.errorCode && <span className="text-erreur"> {l.errorCode}</span>}
              </li>
            ))}
          </ol>
        )}
      </div>
    </aside>
  );
}
