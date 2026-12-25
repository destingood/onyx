namespace BTOptimizer.Tests
{
    /// <summary>Retrait des applis préinstallées : la connexion Xbox reste, et le bilan dit ce qui s'est passé.</summary>
    internal static class ApplisWindowsTests
    {
        public static void Tout()
        {
            Banc.Titre("Retrait des applis Windows");

            // Le motif « Microsoft.Xbox » attrape aussi la connexion au compte et ses fenêtres.
            string x = ApplisWindows.Commande("Microsoft.Xbox");
            Banc.Verifie("Xbox : la connexion au compte et ses fenêtres sont gardées", true,
                x.Contains("'Microsoft.XboxIdentityProvider'") && x.Contains("'Microsoft.Xbox.TCUI'")
                && x.Contains("-notcontains $_.Name"));
            Banc.Verifie("les composants gardés sont reconnus", true,
                ApplisWindows.EstGardee("microsoft.xboxidentityprovider") && ApplisWindows.EstGardee("Microsoft.Xbox.TCUI"));
            Banc.Verifie("la barre de jeu reste retirable", false, ApplisWindows.EstGardee("Microsoft.XboxGamingOverlay"));
            Banc.Verifie("nom inattendu : aucune commande", true,
                ApplisWindows.Commande("a'; calc") == null && ApplisWindows.Commande("") == null && ApplisWindows.Commande(null) == null);

            // « Retirée » = l'appli a disparu à la relecture, pas « la commande n'a pas échoué ».
            Banc.Verifie("la commande relit après le retrait", true,
                x.LastIndexOf("Get-AppxPackage") > x.IndexOf("Remove-AppxPackage"));
            Banc.Egal("code 0 : retirée", "Retiree", ApplisWindows.Lire(0).ToString());
            Banc.Egal("code 3 : absente", "Absente", ApplisWindows.Lire(3).ToString());
            Banc.Egal("code 4 : toujours là", "Echec", ApplisWindows.Lire(4).ToString());
            Banc.Egal("autre code : échec", "Echec", ApplisWindows.Lire(1).ToString());
            Banc.Egal("bilan complet", "2 retirée(s) · 1 déjà absente(s) · 1 en échec", ApplisWindows.Bilan(2, 1, 1));
            Banc.Egal("bilan sans zéro inutile", "0 retirée(s) · 3 déjà absente(s)", ApplisWindows.Bilan(0, 3, 0));

            // Sans la barre de jeu, Windows peut réclamer une appli pour ouvrir « ms-gamebar ».
            string a = ApplisWindows.Avertissement(new[] { "Microsoft.XboxGamingOverlay" }, false);
            Banc.Verifie("barre de jeu : message et remède annoncés", true, a.Contains("ms-gamebar") && a.Contains("Game DVR"));
            Banc.Verifie("barre de jeu : aussi par la ligne « Xbox »", true,
                ApplisWindows.Avertissement(new[] { "Microsoft.Xbox" }, false) == a);
            Banc.Verifie("X3D à deux CCD : garder la barre de jeu", true,
                ApplisWindows.Avertissement(new[] { "Microsoft.Xbox" }, true).Contains("X3D"));
            Banc.Egal("autre appli : rien à dire", "", ApplisWindows.Avertissement(new[] { "Microsoft.BingNews" }, true));

            string f = CatalogueTests.Source("BloatRemoveForm.cs");
            Banc.Verifie("la fenêtre affiche l'avertissement et le vrai bilan", true,
                f.Contains("ApplisWindows.Avertissement(") && f.Contains("ApplisWindows.Bilan("));
        }
    }
}
