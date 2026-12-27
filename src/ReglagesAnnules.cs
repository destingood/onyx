using System;
using System.Collections.Generic;
using System.Globalization;

namespace BTOptimizer
{
    /// <summary>
    /// RÉGLAGES ANNULÉS (logique PURE) : quand prévenir qu'un réglage posé par ONYX n'est plus en place, et que dire.
    /// Une seule notification par annulation : ce qui a été dit est noté, et ne se répète pas chaque jour.
    /// La mise à jour de Windows n'est citée que si sa version a changé depuis le dernier contrôle.
    /// </summary>
    internal static class ReglagesAnnules
    {
        public const int NomsCites = 2;

        /// <summary>Un réglage relu et trouvé absent.</summary>
        public sealed class Constat { public string Id, Nom; public DateTime Applique; public bool Redemarrage; }

        public sealed class Etat
        {
            public DateTime? Jour;
            public string Windows;
            public HashSet<string> Signales = new HashSet<string>(StringComparer.Ordinal);
        }

        public sealed class Avis { public string Texte; public Etat Suite; }

        /// <summary>Un contrôle par jour. Une date dans le futur (horloge reculée) ne bloque pas les suivants.</summary>
        public static bool Du(DateTime? jour, DateTime maintenant) { return !jour.HasValue || jour.Value.Date != maintenant.Date; }

        public static Avis Decide(Etat avant, IList<Constat> constats, DateTime maintenant, DateTime demarrage, string windows)
        {
            avant = avant ?? new Etat();
            var suite = new Etat { Jour = maintenant.Date, Windows = windows };
            var nouveaux = new List<Constat>();
            foreach (Constat c in constats ?? new Constat[0])
            {
                if (c == null || string.IsNullOrEmpty(c.Id)) continue;
                if (avant.Signales.Contains(c.Id)) { suite.Signales.Add(c.Id); continue; }
                // Le journal des réglages ne note que le jour : posé aujourd'hui, ou avant un redémarrage encore à
                // faire, un réglage peut simplement ne pas être visible. Il n'est pas « annulé ».
                if (c.Applique.Date >= maintenant.Date) continue;
                if (c.Redemarrage && c.Applique.Date >= demarrage.Date) continue;
                if (suite.Signales.Add(c.Id)) nouveaux.Add(c);
            }
            bool misAJour = !string.IsNullOrEmpty(avant.Windows) && !string.IsNullOrEmpty(windows) && avant.Windows != windows;
            return new Avis { Suite = suite, Texte = Texte(nouveaux, misAJour) };
        }

        private static string Texte(List<Constat> n, bool misAJour)
        {
            if (n.Count == 0) return null;
            var cites = new List<string>();
            for (int i = 0; i < n.Count && i < NomsCites; i++) cites.Add("« " + n[i].Nom + " »");
            int reste = n.Count - cites.Count;
            string noms = string.Join(reste > 0 ? ", " : " et ", cites) + (reste > 0 ? " et " + reste + (reste > 1 ? " autres" : " autre") : "");
            string fait = n.Count == 1 ? "le réglage " + noms + " n'est plus en place." : n.Count + " réglages ne sont plus en place : " + noms + ".";
            return (misAJour ? "Depuis la mise à jour de Windows, " + fait
                             : char.ToUpperInvariant(fait[0]) + fait.Substring(1) + " Windows ou un autre logiciel a pu " + (n.Count == 1 ? "le" : "les") + " changer.")
                 + " La liste : Outils avancés, « Composants du PC ».";
        }

        // Fichier : jour, version de Windows, puis un identifiant déjà signalé par ligne.
        public static string Ecrit(Etat e)
        {
            var l = new List<string> { e.Jour.HasValue ? e.Jour.Value.ToString("yyyyMMdd", CultureInfo.InvariantCulture) : "", e.Windows ?? "" };
            l.AddRange(e.Signales);
            return string.Join("\n", l);
        }

        public static Etat Lit(string texte)
        {
            var e = new Etat();
            string[] l = (texte ?? "").Split('\n');
            DateTime j;
            // Première ligne illisible = fichier abîmé : on repart de zéro, au pire une notification est répétée.
            if (!DateTime.TryParseExact(l[0].Trim(), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out j)) return e;
            e.Jour = j;
            if (l.Length > 1) e.Windows = l[1].Trim();
            for (int i = 2; i < l.Length; i++) if (l[i].Trim().Length > 0) e.Signales.Add(l[i].Trim());
            return e;
        }
    }
}
