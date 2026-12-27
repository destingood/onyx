using System;
using System.Collections.Generic;
using BTOptimizer;

namespace BTOptimizer.Tests
{
    /// <summary>Notification « des réglages ne sont plus en place » : quoi dire, et quand se taire.</summary>
    internal static class ReglagesAnnulesTests
    {
        private static ReglagesAnnules.Constat C(string id, DateTime applique, bool redemarrage = false)
        {
            return new ReglagesAnnules.Constat { Id = id, Nom = "Nom " + id, Applique = applique, Redemarrage = redemarrage };
        }

        public static void Tout()
        {
            Banc.Titre("Réglages annulés : notification");
            var midi = new DateTime(2026, 12, 27, 12, 0, 0);
            DateTime demarrage = midi.AddDays(-2), ancien = midi.Date.AddDays(-10);
            var vide = new ReglagesAnnules.Etat();

            ReglagesAnnules.Avis a = ReglagesAnnules.Decide(vide, new List<ReglagesAnnules.Constat>(), midi, demarrage, "26300.10");
            Banc.Verifie("rien d'annulé : silence", true, a.Texte == null && a.Suite.Signales.Count == 0);
            Banc.Verifie("contrôle daté, version de Windows notée", true, a.Suite.Jour == midi.Date && a.Suite.Windows == "26300.10");

            a = ReglagesAnnules.Decide(vide, new[] { C("a", ancien) }, midi, demarrage, "26300.10");
            Banc.Verifie("un réglage : nommé, au singulier", true, a.Texte.Contains("« Nom a »") && a.Texte.Contains("n'est plus en place"));
            Banc.Verifie("cause inconnue : Windows n'est pas accusé", true, !a.Texte.Contains("mise à jour"));
            Banc.Verifie("fenêtre citée : un nom qui existe dans Outils avancés", true, a.Texte.Contains("« Composants du PC »") && CatalogueTests.Source("RangementOutils.cs").Contains("\"Composants du PC\""));
            var e = a.Suite;
            Banc.Verifie("déjà signalé : pas de seconde notification", true, ReglagesAnnules.Decide(e, new[] { C("a", ancien) }, midi.AddDays(1), demarrage, "26300.10").Texte == null);

            a = ReglagesAnnules.Decide(e, new[] { C("a", ancien), C("b", ancien), C("c", ancien) }, midi.AddDays(1), demarrage, "26300.20");
            Banc.Verifie("seuls les nouveaux sont comptés", true, a.Texte.Contains("2 réglages") && a.Texte.Contains("« Nom b »") && !a.Texte.Contains("Nom a"));
            Banc.Verifie("version de Windows changée : la mise à jour est citée", true, a.Texte.Contains("mise à jour de Windows"));

            var revenu = ReglagesAnnules.Decide(e, new List<ReglagesAnnules.Constat>(), midi.AddDays(1), demarrage, "26300.10").Suite;
            Banc.Verifie("remis puis annulé de nouveau : signalé de nouveau", true, ReglagesAnnules.Decide(revenu, new[] { C("a", ancien) }, midi.AddDays(2), demarrage, "26300.10").Texte != null);

            Banc.Verifie("appliqué aujourd'hui : on attend demain", true, ReglagesAnnules.Decide(vide, new[] { C("a", midi.Date) }, midi, demarrage, "x").Texte == null);
            Banc.Verifie("en attente de redémarrage : pas annulé", true, ReglagesAnnules.Decide(vide, new[] { C("a", midi.Date.AddDays(-1), true) }, midi, demarrage, "x").Texte == null);
            Banc.Verifie("redémarré depuis : signalé", true, ReglagesAnnules.Decide(vide, new[] { C("a", ancien, true) }, midi, demarrage, "x").Texte != null);
            Banc.Verifie("un réglage reporté n'est pas noté comme signalé", true, !ReglagesAnnules.Decide(vide, new[] { C("a", midi.Date) }, midi, demarrage, "x").Suite.Signales.Contains("a"));

            Banc.Verifie("dû : jamais fait, ou un autre jour", true, ReglagesAnnules.Du(null, midi) && ReglagesAnnules.Du(midi.Date.AddDays(-1), midi) && !ReglagesAnnules.Du(midi.Date, midi));
            Banc.Verifie("horloge reculée : dû", true, ReglagesAnnules.Du(midi.Date.AddDays(3), midi));

            ReglagesAnnules.Etat lu = ReglagesAnnules.Lit(ReglagesAnnules.Ecrit(e));
            Banc.Verifie("état relu identique", true, lu.Jour == e.Jour && lu.Windows == e.Windows && lu.Signales.SetEquals(e.Signales));
            Banc.Verifie("fichier absent ou abîmé : état vide", true, ReglagesAnnules.Lit(null).Jour == null && ReglagesAnnules.Lit("\0\0|\n|").Signales.Count == 0);

            string machine = CatalogueTests.Source("RendezVousMachine.cs") ?? "";
            Banc.Verifie("branchée, désactivable, muette pendant la veille du Gardien et en jeu", true,
                (CatalogueTests.Source("DashboardForm.cs") ?? "").Contains("RendezVous.Demarre(this)")
                && machine.Contains("NotifCategories.ReglagesAnnules") && machine.Contains("Guardian.AlertsMuted()") && machine.Contains("Native.IsGameFullscreen()"));
            Banc.Verifie("la notification reste gratuite", true, machine != "" && !machine.Contains("OffrePro"));
        }
    }
}
