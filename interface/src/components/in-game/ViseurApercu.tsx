import type { Viseur } from "@/lib/viseur";

function Trait({ v, epaisseur, couleur }: { v: Viseur; epaisseur: number; couleur: string }) {
  const { forme, ecart: e, taille: l } = v;
  const croix = forme <= 1 && l > 0;
  const cercle = forme >= 3;
  const point = forme === 1 || forme === 2 || forme === 4;
  return (
    <g stroke={couleur} strokeWidth={epaisseur} strokeLinecap="round" fill="none">
      {croix && <path d={`M0 ${-e - l}V${-e}M0 ${e}V${e + l}M${-e - l} 0H${-e}M${e} 0H${e + l}`} />}
      {cercle && <circle r={Math.max(2, e + l)} />}
      {point && v.point > 0 && <circle r={v.point / 2} fill={couleur} stroke="none" />}
    </g>
  );
}

/** Le viseur tel que src/Crosshair.cs le dessine : mêmes pixels, liseré noir d'abord, puis la couleur. */
export function ViseurApercu({ viseur, className }: { viseur: Viseur; className?: string }) {
  return (
    <svg viewBox="-80 -80 160 160" width="160" height="160" className={className} style={{ opacity: viseur.opacite / 100 }} aria-hidden="true">
      {viseur.lisere && <Trait v={viseur} epaisseur={viseur.epaisseur + 2} couleur="rgb(0 0 0 / 0.706)" />}
      <Trait v={viseur} epaisseur={viseur.epaisseur} couleur={viseur.couleur} />
    </svg>
  );
}
