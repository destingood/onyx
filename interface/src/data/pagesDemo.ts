import { enJeuDemo } from "./enJeuDemo";
import { actusDemo, offresDemo } from "./boutiqueDemo";
import type { FicheJeu, Jeu, PageEntretien, PageExamens, PageJeux, PageOptimisations, Reglage } from "./pages";

/** Exemples du navigateur : jamais chargés dans ONYX. */
const r = (id: string, onglet: string, nom: string, texte: string, on: boolean, groupe: Reglage["groupe"], contrepartie = ""): Reglage => ({
  id, onglet, nom, texte, on, groupe, contrepartie, gain: "dépend du PC, à mesurer chez toi", mesure: false, redemarrage: false, pour: null, contre: null, source: null,
});

const optimisations: PageOptimisations = {
  onglets: [
    { id: "jeu", nom: "Priorité au jeu", phrase: "Le processeur et la carte graphique servent le jeu d'abord." },
    { id: "souris", nom: "Souris et clavier", phrase: "Le geste de la main, sans correction de Windows." },
    { id: "reseau", nom: "Connexion en jeu", phrase: "Moins d'attente entre toi et le serveur." },
    { id: "prive", nom: "Vie privée", phrase: "Ce que Windows envoie, réduit." },
  ],
  reglages: [
    r("d1", "jeu", "Mode Jeu de Windows", "Windows réserve ses ressources au jeu au premier plan.", true, "conseille"),
    r("d2", "jeu", "Enregistrement en arrière-plan coupé", "La Xbox Game Bar n'enregistre plus en continu.", false, "conseille", "coupe une fonction de Windows"),
    r("d3", "jeu", "Planification du processeur graphique", "La carte graphique gère elle-même sa mémoire.", false, "autre"),
    r("d4", "jeu", "Profil appliqué tout seul par jeu", "Priorité et cœurs posés au lancement du jeu.", false, "pro"),
    r("d5", "souris", "Accélération de la souris coupée", "Le même geste donne toujours le même déplacement.", true, "conseille"),
    r("d6", "reseau", "Regroupement des paquets coupé", "Les petits paquets partent sans attendre.", false, "autre"),
    r("d7", "prive", "Identifiant publicitaire coupé", "Les applications ne te suivent plus d'une à l'autre.", false, "conseille"),
  ],
  horsPortee: 12,
  proteges: 4,
};

const entretien: PageEntretien = {
  routines: [
    { id: 0, nom: "Nettoyage des fichiers temporaires", aide: "Dossiers temporaires, caches des navigateurs et journaux.", quand: "il y a 20 jours", expire: true, dansTout: true },
    { id: 1, nom: "Optimisation des disques", aide: "TRIM pour les SSD, défragmentation pour les disques durs.", quand: "hier", expire: false, dansTout: true },
    { id: 5, nom: "Rafraîchissement réseau", aide: "Caches DNS et ARP vidés, sans coupure.", quand: "jamais fait", expire: true, dansTout: true },
    { id: 4, nom: "Réparation des fichiers système", aide: "DISM puis SFC, de 10 à 20 minutes.", quand: "jamais fait", expire: true, dansTout: false },
  ],
  aJour: 1,
  jours: 15,
  points: 2,
  dernierPoint: "il y a 3 jours",
  suivi: true,
};

const examens: PageExamens = {
  note: 76,
  quand: "hier",
  actifs: 38,
  total: 64,
  etats: [
    { id: "windows", nom: "Windows", sain: true, preuve: "aucun point grave" },
    { id: "gpu", nom: "Carte graphique", sain: true, preuve: "46 °C maintenant" },
    { id: "memoire", nom: "Mémoire", sain: true, preuve: "41 % utilisés maintenant" },
    { id: "disques", nom: "Disques", sain: false, preuve: "7 % libres au minimum" },
  ],
  diagnostics: [
    { id: "bilan", titre: "Bilan", aide: "Une note sur 100 et ce qui la fait baisser.", cmd: "outil", nom: "sante" },
    { id: "complet", titre: "Complet", aide: "Tous les points vérifiés.", cmd: "page", nom: "controle" },
    { id: "puissance", titre: "Puissance", aide: "Processeur et carte graphique.", cmd: "outil", nom: "bench" },
    { id: "endurance", titre: "Endurance", aide: "Processeur à pleine charge.", cmd: "outil", nom: "stress" },
  ],
  carnet: [
    { outil: "debit", nom: "Test de débit", aide: "Téléchargement, envoi et ping.", resultat: null, quand: null },
    { outil: "latence-direct", nom: "Latence en direct", aide: "Ce qui retarde Windows pendant que tu joues.", resultat: "8,4 ms", quand: "il y a 2 jours" },
    { outil: "disques", nom: "Santé des disques", aide: "Usure, température et erreurs.", resultat: null, quand: null },
  ],
};

const jeux: Jeu[] = [
  { cle: "a", nom: "Jeu d'exemple A", boutique: "STEAM", favori: true, profil: true, temps: "42 h 10" },
  { cle: "b", nom: "Jeu d'exemple B", boutique: "EPIC", favori: false, profil: false, temps: null },
  { cle: "c", nom: "Jeu d'exemple C", boutique: "STEAM", favori: false, profil: false, temps: "3 h 05" },
  { cle: "d", nom: "Jeu d'exemple D", boutique: "GOG", favori: false, profil: false, temps: null },
  { cle: "e", nom: "Jeu d'exemple E", boutique: "STEAM", favori: false, profil: true, temps: null },
];

const jeu = (cle: string): FicheJeu => ({
  ...(jeux.find((j) => j.cle === cle) ?? (jeux[0] as Jeu)),
  points: 2,
  surPoints: 4,
  sante: [
    { id: "profil", texte: "Profil du jeu posé", ok: true, outil: "priorite" },
    { id: "partie", texte: "Au moins une partie mesurée", ok: true, outil: "fps-direct" },
    { id: "ssd", texte: "Installé sur un SSD", ok: false, outil: "vitesse-disques" },
    { id: "place", texte: "Au moins 10 % de place libre sur son disque", ok: false, outil: "stockage" },
  ],
  fps: 144,
  fpsBas: 98,
  courbe: [131, 138, 129, 144, 150, 147, 152],
  parties: [{ texte: "Hier, 152 FPS en moyenne", duree: "1 h 20" }],
});

export const lisDemo = (cmd: string, nom?: string): unknown =>
  ({ optimisations, entretien, examens, jeux: { jeux } satisfies PageJeux, jeu: jeu(nom ?? "a"), "bons-plans": offresDemo, actus: actusDemo, "en-jeu": enJeuDemo })[cmd];
