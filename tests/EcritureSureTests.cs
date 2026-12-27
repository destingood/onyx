using System;
using System.IO;

namespace BTOptimizer.Tests
{
    /// <summary>
    /// <see cref="EcritureSure"/> : une coupure pendant l'enregistrement ne doit jamais laisser un fichier vide
    /// à la place des réglages de l'utilisateur.
    /// </summary>
    internal static class EcritureSureTests
    {
        /// <summary>Ouvre le fichier sans partage, et le relâche après ce délai depuis un autre fil.</summary>
        private static void Tient(string f, int ms)
        {
            var tenu = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.None);
            new System.Threading.Thread(() => { System.Threading.Thread.Sleep(ms); tenu.Dispose(); }).Start();
        }

        public static void Tout()
        {
            Banc.Titre("Enregistrement sûr des données");
            string dossier = Path.Combine(Path.GetTempPath(), "onyx-ecriture-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dossier);
            try
            {
                string f = Path.Combine(dossier, "donnees.txt");
                EcritureSure.Texte(f, "un é");
                Banc.Egal("création", "un é", File.ReadAllText(f));
                EcritureSure.Lignes(f, new[] { "a", "b" });
                Banc.Egal("remplacement", "a|b", string.Join("|", File.ReadAllLines(f)));
                Banc.Verifie("sans marque d'encodage", true, File.ReadAllBytes(f)[0] == (byte)'a');

                bool leve = false;
                using (new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    try { EcritureSure.Texte(f, "perdu"); } catch (Exception) { leve = true; }
                }
                Banc.Verifie("échec signalé à l'appelant", true, leve);
                Banc.Egal("échec : l'ancien contenu reste", "a|b", string.Join("|", File.ReadAllLines(f)));

                // Un antivirus ou l'indexation tient le fichier un instant : l'enregistrement doit attendre, pas abandonner.
                EcritureSure.Texte(f, "avant");
                Tient(f, 60); EcritureSure.Lignes(f, new[] { "apres" });
                Banc.Egal("fichier tenu un instant : enregistré quand même", "apres", string.Join("|", File.ReadAllLines(f)));
                Tient(f, 60); EcritureSure.Efface(f);
                Banc.Verifie("fichier tenu un instant : effacé quand même", false, File.Exists(f));
                EcritureSure.Efface(f);   // déjà absent : sans erreur
                EcritureSure.Texte(f, "a");
                Banc.Egal("aucun fichier temporaire laissé", "1", Directory.GetFiles(dossier).Length.ToString());
            }
            finally { Directory.Delete(dossier, true); }

            foreach (string nom in new[] { "GameHidden", "GamesForm", "Memory", "BadgeStore", "Journal", "ClavierJeuMachine",
                                           "CompetitionMachine", "NetAdapterForm", "NicLatency", "DiscordForm", "RetourMachine" })
                Banc.Verifie(nom + " : enregistrement sûr", true, CatalogueTests.Source(nom + ".cs").Contains("EcritureSure."));
            foreach (string nom in new[] { "WindowBounds", "Winapp2" })
            {
                string src = CatalogueTests.Source(nom + ".cs");
                Banc.Verifie(nom + " : dossier de données d'ONYX", true, src.Contains("AppPaths.File(") && !src.Contains("BaseDirectory"));
            }
        }
    }
}
