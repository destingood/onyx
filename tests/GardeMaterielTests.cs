using System;

namespace BTOptimizer.Tests
{
    /// <summary>Aucun préréglage ne coupe ce dont ce PC se sert (imprimante, Bluetooth, écran tactile, Xbox, radios).</summary>
    internal static class GardeMaterielTests
    {
        private static string Ecarte(bool bluetooth, bool imprimante, bool tactile)
        {
            return string.Join(" ", GardeMateriel.AEcarter(bluetooth, imprimante, tactile));
        }

        public static void Tout()
        {
            Banc.Titre("Préréglages : ne pas couper ce dont le PC se sert");
            Banc.Egal("rien de branché : rien à protéger", "audio_bt_absolute_volume_off", Ecarte(false, false, false));
            Banc.Egal("Bluetooth présent : le réglage du casque a un sens", "", Ecarte(true, false, false));
            Banc.Egal("imprimante : l'impression reste", "spooler_off printnotify_off", Ecarte(true, true, false));
            Banc.Egal("écran tactile : tactile et capteurs restent", "sensor_service_off displayenhancement_off tablet_service_off", Ecarte(true, false, true));

            string cat = CatalogueTests.Source("Tweaks.cs") ?? "";
            foreach (string id in Ecarte(false, true, true).Split(' '))
                Banc.Verifie(id + " : existe au catalogue", true, CatalogueTests.BlocDe(cat, id) != "");

            string mat = CatalogueTests.Source("Hardware.cs") ?? "";
            string bench = mat.Substring(Math.Max(0, mat.IndexOf("HashSet<string> BenchmarkIds(", StringComparison.Ordinal)));
            Banc.Verifie("Benchmark : tient compte du matériel", true, bench.Contains("GardeMateriel.AEcarter("));
            string auChoix = System.Text.RegularExpressions.Regex.Match(mat, @"AuChoix =\s*\{[^}]*\}").Value;
            // Services Xbox : Game Pass et jeux du Store. RmSvc : Wi-Fi et Bluetooth d'un portable. Stockage et
            // recherche : déjà interdits au mode Auto. Turbo agressif : dans aucun préréglage (décision du 26/11/2026).
            foreach (string id in new[] { "xbox_services_off", "rmsvc_off", "msi_storage", "wsearch_off",
                                          "cpu_boost_aggressive", "cpu_perf_boost_aggressive" })
                Banc.Verifie(id + " : dans aucun préréglage", true, auChoix.Contains("\"" + id + "\""));
            Banc.Verifie("services Xbox : la manette est citée", true, CatalogueTests.BlocDe(cat, "xbox_services_off").Contains("manette"));
        }
    }
}
