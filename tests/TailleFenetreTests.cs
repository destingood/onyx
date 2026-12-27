using System.Drawing;

namespace BTOptimizer.Tests
{
    internal static class TailleFenetreTests
    {
        private static readonly Rectangle Portable = new Rectangle(0, 0, 1366, 728);   // 1366×768 moins la barre des tâches
        private static string T(Rectangle r) { return r.X + "," + r.Y + " " + r.Width + "x" + r.Height; }

        public static void Tout()
        {
            Banc.Titre("Fenêtres sur petit écran");
            var a = TailleFenetre.Ajuste(new Rectangle(100, 20, 916, 907), Size.Empty, Portable, false, 17);
            Banc.Egal("fenêtre fixe trop haute : elle tient, et garde la place de sa barre", "100,0 933x728", T(a.Bornes));
            Banc.Verifie("son contenu défile", true, a.Change && a.Defile);

            a = TailleFenetre.Ajuste(new Rectangle(0, 0, 1096, 799), new Size(936, 739), Portable, true, 17);
            Banc.Egal("fenêtre étirable : réduite", "0,0 1096x728", T(a.Bornes));
            Banc.Egal("sa taille mini ne dépasse plus l'écran", "936x728", a.Mini.Width + "x" + a.Mini.Height);
            Banc.Verifie("elle se replace, sans défilement", true, a.Change && !a.Defile);

            a = TailleFenetre.Ajuste(new Rectangle(40, 30, 576, 689), Size.Empty, Portable, false, 17);
            Banc.Verifie("fenêtre qui tient : rien ne change", true, !a.Change && !a.Defile && T(a.Bornes) == "40,30 576x689");

            a = TailleFenetre.Ajuste(new Rectangle(1300, 0, 1400, 500), Size.Empty, Portable, false, 17);
            Banc.Egal("trop large : ramenée dans l'écran, avec la barre du bas", "0,0 1366x517", T(a.Bornes));
            Banc.Verifie("trop large : elle défile", true, a.Defile);

            a = TailleFenetre.Ajuste(new Rectangle(-1200, 100, 900, 900), Size.Empty, new Rectangle(-1366, 0, 1366, 728), false, 17);
            Banc.Egal("écran de gauche : elle y reste", "-1200,0 917x728", T(a.Bornes));

            a = TailleFenetre.Ajuste(new Rectangle(-5000, -5000, 900, 900), Size.Empty, Portable, false, 17);
            Banc.Egal("fenêtre posée exprès hors de l'écran : jamais ramenée", "-5000,-5000 917x728", T(a.Bornes));

            a = TailleFenetre.Ajuste(new Rectangle(0, 0, 900, 900), Size.Empty, Rectangle.Empty, false, 17);
            Banc.Verifie("écran illisible : rien ne change", true, !a.Change);

            string f = CatalogueTests.Source("Affichage.cs");
            Banc.Verifie("appliqué par la classe commune, avant que Windows ne rabote la fenêtre", true,
                f.Contains("protected override void CreateHandle()") && f.Contains("TailleFenetre.Ajuste("));
        }
    }
}
