import { simplifie } from "../core/safety";

/** Recherche plein texte, sur ce PC, sans modèle ni réseau : BM25 sur des mots sans accents. */
export interface Document {
  id: string;
  titre: string;
  texte: string;
}
export interface Extrait {
  id: string;
  titre: string;
  passage: string;
  score: number;
}

const VIDES = new Set("les des une est que qui dans pour par sur avec pas plus mon mes ton tes son ses the and for with that this what how est-ce quoi comment quel quelle sont aux leur elle ils nous vous etre avoir fait faire".split(" "));
/** Pluriels et terminaisons courantes ramenés à une racine : assez pour des phrases courtes. */
const racine = (m: string) => (m.length > 4 ? m.replace(/(?:ements?|ations?|ing|es|s|e)$/, "") : m);
export const mots = (s: string): string[] => simplifie(s).split(/[^a-z0-9]+/).filter((m) => m.length > 1 && !VIDES.has(m)).map(racine);

interface Fiche {
  doc: Document;
  compte: Map<string, number>;
  longueur: number;
}
const K = 1.4;
const B = 0.7;

export class RagIndex {
  private fiches: Fiche[] = [];
  private frequence = new Map<string, number>();
  private moyenne = 1;

  constructor(docs: readonly Document[]) {
    for (const doc of docs) {
      // Le titre compte double : il dit le sujet.
      const m = [...mots(doc.titre), ...mots(doc.titre), ...mots(doc.texte)];
      const compte = new Map<string, number>();
      for (const x of m) compte.set(x, (compte.get(x) ?? 0) + 1);
      for (const x of compte.keys()) this.frequence.set(x, (this.frequence.get(x) ?? 0) + 1);
      this.fiches.push({ doc, compte, longueur: m.length });
    }
    this.moyenne = Math.max(1, this.fiches.reduce((n, f) => n + f.longueur, 0) / Math.max(1, this.fiches.length));
  }

  cherche(question: string, max = 5): Extrait[] {
    const q = [...new Set(mots(question))];
    const n = this.fiches.length;
    return this.fiches
      .map(({ doc, compte, longueur }) => {
        let score = 0;
        for (const m of q) {
          const tf = compte.get(m);
          if (!tf) continue;
          const df = this.frequence.get(m)!;
          score += Math.log(1 + (n - df + 0.5) / (df + 0.5)) * ((tf * (K + 1)) / (tf + K * (1 - B + (B * longueur) / this.moyenne)));
        }
        return { id: doc.id, titre: doc.titre, passage: passage(doc.texte, q), score };
      })
      .filter((e) => e.score > 0)
      .sort((a, b) => b.score - a.score)
      .slice(0, max);
  }
}

/** La phrase du document qui contient le plus de mots cherchés. */
function passage(texte: string, q: readonly string[]): string {
  const phrases = texte.split(/(?<=[.!?])\s+|\n+/).filter((p) => p.trim());
  let mieux = phrases[0] ?? "";
  let note = -1;
  for (const p of phrases) {
    const m = new Set(mots(p));
    const n = q.filter((x) => m.has(x)).length;
    if (n > note) [mieux, note] = [p, n];
  }
  return mieux.trim().slice(0, 320);
}

export const chercheTextes = (textes: readonly string[], question: string, max: number): string[] =>
  new RagIndex(textes.map((texte, i) => ({ id: String(i), titre: "", texte }))).cherche(question, max).map((e) => textes[Number(e.id)]!);
