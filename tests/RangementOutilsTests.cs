using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace BTOptimizer.Tests
{
    /// <summary>Page « Outils avancés » : tout ce qui était dans le menu déroulant y est, une seule fois, et rangé.</summary>
    internal static class RangementOutilsTests
    {
        // Fenêtres que l'ancien menu ouvrait (16.19) : aucune ne doit se perdre dans le rangement.
        private const string FenetresDuMenu =
            "MainForm SimpleOptiForm AutoConfigForm RestoreForm ProblemForm GameProfileForm GamesForm GameModeForm NetworkForm DiskForm "
            + "DormantGamesForm ShopFixForm LauncherFixForm LibsForm AutoInstallForm DefenderForm TournamentForm HealthForm BloatForm CheckupForm "
            + "ThermalForm MonitorForm StabilityForm StressForm SystemInfoForm MaintenanceForm StorageAppsForm StorageFilesForm CleanupForm "
            + "Winapp2Form StorageConfigForm Fps500Form FpsMonForm BenchmarkFpsForm BenchForm DisplayForm WindowLagForm LiveMonForm "
            + "LatencyGuideForm StreamGuideForm BiosGuideForm MobileNetForm DnsForm NetTuneForm NetRouteForm OperatorHelpForm MouseForm AudioForm "
            + "DeviceManagerForm StartupForm ServicesForm InventaireServicesForm ChaineEntreeForm DiscordForm ServeursDiscordForm BloatRemoveForm "
            + "WindowsLicenseForm SmartAppControlForm RaccourcisForm NotificationsForm GpuTuningForm HelpNavForm AboutForm";

        // Ses commandes qui n'ouvrent pas une de ces fenêtres.
        private const string CommandesDuMenu =
            "ExportProfile ImportProfile MesurerDpc GameHidden.ClearAll ShowGpuStability ShowSteamValidate ShowLogDoctor GenerateHealthReport "
            + "RestartExplorerConfirm AppAutostart.SetEnabled TrayStartEnabled PageOuverture DiscordPresence.Enabled ConfigureDiscordAppId "
            + "Audience.Active ExpliqueAudience AnimSettings.UserEnabled MesureDisques WifiScan.Geler ShowUpdateCheck Updater.CanalBeta "
            + "Updater.Auto WhatsNew.Montre";

        public static void Tout()
        {
            Banc.Titre("Page Outils avancés");
            List<RangementOutils.Outil> tous = RangementOutils.Categories.SelectMany(c => c.Outils).ToList();
            Banc.Egal("aucun identifiant en double", "", string.Join(", ", tous.GroupBy(o => o.Id).Where(g => g.Count() > 1).Select(g => g.Key)));
            Banc.Egal("aucun nom en double", "", string.Join(", ", tous.GroupBy(o => o.Nom).Where(g => g.Count() > 1).Select(g => g.Key)));
            Banc.Egal("aucune catégorie vide ou interminable (5 à 16)", "", string.Join(", ",
                RangementOutils.Categories.Where(c => c.Outils.Length < 5 || c.Outils.Length > 16).Select(c => c.Nom + " " + c.Outils.Length)));
            Banc.Egal("noms courts (38 au plus)", "", string.Join(", ", tous.Where(o => o.Nom.Length > 38).Select(o => o.Nom)));
            Banc.Egal("chaque outil dit à quoi il sert (20 à 95)", "", string.Join(", ",
                tous.Where(o => o.Aide.Length < 20 || o.Aide.Length > 95).Select(o => o.Id + " " + o.Aide.Length)));

            string actions = CatalogueTests.Source("OutilsActions.cs");
            Dictionary<string, string> branches = Regex.Matches(actions, @"d\[""([a-z0-9-]+)""\] = (\w+)\(").Cast<Match>()
                .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
            Banc.Egal("tout outil affiché fait quelque chose", "", string.Join(", ", tous.Where(o => !branches.ContainsKey(o.Id)).Select(o => o.Id)));
            Banc.Egal("toute action a sa carte", "", string.Join(", ", branches.Keys.Where(id => tous.All(o => o.Id != id))));
            Banc.Egal("un interrupteur se lit et s'écrit, les autres non", "", string.Join(", ",
                tous.Where(o => branches.ContainsKey(o.Id) && o.Interrupteur != (branches[o.Id] == "Regle")).Select(o => o.Id)));
            Banc.Egal("aucune fenêtre du menu perdue", "", string.Join(", ",
                FenetresDuMenu.Split(' ').Where(f => !Regex.IsMatch(actions, @"\bnew " + f + @"\("))));
            Banc.Egal("aucune commande du menu perdue", "", string.Join(", ", CommandesDuMenu.Split(' ').Where(c => !actions.Contains(c))));

            string shell = CatalogueTests.Source("DashboardForm.cs");
            Banc.Verifie("l'ancien menu a disparu", false, shell.Contains("_toolsMenu"));
            Banc.Verifie("la page s'ouvre", true, shell.Contains("case PageOutilsIdx: p = new PageOutils(this)"));

            // Quatre-vingt-dix contrôles Windows figeaient la première ouverture 0,5 à 0,8 s (mesuré, 26/12/2026).
            string page = CatalogueTests.Source("PageOutils.cs");
            Banc.Verifie("les cartes sont peintes, pas posées en contrôles", false, page.Contains("Controls.Add(carte)"));
            Banc.Verifie("les cartes restent lisibles par un lecteur d'écran", true, page.Contains("GetChildCount()"));
            Banc.Verifie("les cartes se parcourent au clavier", true, page.Contains("Keys.Down") && page.Contains("Keys.Space"));
            Banc.Verifie("une page a sa taille avant d'être affichée", true, shell.Contains("page.Bounds = _host.DisplayRectangle"));

            // Recherche et vues.
            Func<string, string, string> r = (vue, mots) => string.Join(",", RangementOutils.Range(vue, mots).SelectMany(s => s.Outils).Select(o => o.Id));
            Banc.Egal("tout : toutes les catégories, dans l'ordre", string.Join(",", tous.Select(o => o.Id)), r(RangementOutils.Tout, ""));
            Banc.Egal("tout : une section par catégorie", RangementOutils.Categories.Length.ToString(), RangementOutils.Range(RangementOutils.Tout, null).Count.ToString());
            RangementOutils.Categorie reseau = RangementOutils.Categories.First(c => c.Nom == "Réseau");
            Banc.Egal("une catégorie seule", string.Join(",", reseau.Outils.Select(o => o.Id)), r("Réseau", "  "));
            Banc.Egal("recherche : sans accent ni casse", "demarrage", r(RangementOutils.Tout, "PROGRAMMES demarrage"));
            Banc.Egal("recherche : partout, même depuis une autre catégorie", "dns", r("Jeux", "dns"));
            Banc.Verifie("recherche : le mot du joueur trouve l'outil", true,
                r(RangementOutils.Tout, "ping").Split(',').Contains("reseau-jeu") && r(RangementOutils.Tout, "espace").Split(',').Contains("nettoyage")
                && r(RangementOutils.Tout, "saccade").Split(',').Contains("fenetres") && r(RangementOutils.Tout, "overclock").Split(',').Contains("gpu"));
            Banc.Egal("recherche sans résultat : rien", "", r(RangementOutils.Tout, "zzz"));

            // Un texte qui renvoie à l'ancien menu enverrait le joueur nulle part.
            Banc.Egal("aucun texte ne renvoie à l'ancien menu", "", string.Join(", ", new[] { "DashboardForm.cs", "StatsOverlay.cs", "StatsOverlayForm.cs",
                "GameDetailForm.cs", "Investigator.cs" }.Where(f => Regex.IsMatch(CatalogueTests.Source(f), "menu ⋯(?! du jeu)|⋯ +→"))));
        }
    }
}
