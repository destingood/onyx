using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace BTOptimizer
{
    /// <summary>
    /// Vue Simple de la page « Optimiser Windows » : un bouton pour tout faire, puis six objectifs en mots courants.
    /// N'applique rien elle-même : elle dit à la page ce qui est demandé, et montre ce que la page a relu.
    /// </summary>
    internal sealed class PanneauObjectifs : BufferedPanel
    {
        private const int HerosH = 124, CarteH = 196, Ecart = 14;

        private readonly BufferedPanel _contenu = new BufferedPanel();
        private readonly Heros _heros;
        private readonly List<Carte> _cartes = new List<Carte>();
        private ScrollWheelFilter _molette;

        /// <summary>Objectif à appliquer ; null = tous.</summary>
        public event Action<VueReglages.Objectif> Applique;
        public event Action<VueReglages.Objectif> Detaille;

        public PanneauObjectifs()
        {
            Name = "objectifs"; AutoScroll = true; BackColor = FpsUi.BgMain; _contenu.BackColor = FpsUi.BgMain;
            _heros = new Heros(); _heros.Bouton.Click += (s, e) => { if (Applique != null) Applique(null); };
            _contenu.Controls.Add(_heros);
            foreach (VueReglages.Objectif o in VueReglages.Objectifs)
            {
                VueReglages.Objectif objectif = o;
                var c = new Carte(o);
                c.Bouton.Click += (s, e) => { if (Applique != null) Applique(objectif); };
                c.Detail.Click += (s, e) => { if (Detaille != null) Detaille(objectif); };
                _cartes.Add(c); _contenu.Controls.Add(c);
            }
            Controls.Add(_contenu);
            _molette = new ScrollWheelFilter(this); Application.AddMessageFilter(_molette);
        }

        /// <param name="etat">null tant que rien n'est relu : aucun chiffre n'est alors montré.</param>
        public void Montre(List<Tweak> tous, ICollection<string> choisis, Func<Tweak, bool?> etat)
        {
            _heros.Montre(etat == null ? null : VueReglages.De(null, tous, choisis), etat);
            foreach (Carte c in _cartes) c.Montre(etat == null ? null : VueReglages.De(c.Objectif, tous, choisis), etat);
        }

        /// <summary>Boutons coupés pendant qu'un lot s'applique.</summary>
        public void Actifs(bool oui)
        {
            _heros.Bloque(!oui);
            foreach (Carte c in _cartes) c.Bloque(!oui);
        }

        private bool _enPlacement;

        // Placer AVANT le calcul des barres : sinon, en rétrécissant la fenêtre, il se fait sur l'ancienne
        // largeur et laisse une barre horizontale.
        protected override void OnLayout(LayoutEventArgs e)
        {
            if (!_enPlacement)
            {
                _enPlacement = true;
                try { Place(); } finally { _enPlacement = false; }
            }
            base.OnLayout(e);
        }

        private void Place()
        {
            if (_heros == null || ClientSize.Width < 100) return;   // le premier calcul a lieu pendant la construction
            // Largeur prévue avec la barre de défilement : sans cela, son apparition recouvrirait la dernière colonne.
            int l = Math.Max(280, Width - SystemInformation.VerticalScrollBarWidth - 4);
            int col = l >= 700 ? 3 : l >= 500 ? 2 : 1, w = (l - (col - 1) * Ecart) / col;
            _heros.SetBounds(0, 0, l, HerosH);
            for (int i = 0; i < _cartes.Count; i++)
                _cartes[i].SetBounds((i % col) * (w + Ecart), HerosH + Ecart + (i / col) * (CarteH + Ecart), w, CarteH);
            _contenu.Bounds = new Rectangle(AutoScrollPosition.X, AutoScrollPosition.Y, l, HerosH + Ecart + (_cartes.Count + col - 1) / col * (CarteH + Ecart));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _molette != null) { Application.RemoveMessageFilter(_molette); _molette = null; }
            base.Dispose(disposing);
        }

        /// <summary>Avancement d'un groupe de réglages, commun au bandeau et aux cartes.</summary>
        private abstract class Bloc : BufferedPanel
        {
            public readonly Button Bouton;
            protected List<Tweak> Lot;
            protected string Avance = "Lecture de ton PC…";
            protected bool Fini;
            private int _enPlace;
            private bool _occupe;

            protected Bloc(Button bouton) { Bouton = bouton; Bouton.Enabled = false; BackColor = FpsUi.BgMain; Controls.Add(bouton); }

            public void Bloque(bool oui) { _occupe = oui; Regle(); }

            public void Montre(List<Tweak> lot, Func<Tweak, bool?> etat)
            {
                Lot = lot;
                if (lot != null)
                {
                    Avance = VueReglages.Avancement(lot, etat);
                    Fini = VueReglages.Termine(lot, etat);
                    _enPlace = lot.FindAll(t => etat(t) == true).Count;
                }
                Regle(); Invalidate();
            }

            private void Regle()
            {
                Bouton.Enabled = !_occupe && Lot != null && Lot.Count > 0 && !Fini;
                Bouton.Text = Lot != null && Fini ? "En place" : Libelle;
                Bouton.AccessibleName = Bouton.Text + " : " + AccessibleName;
            }

            protected abstract string Libelle { get; }

            protected void PeintBarre(Graphics g, Rectangle r)
            {
                using (var b = new SolidBrush(FpsUi.Border)) g.FillRectangle(b, r);
                int plein = Lot == null || Lot.Count == 0 ? 0 : r.Width * _enPlace / Lot.Count;
                if (plein > 0) using (var b = new SolidBrush(Fini ? FpsUi.Ok : FpsUi.Gold)) g.FillRectangle(b, r.X, r.Y, plein, r.Height);
            }
        }

        private sealed class Heros : Bloc
        {
            public Heros() : base(OnyxDesign.PrimaryButton("Optimiser mon PC")) { AccessibleName = "tous les objectifs"; Bouton.Name = "objectifs-tout"; }

            protected override string Libelle { get { return "Optimiser mon PC"; } }

            protected override void OnResize(EventArgs e) { base.OnResize(e); Bouton.SetBounds(Width - 206, 36, 184, 44); }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                OnyxDesign.PaintCard(g, ClientRectangle, FpsUi.BlendGold(FpsUi.Card, .06f), FpsUi.GoldDim, 12);
                int l = Width - 206 - 40;
                bool fini = Lot != null && Fini;
                OnyxDesign.Text(g, fini ? "Ton PC est réglé pour jouer" : "Régler ce PC pour jouer", FpsUi.H2, FpsUi.Ink, new Rectangle(20, 16, l, 26));
                OnyxDesign.Text(g, fini ? "Rien d'autre à faire ici. Windows peut défaire un réglage après une mise à jour : reviens voir de temps en temps."
                    : "ONYX choisit ce qui convient à ton matériel, te montre ce qui va changer, puis vérifie. Tout se défait en un clic.",
                    FpsUi.Body, FpsUi.Dim, new Rectangle(20, 44, l, 40), true);
                OnyxDesign.Text(g, Avance, FpsUi.Small, fini ? FpsUi.Ok : FpsUi.Gold, new Rectangle(20, 90, 200, 18));
                PeintBarre(g, new Rectangle(226, 97, Math.Max(10, Width - 226 - 22), 4));
            }
        }

        private sealed class Carte : Bloc
        {
            public readonly VueReglages.Objectif Objectif;
            public readonly Button Detail = OnyxDesign.Button("Voir le détail");

            public Carte(VueReglages.Objectif o) : base(OnyxDesign.AccentButton("Appliquer"))
            {
                Objectif = o; AccessibleName = o.Nom;
                Bouton.Name = "objectif-" + o.Id; Bouton.Font = FpsUi.Small;
                Detail.Name = "detail-" + o.Id; Detail.AccessibleName = "Voir le détail : " + o.Nom;
                Controls.Add(Detail);
            }

            protected override string Libelle { get { return "Appliquer"; } }

            protected override void OnResize(EventArgs e)
            {
                base.OnResize(e);
                Bouton.SetBounds(16, Height - 46, 92, 30);
                Detail.SetBounds(116, Height - 46, Math.Min(112, Math.Max(60, Width - 132)), 30);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics; int l = Width - 32;
                bool fini = Lot != null && Lot.Count > 0 && Fini;
                OnyxDesign.PaintCard(g, ClientRectangle, FpsUi.Card, fini ? OnyxDesign.Edge : FpsUi.Border, 12);
                OnyxDesign.IconWell(g, Objectif.Icone, new Rectangle(16, 16, 32, 32), fini);
                OnyxDesign.Text(g, Objectif.Nom, FpsUi.H3, FpsUi.Ink, new Rectangle(60, 22, Width - 76, 22));
                OnyxDesign.Text(g, Objectif.Phrase, FpsUi.Body, FpsUi.Dim, new Rectangle(16, 58, l, 54), true);
                OnyxDesign.Text(g, Avance, FpsUi.Small, fini ? FpsUi.Ok : FpsUi.Dim, new Rectangle(16, 116, l, 18));
                PeintBarre(g, new Rectangle(16, 138, l, 3));
            }
        }

#if BTTEST
        /// <summary>Lève une exception si un bouton dépasse de sa carte, si deux cartes se recouvrent ou si une phrase est coupée.</summary>
        internal void Valide()
        {
            foreach (Carte c in _cartes)
            {
                foreach (Button b in new[] { c.Bouton, c.Detail })
                    if (!c.ClientRectangle.Contains(b.Bounds) || TextRenderer.MeasureText(b.Text, b.Font).Width > b.Width)
                        throw new InvalidOperationException("Objectif " + c.Objectif.Nom + " : bouton « " + b.Text + " » coupé.");
                if (c.Bouton.Bounds.IntersectsWith(c.Detail.Bounds)) throw new InvalidOperationException("Objectif " + c.Objectif.Nom + " : boutons superposés.");
                if (TextRenderer.MeasureText(c.Objectif.Phrase, FpsUi.Body, new Size(c.Width - 32, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height > 54)
                    throw new InvalidOperationException("Objectif " + c.Objectif.Nom + " : phrase coupée.");
                foreach (Carte d in _cartes)
                    if (c != d && c.Bounds.IntersectsWith(d.Bounds)) throw new InvalidOperationException("Objectifs superposés.");
            }
            if (HorizontalScroll.Visible) throw new InvalidOperationException("Objectifs : défilement horizontal.");
        }
#endif
    }
}
