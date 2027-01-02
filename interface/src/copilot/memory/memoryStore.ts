import Dexie, { type Table } from "dexie";
import { create } from "zustand";
import { z } from "zod";
import { contientSecret } from "../core/safety";
import { chercheTextes } from "./ragIndex";

/** Ce que NIX retient. Tout reste sur ce PC ; seuls des faits lus par un outil ou dits par le joueur y entrent. */
export const materielSchema = z.object({ id: z.string(), date: z.number(), resume: z.string().max(400) });
export const preferenceSchema = z.object({ id: z.string().min(1).max(60), valeur: z.string().min(1).max(300), date: z.number(), source: z.enum(["joueur", "outil"]) });
export const reglageSchema = z.object({
  id: z.string(),
  date: z.number(),
  outil: z.string(),
  titre: z.string(),
  avant: z.string(),
  apres: z.string(),
  statut: z.enum(["fait", "partiel", "annule"]),
  avis: z.enum(["utile", "neutre", "regression"]).nullable(),
  /** L'avis a été demandé, ou écarté : il ne revient pas. */
  demande: z.boolean(),
  /** Ligne à citer pour annuler ; null : sans retour. */
  rollback: z.object({ id: z.string(), ou: z.enum(["page", "onyx"]), donnees: z.string().max(2000).optional() }).nullable(),
});
export const constatSchema = z.object({ id: z.string(), date: z.number(), texte: z.string().min(1).max(400), source: z.string().max(60) });

export type Materiel = z.infer<typeof materielSchema>;
export type Preference = z.infer<typeof preferenceSchema>;
export type ReglageNote = z.infer<typeof reglageSchema>;
export type Constat = z.infer<typeof constatSchema>;

export const COLLECTIONS = ["hardware_snapshot", "user_preferences", "tweak_ledger", "insights_summary"] as const;
export type Collection = (typeof COLLECTIONS)[number];
interface Contenu {
  hardware_snapshot: Materiel[];
  user_preferences: Preference[];
  tweak_ledger: ReglageNote[];
  insights_summary: Constat[];
}

const JOUR = 86_400_000;
export const PLAFONDS: Record<Collection, { max: number; jours: number | null }> = {
  hardware_snapshot: { max: 10, jours: null },
  user_preferences: { max: 50, jours: null },
  tweak_ledger: { max: 200, jours: 365 },
  insights_summary: { max: 100, jours: 180 },
};
/** Un réglage se juge à l'usage : l'avis se demande après trois jours, une seule fois. */
export const DELAI_AVIS = 3 * JOUR;
export const RESUME_MAX = 1500;

class BaseCopilote extends Dexie {
  hardware_snapshot!: Table<Materiel, string>;
  user_preferences!: Table<Preference, string>;
  tweak_ledger!: Table<ReglageNote, string>;
  insights_summary!: Table<Constat, string>;
  constructor() {
    super("onyx-copilote");
    this.version(1).stores({ hardware_snapshot: "id, date", user_preferences: "id, date", tweak_ledger: "id, date", insights_summary: "id, date" });
  }
}

interface Memoire extends Contenu {
  pret: boolean;
  /** La base du navigateur refuse d'écrire : rien ne sera gardé après la fermeture, et l'écran le dit. */
  volatile: boolean;
}
const VIDE: Contenu = { hardware_snapshot: [], user_preferences: [], tweak_ledger: [], insights_summary: [] };
export const useMemoire = create<Memoire>(() => ({ pret: false, volatile: false, ...VIDE }));

let base: BaseCopilote | null = null;
let charge: Promise<void> | null = null;

/** Les plus récents d'abord, dans la limite de la collection. */
export function tronque<T extends { date: number }>(c: Collection, liste: readonly T[], maintenant: number): T[] {
  const { max, jours } = PLAFONDS[c];
  return liste.filter((x) => jours === null || x.date >= maintenant - jours * JOUR).sort((a, b) => b.date - a.date).slice(0, max);
}

const SCHEMAS = { hardware_snapshot: materielSchema, user_preferences: preferenceSchema, tweak_ledger: reglageSchema, insights_summary: constatSchema } as const;
const nets = <T extends { date: number }>(c: Collection, lignes: unknown[]): T[] => tronque(c, lignes.flatMap((l) => { const r = SCHEMAS[c].safeParse(l); return r.success ? [r.data as unknown as T] : []; }), Date.now());

export function chargeMemoire(): Promise<void> {
  return (charge ??= (async () => {
    try {
      const b = new BaseCopilote();
      const [m, p, r, c] = await Promise.all([b.hardware_snapshot.toArray(), b.user_preferences.toArray(), b.tweak_ledger.toArray(), b.insights_summary.toArray()]);
      base = b;
      useMemoire.setState({ pret: true, hardware_snapshot: nets("hardware_snapshot", m), user_preferences: nets("user_preferences", p), tweak_ledger: nets("tweak_ledger", r), insights_summary: nets("insights_summary", c) });
      await Promise.all(COLLECTIONS.map(ecrit));
    } catch {
      useMemoire.setState({ pret: true, volatile: true });
    }
  })());
}

/** La base suit l'écran : une collection est réécrite entière, elle ne dépasse jamais 200 lignes. */
async function ecrit(c: Collection): Promise<void> {
  const b = base;
  if (!b) return;
  const lignes = useMemoire.getState()[c];
  try {
    await b.transaction("rw", b.table(c), async () => {
      await b.table(c).clear();
      await b.table(c).bulkPut(lignes);
    });
  } catch {
    useMemoire.setState({ volatile: true });
  }
}

async function pose<C extends Collection>(c: C, liste: Contenu[C][number][]): Promise<void> {
  useMemoire.setState({ [c]: tronque(c, liste, Date.now()) } as Partial<Memoire>);
  await ecrit(c);
}

export class SecretRefuse extends Error {}
const sansSecret = (...textes: string[]) => {
  if (textes.some(contientSecret)) throw new SecretRefuse("secret");
};
const neuf = () => crypto.randomUUID();

export async function noteMateriel(resume: string): Promise<void> {
  const avant = useMemoire.getState().hardware_snapshot;
  // Même matériel : seule la date bouge, l'historique ne garde que les changements.
  const liste = avant[0]?.resume === resume ? [{ ...avant[0], date: Date.now() }, ...avant.slice(1)] : [{ id: neuf(), date: Date.now(), resume }, ...avant];
  await pose("hardware_snapshot", liste);
}

export async function notePreference(cle: string, valeur: string, source: Preference["source"]): Promise<void> {
  sansSecret(cle, valeur);
  const p = preferenceSchema.parse({ id: cle.trim(), valeur: valeur.trim(), date: Date.now(), source });
  await pose("user_preferences", [p, ...useMemoire.getState().user_preferences.filter((x) => x.id !== p.id)]);
}

export async function noteReglage(r: Omit<ReglageNote, "avis" | "demande" | "date"> & { date?: number }): Promise<void> {
  await pose("tweak_ledger", [{ date: Date.now(), ...r, avis: null, demande: false }, ...useMemoire.getState().tweak_ledger.filter((x) => x.id !== r.id)]);
}

export async function changeReglage(id: string, p: Partial<Pick<ReglageNote, "statut" | "avis" | "demande" | "rollback">>): Promise<void> {
  await pose("tweak_ledger", useMemoire.getState().tweak_ledger.map((x) => (x.id === id ? { ...x, ...p } : x)));
}

export async function noteConstat(texte: string, source: string): Promise<void> {
  sansSecret(texte);
  const avant = useMemoire.getState().insights_summary.filter((x) => x.texte !== texte);
  await pose("insights_summary", [constatSchema.parse({ id: neuf(), date: Date.now(), texte, source }), ...avant]);
}

/** Correction à la main, depuis « Ce que NIX sait de moi ». */
export async function corrige(c: "user_preferences" | "insights_summary", id: string, texte: string): Promise<void> {
  sansSecret(texte);
  if (c === "user_preferences") await pose(c, useMemoire.getState()[c].map((x) => (x.id === id ? preferenceSchema.parse({ ...x, valeur: texte.trim(), source: "joueur" }) : x)));
  else await pose(c, useMemoire.getState()[c].map((x) => (x.id === id ? constatSchema.parse({ ...x, texte: texte.trim() }) : x)));
}

export async function oublie(c: Collection, id: string): Promise<void> {
  useMemoire.setState((s) => ({ [c]: (s[c] as { id: string }[]).filter((x) => x.id !== id) }) as Partial<Memoire>);
  await ecrit(c);
}

export async function oublieTout(): Promise<void> {
  useMemoire.setState({ ...VIDE });
  await Promise.all(COLLECTIONS.map(ecrit));
}

export function exporteMemoire(): string {
  const s = useMemoire.getState();
  return JSON.stringify({ onyx: "copilote-memoire", version: 1, date: new Date().toISOString(), ...Object.fromEntries(COLLECTIONS.map((c) => [c, s[c]])) }, null, 2);
}

/** Le réglage dont l'effet peut se juger aujourd'hui. */
export const avisAttendu = (registre: readonly ReglageNote[], maintenant: number): ReglageNote | null =>
  registre.filter((r) => r.statut !== "annule" && r.avis === null && !r.demande && maintenant - r.date >= DELAI_AVIS).at(-1) ?? null;

const AVIS = { utile: "utile", neutre: "neutre", regression: "régression" } as const;

/** Ce qu'une IA reçoit de la mémoire : ce qui touche la question, sans dépasser 1 500 caractères. */
export function resumePourIA(question: string): string {
  const s = useMemoire.getState();
  const lignes = [
    ...s.user_preferences.map((p) => `Préférence, ${p.id} : ${p.valeur}`),
    ...s.hardware_snapshot.slice(0, 1).map((m) => `PC (lu le ${new Date(m.date).toISOString().slice(0, 10)}) : ${m.resume}`),
    ...s.tweak_ledger.filter((r) => r.statut !== "annule").map((r) => `Réglage du ${new Date(r.date).toISOString().slice(0, 10)}, ${r.titre} : ${r.avant} -> ${r.apres}${r.avis ? `, avis du joueur : ${AVIS[r.avis]}` : ""}`),
    ...s.insights_summary.map((c) => `Constat : ${c.texte}`),
  ];
  const liees = new Set(chercheTextes(lignes, question, 12));
  const fixes = lignes.filter((l) => l.startsWith("Préférence") || l.startsWith("PC"));
  let total = "";
  for (const l of [...new Set([...fixes, ...liees])]) {
    if (total.length + l.length + 1 > RESUME_MAX) break;
    total += `${total ? "\n" : ""}${l}`;
  }
  return total;
}
