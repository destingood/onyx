using System;
using System.Collections.Generic;

namespace BTOptimizer.Tests
{
    internal static class AccueilJeuTests
    {
        private static readonly DateTime Soir = new DateTime(2026, 12, 27, 22, 0, 0);
        private static void Egal(string nom, object attendu, object obtenu) { Banc.Egal(nom, Convert.ToString(attendu), Convert.ToString(obtenu)); }
        private static JournalJeu.Partie P(string jeu, double jours, double fps) { return new JournalJeu.Partie { Jeu = jeu, Debut = Soir.AddDays(-jours).AddHours(-2), Secondes = 3600, FpsMoyen = fps, FpsBas = fps / 2 }; }
        private static AccueilJeu.Carte Carte(params JournalJeu.Partie[] l) { return AccueilJeu.De(new List<JournalJeu.Partie>(l), Soir); }

        public static void Tout()
        {
            Banc.Titre("Accueil : ma dernière partie");
            Banc.Verifie("aucune partie : pas d'encart", true, AccueilJeu.De(null, Soir) == null && Carte() == null);

            AccueilJeu.Carte c = Carte(P("Fortnite", 3, 200), P("Fortnite", 0, 240), P("VALORANT", 1, 400));
            Egal("la plus récente, même mal rangée", "Fortnite Aujourd'hui", c.Jeu + " " + c.Quand);
            Egal("bilan mesuré", "1 h 00 · 240 FPS en moyenne · 120 au plus bas", c.Bilan);
            Langue.Charge(TextesAppli.Fichier());
            try { Egal("bilan en anglais, sans reste de français", "1 h 00 · 240 FPS average · 120 lowest", Langue.T(c.Bilan)); }
            finally { Langue.Charge(null); }
            Egal("une seule partie d'avant : pas de verdict", "0 Encore 2 parties mesurées pour connaître tes FPS habituels sur ce jeu.", c.Sens + " " + c.Comparaison);

            c = Carte(P("Fortnite", 1, 150), P("fortnite", 2, 200), P("Fortnite", 3, 200), P("Fortnite", 4, 210), P("VALORANT", 5, 900));
            Egal("baisse nette, comparée au même jeu seulement", "-1 Hier 25 % plus bas que d'habitude (200 FPS sur tes 3 parties d'avant).", c.Sens + " " + c.Quand + " " + c.Comparaison);
            c = Carte(P("A", 0, 212), P("A", 2, 200), P("A", 3, 200), P("A", 4, 200));
            Egal("6 % d'écart : comme d'habitude", "0 Comme d'habitude (200 FPS sur tes 3 parties d'avant).", c.Sens + " " + c.Comparaison);
            c = Carte(P("A", 0, 260), P("A", 2, 200), P("A", 3, 200), P("A", 4, 200));
            Egal("hausse nette", 1, c.Sens);
            c = Carte(P("A", 6, 0), P("A", 7, 200));
            Egal("FPS non mesurés : dit, sans comparaison", "0 Il y a 6 jours FPS non mesurés pendant cette partie.", c.Sens + " " + c.Quand + " " + c.Comparaison);
        }
    }
}
