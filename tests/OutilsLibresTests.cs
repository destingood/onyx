using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace BTOptimizer.Tests
{
    /// <summary>
    /// Outils libres venus de GitHub : identifiants winget propres et uniques, rien d'imposé, rien qui
    /// s'injecte dans un jeu, et le bon exécutable ouvert quand un paquet en contient plusieurs.
    /// </summary>
    internal static class OutilsLibresTests
    {
        public static void Tout()
        {
            Banc.Titre("Outils libres (GitHub)");
            string biblio = CatalogueTests.Source("LibsForm.cs") ?? "";
            var deja = new HashSet<string>(Regex.Matches(biblio, "WingetId = \"([^\"]+)\"").Select(m => m.Groups[1].Value),
                StringComparer.OrdinalIgnoreCase);

            foreach (string id in new[] { "shadijhade.Glint", "sxyazi.yazi" })
                Banc.Verifie("explorateur en Rust proposé : " + id, true, OutilsLibres.Tous.Any(o => o.Id == id));

            var vus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (OutilLibre o in OutilsLibres.Tous)
            {
                Banc.Verifie(o.Id + " : identifiant winget bien formé", true, Regex.IsMatch(o.Id ?? "", @"^[\w-]+(\.[\w-]+)+$"));
                Banc.Verifie(o.Id + " : ni doublon ni déjà proposé", true, vus.Add(o.Id) && !deja.Contains(o.Id));
                Banc.Verifie(o.Id + " : utilité et dépôt d'origine donnés", true,
                    (o.Pourquoi ?? "").Length > 20 && (o.Depot ?? "").Split('/').Length == 2);
                // LibsForm retrouve l'exe par le nom affiché dans « Applications installées » : il doit ouvrir le libellé.
                Banc.Verifie(o.Id + " : le libellé commence par le nom affiché", true,
                    (o.Libelle ?? "").StartsWith(o.NomAffiche + " (", StringComparison.Ordinal));
            }

            // Injection dans les jeux (bannissement) ou pilote en mode noyau : jamais proposés.
            foreach (string interdit in new[] { "SpecialK", "Windhawk", "LibreHardwareMonitor", "SystemInformer" })
                Banc.Verifie("jamais proposé : " + interdit, false,
                    OutilsLibres.Tous.Any(o => o.Id.Contains(interdit, StringComparison.OrdinalIgnoreCase)));
            Banc.Verifie("branchés dans Bibliothèques & applis, jamais pré-cochés", true,
                Regex.IsMatch(biblio, @"foreach \(OutilLibre \w+ in OutilsLibres\.Tous\)") && !biblio.Contains("Essential = o."));

            // Le paquet Yazi contient ya.exe (auxiliaire) avant yazi.exe.
            string d = @"C:\p\sxyazi.yazi_x\";
            Banc.Egal("exe : celui qui porte le nom du paquet", d + "yazi.exe",
                OutilsLibres.ChoisirExe("sxyazi.yazi", new[] { d + "ya.exe", d + "yazi.exe" }));
            Banc.Egal("exe : jamais un désinstalleur", d + "outil.exe",
                OutilsLibres.ChoisirExe("X.Y", new[] { d + "uninstall.exe", d + "setup.exe", d + "outil.exe" }));
            Banc.Verifie("exe : aucun candidat → null", true, OutilsLibres.ChoisirExe("X.Y", new[] { d + "unins000.exe" }) == null);
            Banc.Verifie("exe : l'ouverture passe par ce choix", true, biblio.Contains("OutilsLibres.ChoisirExe("));

            // Copilote : une demande en langage courant mène au bon outil, installable d'ici.
            foreach (var c in new[]
            {
                ("je veux un explorateur de fichiers plus rapide", "shadijhade.Glint"),
                ("trouver les fichiers en double", "qarmin.krokiet"),
                ("envoyer un fichier vers mon telephone", "LocalSend.LocalSend"),
                ("desinstaller proprement un logiciel", "Klocman.BulkCrapUninstaller"),
                ("jouer a distance sur ma tele", "MoonlightGameStreamingProject.Moonlight"),
            })
            {
                ToolAdvisor.Rec r = ToolAdvisor.Advise(c.Item1);
                Banc.Egal("Copilote : « " + c.Item1 + " »", c.Item2, r == null ? "(rien)" : r.WingetId ?? "(sans installation)");
            }
        }
    }
}
