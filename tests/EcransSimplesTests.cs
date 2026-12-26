using System;

namespace BTOptimizer.Tests
{
    /// <summary>
    /// En-têtes allégés et barres de défilement sombres : lus dans le source, ces écrans ne se compilent
    /// pas dans le banc.
    /// </summary>
    internal static class EcransSimplesTests
    {
        private static string Entre(string src, string debut, string fin)
        {
            int a = src.IndexOf(debut, StringComparison.Ordinal);
            if (a < 0) return "";
            int b = src.IndexOf(fin, a + debut.Length, StringComparison.Ordinal);
            return b < 0 ? src.Substring(a) : src.Substring(a, b - a);
        }

        public static void Tout()
        {
            Banc.Titre("Écrans allégés");
            string tableau = CatalogueTests.Source("DashboardForm.cs");
            string outils = Entre(tableau, "private void AttachPageTools", "private static FpsPage.ToolItem Tool(");
            Banc.Verifie("Mes jeux : les outils sont dans un menu, plus en rangée", true,
                Entre(outils, "case 2:", "break;").Contains("p.SetMenuOutils("));
            Banc.Verifie("Stockage : les outils sont dans un menu, plus en rangée", true,
                Entre(outils, "case 8:", "break;").Contains("p.SetMenuOutils("));

            string jeux = CatalogueTests.Source("PageGames.cs");
            foreach (string nom in new[] { "games-recents", "games-clips", "games-bilan" })
                Banc.Verifie("Mes jeux : plus de bouton séparé " + nom, false, jeux.Contains("\"" + nom + "\""));

            // Une barre blanche au milieu du thème noir : chaque liste défilante passe par la même aide.
            Banc.Verifie("barre sombre : grille des jeux", true,
                Entre(jeux, "class BufferedFlow", "\n}").Contains("Theme.BarresSombres(this)"));
            Banc.Verifie("barre sombre : grille des actus", true,
                Entre(CatalogueTests.Source("PageActus.cs"), "class GrilleActus", "public int Nombre").Contains("Theme.BarresSombres(this)"));
            Banc.Verifie("barre sombre : fenêtres des outils", true,
                Entre(CatalogueTests.Source("Theme.cs"), "private static void Walk(", "foreach (Control ch in c.Controls) Walk(").Contains("BarresSombres(c)"));
        }
    }
}
