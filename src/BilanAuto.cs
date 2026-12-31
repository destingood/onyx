using System;
using System.Globalization;

namespace BTOptimizer
{
    /// <summary>
    /// Bilan du PC fait tout seul une fois par semaine (PUR). Il se tait quand tout va bien : seule une note en nette
    /// baisse, ou un point grave de plus, mérite une notification.
    /// </summary>
    internal static class BilanAuto
    {
        private const int Jours = 7, Chute = 10;
        private const string Date = "yyyy-MM-dd HH:mm";

        public sealed class Releve { public DateTime Quand; public int Note, Graves; }

        public static string Ecrit(Releve r) { return r.Quand.ToString(Date, CultureInfo.InvariantCulture) + "|" + r.Note + "|" + r.Graves; }

        public static Releve Lit(string texte)
        {
            string[] p = (texte ?? "").Trim().Split('|');
            DateTime d; int n, g;
            if (p.Length != 3 || !DateTime.TryParseExact(p[0], Date, CultureInfo.InvariantCulture, DateTimeStyles.None, out d)
                || !int.TryParse(p[1], out n) || !int.TryParse(p[2], out g) || n < 0 || n > 100 || g < 0) return null;
            return new Releve { Quand = d, Note = n, Graves = g };
        }

        public static bool Du(Releve dernier, DateTime maintenant)
        {
            return dernier == null || dernier.Quand > maintenant.AddDays(1) || (maintenant - dernier.Quand).TotalDays >= Jours;
        }

        /// <summary>Texte de la notification ; null s'il n'y a rien à signaler.</summary>
        public static string Alerte(Releve avant, Releve apres)
        {
            if (avant == null || apres == null) return null;
            if (avant.Note - apres.Note >= Chute) return "La note de ton PC est passée de " + avant.Note + " à " + apres.Note + " sur 100. Ouvre Check up pour voir pourquoi.";
            if (apres.Graves > avant.Graves) return "Un nouveau point demande ton attention sur ce PC. Ouvre Check up pour le voir.";
            return null;
        }
    }
}
