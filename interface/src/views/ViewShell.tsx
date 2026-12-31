import { motion } from "framer-motion";
import type { ReactNode } from "react";
import { staggerItem, staggerParent } from "@/components/ui/BentoCard";

export function ViewShell({ title, subtitle, children }: { title: ReactNode; subtitle: string; children: ReactNode }) {
  return (
    <motion.div variants={staggerParent} initial="hidden" animate="visible" className="mx-auto flex max-w-[1240px] flex-col gap-4">
      <motion.header variants={staggerItem} className="mb-2">
        <h1 className="font-display text-[clamp(1.75rem,4.2cqw,3.125rem)] leading-[1.1] font-extrabold tracking-tight text-balance uppercase">
          {title}
        </h1>
        <p className="mt-2 text-[0.9375rem] text-doux">{subtitle}</p>
      </motion.header>
      {children}
    </motion.div>
  );
}
