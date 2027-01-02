using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace BTOptimizer
{
    /// <summary>Identité ONYX : la tête de NIX et le nom en lettres tracées, partagés par l'application et les exports.</summary>
    internal static class Logo
    {
        [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);

        // Tracé de interface/src/components/brand/nix.json, grille 64 x 64 : LogoTests compare les deux.
        // « Petit » est calé sur la grille de 4 : aucun creux sous 1,5 px jusqu'à 24 px.
        private static readonly PointF[][] Grand = Tete("4,4 18,12 46,12 60,4 60,47 46,60 18,60 4,47", "10,24 32,31 54,24 54,40 46,48 18,48 10,40",
            "16,32 28,36 28,42 20,42 16,38", "48,32 36,36 36,42 44,42 48,38");
        private static readonly PointF[][] Petit = Tete("4,4 16,12 48,12 60,4 60,48 48,60 16,60 4,48", "12,24 32,30 52,24 52,42 46,48 18,48 12,42",
            "16,32 28,32 28,40 16,40", "36,32 48,32 48,40 36,40");

        public static void Draw(Graphics g, RectangleF box, Color accent, bool withPlate)
        {
            if (box.Width <= 0 || box.Height <= 0) return;
            var state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float size = Math.Min(box.Width, box.Height);
                bool petit = size <= 24;
                g.TranslateTransform(box.X + (box.Width - size) / 2, box.Y + (box.Height - size) / 2);
                g.ScaleTransform(size / 64f, size / 64f);
                if (withPlate)
                {
                    using (var plate = RoundRect(new RectangleF(0, 0, 64, 64), petit ? 10 : 14))
                    using (var fill = new SolidBrush(Color.FromArgb(0x11, 0x11, 0x10))) g.FillPath(fill, plate);
                    // Mêmes marges que scripts/generate-icons.mjs : la tête remplit la plaque en petit, elle respire en grand.
                    float k = petit ? 1f : size <= 48 ? .9f : .8f;
                    g.TranslateTransform(32 - 32 * k, 32 - 32 * k); g.ScaleTransform(k, k);
                }
                // Visière en creux dans la coque, diodes pleines dans la visière : une seule couleur suffit, même à 16 px.
                using (var tete = new GraphicsPath(FillMode.Alternate))
                using (var or = new SolidBrush(accent))
                {
                    foreach (PointF[] contour in petit ? Petit : Grand) tete.AddPolygon(contour);
                    g.FillPath(or, tete);
                }
            }
            finally { g.Restore(state); }
        }

        private static PointF[][] Tete(params string[] contours)
        {
            return Array.ConvertAll(contours, c => Array.ConvertAll(c.Split(' '), p =>
            {
                string[] xy = p.Split(',');
                return new PointF(int.Parse(xy[0]), int.Parse(xy[1]));
            }));
        }

        /// <summary>Logotype géométrique sans dépendance à une police, ratio 4,55:1.</summary>
        public static void DrawWordmark(Graphics g, RectangleF box, Color color)
        {
            if (box.Width <= 0 || box.Height <= 0) return;
            var state = g.Save();
            try
            {
                float scale = Math.Min(box.Width / 182f, box.Height / 40f);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TranslateTransform(box.X, box.Y + (box.Height - 40 * scale) / 2);
                g.ScaleTransform(scale, scale);
                using (var pen = new Pen(color, 5.5f) { LineJoin = LineJoin.Bevel, StartCap = LineCap.Square, EndCap = LineCap.Square })
                {
                    g.DrawPolygon(pen, new[] { new PointF(11, 4), new PointF(29, 4), new PointF(36, 11), new PointF(36, 29), new PointF(29, 36), new PointF(11, 36), new PointF(4, 29), new PointF(4, 11) });
                    g.DrawLines(pen, new[] { new PointF(53, 36), new PointF(53, 4), new PointF(85, 36), new PointF(85, 4) });
                    g.DrawLines(pen, new[] { new PointF(101, 4), new PointF(117, 21), new PointF(133, 4) });
                    g.DrawLine(pen, 117, 21, 117, 36);
                    g.DrawLine(pen, 149, 4, 178, 36); g.DrawLine(pen, 178, 4, 149, 36);
                }
            }
            finally { g.Restore(state); }
        }
        public static Icon MakeIcon(int size, Color accent)
        {
            using (var bmp = new Bitmap(size, size))
            {
                using (var g = Graphics.FromImage(bmp)) { g.Clear(Color.Transparent); Draw(g, new RectangleF(0, 0, size, size), accent, true); }
                IntPtr handle = bmp.GetHicon();
                try { using (var borrowed = Icon.FromHandle(handle)) return (Icon)borrowed.Clone(); }
                finally { DestroyIcon(handle); }
            }
        }
        private static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            var p = new GraphicsPath(); float d = radius * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }
    }
}
