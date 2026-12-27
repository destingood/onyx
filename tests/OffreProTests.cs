using System;

namespace BTOptimizer.Tests
{
    /// <summary>Offre Pro : qui a droit à quoi, et ce qu'ONYX comprend des réponses du vendeur (Polar).</summary>
    internal static class OffreProTests
    {
        private const string Org = "11111111-2222-4333-8444-555555555555";
        private const string Act = "aaaaaaaa-bbbb-4ccc-8ddd-eeeeeeeeeeee";
        private const string Cle = "ONYX-0123-4567-89AB-CDEF";
        private static readonly DateTime J = new DateTime(2027, 1, 10, 12, 0, 0, DateTimeKind.Utc);

        internal static void Tout()
        {
            Vente();
            Droits();
            Cles();
            Requetes();
            Reponses();
            Stockage();
            Verrous();
        }

        private static OffrePro.Vente V()
        {
            return new OffrePro.Vente
            {
                OrganizationId = Org, YearlyUrl = "https://buy.polar.sh/polar_cl_an",
                LifetimeUrl = "https://buy.polar.sh/polar_cl_vie", PortalUrl = "https://polar.sh/onyx/portal"
            };
        }

        private static OffrePro.Licence L(DateTime? fin)
        {
            return new OffrePro.Licence { Cle = Cle, Activation = Act, VerifieUtc = J, ExpireUtc = fin };
        }

        private static void Vente()
        {
            Banc.Titre("Offre Pro : vente ouverte ou non");
            Banc.Verifie("sans configuration : pas en vente", false, OffrePro.EnVente(null));
            Banc.Verifie("configuration complète : en vente", true, OffrePro.EnVente(V()));
            OffrePro.Vente v = V(); v.OrganizationId = "onyx";
            Banc.Verifie("identifiant de vendeur invalide : pas en vente", false, OffrePro.EnVente(v));
            v = V(); v.LifetimeUrl = null;
            Banc.Verifie("un lien d'achat manque : pas en vente", false, OffrePro.EnVente(v));
            v = V(); v.YearlyUrl = "http://buy.polar.sh/x";
            Banc.Verifie("lien non chiffré : pas en vente", false, OffrePro.EnVente(v));
            v = V(); v.YearlyUrl = "https://polar.sh.evil.test/x";
            Banc.Verifie("lien hors de polar.sh : pas en vente", false, OffrePro.EnVente(v));
            v = V(); v.PortalUrl = null;
            Banc.Verifie("espace client absent : la vente reste ouverte", true, OffrePro.EnVente(v));

            var s = Monetisation.Parse("{\"version\":1,\"enabled\":true,\"pro\":{\"organizationId\":\"" + Org
                + "\",\"yearlyUrl\":\"https://buy.polar.sh/a\",\"lifetimeUrl\":\"https://buy.polar.sh/b\"}}");
            Banc.Verifie("la configuration embarquée porte la vente", true, OffrePro.EnVente(s.Pro));
        }

        private static void Droits()
        {
            Banc.Titre("Offre Pro : droits");
            Banc.Verifie("vente fermée : tout reste ouvert, personne ne pourrait acheter", true,
                OffrePro.Permis(OffrePro.Juge(null, null, J)));
            Banc.Verifie("sans clé : gratuit", true, OffrePro.Juge(V(), null, J) == OffrePro.Statut.Gratuit);
            Banc.Verifie("gratuit : fonction Pro refusée", false, OffrePro.Permis(OffrePro.Statut.Gratuit));
            Banc.Verifie("clé à vie : active", true, OffrePro.Permis(OffrePro.Juge(V(), L(null), J)));
            Banc.Verifie("clé à vie jamais revérifiée depuis 10 ans : toujours active", true,
                OffrePro.Permis(OffrePro.Juge(V(), L(null), J.AddYears(10))));
            Banc.Verifie("clé d'un an, veille de la fin : active", true, OffrePro.Permis(OffrePro.Juge(V(), L(J.AddDays(1)), J)));
            Banc.Verifie("clé d'un an, après la fin : expirée", true, OffrePro.Juge(V(), L(J.AddDays(1)), J.AddDays(2)) == OffrePro.Statut.Expiree);
            Banc.Verifie("horloge reculée : la fin compte depuis la dernière vérification", true,
                OffrePro.Juge(V(), L(J.AddDays(-1)), J.AddYears(-1)) == OffrePro.Statut.Expiree);
            OffrePro.Licence l = L(null); l.Refusee = true;
            Banc.Verifie("clé remboursée ou désactivée : refusée", true, OffrePro.Juge(V(), l, J) == OffrePro.Statut.Refusee);
            l = L(null); l.Activation = null;
            Banc.Verifie("clé jamais activée sur ce PC : gratuit", true, OffrePro.Juge(V(), l, J) == OffrePro.Statut.Gratuit);

            Banc.Verifie("vérifiée hier : pas de nouvelle connexion", false, OffrePro.ARevoir(V(), L(null), J.AddDays(1)));
            Banc.Verifie("vérifiée il y a 15 jours : à revoir", true, OffrePro.ARevoir(V(), L(null), J.AddDays(15)));
            Banc.Verifie("sans clé : ONYX ne contacte jamais le vendeur", false, OffrePro.ARevoir(V(), null, J.AddYears(1)));
            Banc.Verifie("vente fermée : aucune connexion", false, OffrePro.ARevoir(null, L(null), J.AddYears(1)));

            foreach (FonctionPro f in Enum.GetValues(typeof(FonctionPro)))
                Banc.Verifie("nom lisible pour " + f, true, OffrePro.Nom(f).Length > 5 && OffrePro.Nom(f) != f.ToString());
            Banc.Verifie("le profil automatique est réservé à la Pro", true, OffrePro.ReglagePro("profils_jeux_auto"));
            Banc.Verifie("un réglage à l'unité reste gratuit", false, OffrePro.ReglagePro("game_mode"));
            var auto = new System.Collections.Generic.HashSet<string> { "a", "b", "profils_jeux_auto" };
            var reco = new System.Collections.Generic.HashSet<string> { "a", "c", "profils_jeux_auto" };
            Banc.Egal("gratuit : le réglage automatique garde les recommandés, sans la fonction Pro", "a",
                string.Join(",", OffrePro.Ouverts(auto, reco, false)));
            Banc.Verifie("Pro : le réglage automatique est entier", true, OffrePro.Ouverts(auto, reco, true).SetEquals(auto));

            var avant = new System.Collections.Generic.Dictionary<string, Tuple<string, long>> { { "jeu", Tuple.Create("Auto", 0L) }, { "autre", Tuple.Create("CCD0", 0L) } };
            var apres = new System.Collections.Generic.Dictionary<string, Tuple<string, long>>(avant);
            apres.Remove("autre");
            Banc.Verifie("retirer un profil de jeu reste libre", false, OffrePro.AjouteProfil(avant, apres));
            apres["jeu"] = Tuple.Create("CCD1", 0L);
            Banc.Verifie("changer un profil est une fonction Pro", true, OffrePro.AjouteProfil(avant, apres));
            apres = new System.Collections.Generic.Dictionary<string, Tuple<string, long>>(avant); apres["neuf"] = Tuple.Create("Auto", 0L);
            Banc.Verifie("ajouter un profil est une fonction Pro", true, OffrePro.AjouteProfil(avant, apres));
            Banc.Verifie("-apply reco et ids= restent libres", true, OffrePro.ModeCli("reco") == null && OffrePro.ModeCli("ids=a,b") == null);
            Banc.Verifie("-apply esport, all, profile sont Pro", true, OffrePro.ModeCli("esport") == FonctionPro.PresetEsport
                && OffrePro.ModeCli("all") == FonctionPro.PresetBenchmark && OffrePro.ModeCli("profile") == FonctionPro.Reapplication);
            Banc.Verifie("un mode inconnu relit le profil : même règle que profile", true, OffrePro.ModeCli("zzz") == FonctionPro.Reapplication);
            Banc.Verifie("prix validés", true, OffrePro.PrixAn == "29 €" && OffrePro.PrixVie == "59 €");
            Banc.Verifie("la phrase d'une clé d'un an donne sa date de fin", true,
                OffrePro.Phrase(OffrePro.Statut.Active, L(new DateTime(2028, 1, 10, 12, 0, 0, DateTimeKind.Utc))).Contains("10/01/2028"));
        }

        private static void Cles()
        {
            Banc.Titre("Offre Pro : saisie de la clé");
            Banc.Egal("espaces, guillemets et retour à la ligne retirés", Cle, OffrePro.Normalise("  \"" + Cle + "\"\r\n"));
            Banc.Verifie("clé vide refusée sans connexion", false, OffrePro.Plausible(""));
            Banc.Verifie("phrase collée par erreur refusée", false, OffrePro.Plausible("Merci pour ton achat"));
            Banc.Verifie("texte trop long refusé", false, OffrePro.Plausible(new string('A', 201)));
            Banc.Verifie("clé normale acceptée", true, OffrePro.Plausible(Cle));
            Banc.Egal("clé masquée à l'écran", "••••-CDEF", OffrePro.Masque(Cle));
            Banc.Egal("clé absente", "", OffrePro.Masque(null));
        }

        private static void Requetes()
        {
            Banc.Titre("Offre Pro : ce qui part vers le vendeur");
            string a = OffrePro.CorpsActivation(V(), Cle, J);
            Banc.Egal("activation : clé, vendeur et une date, rien d'autre",
                "{\"key\":\"" + Cle + "\",\"organization_id\":\"" + Org + "\",\"label\":\"PC du 10/01/2027\"}", a);
            Banc.Egal("vérification", "{\"key\":\"" + Cle + "\",\"organization_id\":\"" + Org + "\",\"activation_id\":\"" + Act + "\"}",
                OffrePro.CorpsLicence(V(), L(null)));
        }

        private static string ReponseCle(string cle, string org, string fin)
        {
            return "\"key\":\"" + cle + "\",\"organization_id\":\"" + org + "\",\"status\":\"granted\",\"expires_at\":" + fin;
        }

        private static void Reponses()
        {
            Banc.Titre("Offre Pro : réponses du vendeur");
            string bonne = "{\"id\":\"" + Act + "\",\"label\":\"x\",\"license_key\":{" + ReponseCle(Cle, Org, "null") + "}}";
            OffrePro.Reponse r = OffrePro.LitActivation(V(), Cle, 200, bonne);
            Banc.Verifie("activation acceptée, à vie", true, r.Verdict == OffrePro.Verdict.Accepte && r.Activation == Act && r.ExpireUtc == null);
            r = OffrePro.LitActivation(V(), Cle, 200, bonne.Replace("null", "\"2028-01-10T12:00:00.000000Z\""));
            Banc.Verifie("activation acceptée, un an : date lue en temps universel", true,
                r.ExpireUtc == new DateTime(2028, 1, 10, 12, 0, 0, DateTimeKind.Utc));
            Banc.Verifie("clé d'un autre vendeur : pas acceptée", false,
                OffrePro.LitActivation(V(), Cle, 200, bonne.Replace(Org, Act)).Verdict == OffrePro.Verdict.Accepte);
            Banc.Verifie("réponse pour une autre clé : pas acceptée", false,
                OffrePro.LitActivation(V(), "ONYX-AUTRE-CLE", 200, bonne).Verdict == OffrePro.Verdict.Accepte);
            r = OffrePro.LitActivation(V(), Cle, 403, "{\"error\":\"NotPermitted\",\"detail\":\"limit\"}");
            Banc.Verifie("limite de PC atteinte : refusée, avec quoi faire", true, r.Verdict == OffrePro.Verdict.Refuse && r.Message.Contains("PC"));
            r = OffrePro.LitActivation(V(), Cle, 404, "{\"error\":\"ResourceNotFound\",\"detail\":\"x\"}");
            Banc.Verifie("clé inconnue : refusée", true, r.Verdict == OffrePro.Verdict.Refuse);

            string ok = "{" + ReponseCle(Cle, Org, "null") + ",\"activation\":{\"id\":\"" + Act + "\"}}";
            Banc.Verifie("vérification acceptée", true, OffrePro.LitValidation(V(), L(null), 200, ok).Verdict == OffrePro.Verdict.Accepte);
            Banc.Verifie("refus explicite : refusée", true,
                OffrePro.LitValidation(V(), L(null), 404, "{\"error\":\"ResourceNotFound\",\"detail\":\"x\"}").Verdict == OffrePro.Verdict.Refuse);
            // Une panne, un portail Wi-Fi ou la fermeture du vendeur ne doivent JAMAIS retirer la Pro à un acheteur.
            foreach (string corps in new[] { null, "", "<html>404</html>", "{\"error\":\"NotFound\"}", "{\"detail\":\"Not Found\"}", "[]", "\"ResourceNotFound\"" })
                Banc.Verifie("404 sans refus explicite (" + (corps ?? "vide") + ") : injoignable", true,
                    OffrePro.LitValidation(V(), L(null), 404, corps).Verdict == OffrePro.Verdict.Injoignable);
            foreach (int code in new[] { 0, 301, 400, 401, 403, 410, 422, 429, 500, 503 })
                Banc.Verifie("vérification, code " + code + " : injoignable", true,
                    OffrePro.LitValidation(V(), L(null), code, "{\"error\":\"X\"}").Verdict == OffrePro.Verdict.Injoignable);
            Banc.Verifie("200 illisible : injoignable", true, OffrePro.LitValidation(V(), L(null), 200, "<html>").Verdict == OffrePro.Verdict.Injoignable);

            OffrePro.Licence l = L(null);
            OffrePro.Licence apres = OffrePro.Apres(l, new OffrePro.Reponse { Verdict = OffrePro.Verdict.Injoignable }, J.AddDays(20));
            Banc.Verifie("injoignable : la licence ne change pas", true, !apres.Refusee && apres.VerifieUtc == J);
            apres = OffrePro.Apres(l, new OffrePro.Reponse { Verdict = OffrePro.Verdict.Refuse }, J.AddDays(20));
            Banc.Verifie("refus : la licence est marquée refusée", true, apres.Refusee);
            apres = OffrePro.Apres(apres, new OffrePro.Reponse { Verdict = OffrePro.Verdict.Accepte, ExpireUtc = J.AddYears(1) }, J.AddDays(21));
            Banc.Verifie("acceptée de nouveau : la Pro revient, nouvelle date de fin", true,
                !apres.Refusee && apres.ExpireUtc == J.AddYears(1) && apres.VerifieUtc == J.AddDays(21));
        }

        private static void Stockage()
        {
            Banc.Titre("Offre Pro : licence enregistrée");
            OffrePro.Licence l = L(J.AddYears(1)); l.Refusee = true;
            OffrePro.Licence relue = OffrePro.Lit(OffrePro.Texte(l));
            Banc.Verifie("relue à l'identique", true, relue != null && relue.Cle == l.Cle && relue.Activation == l.Activation
                && relue.VerifieUtc == l.VerifieUtc && relue.ExpireUtc == l.ExpireUtc && relue.Refusee);
            Banc.Verifie("fichier abîmé : pas de licence, pas d'erreur", true, OffrePro.Lit("{oups") == null && OffrePro.Lit(null) == null);
        }

        /// <summary>Chaque porte d'entrée d'une fonction Pro passe par le même contrôle ; « Rétablir » par aucun.</summary>
        private static void Verrous()
        {
            Banc.Titre("Offre Pro : portes d'entrée");
            Action<string, string> porte = (fichier, attendu) =>
                Banc.Verifie(fichier + " contrôle " + attendu, true, CatalogueTests.Source(fichier).Contains(attendu));
            porte("PageOptimisations.cs", "Demande(FindForm(), FonctionPro.PresetEsport)");
            porte("PageOptimisations.cs", "OffreProMachine.Ouverts(Hardware.AutoTuneIds(");
            porte("PageOptimisations.cs", "OffreProMachine.Ouverts(Hardware.OneClickIds(");
            porte("AutoConfigForm.cs", "OffreProMachine.Ouverts(Hardware.AutoTuneIds(");
            porte("MainForm.cs", "OffreProMachine.Ouverts(Hardware.AutoTuneIds(");
            porte("MainForm.cs", "OffreProMachine.Ouverts(Hardware.OneClickIds(");
            porte("PreuveForm.cs", "Demande(this, FonctionPro.Preuve)");
            porte("CompetitionForm.cs", "Demande(this, FonctionPro.Competition)");
            porte("GameProfileForm.cs", "Demande(this, FonctionPro.ProfilsJeu)");
            porte("GameDetailForm.cs", "FonctionPro.PresetEsport)");
            porte("InventaireServicesForm.cs", "FonctionPro.ModeJeuAuto)");
            porte("OverclockForm.cs", "Demande(this, FonctionPro.Overclock)");
            porte("GpuTuningForm.cs", "Demande(this, FonctionPro.Overclock)");
            porte("SystemInfoForm.cs", "Demande(this, FonctionPro.Reapplication)");
            porte("MainForm.cs", "FonctionPro.PresetBenchmark)");
            porte("ProfilJeuMachine.cs", "Permis(FonctionPro.ProfilsJeu)");
            porte("AutoJeuVeille.cs", "Permis(FonctionPro.ModeJeuAuto)");
            string moteur = CatalogueTests.Source("Engine.cs");
            Banc.Verifie("le moteur n'arrête un réglage Pro qu'à l'application", true, moteur.Contains("if (apply && OffreProMachine.Verrouille(t.Id))"));
            string cli = CatalogueTests.Source("Cli.cs");
            Banc.Verifie("la ligne de commande contrôle -prove", true, cli.Contains("Permis(FonctionPro.Preuve)"));
            Banc.Verifie("la ligne de commande contrôle -apply, jamais -revert", true, cli.Contains("if (apply && !OffreProMachine.PermisCli(mode, log)) return 6;"));
            Banc.Verifie("aucun verrou dans le retour en arrière", false, CatalogueTests.Source("RetourMachine.cs").Contains("FonctionPro"));
            string env = CatalogueTests.Source("EnvoiDiagnostic.cs");
            Banc.Verifie("le diagnostic envoyé ne lit pas la licence", false, env.Contains("licence-pro") || env.Contains("OffrePro"));
        }
    }
}
