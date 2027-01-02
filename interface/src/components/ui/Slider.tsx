import { useId } from "react";

interface SliderProps {
  label: string;
  value: number;
  min: number;
  max: number;
  step?: number;
  /** Valeur affichée, avec son unité. */
  text?: string;
  onChange: (value: number) => void;
}

export function Slider({ label, value, min, max, step = 1, text, onChange }: SliderProps) {
  const id = useId();
  return (
    <div>
      <div className="flex items-baseline justify-between gap-3 text-xs">
        <label htmlFor={id} className="text-doux">
          {label}
        </label>
        <output htmlFor={id} className="font-mono text-texte tabular-nums">
          {text ?? value}
        </output>
      </div>
      <input id={id} type="range" min={min} max={max} step={step} value={value} onChange={(e) => onChange(Number(e.target.value))} className="mt-1.5 block h-4 w-full cursor-pointer accent-accent" />
    </div>
  );
}
