namespace BTOptimizer.Tests
{
    /// <summary><see cref="LogoXbox"/> : l'image déclarée par un jeu Xbox, jamais un fichier hors de son dossier.</summary>
    internal static class LogoXboxTests
    {
        public static void Tout()
        {
            Banc.Titre("Logo des jeux Xbox");
            Banc.Egal("le plus grand logo d'abord", @"Resources\Square480x480Logo.png", LogoXbox.Chemin(
                "<Game><ShellVisuals StoreLogo=\"Resources\\StoreLogo.png\" Square150x150Logo=\"Resources\\Logo.png\" Square480x480Logo=\"Resources\\Square480x480Logo.png\"/></Game>") ?? "");
            Banc.Egal("sinon le logo moyen", "Logo.png", LogoXbox.Chemin("<Game><ShellVisuals StoreLogo=\"S.png\" Square150x150Logo=\"Logo.png\"/></Game>") ?? "");
            Banc.Egal("espace de noms accepté", "S.png", LogoXbox.Chemin("<Game xmlns=\"x\"><ShellVisuals StoreLogo=\"S.png\"/></Game>") ?? "");
            Banc.Verifie("remontée de dossier refusée", true, LogoXbox.Chemin("<Game><ShellVisuals StoreLogo=\"..\\..\\x.png\"/></Game>") == null);
            Banc.Verifie("chemin absolu refusé", true, LogoXbox.Chemin("<Game><ShellVisuals StoreLogo=\"C:\\x.png\"/></Game>") == null);
            Banc.Verifie("partage réseau refusé", true, LogoXbox.Chemin("<Game><ShellVisuals StoreLogo=\"\\\\pc\\x.png\"/></Game>") == null);
            Banc.Verifie("fichier illisible : rien", true, LogoXbox.Chemin("pas du xml") == null && LogoXbox.Chemin(null) == null);

            string icone = CatalogueTests.Source("GameIcon.cs");
            Banc.Verifie("l'icône demande d'abord le logo Xbox", true, icone.Contains("LogoXbox.Chemin("));
            Banc.Verifie("plus d'icône générique de Windows", false, icone.Contains("ExtractAssociatedIcon"));

            Banc.Titre("Fiche de jeu");
            string fiche = CatalogueTests.Source("GameDetailForm.cs");
            Banc.Verifie("un seul bouton de retour", false, fiche.Contains("OnyxDesign.Button(\"Fermer\")"));
            Banc.Verifie("« Lancer le jeu » est dans l'en-tête", true, fiche.Contains("_launch.SetBounds(W - Pad - CoverW, 18, CoverW, 38)"));
        }
    }
}
