/**
 * Pont vers ONYX. La page demande, le C# décide et répond (src/InterfaceWeb.cs, src/InterfaceWebMachine.cs).
 * Dans un simple navigateur, il n'y a pas d'hôte : la page montre sa démonstration.
 */
interface WebView {
  postMessage(message: unknown): void;
  addEventListener(type: "message", listener: (event: MessageEvent) => void): void;
}

declare global {
  interface Window {
    chrome?: { webview?: WebView };
  }
}

// Sans fenêtre (tests), pas d'hôte non plus.
const webview = typeof window === "undefined" ? undefined : window.chrome?.webview;
export const inOnyx = Boolean(webview);

export type HostCommand =
  | "pret" | "accueil" | "plan" | "partie" | "vue" | "mesure" | "pc" | "fiches"
  | "optimisations" | "reglage" | "entretien" | "entretenir" | "examens" | "jeux" | "jeu" | "jouer" | "favori" | "options-jeu"
  | "bons-plans" | "bon-plan" | "actus" | "actu" | "en-jeu" | "en-jeu-regle" | "visee-seance" | "visee-exporte"
  | "maj-etat" | "maj-geste" | "maj-option" | "maj-notes" | "nouvelles"
  | "copilote-etat" | "copilote-regle" | "copilote-cle" | "copilote-sans-cle" | "copilote-test" | "copilote-ia" | "copilote-stop" | "copilote-lit" | "copilote-demande" | "copilote-propose"
  | "copilote-execute" | "copilote-refuse" | "copilote-annule" | "copilote-journal" | "copilote-journal-vide" | "copilote-mcp" | "copilote-mcp-outils" | "copilote-dictee" | "copilote-lien" | "copilote-visee" | "copilote-exporte"
  | "outil" | "bascule" | "action" | "page" | "web" | "zone" | "voile" | "fenetre";

interface HostArgs {
  nom?: string;
  texte?: string;
  on?: boolean;
  x?: number;
  y?: number;
  l?: number;
  h?: number;
}

type HostMessage = { id: number; ok: true; data: unknown } | { id: number; ok: false; error: string } | { evt: string; data: unknown };

let lastId = 0;
const waiting = new Map<number, { resolve: (data: unknown) => void; reject: (error: Error) => void }>();
const listeners = new Set<(evt: string, data: unknown) => void>();

webview?.addEventListener("message", (event) => {
  const message = event.data as HostMessage;
  if ("evt" in message) {
    for (const listener of listeners) listener(message.evt, message.data);
    return;
  }
  const request = waiting.get(message.id);
  waiting.delete(message.id);
  if (message.ok) request?.resolve(message.data);
  else request?.reject(new Error(message.error));
});

/** Demande dont on attend la réponse. */
export function ask<T>(cmd: HostCommand, args: HostArgs = {}): Promise<T> {
  return new Promise<T>((resolve, reject) => {
    if (!webview) return reject(new Error("ONYX absent"));
    const id = ++lastId;
    waiting.set(id, { resolve: (data) => resolve(data as T), reject });
    webview.postMessage({ id, cmd, ...args });
  });
}

/** Simple information : place, voile, fenêtre. Rien n'est attendu en retour. */
export function tell(cmd: HostCommand, args: HostArgs = {}): void {
  webview?.postMessage({ id: ++lastId, cmd, ...args });
}

export function onHost(listener: (evt: string, data: unknown) => void): () => void {
  listeners.add(listener);
  return () => listeners.delete(listener);
}
