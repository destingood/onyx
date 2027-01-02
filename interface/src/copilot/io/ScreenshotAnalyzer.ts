import { t } from "@/lib/langue";

/** Capture collée ou déposée : réduite sur ce PC, puis seulement jointe à la question. */
export interface Capture {
  type: "image/jpeg";
  donnees: string;
  largeur: number;
  hauteur: number;
  octets: number;
}
export const COTE_MAX = 1280;
export const OCTETS_MAX = 512 * 1024;
const ENTREE_MAX = 25 * 1024 * 1024;
const TYPES = ["image/png", "image/jpeg", "image/webp", "image/bmp"];

/** Taille réduite, proportions gardées, jamais agrandie. */
export function reduit(l: number, h: number, max = COTE_MAX): { largeur: number; hauteur: number } {
  const r = Math.min(1, max / Math.max(l, h));
  return { largeur: Math.max(1, Math.round(l * r)), hauteur: Math.max(1, Math.round(h * r)) };
}
export const octetsDe = (base64: string): number => Math.floor((base64.length * 3) / 4) - (base64.endsWith("==") ? 2 : base64.endsWith("=") ? 1 : 0);

export const imageDe = (d: DataTransfer | null): File | null => [...(d?.files ?? [])].find((f) => TYPES.includes(f.type)) ?? null;

export async function prepare(f: File): Promise<Capture> {
  if (!TYPES.includes(f.type)) throw new Error(t("Ce fichier n'est pas une image lisible."));
  if (f.size > ENTREE_MAX) throw new Error(t("Image trop lourde : 25 Mo au plus."));
  const source = await createImageBitmap(f).catch(() => {
    throw new Error(t("Ce fichier n'est pas une image lisible."));
  });
  try {
    let max = COTE_MAX;
    for (let qualite = 0.85; ; qualite -= 0.15) {
      if (qualite < 0.4) {
        qualite = 0.7;
        max = Math.round(max * 0.7);
      }
      const { largeur, hauteur } = reduit(source.width, source.height, max);
      const toile = document.createElement("canvas");
      toile.width = largeur;
      toile.height = hauteur;
      const p = toile.getContext("2d");
      if (!p) throw new Error(t("Image impossible à préparer sur ce PC."));
      p.drawImage(source, 0, 0, largeur, hauteur);
      const donnees = toile.toDataURL("image/jpeg", qualite).split(",")[1] ?? "";
      const octets = octetsDe(donnees);
      if (octets <= OCTETS_MAX) return { type: "image/jpeg", donnees, largeur, hauteur, octets };
    }
  } finally {
    source.close();
  }
}
