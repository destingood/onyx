import { z } from "zod";
import { type Profil, RATIOS } from "@/aim/balistique";
import { useAim } from "@/aim/useAim";
import { t } from "@/lib/langue";
import { changeReglage, noteReglage } from "../memory/memoryStore";
import { type Billet, hote } from "./host";
import type { ApprovalRequest, RollbackToken } from "./types";

/**
 * Proposer, accepter, exécuter, annuler. Aucune IA n'appelle ce fichier : seuls les boutons des cartes le font.
 * Les écritures sur Windows passent par un ticket à usage unique d'ONYX ; celles de la page restent ici.
 */
interface Locale {
  fait: () => void;
  /** État d'avant, pour annuler. */
  retour: string;
}
const locales = new Map<string, Locale>();
const VALABLE_S = 300;

const profilSchema = z.object({ jeu: z.string(), dpi: z.number(), sens: z.number(), fov: z.number(), ratio: z.enum(Object.keys(RATIOS) as [keyof typeof RATIOS]) });
const retourSchema = z.discriminatedUnion("genre", [z.object({ genre: z.literal("profil"), profil: profilSchema }), z.object({ genre: z.literal("routine") })]);

const neutre = { externe: false, etat: "attente", bilan: null, rollback: null } as const;

export const demandeDe = (b: Billet, externe: boolean): ApprovalRequest => ({ ...neutre, ticket: b.ticket, outil: b.outil, titre: b.titre, avant: b.avant, apres: b.apres, detail: b.detail, risque: b.risque, retour: b.retour, expire: Date.now() + b.expire * 1000, externe });

function demandeLocale(d: Pick<ApprovalRequest, "outil" | "titre" | "avant" | "apres" | "detail" | "externe" | "ouvre">, l: Locale): ApprovalRequest {
  const ticket = `page-${crypto.randomUUID()}`;
  locales.set(ticket, l);
  return { ...neutre, ...d, ticket, risque: "reversible-write", retour: true, expire: Date.now() + VALABLE_S * 1000 };
}

export function proposeProfil(profil: Profil, externe: boolean): ApprovalRequest {
  const avant = useAim.getState().profil;
  return demandeLocale(
    { outil: "profil-visee", titre: t("Changer ton profil de visée"), avant: profilDit(avant), apres: profilDit(profil), detail: t("Seul l'entraînement à la visée change. Dans ton jeu, recopie la valeur toi-même."), externe },
    { fait: () => useAim.setState({ profil }), retour: JSON.stringify({ genre: "profil", profil: avant }) },
  );
}

export const proposeRoutine = (nom: string, detail: string, externe: boolean, fait: () => void): ApprovalRequest =>
  demandeLocale({ outil: "routine-visee", titre: t("Lancer une routine de visée"), avant: t("Aucune partie en cours"), apres: nom, detail, externe, ouvre: "visee" }, { fait, retour: JSON.stringify({ genre: "routine" }) });

const profilDit = (p: Profil) => t("{0} : {1} à {2} DPI", p.jeu, p.sens, p.dpi);
const message = (e: unknown) => (e instanceof Error && e.message ? e.message : t("L'action n'a pas abouti."));

/** Exécute une proposition acceptée par un clic. Un ticket ne sert qu'une fois, et pas après sa date. */
export async function execute(d: ApprovalRequest): Promise<ApprovalRequest> {
  if (d.etat !== "attente" || d.risque === "blocked") return d;
  if (Date.now() > d.expire) {
    locales.delete(d.ticket);
    return { ...d, etat: "expire", bilan: t("Cette proposition a expiré. Redemande-la.") };
  }
  const l = locales.get(d.ticket);
  let fini: ApprovalRequest;
  try {
    if (l) {
      locales.delete(d.ticket);
      l.fait();
      fini = { ...d, etat: "fait", bilan: null, rollback: { id: d.ticket, ou: "page", donnees: l.retour } };
    } else {
      const r = await hote.execute(d.ticket);
      const pose = r.statut === "fait" || r.statut === "partiel";
      fini = { ...d, etat: r.statut, bilan: r.detail ?? r.reponse, rollback: pose && d.retour && r.ligne ? { id: r.ligne, ou: "onyx" } : null };
    }
  } catch (e) {
    return { ...d, etat: "echec", bilan: message(e) };
  }
  if (fini.etat === "fait" || fini.etat === "partiel")
    await noteReglage({ id: fini.rollback?.id ?? d.ticket, outil: d.outil, titre: d.titre, avant: d.avant, apres: d.apres, statut: fini.etat, rollback: fini.rollback });
  return fini;
}

export async function refuse(d: ApprovalRequest): Promise<ApprovalRequest> {
  if (d.etat !== "attente") return d;
  if (!locales.delete(d.ticket)) await hote.refuse(d.ticket).catch(() => undefined); // ticket déjà expiré : même résultat
  return { ...d, etat: "refuse", bilan: null };
}

/** Remet l'état d'avant. Lève une erreur lisible si ONYX ne peut plus annuler. */
export async function annule(r: RollbackToken): Promise<void> {
  if (r.ou === "onyx") await hote.annule(r.id);
  else {
    const x = retourSchema.parse(JSON.parse(r.donnees ?? "null"));
    if (x.genre === "profil") useAim.setState({ profil: x.profil });
    else useAim.setState({ session: null });
  }
  await changeReglage(r.id, { statut: "annule", rollback: null });
}
