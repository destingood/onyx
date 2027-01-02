import { MODES } from "@/data/modesVisee";
import paliers from "@/data/paliers.json";
import { calibre } from "./analyse";
import type { Difficulte, Mode, Paliers } from "./types";

const fixes = paliers as unknown as Record<string, Record<Difficulte, Paliers>>;
const calcules = new Map<string, Paliers>();

/** Paliers du studio : donnés pour « Moyen », ils suivent la difficulté. */
const PART: Record<Difficulte, number> = { facile: 1.15, moyen: 1, difficile: 0.85, cauchemar: 0.7 };

/** Modes d'ONYX : table fixe. Mode du joueur : ses seuils, sinon un calcul fait une fois. */
export function paliersDuMode(mode: Mode, difficulte: Difficulte): Paliers {
  const fixe = fixes[mode.id]?.[difficulte];
  if (fixe && MODES.some((m) => m.id === mode.id)) return fixe;
  if (mode.paliers) return mode.paliers.map((p) => Math.round(p * PART[difficulte])) as unknown as Paliers;
  const cle = `${difficulte}:${JSON.stringify({ ...mode, id: "", nom: "", description: "" })}`;
  let p = calcules.get(cle);
  if (!p) {
    p = calibre(mode, difficulte, 1);
    calcules.set(cle, p);
  }
  return p;
}
