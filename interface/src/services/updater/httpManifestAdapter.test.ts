import { describe, expect, it, vi } from "vitest";
import { attente, HttpManifestAdapter, type HttpManifestOptions } from "./httpManifestAdapter";
import type { UpdateSnapshot } from "./contract";

const contenu = new TextEncoder().encode("installateur d'essai ".repeat(50));
const hexa = (b: ArrayBuffer) => [...new Uint8Array(b)].map((x) => x.toString(16).padStart(2, "0")).join("");
const b64 = (b: ArrayBuffer) => btoa(String.fromCharCode(...new Uint8Array(b)));
const sha = async () => hexa(await crypto.subtle.digest("SHA-256", contenu));
const manifeste = async (p: object = {}) => ({ version: "1.01", url: "https://exemple.test/ONYX-Setup.exe", size: contenu.length, sha256: await sha(), ...p });

/** Serveur de test : une réponse par appel ; une fonction peut lever une panne. */
function serveur(m: object, fichier: () => Response = () => new Response(contenu)) {
  return vi.fn(async (url: string | URL | Request) => (String(url).endsWith(".json") ? Response.json(m) : fichier()));
}
function monte(f: ReturnType<typeof serveur>, o: Partial<HttpManifestOptions> = {}) {
  const install = vi.fn(async () => {});
  const wait = vi.fn(async () => {});
  const a = new HttpManifestAdapter({ manifestUrl: "https://exemple.test/latest.json", currentVersion: "1.00", install, wait, freeBytes: async () => 1e12, fetch: f as unknown as typeof fetch, ...o });
  const vus: UpdateSnapshot[] = [];
  a.listen((s) => vus.push(s));
  return { a, install, wait, vus, etat: () => vus.at(-1)! };
}

describe("HttpManifestAdapter", () => {
  it("trouve, télécharge, contrôle, puis installe", async () => {
    const { a, install, vus, etat } = monte(serveur(await manifeste()));
    await a.check();
    await a.download();
    expect([...new Set(vus.map((s) => s.state))]).toEqual(["checking", "available", "downloading", "verifying", "ready"]);
    expect([etat().percent, etat().transferredBytes]).toEqual([100, contenu.length]);
    await a.install();
    expect(install).toHaveBeenCalledOnce();
  });
  it("même version : à jour", async () => {
    const { a, etat } = monte(serveur(await manifeste({ version: "1.00" })));
    await a.check();
    expect(etat().state).toBe("up-to-date");
  });
  it("refuse http, pour le manifeste comme pour le fichier", async () => {
    const f = serveur(await manifeste({ url: "http://exemple.test/ONYX-Setup.exe" }));
    const un = monte(f);
    await un.a.check();
    expect([un.etat().state, un.etat().errorCode]).toEqual(["error", "lien"]);
    const deux = monte(serveur({}), { manifestUrl: "http://exemple.test/latest.json" });
    await deux.a.check();
    expect(deux.etat().errorCode).toBe("lien");
  });
  it("fichier modifié : refusé, jamais installable", async () => {
    const { a, install, etat } = monte(serveur(await manifeste({ sha256: "0".repeat(64) })));
    await a.check();
    await a.download();
    await a.install();
    expect([etat().state, etat().errorCode]).toEqual(["error", "empreinte"]);
    expect(install).not.toHaveBeenCalled();
  });
  it("signature exigée : la bonne passe, l'absente et la fausse bloquent", async () => {
    const cle = await crypto.subtle.generateKey({ name: "ECDSA", namedCurve: "P-256" }, true, ["sign", "verify"]);
    const publicKey = b64(await crypto.subtle.exportKey("spki", cle.publicKey));
    const signe = async (texte: string) => b64(await crypto.subtle.sign({ name: "ECDSA", hash: "SHA-256" }, cle.privateKey, new TextEncoder().encode(texte)));
    const essaie = async (signature: string | null) => {
      const { a, etat } = monte(serveur(await manifeste({ signature })), { publicKey });
      await a.check();
      await a.download();
      return etat().errorCode ?? etat().state;
    };
    expect(await essaie(await signe(`onyx-maj|1.1|${await sha()}`))).toBe("ready");
    expect(await essaie(await signe(`onyx-maj|1.2|${await sha()}`))).toBe("signature");
    expect(await essaie(null)).toBe("signature");
  });
  it("disque trop plein : rien n'est téléchargé", async () => {
    const f = serveur(await manifeste());
    const { a, etat } = monte(f, { freeBytes: async () => contenu.length * 2 - 1 });
    await a.check();
    await a.download();
    expect(etat().errorCode).toBe("espace");
    expect(f).toHaveBeenCalledTimes(1);
  });
  it("coupure : réessaie en attendant 2, 4 puis 8 s", async () => {
    expect([1, 2, 3].map(attente)).toEqual([2000, 4000, 8000]);
    let n = 0;
    const { a, wait, etat } = monte(
      serveur(await manifeste(), () => {
        if (++n < 3) throw new TypeError("réseau");
        return new Response(contenu);
      }),
    );
    await a.check();
    await a.download();
    expect(etat().state).toBe("ready");
    expect(wait.mock.calls.flat()).toEqual([2000, 4000]);
  });
  it("404 : ne martèle pas", async () => {
    const f = vi.fn(async () => new Response("", { status: 404 }));
    const { a, etat } = monte(f as never);
    await a.check();
    expect([etat().errorCode, f.mock.calls.length]).toEqual(["absente", 1]);
  });
  it("partie en cours : reportée, aucune installation, puis prête à la sortie", async () => {
    let joue = true;
    const { a, install, etat } = monte(serveur(await manifeste()), { inGame: async () => joue });
    await a.check();
    await a.download();
    expect(etat().state).toBe("deferred-in-game");
    await a.install();
    expect(install).not.toHaveBeenCalled();
    joue = false;
    await a.regarde();
    expect(etat().state).toBe("ready");
  });
  it("annulé : la version reste proposée, sans erreur", async () => {
    const f = vi.fn(async (url: string, o?: RequestInit) =>
      url.endsWith(".json")
        ? Response.json(await manifeste())
        : new Promise<Response>((_, non) => o?.signal?.addEventListener("abort", () => non(new DOMException("", "AbortError")))),
    );
    const { a, etat } = monte(f as never);
    await a.check();
    const fini = a.download();
    await vi.waitFor(() => expect(f).toHaveBeenCalledTimes(2));
    await a.cancel();
    await fini;
    expect([etat().state, etat().errorCode]).toEqual(["available", null]);
  });
});
