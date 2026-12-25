using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace BTOptimizer.Tests
{
    /// <summary>Outils libres : configurés après installation, et réellement ouvrables.</summary>
    internal static class ConfigOutilsTests
    {
        public static void Tout()
        {
            Banc.Titre("Outils libres : configuration");
            Banc.Egal("chaque outil libre dit ce qu'il reste à régler", "",
                string.Join(", ", OutilsLibres.Tous.Where(o => { var f = ConfigOutils.De(o.Id); return f == null || f.Etapes.Length == 0; }).Select(o => o.Id)));
            Banc.Verifie("une bibliothèque n'a pas de fiche", true, ConfigOutils.De("Microsoft.DirectX") == null);
            var pages = OutilsLibres.Tous.Select(o => ConfigOutils.De(o.Id)?.Page).Where(p => p != null).ToArray();
            Banc.Egal("seule page ouverte : celle de Sunshine, sur ce PC", "https://localhost:47990", string.Join(" ", pages));

            // GlazeWM : les fenêtres de jeu laissées tranquilles, sans toucher au reste du fichier.
            const string yaml = "general:\n  startup_commands: []\n\nwindow_rules:\n  - commands: ['ignore']\n    match:\n      - window_process: { equals: 'zebar' }\n\nbinding_modes: []\n";
            string neuf = ConfigOutils.AjouteJeuxGlaze(yaml, new[] { "cs2.exe", "Warframe.x64.exe", "League of Legends.exe" }) ?? "";
            Match m = Regex.Match(neuf, @"window_rules:\n(  # .*\n)+  - commands: \['ignore'\]\n    match:\n      - window_process: \{ regex: '([^'\n]+)' \}\n  - commands: \['ignore'\]\n    match:\n      - window_process: \{ equals: 'zebar' \}");
            Banc.Verifie("GlazeWM : règle ajoutée en tête, au format du fichier d'exemple", true, m.Success);
            string motif = m.Success ? m.Groups[2].Value : "^$";
            foreach (var c in new[] { ("cs2", true), ("CS2", true), ("Warframe", true), ("League of Legends", true), ("Warframe2", false), ("cs2launcher", false), ("explorer", false) })
                Banc.Verifie("GlazeWM : " + c.Item1, c.Item2, Regex.IsMatch(c.Item1, motif));
            Banc.Egal("GlazeWM : le reste du fichier est intact", yaml, m.Success ? neuf.Remove(m.Index + 14, neuf.Length - yaml.Length) : null);
            Banc.Verifie("GlazeWM : reconnu ensuite, jamais ajouté deux fois", true,
                ConfigOutils.GlazeSuitLesJeux(neuf) && !ConfigOutils.GlazeSuitLesJeux(yaml) && ConfigOutils.AjouteJeuxGlaze(neuf, new[] { "cs2.exe" }) == null);
            // GlazeWM coupe le nom du programme au premier point : « Warframe.x64.exe » devient « Warframe ».
            Banc.Verifie("GlazeWM : nom coupé comme lui, sans « .x64 »", true, m.Success && !motif.Contains("x64"));
            Banc.Egal("GlazeWM : retrait = fichier d'avant, à l'identique", yaml, ConfigOutils.RetireJeuxGlaze(neuf));
            Banc.Verifie("GlazeWM : rien à retirer d'un fichier sans la règle", true, ConfigOutils.RetireJeuxGlaze(yaml) == null);
            string crlf = ConfigOutils.AjouteJeuxGlaze(yaml.Replace("\n", "\r\n"), new[] { "cs2.exe" }) ?? "";
            Banc.Verifie("GlazeWM : fins de ligne du fichier gardées", true, crlf.Length > 0 && !Regex.IsMatch(crlf, @"(?<!\r)\n")
                && ConfigOutils.RetireJeuxGlaze(crlf) == yaml.Replace("\n", "\r\n"));
            foreach (string autre in new[] { "", null, "general: {}\n", "window_rules: []\n", "#window_rules:\n", "window_rules:\n- commands: ['ignore']\n" })
                Banc.Verifie("GlazeWM : fichier inattendu laissé tel quel", true, ConfigOutils.AjouteJeuxGlaze(autre, new[] { "cs2.exe" }) == null);

            // Ouvrir : quatre outils sur neuf restaient introuvables (portables « machine » et installeurs MSI sans icône).
            const string d = @"C:\Menu\";
            string[] liens = { d + "Zebar.lnk", d + "Uninstall GlazeWM.lnk", d + "GlazeWM.lnk", d + "Intel PresentMon.lnk", d + "Désinstaller PresentMon.lnk", d + "Heatmap.lnk" };
            Banc.Egal("raccourci : nom exact", d + "GlazeWM.lnk", ConfigOutils.ChoisirRaccourci("GlazeWM", liens));
            Banc.Egal("raccourci : nom précédé de l'éditeur", d + "Intel PresentMon.lnk", ConfigOutils.ChoisirRaccourci("PresentMon", liens));
            Banc.Verifie("raccourci : jamais un morceau de mot", true, ConfigOutils.ChoisirRaccourci("EA", new[] { d + "Heatmap.lnk", d + "Team.lnk" }) == null);
            Banc.Egal("paquets portables : portée utilisateur et portée machine", @"L\Microsoft\WinGet\Packages|P\WinGet\Packages",
                string.Join("|", ConfigOutils.RacinesPortables("L", "P")));

            string libs = CatalogueTests.Source("LibsForm.cs") ?? "", machine = CatalogueTests.Source("ConfigOutilsMachine.cs") ?? "";
            Banc.Verifie("toute installation passe par la configuration", true, Regex.IsMatch(libs, @"if \(ok\) ConfigOutilsMachine\.ApresInstallation\("));
            Banc.Verifie("détection et ouverture cherchent aux mêmes endroits", true, Regex.Matches(libs, @"ConfigOutils\.RacinesPortables\(").Count >= 1 && libs.Contains("ConfigOutils.ChoisirRaccourci("));
            Banc.Verifie("fichier de l'utilisateur sauvegardé avant modification", true, machine.Contains("File.Copy("));
            // La fenêtre principale n'a pas de journal : ce qui a échoué ou reste à faire doit se lire ici.
            Banc.Verifie("installer, désinstaller et configurer finissent par un bilan à l'écran", true, Regex.Matches(libs, @"Bilan\(""").Count == 3 && !libs.Contains("voir le journal"));
            Banc.Verifie("aucun droit Windows accordé sans clic", true, Regex.IsMatch(machine, @"SurDemande[^\n]*Intel\.PresentMon"));
            Banc.Verifie("une variable déjà réglée par l'utilisateur n'est pas remplacée", true, machine.Contains("YAZI_FILE_ONE"));
        }
    }
}
