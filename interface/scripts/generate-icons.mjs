/**
 * Toutes les icônes d'ONYX, depuis un seul tracé : src/components/brand/nix.json.
 * npm run generate:icons      écrit les fichiers
 * Produit : SVG maître, PNG 16 à 512, src/app.ico (exe, fenêtres, zone de notification, installateur), favicon de l'interface et du site.
 */
import { mkdir, readFile, writeFile } from "node:fs/promises";
import { dirname, resolve } from "node:path";
import { fileURLToPath } from "node:url";
import sharp from "sharp";
import { optimize } from "svgo";

const ici = resolve(dirname(fileURLToPath(import.meta.url)), "..");
const depot = resolve(ici, "..");
const OR = "#e3b75c";
const FOND = "#111110";
const TAILLES_PNG = [16, 24, 32, 48, 64, 128, 256, 512];
const TAILLES_ICO = [16, 20, 24, 32, 40, 48, 64, 128, 256];
/** Jusqu'à 24 px, le tracé simplifié : aucun creux sous 1,5 px. */
const PETIT = 24;

const nix = JSON.parse(await readFile(resolve(ici, "src/components/brand/nix.json"), "utf8"));
const trace = (lod) => ["coque", "visiere", "oeilG", "oeilD"].map((p) => `M${lod[p].replaceAll(" ", "L")}z`).join("");
const symbole = (lod, couleur = OR) => `<path fill="${couleur}" fill-rule="evenodd" d="${trace(lod)}"/>`;
const svg = (corps, vue = 64) => `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${vue} ${vue}">${corps}</svg>`;
const plaque = (rayon) => `<rect width="64" height="64" rx="${rayon}" fill="${FOND}"/>`;
const reduit = (corps, k) => `<g transform="translate(${32 - 32 * k} ${32 - 32 * k}) scale(${k})">${corps}</g>`;
/** Petite taille : le symbole prend toute la plaque. Au-delà, il respire. Mêmes seuils que src/Logo.cs. */
const icone = (taille) => svg(taille <= PETIT ? plaque(10) + symbole(nix.petit) : plaque(14) + reduit(symbole(nix.grand), taille <= 48 ? 0.9 : 0.8));
const propre = (texte) => `${optimize(texte, { multipass: true }).data}\n`;
const png = (texte, taille) => sharp(Buffer.from(texte), { density: Math.min(2400, Math.max(72, (72 * taille) / 64)) }).resize(taille, taille).png({ compressionLevel: 9 }).toBuffer();

/** Conteneur .ico à entrées PNG : lu par Windows depuis Vista, accepté par MSBuild et Inno Setup. */
function ico(images) {
  const tete = Buffer.alloc(6 + 16 * images.length);
  tete.writeUInt16LE(1, 2);
  tete.writeUInt16LE(images.length, 4);
  let place = tete.length;
  images.forEach(({ taille, octets }, i) => {
    const e = 6 + 16 * i;
    tete.writeUInt8(taille >= 256 ? 0 : taille, e);
    tete.writeUInt8(taille >= 256 ? 0 : taille, e + 1);
    tete.writeUInt16LE(1, e + 4);
    tete.writeUInt16LE(32, e + 6);
    tete.writeUInt32LE(octets.length, e + 8);
    tete.writeUInt32LE(place, e + 12);
    place += octets.length;
  });
  return Buffer.concat([tete, ...images.map((i) => i.octets)]);
}

async function ecrit(chemin, contenu) {
  await mkdir(dirname(chemin), { recursive: true });
  await writeFile(chemin, contenu);
  console.log(`  ${chemin.slice(depot.length + 1).replaceAll("\\", "/")}`);
}

const marque = resolve(ici, "assets/brand");
const site = resolve(depot, "marketing");

await ecrit(resolve(marque, "onyx-mascot-mark.svg"), propre(svg(symbole(nix.grand))));
await ecrit(resolve(marque, "onyx-mascot-mark-16.svg"), propre(svg(symbole(nix.petit))));
await ecrit(resolve(marque, "onyx-mascot-mono.svg"), propre(svg(symbole(nix.grand, "#000"))));
for (const t of TAILLES_PNG) await ecrit(resolve(marque, `png/onyx-${t}.png`), await png(icone(t), t));
await ecrit(resolve(depot, "src/app.ico"), ico(await Promise.all(TAILLES_ICO.map(async (taille) => ({ taille, octets: await png(icone(taille), taille) })))));

// Un favicon se voit surtout à 16 px : tracé simplifié.
const favicon = propre(icone(16));
for (const f of [resolve(ici, "public/onyx-icon.svg"), resolve(site, "favicon.svg"), resolve(site, "site/favicon.svg")]) await ecrit(f, favicon);

const plein = svg(`<path fill="#0b0a09" d="M0 0h64v64H0z"/>${reduit(symbole(nix.grand), 0.74)}`);
for (const f of ["icone.png", "site/icone.png"]) await ecrit(resolve(site, f), await png(plein, 512));
await ecrit(resolve(site, "onyx-symbol.svg"), propre(svg(symbole(nix.grand))));
await ecrit(resolve(site, "onyx-symbol-1024.png"), await png(svg(symbole(nix.grand)), 1024));
await ecrit(resolve(site, "onyx-icon-1024.png"), await png(icone(1024), 1024));
const nom = `<g fill="none" stroke="${OR}" stroke-width="5.5" stroke-linecap="square" stroke-linejoin="bevel"><path d="M11 4h18l7 7v18l-7 7H11l-7-7V11zM53 36V4l32 32V4M101 4l16 17 16-17M117 21v15M149 4l29 32M178 4l-29 32"/></g>`;
const discord = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1024 1024"><path fill="${FOND}" d="M0 0h1024v1024H0z"/><g transform="translate(252 110) scale(8.125)">${symbole(nix.grand)}</g><g transform="translate(172 712) scale(3.736)">${nom}</g></svg>`;
await ecrit(resolve(site, "discord-logo-1024.png"), await sharp(Buffer.from(discord)).resize(1024, 1024).png({ compressionLevel: 9 }).toBuffer());

// Image de partage : seul le symbole du haut change, le reste est une capture.
const partage = await readFile(resolve(site, "partage.png"));
const fond = await sharp(partage).extract({ left: 20, top: 20, width: 1, height: 1 }).removeAlpha().raw().toBuffer();
const cote = 60;
const partageNeuf = await sharp(partage)
  .composite([
    { input: { create: { width: 72, height: 72, channels: 3, background: { r: fond[0], g: fond[1], b: fond[2] } } }, left: 64, top: 62 },
    { input: await png(svg(symbole(nix.grand)), cote), left: 70, top: 68 },
  ])
  .png()
  .toBuffer();
for (const f of ["partage.png", "site/partage.png"]) await ecrit(resolve(site, f), partageNeuf);
