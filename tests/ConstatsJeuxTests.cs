using System.Collections.Generic;

namespace BTOptimizer.Tests
{
    /// <summary>
    /// Réglages de Windows qui empêchent un jeu de démarrer, de sauvegarder ou d'utiliser la bonne carte.
    /// Une donnée illisible ne donne jamais de constat.
    /// </summary>
    internal static class ConstatsJeuxTests
    {
        private static string Ev(int id, bool nommes, string dossier, string programme)
        {
            string[] noms = { "Product Name", "Product Version", "Unused", "ID", "Detection Time", "User", "Path", "Process Name" };
            string[] vals = { "Antivirus Microsoft Defender", "4.18", "", "{0}", "2026-12-26T10:00:00Z", "PC\\Joueur", dossier, programme };
            string d = "";
            for (int i = 0; i < noms.Length; i++)
                d += nommes ? "<Data Name='" + noms[i] + "'>" + vals[i] + "</Data>" : "<Data>" + vals[i] + "</Data>";
            return "<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'><System><EventID>" + id
                 + "</EventID></System><EventData>" + d + "</EventData></Event>\r\n";
        }

        public static void Tout()
        {
            Banc.Titre("Windows gêne un jeu (mode test, dossiers protégés, Services de jeux, compatibilité, carte, micro)");

            // Mode test
            string mt = ConstatsJeux.ModeTest(" NOEXECUTE=OPTIN  TESTSIGNING  NOVGA");
            Banc.Verifie("mode test : signalé, avec la commande", true, mt != null && mt.Contains("bcdedit /set testsigning off") && mt.Contains("BitLocker"));
            Banc.Verifie("mode test : minuscules acceptées", true, ConstatsJeux.ModeTest("testsigning") != null);
            Banc.Verifie("mode test : démarrage normal", true, ConstatsJeux.ModeTest(" NOEXECUTE=OPTIN  NOVGA") == null);
            Banc.Verifie("mode test : un mot qui le contient ne suffit pas", true, ConstatsJeux.ModeTest("NOTESTSIGNING TESTSIGNING=OFF") == null);
            Banc.Verifie("mode test : illisible", true, ConstatsJeux.ModeTest(null) == null);

            // Accès contrôlé aux dossiers
            string xml = Ev(1123, true, @"C:\Users\A\Documents\My Games", @"D:\Jeux\Exemple\jeu.exe")
                       + Ev(1123, true, @"C:\Users\A\Documents\My Games", @"D:\Jeux\Exemple\JEU.exe")
                       + Ev(1123, false, @"C:\Users\A\Documents", @"D:\Jeux\Autre\autre.exe")
                       + Ev(1123, true, @"C:\Users\A\Documents", @"C:\Windows\System32\svchost.exe")
                       + Ev(1124, true, @"C:\Users\A\Documents", @"D:\Jeux\Audit\audit.exe");
            Dictionary<string, int> b = ConstatsJeux.ProgrammesBloques(xml);
            Banc.Verifie("dossiers : même programme compté deux fois", true, b.ContainsKey("jeu.exe") && b["jeu.exe"] == 2);
            Banc.Verifie("dossiers : données sans nom lues par position", true, b.ContainsKey("autre.exe"));
            Banc.Verifie("dossiers : Windows et le mode audit ne comptent pas", true, b.Count == 2);
            Dictionary<string, int> reste = ConstatsJeux.ProgrammesBloques(xml, new[] { @"d:\jeux\exemple\JEU.EXE" });
            Banc.Verifie("dossiers : programme autorisé depuis, plus signalé", true, reste.Count == 1 && reste.ContainsKey("autre.exe"));
            Banc.Verifie("dossiers : journal vide", true, ConstatsJeux.ProgrammesBloques(null).Count == 0);
            string dp = ConstatsJeux.DossiersProteges(true, b, 30);
            Banc.Verifie("dossiers : programme nommé, le plus bloqué d'abord", true, dp != null && dp.Contains("jeu.exe (2)")
                && dp.IndexOf("jeu.exe", System.StringComparison.Ordinal) < dp.IndexOf("autre.exe", System.StringComparison.Ordinal));
            Banc.Verifie("dossiers : ONYX ne conseille pas de couper la protection", true, dp != null && dp.Contains("Garde la protection active"));
            Banc.Verifie("dossiers : aucun chemin personnel affiché", true, dp != null && !dp.Contains(@":\"));
            Banc.Verifie("dossiers : protection inactive", true, ConstatsJeux.DossiersProteges(false, b, 30) == null);
            Banc.Verifie("dossiers : aucun blocage", true, ConstatsJeux.DossiersProteges(true, new Dictionary<string, int>(), 30) == null);

            // Services de jeux (Game Pass)
            string sj = ConstatsJeux.ServicesDeJeux(true, false, null);
            Banc.Verifie("Services de jeux : absents alors que l'appli Xbox est là", true, sj != null && sj.Contains("absents"));
            string sd = ConstatsJeux.ServicesDeJeux(true, true, 4);
            Banc.Verifie("Services de jeux : service désactivé", true, sd != null && sd.Contains("désactivé"));
            Banc.Verifie("Services de jeux : en place", true, ConstatsJeux.ServicesDeJeux(true, true, 2) == null);
            Banc.Verifie("Services de jeux : paquet d'un autre compte, service présent", true, ConstatsJeux.ServicesDeJeux(true, false, 2) == null);
            Banc.Verifie("Services de jeux : sans l'appli Xbox, rien à dire", true, ConstatsJeux.ServicesDeJeux(false, false, null) == null
                && ConstatsJeux.ServicesDeJeux(false, true, 4) == null);

            // Mode de compatibilité
            Banc.Egal("compatibilité : Windows 7", "Windows 7", ConstatsJeux.VersionCompat("~ RUNASADMIN WIN7RTM"));
            Banc.Egal("compatibilité : Windows XP", "Windows XP", ConstatsJeux.VersionCompat("WINXPSP3"));
            Banc.Egal("compatibilité : Windows 8", "Windows 8", ConstatsJeux.VersionCompat("~ WIN8RTM"));
            Banc.Verifie("compatibilité : les autres cases ne comptent pas", true, ConstatsJeux.VersionCompat("~ RUNASADMIN HIGHDPIAWARE DISABLEDXMAXIMIZEDWINDOWEDMODE") == null
                && ConstatsJeux.VersionCompat("") == null && ConstatsJeux.VersionCompat(null) == null);
            var dossiers = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("Exemple", @"D:\Jeux\Exemple\"),
                new KeyValuePair<string, string>("Trop large", @"C:\"),
                new KeyValuePair<string, string>("Sans dossier", null),
            };
            Banc.Egal("exécutable rattaché à son jeu", "Exemple", ConstatsJeux.JeuDe(@"d:\jeux\exemple\bin\jeu.exe", dossiers));
            Banc.Egal("dossier écrit avec des barres obliques", "Epic", ConstatsJeux.JeuDe(@"D:\Epic Games\Jeu\jeu.exe",
                new[] { new KeyValuePair<string, string>("Epic", @"D:\Epic Games/Jeu/") }));
            Banc.Verifie("dossier voisin au nom proche", true, ConstatsJeux.JeuDe(@"D:\Jeux\Exemple 2\jeu.exe", dossiers) == null);
            Banc.Verifie("une racine de disque n'est pas un jeu", true, ConstatsJeux.JeuDe(@"C:\outil\outil.exe", dossiers) == null);
            Banc.Verifie("appli du Store sans chemin", true, ConstatsJeux.JeuDe("Microsoft.App_8wekyb3d8bbwe!App", dossiers) == null);
            string mc = ConstatsJeux.Compatibilite(new List<string> { "Exemple (Windows 7)" });
            Banc.Verifie("compatibilité : jeu nommé, vieux jeu épargné", true, mc != null && mc.Contains("Exemple (Windows 7)") && mc.Contains("vieux jeu"));
            Banc.Verifie("compatibilité : rien", true, ConstatsJeux.Compatibilite(new List<string>()) == null && ConstatsJeux.Compatibilite(null) == null);

            // Carte économe
            Banc.Verifie("carte : économie d'énergie", true, ConstatsJeux.CarteEconome("GpuPreference=1;"));
            Banc.Verifie("carte : économie parmi d'autres jetons", true, ConstatsJeux.CarteEconome("AppStatus=1;GpuPreference=1;"));
            Banc.Verifie("carte : performances, automatique ou autre jeton", false, ConstatsJeux.CarteEconome("GpuPreference=2;")
                || ConstatsJeux.CarteEconome("GpuPreference=0;") || ConstatsJeux.CarteEconome("AppStatus=1;")
                || ConstatsJeux.CarteEconome("GpuPreference=1073741824;") || ConstatsJeux.CarteEconome(null));
            var un = new List<string> { "Exemple" };
            string ce = ConstatsJeux.CarteDuJeu(un, 2);
            Banc.Verifie("carte : jeu nommé et réglage à choisir", true, ce != null && ce.Contains("Exemple") && ce.Contains("Hautes performances"));
            Banc.Verifie("carte : une seule carte, sans effet", true, ConstatsJeux.CarteDuJeu(un, 1) == null);
            Banc.Verifie("carte : aucun jeu concerné", true, ConstatsJeux.CarteDuJeu(new List<string>(), 2) == null);

            // Micro d'un casque Bluetooth
            string mb = ConstatsJeux.MicroBluetooth("BTHHFENUM", "Casque X");
            Banc.Verifie("micro Bluetooth : nommé, effet expliqué", true, mb != null && mb.Contains("Casque X") && mb.Contains("mono"));
            Banc.Verifie("micro Bluetooth : sans nom lisible", true, ConstatsJeux.MicroBluetooth("bthhfenum", null) != null);
            Banc.Verifie("micro filaire ou illisible", true, ConstatsJeux.MicroBluetooth("USB", "Micro") == null
                && ConstatsJeux.MicroBluetooth("HDAUDIO", "Micro") == null && ConstatsJeux.MicroBluetooth(null, "Micro") == null);

            // Aucun gain annoncé, et le diagnostic s'en sert vraiment.
            foreach (string t in new[] { mt, dp, sj, sd, mc, ce, mb })
                Banc.Verifie("aucun gain de FPS promis", true, t != null && !t.Contains("FPS"));
            string diag = CatalogueTests.Source("Diagnostics.cs"), machine = CatalogueTests.Source("ConstatsJeuxMachine.cs");
            foreach (string m in new[] { "ModeTest", "DossiersProteges", "ServicesDeJeux", "ReglagesParJeu", "MicroBluetooth" })
                Banc.Verifie("diagnostic branché : " + m, true, diag.Contains("ConstatsJeuxMachine." + m + "("));
            // ONYX lancé avec un autre compte administrateur : c'est le profil du joueur qu'il faut lire.
            Banc.Verifie("profil du joueur, pas celui de l'administrateur", false, machine.Contains("CurrentUser"));
            Banc.Verifie("lecture seule", false, machine.Contains("SetValue") || machine.Contains("Sys.Set") || machine.Contains("CreateSubKey") || machine.Contains("Delete"));
            // PROPVARIANT fait 24 octets en 64 bits : déclaré plus court, Windows écrit par-dessus les variables voisines.
            Banc.Verifie("lecture audio : PropVariant à sa vraie taille", true, CatalogueTests.Source("AudioTools.cs").Contains("[StructLayout(LayoutKind.Explicit, Size = 24)]"));
            string info = CatalogueTests.Source("SystemInfoForm.cs");
            foreach (string k in new[] { "ServicesDeJeux", "SecuriteWindows", "CarteParAppli" })
                Banc.Verifie("bouton relié : " + k, true, info.Contains("case FixKind." + k + ":"));
        }
    }
}
