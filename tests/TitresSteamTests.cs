using System.Collections.Generic;

namespace BTOptimizer.Tests
{
    /// <summary>
    /// <see cref="TitresSteam"/> : retrouver un jeu sur Steam par son nom sans prendre un autre jeu de la série.
    /// Cas réels du 26/12/2026 : « Minecraft » recevait la jaquette de Minecraft Dungeons, « Grand Theft Auto VI »
    /// celle de Vice City, parce que les noms étaient comparés lettres collées.
    /// </summary>
    internal static class TitresSteamTests
    {
        public static void Tout()
        {
            Banc.Titre("Titres Steam : le bon jeu ou rien");
            Banc.Verifie("Minecraft n'est pas Minecraft Dungeons", false, TitresSteam.MemeJeu("Minecraft", "Minecraft Dungeons"));
            Banc.Verifie("GTA VI n'est pas GTA Vice City", false,
                TitresSteam.MemeJeu("Grand Theft Auto VI", "Grand Theft Auto: Vice City – The Definitive Edition"));
            Banc.Verifie("Minecraft Dungeons II n'est pas le premier", false, TitresSteam.MemeJeu("Minecraft Dungeons II", "Minecraft Dungeons"));
            Banc.Verifie("Portal n'est pas Portal 2", false, TitresSteam.MemeJeu("Portal", "Portal 2"));
            Banc.Verifie("Call of Duty n'est pas Black Ops", false, TitresSteam.MemeJeu("Call of Duty", "Call of Duty: Black Ops"));
            Banc.Verifie("une démo n'est pas le jeu", false, TitresSteam.MemeJeu("Hades II", "Hades II Demo"));
            Banc.Verifie("une bande-son n'est pas le jeu", false, TitresSteam.MemeJeu("Elden Ring", "Elden Ring Soundtrack"));
            Banc.Verifie("nom vide : jamais", false, TitresSteam.MemeJeu("", "Portal"));
            Banc.Verifie("un mot d'édition seul ne désigne pas un jeu", false, TitresSteam.MemeJeu("Remastered", "Oblivion: Remastered"));

            Banc.Verifie("marques et ponctuation ignorées", true, TitresSteam.MemeJeu("LEGO The Incredibles", "LEGO® The Incredibles"));
            Banc.Verifie("apostrophe ignorée", true, TitresSteam.MemeJeu("Marvels Spider-Man Remastered", "Marvel’s Spider-Man Remastered"));
            Banc.Verifie("édition en plus dans le nom local", true, TitresSteam.MemeJeu("Control Ultimate Edition", "Control"));
            Banc.Verifie("édition en plus sur Steam", true, TitresSteam.MemeJeu("Marvel's Spider-Man", "Marvel's Spider-Man Remastered"));
            Banc.Verifie("jeu de l'année", true, TitresSteam.MemeJeu("The Witcher 3: Wild Hunt", "The Witcher 3: Wild Hunt - Game of the Year Edition"));
            Banc.Verifie("sous-titre entier", true, TitresSteam.MemeJeu("Neverness to Everness", "NTE: Neverness to Everness"));
            Banc.Verifie("sous-titre d'une série", true, TitresSteam.MemeJeu("Darktide", "Warhammer 40,000: Darktide"));

            var trouves = new List<KeyValuePair<int, string>>
            {
                new KeyValuePair<int, string>(1, "Control Ultimate Edition"),
                new KeyValuePair<int, string>(2, "Control"),
            };
            Banc.Egal("le nom exact passe avant l'édition", "2", TitresSteam.Choisit("Control", trouves).ToString());
            Banc.Egal("aucun titre valable : 0", "0", TitresSteam.Choisit("Minecraft",
                new List<KeyValuePair<int, string>> { new KeyValuePair<int, string>(1672970, "Minecraft Dungeons") }).ToString());

            string index = CatalogueTests.Source("SteamAppIndex.cs");
            Banc.Verifie("l'index passe par TitresSteam", true, index.Contains("TitresSteam.Choisit("));
            Banc.Verifie("les anciennes associations fausses ne sont plus relues", false, index.Contains("Path.Combine(GameArt.Dossier, \"steam-names.txt\")"));
        }
    }
}
