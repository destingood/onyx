import { ask, inOnyx } from "./host";
import { t } from "./langue";

/** Enregistre un texte. Dans ONYX, c'est Windows qui demande où ; rend la phrase à afficher, ou null si le joueur a annulé. */
export async function enregistre(nom: string, contenu: string): Promise<string | null> {
  if (inOnyx) {
    try {
      return (await ask<{ fait: boolean }>("visee-exporte", { nom, texte: contenu })).fait ? t("Fichier enregistré.") : null;
    } catch {
      return t("Le fichier n'a pas pu être enregistré.");
    }
  }
  const lien = document.createElement("a");
  lien.href = URL.createObjectURL(new Blob([contenu], { type: "application/json" }));
  lien.download = nom;
  lien.click();
  URL.revokeObjectURL(lien.href);
  return t("Fichier enregistré.");
}
