using System.Collections.Generic;

namespace BTOptimizer
{
    /// <summary>
    /// Revenir en arrière, partie PURE : ce qu'ONYX a posé, le dernier lot, le bilan affiché.
    /// Le reproche le plus fréquent fait aux optimiseurs est « c'est pire qu'avant et je ne peux
    /// plus revenir » : défaire doit donc viser ce qu'ONYX a changé, ni plus, ni moins.
    /// </summary>
    internal static class Retour
    {
        /// <summary>Tâches planifiées qu'ONYX peut créer (AppAutostart, Sys). La désinstallation les retire toutes.</summary>
        public static readonly string[] Taches = { "ONYXDemarrage", "BTOptimizerGuard", "BTOptimizerOC" };

        /// <summary>Réglages posés par ONYX : union du journal d'état d'origine et de celui des réglages
        /// appliqués, car les réglages posés par une ancienne version ne figurent que dans le second.</summary>
        public static List<string> Poses(IEnumerable<string> origine, IEnumerable<string> appliques)
        {
            var ids = new List<string>();
            Ajoute(ids, origine, null);
            Ajoute(ids, appliques, null);
            return ids;
        }

        /// <summary>
        /// Contenu du « dernier lot » après une application. N'y entre que ce qui a changé : un réglage
        /// déjà en place avant le lot n'a pas à être défait avec lui. Un interrupteur seul s'annule par
        /// lui-même et ne remplace donc pas le lot. <paramref name="cumule"/> : étape d'une même opération.
        /// </summary>
        public static List<string> NouveauLot(IEnumerable<string> precedent, IEnumerable<string> reussis,
                                              ICollection<string> dejaEnPlace, int demandes, bool cumule)
        {
            var avant = new List<string>();
            Ajoute(avant, precedent, null);
            if (demandes < 2 && !cumule) return avant;
            var lot = cumule ? new List<string>(avant) : new List<string>();
            Ajoute(lot, reussis, dejaEnPlace);
            return lot.Count == 0 ? avant : lot;
        }

        /// <summary>Le lot sans ce qui vient d'être rétabli.</summary>
        public static List<string> SansRetablis(IEnumerable<string> lot, IEnumerable<string> retablis)
        {
            var sortis = new List<string>();
            Ajoute(sortis, retablis, null);
            var reste = new List<string>();
            Ajoute(reste, lot, sortis);
            return reste;
        }

        /// <summary>Phrase de fin d'un lot : les chiffres viennent du résultat du moteur, jamais de la demande.</summary>
        public static string Bilan(bool apply, int ok, int ko, string reserves, bool redemarrage, string erreurPreparation)
        {
            if (erreurPreparation != null) return "Rien n'a été modifié : " + erreurPreparation;
            string s = ok > 1 ? "s" : "";
            return ok + " réglage" + s + (apply ? " appliqué" : " rétabli") + s
                 + (ko > 0 ? ", " + ko + " en échec" : "") + reserves + "."
                 + (redemarrage ? " Redémarre le PC pour finir." : "");
        }

        private static void Ajoute(List<string> cible, IEnumerable<string> ids, ICollection<string> sauf)
        {
            if (ids == null) return;
            foreach (string id in ids)
                if (!string.IsNullOrEmpty(id) && !cible.Contains(id) && (sauf == null || !sauf.Contains(id))) cible.Add(id);
        }
    }
}
