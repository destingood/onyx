import { defaut, type Defaut, RANGS, type Rang } from "@/aim/analyse";
import { resumeProfil, type Profil } from "@/aim/balistique";
import type { Mode, Partie } from "@/aim/types";
import { langue, t } from "@/lib/langue";

const NOMS_RANG = [t("Bronze"), t("Argent"), t("Or"), t("Platine"), t("Diamant"), "Onyx"] as const;
export const nomRang = (r: Rang): string => (r < 0 ? t("Sans rang") : NOMS_RANG[r as 0]!);
export const TOUS_RANGS: readonly Rang[] = RANGS.map((_, i) => i as Rang);

const format = (v: number, d = 0) => v.toLocaleString(langue === "en" ? "en-GB" : "fr-FR", { minimumFractionDigits: d, maximumFractionDigits: d });
export const nombre = format;
export const pourcent = (v: number | null): string => (v === null ? "–" : `${format(v)} %`);
export const ms = (v: number | null): string => (v === null ? "–" : `${format(v)} ms`);
export const dureeCourte = (s: number): string => (s === 0 ? t("Sans fin") : s < 60 || s % 60 ? t("{0} s", String(Math.round(s))) : t("{0} min", String(s / 60)));
export const minutes = (s: number): string => t("{0} min", String(Math.round(s / 60)));
export const date = (d: number): string => new Date(d).toLocaleString(langue === "en" ? "en-GB" : "fr-FR", { day: "2-digit", month: "2-digit", hour: "2-digit", minute: "2-digit" });

/** « VALORANT · 32.6 cm/360° » : le point décimal est celui des jeux. */
export const cm360 = (p: Profil): string => `${resumeProfil(p).cm.toFixed(1)} cm/360°`;

const PHRASES: Record<Defaut, string> = {
  "aucune-donnee": t("Pas assez de tirs pour voir une tendance. Joue une partie entière."),
  depasse: t("Tu dépasses souvent la cible au premier geste. Une sensi un peu plus basse, ou un geste moins lancé, peut aider."),
  court: t("Ton premier geste s'arrête souvent avant la cible. Une sensi un peu plus haute peut aider."),
  devant: t("En suivi, ton viseur passe souvent devant la cible. Détends la main et réagis au changement de sens."),
  derriere: t("En suivi, ton viseur traîne derrière la cible. Accompagne-la au lieu de la rattraper."),
  droite: t("Tes tirs partent en moyenne à droite du centre."),
  gauche: t("Tes tirs partent en moyenne à gauche du centre."),
  haut: t("Tes tirs partent en moyenne au-dessus du centre."),
  bas: t("Tes tirs partent en moyenne en dessous du centre."),
  imprecis: t("Beaucoup de tirs manquent la cible sans tendance nette. Ralentis : la vitesse vient après la précision."),
  aucun: t("Aucun défaut net sur cette partie."),
};
export const phraseDefaut = (p: Partie, suivi: boolean): string => PHRASES[defaut(p, suivi)];

export const pills = (m: Mode): string[] => [
  m.tir === "clic" ? (m.unTir ? t("Un tir par cible") : t("Tir au clic")) : t("Clic maintenu"),
  m.forme === "sphere" ? t("Sphère") : m.forme === "tete" ? t("Tête") : m.teteSeule ? t("Mannequin, tête seule") : t("Mannequin"),
  m.nombre > 1 ? t("{0} cibles", String(m.nombre)) : t("1 cible"),
  m.pv > 1 ? t("{0} touches pour abattre", String(m.pv)) : m.pv === 1 ? t("1 touche pour abattre") : t("Cible increvable"),
];
