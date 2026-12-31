using System;

namespace BTOptimizer
{
    /// <summary>
    /// Vocabulaire du mouvement dans ONYX : une durée par usage, jamais un nombre écrit dans un écran (vérifié par MouvementTests).
    /// Un mouvement répond à un geste ou montre un changement ; il ne décore pas. Seuls l'accueil et « Mon année » ont une
    /// mise en scène (Compteur, Fete) : jouée une fois, jamais en boucle, et rien n'attend sa fin.
    /// </summary>
    internal static class Mouvement
    {
        /// <summary>Survol et appui, en millisecondes.</summary>
        public const int Survol = 140;
        /// <summary>Fenêtre, notification ou message qui arrive.</summary>
        public const int Apparait = 170;
        /// <summary>Ce qui part : plus court, l'œil est déjà ailleurs.</summary>
        public const int Disparait = 130;
        /// <summary>Un chiffre ou une couleur qui passe d'un relevé au suivant.</summary>
        public const int Valeur = 450;
        /// <summary>Un objet entier qui change de place.</summary>
        public const int Camera = 560;
        /// <summary>Les cartes de l'accueil qui se posent, à la première ouverture.</summary>
        public const int Entree = 600;
        /// <summary>Une barre d'XP ou un grand chiffre qu'on regarde monter.</summary>
        public const int Compteur = 900;
        /// <summary>Passage de niveau.</summary>
        public const int Fete = 1400;

        /// <summary>Vrai s'il faut animer. effets : effets visuels de Windows ; animations : « Effets d'animation » (Accessibilité).</summary>
        public static bool Actif(bool choix, bool effets, bool animations, bool enJeu)
        {
            return choix && effets && animations && !enJeu;
        }

        /// <summary>Valeur entière à la part p (0..1) du trajet. Départ et arrivée exacts, jamais au-delà.</summary>
        public static int Entre(int de, int vers, float p)
        {
            return p <= 0f ? de : p >= 1f ? vers : (int)Math.Round(de + (vers - de) * p);
        }

        // Un écran à 500 Hz rafraîchit toutes les 2 ms : au-delà de 144 images par seconde, dessiner plus ne se voit pas et se paie.
        private const double EcartMinimal = 6.5;

        /// <summary>Vrai si assez de temps a passé depuis la dernière image dessinée.</summary>
        public static bool ImageDue(double depuisMs) { return depuisMs >= EcartMinimal; }
    }

    /// <summary>Fonctions d'accélération (entrée 0..1 → sortie 0..1).</summary>
    internal static class Ease
    {
        public static float Linear(float t) { return t; }
        public static float OutCubic(float t) { float u = 1f - t; return 1f - u * u * u; }
        public static float InOutCubic(float t) { return t < 0.5f ? 4f * t * t * t : 1f - (float)Math.Pow(-2f * t + 2f, 3) / 2f; }
    }
}
