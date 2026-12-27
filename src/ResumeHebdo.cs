using System;
using System.Globalization;

namespace BTOptimizer
{
    /// <summary>
    /// RÉSUMÉ HEBDOMADAIRE (logique PURE) : tous les sept jours, une notification avec le temps de jeu et l'état des
    /// réglages. Tout vient des journaux du PC. Une semaine sans partie ne donne aucune notification.
    /// </summary>
    internal static class ResumeHebdo
    {
        public const int Jours = 7;
        public enum Geste { Rien, Dater, Resumer }

        /// <summary>Le premier passage ne fait que dater : un nouveau venu n'a pas encore de semaine à résumer.</summary>
        public static Geste Decide(DateTime? dernier, DateTime maintenant)
        {
            if (!dernier.HasValue || dernier.Value > maintenant) return Geste.Dater;
            return (maintenant - dernier.Value).TotalDays >= Jours ? Geste.Resumer : Geste.Rien;
        }

        /// <param name="annules">Réglages relus et trouvés absents.</param>
        /// <param name="suivis">Réglages posés par ONYX. Certains ne savent pas se relire : on ne dit donc jamais « tous en place ».</param>
        public static string Texte(BilanJeu.Resultat r, int annules, int suivis)
        {
            if (r == null || r.Parties == 0) return null;
            string t = JournalJeu.Duree(r.Secondes) + " de jeu en " + r.Parties + (r.Parties > 1 ? " parties" : " partie");
            if (r.Jeux.Count > 0) t += r.Jeux.Count > 1 ? ", surtout " + r.Jeux[0].Jeu : " sur " + r.Jeux[0].Jeu;
            string ecart = BilanJeu.Ecart(r);
            t += (ecart != null ? " (" + ecart + ")" : "") + ".";
            if (annules > 0) t += " " + annules + (annules > 1 ? " réglages ne sont plus actifs." : " réglage n'est plus actif.");
            else if (suivis > 0) t += " " + suivis + (suivis > 1 ? " réglages suivis" : " réglage suivi") + ", aucune annulation constatée.";
            return t;
        }

        public static string Ecrit(DateTime d) { return d.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture); }

        public static DateTime? Lit(string texte)
        {
            DateTime d;
            return DateTime.TryParseExact((texte ?? "").Trim(), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? (DateTime?)d : null;
        }
    }
}
