using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BTOptimizer
{
    /// <summary>Le PC en volume, pièce par pièce, avec ses relevés en direct. Calcul : MaquettePc.cs ; lecture : MaquettePcMachine.cs.</summary>
    internal sealed class MaquettePcForm : Form
    {
        private readonly Action<string, int> _log;
        private readonly HwMonitor _sonde = new HwMonitor();
        private readonly Timer _releves = new Timer { Interval = 1000 };
        private readonly Toile _toile;
        private readonly ListBox _liste = new ListBox();
        private readonly BufferedPanel _fiche = new BufferedPanel();
        private readonly Button _ecarte, _recentre, _outil;
        private MaquettePc.Materiel _pc;
        private MaquettePc.Releve _releve = new MaquettePc.Releve();
        private bool _occupe;
        private int _tour;

        public MaquettePcForm(Action<string, int> log)
        {
            _log = log;
            Text = "ONYX — Mon PC en 3D";
            ClientSize = new Size(1040, 660);
            MinimumSize = new Size(780, 560);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = FpsUi.BgMain; ForeColor = FpsUi.Ink;
            Font = new Font("Segoe UI", 9f);
            _toile = new Toile { AccessibleName = "Maquette du PC", TabIndex = 1 };
            _toile.Choix += i => { if (i < _liste.Items.Count) _liste.SelectedIndex = i; };
            _liste.TabIndex = 0;
            _liste.AccessibleName = "Pièces du PC";
            _liste.DrawMode = DrawMode.OwnerDrawFixed; _liste.ItemHeight = 46; _liste.IntegralHeight = false;
            _liste.BorderStyle = BorderStyle.None; _liste.BackColor = FpsUi.BgMain; _liste.ForeColor = FpsUi.Ink;
            Theme.BarresSombres(_liste);
            _liste.DrawItem += DessineLigne;
            _liste.SelectedIndexChanged += (s, e) => { _toile.Choisie = _liste.SelectedIndex; MontreFiche(); };
            _fiche.BackColor = FpsUi.BgMain; _fiche.Paint += PeintFiche;
            _ecarte = OnyxDesign.AccentButton("Écarter les pièces");
            _ecarte.Click += (s, e) => { _toile.Ecarte(!_toile.Ecartee); _ecarte.Text = _toile.Ecartee ? "Remonter le PC" : "Écarter les pièces"; };
            _recentre = OnyxDesign.Button("Vue de départ"); _recentre.Click += (s, e) => _toile.Recentre();
            _outil = OnyxDesign.Button("Suivre les températures"); _outil.Visible = false;
            _outil.Click += (s, e) => { using (Form f = Disque() ? (Form)new DiskForm(_log) : new ThermalForm(_log)) { AnimFx.HookDialog(f); f.ShowDialog(this); } };
            Controls.AddRange(new Control[] { _liste, _toile, _fiche, _ecarte, _recentre, _outil });
            _releves.Tick += (s, e) => Releve();
            Place();
        }

        protected override void OnLayout(LayoutEventArgs e) { base.OnLayout(e); if (_outil != null) Place(); }

        private void Place()
        {
            const int marge = 20, colonne = 320;
            int l = ClientSize.Width, h = ClientSize.Height;
            if (l < 400 || h < 300) return;   // fenêtre réduite
            int x = l - marge - colonne, bas = h - marge - 36;
            _toile.SetBounds(marge, marge, x - marge * 2, bas - marge - 12);
            _ecarte.SetBounds(marge, bas, 190, 36); _recentre.SetBounds(marge + 200, bas, 150, 36);
            int hauteurListe = Math.Max(140, Math.Min(_liste.Items.Count * _liste.ItemHeight, (int)((h - marge * 2) * .52)));
            _liste.SetBounds(x, marge, colonne, hauteurListe);
            int y = _liste.Bottom + 14;
            _fiche.SetBounds(x, y, colonne, Math.Max(60, bas - y - 12));
            _outil.SetBounds(x, bas, colonne, 36);
        }

        protected override async void OnShown(EventArgs e)
        {
            base.OnShown(e);
#if BTTEST
            if (PourPhoto()) return;
#endif
            MaquettePc.Materiel pc = null;
            try { pc = await Task.Run(() => MaquettePcMachine.Lit()); }
            catch (Exception ex) { if (_log != null) _log("Maquette du PC : lecture du matériel impossible (" + ex.Message + ")", 2); }
            if (IsDisposed) return;
            if (pc == null) { _toile.Attente = "Lecture du matériel impossible."; return; }
            Charge(pc);
            _releves.Start(); Releve();
        }

        internal void Charge(MaquettePc.Materiel pc)
        {
            _pc = pc;
            MaquettePc.Scene scene = MaquettePc.Construit(pc);
            _liste.BeginUpdate(); _liste.Items.Clear();
            foreach (MaquettePc.Piece p in scene.Pieces) _liste.Items.Add(p.Titre + " : " + p.Nom);   // texte lu par un lecteur d'écran
            _liste.EndUpdate();
            _toile.Charge(scene);
            Place();
            _liste.SelectedIndex = 0;
        }

#if BTTEST
        // BT_MAQUETTE=portable, chaud ou ecarte : photographie des cas que ce PC n'a pas.
        private bool PourPhoto()
        {
            string cas = Environment.GetEnvironmentVariable("BT_MAQUETTE"); if (string.IsNullOrEmpty(cas)) return false;
            var pc = new MaquettePc.Materiel { Portable = cas == "portable", Processeur = "Ryzen 7 9800X3D", CarteMere = "B850", CarteGraphique = "GeForce RTX 5070", Dediee = true };
            for (int i = 0; i < (cas == "chaud" ? 4 : 2); i++) pc.Barrettes.Add(16 + " Go à " + 6000 + " MT/s");
            pc.Disques.Add(new MaquettePc.Disque { Nom = "NVMe 2 TB", Genre = MaquettePc.Genre.Nvme, Sante = 0, TempC = 48, TailleGo = 2000, Usure = 3 });
            pc.Disques.Add(new MaquettePc.Disque { Nom = "SATA 1 TB", Genre = MaquettePc.Genre.Ssd, Sante = 0, TempC = 62, TailleGo = 1000 });
            pc.Disques.Add(new MaquettePc.Disque { Nom = "HDD 4 TB", Genre = MaquettePc.Genre.DisqueDur, Sante = 2, TempC = 41, TailleGo = 4000 });
            Charge(pc);
            Montre(new MaquettePc.Releve { CpuCharge = 64, CpuTemp = cas == "chaud" ? 92 : 71, CpuMhz = 5120, GpuCharge = 98, GpuTemp = cas == "chaud" ? 86 : 67, GpuWatts = 285,
                VentiloTr = 1480, VramUtiliseeMo = 9100, VramTotaleMo = 16384, RamPct = 58, RamUtiliseeMo = 19000, RamTotaleMo = 32768 });
            if (cas == "ecarte") _ecarte.PerformClick();
            if (cas == "mesure") Mesure();
            if (cas == "souris") Souris();
            return true;
        }

        // BT_MAQUETTE=mesure : images par seconde, temps de dessin et part d'un cœur, en mouvement, ventilateurs seuls, puis au repos.
        private void Mesure()
        {
            // Sur l'écran mais presque transparente : hors de l'écran, Windows ne demande aucun dessin.
            Anim.ForceOff = false;   // le harnais coupe les animations pour photographier un état fini
            Opacity = .01; Location = Screen.PrimaryScreen.WorkingArea.Location; SendToBack(); _toile.Mesuree = true;
            foreach (string phase in new[] { "mouvement", "ventilateurs", "repos" })
            {
                _toile.Etats(new double[_toile.Scene.Pieces.Count], phase == "repos" ? 0 : 1480);
                Attends(700);
                _toile.Images = 0; _toile.Dessin.Reset();
                TimeSpan cpu = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime; var t = System.Diagnostics.Stopwatch.StartNew(); int tours = 0;
                while (t.ElapsedMilliseconds < 4500)
                {
                    if (phase == "mouvement" && t.ElapsedMilliseconds >= tours * (Mouvement.Camera + 10)) { tours++; _ecarte.PerformClick(); }
                    Application.DoEvents(); System.Threading.Thread.Sleep(1);
                }
                double s = t.Elapsed.TotalSeconds, coeur = (System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime - cpu).TotalSeconds / s * 100;
                Console.WriteLine("maquette {0} : {1:0} images/s, {2:0.0} ms par image, {3:0} % d'un cœur", phase, _toile.Images / s, _toile.Dessin.Elapsed.TotalMilliseconds / Math.Max(1, _toile.Images), coeur);
            }
        }

        // BT_MAQUETTE=souris : clic, glisser et clavier envoyés à la vue, comme le ferait Windows.
        private void Souris()
        {
            Action<int, int, int, int> envoie = (msg, bouton, x, y) => { Message m = Message.Create(_toile.Handle, msg, (IntPtr)bouton, (IntPtr)((y << 16) | x)); _toile.Recoit(ref m); };
            Attends(200);
            foreach (string cle in new[] { "memoire", "processeur", "disque1", "graphique" })
            {
                Point p = _toile.Milieu(cle);
                envoie(0x201, 1, p.X, p.Y); envoie(0x202, 0, p.X, p.Y);
                Console.WriteLine("maquette clic {0} -> {1}", cle, Choisie().Cle);
            }
            string avant = _toile.Vise(); int choisie = _liste.SelectedIndex;
            envoie(0x201, 1, 200, 200); for (int i = 1; i <= 10; i++) envoie(0x200, 1, 200 + i * 6, 200 + i * 2); envoie(0x202, 0, 260, 220);
            Console.WriteLine("maquette glisser {0} -> {1}, choix {2}", avant, _toile.Vise(), choisie == _liste.SelectedIndex ? "garde" : "PERDU");
            var vide = new Message(); ProcessCmdKey(ref vide, Keys.Left); Console.WriteLine("maquette fleche -> " + _toile.Vise());
            _recentre.PerformClick(); Console.WriteLine("maquette depart -> " + _toile.Vise());
        }

        private static void Attends(int ms) { long fin = Environment.TickCount64 + ms; while (Environment.TickCount64 < fin) { Application.DoEvents(); System.Threading.Thread.Sleep(5); } }
#endif

        // Aucun relevé tant que la fenêtre est cachée ou réduite : ONYX ne coûte rien quand on ne le regarde pas.
        private void Releve()
        {
            if (_occupe || _pc == null || !Visible || WindowState == FormWindowState.Minimized) return;
            _occupe = true;
            bool disques = _tour++ % 30 == 29;
            Task.Run(() =>
            {
                HwSample s = null; List<MaquettePc.Disque> d = null;
                try { s = _sonde.Sample(); } catch { }   // capteur muet : la fiche dit « non lue »
                if (disques) { d = new List<MaquettePc.Disque>(); MaquettePcMachine.LitDisques(d); }
                try { BeginInvoke(new Action(() => Recoit(s, d))); } catch { }   // fenêtre fermée entre-temps
            });
        }

        private void Recoit(HwSample s, List<MaquettePc.Disque> disques)
        {
            _occupe = false;
            if (IsDisposed) return;
            if (disques != null && disques.Count == _pc.Disques.Count)
                for (int i = 0; i < disques.Count; i++)
                    if (disques[i].Nom == _pc.Disques[i].Nom) { _pc.Disques[i].TempC = disques[i].TempC; _pc.Disques[i].Sante = disques[i].Sante; _pc.Disques[i].Usure = disques[i].Usure; }
            if (s != null) Montre(MaquettePcMachine.Traduit(s));
        }

        internal void Montre(MaquettePc.Releve r)
        {
            _releve = r;
            var etats = new double[_toile.Scene.Pieces.Count];
            for (int i = 0; i < etats.Length; i++) etats[i] = MaquettePc.Etat(_toile.Scene.Pieces[i], _pc, r);
            _toile.Etats(etats, r.VentiloTr > 0 ? r.VentiloTr : 0);
            _liste.Invalidate(); MontreFiche();
        }

        private MaquettePc.Piece Choisie()
        {
            int i = _liste.SelectedIndex;
            return _toile.Scene == null || i < 0 || i >= _toile.Scene.Pieces.Count ? null : _toile.Scene.Pieces[i];
        }

        private bool Disque() { MaquettePc.Piece p = Choisie(); return p != null && p.Disque >= 0; }

        private void MontreFiche()
        {
            MaquettePc.Piece p = Choisie();
            bool chaud = p != null && (p.Genre == MaquettePc.Genre.Processeur || p.Genre == MaquettePc.Genre.CarteGraphique);
            _outil.Visible = chaud || Disque();
            string texte = Disque() ? "Ouvrir l'analyse des disques" : "Suivre les températures";
            if (LangueMachine.Origine(_outil) != texte) _outil.Text = texte;
            _fiche.Invalidate();
        }

        private void PeintFiche(object sender, PaintEventArgs e)
        {
            MaquettePc.Piece p = Choisie(); if (p == null) return;
            Graphics g = e.Graphics; int l = _fiche.Width;
            OnyxDesign.PaintCard(g, _fiche.ClientRectangle, FpsUi.Card, FpsUi.Border, 10);
            OnyxDesign.Text(g, p.Titre, FpsUi.H2, FpsUi.Ink, new Rectangle(16, 12, l - 32, 24));
            int y = 44;
            foreach (string[] ligne in MaquettePc.Fiche(p, _pc, _releve))
            {
                const int nom = 112;
                int h = Math.Max(20, TextRenderer.MeasureText(g, ligne[1], FpsUi.Body, new Size(l - nom - 32, 200), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Height);
                if (y + h > _fiche.Height - 8) break;
                OnyxDesign.Text(g, ligne[0], FpsUi.Small, FpsUi.Dim, new Rectangle(16, y + 1, nom - 8, 20));
                OnyxDesign.Text(g, ligne[1], FpsUi.Body, FpsUi.Ink, new Rectangle(16 + nom, y, l - nom - 32, h), true);
                y += h + 6;
            }
        }

        private void DessineLigne(object sender, DrawItemEventArgs e)
        {
            if (_toile.Scene == null || e.Index < 0 || e.Index >= _toile.Scene.Pieces.Count || e.Bounds.Width < 20) return;
            MaquettePc.Piece p = _toile.Scene.Pieces[e.Index];
            bool choisie = (e.State & DrawItemState.Selected) != 0;
            // Peint d'un bloc : une liste redessinée chaque seconde scintillerait sinon.
            // Image à l'origine (0, 0) : le texte de Windows ignore le décalage d'un tampon posé plus bas.
            using (var image = new Bitmap(e.Bounds.Width, e.Bounds.Height))
            using (Graphics g = Graphics.FromImage(image))
            {
                var r = new Rectangle(0, 0, image.Width, image.Height);
                using (var fond = new SolidBrush(choisie ? FpsUi.BlendGold(FpsUi.Card, .10f) : FpsUi.BgMain)) g.FillRectangle(fond, r);
                using (var trait = new Pen(Color.FromArgb(120, FpsUi.Border))) g.DrawLine(trait, r.X, r.Bottom - 1, r.Right, r.Bottom - 1);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                double etat = MaquettePc.Etat(p, _pc, _releve);
                using (var point = new SolidBrush(Teinte(etat))) g.FillEllipse(point, r.X + 12, r.Y + 18, 9, 9);
                OnyxDesign.Text(g, p.Titre, FpsUi.H3, FpsUi.Ink, new Rectangle(r.X + 32, r.Y + 5, r.Width - 130, 20));
                OnyxDesign.Text(g, p.Nom, FpsUi.Tiny, FpsUi.Dim, new Rectangle(r.X + 32, r.Y + 25, r.Width - 44, 17));
                TextRenderer.DrawText(g, MaquettePc.Resume(p, _pc, _releve), FpsUi.H3, new Rectangle(r.Right - 100, r.Y + 5, 88, 20),
                    etat >= .5 ? Teinte(etat) : FpsUi.Ink, TextFormatFlags.Right | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                if (choisie && _liste.Focused) using (var bord = new Pen(FpsUi.GoldDim)) g.DrawRectangle(bord, r.X, r.Y, r.Width - 1, r.Height - 2);
                e.Graphics.DrawImageUnscaled(image, e.Bounds.Location);
            }
        }

        /// <summary>Vert, orange, rouge : les couleurs d'état d'ONYX. Gris quand rien n'est lu.</summary>
        private static Color Teinte(double etat)
        {
            if (double.IsNaN(etat)) return FpsUi.Dim2;
            return etat < .5 ? Melange(FpsUi.Ok, FpsUi.Warn, etat * 2) : Melange(FpsUi.Warn, FpsUi.Err, etat * 2 - 1);
        }

        private static Color Melange(Color a, Color b, double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        protected override bool ProcessCmdKey(ref Message m, Keys k)
        {
            switch (k)
            {
                case Keys.Left: _toile.Tourne(-8, 0); return true;
                case Keys.Right: _toile.Tourne(8, 0); return true;
                case Keys.PageUp: _toile.Tourne(0, 6); return true;
                case Keys.PageDown: _toile.Tourne(0, -6); return true;
                case Keys.Escape: Close(); return true;
            }
            return base.ProcessCmdKey(ref m, k);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _releves.Dispose(); _sonde.Dispose(); }
            base.Dispose(disposing);
        }

        // ------------------------------------------------------------------ la vue

        private sealed class Toile : Control
        {
            public MaquettePc.Scene Scene;
            public event Action<int> Choix;
            public bool Ecartee { get; private set; }
            private double _lacet, _tangage, _eclate;
            private int _choisie = -1, _survol = -1;
            private double[] _etats = new double[0];
            private Anim.Handle _vue, _eclatement, _teintes;
            private Point _depart, _dernier;
            private bool _presse, _tourne;
            private double _elan;
            private long _instant;
            private string _attente = "Lecture du matériel…";
            private readonly Timer _helice = new Timer { Interval = 30 };
            private double _angle, _tours;
            private long _imageHelice;

            public Toile()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
                BackColor = FpsUi.BgMain; TabStop = false; Cursor = Cursors.SizeAll;
                _helice.Tick += (s, e) => TourneHelice();
            }

            [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
            public string Attente { set { _attente = value; Invalidate(); } }

            [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
            public int Choisie { set { _choisie = value; Invalidate(); } }

            public void Charge(MaquettePc.Scene scene)
            {
                Scene = scene; _etats = new double[scene.Pieces.Count];
                for (int i = 0; i < _etats.Length; i++) _etats[i] = double.NaN;
                Depart(out _lacet, out _tangage);
                // À l'ouverture, le PC se remonte : on voit d'abord de quoi il est fait.
                _eclate = Anim.On ? 1 : 0; Ecarte(false);
            }

            private void Depart(out double lacet, out double tangage)
            {
                lacet = Scene.Portable ? Ecartee ? MaquettePc.LacetPortableEcarte : MaquettePc.LacetPortable : Ecartee ? MaquettePc.LacetTourEcarte : MaquettePc.LacetTour;
                tangage = Scene.Portable ? Ecartee ? MaquettePc.TangagePortableEcarte : MaquettePc.TangagePortable : Ecartee ? MaquettePc.TangageTourEcarte : MaquettePc.TangageTour;
            }

            private static void Arrete(Anim.Handle h) { if (h != null) h.Cancelled = true; }

            public void Ecarte(bool oui)
            {
                Ecartee = oui; if (Scene == null) return;
                Recentre();
                Arrete(_eclatement); double de = _eclate, vers = oui ? 1 : 0;
                _eclatement = Anim.Tween(Mouvement.Camera, Ease.InOutCubic, t => { if (!IsDisposed) { _eclate = de + (vers - de) * t; Invalidate(); } }, null);
            }

            public void Recentre()
            {
                if (Scene == null) return;
                double l0 = _lacet, t0 = _tangage, l1, t1; Depart(out l1, out t1);
                Arrete(_vue);
                _vue = Anim.Tween(Mouvement.Camera, Ease.InOutCubic, t => { if (!IsDisposed) Vise(l0 + (l1 - l0) * t, t0 + (t1 - t0) * t); }, null);
            }

            public void Tourne(double lacet, double tangage)
            {
                if (Scene == null) return;
                double l0 = _lacet, t0 = _tangage; Arrete(_vue);
                _vue = Anim.Tween(Mouvement.Apparait, t => { if (!IsDisposed) Vise(l0 + lacet * t, t0 + tangage * t); });
            }

            private void Vise(double lacet, double tangage)
            {
                _lacet = Math.Max(-MaquettePc.LacetMax, Math.Min(MaquettePc.LacetMax, lacet));
                _tangage = Math.Max(MaquettePc.TangageMin, Math.Min(MaquettePc.TangageMax, tangage));
                Invalidate();
            }

            public void Etats(double[] etats, double trParMin)
            {
                double[] de = _etats; bool change = false;
                for (int i = 0; i < etats.Length; i++) change |= double.IsNaN(de[i]) != double.IsNaN(etats[i]) || Math.Abs(de[i] - etats[i]) > .01;
                if (change)
                {
                    Arrete(_teintes);
                    _teintes = Anim.Tween(Mouvement.Valeur, t =>
                    {
                        if (IsDisposed) return;
                        var v = new double[etats.Length];
                        for (int i = 0; i < v.Length; i++) v[i] = double.IsNaN(de[i]) || double.IsNaN(etats[i]) ? etats[i] : de[i] + (etats[i] - de[i]) * t;
                        _etats = v; Invalidate();
                    });
                }
                _tours = trParMin;
                bool ventilo = false; if (Scene != null) foreach (MaquettePc.Boite b in Scene.Pose) ventilo |= b.Ventilos > 0;
                bool anime = ventilo && trParMin > 0 && Anim.On;   // ventilateur réellement à l'arrêt : rien ne tourne, rien n'est redessiné
                if (anime && !_helice.Enabled) _imageHelice = Environment.TickCount64;
                _helice.Enabled = anime;
            }

            private void TourneHelice()
            {
                System.Windows.Forms.Form f = FindForm();
                long t = Environment.TickCount64; double dt = Math.Min(200, t - _imageHelice); _imageHelice = t;
                bool active = f != null && System.Windows.Forms.Form.ActiveForm == f;
#if BTTEST
                active |= Mesuree;   // Windows refuse souvent le premier plan à une fenêtre lancée par un script
#endif
                if (!active || !Anim.On) return;
                // Quinze fois moins vite que le vrai : à 1500 tr/min, l'œil ne verrait qu'un disque flou ou une hélice immobile.
                _angle = (_angle + _tours / 60 * 360 / 15 * dt / 1000) % 360;
                Invalidate();
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button != MouseButtons.Left) return;
                Arrete(_vue); _presse = true; _tourne = false; _elan = 0; _depart = _dernier = e.Location; _instant = Environment.TickCount64;
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                if (_presse)
                {
                    if (!_tourne && Math.Abs(e.X - _depart.X) + Math.Abs(e.Y - _depart.Y) < 5) return;
                    _tourne = true;
                    double pas = (e.X - _dernier.X) * .35; long t = Environment.TickCount64;
                    if (t > _instant) { _elan = .6 * _elan + .4 * pas / (t - _instant); _instant = t; }
                    Vise(_lacet + pas, _tangage + (e.Y - _dernier.Y) * .3); _dernier = e.Location;
                    return;
                }
                int s = Sous(e.Location); if (s == _survol) return;
                _survol = s; Cursor = s >= 0 ? Cursors.Hand : Cursors.SizeAll; Invalidate();
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if (!_presse || e.Button != MouseButtons.Left) return;
                _presse = false;
                if (!_tourne) { int s = Sous(e.Location); if (s >= 0 && Choix != null) Choix(s); return; }
                if (!Anim.On || Environment.TickCount64 - _instant > 80 || Math.Abs(_elan) < .02) return;
                double l0 = _lacet, t0 = _tangage, reste = Math.Max(-40, Math.Min(40, _elan * 180));
                _vue = Anim.Tween(Mouvement.Camera, t => { if (!IsDisposed) Vise(l0 + reste * t, t0); });
            }

            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (_survol >= 0) { _survol = -1; Invalidate(); } }

            private MaquettePc.Camera Vue() { return new MaquettePc.Camera(_lacet, _tangage, Scene, Width, Height - 46, _eclate); }
            private int Sous(Point p) { return Scene == null ? -1 : MaquettePc.Touche(Scene.Place(_eclate), Vue(), p.X, p.Y); }

#if BTTEST
            internal int Images;
            internal bool Mesuree;
            internal void Recoit(ref Message m) { WndProc(ref m); }
            internal string Vise() { return Math.Round(_lacet) + "/" + Math.Round(_tangage); }
            internal Point Milieu(string cle)
            {
                int piece = Scene.Pieces.FindIndex(p => p.Cle == cle); MaquettePc.Camera cam = Vue(); List<MaquettePc.Boite> l = Scene.Place(_eclate);
                MaquettePc.Boite b = l.FindLast(x => x.Piece == piece); double px, py;
                cam.Projette(new MaquettePc.V3((b.Min.X + b.Max.X) / 2, (b.Min.Y + b.Max.Y) / 2, b.Max.Z), out px, out py);
                return new Point((int)px, (int)py);
            }
            internal readonly System.Diagnostics.Stopwatch Dessin = new System.Diagnostics.Stopwatch();
#endif

            protected override void OnPaint(PaintEventArgs e)
            {
#if BTTEST
                Images++; Dessin.Start(); try { Peint(e); } finally { Dessin.Stop(); }
            }

            private void Peint(PaintEventArgs e)
            {
#endif
                Graphics g = e.Graphics; g.Clear(FpsUi.BgMain);
                if (Width < 60 || Height < 100) return;
                if (Scene == null)
                {
                    TextRenderer.DrawText(g, _attente, FpsUi.Body, ClientRectangle, FpsUi.Dim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    return;
                }
                g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                List<MaquettePc.Boite> boites = Scene.Place(_eclate); MaquettePc.Camera cam = Vue();
                foreach (int i in MaquettePc.Ordre(boites, cam)) PeintBoite(g, boites[i], cam);
                Etiquette(g, boites, cam);
                Legende(g);
            }

            private void PeintBoite(Graphics g, MaquettePc.Boite b, MaquettePc.Camera cam)
            {
                double etat = b.Piece < _etats.Length ? _etats[b.Piece] : double.NaN;
                bool choisie = b.Piece == _choisie, decor = Scene.Pieces[b.Piece].Genre == MaquettePc.Genre.Boitier;
                Color fond = Melange(Color.FromArgb(34, 34, 31), Color.FromArgb(104, 101, 92), b.Clarte);
                if (!double.IsNaN(etat)) fond = Melange(fond, Teinte(etat), b.Clarte >= .5 ? .34 + .3 * etat : .12);
                if (b.Piece == _survol && !decor) fond = Melange(fond, Color.White, .10);
                Color arete = choisie ? FpsUi.Gold : double.IsNaN(etat) ? Color.FromArgb(decor ? 90 : 140, FpsUi.Dim2) : Color.FromArgb(200, Teinte(etat));
                for (int axe = 0; axe < 3; axe++)
                    foreach (bool haut in new[] { false, true })
                    {
                        if (!cam.Voit(b, axe, haut)) continue;
                        PointF[] f = Points(b.Face(axe, haut), cam);
                        double lumiere = axe == 1 ? (haut ? 1.22 : .62) : axe == 0 ? (haut ? .82 : .7) : 1;
                        Remplit(g, f, Eclaire(fond, lumiere));
                        using (var p = new Pen(arete, choisie ? 1.8f : 1f) { LineJoin = LineJoin.Round }) g.DrawPolygon(p, f);
                        if (axe == 2 && haut && b.Ventilos > 0) Ventilateurs(g, b, cam, fond);
                    }
            }

            private static Color Eclaire(Color c, double k)
            {
                return Color.FromArgb((int)Math.Min(255, c.R * k), (int)Math.Min(255, c.G * k), (int)Math.Min(255, c.B * k));
            }

            // Un léger dégradé par face : des aplats feraient du carton découpé.
            private static void Remplit(Graphics g, PointF[] f, Color c)
            {
                float x0 = f[0].X, x1 = x0, y0 = f[0].Y, y1 = y0;
                foreach (PointF p in f) { x0 = Math.Min(x0, p.X); x1 = Math.Max(x1, p.X); y0 = Math.Min(y0, p.Y); y1 = Math.Max(y1, p.Y); }
                if (x1 - x0 < 2 || y1 - y0 < 2) { using (var u = new SolidBrush(c)) g.FillPolygon(u, f); return; }
                using (var d = new LinearGradientBrush(new RectangleF(x0 - 1, y0 - 1, x1 - x0 + 2, y1 - y0 + 2), Eclaire(c, 1.14), Eclaire(c, .82), 65f)) g.FillPolygon(d, f);
            }

            private static PointF[] Points(MaquettePc.V3[] v, MaquettePc.Camera cam)
            {
                var p = new PointF[v.Length];
                for (int i = 0; i < v.Length; i++) { double x, y; cam.Projette(v[i], out x, out y); p[i] = new PointF((float)x, (float)y); }
                return p;
            }

            private void Ventilateurs(Graphics g, MaquettePc.Boite b, MaquettePc.Camera cam, Color fond)
            {
                double pas = (b.Max.X - b.Min.X) / b.Ventilos, r = Math.Min(pas, b.Max.Y - b.Min.Y) * .43, y = (b.Min.Y + b.Max.Y) / 2;
                using (var creux = new SolidBrush(Eclaire(fond, .45)))
                using (var pale = new SolidBrush(Eclaire(fond, 1.12)))
                using (var bord = new Pen(Eclaire(fond, 1.5)))
                    for (int k = 0; k < b.Ventilos; k++)
                    {
                        double x = b.Min.X + pas * (k + .5);
                        PointF[] cercle = Points(Arc(x, y, b.Max.Z, r, 0, 360, 40), cam);
                        g.FillPolygon(creux, cercle);
                        for (int n = 0; n < 9; n++)
                        {
                            double a = _angle + n * 40;
                            var v = new List<MaquettePc.V3>(Arc(x, y, b.Max.Z, r * .94, a + 16, a + 40, 4));
                            v.AddRange(Arc(x, y, b.Max.Z, r * .3, a + 22, a, 3));
                            g.FillPolygon(pale, Points(v.ToArray(), cam));
                        }
                        g.FillPolygon(pale, Points(Arc(x, y, b.Max.Z, r * .3, 0, 360, 20), cam));
                        g.DrawPolygon(bord, cercle);
                    }
            }

            private static MaquettePc.V3[] Arc(double x, double y, double z, double r, double de, double a, int n)
            {
                var v = new MaquettePc.V3[n + 1];
                for (int i = 0; i <= n; i++) { double t = (de + (a - de) * i / n) * Math.PI / 180; v[i] = new MaquettePc.V3(x + Math.Cos(t) * r, y + Math.Sin(t) * r, z); }
                return v;
            }

            // Le nom de la pièce survolée, sinon de la pièce choisie : une étiquette à la fois, la liste dit le reste.
            private void Etiquette(Graphics g, List<MaquettePc.Boite> boites, MaquettePc.Camera cam)
            {
                int piece = _survol >= 0 ? _survol : _choisie; if (piece < 0) return;
                double haut = double.MaxValue, cx = 0; int n = 0;
                foreach (MaquettePc.Boite b in boites)
                    if (b.Piece == piece) foreach (MaquettePc.V3 v in b.Coins()) { double x, y; cam.Projette(v, out x, out y); haut = Math.Min(haut, y); cx += x; n++; }
                if (n == 0) return;
                string t = Scene.Pieces[piece].Titre;
                Size s = TextRenderer.MeasureText(g, t, FpsUi.H3, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                int l = s.Width + 24, h = 28;
                var r = new Rectangle((int)Math.Max(2, Math.Min(Width - l - 2, cx / n - l / 2)), (int)Math.Max(2, haut - h - 8), l, h);
                OnyxDesign.PaintCard(g, r, FpsUi.CardHi, FpsUi.GoldDim, 7);
                TextRenderer.DrawText(g, t, FpsUi.H3, r, FpsUi.Ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }

            private void Legende(Graphics g)
            {
                int x = 4, y = Height - 24;
                foreach (KeyValuePair<double, string> k in new[] { new KeyValuePair<double, string>(0, "Normal"), new KeyValuePair<double, string>(.5, "À surveiller"),
                    new KeyValuePair<double, string>(1, "Trop chaud"), new KeyValuePair<double, string>(double.NaN, "Non lu") })
                {
                    using (var b = new SolidBrush(Teinte(k.Key))) g.FillEllipse(b, x, y + 5, 8, 8);
                    int l = TextRenderer.MeasureText(g, k.Value, FpsUi.Small, Size.Empty, TextFormatFlags.NoPadding).Width;
                    OnyxDesign.Text(g, k.Value, FpsUi.Small, FpsUi.Dim, new Rectangle(x + 14, y, l + 6, 18));
                    x += l + 34;
                }
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) { _helice.Dispose(); Arrete(_vue); Arrete(_eclatement); Arrete(_teintes); }
                base.Dispose(disposing);
            }
        }
    }
}
