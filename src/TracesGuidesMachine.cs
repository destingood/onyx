using System;
using System.Collections.Generic;
using System.Management;

namespace BTOptimizer
{
    /// <summary>Lecture du registre et des disques pour <see cref="TracesGuides"/>. N'écrit rien.</summary>
    internal static class TracesGuidesMachine
    {
        internal const string Maj = @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate";
        internal const string MajAu = Maj + @"\AU";
        internal const string Uac = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System";
        internal const string DefenderTempsReel = @"SOFTWARE\Policies\Microsoft\Windows Defender\Real-Time Protection";

        /// <summary>PC géré par une entreprise : compte de domaine ou Entra, ou serveur de mises à jour interne.</summary>
        internal static bool Gere()
        {
            return !string.Equals(Environment.UserDomainName, Environment.MachineName, StringComparison.OrdinalIgnoreCase)
                || Sys.IntEquals(Sys.GetMachine(MajAu, "UseWUServer"), 1);
        }

        public static string VersionFigee()
        {
            const string cle = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
            return TracesGuides.VersionFigee(Sys.GetMachine(Maj, "TargetReleaseVersion"),
                Sys.GetMachine(Maj, "TargetReleaseVersionInfo") as string, Sys.GetMachine(cle, "DisplayVersion") as string,
                Sys.GetMachine(cle, "EditionID") as string, Gere());
        }

        public static string CacheCoupe()
        {
            var bus = new Dictionary<string, int>();
            using (var s = new ManagementObjectSearcher(@"root\microsoft\windows\storage", "SELECT DeviceId, BusType FROM MSFT_PhysicalDisk"))
                foreach (ManagementObject mo in s.Get())
                    bus[Convert.ToString(mo["DeviceId"])] = Convert.ToInt32(mo["BusType"]);

            var disques = new List<TracesGuides.Disque>();
            using (var s = new ManagementObjectSearcher("SELECT Index, Model, PNPDeviceID FROM Win32_DiskDrive"))
                foreach (ManagementObject mo in s.Get())
                {
                    int b;
                    if (!bus.TryGetValue(Convert.ToString(mo["Index"]), out b)) continue;
                    object v = Sys.GetMachine(@"SYSTEM\CurrentControlSet\Enum\" + mo["PNPDeviceID"] + @"\Device Parameters\Disk", "UserWriteCacheSetting");
                    disques.Add(new TracesGuides.Disque { Nom = Convert.ToString(mo["Model"]), Bus = b, CacheEcriture = v as int? });
                }
            return TracesGuides.CacheCoupe(disques);
        }
    }
}
