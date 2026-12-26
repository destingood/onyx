using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.CompilerServices;

namespace BTOptimizer
{
    /// <summary>
    /// Dessin d'une image qui remplit son cadre (recadrage au centre). La réduction de qualité coûte
    /// ~1,8 ms par jaquette et se refaisait à CHAQUE peinture : au défilement, vingt tuiles prenaient deux
    /// images à 60 Hz. Elle est gardée à la taille affichée, puis recopiée (~0,03 ms).
    /// À appeler du fil d'interface seulement.
    /// </summary>
    internal static class DessinImages
    {
        private sealed class Prete { public Size Taille; public float Zoom; public Bitmap Image; }

        // Deux tailles gardées : la tuile et son zoom de survol, ou la tuile et la fiche du jeu.
        private const int Gardees = 2;
        private static readonly ConditionalWeakTable<Image, List<Prete>> _pretes = new ConditionalWeakTable<Image, List<Prete>>();

        internal static int Calculs;   // relevé par le banc

        public static void Couvre(Graphics g, Image image, Rectangle cadre, float zoom = 1f)
        {
            if (image == null || cadre.Width <= 0 || cadre.Height <= 0) return;
            List<Prete> liste = _pretes.GetOrCreateValue(image);
            Prete p = liste.Find(x => x.Taille == cadre.Size && x.Zoom == zoom);
            if (p == null)
            {
                p = new Prete { Taille = cadre.Size, Zoom = zoom, Image = Reduite(image, cadre.Size, zoom) };
                if (liste.Count >= Gardees) { liste[0].Image.Dispose(); liste.RemoveAt(0); }
                liste.Add(p);
            }
            InterpolationMode avant = g.InterpolationMode;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;   // déjà à la bonne taille : simple copie
            g.DrawImage(p.Image, cadre);
            g.InterpolationMode = avant;
        }

        private static Bitmap Reduite(Image image, Size t, float zoom)
        {
            Calculs++;
            float cible = t.Width / (float)t.Height, origine = image.Width / (float)image.Height;
            float l = (origine > cible ? image.Height * cible : image.Width) / zoom;
            float h = (origine > cible ? image.Height : image.Width / cible) / zoom;
            var b = new Bitmap(t.Width, t.Height, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(b))
            using (var bords = new ImageAttributes())
            {
                bords.SetWrapMode(WrapMode.TileFlipXY);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(image, new Rectangle(Point.Empty, t), (image.Width - l) / 2f, (image.Height - h) / 2f, l, h, GraphicsUnit.Pixel, bords);
            }
            return b;
        }
    }
}
