/**
 * Contrôle les habillages de version avant publication, avec le schéma même de l'application.
 * npm run validate:release-pack                      l'exemple et tous les dossiers de release-packs/
 * npm run validate:release-pack -- <fichier>         un seul fichier
 * npm run validate:release-pack -- <fichier> --reseau   contrôle aussi le poids des médias déjà en ligne
 * Un média posé à côté du fichier est pesé sur place.
 */
import { existsSync, readdirSync, readFileSync, statSync } from "node:fs";
import { basename, dirname, join, resolve } from "node:path";
import { fileURLToPath } from "node:url";
import { controle } from "../src/installer/releasePack/releasePackSchema.ts";

const ICI = dirname(fileURLToPath(import.meta.url));
const TAILLE_PACK = 8192;
const TAILLE_IMAGE = 614400;
const TAILLE_VIDEO = 819200;
const ko = (o) => `${Math.ceil(o / 1024)} ko`;

const args = process.argv.slice(2);
const reseau = args.includes("--reseau");
const demandes = args.filter((a) => !a.startsWith("--")).map((a) => resolve(a));
const depot = resolve(ICI, "../../release-packs");
const fichiers = demandes.length
  ? demandes
  : [resolve(ICI, "../public/updates/release-pack.example.json"), ...(existsSync(depot) ? readdirSync(depot, { withFileTypes: true }).filter((d) => d.isDirectory()).map((d) => join(depot, d.name, "release-pack.json")) : [])];

async function poidsEnLigne(url) {
  const r = await fetch(url, { method: "HEAD", signal: AbortSignal.timeout(15000) });
  if (!r.ok) throw new Error(`réponse ${r.status}`);
  if (!r.url.startsWith("https://")) throw new Error("redirigé hors HTTPS");
  return Number(r.headers.get("content-length")) || null;
}

async function verifie(fichier) {
  const refus = [];
  const notes = [];
  if (!existsSync(fichier)) return { refus: ["fichier introuvable"], notes };
  if (statSync(fichier).size > TAILLE_PACK) refus.push(`${ko(statSync(fichier).size)} : ${ko(TAILLE_PACK)} au plus`);
  let pack;
  try {
    pack = JSON.parse(readFileSync(fichier, "utf8").replace(/^\uFEFF/, ""));
  } catch (e) {
    return { refus: [...refus, `JSON illisible : ${e.message}`], notes };
  }
  refus.push(...controle(pack));
  if (refus.length) return { refus, notes };

  const dossier = basename(dirname(fichier));
  if (dirname(dirname(fichier)) === depot && !`${pack.version}.`.startsWith(`${dossier}.`)) refus.push(`version ${pack.version} dans le dossier ${dossier} : ONYX ignorerait ce pack`);

  for (const [champ, url] of Object.entries(pack.media ?? {})) {
    const max = champ === "heroVideoUrl" ? TAILLE_VIDEO : TAILLE_IMAGE;
    const local = join(dirname(fichier), basename(new URL(url).pathname));
    try {
      const poids = existsSync(local) ? statSync(local).size : reseau ? await poidsEnLigne(url) : null;
      if (poids === null) notes.push(`${champ} : poids non vérifié (ni fichier à côté, ni --reseau)`);
      else if (poids > max) refus.push(`media.${champ} : ${ko(poids)}, ${ko(max)} au plus`);
    } catch (e) {
      refus.push(`media.${champ} : ${e.message}`);
    }
  }
  return { refus, notes };
}

let refuses = 0;
for (const f of fichiers) {
  const { refus, notes } = await verifie(f);
  console.log(`${refus.length ? "REFUSÉ" : "OK"}  ${f}`);
  for (const r of refus) console.log(`   - ${r}`);
  for (const n of notes) console.log(`   ! ${n}`);
  if (refus.length) refuses++;
}
console.log(`${fichiers.length - refuses} publiable(s), ${refuses} refusé(s).`);
process.exitCode = refuses ? 1 : 0;
