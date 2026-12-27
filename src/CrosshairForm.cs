using System;
using System.Drawing;
using System.Windows.Forms;

namespace BTOptimizer
{
    // ----------------------------------------------------------------------
    //  Réglage du viseur (crosshair) avec aperçu en direct par-dessus l'écran.
    // ----------------------------------------------------------------------
    internal class CrosshairForm : Form
    {
        private readonly Action<string, int> _log;
        private CrosshairSettings _s;

        private ComboBox _shape;
        private Button _color;
        private TrackBar _size, _thick, _gap, _dot, _opacity;
        private Label _lSize, _lThick, _lGap, _lDot, _lOpacity;
        private CheckBox _outline, _enabled, _autoGame;
        private bool _loading;
        private readonly Apercu _apercu = new Apercu();
        private readonly Label _message = new Label();

        public CrosshairForm(Action<string, int> log)
        {
            _log = log;
            _s = CrosshairSettings.Load();
            BuildUi();
            LoadState();
            Theme.Apply(this);
            _color.Paint += PeintCouleur;   // après le thème, qui repeint les boutons et effacerait la pastille
        }

        private void BuildUi()
        {
            Text = "Viseur (crosshair) — ONYX";
            ClientSize = new Size(730, 486);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            Font = new Font("Segoe UI", 9f);

            var intro = new Label();
            intro.SetBounds(16, 12, 698, 38);
            intro.Text = "Réticule au centre de l'écran par-dessus tes jeux (fenêtré / sans bordure). "
                       + "Idéal quand le jeu n'a pas de viseur. L'aperçu est en direct.";
            intro.ForeColor = Theme.InkDimColor;

            var lShape = new Label(); lShape.SetBounds(16, 60, 90, 22); lShape.Text = "Forme :";
            _shape = new ComboBox();
            _shape.SetBounds(110, 57, 240, 26);
            _shape.DropDownStyle = ComboBoxStyle.DropDownList;
            _shape.Items.AddRange(new object[] { "Croix", "Croix + point", "Point seul", "Cercle", "Cercle + point" });
            _shape.SelectedIndexChanged += (s, e) => Apply();

            var lColor = new Label(); lColor.SetBounds(16, 94, 90, 22); lColor.Text = "Couleur :";
            _color = new Button();
            _color.SetBounds(110, 91, 90, 26);
            _color.FlatStyle = FlatStyle.Flat;
            _color.Click += OnPickColor;

            _size    = MakeSlider(1, 40, out _lSize, 130);
            _thick   = MakeSlider(1, 8,  out _lThick, 176);
            _gap     = MakeSlider(0, 30, out _lGap, 222);
            _dot     = MakeSlider(0, 12, out _lDot, 268);
            _opacity = MakeSlider(10, 100, out _lOpacity, 314);

            _outline = new CheckBox();
            _outline.SetBounds(16, 360, 220, 22);
            _outline.Text = "Liseré noir (lisibilité)";
            _outline.CheckedChanged += (s, e) => Apply();

            _enabled = new CheckBox();
            _enabled.SetBounds(250, 360, 204, 22);
            _enabled.Text = "Afficher le viseur";
            _enabled.CheckedChanged += OnToggleEnabled;

            _autoGame = new CheckBox();
            _autoGame.SetBounds(16, 386, 438, 22);
            _autoGame.Text = "AUTO en jeu : afficher dès qu'un jeu tourne, masquer au retour au bureau";
            _autoGame.CheckedChanged += (s, e) => Apply();

            var btnSave = MakeButton("Enregistrer", 16, 424, 180, 44, true);
            btnSave.Click += OnSave;
            var btnClose = MakeButton("Fermer", 206, 424, 120, 44, false);
            btnClose.Click += (s, e) => Close();
            var hint = new Label();
            hint.SetBounds(336, 424, 120, 44);
            hint.Text = "Astuce : jeu en mode fenêtré sans bordure.";
            hint.ForeColor = Theme.InkDimColor;
            hint.Font = new Font("Segoe UI", 8f);

            // Colonne de droite : aperçu sur fond clair et sombre (un viseur lisible sur l'un disparaît souvent sur l'autre), modèles, partage.
            _apercu.SetBounds(480, 57, 234, 170);
            _apercu.Paint += (s, e) => _apercu.Dessine(e.Graphics, _s);
            var lModele = new Label { Text = "Modèle prêt à l'emploi :" };
            lModele.SetBounds(480, 240, 234, 20);
            var modele = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Modèle prêt à l'emploi" };
            modele.SetBounds(480, 262, 234, 26);
            foreach (CodeViseur.Viseur v in CodeViseur.Modeles) modele.Items.Add(v.Nom);
            modele.SelectedIndexChanged += (s, e) =>
            {
                Pose(CodeViseur.Modeles[modele.SelectedIndex]);
                _message.Text = "Modèle posé. « Enregistrer » le garde.";
            };
            var copier = MakeButton("Copier mon code", 480, 306, 234, 36, false);
            copier.Click += (s, e) => Copie();
            var coller = MakeButton("Coller un code reçu", 480, 350, 234, 36, false);
            coller.Click += (s, e) => Colle();
            _message.SetBounds(480, 396, 234, 72);
            _message.ForeColor = Theme.InkDimColor;
            _message.Text = "Le code tient en une ligne : partage ton viseur dans un message.";

            Controls.AddRange(new Control[]
            {
                _apercu, lModele, modele, copier, coller, _message,
                intro, lShape, _shape, lColor, _color,
                _lSize, _size, _lThick, _thick, _lGap, _gap, _lDot, _dot, _lOpacity, _opacity,
                _outline, _enabled, _autoGame, btnSave, btnClose, hint
            });
        }

        private TrackBar MakeSlider(int min, int max, out Label label, int y)
        {
            label = new Label();
            label.SetBounds(16, y, 320, 20);
            var tb = new TrackBar();
            tb.SetBounds(330, y - 4, 128, 40);
            tb.Minimum = min; tb.Maximum = max;
            tb.TickStyle = TickStyle.None;
            tb.Scroll += (s, e) => Apply();
            return tb;
        }

        private void LoadState()
        {
            _loading = true;
            _shape.SelectedIndex = Math.Max(0, Math.Min(4, _s.Shape));
            _color.Invalidate();
            _size.Value = Clamp(_s.Size, _size);
            _thick.Value = Clamp(_s.Thickness, _thick);
            _gap.Value = Clamp(_s.Gap, _gap);
            _dot.Value = Clamp(_s.Dot, _dot);
            _opacity.Value = Clamp(_s.Opacity, _opacity);
            _outline.Checked = _s.Outline;
            _enabled.Checked = _s.Enabled;
            _autoGame.Checked = _s.AutoGame;
            _loading = false;
            UpdateLabels();
            _apercu.Invalidate();
            if (_s.Enabled) Crosshair.Show(Collect());
        }

        private static int Clamp(int v, TrackBar tb) { return Math.Max(tb.Minimum, Math.Min(tb.Maximum, v)); }

        private CrosshairSettings Collect()
        {
            _s.Shape = _shape.SelectedIndex;
            _s.Size = _size.Value;
            _s.Thickness = _thick.Value;
            _s.Gap = _gap.Value;
            _s.Dot = _dot.Value;
            _s.Opacity = _opacity.Value;
            _s.Outline = _outline.Checked;
            _s.Enabled = _enabled.Checked;
            _s.AutoGame = _autoGame.Checked;
            return _s;
        }

        private void UpdateLabels()
        {
            _lSize.Text = "Longueur des branches : " + _size.Value + " px";
            _lThick.Text = "Épaisseur : " + _thick.Value + " px";
            _lGap.Text = "Écart central : " + _gap.Value + " px";
            _lDot.Text = "Point central : " + _dot.Value + " px";
            _lOpacity.Text = "Opacité : " + _opacity.Value + " %";
        }

        /// <summary>Applique en direct dans l'overlay si affiché.</summary>
        private void Apply()
        {
            if (_loading) return;
            UpdateLabels();
            if (Crosshair.IsVisible) Crosshair.Update(Collect());
            else Collect();
            _apercu.Invalidate();
        }

        private void Pose(CodeViseur.Viseur v)
        {
            Collect();   // garde « Afficher » et « AUTO en jeu » tels qu'ils sont cochés
            _s.Shape = v.Forme; _s.Color = Color.FromArgb(unchecked((int)0xFF000000) | v.Couleur);
            _s.Size = v.Taille; _s.Thickness = v.Epaisseur; _s.Gap = v.Ecart; _s.Dot = v.Point; _s.Opacity = v.Opacite; _s.Outline = v.Lisere;
            LoadState();
        }

        private void Copie()
        {
            CrosshairSettings s = Collect();
            string code = CodeViseur.Ecrit(new CodeViseur.Viseur
            {
                Forme = s.Shape, Couleur = CodeViseur.Affichable(s.Color.ToArgb()), Taille = s.Size, Epaisseur = s.Thickness,
                Ecart = s.Gap, Point = s.Dot, Opacite = s.Opacity, Lisere = s.Outline
            });
            try { Clipboard.SetText(code); _message.Text = "Code copié :\n" + code; }
            catch (Exception ex) { _message.Text = "Copie impossible : " + ex.Message; }   // presse-papiers tenu par un autre programme
        }

        private void Colle()
        {
            string texte;
            try { texte = Clipboard.GetText(); }
            catch (Exception ex) { _message.Text = "Lecture impossible : " + ex.Message; return; }
            CodeViseur.Viseur v = CodeViseur.Lit(texte);
            if (v == null) { _message.Text = "Le presse-papiers ne contient pas un code de viseur ONYX. Il commence par ONYX-V1."; return; }
            Pose(v);
            _message.Text = "Viseur reçu. « Enregistrer » le garde.";
        }

        private sealed class Apercu : Panel
        {
            public Apercu() { DoubleBuffered = true; }

            public void Dessine(Graphics g, CrosshairSettings s)
            {
                int demi = Width / 2;
                using (var b = new SolidBrush(Color.FromArgb(38, 44, 40))) g.FillRectangle(b, 0, 0, demi, Height);
                using (var b = new SolidBrush(Color.FromArgb(196, 204, 210))) g.FillRectangle(b, demi, 0, Width - demi, Height);
                CrosshairOverlay.Peint(g, s, demi / 2, Height / 2);
                CrosshairOverlay.Peint(g, s, demi + demi / 2, Height / 2);
            }
        }

        private void OnToggleEnabled(object sender, EventArgs e)
        {
            if (_loading) return;
            if (_enabled.Checked) Crosshair.Show(Collect());
            else { Crosshair.Hide(); Collect(); }
        }

        private void PeintCouleur(object sender, PaintEventArgs e)
        {
            using (var b = new SolidBrush(_s.Color)) e.Graphics.FillRectangle(b, 6, 6, _color.Width - 12, _color.Height - 12);
        }

        private void OnPickColor(object sender, EventArgs e)
        {
            using (var dlg = new ColorDialog())
            {
                dlg.Color = _s.Color;
                dlg.FullOpen = true;
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _s.Color = Color.FromArgb(unchecked((int)0xFF000000) | CodeViseur.Affichable(dlg.Color.ToArgb()));
                    _color.Invalidate();
                    Apply();
                }
            }
        }

        private void OnSave(object sender, EventArgs e)
        {
            CrosshairSettings s = Collect();
            s.Save();
            Crosshair.ReloadAutoSettings();
            if (s.Enabled) Crosshair.Show(s);
            if (_log != null)
                _log(s.Enabled ? "Viseur enregistré et affiché."
                   : s.AutoGame ? "Viseur enregistré : il s'affichera tout seul en jeu."
                   : "Viseur enregistré (masqué).", 1);
            Close();
        }

        private static Button MakeButton(string text, int x, int y, int w, int h, bool primary)
        {
            var b = new Button();
            b.Text = text;
            b.SetBounds(x, y, w, h);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = primary ? 0 : 1;
            b.FlatAppearance.BorderColor = Color.FromArgb(200, 204, 210);
            b.BackColor = primary ? Theme.AccentColor : Color.White;
            b.ForeColor = primary ? Color.FromArgb(16, 13, 9) : Color.FromArgb(40, 44, 52);
            b.UseVisualStyleBackColor = false;
            return b;
        }
    }
}
