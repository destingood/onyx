using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BTOptimizer
{
    /// <summary>
    /// QoS DU JEU (logique pure) — le contraire du mode Efficacité, appliqué au jeu lui-même.
    ///
    /// Windows 11 bride de lui-même un processus dont la fenêtre n'est pas au premier plan ou est
    /// masquée : il peut le passer en EcoQoS (cœurs lents, fréquence basse) et, depuis Windows 11,
    /// IGNORER ses demandes de résolution du timer. Un jeu en borderless derrière un overlay, ou
    /// un second écran qui prend le focus, se retrouve alors avec un timer à 15,6 ms.
    ///
    /// SetProcessInformation(ProcessPowerThrottling) : un bit posé dans ControlMask et ABSENT de
    /// StateMask interdit le bridage correspondant (doc Microsoft, PROCESS_POWER_THROTTLING_STATE) :
    ///   EXECUTION_SPEED (0x1)          → HighQoS : jamais en EcoQoS ;
    ///   IGNORE_TIMER_RESOLUTION (0x4)  → les demandes de timer du jeu restent honorées.
    /// L'état d'origine est noté au journal du Mode Jeu et rendu à la sortie, comme le reste.
    /// </summary>
    internal static class QosJeu
    {
        public const uint VitesseExecution = 0x1;
        public const uint IgnoreTimer = 0x4;
        public const uint Masque = VitesseExecution | IgnoreTimer;

        /// <summary>Priorité « à ne pas toucher » dans le journal : le rétablissement ne rend que
        /// l'état QoS. Le jeu peut changer sa propre priorité pendant la partie ; on ne la lui
        /// reprend pas à la sortie.</summary>
        public const int PrioriteIntouchee = -1;

        /// <summary>État à écrire pour interdire les deux bridages, en gardant les autres bits.
        /// Rend false si le processus est déjà dans cet état : rien à écrire, rien à rétablir.</summary>
        public static bool Cible(uint controle, uint etat, out uint nouveauControle, out uint nouvelEtat)
        {
            nouveauControle = controle | Masque;
            nouvelEtat = etat & ~Masque;
            return !((controle & Masque) == Masque && (etat & Masque) == 0);
        }
    }

    /// <summary>
    /// ÉQUILIBRAGE DYNAMIQUE (logique pure) — l'idée de ProBalance (Process Lasso), réduite à son
    /// cœur : pendant la partie, un processus d'arrière-plan qui se met à consommer du processeur
    /// passe un cran en dessous de la normale, puis retrouve sa priorité quand il s'est calmé.
    ///
    /// Choix de prudence :
    ///   • seulement depuis Normale ou Au-dessus de la normale : Haute et Temps réel sont des choix
    ///     de quelqu'un (audio, capture), Inactive et En dessous n'ont rien à perdre ;
    ///   • « En dessous de la normale », jamais Inactive : le processus ralentit, il n'est pas affamé ;
    ///   • il faut deux relevés chauds de suite pour baisser, cinq calmes pour rendre : une pointe
    ///     isolée ne déclenche rien, et la priorité ne fait pas le yo-yo.
    /// </summary>
    internal static class Equilibrage
    {
        public const int Normale = 0x20, AuDessus = 0x8000, EnDessous = 0x4000;

        /// <summary>Part de la MACHINE (tous processeurs logiques) au-delà de laquelle un relevé
        /// est chaud : 5 % d'un 9950X3D, c'est un peu plus d'un cœur et demi occupé.</summary>
        public const double SeuilChaud = 5.0;
        public const double SeuilCalme = 2.0;
        public const int RelevesChauds = 2, RelevesCalmes = 5;
        public const int PeriodeMs = 2000;

        public enum Action { Rien, Baisser, Rendre }

        /// <summary>Suivi d'un processus d'un relevé à l'autre.</summary>
        public sealed class Suivi
        {
            public long CpuTicks;      // TotalProcessorTime au relevé précédent
            public int Chauds, Calmes;
            public bool Baisse;        // baissé par nous, noté au journal
        }

        /// <summary>Temps processeur consommé, en % de toute la machine, sur l'intervalle.</summary>
        public static double Pourcent(long deltaCpuTicks, long deltaMurTicks, int processeurs)
        {
            if (deltaCpuTicks <= 0 || deltaMurTicks <= 0 || processeurs <= 0) return 0;
            return 100.0 * deltaCpuTicks / ((double)deltaMurTicks * processeurs);
        }

        public static bool Baissable(int priorite) { return priorite == Normale || priorite == AuDessus; }

        /// <summary>Fait avancer le suivi d'un relevé et dit quoi faire. Ne change pas
        /// <see cref="Suivi.Baisse"/> : c'est à l'appelant de le poser une fois Windows d'accord.</summary>
        public static Action Decide(Suivi s, double pourcent, int prioriteActuelle)
        {
            if (s == null) return Action.Rien;
            if (!s.Baisse)
            {
                s.Calmes = 0;
                s.Chauds = pourcent >= SeuilChaud ? s.Chauds + 1 : 0;
                if (s.Chauds >= RelevesChauds && Baissable(prioriteActuelle)) { s.Chauds = 0; return Action.Baisser; }
                return Action.Rien;
            }
            s.Chauds = 0;
            s.Calmes = pourcent < SeuilCalme ? s.Calmes + 1 : 0;
            if (s.Calmes >= RelevesCalmes) { s.Calmes = 0; return Action.Rendre; }
            return Action.Rien;
        }

        /// <summary>Jamais baissés, même gourmands : la voix, la capture et les overlays du jeu.
        /// Baisser Discord en pleine partie, c'est risquer des coupures de voix.</summary>
        private static readonly string[] Jamais =
        {
            "discord", "discordptb", "discordcanary", "obs64", "obs32", "ts3client_win64", "teamspeak",
            "mumble", "nvcontainer", "nvidia share", "nvidia overlay", "gamebar", "gamebarftserver",
            "processlasso", "processgovernor", "voicemeeter", "voicemeeter8", "voicemeeter8x64"
        };

        public static bool JamaisBaisse(string nom)
        {
            if (string.IsNullOrEmpty(nom)) return true;
            foreach (string j in Jamais) if (string.Equals(nom, j, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
    }

    /// <summary>
    /// PROFIL NVIDIA DU JEU (logique pure) — ce qu'ONYX écrit dans la base de profils du pilote,
    /// et le journal qui permet de l'enlever.
    ///
    /// Deux réglages, rien d'autre :
    ///   • « Mode faible latence » = Activé (PRERENDERLIMIT_ID, 1 image préparée d'avance). Un jeu
    ///     avec Reflex l'ignore : sans effet, sans risque ;
    ///   • « Fréquence d'images max. » (FRL_FPS_ID) au plafond calculé par CoherenceFps, SEULEMENT
    ///     quand ce calcul en donne un (V-Sync forcé + G-SYNC sans Reflex, plafond absent ou trop
    ///     haut) et que le pilote n'a pas déjà un limiteur plus bas.
    /// V-Sync n'est jamais écrit : c'est un choix déchirures contre latence, il reste à l'utilisateur.
    ///
    /// Identifiants : NvApiDriverSettings.h (dépôt NVIDIA/nvapi), relus le 04/12/2026.
    /// </summary>
    internal static class NvProfil
    {
        public const uint PrerenderId = 0x007BA09E;   // PRERENDERLIMIT_ID
        public const uint LimiteurId = 0x10835002;    // FRL_FPS_ID
        public const uint FaibleLatence = 1;          // « Activé » dans le panneau NVIDIA

        /// <summary>Une écriture : quel réglage, sa valeur AVANT dans le profil du jeu (null = pas
        /// stockée, on la supprime au rétablissement), et si le profil a été créé par ONYX.</summary>
        public sealed class Ligne
        {
            public string Exe = "";
            public uint Id;
            public uint? Ancien;
            public uint Nouveau;
            public bool ProfilCree;
        }

        public static string NomProfil(string exe) { return "ONYX - " + exe; }

        /// <summary>Ce qu'il faut écrire, d'après les valeurs EFFECTIVES (profil du jeu, sinon
        /// global ; null = valeur d'usine). plafond = 0 : pas de limiteur à poser.</summary>
        public static List<KeyValuePair<uint, uint>> Plan(uint? prerender, uint? limiteur, int plafond)
        {
            var l = new List<KeyValuePair<uint, uint>>();
            if (prerender != FaibleLatence) l.Add(new KeyValuePair<uint, uint>(PrerenderId, FaibleLatence));
            if (plafond > 0)
            {
                uint lim = limiteur ?? 0;
                if (lim == 0 || lim > (uint)plafond) l.Add(new KeyValuePair<uint, uint>(LimiteurId, (uint)plafond));
            }
            return l;
        }

        /// <summary>Journal : exe|id hex|ancien ou -|nouveau|créé (0/1), une ligne par réglage.</summary>
        public static string Ecrit(IEnumerable<Ligne> lignes)
        {
            var sb = new StringBuilder();
            if (lignes == null) return "";
            foreach (Ligne x in lignes)
            {
                if (x == null || string.IsNullOrEmpty(x.Exe)) continue;
                string exe = x.Exe.Replace("|", "").Replace("\r", "").Replace("\n", "");
                sb.Append(exe).Append('|')
                  .Append(x.Id.ToString("X8", CultureInfo.InvariantCulture)).Append('|')
                  .Append(x.Ancien == null ? "-" : x.Ancien.Value.ToString(CultureInfo.InvariantCulture)).Append('|')
                  .Append(x.Nouveau.ToString(CultureInfo.InvariantCulture)).Append('|')
                  .Append(x.ProfilCree ? '1' : '0').Append('\n');
            }
            return sb.ToString();
        }

        public static List<Ligne> Lit(string texte)
        {
            var l = new List<Ligne>();
            if (string.IsNullOrEmpty(texte)) return l;
            foreach (string brut in texte.Split('\n'))
            {
                string[] p = brut.TrimEnd('\r').Split('|');
                if (p.Length != 5 || p[0].Length == 0) continue;
                uint id, nouveau, ancien;
                if (!uint.TryParse(p[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out id)) continue;
                if (!uint.TryParse(p[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out nouveau)) continue;
                uint? a = null;
                if (p[2] != "-")
                {
                    if (!uint.TryParse(p[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out ancien)) continue;
                    a = ancien;
                }
                if (p[4] != "0" && p[4] != "1") continue;
                l.Add(new Ligne { Exe = p[0], Id = id, Ancien = a, Nouveau = nouveau, ProfilCree = p[4] == "1" });
            }
            return l;
        }

        /// <summary>Ce jeu a-t-il déjà été écrit ? Réécrire relirait NOS valeurs comme « anciennes »
        /// et le rétablissement ne rendrait plus jamais celles de l'utilisateur.</summary>
        public static bool DejaEcrit(IEnumerable<Ligne> journal, string exe)
        {
            if (journal == null || string.IsNullOrEmpty(exe)) return false;
            foreach (Ligne x in journal)
                if (x != null && string.Equals(x.Exe, exe, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static string Libelle(uint id)
        {
            if (id == PrerenderId) return "mode faible latence";
            if (id == LimiteurId) return "limiteur d'images";
            return "0x" + id.ToString("X8", CultureInfo.InvariantCulture);
        }
    }
}
