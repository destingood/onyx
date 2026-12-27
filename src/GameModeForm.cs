using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BTOptimizer
{
    /// <summary>
    /// Réglages du Mode Jeu (game_mode config / exclusions du concurrent) : choisir quels services
    /// de fond le Mode Jeu suspend pendant une partie. Décocher un service = le laisser tourner.
    /// </summary>
    internal class GameModeForm : Form
    {
        private readonly Action<string, int> _log;
        private static readonly Color Accent = Theme.AccentColor;
        private CheckedListBox _list;
        private CheckBox _fps, _winKey, _raccourcis, _equilibrage, _nvidia, _lanceur;
        private string[] _svcs;

        public GameModeForm(Action<string, int> log)
        {
            _log = log;
            _svcs = new List<string>(GameBoost.SuspendableServices).ToArray();
            Build();
            Theme.Apply(this);
            Populate();
        }

        private void Build()
        {
            Text = "ONYX — Réglages Mode Jeu";
            ClientSize = new Size(560, 640);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            Font = new Font("Segoe UI", 9f);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            var banner = new Panel { Dock = DockStyle.Top, Height = 50, BackColor = Color.FromArgb(12, 14, 13) };
            banner.Controls.Add(new Label
            {
                Text = "  Mode Jeu — que suspendre pendant une partie ?",
                Dock = DockStyle.Fill, ForeColor = Color.White,
                Font = new Font("Segoe UI Semibold", 12.5f), TextAlign = ContentAlignment.MiddleLeft
            });
            Controls.Add(banner);

            Controls.Add(new Label
            {
                Text = "Le Mode Jeu (Ctrl+Alt+G) libère la RAM si elle manque, force le timer 1 ms, suspend TEMPORAIREMENT ces "
                     + "services de fond (relancés à la désactivation) et passe en mode Efficacité les familles d'applications cochées "
                     + "(rien n'est fermé, la priorité d'origine est rendue à la sortie). Décoche ce que tu "
                     + "veux GARDER. Ton choix est mémorisé.",
                Location = new Point(18, 60), Size = new Size(524, 82), ForeColor = Color.FromArgb(60, 64, 72)
            });

            _list = new CheckedListBox
            {
                Location = new Point(18, 148), Size = new Size(524, 214),
                CheckOnClick = true, BorderStyle = BorderStyle.FixedSingle, IntegralHeight = false
            };
            Controls.Add(_list);

            var save = MakeBtn("Enregistrer", 18, 374, 160, 38, true);
            save.Click += (s, e) => Save();
            // La liste ci-dessus est ÉCRITE EN DUR : elle ne connaît que Windows. Les services qui
            // tournent vraiment pendant une partie sont ceux des suites constructeur et des
            // logiciels installés ici, et eux ne se devinent pas. Ce bouton va les chercher.
            var detect = MakeBtn("Détecter les services tiers", 190, 374, 250, 38, false);
            detect.Click += (s, e) => Detecte();
            Controls.Add(detect);
            // Bilan de partie : durée et FPS mesurés, en notification à la fermeture du jeu.
            _fps = new CheckBox
            {
                Text = "Mesurer chaque partie : FPS, charge et températures (bilan à la fermeture du jeu)",
                Location = new Point(18, 420), Size = new Size(524, 24), Checked = JournalJeu.MesureFps
            };
            Controls.Add(_fps);
            // Clavier pendant la partie (ClavierJeu) : rendu à la sortie du Mode Jeu.
            ClavierJeu.Options clavier = ClavierJeu.Reglages;
            _winKey = new CheckBox
            {
                Text = "Bloquer la touche Windows quand le jeu est devant (Win+G et Win+Maj+S aussi)",
                Location = new Point(18, 448), Size = new Size(524, 24), Checked = clavier.ToucheWindows
            };
            _raccourcis = new CheckBox
            {
                Text = "Couper les raccourcis Maj (touches rémanentes, touches filtres) pendant la partie",
                Location = new Point(18, 476), Size = new Size(524, 24), Checked = clavier.Raccourcis
            };
            Controls.Add(_winKey); Controls.Add(_raccourcis);
            // Options du Mode Jeu actives d'elles-mêmes : elles doivent pouvoir se couper d'ici.
            _equilibrage = new CheckBox
            {
                Text = "Équilibrer le fond : un programme qui consomme passe un cran sous la normale",
                Location = new Point(18, 504), Size = new Size(524, 24), Checked = GameBoost.EquilibrageDynamique
            };
            _nvidia = new CheckBox
            {
                Text = "Profil NVIDIA du jeu : mode faible latence (décocher rend les réglages d'origine)",
                Location = new Point(18, 532), Size = new Size(524, 24), Checked = NvProfilMachine.Actif
            };
            _lanceur = new CheckBox
            {
                Text = "Lanceur un cran au-dessus (Steam, Epic, EA…) : overlay plus réactif, pas plus de FPS",
                Location = new Point(18, 560), Size = new Size(524, 24), Checked = GameBoost.LanceurPrioritaire
            };
            Controls.Add(_equilibrage); Controls.Add(_nvidia); Controls.Add(_lanceur);
            var exporte = MakeBtn("Enregistrer la liste dans un fichier…", 18, 594, 256, 32, false);
            exporte.Click += (s, e) => ExporteListe();
            var importe = MakeBtn("Charger une liste…", 286, 594, 154, 32, false);
            importe.Click += (s, e) => ImporteListe();
            Controls.Add(exporte); Controls.Add(importe);
            var close = MakeBtn("Fermer", 452, 374, 90, 38, false);
            close.Click += (s, e) => Close();
            Controls.Add(save); Controls.Add(close);
        }

        private static Button MakeBtn(string text, int x, int y, int w, int h, bool primary)
        {
            var b = new Button
            {
                Text = text, Location = new Point(x, y), Size = new Size(w, h), FlatStyle = FlatStyle.Flat,
                BackColor = primary ? Accent : Color.White, ForeColor = primary ? Color.White : Color.FromArgb(40, 44, 52),
                Font = primary ? new Font("Segoe UI Semibold", 9.5f) : new Font("Segoe UI", 9f)
            };
            b.FlatAppearance.BorderColor = Color.FromArgb(200, 204, 210);
            return b;
        }

        private void Populate()
        {
            var excl = GameBoost.LoadExclusions();
            var exclApps = ApplisDeFond.ExclusionsChargees();
            _list.Items.Clear();
            foreach (string svc in _svcs)
                _list.Items.Add(GameBoost.FriendlyName(svc), !excl.Contains(svc));   // coché = suspendu
            // Les familles d'applications, dans la même liste : un seul écran, une seule règle de
            // lecture (coché = ONYX s'en occupe).
            foreach (ApplisDeFond.Categorie c in ApplisDeFond.Catalogue)
                _list.Items.Add("Appli : " + c.Libelle, !exclApps.Contains(c.Cle));
        }

        /// <summary>
        /// Cherche sur CETTE machine les services tiers suspendables et les ajoute à la liste.
        /// Rien n'est suspendu ici : on ne fait qu'allonger la liste que l'utilisateur arbitre
        /// juste au-dessus, et il peut décocher chaque ajout avant d'enregistrer.
        /// </summary>
        private void Detecte()
        {
            Cursor = Cursors.WaitCursor;
            int neufs;
            try { neufs = GameBoost.Decouvre(); }
            finally { Cursor = Cursors.Default; }

            _svcs = new List<string>(GameBoost.SuspendableServices).ToArray();
            Populate();
            if (_log != null) _log("Mode Jeu : " + neufs + " service(s) tiers détecté(s) sur cette machine.", 0);
            MessageBox.Show(this, neufs == 0
                ? "Aucun service tiers suspendable en plus de ceux déjà listés.\n\nC'est un bon résultat : "
                  + "cette machine ne porte pas de suite constructeur qui tourne en fond."
                : neufs + " service(s) tiers ajouté(s) à la liste.\n\nRelis-les : ils sont cochés, donc "
                  + "suspendus pendant la partie. Décoche ceux que tu veux garder, puis Enregistre.",
                "Mode Jeu", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        /// <summary>Ce qui est décoché à l'écran, donc gardé pendant la partie.</summary>
        private void Exclus(out List<string> services, out List<string> applis)
        {
            services = new List<string>();
            for (int i = 0; i < _svcs.Length; i++)
                if (!_list.GetItemChecked(i)) services.Add(_svcs[i]);
            applis = new List<string>();
            for (int i = 0; i < ApplisDeFond.Catalogue.Length; i++)
                if (!_list.GetItemChecked(_svcs.Length + i)) applis.Add(ApplisDeFond.Catalogue[i].Cle);
        }

        private static string DossierListes()
        {
            string d = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            // Dossier impossible à créer : la boîte de dialogue s'ouvre ailleurs, sans conséquence.
            try { if (!string.IsNullOrEmpty(d)) d = Directory.CreateDirectory(Path.Combine(d, "ONYX")).FullName; } catch { }
            return d ?? "";
        }

        private void ExporteListe()
        {
            using (var d = new SaveFileDialog
            {
                Title = Langue.T("Enregistrer la liste du Mode Jeu"), Filter = Langue.Filtre("Liste ONYX (*.txt)|*.txt"), DefaultExt = "txt", AddExtension = true,
                FileName = "mode-jeu-onyx.txt", InitialDirectory = DossierListes()
            })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    List<string> services, applis;
                    Exclus(out services, out applis);
                    File.WriteAllText(d.FileName, ListeModeJeu.Ecrit(services, applis));
                    if (_log != null) _log("Mode Jeu : liste enregistrée dans " + d.FileName + ".", 0);
                }
                catch (Exception ex) { MessageBox.Show(this, "Enregistrement impossible : " + ex.Message, "Mode Jeu", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        private void ImporteListe()
        {
            using (var d = new OpenFileDialog { Title = Langue.T("Charger une liste du Mode Jeu"), Filter = Langue.Filtre("Liste ONYX (*.txt)|*.txt"), InitialDirectory = DossierListes() })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                ListeModeJeu.Contenu c = null;
                try
                {
                    if (new FileInfo(d.FileName).Length <= 200000)
                    {
                        var cles = new List<string>();
                        foreach (ApplisDeFond.Categorie k in ApplisDeFond.Catalogue) cles.Add(k.Cle);
                        c = ListeModeJeu.Lit(File.ReadAllText(d.FileName), _svcs, cles);
                    }
                }
                catch (Exception ex) { if (_log != null) _log("Mode Jeu : liste illisible (" + ex.Message + ").", 2); }
                if (c == null) { MessageBox.Show(this, ListeModeJeu.Bilan(null), "Mode Jeu", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                if (MessageBox.Show(this, ListeModeJeu.Bilan(c) + "\n\nRemplacer tes réglages actuels par cette liste ?", "Mode Jeu",
                                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                GameBoost.SaveExclusions(c.Services);
                ApplisDeFond.EnregistrerExclusions(c.Applis);
                Populate();
            }
        }

        /// <summary>Rend les réglages NVIDIA d'origine ; le texte des échecs, vide si tout est rendu.</summary>
        private static string RendNvidia()
        {
            var echecs = new List<string>();
            try { NvProfilMachine.Retablit(delegate (string m, int l) { if (l == 2) echecs.Add(m); }); }
            catch (Exception ex) { echecs.Add("Profil NVIDIA : " + ex.Message); }
            return string.Join("\n", echecs);
        }

        private async void Save()
        {
            List<string> excluded, exclApps;
            Exclus(out excluded, out exclApps);
            GameBoost.SaveExclusions(excluded);
            ApplisDeFond.EnregistrerExclusions(exclApps);
            GameBoost.EquilibrageDynamique = _equilibrage.Checked;
            GameBoost.LanceurPrioritaire = _lanceur.Checked;
            NvProfilMachine.Actif = _nvidia.Checked;
            string echecs = "";
            if (!_nvidia.Checked)
            {
                // Hors du fil graphique : le pilote peut mettre du temps à répondre. Fenêtre bloquée
                // en attendant, pour que l'échec éventuel soit toujours montré.
                Enabled = false;
                try { echecs = await Task.Run(() => RendNvidia()); }
                finally { Enabled = true; }
            }
            JournalJeu.MesureFps = _fps.Checked;
            ClavierJeu.Reglages = new ClavierJeu.Options { ToucheWindows = _winKey.Checked, Raccourcis = _raccourcis.Checked };

            if (_log != null) _log("Mode Jeu : " + excluded.Count + " service(s) et " + exclApps.Count
                                 + " famille(s) d'applications exclu(s) de la suspension.", 0);
            MessageBox.Show(this, "Réglages enregistrés.\n\n"
                + (_svcs.Length - excluded.Count) + " service(s) seront suspendus, " + excluded.Count + " gardé(s).\n"
                + (ApplisDeFond.Catalogue.Length - exclApps.Count) + " famille(s) d'applications seront passées en mode Efficacité (rien n'est fermé)."
                + (echecs.Length > 0 ? "\n\nProfil NVIDIA non rendu, réessaie en enregistrant à nouveau :\n" + echecs : ""),
                "Mode Jeu", MessageBoxButtons.OK, echecs.Length > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
        }
    }
}
