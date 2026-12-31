import { useLayoutEffect, useRef } from "react";
import { viewLabel } from "@/config/navigation";
import type { ViewId } from "@/data/types";
import { tell } from "@/lib/host";

/** Place vide où ONYX pose une de ses pages : on ne lui envoie que la mesure. */
export function NativeZone({ view }: { view: ViewId }) {
  const box = useRef<HTMLElement>(null);

  useLayoutEffect(() => {
    const element = box.current;
    if (!element) return;
    const send = () => {
      const r = element.getBoundingClientRect();
      const scale = window.devicePixelRatio;
      tell("zone", { x: r.x * scale, y: r.y * scale, l: r.width * scale, h: r.height * scale });
    };
    send();
    const observer = new ResizeObserver(send);
    observer.observe(element);
    return () => observer.disconnect();
  }, []);

  return <main ref={box} aria-label={viewLabel(view)} className="min-h-0 flex-1" />;
}
