namespace BTOptimizer.Tests
{
    /// <summary>
    /// Codes d'erreur de lancement de jeu : le Copilote donne la cause publiée par l'éditeur.
    /// Un code absent de la table est dit inconnu, jamais deviné.
    /// </summary>
    internal static class CodesErreurTests
    {
        private static string Texte(string q)
        {
            CodesErreur.Fiche f = CodesErreur.Cherche(q);
            return f == null ? "" : f.Texte;
        }

        private static CodesErreur.Suite SuiteDe(string q)
        {
            CodesErreur.Fiche f = CodesErreur.Cherche(q);
            return f == null ? CodesErreur.Suite.Aucune : f.Suite;
        }

        public static void Tout()
        {
            Banc.Titre("Codes d'erreur des jeux");

            // Lancement impossible : fichier du mauvais type ou absent.
            Banc.Verifie("0xc000007b : 32 et 64 bits", true, Texte("mon jeu affiche 0xc000007b").Contains("64 bits"));
            Banc.Verifie("0xC000007B en majuscules, sans 0x", true, Texte("erreur C000007B").Contains("64 bits"));
            Banc.Verifie("0xc000007b : bibliothèques vérifiées", true, SuiteDe("0xc000007b") == CodesErreur.Suite.Bibliotheques);
            Banc.Verifie("0xc000007b : pas de DLL isolée", true, Texte("0xc000007b").Contains("DLL"));
            Banc.Verifie("0xc0000135 : fichier introuvable", true, Texte("0xc0000135").Contains("introuvable"));
            Banc.Verifie("0xc0000142 : initialisation", true, Texte("code 0xc0000142").Contains("s'initialiser"));

            // Codes d'exception déjà connus de l'analyse des plantages.
            Banc.Verifie("0xc0000005 : sens donné", true, Texte("code 0xc0000005").Contains("violation d'accès"));
            Banc.Verifie("0xc0000005 : plantages analysés", true, SuiteDe("code 0xc0000005") == CodesErreur.Suite.Plantage);

            // Carte graphique.
            Banc.Verifie("0x887a0005 : carte perdue", true, Texte("0x887a0005").Contains("carte graphique"));
            Banc.Verifie("nom DXGI : même fiche que le code", true,
                Texte("DXGI_ERROR_DEVICE_REMOVED") != "" && Texte("DXGI_ERROR_DEVICE_REMOVED") == Texte("0x887A0005"));
            Banc.Verifie("DEVICE_HUNG = 0x887a0006", true,
                Texte("dxgi error device hung") != "" && Texte("dxgi error device hung") == Texte("0x887a0006"));

            // VALORANT, League of Legends.
            foreach (string q in new[] { "van 9003", "VAN9003 valorant", "erreur VAN-9003", "van: 9003" })
                Banc.Verifie("Secure Boot demandé : " + q, true, Texte(q).Contains("Secure Boot"));
            Banc.Verifie("VAN 9001 : TPM 2.0", true, Texte("van9001").Contains("TPM 2.0"));
            Banc.Verifie("VAN 9002 : protection Exploit par défaut", true, Texte("van 9002").Contains("valeur par défaut"));
            Banc.Verifie("VAN 9005 : prévient pour le réglage VBS d'ONYX", true, Texte("van 9005").Contains("Désactiver VBS"));
            Banc.Verifie("VAN 9004 et 9006 : Windows à jour", true,
                Texte("van 9004").Contains("Windows Update") && Texte("van 9004").Replace("9004", "9006") == Texte("van 9006"));
            Banc.Verifie("VAN 9090 : TPM à réactiver", true, Texte("van 9090").Contains("TPM"));
            Banc.Verifie("VAN 9051 : réinstaller Vanguard", true, Texte("van 9051").Contains("réinstalle"));
            Banc.Verifie("VAN 9777 : inconnu, dit tel quel", true, Texte("van 9777").Contains("Je ne connais pas"));

            // Services de jeux, Easy Anti-Cheat, FACEIT.
            Banc.Verifie("0x80073d26 : Services de jeux", true, Texte("erreur 0x80073D26").Contains("Services de jeux"));
            Banc.Verifie("Easy Anti-Cheat absent : réparation", true, Texte("Easy Anti-Cheat is not installed").Contains("repair"));
            Banc.Verifie("Easy Anti-Cheat en français", true, Texte("easyanticheat n'est pas installé").Contains("repair"));
            Banc.Verifie("FACEIT et VBS", true, Texte("faceit demande la vbs").Contains("Désactiver VBS"));
            Banc.Verifie("FACEIT et Secure Boot", true, Texte("faceit secure boot").Contains("TPM 2.0"));

            // Le reste ne doit pas être capté.
            foreach (string q in new[] { null, "", "optimise mon pc", "je loue un van 9 places", "mon van 2024", "faceit rame",
                                         "easy anti-cheat plante", "0xdeadbeef", "carte hash c0ffee1", "mets 9003 dpi" })
                Banc.Verifie("ignoré : " + (q ?? "null"), true, CodesErreur.Cherche(q) == null);

            CodesErreur.Fiche inconnu = CodesErreur.CodeInconnu("erreur 0xDEADBEEF");
            Banc.Verifie("code hexadécimal inconnu : dit, cité, pas deviné", true,
                inconnu != null && inconnu.Texte.Contains("0xDEADBEEF") && inconnu.Texte.Contains("Je ne connais pas"));
            Banc.Verifie("sans code : pas de réponse", true, CodesErreur.CodeInconnu("mon pc rame") == null);

            string copilote = CatalogueTests.Source("DocAssistant.cs") ?? "";
            Banc.Verifie("Copilote branché sur les codes connus et inconnus", true,
                copilote.Contains("CodesErreur.Cherche(q)") && copilote.Contains("CodesErreur.CodeInconnu(q)"));

            // Couper la VBS peut bloquer un anti-triche : dit partout où ONYX propose de la couper.
            Banc.Verifie("constat d'intégrité de la mémoire : FACEIT cité", true,
                (IntegriteMemoire.Constat(true, false) ?? "").Contains("FACEIT") && IntegriteMemoire.Constat(true, false).Contains("Vanguard"));
            Banc.Verifie("vbs_off : même avertissement", true,
                CatalogueTests.BlocDe(CatalogueTests.Source("Tweaks.cs"), "vbs_off").Contains("IntegriteMemoire.Anticheats"));
            Banc.Verifie("message de confirmation : même avertissement", true,
                (CatalogueTests.Source("SystemInfoForm.cs") ?? "").Contains("IntegriteMemoire.Anticheats"));
        }
    }
}
