using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace BTOptimizer
{
    /// <summary>
    /// Entraînement à la visée : ce que la page ne peut pas faire seule. Le jeu, les scores et l'historique vivent dans la page ;
    /// ONYX note la séance (série, défis, Mon année), enregistre un fichier là où le joueur le demande, et donne tout l'écran à l'arène.
    /// </summary>
    internal partial class DashboardForm
    {
        private bool _pleinWeb;
        private FormBorderStyle _pleinBord;
        private FormWindowState _pleinEtat;
        private Rectangle _pleinBornes;

        private static object NoteViseeWeb(string partie)
        {
            string ligne = Visee.LigneArene(partie, DateTime.Now);
            if (ligne == null) return null;
            File.AppendAllText(AppPaths.File("bt-visee.txt"), ligne + Environment.NewLine);
            ProgressionMachine.Compte();
            return null;
        }

        private void ExporteViseeWeb(InterfaceWeb.Demande d)
        {
            bool fait = false;
            try
            {
                using (var f = new SaveFileDialog { Title = Langue.T("Enregistrer le fichier"), Filter = Langue.Filtre("Fichier ONYX|*.json"), FileName = d.Nom, OverwritePrompt = true })
                {
                    if (f.ShowDialog(this) == DialogResult.OK) { EcritureSure.Texte(f.FileName, d.Texte); fait = true; }
                }
            }
            catch (Exception ex)
            {
                JournalTechnique.Echec("Interface web", ex);
                RefuseWeb(d.Id, "Le fichier n'a pas pu être enregistré.");
                return;
            }
            Repond(d.Id, InterfaceWeb.Objet("fait", fait));
        }

        /// <summary>La page demande ou rend tout l'écran. Seule la fenêtre d'ONYX change, puis elle retrouve sa place exacte.</summary>
        private void PleinEcranWeb(bool plein)
        {
            if (plein == _pleinWeb || _console) return;
            SuspendLayout();
            if (plein)
            {
                _pleinBord = FormBorderStyle; _pleinEtat = WindowState;
                _pleinBornes = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                _pleinWeb = true;
                Padding = Padding.Empty;
                if (WindowState != FormWindowState.Normal) WindowState = FormWindowState.Normal;
                FormBorderStyle = FormBorderStyle.None;
                Bounds = Screen.FromControl(this).Bounds;
            }
            else
            {
                FormBorderStyle = _pleinBord;
                Bounds = _pleinBornes;
                if (_pleinEtat == FormWindowState.Maximized) WindowState = FormWindowState.Maximized;
                _pleinWeb = false;
                RecadreFenetre();
                WebRedimensionne();
            }
            ResumeLayout(true);
        }
    }
}
