using System;
using System.Collections.Generic;
using System.Globalization;
using System.Management;
using Microsoft.Win32;

namespace BTOptimizer
{
    /// <summary>Lectures du PC pour <see cref="ConstatsJeux"/>. N'écrit rien.</summary>
    internal static class ConstatsJeuxMachine
    {
        private const int Jours = 30;

        public static string ModeTest()
        {
            return ConstatsJeux.ModeTest(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Control", "SystemStartOptions") as string);
        }

        public static string DossiersProteges()
        {
            // 1 = blocage ; 2 et 4 = simple audit ; 3 = secteurs du disque seulement. La stratégie passe avant le choix local.
            const string cle = @"Windows Defender\Windows Defender Exploit Guard\Controlled Folder Access", nom = "EnableControlledFolderAccess";
            object etat = Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\" + cle, nom) ?? Sys.GetMachine(@"SOFTWARE\Microsoft\" + cle, nom);
            if (!Sys.IntEquals(etat, 1)) return null;
            var autorises = new List<string>(); // les noms de valeurs sont les chemins des programmes
            foreach (string racine in new[] { @"SOFTWARE\Policies\Microsoft\", @"SOFTWARE\Microsoft\" })
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(racine + cle + @"\AllowedApplications"))
                    if (k != null) autorises.AddRange(k.GetValueNames());
            string xpath = "*[System[EventID=1123 and TimeCreated[timediff(@SystemTime) <= "
                         + ((long)Jours * 24L * 3600L * 1000L).ToString(CultureInfo.InvariantCulture) + "]]]";
            var r = Sys.Run(Sys.Sys32("wevtutil.exe"), "qe \"Microsoft-Windows-Windows Defender/Operational\" \"/q:" + xpath
                          + "\" /c:500 /rd:true /f:xml", 15000);
            return r.ExitCode != 0 ? null : ConstatsJeux.DossiersProteges(true, ConstatsJeux.ProgrammesBloques(r.Output, autorises), Jours);
        }

        public static string ServicesDeJeux()
        {
            bool xbox = false, services = false;
            using (RegistryKey k = Sys.OuvreUtilisateur(
                @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages"))
            {
                if (k == null) return null;
                foreach (string p in k.GetSubKeyNames())
                {
                    if (p.StartsWith("Microsoft.GamingApp_", StringComparison.OrdinalIgnoreCase)) xbox = true;
                    if (p.StartsWith("Microsoft.GamingServices_", StringComparison.OrdinalIgnoreCase)) services = true;
                }
            }
            object debut = Sys.GetMachine(@"SYSTEM\CurrentControlSet\Services\GamingServices", "Start");
            return ConstatsJeux.ServicesDeJeux(xbox, services, debut is int ? (int)debut : (int?)null);
        }

        /// <summary>Mode de compatibilité et carte économe posés sur l'exécutable d'un jeu installé.</summary>
        public static void ReglagesParJeu(out string compatibilite, out string carte)
        {
            compatibilite = carte = null;
            var couches = new List<KeyValuePair<string, string>>();
            const string layers = @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers";
            foreach (RegistryKey cle in new[] { Sys.OuvreUtilisateur(layers), Registry.LocalMachine.OpenSubKey(layers) })
                foreach (KeyValuePair<string, string> v in Valeurs(cle))
                    if (ConstatsJeux.VersionCompat(v.Value) != null) couches.Add(v);
            var economes = new List<string>();
            foreach (KeyValuePair<string, string> v in Valeurs(Sys.OuvreUtilisateur(@"Software\Microsoft\DirectX\UserGpuPreferences")))
                if (ConstatsJeux.CarteEconome(v.Value)) economes.Add(v.Key);
            if (couches.Count == 0 && economes.Count == 0) return; // évite de chercher les jeux pour rien

            var dossiers = new List<KeyValuePair<string, string>>();
            foreach (GameLibrary.InstalledGame g in GameLibrary.ScanAll())
                dossiers.Add(new KeyValuePair<string, string>(g.Name, g.InstallDir));

            var anciens = new List<string>();
            foreach (KeyValuePair<string, string> c in couches)
            {
                string jeu = ConstatsJeux.JeuDe(c.Key, dossiers);
                string texte = jeu == null ? null : jeu + " (" + ConstatsJeux.VersionCompat(c.Value) + ")";
                if (texte != null && !anciens.Contains(texte)) anciens.Add(texte);
            }
            compatibilite = ConstatsJeux.Compatibilite(anciens);

            var mauvaiseCarte = new List<string>();
            foreach (string exe in economes)
            {
                string jeu = ConstatsJeux.JeuDe(exe, dossiers);
                if (jeu != null && !mauvaiseCarte.Contains(jeu)) mauvaiseCarte.Add(jeu);
            }
            if (mauvaiseCarte.Count > 0) carte = ConstatsJeux.CarteDuJeu(mauvaiseCarte, Cartes());
        }

        public static string MicroBluetooth()
        {
            string enumerateur, nom;
            return AudioTools.MicroParDefaut(out enumerateur, out nom) ? ConstatsJeux.MicroBluetooth(enumerateur, nom) : null;
        }

        private static List<KeyValuePair<string, string>> Valeurs(RegistryKey k)
        {
            var l = new List<KeyValuePair<string, string>>();
            using (k)
                if (k != null)
                    foreach (string n in k.GetValueNames())
                        l.Add(new KeyValuePair<string, string>(n, k.GetValue(n) as string));
            return l;
        }

        /// <summary>Cartes réelles : les écrans virtuels (Parsec, bureau à distance) ne sont pas sur le bus PCI.</summary>
        private static int Cartes()
        {
            int n = 0;
            using (var s = new ManagementObjectSearcher("SELECT PNPDeviceID FROM Win32_VideoController"))
                foreach (ManagementObject mo in s.Get())
                    if ((Convert.ToString(mo["PNPDeviceID"]) ?? "").StartsWith(@"PCI\", StringComparison.OrdinalIgnoreCase)) n++;
            return n;
        }
    }
}
