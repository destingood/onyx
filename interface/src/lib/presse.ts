import { t } from "./langue";

/** Copie un texte et rend la phrase à afficher, réussite ou échec. */
export async function copie(texte: string, fait: string): Promise<string> {
  try {
    await navigator.clipboard.writeText(texte);
    return fait;
  } catch {
    return t("Windows a refusé la copie. Réessaie.");
  }
}
