using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BTOptimizer
{
    /// <summary>
    /// « Mon année » : l'année de jeu en quelques écrans (PUR). Rien n'est estimé : un chiffre absent du journal fait
    /// disparaître son écran. Calculé sur ce PC, partagé seulement si le joueur enregistre ou copie la carte.
    /// </summary>
    internal static class MonAnnee
    {
        public sealed class Resultat
        {
            public int Annee, Parties, Jeux, JoursJoues, Seances, Records, Mois;   // Mois : 1 à 12
            public long Secondes, JeuSecondes;
            public int PlusLongue;
            public string Jeu, FpsJeu, PlusLongueJeu;
            public double Fps;             // meilleure moyenne d'une partie ; 0 = jamais mesurée
            public DayOfWeek Jour;
        }

        public sealed class Ecran
        {
            public string Titre, Valeur, Detail;
            public long Secondes;          // > 0 : la durée monte de même
            public int Nombre;             // > 0 : le chiffre monte jusqu'à cette valeur, puis « Valeur » s'affiche
            public bool Embleme;           // écran du niveau : son emblème au-dessus
            public bool Carte;             // dernier écran : la carte à garder
        }

        /// <summary>En janvier, l'année qui vient de finir ; sinon l'année en cours.</summary>
        public static int Annee(IEnumerable<JournalJeu.Partie> parties, DateTime maintenant)
        {
            int avant = maintenant.Year - 1;
            return maintenant.Month == 1 && (parties ?? new JournalJeu.Partie[0]).Any(p => p.Debut.Year == avant) ? avant : maintenant.Year;
        }

        public static Resultat Calcule(IEnumerable<JournalJeu.Partie> parties, IEnumerable<Visee.Resultat> seances, int annee)
        {
            var r = new Resultat { Annee = annee };
            var parJeu = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            var parJour = new long[7]; var parMois = new long[13];
            var jours = new HashSet<DateTime>();
            foreach (JournalJeu.Partie p in parties ?? new JournalJeu.Partie[0])
            {
                if (p.Debut.Year != annee || p.Secondes <= 0 || string.IsNullOrEmpty(p.Jeu)) continue;
                long s; parJeu.TryGetValue(p.Jeu, out s); parJeu[p.Jeu] = s + p.Secondes;
                r.Parties++; r.Secondes += p.Secondes; jours.Add(p.Debut.Date);
                parJour[(int)p.Debut.DayOfWeek] += p.Secondes; parMois[p.Debut.Month] += p.Secondes;
                if (p.Secondes > r.PlusLongue) { r.PlusLongue = p.Secondes; r.PlusLongueJeu = p.Jeu; }
                if (p.FpsMoyen > r.Fps) { r.Fps = p.FpsMoyen; r.FpsJeu = p.Jeu; }
            }
            r.Jeux = parJeu.Count; r.JoursJoues = jours.Count;
            foreach (KeyValuePair<string, long> j in parJeu)
                if (j.Value > r.JeuSecondes) { r.Jeu = j.Key; r.JeuSecondes = j.Value; }
            r.Jour = (DayOfWeek)Array.IndexOf(parJour, parJour.Max());
            r.Mois = r.Parties == 0 ? 0 : Array.IndexOf(parMois, parMois.Max());

            List<Visee.Resultat> toutes = (seances ?? new Visee.Resultat[0]).ToList();
            r.Seances = toutes.Count(s => s.Quand.Year == annee && s.Score > 0);
            r.Records = Progression.Records(toutes).Count(s => s.Quand.Year == annee);
            return r;
        }

        private static readonly string[] NomsMois = { "", "janvier", "février", "mars", "avril", "mai", "juin", "juillet", "août",
            "septembre", "octobre", "novembre", "décembre" };

        private static string Duree(long secondes) { return JournalJeu.Duree((int)Math.Min(int.MaxValue, secondes)); }

        public static List<Ecran> Ecrans(Resultat r, int niveau, string rang, int badges)
        {
            var l = new List<Ecran>();
            if (r == null || r.Parties == 0) return l;
            l.Add(new Ecran { Titre = "TON TEMPS DE JEU", Valeur = Duree(r.Secondes), Secondes = r.Secondes, Detail = r.Parties == 1 ? "en une seule partie" : "en " + r.Parties + " parties, sur " + r.JoursJoues + " jours" });
            l.Add(new Ecran { Titre = "TON JEU DE L'ANNÉE", Valeur = r.Jeu, Detail = r.Jeux == 1 ? Duree(r.JeuSecondes) + ", et aucun autre" : Duree(r.JeuSecondes) + ", devant " + (r.Jeux - 1) + (r.Jeux > 2 ? " autres jeux" : " autre jeu") });
            string jour = BilanJeu.NomJour(r.Jour);
            l.Add(new Ecran { Titre = "TON JOUR DE JEU", Valeur = char.ToUpper(jour[0], CultureInfo.InvariantCulture) + jour.Substring(1), Detail = "Ton mois le plus joué : " + NomsMois[r.Mois] });
            l.Add(new Ecran { Titre = "TA PLUS LONGUE PARTIE", Valeur = Duree(r.PlusLongue), Secondes = r.PlusLongue, Detail = "sur " + r.PlusLongueJeu });
            if (r.Fps > 0)
                l.Add(new Ecran { Titre = "TES MEILLEURS FPS", Valeur = r.Fps.ToString("0", CultureInfo.InvariantCulture), Nombre = (int)Math.Round(r.Fps), Detail = "de moyenne sur une partie de " + r.FpsJeu });
            if (r.Seances > 0)
                l.Add(new Ecran { Titre = "TON ENTRAÎNEMENT", Valeur = r.Seances.ToString(CultureInfo.InvariantCulture), Nombre = r.Seances,
                    Detail = r.Records == 0 ? "séances de visée" : r.Records == 1 ? "séances de visée, 1 record battu" : "séances de visée, " + r.Records + " records battus" });
            l.Add(new Ecran { Titre = "TON NIVEAU", Valeur = niveau.ToString(CultureInfo.InvariantCulture), Nombre = niveau, Embleme = true, Detail = badges > 1 ? rang + ", avec " + badges + " badges" : rang });
            l.Add(new Ecran { Titre = "TA CARTE", Valeur = r.Annee.ToString(CultureInfo.InvariantCulture), Detail = "Garde-la ou partage-la : rien ne part sans toi.", Carte = true });
            return l;
        }

        /// <summary>Texte simple à coller.</summary>
        public static string Texte(Resultat r)
        {
            string t = "Mon année de jeu " + r.Annee + " : " + Duree(r.Secondes) + ", " + r.Parties + " parties. Jeu n° 1 : " + r.Jeu + " (" + Duree(r.JeuSecondes) + ").";
            if (r.Fps > 0) t += " Meilleure moyenne : " + r.Fps.ToString("0", CultureInfo.InvariantCulture) + " FPS sur " + r.FpsJeu + ".";
            return t;
        }
    }
}
