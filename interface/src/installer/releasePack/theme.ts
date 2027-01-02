import type { CSSProperties } from "react";
import { inOnyx } from "@/lib/host";
import { type ChampMedia, FOND, type ReleasePack } from "./releasePackSchema";

/** Les couleurs de la version sur toute la scène : les composants d'ONYX prennent la teinte sans rien savoir du pack. */
export function teinte(pack: ReleasePack): CSSProperties {
  const { accentHex } = pack.theme;
  return {
    "--color-accent": accentHex,
    "--color-accent-vif": `color-mix(in oklab, ${accentHex} 78%, white)`,
    "--color-fond": FOND,
    "--color-carte": "#0e1113",
    "--color-tuile": "#171b1e",
    "--color-trait": "#2b3135",
    "--shadow-accent": `0 10px 30px -12px color-mix(in srgb, ${accentHex} 55%, transparent)`,
  } as CSSProperties;
}

export const sansV = (version: string) => version.replace(/^v/, "");

/** Dans ONYX, le média passe par C# (adresse et poids contrôlés) ; un échec laisse le décor dessiné en place. */
export function adresseMedia(pack: ReleasePack, champ: ChampMedia): string | undefined {
  const url = pack.media?.[champ];
  return url && (inOnyx ? `/drop/${encodeURIComponent(sansV(pack.version))}/${champ}` : url);
}
