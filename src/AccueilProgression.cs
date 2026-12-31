using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BTOptimizer
{
    /// <summary>Surface cliquable peinte : clavier et lecteur d'écran compris, comme un bouton.</summary>
    internal abstract class SurfaceBouton : Button
    {
        protected bool Survol { get; private set; }

        protected SurfaceBouton()
        {
            FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; BackColor = FpsUi.BgMain; Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            MouseEnter += (s, e) => { Survol = true; Invalidate(); }; MouseLeave += (s, e) => { Survol = false; Invalidate(); };
            GotFocus += (s, e) => Invalidate(); LostFocus += (s, e) => Invalidate();
        }

        protected bool Marque { get { return Survol || (Focused && ShowFocusCues); } }

        protected static void Ecrit(Graphics g, string texte, Font f, Color c, Rectangle r, TextFormatFlags plus = 0)
        {
            TextRenderer.DrawText(g, texte, f, r, c, TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | plus);
        }

        protected static void Barre(Graphics g, Rectangle r, float part, Color de, Color a)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var chemin = FpsUi.Round(r, r.Height / 2f)) using (var b = new SolidBrush(FpsUi.Border)) g.FillPath(b, chemin);
            int l = (int)(r.Width * Math.Max(0, Math.Min(1, part)));
            if (part <= 0) return;
            var plein = new Rectangle(r.X, r.Y, Math.Max(r.Height, l), r.Height);
            using (var chemin = FpsUi.Round(plein, r.Height / 2f)) using (var b = new LinearGradientBrush(new Rectangle(r.X - 1, r.Y, r.Width + 2, r.Height), de, a, 0f)) g.FillPath(b, chemin);
        }
    }

    /// <summary>Emblèmes des rangs : partagés par l'accueil, la notification et « Mon année ».</summary>
    internal static class EmblemeRang
    {
        private static readonly string[] Signes = { "🎮", "⚡", "🏅", "🏆", "🌟", "💎" };
        private static readonly int[] Formes = { 1, 0, 2, 2, 3, 4 };

        public static Color Couleur(int niveau) { return BadgeCatalog.TierColor[Progression.IndiceRang(niveau) / 2]; }

        public static void Dessine(Graphics g, int x, int y, int taille, int niveau)
        {
            int i = Progression.IndiceRang(niveau);
            BadgeRender.DrawShape(g, x, y, taille, Signes[i], true, Couleur(niveau), Formes[i]);
        }

        private static readonly Image[] Pretes = new Image[6];
        internal const int TailleBande = 60;

        /// <summary>Emblème de la bande de l'accueil, dessiné une fois par rang. À appeler d'abord hors du fil graphique : le premier
        /// dessin charge une police. Gardé pour la vie d'ONYX (six petites images au plus).</summary>
        public static Image Prete(int niveau)
        {
            int i = Progression.IndiceRang(niveau);
            lock (Pretes)
            {
                if (Pretes[i] != null) return Pretes[i];
                var image = new Bitmap(TailleBande, TailleBande, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                using (Graphics g = Graphics.FromImage(image)) Dessine(g, 0, 0, TailleBande, niveau);
                return Pretes[i] = image;
            }
        }

        /// <summary>Sert de contenu à la notification, qui affiche des badges.</summary>
        public static BadgeCatalog.Badge Badge(int niveau, string titre, string detail)
        {
            int i = Progression.IndiceRang(niveau);
            return new BadgeCatalog.Badge("niveau", Signes[i], titre, detail, i / 2 + 1, Formes[i], 0, 0, s => 0);
        }
    }

    /// <summary>Bande « niveau » de l'accueil : la barre monte de ce qui a été gagné depuis la dernière visite.</summary>
    internal sealed class BandeNiveau : SurfaceBouton
    {
        private ProgressionMachine.Vue _v;
        private float _xp, _fete = -1, _gain;
        private int _depuis;
        private Anim.Handle _monte, _danse;

        public BandeNiveau(Action ouvre) { AccessibleName = "Ma progression"; Click += (s, e) => ouvre(); }

        /// <summary>anime : faux si l'accueil n'est pas à l'écran, la montée attendra d'être vue.</summary>
        public void Montre(ProgressionMachine.Vue v, bool anime)
        {
            if (v == null) return;
            bool premiere = _v == null;
            int de = premiere ? v.XpVu : _v.Xp;
            _v = v;
            AccessibleDescription = "Niveau " + v.Niveau + ", " + Progression.Rang(v.Niveau);
            if (!anime || de >= v.Xp) { if (_monte == null || _monte.Cancelled) _xp = v.Xp; Invalidate(); return; }
            if (_monte != null) _monte.Cancelled = true;
            _depuis = de; int niveauAvant = Progression.Niveau(de);
            _monte = Anim.Tween(Mouvement.Compteur, Ease.InOutCubic, p => { if (IsDisposed) return; _xp = de + (v.Xp - de) * p; _gain = p; Invalidate(); }, () =>
            {
                if (IsDisposed) return;
                _monte = null; _xp = v.Xp; _gain = 0; Invalidate();
                ProgressionMachine.Vu(v.Xp);
                if (Progression.Niveau(v.Xp) > niveauAvant && Anim.On) Fete();
            });
        }

        private void Fete()
        {
            if (_danse != null) _danse.Cancelled = true;
            _danse = Anim.Tween(Mouvement.Fete, Ease.OutCubic, p => { if (IsDisposed) return; _fete = p; Invalidate(); }, () => { if (IsDisposed) return; _fete = -1; Invalidate(); });
        }

#if BTTEST
        internal void FigePourCapture(float fete) { _fete = fete; Invalidate(); }
#endif

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; Rectangle r = ClientRectangle;
            g.Clear(FpsUi.BgMain);
            OnyxDesign.PaintCard(g, r, Survol ? FpsUi.CardHi : FpsUi.Card, Marque ? FpsUi.GoldDim : OnyxDesign.Edge, 14);
            if (_v == null) { Ecrit(g, "Lecture de ta progression…", FpsUi.Body, FpsUi.Dim, new Rectangle(24, 30, r.Width - 48, 24)); return; }

            int xp = (int)_xp, niveau = Progression.Niveau(xp);
            Color c = EmblemeRang.Couleur(niveau);
            if (_fete >= 0) Etincelles(g, new PointF(46, r.Height / 2f), c);
            g.DrawImage(EmblemeRang.Prete(niveau), 16, (r.Height - EmblemeRang.TailleBande) / 2, EmblemeRang.TailleBande, EmblemeRang.TailleBande);

            int droite = r.Width >= 700 ? 214 : 0, x = 92, l = r.Width - x - droite - 24;
            int titre = TextRenderer.MeasureText(g, "Niveau " + niveau, FpsUi.H2, Size.Empty, TextFormatFlags.NoPadding).Width;
            Ecrit(g, "Niveau " + niveau, FpsUi.H2, FpsUi.Ink, new Rectangle(x, 14, titre + 4, 28));
            Ecrit(g, Progression.Rang(niveau), FpsUi.H3, c, new Rectangle(x + titre + 14, 18, 110, 24));
            Ecrit(g, Progression.DansNiveau(xp) + " / " + Progression.TailleNiveau(xp) + " XP", FpsUi.Small, FpsUi.Dim, new Rectangle(x + l - 130, 21, 130, 20), TextFormatFlags.Right);
            if (_monte != null) Ecrit(g, "+" + (xp - _depuis) + " XP", FpsUi.H3, FpsUi.Gold, new Rectangle(x + l - 230, 24 - (int)(6 * _gain), 96, 24), TextFormatFlags.Right);
            Barre(g, new Rectangle(x, 50, l, 10), Progression.DansNiveau(xp) / (float)Progression.TailleNiveau(xp), FpsUi.GoldDim, FpsUi.Gold);
            int prochain = Progression.ProchainRang(niveau);
            Ecrit(g, prochain == 0 ? "Rang le plus haut atteint" : "Prochain rang au niveau " + prochain + " : " + Progression.Rang(prochain), FpsUi.Tiny, FpsUi.Dim2, new Rectangle(x, 64, l, 18));

            if (droite == 0) return;
            using (var p = new Pen(FpsUi.Border)) g.DrawLine(p, r.Width - droite, 18, r.Width - droite, r.Height - 18);
            Ecrit(g, _v.Serie.ToString(), OnyxDesign.Number, _v.Serie > 1 ? FpsUi.Gold : FpsUi.Dim, new Rectangle(r.Width - droite + 20, 20, 52, 44));
            Ecrit(g, _v.Serie > 1 ? "semaines actives" : "semaine active", FpsUi.Small, FpsUi.Ink, new Rectangle(r.Width - droite + 72, 24, droite - 84, 20));
            Ecrit(g, "Badges gagnés : " + _v.Badges, FpsUi.Tiny, FpsUi.Dim, new Rectangle(r.Width - droite + 72, 46, droite - 84, 20));
        }

        /// <summary>Passage de niveau : un anneau et des éclats qui partent de l'emblème, une seule fois.</summary>
        private void Etincelles(Graphics g, PointF centre, Color c)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int voile = (int)(200 * (1 - _fete));
            float rayon = 30 + 120 * _fete;
            using (var p = new Pen(Color.FromArgb(voile, c), 3 * (1 - _fete) + 1)) g.DrawEllipse(p, centre.X - rayon, centre.Y - rayon, rayon * 2, rayon * 2);
            for (int i = 0; i < 36; i++)
            {
                double angle = i * 2.399963;   // angle d'or : éclats répartis sans hasard, donc sans saut d'une image à l'autre
                float loin = 34 + (60 + i * 7) * _fete, t = 1.5f + i % 4;
                using (var b = new SolidBrush(Color.FromArgb(voile, i % 3 == 0 ? FpsUi.Ink : c)))
                    g.FillEllipse(b, centre.X + (float)Math.Cos(angle) * loin * 1.6f, centre.Y + (float)Math.Sin(angle) * loin * .5f, t, t);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (_monte != null) _monte.Cancelled = true;
            if (_danse != null) _danse.Cancelled = true;
            base.Dispose(disposing);
        }
    }

    /// <summary>Un défi de la semaine : où il en est, ce qu'il rapporte ; un clic mène à l'outil.</summary>
    internal sealed class LigneDefi : SurfaceBouton
    {
        private Progression.Defi _d;
        private int _fait;
        private float _part;
        private Anim.Handle _h;

        public LigneDefi(Action<Progression.Defi> ouvre) { BackColor = FpsUi.Card; Click += (s, e) => { if (_d != null) ouvre(_d); }; }

        public void Montre(Progression.Defi d, int fait, bool anime)
        {
            bool autre = _d != d; float de = autre ? 0 : _part, a = fait / (float)d.But;
            _d = d; _fait = fait;
            AccessibleName = d.Titre; AccessibleDescription = d.Detail;
            if (_h != null) _h.Cancelled = true;
            if (!anime || de == a) { _part = a; Invalidate(); return; }
            _h = Anim.Tween(Mouvement.Compteur, Ease.OutCubic, p => { if (IsDisposed) return; _part = de + (a - de) * p; Invalidate(); }, null);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; Rectangle r = ClientRectangle;
            g.Clear(FpsUi.Card);
            if (_d == null) return;
            if (Marque) OnyxDesign.PaintCard(g, r, FpsUi.CardHi, FpsUi.GoldDim, 8);
            bool fini = _fait >= _d.But;
            Color c = fini ? FpsUi.Ok : FpsUi.Gold;
            NavIcons.Draw(g, _d.Famille == Progression.Famille.Jeu ? NavIcons.Jeux : _d.Famille == Progression.Famille.Visee ? NavIcons.Souris : NavIcons.CheckUp, new RectangleF(10, 12, 22, 22), c);
            Ecrit(g, _d.Titre, FpsUi.Body, fini ? FpsUi.Dim : FpsUi.Ink, new Rectangle(44, 6, r.Width - 116, 22));
            Ecrit(g, fini ? "Réussi" : "+" + _d.Xp + " XP", FpsUi.Small, c, new Rectangle(r.Width - 72, 7, 62, 20), TextFormatFlags.Right);
            Barre(g, new Rectangle(44, 34, r.Width - 104, 6), _part, fini ? FpsUi.Ok : FpsUi.GoldDim, c);
            Ecrit(g, _fait + " / " + _d.But, FpsUi.Tiny, FpsUi.Dim, new Rectangle(r.Width - 54, 28, 44, 18), TextFormatFlags.Right);
        }

        protected override void Dispose(bool disposing) { if (_h != null) _h.Cancelled = true; base.Dispose(disposing); }
    }

    /// <summary>Tuile de l'accueil : icône, titre, une ligne.</summary>
    internal sealed class DashboardShortcut : SurfaceBouton
    {
        private readonly int _icone;
        private string _ligne;
        private bool _alerte;

        public DashboardShortcut(int icon, string title, string description, Action action)
        {
            _icone = icon; Text = title; _ligne = description; AccessibleName = title; AccessibleDescription = description;
            Click += (s, e) => action();
        }

        public void Dit(string ligne, bool alerte) { _ligne = ligne; _alerte = alerte; AccessibleDescription = ligne; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(FpsUi.BgMain);
            OnyxDesign.PaintCard(g, ClientRectangle, Survol ? FpsUi.CardHi : FpsUi.Card, Marque ? FpsUi.GoldDim : FpsUi.Border, 10);
            NavIcons.Draw(g, _icone, new RectangleF(16, 18, 22, 22), FpsUi.Gold);
            Ecrit(g, Text, FpsUi.H3, FpsUi.Ink, new Rectangle(48, 18, Width - 58, 24));
            Ecrit(g, _ligne, FpsUi.Small, _alerte ? FpsUi.Warn : FpsUi.Dim, new Rectangle(16, 51, Width - 32, 24));
        }
    }
}
