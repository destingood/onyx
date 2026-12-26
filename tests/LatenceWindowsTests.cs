using System.Collections.Generic;

namespace BTOptimizer.Tests
{
    /// <summary>
    /// Causes de latence Windows qu'ONYX ne voyait pas : options de démarrage réservées au débogage, DPC threadés
    /// coupés, file de la souris trop petite, câble branché mais trafic par le Wi-Fi, veille des concentrateurs USB.
    /// </summary>
    internal static class LatenceWindowsTests
    {
        public static void Tout()
        {
            Demarrage();
            Registre();
            CableIgnore();
            CarteDesactivee();
            VeilleConcentrateurs();
        }

        private static void Demarrage()
        {
            Banc.Titre("Horloge forcée au démarrage (bcdedit)");
            const string sain = "Chargeur de démarrage Windows\r\n-----------------------------\r\nidentificateur          {current}\r\nnx                      OptIn\r\n";
            Banc.Egal("rien de forcé", "", Liste(sain));
            Banc.Egal("useplatformclock Yes", "useplatformclock", Liste(sain + "useplatformclock        Yes\r\n"));
            Banc.Egal("useplatformclock No : rien", "", Liste(sain + "useplatformclock        No\r\n"));
            Banc.Egal("useplatformtick Yes", "useplatformtick", Liste(sain + "useplatformtick         Yes\r\n"));
            Banc.Egal("tscsyncpolicy Enhanced", "tscsyncpolicy", Liste(sain + "tscsyncpolicy           Enhanced\r\n"));
            Banc.Egal("tscsyncpolicy Legacy", "tscsyncpolicy", Liste(sain + "tscsyncpolicy           Legacy\r\n"));
            Banc.Egal("tscsyncpolicy Default : réglage de Windows", "", Liste(sain + "tscsyncpolicy           Default\r\n"));
            Banc.Egal("les trois ensemble", "useplatformclock,useplatformtick,tscsyncpolicy",
                Liste("tscsyncpolicy Legacy\nuseplatformtick Yes\nuseplatformclock Yes\n"));
            Banc.Egal("sortie vide", "", Liste(""));
            Banc.Egal("sortie absente", "", Liste(null));
        }

        private static string Liste(string sortie) { return string.Join(",", TracesGuides.HorlogeForcee(sortie)); }

        private static void Registre()
        {
            Banc.Titre("DPC threadés et file de la souris");
            Banc.Verifie("ThreadDpcEnable=0 : coupés", true, TracesGuides.DpcThreadesCoupes(0));
            Banc.Verifie("ThreadDpcEnable=1 : rien", false, TracesGuides.DpcThreadesCoupes(1));
            Banc.Verifie("ThreadDpcEnable absent : actifs par défaut", false, TracesGuides.DpcThreadesCoupes(null));

            Banc.Verifie("file à 16 : trop petite", true, TracesGuides.FileEntreeTropPetite(16));
            Banc.Verifie("file à 1", true, TracesGuides.FileEntreeTropPetite(1));
            Banc.Verifie("file à 32 (réglage ONYX) : rien", false, TracesGuides.FileEntreeTropPetite(32));
            Banc.Verifie("file à 100 (Windows) : rien", false, TracesGuides.FileEntreeTropPetite(100));
            Banc.Verifie("file absente : rien", false, TracesGuides.FileEntreeTropPetite(null));
            Banc.Verifie("file à 0 : cas inconnu, on n'accuse pas", false, TracesGuides.FileEntreeTropPetite(0));

            string bilan = CatalogueTests.Source("CheckupForm.cs");
            Banc.Verifie("branchés dans « Réglages néfastes »", true,
                bilan.Contains("DpcThreadesCoupes(),") && bilan.Contains("FileEntreeTropPetite(),") && bilan.Contains("TracesGuides.HorlogeForcee("));
        }

        private static void CableIgnore()
        {
            Banc.Titre("Câble branché, trafic par le Wi-Fi");
            var e = new LienReseau.Etat
            {
                SansFilActif = true, FilairePresent = true, FilaireActif = true, NomFilaire = "Realtek PCIe GbE", NomSansFil = "Wi-Fi 7",
                TraficSansFil = true, FilaireVersInternet = true, MbpsFilaire = 100, MbpsSansFil = 1200
            };
            string v = LienReseau.Verdict(e) ?? "";
            Banc.Verifie("signalé, avec les deux cartes", true, v.Contains("Realtek PCIe GbE") && v.Contains("Wi-Fi 7"));
            Banc.Verifie("les deux vitesses sont données", true, v.Contains("100 Mbit/s") && v.Contains("1200 Mbit/s"));
            Banc.Verifie("câble à 100 Mbit/s : le câble est mis en cause", true, v.Contains("câble abîmé"));
            Banc.Egal("niveau", "1", LienReseau.Niveau(e).ToString());

            e.MbpsFilaire = 1000;
            Banc.Verifie("câble à 1 Gbit/s : pas mis en cause", false, (LienReseau.Verdict(e) ?? "").Contains("câble abîmé"));
            e.MbpsFilaire = 0; e.MbpsSansFil = 0;
            Banc.Verifie("vitesses illisibles : pas de « 0 Mbit/s »", false, (LienReseau.Verdict(e) ?? "0 Mbit/s").Contains("0 Mbit/s"));

            e.TraficSansFil = false;
            Banc.Verifie("le trafic passe par le câble : rien", true, LienReseau.Verdict(e) == null);
            e.TraficSansFil = true; e.FilaireVersInternet = false;
            Banc.Verifie("câble vers un NAS, sans Internet : rien", true, LienReseau.Verdict(e) == null);

            Banc.Verifie("Wi-Fi seul, port sans câble : constat d'avant gardé", true,
                (LienReseau.Verdict(new LienReseau.Etat { SansFilActif = true, FilairePresent = true, NomFilaire = "X" }) ?? "").Contains("sans câble"));
        }

        private static void CarteDesactivee()
        {
            Banc.Titre("Carte Ethernet désactivée ou débranchée");
            // Vu sur un vrai PC : sans câble, Windows rend NetEnabled = faux et le code 0. La carte est activée.
            Banc.Verifie("code 0 : activée, il manque le câble", false, LienReseau.EstDesactivee(0));
            Banc.Verifie("code 22 : désactivée", true, LienReseau.EstDesactivee(22));
            Banc.Verifie("code illisible : on n'accuse pas", false, LienReseau.EstDesactivee(null));
            Banc.Verifie("NetEnabled n'est plus utilisé", false, CatalogueTests.Source("LienReseau.cs").Contains("mo[\"NetEnabled\"]"));
        }

        private static void VeilleConcentrateurs()
        {
            Banc.Titre("Veille des concentrateurs USB");
            Banc.Egal("chemin WMI direct : barres doublées, suffixe _0", @"MSPower_DeviceEnable.InstanceName=""USB\\ROOT_HUB30\\5&18297c0c&0&0_0""",
                VeilleUsb.CheminWmi(@"USB\ROOT_HUB30\5&18297c0c&0&0"));

            Banc.Verifie("tous coupés", true, VeilleUsb.TousCoupes(new List<bool?> { false, false }) == true);
            Banc.Verifie("un seul encore autorisé", true, VeilleUsb.TousCoupes(new List<bool?> { false, true }) == false);
            Banc.Verifie("un concentrateur sans valeur ne se prononce pas", true, VeilleUsb.TousCoupes(new List<bool?> { false, null }) == true);
            Banc.Verifie("rien de lisible : on ne conclut pas", true, VeilleUsb.TousCoupes(new List<bool?> { null }) == null);

            // Seule IdleInWorkingState est lue par le pilote des concentrateurs (USBHUB3, via Wdf01000) ;
            // EnhancedPowerManagementEnabled ne l'est que par hidclass : l'écrire sur un concentrateur ne changeait rien.
            string src = CatalogueTests.Source("UsbPower.cs");
            Banc.Verifie("passe par la case de Windows", true, src.Contains("VeilleUsb.CheminWmi(") && src.Contains("IdleInWorkingState"));
            // Vu sur un vrai PC : « SELECT * FROM MSPower_DeviceEnable » s'arrête en erreur après quelques appareils.
            Banc.Verifie("n'énumère pas toute la classe", false, src.Contains("FROM MSPower_DeviceEnable"));
            Banc.Verifie("n'écrit plus la valeur sans effet", false, src.Contains("SetValue(\"EnhancedPowerManagementEnabled\""));
            Banc.Verifie("« Rétablir » remet la case tout de suite", true, CatalogueTests.Source("EtatOrigineMachine.cs").Contains("UsbPower.Remet("));
        }
    }
}
