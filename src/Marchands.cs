using System;

namespace BTOptimizer
{
    /// <summary>
    /// Qui vend la clé (logique PURE). Officielle : la boutique de la plateforme ou de l'éditeur. Agréée : un revendeur fourni par
    /// les éditeurs (classement « authorized » / « official » de gamegeeker.com, winorbin.app, vgsources.com et gamesalestracker.tech,
    /// relevés le 01/01/2027). Une source absente d'ici n'est pas qualifiée : ONYX n'affirme rien.
    /// Les sites de clés non agréés (OffresSources.Revendeurs) ne sont jamais mêlés aux offres, seulement proposés en lien à part.
    /// </summary>
    internal static class Marchands
    {
        public const string Officielle = "officielle", Agreee = "agreee";

        private static readonly string[] Officielles = { "steam", "gog", "nintendo", "epic", "ubisoft", "itch" };
        private static readonly string[] Agreees = { "fanatical", "gmg", "gamesplanet", "gamersgate", "indiegala", "gamebillet", "wingamestore", "dreamgame" };

        /// <summary>Type de la boutique ; null si elle n'est pas classée.</summary>
        public static string Type(string source)
        {
            if (Array.IndexOf(Officielles, source) >= 0) return Officielle;
            return Array.IndexOf(Agreees, source) >= 0 ? Agreee : null;
        }
    }
}
