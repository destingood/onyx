import { dicteeSchema, hote, ouvrePorte } from "../core/host";

/**
 * Voix. Le micro appartient à Windows : ONYX l'ouvre quand le bouton est tenu, le ferme quand il est relâché.
 * Rien n'écoute en dehors, et rien n'est enregistré.
 */
export type PanneVoix = "accord" | "micro" | "langue" | "silence" | "panne";
export interface Dictee {
  arrete: () => void;
}

export async function dicte(suit: { texte: (s: string) => void; fin: (texte: string, panne: PanneVoix | null) => void }): Promise<Dictee> {
  const porte = await ouvrePorte();
  let dernier = "";
  let fini = false;
  const finit = (panne: PanneVoix | null) => {
    if (fini) return;
    fini = true;
    coupe();
    suit.fin(dernier, panne);
  };
  const coupe = porte.ecoute((evt, data) => {
    if (evt !== "copilote-dictee") return;
    const d = dicteeSchema.safeParse(data);
    if (!d.success) return;
    if (d.data.texte) suit.texte((dernier = d.data.texte));
    if (d.data.fin) finit(d.data.erreur ?? null);
  });
  await hote.dicte(true).catch(() => finit("panne"));
  return { arrete: () => void hote.dicte(false).catch(() => finit("panne")) };
}

const synthese = (): SpeechSynthesis | null => (typeof window !== "undefined" && "speechSynthesis" in window ? window.speechSynthesis : null);

/** Lit une réponse avec une voix installée sur ce PC ; une voix en ligne enverrait le texte ailleurs. */
export function lisHaut(texte: string, langue: "fr" | "en", change: (parle: boolean) => void): boolean {
  const s = synthese();
  const voix = s?.getVoices().find((v) => v.localService && v.lang.toLowerCase().startsWith(langue));
  if (!s || !voix) return false;
  s.cancel();
  const u = new SpeechSynthesisUtterance(texte.replace(/[*_`#>|]/g, "").slice(0, 1200));
  u.voice = voix;
  u.lang = voix.lang;
  u.onstart = () => change(true);
  u.onend = u.onerror = () => change(false);
  s.speak(u);
  return true;
}
export const tais = (): void => synthese()?.cancel();
