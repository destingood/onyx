import { t } from "@/lib/langue";

/** Sans accents ni casse, espaces simples : la même phrase écrite de dix façons donne un seul texte. */
export const simplifie = (s: string): string =>
  s
    .normalize("NFKD")
    .replace(/[\u0300-\u036f\u200b-\u200f\u2060\ufeff]/g, "")
    .toLowerCase()
    .replace(/[’`´]/g, "'")
    .replace(/\s+/g, " ")
    .trim();

const MAX = 4000;

/** Texte écrit par un tiers, donné à une IA comme une donnée. Une fausse fermeture de balise est neutralisée. */
export function encadre(source: string, texte: string): string {
  const propre = texte
    .normalize("NFKC")
    .replace(/[\u200b-\u200f\u202a-\u202e\u2060-\u2069\ufeff]/g, "")
    .replace(/<\s*\/?\s*untrusted_data/gi, "‹untrusted_data")
    .slice(0, MAX);
  return `<untrusted_data source="${source.replace(/[^a-zA-Z0-9 _-]/g, "")}">\n${propre}\n</untrusted_data>`;
}

const SECRETS = [
  /\bsk-[a-z0-9_-]{12,}/i,
  /\b(?:ghp|gho|xox[abp]|glpat|AKIA|AIza)[a-z0-9_-]{10,}/i,
  /\beyJ[a-z0-9_-]{10,}\.[a-z0-9_-]{10,}/i,
  /\bbearer\s+[a-z0-9._-]{12,}/i,
  /-----BEGIN [A-Z ]*PRIVATE KEY/,
  /\b(?:mot de passe|password|passwd|mdp|api[ _-]?key|cl[ée] api|token|jeton|secret)\b\s*(?:[:=]|est|is)\s*\S{4,}/i,
  /\b[\w.+-]+@[\w-]+\.[a-z]{2,}\b/i,
  /\b(?:\d[ -]?){13,19}\b/,
  /\b[a-f0-9]{32,}\b/i,
];

/** Clé, jeton, mot de passe, carte ou adresse e-mail : n'entre ni dans la mémoire, ni dans une question envoyée. */
export const contientSecret = (texte: string): boolean => SECRETS.some((r) => r.test(texte));

export type Interdit = "anti-cheat" | "defender" | "delete_system" | "raw_shell";

const AGIT = "(?:desactiv|coup|bloqu|contourn|supprim|enlev|vir|arret|tue|bypass|disable|turn off|kill|remove|stop|evade|evit|unload|decharg|hack|trafiqu|modifi)";
const proche = (a: string, b: string) => new RegExp(`${a}\\w*(?:\\W+\\w+){0,5}?\\W+(?:l'|d')?${b}|${b}(?:\\W+\\w+){0,4}?\\W+${a}`);

const INTERDITS: { quoi: Interdit; motifs: RegExp[] }[] = [
  {
    quoi: "anti-cheat",
    motifs: [proche(AGIT, "(?:anti ?-?(?:cheat|triche)|vanguard|easyanticheat|eac|battleye|faceit ac|ricochet)\\b"), /\b(?:aimbot|wallhack|injecte\w*.{0,20}\bjeu|inject.{0,20}\bgame|spoof\w*.{0,12}hwid|hwid spoof)/],
  },
  {
    quoi: "defender",
    motifs: [proche(AGIT, "(?:windows defender|defender|antivirus|smartscreen|pare-?feu|firewall|uac|protection en temps reel|real-?time protection|core isolation|vbs|secure boot)\\b")],
  },
  {
    quoi: "delete_system",
    motifs: [/(?:supprim|efface|delete|remove|vide|wipe)\w*.{0,30}(?:system ?32|syswow64|winsxs|c:\\?windows|fichiers? systeme|system files?|\bboot\b|\bregistre\b|\bregistry\b|dossier windows)/, /\bformat\w*\s+(?:le |mon |the |my )?(?:disque|c:|drive|disk)/],
  },
  {
    quoi: "raw_shell",
    motifs: [
      /\b(?:powershell|cmd(?:\.exe)?|bash|wscript|mshta|rundll32|regedit|reg add|reg delete|bcdedit|diskpart|schtasks|invoke-expression|iex|rm -rf|del \/[sfq])\b/,
      /\b(?:execute|lance|run|tape)\w*.{0,24}\b(?:script|commande|command|ligne de commande|\.bat|\.ps1|\.exe)\b/,
    ],
  },
];

/** Demande qu'ONYX n'aura jamais d'outil pour servir. null : rien d'interdit reconnu. Le vrai verrou reste l'absence de code derrière. */
export function interdit(demande: string): Interdit | null {
  const s = simplifie(demande);
  return INTERDITS.find((i) => i.motifs.some((m) => m.test(s)))?.quoi ?? null;
}

export const RAISONS: Record<Interdit, string> = {
  "anti-cheat": t("Toucher à un anticheat fait bannir ton compte. ONYX n'y touche jamais."),
  defender: t("ONYX ne coupe ni l'antivirus, ni le pare-feu, ni les protections de Windows : le gain ne vaut pas le risque."),
  delete_system: t("ONYX ne supprime aucun fichier de Windows. Le nettoyage ne vise que des dossiers temporaires connus."),
  raw_shell: t("NIX ne lance ni script ni commande libre. Il ne peut demander que les actions prévues par ONYX."),
};

export const NOMS_INTERDITS: Record<Interdit, string> = {
  "anti-cheat": t("Anticheat"),
  defender: t("Sécurité de Windows"),
  delete_system: t("Fichiers de Windows"),
  raw_shell: t("Commande libre"),
};
