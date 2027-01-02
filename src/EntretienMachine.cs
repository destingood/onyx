using System;
using System.Collections.Generic;
using System.IO;

namespace BTOptimizer
{
    /// <summary>Exécute les routines d'<see cref="Entretien"/> et note leur date (bt-entretien.txt).</summary>
    internal static class EntretienMachine
    {
        private static string Chemin { get { return AppPaths.File("bt-entretien.txt"); } }
        private static readonly object _verrou = new object();

        public static Dictionary<int, DateTime> Dates()
        {
            try { if (File.Exists(Chemin)) return Entretien.Lit(File.ReadAllLines(Chemin)); }
            catch (Exception ex) { JournalTechnique.Echec("Entretien : dates illisibles", ex); }
            return new Dictionary<int, DateTime>();
        }

        /// <summary>Lance une routine et note sa date. Lève l'erreur de la routine : une date n'est notée qu'après une réussite.</summary>
        public static void Lance(int id, Action<string, int> log)
        {
            switch (id)
            {
                case 0: Vide("temp", log); break;
                case 1: Sys.OptimizeDrives(log); break;
                case 2: Vide("gpu", log); break;
                case 3: Vide("history", log); break;
                case 4: Sys.RepairWindows(log); break;
                case 5: Sys.NetworkRefresh(log); break;
                default: throw new ArgumentOutOfRangeException("id");
            }
            try
            {
                lock (_verrou)
                {
                    Dictionary<int, DateTime> d = Dates();
                    d[id] = DateTime.Now;
                    EcritureSure.Lignes(Chemin, Entretien.Ecrit(d));
                }
            }
            catch (Exception ex) { JournalTechnique.Echec("Entretien : date non notée", ex); }   // la routine a réussi, seule sa date manque
        }

        /// <summary>Vide les cibles de nettoyage d'un groupe donné (temp / gpu / history).</summary>
        private static void Vide(string groupe, Action<string, int> log)
        {
            int fichiers = 0;
            long mo = 0;
            foreach (Sys.CleanTarget t in Sys.CleanTargets())
            {
                if (t.Kind != groupe) continue;
                mo += t.SizeMB;
                fichiers += Sys.CleanTargetNow(t, log);
            }
            // Un fichier ouvert reste en place : la taille annoncée est celle qui a disparu, relue après coup.
            foreach (Sys.CleanTarget t in Sys.CleanTargets()) if (t.Kind == groupe) mo -= t.SizeMB;
            mo = Math.Max(0, mo);
            Nettoyes.Libere(mo * 1048576);
            log("Groupe « " + groupe + " » : " + fichiers + " fichier(s), ≈ " + mo.ToString("N0") + " Mo libérés.", 1);
        }
    }
}
