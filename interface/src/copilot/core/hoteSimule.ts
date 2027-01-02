import type { Billet, EtatCopilote, Ligne, Porte, Systeme } from "./host";

/**
 * ONYX remplacé, pour le navigateur de développement et les tests : mêmes commandes, mêmes refus, aucune machine derrière.
 * N'est jamais chargé dans ONYX. Ses valeurs sont des exemples et l'écran le dit.
 */
const OUTILS = ["nettoyage", "profil-jeu", "mode-jeu", "alerte-prix", "demarrage", "dns", "mcp"];
const ETAT: EtatCopilote = {
  mode: "direct", moteurLocal: "ollama", moteurCloud: "anthropic", modeleLocal: null, modeleCloud: "claude-opus-5-6", effort: "medium",
  decharge: true, cachesDirects: false, micro: false, lecture: false, serveurMcp: false, portMcp: 47811, partie: false,
  moteurs: [
    { id: "ollama", nom: "Ollama", local: true, cle: false, pret: true, hote: "127.0.0.1:11434" },
    { id: "lmstudio", nom: "LM Studio", local: true, cle: false, pret: true, hote: "127.0.0.1:1234" },
    { id: "anthropic", nom: "Anthropic (Claude)", local: false, cle: true, pret: false, hote: "api.anthropic.com" },
    { id: "openai", nom: "OpenAI", local: false, cle: true, pret: false, hote: "api.openai.com" },
    { id: "perso", nom: "Adresse personnelle", local: false, cle: false, pret: false, hote: null },
  ],
  serveurs: [],
};
const SYSTEME: Systeme = {
  processeur: "AMD Ryzen 7 7800X3D", carteGraphique: "NVIDIA GeForce RTX 4070", memoireGo: 32, portable: false, hertzMax: 240, windows: 26200,
  chargeProcesseur: 12, chargeMemoire: 41, temperatureProcesseur: null, temperatureCarte: 46, modeJeu: false, lu: "2027-01-02T12:00:00",
};

const numero = () => crypto.randomUUID().replaceAll("-", "");

export interface HoteSimule extends Porte {
  etat: EtatCopilote;
  systeme: Systeme;
  journal: Ligne[];
  /** Toute commande reçue, pour les tests. */
  recues: { cmd: string; nom?: string; texte?: string }[];
  /** Écritures vraiment faites : rien n'y entre sans un « execute ». */
  ecritures: string[];
  /** Réponses d'IA à jouer : une liste de lignes par envoi, ou une erreur. */
  repliques: ({ lignes: string[] } | { erreur: string; statut?: number })[];
  emet: (evt: string, data: unknown) => void;
}

export function creeHoteSimule(): HoteSimule {
  const suivis = new Set<(evt: string, data: unknown) => void>();
  const tickets = new Map<string, { billet: Billet; fait: () => string | null; defait: (() => void) | null }>();
  const retours = new Map<string, () => void>();
  const disques = [
    { nom: "C:", libreGo: 61, totalGo: 931, pris: 93, type: "SSD NVMe", systeme: true },
    { nom: "D:", libreGo: 742, totalGo: 1863, pris: 60, type: "SSD", systeme: false },
  ];
  const caches = [
    { id: "a1b2c3d1", nom: "Fichiers temporaires de Windows", mo: 1840, nettoyable: true },
    { id: "a1b2c3d2", nom: "Cache des miniatures", mo: 310, nettoyable: true },
    { id: "a1b2c3d3", nom: "Corbeille", mo: 2200, nettoyable: false },
  ];
  const demarrage = [
    { id: "b1b2c3d1", nom: "Discord", actif: true },
    { id: "b1b2c3d2", nom: "Spotify", actif: true },
  ];
  const resolveurs = [
    { id: "auto", nom: "Automatique (box)", serveurs: [] as string[] },
    { id: "cloudflare", nom: "Cloudflare", serveurs: ["1.1.1.1", "1.0.0.1"] },
    { id: "google", nom: "Google", serveurs: ["8.8.8.8", "8.8.4.4"] },
    { id: "quad9", nom: "Quad9", serveurs: ["9.9.9.9", "149.112.112.112"] },
  ];
  let dns = "auto";
  let profil = "defaut";

  const h: HoteSimule = {
    simulee: true,
    etat: structuredClone(ETAT),
    systeme: { ...SYSTEME },
    journal: [],
    recues: [],
    ecritures: [],
    repliques: [],
    emet: (evt, data) => suivis.forEach((s) => s(evt, data)),
    ecoute: (s) => (suivis.add(s), () => suivis.delete(s)),
    demande: async (cmd, args = {}) => {
      h.recues.push({ cmd, nom: args.nom, texte: args.texte });
      return structuredClone(await joue(cmd, args.nom ?? "", args.texte ?? ""));
    },
  };

  const pose = (outil: string, b: Omit<Billet, "ticket" | "outil" | "expire">, fait: () => string | null, defait: (() => void) | null): Billet => {
    const billet: Billet = { ...b, ticket: numero(), outil, expire: 300 };
    tickets.set(billet.ticket, { billet, fait, defait });
    return billet;
  };

  function propose(outil: string, texte: string): Billet {
    if (!OUTILS.includes(outil)) throw new Error("Outil inconnu.");
    const p = JSON.parse(texte) as { cibles?: string[]; id?: string; on?: boolean; centimes?: number; nom?: string };
    switch (outil) {
      case "nettoyage": {
        const choisis = caches.filter((c) => p.cibles?.includes(c.id) && c.nettoyable);
        if (choisis.length === 0) throw new Error("Rien à nettoyer parmi ces dossiers.");
        const mo = choisis.reduce((n, c) => n + c.mo, 0);
        const vide = () => { choisis.forEach((c) => (c.mo = 0)); disques[0]!.libreGo = Math.round((disques[0]!.libreGo + mo / 1024) * 10) / 10; return `${mo} Mo libérés.`; };
        return pose(outil, { titre: "Nettoyer les fichiers temporaires", avant: `${mo} Mo occupés`, apres: "0 Mo", detail: choisis.map((c) => `${c.nom} : ${c.mo} Mo`).join("\n"), risque: "reversible-write", retour: false }, vide, null);
      }
      case "mode-jeu": {
        const avant = h.systeme.modeJeu;
        return pose(outil, { titre: p.on ? "Activer le Mode Jeu" : "Quitter le Mode Jeu", avant: avant ? "Mode Jeu actif" : "Mode Jeu éteint", apres: p.on ? "Mode Jeu actif" : "Mode Jeu éteint", detail: null, risque: "reversible-write", retour: true }, () => { h.systeme.modeJeu = Boolean(p.on); return null; }, () => { h.systeme.modeJeu = avant; });
      }
      case "profil-jeu": {
        const avant = profil;
        return pose(outil, { titre: "Changer le profil En jeu", avant, apres: p.id!, detail: null, risque: "reversible-write", retour: true }, () => { profil = p.id!; return null; }, () => { profil = avant; });
      }
      case "alerte-prix":
        return pose(outil, { titre: "Poser une alerte prix", avant: "Aucune alerte", apres: `Alerte sous ${(p.centimes! / 100).toFixed(2).replace(".", ",")} €`, detail: null, risque: "reversible-write", retour: true }, () => null, () => undefined);
      case "demarrage": {
        const e = demarrage.find((x) => x.id === p.id);
        if (!e) throw new Error("Ce programme n'est plus dans la liste.");
        const avant = e.actif;
        return pose(outil, { titre: `Démarrage : ${e.nom}`, avant: avant ? "Se lance avec Windows" : "Ne se lance pas", apres: p.on ? "Se lance avec Windows" : "Ne se lance pas", detail: "Un point de restauration est créé avant.", risque: "privileged-write", retour: true }, () => { e.actif = Boolean(p.on); return null; }, () => { e.actif = avant; });
      }
      case "dns": {
        const r = resolveurs.find((x) => x.id === p.id);
        if (!r) throw new Error("Résolveur inconnu.");
        const avant = dns;
        const dit = (id: string) => resolveurs.find((x) => x.id === id)!;
        return pose(outil, { titre: "Changer le serveur DNS", avant: dit(avant).nom, apres: `${[r.nom, r.serveurs.join(", ")].filter(Boolean).join(" : ")}`, detail: "Un point de restauration est créé avant.", risque: "privileged-write", retour: true }, () => { dns = r.id; return null; }, () => { dns = avant; });
      }
      default:
        throw new Error("Aucun serveur MCP dans la démonstration.");
    }
  }

  function execute(ticket: string) {
    const t = tickets.get(ticket);
    tickets.delete(ticket);
    if (!t) throw new Error("Cette proposition a expiré. Redemande-la.");
    const detail = t.fait();
    h.ecritures.push(t.billet.outil);
    const ligne = numero();
    if (t.defait) retours.set(ligne, t.defait);
    const { outil, titre, avant, apres, risque } = t.billet;
    h.journal.unshift({ id: ligne, outil, titre, avant, apres, detail, statut: "fait", risque, quand: new Date().toISOString(), annulable: Boolean(t.defait) });
    return { statut: "fait", detail, ligne, reponse: null };
  }

  function lis(nom: string, texte: string): unknown {
    switch (nom) {
      case "systeme": return h.systeme;
      case "disques": return disques;
      case "nettoyage": return caches.filter((c) => c.mo > 0);
      case "demarrage": return demarrage;
      case "dns": return { actuel: resolveurs.find((r) => r.id === dns)!.nom, choix: resolveurs };
      case "savoir": return /hags|planification/i.test(texte) ? { texte: "• La planification du processeur graphique est nécessaire à DLSS Frame Generation. (intégré)" } : null;
      default: throw new Error("Lecture inconnue.");
    }
  }

  function ia(): { id: string } {
    const id = numero();
    const r = h.repliques.shift() ?? { erreur: "reseau" };
    setTimeout(() => {
      if ("erreur" in r) return h.emet("copilote-flux", { id, fin: true, erreur: r.erreur, statut: r.statut ?? null });
      for (const l of r.lignes) h.emet("copilote-flux", { id, lignes: [l] });
      h.emet("copilote-flux", { id, fin: true, erreur: null });
    }, 0);
    return { id };
  }

  async function joue(cmd: string, nom: string, texte: string): Promise<unknown> {
    switch (cmd) {
      case "copilote-etat": return structuredClone(h.etat);
      case "copilote-regle":
        Object.assign(h.etat, { [nom]: texte === "oui" ? true : texte === "non" ? false : texte });
        return structuredClone(h.etat);
      case "copilote-cle":
      case "copilote-sans-cle":
        h.etat.moteurs = h.etat.moteurs.map((m) => (m.id === nom ? { ...m, cle: cmd === "copilote-cle", pret: cmd === "copilote-cle" } : m));
        return structuredClone(h.etat);
      case "copilote-test": return { ok: false, ms: 3, modeles: [], erreur: "reseau", statut: null, detail: null };
      case "copilote-ia": return ia();
      case "copilote-lit": return lis(nom, texte);
      case "copilote-demande": return { texte: "Démonstration : le moteur à règles d'ONYX ne répond que dans l'application.", suite: null, outil: null, actions: [] };
      case "copilote-propose": return propose(nom, texte);
      case "copilote-execute": return execute(nom);
      case "copilote-refuse": tickets.delete(nom); return null;
      case "copilote-annule": {
        const defait = retours.get(nom);
        if (!defait) throw new Error("Cette action ne peut plus être annulée.");
        defait();
        retours.delete(nom);
        h.journal = h.journal.map((l) => (l.id === nom ? { ...l, statut: "annule", annulable: false } : l));
        return h.journal;
      }
      case "copilote-journal":
        if (nom === "bloque") h.journal.unshift({ id: numero(), outil: texte, titre: texte, avant: null, apres: null, detail: null, statut: "bloque", risque: "blocked", quand: new Date().toISOString(), annulable: false });
        return h.journal;
      case "copilote-journal-vide": h.journal = []; return h.journal;
      case "copilote-mcp": {
        const [a, b] = texte.split("|");
        if (nom === "ajoute") h.etat.serveurs.push({ id: numero().slice(0, 8), nom: a!, adresse: b!, actif: true, lecture: [] });
        if (nom === "retire") h.etat.serveurs = h.etat.serveurs.filter((s) => s.id !== a);
        if (nom === "bascule") h.etat.serveurs = h.etat.serveurs.map((s) => (s.id === a ? { ...s, actif: !s.actif } : s));
        return structuredClone(h.etat);
      }
      case "copilote-mcp-outils": return [];
      case "copilote-dictee": setTimeout(() => h.emet("copilote-dictee", { fin: true, erreur: "micro" }), 0); return null;
      case "nouvelles": return { partie: h.etat.partie, alertes: 0, gratuits: [{ id: "demo", nom: "Exemple de jeu offert" }] };
      case "bons-plans": case "actus": case "en-jeu": {
        const page = (await import("@/data/pagesDemo")).lisDemo(cmd, undefined);
        return cmd === "en-jeu" ? { ...(page as object), profil } : page;
      }
      case "copilote-exporte": {
        // Dans un navigateur, l'export devient un téléchargement ordinaire.
        if (typeof document === "undefined") return null;
        const a = document.createElement("a");
        a.href = `data:application/json;charset=utf-8,${encodeURIComponent(texte)}`;
        a.download = "onyx-copilote-memoire.json";
        a.click();
        return null;
      }
      default: return null;
    }
  }
  return h;
}
