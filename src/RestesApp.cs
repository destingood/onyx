using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace BTOptimizer
{
    /// <summary>
    /// Où une application désinstallée a pu laisser des fichiers. PUR : cette classe propose des chemins, RestesAppMachine
    /// garde ceux qui existent. Seule la correspondance EXACTE du nom compte : une ressemblance effacerait les données
    /// d'un autre logiciel.
    /// </summary>
    internal static partial class RestesApp
    {
        public sealed class App { public string Nom, Editeur, Dossier; }

        public sealed class Emplacements { public string[] Donnees, Cles, Proteges; }

        private const int NomMini = 4;

        // Windows et les pilotes partagent leurs dossiers entre composants : aucun reste n'y est sûr.
        private static readonly string[] EditeursExclus = { "microsoft", "windows", "nvidia", "advanced micro devices", "amd", "intel", "realtek" };

        private static readonly HashSet<string> NomsGeneraux = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "launcher", "updater", "update", "setup", "installer", "game", "games", "common", "common files", "data", "temp", "packages", "programs",
            "policies", "classes", "clients", "drivers", "driver", "tools", "system", "software", "windows", "microsoft", "google", "mozilla", "adobe",
            "steam", "python", "java", "javasoft", "wow6432node", "registeredapplications", "onyx", "btoptimizer"
        };

        /// <summary>Nom sans version ni architecture : « Foobar Player 2.1.0 (x64) » → « Foobar Player ».</summary>
        public static string NomCourt(string nom)
        {
            string n = (nom ?? "").Trim(), avant;
            do
            {
                avant = n;
                n = Regex.Replace(n, @"\s*\((x64|x86|64-bit|32-bit|64 bits|32 bits|user|[a-z]{2}-[A-Z]{2})\)$", "", RegexOptions.IgnoreCase);
                // « Jeu 2 » n'est pas la version 2 de « Jeu » : un nombre seul reste dans le nom.
                n = Regex.Replace(n, @"\s+(version\s+v?\d+(\.\d+)*|v?\d+(\.\d+)+)$", "", RegexOptions.IgnoreCase);
                n = Regex.Replace(n, @"\s+(version|x64|x86|-)$", "", RegexOptions.IgnoreCase).Trim();
            } while (n != avant);
            return n;
        }

        /// <summary>Dossiers et clés à regarder, sans doublon ; vide si l'application est encore là ou trop ambiguë.</summary>
        public static List<string> Candidats(App app, IEnumerable<App> installees, Emplacements pc)
        {
            var res = new List<string>();
            string nom = NomCourt(app.Nom), editeur = (app.Editeur ?? "").Trim();
            App[] autres = (installees ?? new App[0]).ToArray();
            if (!NomSur(nom) || EditeursExclus.Any(x => editeur.StartsWith(x, StringComparison.OrdinalIgnoreCase) || nom.StartsWith(x + " ", StringComparison.OrdinalIgnoreCase))) return res;
            if (autres.Any(a => string.Equals(NomCourt(a.Nom), nom, StringComparison.OrdinalIgnoreCase))) return res;

            if (DossierSur(app.Dossier, pc, autres)) res.Add(app.Dossier.TrimEnd('\\'));
            var sous = new List<string> { nom };
            if (editeur.Length > 0 && NomDeDossier(editeur)) sous.Add(editeur + "\\" + nom);
            foreach (string s in sous)
            {
                res.AddRange(pc.Donnees.Select(d => d + "\\" + s).Where(d => !autres.Any(a => Dans(a.Dossier, d) || Dans(d, a.Dossier))));
                res.AddRange(pc.Cles.Select(c => c + "\\" + s));
            }
            return res.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static bool EstCle(string chemin) { return chemin.StartsWith("HK", StringComparison.Ordinal); }

        private static bool NomSur(string n) { return n.Length >= NomMini && !NomsGeneraux.Contains(n) && NomDeDossier(n); }

        private static bool NomDeDossier(string n)
        {
            return n.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && n.IndexOfAny(new[] { '\\', '/' }) < 0 && n.Trim('.', ' ').Length == n.Length;
        }

        private static bool DossierSur(string d, Emplacements pc, IEnumerable<App> autres)
        {
            if (string.IsNullOrWhiteSpace(d)) return false;
            d = d.TrimEnd('\\');
            // Au moins « D:\Logiciels\Nom » : un dossier à la racine est souvent un rangement commun (D:\Jeux).
            if (!Regex.IsMatch(d, @"^[A-Za-z]:\\[^\\]+\\[^\\]") || d.Contains("/") || d.Split('\\').Any(x => x == "." || x == "..")) return false;
            if (Dans(d, pc.Proteges[0])) return false;                    // tout ce qui est sous Windows
            if (pc.Proteges.Any(p => Dans(p, d))) return false;           // un dossier du système, ou ce qui le contient
            return !autres.Any(a => Dans(a.Dossier, d) || Dans(d, a.Dossier));
        }

        /// <summary>Vrai si « dossier » est « parent » ou se trouve dedans.</summary>
        private static bool Dans(string dossier, string parent)
        {
            if (string.IsNullOrWhiteSpace(dossier) || string.IsNullOrWhiteSpace(parent)) return false;
            return (dossier.TrimEnd('\\') + "\\").StartsWith(parent.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
        }

        public static string Ligne(App a)
        {
            return string.Join("|", new[] { a.Nom, a.Editeur, a.Dossier }.Select(x => (x ?? "").Replace('|', ' ').Replace('\r', ' ').Replace('\n', ' ')));
        }

        public static List<App> LitListe(IEnumerable<string> lignes)
        {
            return (lignes ?? new string[0]).Distinct().Select(l => (l ?? "").Split('|')).Where(p => p.Length == 3 && p[0].Length > 0)
                .Select(p => new App { Nom = p[0], Editeur = p[1], Dossier = p[2] }).ToList();
        }
    }
}
