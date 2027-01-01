import { type ReactNode, useState } from "react";
import { inOnyx } from "@/lib/host";

/** Image 16:9 servie par ONYX (« offre/… » ou « actu/… »). Sans image, l'initiale : jamais un cadre cassé. Le zoom suit le survol du parent « group ». */
export function CardImage({ path, name, children }: { path: string | null; name: string; children?: ReactNode }) {
  const [missing, setMissing] = useState(false);
  return (
    <span className="relative block aspect-video overflow-hidden rounded-xl bg-tuile">
      {!path || missing || !inOnyx ? (
        <span aria-hidden="true" className="grid size-full place-items-center bg-[radial-gradient(closest-side,rgb(227_183_92/0.14),transparent)] font-display text-5xl font-extrabold text-trait">
          {name.charAt(0).toUpperCase()}
        </span>
      ) : (
        <img
          src={`/${path}.jpg`}
          alt=""
          loading="lazy"
          decoding="async"
          draggable={false}
          onError={() => setMissing(true)}
          className="size-full object-cover transition-transform duration-500 ease-sortie group-hover:scale-[1.04]"
        />
      )}
      {children}
    </span>
  );
}

/** Pastille posée sur une image : fond presque plein, pour rester lisible quelle que soit l'image. */
export function ImageTag({ children, accent = false }: { children: ReactNode; accent?: boolean }) {
  return (
    <span className={`inline-flex h-6 items-center gap-1.5 rounded-full px-2.5 text-[0.6875rem] font-bold whitespace-nowrap ${accent ? "bg-accent text-encre" : "bg-fond/85 text-texte"}`}>{children}</span>
  );
}
