using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BTOptimizer
{
    // Accueil, « Ton QG » : ce que le joueur a gagné, sa dernière partie, ses défis, puis l'état du PC.
    internal class PageDashboard : FpsPage
    {
        private static readonly Font HeroFont = FpsUi.F(30f, true);
        private readonly HwMonitor _monitor = new HwMonitor();
        private readonly Timer _timer = new Timer { Interval = 1500 };
        private readonly BufferedPanel _scroll = new BufferedPanel(), _content = new BufferedPanel();
        private readonly BufferedPanel _hero = new BufferedPanel(), _defis = new BufferedPanel(), _pro = new BufferedPanel { Visible = false };
        private readonly BandeNiveau _niveau;
        private readonly LigneDefi[] _lignes = new LigneDefi[3];
        private readonly BufferedPanel[] _metrics = new BufferedPanel[3];
        private readonly Queue<double>[] _history = { new Queue<double>(), new Queue<double>(), new Queue<double>() };
        private readonly Color[] _series = { FpsUi.Gold, FpsUi.GraphSecondary, FpsUi.Ok };
        private readonly string[] _names = { "PROCESSEUR", "CARTE GRAPHIQUE", "MÉMOIRE RAM" };
        private readonly double[] _values = { double.NaN, double.NaN, double.NaN };
        private readonly Button _optimize, _pret, _rejouer, _voirPro;
        private readonly DashboardShortcut[] _tuiles;
        private readonly DashboardShortcut _sante;
        private AccueilJeu.Carte _partie;   // null : aucune partie enregistrée, l'accueil garde son accroche
        private GameScan.GameInfo _jeu;     // le jeu de la dernière partie, s'il est encore installé
        private Image _jaquette;
        private string _jeuCherche;
        private ProgressionMachine.Vue _vue;
        private float _entree = 1, _reflet = -1;   // _entree : 0 = cartes décalées, 1 = en place ; _reflet : -1 = aucun
        private bool _entreeFaite;
        private Anim.Handle _arrivee, _lueur;
        // Encart « Mes jeux suivis » : caché tant qu'aucun jeu suivi n'est gratuit, en promo ou à paraître.
        private readonly BufferedPanel _suivis = new BufferedPanel { Name = "dashboard-suivis", Visible = false };
        private readonly Button _voirSuivis;
        private List<AccueilSouhaits.Ligne> _lignesSuivis = new List<AccueilSouhaits.Ligne>();
        private string _resumeSuivis = "";
        private const int HauteurSuivis = 168, LignesSuivis = 3;
        private ScrollWheelFilter _wheel;
        private bool _sampling, _disposed;
        private HwSample _sample;
        private const int Samples = 40;

        public PageDashboard(DashboardForm host) : base(host)
        {
            _scroll.Name = "dashboard-scroll";
            _scroll.AutoScroll = true;
            _scroll.BackColor = _content.BackColor = FpsUi.BgMain;
            Controls.Add(_scroll); _scroll.Controls.Add(_content);
            _wheel = new ScrollWheelFilter(_scroll); Application.AddMessageFilter(_wheel);
            _niveau = new BandeNiveau(() => Host.Goto(5)) { Name = "dashboard-niveau" };
            _content.Controls.Add(_niveau);

            _hero.BackColor = _defis.BackColor = _pro.BackColor = FpsUi.BgMain;
            _hero.Paint += PaintHero; _defis.Paint += PaintDefis; _pro.Paint += PaintPro;
            _content.Controls.AddRange(new Control[] { _hero, _defis });
            _rejouer = OnyxDesign.PrimaryButton("Rejouer"); _rejouer.Visible = false;
            _rejouer.Click += (s, e) => Rejoue();
            _optimize = OnyxDesign.PrimaryButton("Optimiser mon PC");
            _optimize.Name = "dashboard-optimize";
            _optimize.Click += (s, e) => Host.Goto(1);
            _pret = OnyxDesign.AccentButton("Prêt pour le match ?");
            _pret.AccessibleDescription = "Vérifie ton PC avant de jouer";
            _pret.Click += (s, e) => Host.OpenDialog(new TournamentForm(Host.Log));
            _hero.Controls.AddRange(new Control[] { _rejouer, _optimize, _pret });
            for (int i = 0; i < 3; i++) { _lignes[i] = new LigneDefi(OuvreDefi); _defis.Controls.Add(_lignes[i]); }

            for (int i = 0; i < 3; i++)
            {
                int metric = i;
                var panel = new BufferedPanel { BackColor = FpsUi.BgMain };
                panel.Paint += (s, e) => PaintMetric(e.Graphics, panel.ClientRectangle, metric);
                panel.Cursor = Cursors.Hand;
                panel.Click += (s, e) => Host.Goto(7);
                OnyxDesign.HoverCard(panel);
                _metrics[i] = panel;
            }
            _sante = new DashboardShortcut(NavIcons.CheckUp, "Santé de mon PC", "Une note sur 100, et pourquoi", () => Host.OpenDialog(new HealthForm(Host.Log)));
            _tuiles = new[]
            {
                new DashboardShortcut(NavIcons.Souris, "M'entraîner à la visée", "Une minute, tes records", () => Host.OpenDialog(new ViseeForm(Host.Log))),
                new DashboardShortcut(NavIcons.Jeux, "Bilan de mes parties", "Temps de jeu et FPS mesurés", () => Host.OpenDialog(new BilanJeuForm(JournalJeu.Parties, DateTime.Now))),
                new DashboardShortcut(NavIcons.Collection, "Mon année", "Ton année de jeu, en images", () => Host.OpenDialog(new MonAnneeForm())),
                new DashboardShortcut(NavIcons.Optimisations, "Optimiser Windows", "Les réglages utiles à ce PC", () => Host.Goto(1)),
                _sante,
                new DashboardShortcut(NavIcons.Laboratoire, "Mesurer mes FPS", "Avant, après, sans deviner", () => Host.Goto(4))
            };
            foreach (var t in _tuiles) _content.Controls.Add(t);
            foreach (var m in _metrics) _content.Controls.Add(m);
            JournalJeu.Change += RelitPartie;   // une partie vient de se terminer
            ProgressionMachine.Gagne += XpGagnee;
            _suivis.BackColor = FpsUi.BgMain; _suivis.Paint += PaintSuivis;
            _voirSuivis = OnyxDesign.Button("Voir les bons plans  →");
            _voirSuivis.AccessibleName = "Ouvrir les jeux suivis dans Bons plans";
            _voirSuivis.Click += (s, e) => Host.Goto(DashboardForm.PageBonsPlansIdx);
            _suivis.Controls.Add(_voirSuivis); _content.Controls.Add(_suivis);
            _voirPro = OnyxDesign.AccentButton("Découvrir ONYX Pro");
            _voirPro.Click += (s, e) => { Host.OpenDialog(new OffreProForm()); RelitProgression(); };
            _pro.Controls.Add(_voirPro); _content.Controls.Add(_pro);
            _timer.Tick += (s, e) => Sample();
            Resize += (s, e) => DoLayout();
        }

        public override void OnShown()
        {
            RafraichitSuivis(); RelitPartie(); RelitProgression();
            if (!_entreeFaite && Anim.On) Arrive();
            _entreeFaite = true;
            DoLayout(); _hero.Invalidate();
            Sample(); _timer.Start();
        }
        internal bool MinuteurActif { get { return _timer.Enabled; } }
        public override void OnFenetreVisible(bool visible)
        {
            if (_disposed) return;
            if (visible && Visible) { RelitProgression(); Sample(); _timer.Start(); } else _timer.Stop();
        }
        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible && !_disposed) _timer.Stop();
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing && !_disposed)
            {
                _disposed = true; _timer.Dispose(); JournalJeu.Change -= RelitPartie; ProgressionMachine.Gagne -= XpGagnee;
                if (_arrivee != null) _arrivee.Cancelled = true;
                if (_lueur != null) _lueur.Cancelled = true;
                if (_jaquette != null) { _jaquette.Dispose(); _jaquette = null; }
                if (_wheel != null) { Application.RemoveMessageFilter(_wheel); _wheel = null; }
                // Si une lecture est en cours, son worker libère le moniteur à sa sortie.
                lock (_monitor) { if (!_sampling) _monitor.Dispose(); }
            }
            base.Dispose(disposing);
        }

        /// <summary>Vrai si le joueur a l'accueil sous les yeux : une montée d'XP s'y joue, sinon elle attend.</summary>
        internal bool AuPremierPlan
        {
            get { return !_disposed && Visible && Host.Visible && Host.WindowState != FormWindowState.Minimized; }
        }

        // Première ouverture : les cartes se posent l'une après l'autre, puis un reflet passe sur la grande carte.
        private void Arrive()
        {
            _entree = 0;
            _arrivee = Anim.Tween(Mouvement.Entree, Ease.Linear, p => { if (_disposed) return; _entree = p; DoLayout(); }, () =>
            {
                if (_disposed) return;
                _entree = 1; DoLayout();
                if (Anim.On) _lueur = Anim.Tween(Mouvement.Compteur, Ease.InOutCubic, p => { if (_disposed) return; _reflet = p; _hero.Invalidate(); },
                    () => { if (_disposed) return; _reflet = -1; _hero.Invalidate(); });
            });
        }

        private void XpGagnee(Progression.Resultat r, bool premier) { RelitProgression(); }

        /// <summary>Journaux et licence sont sur le disque : lus hors du fil graphique.</summary>
        private void RelitProgression()
        {
            Task.Run(() =>
            {
                ProgressionMachine.Vue v = ProgressionMachine.Compte();
                if (v != null) { EmblemeRang.Prete(Progression.Niveau(v.XpVu)); EmblemeRang.Prete(v.Niveau); }
                BilanAuto.Releve b = null; bool pro = false;
                try { b = HealthForm.DernierBilan(); } catch (Exception ex) { JournalTechnique.Echec("Accueil.Bilan", ex); }
                try { OffrePro.Statut s = OffreProMachine.Statut; pro = s == OffrePro.Statut.Gratuit || s == OffrePro.Statut.Expiree; }
                catch (Exception ex) { JournalTechnique.Echec("Accueil.Pro", ex); }
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        if (_disposed) return;
                        bool anime = AuPremierPlan;
                        if (v != null)
                        {
                            _vue = v; _niveau.Montre(v, anime);
                            for (int i = 0; i < _lignes.Length && i < v.Defis.Count; i++) _lignes[i].Montre(v.Defis[i], v.Faits[i], anime);
                            _defis.Invalidate();
                        }
                        if (b != null)
                        {
                            int jours = Math.Max(0, (int)(DateTime.Today - b.Quand.Date).TotalDays);
                            _sante.Dit(b.Note + " / 100, " + (jours == 0 ? "vérifié aujourd'hui" : jours == 1 ? "vérifié hier" : "vérifié il y a " + jours + " jours"), b.Note < 70);
                        }
                        if (_pro.Visible != pro) { _pro.Visible = pro; DoLayout(); }
                    }));
                }
                catch (InvalidOperationException) { }   // page pas encore affichée ou déjà fermée : relue au prochain affichage
            });
        }

        private void OuvreDefi(Progression.Defi d)
        {
            if (d.Famille == Progression.Famille.Jeu) Host.Goto(2);
            else if (d.Famille == Progression.Famille.Visee) Host.OpenDialog(new ViseeForm(Host.Log));
            else if (d.Id == "bilan") Host.OpenDialog(new HealthForm(Host.Log));
            else if (d.Id == "match") Host.OpenDialog(new TournamentForm(Host.Log));
            else Host.Goto(3);
        }

        /// <summary>Le journal est sur le disque : lu hors du fil graphique.</summary>
        private void RelitPartie()
        {
            Task.Run(() =>
            {
                AccueilJeu.Carte c = AccueilJeu.De(ProgressionMachine.Parties(), DateTime.Now);
                try { BeginInvoke((Action)(() => { if (_disposed) return; _partie = c; _hero.Invalidate(); })); }
                catch (InvalidOperationException) { }   // page pas encore affichée ou déjà fermée : relue au prochain affichage
                if (c != null) ChercheJeu(c.Jeu);
            });
        }

        // Le bouton « Rejouer » n'apparaît que si le jeu est encore installé. La jaquette vient du PC, jamais du réseau.
        private void ChercheJeu(string nom)
        {
            if (_jeuCherche == nom) return;
            _jeuCherche = nom;
            GameScan.GameInfo trouve = null; Image image = null;
            try
            {
                List<GameScan.GameInfo> jeux = GameScan.Known(); GameScan.Detect(jeux); PageGames.MergeScanned(jeux);
                foreach (GameScan.GameInfo g in jeux)
                    if (g.Detected && (g.SteamId > 0 || g.InstallPath != null) && BibliothequeJeux.MemeJeu(g.Name, g.SteamId, g.Keywords, nom, 0)) { trouve = g; break; }
                if (trouve != null) image = GameArt.Locale(trouve.SteamId);
            }
            catch (Exception ex) { JournalTechnique.Echec("Accueil.ChercheJeu", ex); }
            try
            {
                BeginInvoke((Action)(() =>
                {
                    if (_disposed) { if (image != null) image.Dispose(); return; }
                    if (_jaquette != null) _jaquette.Dispose();
                    _jeu = trouve; _jaquette = image; DoLayout(); _hero.Invalidate();
                }));
            }
            catch (InvalidOperationException) { if (image != null) image.Dispose(); _jeuCherche = null; }   // page fermée ou pas encore affichée
        }

#if BTTEST
        /// <summary>Jeu et jaquette inventés, pour photographier l'accueil d'un joueur dont le jeu est installé.</summary>
        internal void JeuPourCapture(Image jaquette)
        {
            _jeu = new GameScan.GameInfo { Name = "Fortnite" };
            if (_jaquette != null) _jaquette.Dispose();
            _jaquette = jaquette; DoLayout(); _hero.Invalidate();
        }
#endif

        private void Rejoue()
        {
            if (_jeu == null) return;
            try { if (!GameDetailForm.Demarre(_jeu)) MessageBox.Show(this, "Exécutable introuvable. Lance le jeu depuis la page Jeux.", "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Information); }
            catch (Exception ex) { MessageBox.Show(this, "Impossible de lancer le jeu : " + ex.Message, "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        private void DoLayout()
        {
            _scroll.SetBounds(30, 92, Math.Max(300, Width - 46), Math.Max(120, Height - 108));
            int width = Math.Max(300, _scroll.Width - SystemInformation.VerticalScrollBarWidth - 1);
            const int e = 14, niveau = 84, tuile = 84, mesure = 96;
            bool empile = width < 640;   // petit écran : les défis passent sous la partie
            int reste = _scroll.Height - (niveau + 2 * tuile + mesure + 4 * e);
            int hero = Math.Max(236, Math.Min(320, reste)), cote = empile ? width : 324;
            int y = 0;
            Pose(_niveau, 0, 0, y, width, niveau); y += niveau + e;
            Pose(_hero, 1, 0, y, empile ? width : width - cote - e, hero);
            if (empile) y += hero + e;
            Pose(_defis, 2, empile ? 0 : width - cote, y, cote, empile ? 236 : hero); y += (empile ? 236 : hero) + e;
            int pas = (_defis.Height - 60) / 3;
            for (int i = 0; i < 3; i++) _lignes[i].SetBounds(8, 48 + i * pas, cote - 16, 50);
            bool joue = _jeu != null;
            _rejouer.Visible = joue; _optimize.Visible = !joue;
            (joue ? _rejouer : _optimize).SetBounds(28, hero - 62, 174, 42);
            _pret.SetBounds(214, hero - 62, 190, 42);
            int cell = (width - 2 * e) / 3;
            for (int i = 0; i < 6; i++) Pose(_tuiles[i], 3 + i / 3, i % 3 * (cell + e), y + i / 3 * (tuile + e), cell, tuile);
            y += 2 * (tuile + e);
            for (int i = 0; i < 3; i++) Pose(_metrics[i], 5, i * (cell + e), y, cell, mesure);
            y += mesure;
            if (_suivis.Visible) { y += e; Pose(_suivis, 6, 0, y, width, HauteurSuivis); _voirSuivis.SetBounds(width - 236, 18, 216, 32); y += HauteurSuivis; }
            if (_pro.Visible) { y += e; Pose(_pro, 6, 0, y, width, 92); _voirPro.SetBounds(width - 222, 25, 200, 42); y += 92; }
            _content.Size = new Size(width, y);
        }

        // Chaque rangée part un peu après la précédente et remonte de quelques pixels.
        private void Pose(Control c, int rang, int x, int y, int l, int h)
        {
            float p = Math.Max(0, Math.Min(1, _entree * 2.2f - rang * .2f));
            c.SetBounds(x, y + (int)Math.Round((1 - Ease.OutCubic(p)) * 46), l, h);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Draw(e.Graphics, "Ton QG", FpsUi.H1, FpsUi.Ink, new Rectangle(30, 20, Width - 60, 36));
            Draw(e.Graphics, "Ta progression, tes parties et ton PC au même endroit.", FpsUi.Body, FpsUi.Dim, new Rectangle(31, 59, Width - 62, 23));
        }

        private void PaintHero(object sender, PaintEventArgs e)
        {
            var g = e.Graphics; var r = _hero.ClientRectangle;
            Color fond = Color.FromArgb(25, 23, 19);
            OnyxDesign.PaintCard(g, r, fond, OnyxDesign.Edge, 16f);
            bool image = r.Width >= 560;
            int split = image ? r.Width - Math.Min(300, r.Width - 420) : r.Width - 16;
            var state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var clip = FpsUi.Round(new RectangleF(1, 1, r.Width - 2, r.Height - 2), 15)) g.SetClip(clip);
            if (image && _jaquette != null)
            {
                // La jaquette remplit le côté droit et se fond dans la carte.
                var zone = new Rectangle(split, 1, r.Width - split - 1, r.Height - 2);
                float k = Math.Max(zone.Width / (float)_jaquette.Width, zone.Height / (float)_jaquette.Height);
                float l = zone.Width / k, h = zone.Height / k;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(_jaquette, zone, (_jaquette.Width - l) / 2, (_jaquette.Height - h) * .3f, l, h, GraphicsUnit.Pixel);
                using (var b = new LinearGradientBrush(new Rectangle(zone.X - 1, 0, zone.Width + 2, r.Height), fond, Color.FromArgb(20, fond), 0f) { WrapMode = WrapMode.TileFlipX }) g.FillRectangle(b, new Rectangle(zone.X - 1, zone.Y, zone.Width + 1, zone.Height));
            }
            using (var pen = new Pen(Color.FromArgb(48, FpsUi.Gold))) g.DrawLine(pen, 28, 1, r.Width - 28, 1);
            if (_reflet >= 0)
            {
                float x = -140 + (r.Width + 280) * _reflet;
                var bande = new RectangleF(x - 70, -40, 140, r.Height + 80);
                using (var b = new LinearGradientBrush(bande, Color.Transparent, Color.Transparent, 0f))
                {
                    b.InterpolationColors = new ColorBlend { Colors = new[] { Color.Transparent, Color.FromArgb(34, FpsUi.Gold), Color.Transparent }, Positions = new[] { 0f, .5f, 1f } };
                    g.FillRectangle(b, bande);
                }
            }
            g.Restore(state);
            int large = split - 40;
            if (_partie != null)
            {
                Draw(g, "MA DERNIÈRE PARTIE  ·  " + _partie.Quand, FpsUi.Small, FpsUi.Gold, new Rectangle(28, 20, large, 22));
                Draw(g, _partie.Jeu, HeroFont, FpsUi.Ink, new Rectangle(25, 40, large + 12, 54));
                Draw(g, _partie.Bilan, FpsUi.H3, FpsUi.Ink, new Rectangle(28, 100, large, 26));
                Draw(g, _partie.Comparaison, FpsUi.Body, _partie.Sens < 0 ? FpsUi.Gold : _partie.Sens > 0 ? FpsUi.Ok : FpsUi.Dim, new Rectangle(28, 128, large, 40), true);
            }
            else
            {
                Draw(g, "BIENVENUE", FpsUi.Small, FpsUi.Gold, new Rectangle(28, 20, large, 22));
                Draw(g, "Ton PC,", HeroFont, FpsUi.Ink, new Rectangle(25, 40, large + 12, 54));
                Draw(g, "prêt à jouer.", HeroFont, FpsUi.Gold, new Rectangle(25, 86, large + 12, 54));
                Draw(g, "Joue avec ONYX ouvert : ta première partie apparaîtra ici.", FpsUi.Small, FpsUi.Dim, new Rectangle(28, 144, large, 22));
            }
            if (_jaquette == null && r.Width - split >= 240) DrawChip(g, new Rectangle(split + (r.Width - split) / 2 - 55, (r.Height - 110) / 2, 110, 110));
        }

        private void PaintDefis(object sender, PaintEventArgs e)
        {
            var g = e.Graphics; var r = _defis.ClientRectangle;
            OnyxDesign.PaintCard(g, r, FpsUi.Card, FpsUi.Border, 16);
            int faits = 0;
            if (_vue != null) for (int i = 0; i < _vue.Defis.Count; i++) if (_vue.Faits[i] >= _vue.Defis[i].But) faits++;
            Draw(g, "Défis de la semaine", FpsUi.H3, FpsUi.Ink, new Rectangle(18, 16, r.Width - 140, 24));
            bool tous = faits == 3;
            TextRenderer.DrawText(g, tous ? "3 sur 3, bravo" : Progression.Reste(DateTime.Now), FpsUi.Small, new Rectangle(r.Width - 128, 19, 110, 20), tous ? FpsUi.Ok : FpsUi.Dim,
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.Right);
        }

        // Vu seulement quand la vente est ouverte et que l'utilisateur est en gratuit. Rien n'est caché ni bloqué ici.
        private void PaintPro(object sender, PaintEventArgs e)
        {
            var g = e.Graphics; var r = _pro.ClientRectangle;
            OnyxDesign.PaintCard(g, r, Color.FromArgb(32, 28, 21), FpsUi.GoldDim, 14);
            Draw(g, "Laisse ONYX s'en occuper à chaque partie", FpsUi.H3, FpsUi.Gold, new Rectangle(22, 14, r.Width - 260, 24));
            Draw(g, "Profils par jeu automatiques, préréglage eSport, réglages remis après une mise à jour de Windows.", FpsUi.Small, FpsUi.Ink, new Rectangle(22, 40, r.Width - 260, 20));
            Draw(g, OffrePro.PrixAn + " par an ou " + OffrePro.PrixVie + " à vie. Paiement unique, sans renouvellement automatique.", FpsUi.Tiny, FpsUi.Dim, new Rectangle(22, 62, r.Width - 260, 18));
        }

        private static void DrawChip(Graphics g, Rectangle r)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(Color.FromArgb(52, FpsUi.Gold)))
            {
                for (int i = 0; i < 6; i++)
                {
                    int offset = 18 + i * 15;
                    g.DrawLine(pen, r.Left - 42, r.Top + offset, r.Left, r.Top + offset);
                    g.DrawLine(pen, r.Right, r.Top + offset, r.Right + 42, r.Top + offset);
                    g.DrawLine(pen, r.Left + offset, r.Top - 22, r.Left + offset, r.Top);
                    g.DrawLine(pen, r.Left + offset, r.Bottom, r.Left + offset, r.Bottom + 12);
                }
            }
            OnyxDesign.PaintCard(g, Rectangle.Inflate(r, 9, 9), Color.FromArgb(32, 28, 21), OnyxDesign.Edge, 16);
            OnyxDesign.PaintCard(g, r, FpsUi.RailBg, FpsUi.GoldDim, 12);
            NavIcons.Draw(g, NavIcons.Jeux, new RectangleF(r.X + 28, r.Y + 22, 54, 54), FpsUi.Gold);
            TextRenderer.DrawText(g, "ONYX", FpsUi.Small, new Rectangle(r.X, r.Y + 78, r.Width, 20), FpsUi.Dim,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
        }
        private void PaintMetric(Graphics g, Rectangle r, int index)
        {
            OnyxDesign.PaintCard(g, r, FpsUi.Card, FpsUi.Border, 10f);
            using (var brush = new SolidBrush(_series[index])) g.FillRectangle(brush, 1, 20, 3, 54);
            Draw(g, _names[index], FpsUi.Tiny, FpsUi.Dim, new Rectangle(18, 12, r.Width - 36, 20));
            Draw(g, Percent(_values[index]), OnyxDesign.Number, FpsUi.Ink, new Rectangle(16, 28, 128, 46));
            string detail = index == 0 ? Environment.ProcessorCount + " processeurs logiques"
                : index == 1 ? (_sample != null && _sample.Gpu != null && _sample.Gpu.Ok ? _sample.Gpu.Name : "Capteur GPU")
                : _sample != null && _sample.RamTotalMB > 0 ? (_sample.RamUsedMB / 1024.0).ToString("0.0") + " / " + (_sample.RamTotalMB / 1024.0).ToString("0.0") + " Go" : "Lecture en cours…";
            Draw(g, detail, FpsUi.Tiny, FpsUi.Dim2, new Rectangle(18, 74, r.Width - 36, 18));
            DrawSeries(g, new Rectangle(r.Width - 120, 39, 100, 28), _history[index], _series[index]);
        }
        /// <summary>Relit les jeux suivis (thread d'interface) : à l'affichage et après chaque contrôle de la veille.</summary>
        internal void RafraichitSuivis()
        {
            if (_disposed) return;
            List<AccueilSouhaits.Ligne> toutes = new List<AccueilSouhaits.Ligne>();
            try { toutes = AccueilSouhaits.Lignes(Magasin.Suivis, SuiviVeille.DernieresFiches, SuiviVeille.DerniersGratuits, Suivi.Max); } catch { }
            _resumeSuivis = AccueilSouhaits.Resume(toutes);
            _lignesSuivis = toutes.Count > LignesSuivis ? toutes.GetRange(0, LignesSuivis) : toutes;
            bool visible = _lignesSuivis.Count > 0;
            if (_suivis.Visible != visible) { _suivis.Visible = visible; DoLayout(); }
            _suivis.Invalidate();
        }
        private void PaintSuivis(object sender, PaintEventArgs e)
        {
            var g = e.Graphics; var r = _suivis.ClientRectangle;
            OnyxDesign.PaintCard(g, r, FpsUi.Card, FpsUi.Border, 12);
            Draw(g, "Mes jeux suivis", FpsUi.H3, FpsUi.Ink, new Rectangle(20, 17, r.Width - 280, 24));
            Draw(g, _resumeSuivis, FpsUi.Small, FpsUi.Dim, new Rectangle(20, 43, r.Width - 280, 20));
            int y = 74;
            foreach (AccueilSouhaits.Ligne l in _lignesSuivis)
            {
                Color c = l.Rang == AccueilSouhaits.Gratuit ? FpsUi.Ok : l.Rang == AccueilSouhaits.Promo ? FpsUi.Gold : FpsUi.Dim;
                using (var b = new SolidBrush(c)) g.FillEllipse(b, 22, y + 7, 6, 6);
                int part = Math.Max(120, (r.Width - 60) / 2);
                Draw(g, l.Nom, FpsUi.Body, FpsUi.Ink, new Rectangle(36, y, part - 16, 22));
                Draw(g, l.Etat, FpsUi.Body, c, new Rectangle(36 + part, y, r.Width - 56 - part, 22));
                y += 28;
            }
        }
        private static void DrawSeries(Graphics g, Rectangle plot, Queue<double> queue, Color color)
        {
            var values = queue.ToArray(); g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(color, 1.8f))
            using (var fill = new SolidBrush(Color.FromArgb(15, color)))
                for (int i = 1; i < values.Length; i++)
                {
                    if (double.IsNaN(values[i - 1]) || double.IsNaN(values[i])) continue;
                    float x = plot.Left + (float)(Samples - values.Length + i - 1) / (Samples - 1) * plot.Width;
                    float next = plot.Left + (float)(Samples - values.Length + i) / (Samples - 1) * plot.Width;
                    float y = plot.Bottom - (float)Math.Clamp(values[i - 1], 0, 100) * plot.Height / 100;
                    float nextY = plot.Bottom - (float)Math.Clamp(values[i], 0, 100) * plot.Height / 100;
                    if (plot.Height > 60) g.FillPolygon(fill, new[] { new PointF(x, plot.Bottom), new PointF(x, y), new PointF(next, nextY), new PointF(next, plot.Bottom) });
                    g.DrawLine(pen, x, y, next, nextY);
                    if (i == values.Length - 1)
                        using (var dot = new SolidBrush(color)) g.FillEllipse(dot, next - 2, nextY - 2, 4, 4);
                }
        }
        private void Sample()
        {
            lock (_monitor) { if (_sampling || _disposed) return; _sampling = true; }
            Task.Run(() =>
            {
                HwSample sample = null;
                try { sample = _monitor.Sample(); } catch { }
                lock (_monitor) { _sampling = false; if (_disposed) { _monitor.Dispose(); return; } }
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        if (_disposed) return;
                        _sample = sample;
                        _values[0] = sample != null && sample.CpuLoad >= 0 ? sample.CpuLoad : double.NaN;
                        _values[1] = sample != null && sample.Gpu != null && sample.Gpu.Ok ? sample.Gpu.Util : double.NaN;
                        _values[2] = sample != null && sample.RamTotalMB > 0 ? sample.RamLoad : double.NaN;
                        for (int i = 0; i < 3; i++)
                        {
                            _history[i].Enqueue(_values[i]);
                            while (_history[i].Count > Samples) _history[i].Dequeue();
                            _metrics[i].Invalidate();
                        }
                    }));
                }
                catch { }
            });
        }
        private static string Percent(double value) { return double.IsNaN(value) ? "—" : value.ToString("0") + " %"; }
        private static void Draw(Graphics g, string text, Font font, Color color, Rectangle rect, bool wrap = false)
        {
            TextRenderer.DrawText(g, text, font, rect, color, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix
                | TextFormatFlags.EndEllipsis | (wrap ? TextFormatFlags.WordBreak : TextFormatFlags.SingleLine));
        }
    }
}
