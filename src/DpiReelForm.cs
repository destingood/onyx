using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace BTOptimizer
{
    /// <summary>Mesure du DPI réel à la règle (calcul : DpiReel.cs, lecture de la souris : SourisBrute.cs).</summary>
    internal sealed class DpiReelForm : Form
    {
        private readonly double _annonce;
        private readonly TextBox _cm = new TextBox { Text = "10" };
        private readonly Label _valeur = new Label { Text = "—", TextAlign = ContentAlignment.MiddleCenter };
        private readonly Label _verdict = new Label { TextAlign = ContentAlignment.TopCenter };
        private readonly Button _mesure, _utilise;
        private readonly Queue<double> _mesures = new Queue<double>();   // les trois dernières : une mesure ratée finit par sortir
        private bool _enCours;
        private long _dx, _dy;

        /// <summary>DPI retenu par le joueur quand la fenêtre se ferme sur OK.</summary>
        public int Dpi { get; private set; }

        public DpiReelForm(double annonce)
        {
            _annonce = annonce;
            Text = "ONYX — DPI réel de la souris";
            ClientSize = new Size(480, 330);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            Font = new Font("Segoe UI", 9f);

            var l = new Label { Text = "Distance entre tes deux repères, à la règle (cm)", ForeColor = Theme.InkDimColor };
            l.SetBounds(20, 23, 320, 22);
            _cm.SetBounds(360, 20, 100, 26);
            _cm.AccessibleName = "Distance en centimètres";
            _valeur.SetBounds(20, 62, 440, 70);
            _valeur.Font = new Font("Segoe UI Semibold", 30f);
            _verdict.SetBounds(20, 142, 440, 74);
            _mesure = new Button { FlatStyle = FlatStyle.Flat, Text = "Commencer (Espace)" };
            _mesure.SetBounds(110, 222, 260, 42);
            _mesure.Click += (s, e) => Bascule();
            _utilise = new Button { FlatStyle = FlatStyle.Flat, Text = "Utiliser cette valeur", Enabled = false };
            _utilise.SetBounds(20, 278, 180, 36);
            _utilise.Click += (s, e) => { Dpi = DpiReel.Arrondi(DpiReel.Mediane(_mesures)); DialogResult = DialogResult.OK; };
            var fermer = new Button { FlatStyle = FlatStyle.Flat, Text = "Fermer", DialogResult = DialogResult.Cancel };
            fermer.SetBounds(350, 278, 110, 36);
            Controls.AddRange(new Control[] { l, _cm, _valeur, _verdict, _mesure, _utilise, fermer });
            CancelButton = fermer;
            Theme.Apply(this);
            ActiveControl = _mesure;   // Espace lance et arrête sans toucher à la souris
            Affiche();
        }

        private void Bascule()
        {
            if (!_enCours)
            {
                if (Sensibilite.Lit(_cm.Text) < DpiReel.CmMini) { _verdict.Text = "Écarte tes repères d'au moins 5 cm : plus court, la mesure serait trop imprécise."; return; }
                if (!SourisBrute.Ecoute(Handle, true)) { _verdict.Text = "Windows n'a pas donné accès aux mouvements bruts de la souris."; return; }
                _dx = _dy = 0; _enCours = true;
                _cm.Enabled = _utilise.Enabled = false;
                _mesure.Text = "Terminer (Espace)";
                _verdict.Text = "Glisse la souris jusqu'à l'autre repère, puis appuie sur Espace.";
                return;
            }
            Arrete();
            double dpi = DpiReel.Calcule(_dx, _dy, Sensibilite.Lit(_cm.Text));
            if (dpi <= 0) { _verdict.Text = "La souris n'a presque pas bougé : recommence."; _utilise.Enabled = _mesures.Count > 0; return; }
            _mesures.Enqueue(dpi);
            while (_mesures.Count > DpiReel.Essais) _mesures.Dequeue();
            Affiche();
        }

        private void Arrete()
        {
            if (!_enCours) return;
            _enCours = false;
            SourisBrute.Ecoute(Handle, false);
            _cm.Enabled = true;
            _mesure.Text = "Mesurer encore (Espace)";
        }

        private void Affiche()
        {
            _valeur.Text = _mesures.Count == 0 ? "—" : DpiReel.Arrondi(DpiReel.Mediane(_mesures)) + " DPI";
            _verdict.Text = DpiReel.Verdict(_annonce, _mesures.ToArray());
            _utilise.Enabled = _mesures.Count > 0;
        }

        protected override void WndProc(ref Message m)
        {
            int dx, dy; bool clic;
            if (m.Msg == SourisBrute.Message && _enCours && SourisBrute.Lit(m.LParam, out dx, out dy, out clic))
            {
                _dx += dx; _dy += dy;
                _valeur.Text = Math.Round(Math.Sqrt((double)_dx * _dx + (double)_dy * _dy)).ToString("0");   // les pas comptés
            }
            base.WndProc(ref m);
        }

        // Fenêtre quittée en pleine mesure : une partie du geste manquerait, on l'abandonne.
        protected override void OnDeactivate(EventArgs e) { if (_enCours) { Arrete(); Affiche(); } base.OnDeactivate(e); }
        protected override void OnFormClosed(FormClosedEventArgs e) { Arrete(); base.OnFormClosed(e); }
    }
}
