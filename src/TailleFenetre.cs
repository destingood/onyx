using System;
using System.Drawing;

namespace BTOptimizer
{
    /// <summary>
    /// Fenêtre plus grande que l'écran (portable en 1366×768) : Windows la rabote sans prévenir et ses boutons du bas
    /// deviennent inaccessibles. Calcule ici la taille qui tient, et dit s'il faut faire défiler le contenu.
    /// </summary>
    internal static class TailleFenetre
    {
        internal struct Ajustement
        {
            public Rectangle Bornes;
            public Size Mini;
            public bool Change;
            /// <summary>Contenu à taille fixe : il garde sa taille et défile.</summary>
            public bool Defile;
        }

        /// <param name="etirable">La fenêtre sait se replacer à une autre taille : on la réduit sans la faire défiler.</param>
        /// <param name="barre">Largeur d'une barre de défilement.</param>
        internal static Ajustement Ajuste(Rectangle voulu, Size mini, Rectangle zone, bool etirable, int barre)
        {
            var a = new Ajustement { Bornes = voulu, Mini = mini };
            if (zone.Width <= 0 || zone.Height <= 0) return a;
            bool haut = voulu.Height > zone.Height, large = voulu.Width > zone.Width;
            if (!haut && !large) return a;
            a.Change = true;
            a.Defile = !etirable;
            int l = voulu.Width, h = voulu.Height;
            // La barre prend sa place sur le contenu : sans ces quelques pixels, une seconde barre apparaîtrait pour rien.
            if (a.Defile && haut) l += barre;
            if (a.Defile && large) h += barre;
            l = Math.Min(l, zone.Width); h = Math.Min(h, zone.Height);
            a.Mini = new Size(Math.Min(mini.Width, l), Math.Min(mini.Height, h));
            int x = voulu.X, y = voulu.Y;
            // Une fenêtre qui ne touche pas l'écran y a été posée exprès : on ne la fait pas apparaître.
            if (voulu.IntersectsWith(zone))
            {
                x = Math.Max(zone.Left, Math.Min(x, zone.Right - l));
                y = Math.Max(zone.Top, Math.Min(y, zone.Bottom - h));
            }
            a.Bornes = new Rectangle(x, y, l, h);
            return a;
        }
    }
}
