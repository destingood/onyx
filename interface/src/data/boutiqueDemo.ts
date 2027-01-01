import type { Actu, Offre, PageActus, PageOffres } from "./pages";

/** Exemples du navigateur : jeux et sites fictifs, aucun prix réel. */
const offre = (n: number, plus: Partial<Offre>): Offre => ({
  id: `demo${n}`, nom: `Jeu d'exemple ${n}`, boutique: "Steam", source: "steam", marchand: "officielle", prix: "9,99 €", gratuit: false, barre: "19,99 €", remise: 50,
  detail: "Fin dans 3 j", urgent: false, image: false, lien: true, affilie: false, revendeur: false, favori: false, suivable: true, suivi: false, objectif: null, objectifCts: 0, atteint: false, ...plus,
});

export const offresDemo: PageOffres = {
  onglet: 0,
  onglets: [["Promos", 0], ["Gratuits", 4], ["Nouveautés", 0], ["Suivis", 2], ["Favoris", 1], ["Populaires", 0]].map(([nom, nombre]) => ({ nom: String(nom), nombre: Number(nombre) })),
  tranche: 0, tranches: ["Tous", "Gratuit", "Moins de 1 €", "1 – 5 €", "5 – 10 €", "10 – 20 €", "20 – 40 €", "Plus de 40 €"],
  recherche: "", categorie: 0, categories: ["Toutes", "Action", "Aventure", "RPG", "Stratégie", "Simulation", "Indépendant"], plateforme: 0, plateformes: null,
  tri: 0, tris: ["Remise", "Prix ↑", "Prix ↓", "Nom", "Récent"], mode: 0, modes: ["En promo", "Tous les jeux"],
  boutiques: ["Steam", "GOG", "Epic Games", "itch.io", "Humble Store", "Fanatical"].map((nom, i) => ({ cle: nom, nom, us: i > 2, type: i < 4 ? "officielle" : "agreee", active: i === 0 })),
  masques: [], masquable: true, revendeurs: true, occupe: false, verifie: false, erreur: false, vide: null, info: null, resultats: 48, page: 1, precedente: false, suivante: true,
  cartes: [
    offre(1, { remise: 90, prix: "1,99 €", barre: "19,99 €" }),
    offre(2, { nom: "Jeu d'exemple 2 : un très long nom pour vérifier la coupe sur deux lignes, édition complète", suivi: true, objectif: "7,99 €", objectifCts: 799 }),
    offre(3, { boutique: "GOG", source: "gog", detail: "Encore 11 h", urgent: true, favori: true }),
    offre(4, { boutique: "Fanatical", source: "fanatical", marchand: "agreee", revendeur: true, detail: "Jusqu'au 14/01", suivable: false }),
    offre(5, { gratuit: true, prix: "Gratuit", remise: 100, boutique: "Epic Games", source: "epic" }),
    offre(6, { suivi: true, objectif: "12,00 €", objectifCts: 1200, atteint: true }),
    offre(7, { remise: 0, barre: null, detail: null }),
    offre(8, { remise: 75, prix: "129,99 €", barre: "519,96 €" }),
  ],
  sponsor: null, soutien: false, mention: null, sources: ["Steam", "GOG", "Epic Games", "CheapShark", "GamerPower"],
};

const actu = (n: number, plus: Partial<Actu>): Actu => ({
  id: `demo${n}`, titre: `Titre d'exemple ${n} : une phrase de longueur courante pour juger la mise en page`, source: "Site d'exemple", age: `il y a ${n} h`, nouveau: n < 4, langue: "fr", theme: null, jeu: null,
  installe: false, image: false, favori: false, suivi: false, ...plus,
});

export const actusDemo: PageActus = {
  langue: "fr", langueOnyx: "fr", occupe: false, erreur: false, maj: "Mis à jour il y a 4 min", une: "demo1", suivis: 2, sites: ["Site d'exemple"], favoris: [],
  cartes: [
    actu(1, { theme: "patch", jeu: "Jeu d'exemple A", installe: true, suivi: true, source: "Jeu d'exemple A", titre: "Mise à jour d'exemple : un titre volontairement long pour vérifier que la une reste lisible, sans mot coupé au milieu ni texte sous l'image" }),
    actu(2, { theme: "pilotes" }), actu(3, { theme: "materiel" }), actu(4, { theme: "promos", jeu: "Jeu d'exemple B" }), actu(5, { theme: "sorties" }), actu(6, {}), actu(7, {}), actu(8, { langue: "en" }), actu(9, {}),
  ],
};

const INDEX = ["onglet", "tranche", "categorie", "plateforme", "tri", "mode"] as const;

/** Imite les gestes qui ne demandent pas ONYX ; null pour les autres. */
export function imite(cmd: "bon-plan" | "actu", avant: PageOffres & PageActus, nom: string): unknown {
  const [action = "", valeur = "", suite = ""] = nom.split("|");
  if (cmd === "actu") {
    if (action === "langue") return { ...avant, langue: valeur };
    if (action !== "favori") return null;
    const cartes = avant.cartes.map((a) => (a.id === valeur ? { ...a, favori: !a.favori } : a));
    return { ...avant, cartes, favoris: cartes.filter((a) => a.favori) };
  }
  if ((INDEX as readonly string[]).includes(action)) return { ...avant, [action]: Number(valeur) };
  if (action === "cherche") return { ...avant, recherche: nom.slice(8) };
  if (action === "revendeurs") return { ...avant, revendeurs: valeur === "1" };
  if (action === "boutiques") return { ...avant, boutiques: avant.boutiques?.map((b) => ({ ...b, active: valeur === "toutes" || (valeur === "officielles" && b.type === "officielle") })) };
  if (action === "boutique") return { ...avant, boutiques: avant.boutiques?.map((b) => (b.cle === valeur ? { ...b, active: !b.active } : b)) };
  const change = (maj: (o: Offre) => Offre) => ({ ...avant, cartes: (avant.cartes as unknown as Offre[]).map((o) => (o.id === valeur ? maj(o) : o)) });
  if (action === "favori") return change((o) => ({ ...o, favori: !o.favori }));
  if (action === "suivi") return change((o) => ({ ...o, suivi: !o.suivi, objectif: null, objectifCts: 0 }));
  if (action === "objectif") return change((o) => ({ ...o, suivi: true, objectifCts: Number(suite), objectif: Number(suite) ? `${(Number(suite) / 100).toFixed(2).replace(".", ",")} €` : null }));
  return null;
}
