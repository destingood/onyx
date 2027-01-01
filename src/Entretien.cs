using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BTOptimizer
{
    /// <summary>Routines d'entretien et dates de leur dernier passage. PUR : la fenêtre « Entretien du PC » et la page web
    /// montrent ainsi la même liste et la même péremption.</summary>
    internal static class Entretien
    {
        /// <summary>Simple repère : passé ce délai, la routine est « à refaire ». Rien n'est bloqué.</summary>
        public const int Jours = 15;

        public sealed class Routine
        {
            /// <summary>Écrit dans bt-entretien.txt : ne jamais renuméroter.</summary>
            public int Id;
            public string Nom, Aide;
            /// <summary>Efface ce que l'utilisateur peut regretter : question avant.</summary>
            public bool Confirme;
            /// <summary>Comprise dans « Tout entretenir ».</summary>
            public bool DansTout;
        }

        public static readonly Routine[] Routines =
        {
            new Routine { Id = 0, Nom = "Nettoyage des fichiers temporaires", DansTout = true,
                Aide = "Temp utilisateur/Windows, cache Windows Update, WER, crash dumps, journaux CBS, caches navigateurs." },
            new Routine { Id = 1, Nom = "Optimisation des disques (TRIM SSD / défrag HDD)", DansTout = true,
                Aide = "defrag /O sur chaque lecteur fixe : RE-TRIM pour les SSD, défragmentation pour les HDD." },
            new Routine { Id = 2, Nom = "Vidage des caches GPU (shaders)",
                Aide = "Shaders NVIDIA (DX/GL), DirectX Windows et AMD. Hors « tout entretenir » : vidés, ils sont recompilés en jeu (saccades). Seulement en cas d'artefacts après une MAJ de pilote." },
            new Routine { Id = 3, Nom = "Suppression de l'historique Windows", DansTout = true, Confirme = true,
                Aide = "Fichiers récents, Jump Lists (y compris épinglés) et cache des miniatures — reconstruits ensuite." },
            new Routine { Id = 4, Nom = "Réparation des fichiers système (DISM + SFC)",
                Aide = "DISM /RestoreHealth puis SFC /scannow — long (10-20 min), à lancer quand des crashs persistent." },
            new Routine { Id = 5, Nom = "Rafraîchissement réseau (DNS + ARP)", DansTout = true,
                Aide = "Vide le cache DNS et le cache ARP — léger, sans coupure ni redémarrage." },
        };

        public static bool Expire(DateTime? quand, DateTime maintenant) { return quand == null || (int)(maintenant - quand.Value).TotalDays >= Jours; }

        public static Dictionary<int, DateTime> Lit(IEnumerable<string> lignes)
        {
            var d = new Dictionary<int, DateTime>();
            foreach (string l in lignes)
            {
                string[] p = l.Split('=');
                int id; DateTime quand;
                if (p.Length == 2 && int.TryParse(p[0], out id) && DateTime.TryParse(p[1], CultureInfo.InvariantCulture, DateTimeStyles.None, out quand)) d[id] = quand;
            }
            return d;
        }

        public static List<string> Ecrit(Dictionary<int, DateTime> dates)
        {
            return dates.Select(kv => kv.Key + "=" + kv.Value.ToString("s", CultureInfo.InvariantCulture)).ToList();
        }

        /// <summary>« 0,2,5 » en numéros de routines ; null si la liste est vide ou si un seul numéro est inconnu.</summary>
        public static List<int> Ids(string texte)
        {
            var r = new SortedSet<int>();
            foreach (string s in (texte ?? "").Split(','))
            {
                int id;
                if (!int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out id) || !Routines.Any(x => x.Id == id)) return null;
                r.Add(id);
            }
            return r.ToList();
        }
    }
}
