import { animate, motion, useMotionValue, useReducedMotion, useTransform } from "framer-motion";
import { useEffect } from "react";

export function AnimatedNumber({ value, className }: { value: number; className?: string }) {
  const reduced = useReducedMotion();
  const raw = useMotionValue(0);
  const text = useTransform(raw, (v) => String(Math.round(v)));

  useEffect(() => {
    if (reduced) {
      raw.set(value);
      return;
    }
    const controls = animate(raw, value, { duration: 0.9, ease: [0.16, 1, 0.3, 1] });
    return () => controls.stop();
  }, [raw, value, reduced]);

  return <motion.span className={className}>{text}</motion.span>;
}
