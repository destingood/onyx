using System;
using System.Linq;

namespace BTOptimizer.Tests
{
    /// <summary>Convertisseur de sensibilité : même distance de souris pour un tour complet d'un jeu à l'autre.</summary>
    internal static class SensibiliteTests
    {
        private static void Egal(string quoi, object attendu, object obtenu)
        {
            System.Func<object, string> t = x => System.Convert.ToString(x, System.Globalization.CultureInfo.InvariantCulture);
            Banc.Egal(quoi, t(attendu), t(obtenu));
        }

        public static void Tout()
        {
            Banc.Titre("Sensibilité de visée");
            Sensibilite.Jeu cs = Sensibilite.Trouve("Counter-Strike 2"), valo = Sensibilite.Trouve("Valorant"), fn = Sensibilite.Trouve("Fortnite");
            // Valeurs publiées par geargeeksgaming.com : CS2 à 2,5 et 800 DPI = 20,782 cm, soit 0,7857 dans Valorant.
            Egal("cm/360 publié", 20.782, Math.Round(Sensibilite.CmParTour(cs, 2.5, 800), 3));
            Egal("CS2 vers Valorant", 0.7857, Math.Round(Sensibilite.Convertit(cs, 2.5, 800, valo, 800), 4));
            // Publié par mousetester.io : Valorant à 0,3 = 3,780 % dans Fortnite.
            Egal("Valorant vers Fortnite", 3.78, Math.Round(Sensibilite.Convertit(valo, 0.3, 800, fn, 800), 2));
            Egal("deux fois plus de DPI : deux fois moins de sensibilité", 1.25, Math.Round(Sensibilite.Convertit(cs, 2.5, 800, cs, 1600), 6));
            Egal("depuis une distance choisie", 2.5, Math.Round(Sensibilite.DepuisCm(cs, 20.782, 800), 2));
            Egal("aller-retour", 0.3, Math.Round(Sensibilite.Convertit(fn, Sensibilite.Convertit(valo, 0.3, 800, fn, 400), 400, valo, 800), 6));

            Egal("saisie avec une virgule", 0.35, Sensibilite.Lit("0,35"));
            Egal("saisie avec un point", 0.35, Sensibilite.Lit(" 0.35 "));
            Egal("saisie illisible : zéro, donc rien à convertir", 0.0, Sensibilite.Lit("abc"));
            Egal("saisie négative refusée", 0.0, Sensibilite.Lit("-2"));
            Egal("infini refusé", 0.0, Sensibilite.Lit("1e999"));
            Egal("sensibilité nulle : pas de division par zéro", 0.0, Sensibilite.CmParTour(cs, 0, 800));
            Egal("DPI nul : pas de division par zéro", 0.0, Sensibilite.Convertit(cs, 2, 800, valo, 0));

            Egal("autre jeu : tour deux fois trop long, sensibilité doublée", 6.0, Sensibilite.AutreJeu(3, 60, 30, 800, 800));
            Egal("autre jeu : le nouveau DPI est compté", 3.0, Sensibilite.AutreJeu(3, 60, 30, 800, 1600));
            Egal("autre jeu : même résultat que par le coefficient connu", Math.Round(Sensibilite.Convertit(cs, 2.5, 800, valo, 1600), 6),
                Math.Round(Sensibilite.AutreJeu(0.3, Sensibilite.CmParTour(valo, 0.3, 800), Sensibilite.CmParTour(cs, 2.5, 800), 800, 1600), 6));
            Egal("autre jeu : rien de mesuré, rien à dire", 0.0, Sensibilite.AutreJeu(3, 0, 30, 800, 800));
            // hypestkey.com : CS2 à 1 = 3,3333 dans Destiny 2.
            Egal("CS2 vers Destiny 2", 3.3333, Math.Round(Sensibilite.Convertit(cs, 1, 800, Sensibilite.Trouve("Destiny 2"), 800), 4));

            Egal("noms uniques", Sensibilite.Jeux.Length, Sensibilite.Jeux.Select(j => j.Nom).Distinct().Count());
            Banc.Verifie("chaque coefficient est positif", true, Sensibilite.Jeux.All(j => j.Degres > 0));
            // kovaaks.com : Overwatch à 5,33 = 0,799 dans Deadlock et 2,01 dans Marvel Rivals ; findmymouse.com : Tarkov × 7,143 = Marvel Rivals.
            Sensibilite.Jeu ow = Sensibilite.Trouve("Overwatch 2"), rivals = Sensibilite.Trouve("Marvel Rivals"), tarkov = Sensibilite.Trouve("Escape from Tarkov");
            Egal("Overwatch vers Deadlock", 0.8, Math.Round(Sensibilite.Convertit(ow, 5.33, 800, Sensibilite.Trouve("Deadlock"), 800), 2));
            Egal("Overwatch vers Marvel Rivals", 2.01, Math.Round(Sensibilite.Convertit(ow, 5.33, 800, rivals, 800), 2));
            Egal("Tarkov vers Marvel Rivals", 7.143, Math.Round(Sensibilite.Convertit(tarkov, 1, 800, rivals, 800), 3));
            // senscalc.org : CS2 à 1 = 22 dans The Finals.
            Egal("CS2 vers The Finals", 22.0, Math.Round(Sensibilite.Convertit(cs, 1, 800, Sensibilite.Trouve("The Finals"), 800), 2));
            // rustfront.com : 0,0015 × champ de vision, soit 0,1125 à 75 et 0,135 à 90.
            Sensibilite.Jeu r75 = Sensibilite.Trouve("Rust (FOV 75)"), r90 = Sensibilite.Trouve("Rust (FOV 90)");
            Egal("Rust : un champ de vision plus large tourne 20 % plus vite", "0.1125 0.135 1.2",
                string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0} {1} {2}", r75.Degres, r90.Degres, Math.Round(Sensibilite.Convertit(r90, 1, 800, r75, 800), 6)));
            // Les convertisseurs publics se contredisent sur ces jeux : ne pas les ajouter sans mesure.
            Banc.Verifie("aucun jeu au coefficient contesté", false,
                new[] { "PUBG", "Battlefield 6", "FragPunk", "Splitgate 2", "Delta Force", "ARC Raiders", "Halo Infinite", "Roblox" }.Any(n => Sensibilite.Trouve(n) != null));
        }
    }
}
