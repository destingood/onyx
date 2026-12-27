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

        private readonly Grille _grille;
        private readonly BufferedPanel _boiteRecherche = new BufferedPanel();
        private readonly TextBox _recherche = new TextBox { Name = "outils-recherche" };
        private readonly List<BoutonVue> _vues = new List<BoutonVue>();
        private readonly Dictionary<string, Carte> _cartes = new Dictionary<string, Carte>();
        private ScrollWheelFilter _molette;
        private string _vue = VueParDefaut;   // dès la création : la changer après l'affichage dessinait deux fois la page
        private bool _vueChoisie;   // une catégorie cliquée reste ouverte, même si la vue Simple / Expert change ailleurs

        public PageOutils(DashboardForm host) : base(host)
        {
            _grille = new Grille(Clique); Controls.Add(_grille);
            _molette = new ScrollWheelFilter(_grille); Application.AddMessageFilter(_molette);

            int total = 0;
            foreach (RangementOutils.Categorie c in RangementOutils.Categories) total += c.Outils.Length;
            AjouteVue(RangementOutils.Essentiel, NavIcons.Optimisations, RangementOutils.Essentiels.Length);
            AjouteVue(RangementOutils.Tout, NavIcons.Outils, total);
            foreach (RangementOutils.Categorie c in RangementOutils.Categories) AjouteVue(c.Nom, c.Icone, c.Outils.Length);

            Dictionary<string, ActionOutil> actions = host.ActionsOutils();
            foreach (RangementOutils.Categorie c in RangementOutils.Categories)
                foreach (RangementOutils.Outil o in c.Outils)
                    _cartes[o.Id] = new Carte(o, actions[o.Id], _grille.Redessine);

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
                _vue = nom; _vueChoisie = true;
                // Une recherche en cours porte sur tout : la laisser rendrait le clic sans effet.
                if (_recherche.TextLength > 0) _recherche.Text = ""; else Affiche(true);
            };
            _vues.Add(b); Controls.Add(b);
        }

        private void Clique(Carte carte)
        {
            ActionOutil a = carte.Action;
            if (a.Lit == null) { a.Lance(_grille, _grille.CadreVisible(carte)); return; }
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
                        MessageBox.Show(FindForm(), "« " + carte.Nom + " » n'a pas changé" + (erreur == null ? "." : " : " + erreur),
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

        private static string VueParDefaut
        {
            get { return VueMachine.Actuelle == Vue.Simple ? RangementOutils.Essentiel : RangementOutils.Tout; }
        }

        public override void OnShown()
        {
            string voulue = VueParDefaut;
            bool change = !_vueChoisie && _vue != voulue;
            if (change) _vue = voulue;
            Affiche(change);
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
                _vues[i].Actif = cherche ? LangueMachine.Origine(_vues[i]) == RangementOutils.Tout : LangueMachine.Origine(_vues[i]) == _vue;
            }

            int gauche = 34 + NavL + 20;
            _grille.SetBounds(gauche, 98, Math.Max(300, Width - gauche - 16), Math.Max(150, Height - 114));
            var sections = new List<KeyValuePair<RangementOutils.Categorie, List<Carte>>>();
            foreach (RangementOutils.Section s in RangementOutils.Range(_vue, _recherche.Text))
            {
                var cartes = new List<Carte>();
                foreach (RangementOutils.Outil o in s.Outils) cartes.Add(_cartes[o.Id]);
                sections.Add(new KeyValuePair<RangementOutils.Categorie, List<Carte>>(s.Categorie, cartes));
            }
            _grille.Definir(sections, enHaut);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            PaintPremiumTitle(e.Graphics, "OUTILS AVANCÉS", _vue == RangementOutils.Essentiel ? "Les plus utiles pour commencer. Les autres sont à gauche." : "Tous les outils d'ONYX, rangés par besoin.");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _molette != null) { Application.RemoveMessageFilter(_molette); _molette = null; }
            base.Dispose(disposing);
        }

#if BTTEST
        internal void ApercuDefile(int y) { _grille.AutoScrollPosition = new Point(0, y); }
        internal void ApercuCherche(string texte) { _recherche.Text = texte; }

        /// <summary>Chaque vue montre ses cartes, sans débordement ni chevauchement ; aucune n'est lancée.</summary>
        internal void Valide()
        {
            for (int v = 0; v < _vues.Count; v++)
            {
                _vues[v].PerformClick();
                List<Carte> vues = _grille.Cartes;
                if (vues.Count != _vues[v].Nombre) throw new InvalidOperationException(_vues[v].Text + " : " + vues.Count + " cartes au lieu de " + _vues[v].Nombre);
                for (int i = 0; i < vues.Count; i++)
                {
                    if (vues[i].Cadre.Right > _grille.ClientSize.Width || vues[i].Cadre.Bottom > Math.Max(_grille.ClientSize.Height, _grille.AutoScrollMinSize.Height))
                        throw new InvalidOperationException("Carte hors du cadre : " + vues[i].Nom);
                    if (vues[i].TexteCoupe()) throw new InvalidOperationException("Texte coupé : " + vues[i].Nom);
                    for (int j = i + 1; j < vues.Count; j++)
                        if (vues[i].Cadre.IntersectsWith(vues[j].Cadre)) throw new InvalidOperationException("Cartes superposées : " + vues[i].Nom + " / " + vues[j].Nom);
                }
                _grille.ValideClavier();
            }
            if (_vues[_vues.Count - 1].Bottom > Height) throw new InvalidOperationException("Catégories hors du cadre.");
            if (_grille.HorizontalScroll.Visible) throw new InvalidOperationException("Défilement horizontal inattendu.");
            _recherche.Text = "zzz_rien";
            if (_grille.Cartes.Count != 0) throw new InvalidOperationException("Une recherche sans résultat montre encore des cartes.");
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
                _anim = Anim.Tween(Mouvement.Survol, t => { if (!IsDisposed) { Survol = depart + (cible - depart) * t; Invalidate(); } });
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

        /// <summary>
        /// Titres et cartes d'un seul tenant. Quatre-vingt-dix contrôles Windows figeaient la première
        /// ouverture 0,5 à 0,8 s, et chaque changement de catégorie de 0,2 à 0,3 s (mesuré, 26/12/2026).
        /// </summary>
        private sealed class Grille : ScrollableControl
        {
            private readonly Action<Carte> _clic;
            private readonly List<Carte> _v = new List<Carte>();
            private readonly List<KeyValuePair<int, RangementOutils.Categorie>> _titres = new List<KeyValuePair<int, RangementOutils.Categorie>>();
            private Carte _survol, _choix;

            public Grille(Action<Carte> clic)
            {
                _clic = clic;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                    | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
                AutoScroll = true; TabStop = true; BackColor = FpsUi.BgMain;
                Theme.BarresSombres(this);
                Name = "outils-grille"; AccessibleName = "Outils"; AccessibleRole = AccessibleRole.List;
            }

            public List<Carte> Cartes { get { return _v; } }

            public void Definir(List<KeyValuePair<RangementOutils.Categorie, List<Carte>>> sections, bool enHaut)
            {
                int defile = enHaut ? 0 : -AutoScrollPosition.Y;
                _v.Clear(); _titres.Clear();
                // La place de la barre est toujours comptée : son apparition ne décale pas les cartes.
                int largeur = Math.Max(280, Width - SystemInformation.VerticalScrollBarWidth - 6);
                int colonnes = Math.Max(1, Math.Min(4, (largeur + Ecart) / (290 + Ecart)));
                int carteL = (largeur - (colonnes - 1) * Ecart) / colonnes, y = 0;
                foreach (KeyValuePair<RangementOutils.Categorie, List<Carte>> s in sections)
                {
                    _titres.Add(new KeyValuePair<int, RangementOutils.Categorie>(y, s.Key));
                    y += TitreH;
                    for (int i = 0; i < s.Value.Count; i++)
                    {
                        s.Value[i].Cadre = new Rectangle((i % colonnes) * (carteL + Ecart), y + (i / colonnes) * (CarteH + Ecart), carteL, CarteH);
                        _v.Add(s.Value[i]);
                    }
                    y += ((s.Value.Count + colonnes - 1) / colonnes) * (CarteH + Ecart) + 14;
                }
                _survol = null; Cursor = Cursors.Default;
                if (!_v.Contains(_choix)) _choix = null;
                AutoScrollMinSize = new Size(0, y);
                AutoScrollPosition = new Point(0, defile);
                Invalidate();
            }

            /// <summary>Cadre à l'écran de la grille, défilement compris.</summary>
            public Rectangle CadreVisible(Carte c)
            {
                Rectangle r = c.Cadre; r.Offset(0, AutoScrollPosition.Y); return r;
            }

            public void Redessine(Carte c)
            {
                if (c != null && !IsDisposed) Invalidate(CadreVisible(c));
            }

            private bool EnAvant(Carte c) { return c == _survol || (c == _choix && Focused && ShowFocusCues); }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics; g.Clear(FpsUi.BgMain);
                if (_v.Count == 0)
                {
                    OnyxDesign.Text(g, "Aucun outil ne correspond. Essaie un mot plus court, ou décris le souci : « ping », « espace », « saccade »…",
                        FpsUi.Body, FpsUi.Dim, new Rectangle(0, 12, ClientSize.Width - 8, 60), true);
                    return;
                }
                int dy = AutoScrollPosition.Y;
                foreach (KeyValuePair<int, RangementOutils.Categorie> t in _titres)
                {
                    int y = t.Key + dy;
                    if (y > e.ClipRectangle.Bottom || y + TitreH < e.ClipRectangle.Top) continue;
                    int l = TextRenderer.MeasureText(g, t.Value.Nom, FpsUi.H2, Size.Empty, TextFormatFlags.NoPadding).Width;
                    OnyxDesign.Text(g, t.Value.Nom, FpsUi.H2, FpsUi.Ink, new Rectangle(0, y + 8, l + 4, 28));
                    OnyxDesign.Text(g, t.Value.Aide, FpsUi.Small, FpsUi.Dim, new Rectangle(l + 16, y + 15, Math.Max(1, ClientSize.Width - l - 16), 20));
                }
                foreach (Carte c in _v)
                {
                    Rectangle r = CadreVisible(c);
                    if (r.IntersectsWith(e.ClipRectangle)) c.Peint(g, r, EnAvant(c));
                }
            }

            private Carte Sous(Point p)
            {
                p.Offset(0, -AutoScrollPosition.Y);
                foreach (Carte c in _v) if (c.Cadre.Contains(p)) return c;
                return null;
            }

            private void Survole(Carte c)
            {
                if (c == _survol) return;
                Carte avant = _survol; _survol = c;
                Redessine(avant); Redessine(c);
                Cursor = c == null ? Cursors.Default : Cursors.Hand;
            }

            protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Survole(Sous(e.Location)); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Survole(null); }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button == MouseButtons.Left) Focus();
            }

            protected override void OnMouseClick(MouseEventArgs e)
            {
                base.OnMouseClick(e);
                Carte c = e.Button == MouseButtons.Left ? Sous(e.Location) : null;
                if (c == null) return;
                Choisit(c); _clic(c);
            }

            protected override void OnGotFocus(EventArgs e)
            {
                base.OnGotFocus(e);
                if (_choix == null && _v.Count > 0) _choix = _v[0];
                Redessine(_choix);
            }

            protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Redessine(_choix); }

            /// <summary>Carte choisie au clavier : dessinée, annoncée au lecteur d'écran et amenée à l'écran.</summary>
            private void Choisit(Carte c)
            {
                if (c == null || c == _choix) return;
                Carte avant = _choix; _choix = c;
                int haut = -AutoScrollPosition.Y;
                if (c.Cadre.Top < haut) AutoScrollPosition = new Point(0, Math.Max(0, c.Cadre.Top - TitreH));
                else if (c.Cadre.Bottom > haut + ClientSize.Height) AutoScrollPosition = new Point(0, c.Cadre.Bottom + Ecart - ClientSize.Height);
                Redessine(avant); Redessine(c);
                if (IsHandleCreated) AccessibilityNotifyClients(AccessibleEvents.Focus, _v.IndexOf(c));
            }

            /// <summary>Carte de la rangée suivante (sens 1) ou précédente (-1), la plus proche de la même colonne.</summary>
            private Carte Rangee(Carte de, int sens)
            {
                Carte mieux = null;
                foreach (Carte c in _v)
                {
                    int dy = (c.Cadre.Top - de.Cadre.Top) * sens;
                    if (dy <= 0) continue;
                    if (mieux == null) { mieux = c; continue; }
                    int my = (mieux.Cadre.Top - de.Cadre.Top) * sens;
                    if (dy < my || (dy == my && Math.Abs(c.Cadre.Left - de.Cadre.Left) < Math.Abs(mieux.Cadre.Left - de.Cadre.Left))) mieux = c;
                }
                return mieux;
            }

            protected override bool IsInputKey(Keys k)
            {
                switch (k) { case Keys.Up: case Keys.Down: case Keys.Left: case Keys.Right: case Keys.Enter: return true; }
                return base.IsInputKey(k);
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                base.OnKeyDown(e);
                if (_v.Count == 0) return;
                Carte de = _choix ?? _v[0];
                int i = _v.IndexOf(de);
                switch (e.KeyCode)
                {
                    case Keys.Right: Choisit(_v[Math.Min(_v.Count - 1, i + 1)]); break;
                    case Keys.Left: Choisit(_v[Math.Max(0, i - 1)]); break;
                    case Keys.Down: Choisit(Rangee(de, 1)); break;
                    case Keys.Up: Choisit(Rangee(de, -1)); break;
                    case Keys.Home: Choisit(_v[0]); break;
                    case Keys.End: Choisit(_v[_v.Count - 1]); break;
                    case Keys.PageDown: for (int n = 0; n < 4; n++) Choisit(Rangee(_choix ?? de, 1)); break;
                    case Keys.PageUp: for (int n = 0; n < 4; n++) Choisit(Rangee(_choix ?? de, -1)); break;
                    case Keys.Enter: case Keys.Space: Choisit(de); _clic(de); break;
                    default: return;
                }
                e.Handled = true;
            }

#if BTTEST
            /// <summary>Les flèches atteignent la dernière carte et reviennent, en la gardant à l'écran.</summary>
            internal void ValideClavier()
            {
                _choix = _v[0];
                for (int n = 0; n < _v.Count; n++) OnKeyDown(new KeyEventArgs(Keys.Down));
                if (_choix.Cadre.Top != _v[_v.Count - 1].Cadre.Top) throw new InvalidOperationException("Clavier : dernière rangée non atteinte.");
                if (!ClientRectangle.Contains(CadreVisible(_choix))) throw new InvalidOperationException("Clavier : carte choisie hors de l'écran.");
                OnKeyDown(new KeyEventArgs(Keys.Home));
                if (_choix != _v[0] || !ClientRectangle.Contains(CadreVisible(_choix))) throw new InvalidOperationException("Clavier : retour au début manqué.");
                AccessibleObject a = AccessibilityObject;
                if (a.GetChildCount() != _v.Count || a.GetChild(0).Name != _v[0].Nom) throw new InvalidOperationException("Lecteur d'écran : cartes absentes.");
                _choix = null; AutoScrollPosition = Point.Empty;
            }
#endif

            protected override AccessibleObject CreateAccessibilityInstance() { return new GrilleAcc(this); }

            private sealed class GrilleAcc : ControlAccessibleObject
            {
                private readonly Grille _g;
                public GrilleAcc(Grille g) : base(g) { _g = g; }
                public override AccessibleRole Role { get { return AccessibleRole.List; } }
                public override int GetChildCount() { return _g._v.Count; }
                public override AccessibleObject GetChild(int index) { return index >= 0 && index < _g._v.Count ? new CarteAcc(_g, _g._v[index], this) : null; }
                public override AccessibleObject GetFocused() { return _g.Focused && _g._choix != null ? new CarteAcc(_g, _g._choix, this) : base.GetFocused(); }
            }

            private sealed class CarteAcc : AccessibleObject
            {
                private readonly Grille _g; private readonly Carte _c; private readonly AccessibleObject _parent;
                public CarteAcc(Grille g, Carte c, AccessibleObject parent) { _g = g; _c = c; _parent = parent; }
                public override string Name { get { return _c.Nom; } }
                public override string Description { get { return _c.Description; } }
                public override AccessibleRole Role { get { return _c.Action.Lit != null ? AccessibleRole.CheckButton : AccessibleRole.PushButton; } }
                public override AccessibleObject Parent { get { return _parent; } }
                public override string DefaultAction { get { return _c.Action.Lit != null ? "Basculer" : "Ouvrir"; } }
                public override void DoDefaultAction() { _g._clic(_c); }
                public override AccessibleStates State
                {
                    get
                    {
                        AccessibleStates s = AccessibleStates.Focusable;
                        if (_c.Etat == true) s |= AccessibleStates.Checked;
                        if (_g.Focused && _g._choix == _c) s |= AccessibleStates.Focused;
                        return s;
                    }
                }
                public override Rectangle Bounds { get { return _g.RectangleToScreen(_g.CadreVisible(_c)); } }
            }
        }

        /// <summary>Une carte de la grille : peinte par elle, sans fenêtre Windows à elle.</summary>
        private sealed class Carte
        {
            public readonly ActionOutil Action;
            public readonly string Nom;
            public Rectangle Cadre;
            private readonly string _aide;
            private readonly Action<Carte> _change;
            private bool? _etat;

            public Carte(RangementOutils.Outil o, ActionOutil action, Action<Carte> change)
            {
                Nom = o.Nom; Action = action; _aide = o.Aide; _change = change;
            }

            /// <summary>Interrupteur : null tant que l'état n'est pas lu.</summary>
            public bool? Etat
            {
                get { return _etat; }
                set { if (_etat != value) { _etat = value; _change(this); } }
            }

            public string Description { get { return _aide + (_etat == null ? "" : _etat.Value ? " Activé." : " Désactivé."); } }

#if BTTEST
            internal bool TexteCoupe()
            {
                return TextRenderer.MeasureText(Nom, FpsUi.H3, Size.Empty, TextFormatFlags.NoPadding).Width > Cadre.Width - 74
                    || TextRenderer.MeasureText(_aide, FpsUi.Small, new Size(Cadre.Width - 32, 999), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height > 38;
            }
#endif

            public void Peint(Graphics g, Rectangle r, bool avant)
            {
                OnyxDesign.PaintCard(g, r, FpsUi.BlendGold(FpsUi.Card, avant ? .05f : 0f), avant ? FpsUi.GoldDim : FpsUi.Border, 10);
                OnyxDesign.Text(g, Nom, FpsUi.H3, avant ? FpsUi.Gold : FpsUi.Ink, new Rectangle(r.X + 16, r.Y + 13, r.Width - 74, 22));
                OnyxDesign.Text(g, _aide, FpsUi.Small, FpsUi.Dim, new Rectangle(r.X + 16, r.Y + 38, r.Width - 32, 38), true);
                if (Action.Lit != null) PeintInterrupteur(g, new RectangleF(r.Right - 50, r.Y + 14, 34, 18));
                else OnyxDesign.Text(g, "›", FpsUi.H2, avant ? FpsUi.Gold : FpsUi.Dim2, new Rectangle(r.Right - 26, r.Y + 8, 14, 28));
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
