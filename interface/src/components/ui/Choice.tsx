import { cn } from "@/lib/cn";

interface ChoiceProps {
  label: string;
  options: { id: string; label: string }[];
  value: string;
  onChange: (id: string) => void;
}

/** Un choix parmi plusieurs, en petites pilules sur une ligne qui se replie. */
export function Choice({ label, options, value, onChange }: ChoiceProps) {
  return (
    <div role="radiogroup" aria-label={label} className="flex flex-wrap gap-1.5">
      {options.map((o) => (
        <button
          key={o.id}
          type="button"
          role="radio"
          aria-checked={o.id === value}
          onClick={() => onChange(o.id)}
          className={cn(
            "h-8 rounded-full border px-3 text-xs font-semibold whitespace-nowrap transition-colors duration-200",
            o.id === value ? "border-accent/35 bg-accent/12 text-accent" : "border-texte/[0.07] bg-tuile text-doux hover:text-texte",
          )}
        >
          {o.label}
        </button>
      ))}
    </div>
  );
}
