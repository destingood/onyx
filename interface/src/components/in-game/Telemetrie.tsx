import type { PageEnJeu } from "@/data/pages";
import { useTelemetry } from "@/hooks/useLiveTelemetry";
import { cn } from "@/lib/cn";
import { langue, t } from "@/lib/langue";
import type { Mesure } from "./types";

const POSITIONS = ["top-3 left-3", "top-3 right-3", "bottom-3 left-3", "bottom-3 right-3", "top-3 left-1/2 -translate-x-1/2", "bottom-14 left-1/2 -translate-x-1/2"];
const TAILLES = ["text-[0.6875rem]", "text-xs", "text-sm"];
/** Mêmes choix que CompteurJeu.Couleurs ; 0 suit la valeur. */
const COULEURS = ["", "#ffffff", "#e3b75c", "#4cc48c", "#8ecbff"];

/** Noms courts affichés sur le compteur. */
const COURTS: Record<string, string> = {
  low: "1% low", cpu: "CPU", cputemp: "CPU °C", cpumhz: "CPU MHz", gpu: "GPU", gputemp: "GPU °C", vram: "VRAM", gpuw: "GPU W", gpufan: "GPU RPM",
  ram: "RAM", disque: t("Disques"), net: t("Réseau"), batterie: t("Batterie"), heure: t("Heure"), duree: t("Durée"), minuteur: t("Minuteur"), courbe: t("Courbe"),
};

const ton = (fps: number) => (fps >= 60 ? "#4cc48c" : fps >= 30 ? "#f09436" : "#e85a50");

/** Le compteur, avec les vraies images par seconde de l'arène. Ce qui n'existe que dans un jeu l'écrit au lieu d'inventer un chiffre. */
export function Telemetrie({ compteur, mesure: lue, pause, plat }: { compteur: PageEnJeu["compteur"]; mesure: Mesure | null; pause: boolean; plat: boolean }) {
  // En 2D, la page ne calcule aucune image : il n'y a rien à mesurer.
  const mesure = plat ? null : lue;
  const { simulated, current } = useTelemetry();
  const pct = (v: number | null | undefined) => (v == null ? null : `${Math.round(v)} %`);
  const valeur = (id: string): string | null => {
    if (id === "low") return mesure && !pause ? String(Math.round(mesure.low)) : null;
    if (id === "cpu" || id === "gpu" || id === "ram") return pct(current?.[id]);
    if (id === "gputemp") return current?.temp == null ? null : `${Math.round(current.temp)} °C`;
    if (id === "heure") return new Date().toLocaleTimeString(langue, { hour: "2-digit", minute: "2-digit" });
    return null;
  };
  const fps = mesure && !pause ? Math.round(mesure.fps) : null;
  const couleur = COULEURS[compteur.couleur] || (fps === null ? "#b8b5ab" : ton(fps));
  const ligne = compteur.style === 1;
  const lignes = compteur.lignes.filter((l) => !(ligne && l === "courbe"));
  return (
    <div
      className={cn("pointer-events-none absolute max-w-[calc(100%-1.5rem)] rounded-lg bg-black/80 px-3 py-2 font-mono tabular-nums", POSITIONS[compteur.position], TAILLES[compteur.taille], ligne && "flex flex-wrap items-baseline gap-x-3")}
      style={{ color: couleur }}
      data-compteur
    >
      <p className={cn("flex items-baseline gap-1.5 font-bold", !ligne && "text-[1.9em] leading-none")}>
        {fps ?? (pause ? t("Pause") : plat ? "2D" : "…")}
        {fps !== null && <span className="text-[0.625rem] font-semibold opacity-80">FPS</span>}
      </p>
      <p className={cn("text-[0.625rem] text-white/65", !ligne && "mt-1")}>{fps !== null && mesure ? t("arène, {0} ms par image", mesure.ms.toFixed(1)) : plat ? t("pas de mesure en 2D") : t("arène")}</p>
      {lignes.map((id) => (
        <p key={id} className={cn("flex justify-between gap-4", !ligne && "mt-0.5")}>
          <span className="text-white/65">{COURTS[id] ?? id}</span>
          <span>{valeur(id) ?? <span className="text-white/50">{t("en jeu")}</span>}</span>
        </p>
      ))}
      {simulated && <p className="mt-1 text-[0.625rem] text-white/65">{t("Démo : CPU, GPU et RAM simulés")}</p>}
    </div>
  );
}
