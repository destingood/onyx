using System.Collections.Generic;

namespace BTOptimizer.Tests
{
    /// <summary>
    /// Disque qui ne répond plus (événement 129) : Windows l'écrit en simple avertissement, le PC se
    /// fige, et le SMART reste bon. Extraits au format réel de wevtutil.
    /// </summary>
    internal static class BlocagesDisqueTests
    {
        private static string Ev(string fournisseur, int id, string donnee)
        {
            return "<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'><System><Provider Name='" + fournisseur
                 + "'/><EventID Qualifiers='32772'>" + id + "</EventID><Level>3</Level><TimeCreated SystemTime='2026-12-26T01:10:30.2029404Z'/>"
                 + "</System><EventData><Data>" + donnee + "</Data><Binary>0F0018</Binary></EventData></Event>\r\n";
        }

        public static void Tout()
        {
            Banc.Titre("Blocages de disque (événement 129)");

            string xml = Ev("stornvme", 129, @"\Device\RaidPort1") + Ev("stornvme", 129, @"\Device\RaidPort2")
                       + Ev("stornvme", 129, @"\Device\RaidPort1") + Ev("storahci", 129, @"\Device\RaidPort0")
                       + Ev("Microsoft-Windows-Time-Service", 129, "time.windows.com")
                       + Ev("disk", 153, @"\Device\RaidPort1");
            Dictionary<int, int> c = BlocagesDisque.Compte(xml);
            Banc.Verifie("deux blocages sur le port 1", true, c.ContainsKey(1) && c[1] == 2);
            Banc.Verifie("un sur le port 2, un sur le port 0", true, c.ContainsKey(2) && c[2] == 1 && c.ContainsKey(0) && c[0] == 1);
            Banc.Verifie("le 129 du service de temps et les autres numéros ne comptent pas", true, c.Count == 3);
            Banc.Verifie("journal illisible ou vide", true, BlocagesDisque.Compte(null).Count == 0 && BlocagesDisque.Compte("").Count == 0);

            Banc.Egal("modèle NVMe : ni bus ni version", "Lexar SSD NQ710", BlocagesDisque.Modele("NVMe    Lexar SSD NQ710 4513"));
            Banc.Egal("modèle NVMe coupé à 16 caractères", "INTEL SSDPEKNU51", BlocagesDisque.Modele("NVMe    INTEL SSDPEKNU51002C"));
            Banc.Egal("modèle SATA", "Samsung SSD 860 QVO 1TB", BlocagesDisque.Modele("Samsung SSD 860 QVO 1TB "));
            Banc.Verifie("modèle vide", true, BlocagesDisque.Modele("   ") == null && BlocagesDisque.Modele(null) == null);

            var noms = new Dictionary<int, string> { { 1, "Lexar SSD NQ710" } };
            string t = BlocagesDisque.Constat(new Dictionary<int, int> { { 2, 31 }, { 1, 37 } }, noms, 30, false);
            Banc.Verifie("total, durée et disque nommé, le plus touché d'abord", true, t != null && t.Contains("68 fois en 30 jours")
                && t.Contains("Lexar SSD NQ710 : 37") && t.IndexOf("37", System.StringComparison.Ordinal) < t.IndexOf("31", System.StringComparison.Ordinal));
            Banc.Verifie("port sans nom connu : le port est donné", true, t != null && t.Contains("RaidPort2 : 31"));
            Banc.Verifie("la sauvegarde vient en premier conseil", true, t != null && t.Contains("Sauvegarde"));
            Banc.Verifie("ne condamne pas le disque", true, t != null && t.Contains("ne prouve pas"));
            Banc.Verifie("propose de couper la veille NVMe si elle est active", true, t != null && t.Contains("SSD NVMe toujours éveillé"));
            string deja = BlocagesDisque.Constat(new Dictionary<int, int> { { 1, 37 } }, noms, 30, true);
            Banc.Verifie("ne propose pas un réglage déjà en place", true, deja != null && !deja.Contains("SSD NVMe toujours éveillé"));
            Banc.Verifie("un ou deux blocages isolés : rien", true,
                BlocagesDisque.Constat(new Dictionary<int, int> { { 1, 2 } }, noms, 30, false) == null);
            Banc.Verifie("trois : signalé", true, BlocagesDisque.Constat(new Dictionary<int, int> { { 1, 3 } }, noms, 30, false) != null);
            Banc.Verifie("aucun : rien", true, BlocagesDisque.Constat(new Dictionary<int, int>(), noms, 30, false) == null
                && BlocagesDisque.Constat(null, null, 30, false) == null);

            string diag = CatalogueTests.Source("Diagnostics.cs") ?? "";
            Banc.Verifie("le diagnostic lit les blocages", true, diag.Contains("BlocagesDisqueMachine.Constat("));

            // Le médecin des journaux ne demandait que les erreurs : des fiches écrites pour des
            // avertissements (129, WHEA 17 et 19, disque 51 et 153, pilote graphique 4101) ne servaient jamais.
            string ld = CatalogueTests.Source("LogDoctor.cs") ?? "";
            Banc.Verifie("le médecin lit aussi les avertissements utiles", true, ld.Contains("XPathAvertissements(")
                && ld.Contains("Avertissements(\"System\""));
            foreach (string f in new[] { "K(pilote, 129", "K(\"disk\", 11", "K(\"disk\", 154", "K(\"disk\", 157",
                                         "K(\"Microsoft-Windows-Kernel-Processor-Power\", 37", "K(\"nvlddmkm\", 153" })
                Banc.Verifie("fiche " + f.Substring(2), true, ld.Contains(f));
            Banc.Verifie("pilotes NVMe et SATA de Windows suivis", true, ld.Contains("PilotesStockage = { \"stornvme\", \"storahci\""));
        }
    }
}
