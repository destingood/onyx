import type { Pack, Playlist, Plugin } from "./plugins";
import type { Mode } from "./types";

export interface Accueil {
  modes: Mode[];
  playlists: Playlist[];
  pack: Pack | null;
  viseur: Extract<Plugin, { type: "viseur" }> | null;
  /** Étapes dont le mode n'existe ni ici ni dans le fichier. */
  absents: string[];
}

const pareil = (a: Mode, b: Mode) => JSON.stringify({ ...a, id: "" }) === JSON.stringify({ ...b, id: "" });

/** Ce qu'un import ajoute. Un identifiant déjà pris par autre chose en reçoit un neuf : rien n'est jamais écrasé. */
export function accueille(plugin: Plugin, connus: readonly Mode[], playlists: readonly Playlist[], neuf: (prefixe: string) => string): Accueil {
  const vide: Accueil = { modes: [], playlists: [], pack: null, viseur: null, absents: [] };
  if (plugin.type === "viseur") return { ...vide, viseur: plugin };
  if (plugin.type === "pack") return { ...vide, pack: plugin };
  const noms = new Map<string, string>();
  const modes: Mode[] = [];
  for (const m of plugin.type === "mode" ? [plugin.mode as Mode] : ((plugin.modes ?? []) as Mode[])) {
    const pris = connus.find((c) => c.id === m.id);
    if (pris && pareil(pris, m)) continue;
    const id = !m.id || pris || modes.some((x) => x.id === m.id) ? neuf("mode") : m.id;
    if (m.id) noms.set(m.id, id);
    modes.push({ ...m, id });
  }
  if (plugin.type === "mode") return { ...vide, modes };
  const etapes = plugin.playlist.etapes.map((e) => ({ ...e, mode: noms.get(e.mode) ?? e.mode }));
  const absents = [...new Set(etapes.map((e) => e.mode))].filter((id) => !connus.some((c) => c.id === id) && !modes.some((m) => m.id === id));
  const id = playlists.some((p) => p.id === plugin.playlist.id) ? neuf("liste") : plugin.playlist.id;
  return { ...vide, modes, playlists: [{ ...plugin.playlist, id, etapes }], absents };
}
