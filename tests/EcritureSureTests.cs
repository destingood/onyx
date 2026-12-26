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
                Banc.Egal("aucun fichier temporaire laissé", "1", Directory.GetFiles(dossier).Length.ToString());
            }
            finally { Directory.Delete(dossier, true); }

            foreach (string nom in new[] { "GameHidden", "GamesForm", "Memory", "BadgeStore", "Journal", "ClavierJeuMachine",
                                           "CompetitionMachine", "NetAdapterForm", "NicLatency", "DiscordForm" })
                Banc.Verifie(nom + " : enregistrement sûr", true, CatalogueTests.Source(nom + ".cs").Contains("EcritureSure."));
            foreach (string nom in new[] { "WindowBounds", "Winapp2" })
            {
                string src = CatalogueTests.Source(nom + ".cs");
                Banc.Verifie(nom + " : dossier de données d'ONYX", true, src.Contains("AppPaths.File(") && !src.Contains("BaseDirectory"));
            }
        }
    }
}
