using System.Collections.Generic;

namespace BTOptimizer
{
    /// <summary>
    /// Ce qu'un préréglage ne doit pas couper parce que CE PC s'en sert. Une seule règle pour Auto et
    /// Benchmark : le second partait de tout le catalogue et coupait l'impression sur un PC avec imprimante.
    /// Fonction pure.
    /// </summary>
    internal static class GardeMateriel
    {
        public static List<string> AEcarter(bool bluetooth, bool imprimante, bool tactile)
        {
            var ids = new List<string>();
            if (!bluetooth) ids.Add("audio_bt_absolute_volume_off");   // sans objet
            if (imprimante) ids.AddRange(new[] { "spooler_off", "printnotify_off" });
            if (tactile) ids.AddRange(new[] { "sensor_service_off", "displayenhancement_off", "tablet_service_off" });
            return ids;
        }

        // Microsoft ne propose pas Performances ultimes aux PC sur batterie (blog Windows Insider, build 17101). Les autres
        // gardent éveillés le processeur, les bus et les disques, ou valent aussi hors secteur. proc_min_100 n'y est
        // pas : il n'écrit que la valeur « sur secteur » et reste dans tous les préréglages (décision du 24/11/2026).
        private static readonly string[] SurBatterie =
        {
            "power_ultimate", "power_throttling", "usb_suspend", "pcie_aspm_off", "disk_timeout_off", "cpu_unpark_cores"
        };

        private const string NotePortable = " Sur un PC portable, non coché d'office : la batterie se vide plus vite et le PC chauffe davantage.";
        private const string NoteNvidia = " Non coché d'office : aucun pilote NVIDIA sur ce PC.";

        /// <summary>Ce que Recommandé et eSport ne cochent pas sur ce PC. Le réglage reste activable à la main.</summary>
        public static List<string> HorsPrereglages(bool portable, bool nvidia)
        {
            var ids = new List<string>();
            if (portable) ids.AddRange(SurBatterie);
            if (!nvidia) ids.Add("nv_latency_profile");   // il ne ferait rien et serait compté comme appliqué
            return ids;
        }

        /// <summary>Pose la règle sur le catalogue : une dizaine d'écrans lisent Recommended et Esport directement.</summary>
        public static void Marque(IEnumerable<Tweak> tous, bool portable, bool nvidia)
        {
            List<string> hors = HorsPrereglages(portable, nvidia);
            foreach (Tweak t in tous)
            {
                if (!hors.Contains(t.Id) || !(t.Recommended || t.Esport)) continue;
                t.Recommended = false;
                t.Esport = false;
                t.Desc += t.Id == "nv_latency_profile" ? NoteNvidia : NotePortable;
            }
        }
    }
}
