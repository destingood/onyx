import type { ReactNode } from "react";
import { Choice } from "@/components/ui/Choice";
import { Switch } from "@/components/ui/Switch";
import { t } from "@/lib/langue";
import { type Categorie, type Presence, useMascotStore } from "@/store/mascotStore";
import type { NudgeRythme } from "@/store/retentionStore";
import { tinte } from "./son";

const categories: { id: Categorie; label: string }[] = [
  { id: "maj", label: t("Mises à jour") },
  { id: "disques", label: t("Disque presque plein") },
  { id: "bonsPlans", label: t("Jeux offerts et alertes prix") },
  { id: "records", label: t("Records et jours d'affilée") },
  { id: "suggestions", label: t("Suggestions") },
];

export function Ligne({ label, detail, children }: { label: string; detail?: string; children: ReactNode }) {
  return (
    <div className="flex items-center justify-between gap-4 py-2.5">
      <div className="min-w-0">
        <p className="text-sm font-medium">{label}</p>
        {detail && <p className="mt-0.5 text-xs text-doux">{detail}</p>}
      </div>
      {children}
    </div>
  );
}

/** Les mêmes réglages dans le tiroir et dans la page « Mises à jour » : une mascotte masquée se rallume depuis la page. */
export function PreferencesNix() {
  const { prefs, setPrefs, setCategory } = useMascotStore();
  return (
    <div className="divide-y divide-texte/[0.06]">
      <div className="space-y-2 pb-3">
        <p className="text-sm font-medium">{t("Présence")}</p>
        <Choice
          label={t("Présence")}
          value={prefs.presence}
          onChange={(id) => setPrefs({ presence: id as Presence })}
          options={[
            { id: "normal", label: t("Normale") },
            { id: "discret", label: t("Discrète") },
            { id: "masque", label: t("Masquée") },
          ]}
        />
      </div>
      <Ligne label={t("Animations")} detail={t("Coupées d'office en jeu et si Windows réduit les mouvements.")}>
        <Switch label={t("Animations")} checked={prefs.animations} onChange={(animations) => setPrefs({ animations })} />
      </Ligne>
      <Ligne label={t("Son")}>
        <Switch
          label={t("Son")}
          checked={prefs.sound}
          onChange={(sound) => {
            setPrefs({ sound });
            if (sound) tinte();
          }}
        />
      </Ligne>
      <div className="py-2.5">
        <p className="titre-carte mb-1">{t("Ce que NIX signale")}</p>
        {categories.map((c) => (
          <Ligne key={c.id} label={c.label}>
            <Switch label={c.label} checked={prefs.categories[c.id]} onChange={(on) => setCategory(c.id, on)} />
          </Ligne>
        ))}
      </div>
      {prefs.categories.suggestions && (
        <div className="space-y-2 pt-3">
          <p className="text-sm font-medium">{t("Rythme des suggestions")}</p>
          <Choice
            label={t("Rythme des suggestions")}
            value={prefs.rythme}
            onChange={(id) => setPrefs({ rythme: id as NudgeRythme })}
            options={[
              { id: "jour", label: t("Une par jour au plus") },
              { id: "semaine", label: t("Une par semaine") },
            ]}
          />
        </div>
      )}
    </div>
  );
}
