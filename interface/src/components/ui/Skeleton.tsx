import { cn } from "@/lib/cn";

/** Place tenue pendant qu'ONYX lit le PC. */
export function Skeleton({ className }: { className?: string }) {
  return <span aria-hidden="true" className={cn("anime-respire block rounded-xl bg-tuile", className)} />;
}
