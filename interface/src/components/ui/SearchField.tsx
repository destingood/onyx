import { Search, X } from "lucide-react";
import { useEffect, useRef } from "react";
import { t } from "@/lib/langue";

/** Recherche d'une page. « / » y place le curseur, Échap l'efface. Ctrl K reste la recherche dans tout ONYX. */
export function SearchField({ value, onChange, label }: { value: string; onChange: (value: string) => void; label: string }) {
  const input = useRef<HTMLInputElement>(null);

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      const cible = e.target as HTMLElement;
      if (e.key !== "/" || cible.closest("input, textarea, dialog")) return;
      e.preventDefault();
      input.current?.focus();
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, []);

  return (
    <label className="group flex h-10 w-64 items-center gap-2.5 rounded-full border border-texte/10 bg-carte pr-2 pl-4 transition-colors duration-200 focus-within:border-accent/35">
      <Search className="size-4 shrink-0 text-doux group-focus-within:text-accent" aria-hidden="true" />
      <input
        ref={input}
        type="text"
        value={value}
        maxLength={80}
        spellCheck={false}
        aria-label={label}
        placeholder={label}
        onChange={(e) => onChange(e.target.value)}
        onKeyDown={(e) => {
          if (e.key !== "Escape") return;
          e.stopPropagation();
          if (value) onChange("");
          else e.currentTarget.blur();
        }}
        className="w-full min-w-0 bg-transparent text-[0.8125rem] outline-none placeholder:text-discret"
      />
      {value ? (
        <button
          type="button"
          aria-label={t("Effacer la recherche")}
          onClick={() => {
            onChange("");
            input.current?.focus();
          }}
          className="grid size-6 shrink-0 place-items-center rounded-full text-doux transition-colors hover:bg-tuile hover:text-texte"
        >
          <X className="size-3.5" aria-hidden="true" />
        </button>
      ) : (
        <kbd aria-hidden="true" className="grid size-6 shrink-0 place-items-center rounded-md bg-tuile font-mono text-[0.6875rem] text-discret">/</kbd>
      )}
    </label>
  );
}
