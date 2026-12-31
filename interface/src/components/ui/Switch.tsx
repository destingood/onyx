import { motion } from "framer-motion";
import { cn } from "@/lib/cn";

interface SwitchProps {
  checked: boolean;
  onChange: (value: boolean) => void;
  label: string;
  disabled?: boolean;
}

export function Switch({ checked, onChange, label, disabled }: SwitchProps) {
  return (
    <button
      type="button"
      role="switch"
      aria-checked={checked}
      aria-label={label}
      disabled={disabled}
      onClick={() => onChange(!checked)}
      // Le pseudo-élément agrandit la zone de clic sans changer le dessin.
      className={cn(
        "relative h-6 w-11 shrink-0 rounded-full p-0.5 transition-colors duration-200 before:absolute disabled:opacity-60 before:-inset-2 before:content-['']",
        checked ? "bg-accent" : "bg-trait",
      )}
    >
      <motion.span
        aria-hidden="true"
        initial={false}
        animate={{ x: checked ? 20 : 0 }}
        transition={{ type: "spring", stiffness: 520, damping: 30 }}
        className={cn("block size-5 rounded-full", checked ? "bg-encre" : "bg-doux")}
      />
    </button>
  );
}
