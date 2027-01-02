import en from "@/langues/en.json";

/** ONYX ouvre la page avec « ?langue=en » ; changer de langue le redémarre, donc la valeur ne bouge pas. Sans fenêtre (tests) : français. */
const page = typeof window === "undefined" ? null : window;
export const langue = page && new URLSearchParams(page.location.search).get("langue") === "en" ? "en" : "fr";
if (page) document.documentElement.lang = langue;

/** Texte écrit en français dans le code, traduit à l'affichage. « {0} » reçoit la première valeur. */
export function t(fr: string, ...values: (string | number)[]): string {
  const text = langue === "en" ? ((en as Record<string, string>)[fr] ?? fr) : fr;
  return values.reduce<string>((s, v, i) => s.replace(`{${i}}`, String(v)), text);
}
