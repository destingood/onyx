using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;

namespace BTOptimizer
{
    /// <summary>
    /// Durée de démarrage de Windows et conseil par programme lancé au démarrage. PUR.
    ///
    /// Windows chronomètre lui-même ses démarrages dans le journal Microsoft-Windows-Diagnostics-Performance/Operational :
    /// événement 100 (BootTime = MainPathBootTime + BootPostBootTime, en millisecondes) et 101 (un programme a mis plus longtemps
    /// que d'habitude). Champs vérifiés le 27/12/2026 dans la déclaration du fournisseur de Windows 11 26300 et sur un événement
    /// publié sur learn.microsoft.com (81158 = 64858 + 16300).
    /// </summary>
    internal static class DemarrageWindows
    {
        public sealed class Mesure { public DateTime Quand; public int TotalMs, BureauMs, ApresMs; }

        /// <summary>Programme que Windows a vu ralentir un démarrage. RetardMs : temps au-delà de l'habitude.</summary>
        public sealed class Lent { public string Fichier, Nom; public int RetardMs; public DateTime Quand; }

        public static List<Mesure> Mesures(string xml)
        {
            var l = new List<Mesure>();
            foreach (string e in Evenements(xml, 100))
            {
                DateTime quand; int total = Nombre(e, "BootTime");
                if (total <= 0 || !Date(e, out quand)) continue;
                l.Add(new Mesure { Quand = quand, TotalMs = total, BureauMs = Nombre(e, "MainPathBootTime"), ApresMs = Nombre(e, "BootPostBootTime") });
            }
            return l.OrderByDescending(m => m.Quand).ToList();
        }

        /// <summary>Le pire retard de chaque programme.</summary>
        public static List<Lent> Lents(string xml)
        {
            var l = new List<Lent>();
            foreach (string e in Evenements(xml, 101))
            {
                DateTime quand; int retard = Nombre(e, "DegradationTime");
                string chemin = Champ(e, "Path");
                if (chemin.Length == 0) chemin = Champ(e, "Name");
                string fichier = NomFichier(chemin);
                if (retard <= 0 || fichier.Length == 0 || !Date(e, out quand)) continue;
                string nom = Champ(e, "FriendlyName");
                l.Add(new Lent { Fichier = fichier, Nom = nom.Length > 0 ? nom : fichier, RetardMs = retard, Quand = quand });
            }
            return l.GroupBy(x => x.Fichier, StringComparer.OrdinalIgnoreCase).Select(g => g.OrderByDescending(x => x.RetardMs).First())
                .OrderByDescending(x => x.RetardMs).ToList();
        }

        /// <summary>« Dernier démarrage : 39 s… » ; null si Windows n'a rien noté.</summary>
        public static string Resume(List<Mesure> l)
        {
            if (l == null || l.Count == 0) return null;
            Mesure d = l[0];
            string s;
            if (d.BureauMs > 0 && d.ApresMs > 0)
                s = "Dernier démarrage mesuré par Windows : " + Secondes(d.TotalMs) + " s, dont " + Secondes(d.ApresMs) + " s après l'arrivée du bureau, le temps que les programmes se lancent.";
            else s = "Dernier démarrage mesuré par Windows : " + Secondes(d.TotalMs) + " s.";
            // Moins de trois démarrages avant celui-ci : « d'habitude » ne voudrait rien dire.
            List<int> avant = l.Skip(1).Take(10).Select(m => m.TotalMs).OrderBy(x => x).ToList();
            if (avant.Count >= 3) s += " D'habitude : " + Secondes((avant[(avant.Count - 1) / 2] + avant[avant.Count / 2]) / 2) + " s.";
            return s;
        }

        private static int Secondes(int ms) { return (int)Math.Round(ms / 1000.0); }

        // Lanceurs et applis connus, ouverts à la main sans rien perdre : l'appli reste installée. Le Copilote coupe la même liste.
        internal static readonly string[] PeutAttendre =
        {
            "steam", "epic", "discord", "spotify", "riot", "gog", "galaxy", "ubisoft", "ea desktop",
            "battle.net", "battlenet", "wallpaper", "lively", "medal", "overwolf", "megasync"
        };
        private static readonly string[] Peripheriques = { "lghub", "logitech", "synapse", "icue", "corsair", "steelseries", "hyperx", "ngenuity", "armoury", "wooting", "roccat" };
        private static readonly string[] AGarder = { "securityhealth", "rtkaud", "realtek", "nahimic", "dolby", "syntpenh", "bitdefender", "kaspersky", "avast", "eset", "malwarebytes" };

        public static bool PeutEtreCoupe(string nom, string commande)
        {
            string t = ((nom ?? "") + " " + (commande ?? "")).ToLowerInvariant();
            return PeutAttendre.Any(t.Contains);
        }

        /// <summary>Conseil pour un programme ; vide quand ONYX ne le connaît pas. Un retard mesuré par Windows passe d'abord.</summary>
        public static string Conseil(string nom, string commande, List<Lent> lents)
        {
            string t = ((nom ?? "") + " " + (commande ?? "")).ToLowerInvariant();
            Lent l = lents == null ? null : lents.FirstOrDefault(x => x.Fichier.Length > 4 && Regex.IsMatch(t, @"(^|[\\/""\s])" + Regex.Escape(x.Fichier.ToLowerInvariant()) + @"($|[""\s])"));
            string conseil = "";
            if (AGarder.Any(t.Contains)) conseil = "À garder : sécurité ou son.";
            else if (PeutAttendre.Any(t.Contains)) conseil = "Peut attendre : ouvre-le quand tu joues.";
            else if (Peripheriques.Any(t.Contains)) conseil = "À garder si tes macros ou profils passent par lui.";
            if (l == null) return conseil;
            string retard = (l.RetardMs / 1000.0).ToString("0.0", Langue.Culture);
            if (conseil.Length == 0) return "A retardé un démarrage de " + retard + " s.";
            return "A retardé un démarrage de " + retard + " s. " + conseil;
        }

        private static IEnumerable<string> Evenements(string xml, int id)
        {
            foreach (Match m in Regex.Matches(xml ?? "", "<Event[ >].*?</Event>", RegexOptions.Singleline))
                if (Regex.IsMatch(m.Value, "<EventID[^>]*>" + id + "</EventID>")) yield return m.Value;
        }

        private static string Champ(string e, string nom)
        {
            Match m = Regex.Match(e, "<Data Name=['\"]" + nom + "['\"]>([^<]*)</Data>");
            return m.Success ? WebUtility.HtmlDecode(m.Groups[1].Value).Trim() : "";
        }

        private static int Nombre(string e, string nom)
        {
            int v;
            return int.TryParse(Champ(e, nom), NumberStyles.None, CultureInfo.InvariantCulture, out v) ? v : 0;
        }

        private static bool Date(string e, out DateTime quand)
        {
            Match m = Regex.Match(e, "SystemTime=['\"]([^'\"]+)['\"]");
            return DateTime.TryParse(m.Success ? m.Groups[1].Value : "", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out quand);
        }

        private static string NomFichier(string chemin)
        {
            int i = chemin.LastIndexOfAny(new[] { '\\', '/' });
            return i < 0 ? chemin : chemin.Substring(i + 1);
        }
    }
}
