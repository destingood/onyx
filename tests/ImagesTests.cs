using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

namespace BTOptimizer.Tests
{
    /// <summary>Images de Jeux, Actus et Bons plans : décodage Rust, cache mémoire borné, échecs réessayés, purge du disque.</summary>
    internal static class ImagesTests
    {
        public static void Tout()
        {
            Banc.Titre("Images : cache mémoire borné");
            var c = new CacheBorne<string, string>(100);
            c.Ajoute("a", "A", 40); c.Ajoute("b", "B", 40);
            string v;
            Banc.Verifie("présent", true, c.Lit("a", out v) && v == "A");
            c.Ajoute("c", "C", 40);
            Banc.Verifie("le moins récemment lu sort en premier", true, !c.Lit("b", out v) && c.Lit("a", out v) && c.Lit("c", out v));
            c.Ajoute("a", "A2", 10);
            Banc.Verifie("remplacer ne compte pas deux fois", true, c.Lit("a", out v) && v == "A2" && c.Total == 50);
            c.Ajoute("énorme", "E", 500);
            Banc.Verifie("une image plus grosse que le plafond reste affichable, seule", true, c.Lit("énorme", out v) && c.Nombre == 1);

            Banc.Titre("Images : un échec se réessaie");
            var t0 = new DateTime(2026, 12, 26, 12, 0, 0, DateTimeKind.Utc);
            var e = new EchecsRecents<string>(TimeSpan.FromMinutes(2));
            Banc.Verifie("rien au départ", false, e.Contient("u", t0));
            e.Note("u", t0);
            Banc.Verifie("pas de nouvel essai en boucle", true, e.Contient("u", t0.AddSeconds(119)));
            Banc.Verifie("nouvel essai après le délai", false, e.Contient("u", t0.AddSeconds(121)));
            e.Note("u", t0); e.Oublie("u");
            Banc.Verifie("un succès efface l'échec", false, e.Contient("u", t0));

            Banc.Titre("Images : purge du cache disque");
            Func<string, long, int, PurgeImages.Fichier> f = (n, o, j) => new PurgeImages.Fichier { Nom = n, Octets = o, Date = t0.AddDays(-j) };
            var dossier = new List<PurgeImages.Fichier> { f("u-1.img", 60, 1), f("u-2.img", 60, 30), f("u-3.img", 60, 10), f("730.jpg", 60, 400), f("ico-x.png", 60, 400), f("steam-names.txt", 60, 400) };
            Banc.Egal("sous le plafond : rien", "", string.Join(",", PurgeImages.ASupprimer(dossier, 200, 100)));
            Banc.Egal("les plus vieilles vignettes d'abord", "u-2.img,u-3.img", string.Join(",", PurgeImages.ASupprimer(dossier, 150, 100)));
            Banc.Verifie("jamais une jaquette, une icône ou la liste des noms", true, PurgeImages.ASupprimer(dossier, 1, 0).All(n => n.StartsWith("u-", StringComparison.Ordinal)));

            Banc.Titre("Images : décodage Rust");
            byte[] jpeg = Encode(Quadrants(400, 200), ImageFormat.Jpeg), png = Encode(Quadrants(400, 200), ImageFormat.Png);
            Banc.Verifie("bibliothèque chargée", true, ImagesRapides.Disponible);
            foreach (byte[] octets in new[] { jpeg, png })
                using (Bitmap b = ImagesRapides.Reduit(octets, s => new Size(s.Width / 4, s.Height / 4)))
                {
                    Banc.Verifie("taille demandée", true, b != null && b.Size == new Size(100, 50));
                    if (b == null) continue;
                    Banc.Verifie("rouge en haut à gauche", true, Proche(b.GetPixel(20, 10), Color.Red));
                    Banc.Verifie("bleu en bas à droite", true, Proche(b.GetPixel(80, 40), Color.Blue));
                }
            Banc.Verifie("image abîmée : refusée, sans exception", true, ImagesRapides.Reduit(jpeg.Take(jpeg.Length / 2).ToArray(), s => s) == null);
            Banc.Verifie("page web à la place d'une image : refusée", true, ImagesRapides.Reduit(System.Text.Encoding.ASCII.GetBytes("<html>portail</html>"), s => s) == null);
            Banc.Verifie("vide : refusé", true, ImagesRapides.Reduit(new byte[0], s => s) == null && ImagesRapides.Reduit(null, s => s) == null);
            // Le repli : ce que Rust refuse (GIF, BMP) passe encore par Windows.
            using (Bitmap b = ImagesRapides.Charge(Encode(Quadrants(80, 40), ImageFormat.Bmp), s => new Size(40, 20)))
                Banc.Verifie("un format non géré passe par Windows", true, b != null && b.Size == new Size(40, 20) && Proche(b.GetPixel(5, 5), Color.Red));

            byte[] dll = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "onyx_images.dll"));
            string brut = System.Text.Encoding.Latin1.GetString(dll);
            Banc.Verifie("la DLL ne contient pas le nom du compte Windows", false, brut.IndexOf(@"\Users\", StringComparison.OrdinalIgnoreCase) >= 0);
            Banc.Verifie("la DLL ne demande aucun composant Visual C++", false, brut.IndexOf("VCRUNTIME", StringComparison.OrdinalIgnoreCase) >= 0);

            Banc.Titre("Images : dessin sans recalcul");
            using (var src = Quadrants(300, 450))
            using (var ecran = new Bitmap(200, 200))
            using (Graphics g = Graphics.FromImage(ecran))
            {
                var tuile = new Rectangle(10, 10, 100, 150);
                int avant = DessinImages.Calculs;
                DessinImages.Couvre(g, src, tuile); DessinImages.Couvre(g, src, tuile); DessinImages.Couvre(g, src, new Rectangle(50, 20, 100, 150));
                Banc.Egal("une seule réduction pour la même taille", "1", (DessinImages.Calculs - avant).ToString());
                DessinImages.Couvre(g, src, new Rectangle(0, 0, 60, 90));
                Banc.Egal("une autre taille se calcule", "2", (DessinImages.Calculs - avant).ToString());
                g.Clear(Color.Black);
                DessinImages.Couvre(g, src, new Rectangle(0, 0, 200, 200));
                Banc.Verifie("remplit tout le cadre, sans déborder ses couleurs", true, Proche(ecran.GetPixel(5, 5), Color.Red) && Proche(ecran.GetPixel(195, 195), Color.Blue));
            }

            Banc.Titre("Images : règles du dépôt");
            foreach (string nom in new[] { "GameArt.cs", "GameIcon.cs", "SteamAppIndex.cs" })
                Banc.Verifie(nom + " range ses images avec les autres données", false, CatalogueTests.Source(nom).Contains("AppContext.BaseDirectory"));
            string index = CatalogueTests.Source("SteamAppIndex.cs");
            int debut = index.IndexOf("Task SearchAsync(", StringComparison.Ordinal);
            string recherche = debut < 0 ? "" : index.Substring(debut, index.IndexOf("PickBest(string json", debut, StringComparison.Ordinal) - debut);
            Banc.Verifie("hors ligne, une recherche ratée n'est pas mémorisée « absent de Steam »", true, recherche.Contains("if (found >= 0)"));
        }

        private static bool Proche(Color a, Color b) { return Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) < 40; }

        private static Bitmap Quadrants(int l, int h)
        {
            var b = new Bitmap(l, h);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.Clear(Color.Lime);
                g.FillRectangle(Brushes.Red, 0, 0, l / 2, h / 2);
                g.FillRectangle(Brushes.Blue, l / 2, h / 2, l, h);
            }
            return b;
        }

        private static byte[] Encode(Bitmap b, ImageFormat f)
        {
            using (b) using (var ms = new MemoryStream()) { b.Save(ms, f); return ms.ToArray(); }
        }
    }
}
