using System;
using System.Collections.Generic;

namespace BTOptimizer.Tests
{
    /// <summary>Encart « Mes jeux suivis » de l'accueil : gratuits d'abord, puis promos, puis jeux à paraître.</summary>
    internal static class AccueilSouhaitsTests
    {
        public static void Tout()
        {
            Banc.Titre("Accueil : jeux suivis");
            var suivis = new List<JeuSuivi>
            {
                new JeuSuivi { AppId = 1, Nom = "Hades II", Attendu = true },
                new JeuSuivi { AppId = 2, Nom = "Celeste" },
                new JeuSuivi { AppId = 3, Nom = "Hollow Knight" },
                new JeuSuivi { AppId = 4, Nom = "Dredge" },
                new JeuSuivi { AppId = 5, Nom = "Sans rien" },
            };
            var fiches = new List<Offre>
            {
                new Offre { SteamAppId = 1, Nom = "Hades II", AVenir = true },
                new Offre { SteamAppId = 2, Nom = "Celeste", Remise = 25, PrixCts = 1499 },
                new Offre { SteamAppId = 3, Nom = "Hollow Knight", Remise = 50, PrixCts = 742 },
                new Offre { SteamAppId = 5, Nom = "Sans rien", Remise = 0, PrixCts = 999 },
            };
            var gratuits = new List<Offre>
            {
                new Offre { Nom = "DREDGE", PrixCts = 0, Plateformes = new[] { "Epic Games" }, Url = "https://store.epicgames.com/p/dredge" },
            };
            var l = AccueilSouhaits.Lignes(suivis, fiches, gratuits, 10);
            Banc.Verifie("4 jeux retenus, le jeu sans offre écarté", true, l.Count == 4 && !l.Exists(x => x.AppId == 5));
            Banc.Verifie("ordre : gratuit, plus forte remise, autre promo, à paraître", true,
                l.Count == 4 && l[0].AppId == 4 && l[1].AppId == 3 && l[2].AppId == 2 && l[3].AppId == 1);
            Banc.Verifie("gratuit ailleurs : plateforme et lien de l'offre", true,
                l.Count > 0 && l[0].Etat == "Gratuit sur Epic Games" && l[0].Url == "https://store.epicgames.com/p/dredge");
            Banc.Verifie("promo : remise et prix Steam", true, l.Count > 1 && l[1].Etat.StartsWith("−50 % : ") && l[1].Etat.EndsWith(" sur Steam"));
            Banc.Verifie("lien Steam par défaut", true, l.Count > 3 && l[3].Url == "https://store.steampowered.com/app/1");
            Banc.Verifie("max respecté", true, AccueilSouhaits.Lignes(suivis, fiches, gratuits, 2).Count == 2);
            Banc.Verifie("résumé", true, AccueilSouhaits.Resume(l) == "1 gratuit, 2 en promo, 1 à paraître");

            // Avant le premier contrôle : l'état gardé sur le disque suffit.
            var disque = new List<JeuSuivi>
            {
                new JeuSuivi { AppId = 7, Nom = "Tunic", RemiseNotifiee = 40 },
                new JeuSuivi { AppId = 8, Nom = "Silksong", Attendu = true },
                new JeuSuivi { AppId = 9, Nom = "À amorcer", RemiseNotifiee = Suivi.AAmorcer },
            };
            var d = AccueilSouhaits.Lignes(disque, new List<Offre>(), null, 10);
            Banc.Verifie("sans contrôle : dernière remise et jeu attendu, jeu à amorcer écarté", true,
                d.Count == 2 && d[0].AppId == 7 && d[0].Etat.StartsWith("−40 %") && d[1].AppId == 8 && d[1].Etat == "À paraître");
            Banc.Verifie("rien à montrer → vide", true,
                AccueilSouhaits.Lignes(null, null, null, 3).Count == 0 && AccueilSouhaits.Resume(new List<AccueilSouhaits.Ligne>()) == "");
        }
    }
}
