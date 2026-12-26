using System.Collections.Generic;

namespace BTOptimizer.Tests
{
    /// <summary>Le message d'un pack n'annonce que ce que la sélection contient.</summary>
    internal static class AnnoncePackTests
    {
        public static void Tout()
        {
            Banc.Titre("Annonce des packs");
            string src = CatalogueTests.Source("Tweaks.cs") ?? "";
            foreach (string id in AnnoncePack.Ids)
                Banc.Verifie("annonce, " + id + " : existe au catalogue", true, CatalogueTests.BlocDe(src, id) != "");

            Banc.Egal("sélection vide : rien d'annoncé", "", AnnoncePack.Lignes(new List<string>()));
            Banc.Egal("un seul réglage : une seule ligne", "• souris et USB : souris sans accélération\n",
                AnnoncePack.Lignes(new List<string> { "mouse_accel" }));
            string deux = AnnoncePack.Lignes(new List<string> { "gpu_msi", "game_mode", "proc_min_100" });
            Banc.Egal("regroupé par sujet, dans l'ordre", "• carte graphique et jeux : interruptions MSI, Mode Jeu\n• processeur : fréquence minimale à 100 %\n", deux);
            Banc.Verifie("plan : Équilibré annoncé sur X3D, jamais Performances", true,
                AnnoncePack.Lignes(new List<string> { "x3d_plan_equilibre" }).Contains("plan Équilibré (X3D)")
                && !AnnoncePack.Lignes(new List<string> { "x3d_plan_equilibre" }).Contains("ultimes"));
            Banc.Egal("réglage non décrit : ignoré", "", AnnoncePack.Lignes(new List<string> { "inconnu" }));
        }
    }
}
