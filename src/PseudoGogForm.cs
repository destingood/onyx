using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace BTOptimizer
{
    /// <summary>
    /// Pseudo GOG demandé à l'utilisateur, partagé par la liste de souhaits (Bons plans) et la
    /// bibliothèque (page Jeux). Gardé sur ce PC seulement ; seul ce pseudo part, vers gog.com.
    /// </summary>
    internal static class PseudoGogForm
    {
        private const string Fichier = "bt-gog-pseudo.txt";

        public static string Lu()
        {
            try { string f = AppPaths.File(Fichier); return File.Exists(f) ? File.ReadAllText(f).Trim() : ""; } catch { return ""; }
        }

        public static void Garde(string pseudo)
        {
            try { File.WriteAllText(AppPaths.File(Fichier), pseudo ?? "", new System.Text.UTF8Encoding(false)); } catch { }
        }

        /// <summary>Texte tapé (pseudo ou adresse de profil), ou null si annulé.</summary>
        public static string Demande(IWin32Window owner, string titre, string consigne, string bouton)
        {
            using (var f = new Form
            {
                Text = titre, ClientSize = new Size(460, 168), FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
                BackColor = FpsUi.BgMain, ForeColor = FpsUi.Ink, Font = FpsUi.Body,
            })
            {
                f.Controls.Add(new Label { Text = consigne, Location = new Point(16, 14), Size = new Size(428, 42), ForeColor = FpsUi.Dim });
                var tb = new TextBox { Text = Lu(), Location = new Point(16, 64), Width = 428 };
                var ok = OnyxDesign.AccentButton(bouton);
                ok.SetBounds(460 - 16 - 110 - 10 - 120, 116, 120, 34); ok.DialogResult = DialogResult.OK;
                var ca = OnyxDesign.Button("Annuler");
                ca.SetBounds(460 - 16 - 110, 116, 110, 34); ca.DialogResult = DialogResult.Cancel;
                f.Controls.Add(tb); f.Controls.Add(ok); f.Controls.Add(ca);
                f.AcceptButton = ok; f.CancelButton = ca;
                try { Theme.Apply(f); } catch { }
                return f.ShowDialog(owner) == DialogResult.OK ? tb.Text : null;
            }
        }
    }
}
