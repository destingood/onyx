namespace BTOptimizer.Tests
{
    /// <summary>
    /// Table des problèmes connus : une mise à jour Windows précise associée à un pilote trop
    /// ancien. Lecture seule ; chaque entrée se tait dès qu'une condition manque.
    /// </summary>
    internal static class ProblemesConnusTests
    {
        private const string Rtx = "NVIDIA GeForce RTX 4080 SUPER";

        public static void Tout()
        {
            Banc.Titre("Problèmes connus (mise à jour Windows + pilote)");

            // ---- Version NVIDIA lue dans la version Windows du pilote
            Banc.Verifie("32.0.15.8194 = 581.94", true, ProblemesConnus.VersionNvidia("32.0.15.8194") == 58194);
            Banc.Verifie("32.0.16.2101 = 621.01", true, ProblemesConnus.VersionNvidia("32.0.16.2101") == 62101);
            Banc.Verifie("31.0.15.5222 = 552.22", true, ProblemesConnus.VersionNvidia("31.0.15.5222") == 55222);
            Banc.Verifie("version illisible : -1", true, ProblemesConnus.VersionNvidia("abc") == -1);
            Banc.Verifie("version absente : -1", true, ProblemesConnus.VersionNvidia(null) == -1);
            Banc.Verifie("trop peu de chiffres : -1", true, ProblemesConnus.VersionNvidia("1.2") == -1);

            // ---- KB5066835 (octobre 2025, builds 26100.6899 et 26200.6899) + NVIDIA avant 581.94
            string k = ProblemesConnus.Constat(26200, 6899, Rtx, "32.0.15.8180");
            Banc.Verifie("25H2 avec KB5066835 + pilote 581.80 : signalé, KB et pilote correctif nommés", true,
                k != null && k.Contains("KB5066835") && k.Contains("581.94"));
            Banc.Verifie("24H2 avec KB5066835 + pilote ancien : signalé", true,
                ProblemesConnus.Constat(26100, 7000, Rtx, "32.0.15.8180") != null);
            Banc.Verifie("pilote 581.94 : rien", true, ProblemesConnus.Constat(26200, 6899, Rtx, "32.0.15.8194") == null);
            Banc.Verifie("pilote plus récent (621.01) : rien", true, ProblemesConnus.Constat(26200, 9974, Rtx, "32.0.16.2101") == null);
            Banc.Verifie("Windows avant la mise à jour (6898) : rien", true, ProblemesConnus.Constat(26200, 6898, Rtx, "32.0.15.8180") == null);
            Banc.Verifie("Windows 23H2 : rien", true, ProblemesConnus.Constat(22631, 9999, Rtx, "32.0.15.8180") == null);
            Banc.Verifie("carte AMD : rien", true, ProblemesConnus.Constat(26200, 6899, "AMD Radeon RX 7900 XT", "32.0.15.8180") == null);
            Banc.Verifie("pilote illisible : rien (pas d'affirmation sans lecture)", true,
                ProblemesConnus.Constat(26200, 6899, Rtx, "") == null);

            // ---- Souris saccadée dans certains jeux : corrigé par KB5127648 (13/10/2026, révision 9711)
            string s = ProblemesConnus.SourisSaccadee(26200, 9710);
            Banc.Verifie("souris saccadée : 25H2 avant 9711, signalé, KB nommée", true, s != null && s.Contains("KB5127648"));
            Banc.Verifie("souris saccadée : 24H2 et 26H2 avant 9711, signalé", true,
                ProblemesConnus.SourisSaccadee(26100, 8000) != null && ProblemesConnus.SourisSaccadee(26300, 9000) != null);
            Banc.Verifie("souris saccadée : mise à jour en place, rien", true, ProblemesConnus.SourisSaccadee(26300, 9711) == null);
            Banc.Verifie("souris saccadée : autre version de Windows, rien", true,
                ProblemesConnus.SourisSaccadee(22631, 100) == null && ProblemesConnus.SourisSaccadee(28000, 100) == null);
            Banc.Verifie("souris saccadée : révision illisible, rien", true, ProblemesConnus.SourisSaccadee(26200, 0) == null);

            // ---- Pilotes NVIDIA 621.14 et 621.24 : journal réécrit sans arrêt sur le SSD (défaut 7116722)
            string e = ProblemesConnus.EcrituresNvidia(Rtx, "32.0.16.2124");
            Banc.Verifie("écritures NVIDIA : 621.24 signalé, pilote correctif et fichier nommés", true,
                e != null && e.Contains("621.24") && e.Contains("621.40") && e.Contains("nvlog.nvlgstg"));
            Banc.Verifie("écritures NVIDIA : 621.14 signalé", true, ProblemesConnus.EcrituresNvidia(Rtx, "32.0.16.2114") != null);
            Banc.Verifie("écritures NVIDIA : 621.01 (avant le défaut), rien", true, ProblemesConnus.EcrituresNvidia(Rtx, "32.0.16.2101") == null);
            Banc.Verifie("écritures NVIDIA : 621.35 et 621.40 corrigés, rien", true,
                ProblemesConnus.EcrituresNvidia(Rtx, "32.0.16.2135") == null && ProblemesConnus.EcrituresNvidia(Rtx, "32.0.16.2140") == null);
            Banc.Verifie("écritures NVIDIA : autre carte ou version illisible, rien", true,
                ProblemesConnus.EcrituresNvidia("AMD Radeon RX 7900 XT", "32.0.16.2124") == null
                && ProblemesConnus.EcrituresNvidia(null, "32.0.16.2124") == null
                && ProblemesConnus.EcrituresNvidia(Rtx, "") == null);

            // ---- Adrenalin 26.12.1 : vidéos en boucle sur RX 6000 et 7000 (signalements de joueurs)
            string v = ProblemesConnus.VideoAmd("AMD Radeon RX 7900 XTX", "26.12.1");
            Banc.Verifie("vidéo AMD : 26.12.1 sur RX 7900 XTX, signalé, présenté comme non confirmé", true,
                v != null && v.Contains("26.11.2") && v.Contains("signalent") && v.Contains("AMD ne l'a pas"));
            Banc.Verifie("vidéo AMD : RX 6600 XT signalé", true, ProblemesConnus.VideoAmd("AMD Radeon RX 6600 XT", "26.12.1") != null);
            Banc.Verifie("vidéo AMD : autre version, rien", true,
                ProblemesConnus.VideoAmd("AMD Radeon RX 7900 XTX", "26.11.2") == null
                && ProblemesConnus.VideoAmd("AMD Radeon RX 7900 XTX", "26.12.10") == null
                && ProblemesConnus.VideoAmd("AMD Radeon RX 7900 XTX", null) == null);
            Banc.Verifie("vidéo AMD : RX 9070 XT, RX 580 ou NVIDIA, rien", true,
                ProblemesConnus.VideoAmd("AMD Radeon RX 9070 XT", "26.12.1") == null
                && ProblemesConnus.VideoAmd("Radeon RX 580 Series", "26.12.1") == null
                && ProblemesConnus.VideoAmd(Rtx, "26.12.1") == null
                && ProblemesConnus.VideoAmd(null, "26.12.1") == null);

            // ---- Service de saisie coupé : la recherche de Windows 10 n'accepte plus le clavier
            string c = ProblemesConnus.SaisieCoupee(19045, 4);
            Banc.Verifie("saisie coupée : Windows 10, signalé, réglage nommé", true, c != null && c.Contains("clavier tactile"));
            Banc.Verifie("saisie coupée : Windows 11 21H2, signalé", true, ProblemesConnus.SaisieCoupee(22000, 4) != null);
            Banc.Verifie("saisie coupée : service à la demande ou absent, rien", true,
                ProblemesConnus.SaisieCoupee(19045, 3) == null && ProblemesConnus.SaisieCoupee(19045, -1) == null);
            Banc.Verifie("saisie coupée : Windows 11 22H2 et plus, rien", true, ProblemesConnus.SaisieCoupee(22621, 4) == null);
            string diag = CatalogueTests.Source("Diagnostics.cs");
            Banc.Verifie("le diagnostic affiche les deux constats", true,
                diag.Contains("ProblemesConnus.SourisSaccadee(") && diag.Contains("ProblemesConnus.SaisieCoupee("));

            Banc.Verifie("le diagnostic affiche les constats de pilote NVIDIA et AMD", true,
                diag.Contains("ProblemesConnus.EcrituresNvidia(") && diag.Contains("ProblemesConnus.VideoAmd("));
            Banc.Verifie("Copilote : échec 0x800f081f de la mise à jour de décembre 2026, réparation nommée", true,
                CatalogueTests.Source("KnowledgeBase.cs").Contains("0x800f081f"));

            // ---- Vitesse du processeur mal affichée depuis KB5132057 : expliquée par le Copilote
            Banc.Verifie("Copilote : vitesse du processeur mal affichée, KB nommée", true,
                CatalogueTests.Source("KnowledgeBase.cs").Contains("KB5132057"));

            // ---- Gigabyte Control Center en arrière-plan (mesuré sur la machine de test, 24/11/2026)
            const string Gcc = @"C:\Program Files\GIGABYTE\Control Center\GCC.exe";
            string g = ProblemesConnus.LogicielCarteMere(new[] { "explorer", "GCC" }, new[] { @"C:\Windows\explorer.exe", Gcc });
            Banc.Verifie("GCC.exe de Gigabyte en cours : signalé, nommé, avec la mesure et le conseil", true,
                g != null && g.Contains("Gigabyte Control Center") && g.Contains("51,5 ms") && g.Contains("Ferme-le"));
            Banc.Verifie("nom donné avec .exe : signalé aussi", true,
                ProblemesConnus.LogicielCarteMere(new[] { "gcc.exe" }, new[] { Gcc.ToLowerInvariant() }) != null);
            Banc.Verifie("gcc.exe du compilateur GNU : rien", true,
                ProblemesConnus.LogicielCarteMere(new[] { "gcc" }, new[] { @"C:\msys64\mingw64\bin\gcc.exe" }) == null);
            Banc.Verifie("GCC au chemin illisible : rien (pas d'affirmation sans lecture)", true,
                ProblemesConnus.LogicielCarteMere(new[] { "GCC" }, new string[] { null }) == null);
            Banc.Verifie("GCC sans liste de chemins : rien", true,
                ProblemesConnus.LogicielCarteMere(new[] { "GCC" }, null) == null);
            Banc.Verifie("aucun processus Gigabyte : rien", true,
                ProblemesConnus.LogicielCarteMere(new[] { "explorer" }, new[] { @"C:\Windows\explorer.exe" }) == null);
            Banc.Verifie("liste absente : rien", true, ProblemesConnus.LogicielCarteMere(null, null) == null);
        }
    }
}
