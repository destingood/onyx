using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace BTOptimizer.Tests
{
    /// <summary>Rangement de « Bibliothèques &amp; applis » : chaque élément dans une catégorie, tri, recherche.</summary>
    internal static class RangementApplisTests
    {
        private static RangementApplis.Element E(string id, string nom, bool essentiel = false, bool installe = false, bool conseille = false, string pourquoi = "")
        {
            return new RangementApplis.Element { Id = id, Nom = nom, Pourquoi = pourquoi, Essentiel = essentiel, Installe = installe, Conseille = conseille };
        }

        public static void Tout()
        {
            Banc.Titre("Bibliothèques & applis : rangement");
            string src = CatalogueTests.Source("LibsForm.cs") ?? "";
            var ids = new HashSet<string>(Regex.Matches(src, "WingetId = \"([^\"]+)\"").Select(m => m.Groups[1].Value));
            foreach (OutilLibre o in OutilsLibres.Tous) ids.Add(o.Id);

            Banc.Egal("tout élément a sa catégorie", "", string.Join(", ", ids.Where(i => RangementApplis.De(i) == null)));
            Banc.Egal("aucun identifiant rangé qui n'existe plus", "", string.Join(", ", RangementApplis.Ranges.Where(i => !ids.Contains(i))));
            Banc.Egal("aucune catégorie vide ou interminable (3 à 12)", "", string.Join(", ",
                RangementApplis.Categories.Where(c => { int n = ids.Count(i => RangementApplis.De(i) == c.Nom); return n < 3 || n > 12; }).Select(c => c.Nom)));
            Banc.Verifie("chaque catégorie s'explique", true, RangementApplis.Categories.All(c => c.Aide.Length > 20));
            foreach (Match m in Regex.Matches(src, "Essential = true, WingetId = \"([^\"]+)\""))
                Banc.Egal("indispensable rangé avec les bibliothèques : " + m.Groups[1].Value, RangementApplis.Bibliotheques, RangementApplis.De(m.Groups[1].Value));

            var l = new List<RangementApplis.Element>
            {
                E("Valve.Steam", "Steam", installe: true),
                E("Microsoft.VCRedist.2015+.x64", "Visual C++ 64", essentiel: true, installe: true),
                E("Microsoft.VCRedist.2015+.x86", "Visual C++ 32", essentiel: true),
                E("GOG.Galaxy", "GOG Galaxy", pourquoi: "Bibliothèque unifiée"),
                E("EpicGames.EpicGamesLauncher", "Epic Games", conseille: true),
            };
            Func<string, string, string> r = (vue, q) => string.Join(",", RangementApplis.Range(l, vue, q));
            Banc.Egal("bibliothèques : la manquante d'abord", "2,1", r(RangementApplis.Bibliotheques, ""));
            Banc.Egal("lanceurs : ordre alphabétique", "4,3,0", r(RangementApplis.Lanceurs, null));
            Banc.Egal("tout : catégorie par catégorie", "2,1,4,3,0", r(RangementApplis.Tout, ""));
            Banc.Egal("installés", "1,0", r(RangementApplis.Installes, ""));
            Banc.Egal("conseillés", "4", r(RangementApplis.Conseilles, ""));
            Banc.Egal("recherche : sans accent ni casse, dans l'utilité aussi", "3", r(RangementApplis.Tout, " BIBLIOTHEQUE unif "));
            Banc.Egal("recherche : tous les mots exigés", "", r(RangementApplis.Tout, "steam gog"));
            Banc.Egal("recherche : le nom de la catégorie compte", "4,3,0", r(RangementApplis.Tout, "lanceurs"));
        }
    }
}
