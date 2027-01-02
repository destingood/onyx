import { z } from "zod";
import { DEPART, type ReleaseNotes, type UpdateAdapter, UpdateError, type UpdateErrorCode, type UpdateSnapshot, estime, messageDe, plusRecente, releaseSchema } from "./contract";

/** Manifeste publié par .github/workflows/release.yml (latest.json). */
const manifeste = z.object({
  version: z.string(),
  url: z.string(),
  size: z.number().int().positive(),
  sha256: z.string().regex(/^[0-9a-f]{64}$/i),
  signature: z.string().nullish(),
  date: z.string().nullish(),
  mandatory: z.boolean().optional(),
  notes: releaseSchema.shape.notes.optional(),
  fullBytes: z.number().int().positive().nullish(),
  files: z.number().int().min(0).nullish(),
  /** Habillage de la version ; contrôlé à part, il ne bloque jamais la mise à jour. */
  pack: z.unknown().optional(),
});
type Manifeste = z.infer<typeof manifeste>;

export interface HttpManifestOptions {
  manifestUrl: string;
  betaManifestUrl?: string;
  currentVersion: string;
  /** Reçoit un fichier déjà contrôlé. C'est à la coque native de le lancer : un navigateur ne le peut pas. */
  install: (file: Blob, version: string) => Promise<void>;
  inGame?: () => Promise<boolean>;
  /** Octets libres là où la coque écrit le fichier. Absent : estimation du navigateur, sinon pas de contrôle. */
  freeBytes?: () => Promise<number | null>;
  /** SubjectPublicKeyInfo ECDSA P-256 en base64. Présente, une signature absente ou fausse bloque. */
  publicKey?: string;
  fetch?: typeof fetch;
  wait?: (ms: number) => Promise<void>;
}

const ESSAIS = 4;
/** 2 s, 4 s, 8 s : un serveur en panne n'est pas martelé. */
export const attente = (essai: number) => 1000 * 2 ** essai;

const octets = (b64: string) => Uint8Array.from(atob(b64), (c) => c.charCodeAt(0));
const hexa = (b: ArrayBuffer) => [...new Uint8Array(b)].map((x) => x.toString(16).padStart(2, "0")).join("");

/** Web Crypto attend « r || s » sur 64 octets ; .NET SignData rend déjà ce format. Même message que SignatureMaj.cs. */
async function signatureValide(m: Manifeste, clePublique: string): Promise<boolean> {
  const v = /(\d{1,6})\.(\d{1,6})/.exec(m.version);
  if (!m.signature || !v) return false;
  try {
    const cle = await crypto.subtle.importKey("spki", octets(clePublique), { name: "ECDSA", namedCurve: "P-256" }, false, ["verify"]);
    const message = new TextEncoder().encode(`onyx-maj|${Number(v[1])}.${Number(v[2])}|${m.sha256.toLowerCase()}`);
    return await crypto.subtle.verify({ name: "ECDSA", hash: "SHA-256" }, cle, octets(m.signature.trim()), message);
  } catch {
    return false; // clé ou signature illisible
  }
}

function sure(adresse: string, base?: string): string {
  let url: URL;
  try {
    url = new URL(adresse, base);
  } catch {
    throw new UpdateError("lien");
  }
  if (url.protocol !== "https:") throw new UpdateError("lien");
  return url.href;
}

/**
 * Mise à jour par manifeste HTTPS, pour une coque autre que la fenêtre d'ONYX (Tauri, Electron, navigateur).
 * ONYX n'en a pas besoin : sa couche C# fait tout, et la CSP de sa page interdit le réseau.
 */
export class HttpManifestAdapter implements UpdateAdapter {
  private etat: UpdateSnapshot;
  private cible: Manifeste | null = null;
  private fichier: Blob | null = null;
  private arret: AbortController | null = null;
  /** Octets déjà reçus d'une version : la pause les garde, la reprise demande la suite. */
  private recus: { sha256: string; fait: number; morceaux: Uint8Array<ArrayBuffer>[] } | null = null;
  private enPause = false;
  private readonly ecoute = new Set<(s: UpdateSnapshot) => void>();

  constructor(private readonly o: HttpManifestOptions) {
    this.etat = { ...DEPART, currentVersion: o.currentVersion, signed: Boolean(o.publicKey) };
  }

  snapshot = async () => this.etat;
  listen = (f: (s: UpdateSnapshot) => void) => {
    this.ecoute.add(f);
    return () => void this.ecoute.delete(f);
  };

  private change(p: Partial<UpdateSnapshot>) {
    this.etat = { ...this.etat, ...p };
    for (const f of this.ecoute) f(this.etat);
  }

  private echoue(e: unknown) {
    const code: UpdateErrorCode = e instanceof UpdateError ? e.code : "reseau";
    // Annulée par le joueur : ce n'est pas une panne, la version reste proposée.
    if (code === "annule" && this.enPause) this.change({ state: "paused", bytesPerSecond: 0, etaSeconds: null, errorCode: null, message: null });
    else if (code === "annule") this.change({ state: "available", percent: 0, transferredBytes: 0, bytesPerSecond: 0, etaSeconds: null, errorCode: null, message: null });
    else this.change({ state: "error", errorCode: code, message: e instanceof UpdateError ? e.message : messageDe(code), bytesPerSecond: 0, etaSeconds: null });
  }

  /** Réessaie une panne passagère ; une réponse nette (404, adresse refusée, fichier faux) ne se réessaie pas. */
  private async insiste<T>(tente: () => Promise<T>): Promise<T> {
    for (let essai = 1; ; essai++) {
      try {
        return await tente();
      } catch (e) {
        if (this.arret?.signal.aborted) throw new UpdateError("annule");
        const passager = !(e instanceof UpdateError) || e.code === "serveur" || e.code === "incomplet";
        if (!passager || essai >= ESSAIS) throw e;
        await (this.o.wait ?? ((ms) => new Promise((ok) => setTimeout(ok, ms))))(attente(essai));
        if (this.arret?.signal.aborted) throw new UpdateError("annule");
      }
    }
  }

  private async demande(url: string, signal?: AbortSignal, headers?: HeadersInit): Promise<Response> {
    const r = await (this.o.fetch ?? fetch)(url, { signal, headers, cache: "no-store", credentials: "omit", redirect: "follow" });
    if (r.url) sure(r.url); // une redirection vers http est refusée
    if (r.status === 404) throw new UpdateError("absente");
    if (r.status === 407) throw new UpdateError("proxy");
    if (r.status === 403 || r.status === 429) throw new UpdateError("limite");
    if (!r.ok) throw new UpdateError("serveur");
    return r;
  }

  async check() {
    if (["checking", "downloading", "paused", "verifying", "installing"].includes(this.etat.state)) return;
    this.change({ state: "checking", errorCode: null, message: null });
    try {
      const adresse = sure((this.etat.channel === "beta" && this.o.betaManifestUrl) || this.o.manifestUrl);
      const lu = manifeste.safeParse(await this.insiste(async () => (await this.demande(adresse)).json()));
      if (!lu.success) throw new UpdateError("absente");
      const m = lu.data;
      m.url = sure(m.url, adresse);
      const vu = { lastCheckedAt: new Date().toLocaleString("sv-SE").slice(0, 16), latestVersion: m.version };
      if (!plusRecente(m.version, this.etat.currentVersion)) return this.change({ state: "up-to-date", ...vu });
      if (this.fichier && this.cible?.sha256 === m.sha256) return this.change({ state: "ready", ...vu });
      this.cible = m;
      this.fichier = null;
      this.change({ state: "available", ...vu, totalBytes: m.size, releaseDate: m.date ?? null, releaseNotes: m.notes ?? null, mandatory: m.mandatory ?? false, sha256: m.sha256, fullBytes: m.fullBytes ?? null, changedFiles: m.files ?? null, pack: m.pack ? JSON.stringify(m.pack).slice(0, 8192) : null });
    } catch (e) {
      this.echoue(e);
    }
  }

  async download() {
    const m = this.cible;
    if (!m || !["available", "paused", "error"].includes(this.etat.state)) return;
    this.arret = new AbortController();
    this.enPause = false;
    if (this.recus?.sha256 !== m.sha256) this.recus = { sha256: m.sha256, fait: 0, morceaux: [] };
    const fait = this.recus.fait;
    this.change({ state: "downloading", percent: Math.floor((100 * fait) / m.size), transferredBytes: fait, totalBytes: m.size, bytesPerSecond: 0, etaSeconds: null, errorCode: null, message: null });
    try {
      const libre = this.o.freeBytes ? await this.o.freeBytes() : await navigator.storage?.estimate?.().then((e) => (e.quota ?? 0) - (e.usage ?? 0));
      this.change({ diskFreeBytes: libre ?? null });
      if (libre != null && libre < 2 * m.size) throw new UpdateError("espace");
      const recu = await this.insiste(() => this.recoit(m));
      this.recus = null; // juste ou faux, ce fichier ne se complète plus
      this.change({ state: "verifying", percent: 100, bytesPerSecond: 0, etaSeconds: null });
      if (hexa(await crypto.subtle.digest("SHA-256", await recu.arrayBuffer())) !== m.sha256.toLowerCase()) throw new UpdateError("empreinte");
      if (this.o.publicKey && !(await signatureValide(m, this.o.publicKey))) throw new UpdateError("signature");
      this.fichier = recu;
      await this.regarde();
    } catch (e) {
      this.echoue(e);
    } finally {
      this.arret = null;
    }
  }

  private async recoit(m: Manifeste): Promise<Blob> {
    const recus = this.recus ?? { sha256: m.sha256, fait: 0, morceaux: [] };
    const r = await this.demande(m.url, this.arret?.signal, recus.fait > 0 ? { Range: `bytes=${recus.fait}-` } : undefined);
    if (!r.body) throw new UpdateError("serveur");
    const lecteur = r.body.getReader();
    // Un serveur qui ignore la demande de suite renvoie tout (200) : on repart de zéro.
    if (r.status !== 206) Object.assign(recus, { fait: 0, morceaux: [] });
    const depart = recus.fait;
    const debut = performance.now();
    for (;;) {
      const { done, value } = await lecteur.read();
      if (done) break;
      const fait = (recus.fait += value.length);
      // Plus long que prévu : ce n'est pas le fichier publié, inutile de tout recevoir.
      if (fait > m.size) {
        await lecteur.cancel();
        this.recus = null;
        throw new UpdateError("empreinte");
      }
      recus.morceaux.push(value as Uint8Array<ArrayBuffer>);
      const s = (performance.now() - debut) / 1000;
      const vitesse = s > 0.2 ? (fait - depart) / s : 0;
      this.change({ transferredBytes: fait, percent: Math.floor((100 * fait) / m.size), bytesPerSecond: vitesse, etaSeconds: estime(fait, m.size, vitesse) });
    }
    if (recus.fait !== m.size) throw new UpdateError("incomplet");
    return new Blob(recus.morceaux, { type: "application/octet-stream" });
  }

  /** À relancer par la coque (toutes les 15 s, ou à la fermeture d'un jeu) : prête hors partie, reportée pendant. */
  async regarde() {
    if (!this.fichier || !["verifying", "ready", "deferred-in-game"].includes(this.etat.state)) return;
    const joue = this.etat.options.deferInGame && ((await this.o.inGame?.()) ?? false);
    const state = joue ? "deferred-in-game" : "ready";
    if (state !== this.etat.state) this.change({ state });
  }

  async pause() {
    if (this.etat.state !== "downloading") return;
    this.enPause = true;
    this.arret?.abort();
  }

  async cancel() {
    const enPause = this.etat.state === "paused";
    this.enPause = false;
    this.recus = null;
    this.arret?.abort();
    if (enPause) this.echoue(new UpdateError("annule"));
  }

  /** Un manifeste seul ne dit pas où est la version précédente : rollbackVersion reste vide, le bouton ne se montre pas. */
  async rollback() {
    throw new UpdateError("absente");
  }

  async install() {
    if (!this.fichier || !this.cible || !["ready", "deferred-in-game"].includes(this.etat.state)) return;
    // L'option ne coupe que le report du rappel : pendant une partie, rien ne s'installe.
    if (await this.o.inGame?.()) return this.change({ state: "deferred-in-game" });
    this.change({ state: "installing" });
    try {
      await this.o.install(this.fichier, this.cible.version);
    } catch {
      this.echoue(new UpdateError("installation"));
    }
  }

  async skip() {
    this.cible = null;
    this.fichier = null;
    this.change({ state: "idle", latestVersion: null, releaseNotes: null, releaseDate: null });
  }

  async notesSeen() {
    this.change({ previousVersion: null });
  }

  async option(name: "beta" | "fond" | "jeu" | "auto", on: boolean) {
    const options = { ...this.etat.options };
    if (name === "fond") options.background = on;
    else if (name === "jeu") options.deferInGame = on;
    else if (name === "auto") options.autoInstall = on;
    this.change({ options, channel: name === "beta" ? (on ? "beta" : "stable") : this.etat.channel });
    return this.etat;
  }

  async history(): Promise<ReleaseNotes[]> {
    const m = this.cible;
    return m?.notes ? [{ version: m.version, title: "", seconds: 15, highlights: m.notes.slice(0, 4), notes: m.notes }] : [];
  }
}
