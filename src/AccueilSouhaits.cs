using System;
using System.Collections.Generic;
using System.Globalization;

namespace BTOptimizer
{
    /// <summary>
    /// Encart « Mes jeux suivis » de l'accueil (logique PURE) : jeux suivis (liste de souhaits importée
    /// ou ajoutés à la main) gratuits, en promo ou à paraître. Source : le dernier contrôle de la veille
    /// (fiches Steam, offres gratuites Epic et GamerPower) ; avant le premier contrôle, l'état gardé sur
    /// le disque (dernière remise connue, jeu attendu). Aucun appel réseau ici.
    /// </summary>
    internal static class AccueilSouhaits
    {
        public const int Gratuit = 0, Promo = 1, AParaitre = 2;

        public sealed class Ligne { public int AppId, Rang, Remise; public string Nom, Etat, Url; }

        public static List<Ligne> Lignes(List<JeuSuivi> suivis, List<Offre> fiches, List<Offre> gratuits, int max)
        {
            var res = new List<Ligne>();
            if (suivis == null || max <= 0) return res;
            foreach (JeuSuivi j in suivis)
            {
                if (j == null || j.AppId <= 0) continue;
                Offre f = fiches == null ? null : fiches.Find(x => x != null && x.SteamAppId == j.AppId);
                string nom = f != null && !string.IsNullOrWhiteSpace(f.Nom) ? f.Nom.Trim() : (j.Nom ?? "").Trim();
                if (nom.Length == 0) continue;
                Ligne l = null;
                Offre g = OffreGratuite(nom, gratuits);
                if (g != null)
                    l = new Ligne { Rang = Gratuit, Etat = "Gratuit" + (g.Plateformes != null && g.Plateformes.Length > 0 ? " sur " + g.Plateformes[0] : "")
                        + (g.Fin.HasValue ? " jusqu'au " + g.Fin.Value.ToLocalTime().ToString("dd/MM", CultureInfo.InvariantCulture) : ""), Url = g.Url, Remise = 100 };
                else if (f != null && f.Remise > 0 && f.PrixCts == 0)
                    l = new Ligne { Rang = Gratuit, Etat = "Gratuit sur Steam", Url = f.Url, Remise = 100 };
                else if (f != null && f.Remise > 0 && f.PrixCts > 0)
                    l = new Ligne { Rang = Promo, Remise = f.Remise, Url = f.Url,
                        Etat = "−" + f.Remise.ToString(CultureInfo.InvariantCulture) + " % : " + Offres.Prix(f.PrixCts) + " sur Steam" };
                else if (f == null && j.RemiseNotifiee > 0)
                    l = new Ligne { Rang = Promo, Remise = j.RemiseNotifiee, Etat = "−" + j.RemiseNotifiee.ToString(CultureInfo.InvariantCulture) + " % sur Steam (dernier contrôle)" };
                else if (f != null ? f.AVenir : j.Attendu)
                    l = new Ligne { Rang = AParaitre, Etat = "À paraître", Url = f != null ? f.Url : null };
                if (l == null) continue;
                l.AppId = j.AppId; l.Nom = nom;
                if (string.IsNullOrEmpty(l.Url)) l.Url = "https://store.steampowered.com/app/" + j.AppId.ToString(CultureInfo.InvariantCulture);
                res.Add(l);
            }
            // Gratuits d'abord, puis la plus forte remise, puis les sorties attendues ; l'ordre des suivis départage.
            var ordre = new List<KeyValuePair<int, Ligne>>();
            for (int i = 0; i < res.Count; i++) ordre.Add(new KeyValuePair<int, Ligne>(i, res[i]));
            ordre.Sort((a, b) =>
            {
                int c = a.Value.Rang.CompareTo(b.Value.Rang);
                if (c == 0) c = b.Value.Remise.CompareTo(a.Value.Remise);
                return c != 0 ? c : a.Key.CompareTo(b.Key);
            });
            res.Clear();
            foreach (var kv in ordre) { if (res.Count >= max) break; res.Add(kv.Value); }
            return res;
        }

        /// <summary>« 2 gratuits, 3 en promo, 1 à paraître » sur toutes les lignes (pas seulement celles affichées).</summary>
        public static string Resume(List<Ligne> toutes)
        {
            if (toutes == null || toutes.Count == 0) return "";
            int g = 0, p = 0, a = 0;
            foreach (Ligne l in toutes) { if (l.Rang == Gratuit) g++; else if (l.Rang == Promo) p++; else a++; }
            var morceaux = new List<string>();
            if (g > 0) morceaux.Add(g + (g > 1 ? " gratuits" : " gratuit"));
            if (p > 0) morceaux.Add(p + " en promo");
            if (a > 0) morceaux.Add(a + " à paraître");
            return string.Join(", ", morceaux);
        }

        private static Offre OffreGratuite(string nom, List<Offre> gratuits)
        {
            if (gratuits == null) return null;
            string n = Offres.NomNormalise(nom);
            if (n.Length == 0) return null;
            foreach (Offre g in gratuits)
                if (g != null && g.PrixCts == 0 && Offres.NomNormalise(g.Nom) == n) return g;
            return null;
        }
    }
}
