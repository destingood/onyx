import type { CopilotContextSnapshot } from "./types";

export const enJeu = (c: Pick<CopilotContextSnapshot, "partie" | "modeJeu">): boolean => c.partie || c.modeJeu;

const LIGNES = 2;
const CARACTERES = 160;

/** « Radio Course » : en partie, deux lignes et 160 caractères, sans mise en forme. */
export function radioCourse(texte: string): string {
  const lignes = texte
    .replace(/```[\s\S]*?(?:```|$)/g, " ")
    .replace(/[*_#>`|]+/g, "")
    .split(/\n+/)
    .map((l) => l.replace(/^\s*(?:[-•]|\d+[.)])\s+/, "").replace(/\s+/g, " ").trim())
    .filter(Boolean)
    .slice(0, LIGNES)
    .join("\n");
  if (lignes.length <= CARACTERES) return lignes;
  const coupe = lignes.slice(0, CARACTERES - 1);
  const fin = Math.max(coupe.lastIndexOf(" "), coupe.lastIndexOf("\n"));
  return `${coupe.slice(0, fin > 80 ? fin : undefined).trimEnd()}…`;
}
