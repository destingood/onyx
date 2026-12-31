import { motion } from "framer-motion";
import type { ReactNode } from "react";
import { staggerItem, staggerParent } from "@/components/ui/BentoCard";

interface ViewShellProps {
  title: ReactNode;
  subtitle: string;
  /** Boutons à droite du titre. */
  aside?: ReactNode;
  children: ReactNode;
}

export function ViewShell({ title, subtitle, aside, children }: ViewShellProps) {
  return (
    <motion.div variants={staggerParent} initial="hidden" animate="visible" className="mx-auto flex max-w-[1240px] flex-col gap-4">
      <motion.header variants={staggerItem} className="mb-2 flex flex-wrap items-end justify-between gap-x-6 gap-y-4">
        <div>
          <h1 className="font-display text-[clamp(1.75rem,4.2cqw,3.125rem)] leading-[1.1] font-extrabold tracking-tight text-balance uppercase">
            {title}
          </h1>
          <p className="mt-2 text-[0.9375rem] text-doux">{subtitle}</p>
        </div>
        {aside && <div className="flex flex-wrap gap-2.5">{aside}</div>}
      </motion.header>
      {children}
    </motion.div>
  );
}
