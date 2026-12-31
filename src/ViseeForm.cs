using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BTOptimizer
{
    /// <summary>
    /// Entraînement à la visée dans une fenêtre d'ONYX (calcul : Visee.cs). Aucun contact avec un jeu : la souris n'est
    /// écoutée que dans cette fenêtre, au premier plan, pendant l'exercice.
    /// </summary>
    internal sealed class ViseeForm : Form
    {
        private const int AbandonMs = 120000;   // réflexes : au-delà, le joueur est parti

        private sealed class Scene : Panel
        {
            public Scene()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Opaque, true);
            }
        }

        private readonly Action<string, int> _log;
        private readonly Scene _scene = new Scene();
        private readonly Label _infos = new Label();
        private readonly Button _lancer;
        private readonly ComboBox _choix = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly Timer _tic = new Timer { Interval = 15 };
        private readonly Stopwatch _chrono = new Stopwatch();
        private readonly Random _hasard = new Random();
        private readonly Visee.Camera _camera = new Visee.Camera();
        private List<Visee.Resultat> _resultats = new List<Visee.Resultat>();
        private Visee.Seance _seance;       // null hors exercice
        private Visee.Regle _regle = Visee.Regles[0];
        private readonly List<Visee.Cible> _cibles = new List<Visee.Cible>();
        private Visee.Fuyard _fuyard;
        private double _parPas, _phase, _dernierSuivi, _dernierPas, _dernierDessin;
        private double _signal, _apparu;    // réflexes : instant prévu du signal, puis instant où il a été dessiné (négatif : pas encore)
        private bool _pointeurCache;

        private static string Fichier { get { return AppPaths.File("bt-visee.txt"); } }

        // L'exercice que le joueur compose, réglé au milieu de la scène.
        private static string FichierPerso { get { return AppPaths.File("bt-visee-perso.txt"); } }
        private Visee.Perso _perso = new Visee.Perso();
        private readonly Panel _reglages = new Panel { Size = new Size(560, 210), Visible = false };

        public ViseeForm(Action<string, int> log)
        {
            _log = log;
            Text = "ONYX — Entraînement à la visée";
            ClientSize = new Size(1120, 720);
            MinimumSize = new Size(800, 560);
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9f);

            var bas = new Panel { Dock = DockStyle.Bottom, Height = 92, Width = ClientSize.Width };   // largeur connue avant les ancrages à droite
            _infos.SetBounds(20, 12, 560, 68);
            _infos.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            foreach (Visee.Regle r in Visee.Regles) _choix.Items.Add(r.Nom);
            _choix.SetBounds(600, 34, 190, 28);
            _choix.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _choix.AccessibleName = "Exercice";
            _choix.SelectedIndex = 0;
            _choix.SelectedIndexChanged += (s, e) => { Choisit(); Accueil(null); };
            _lancer = Bouton("Commencer", 810, () => Demarre(_regle.Exercice));
            _lancer.Width = 150;
            Button sens = Bouton("Sensibilité", 980, () => { using (var f = new SensibiliteForm(_log)) f.ShowDialog(this); Accueil(null); });
            sens.Width = 120;
            bas.Controls.AddRange(new Control[] { _infos, _choix, _lancer, sens });
            _scene.Dock = DockStyle.Fill;
            _scene.Paint += Dessine;
            _scene.Resize += (s, e) => { if (_seance != null) Retient(); CentreReglages(); _scene.Invalidate(); };
            Controls.Add(_scene); Controls.Add(bas);

            _tic.Tick += (s, e) => Avance();
            try { if (File.Exists(Fichier)) _resultats = Visee.Lit(File.ReadAllLines(Fichier)); }
            catch { }   // historique illisible : les records repartent de zéro
            try { if (File.Exists(FichierPerso)) _perso = Visee.LitPerso(File.ReadAllText(FichierPerso)); }
            catch { }   // exercice illisible : celui de départ
            PoseReglages();
            KeyPreview = true;
            Theme.Apply(this);
            Accueil(null);
#if BTTEST
            int essai;   // capture d'un exercice précis : BT_VISEE=<numéro>
            if (int.TryParse(Environment.GetEnvironmentVariable("BT_VISEE"), out essai) && essai >= 0 && essai < _choix.Items.Count) _choix.SelectedIndex = essai;
#endif
        }

        private void Choisit()
        {
            _regle = Visee.Regles[_choix.SelectedIndex];
            if (_regle.Exercice == Visee.Exercice.Perso) _regle = Visee.ReglePerso(_perso);
        }

        private void PoseReglages()
        {
            Liste("Cibles à la fois", 0, 0, new[] { "1", "2", "3", "4", "5" }, _perso.Nombre - 1, i => _perso.Nombre = i + 1);
            Liste("Taille des cibles", 1, 0, new[] { "Petites", "Moyennes", "Grandes" }, _perso.Taille, i => _perso.Taille = i);
            Liste("Zone de jeu", 2, 0, new[] { "Étroite", "Moyenne", "Large" }, _perso.Zone, i => _perso.Zone = i);
            Liste("Durée d'une cible", 0, 1, new[] { "Elle reste", "2 secondes", "1 seconde" }, _perso.Vie, i => _perso.Vie = i);
            Liste("Déplacement", 1, 1, new[] { "Immobiles", "Mobiles" }, _perso.Mobiles ? 1 : 0, i => _perso.Mobiles = i == 1);
            Liste("Durée de l'exercice", 2, 1, new[] { "30 secondes", "1 minute", "2 minutes" }, Array.IndexOf(Visee.Durees, _perso.Secondes), i => _perso.Secondes = Visee.Durees[i]);
            _scene.Controls.Add(_reglages);
            CentreReglages();
        }

        private void Liste(string titre, int colonne, int rangee, string[] choix, int choisi, Action<int> geste)
        {
            var l = new Label { Text = titre, ForeColor = Theme.InkDimColor };
            l.SetBounds(20 + colonne * 180, 20 + rangee * 88, 160, 22);
            var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = titre };
            c.Items.AddRange(choix);
            c.SetBounds(20 + colonne * 180, 44 + rangee * 88, 160, 28);
            c.SelectedIndex = choisi;
            c.SelectedIndexChanged += (s, e) =>
            {
                geste(c.SelectedIndex);
                Choisit();
                try { EcritureSure.Texte(FichierPerso, Visee.EcritPerso(_perso)); }
                catch (Exception ex) { if (_log != null) _log("Exercice de visée non enregistré : " + ex.Message, 2); }
            };
            _reglages.Controls.Add(l); _reglages.Controls.Add(c);
        }

        private void CentreReglages()
        {
            _reglages.Location = new Point((_scene.ClientSize.Width - _reglages.Width) / 2, Math.Max(100, _scene.ClientSize.Height / 2 - 80));
        }

        private Button Bouton(string texte, int x, Action geste)
        {
            var b = new Button { Text = texte, FlatStyle = FlatStyle.Flat, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            b.SetBounds(x, 26, 130, 40);
            b.Click += (s, e) => geste();
            return b;
        }

        private void Accueil(string fin)
        {
            Sensibilite.Jeu jeu; double sens, dpi;
            SensibiliteForm.Charge(out jeu, out sens, out dpi);
            double cm = Sensibilite.CmParTour(jeu, sens, dpi);
            _parPas = Visee.DegresParPas(cm, dpi);
            _infos.Text = (fin ?? _regle.Consigne) + "\n"
                + "Sensibilité de " + jeu.Nom + " à " + sens.ToString("0.####", Langue.Culture) + " (" + cm.ToString("0.0", Langue.Culture) + " cm par tour)\n"
                + "Échap arrête l'exercice et rend la souris.";
            _reglages.Visible = _regle.Exercice == Visee.Exercice.Perso;
            _scene.Invalidate();
        }

        private void Demarre(Visee.Exercice e)
        {
            if (_seance != null || !SourisBrute.Ecoute(Handle, true))
            {
                if (_seance == null) _infos.Text = "Windows n'a pas donné accès aux mouvements bruts de la souris.";
                return;
            }
            _camera.Lacet = _camera.Tangage = 0;
            _phase = _hasard.NextDouble() * 6;
            _fuyard = new Visee.Fuyard();
            _cibles.Clear();
            if (e == Visee.Exercice.Suivi) _cibles.Add(Visee.Mobile(0, _phase));
            else if (e == Visee.Exercice.Nerveux) _cibles.Add(_fuyard.Cible);
            else if (e != Visee.Exercice.Reflexe)
                for (int i = 0; i < _regle.Nombre; i++) _cibles.Add(Visee.Nouvelle(_hasard, _regle, _cibles));
            _signal = Visee.Attente(_hasard); _apparu = -1;
            _dernierSuivi = _dernierPas = _dernierDessin = 0;
            _seance = new Visee.Seance { Exercice = e };
            _choix.Enabled = _lancer.Enabled = _reglages.Visible = false;
            _scene.Focus();
            Retient();
            if (!_pointeurCache) { Cursor.Hide(); _pointeurCache = true; }
            _chrono.Restart();
            _tic.Start();
        }

        /// <summary>Tient le pointeur dans la scène : sans cela, il sortirait et le clic irait ailleurs.</summary>
        private void Retient()
        {
            Rectangle r = _scene.RectangleToScreen(_scene.ClientRectangle);
            Cursor.Clip = new Rectangle(r.X + r.Width / 2, r.Y + r.Height / 2, 1, 1);
        }

        private void Arrete(bool complet)
        {
            if (_seance == null) return;
            Visee.Seance s = _seance;
            _seance = null;
            _tic.Stop(); _chrono.Stop();
            Cursor.Clip = Rectangle.Empty;
            if (_pointeurCache) { Cursor.Show(); _pointeurCache = false; }
            SourisBrute.Ecoute(Handle, false);
            _choix.Enabled = _lancer.Enabled = true;
            if (!complet) { Accueil("Exercice arrêté avant la fin : il n'est pas compté."); return; }

            bool record = Visee.CompteRecord(s.Exercice) && Visee.EstRecord(_resultats, s.Exercice, s.Score);
            if (Visee.CompteRecord(s.Exercice))
            {
                string ligne = Visee.Ecrit(DateTime.Now, s);
                _resultats.AddRange(Visee.Lit(new[] { ligne }));
                try { File.AppendAllText(Fichier, ligne + Environment.NewLine); System.Threading.Tasks.Task.Run(() => ProgressionMachine.Compte()); }
                catch (Exception ex) { if (_log != null) _log("Résultat de visée non enregistré : " + ex.Message, 2); }
            }
            string bilan = Visee.EstSuivi(s.Exercice) ? "Sur la cible " + s.Precision + " % du temps."
                : s.Exercice == Visee.Exercice.Reflexe ? "Réflexe médian : " + s.MsParCible + " ms, écran et souris compris. Clics trop tôt : " + (s.Tirs - s.Touches) + "."
                : "Score " + s.Score + " : " + s.Touches + " cibles, " + s.Precision + " % de précision, " + s.MsParCible + " ms par cible.";
            Accueil((record ? "Nouveau record ! " : "") + bilan);
        }

        private void Avance()
        {
            if (_seance == null) return;
            double ms = _chrono.Elapsed.TotalMilliseconds;
            // Réflexes : la fin vient des dix essais. Passé deux minutes, le joueur est parti : on lui rend la souris.
            if (_seance.Exercice == Visee.Exercice.Reflexe)
            {
                if (ms >= AbandonMs) { Arrete(false); return; }
                if (_apparu < 0 && ms >= _signal)
                {
                    _apparu = ms;
                    _scene.Invalidate(); _scene.Update();
                    _apparu = _chrono.Elapsed.TotalMilliseconds;   // compté une fois l'image dessinée, pas quand elle était prévue
                }
                return;
            }
            if (ms >= _regle.Secondes * 1000) { Arrete(true); return; }
            Suit(ms);
            foreach (Visee.Cible c in _cibles) Visee.Bouge(c, _regle, (ms - _dernierPas) / 1000);
            _dernierPas = ms;
            for (int i = 0; i < _cibles.Count; i++)
                if (!Visee.Vit(_cibles[i], _regle, ms)) { _seance.Perdues++; Remplace(i, ms); }
            _scene.Invalidate();
        }

        private void Suit(double ms)
        {
            if (!Visee.EstSuivi(_seance.Exercice)) return;
            if (_seance.Exercice == Visee.Exercice.Suivi) _cibles[0] = Visee.Mobile(ms / 1000, _phase);
            else _fuyard.Avance((ms - _dernierSuivi) / 1000, _hasard);
            _seance.Suit(Visee.Touche(_camera, _cibles[0]), ms - _dernierSuivi);
            _dernierSuivi = ms;
        }

        protected override void WndProc(ref Message m)
        {
            int dx, dy; bool clic;
            if (m.Msg == SourisBrute.Message && _seance != null && SourisBrute.Lit(m.LParam, out dx, out dy, out clic))
            {
                if (dx != 0 || dy != 0) _camera.Tourne(dx, dy, _parPas);
                if (clic) Tire();
                // Une souris à 1000 Hz et plus remplit la file : ni le minuteur ni l'affichage ne passeraient. Toutes les 7 ms, on
                // fait donc avancer les cibles et on force l'image, sinon elles se figeraient tant que la souris bouge.
                if (_seance != null && _chrono.Elapsed.TotalMilliseconds - _dernierDessin >= 7)
                {
                    Avance();
                    if (_seance != null) _scene.Update();
                }
            }
            base.WndProc(ref m);
        }

        private void Tire()
        {
            double ms = _chrono.Elapsed.TotalMilliseconds;
            if (_seance.Exercice == Visee.Exercice.Reflexe)
            {
                _seance.Reflexe(_apparu < 0 ? -1 : ms - _apparu);
                _signal = ms + Visee.Attente(_hasard); _apparu = -1;
                if (_seance.Tirs >= Visee.EssaisReflexe) Arrete(true); else _scene.Invalidate();
                return;
            }
            if (Visee.EstSuivi(_seance.Exercice)) return;
            int touchee = _cibles.FindIndex(c => Visee.Touche(_camera, c));
            _seance.Tir(touchee >= 0, ms);
            if (touchee >= 0) Remplace(touchee, ms);
        }

        /// <summary>Nouvelle cible à la place de la i-ème, à l'écart de celle qui part et des autres.</summary>
        private void Remplace(int i, double ms) { _cibles[i] = Visee.Nouvelle(_hasard, _regle, _cibles, ms); }

        private void Dessine(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            int w = _scene.ClientSize.Width, h = _scene.ClientSize.Height;
            g.Clear(Color.FromArgb(18, 18, 20));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            _dernierDessin = _chrono.Elapsed.TotalMilliseconds;

            // Repères fixes du décor : sans eux, on ne voit pas la vue tourner entre deux cibles.
            using (var b = new SolidBrush(Color.FromArgb(62, 62, 68)))
                for (int l = -60; l <= 60; l += 10)
                    for (int t = -30; t <= 30; t += 10)
                        Point(g, b, new Visee.Cible { Lacet = l, Tangage = t, Rayon = 0.12 }, w, h);

            if (_seance == null) { Resume(g, w, h); return; }
            bool suivi = Visee.EstSuivi(_seance.Exercice), reflexe = _seance.Exercice == Visee.Exercice.Reflexe;
            if (reflexe)
            {
                int r = Math.Min(w, h) / 5;
                using (var b = new SolidBrush(_apparu >= 0 ? FpsUi.Gold : Color.FromArgb(62, 62, 68))) g.FillEllipse(b, w / 2 - r, h / 2 - r, 2 * r, 2 * r);
                TextRenderer.DrawText(g, "Essai " + (_seance.Tirs + 1) + " sur " + Visee.EssaisReflexe, _titre, new Point(20, 16), Color.White);
                if (_seance.MsParCible > 0) TextRenderer.DrawText(g, _seance.MsParCible + " ms", _titre, new Point(20, 46), FpsUi.Gold);
                return;
            }
            foreach (Visee.Cible c in _cibles)
                using (var b = new SolidBrush(suivi && Visee.Touche(_camera, c) ? Theme.OkColor : FpsUi.Gold)) Point(g, b, c, w, h);
            int reste = Math.Max(0, (_regle.Secondes * 1000 - (int)_dernierDessin + 999) / 1000);
            TextRenderer.DrawText(g, reste + " s", _titre, new Point(20, 16), Color.White);
            TextRenderer.DrawText(g, suivi ? _seance.Precision + " %" : _seance.Touches + " / " + (_seance.Tirs + _seance.Perdues), _titre, new Point(20, 46), FpsUi.Gold);
            using (var p = new Pen(Color.White, 2f))
            {
                g.DrawLine(p, w / 2f - 9, h / 2f, w / 2f - 3, h / 2f); g.DrawLine(p, w / 2f + 3, h / 2f, w / 2f + 9, h / 2f);
                g.DrawLine(p, w / 2f, h / 2f - 9, w / 2f, h / 2f - 3); g.DrawLine(p, w / 2f, h / 2f + 3, w / 2f, h / 2f + 9);
            }
        }

        /// <summary>Entre deux exercices : record, progression et courbe des dernières séances.</summary>
        private void Resume(Graphics g, int w, int h)
        {
            Visee.Exercice e = _regle.Exercice;
            List<int> l = Visee.Derniers(_resultats, e, 20);
            int? progres = Visee.Progression(_resultats, e);
            const TextFormatFlags centre = TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis;
            int y = Math.Max(20, h / 2 - 190);
            TextRenderer.DrawText(g, _regle.Nom, _titre, new Rectangle(0, y, w, 34), Color.White, centre);
            if (!Visee.CompteRecord(e))
            {
                TextRenderer.DrawText(g, "Hors records : deux scores ne se comparent que si les règles sont les mêmes.", Font, new Rectangle(0, y + 38, w, 24), FpsUi.Gold, centre);
                return;
            }
            TextRenderer.DrawText(g, l.Count == 0 ? "Aucune séance pour le moment. Appuie sur Commencer." : "Record : " + Visee.TexteScore(e, Visee.Meilleur(_resultats, e)),
                Font, new Rectangle(0, y + 38, w, 24), FpsUi.Gold, centre);
            if (l.Count < 2) return;

            string suite = progres == null ? "Progression affichée à partir de dix séances (" + l.Count + " pour l'instant)."
                : progres > 0 ? "En progrès de " + progres + " % sur les cinq dernières séances."
                : progres < 0 ? "En baisse de " + -progres + " % sur les cinq dernières séances."
                : "Stable sur les cinq dernières séances.";
            TextRenderer.DrawText(g, suite, Font, new Rectangle(0, y + 62, w, 24), Theme.InkDimColor, centre);

            var z = new Rectangle(w / 2 - 260, y + 110, 520, 190);
            int min = l.Min(), max = l.Max();
            double etendue = Math.Max(1, max - min);
            var pts = new PointF[l.Count];
            for (int i = 0; i < pts.Length; i++)
            {
                double haut = (l[i] - min) / etendue;
                if (Visee.PlusPetitGagne(e)) haut = 1 - haut;   // la courbe monte toujours quand on s'améliore
                pts[i] = new PointF(z.X + (float)z.Width * i / (pts.Length - 1), (float)(z.Bottom - haut * z.Height));
            }
            using (var p = new Pen(FpsUi.Gold, 2.5f) { LineJoin = LineJoin.Round }) g.DrawLines(p, pts);
            using (var b = new SolidBrush(FpsUi.Gold)) foreach (PointF p in pts) g.FillEllipse(b, p.X - 4, p.Y - 4, 8, 8);
            TextRenderer.DrawText(g, "Première : " + Visee.TexteScore(e, l[0]), Font, new Rectangle(z.X - 20, z.Bottom + 16, 260, 22), Theme.InkDimColor, TextFormatFlags.Left);
            TextRenderer.DrawText(g, "Dernière : " + Visee.TexteScore(e, l[l.Count - 1]), Font, new Rectangle(z.Right - 240, z.Bottom + 16, 260, 22), Theme.InkDimColor, TextFormatFlags.Right);
        }

        private readonly Font _titre = new Font("Segoe UI Semibold", 15f);

        private void Point(Graphics g, Brush b, Visee.Cible c, int w, int h)
        {
            double x, y, r;
            if (!Visee.Projette(_camera, c, w, h, out x, out y, out r)) return;
            if (x + r < 0 || y + r < 0 || x - r > w || y - r > h) return;
            g.FillEllipse(b, (float)(x - r), (float)(y - r), (float)(2 * r), (float)(2 * r));
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { if (_seance != null) Arrete(false); else Close(); return true; }
            // Pendant l'exercice, Espace ou Entrée relancerait un bouton de la fenêtre.
            if (_seance != null && (keyData == Keys.Space || keyData == Keys.Enter)) return true;
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // Alt+Tab, notification, fermeture : le pointeur doit toujours être rendu.
        protected override void OnDeactivate(EventArgs e) { Arrete(false); base.OnDeactivate(e); }
        protected override void OnFormClosing(FormClosingEventArgs e) { Arrete(false); base.OnFormClosing(e); }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _tic.Dispose(); _titre.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
