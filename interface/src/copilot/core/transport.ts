import { fluxSchema, hote, ouvrePorte } from "./host";
import { corps, type Consigne, type IdMoteur, lecteur, type Reponse } from "./providers";

/** Pourquoi un moteur n'a pas répondu. Codes de C# (`copilote-flux`), plus les deux délais comptés ici. */
export class PanneIA extends Error {
  constructor(
    readonly code: string,
    readonly statut: number | null = null,
    readonly detail: string | null = null,
    readonly attente: number | null = null,
  ) {
    super(code);
  }
}

export interface Delais {
  /** Attente du premier morceau : un modèle local se charge d'abord en mémoire. */
  premier: number;
  entre: number;
  total: number;
  /** Première attente entre deux essais ; elle double. */
  reprise: number;
}
export const DELAIS_LOCAL: Delais = { premier: 60_000, entre: 20_000, total: 120_000, reprise: 400 };
export const DELAIS_CLOUD: Delais = { premier: 45_000, entre: 30_000, total: 180_000, reprise: 800 };
const ESSAIS = 3;
const ATTENTE_MAX = 8_000;

/** Seules les pannes passagères se réessaient. Une clé fausse ou une demande refusée ne changera pas d'avis. */
export const passagere = (p: PanneIA): boolean => p.code === "reseau" || (p.code === "http" && (p.statut === 429 || (p.statut ?? 0) >= 500));

const pause = (ms: number, signal: AbortSignal) =>
  new Promise<void>((ok, ko) => {
    const fin = () => (clearTimeout(minuteur), ko(new PanneIA("arret")));
    const minuteur = setTimeout(() => (signal.removeEventListener("abort", fin), ok()), ms);
    if (signal.aborted) fin();
    else signal.addEventListener("abort", fin, { once: true });
  });

async function unEssai(moteur: IdMoteur, json: string, signal: AbortSignal, d: Delais, texte: (s: string) => void): Promise<Reponse> {
  if (signal.aborted) throw new PanneIA("arret");
  const porte = await ouvrePorte();
  const l = lecteur(moteur);
  return await new Promise<Reponse>((ok, ko) => {
    let id: string | null = null;
    let fini = false;
    // Un morceau peut arriver avant la réponse qui donne son numéro.
    const avance: unknown[] = [];
    let garde = setTimeout(() => abandonne("delai"), d.premier);
    const total = setTimeout(() => abandonne("delai"), d.total);

    const ferme = () => {
      fini = true;
      clearTimeout(garde);
      clearTimeout(total);
      coupe();
      signal.removeEventListener("abort", surArret);
    };
    const abandonne = (code: string) => {
      if (fini) return;
      if (id) void hote.arrete(id).catch(() => undefined); // déjà fini côté Windows
      ferme();
      ko(new PanneIA(code));
    };
    const surArret = () => abandonne("arret");
    const recoit = (data: unknown) => {
      const f = fluxSchema.safeParse(data);
      if (!f.success || fini) return;
      if (id === null) return void avance.push(data);
      if (f.data.id !== id) return;
      for (const ligne of f.data.lignes ?? []) {
        clearTimeout(garde);
        garde = setTimeout(() => abandonne("delai"), d.entre);
        const neuf = l.lit(ligne);
        if (neuf) texte(neuf);
      }
      if (!f.data.fin) return;
      ferme();
      if (f.data.erreur) ko(new PanneIA(f.data.erreur, f.data.statut ?? null, f.data.detail ?? null, f.data.attente ?? null));
      else ok(l.fini());
    };
    const coupe = porte.ecoute((evt, data) => evt === "copilote-flux" && recoit(data));
    signal.addEventListener("abort", surArret, { once: true });
    hote.envoie(moteur, json).then(
      (n) => {
        id = n;
        if (fini) return void hote.arrete(n).catch(() => undefined);
        for (const x of avance.splice(0)) recoit(x);
      },
      (e: Error) => {
        if (fini) return;
        ferme();
        ko(new PanneIA("reseau", null, e.message));
      },
    );
  });
}

/** Une demande à un moteur : flux, délais, arrêt, et de nouveaux essais tant que rien n'est encore arrivé. */
export async function demandeIA(moteur: IdMoteur, consigne: Consigne, signal: AbortSignal, d: Delais, texte: (s: string) => void): Promise<Reponse> {
  const json = corps(moteur, consigne);
  for (let essai = 1; ; essai++) {
    let recu = false;
    try {
      const r = await unEssai(moteur, json, signal, d, (s) => {
        recu = true;
        texte(s);
      });
      if (r.fin === "erreur") throw new PanneIA("flux", null, r.erreur);
      return r;
    } catch (e) {
      const p = e instanceof PanneIA ? e : new PanneIA("reseau", null, e instanceof Error ? e.message : null);
      if (recu || essai >= ESSAIS || !passagere(p)) throw p;
      await pause(Math.min(ATTENTE_MAX, p.attente ? p.attente * 1000 : d.reprise * 2 ** (essai - 1)), signal);
    }
  }
}
