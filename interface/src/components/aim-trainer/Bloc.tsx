import type { ReactNode } from "react";
import { cn } from "@/lib/cn";
import { t } from "@/lib/langue";

/** Panneau de la visée : un titre, une action à droite, le contenu. */
export function Bloc({ titre, aside, className, children }: { titre?: string; aside?: ReactNode; className?: string; children: ReactNode }) {
  return (
    <section className={cn("flex min-w-0 flex-col gap-4 rounded-2xl border border-texte/10 bg-carte p-5", className)}>
      {(titre || aside) && (
        <div className="flex min-h-8 flex-wrap items-center justify-between gap-3">
          {titre && <h2 className="titre-carte">{titre}</h2>}
          {aside && <div className="flex flex-wrap items-center gap-2">{aside}</div>}
        </div>
      )}
      {children}
    </section>
  );
}

export function Champ({ label, aide, children }: { label: string; aide?: string; children: ReactNode }) {
  return (
    <div className="flex min-w-0 flex-col gap-2">
      <p className="text-xs text-doux">{label}</p>
      {children}
      {aide && <p className="text-xs text-pretty text-discret">{aide}</p>}
    </div>
  );
}

export function Ligne({ label, aide, children }: { label: string; aide?: string; children: ReactNode }) {
  return (
    <div className="flex items-center justify-between gap-5">
      <div className="min-w-0">
        <p className="text-sm font-medium">{label}</p>
        {aide && <p className="mt-0.5 text-xs text-pretty text-doux">{aide}</p>}
      </div>
      {children}
    </div>
  );
}

export const champ = "h-10 w-full min-w-0 rounded-xl border border-texte/10 bg-fond px-3.5 text-sm text-texte outline-none transition-colors placeholder:text-discret focus:border-accent/50";

export function Teintes({ label, value, options, onChange }: { label: string; value: string; options: readonly { id: string; nom: string }[]; onChange: (c: string) => void }) {
  return (
    <div role="group" aria-label={label} className="flex flex-wrap items-center gap-2.5">
      {options.map((c) => (
        <button
          key={c.id}
          type="button"
          title={c.nom}
          aria-label={c.nom}
          aria-pressed={value.toUpperCase() === c.id.toUpperCase()}
          onClick={() => onChange(c.id)}
          className={cn("size-7 rounded-full border border-black/40", value.toUpperCase() === c.id.toUpperCase() && "outline-2 outline-offset-2 outline-accent")}
          style={{ background: c.id }}
        />
      ))}
      <input type="color" aria-label={t("Autre couleur")} value={value.toLowerCase()} onChange={(e) => onChange(e.target.value.toUpperCase())} className="h-7 w-10 cursor-pointer rounded-lg border border-texte/10 bg-tuile" />
    </div>
  );
}
