using System;
using System.Collections.Generic;

namespace BTOptimizer
{
    /// <summary>
    /// Extensions de navigateur utiles aux joueurs (logique PURE ; fenêtre : ExtensionsNavigateurForm, dans LibsForm.cs). ONYX n'installe rien :
    /// il ouvre la page officielle de l'extension, qui renvoie vers le magasin de chaque navigateur.
    /// Pages vérifiées le 28/11/2026.
    /// </summary>
    internal static class ExtensionsNavigateur
    {
        public sealed class Extension { public string Nom, Pourquoi, Url; }

        public static readonly Extension[] Liste =
        {
            new Extension { Nom = "Augmented Steam", Url = "https://augmentedsteam.com/",
                Pourquoi = "Steam : historique des prix et prix ailleurs (IsThereAnyDeal), infos en plus sur les fiches" },
            new Extension { Nom = "SteamDB", Url = "https://steamdb.info/extension/",
                Pourquoi = "Steam : prix le plus bas dans chaque devise, statistiques des jeux ; code ouvert" },
            new Extension { Nom = "FrankerFaceZ", Url = "https://www.frankerfacez.com/",
                Pourquoi = "Twitch : émoticônes, réglages du chat et outils de modération" },
            new Extension { Nom = "BetterTTV", Url = "https://betterttv.com/",
                Pourquoi = "Twitch et YouTube : émoticônes BetterTTV, 7TV et FrankerFaceZ, fonctions en plus" },
            new Extension { Nom = "7TV", Url = "https://7tv.app/",
                Pourquoi = "Twitch, Kick et YouTube : émoticônes 7TV (animées, larges)" },
        };

        /// <summary>Seules des adresses https sans identifiants ni port sont ouvertes.</summary>
        public static bool UrlSure(string url)
        {
            Uri u;
            return Uri.TryCreate(url, UriKind.Absolute, out u) && u.Scheme == Uri.UriSchemeHttps
                && string.IsNullOrEmpty(u.UserInfo) && u.IsDefaultPort;
        }
    }
}
