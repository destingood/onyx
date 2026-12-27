using System;
using System.Collections.Generic;
using BTOptimizer;

namespace BTOptimizer.Tests
{
    /// <summary>Résumé hebdomadaire : une fois par semaine, calculé sur le PC, muet s'il n'a rien à dire.</summary>
    internal static class ResumeHebdoTests
    {
        public static void Tout()
        {
            Banc.Titre("Résumé hebdomadaire");
            var midi = new DateTime(2026, 12, 27, 12, 0, 0);
            Banc.Verifie("première fois : on date, sans notifier", true, ResumeHebdo.Decide(null, midi) == ResumeHebdo.Geste.Dater);
            Banc.Verifie("avant sept jours : rien", true, ResumeHebdo.Decide(midi.AddDays(-6), midi) == ResumeHebdo.Geste.Rien);
            Banc.Verifie("après sept jours : résumé", true, ResumeHebdo.Decide(midi.AddDays(-7), midi) == ResumeHebdo.Geste.Resumer);
            Banc.Verifie("horloge reculée : on date de nouveau", true, ResumeHebdo.Decide(midi.AddDays(2), midi) == ResumeHebdo.Geste.Dater);

            var parties = new List<JournalJeu.Partie>
            {
                new JournalJeu.Partie { Jeu = "Fortnite", Debut = midi.AddDays(-1), Secondes = 7200 },
                new JournalJeu.Partie { Jeu = "Hades II", Debut = midi.AddDays(-2), Secondes = 3600 },
            };
            BilanJeu.Resultat r = BilanJeu.Calcule(parties, midi, 7), rien = BilanJeu.Calcule(null, midi, 7);
            string t = ResumeHebdo.Texte(r, 0, 12);
            Banc.Verifie("temps, parties et jeu principal", true, t.Contains(JournalJeu.Duree(10800)) && t.Contains("2 parties") && t.Contains("Fortnite"));
            Banc.Verifie("aucune annulation vue : dit sans promettre que tout est en place", true, t.Contains("12 réglages") && t.Contains("aucune annulation") && !t.Contains("en place"));
            Banc.Verifie("réglages annulés comptés", true, ResumeHebdo.Texte(r, 3, 12).Contains("3 réglages"));
            Banc.Verifie("aucun réglage suivi : on n'en parle pas", true, !ResumeHebdo.Texte(r, 0, 0).Contains("réglage"));
            Banc.Verifie("semaine vide : silence", true, ResumeHebdo.Texte(rien, 0, 12) == null && ResumeHebdo.Texte(null, 0, 0) == null);
            Banc.Verifie("aucun gain annoncé", true, !t.Contains("FPS") && !t.Contains("gagn"));
            Banc.Verifie("date relue identique, texte abîmé ignoré", true, ResumeHebdo.Lit(ResumeHebdo.Ecrit(midi)) == midi && ResumeHebdo.Lit("zz") == null);
            string m = CatalogueTests.Source("RendezVousMachine.cs") ?? "";
            Banc.Verifie("désactivable, et rien n'est envoyé", true, m.Contains("NotifCategories.Resume") && !m.Contains("HttpClient") && !m.Contains("http"));
        }
    }
}
