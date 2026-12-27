using System;
using System.Drawing;
using System.Windows.Forms;

namespace BTOptimizer
{
    /// <summary>
    /// Fenêtre « Mon compte » (ouverte par le bloc profil en bas du rail) : quelques stats
    /// de la machine (optimisations actives, jeux détectés, santé), et l'état d'ONYX Pro quand la vente
    /// est ouverte. Aucun compte en ligne, aucun identifiant machine.
    /// </summary>
    internal class AccountForm : Form
    {
        private Label _stats;

        public AccountForm()
        {
            Text = "ONYX — Mon compte";
            ClientSize = new Size(560, OffreProMachine.EnVente ? 502 : 416);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            BackColor = Color.White;   // Theme.Apply recolore ensuite selon le thème
            Font = new Font("Segoe UI", 9.5f);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            BuildUi();
            Theme.Apply(this);
            LoadStats();
        }

        private void BuildUi()
        {
            var banner = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Color.FromArgb(12, 14, 13) };
            banner.Controls.Add(new Label
            {
                Text = "  Mon compte", Dock = DockStyle.Fill, ForeColor = Color.White,
                Font = new Font("Segoe UI Semibold", 15f), TextAlign = ContentAlignment.MiddleLeft
            });
            Controls.Add(banner);

            var gStats = new GroupBox { Text = "Mon PC", Location = new Point(18, 82), Size = new Size(524, 100) };
            _stats = new Label { Location = new Point(16, 26), Size = new Size(492, 62), Text = "Calcul en cours…", ForeColor = Theme.InkColor };
            gStats.Controls.Add(_stats);
            Controls.Add(gStats);

            if (OffreProMachine.EnVente)
            {
                var gPro = new GroupBox { Text = "ONYX Pro", Location = new Point(18, 192), Size = new Size(524, 78) };
                var etat = new Label { Location = new Point(16, 26), Size = new Size(350, 44), ForeColor = Theme.InkColor };
                Action maj = () => etat.Text = OffrePro.Phrase(OffreProMachine.Statut, OffreProMachine.Licence);
                maj();
                var ouvre = new Button { Text = "Voir l'offre et ma clé", Location = new Point(372, 28), Size = new Size(138, 32), FlatStyle = FlatStyle.Flat };
                ouvre.Click += (s, e) => { using (var f = new OffreProForm()) f.ShowDialog(this); maj(); };
                gPro.Controls.Add(etat); gPro.Controls.Add(ouvre);
                Controls.Add(gPro);
            }

            var gAmi = new GroupBox { Text = "Inviter un ami", Location = new Point(18, OffreProMachine.EnVente ? 280 : 194), Size = new Size(524, 164) };
            var message = new TextBox
            {
                Multiline = true, ReadOnly = true, TabStop = false, WordWrap = true, ScrollBars = ScrollBars.Vertical, Text = ParrainageMachine.Message(),
                Location = new Point(16, 26), Size = new Size(492, 84), AccessibleName = "Message à envoyer à un ami"
            };
            var info = new Label
            {
                Location = new Point(16, 118), Size = new Size(350, 38), ForeColor = Theme.InkColor,
                Text = ParrainageMachine.Ouvert ? "Le repère AMI-… suit l'achat de ton ami. Tiré au hasard, il ne dit rien sur toi."
                                                : "ONYX n'envoie rien : tu colles le message où tu veux."
            };
            var copie = new Button { Text = "Copier le message", Location = new Point(372, 120), Size = new Size(138, 32), FlatStyle = FlatStyle.Flat };
            copie.Click += (s, e) =>
            {
                try { Clipboard.SetText(message.Text); copie.Text = "Copié"; }
                catch (Exception ex) { MessageBox.Show(this, "Copie impossible : " + ex.Message, "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            };
            gAmi.Controls.Add(message); gAmi.Controls.Add(info); gAmi.Controls.Add(copie);
            Controls.Add(gAmi);

            var close = new Button { Text = "Fermer", Location = new Point(442, ClientSize.Height - 44), Size = new Size(100, 32), FlatStyle = FlatStyle.Flat };
            close.Click += (s, e) => Close();
            Controls.Add(close);
        }

        private void LoadStats()
        {
            AppStats.Snap c = AppStats.Cached;
            if (c != null) ShowStats(c);
            AppStats.Get(s => { try { BeginInvoke((Action)(() => ShowStats(s))); } catch { } });
        }

        private void ShowStats(AppStats.Snap s)
        {
            if (s == null) return;
            _stats.Text =
                "Optimisations actives : " + s.OptiActive + " / " + s.OptiTotal + "\r\n" +
                "Jeux détectés : " + s.GamesDet + "\r\n" +
                "Santé estimée : " + s.Health + " %";
        }
    }
}
