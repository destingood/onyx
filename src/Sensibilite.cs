using System;
using System.Globalization;

namespace BTOptimizer
{
    /// <summary>
    /// Conversion de la sensibilité de visée entre jeux. PUR.
    ///
    /// Un jeu tourne la vue de « coefficient × sensibilité » degrés par pas de souris. À distance de souris égale pour
    /// un tour complet (cm/360), le geste appris dans un jeu vaut dans l'autre.
    ///
    /// Coefficients recoupés le 27/12/2026 sur mousetester.io/sensitivity-converter, geargeeksgaming.com/tools/
    /// sensitivity-converter, senslab.pro/sensitivity et kovaaks.com. Seuls les jeux où les sources concordent sont là :
    /// FragPunk, Splitgate 2, Delta Force ou Halo Infinite ont des valeurs qui se contredisent, PUBG et Battlefield ne sont pas linéaires.
    /// Marvel Rivals (kovaaks.com, keymap.io, senscalc.org, findmymouse.com), Deadlock (kovaaks.com, senslab.pro, keymap.io,
    /// senscalc.org), Escape from Tarkov (keymap.io, senscalc.org, findmymouse.com), The Finals (keymap.io, senscalc.org).
    /// Rust : 0,0015 × champ de vision (rustfront.com, lu dans le jeu) ; les autres sites donnent la valeur à 75 sans le dire.
    /// Destiny 2, DOOM Eternal et les jeux Source ou Quake : geargeeksgaming.com/data/game-sensitivity-constants, keymap.io,
    /// hypestkey.com et winrogames.com, au moins deux d'accord pour chacun. Tout autre jeu passe par AutreJeu, qui se mesure.
    /// </summary>
    internal static class Sensibilite
    {
        public sealed class Jeu
        {
            public string Nom;
            public double Degres;     // degrés par pas de souris, à la sensibilité 1
            public int Decimales;     // précision que le jeu accepte à la saisie
        }

        public static readonly Jeu[] Jeux =
        {
            new Jeu { Nom = "Counter-Strike 2", Degres = 0.022, Decimales = 2 },
            new Jeu { Nom = "Valorant", Degres = 0.07, Decimales = 3 },
            new Jeu { Nom = "Fortnite", Degres = 0.005555, Decimales = 1 },
            new Jeu { Nom = "Apex Legends", Degres = 0.022, Decimales = 2 },
            new Jeu { Nom = "Call of Duty", Degres = 0.0066, Decimales = 2 },
            new Jeu { Nom = "Overwatch 2", Degres = 0.0066, Decimales = 2 },
            new Jeu { Nom = "Rainbow Six Siege", Degres = 0.00572958, Decimales = 0 },
            new Jeu { Nom = "Marvel Rivals", Degres = 0.0175, Decimales = 2 },
            new Jeu { Nom = "The Finals", Degres = 0.001, Decimales = 1 },
            new Jeu { Nom = "Deadlock", Degres = 0.044, Decimales = 2 },
            new Jeu { Nom = "Escape from Tarkov", Degres = 0.125, Decimales = 2 },
            new Jeu { Nom = "Rust (FOV 75)", Degres = 0.1125, Decimales = 2 },
            new Jeu { Nom = "Rust (FOV 90)", Degres = 0.135, Decimales = 2 },
            new Jeu { Nom = "Destiny 2", Degres = 0.0066, Decimales = 0 },
            new Jeu { Nom = "Titanfall 2", Degres = 0.022, Decimales = 2 },
            new Jeu { Nom = "DOOM Eternal", Degres = 0.022, Decimales = 2 },
            new Jeu { Nom = "Quake Champions", Degres = 0.022, Decimales = 2 },
            new Jeu { Nom = "Team Fortress 2", Degres = 0.022, Decimales = 2 },
            new Jeu { Nom = "Left 4 Dead 2", Degres = 0.022, Decimales = 2 },
            new Jeu { Nom = "Garry's Mod", Degres = 0.022, Decimales = 2 },
        };

        private const double CmParPouce = 2.54;

        public static Jeu Trouve(string nom)
        {
            return Array.Find(Jeux, j => string.Equals(j.Nom, nom, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Centimètres de souris pour un tour complet ; 0 si une valeur manque.</summary>
        public static double CmParTour(Jeu jeu, double sens, double dpi)
        {
            if (jeu == null || !(sens > 0) || !(dpi > 0)) return 0;
            return 360 / (jeu.Degres * sens) / dpi * CmParPouce;
        }

        /// <summary>Sensibilité qui donne cette distance ; 0 si une valeur manque.</summary>
        public static double DepuisCm(Jeu jeu, double cm, double dpi)
        {
            if (jeu == null || !(cm > 0) || !(dpi > 0)) return 0;
            return 360 * CmParPouce / (jeu.Degres * dpi * cm);
        }

        public static double Convertit(Jeu de, double sens, double dpiDe, Jeu vers, double dpiVers)
        {
            return DepuisCm(vers, CmParTour(de, sens, dpiDe), dpiVers);
        }

        /// <summary>
        /// Sensibilité à mettre dans un jeu sans coefficient connu, d'après le tour complet que le joueur y a mesuré à la règle
        /// avec la souris au DPI actuel. Vaut pour un réglage proportionnel ; 0 si une valeur manque.
        /// </summary>
        public static double AutreJeu(double sens, double cmMesure, double cmVoulu, double dpi, double dpiVers)
        {
            if (!(sens > 0) || !(cmMesure > 0) || !(cmVoulu > 0) || !(dpi > 0) || !(dpiVers > 0)) return 0;
            return sens * cmMesure / cmVoulu * dpi / dpiVers;
        }

        /// <summary>Nombre saisi, virgule ou point ; 0 s'il est illisible ou hors du raisonnable.</summary>
        public static double Lit(string texte)
        {
            double v;
            if (!double.TryParse((texte ?? "").Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out v)) return 0;
            return v > 0 && v < 100000 ? v : 0;
        }
    }
}
