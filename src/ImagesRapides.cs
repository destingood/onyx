using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace BTOptimizer
{
    /// <summary>
    /// Décodage et réduction des jaquettes et vignettes par la bibliothèque Rust « onyx_images »
    /// (source : native/onyx_images). GDI+ passe par un verrou commun : sur 300 images réelles et 8 fils,
    /// 776 ms par Windows contre 198 ms ici (mesure du 26/12/2026, Ryzen de développement).
    /// Tout ce que Rust refuse (GIF, BMP, JPEG d'imprimerie…) passe par Windows, comme avant ; idem si la
    /// bibliothèque manque ou si Windows la bloque : ONYX est alors plus lent, jamais sans image.
    /// </summary>
    internal static class ImagesRapides
    {
        // AssemblyDirectory seulement : ONYX tourne en administrateur, aucune DLL d'un autre dossier ne doit être prise.
        [DllImport("onyx_images", ExactSpelling = true), DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)]
        private static extern int onyx_dimensions(byte[] octets, nuint n, out uint l, out uint h);

        [DllImport("onyx_images", ExactSpelling = true), DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)]
        private static extern int onyx_vignette(byte[] octets, nuint n, IntPtr sortie, nuint taille, nuint pas, uint l, uint h);

        private static readonly Lazy<bool> _disponible = new Lazy<bool>(() =>
        {
            try { uint l, h; onyx_dimensions(new byte[1], 1, out l, out h); return true; }
            catch { return false; }   // DLL absente ou bloquée : Windows prend le relais
        });

        public static bool Disponible { get { return _disponible.Value; } }

        /// <summary>Image réduite à la taille choisie par <paramref name="taille"/>, ou null si Rust ne la lit pas.</summary>
        public static Bitmap Reduit(byte[] octets, Func<Size, Size> taille)
        {
            if (octets == null || octets.Length == 0 || !Disponible) return null;
            uint l, h;
            if (onyx_dimensions(octets, (nuint)octets.Length, out l, out h) != 0) return null;
            Size t = taille(new Size((int)l, (int)h));
            Bitmap b = null;
            try
            {
                b = new Bitmap(t.Width, t.Height, PixelFormat.Format32bppPArgb);
                BitmapData d = b.LockBits(new Rectangle(Point.Empty, t), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                int code;
                try { code = onyx_vignette(octets, (nuint)octets.Length, d.Scan0, (nuint)((long)d.Stride * t.Height), (nuint)d.Stride, (uint)t.Width, (uint)t.Height); }
                finally { b.UnlockBits(d); }
                if (code == 0) return b;
            }
            catch { }   // mémoire insuffisante : même issue qu'une image illisible
            if (b != null) b.Dispose();
            return null;
        }

        /// <summary>Image réduite, par Rust puis à défaut par Windows ; null si personne ne la lit.</summary>
        public static Bitmap Charge(byte[] octets, Func<Size, Size> taille)
        {
            return Reduit(octets, taille) ?? ParWindows(octets, taille);
        }

        private static Bitmap ParWindows(byte[] octets, Func<Size, Size> taille)
        {
            if (octets == null || octets.Length == 0) return null;
            Bitmap b = null;
            try
            {
                using (var ms = new MemoryStream(octets))
                using (Image source = Image.FromStream(ms))
                {
                    Size t = taille(source.Size);
                    b = new Bitmap(t.Width, t.Height, PixelFormat.Format32bppPArgb);
                    using (Graphics g = Graphics.FromImage(b))
                    using (var bords = new ImageAttributes())
                    {
                        bords.SetWrapMode(WrapMode.TileFlipXY);   // sinon le contour se mélange à du transparent
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.DrawImage(source, new Rectangle(Point.Empty, t), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel, bords);
                    }
                    return b;
                }
            }
            catch { if (b != null) b.Dispose(); return null; }   // pas une image
        }
    }
}
