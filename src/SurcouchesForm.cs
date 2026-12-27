using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BTOptimizer
{
    /// <summary>Surcouches qui s'affichent par-dessus les jeux : état, et interrupteur là où il est réversible.</summary>
    internal sealed class SurcouchesForm : Form
    {
        private const string IdXbox = "gamedvr_off";

        private readonly Action<string, int> _log;
        private readonly Label _steam, _xbox, _discord, _nvidia;
        private readonly Button _bSteam, _bXbox;
        private bool _steamCoupe, _xboxCoupe;

        public SurcouchesForm(Action<string, int> log)
        {
            _log = log ?? delegate { };
            Text = "ONYX — Surcouches de jeu";
            ClientSize = new Size(640, 470);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            Font = new Font("Segoe UI", 9f);

            var intro = new Label
            {
                ForeColor = Theme.InkDimColor,
                Text = "Ces logiciels dessinent par-dessus tes jeux. En couper un peut régler un conflit ou un plantage ; ce n'est pas un gain de FPS promis. "
                     + "Tu perds ce qu'il affiche : amis, captures, discussion."
            };
            intro.SetBounds(20, 14, 600, 40);
            Controls.Add(intro);

            _bSteam = new Button { FlatStyle = FlatStyle.Flat, Text = "Couper", Enabled = false };
            _bXbox = new Button { FlatStyle = FlatStyle.Flat, Text = "Couper", Enabled = false };
            _steam = Ligne(66, "Steam", _bSteam);
            _xbox = Ligne(156, "Enregistrement Xbox (Game Bar)", _bXbox);
            _discord = Ligne(246, "Discord", null);
            _nvidia = Ligne(326, "NVIDIA", null);
            _bSteam.Click += (s, e) => Fait(BasculeSteam);
            _bXbox.Click += (s, e) => Fait(BasculeXbox);

            var fermer = new Button { Text = "Fermer", FlatStyle = FlatStyle.Flat, DialogResult = DialogResult.Cancel };
            fermer.SetBounds(510, 416, 110, 38);
            Controls.Add(fermer);
            CancelButton = fermer;
            Theme.Apply(this);
            Shown += (s, e) => Relit();
        }

        private Label Ligne(int y, string nom, Button b)
        {
            var t = new Label { Text = nom, Font = new Font("Segoe UI Semibold", 11f) };
            t.SetBounds(20, y, 440, 24);
            var d = new Label { Text = "Lecture…" };
            d.SetBounds(20, y + 26, b == null ? 600 : 460, 52);
            Controls.Add(t); Controls.Add(d);
            if (b != null) { b.SetBounds(500, y + 10, 120, 38); Controls.Add(b); }
            return d;
        }

        private void Relit()
        {
            Task.Run(() =>
            {
                string steam = Surcouches.EtatSteam();
                Tweak x = Catalog.All().Find(t => t.Id == IdXbox);
                bool? xbox = null;
                try { if (x != null) xbox = x.Check(); }
                catch (Exception ex) { JournalTechnique.Echec("Surcouches/Xbox", ex); }
                bool discord = Surcouches.Tourne("Discord"), nvidia = Surcouches.Tourne("NVIDIA Overlay") || Surcouches.Tourne("nvsphelper64");
                // Le pilote AMD s'appuie sur la Game Bar pour garder le jeu sur les cœurs qui ont le grand cache.
                bool x3d = Catalog.PlanEquilibreConseille;
                try { BeginInvoke((Action)(() => Montre(steam, xbox, discord, nvidia, x3d))); }
                catch (InvalidOperationException) { }   // fenêtre fermée pendant la lecture
            });
        }

        private void Montre(string steam, bool? xbox, bool discord, bool nvidia, bool x3d)
        {
            UseWaitCursor = false;
            _steamCoupe = steam == "0";
            _steam.Text = steam == null ? "Steam ou son compte n'a pas été trouvé sur ce PC."
                : _steamCoupe ? "Coupée pour tous tes jeux Steam." : "Active. Quitte Steam avant de la couper.";
            _bSteam.Text = _steamCoupe ? "Rétablir" : "Couper";
            // Coupée par le joueur dans Steam, et non par ONYX : il n'y a pas d'état d'origine à remettre.
            _bSteam.Enabled = steam != null && (!_steamCoupe || Surcouches.SteamModifie);

            _xboxCoupe = xbox == true;
            _xbox.Text = x3d ? (_xboxCoupe ? "Coupé, alors que ton processeur s'en sert pour choisir les bons cœurs. « Rétablir » le remet."
                                 : "Actif. Ton processeur s'en sert pour choisir les bons cœurs : à laisser ainsi.")
                : xbox == null ? "État illisible sur ce Windows." : _xboxCoupe ? "Coupé." : "Actif : captures et clips avec Windows + G.";
            _bXbox.Text = _xboxCoupe ? "Rétablir" : "Couper";
            _bXbox.Enabled = _xboxCoupe || (xbox != null && !x3d);

            _discord.Text = (discord ? "Discord est ouvert. " : "Discord n'est pas ouvert. ") + "Pour couper sa surcouche : Paramètres utilisateur, Overlay de jeu.";
            _nvidia.Text = (nvidia ? "La surcouche NVIDIA est active. " : "La surcouche NVIDIA n'est pas lancée. ") + "Elle se coupe dans NVIDIA App : Paramètres, Superposition NVIDIA.";
        }

        private void Fait(Func<string> geste)
        {
            _bSteam.Enabled = _bXbox.Enabled = false;
            UseWaitCursor = true;
            Task.Run(() =>
            {
                string message;
                try { message = geste(); }
                catch (Exception ex) { message = ex.Message; }
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        if (message != null) MessageBox.Show(this, message, "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        Relit();
                    }));
                }
                catch (InvalidOperationException) { }   // fenêtre fermée : le geste est fait, le journal le garde
            });
        }

        private string BasculeSteam()
        {
            if (_steamCoupe) return Surcouches.RetablitSteam(_log);
            string erreur = Surcouches.CoupeSteam();
            if (erreur == null) _log("Overlay Steam coupé (réversible).", 1);
            return erreur;
        }

        private string BasculeXbox()
        {
            Tweak t = Catalog.All().Find(x => x.Id == IdXbox);
            if (t == null) return "Réglage introuvable.";
            bool apply = !_xboxCoupe;
            EngineResult r = Engine.Run(new List<Tweak> { t }, apply, true, false, _log);
            return r.Bilan(apply) + r.Details();
        }
    }
}
