import { useReducedMotion } from "framer-motion";
import { Lock, Play } from "lucide-react";
import { Ligne } from "@/components/mascot/PreferencesNix";
import { Choice } from "@/components/ui/Choice";
import { IconButton } from "@/components/ui/IconButton";
import { Switch } from "@/components/ui/Switch";
import { cn } from "@/lib/cn";
import { t } from "@/lib/langue";
import { useDropStore } from "@/store/dropStore";
import { useRetentionStore } from "@/store/retentionStore";
import { type BootChoice, BOOTS, debloquees } from "./bootMovies";

/** Choix de l'animation de démarrage. Ce qui n'est pas obtenu dit comment l'obtenir. */
export function BootPreferences() {
  const { bootChoice, bootEachLaunch, set, show } = useDropStore();
  const libres = debloquees(useRetentionStore());
  const calme = useReducedMotion();
  const fixe = bootChoice !== "aleatoire" && bootChoice !== "aucune";
  return (
    <div className="space-y-3">
      <Choice
        label={t("Animation de démarrage")}
        value={fixe ? "choisie" : bootChoice}
        onChange={(id) => set({ bootChoice: id === "choisie" ? (libres[0] ?? "default-obsidian") : (id as BootChoice) })}
        options={[
          { id: "aleatoire", label: t("Aléatoire à chaque MAJ") },
          { id: "choisie", label: t("Toujours la même") },
          { id: "aucune", label: t("Désactivée") },
        ]}
      />
      <ul className="grid gap-2 @4xl:grid-cols-5">
        {BOOTS.map((b) => {
          const libre = libres.includes(b.id);
          const choisie = bootChoice === b.id;
          return (
            <li key={b.id} className={cn("flex items-center gap-3 rounded-xl border bg-tuile p-3", choisie ? "border-accent/50" : "border-transparent")}>
              <button type="button" disabled={!libre} aria-pressed={choisie} onClick={() => set({ bootChoice: b.id })} className="flex min-w-0 flex-1 items-center gap-2.5 text-left">
                <span aria-hidden="true" className={cn("grid size-6 shrink-0 place-items-center rounded-full", !libre && "opacity-40")} style={{ backgroundColor: b.teinte }}>
                  {!libre && <Lock className="size-3 text-encre" />}
                </span>
                <span className="min-w-0">
                  <span className={cn("block text-[0.8125rem] leading-tight font-semibold", !libre && "text-doux")}>{b.nom}</span>
                  <span className="mt-0.5 block text-[0.6875rem] leading-snug text-discret">{libre ? t("Obtenue") : b.condition}</span>
                </span>
              </button>
              {libre && !calme && <IconButton icon={Play} label={t("Voir {0}", b.nom)} onClick={() => show(b.id)} className="bg-fond" />}
            </li>
          );
        })}
      </ul>
      {calme && <p className="text-xs text-doux">{t("Windows demande moins d'animations : ONYX n'en joue aucune au démarrage.")}</p>}
      <Ligne label={t("La jouer à chaque ouverture")} detail={t("Sinon, une seule fois après une mise à jour. Jamais pendant une partie.")}>
        <Switch label={t("La jouer à chaque ouverture")} checked={bootEachLaunch} disabled={bootChoice === "aucune"} onChange={(on) => set({ bootEachLaunch: on })} />
      </Ligne>
    </div>
  );
}
