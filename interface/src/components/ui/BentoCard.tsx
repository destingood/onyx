import { motion, type Variants } from "framer-motion";
import type { ReactNode } from "react";
import { cn } from "@/lib/cn";

export const staggerParent: Variants = { hidden: {}, visible: { transition: { staggerChildren: 0.05 } } };

export const staggerItem: Variants = {
  hidden: { opacity: 0, y: 12 },
  visible: { opacity: 1, y: 0, transition: { duration: 0.45, ease: [0.16, 1, 0.3, 1] } },
};

interface BentoCardProps {
  title?: string;
  aside?: ReactNode;
  className?: string;
  children: ReactNode;
}

export function BentoCard({ title, aside, className, children }: BentoCardProps) {
  return (
    <motion.section
      variants={staggerItem}
      aria-label={title}
      className={cn("relative flex flex-col rounded-2xl border border-texte/[0.07] bg-carte p-5", className)}
    >
      {title && (
        <header className="mb-4 flex min-h-7 items-center justify-between gap-3">
          <h2 className="titre-carte">{title}</h2>
          {aside}
        </header>
      )}
      {children}
    </motion.section>
  );
}
