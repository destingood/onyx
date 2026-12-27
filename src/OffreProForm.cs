using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BTOptimizer
{
    /// <summary>
    /// ONYX Pro : ce qui est gratuit, ce qui est payant, les prix, et la clé. Ouverte par une fonction réservée
    /// (elle la nomme) ou par « Mon compte ». Aucune connexion tant que l'utilisateur ne clique pas.
    /// </summary>
    internal class OffreProForm : Form
    {
        private static readonly string[] Gratuit =
        {
            "Préréglage Recommandé en un clic", "Tous les diagnostics et toutes les mesures",
            "Chaque réglage, un par un", "Sauvegarde et « Rétablir », toujours gratuits"
        };
        private static readonly string[] Pro =
        {
            "Préréglages eSport et Benchmark", "Optimisation prouvée : ce qui dégrade est annulé",
            "Profil par jeu et mode jeu automatiques", "Mode Compétition et overclocking",
            "Réglages remis après une mise à jour de Windows"
        };

        private readonly FonctionPro? _demandee;
        private readonly TextBox _cle;
        private readonly Button _an, _vie, _active, _retire, _espace, _ferme;
        private readonly Label _etat, _message;
        private bool _occupe;

        public OffreProForm(FonctionPro? demandee = null)
        {
            _demandee = demandee;
            Text = "ONYX Pro";
            ClientSize = new Size(760, 566);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            BackColor = FpsUi.BgMain; ForeColor = FpsUi.Ink; Font = FpsUi.Body;
            DoubleBuffered = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }   // sans icône, la fenêtre reste utilisable

            _an = OnyxDesign.AccentButton("1 an · " + OffrePro.PrixAn); _an.SetBounds(400, 312, 150, 40);
            _an.Click += (s, e) => Ouvre(OffreProMachine.Vente.YearlyUrl);
            _vie = OnyxDesign.PrimaryButton("À vie · " + OffrePro.PrixVie); _vie.SetBounds(562, 312, 150, 40);
            _vie.Click += (s, e) => Ouvre(OffreProMachine.Vente.LifetimeUrl);

            _etat = FpsUi.Text("", FpsUi.H3, FpsUi.Ink); _etat.AutoSize = false; _etat.SetBounds(34, 388, 692, 40);
            _cle = new TextBox
            {
                BackColor = FpsUi.Card, ForeColor = FpsUi.Ink, BorderStyle = BorderStyle.FixedSingle, Font = FpsUi.H3,
                PlaceholderText = "Colle ici la clé reçue par e-mail", MaxLength = 300, AccessibleName = "Clé ONYX Pro"
            };
            _cle.SetBounds(34, 432, 516, 30);
            _active = OnyxDesign.AccentButton("Activer la clé"); _active.SetBounds(562, 430, 164, 32);
            _active.Click += async (s, e) => await Active();
            _message = FpsUi.Text("", FpsUi.Small, FpsUi.Warn); _message.AutoSize = false; _message.SetBounds(34, 468, 692, 34);

            _retire = OnyxDesign.Button("Libérer ce PC"); _retire.SetBounds(34, 520, 120, 30);
            _retire.Click += async (s, e) => await Retire();
            _espace = OnyxDesign.Button("Gérer mes PC"); _espace.SetBounds(164, 520, 120, 30);
            _espace.Click += (s, e) => Ouvre(OffreProMachine.Vente.PortalUrl);
            _ferme = OnyxDesign.Button("Fermer"); _ferme.SetBounds(626, 520, 100, 30);
            _ferme.Click += (s, e) => Close();
            CancelButton = _ferme;

            Controls.AddRange(new Control[] { _an, _vie, _etat, _cle, _active, _message, _retire, _espace, _ferme });
            HandleCreated += (s, e) => Dwm.Darken(this);
            Rafraichit();
        }

        private void Rafraichit()
        {
            OffrePro.Licence l = OffreProMachine.Licence;
            OffrePro.Statut s = OffreProMachine.Statut;
            bool active = s == OffrePro.Statut.Active, aCle = l != null && !string.IsNullOrEmpty(l.Cle);
            _etat.Text = s == OffrePro.Statut.Gratuit ? "Tu as déjà une clé ?" : OffrePro.Phrase(s, l) + (aCle ? "  Clé " + OffrePro.Masque(l.Cle) : "");
            _etat.ForeColor = active ? FpsUi.Ok : s == OffrePro.Statut.Gratuit ? FpsUi.Ink : FpsUi.Warn;
            _cle.Visible = _active.Visible = !active;
            _retire.Visible = aCle;
            _espace.Visible = OffreProMachine.EnVente && OffrePro.LienVendeur(OffreProMachine.Vente.PortalUrl);
            _an.Enabled = _vie.Enabled = _active.Enabled = _cle.Enabled = OffreProMachine.EnVente && !_occupe;
            _an.Visible = _vie.Visible = !active;
            _retire.Enabled = !_occupe;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            OnyxDesign.Heading(g, "ONYX Pro", _demandee.HasValue ? OffrePro.Nom(_demandee.Value) + " fait partie d'ONYX Pro."
                : "Les automatisations et les préréglages poussés, pour jouer sans y penser.", ClientSize.Width);
            Carte(g, new Rectangle(34, 98, 340, 274), "Gratuit", "0 €, pour toujours", Gratuit, false);
            Carte(g, new Rectangle(386, 98, 340, 274), "ONYX Pro", "Tout le gratuit, et en plus :", Pro, true);
            if (_an.Visible) OnyxDesign.Text(g, "Paiement unique, sans renouvellement automatique.", FpsUi.Tiny, FpsUi.Dim, new Rectangle(400, 354, 312, 16));
            OnyxDesign.Text(g, "ONYX contacte le vendeur (Polar) seulement pour ta clé. Il reçoit la clé, une date et ton adresse IP, rien d'autre.",
                FpsUi.Tiny, FpsUi.Dim, new Rectangle(34, 502, 692, 16));
        }

        private static void Carte(Graphics g, Rectangle r, string titre, string sous, string[] lignes, bool pro)
        {
            OnyxDesign.PaintCard(g, r, pro ? FpsUi.BlendGold(FpsUi.Card, .06f) : FpsUi.Card, pro ? FpsUi.GoldDim : FpsUi.Border, 12f);
            OnyxDesign.Text(g, titre, FpsUi.H2, pro ? FpsUi.Gold : FpsUi.Ink, new Rectangle(r.X + 16, r.Y + 14, r.Width - 32, 24));
            OnyxDesign.Text(g, sous, FpsUi.Small, FpsUi.Dim, new Rectangle(r.X + 16, r.Y + 40, r.Width - 32, 20));
            for (int i = 0; i < lignes.Length; i++)
            {
                int y = r.Y + 70 + i * 27;
                OnyxDesign.Text(g, "✓", FpsUi.H3, pro ? FpsUi.Gold : FpsUi.Ok, new Rectangle(r.X + 16, y, 18, 22));
                OnyxDesign.Text(g, lignes[i], FpsUi.Small, FpsUi.Ink, new Rectangle(r.X + 38, y + 2, r.Width - 50, 20));
            }
        }

        private void Ouvre(string url)
        {
            if (!OffrePro.LienVendeur(url)) return;
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception ex) { Dit("Impossible d'ouvrir le navigateur : " + ex.Message, false); }
        }

        private void Dit(string m, bool bien) { _message.ForeColor = bien ? FpsUi.Ok : FpsUi.Warn; _message.Text = m; }

        private async Task Active()
        {
            if (_occupe) return;
            string m = await Occupe("Vérification de la clé…", () => OffreProMachine.Active(_cle.Text));
            if (IsDisposed) return;
            bool ok = OffreProMachine.Statut == OffrePro.Statut.Active;
            if (ok) _cle.Clear();
            Dit(m, ok);
        }

        private async Task Retire()
        {
            if (_occupe || MessageBox.Show(this, "Retirer la clé de ce PC ? Tu pourras l'activer sur un autre. Les réglages en place ne changent pas.",
                    "ONYX Pro", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            string m = await Occupe("Libération de ce PC…", OffreProMachine.Retire);
            if (!IsDisposed) Dit(m ?? "Ce PC est libéré : ta clé peut servir ailleurs.", m == null);
        }

        private async Task<string> Occupe(string attente, Func<Task<string>> geste)
        {
            _occupe = true; Dit(attente, true); Rafraichit();
            string m;
            try { m = await geste(); }
            catch (Exception ex) { JournalTechnique.Echec("OffreProForm", ex); m = "Erreur : " + ex.Message; }
            _occupe = false;
            if (!IsDisposed) Rafraichit();
            return m;
        }
    }
}
