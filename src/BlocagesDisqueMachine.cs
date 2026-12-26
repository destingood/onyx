using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace BTOptimizer
{
    /// <summary>Lecture du journal et des ports de stockage pour <see cref="BlocagesDisque"/>. N'écrit rien.</summary>
    internal static class BlocagesDisqueMachine
    {
        private const int Jours = 30;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint QueryDosDevice(string nom, StringBuilder cible, int taille);

        public static string Constat()
        {
            string xpath = "*[System[Level=3 and EventID=129 and TimeCreated[timediff(@SystemTime) <= "
                         + ((long)Jours * 24L * 3600L * 1000L).ToString(CultureInfo.InvariantCulture) + "]]]";
            var r = Sys.Run(Sys.Sys32("wevtutil.exe"), "qe System \"/q:" + xpath + "\" /c:2000 /rd:true /f:xml", 15000);
            if (r.ExitCode != 0) return null;
            Dictionary<int, int> parPort = BlocagesDisque.Compte(r.Output);
            if (parPort.Count == 0) return null;
            return BlocagesDisque.Constat(parPort, Noms(), Jours, VeilleCoupee());
        }

        private static bool VeilleCoupee()
        {
            // Mêmes valeurs que le réglage nvme_veille_off (Tweaks.cs).
            const string disque = "0012ee47-9041-4b5d-9b77-535fba8b1442";
            return Sys.PowerAcEquals(disque, "fc95af4d-40e7-4b6d-835a-56d131dbc80e", 0) == true
                && Sys.PowerAcEquals(disque, "dbc9e238-6de9-49e3-92cd-8c2b4946b472", 0) == true;
        }

        /// <summary>Disques branchés sur chaque RaidPort. Le numéro « Scsi Port N » n'est pas garanti égal à
        /// celui de RaidPort : le lien symbolique ScsiN: donne la vraie correspondance.</summary>
        private static Dictionary<int, string> Noms()
        {
            var noms = new Dictionary<int, string>();
            const string prefixe = "Scsi Port ", cible = @"\Device\RaidPort";
            using (RegistryKey racine = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DEVICEMAP\Scsi"))
            {
                if (racine == null) return noms;
                foreach (string port in racine.GetSubKeyNames())
                {
                    if (!port.StartsWith(prefixe, StringComparison.OrdinalIgnoreCase)) continue;
                    var sb = new StringBuilder(260);
                    int n;
                    if (QueryDosDevice("Scsi" + port.Substring(prefixe.Length) + ":", sb, sb.Capacity) == 0) continue;
                    string lien = sb.ToString();
                    if (!lien.StartsWith(cible, StringComparison.OrdinalIgnoreCase)
                        || !int.TryParse(lien.Substring(cible.Length), NumberStyles.None, CultureInfo.InvariantCulture, out n)) continue;
                    var modeles = new List<string>();
                    using (RegistryKey k = racine.OpenSubKey(port)) Modeles(k, modeles, 0);
                    if (modeles.Count > 0) noms[n] = string.Join(" ou ", modeles);
                }
            }
            return noms;
        }

        private static void Modeles(RegistryKey k, List<string> liste, int profondeur)
        {
            if (k == null || profondeur > 3) return;
            string m = BlocagesDisque.Modele(k.GetValue("Identifier") as string);
            if (m != null && !liste.Contains(m)) liste.Add(m);
            foreach (string s in k.GetSubKeyNames())
                using (RegistryKey sous = k.OpenSubKey(s)) Modeles(sous, liste, profondeur + 1);
        }
    }
}
