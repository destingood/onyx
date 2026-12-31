import { useReducedMotion } from "framer-motion";
import { useEffect, useRef, useState } from "react";
import type { MediaSource } from "@/data/types";
import { useIsAwake } from "@/hooks/useIsAwake";
import { cn } from "@/lib/cn";

/** Vidéo d'ambiance muette. Absente, illisible ou refusée : visuel fixe animé très lentement. */
export function VideoBackdrop({ videoUrl, posterUrl, className }: MediaSource & { className?: string }) {
  const box = useRef<HTMLDivElement>(null);
  const video = useRef<HTMLVideoElement>(null);
  const awake = useIsAwake(box);
  const reduced = useReducedMotion();
  const [failedUrl, setFailedUrl] = useState<string>();
  const showVideo = Boolean(videoUrl) && failedUrl !== videoUrl && !reduced;

  useEffect(() => {
    const element = video.current;
    if (!element) return;
    // play() peut être refusé ou interrompu par pause() : le visuel reste alors en place, rien à signaler.
    if (awake) element.play().catch(() => undefined);
    else element.pause();
  }, [awake, showVideo]);

  return (
    <div ref={box} aria-hidden="true" className={cn("pointer-events-none absolute inset-0 overflow-hidden", className)}>
      <div className="absolute inset-0 bg-gradient-to-br from-accent/30 via-tuile to-carte" />
      {posterUrl && (
        <img
          src={posterUrl}
          alt=""
          draggable={false}
          onError={(e) => {
            e.currentTarget.style.visibility = "hidden";
          }}
          className={cn("anime-ken-burns absolute inset-0 size-full object-cover will-change-transform", !awake && "en-pause")}
        />
      )}
      {showVideo && (
        <video
          ref={video}
          src={videoUrl}
          poster={posterUrl}
          autoPlay
          loop
          muted
          playsInline
          preload="metadata"
          onError={() => setFailedUrl(videoUrl)}
          className="absolute inset-0 size-full object-cover"
        />
      )}
    </div>
  );
}
