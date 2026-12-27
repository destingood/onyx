using System;
using System.Collections.Generic;
using System.Linq;

namespace BTOptimizer
{
    /// <summary>Encart « Ma dernière partie » de l'accueil : ce qui a été mesuré, comparé aux parties d'avant sur le même jeu. PUR.</summary>
    internal static class AccueilJeu
    {
        public sealed class Carte
        {
            public string Jeu, Quand, Bilan, Comparaison;
            /// <summary>-1 = plus bas que d'habitude, 1 = plus haut, 0 = pareil ou pas de comparaison.</summary>
            public int Sens;
        }

        /// <summary>D'une partie à l'autre, carte et mode de jeu font déjà bouger la moyenne : sous 10 %, pas de verdict.</summary>
        private const double Ecart = 0.10;

        /// <summary>Null si aucune partie n'est enregistrée.</summary>
        public static Carte De(List<JournalJeu.Partie> parties, DateTime maintenant)
        {
            JournalJeu.Partie p = JournalJeu.Dernieres(parties, 1).FirstOrDefault();
            if (p == null) return null;
            int jours = (int)(maintenant.Date - p.Debut.AddSeconds(p.Secondes).Date).TotalDays;
            var c = new Carte { Jeu = p.Jeu, Bilan = JournalJeu.Bilan(p), Quand = jours <= 0 ? "Aujourd'hui" : jours == 1 ? "Hier" : "Il y a " + jours + " jours" };
            if (p.FpsMoyen <= 0) { c.Comparaison = "FPS non mesurés pendant cette partie."; return c; }

            List<double> avant = JournalJeu.PointsFps(parties.Where(x => x != p && string.Equals(x.Jeu, p.Jeu, StringComparison.OrdinalIgnoreCase)).ToList(), 5)
                .Select(x => x.FpsMoyen).OrderBy(x => x).ToList();
            if (avant.Count < 3) { c.Comparaison = avant.Count == 2 ? "Encore une partie mesurée pour connaître tes FPS habituels sur ce jeu."
                : "Encore " + (3 - avant.Count) + " parties mesurées pour connaître tes FPS habituels sur ce jeu."; return c; }

            double habitude = (avant[(avant.Count - 1) / 2] + avant[avant.Count / 2]) / 2, ecart = p.FpsMoyen / habitude - 1;
            int h = (int)Math.Floor(habitude), n = avant.Count, pour = (int)Math.Round(Math.Abs(ecart) * 100);
            // Trois phrases entières et non des morceaux : chacune a sa traduction.
            if (Math.Abs(ecart) < Ecart) { c.Comparaison = "Comme d'habitude (" + h + " FPS sur tes " + n + " parties d'avant)."; return c; }
            c.Sens = ecart < 0 ? -1 : 1;
            if (ecart < 0) c.Comparaison = pour + " % plus bas que d'habitude (" + h + " FPS sur tes " + n + " parties d'avant).";
            else c.Comparaison = pour + " % plus haut que d'habitude (" + h + " FPS sur tes " + n + " parties d'avant).";
            return c;
        }
    }
}
