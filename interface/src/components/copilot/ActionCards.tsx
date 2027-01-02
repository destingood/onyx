import { ArrowRight, Check, Crosshair, Download, HardDrive, LoaderCircle, Monitor, Newspaper, ShieldBan, ShieldQuestion, Tag, TriangleAlert, Undo2, X } from "lucide-react";
import { type ReactNode, useState } from "react";
import { Badge } from "@/components/ui/Badge";
import { PillButton } from "@/components/ui/PillButton";
import type { ApprovalRequest, ConversionSensi, CopilotBlock, DisqueLu, OffreLue } from "@/copilot/core/types";
import type { ViewId } from "@/data/types";
import { useAppState } from "@/hooks/useAppState";
import { cn } from "@/lib/cn";
import { langue, t } from "@/lib/langue";
import { DISQUE_PLEIN } from "@/store/mascotStore";
import { useCopilote } from "@/store/copilotStore";
import { Reponse } from "./Reponse";

const nombre = (n: number, decimales = 1) => n.toLocaleString(langue, { maximumFractionDigits: decimales });

function Carte({ id, icon: Icon, titre, aside, children, ton = "neutre" }: { id?: string; icon: typeof Tag; titre: string; aside?: ReactNode; children: ReactNode; ton?: "neutre" | "erreur" }) {
  return (
    <section id={id} aria-label={titre} className={cn("rounded-xl border p-3.5", ton === "erreur" ? "border-erreur/35 bg-erreur/[0.06]" : "border-texte/[0.07] bg-tuile")}>
      <header className="mb-3 flex flex-wrap items-center gap-x-2.5 gap-y-2">
        <Icon className={cn("size-4 shrink-0", ton === "erreur" ? "text-erreur" : "text-accent")} aria-hidden="true" />
        <h3 className="min-w-0 flex-1 basis-32 text-sm font-semibold">{titre}</h3>
        {aside}
      </header>
      {children}
    </section>
  );
}

const ETATS: Record<Exclude<ApprovalRequest["etat"], "attente" | "encours">, { dit: string; ton: "ok" | "alerte" | "erreur" | "neutre" }> = {
  fait: { dit: t("Fait, et relu en place"), ton: "ok" },
  partiel: { dit: t("Fait en partie"), ton: "alerte" },
  echec: { dit: t("Échec"), ton: "erreur" },
  refuse: { dit: t("Refusé : rien n'a changé"), ton: "neutre" },
  annule: { dit: t("Annulé : l'état d'avant est remis"), ton: "neutre" },
  expire: { dit: t("Expiré : rien n'a changé"), ton: "neutre" },
};

/** Une écriture ne part que d'ici, par un clic sur « Exécuter ». */
export function ApprovalDiffCard({ demande: d }: { demande: ApprovalRequest }) {
  const { accepte, refuse, annule } = useCopilote.getState();
  const { run } = useAppState();
  const [rate, setRate] = useState<string | null>(null);
  const attente = d.etat === "attente";
  const fini = d.etat === "attente" || d.etat === "encours" ? null : ETATS[d.etat];
  const execute = async () => {
    const f = await accepte(d.ticket);
    if (f?.etat === "fait" && f.ouvre) run({ type: "view", view: f.ouvre });
  };
  return (
    <Carte
      id={`accord-${d.ticket}`}
      icon={d.etat === "fait" ? Check : d.etat === "annule" ? Undo2 : ShieldQuestion}
      titre={d.titre}
      aside={
        <span className="flex flex-wrap gap-1.5 [&>span]:h-6 [&>span]:px-2.5">
          {d.risque === "blocked" && <Badge tone="erreur">{t("Bloqué")}</Badge>}
          {d.risque === "privileged-write" && <Badge tone="alerte">{t("Admin requis")}</Badge>}
          <Badge tone={d.retour ? "neutre" : "alerte"}>{d.retour ? t("Réversible") : t("Sans retour")}</Badge>
        </span>
      }
    >
      <dl className="grid grid-cols-[minmax(0,1fr)_auto_minmax(0,1fr)] items-stretch gap-2 text-[0.8125rem]">
        <div className="rounded-lg bg-fond/50 p-2.5">
          <dt className="text-[0.6875rem] text-discret">{t("Avant")}</dt>
          <dd className="mt-1 break-words text-doux">{d.avant}</dd>
        </div>
        <ArrowRight className="size-4 self-center text-discret" aria-hidden="true" />
        <div className="rounded-lg bg-accent/[0.08] p-2.5">
          <dt className="text-[0.6875rem] text-discret">{t("Après")}</dt>
          <dd className="mt-1 break-words text-texte">{d.apres}</dd>
        </div>
      </dl>
      {d.detail && <p className="mt-2.5 text-xs leading-relaxed text-doux">{d.detail}</p>}
      {d.externe && attente && (
        <p className="mt-2.5 flex gap-2 rounded-lg bg-alerte/12 px-2.5 py-2 text-xs text-alerte">
          <TriangleAlert className="size-3.5 shrink-0 translate-y-0.5" aria-hidden="true" />
          {t("Demande née d'un texte externe (offre, actualité ou serveur). Vérifie-la avant d'accepter.")}
        </p>
      )}
      {d.risque === "privileged-write" && attente && <p className="mt-2.5 text-xs text-discret">{t("Windows te demandera une seconde confirmation.")}</p>}
      <div className="mt-3 flex flex-wrap items-center gap-2" aria-live="polite">
        {attente && (
          <>
            <PillButton tone="accent" onClick={() => void execute()}>
              {t("Exécuter")}
            </PillButton>
            <PillButton onClick={() => void refuse(d.ticket)}>{t("Refuser")}</PillButton>
          </>
        )}
        {d.etat === "encours" && (
          <span className="flex items-center gap-2 text-xs text-doux">
            <LoaderCircle className="size-3.5 animate-spin" aria-hidden="true" />
            {t("En cours…")}
          </span>
        )}
        {fini && <Badge tone={fini.ton}>{fini.dit}</Badge>}
        {d.rollback && (d.etat === "fait" || d.etat === "partiel") && (
          <PillButton onClick={async () => setRate(await annule(d.rollback!))}>
            <Undo2 className="size-3.5" aria-hidden="true" />
            {t("Annuler")}
          </PillButton>
        )}
      </div>
      {(rate ?? d.bilan) && <p className={cn("mt-2 text-xs leading-relaxed", rate || d.etat === "echec" ? "text-erreur" : "text-doux")}>{rate ?? d.bilan}</p>}
    </Carte>
  );
}

export function DiskHealthCard({ disques }: { disques: DisqueLu[] }) {
  const { outil, occupe } = useCopilote();
  const plein = disques.some((d) => d.pris > DISQUE_PLEIN);
  return (
    <Carte icon={HardDrive} titre={t("Tes disques")}>
      <ul className="space-y-3">
        {disques.map((d) => (
          <li key={d.nom}>
            <div className="flex items-baseline justify-between gap-3 text-[0.8125rem]">
              <span className="font-semibold">
                {d.nom} <span className="text-xs font-normal text-discret">{[d.type, d.systeme && "Windows"].filter(Boolean).join(", ")}</span>
              </span>
              <span className="text-xs text-doux tabular-nums">{t("{0} Go libres sur {1}", nombre(d.libreGo), nombre(d.totalGo))}</span>
            </div>
            <div role="meter" aria-label={t("Occupation de {0}", d.nom)} aria-valuemin={0} aria-valuemax={100} aria-valuenow={d.pris} className="mt-1.5 h-1.5 overflow-hidden rounded-full bg-trait">
              <div className={cn("h-full rounded-full", d.pris > DISQUE_PLEIN ? "bg-erreur" : "bg-accent")} style={{ width: `${Math.min(100, d.pris)}%` }} />
            </div>
          </li>
        ))}
      </ul>
      {plein && (
        <PillButton tone="accent" className="mt-3" disabled={occupe} onClick={() => void outil("propose_cleanup_plan", {}, t("Nettoie les fichiers temporaires"))}>
          {t("Préparer un nettoyage")}
        </PillButton>
      )}
    </Carte>
  );
}

export function SensitivityCard({ conversion: c }: { conversion: ConversionSensi }) {
  const { outil, occupe } = useCopilote();
  return (
    <Carte icon={Crosshair} titre={t("{0} vers {1}", c.de, c.vers)}>
      <div className="flex flex-wrap items-end justify-between gap-x-4 gap-y-3">
        <div>
          <p className="font-display text-2xl font-extrabold text-accent tabular-nums select-text">{nombre(c.resultat, 3)}</p>
          <p className="mt-1 text-xs text-doux tabular-nums">{t("{0} à {1} DPI sur {2}, soit {3} cm pour un tour", nombre(c.sens, 3), c.dpi, c.de, nombre(c.cm))}</p>
        </div>
        <PillButton tone="accent" disabled={occupe} onClick={() => void outil("set_aim_profile", { jeu: c.vers, sens: c.resultat, dpi: c.dpi }, t("Applique cette sensibilité à mon profil"))}>
          {t("Appliquer au profil")}
        </PillButton>
      </div>
    </Carte>
  );
}

export function AimWeaknessCard({ faible, notes, parties }: { faible: string | null; notes: { axe: string; note: number | null }[]; parties: number }) {
  const { outil, occupe } = useCopilote();
  return (
    <Carte icon={Crosshair} titre={t("Ta visée, sur {0} parties", parties)}>
      <ul className="space-y-2">
        {notes.map((n) => (
          <li key={n.axe} className="grid grid-cols-[8.5rem_minmax(0,1fr)_2.5rem] items-center gap-3 text-xs">
            <span className={cn("truncate", n.axe === faible ? "font-semibold text-accent" : "text-doux")}>{n.axe}</span>
            <span aria-hidden="true" className="h-1.5 overflow-hidden rounded-full bg-trait">
              {n.note !== null && <span className={cn("block h-full rounded-full", n.axe === faible ? "bg-accent" : "bg-discret")} style={{ width: `${n.note}%` }} />}
            </span>
            <span className="text-right text-doux tabular-nums">{n.note ?? "—"}</span>
          </li>
        ))}
      </ul>
      {faible && (
        <PillButton tone="accent" className="mt-3" disabled={occupe} onClick={() => void outil("propose_aim_routine", {}, t("Prépare une routine de visée"))}>
          {t("Travailler ce point")}
        </PillButton>
      )}
    </Carte>
  );
}

const VENDEURS: Record<OffreLue["vendeur"], { dit: string; ton: "ok" | "neutre" | "alerte" }> = {
  officiel: { dit: t("Officiel"), ton: "ok" },
  agree: { dit: t("Revendeur agréé"), ton: "neutre" },
  inconnu: { dit: t("Vendeur non vérifié"), ton: "alerte" },
};

export function DealComparisonCard({ offres }: { offres: OffreLue[] }) {
  return (
    <Carte icon={Tag} titre={t("Offres trouvées par ONYX")}>
      <ul className="divide-y divide-texte/[0.06]">
        {offres.map((o) => (
          <li key={o.id} className="flex items-center gap-3 py-2 first:pt-0 last:pb-0">
            <div className="min-w-0 flex-1">
              <p className="truncate text-[0.8125rem] font-semibold" title={o.nom}>{o.nom}</p>
              <p className="mt-0.5 flex flex-wrap items-center gap-x-2 text-[0.6875rem] text-doux">
                {o.boutique}
                <span className={VENDEURS[o.vendeur].ton === "ok" ? "text-ok" : VENDEURS[o.vendeur].ton === "alerte" ? "text-alerte" : "text-doux"}>{VENDEURS[o.vendeur].dit}</span>
              </p>
            </div>
            <p className="shrink-0 text-right text-sm font-semibold tabular-nums">
              {o.prix}
              {o.remise > 0 && !o.gratuit && <span className="block text-[0.6875rem] font-normal text-discret">−{o.remise} %</span>}
            </p>
          </li>
        ))}
      </ul>
    </Carte>
  );
}

function ListeActus({ titres }: { titres: { titre: string; source: string; age: string | null }[] }) {
  return (
    <Carte icon={Newspaper} titre={t("Dans Actus")}>
      <ul className="space-y-2.5">
        {titres.map((a) => (
          <li key={a.titre + a.source} className="text-[0.8125rem] leading-snug">
            {a.titre}
            <span className="block text-[0.6875rem] text-discret">{[a.source, a.age].filter(Boolean).join(", ")}</span>
          </li>
        ))}
      </ul>
    </Carte>
  );
}

export function UpdateCard({ actuelle, proposee }: { actuelle: string; proposee: string | null }) {
  return (
    <Carte icon={Download} titre={proposee ? t("ONYX {0} est proposé", proposee) : t("Mise à jour d'ONYX")}>
      <div className="flex flex-wrap items-center justify-between gap-3">
        <p className="text-xs text-doux tabular-nums">{t("Version installée : {0}", actuelle)}</p>
        <Ouvre libelle={t("Ouvrir Mises à jour")} vue="maj" />
      </div>
    </Carte>
  );
}

export function BlockedSafetyCard({ quoi, raison }: { quoi: string; raison: string }) {
  return (
    <Carte icon={ShieldBan} titre={quoi} ton="erreur" aside={<Badge tone="erreur">{t("Bloqué")}</Badge>}>
      <p className="text-[0.8125rem] leading-relaxed text-doux">{raison}</p>
      <p className="mt-2 text-xs text-discret">{t("Ce refus est écrit dans ONYX : aucune phrase et aucune IA ne peut le lever.")}</p>
    </Carte>
  );
}

function Valeurs({ lignes }: { lignes: { nom: string; valeur: string }[] }) {
  return (
    <Carte icon={Monitor} titre={t("Lu à l'instant")}>
      <dl className="space-y-1.5">
        {lignes.map((l) => (
          <div key={l.nom} className="flex items-baseline justify-between gap-4 text-[0.8125rem]">
            <dt className="text-doux">{l.nom}</dt>
            <dd className="text-right font-medium tabular-nums select-text">{l.valeur}</dd>
          </div>
        ))}
      </dl>
    </Carte>
  );
}

function Ouvre({ libelle, vue }: { libelle: string; vue: ViewId }) {
  const { run, setAssistantOpen } = useAppState();
  return (
    <PillButton
      onClick={() => {
        setAssistantOpen(false);
        run({ type: "view", view: vue });
      }}
    >
      {libelle}
      <ArrowRight className="size-3.5" aria-hidden="true" />
    </PillButton>
  );
}

export function Bloc({ bloc: b }: { bloc: CopilotBlock }) {
  switch (b.type) {
    case "texte": return <Reponse texte={b.texte} />;
    case "accord": return <ApprovalDiffCard demande={b.demande} />;
    case "disques": return <DiskHealthCard disques={b.disques} />;
    case "sensi": return <SensitivityCard conversion={b.conversion} />;
    case "visee": return <AimWeaknessCard faible={b.faible} notes={b.notes} parties={b.parties} />;
    case "offres": return <DealComparisonCard offres={b.offres} />;
    case "actus": return <ListeActus titres={b.titres} />;
    case "maj": return <UpdateCard actuelle={b.actuelle} proposee={b.proposee} />;
    case "bloque": return <BlockedSafetyCard quoi={b.quoi} raison={b.raison} />;
    case "systeme": return <Valeurs lignes={b.lignes} />;
    case "bouton": return <Ouvre libelle={b.libelle} vue={b.vue} />;
  }
}

/** Fermer une ligne : même croix partout dans le copilote. */
export function Croix({ label, onClick }: { label: string; onClick: () => void }) {
  return (
    <button type="button" aria-label={label} title={label} onClick={onClick} className="grid size-7 shrink-0 place-items-center rounded-lg text-discret transition-colors hover:bg-fond/60 hover:text-texte">
      <X className="size-3.5" aria-hidden="true" />
    </button>
  );
}
