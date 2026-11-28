using System.Collections.Generic;

namespace BTOptimizer.Tests
{
    /// <summary>Extensions de navigateur : liste propre, seules des pages officielles en https sont ouvertes.</summary>
    internal static class ExtensionsNavigateurTests
    {
        public static void Tout()
        {
            Banc.Titre("Extensions de navigateur");
            bool propre = ExtensionsNavigateur.Liste.Length >= 5;
            var noms = new HashSet<string>();
            foreach (var e in ExtensionsNavigateur.Liste)
                if (!ExtensionsNavigateur.UrlSure(e.Url) || string.IsNullOrWhiteSpace(e.Pourquoi) || !noms.Add(e.Nom)) propre = false;
            Banc.Verifie("liste : noms uniques, raison et page https pour chacune", true, propre);
            Banc.Verifie("refusées : http, identifiants, port, chemin local, vide", true,
                !ExtensionsNavigateur.UrlSure("http://7tv.app/") && !ExtensionsNavigateur.UrlSure("https://a:b@7tv.app/")
                && !ExtensionsNavigateur.UrlSure("https://7tv.app:8443/") && !ExtensionsNavigateur.UrlSure(@"C:\Windows\notepad.exe")
                && !ExtensionsNavigateur.UrlSure("") && !ExtensionsNavigateur.UrlSure(null));
        }
    }
}
