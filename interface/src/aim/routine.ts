import { PLAYLISTS, ROUTINE } from "@/data/packsVisee";
import { faibleEtFort, notesAxes } from "./analyse";
import type { Playlist } from "./plugins";
import type { Categorie, Partie } from "./types";
import { paliersDe } from "./useAim";

/** L'axe le plus faible des 30 derniers jours et la playlist qui le travaille. null : trop peu de parties pour comparer. */
export function routineDuJour(parties: readonly Partie[], maintenant: number): { axe: Categorie; playlist: Playlist } | null {
  const f = faibleEtFort(notesAxes(parties, paliersDe, maintenant));
  const playlist = f && PLAYLISTS.find((p) => p.id === ROUTINE[f.faible]);
  return f && playlist ? { axe: f.faible, playlist } : null;
}
