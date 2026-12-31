using System;

namespace BTOptimizer.Tests
{
    internal static class BilanAutoTests
    {
        public static void Tout()
        {
            Banc.Titre("Bilan automatique du PC");
            var m = new DateTime(2026, 12, 31, 20, 0, 0);
            BilanAuto.Releve r = BilanAuto.Lit(BilanAuto.Ecrit(new BilanAuto.Releve { Quand = m, Note = 87, Graves = 1 }));
            Banc.Egal("aller-retour", "31/12 87 1", r.Quand.ToString("dd'/'MM") + " " + r.Note + " " + r.Graves);
            Banc.Verifie("fichier absent ou abîmé : aucun relevé", true, BilanAuto.Lit(null) == null && BilanAuto.Lit("x|y|z") == null && BilanAuto.Lit("2026-12-31 20:00|400|0") == null);
            Banc.Verifie("jamais fait : dû", true, BilanAuto.Du(null, m));
            Banc.Verifie("fait il y a 6 jours : pas dû", false, BilanAuto.Du(new BilanAuto.Releve { Quand = m.AddDays(-6) }, m));
            Banc.Verifie("fait il y a 7 jours : dû", true, BilanAuto.Du(new BilanAuto.Releve { Quand = m.AddDays(-7) }, m));
            Banc.Verifie("date dans le futur (horloge corrigée) : dû", true, BilanAuto.Du(new BilanAuto.Releve { Quand = m.AddDays(40) }, m));

            var avant = new BilanAuto.Releve { Note = 90, Graves = 0 };
            Banc.Verifie("premier bilan : aucune notification", true, BilanAuto.Alerte(null, new BilanAuto.Releve { Note = 40, Graves = 3 }) == null);
            Banc.Verifie("note stable : aucune notification", true, BilanAuto.Alerte(avant, new BilanAuto.Releve { Note = 84, Graves = 0 }) == null);
            Banc.Verifie("note en hausse : aucune notification", true, BilanAuto.Alerte(avant, new BilanAuto.Releve { Note = 100, Graves = 0 }) == null);
            Banc.Verifie("chute d'au moins 10 points : signalée avec les deux notes", true,
                BilanAuto.Alerte(avant, new BilanAuto.Releve { Note = 75, Graves = 0 }).Contains("90") && BilanAuto.Alerte(avant, new BilanAuto.Releve { Note = 75 }).Contains("75"));
            Banc.Verifie("nouveau point grave : signalé même sans chute", true, BilanAuto.Alerte(avant, new BilanAuto.Releve { Note = 86, Graves = 1 }) != null);
            Banc.Verifie("le passage automatique n'utilise pas le réseau", true, CatalogueTests.Source("HealthForm.cs").Contains("if (reseau)"));
            Banc.Verifie("catégorie de notification à part, que l'on peut couper", true, Array.IndexOf(NotifCategories.Toutes, NotifCategories.BilanPC) >= 0);
        }
    }
}
