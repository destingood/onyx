import { useEffect, useState } from "react";
import { type Geste, nomTouche, TOUCHES, useAim } from "@/aim/useAim";
import { PillButton } from "@/components/ui/PillButton";
import { cn } from "@/lib/cn";
import { t } from "@/lib/langue";
import { Bloc } from "./Bloc";

const GESTES: [Geste, string, string][] = [
  ["tir", t("Tirer"), t("Un clic, ou maintenu dans les modes de suivi.")],
  ["ads", t("Visée secondaire"), t("Maintenu : l'image se rapproche.")],
  ["relance", t("Recommencer"), t("Repart aussitôt, sans recharger l'arène.")],
  ["pause", t("Pause"), t("Échap libère toujours la souris : le moteur d'affichage l'impose.")],
  ["muet", t("Couper le son"), t("Pendant la partie.")],
];

export function Touches() {
  const touches = useAim((s) => s.touches);
  const [attend, setAttend] = useState<Geste | null>(null);
  const [refus, setRefus] = useState("");

  useEffect(() => {
    if (!attend) return;
    const fin = new AbortController();
    const pose = (code: string, e: Event) => {
      e.preventDefault();
      e.stopPropagation();
      const pris = GESTES.find(([g]) => g !== attend && touches[g] === code);
      if (code === "Escape" && attend !== "pause") setRefus("");
      else if (pris) {
        setRefus(t("{0} sert déjà à « {1} ».", nomTouche(code), pris[1]));
        return;
      } else {
        useAim.setState({ touches: { ...touches, [attend]: code } });
        setRefus("");
      }
      setAttend(null);
    };
    const o = { signal: fin.signal, capture: true };
    window.addEventListener("keydown", (e) => pose(e.code, e), o);
    window.addEventListener("mousedown", (e) => pose(`souris:${e.button}`, e), o);
    window.addEventListener("contextmenu", (e) => e.preventDefault(), o);
    // Le clic qui suit l'appui ne doit pas rouvrir la même case.
    window.addEventListener("click", (e) => { e.preventDefault(); e.stopPropagation(); }, o);
    return () => setTimeout(() => fin.abort(), 0) as unknown as void;
  }, [attend, touches]);

  return (
    <Bloc titre={t("Touches")} className="max-w-3xl" aside={<PillButton onClick={() => { useAim.setState({ touches: TOUCHES }); setRefus(""); }}>{t("Remettre les touches d'origine")}</PillButton>}>
      <ul className="flex flex-col divide-y divide-texte/[0.07]">
        {GESTES.map(([g, nom, aide]) => (
          <li key={g} className="flex items-center justify-between gap-6 py-3.5">
            <div>
              <p className="text-sm font-medium">{nom}</p>
              <p className="mt-0.5 text-xs text-doux">{aide}</p>
            </div>
            <button
              type="button"
              onClick={() => { setRefus(""); setAttend(g); }}
              className={cn("h-10 min-w-40 rounded-xl border px-4 font-mono text-sm transition-colors", attend === g ? "border-accent bg-accent/12 text-accent" : "border-texte/10 bg-tuile hover:border-accent/35")}
            >
              {attend === g ? t("Appuie…") : nomTouche(touches[g])}
            </button>
          </li>
        ))}
      </ul>
      <p role="status" className="min-h-5 text-sm text-erreur">{refus}</p>
    </Bloc>
  );
}
