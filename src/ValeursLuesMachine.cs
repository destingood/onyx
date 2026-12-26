using System;
using System.Collections.Generic;
using System.IO;

namespace BTOptimizer
{
    /// <summary>Cherche les valeurs de ValeursLues dans les fichiers de ce Windows. Lecture seule, une fois par lancement.</summary>
    internal static class ValeursLuesMachine
    {
        private static readonly Lazy<Dictionary<string, string>> Raisons = new Lazy<Dictionary<string, string>>(Releve);

        public static string Raison(string id)
        {
            string r;
            return id != null && Raisons.Value.TryGetValue(id, out r) ? r : null;
        }

        private static Dictionary<string, string> Releve()
        {
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            var lus = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);   // libérés à la fin : 40 Mo au plus
            var raisons = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> p in ValeursLues.Suivies)
            {
                string r = ValeursLues.Raison(p.Key, (fichier, valeur) =>
                {
                    string chemin = Path.Combine(windows, fichier);
                    byte[] contenu;
                    if (!lus.TryGetValue(chemin, out contenu))
                    {
                        if (!File.Exists(chemin)) return LectureFichier.Absent;
                        try { contenu = ValeursLues.Prepare(File.ReadAllBytes(chemin)); }
                        catch { contenu = null; }   // illisible : ValeursLues laisse alors le réglage proposé
                        lus[chemin] = contenu;
                    }
                    if (contenu == null) return LectureFichier.Illisible;
                    return ValeursLues.Contient(contenu, valeur) ? LectureFichier.AvecLaValeur : LectureFichier.SansLaValeur;
                });
                if (r != null) raisons[p.Key] = r;
            }
            return raisons;
        }
    }
}
