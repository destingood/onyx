using System;
using System.Drawing;
using System.Windows.Forms;

namespace BTOptimizer
{
    /// <summary>Conditions d'utilisation + avertissement, à accepter au premier lancement (protection juridique).</summary>
    internal class LicenseForm : Form
    {
        public const int Version = 2;   // bump → l'utilisateur re-accepte (ajout clause IA & internet)

        private static readonly Color Header = Color.FromArgb(28, 30, 38);

        private const string Eula =
"CONDITIONS D'UTILISATION ET AVERTISSEMENT\r\n" +
"\r\n" +
"ONYX (« le logiciel ») modifie des paramètres système de Windows : registre, " +
"plan d'alimentation, services, réglages réseau, DNS et pilote graphique.\r\n" +
"\r\n" +
"1. RISQUES. Certaines options réduisent volontairement des protections de sécurité " +
"(mitigations Spectre/Meltdown, Intégrité de la mémoire / VBS) ou modifient le comportement " +
"matériel (power limit et fréquences du GPU). Elles ne sont ni cochées par défaut ni incluses " +
"dans les presets automatiques, et doivent être activées en connaissance de cause.\r\n" +
"\r\n" +
"2. RÉVERSIBILITÉ. Chaque modification est réversible et une sauvegarde du registre (.reg) " +
"ainsi qu'un point de restauration système peuvent être créés avant application. Il vous " +
"appartient de les créer et de les conserver.\r\n" +
"\r\n" +
"3. AUCUNE GARANTIE. Le logiciel est fourni « en l'état », sans garantie d'aucune sorte. " +
"Vous l'utilisez à vos seuls risques. L'éditeur ne peut être tenu responsable d'une perte " +
"de données, d'une instabilité, d'une baisse de performances, d'une perte de garantie " +
"matérielle ou de tout dommage direct ou indirect.\r\n" +
"\r\n" +
"4. ASSISTANT ET INTERNET (OPTIONNELS). Les mesures et réparations du logiciel fonctionnent " +
"hors-ligne. En OPTION, l'assistant « Copilote » peut : effectuer des RECHERCHES WEB et lire des " +
"pages en ligne ; conserver une mémoire et une base de connaissances dans des fichiers locaux sur " +
"votre PC. Lorsque la recherche web est activée, votre requête est transmise à un moteur de " +
"recherche tiers (DuckDuckGo) : ne saisissez pas d'informations sensibles. Ces fonctions sont " +
"désactivables à tout moment (« coupe internet ») et les données locales sont " +
"effaçables (« oublie ce que tu sais »). Les réponses de l'assistant ou du web peuvent être inexactes ; " +
"l'éditeur n'en garantit pas l'exactitude et n'en est pas responsable. " +
"Les pages « Bons plans » et « Actus », quand vous les ouvrez ou quand vous suivez un jeu, " +
"interrogent les services publics de Steam, de l'Epic Games Store, de GamerPower et les flux des " +
"sites d'actualité affichés. Ces services reçoivent votre adresse IP et le nom du logiciel ; le " +
"texte tapé dans la recherche de jeux est envoyé à Steam. Rien d'autre n'est transmis.\r\n" +
"\r\n" +
"5. MARQUES. Le logiciel n'est ni affilié ni approuvé par Microsoft, NVIDIA, AMD, Intel " +
"ou DuckDuckGo. Toutes les marques citées appartiennent à leurs propriétaires respectifs.\r\n" +
"\r\n" +
"6. USAGE. Vous êtes responsable de la conformité de l'usage sur les machines que vous " +
"administrez. N'appliquez ces réglages que sur du matériel dont vous êtes propriétaire ou " +
"pour lequel vous disposez d'une autorisation.\r\n" +
"\r\n" +
"En cliquant « J'accepte », vous reconnaissez avoir lu, compris et accepté ces conditions.";

        public LicenseForm()
        {
            Text = "ONYX — Conditions d'utilisation";
            ClientSize = new Size(620, 480);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            BackColor = Color.FromArgb(245, 246, 248);
            Font = new Font("Segoe UI", 9f);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            var banner = new Panel { Dock = DockStyle.Top, Height = 54, BackColor = Header };
            banner.Controls.Add(new Label
            {
                Text = "  Avant de commencer", Dock = DockStyle.Fill, ForeColor = Color.White,
                Font = new Font("Segoe UI Semibold", 14f), TextAlign = ContentAlignment.MiddleLeft
            });
            // Première fenêtre vue : la langue s'y change aussi, dans les deux langues.
            var langue = new Button
            {
                Text = LangueMachine.Actuelle == "en" ? "Français" : "English", Dock = DockStyle.Right, Width = 110, FlatStyle = FlatStyle.Flat,
                BackColor = Header, ForeColor = Color.White, DialogResult = DialogResult.Retry
            };
            langue.FlatAppearance.BorderSize = 0;
            banner.Controls.Add(langue);
            Controls.Add(banner);

            var txt = new TextBox
            {
                Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
                Dock = DockStyle.Fill, BackColor = Color.White, Text = Eula,
                Font = new Font("Segoe UI", 9f), BorderStyle = BorderStyle.None
            };
            var pad = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 10, 16, 10), BackColor = Color.FromArgb(245, 246, 248) };
            pad.Controls.Add(txt);
            Controls.Add(pad);

            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 56, Padding = new Padding(16, 10, 16, 10) };
            var accept = new Button
            {
                Text = "J'accepte", Width = 160, Dock = DockStyle.Right,
                FlatStyle = FlatStyle.Flat, BackColor = Theme.AccentColor, ForeColor = Color.White,
                Font = new Font("Segoe UI Semibold", 10f), DialogResult = DialogResult.OK
            };
            var decline = new Button
            {
                Text = "Refuser et quitter", Width = 160, Dock = DockStyle.Right,
                FlatStyle = FlatStyle.Flat, BackColor = Color.White, DialogResult = DialogResult.Cancel
            };
            decline.FlatAppearance.BorderColor = Color.FromArgb(200, 204, 210);
            accept.FlatAppearance.BorderSize = 0;
            var spacer = new Label { Width = 8, Dock = DockStyle.Right };
            bottom.Controls.Add(accept);
            bottom.Controls.Add(spacer);
            bottom.Controls.Add(decline);
            Controls.Add(bottom);

            AcceptButton = accept;
            CancelButton = decline;

            // Ordre d'empilement : banner (haut), bottom (bas), pad (remplit).
            Controls.SetChildIndex(banner, 0);
            Theme.Apply(this);
        }

        /// <summary>Retourne true si les conditions sont acceptées (affiche le dialogue si nécessaire).</summary>
        public static bool EnsureAccepted()
        {
            if (Sys.EulaAcceptedVersion() >= Version) return true;
            for (;;)
                using (var f = new LicenseForm())
                {
                    DialogResult r = f.ShowDialog();
                    if (r == DialogResult.OK) { Sys.SetEulaAccepted(Version); return true; }
                    if (r != DialogResult.Retry) return false;
                    string autre = LangueMachine.Actuelle == "en" ? "fr" : "en";
                    try { LangueMachine.Choisit(autre); } catch { }   // non enregistrée : elle vaut au moins pour cette fois
                    LangueMachine.Demarre(autre);
                }
        }
    }
}
