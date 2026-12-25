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
    }
}
