using System;
using System.Collections.Generic;
using System.Net;
using System.Text.RegularExpressions;

namespace BTOptimizer
{
    /// <summary>
    /// Réglages de Windows qui empêchent un jeu de démarrer, de sauvegarder, ou qui le lancent sur la mauvaise
    /// carte. Partie PURE : textes et décisions. Une donnée illisible (null) ne donne jamais de constat.
    /// </summary>
    internal static class ConstatsJeux
    {
        // ---- Mode test (pilotes sans signature publique) --------------------------------------------------
        // Riot : Vanguard peut refuser de démarrer dans ce mode.
        // https://support.riotgames.com/en-us/riot/security/restore-windows-security-to-normal-state
        public static string ModeTest(string optionsDemarrage)
        {
            foreach (string mot in (optionsDemarrage ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                if (mot.Equals("TESTSIGNING", StringComparison.OrdinalIgnoreCase))
                    return "Windows est en mode test : il accepte des pilotes sans signature publique, et un anti-triche comme "
                         + "Vanguard (VALORANT) peut refuser de démarrer. Si tu n'en as pas besoin, ouvre un terminal administrateur, "
                         + "tape « bcdedit /set testsigning off », puis redémarre. Si le disque est chiffré, aie ta clé de "
                         + "récupération BitLocker sous la main avant.";
            return null;
        }

        // ---- Accès contrôlé aux dossiers (événement 1123) -------------------------------------------------
        // https://learn.microsoft.com/en-us/defender-endpoint/controlled-folder-access-monitor
        private static readonly Regex Evenement = new Regex(@"<Event[ >].*?</Event>", RegexOptions.Singleline);
        private static readonly Regex Numero = new Regex(@"<EventID[^>]*>\s*1123\s*</EventID>");
        private static readonly Regex Donnee = new Regex(@"<Data(?:\s+Name=['""](?<n>[^'""]*)['""])?\s*(?:/>|>(?<v>[^<]*)</Data>)");
        private const int PositionProgramme = 7; // « %8 » dans le message de l'événement

        /// <summary>Programmes bloqués (nom de l'exécutable) et nombre de blocages. Windows lui-même et les
        /// programmes autorisés depuis (<paramref name="autorises"/>, chemins complets) sont ignorés.</summary>
        public static Dictionary<string, int> ProgrammesBloques(string xml, IEnumerable<string> autorises = null)
        {
            var r = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var permis = new HashSet<string>(autorises ?? new string[0], StringComparer.OrdinalIgnoreCase);
            foreach (Match ev in Evenement.Matches(xml ?? ""))
            {
                if (!Numero.IsMatch(ev.Value)) continue;
                MatchCollection donnees = Donnee.Matches(ev.Value);
                string chemin = donnees.Count > PositionProgramme ? donnees[PositionProgramme].Groups["v"].Value : null;
                foreach (Match d in donnees)
                    if (d.Groups["n"].Value == "Process Name") chemin = d.Groups["v"].Value;
                chemin = WebUtility.HtmlDecode(chemin ?? "").Trim();
                if (!chemin.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                    || permis.Contains(chemin) || chemin.IndexOf(@":\Windows\", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                string nom = chemin.Substring(chemin.LastIndexOf('\\') + 1);
                int n;
                r.TryGetValue(nom, out n);
                r[nom] = n + 1;
            }
            return r;
        }

        public static string DossiersProteges(bool actif, Dictionary<string, int> bloques, int jours)
        {
            if (!actif || bloques == null || bloques.Count == 0) return null;
            var tri = new List<KeyValuePair<string, int>>(bloques);
            tri.Sort((a, b) => b.Value != a.Value ? b.Value.CompareTo(a.Value) : string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase));
            var noms = new List<string>();
            foreach (KeyValuePair<string, int> p in tri) { if (noms.Count == 4) { noms.Add("…"); break; } noms.Add(p.Key + " (" + p.Value + ")"); }
            return "L'accès contrôlé aux dossiers de Windows a empêché des programmes d'écrire, ces " + jours + " derniers jours : "
                 + string.Join(", ", noms) + ". Si l'un d'eux est un jeu, ses sauvegardes ou ses réglages peuvent se perdre. "
                 + "Garde la protection active et autorise seulement ce jeu : Sécurité Windows, Protection contre les virus et menaces, "
                 + "Protection contre les ransomwares, « Autoriser une application ». N'autorise pas un programme que tu ne connais pas.";
        }

        // ---- Services de jeux (Game Pass) -----------------------------------------------------------------
        // https://support.xbox.com/en-US/help/games-apps/troubleshooting/gaming-services-repair-tool
        /// <param name="demarrage">Valeur Start du service GamingServices, null s'il n'existe pas.</param>
        public static string ServicesDeJeux(bool appliXbox, bool paquet, int? demarrage)
        {
            if (!appliXbox) return null;
            const string suite = " Xbox propose aussi un outil de réparation officiel, « Gaming Services Repair Tool ».";
            if (demarrage == 4)
                return "Le service « GamingServices » est désactivé : les jeux Game Pass peuvent ne plus s'installer ou se lancer. "
                     + "Remets-le en automatique dans services.msc, ou réinstalle « Services de jeux » depuis le Microsoft Store." + suite;
            if (!paquet && demarrage == null)
                return "L'application Xbox est installée, mais les « Services de jeux » sont absents : les jeux Game Pass ne peuvent "
                     + "ni s'installer ni se lancer correctement. Réinstalle-les depuis le Microsoft Store." + suite;
            return null;
        }

        // ---- Réglages posés sur l'exécutable d'un jeu -----------------------------------------------------
        /// <summary>Ancien Windows imité par le mode de compatibilité (AppCompatFlags\Layers), null si aucun.</summary>
        public static string VersionCompat(string couches)
        {
            foreach (string c in (couches ?? "").ToUpperInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (c.StartsWith("WIN8", StringComparison.Ordinal)) return "Windows 8";
                if (c.StartsWith("WIN7", StringComparison.Ordinal)) return "Windows 7";
                if (c.StartsWith("VISTA", StringComparison.Ordinal)) return "Windows Vista";
                if (c.StartsWith("WINXP", StringComparison.Ordinal)) return "Windows XP";
                if (c == "WIN95" || c == "WIN98") return "Windows 95/98";
            }
            return null;
        }

        /// <summary>Jeu dont le dossier contient cet exécutable, null sinon.</summary>
        public static string JeuDe(string exe, IEnumerable<KeyValuePair<string, string>> dossiers)
        {
            if (string.IsNullOrEmpty(exe) || dossiers == null) return null;
            foreach (KeyValuePair<string, string> d in dossiers)
            {
                string dir = (d.Value ?? "").Replace('/', '\\').Trim().TrimEnd('\\');
                if (dir.Length <= 3) continue; // racine de disque : elle engloberait tout
                if (exe.StartsWith(dir + "\\", StringComparison.OrdinalIgnoreCase)) return d.Key;
            }
            return null;
        }

        // Riot demande de couper ce mode quand le jeu ne démarre pas.
        // https://support.riotgames.com/en-us/riot/performance/error-cant-launch-the-game-yet
        public static string Compatibilite(IList<string> jeux)
        {
            if (jeux == null || jeux.Count == 0) return null;
            return "Mode de compatibilité actif : " + string.Join(", ", jeux) + ". Un jeu récent peut refuser de démarrer dans ce mode. "
                 + "Clic droit sur l'exécutable, Propriétés, Compatibilité, puis décoche « Exécuter ce programme en mode de "
                 + "compatibilité ». Si c'est un vieux jeu que tu as réglé exprès, laisse-le.";
        }

        // DXGI_GPU_PREFERENCE_MINIMUM_POWER = 1 : la carte la plus économe, en général la puce intégrée.
        // https://learn.microsoft.com/en-us/windows/win32/api/dxgi1_6/ne-dxgi1_6-dxgi_gpu_preference
        public static bool CarteEconome(string preference)
        {
            foreach (string j in (preference ?? "").Split(';'))
                if (j.Trim().Equals("GpuPreference=1", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static string CarteDuJeu(IList<string> jeux, int cartes)
        {
            if (cartes < 2 || jeux == null || jeux.Count == 0) return null;
            return "Réglé sur la carte graphique la plus économe : " + string.Join(", ", jeux) + ". Le jeu tourne sans doute sur la puce "
                 + "intégrée au lieu de ta carte de jeu. Dans Paramètres, Système, Affichage, Graphiques, choisis le jeu puis « Hautes performances ».";
        }

        // ---- Micro d'un casque Bluetooth ------------------------------------------------------------------
        // https://techcommunity.microsoft.com/blog/windowsosplatform/cutting-the-wire-without-cutting-the-audio-quality/4447942
        public static string MicroBluetooth(string enumerateur, string nom)
        {
            if (!string.Equals(enumerateur, "BTHHFENUM", StringComparison.OrdinalIgnoreCase)) return null;
            return "Le micro par défaut est celui d'un casque Bluetooth" + (string.IsNullOrWhiteSpace(nom) ? "" : " (" + nom.Trim() + ")")
                 + ". Dès qu'un jeu ou un chat vocal l'ouvre, ce casque passe en mains libres : le son devient mono et moins précis. "
                 + "Choisis un autre micro (USB, prise jack), et le casque garde sa stéréo. Seuls les casques Bluetooth LE Audio, "
                 + "avec Windows 11 24H2 et un pilote compatible, gardent les deux.";
        }
    }
}
