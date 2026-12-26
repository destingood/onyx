using System;

namespace BTOptimizer
{
    /// <summary>
    /// ORDRE DE LA BIBLIOTHÈQUE (logique PURE) : les favoris ★ toujours en tête, puis soit l'ordre
    /// alphabétique, soit « joués récemment » (dernière partie lue dans le journal de jeu, du plus
    /// récent au plus ancien ; un jeu jamais vu au journal passe à la fin). Le nom départage.
    /// </summary>
    internal static class TriJeux
    {
        public struct Entree { public bool Favori; public DateTime? Derniere; public string Nom; }

        /// <summary>Ordres proposés par le bouton « Trier » de Mes jeux.</summary>
        public enum Ordre { Alphabet, Recents, Espace }

        public static readonly string[] Libelles = { "A à Z", "Joués récemment", "Place occupée" };

        /// <summary>Texte du bouton : l'ordre en cours se lit sans ouvrir le menu.</summary>
        public static string Bouton(Ordre o)
        {
            string l = Libelles[(int)o];
            return "Trier : " + (o == Ordre.Alphabet ? l : char.ToLowerInvariant(l[0]) + l.Substring(1));
        }

        public static int Compare(Entree a, Entree b, bool recents)
        {
            if (a.Favori != b.Favori) return a.Favori ? -1 : 1;
            if (recents)
            {
                if (a.Derniere.HasValue != b.Derniere.HasValue) return a.Derniere.HasValue ? -1 : 1;
                if (a.Derniere.HasValue && a.Derniere.Value != b.Derniere.Value) return b.Derniere.Value.CompareTo(a.Derniere.Value);
            }
            return StringComparer.CurrentCultureIgnoreCase.Compare(a.Nom ?? "", b.Nom ?? "");
        }
    }
}
