using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BTOptimizer
{
    /// <summary>
    /// « Outils avancés » : tous les outils d'ONYX sur une page. Catégories à gauche, cartes à droite,
    /// recherche en haut. Remplace un menu à trois niveaux que personne ne parcourait en entier.
    /// </summary>
    internal class PageOutils : FpsPage
    {
        private const int NavL = 214, CarteH = 84, Ecart = 12, TitreH = 50;

        private readonly BufferedPanel _scroll = new BufferedPanel(), _contenu = new BufferedPanel(), _boiteRecherche = new BufferedPanel();
        private readonly TextBox _recherche = new TextBox { Name = "outils-recherche" };
        private readonly List<BoutonVue> _vues = new List<BoutonVue>();
        private readonly Dictionary<string, Carte> _cartes = new Dictionary<string, Carte>();
        private readonly List<KeyValuePair<int, RangementOutils.Categorie>> _titres = new List<KeyValuePair<int, RangementOutils.Categorie>>();
        private readonly Label _vide = FpsUi.Text("Aucun outil ne correspond. Essaie un mot plus court, ou décris le souci : « ping », « espace », « saccade »…", FpsUi.Body, FpsUi.Dim);
        private ScrollWheelFilter _molette;
        private string _vue = RangementOutils.Tout;

        public PageOutils(DashboardForm host) : base(host)
        {
            _scroll.AutoScroll = true; _scroll.BackColor = FpsUi.BgMain;
            _contenu.BackColor = FpsUi.BgMain; _contenu.Paint += PeintTitres;
            _scroll.Controls.Add(_contenu); Controls.Add(_scroll);
            _molette = new ScrollWheelFilter(_scroll); Application.AddMessageFilter(_molette);

            int total = 0;
            foreach (RangementOutils.Categorie c in RangementOutils.Categories) total += c.Outils.Length;
            AjouteVue(RangementOutils.Tout, NavIcons.Outils, total);
            foreach (RangementOutils.Categorie c in RangementOutils.Categories) AjouteVue(c.Nom, c.Icone, c.Outils.Length);

            Dictionary<string, ActionOutil> actions = host.ActionsOutils();
            foreach (RangementOutils.Categorie c in RangementOutils.Categories)
                foreach (RangementOutils.Outil o in c.Outils)
                {
                    var carte = new Carte(o, actions[o.Id]);
                    carte.Click += (s, e) => Clique((Carte)s);
                    _cartes[o.Id] = carte; _contenu.Controls.Add(carte);
                }
            _vide.AutoSize = false; _contenu.Controls.Add(_vide);

            _boiteRecherche.BackColor = Color.Transparent;
            _boiteRecherche.Paint += (s, e) => OnyxDesign.PaintCard(e.Graphics, _boiteRecherche.ClientRectangle, FpsUi.Card,
                _recherche.Focused ? FpsUi.GoldDim : FpsUi.Border, 8);
            _recherche.PlaceholderText = "Rechercher un outil…"; _recherche.AccessibleName = "Rechercher un outil avancé";
            _recherche.BackColor = FpsUi.Card; _recherche.ForeColor = FpsUi.Ink; _recherche.Font = FpsUi.Body; _recherche.BorderStyle = BorderStyle.None;
            _recherche.TextChanged += (s, e) => Affiche(true);
            _recherche.GotFocus += (s, e) => _boiteRecherche.Invalidate(); _recherche.LostFocus += (s, e) => _boiteRecherche.Invalidate();
            _boiteRecherche.Controls.Add(_recherche); Controls.Add(_boiteRecherche);

            Resize += (s, e) => Affiche(false);
            Affiche(true);
        }

        private void AjouteVue(string nom, int icone, int nombre)
        {
            var b = new BoutonVue(nom, icone, nombre) { Name = "outils-vue-" + _vues.Count };
            b.Click += (s, e) =>
            {
                _vue = nom;
                // Une recherche en cours porte sur tout : la laisser rendrait le clic sans effet.
                if (_recherche.TextLength > 0) _recherche.Text = ""; else Affiche(true);
            };
            _vues.Add(b); Controls.Add(b);
        }

        private void Clique(Carte carte)
        {
            ActionOutil a = carte.Action;
            if (a.Lit == null) { a.Lance(carte); return; }
            if (carte.Etat == null) return;   // état pas encore lu, ou bascule en cours
            bool voulu = !carte.Etat.Value;
            if (a.Confirme != null && !a.Confirme(voulu)) return;
            carte.Etat = null;
            Task.Run(() =>
            {
                string erreur = null;
                try { a.Ecrit(voulu); } catch (Exception ex) { erreur = ex.Message; }
                bool? lu = Lis(a);   // ce qui est affiché vient de la relecture, pas de la demande
                Rends(() =>
                {
                    carte.Etat = lu;
                    if (lu != voulu)
                        MessageBox.Show(FindForm(), "« " + carte.Text + " » n'a pas changé" + (erreur == null ? "." : " : " + erreur),
                            "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                });
            });
        }

        private static bool? Lis(ActionOutil a)
        {
            try { return a.Lit(); } catch { return null; }   // état inconnu : l'interrupteur reste grisé
        }

        private void Rends(Action a)
        {
            try { if (!IsDisposed && IsHandleCreated) BeginInvoke(a); }
            catch (InvalidOperationException) { }   // fenêtre fermée entre-temps
        }

        public override void OnShown()
        {
            Affiche(false);
            // Relu à chaque affichage : ces réglages changent aussi ailleurs. Hors du fil graphique, car
            // « Lancer ONYX avec Windows » interroge le planificateur de tâches.
            Task.Run(() =>
            {
                foreach (Carte c in _cartes.Values)
                {
                    if (c.Action.Lit == null) continue;
                    Carte carte = c;
                    bool? lu = Lis(carte.Action);
                    Rends(() => carte.Etat = lu);
                }
            });
        }

        private void Affiche(bool enHaut)
        {
            if (_vues.Count == 0 || Width < 100) return;
            _boiteRecherche.SetBounds(Math.Max(500, Width - 284), 22, 250, 36);
            _recherche.SetBounds(12, 9, 226, 20);
            bool cherche = _recherche.Text.Trim().Length > 0;
            int navPas = Math.Min(44, Math.Max(32, (Height - 114) / _vues.Count));
            for (int i = 0; i < _vues.Count; i++)
            {
                _vues[i].SetBounds(34, 98 + i * navPas, NavL, navPas - 4);
                _vues[i].Actif = cherche ? i == 0 : _vues[i].Text == _vue;
            }

            int gauche = 34 + NavL + 20;
            _scroll.SetBounds(gauche, 98, Math.Max(300, Width - gauche - 16), Math.Max(150, Height - 114));
            int largeur = Math.Max(280, _scroll.ClientSize.Width - (_scroll.VerticalScroll.Visible ? 0 : SystemInformation.VerticalScrollBarWidth) - 6);
            int colonnes = Math.Max(1, Math.Min(4, (largeur + Ecart) / (290 + Ecart)));
            int carteL = (largeur - (colonnes - 1) * Ecart) / colonnes;

            if (enHaut) _scroll.AutoScrollPosition = Point.Empty;
            _contenu.SuspendLayout();
            var visibles = new HashSet<string>();
            _titres.Clear();
            int y = 0, tab = 0;
            foreach (RangementOutils.Section s in RangementOutils.Range(_vue, _recherche.Text))
            {
                _titres.Add(new KeyValuePair<int, RangementOutils.Categorie>(y, s.Categorie));
                y += TitreH;
                for (int i = 0; i < s.Outils.Count; i++)
                {
                    Carte c = _cartes[s.Outils[i].Id];
                    c.SetBounds((i % colonnes) * (carteL + Ecart), y + (i / colonnes) * (CarteH + Ecart), carteL, CarteH);
                    c.TabIndex = tab++;
                    visibles.Add(s.Outils[i].Id);
                }
                y += ((s.Outils.Count + colonnes - 1) / colonnes) * (CarteH + Ecart) + 14;
            }
            foreach (KeyValuePair<string, Carte> kv in _cartes) kv.Value.Visible = visibles.Contains(kv.Key);
            _vide.Visible = visibles.Count == 0;
            _vide.SetBounds(0, 12, largeur, 60);
            _contenu.Size = new Size(largeur, Math.Max(100, y));
            _contenu.ResumeLayout();
            _contenu.Invalidate();
        }

        private void PeintTitres(object sender, PaintEventArgs e)
        {
            foreach (KeyValuePair<int, RangementOutils.Categorie> t in _titres)
            {
                int l = TextRenderer.MeasureText(e.Graphics, t.Value.Nom, FpsUi.H2, Size.Empty, TextFormatFlags.NoPadding).Width;
                OnyxDesign.Text(e.Graphics, t.Value.Nom, FpsUi.H2, FpsUi.Ink, new Rectangle(0, t.Key + 8, l + 4, 28));
                OnyxDesign.Text(e.Graphics, t.Value.Aide, FpsUi.Small, FpsUi.Dim, new Rectangle(l + 16, t.Key + 15, Math.Max(1, _contenu.Width - l - 16), 20));
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            PaintPremiumTitle(e.Graphics, "OUTILS AVANCÉS", "Tous les outils d'ONYX, rangés par besoin.");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _molette != null) { Application.RemoveMessageFilter(_molette); _molette = null; }
            base.Dispose(disposing);
        }

#if BTTEST
        internal void ApercuDefile(int y) { _scroll.AutoScrollPosition = new Point(0, y); }
        internal void ApercuCherche(string texte) { _recherche.Text = texte; }

        /// <summary>Chaque vue montre ses cartes, sans débordement ni chevauchement ; aucune n'est lancée.</summary>
        internal void Valide()
        {
            for (int v = 0; v < _vues.Count; v++)
            {
                _vues[v].PerformClick();
                var vues = new List<Carte>();
                foreach (Carte c in _cartes.Values) if (c.Visible) vues.Add(c);
                if (vues.Count != _vues[v].Nombre) throw new InvalidOperationException(_vues[v].Text + " : " + vues.Count + " cartes au lieu de " + _vues[v].Nombre);
                for (int i = 0; i < vues.Count; i++)
                {
                    if (vues[i].Right > _contenu.Width || vues[i].Bottom > _contenu.Height) throw new InvalidOperationException("Carte hors du cadre : " + vues[i].Text);
                    if (vues[i].TexteCoupe()) throw new InvalidOperationException("Texte coupé : " + vues[i].Text);
                    for (int j = i + 1; j < vues.Count; j++)
                        if (vues[i].Bounds.IntersectsWith(vues[j].Bounds)) throw new InvalidOperationException("Cartes superposées : " + vues[i].Text + " / " + vues[j].Text);
                }
            }
            if (_vues[_vues.Count - 1].Bottom > Height) throw new InvalidOperationException("Catégories hors du cadre.");
            if (_scroll.HorizontalScroll.Visible) throw new InvalidOperationException("Défilement horizontal inattendu.");
            _recherche.Text = "zzz_rien";
            if (!_vide.Visible) throw new InvalidOperationException("Message « aucun outil » absent.");
            _vues[0].PerformClick();
            if (_recherche.TextLength > 0) throw new InvalidOperationException("Une catégorie doit effacer la recherche.");
        }
#endif

        /// <summary>Fond commun : bouton dessiné, clavier et lecteur d'écran compris, survol animé.</summary>
        private abstract class Dessine : Button
        {
            private Anim.Handle _anim;
            protected float Survol;

            protected Dessine(string texte)
            {
                Text = texte; AccessibleName = texte;
                BackColor = FpsUi.BgMain; FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; Cursor = Cursors.Hand;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                MouseEnter += (s, e) => Anime(1); MouseLeave += (s, e) => Anime(0);
                GotFocus += (s, e) => Invalidate(); LostFocus += (s, e) => Invalidate();
            }

            private void Anime(float cible)
            {
                if (_anim != null) _anim.Cancelled = true;
                float depart = Survol;
                _anim = Anim.Tween(140, t => { if (!IsDisposed) { Survol = depart + (cible - depart) * t; Invalidate(); } });
            }

            protected bool EnAvant { get { return Survol > .4f || (Focused && ShowFocusCues); } }

            protected override void Dispose(bool disposing)
            {
                if (_anim != null) _anim.Cancelled = true;
                base.Dispose(disposing);
            }
        }

        private sealed class BoutonVue : Dessine
        {
            public readonly int Nombre;
            private readonly int _icone;
            private bool _actif;

            public BoutonVue(string nom, int icone, int nombre) : base(nom)
            {
                _icone = icone; Nombre = nombre;
                AccessibleDescription = nombre + " outils";
            }

            [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
            public bool Actif { set { if (_actif != value) { _actif = value; Invalidate(); } } }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics; g.Clear(FpsUi.BgMain);
                if (_actif || EnAvant)
                    OnyxDesign.PaintCard(g, ClientRectangle, FpsUi.BlendGold(FpsUi.Card, _actif ? .12f : .03f), _actif || Focused ? FpsUi.GoldDim : FpsUi.Border, 8);
                Color c = _actif ? FpsUi.Gold : EnAvant ? FpsUi.Ink : FpsUi.Dim;
                int milieu = Height / 2;
                NavIcons.Draw(g, _icone, new RectangleF(12, milieu - 9, 18, 18), c);
                OnyxDesign.Text(g, Text, FpsUi.H3, c, new Rectangle(42, milieu - 10, Width - 84, 22));
                TextRenderer.DrawText(g, Nombre.ToString(), FpsUi.Small, new Rectangle(Width - 46, milieu - 10, 34, 20), _actif ? FpsUi.Gold : FpsUi.Dim2,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }

        private sealed class Carte : Dessine
        {
            public readonly ActionOutil Action;
            private readonly string _aide;
            private bool? _etat;

            public Carte(RangementOutils.Outil o, ActionOutil action) : base(o.Nom)
            {
                Name = "outil-" + o.Id; Action = action; _aide = o.Aide; AccessibleDescription = o.Aide;
                if (o.Interrupteur) AccessibleRole = AccessibleRole.CheckButton;
            }

            /// <summary>Interrupteur : null tant que l'état n'est pas lu.</summary>
            [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
            public bool? Etat
            {
                get { return _etat; }
                set
                {
                    _etat = value;
                    AccessibleDescription = _aide + (value == null ? "" : value.Value ? " Activé." : " Désactivé.");
                    Invalidate();
                }
            }

            private Rectangle CadreAide { get { return new Rectangle(16, 38, Width - 32, 38); } }

#if BTTEST
            internal bool TexteCoupe()
            {
                return TextRenderer.MeasureText(Text, FpsUi.H3, Size.Empty, TextFormatFlags.NoPadding).Width > Width - 74
                    || TextRenderer.MeasureText(_aide, FpsUi.Small, new Size(CadreAide.Width, 999), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height > CadreAide.Height;
            }
#endif

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics; g.Clear(FpsUi.BgMain);
                bool avant = EnAvant;
                OnyxDesign.PaintCard(g, ClientRectangle, FpsUi.BlendGold(FpsUi.Card, Survol * .05f), avant ? FpsUi.GoldDim : FpsUi.Border, 10);
                OnyxDesign.Text(g, Text, FpsUi.H3, avant ? FpsUi.Gold : FpsUi.Ink, new Rectangle(16, 13, Width - 74, 22));
                OnyxDesign.Text(g, _aide, FpsUi.Small, FpsUi.Dim, CadreAide, true);
                if (Action.Lit != null) PeintInterrupteur(g, new RectangleF(Width - 50, 14, 34, 18));
                else OnyxDesign.Text(g, "›", FpsUi.H2, avant ? FpsUi.Gold : FpsUi.Dim2, new Rectangle(Width - 26, 8, 14, 28));
            }

            private void PeintInterrupteur(Graphics g, RectangleF r)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                bool actif = _etat == true;
                using (GraphicsPath p = FpsUi.Round(r, r.Height / 2))
                {
                    using (var b = new SolidBrush(actif ? FpsUi.Gold : FpsUi.CardHi)) g.FillPath(b, p);
                    using (var s = new Pen(actif ? FpsUi.Gold : FpsUi.Border)) g.DrawPath(s, p);
                }
                if (_etat == null) return;   // pas de curseur : ni activé ni désactivé tant qu'on ne sait pas
                float d = r.Height - 6;
                using (var b = new SolidBrush(actif ? FpsUi.BgMain : FpsUi.Dim))
                    g.FillEllipse(b, actif ? r.Right - d - 3 : r.X + 3, r.Y + 3, d, d);
            }
        }
    }
}
