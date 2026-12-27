using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BTOptimizer
{
    /// <summary>Restes d'applications désinstallées depuis ONYX. Rien n'est coché d'avance : le joueur choisit.</summary>
    internal sealed class RestesForm : Form
    {
        private readonly Action<string, int> _log;
        private readonly ComboBox _apps = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly CheckedListBox _liste = new CheckedListBox { CheckOnClick = true, IntegralHeight = false, HorizontalScrollbar = true };
        private readonly Label _etat = new Label();
        private readonly Button _retirer;
        private List<RestesApp.App> _parties = new List<RestesApp.App>();

        public RestesForm(Action<string, int> log)
        {
            _log = log;
            Text = "ONYX — Restes d'applications";
            ClientSize = new Size(720, 480);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            Font = new Font("Segoe UI", 9f);

            var intro = new Label
            {
                ForeColor = Theme.InkDimColor,
                Text = "Ce que les applications désinstallées depuis ONYX ont laissé. Ces dossiers peuvent contenir tes sauvegardes de jeu ou tes réglages : "
                     + "coche seulement ce dont tu n'as plus besoin."
            };
            intro.SetBounds(20, 14, 680, 40);
            _apps.SetBounds(20, 62, 680, 26);
            _apps.AccessibleName = "Application";
            _liste.SetBounds(20, 100, 680, 264);
            _liste.AccessibleName = "Restes trouvés";
            _etat.SetBounds(20, 374, 680, 40);
            _retirer = new Button { Text = "Retirer la sélection", FlatStyle = FlatStyle.Flat, Enabled = false };
            _retirer.SetBounds(20, 426, 180, 38);
            var fermer = new Button { Text = "Fermer", FlatStyle = FlatStyle.Flat, DialogResult = DialogResult.Cancel };
            fermer.SetBounds(590, 426, 110, 38);
            Controls.AddRange(new Control[] { intro, _apps, _liste, _etat, _retirer, fermer });
            CancelButton = fermer;

            _apps.SelectedIndexChanged += (s, e) => Cherche(null);
            _retirer.Click += (s, e) => Retire();
            // ItemCheck passe avant le changement : le compte se lit au tour suivant.
            _liste.ItemCheck += (s, e) => { if (IsHandleCreated) BeginInvoke((Action)(() => _retirer.Enabled = _liste.CheckedItems.Count > 0)); };
            Theme.Apply(this);
            Shown += (s, e) => Charge();
        }

        private void Charge()
        {
            _etat.Text = "Lecture des applications…";
            Task.Run(() =>
            {
                List<RestesApp.App> l;
                try { l = RestesApp.Parties(); }
                catch (Exception ex) { JournalTechnique.Echec("Restes/liste", ex); l = new List<RestesApp.App>(); }
                Affiche(() =>
                {
                    _parties = l;
                    _apps.Items.Clear();
                    foreach (RestesApp.App a in l) _apps.Items.Add(a.Nom);
                    _apps.Enabled = l.Count > 0;
                    if (l.Count > 0) _apps.SelectedIndex = 0;
                    else _etat.Text = "Aucune application désinstallée depuis ONYX. Passe par « Désinstaller… », puis reviens ici une fois le désinstalleur terminé.";
                });
            });
        }

        private void Cherche(string suite)
        {
            if (_apps.SelectedIndex < 0) return;
            RestesApp.App a = _parties[_apps.SelectedIndex];
            _liste.Items.Clear();
            _retirer.Enabled = false;
            _etat.Text = "Recherche…";
            Task.Run(() =>
            {
                List<string> l = null;
                string erreur = null;
                try { l = RestesApp.Cherche(a); }
                catch (Exception ex) { erreur = ex.Message; }
                Affiche(() =>
                {
                    if (_apps.SelectedIndex < 0 || _parties[_apps.SelectedIndex] != a) return;   // autre application choisie entre-temps
                    if (l != null) foreach (string c in l) _liste.Items.Add(c);
                    _etat.Text = (suite == null ? "" : suite + " ") + (erreur != null ? "Recherche impossible : " + erreur
                        : l.Count == 0 ? "Aucun reste sûr à proposer pour cette application." : "Restes trouvés : " + l.Count + ".");
                });
            });
        }

        private void Retire()
        {
            RestesApp.App a = _parties[_apps.SelectedIndex];
            List<string> choisis = _liste.CheckedItems.Cast<string>().ToList();
            if (choisis.Count == 0) return;
            if (MessageBox.Show(this, "Retirer ces restes de « " + a.Nom + " » ?\n\n" + string.Join("\n", choisis)
                    + "\n\nLes dossiers vont à la Corbeille. Les clés de registre sont d'abord sauvegardées dans un fichier .reg.",
                    "ONYX", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
            _retirer.Enabled = _apps.Enabled = _liste.Enabled = false;
            _etat.Text = "Retrait en cours…";
            IntPtr fenetre = Handle;
            Task.Run(() =>
            {
                string sauvegarde = null;
                List<string> echecs;
                try { echecs = RestesApp.Retire(a, choisis, fenetre, _log, out sauvegarde); }
                catch (Exception ex) { echecs = new List<string> { ex.Message }; }
                Affiche(() =>
                {
                    _apps.Enabled = _liste.Enabled = true;
                    if (echecs.Count > 0)
                        MessageBox.Show(this, "Ces éléments sont restés en place :\n\n" + string.Join("\n", echecs), "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    Cherche(sauvegarde == null ? null : "Sauvegarde du registre : " + sauvegarde + ".");
                });
            });
        }

        private void Affiche(Action a)
        {
            try { BeginInvoke(a); }
            catch (InvalidOperationException) { }   // fenêtre fermée entre-temps : plus rien à afficher
        }
    }
}
