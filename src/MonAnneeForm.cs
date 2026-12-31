using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BTOptimizer
{
    /// <summary>Carte 1200×630 de l'année, à enregistrer ou à copier.</summary>
    internal static class MonAnneeCarte
    {
        public static Bitmap Dessine(MonAnnee.Resultat r, int niveau)
        {
            var bmp = new Bitmap(1200, 630, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            using (var police = new BilanCarte.Polices())
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.Clear(FpsUi.BgMain);
                Halo(g, new RectangleF(620, -260, 900, 900), 60);
                using (var cadre = new Pen(FpsUi.Border, 2)) g.DrawRectangle(cadre, 1, 1, 1197, 627);
                Logo.Draw(g, new RectangleF(56, 44, 52, 52), FpsUi.Gold, true);
                Logo.DrawWordmark(g, new RectangleF(124, 56, 120, 28), FpsUi.Ink);

                BilanCarte.Ecrit(g, "MON ANNÉE DE JEU " + r.Annee, police.Etiquette, FpsUi.Gold, new RectangleF(56, 150, 560, 30));
                BilanCarte.Ecrit(g, JournalJeu.Duree((int)Math.Min(int.MaxValue, r.Secondes)), police.Chiffre, FpsUi.Ink, new RectangleF(48, 182, 600, 130));
                BilanCarte.Ecrit(g, r.Parties + " parties · " + r.Jeux + (r.Jeux > 1 ? " jeux" : " jeu"), police.Texte, FpsUi.Dim, new RectangleF(58, 316, 560, 34));
                EmblemeRang.Dessine(g, 56, 392, 124, niveau);
                BilanCarte.Ecrit(g, "Niveau " + niveau, police.Jeu, FpsUi.Ink, new RectangleF(204, 420, 400, 34));
                BilanCarte.Ecrit(g, Progression.Rang(niveau), police.Texte, EmblemeRang.Couleur(niveau), new RectangleF(204, 456, 400, 36));

                using (var sep = new Pen(FpsUi.Border, 1)) g.DrawLine(sep, 670, 150, 670, 540);
                float y = 150;
                y = Fait(g, police, y, "JEU DE L'ANNÉE", r.Jeu, JournalJeu.Duree((int)Math.Min(int.MaxValue, r.JeuSecondes)));
                y = Fait(g, police, y, "PLUS LONGUE PARTIE", JournalJeu.Duree(r.PlusLongue), r.PlusLongueJeu);
                if (r.Fps > 0) y = Fait(g, police, y, "MEILLEURE MOYENNE", r.Fps.ToString("0", CultureInfo.InvariantCulture) + " FPS", r.FpsJeu);
                if (r.Seances > 0) Fait(g, police, y, "ENTRAÎNEMENT", r.Seances + " séances de visée", r.Records == 0 ? "" : r.Records == 1 ? "1 record battu" : r.Records + " records battus");

                BilanCarte.Ecrit(g, "Mesuré sur mon PC par ONYX", police.Petite, FpsUi.Dim, new RectangleF(56, 578, 600, 28));
                BilanCarte.Ecrit(g, CartePostale.Adresse, police.Petite, FpsUi.Gold, new RectangleF(660, 578, 484, 28), StringAlignment.Far);
            }
            return bmp;
        }

        private static float Fait(Graphics g, BilanCarte.Polices police, float y, string titre, string valeur, string detail)
        {
            BilanCarte.Ecrit(g, titre, police.Petite, FpsUi.Dim, new RectangleF(710, y, 434, 26));
            BilanCarte.Ecrit(g, valeur, police.Jeu, FpsUi.Ink, new RectangleF(710, y + 27, 434, 34));
            BilanCarte.Ecrit(g, detail, police.Petite, FpsUi.Gold, new RectangleF(710, y + 60, 434, 26));
            return y + 102;
        }

        public static void Halo(Graphics g, RectangleF r, int force)
        {
            using (var chemin = new GraphicsPath())
            {
                chemin.AddEllipse(r);
                using (var b = new PathGradientBrush(chemin) { CenterColor = Color.FromArgb(force, FpsUi.Gold), SurroundColors = new[] { Color.FromArgb(0, FpsUi.Gold) } }) g.FillPath(b, chemin);
            }
        }
    }

    /// <summary>L'année du joueur, un écran à la fois. Avance seule, se met en pause sous la souris, et se pilote au clavier.</summary>
    internal sealed class MonAnneeForm : Form
    {
        private static readonly Font Grand = FpsUi.F(56f, true), Moyen = FpsUi.F(34f, true);
        private const int Attente = 4200;
        private readonly Timer _suite = new Timer { Interval = Attente };
        private readonly Button _enregistre, _copie;
        private MonAnnee.Resultat _r;
        private List<MonAnnee.Ecran> _ecrans;   // null : lecture en cours
        private int _i, _niveau = 1;
        private float _p = 1;
        private Bitmap _carte;
        private Anim.Handle _h;

        public MonAnneeForm()
        {
            Text = "Mon année";
            ClientSize = new Size(900, 580);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false; KeyPreview = true;
            BackColor = FpsUi.BgMain; ForeColor = FpsUi.Ink; Font = FpsUi.Body; DoubleBuffered = true;
            Cursor = Cursors.Hand;
            try { Icon = Logo.MakeIcon(32, FpsUi.Gold); } catch { }   // sans icône, la fenêtre reste utilisable
            // Avant les boutons, sinon le thème général efface leur style.
            try { Theme.Apply(this); } catch { }   // barre de titre sombre ; sans elle, la fenêtre marche pareil
            _enregistre = OnyxDesign.PrimaryButton("Enregistrer l'image"); _enregistre.SetBounds(238, 520, 206, 42); _enregistre.Visible = false;
            _enregistre.Click += (s, e) => Enregistre();
            _copie = OnyxDesign.AccentButton("Copier l'image"); _copie.SetBounds(456, 520, 206, 42); _copie.Visible = false;
            _copie.Click += (s, e) => Copie();
            Controls.Add(_enregistre); Controls.Add(_copie);
            _suite.Tick += (s, e) => { if (!Bounds.Contains(Cursor.Position)) Va(_i + 1); };
            MouseClick += (s, e) => Va(e.X < ClientSize.Width / 3 ? _i - 1 : _i + 1);
            Shown += (s, e) => Lit();
        }

        private void Lit()
        {
            Task.Run(() =>
            {
                MonAnnee.Resultat r = null; int niveau = 1, badges = 0; var ecrans = new List<MonAnnee.Ecran>(); Bitmap carte = null;
                try
                {
                    List<JournalJeu.Partie> parties = ProgressionMachine.Parties();
                    r = MonAnnee.Calcule(parties, ProgressionMachine.Seances(), MonAnnee.Annee(parties, DateTime.Now));
                    ProgressionMachine.Vue v = ProgressionMachine.Compte();
                    if (v != null) { niveau = v.Niveau; badges = v.Badges; }
                    ecrans = MonAnnee.Ecrans(r, niveau, Progression.Rang(niveau), badges);
                    if (ecrans.Count > 0) carte = MonAnneeCarte.Dessine(r, niveau);
                }
                catch (Exception ex) { JournalTechnique.Echec("MonAnnee", ex); }
                try { BeginInvoke((Action)(() => { if (IsDisposed) return; _r = r; _niveau = niveau; _carte = carte; _ecrans = ecrans; Va(0); })); }
                catch (InvalidOperationException) { if (carte != null) carte.Dispose(); }   // fenêtre déjà fermée
            });
        }

        internal int Ecrans { get { return _ecrans == null ? 0 : _ecrans.Count; } }

        internal void Va(int i)
        {
            if (_ecrans == null || _ecrans.Count == 0) { Invalidate(); return; }
            i = Math.Max(0, Math.Min(_ecrans.Count - 1, i));
            if (i == _i && _h != null) return;
            _i = i;
            _enregistre.Visible = _copie.Visible = _ecrans[i].Carte;
            _suite.Stop();
            if (_h != null) _h.Cancelled = true;
            _p = 0;
            _h = Anim.Tween(Mouvement.Compteur, Ease.OutCubic, p => { if (IsDisposed) return; _p = p; Invalidate(); }, null);
            // Animations coupées : rien n'avance tout seul, le joueur tourne les pages.
            if (Anim.On && !_ecrans[i].Carte) _suite.Start();
            Invalidate();
        }

        protected override bool ProcessCmdKey(ref Message m, Keys k)
        {
            if (k == Keys.Escape) { Close(); return true; }
            if (k == Keys.Right) { Va(_i + 1); return true; }
            if (k == Keys.Left) { Va(_i - 1); return true; }
            return base.ProcessCmdKey(ref m, k);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics; int l = ClientSize.Width;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (_ecrans == null || _ecrans.Count == 0)
            {
                Centre(g, _ecrans == null ? "Lecture de ton année…" : "Ton année commence ici", Moyen, FpsUi.Ink, 220, 60);
                if (_ecrans != null) Centre(g, "Joue avec ONYX ouvert : tes parties rempliront cette page.", FpsUi.Body, FpsUi.Dim, 290, 30);
                return;
            }
            MonAnnee.Ecran x = _ecrans[_i];
            // Le halo change de place à chaque écran ; il glisse, il ne clignote pas.
            float cx = l * (.25f + .5f * ((_i * 5 % 7) / 6f)) - 60 * (1 - _p);
            MonAnneeCarte.Halo(g, new RectangleF(cx - 420, -140 + _i % 3 * 60, 840, 840), 46);

            int n = _ecrans.Count, part = (l - 64 - (n - 1) * 8) / n;
            for (int i = 0; i < n; i++)
                using (var b = new SolidBrush(i <= _i ? FpsUi.Gold : FpsUi.Border)) g.FillRectangle(b, 32 + i * (part + 8), 24, i == _i ? Math.Max(1, (int)(part * _p)) : part, 3);

            int monte = (int)(34 * (1 - _p)), voile = (int)(255 * Math.Min(1, _p * 1.6f));
            if (x.Carte)
            {
                Centre(g, x.Titre, FpsUi.H3, Teinte(FpsUi.Gold, voile), 44, 26);
                if (_carte != null)
                {
                    float k = .94f + .06f * _p; int cl = (int)(760 * k), ch = (int)(399 * k);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(_carte, new Rectangle((l - cl) / 2, 78 + (399 - ch) / 2, cl, ch));
                }
                Centre(g, x.Detail, FpsUi.Small, Teinte(FpsUi.Dim, voile), 486, 22);
                return;
            }
            if (x.Embleme) { int t = (int)(70 + 34 * _p); EmblemeRang.Dessine(g, (l - t) / 2, 104 - t / 2, t, _niveau); }
            Centre(g, x.Titre, FpsUi.H3, Teinte(FpsUi.Gold, voile), 168 + monte / 2, 28);
            string valeur = _p >= 1 ? x.Valeur : x.Nombre > 0 ? ((int)(x.Nombre * _p)).ToString(CultureInfo.InvariantCulture)
                : x.Secondes > 0 ? JournalJeu.Duree(Math.Max(60, (int)(Math.Min(int.MaxValue, x.Secondes) * _p))) : x.Valeur;
            Centre(g, valeur, TextRenderer.MeasureText(x.Valeur, Grand).Width > l - 80 ? Moyen : Grand, Teinte(FpsUi.Ink, voile), 206 + monte, 112);
            Centre(g, x.Detail, FpsUi.H2, Teinte(FpsUi.Dim, voile), 330 + monte, 36);
            Centre(g, "Clique pour continuer", FpsUi.Tiny, FpsUi.Dim2, 536, 20);
        }

        private static Color Teinte(Color c, int voile)
        {
            // TextRenderer ignore la transparence : on mélange avec le fond.
            float k = voile / 255f; Color f = FpsUi.BgMain;
            return Color.FromArgb((int)(f.R + (c.R - f.R) * k), (int)(f.G + (c.G - f.G) * k), (int)(f.B + (c.B - f.B) * k));
        }

        private void Centre(Graphics g, string texte, Font f, Color c, int y, int h)
        {
            TextRenderer.DrawText(g, texte, f, new Rectangle(30, y, ClientSize.Width - 60, h), c,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }

        private void Enregistre()
        {
            string dossier = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            using (var d = new SaveFileDialog { Title = Langue.T("Enregistrer la carte de l'année"), Filter = Langue.Filtre("Image PNG|*.png"), DefaultExt = "png", AddExtension = true,
                FileName = "ONYX-" + _r.Annee + ".png", InitialDirectory = dossier ?? "" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { _carte.Save(d.FileName, ImageFormat.Png); }
                catch (Exception ex) { MessageBox.Show(this, "Enregistrement impossible : " + ex.Message, "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        private void Copie()
        {
            try { Clipboard.SetImage(_carte); _copie.Text = "Image copiée ✓"; }
            catch (Exception ex) { MessageBox.Show(this, "Copie impossible : " + ex.Message, "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _suite.Dispose(); if (_h != null) _h.Cancelled = true; if (_carte != null) { _carte.Dispose(); _carte = null; } }
            base.Dispose(disposing);
        }
    }
}
