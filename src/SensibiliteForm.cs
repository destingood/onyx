using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace BTOptimizer
{
    /// <summary>Convertisseur de sensibilité (calcul : Sensibilite.cs). Ne lit et n'écrit aucun fichier de jeu.</summary>
    internal sealed class SensibiliteForm : Form
    {
        private readonly Action<string, int> _log;
        private readonly ComboBox _jeu = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly TextBox _sens = new TextBox();
        private readonly TextBox _dpi = new TextBox();
        private readonly TextBox _dpiVers = new TextBox();
        private readonly Label _tour = new Label();
        private readonly List<Label> _valeurs = new List<Label>();
        private readonly TextBox _autreSens = new TextBox(), _autreCm = new TextBox();
        private readonly Label _autreValeur = new Label();
        private bool _charge;

        private static string Fichier { get { return AppPaths.File("bt-sensibilite.txt"); } }

        public SensibiliteForm(Action<string, int> log)
        {
            _log = log;
            Text = "ONYX — Sensibilité de visée";
            ClientSize = new Size(560, 650);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            Font = new Font("Segoe UI", 9f);

            var intro = new Label { Text = "Garde le même geste d'un jeu à l'autre : même distance de souris pour un tour complet.", ForeColor = Theme.InkDimColor };
            intro.SetBounds(20, 16, 520, 22);
            Controls.Add(intro);

            Champ("Jeu actuel", 20, _jeu, 180);
            Champ("Sensibilité", 214, _sens, 90);
            Champ("DPI de la souris", 318, _dpi, 100);
            Champ("Nouveau DPI", 432, _dpiVers, 108);
            foreach (Sensibilite.Jeu j in Sensibilite.Jeux) _jeu.Items.Add(j.Nom);

            _tour.SetBounds(20, 112, 360, 30);
            var mesure = new Button { Text = "Mesurer mon DPI", FlatStyle = FlatStyle.Flat };
            mesure.SetBounds(390, 108, 150, 32);
            mesure.Click += (s, e) => MesureDpi();
            Controls.Add(mesure);
            _tour.Font = new Font("Segoe UI Semibold", 12f);
            Controls.Add(_tour);

            int lignes = (Sensibilite.Jeux.Length + 1) / 2;
            for (int i = 0; i < Sensibilite.Jeux.Length; i++)
            {
                int x = i < lignes ? 20 : 294, yl = 152 + i % lignes * 28;
                var nom = new Label { Text = Sensibilite.Jeux[i].Nom };
                nom.SetBounds(x, yl, 148, 24);
                var v = new Label { TextAlign = ContentAlignment.TopRight, Font = new Font("Segoe UI Semibold", 10.5f) };
                v.SetBounds(x + 148, yl, 98, 24);
                _valeurs.Add(v);
                Controls.Add(nom); Controls.Add(v);
            }
            int y = 152 + lignes * 28 + 8;

            var autre = new Label { Text = "Un autre jeu : fais un tour complet, mesure la souris à la règle.", Font = new Font("Segoe UI Semibold", 9f) };
            autre.SetBounds(20, y, 520, 22);
            Controls.Add(autre);
            Champ("Sa sensibilité", 20, _autreSens, 110, y + 24);
            Champ("Un tour (cm)", 144, _autreCm, 110, y + 24);
            _autreValeur.SetBounds(270, y + 48, 270, 24);
            _autreValeur.Font = new Font("Segoe UI Semibold", 10.5f);
            Controls.Add(_autreValeur);
            y += 82;

            var note = new Label
            {
                ForeColor = Theme.InkDimColor,
                Text = "Visée à la hanche. La visée à la lunette a son propre réglage dans chaque jeu. Rainbow Six : multiplicateur d'origine. "
                     + "Rust : la visée dépend du champ de vision (FOV), prends la ligne du tien. PUBG et Battlefield n'y sont pas : leurs réglages ne sont pas proportionnels. Mesure-les, puis refais un tour pour vérifier."
            };
            note.SetBounds(20, y + 4, 520, 64);
            Controls.Add(note);
            y += 76;   // les boutons suivent la grille : un jeu de plus ne les recouvre pas
            ClientSize = new Size(560, y + 52);

            var essai = new Button { Text = "M'entraîner à la visée", FlatStyle = FlatStyle.Flat };
            essai.SetBounds(20, y, 180, 38);
            essai.Click += (s, e) => { Enregistre(); using (var f = new ViseeForm(_log)) f.ShowDialog(this); };
            var fermer = new Button { Text = "Fermer", FlatStyle = FlatStyle.Flat, DialogResult = DialogResult.Cancel };
            fermer.SetBounds(430, y, 110, 38);
            Controls.Add(essai); Controls.Add(fermer);
            CancelButton = fermer;

            Sensibilite.Jeu jeu; double sens, dpi;
            Charge(out jeu, out sens, out dpi);
            _jeu.SelectedIndex = Array.IndexOf(Sensibilite.Jeux, jeu);
            _sens.Text = sens.ToString("0.####", Langue.Culture);
            _dpi.Text = _dpiVers.Text = dpi.ToString("0", CultureInfo.InvariantCulture);
            _charge = true;
            _jeu.SelectedIndexChanged += (s, e) => Calcule();
            foreach (TextBox t in new[] { _sens, _dpi, _dpiVers, _autreSens, _autreCm }) t.TextChanged += (s, e) => Calcule();
            Calcule();
            FormClosed += (s, e) => Enregistre();
            Theme.Apply(this);
        }

        private void MesureDpi()
        {
            using (var f = new DpiReelForm(Sensibilite.Lit(_dpi.Text)))
            {
                if (f.ShowDialog(this) != DialogResult.OK) return;
                bool memeSouris = _dpiVers.Text == _dpi.Text;   // pas de changement de DPI prévu : les deux suivent
                _dpi.Text = f.Dpi.ToString(CultureInfo.InvariantCulture);
                if (memeSouris) _dpiVers.Text = _dpi.Text;
            }
        }

        private void Champ(string titre, int x, Control c, int largeur, int y = 50)
        {
            var l = new Label { Text = titre, ForeColor = Theme.InkDimColor };
            l.SetBounds(x, y, largeur, 20);
            c.SetBounds(x, y + 22, largeur, 26);
            c.AccessibleName = titre;
            Controls.Add(l); Controls.Add(c);
        }

        private void Calcule()
        {
            if (!_charge) return;
            Sensibilite.Jeu de = Sensibilite.Jeux[_jeu.SelectedIndex];
            double sens = Sensibilite.Lit(_sens.Text), dpi = Sensibilite.Lit(_dpi.Text), dpiVers = Sensibilite.Lit(_dpiVers.Text);
            double cm = Sensibilite.CmParTour(de, sens, dpi);
            _tour.Text = cm > 0 ? "Un tour complet : " + cm.ToString("0.0", Langue.Culture) + " cm de souris" : "Entre une sensibilité et un DPI.";
            for (int i = 0; i < _valeurs.Count; i++)
            {
                Sensibilite.Jeu vers = Sensibilite.Jeux[i];
                double v = Sensibilite.DepuisCm(vers, cm, dpiVers);
                _valeurs[i].Text = v > 0 ? v.ToString("F" + vers.Decimales, Langue.Culture) + (vers.Nom == "Fortnite" ? " %" : "") : "—";
            }
            double a = Sensibilite.AutreJeu(Sensibilite.Lit(_autreSens.Text), Sensibilite.Lit(_autreCm.Text), cm, dpi, dpiVers);
            _autreValeur.Text = a > 0 ? "Mets-la sur " + a.ToString("0.###", Langue.Culture) : "";
        }

        private void Enregistre()
        {
            double sens = Sensibilite.Lit(_sens.Text), dpi = Sensibilite.Lit(_dpi.Text);
            if (sens <= 0 || dpi <= 0) return;   // saisie incomplète : la dernière valeur valable reste
            try
            {
                EcritureSure.Texte(Fichier, Sensibilite.Jeux[_jeu.SelectedIndex].Nom + "|"
                    + sens.ToString(CultureInfo.InvariantCulture) + "|" + dpi.ToString(CultureInfo.InvariantCulture));
            }
            catch (Exception ex) { if (_log != null) _log("Sensibilité non enregistrée : " + ex.Message, 2); }
        }

        /// <summary>Dernière sensibilité saisie ; Counter-Strike 2 à 1 et 800 DPI au premier usage.</summary>
        public static void Charge(out Sensibilite.Jeu jeu, out double sens, out double dpi)
        {
            jeu = Sensibilite.Jeux[0]; sens = 1; dpi = 800;
            try
            {
                if (!File.Exists(Fichier)) return;
                string[] p = File.ReadAllText(Fichier).Split('|');
                if (p.Length != 3) return;
                Sensibilite.Jeu j = Sensibilite.Trouve(p[0]);
                double s = Sensibilite.Lit(p[1]), d = Sensibilite.Lit(p[2]);
                if (j != null && s > 0 && d > 0) { jeu = j; sens = s; dpi = d; }
            }
            catch { }   // fichier illisible : on repart des valeurs de départ
        }
    }
}
