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

        private static string Hors(bool portable, bool nvidia)
        {
            var ids = new System.Collections.Generic.List<string>(GardeMateriel.HorsPrereglages(portable, nvidia));
            ids.Sort(StringComparer.Ordinal);
            return string.Join(" ", ids);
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

            // Recommandé et eSport étaient cochés tels quels : un portable recevait le plan le plus gourmand,
            // et un PC sans carte NVIDIA un profil NVIDIA compté comme appliqué.
            Banc.Egal("PC fixe avec NVIDIA : les préréglages restent entiers", "", Hors(false, true));
            Banc.Egal("PC fixe sans NVIDIA : pas de profil NVIDIA", "nv_latency_profile", Hors(false, false));
            Banc.Egal("portable : rien qui vide la batterie",
                "cpu_unpark_cores disk_timeout_off pcie_aspm_off power_throttling power_ultimate usb_suspend", Hors(true, true));
            foreach (string id in Hors(true, false).Split(' '))
                Banc.Verifie(id + " : existe au catalogue", true, CatalogueTests.BlocDe(cat, id) != "");
            Banc.Verifie("portable : fréquence minimale à 100 % gardée (décision du 24/11/2026)", false, Hors(true, true).Contains("proc_min_100"));

            var plan = new Tweak { Id = "power_ultimate", Recommended = true, Esport = true, Desc = "Plan." };
            var souris = new Tweak { Id = "mouse_accel", Recommended = true, Esport = true, Desc = "Souris." };
            var liste = new System.Collections.Generic.List<Tweak> { plan, souris };
            GardeMateriel.Marque(liste, false, true);
            Banc.Verifie("PC fixe : rien ne change", true, plan.Recommended && plan.Esport && plan.Desc == "Plan.");
            GardeMateriel.Marque(liste, true, true);
            Banc.Verifie("portable : hors des deux préréglages", false, plan.Recommended || plan.Esport);
            Banc.Verifie("portable : la fiche dit pourquoi", true, plan.Desc.StartsWith("Plan.") && plan.Desc.Contains("portable"));
            Banc.Verifie("portable : le réglage reste activable à la main", true, plan.HorsPortee == null);
            Banc.Verifie("portable : les autres réglages ne bougent pas", true, souris.Recommended && souris.Esport && souris.Desc == "Souris.");
            Banc.Verifie("la règle est posée au catalogue, donc pour tous les écrans", true, cat.Contains("GardeMateriel.Marque(list, "));

            string mat = CatalogueTests.Source("Hardware.cs") ?? "";
            Banc.Verifie("Auto suit la même règle", true, mat.Contains("GardeMateriel.HorsPrereglages(hw.IsLaptop, nvidia)"));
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
