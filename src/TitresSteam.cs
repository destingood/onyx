using System;
using System.Collections.Generic;
using System.Text;

namespace BTOptimizer
{
    /// <summary>
    /// Retrouver un jeu parmi les titres renvoyés par Steam. Pur. On compare des mots entiers : deux noms
    /// désignent le même jeu s'ils sont égaux, s'ils ne diffèrent que par l'édition (« Ultimate Edition »,
    /// « Remastered »), ou si l'un est le sous-titre entier de l'autre (« NTE: Neverness to Everness »).
    /// Dans le doute, aucun : une icône générique vaut mieux que la jaquette ou le prix d'un autre jeu.
    /// </summary>
    internal static class TitresSteam
    {
        private static readonly HashSet<string> Edition = new HashSet<string>(StringComparer.Ordinal)
        {
            "the", "edition", "remastered", "remaster", "definitive", "deluxe", "ultimate", "enhanced", "complete", "goty",
            "game", "of", "year", "gold", "standard", "premium", "hd", "directors", "cut", "anniversary", "special",
            "édition", "ultime", "définitive", "complète", "intégrale", "jeu", "de", "l", "lannée", "année", "spéciale",
        };

        public static bool MemeJeu(string demande, string candidat)
        {
            List<string> a = Mots(demande), b = Mots(candidat);
            if (!Designe(a) || !Designe(b)) return false;
            if (string.Concat(a) == string.Concat(b)) return true;
            if (SeuleEditionEnPlus(a, b) || SeuleEditionEnPlus(b, a)) return true;

            int deux = (candidat ?? "").IndexOf(':');
            return deux > 0 && string.Concat(Mots(candidat.Substring(deux + 1))) == string.Concat(a);
        }

        /// <summary>L'AppID du meilleur titre : le nom exact d'abord, sinon le premier qui désigne le même jeu, sinon 0.</summary>
        public static int Choisit(string nom, IEnumerable<KeyValuePair<int, string>> trouves)
        {
            string exact = string.Concat(Mots(nom));
            int proche = 0;
            foreach (KeyValuePair<int, string> t in trouves)
            {
                if (exact.Length > 0 && string.Concat(Mots(t.Value)) == exact) return t.Key;
                if (proche == 0 && MemeJeu(nom, t.Value)) proche = t.Key;
            }
            return proche;
        }

        // « Remastered » ou « The » seuls ne désignent aucun jeu.
        private static bool Designe(List<string> mots)
        {
            foreach (string m in mots) if (!Edition.Contains(m)) return true;
            return false;
        }

        // Le long commence par le court, et tout le reste parle de l'édition.
        private static bool SeuleEditionEnPlus(List<string> court, List<string> l)
        {
            if (court.Count >= l.Count) return false;
            for (int i = 0; i < l.Count; i++)
                if (i < court.Count ? l[i] != court[i] : !Edition.Contains(l[i])) return false;
            return true;
        }

        // Mots en minuscules ; l'apostrophe et les marques ne coupent pas (« Marvel's » = « Marvels »).
        private static List<string> Mots(string s)
        {
            var mots = new List<string>();
            var sb = new StringBuilder();
            foreach (char c in (s ?? "").ToLowerInvariant() + " ")
            {
                if (char.IsLetterOrDigit(c)) sb.Append(c);
                else if (c == '\'' || c == '’' || c == '™' || c == '®') continue;
                else if (sb.Length > 0) { mots.Add(sb.ToString()); sb.Clear(); }
            }
            return mots;
        }
    }
}
