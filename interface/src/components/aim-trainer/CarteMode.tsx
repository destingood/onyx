import { Star } from "lucide-react";
import { memo, useState } from "react";
import type { Rang as R } from "@/aim/analyse";
import type { Theme } from "@/aim/plugins";
import type { Difficulte, Mode } from "@/aim/types";
import { nomCategorie, nomDifficulte } from "@/data/modesVisee";
import { cn } from "@/lib/cn";
import { t } from "@/lib/langue";
import { ApercuMode } from "./ApercuMode";
import { Rang } from "./Rang";

interface CarteModeProps {
  mode: Mode;
  choisi: boolean;
  favori: boolean;
  /** Celle de l'inspecteur : c'est elle que la partie utilisera. */
  difficulte: Difficulte;
  rang: R;
  theme: Theme;
  couleur: string;
  surChoisit: (id: string) => void;
  surLance: (m: Mode) => void;
  surEtoile: (id: string) => void;
}

export const CarteMode = memo(function CarteMode({ mode, choisi, favori, difficulte, rang, theme, couleur, surChoisit, surLance, surEtoile }: CarteModeProps) {
  const [survol, setSurvol] = useState(false);
  return (
    <article
      onPointerEnter={() => setSurvol(true)}
      onPointerLeave={() => setSurvol(false)}
      className={cn("group relative overflow-hidden rounded-2xl border bg-carte transition-colors duration-200", choisi ? "border-accent" : "border-texte/10 hover:border-texte/25")}
    >
      <ApercuMode mode={mode} theme={theme} couleur={couleur} anime={survol} className="aspect-video w-full" />
      <div className="px-4 pt-3 pb-3.5">
        <h3 className="truncate text-sm font-semibold" title={mode.nom}>{mode.nom}</h3>
        <div className="mt-1.5 flex items-center justify-between gap-2 text-xs text-doux">
          <span className="truncate">{nomCategorie(mode.categorie)} · {nomDifficulte(difficulte)}</span>
          {rang >= 0 && <Rang rang={rang} className="shrink-0" />}
        </div>
      </div>
      {/* Le bouton couvre la carte : toute sa surface se clique, l'étoile reste au-dessus. */}
      <button type="button" aria-pressed={choisi} aria-label={mode.nom} onClick={() => surChoisit(mode.id)} onDoubleClick={() => surLance(mode)} className="absolute inset-0 rounded-2xl" />
      <button
        type="button"
        aria-pressed={favori}
        aria-label={favori ? t("Retirer {0} des favoris", mode.nom) : t("Ajouter {0} aux favoris", mode.nom)}
        onClick={() => surEtoile(mode.id)}
        className={cn("absolute top-2 right-2 grid size-8 place-items-center rounded-full bg-black/55 transition-opacity", favori ? "text-accent" : "text-white opacity-0 group-hover:opacity-100 focus-visible:opacity-100")}
      >
        <Star className={cn("size-4", favori && "fill-current")} aria-hidden="true" />
      </button>
    </article>
  );
});
