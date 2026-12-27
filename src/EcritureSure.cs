using System;
using System.Collections.Generic;
using System.IO;

namespace BTOptimizer
{
    /// <summary>
    /// Enregistre un fichier de données sans jamais laisser une version coupée : on écrit à côté, puis on remplace
    /// d'un coup. Une coupure de courant pendant File.WriteAllText laisse sinon un fichier vide, donc des réglages perdus.
    /// Lève comme File.WriteAllText : l'appelant décide quoi dire.
    /// </summary>
    internal static class EcritureSure
    {
        public static void Texte(string chemin, string texte) { Remplace(chemin, tmp => File.WriteAllText(tmp, texte)); }

        public static void Lignes(string chemin, IEnumerable<string> lignes) { Remplace(chemin, tmp => File.WriteAllLines(tmp, lignes)); }

        /// <summary>Efface le fichier ; sans erreur s'il n'existe pas.</summary>
        public static void Efface(string chemin) { Insiste(() => File.Delete(chemin)); }

        /// <summary>Recommence pendant 150 ms au plus : un antivirus ou l'indexation de Windows tient souvent un fichier
        /// juste après son écriture. Au-delà, l'erreur remonte à l'appelant.</summary>
        public static void Insiste(Action geste)
        {
            for (int attente = 10; ; attente *= 2)
            {
                try { geste(); return; }
                catch (Exception ex) when (attente <= 80 && (ex is IOException || ex is UnauthorizedAccessException)) { System.Threading.Thread.Sleep(attente); }
            }
        }

        private static void Remplace(string chemin, Action<string> ecrit)
        {
            string tmp = chemin + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp";   // deux enregistrements à la fois ne se mélangent pas
            try
            {
                ecrit(tmp);
                Insiste(() => File.Move(tmp, chemin, true));
            }
            catch
            {
                try { File.Delete(tmp); } catch { }   // l'erreur d'origine compte, pas ce reste
                throw;
            }
        }
    }
}
