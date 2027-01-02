import Dexie, { type Table } from "dexie";
import { create } from "zustand";
import { PACKS } from "@/data/packsVisee";
import { verifieMode, type Pack, type Playlist } from "./plugins";
import type { Mode, Partie } from "./types";
import type { Viseur } from "@/lib/viseur";

export interface PackPose {
  id: string;
  pack: Pack;
  actif: boolean;
}
export interface ViseurGarde {
  id: string;
  nom: string;
  viseur: Viseur;
}
export interface Suivi {
  id: string;
  playlistId: string;
  date: number;
  secondes: number;
  /** Étapes jouées jusqu'au bout. */
  etapes: number;
}

class BaseVisee extends Dexie {
  parties!: Table<Partie, string>;
  modes!: Table<Mode, string>;
  playlists!: Table<Playlist, string>;
  viseurs!: Table<ViseurGarde, string>;
  packs!: Table<PackPose, string>;
  suivis!: Table<Suivi, string>;
  constructor() {
    super("onyx-visee");
    this.version(1).stores({ parties: "id, date", modes: "id", playlists: "id", viseurs: "id", packs: "id", suivis: "id, date" });
  }
}

/** Parties gardées : au-delà, les plus anciennes partent, sauf les records. */
const PARTIES_MAX = 3000;
/** Packs d'exemple livrés avec ONYX : présents, désactivés tant que le joueur ne les veut pas. */
const DEPART: PackPose[] = PACKS.map((pack) => ({ id: pack.id, pack, actif: false }));

interface Donnees {
  pret: boolean;
  /** La base du navigateur refuse d'écrire : tout marche, rien ne sera gardé. */
  volatile: boolean;
  parties: Partie[];
  modes: Mode[];
  playlists: Playlist[];
  viseurs: ViseurGarde[];
  packs: PackPose[];
  suivis: Suivi[];
}

export const useDonnees = create<Donnees>(() => ({ pret: false, volatile: false, parties: [], modes: [], playlists: [], viseurs: [], packs: DEPART, suivis: [] }));

let base: BaseVisee | null = null;
let charge: Promise<void> | null = null;

export function chargeDonnees(): Promise<void> {
  return (charge ??= (async () => {
    try {
      const b = new BaseVisee();
      const [parties, modes, playlists, viseurs, packs, suivis] = await Promise.all([b.parties.orderBy("date").reverse().toArray(), b.modes.toArray(), b.playlists.toArray(), b.viseurs.toArray(), b.packs.toArray(), b.suivis.orderBy("date").reverse().toArray()]);
      base = b;
      const poses = new Map(packs.map((p) => [p.id, p]));
      const livres = DEPART.map((d) => ({ ...d, actif: poses.get(d.id)?.actif ?? d.actif }));
      useDonnees.setState({
        pret: true,
        parties,
        // Un mode écrit par une version plus récente, ou abîmé, ne doit pas bloquer la page.
        modes: modes.filter((m) => verifieMode(m).length === 0),
        playlists,
        viseurs,
        packs: [...livres, ...packs.filter((p) => !DEPART.some((d) => d.id === p.id))],
        suivis,
      });
      if (parties.length > PARTIES_MAX) await allege(parties);
    } catch {
      useDonnees.setState({ pret: true, volatile: true });
    }
  })());
}

async function allege(parties: Partie[]) {
  const records = new Map<string, Partie>();
  for (const p of parties) {
    const cle = `${p.modeId}:${p.difficulte}:${p.duree}`;
    const r = records.get(cle);
    if (p.complete && (!r || p.score > r.score)) records.set(cle, p);
  }
  const garde = new Set([...records.values()].map((p) => p.id));
  const partent = parties.slice(PARTIES_MAX).filter((p) => !garde.has(p.id)).map((p) => p.id);
  await base?.parties.bulkDelete(partent);
}

const ecris = (geste: (b: BaseVisee) => PromiseLike<unknown>) => {
  if (!base) return;
  Promise.resolve(geste(base)).catch(() => useDonnees.setState({ volatile: true }));
};

const range = <T extends { id: string }>(liste: T[], x: T): T[] => (liste.some((e) => e.id === x.id) ? liste.map((e) => (e.id === x.id ? x : e)) : [x, ...liste]);
const ote = <T extends { id: string }>(liste: T[], id: string): T[] => liste.filter((e) => e.id !== id);

export const nouvelId = (prefixe: string) => `${prefixe}-${crypto.randomUUID().slice(0, 13)}`;

export const donnees = {
  partie(p: Partie) {
    useDonnees.setState((s) => ({ parties: [p, ...s.parties] }));
    ecris((b) => b.parties.put(p));
  },
  videHistorique() {
    useDonnees.setState({ parties: [], suivis: [] });
    ecris((b) => Promise.all([b.parties.clear(), b.suivis.clear()]));
  },
  mode(m: Mode) {
    useDonnees.setState((s) => ({ modes: range(s.modes, m) }));
    ecris((b) => b.modes.put(m));
  },
  oteMode(id: string) {
    useDonnees.setState((s) => ({ modes: ote(s.modes, id) }));
    ecris((b) => b.modes.delete(id));
  },
  playlist(p: Playlist) {
    useDonnees.setState((s) => ({ playlists: range(s.playlists, p) }));
    ecris((b) => b.playlists.put(p));
  },
  otePlaylist(id: string) {
    useDonnees.setState((s) => ({ playlists: ote(s.playlists, id) }));
    ecris((b) => b.playlists.delete(id));
  },
  viseur(v: ViseurGarde) {
    useDonnees.setState((s) => ({ viseurs: range(s.viseurs, v) }));
    ecris((b) => b.viseurs.put(v));
  },
  oteViseur(id: string) {
    useDonnees.setState((s) => ({ viseurs: ote(s.viseurs, id) }));
    ecris((b) => b.viseurs.delete(id));
  },
  /** Un pack qui apporte des sons, un hitmarker ou un thème remplace celui qui apportait la même chose. */
  pack(p: PackPose) {
    const memeRole = (a: Pack, b: Pack) => Boolean((a.sons && b.sons) || (a.hitmarker && b.hitmarker) || (a.theme && b.theme));
    const eteints = p.actif ? useDonnees.getState().packs.filter((x) => x.actif && x.id !== p.id && memeRole(x.pack, p.pack)).map((x) => ({ ...x, actif: false })) : [];
    useDonnees.setState((s) => ({ packs: eteints.reduce(range, range(s.packs, p)) }));
    ecris((b) => b.packs.bulkPut([p, ...eteints]));
  },
  otePack(id: string) {
    useDonnees.setState((s) => ({ packs: ote(s.packs, id) }));
    ecris((b) => b.packs.delete(id));
  },
  suivi(x: Suivi) {
    useDonnees.setState((s) => ({ suivis: range(s.suivis, x) }));
    ecris((b) => b.suivis.put(x));
  },
};

export const packLivre = (id: string): boolean => DEPART.some((d) => d.id === id);
