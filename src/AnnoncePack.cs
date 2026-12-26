using System.Collections.Generic;

namespace BTOptimizer
{
    /// <summary>Résumé d'un pack avant de l'appliquer, tiré de la sélection réelle. Le texte était écrit en dur
    /// et annonçait encore HAGS et le MPO après leur retrait des préréglages. Logique pure.</summary>
    internal static class AnnoncePack
    {
        private static readonly string[][] Groupes =
        {
            new[] { "souris et USB", "mouse_accel", "souris sans accélération", "usb_suspend", "ports USB sans mise en veille" },
            new[] { "carte graphique et jeux", "gpu_msi", "interruptions MSI", "nv_latency_profile", "profil NVIDIA à faible latence",
                    "game_mode", "Mode Jeu", "windowed_flip", "affichage rapide des jeux fenêtrés" },
            new[] { "processeur", "power_ultimate", "plan Performances ultimes", "x3d_plan_equilibre", "plan Équilibré (X3D)",
                    "proc_min_100", "fréquence minimale à 100 %", "power_throttling", "bridage d'énergie coupé",
                    "games_cpu_priority_high", "jeux compétitifs en priorité haute" },
            new[] { "réseau", "do_bg_bandwidth", "téléchargements de Windows ralentis", "rsc_off", "regroupement RSC coupé", "nic_latency", "carte réseau réactive" },
        };

        public static IEnumerable<string> Ids
        {
            get { foreach (string[] g in Groupes) for (int i = 1; i < g.Length; i += 2) yield return g[i]; }
        }

        /// <summary>Une ligne par sujet présent dans la sélection, rien pour les autres.</summary>
        public static string Lignes(ICollection<string> ids)
        {
            string texte = "";
            foreach (string[] g in Groupes)
            {
                var mots = new List<string>();
                for (int i = 1; i < g.Length; i += 2) if (ids.Contains(g[i])) mots.Add(g[i + 1]);
                if (mots.Count > 0) texte += "• " + g[0] + " : " + string.Join(", ", mots) + "\n";
            }
            return texte;
        }
    }
}
