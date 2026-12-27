using System;
using System.Collections.Generic;
using System.Linq;

namespace BTOptimizer
{
    /// <summary>
    /// DPI réel de la souris : pas comptés sur une distance mesurée à la règle. PUR (l'écran est dans DpiReelForm.cs).
    /// Une sensibilité convertie avec un mauvais DPI est fausse d'autant.
    /// </summary>
    internal static class DpiReel
    {
        public const double CmMini = 5;             // en dessous, l'erreur de la règle dépasse 4 %
        public const double PrecisionRegle = 0.03;  // 3 mm sur 10 cm : on ne conclut rien de plus fin
        public const int Essais = 3;
        private const double DispersionMaxi = 0.05;

        /// <summary>Pas de souris par pouce ; 0 si la mesure ne vaut rien.</summary>
        public static double Calcule(long dx, long dy, double cm)
        {
            if (!(cm >= CmMini)) return 0;
            // Longueur du trajet, pas sa seule partie horizontale : la souris est rarement tenue bien droite.
            double dpi = Math.Sqrt((double)dx * dx + (double)dy * dy) * 2.54 / cm;
            return dpi >= 100 && dpi <= 60000 ? dpi : 0;
        }

        public static double Mediane(IEnumerable<double> mesures)
        {
            List<double> t = mesures.OrderBy(x => x).ToList();
            return t.Count == 0 ? 0 : (t[(t.Count - 1) / 2] + t[t.Count / 2]) / 2;
        }

        /// <summary>Arrondi à la dizaine : une règle ne donne pas mieux.</summary>
        public static int Arrondi(double dpi) { return (int)Math.Round(dpi / 10) * 10; }

        public static string Verdict(double annonce, ICollection<double> mesures)
        {
            if (mesures.Count == 0)
                return "Pose la souris contre un repère, appuie sur Espace, glisse-la en ligne droite jusqu'à l'autre repère, puis appuie encore sur Espace.";
            double m = Mediane(mesures);
            int dpi = Arrondi(m);
            if (mesures.Count < Essais) return "Environ " + dpi + " DPI. Recommence : trois mesures proches valent mieux qu'une.";
            if ((mesures.Max() - mesures.Min()) / m > DispersionMaxi)
                return "Tes mesures varient trop pour conclure. Glisse lentement, sans soulever la souris, et recommence.";
            if (annonce <= 0) return "Ta souris est à environ " + dpi + " DPI.";
            double rapport = m / annonce;
            if (Math.Abs(rapport - 1) <= PrecisionRegle) return "Ta souris est bien à " + annonce.ToString("0") + " DPI, à la précision de la règle.";
            string ecart = "Ta souris est à environ " + dpi + " DPI au lieu de " + annonce.ToString("0") + ". ";
            return ecart + (rapport > 1.2 || rapport < 0.8
                ? "Un autre palier est sans doute actif : regarde le bouton DPI ou le logiciel de la souris."
                : "Utilise cette valeur pour convertir ta sensibilité.");
        }
    }
}
