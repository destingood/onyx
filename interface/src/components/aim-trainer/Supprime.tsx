import { Trash2 } from "lucide-react";
import { useEffect, useState } from "react";
import { cn } from "@/lib/cn";
import { t } from "@/lib/langue";

/** Deux clics pour supprimer : le premier demande, le second agit. */
export function Supprime({ nom, surConfirme }: { nom: string; surConfirme: () => void }) {
  const [demande, setDemande] = useState(false);
  useEffect(() => {
    if (!demande) return;
    const id = setTimeout(() => setDemande(false), 3500);
    return () => clearTimeout(id);
  }, [demande]);
  return (
    <button
      type="button"
      title={t("Supprimer {0}", nom)}
      aria-label={demande ? t("Confirmer la suppression de {0}", nom) : t("Supprimer {0}", nom)}
      onClick={() => (demande ? surConfirme() : setDemande(true))}
      className={cn("flex h-8 shrink-0 items-center gap-1.5 rounded-full px-2 text-xs font-semibold transition-colors", demande ? "bg-erreur/15 px-3 text-erreur" : "text-doux hover:bg-texte/[0.06] hover:text-texte")}
    >
      <Trash2 className="size-4" aria-hidden="true" />
      {demande && t("Supprimer ?")}
    </button>
  );
}
