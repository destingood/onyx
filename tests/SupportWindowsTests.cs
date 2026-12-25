using System;

namespace BTOptimizer.Tests
{
    /// <summary>Fin des mises à jour de Windows : dates de Microsoft, par version et par édition.</summary>
    internal static class SupportWindowsTests
    {
        private static readonly DateTime Jour = new DateTime(2026, 12, 26);

        private static bool Signale(int build, int ubr, string edition) { return SupportWindows.Constat(build, ubr, edition, Jour) != null; }

        public static void Tout()
        {
            Banc.Titre("Fin des mises à jour de Windows");

            Banc.Verifie("11 26H2 Pro : rien", false, Signale(26300, 10253, "Professional"));
            Banc.Verifie("11 25H2 Famille : rien", false, Signale(26200, 10253, "Core"));
            Banc.Verifie("11 24H2 Famille : signalé", true, Signale(26100, 10253, "Core"));
            Banc.Verifie("11 24H2 Pro Éducation : signalé", true, Signale(26100, 10253, "ProfessionalEducation"));
            Banc.Verifie("11 24H2 Entreprise : encore suivi", false, Signale(26100, 10253, "Enterprise"));
            Banc.Verifie("11 LTSC 2024 : encore suivi", false, Signale(26100, 10253, "IoTEnterpriseS"));
            Banc.Verifie("11 23H2 Entreprise : signalé", true, Signale(22631, 6000, "Enterprise"));
            Banc.Verifie("11 21H2 Famille : signalé", true, Signale(22000, 3000, "Core"));

            Banc.Verifie("10 22H2 sans programme prolongé : signalé", true, Signale(19045, 6466, "Core"));
            Banc.Verifie("10 22H2 avec une mise à jour prolongée : rien", false, Signale(19045, 6575, "Core"));
            Banc.Verifie("10 22H2, programme prolongé terminé : signalé", true,
                SupportWindows.Constat(19045, 7943, "Core", new DateTime(2027, 10, 13)) != null);
            Banc.Verifie("10 22H2 Entreprise : programme prolongé de trois ans", true,
                SupportWindows.Constat(19045, 7943, "Enterprise", new DateTime(2027, 10, 13)) == null);
            Banc.Verifie("version Insider inconnue : rien", false, Signale(26220, 7000, "Core"));
            Banc.Verifie("10 21H2 Famille : demande d'abord la 22H2", true,
                (SupportWindows.Constat(19044, 6456, "Core", Jour) ?? "").Contains("22H2"));
            Banc.Verifie("10 LTSC 2021 : suivi jusqu'au 12/01/2027", false, Signale(19044, 7943, "EnterpriseS"));
            Banc.Verifie("10 LTSC 2021, après le 12/01/2027 : signalé", true,
                SupportWindows.Constat(19044, 7943, "EnterpriseS", new DateTime(2027, 1, 13)) != null);
            Banc.Verifie("10 LTSC 2021 IoT : suivi jusqu'en 2032", true,
                SupportWindows.Constat(19044, 7943, "IoTEnterpriseS", new DateTime(2027, 1, 13)) == null);

            // Le jour de la dernière mise à jour compte encore.
            Banc.Verifie("24H2, dernier jour : rien", true, SupportWindows.Constat(26100, 0, "Core", new DateTime(2026, 10, 13)) == null);

            Banc.Verifie("build illisible : rien", false, Signale(0, 0, "Core"));
            Banc.Verifie("édition illisible : rien", false, Signale(26100, 0, ""));
            Banc.Verifie("Server : rien", false, Signale(20348, 0, "ServerStandard"));
            Banc.Verifie("aucun gain de FPS promis", true, SupportWindows.Constat(26100, 0, "Core", Jour).Contains("ne change pas tes FPS"));
        }
    }
}
