using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BTOptimizer
{
    // ----------------------------------------------------------------------
    //  Shell style DTG : fenetre unique, barre laterale a icones qui
    //  echange le contenu (pages), mascotte docteur toujours visible.
    // ----------------------------------------------------------------------
    internal partial class DashboardForm : Form
    {
        private Panel _rail, _host;
        private FlowLayoutPanel _pageToolBar;
        private readonly System.Collections.Generic.List<NavCell> _nav = new System.Collections.Generic.List<NavCell>();
        private readonly FpsPage[] _pages = new FpsPage[12];
        private int _current = -1;

        /// <summary>Pages ajoutées en fin de rail : les index 0 à 8 ne bougent pas (ShowPage(n) est appelé ailleurs).</summary>
        public const int PageBonsPlansIdx = 9, PageActusIdx = 10, PageOutilsIdx = 11;

        [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr h, int id);
        private const int HotkeyId = 0xB71, HotkeyIdShow = 0xB72, HotkeyIdFps = 0xB73, HotkeyIdCapture = 0xB74, HotkeyIdMinuteur = 0xB75, HotkeyIdMinuteur0 = 0xB76, HotkeyIdNix = 0xB77, WM_HOTKEY = 0x0312;
        private const uint MOD_ALT = 0x1, MOD_CONTROL = 0x2, MOD_NOREPEAT = 0x4000;
        private NotifyIcon _tray;
        private Panel _bandeauMaj;   // rappel de mise à jour, en haut de la fenêtre
        private Timer _sysTimer;
        private Timer _precree;
        /// <summary>Rattrapage des taches reseau ratees au demarrage (voir sa mise en place).
        /// Ne fait rien une fois qu elles ont abouti : leurs compteurs quotidiens s en chargent.</summary>
        private Timer _rattrapage;
        private bool _trayShown;

        public DashboardForm()
        {
            // Modes d'écran lus pendant la construction, avant toute peinture : leur énumération
            // bloque l'affichage, et le Copilote en a besoin dès son ouverture.
            System.Threading.Tasks.Task.Run(() => { try { DisplayInfo.Query(); } catch { } });
            Text = "ONYX — Windows & Gaming";
            ClientSize = new Size(1360, 820);
            MinimumSize = new Size(1040, 680);
            StartPosition = FormStartPosition.CenterScreen;
            try { WindowBounds.Restore(this); } catch { }   // rouvre où l'utilisateur avait laissé la fenêtre
            BackColor = FpsUi.BgMain;
            Font = FpsUi.Body;
            DoubleBuffered = true;
            try { Icon = Logo.MakeIcon(32, FpsUi.Gold); } catch { try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { } }
            // Garantit le rendu sombre des menus (zone de notification) dès le démarrage.
            try { Theme.Prime(); } catch { }
            try { AnimSettings.Recompute(); } catch { }   // état initial de l'interrupteur « Animations »

            _host = new Panel();
            _host.Dock = DockStyle.Fill;
            _host.BackColor = FpsUi.BgMain;
            Controls.Add(_host);

            // Rangée d'outils de page (chips), intégrée SOUS LE TITRE : overlay non docké dans _host,
            // amené au premier plan par-dessus la page. Les pages laissent la place via Host.ContentTop().
            _pageToolBar = new FlowLayoutPanel
            {
                BackColor = FpsUi.BgMain, WrapContents = false, AutoScroll = true, Visible = false,
                Padding = new Padding(0)
            };
            _host.Controls.Add(_pageToolBar);
            // Réserve la largeur de la barre REPLIÉE : le contenu démarre juste après elle.
            // Quand elle s'ouvre, elle passe PAR-DESSUS le contenu — rien n'est remis en page.
            Padding = new Padding(RailNarrow, 0, 0, 0);

            BuildRail();
            Controls.Add(_rail);
            _rail.BringToFront();   // la barre superposée doit rester au-dessus du contenu

            BuildTray();
            BrancheMajWeb();
            BrancheMascotteWeb();
            // Rappel VISIBLE d'une mise à jour en attente. La notification Windows est fugace (elle
            // passe pendant une partie, ou n'apparaît pas du tout si les notifications sont
            // coupées) : le titre de la fenêtre, lui, reste sous les yeux à chaque ouverture tant
            // que la version n'est pas installée.
            try
            {
                string maj = UpdateFlag.EnAttente();
                if (maj != null)
                {
                    // Rappel PERMANENT et discret : tant que la mise à jour n'est pas posée, le
                    // titre le dit. Une notification se manque, un titre reste sous les yeux.
                    Text = "ONYX — QG     •  mise à jour " + maj + " disponible";
                    MonteBandeauMaj(maj);   // et, DANS l'app, un bandeau qui ne dépend d'aucune notification
                    Shown += (s, e) =>
                    {
                        try { Log("Une mise à jour d'ONYX est disponible : version " + maj
                                + " (Outils avancés → « Vérifier les mises à jour »).", 2); } catch { }
                        // ANNONCE FRANCHE, mais UNE SEULE FOIS par version : reposer la question à
                        // chaque lancement transformerait l'information en harcèlement, et
                        // l'utilisateur finirait par cliquer sans lire.
                        try { AnnonceMaj(maj); } catch { }
                    };
                }
            }
            catch { }
            StartGuardian();   // contrôle silencieux des signaux vitaux (1×/jour ; muet si tout va bien)
            // Démarrage minimisé (optionnel) : ONYX naît dans la zone de notification — le Gardien
            // surveille chaque jour, aucune fenêtre ne s'impose. Ctrl+Alt+O le fait apparaître.
            // Retour d'une installation automatique : ONYX était réduit, il revient réduit — l'écran
            // de l'utilisateur ne change pas. Une notification dit ce qui a été fait.
            string retourMaj = null;
            try { retourMaj = MajAuto.RetourDiscret(); } catch { }
            bool reduit = TrayStartEnabled || retourMaj != null;
            if (reduit && Environment.GetEnvironmentVariable("BT_UISHOT") == null
                && Environment.GetEnvironmentVariable("BT_UITEST") != "1")
                Shown += (s, e) => { try { Hide(); _tray.Visible = true; } catch { } };
            // « Quoi de neuf » (une fois après une mise à jour, jamais au 1er lancement) et notifications
            // coupées par Windows : dès que la fenêtre est visible — à l'ouverture, ou en sortant de la
            // zone de notification quand ONYX a démarré réduit.
            if (!reduit)
                Shown += (s, e) => { try { BeginInvoke((Action)ApresAffichage); } catch { } };
            if (retourMaj != null)
                Shown += (s, e) => { try { AnnonceRetourMaj(retourMaj); } catch { } };
            Resize += OnResizeShell;
            BadgeStore.OnNewBadge += OnNewBadge;   // toast « nouveau badge débloqué ! »

            _sysTimer = new Timer(); _sysTimer.Interval = 2000; _sysTimer.Tick += (s, e) => AutoTimer(); _sysTimer.Start();
            // Les contrôles ajoutés à une page masquée (flux chargés en fond) n'ont pas de handle :
            // sans ceci, Windows les crée tous au réaffichage (150 ms et plus sur Bons plans).
            _precree = new Timer { Interval = 100 }; _precree.Tick += (s, e) => PrecreeHandles(); _precree.Start();
            try { DiscordPresence.StartIfEnabled(); } catch { }   // présence Discord (parité FPSDoctor)
            try { Audience.PingSiActive(); } catch { }            // comptage des installations (voir Audience)

            // RATTRAPAGE RÉSEAU — ONYX démarre 30 secondes après l'ouverture de session, souvent
            // avant que le Wi-Fi soit connecté. Ce qui a besoin du réseau échoue alors, et comme
            // c'est un outil de zone de notification qui reste ouvert toute la journée, il n'y a
            // pas de « prochain lancement » pour réessayer : la journée entière est perdue.
            //
            // Ces deux appels portent chacun leur propre compteur quotidien : dès qu'ils ont
            // abouti, ce minuteur ne fait plus rien du tout. Il ne coûte donc que le jour où le
            // réseau manquait au démarrage — précisément le cas qu'il répare.
            _rattrapage = new Timer { Interval = 15 * 60 * 1000 };   // toutes les 15 minutes
            _rattrapage.Tick += (s, e) => System.Threading.Tasks.Task.Run(() =>
            {
                try { VerifieMiseAJour(); } catch { }   // réseau : jamais sur le thread interface
                try { OffreProMachine.RevoitSiBesoin().Wait(); } catch { }   // clé Pro : au plus tous les 14 jours, et seulement s'il y en a une
                try { Audience.PingSiActive(); } catch { }
            });
            _rattrapage.Start();
            try { SuiviVeille.Demarre(this); } catch { }   // Bons plans : veille des jeux suivis (reportée pendant une partie)
            try { RendezVous.Demarre(this); } catch { }   // réglages annulés (une fois par jour) et résumé de la semaine, reportés pendant une partie
            try { RappelNettoyage.Demarre(this); } catch { }   // Stockage : rappel hebdomadaire du poids mort (si la case est cochée)

            Shown += (s, e) =>
            {
                SetDark();
                if (!DemarreInterfaceWeb()) ShowPage(PageOuverture);
                if (_rail != null && !_webActif) { _rail.Height = ClientSize.Height; _rail.BringToFront(); }
                // Rétablit les overlays activés au dernier lancement (le shell remplace MainForm
                // qui portait ces appels — sans ça le viseur ne réapparaissait plus au démarrage).
                try { Crosshair.ShowOnStartupIfEnabled(Log); } catch { }
                try { StatsOverlayManager.ShowOnStartupIfEnabled(Log); } catch { }
                // Le filtre couleur avait été oublié lors de cette même migration. Une rampe gamma
                // ne survit pas à la fermeture de session : sans cet appel, « Appliquer &
                // enregistrer » ne tenait que jusqu'au redémarrage, et le réglage sauvegardé
                // n'était rétabli que si l'utilisateur ouvrait « Optimiseur complet ».
                try { ColorFilter.ReapplyOnStartup(Log); } catch { }
            };

#if !BTTEST
            // OPTIMISATION PROUVÉE : des réglages à redémarrage attendent leur verdict. On mesure
            // hors du fil d'interface (PreuveRun attend que Windows ait fini de démarrer) et on
            // montre le rapport seulement s'il y a eu quelque chose à juger.
            if (PreuveRun.AttenteExiste() && Environment.GetEnvironmentVariable("BT_UITEST") != "1")
                Shown += (s, e) => System.Threading.Tasks.Task.Run(() =>
                {
                    PreuveRun.Rapport r = null;
                    try { r = PreuveRun.VerifieAttente(Catalog.All(), (m, l) => { }); } catch { }
                    if (r == null) return;
                    try
                    {
                        BeginInvoke((Action)(() =>
                        {
                            using (var f = new PreuveForm(Catalog.All(), r))
                                if (Visible) f.ShowDialog(this); else f.ShowDialog();
                        }));
                    }
                    catch { }
                });
#endif

#if !BTTEST
            // IA locale retirée (15.85) : au premier lancement après la mise à jour, ONYX efface ses
            // fichiers d'IA et désinstalle Ollama s'il l'avait posé lui-même (RetraitIaLocale). Différé
            // de 20 s pour ne pas gêner le démarrage ; jamais dans le harnais de test. Puis les sauvegardes
            // laissées sur le Bureau par les versions d'avant sont rangées dans Documents\ONYX\Sauvegardes.
            var retraitIa = new Timer { Interval = 20000 };
            retraitIa.Tick += (s, e) =>
            {
                retraitIa.Stop(); retraitIa.Dispose();
                System.Threading.Tasks.Task.Run(() => { RetraitIaLocale.Lancer(); Sauvegardes.RangerBureau(); });
            };
            retraitIa.Start();
#endif
            JournalJeu.PartieClose += BilanPartie;
            JournalJeu.Change += ComptePartie;
            ProgressionMachine.Gagne += OnProgression;
            JournalJeu.PartieClose += FermeLanceur.PartieClose;
            FermeLanceur.Ferme += FinSteam;
            // Mode console quitté d'abord : la position enregistrée est celle de la fenêtre normale.
            FormClosing += (s, e) => { try { if (_console) BasculeConsole(); } catch { } try { WindowBounds.Save(this); } catch { } Cleanup(); };
        }

        /// <summary>Fin de partie, option « Mesurer chaque partie » cochée : bilan en notification.</summary>
        private void FinSteam(string m) { Notifie("Steam", m); }

        private void BilanPartie(JournalJeu.Partie p)
        {
            if (p == null || !JournalJeu.MesureFps) return;
            string materiel = JournalJeu.TexteMateriel(p);
            Notifie(p.Jeu, JournalJeu.Bilan(p) + (materiel == null ? "" : "\n" + materiel));
        }

        private void OnResizeShell(object sender, EventArgs e)
        {
            WebRedimensionne();
            if (WindowState == FormWindowState.Minimized)
            {
                Hide(); _tray.Visible = true;
                if (!_trayShown) { _trayShown = true; _actionBulle = RestoreFromTray; _tray.ShowBalloonTip(2000, "ONYX", Langue.T("Toujours actif. Double-clic pour rouvrir."), ToolTipIcon.Info); }
                return;
            }
            // Barre superposée (non dockée) : sa hauteur ne suit plus automatiquement la fenêtre.
            if (_rail != null && _rail.Height != ClientSize.Height)
            {
                _rail.Height = ClientSize.Height;
                LayoutRail();      // pas des cellules adapté à la hauteur (11 cellules dans 680 px)
            }
            PositionPageTools();   // la rangée d'outils (overlay) suit la largeur
        }

        /// <summary>Vérification des mises à jour d'ONYX, à la demande. Si une version plus récente
        /// existe, propose de télécharger l'installateur officiel — jamais sans clic.</summary>
        internal static Func<Tuple<Updater.Release, string>> VerifMajPourTest;   // harnais : remplace le réseau
        internal static Func<string, string> LancePourTest;                         // harnais : remplace le lancement
        private MajForm _majForm;

        /// <summary>Ouvre la fenêtre de mise à jour (une seule à la fois). Elle s'affiche tout de
        /// suite et interroge le réseau en fond : l'interface ne gèle jamais.</summary>
        private void ShowUpdateCheck()
        {
            if (_majForm != null && !_majForm.IsDisposed) { try { _majForm.Activate(); } catch { } return; }
            if (_webActif && VerifMajPourTest == null) { MontreMajWeb(); return; }   // la page web a sa propre vue
            if (!Visible) { try { RestoreFromTray(); } catch { } }
            var hook = VerifMajPourTest;   // lu maintenant : le harnais peut le retirer avant la fin du fil
            var f = new MajForm(() =>
            {
                if (hook != null) return hook();
                string st; var r = Updater.Check(out st);
                return Tuple.Create(r, st);
            }, LanceInstallation);
            _majForm = f;
            f.QuandIgnoree = v => { RetireBandeauMaj(); MajAuto.Oublie(); };
            f.FormClosed += (s, e) => { if (_majForm == f) _majForm = null; };
            f.Show(this);
        }

        /// <summary>Lance l'installateur vérifié, sans assistant, puis ferme ONYX ; l'installateur
        /// le rouvre à la fin (RELANCE=1). null si c'est parti, sinon le message d'erreur.</summary>
        private string LanceInstallation(string file, Updater.Release rel)
        {
            return LanceInstallation(file, rel, MajLogique.ArgsSilencieux);
        }

        /// <summary>Idem, avec les arguments de l'installateur au choix (installation automatique :
        /// aucune fenêtre). Le fichier est recontrôlé et tenu jusqu'à son démarrage.</summary>
        private string LanceInstallation(string file, Updater.Release rel, string args)
        {
            if (LancePourTest != null) return LancePourTest(file);
            // Le verrou d'instance unique est libéré AVANT le démarrage : l'installateur refuse de
            // démarrer tant qu'il existe, même pendant les quelques instants où ONYX se ferme.
            // Il ne l'est qu'une fois le fichier reconnu : un fichier refusé laisse ONYX intact.
            string err = Updater.LanceControle(file, rel.Sha256, args, () =>
            {
                try { Journal.Add("Mise à jour lancée vers la version " + rel.Tag); } catch { }
                Program.LibereInstance();
            });
            if (err != null) return err;
            try { BeginInvoke((Action)(() => { try { Close(); } catch { } })); } catch { }
            return null;
        }

        /// <summary>Médecin des journaux Windows : traduit les erreurs enregistrées par Windows en
        /// diagnostic lisible (avec le bruit connu clairement identifié comme tel).</summary>
        private void ShowLogDoctor()
        {
            using (var f = new Form
            {
                Text = "ONYX — diagnostic des journaux Windows", Width = 820, Height = 620,
                StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.Sizable,
                MinimizeBox = false, BackColor = FpsUi.BgMain, ForeColor = FpsUi.Dim
            })
            {
                var box = new TextBox
                {
                    Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill,
                    BorderStyle = BorderStyle.None, BackColor = FpsUi.BgMain, ForeColor = FpsUi.Dim,
                    Font = FpsUi.Small, Text = "Analyse des journaux Windows en cours…"
                };
                var pad = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 12, 14, 6), BackColor = FpsUi.BgMain };
                pad.Controls.Add(box);
                var close = new Button
                {
                    Text = "Fermer", Dock = DockStyle.Bottom, Height = 34, FlatStyle = FlatStyle.Flat,
                    ForeColor = FpsUi.Gold, DialogResult = DialogResult.OK
                };
                f.Controls.Add(pad); f.Controls.Add(close);
                f.AcceptButton = close;
                f.Shown += (s, e) => System.Threading.Tasks.Task.Run(() =>
                {
                    string t;
                    try { t = LogDoctor.Run(14, Log); }
                    catch (Exception ex) { t = "L'analyse a échoué : " + ex.Message; }
                    try { f.BeginInvoke((Action)(() => { box.Text = t; box.SelectionStart = 0; box.SelectionLength = 0; })); } catch { }
                });
                f.ShowDialog(this);
            }
        }

        /// <summary>Liste les jeux Steam installés (toutes bibliothèques) et lance la vérification
        /// OFFICIELLE des fichiers du jeu choisi. Rien n'est supprimé : Steam re-télécharge.</summary>
        private void ShowSteamValidate()
        {
            System.Collections.Generic.List<SteamGames.Game> games = null;
            try { games = SteamGames.Installed(); } catch { }
            if (SteamGames.SteamPath() == null)
            {
                MessageBox.Show(this, "Steam n'est pas installé sur ce PC.\n\nPour les autres plateformes : Epic → « Vérifier » "
                    + "dans le menu ⋯ du jeu ; Battle.net → Options → « Analyser et réparer ».",
                    "Vérifier les fichiers d'un jeu", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (games == null || games.Count == 0)
            {
                MessageBox.Show(this, "Steam est bien installé, mais je n'ai trouvé aucun jeu (bibliothèque vide ou déplacée).",
                    "Vérifier les fichiers d'un jeu", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (var f = new Form
            {
                Text = "ONYX — vérifier les fichiers d'un jeu (Steam)", Width = 620, Height = 520,
                StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false, MinimizeBox = false, BackColor = FpsUi.BgMain, ForeColor = FpsUi.Dim
            })
            {
                var info = new Label
                {
                    Dock = DockStyle.Top, Height = 62, ForeColor = FpsUi.Dim, Font = FpsUi.Small, Padding = new Padding(14, 10, 14, 0),
                    Text = "Un jeu qui plante, refuse de démarrer ou a subi un disque plein / une coupure : la vérification "
                         + "OFFICIELLE de Steam répare les fichiers abîmés.\nRien n'est supprimé — Steam re-télécharge "
                         + "uniquement ce qui manque. Tes sauvegardes ne sont pas touchées."
                };
                var list = new ListBox
                {
                    Dock = DockStyle.Fill, BackColor = FpsUi.BgMain, ForeColor = FpsUi.Dim,
                    Font = FpsUi.Small, BorderStyle = BorderStyle.None, IntegralHeight = false
                };
                foreach (var g in games) list.Items.Add(g.Name + "   (" + SteamGames.Human(g.SizeBytes) + ")");
                var go = new Button
                {
                    Text = "▶  Vérifier les fichiers du jeu sélectionné", Dock = DockStyle.Bottom, Height = 38,
                    FlatStyle = FlatStyle.Flat, ForeColor = FpsUi.Gold
                };
                go.Click += (s, e) =>
                {
                    int i = list.SelectedIndex;
                    if (i < 0 || i >= games.Count) { go.Text = "Choisis d'abord un jeu dans la liste"; return; }
                    var g = games[i];
                    if (MessageBox.Show(this, "Lancer la vérification des fichiers de « " + g.Name + " » ?\n\n"
                        + "Steam va ouvrir et contrôler l'intégralité des fichiers du jeu (quelques minutes selon la taille). "
                        + "Rien n'est supprimé ; seuls les fichiers abîmés sont re-téléchargés.",
                        "Vérifier " + g.Name, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
                    if (SteamGames.Validate(g.AppId))
                    {
                        try { Journal.Add("Vérification des fichiers Steam lancée : " + g.Name); } catch { }
                        Log("Vérification Steam lancée pour « " + g.Name + " ».", 0);
                        go.Text = "✓ Vérification lancée dans Steam";
                    }
                    else go.Text = "Steam n'a pas répondu — lance-le puis réessaie";
                };
                var close = new Button
                {
                    Text = "Fermer", Dock = DockStyle.Bottom, Height = 32, FlatStyle = FlatStyle.Flat,
                    ForeColor = FpsUi.Dim, DialogResult = DialogResult.Cancel
                };
                f.Controls.Add(list); f.Controls.Add(info); f.Controls.Add(go); f.Controls.Add(close);
                f.ShowDialog(this);
            }
        }

        /// <summary>Verdict « pilote GPU instable ? » : croise erreurs, âge du pilote et crashs,
        /// et donne la marche à suivre dans l'ordre. Lecture seule.</summary>
        private void ShowGpuStability()
        {
            string txt;
            try { txt = GpuStability.Text(); } catch (Exception ex) { txt = "Analyse impossible : " + ex.Message; }
            using (var f = new Form
            {
                Text = "ONYX — stabilité du pilote GPU", Width = 760, Height = 620,
                StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false, MinimizeBox = false, BackColor = FpsUi.BgMain, ForeColor = FpsUi.Dim
            })
            {
                var box = new TextBox
                {
                    Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill,
                    BorderStyle = BorderStyle.None, BackColor = FpsUi.BgMain, ForeColor = FpsUi.Dim,
                    Font = FpsUi.Small, Text = txt
                };
                var top = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 10, 14, 6), BackColor = FpsUi.BgMain };
                top.Controls.Add(box);

                // Plan d'action COCHÉ : ce qui est fait est daté et ressort au prochain passage.
                var plan = new FlowLayoutPanel
                {
                    Dock = DockStyle.Bottom, Height = 152, FlowDirection = FlowDirection.TopDown,
                    WrapContents = false, AutoScroll = true, BackColor = FpsUi.BgMain, Padding = new Padding(14, 4, 14, 4)
                };
                plan.Controls.Add(new Label
                {
                    Text = "Coche ce que tu as DÉJÀ fait (daté, et rappelé au prochain passage) :",
                    AutoSize = true, ForeColor = FpsUi.Gold, Font = FpsUi.Small, Margin = new Padding(0, 0, 0, 6)
                });
                foreach (var stepName in GpuStability.Steps)
                {
                    string st = stepName;
                    string dt = null;
                    try { dt = GpuStability.DoneDate(st); } catch { }
                    var cb = new CheckBox
                    {
                        Text = st + (dt != null ? "   (fait le " + dt + ")" : ""), AutoSize = true,
                        Checked = dt != null, ForeColor = FpsUi.Dim, Font = FpsUi.Small, Margin = new Padding(0, 2, 0, 2)
                    };
                    cb.CheckedChanged += (s, e) =>
                    {
                        try
                        {
                            GpuStability.SetDone(st, cb.Checked);
                            string nd = GpuStability.DoneDate(st);
                            cb.Text = st + (nd != null ? "   (fait le " + nd + ")" : "");
                        }
                        catch { }
                    };
                    plan.Controls.Add(cb);
                }
                var close = new Button
                {
                    Text = "Fermer", Dock = DockStyle.Bottom, Height = 34, FlatStyle = FlatStyle.Flat,
                    ForeColor = FpsUi.Gold, DialogResult = DialogResult.OK
                };
                f.Controls.Add(top); f.Controls.Add(plan); f.Controls.Add(close);
                f.AcceptButton = close;
                f.ShowDialog(this);
            }
        }

        /// <summary>Item du tray : vérification du Gardien À LA DEMANDE — répond TOUJOURS,
        /// même quand tout va bien (contrairement au contrôle quotidien, muet si sain).</summary>
        private void GuardianCheckNow()
        {
            System.Threading.Tasks.Task.Run(() =>
            {
                System.Collections.Generic.List<string> al = null;
                try { al = Guardian.Alerts(); } catch { }
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        try
                        {
                            _tray.Visible = true;
                            bool bad = al != null && al.Count > 0;
                            _actionBulle = null;
                            _tray.BalloonTipTitle = bad ? "🛡 Gardien — " + al.Count + " alerte(s)" : "🛡 Gardien — tout va bien";
                            _tray.BalloonTipText = bad
                                ? al[0] + (al.Count > 1 ? "  (+" + (al.Count - 1) + " autre(s) — dis « gardien » au Copilote)" : "")
                                : "Disque, santé SMART, redémarrage, uptime, crashs : rien à signaler.";
                            _tray.BalloonTipTitle = Langue.T(_tray.BalloonTipTitle); _tray.BalloonTipText = Langue.T(_tray.BalloonTipText);
                            _tray.ShowBalloonTip(8000);
                        }
                        catch { }
                    }));
                }
                catch { }
            });
        }

        // Démarrage minimisé (optionnel) : ONYX naît directement dans la zone de notification.
        private static string TrayStartPath
        {
            get { return AppPaths.File("bt-traystart.txt"); }
        }
        /// <summary>Page sur laquelle ONYX s'ouvre (choix de l'utilisateur ; Centre de contrôle par défaut).</summary>
        private static int PageOuverture
        {
            get
            {
                // Tests d'interface et captures : toujours le Centre de contrôle, quel que soit le réglage du PC.
                if (Environment.GetEnvironmentVariable("BT_UITEST") == "1" || Environment.GetEnvironmentVariable("BT_UISHOT") != null) return 0;
                try { string f = AppPaths.File("bt-page-demarrage.txt"); return System.IO.File.Exists(f) ? PageDemarrage.Lit(System.IO.File.ReadAllText(f)) : 0; }
                catch { return 0; }
            }
            set { try { System.IO.File.WriteAllText(AppPaths.File("bt-page-demarrage.txt"), PageDemarrage.Ecrit(value)); } catch { } }
        }

        private static bool TrayStartEnabled
        {
            get { try { return System.IO.File.Exists(TrayStartPath) && System.IO.File.ReadAllText(TrayStartPath).Trim() == "1"; } catch { return false; } }
            set { try { System.IO.File.WriteAllText(TrayStartPath, value ? "1" : "0"); } catch { } }
        }

        /// <summary>LE GARDIEN : au lancement, vérifie en arrière-plan disque / santé SMART /
        /// redémarrage en attente / uptime — 1 fois par jour. UNE notification discrète s'il y a
        /// des alertes ; silence TOTAL sinon. Un gardien, pas une alarme de voiture.</summary>
        private void StartGuardian()
        {
            if (Environment.GetEnvironmentVariable("BT_UISHOT") != null
                || Environment.GetEnvironmentVariable("BT_UITEST") == "1") return;   // pas pendant les tests UI
            System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    System.Threading.Thread.Sleep(4000);          // laisse l'app finir de démarrer
                    // 0) MÉNAGE : les installateurs des versions précédentes ne resservent plus une
                    //    fois la mise à jour posée (~45 Mo chacun). À CHAQUE lancement, pas une fois
                    //    par jour : juste après une mise à jour, l'installateur est périmé tout de
                    //    suite. Silencieux, jamais bloquant.
                    try { OldVersions.Sweep(Log); } catch { }
                    // 0 bis) AUTO-RÉPARATION : si ONYX a posé « Ultra faible latence » sur une
                    //    machine que la mesure montre limitée par le processeur, ce profil lui
                    //    coûte des images à chaque partie — et l'utilisateur ne soupçonne pas qu'il
                    //    existe. On le retire tout seul, en l'écrivant au journal.
                    try { NvProfile.SoigneSiNocif(Log); } catch { }
                    // 0 ter) Services qu'on ne doit jamais laisser DÉSACTIVÉS : une page de Windows
                    //    en meurt. Corriger le réglage ne suffisait pas — il faut réparer les
                    //    machines déjà touchées, quel que soit le chemin par lequel le service a
                    //    été coupé (preset, mode simple, config auto, fenêtre Services, autre outil).
                    try { ServiceGuard.Soigne(Log); } catch { }
                    // 0 quater) Réglage anti-Nagle : il vit dans UNE sous-clé PAR CARTE RÉSEAU, donc
                    //    toute carte apparue depuis (WSL, VPN, adaptateur USB, pilote réinstallé) ne
                    //    l'a pas. On recolle les manquantes — mais JAMAIS on n'active le réglage de
                    //    sa propre initiative : sans aucune carte déjà réglée, ce garde ne fait rien.
                    try { NagleGuard.Soigne(Log); } catch { }
                    // 0 quinquies) Recherche de reseaux Wi-Fi laissee GELEE par une session
                    //    precedente (fermeture brutale, plantage, extinction en pleine partie).
                    //    Dans cet etat la carte ne se reconnecte plus toute seule : un outil de
                    //    latence n'a pas le droit de laisser une machine comme ca.
                    try { WifiScan.Soigne(Log); } catch { }
                    // 0 sexies) Mode Jeu interrompu par un plantage : les services de fond suspendus
                    //    (indexation, spouleur, SysMain) restaient arretes jusqu au redemarrage, sans
                    //    que rien ne le signale. Le marqueur laisse sur le disque nous dit lesquels.
                    try { GameBoost.Soigne(Log); } catch { }
                    // 1) SOS POST-CRASH : à CHAQUE lancement — si un jeu vient de planter (< 30 min),
                    //    on le remarque POUR l'utilisateur, c'est sûrement pour ça qu'il ouvre ONYX.
                    string sos = null;
                    try { sos = Guardian.FreshCrash(); } catch { }
                    // 2) Contrôle quotidien classique (silencieux si tout va bien).
                    var al = new System.Collections.Generic.List<string>();
                    // MISE À JOUR : vérifiée AVANT et EN DEHORS du passage quotidien du Gardien.
                    //
                    // Elle était enfermée dans « if (sos == null) { if (!Guardian.DueToday()) … } »,
                    // donc soumise à deux conditions qui ne la concernent pas :
                    //   · un jeu planté dans les 30 dernières minutes (sos != null) sautait tout
                    //     le bloc — et c'est justement là qu'on relance ONYX ;
                    //   · le Gardien devait ne pas être encore passé aujourd'hui, alors qu'il a
                    //     son propre horodatage et peut l'avoir consommé lors d'un lancement
                    //     précédent.
                    // Updater.VerificationDue() la limite à une fois toutes les 6 heures.
                    try { VerifieMiseAJour(); } catch { }

                    if (sos == null)
                    {
                        if (!Guardian.DueToday()) return;
                        // la mesure santé du jour part en fond (historique = tendance dans le chat)
                        try { AppStats.Get(snap => { try { HealthTrend.RecordToday(snap.Health); } catch { } }); } catch { }
                        // photo quotidienne de l'état du système (« qu'est-ce qui a changé sur mon PC ? »)
                        try { StateDiff.SaveToday(); } catch { }
                        // (la vérification de mise à jour a lieu plus haut, hors de ce bloc)
                        // Mesures faites : en VEILLE, on s'arrête là — on mesure, on ne dérange pas.
                        if (Guardian.AlertsMuted()) return;
                        // AddRange, PAS d'affectation : « al = Guardian.Alerts() » ÉCRASAIT la liste
                        // et jetait l'avis de mise à jour qu'on venait d'y mettre — la notification
                        // n'apparaissait donc jamais, sauf par hasard s'il y avait une autre alerte.
                        al.AddRange(Guardian.Alerts());
                        string pilote = TweakDrift.AlertePiloteGraphique();
                        if (pilote != null) al.Add(pilote);
                        // Seule alerte = c'est elle qui sera affichée, avec les noms : pas de seconde notification pour les mêmes réglages.
                        if (pilote != null && al.Count == 1 && NotifReglages.Active(NotifCategories.Gardien)) RendezVous.DejaSignales();
                        if (al.Count == 0) return;
                    }
                    BeginInvoke((Action)(() =>
                    {
                        try
                        {
                            _tray.Visible = true;
                            string titre, corps;
                            if (sos != null)
                            {
                                titre = "🆘 ONYX a remarqué un crash";
                                corps = sos + " — clique : je te dis POURQUOI (enquête sur la cause exacte).";
                            }
                            else
                            {
                                titre = "🛡 Gardien ONYX — " + al.Count + " alerte(s)";
                                corps = al[0] + (al.Count > 1 ? "  (+" + (al.Count - 1) + " autre(s) — dis « gardien » au Copilote)" : "");
                            }
                            TrayAlertBadge(sos != null ? 1 : al.Count);   // la pastille reste après la notification
                            // Catégorie « Gardien » coupée : la pastille suffit (un plantage récent notifie toujours).
                            if (sos == null && !NotifReglages.Active(NotifCategories.Gardien)) return;

                            // VRAIE notification Windows d'abord : elle s'enregistre dans le centre
                            // de notifications, donc elle est retrouvable si l'utilisateur était
                            // absent ou en jeu. La bulle de la zone de notification, elle, disparaît
                            // sans laisser de trace — on ne s'en sert que si le toast échoue.
                            if (!WinToast.Show(titre, corps))
                            {
                                Bulle(titre, corps, 10000, () => { RestoreFromTray(); ShowPage(InterfaceWeb.PageCopilote); });
                            }
                        }
                        catch { }
                    }));
                }
                catch { }
            });
        }

        /// <summary>
        /// Annonce la mise à jour au lancement — une seule fois par version. Les fois suivantes,
        /// seuls le titre de la fenêtre et le journal la rappellent : l'utilisateur a été informé,
        /// il a le droit de reporter sans qu'on le relance à chaque démarrage.
        /// </summary>
        private void AnnonceMaj(string version)
        {
            if (_webActif) return;   // le bandeau et la mascotte de la page l'annoncent déjà
            if (UpdateFlag.AAnnoncer() == null) return;   // déjà montrée pour cette version
            UpdateFlag.MarqueAnnonce();
            // La fenêtre de mise à jour EST l'annonce : nouveautés, « Mettre à jour » ou « Plus tard ».
            // Avant, une première boîte demandait « L'ouvrir ? », puis une seconde « Installer ? ».
            try { ShowUpdateCheck(); } catch { }
        }

        /// <summary>
        /// Mesure le temps de réponse de chaque disque sur des accès ALÉATOIRES — le seul motif qui
        /// compte quand un jeu charge ses textures, et celui où l'étiquette « NVMe » ne garantit
        /// rien. Strictement en lecture.
        /// </summary>
        private void MesureDisques()
        {
            if (MessageBox.Show(this,
                    "Mesurer le temps de réponse de tes disques ?\n\n"
                    + "• On lit des petits blocs à des endroits au hasard : c'est ce que fait un jeu qui "
                    + "charge ses textures, et ce n'est PAS ce que mesurent les tests de débit.\n"
                    + "• Lecture seule : aucun octet n'est écrit.\n"
                    + "• Quelques secondes par disque.",
                    "Temps de réponse des disques",
                    MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK)
                return;

            Log("Mesure du temps de réponse des disques…", 0);
            System.Threading.Tasks.Task.Run(() =>
            {
                string texte;
                try
                {
                    var l = DiskLatency.Scan(4000, 6000);
                    var sb = new System.Text.StringBuilder();
                    sb.Append("TEMPS DE RÉPONSE DES DISQUES — accès aléatoires de 4 Ko\n\n");
                    foreach (DiskLatency.Resultat r in l)
                    {
                        sb.Append("  ").Append(r.Lecteur.PadRight(4));
                        sb.Append((r.Disque ?? "").PadRight(32).Substring(0, 32)).Append("  ");
                        if (r.MsParAcces <= 0) { sb.Append("— ").Append(r.Motif).Append('\n'); continue; }
                        sb.Append(r.MsParAcces.ToString("0.00")).Append(" ms   ")
                          .Append(r.RemplissagePourcent).Append(" % plein   ")
                          .Append(DiskLatency.Verdict(r.MsParAcces)).Append('\n');
                    }
                    var cl = DiskLatency.Classement(l);
                    string conseil = cl.Count >= 2 ? DiskLatency.Conseil(cl[0], cl[cl.Count - 1]) : null;
                    sb.Append('\n').Append(conseil ?? "Aucun écart significatif entre tes disques : "
                        + "déplacer un jeu ne changerait rien.");
                    sb.Append("\n\nCe test mesure le TEMPS DE RÉPONSE, pas le débit. Un jeu qui empile "
                            + "plusieurs demandes à la fois exploite mieux un NVMe et l'écart se resserre — "
                            + "mais c'est bien ce temps-là qui produit les micro-saccades de chargement.");
                    texte = sb.ToString();
                }
                catch (Exception ex) { texte = "Mesure impossible : " + ex.Message; }

                string t = texte;
                try { BeginInvoke((Action)(() =>
                {
                    Log("Mesure du temps de réponse des disques terminée.", 1);
                    MessageBox.Show(this, t, "Temps de réponse des disques", MessageBoxButtons.OK, MessageBoxIcon.Information);
                })); } catch { }
            });
        }

        /// <summary>
        /// LE RAPPEL QUI RESTE — un bandeau en haut de la fenêtre, tant que la mise à jour n'est
        /// pas posée.
        ///
        /// Les deux autres avis ne durent pas : la notification Windows passe (souvent pendant une
        /// partie, ou pas du tout si les notifications sont coupées), et l'annonce au lancement ne
        /// se montre qu'UNE fois par version — délibérément, pour ne pas harceler. Passé ces deux
        /// instants, il ne restait que le titre de la fenêtre, que personne ne lit.
        ///
        /// Le bandeau, lui, reste sous les yeux et porte le bouton qui lance la mise à jour : plus
        /// besoin de savoir où elle se trouve dans les outils avancés.
        ///
        /// « Plus tard » le referme — un rappel ne doit pas devenir un mur — mais il REVIENT au
        /// lancement suivant : reporter est un choix légitime, oublier n'en est pas un.
        /// </summary>
        /// <summary>
        /// Nouvelle version d'ONYX ? Silencieux, une fois par jour, jamais bloquant.
        ///
        /// Le jour n'est marqué comme fait QUE si GitHub a répondu. Auparavant l'horodatage était
        /// écrit avant l'appel : quand ONYX démarrait avant que le Wi-Fi soit connecté — ce qui
        /// arrive systématiquement puisqu'il se lance 30 secondes après l'ouverture de session —
        /// la vérification échouait, le jour était consommé, et aucune nouvelle tentative n'avait
        /// lieu avant le lendemain.
        /// </summary>
        private void VerifieMiseAJour(bool force = false, bool manuel = false)
        {
            MajEtatMachine.AvanceFond();   // version déjà trouvée, option « en arrière-plan » : elle avance sans réinterroger GitHub
            // Installation automatique : une version déjà trouvée avance à chaque passage (15 min),
            // sans réinterroger GitHub.
            try { AvanceMajAuto(); } catch { }
            // Option cochée, version en attente, mais rien en mémoire (ONYX vient d'être lancé) :
            // une vérification tout de suite, une seule fois par session, pour retrouver le fichier
            // à installer sans attendre 6 heures.
            if (!force && !_rappelAutoFait && Updater.Auto && MajAuto.Proposee == null && UpdateFlag.EnAttente() != null)
            {
                _rappelAutoFait = true;
                force = true;
            }
            if (!force && !Updater.VerificationDue()) return;   // toutes les 6 heures au plus

            Updater.Release nu;
            try { nu = MajEtatMachine.Cherche(manuel); }
            catch { return; }              // réseau absent : on NE marque pas, on réessaiera
            if (nu == null) return;        // idem : rien de lisible, donc rien de conclu

            Updater.MarqueVerifie();       // GitHub a répondu : la journée est faite

            if (!Updater.IsNewer(Updater.CurrentVersion(), nu.Ver))
            {
                try { UpdateFlag.Clear(); } catch { }
                MajAuto.Oublie();
                return;
            }

            string dispo = nu.Ver.Major + "." + nu.Ver.Minor.ToString("00");
            // Mémorisée pour l'affichage DANS l'app : la notification Windows peut être manquée
            // (PC absent, notifications coupées), l'en-tête de la fenêtre, lui, reste visible.
            try { UpdateFlag.Set(dispo); } catch { }
            // Mise à jour importante : « Ignorer cette version » ne tient pas contre elle.
            if (nu.Obligatoire) { try { UpdateFlag.OublieIgnoree(); } catch { } }
            // Version ignorée : ni bandeau, ni notification, ni installation automatique. Elle
            // reste visible par Outils avancés → « Vérifier les mises à jour ».
            if (UpdateFlag.EstIgnoree(dispo)) { if (!manuel) MajEtatMachine.Oublie(); return; }
            bool auto = MajLogique.AutoPossible(Updater.Auto, Updater.IsTrustedUrl(nu.AssetUrl), nu.Sha256);
            if (auto) MajAuto.Propose(nu);
            try
            {
                BeginInvoke((Action)(() =>
                {
                    try
                    {
                        Text = "ONYX — QG     •  mise à jour " + dispo + " disponible";
                        MonteBandeauMaj(dispo);
                    }
                    catch { }
                }));
            }
            catch { }

            // Notification DÉDIÉE, pas noyée dans « Gardien — N alertes » : une mise à jour n'est
            // pas une alerte de santé, et un titre générique se referme sans être lu.
            // UNE fois par version : la vérification revient toutes les 6 heures, la notification
            // non. Le bandeau dans l'app, lui, reste jusqu'à l'installation.
            // Installation automatique : pas de « clique pour mettre à jour », ONYX s'en charge et
            // préviendra une fois la version posée. Le bandeau, lui, est déjà monté.
            if (auto) { try { AvanceMajAuto(); } catch { } return; }
            MajEtatMachine.AvanceFond();
            if (manuel) return;   // l'utilisateur regarde : une notification en plus ne dirait rien
            if (!NotifReglages.Active(NotifCategories.MiseAJour)) return;   // le bandeau suffit
            if (!UpdateFlag.DoitNotifier(dispo)) return;
            UpdateFlag.MarqueNotifiee(dispo);
            try
            {
                if (!WinToast.Show("🔄 ONYX " + dispo + " est disponible",
                        "Ouvre ONYX et clique sur « Mettre à jour maintenant » : un clic, ONYX se rouvre tout seul."))
                {
                    BeginInvoke((Action)(() =>
                    {
                        try
                        {
                            _tray.Visible = true;
                            // La bulle, elle, sait agir au clic : elle ouvre directement la mise à jour.
                            Bulle("🔄 ONYX " + dispo + " est disponible", "Clique ici pour mettre à jour : ONYX se rouvre tout seul.",
                                10000, () => { RestoreFromTray(); ShowUpdateCheck(); });
                        }
                        catch { }
                    }));
                }
            }
            catch { }
        }

        private int _majAutoOccupee;             // 1 pendant un passage de l'installation automatique
        private volatile bool _rappelAutoFait;   // vérification de reprise déjà faite dans cette session

        private static bool PartieEnCours()
        {
            try { return GameBoost.IsActive || Native.IsGameFullscreen() || GameScan.RunningKnownGame() != null; }
            catch { return true; }   // dans le doute, on ne touche à rien
        }

        /// <summary>
        /// Installation automatique (option des outils avancés, coupée par défaut) : fait avancer la version
        /// proposée d'un cran. Appelée hors du fil d'interface, à chaque passage du rappel périodique.
        ///  • jamais pendant une partie : ni téléchargement (58 Mo sur la connexion du jeu), ni
        ///    installation (ONYX se ferme une minute, ses services en jeu avec lui) ;
        ///  • l'installation n'a lieu que si ONYX est réduit dans la zone de notification : devant
        ///    une fenêtre ouverte, c'est l'utilisateur qui décide, par le bandeau.
        /// </summary>
        private void AvanceMajAuto()
        {
            Updater.Release rel = MajAuto.Proposee;
            if (rel == null || rel.Ver == null) return;
            if (!Updater.Auto) { MajAuto.Oublie(); return; }
            if (System.Threading.Interlocked.Exchange(ref _majAutoOccupee, 1) == 1) return;   // un passage à la fois
            try
            {
                string v = rel.Ver.Major + "." + rel.Ver.Minor.ToString("00");
                if (UpdateFlag.EstIgnoree(v)) { MajAuto.Oublie(); return; }
                if (PartieEnCours()) return;

                if (MajAuto.Fichier == null)
                {
                    string err;
                    if (!MajAuto.Telecharge(out err))
                    {
                        if (!string.IsNullOrEmpty(err))
                            try { Journal.Add("Mise à jour automatique : la version " + v + " n'a pas pu être téléchargée (" + err + "). Nouvel essai plus tard."); } catch { }
                        return;
                    }
                    try { Journal.Add("Mise à jour automatique : version " + v + " téléchargée et contrôlée. Elle s'installera quand ONYX sera réduit dans la zone de notification, hors partie."); } catch { }
                }

                // Le téléchargement a pu durer : la partie est relue, et la fenêtre l'est sur son fil.
                bool partie = PartieEnCours();
                string fichier = MajAuto.Fichier;
                if (fichier == null || IsDisposed || !IsHandleCreated) return;
                Invoke((Action)(() =>
                {
                    try
                    {
                        if (IsDisposed) return;
                        bool majOuverte = _majForm != null && !_majForm.IsDisposed;
                        if (!MajLogique.MomentPropice(Visible, partie, majOuverte)) return;
                        MajAuto.MarqueRetour(v);
                        string e = LanceInstallation(fichier, rel, MajLogique.ArgsDiscrets);
                        if (e == null) return;
                        // Fichier refusé ou lancement impossible : ONYX reste comme il est. Le
                        // fichier est écarté, la prochaine vérification repartira de zéro.
                        MajAuto.EffaceRetour();
                        MajAuto.Oublie();
                        try { System.IO.File.Delete(fichier); } catch { }
                        try { Journal.Add("Mise à jour automatique : la version " + v + " n'a pas été installée (" + e + ")."); } catch { }
                    }
                    catch { }
                }));
            }
            catch { }
            finally { System.Threading.Interlocked.Exchange(ref _majAutoOccupee, 0); }
        }

        /// <summary>ONYX vient d'être rouvert par une installation automatique : le journal et une
        /// notification le disent, puisqu'aucune fenêtre ne l'a montré.</summary>
        private void AnnonceRetourMaj(string version)
        {
            try { Journal.Add("Mise à jour automatique : ONYX " + version + " est installé."); } catch { }
            if (!NotifReglages.Active(NotifCategories.MiseAJour)) return;
            System.Threading.Tasks.Task.Run(() =>
            {
                try { WinToast.Show("ONYX " + version + " est installé", "Mise à jour automatique terminée. Tes réglages et ton journal sont conservés."); }
                catch { }
            });
        }

        /// <summary>« Ignorer cette version » : le bandeau et le rappel du titre disparaissent.</summary>
        private void RetireBandeauMaj()
        {
            try
            {
                Panel b = _bandeauMaj;
                _bandeauMaj = null;
                if (b != null) { Controls.Remove(b); b.Dispose(); }
                Text = "ONYX — Windows & Gaming";
            }
            catch { }
        }

        private void MonteBandeauMaj(string version)
        {
            _majWeb = version;
            if (_webActif) return;   // la page web a son propre rappel, nourri par MajEtatMachine
            if (_bandeauMaj != null) return;   // déjà là (détection au lancement puis par le Gardien)

            var bandeau = new Panel
            {
                Dock = DockStyle.Top,
                Height = 44,
                BackColor = FpsUi.Card,
                Padding = new Padding(18, 8, 12, 9)
            };
            bandeau.Paint += (s, e) =>
            {
                using (var pen = new Pen(FpsUi.GoldDim))
                    e.Graphics.DrawLine(pen, 0, bandeau.Height - 1, bandeau.Width, bandeau.Height - 1);
            };

            // Ordre d'ajout = ordre d'ancrage inverse : le DERNIER ajouté se colle le plus au bord.
            // Le contenu extensible (le texte) doit donc être ajouté EN PREMIER.
            var texte = new Label
            {
                Dock = DockStyle.Fill,
                Text = "Mise à jour " + version + " disponible — tes réglages et ton journal sont conservés.",
                Font = FpsUi.Body,
                ForeColor = FpsUi.Ink,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoSize = false,
                UseMnemonic = false
            };
            bandeau.Controls.Add(texte);

            // Le pictogramme a SA police : les polices de texte de l'app (Inter, Segoe UI) n'ont pas
            // le glyphe et l'afficheraient en carré vide — vérifié au rendu.
            bandeau.Controls.Add(new Label
            {
                Dock = DockStyle.Left,
                Width = 30,
                Text = "🔄",
                Font = new Font("Segoe UI Emoji", 11f),
                ForeColor = FpsUi.Gold,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoSize = false
            });

            var installer = new PillButton("Mettre à jour maintenant") { Dock = DockStyle.Right };
            installer.FitWidth();
            installer.Click += (s, e) => { try { ShowUpdateCheck(); } catch { } };
            bandeau.Controls.Add(installer);

            bandeau.Controls.Add(new Panel { Dock = DockStyle.Right, Width = 8, BackColor = FpsUi.Card });

            var plusTard = new PillButton("Plus tard") { Dock = DockStyle.Right };
            plusTard.FitWidth();
            plusTard.Click += (s, e) =>
            {
                try
                {
                    bandeau.Visible = false;
                    Log("Rappel de mise à jour masqué. Il reviendra au prochain lancement, "
                        + "ou par Outils avancés → « Vérifier les mises à jour ».", 0);
                }
                catch { }
            };
            bandeau.Controls.Add(plusTard);

            _bandeauMaj = bandeau;
            Controls.Add(bandeau);
            if (_rail != null) _rail.BringToFront();   // la barre latérale reste au-dessus quand elle s'ouvre
        }

        /// <summary>
        /// Mesure la latence DPC/ISR par pilote, en direct. Le chiffre qui compte n'est pas la
        /// moyenne mais le PIRE temps d'exécution : pendant qu'un DPC tourne, son cœur ne fait rien
        /// d'autre — c'est lui qui fait la saccade.
        /// </summary>
        private void MesurerDpc()
        {
            if (MessageBox.Show(this,
                    "Mesurer la latence DPC/ISR pendant 20 secondes ?\n\n"
                    + "• Un DPC est un travail que différent les pilotes. Tant qu'il s'exécute, il monopolise son cœur.\n"
                    + "• Pour un résultat utile, LANCE TON JEU et joue pendant la mesure : c'est en charge que les "
                    + "pilotes fautifs se révèlent.\n"
                    + "• Lecture seule : rien n'est modifié sur ton système.\n\n"
                    + "La mesure est comparée à ton relevé de référence, s'il existe — et la comparaison "
                    + "est REFUSÉE si les deux n'ont pas été prises sous la même charge.",
                    "Latence DPC / ISR", MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK)
                return;

            Log("Mesure de latence DPC/ISR démarrée (20 s)…", 0);
            System.Threading.Tasks.Task.Run(() =>
            {
                string texte;
                var d = new DpcLive();
                try
                {
                    if (!d.Demarre())
                        texte = "La session noyau a été refusée : " + (d.DerniereErreur ?? "raison inconnue")
                              + ".\n\nRelance ONYX en administrateur.";
                    else
                    {
                        System.Threading.Thread.Sleep(20000);
                        // On transmet les événements JETÉS : un rapport bâti sur une mesure trouée
                        // doit le dire, sinon il rassure à tort — l'erreur va toujours vers le bas.
                        var classement = d.Instantane();
                        texte = DpcLive.Texte(classement, 12, 20, d.EvenementsPerdus);

                        // AVANT / APRÈS. Le pire temps est un maximum sur un échantillon : une
                        // machine moins occupée rend de meilleurs chiffres sans qu'aucun réglage
                        // n'ait change. On compare donc, mais on REFUSE de conclure quand les
                        // charges different — un verdict flatteur sur une comparaison invalide
                        // ferait garder un reglage inutile en croyant l'avoir mesure.
                        DpcCompare.Releve maintenant = DpcCompare.Depuis(classement, 20);
                        DpcCompare.Releve reference = DpcCompare.Reference();
                        if (maintenant != null)
                        {
                            if (reference != null)
                                texte += "\n\n" + new string('-', 60) + "\nCOMPARAISON AVEC TON RELEVÉ DE RÉFÉRENCE\n\n"
                                       + DpcCompare.Verdict(reference, maintenant);
                            else
                                texte += "\n\nAucun relevé de référence : celui-ci en devient un. "
                                       + "Change UN réglage, puis relance cette mesure DANS LE MÊME ÉTAT "
                                       + "(même jeu, même scène) — ONYX comparera les deux et te dira "
                                       + "franchement si l'écart veut dire quelque chose.";
                            DpcCompare.EnregistreReference(reference == null ? maintenant : reference);
                        }
                    }
                }
                catch (Exception ex) { texte = "Mesure impossible : " + ex.Message; }
                finally { try { d.Dispose(); } catch { } }

                string t = texte;
                try { BeginInvoke((Action)(() =>
                {
                    Log("Mesure de latence DPC/ISR terminée.", 1);
                    MessageBox.Show(this, t, "Latence DPC / ISR par pilote", MessageBoxButtons.OK, MessageBoxIcon.Information);
                })); } catch { }
            });
        }

        /// <summary>Colle l'Application ID Discord (créé sur discord.com/developers) et démarre la
        /// présence. Sans App ID, la présence Discord ne PEUT pas s'afficher — honnêteté oblige.</summary>
        private void ConfigureDiscordAppId()
        {
            using (var f = new Form
            {
                Text = "Présence Discord — Application ID", Width = 560, Height = 210,
                FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false, MinimizeBox = false, BackColor = FpsUi.BgMain, ForeColor = FpsUi.Dim
            })
            {
                var lab = new Label
                {
                    Left = 16, Top = 14, Width = 515, Height = 66, ForeColor = FpsUi.Dim,
                    Text = "La présence Discord marche déjà : ONYX a sa propre application, rien à faire.\n"
                         + "Ce champ ne sert qu'à la REMPLACER par la tienne (18-20 chiffres) — pour tester,\n"
                         + "ou pour afficher ton propre nom. Vide-le pour revenir à celle d'ONYX."
                };
                var tb = new TextBox { Left = 16, Top = 88, Width = 400, Text = DiscordPresence.AppId };
                var ok = new Button
                {
                    Text = "Enregistrer", Left = 428, Top = 86, Width = 104, DialogResult = DialogResult.OK,
                    FlatStyle = FlatStyle.Flat, ForeColor = FpsUi.Gold
                };
                var hint = new Label
                {
                    Left = 16, Top = 122, Width = 515, Height = 40, ForeColor = FpsUi.Dim2,
                    Text = "La présence n'envoie RIEN sur internet : elle parle au Discord installé sur CE PC (canal local)."
                };
                f.Controls.Add(lab); f.Controls.Add(tb); f.Controls.Add(ok); f.Controls.Add(hint);
                f.AcceptButton = ok;
                if (f.ShowDialog(this) != DialogResult.OK) return;
                string saisi = (tb.Text ?? "").Trim();
                // Un identifiant saisi mais invalide ne doit PAS écraser silencieusement celui qui
                // marche : on refuse, on le dit, et la présence continue de tourner.
                if (saisi.Length > 0 && !DiscordPresence.EstValide(saisi))
                {
                    Log("Application ID ignoré (attendu : 18 à 20 chiffres). ONYX garde le sien.", 1);
                    return;
                }
                DiscordPresence.AppId = saisi;
                DiscordPresence.Stop();
                DiscordPresence.Enabled = true;
                DiscordPresence.Start();
                Log(DiscordPresence.UtiliseCeluiDOnyx
                        ? "Présence Discord démarrée avec l'application ONYX (visible si Discord tourne)."
                        : "Présence Discord démarrée avec ton application (" + DiscordPresence.AppId + ").", 0);
            }
        }

        private Action _actionBulle;

        /// <summary>Bulle de la zone de notification, avec ce que fait un clic dessus (ou rien).</summary>
        private void Bulle(string titre, string texte, int ms, Action auClic)
        {
            _actionBulle = auClic;
            _tray.BalloonTipTitle = Langue.T(titre);
            _tray.BalloonTipText = Langue.T(texte);
            _tray.ShowBalloonTip(ms);
        }

        private void BuildTray()
        {
            _tray = new NotifyIcon();
            try { _trayIcon = Logo.MakeIcon(SystemInformation.SmallIconSize.Width, FpsUi.Gold); } catch { _trayIcon = Icon; }   // à défaut, celle de la fenêtre
            try { _tray.Icon = _trayIcon; } catch { }
            _tray.Text = "ONYX"; _tray.Visible = false;
            _tray.DoubleClick += (s, e) => RestoreFromTray();
            // UN seul gestionnaire : chaque bulle pose sa propre action. Avant, chaque alerte du
            // Gardien ajoutait un gestionnaire de plus, et un clic sur n'importe quelle bulle
            // suivante les exécutait tous.
            _tray.BalloonTipClicked += (s, e) => { var a = _actionBulle; _actionBulle = null; try { if (a != null) a(); } catch { } };
            var m = new ContextMenuStrip();
            _trayRaccourcis[1] = (ToolStripMenuItem)m.Items.Add("Ouvrir ONYX", null, (s, e) => RestoreFromTray());
            _trayRaccourcis[0] = (ToolStripMenuItem)m.Items.Add("▶ MODE JEU on/off", null, (s, e) => ToggleBoost());
            _trayRaccourcis[2] = (ToolStripMenuItem)m.Items.Add("Compteur FPS on/off", null, (s, e) => ToggleOverlay());
            _trayRaccourcis[3] = (ToolStripMenuItem)m.Items.Add("Capture d’écran", null, (s, e) => CaptureEcranJeu());
            _trayRaccourcis[4] = (ToolStripMenuItem)m.Items.Add("Minuteur : démarrer / pause", null, (s, e) => BasculeMinuteur());
            _trayRaccourcis[5] = (ToolStripMenuItem)m.Items.Add("Minuteur : remise à zéro", null, (s, e) => StatsOverlayManager.RemetMinuteur());
            _trayRaccourcis[6] = (ToolStripMenuItem)m.Items.Add("Parler à NIX", null, (s, e) => AppelleNix());
            TexteMenuRaccourcis();
            m.Items.Add("🛡 Gardien : vérifier maintenant", null, (s, e) => GuardianCheckNow());
            var snooze = new ToolStripMenuItem("🔕 Gardien : ne plus me prévenir 7 jours");
            snooze.Click += (s, e) =>
            {
                try
                {
                    if (Guardian.AlertsMuted()) { Guardian.Wake(); Log("Gardien réveillé — alertes réactivées.", 0); }
                    else { Guardian.Snooze(7); Log("Gardien en veille 7 jours (il continue de mesurer, sans prévenir).", 0); }
                    var until = Guardian.SnoozedUntil();
                    snooze.Text = until != null
                        ? "🔔 Gardien en veille jusqu'au " + until.Value.ToString("dd/MM") + " — réveiller"
                        : "🔕 Gardien : ne plus me prévenir 7 jours";
                }
                catch { }
            };
            try
            {
                var until0 = Guardian.SnoozedUntil();
                if (until0 != null) snooze.Text = "🔔 Gardien en veille jusqu'au " + until0.Value.ToString("dd/MM") + " — réveiller";
            }
            catch { }
            m.Items.Add(snooze);
            m.Items.Add("Rapport de santé (HTML)", null, (s, e) => GenerateHealthReport());
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("Quitter", null, (s, e) => { _tray.Visible = false; Close(); });
            _tray.ContextMenuStrip = m;
        }

        private void RestoreFromTray()
        {
            Show(); WindowState = FormWindowState.Normal; Activate(); _tray.Visible = false;
            try { _tray.Icon = _trayIcon; _tray.Text = "ONYX"; } catch { }   // efface la pastille d'alerte
            if (!_apresAffichage) { try { BeginInvoke((Action)ApresAffichage); } catch { } }
        }

        private bool _apresAffichage;
        /// <summary>Une fois par session, quand la fenêtre devient visible.</summary>
        private void ApresAffichage()
        {
            if (_apresAffichage) return;
            _apresAffichage = true;
            if (!_webActif) { try { WhatsNew.ShowIfUpdated(this); } catch { } }   // la page web montre les nouveautés elle-même
            try { NotifWindowsMachine.Verifie(this); } catch { }
        }

        // Pastille ROUGE sur l'icône de zone de notification quand le Gardien a des alertes —
        // indispensable en mode « démarrage minimisé » : l'icône raconte l'état sans bulle.
        private Icon _trayIcon, _badgeIcon;
        private void TrayAlertBadge(int count)
        {
            try
            {
                if (_badgeIcon == null)
                {
                    var bmp = (_trayIcon ?? Icon).ToBitmap();
                    using (var g = Graphics.FromImage(bmp))
                    {
                        int d = Math.Max(6, bmp.Width * 7 / 16);
                        g.FillEllipse(Brushes.Red, bmp.Width - d, bmp.Height - d, d, d);
                    }
                    _badgeIcon = Icon.FromHandle(bmp.GetHicon());
                }
                _tray.Icon = _badgeIcon;
                _tray.Text = Langue.T("ONYX — " + count + " alerte(s) du Gardien");
            }
            catch { }
        }

        private void ToggleBoost()
        {
            // Bascule MANUELLE : l'automatique cesse d'être propriétaire de cet état et ne le
            // coupera donc plus tout seul (voir AutoJeu.Desapproprie).
            try { AutoJeu.Desapproprie(); } catch { }
            System.Threading.Tasks.Task.Run(() =>
            {
                try { if (GameBoost.IsActive) GameBoost.Deactivate(Log); else GameBoost.Activate(Log); } catch { }
                EvenementWeb("mode-jeu", GameBoost.IsActive);
            });
        }

        private void RestartExplorerConfirm()
        {
            if (MessageBox.Show(this,
                "Redémarrer l'explorateur Windows ?\n\nLa barre des tâches et le bureau disparaissent ~1 seconde puis reviennent. "
                + "Utile pour rafraîchir le shell après des réglages, ou débloquer une barre des tâches figée.",
                "ONYX", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            System.Threading.Tasks.Task.Run(() => AppAutostart.RestartExplorer());
        }

        // Notification (thread de fond possible) : marshale vers l'UI et affiche le toast.
        private void OnNewBadge(string id)
        {
            try { BeginInvoke((Action)(() => { try { BadgeToastManager.Show(BadgeCatalog.ById(id)); } catch { } })); } catch { }
        }

        private static void ComptePartie() { System.Threading.Tasks.Task.Run(() => ProgressionMachine.Compte()); }

        // Fil de fond. Si l'accueil est à l'écran, il montre lui-même la montée : pas de message en double.
        private void OnProgression(Progression.Resultat r, bool premier)
        {
            string entete, titre, detail;
            if (r.NiveauApres > r.NiveauAvant)
            {
                entete = premier ? "TA PROGRESSION COMMENCE" : "NOUVEAU NIVEAU"; titre = "Niveau " + r.NiveauApres;
                detail = premier ? "Tes parties déjà jouées comptent." : "Rang : " + Progression.Rang(r.NiveauApres);
            }
            else
            {
                Progression.Gain d = r.Gains.FindLast(g => g.Defi);
                if (d == null) return;
                entete = "DÉFI RÉUSSI"; titre = d.Quoi; detail = "+" + d.Xp + " XP";
            }
            if (!NotifReglages.Active(NotifCategories.Progres)) return;
            try
            {
                BeginInvoke((Action)(() =>
                {
                    var accueil = PageAt(0) as PageDashboard;
                    if (accueil != null && accueil.AuPremierPlan) return;
                    BadgeToastManager.Show(EmblemeRang.Badge(r.NiveauApres, titre, detail), entete);
                }));
            }
            catch (InvalidOperationException) { }   // fenêtre pas encore créée ou déjà fermée : l'accueil le montrera
        }

        private void ToggleOverlay()
        {
            try
            {
                var s = StatsOverlaySettings.Load();
                StatsOverlayManager.Toggle(s);
                s.Enabled = StatsOverlayManager.IsVisible; s.Save();   // persiste l'état pour le prochain lancement
            }
            catch { }
        }

        private int _veille;   // 1 : un relevé de processus est en cours sur un fil de fond

        /// <summary>Minuteur de 2 s : le relevé (processus, plein écran) part en fond, un seul à la
        /// fois ; ce qui touche l'interface ou l'état des modules est appliqué ici, au retour.</summary>
        internal void AutoTimer()
        {
            if (System.Threading.Interlocked.Exchange(ref _veille, 1) == 1) return;
            Func<VeilleJeu.Releve> prend = VeilleJeu.PrendPourTest ?? VeilleJeu.Prend;
            try
            {
                System.Threading.Tasks.Task.Run(() =>
                {
                    bool rendu = false;
                    try
                    {
                        VeilleJeu.Releve r = prend();
                        try { JournalJeu.Tick(r); } catch (Exception ex) { JournalTechnique.Echec("JournalJeu.Tick", ex); }
                        if (!IsDisposed && IsHandleCreated)
                        {
                            BeginInvoke((Action)(() => { try { Applique(r); } finally { System.Threading.Interlocked.Exchange(ref _veille, 0); } }));
                            rendu = true;
                        }
                    }
                    catch (ObjectDisposedException) { }
                    catch (InvalidOperationException) { }   // fenêtre détruite pendant le relevé
                    catch (Exception ex) { JournalTechnique.Echec("DashboardForm.AutoTimer", ex); }
                    finally { if (!rendu) System.Threading.Interlocked.Exchange(ref _veille, 0); }
                });
            }
            catch { System.Threading.Interlocked.Exchange(ref _veille, 0); }
        }

        private void Applique(VeilleJeu.Releve r)
        {
            if (IsDisposed || r == null) return;
            try
            {
                bool wanted = r.PleinEcran;
                if (wanted != Native.TimerActive) Native.SetTimer1ms(wanted);

                bool knownGame = r.JeuConnu != null;

                // Animations coupées quand un jeu tourne (plein écran, jeu connu, ou Mode Jeu actif).
                bool anyGame = wanted || knownGame;
                try { anyGame = anyGame || GameBoost.IsActive; } catch { }
                try { AnimSettings.SetGameRunning(anyGame); } catch { }

                // MODE JEU AUTO : suspend les services de fond quand un jeu démarre, les relance
                // quand il se ferme. PROFIL PAR JEU : cœurs préférés, priorité Haute, plan
                // Performances le temps de la partie. Les deux reçoivent le relevé déjà pris.
                try { AutoJeu.Tick(Log, null, r); } catch { }
                try { ProfilJeu.Tick(Log, r); } catch { }

                // Viseur AUTO en jeu : affiché dès qu'un jeu tourne (jeu connu ou plein écran), retiré au bureau.
                if (Crosshair.AutoGameEnabled)
                    Crosshair.AutoTick(knownGame || wanted, knownGame || wanted);
            }
            catch { }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            // Ctrl+Alt par défaut (et non Ctrl+Maj comme Cortex) : Ctrl+Maj+F et Ctrl+Maj+C servent déjà
            // dans les navigateurs et les éditeurs. Chaque raccourci se change dans Outils avancés → ONYX → Raccourcis.
            List<string> echecs = InscritRaccourcis();
            if (echecs.Count > 0) Log("Raccourcis pris par une autre application : " + string.Join(", ", echecs) + ". Change-les dans Outils avancés → ONYX → Raccourcis clavier.", 1);
        }

        // Ordre de Raccourcis.Action : Mode Jeu, Afficher, Compteur, Capture, Minuteur, remise à zéro du minuteur.
        private static readonly int[] HotkeyIds = { HotkeyId, HotkeyIdShow, HotkeyIdFps, HotkeyIdCapture, HotkeyIdMinuteur, HotkeyIdMinuteur0, HotkeyIdNix };
        private Raccourcis.Combo[] _raccourcis = ChargeRaccourcis();
        private readonly ToolStripMenuItem[] _trayRaccourcis = new ToolStripMenuItem[Raccourcis.Nombre];

        internal static Raccourcis.Combo[] ChargeRaccourcis()
        {
            try
            {
                string p = AppPaths.File("bt-raccourcis.txt");
                return Raccourcis.LitFichier(System.IO.File.Exists(p) ? System.IO.File.ReadAllText(p) : "");
            }
            catch { return Raccourcis.TousParDefaut(); }
        }

        internal Raccourcis.Combo[] RaccourcisActuels { get { return _raccourcis; } }

        /// <summary>Pendant la saisie d'un raccourci : sans ça, Windows avalerait la combinaison actuelle.</summary>
        internal void SuspendRaccourcis()
        {
            foreach (int id in HotkeyIds) try { UnregisterHotKey(Handle, id); } catch { }
        }

        internal List<string> ReprendRaccourcis() { return IsHandleCreated ? InscritRaccourcis() : new List<string>(); }

        /// <summary>Réinscrit les raccourcis ; rend ceux que Windows a refusés (déjà pris ailleurs).</summary>
        private List<string> InscritRaccourcis()
        {
            var echecs = new List<string>();
            for (int i = 0; i < HotkeyIds.Length; i++)
            {
                try { UnregisterHotKey(Handle, HotkeyIds[i]); } catch { }
                Raccourcis.Combo c = _raccourcis[i];
                if (c == null || c.Vide) continue;
                bool ok = false;
                try { ok = RegisterHotKey(Handle, HotkeyIds[i], c.Mods | MOD_NOREPEAT, (uint)c.Touche); } catch { }
                if (!ok) echecs.Add(Raccourcis.Texte(c));
            }
            return echecs;
        }

        /// <summary>Applique et enregistre de nouveaux raccourcis ; rend ceux que Windows a refusés.</summary>
        internal List<string> AppliqueRaccourcis(Raccourcis.Combo[] t)
        {
            _raccourcis = t ?? Raccourcis.TousParDefaut();
            try { System.IO.File.WriteAllText(AppPaths.File("bt-raccourcis.txt"), Raccourcis.EcritFichier(_raccourcis)); } catch { }
            List<string> echecs = IsHandleCreated ? InscritRaccourcis() : new List<string>();
            TexteMenuRaccourcis();
            return echecs;
        }

        private void TexteMenuRaccourcis()
        {
            string[] noms = { "▶ MODE JEU on/off", "Ouvrir ONYX", "Compteur FPS on/off", "Capture d’écran", "Minuteur : démarrer / pause", "Minuteur : remise à zéro", "Parler à NIX" };
            for (int i = 0; i < _trayRaccourcis.Length; i++)
                if (_trayRaccourcis[i] != null)
                    _trayRaccourcis[i].Text = noms[i] + (_raccourcis[i].Vide ? "" : "  (" + Raccourcis.Texte(_raccourcis[i]) + ")");
        }

        /// <summary>Ctrl+Alt+T — minuteur du compteur en jeu ; prévient s'il n'est pas visible.</summary>
        private void BasculeMinuteur()
        {
            try { string m = StatsOverlayManager.BasculeMinuteur(); if (m != null) Notifie("Minuteur", m); }
            catch { }
        }

        /// <summary>Ctrl+Alt+C — capture de l'écran du jeu, enregistrée dans le dossier Captures de Windows.</summary>
        private void CaptureEcranJeu()
        {
            CaptureEcran.Prend((chemin, erreur) =>
            {
                if (chemin != null) Notifie("Capture enregistrée", System.IO.Path.GetFileName(chemin) + " — dans " + System.IO.Path.GetDirectoryName(chemin) + " (Clips du jeu)");
                else Notifie("Capture impossible", erreur ?? "erreur inconnue");
            });
        }

        // Hide()/Show() (zone de notification) ne déclenchent pas OnVisibleChanged ici : seul
        // SetVisibleCore passe à coup sûr.
        protected override void SetVisibleCore(bool value)
        {
            base.SetVisibleCore(value);
            WebVisible(value);
            try { if (_current >= 0 && _current < _pages.Length && _pages[_current] != null) _pages[_current].OnFenetreVisible(value); } catch { }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HotkeyId) ToggleBoost();
            if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HotkeyIdShow) ToggleShell();
            if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HotkeyIdFps) ToggleOverlay();
            if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HotkeyIdCapture) CaptureEcranJeu();
            if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HotkeyIdMinuteur) BasculeMinuteur();
            if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HotkeyIdMinuteur0) { try { StatsOverlayManager.RemetMinuteur(); } catch { } }
            if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HotkeyIdNix) AppelleNix();
            if (m.Msg == 0x007E) DisplayInfo.OublieModes();   // WM_DISPLAYCHANGE : écran changé, modes à relire
            if (CadreWeb(ref m)) return;
            base.WndProc(ref m);
        }

        /// <summary>Ctrl+Alt+O — global : ramène ONYX au premier plan, ou le range dans la zone de
        /// notification s'il est déjà visible. Utilisable même pendant un jeu en fenêtré.</summary>
        /// <summary>Raccourci choisi par le joueur : ONYX passe devant avec la palette de NIX ouverte ; la même touche la referme.</summary>
        private void AppelleNix()
        {
            bool devant = Visible && WindowState != FormWindowState.Minimized && ActiveForm == this;
            if (!devant) RestoreFromTray();
            if (_webActif && !_console) EvenementWeb("palette", devant ? null : (object)true);
            else ShowPage(InterfaceWeb.PageCopilote);
        }

        private void ToggleShell()
        {
            try
            {
                if (Visible && WindowState != FormWindowState.Minimized) { Hide(); _tray.Visible = true; }
                else RestoreFromTray();
            }
            catch { }
        }

        private void Cleanup()
        {
            try { JournalJeu.PartieClose -= BilanPartie; JournalJeu.Change -= ComptePartie; ProgressionMachine.Gagne -= OnProgression; JournalJeu.PartieClose -= FermeLanceur.PartieClose; FermeLanceur.Ferme -= FinSteam; JournalJeu.Termine(); } catch { }
            try { BadgeStore.OnNewBadge -= OnNewBadge; } catch { }
            try { UnregisterHotKey(Handle, HotkeyId); } catch { }
            try { UnregisterHotKey(Handle, HotkeyIdShow); } catch { }
            try { UnregisterHotKey(Handle, HotkeyIdFps); } catch { }
            try { UnregisterHotKey(Handle, HotkeyIdCapture); } catch { }
            try { if (GameBoost.IsActive) GameBoost.Deactivate(delegate (string a, int b) { }); } catch { }
            // Plan d'alimentation d'origine rétabli tout de suite (sinon : au lancement suivant).
            try { ProfilJeu.Arrete(null); } catch { }
            // La recherche de réseaux ne doit JAMAIS survivre à l'app : sans elle, la carte ne se
            // reconnecte pas toute seule. Rétabli ici, et de nouveau au lancement si on meurt avant.
            try { if (WifiScan.GeleeParNous() != null) WifiScan.Degeler(null); } catch { }
            try { Native.SetTimer1ms(false); } catch { }
            try { Crosshair.Hide(); } catch { }
            try { StatsOverlayManager.Hide(); } catch { }
            try { if (_sysTimer != null) _sysTimer.Stop(); } catch { }
            try { if (_precree != null) _precree.Stop(); } catch { }
            try { if (_rattrapage != null) { _rattrapage.Stop(); _rattrapage.Dispose(); _rattrapage = null; } } catch { }
            try { if (_tray != null) { _tray.Visible = false; _tray.Dispose(); } } catch { }
            _webActif = false; LibereWeb();
        }

        /// <summary>Y maximal utilisable par une page (plus de mascotte : plein cadre).</summary>
        public int ContentBottom(int margin) { return (_webActif ? _host.Height : ClientSize.Height) - margin; }

        private int _headerToolsH;   // hauteur de la rangée d'outils sous le titre (0 si la page n'en a pas)

        /// <summary>Y de départ du contenu d'une page : sous la bande de titre ET sous la rangée
        /// d'outils (chips) quand elle existe. Miroir de ContentBottom, pour intégrer ces outils
        /// dans l'en-tête sans chevaucher le contenu.</summary>
        public int ContentTop(int baseTop) { return baseTop + _headerToolsH; }

        /// <summary>X maximal utilisable par du contenu (plus de mascotte : plein cadre).</summary>
        public int ContentRight(int margin) { return (_webActif ? _host.Width : ClientSize.Width) - margin; }

        private void SetDark() { Dwm.Darken(this); }

        public void Log(string m, int l) { }

        // ------------------------------------------------------------------
        //  Barre laterale
        // ------------------------------------------------------------------
        // Barre latérale repliable : étroite (icônes seules) ou large (icônes + libellés).
        private const int RailNarrow = 66, RailWide = 224, BrandH = 88, ProfileH = 64;
        private readonly Label[] _navSections = new Label[3];
        private bool _railOpen;
        private Panel _railBrand, _railProfile;

        private void BuildRail()
        {
            _rail = new BufferedPanel();
            // NON docké, volontairement : la barre se SUPERPOSE au contenu quand elle s'ouvre au
            // lieu de le pousser. Avec Dock=Left, animer la largeur forçait Windows à recalculer la
            // mise en page de toute la fenêtre — donc de la page Jeux et de ses dizaines de tuiles —
            // à CHAQUE image : c'était l'origine du lag. En superposition, rien d'autre ne bouge.
            _rail.Dock = DockStyle.None;
            _rail.SetBounds(0, 0, RailNarrow, Math.Max(200, ClientSize.Height));
            _rail.BackColor = FpsUi.RailBg;
            _repere = new Glissade(ImageRepere);
            _rail.Paint += (s, e) => { DessineRepere(e.Graphics, RepereActuel()); using (var pen = new Pen(FpsUi.Border)) e.Graphics.DrawLine(pen, _rail.Width - 1, 0, _rail.Width - 1, _rail.Height); };

            // --- Haut : marque + avatar. Un clic replie/déplie tout le menu. ---
            _railBrand = new BufferedPanel { Dock = DockStyle.Top, Height = BrandH, BackColor = FpsUi.RailBg, Cursor = Cursors.Hand };
            _railBrand.Paint += (s, e) =>
            {
                var gr = e.Graphics;
                gr.SmoothingMode = SmoothingMode.AntiAlias;
                gr.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                int mw = 34, mx = _railOpen ? 16 : (_railBrand.Width - mw) / 2;
                Logo.Draw(gr, new RectangleF(mx, (BrandH - mw) / 2f, mw, mw), FpsUi.Gold, false);
                if (_railOpen)
                {
                    // Logotype vectoriel partagé avec les icônes et les exports.
                    Logo.DrawWordmark(gr, new RectangleF(mx + mw + 12, 27, 96, 22), FpsUi.Gold);
                    TextRenderer.DrawText(gr, "WINDOWS / GAMING", FpsUi.Tiny, new Point(mx + mw + 12, 56), FpsUi.Dim,
                        TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                    TextRenderer.DrawText(gr, _railPinned ? "‹" : "+", FpsUi.H2,
                        new Rectangle(_railBrand.Width - 29, 28, 22, 28), FpsUi.Gold,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }
            };
            // La barre s'ouvre au survol ; le clic sur la marque l'ÉPINGLE (elle reste ouverte).
            _railBrand.Click += (s, e) =>
            {
                _railPinned = !_railPinned;
                if (_railPinned) { SetRail(true); if (_railHover != null) _railHover.Stop(); }
                else { if (_railHover != null) _railHover.Stop(); SetRail(false); }
                _railBrand.Invalidate();
            };
            var brandTip = new ToolTip();
            brandTip.SetToolTip(_railBrand, "Survol : ouvrir le menu · Clic : épingler / fermer · Ctrl+B : ouvrir / fermer");
            _rail.Controls.Add(_railBrand);

            // --- Bas : bloc profil (mène à « Mon compte »). ---
            _railProfile = new BufferedPanel { Dock = DockStyle.Bottom, Height = ProfileH, BackColor = FpsUi.RailBg, Cursor = Cursors.Hand };
            _railProfile.Paint += (s, e) => PaintProfile(e.Graphics);
            _railProfile.Click += (s, e) => OpenDialog(new AccountForm());   // Mon compte
            var profTip = new ToolTip(); profTip.SetToolTip(_railProfile, "Mon compte");
            _rail.Controls.Add(_railProfile);

            // --- Langue : toujours visible, dans sa propre langue. ---
            _railLangue = new BufferedPanel { Dock = DockStyle.Bottom, Height = LangueH, BackColor = FpsUi.RailBg, Cursor = Cursors.Hand,
                TabStop = true, TabIndex = 90, AccessibleRole = AccessibleRole.PushButton, AccessibleName = "Langue / Language" };
            _railLangue.Paint += (s, e) => TextRenderer.DrawText(e.Graphics, _railOpen ? LangueMachine.Nom(LangueMachine.Actuelle) + "  ▾" : LangueMachine.Actuelle.ToUpperInvariant(),
                FpsUi.Small, _railOpen ? new Rectangle(23, 0, _railLangue.Width - 28, LangueH) : new Rectangle(0, 0, _railLangue.Width, LangueH), _railLangue.Focused ? FpsUi.Gold : FpsUi.Dim,
                (_railOpen ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter) | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            _railLangue.Click += (s, e) => MenuLangue();
            _railLangue.PreviewKeyDown += (s, e) => { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) MenuLangue(); };
            _railLangue.GotFocus += (s, e) => _railLangue.Invalidate(); _railLangue.LostFocus += (s, e) => _railLangue.Invalidate();
            new ToolTip().SetToolTip(_railLangue, "Langue / Language");
            _rail.Controls.Add(_railLangue);

            string[] glyphs = { "🏠", "🚀", "🎮", "💉", "🧪", "🏆", "🩺", "⚙", "💽", "🏷", "📰", "🧰" };
            string[] tips = PageDemarrage.Noms;
            // Icône de chaque page : les numéros de NavIcons ne suivent pas ceux des pages à partir de 9.
            int[] icones = { 0, 1, 2, 3, 4, 5, 6, 7, 8, NavIcons.BonsPlans, NavIcons.Actus, NavIcons.Outils };
            for (int i = 0; i < glyphs.Length; i++)
            {
                var cell = new NavCell(glyphs[i], tips[i]);
                cell.IconId = icones[i];      // icône vectorielle (NavIcons)
                int idx = i;
                cell.Click += (s, e) => ShowPage(idx);
                cell.Repere = RepereActuel;
                _nav.Add(cell);
                _rail.Controls.Add(cell);
            }

            string[] sections = { "WINDOWS", "GAMING", "DÉCOUVRIR" };
            for (int i = 0; i < sections.Length; i++)
            {
                _navSections[i] = FpsUi.Text(sections[i], FpsUi.Tiny, FpsUi.Dim2);
                _navSections[i].AutoSize = false;
                _rail.Controls.Add(_navSections[i]);
            }

            LayoutRail();
            HookRailHover(_rail);   // ouverture automatique dès que le curseur arrive
        }

        private Anim.Handle _railAnim;

        // Repère de la page ouverte : un seul, qui glisse d'une cellule à l'autre. Les cellules sont opaques :
        // chacune dessine la partie du repère qui passe sur elle, et la barre celle qui passe entre deux.
        private Glissade _repere;
        private int _repereVers = -1;
        private Rectangle _repereDe, _repereVu;

        private Rectangle RepereActuel()
        {
            if (_repereVers < 0) return Rectangle.Empty;
            Rectangle a = _nav[_repereVers].Bounds;
            float p = _repere.Valeur;
            return new Rectangle(a.X, Mouvement.Entre(_repereDe.Y, a.Y, p), a.Width, Mouvement.Entre(_repereDe.Height, a.Height, p));
        }

        private void ImageRepere()
        {
            Rectangle r = RepereActuel();
            _rail.Invalidate(_repereVu.IsEmpty ? r : Rectangle.Union(_repereVu, r), true);
            _repereVu = r;
        }

        private void PlaceRepere(int idx)
        {
            if (idx == _repereVers) return;
            bool premier = _repereVers < 0;
            _repereDe = premier ? _nav[idx].Bounds : RepereActuel();   // en plein trajet : repart d'où il est
            _repereVers = idx;
            _repere.Pose(0f);
            if (premier) { _repere.Pose(1f); ImageRepere(); }
            else _repere.Vers(1f, Mouvement.Apparait);
        }

        internal static void DessineRepere(Graphics g, Rectangle r)
        {
            if (r.IsEmpty) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = FpsUi.Round(new RectangleF(r.X + 5f, r.Y + 2f, r.Width - 10f, r.Height - 4f), 7f))
            using (var br = new SolidBrush(FpsUi.Accent(26))) g.FillPath(br, path);
            using (var pen = new Pen(FpsUi.Gold, 2f)) g.DrawLine(pen, r.X + 6, r.Y + 10, r.X + 6, r.Bottom - 10);
        }

#if BTTEST
        internal Panel RailPourTest { get { return _rail; } }
        internal void RepereA(float p) { _repereDe = _nav[0].Bounds; _repere.Pose(p); ImageRepere(); }
        internal bool RepereEnPlace(int idx) { return _repereVers == idx && RepereActuel() == _nav[idx].Bounds; }
        internal bool RailPleinApres(bool ouvert, Action<int> attend)
        {
            _railPinned = ouvert; SetRail(ouvert); attend(500);
            return _rail.Width == (ouvert ? RailWide : RailNarrow);
        }
        internal void PreviewNavigation(bool open)
        {
            int contentWidth = _host.Width;
            _railPinned = open;
            if (_railHover != null) _railHover.Stop();
            SetRail(open);
            if (_rail.Width != (open ? RailWide : RailNarrow) || _host.Width != contentWidth)
                throw new InvalidOperationException("Le menu doit se déplier sans déplacer la page.");
            foreach (NavCell cell in _nav)
                if (cell.Bottom > _rail.Height - ProfileH) throw new InvalidOperationException("Navigation hors du cadre.");
        }
#endif

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.F11 || (keyData == Keys.Escape && _console && !_railOpen))
            {
                BasculeConsole();
                return true;
            }
            if (_webActif && !_console && (keyData == (Keys.Control | Keys.K) || keyData == (Keys.Control | Keys.B)))
            {
                EvenementWeb(keyData == (Keys.Control | Keys.K) ? "palette" : "rail", null);
                return true;
            }
            if (keyData == (Keys.Control | Keys.B) || (keyData == Keys.Escape && _railOpen))
            {
                _railPinned = keyData != Keys.Escape && !_railOpen;
                if (_railHover != null) _railHover.Stop();
                SetRail(_railPinned);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        /// <summary>
        /// Replie / déplie la barre avec une transition fluide.
        /// </summary>
        /// <remarks>
        /// La transition respecte les préférences d'animation et le mode jeu. Quand les effets
        /// sont désactivés, le menu prend immédiatement sa largeur finale.
        /// </remarks>
        private void ToggleRail() { SetRail(!_railOpen); }

        /// <summary>Ouvre/ferme la barre (sans effet si elle est déjà dans l'état demandé).</summary>
        private void SetRail(bool open)
        {
            if (_railOpen == open) return;
            _railOpen = open;
            foreach (NavCell c in _nav) c.Expanded = _railOpen;

            int de = _rail.Width, vers = _railOpen ? RailWide : RailNarrow;
            if (_railAnim != null) _railAnim.Cancelled = true;
            _railAnim = Anim.Tween(_railOpen ? Mouvement.Apparait : Mouvement.Disparait, p =>
            {
                if (IsDisposed) return;
                _rail.SuspendLayout();
                _rail.Width = Mouvement.Entre(de, vers, p);
                LayoutRail();
                _rail.ResumeLayout(true);
            });
        }

        // ------------------------------------------------------------------
        //  Ouverture au survol (avec épinglage possible)
        // ------------------------------------------------------------------
        private Timer _railHover;
        private bool _railPinned;

        /// <summary>Le curseur arrive sur la barre : on l'ouvre.</summary>
        /// <remarks>
        /// La FERMETURE est détectée par un timer léger, pas par MouseLeave : ce dernier se
        /// déclenche aussi quand on passe simplement d'un item à l'autre (chaque NavCell est un
        /// contrôle distinct), ce qui refermerait la barre en permanence. Le timer ne tourne que
        /// pendant que la barre est ouverte.
        /// </remarks>
        private void RailHoverIn()
        {
            if (_railPinned) return;
            SetRail(true);
            if (_railHover == null)
            {
                _railHover = new Timer();
                _railHover.Interval = 130;
                _railHover.Tick += RailHoverTick;
            }
            _railHover.Start();
        }

        private void RailHoverTick(object sender, EventArgs e)
        {
            if (_railPinned) { _railHover.Stop(); return; }
            Point p;
            try { p = _rail.PointToClient(Cursor.Position); }
            catch { return; }
            if (_rail.ClientRectangle.Contains(p)) return;   // curseur toujours sur la barre
            _railHover.Stop();
            SetRail(false);
        }

        /// <summary>Branche le survol sur la barre ET tous ses enfants (ils masquent le parent).</summary>
        private void HookRailHover(Control c)
        {
            c.MouseEnter += (s, e) => RailHoverIn();
            foreach (Control k in c.Controls) HookRailHover(k);
        }

        /// <summary>Place les items selon la largeur courante (marque en haut, profil en bas).</summary>
        private void LayoutRail()
        {
            if (_rail == null) return;
            int cellW = Math.Max(48, _rail.Width - 18);
            int y = BrandH + 4;
            // Les icônes gardent leur position pendant l'ouverture : seule la largeur change.
            int sectionH = 22;
            int dispo = _rail.Height - BrandH - 8 - ProfileH - LangueH - 48 - sectionH * 3;
            int pas = _nav.Count == 0 ? 42 : Math.Max(28, Math.Min(44, dispo / (_nav.Count - 1)));
            int[][] groups = { new[] { 0, 1, 7, 3, 8 }, new[] { 2, 4, 6 }, new[] { 9, 10, 5 } };
            int tab = 0;
            for (int group = 0; group < groups.Length; group++)
            {
                if (_navSections[group] != null)
                {
                    _navSections[group].Visible = _railOpen;
                    _navSections[group].SetBounds(23, y + 4, cellW - 20, 18);
                }
                y += sectionH;
                foreach (int idx in groups[group])
                {
                    if (idx >= _nav.Count) continue;
                    _nav[idx].SetBounds(9, y, cellW, pas - 4);
                    _nav[idx].TabIndex = tab++;
                    y += pas;
                }
            }
            // Seule sous les groupes : elle ouvre tout, elle n'appartient à aucun.
            if (_nav.Count > PageOutilsIdx)
            {
                _nav[PageOutilsIdx].SetBounds(9, y + 4, cellW, 44);
                _nav[PageOutilsIdx].TabIndex = tab;
            }
            if (_railBrand != null) _railBrand.Invalidate();
            if (_railProfile != null) _railProfile.Invalidate();
            if (_railLangue != null) _railLangue.Invalidate();
        }

        private const int LangueH = 30;
        private BufferedPanel _railLangue;

        private void MenuLangue()
        {
            ContextMenuStrip m = LangueMachine.MenuLangues(code =>
            {
                try { LangueMachine.Choisit(code); }
                catch (Exception ex) { MessageBox.Show(this, "La langue n'a pas pu être enregistrée : " + ex.Message, "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                if (MessageBox.Show(this, code == "en" ? "ONYX must restart to switch to English. Restart now?" : "ONYX doit redémarrer pour passer en français. Redémarrer maintenant ?",
                    "ONYX", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                Program.Relancer = true;
                Close();
            });
            m.Closed += (s, e) => { try { BeginInvoke((Action)m.Dispose); } catch { } };   // fenêtre déjà fermée : rien à libérer
            if (_webActif) m.Show(Cursor.Position);
            else m.Show(_railLangue, new Point(8, 0), ToolStripDropDownDirection.AboveRight);
        }

        // Bloc profil : pastille + nom + badge courant (façon « carte de membre »).
        private void PaintProfile(Graphics gr)
        {
            gr.SmoothingMode = SmoothingMode.AntiAlias;
            gr.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            int d = 34, x = _railOpen ? 16 : (_railProfile.Width - d) / 2, cy = (ProfileH - d) / 2;
            var circ = new RectangleF(x, cy, d, d);
            using (var br = new SolidBrush(FpsUi.Accent(30))) gr.FillEllipse(br, circ);
            using (var pen = new Pen(Color.FromArgb(120, FpsUi.Gold.R, FpsUi.Gold.G, FpsUi.Gold.B), 1.4f)) gr.DrawEllipse(pen, circ);
            Logo.Draw(gr, new RectangleF(x + 7, cy + 7, d - 14, d - 14), FpsUi.Gold, false);

            if (!_railOpen) return;

            int tx = x + d + 12, tw = _railProfile.Width - tx - 26;
            TextRenderer.DrawText(gr, "Joueur ONYX", FpsUi.Small, new Rectangle(tx, cy - 1, tw, 18), FpsUi.Ink,
                TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(gr, "Mon compte", FpsUi.Tiny, new Rectangle(tx, cy + 16, tw, 16), FpsUi.Dim,
                TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(gr, "›", FpsUi.H3, new Rectangle(_railProfile.Width - 24, 0, 20, ProfileH), FpsUi.Dim,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        // ------------------------------------------------------------------
        //  Navigation par pages
        // ------------------------------------------------------------------
        // ------------------------------------------------------------------
        //  Mode console : Mes jeux en plein écran, sans barre ni bordure, à la manette
        // ------------------------------------------------------------------
        private const int PageJeuxIdx = 2;
        private bool _console;
        private FormBorderStyle _avantBord;
        private FormWindowState _avantEtat;
        private Rectangle _avantBornes;
        private Padding _avantMarge;

        /// <summary>Déclenché après chaque entrée ou sortie du mode console.</summary>
        public event Action ConsoleChange;
        public bool ModeConsole { get { return _console; } }

        /// <summary>
        /// Entre dans le mode console (Mes jeux sur tout l'écran) ou en sort. Rien n'est changé dans
        /// Windows : seule la fenêtre d'ONYX perd sa bordure et la barre de navigation, puis les
        /// retrouve à l'identique. F11, Échap, le bouton Menu de la manette ou le bouton de la page.
        /// </summary>
        public void BasculeConsole()
        {
            if (_pleinWeb) return;   // une partie de visée occupe déjà tout l'écran
            if (!_console)
            {
                _avantBord = FormBorderStyle; _avantEtat = WindowState; _avantMarge = Padding;
                _avantBornes = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                ShowPage(PageJeuxIdx);
                if (_current != PageJeuxIdx) return;   // page impossible à ouvrir : rien ne change
                _console = true;
                if (_railOpen) { _railPinned = false; SetRail(false); }
                SuspendLayout();
                _rail.Visible = false;
                Padding = Padding.Empty;
                if (WindowState != FormWindowState.Normal) WindowState = FormWindowState.Normal;
                FormBorderStyle = FormBorderStyle.None;
                Bounds = Screen.FromControl(this).Bounds;
                ResumeLayout(true);
                if (Visible) Activate();
            }
            else
            {
                _console = false;
                SuspendLayout();
                FormBorderStyle = _avantBord;
                Bounds = _avantBornes;
                if (_avantEtat == FormWindowState.Maximized) WindowState = FormWindowState.Maximized;
                Padding = _avantMarge;
                _rail.Visible = true;
                ResumeLayout(true);
            }
            ConsoleEtWeb();
            Action h = ConsoleChange;
            if (h != null) h();
        }

        public void ShowPage(int idx)
        {
            if (idx < 0 || idx >= _pages.Length) return;
            if (_console && idx != PageJeuxIdx) BasculeConsole();   // une autre page : retour à la fenêtre normale
            if (MontreDansLeWeb(idx)) return;
            _dernierePage = Environment.TickCount64;

            if (_pages[idx] == null)
            {
                try { _pages[idx] = CreatePage(idx); }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Impossible d'ouvrir cette page :\n\n" + ex.Message,
                        "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
            }
            for (int i = 0; i < _nav.Count; i++) _nav[i].Active = (i == idx);
            FpsPage page = _pages[idx];
            int prev = _current;

            // L'échange réel (masquer l'ancienne, montrer la nouvelle) est encapsulé pour pouvoir
            // le jouer SOUS un cross-fade quand on passe d'une page à une autre.
            Action commit = delegate
            {
                if (_webActif && !_console) PlacePageNative();   // la page prend tout de suite sa vraie taille
                _host.SuspendLayout();
                if (prev >= 0 && _pages[prev] != null) _pages[prev].Visible = false;
                if (!_host.Controls.Contains(page))
                {
                    // Masquée et déjà à sa taille : sinon Windows crée tous ses contrôles au mauvais endroit,
                    // puis les déplace un par un (jusqu'à 180 ms sur une page chargée).
                    page.Visible = false; page.Bounds = _host.DisplayRectangle;
                    _host.Controls.Add(page);
                }
                page.Visible = true;
                page.BringToFront();
                RenderPageTools(page.Tools);                              // barre d'outils du bas selon la page
                if (_pageToolBar != null) _pageToolBar.BringToFront();    // garde son edge en bas (la page Fill rétrécit au-dessus)
                _host.ResumeLayout();
                _current = idx;
                try { page.OnShown(); } catch { }
            };

            commit();   // échange instantané (le cross-fade par capture flashait en noir sur certains GPU)
            if (_webActif) { PlacePageNative(); EvenementWeb("vue", InterfaceWeb.VueDe(idx)); return; }
            PlaceRepere(idx);   // après l'échange : construire la page bloque le fil, le trajet sauterait
        }

        // Rebuild la barre d'outils partagée (bas de _host) pour la page courante ; masquée si
        // la page n'a pas d'outils (Dashboard, Collection, Copilote, Système).
        private void RenderPageTools(FpsPage.ToolItem[] tools)
        {
            if (_pageToolBar == null) return;
            _pageToolBar.SuspendLayout();
            var old = new System.Collections.Generic.List<Control>();
            foreach (Control c in _pageToolBar.Controls) old.Add(c);
            _pageToolBar.Controls.Clear();
            foreach (Control c in old) { try { c.Dispose(); } catch { } }

            if (tools == null || tools.Length == 0)
            {
                _headerToolsH = 0;
                _pageToolBar.Visible = false;
                _pageToolBar.ResumeLayout();
                return;
            }
            foreach (FpsPage.ToolItem t in tools)
            {
                var b = new PillButton(t.Label);
                b.Height = 30; b.FitWidth(); b.Margin = new Padding(0, 0, 8, 0);
                Action act = t.Act;
                b.Click += (s, e) => { try { if (act != null) act(); } catch { } };
                _pageToolBar.Controls.Add(b);
            }
            _headerToolsH = 44;                 // réserve la bande sous le titre (Host.ContentTop)
            PositionPageTools();
            _pageToolBar.Visible = true;
            _pageToolBar.BringToFront();
            _pageToolBar.ResumeLayout();
        }

        // Place la rangée d'outils juste SOUS la bande de titre (sous-titre à ~y64), pleine largeur.
        internal void SetPageToolsVisible(bool visible)
        {
            if (_pageToolBar != null) _pageToolBar.Visible = visible && _headerToolsH > 0;
        }

        private void PositionPageTools()
        {
            if (_pageToolBar == null || _host == null) return;
            _pageToolBar.SetBounds(34, 84, Math.Max(200, _host.ClientSize.Width - 54), 34);
        }

        /// <summary>Pastille chiffrée de la cellule « Bons plans » (0 l'efface). Appelable depuis n'importe quel thread.</summary>
        public void SignaleBonsPlans(int nombre)
        {
            if (InvokeRequired)
            {
                try { BeginInvoke((Action)(() => SignaleBonsPlans(nombre))); } catch { }
                return;
            }
            try { if (_nav.Count > PageBonsPlansIdx) _nav[PageBonsPlansIdx].Badge = Math.Max(0, nombre); } catch { }
            EvenementWeb("nouvelles", null);
        }

        /// <summary>
        /// Notification Windows (centre de notifications), repli sur la bulle de la zone de
        /// notification si le toast échoue — même modèle que les alertes de la veille système.
        /// Appelable depuis n'importe quel thread.
        /// </summary>
        public void Notifie(string titre, string texte)
        {
            if (InvokeRequired)
            {
                try { BeginInvoke((Action)(() => Notifie(titre, texte))); } catch { }
                return;
            }
            try
            {
                if (!WinToast.Show(titre, texte))
                {
                    Bulle(titre, texte, 10000, null);
                }
            }
            catch { }
        }

        private FpsPage CreatePage(int idx)
        {
            FpsPage p;
            switch (idx)
            {
                case 0: p = new PageDashboard(this); break;
                case 1: p = new PageOptimisations(this); break;
                case 2: p = new PageGames(this); break;
                case 3: p = new PageCheckup(this); break;
                case 4: p = new PageLab(this); break;
                case 5: p = new PageCollection(this); break;
                case 6: p = new PageConsultation(this); break;
                case 7: p = new PageSystem(this); break;
                case 8: p = new PageStorage(this); break;
                case PageBonsPlansIdx: p = new PageBonsPlans(this); break;
                case PageActusIdx: p = new PageActus(this); break;
                case PageOutilsIdx: p = new PageOutils(this); break;
                default: p = new PageDashboard(this); break;
            }
            try { AttachPageTools(p, idx); } catch { }
            return p;
        }

        // Barre d'outils EN BAS des pages de contenu : les outils avancés de la catégorie
        // correspondante, directement sur la page (en plus de la page Outils avancés, qui reste exhaustive).
        // Le rangement colle au rail : Optimisations / Jeux / Check Up+ / Laboratoire.
        private void AttachPageTools(FpsPage p, int idx)
        {
            switch (idx)
            {
                case 1: // Optimisations
                    p.SetTools(
                        Tool("🛠 Optimiseur complet", () => OpenDialog(new MainForm())),
                        Tool("⚡ Configuration automatique", () => OpenDialog(new AutoConfigForm(Log))),
                        Tool("🔁 Restauration", () => OpenDialog(new RestoreForm(Log))));
                    break;
                case 2: // Jeux : un seul bouton « Outils », mêmes noms que dans la page Outils avancés
                    p.SetMenuOutils(
                        Tool("Boost par jeu", () => OpenDialog(new GamesForm(Log))),
                        Tool("Réglages du Mode Jeu", () => OpenDialog(new GameModeForm(Log))),
                        Tool("Priorité par jeu", () => OpenDialog(new GameProfileForm(Log))),
                        null,
                        Tool("Réparer un lanceur de jeux", () => OpenDialog(new LauncherFixForm(Log))),
                        Tool("Boutique du jeu vide", () => OpenDialog(new ShopFixForm(Log))),
                        Tool("Prérequis automatiques", () => OpenDialog(new AutoInstallForm(Log))),
                        Tool("Bibliothèques et applis de jeu", () => OpenDialog(new LibsForm(Log))));
                    break;
                // Bilan & santé : diagnostics et entretien intégrés à PageCheckup.
                case 8: // Stockage
                    p.SetMenuOutils(
                        Tool("Gros fichiers", () => OpenDialog(new StorageFilesForm(Log, null))),
                        Tool("Nettoyage du disque", () => OpenDialog(new CleanupForm(Log))),
                        Tool("Nettoyage par application", () => OpenDialog(new Winapp2Form(Log))),
                        Tool("Jeux dormants", () => OpenDialog(new DormantGamesForm(Log))),
                        null,
                        Tool("Santé des disques", () => OpenDialog(new DiskForm(Log))),
                        Tool("Entretien du PC", () => OpenDialog(new MaintenanceForm(Log))));
                    break;
                // Laboratoire : ses outils sont désormais INTÉGRÉS EN CARTES dans la page
                // (PageLab.Build) — donc pas de barre en bas ici (sinon doublon).
                // Page Système : elle a déjà ses propres contrôles en bas (nettoyeur RAM) et ses
                // boutons en haut ; ses outils restent dans Outils avancés pour ne rien chevaucher.
            }
        }

        private static FpsPage.ToolItem Tool(string label, Action act) { return new FpsPage.ToolItem(label, act); }

        /// <summary>
        /// Dit exactement ce qui part, sans enrobage. Une case à cocher ne vaut consentement que
        /// si la personne peut savoir ce qu'elle coche — et le mot « anonyme » est ici abusif :
        /// l'identifiant est stable, donc pseudonyme. On l'écrit.
        /// </summary>
        private void ExpliqueAudience()
        {
            string url = Audience.PointDeCollecte;
            MessageBox.Show(this,
                "Une fois par jour au maximum, ONYX envoie TROIS informations :\n\n"
                + "  · un identifiant de machine, haché — impossible de remonter jusqu'à toi,\n"
                + "    mais stable, donc deux envois de ce PC se ressemblent ;\n"
                + "  · la version d'ONYX installée ;\n"
                + "  · le numéro de version de Windows.\n\n"
                + "C'est tout. Ni ton nom, ni celui de ta machine, ni tes jeux, ni ton matériel, "
                + "ni ce que tu fais dans l'application.\n\n"
                + "À quoi ça sert : savoir combien de personnes utilisent ONYX et quelles versions "
                + "sont installées, pour ne pas casser celles qui servent encore.\n\n"
                + "Tu peux couper l'envoi à tout moment : Outils avancés → ONYX → « Statistiques anonymes ».\n\n"
                + (url.Length == 0
                    ? "État actuel : aucun point de collecte configuré — ONYX n'envoie RIEN."
                    : "Destination : " + url),
                "Ce que les statistiques envoient", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        public void OpenDialog(Form f)
        {
            try { AnimFx.HookDialog(f); using (f) f.ShowDialog(this); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        public void Goto(int idx) { ShowPage(idx); }

        /// <summary>Page déjà créée à cet index (ou null) — pour le harnais de test visuel.</summary>
        /// <summary>
        /// Crée, au repos et par tranches de 8 ms au plus, les handles manquants des pages masquées,
        /// pour que leur réaffichage ne paie pas la création de centaines de fenêtres d'un coup.
        /// </summary>
        private long _dernierePage;

        internal void PrecreeHandles()
        {
            if (!Visible || WindowState == FormWindowState.Minimized || IsDisposed) return;
            // Pas pendant l'arrivée sur une page : elle a la main sur ses premières peintures.
            if (Environment.TickCount64 - _dernierePage < 500) return;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                foreach (FpsPage page in _pages)
                    if (page != null && !page.IsDisposed && !page.Visible && page.IsHandleCreated && Precree(page, sw)) return;
            }
            catch (InvalidOperationException) { }   // collection modifiée pendant le parcours : reprise au tick suivant
        }

        private static bool Precree(Control parent, System.Diagnostics.Stopwatch sw)
        {
            foreach (Control c in parent.Controls)
            {
                if (c.IsDisposed) continue;
                if (!c.IsHandleCreated) { IntPtr h = c.Handle; if (sw.ElapsedMilliseconds >= 8) return true; }
                if (c.HasChildren && Precree(c, sw)) return true;
            }
            return false;
        }

        internal FpsPage PageAt(int idx) { return idx >= 0 && idx < _pages.Length ? _pages[idx] : null; }

        /// <summary>Génère un rapport de santé HTML (état + optimisations actives + matériel),
        /// l'enregistre sur le Bureau et l'ouvre dans le navigateur. Lecture seule, partageable.</summary>
        public void GenerateHealthReport()
        {
            Cursor = Cursors.WaitCursor;
            System.Threading.Tasks.Task.Run(() =>
            {
                string path = null, err = null;
                try
                {
                    string html = Report.BuildHtml(Catalog.All(), Hardware.Detect());
                    string dir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                    path = System.IO.Path.Combine(dir, "ONYX-rapport-sante.html");
                    System.IO.File.WriteAllText(path, html, new System.Text.UTF8Encoding(false));
                }
                catch (Exception ex) { err = ex.Message; }
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        Cursor = Cursors.Default;
                        if (path != null)
                        {
                            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true }); }
                            catch { MessageBox.Show(this, "Rapport enregistré sur le Bureau :\n" + path, "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Information); }
                        }
                        else MessageBox.Show(this, "Impossible de générer le rapport :\n\n" + err, "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }));
                }
                catch { }
            });
        }

        /// <summary>Exporte le profil : les IDs des optimisations ACTUELLEMENT actives, dans un
        /// fichier choisi (.dtg). Lecture seule — pour sauvegarder ou partager sa config.</summary>
        public void ExportProfile()
        {
            string file;
            using (var dlg = new SaveFileDialog { Filter = Langue.Filtre("Profil ONYX (*.dtg)|*.dtg"), FileName = "mon-profil-onyx.dtg", Title = Langue.T("Exporter mon profil d'optimisations") })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                file = dlg.FileName;
            }
            Cursor = Cursors.WaitCursor;
            System.Threading.Tasks.Task.Run(() =>
            {
                var ids = new System.Collections.Generic.List<string>();
                try { foreach (Tweak t in Catalog.All()) { bool? c = null; try { if (t.Check != null) c = t.Check(); } catch { } if (c == true) ids.Add(t.Id); } }
                catch { }
                string err = null;
                try { System.IO.File.WriteAllLines(file, ids); } catch (Exception ex) { err = ex.Message; }
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        Cursor = Cursors.Default;
                        if (err == null) MessageBox.Show(this, ids.Count + " optimisation(s) active(s) exportée(s) :\n" + file, "Profil exporté", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        else MessageBox.Show(this, "Échec de l'export :\n\n" + err, "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }));
                }
                catch { }
            });
        }

        /// <summary>Importe un profil (.dtg) et applique les optimisations qu'il liste, après
        /// confirmation. Une sauvegarde .reg automatique est faite avant application.</summary>
        public void ImportProfile()
        {
            string file;
            using (var dlg = new OpenFileDialog { Filter = Langue.Filtre("Profil ONYX (*.dtg)|*.dtg|Tous les fichiers|*.*"), Title = Langue.T("Importer un profil d'optimisations") })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                file = dlg.FileName;
            }
            var wanted = new System.Collections.Generic.HashSet<string>();
            try { foreach (string line in System.IO.File.ReadAllLines(file)) { string id = line.Trim(); if (id.Length > 0) wanted.Add(id); } }
            catch (Exception ex) { MessageBox.Show(this, "Lecture impossible :\n\n" + ex.Message, "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Error); return; }

            var list = new System.Collections.Generic.List<Tweak>();
            try { foreach (Tweak t in Catalog.All()) if (wanted.Contains(t.Id)) list.Add(t); } catch { }
            if (list.Count == 0) { MessageBox.Show(this, "Aucune optimisation reconnue dans ce fichier.", "Profil", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            if (MessageBox.Show(this, "Appliquer " + list.Count + " optimisation(s) de ce profil ?\n\nUne sauvegarde .reg automatique est réalisée avant.",
                "Importer un profil", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;

            Cursor = Cursors.WaitCursor;
            System.Threading.Tasks.Task.Run(() =>
            {
                string bilan;
                try { EngineResult r = Engine.Run(list, true, true, false, Log); bilan = r.Bilan(true) + r.Details(); }   // apply=true, backup .reg=true
                catch (Exception ex) { bilan = "Application interrompue : " + ex.Message; Log(bilan, 3); }
                try { BeginInvoke((Action)(() => { Cursor = Cursors.Default;
                    MessageBox.Show(this, bilan, "Profil importé", MessageBoxButtons.OK, MessageBoxIcon.Information); })); }
                catch { }
            });
        }
    }

    // ----------------------------------------------------------------------
    //  Page de base.
    // ----------------------------------------------------------------------
    internal class FpsPage : UserControl
    {
        protected readonly DashboardForm Host;

        public FpsPage(DashboardForm host)
        {
            Host = host;
            Dock = DockStyle.Fill;
            BackColor = FpsUi.BgMain;
            DoubleBuffered = true;
        }

        /// <summary>Un bouton de la barre d'outils du bas (libellé + action).</summary>
        public sealed class ToolItem
        {
            public readonly string Label;
            public readonly Action Act;
            public ToolItem(string label, Action act) { Label = label; Act = act; }
        }

        /// <summary>Outils avancés de la catégorie de cette page. Rendus par le shell dans une
        /// barre partagée EN BAS de _host : comme les pages sont Dock=Fill, la barre (Dock=Bottom)
        /// les fait rétrécir → aucun chevauchement, sur toutes les pages.</summary>
        public ToolItem[] Tools { get; private set; }
        public void SetTools(params ToolItem[] tools) { Tools = tools; }

        /// <summary>Outils rangés derrière le bouton « Outils » de la page (null = trait de séparation).</summary>
        private ToolItem[] _menuOutils = new ToolItem[0];
        public void SetMenuOutils(params ToolItem[] outils) { _menuOutils = outils ?? new ToolItem[0]; }

        /// <summary>Le bouton « Outils » : les entrées propres à la page, puis celles posées par la fenêtre.</summary>
        protected Button BoutonOutils(params ToolItem[] propres)
        {
            Button b = OnyxDesign.Button("Outils  ⌄");
            b.Name = "page-outils"; b.AccessibleName = "Outils de cette page";
            var menu = new ContextMenuStrip { BackColor = FpsUi.Card, ForeColor = FpsUi.Ink, Font = FpsUi.Body, ShowImageMargin = false };
            b.Click += (s, e) =>
            {
                if (menu.Items.Count == 0)
                {
                    AjouteOutils(menu, propres);
                    if (menu.Items.Count > 0 && _menuOutils.Length > 0) menu.Items.Add(new ToolStripSeparator());
                    AjouteOutils(menu, _menuOutils);
                }
                menu.Show(b, new Point(0, b.Height + 4));
            };
            b.Disposed += (s, e) => menu.Dispose();
            return b;
        }

        private static void AjouteOutils(ContextMenuStrip menu, ToolItem[] outils)
        {
            foreach (ToolItem o in outils)
            {
                if (o == null) { menu.Items.Add(new ToolStripSeparator()); continue; }
                Action act = o.Act;
                menu.Items.Add(o.Label, null, (s, e) => act());
            }
        }

        public virtual void OnShown() { }

        /// <summary>La fenêtre est cachée (zone de notification) ou réaffichée. Windows ne le
        /// signale pas aux pages par OnVisibleChanged : celles qui rafraîchissent s'y règlent.</summary>
        public virtual void OnFenetreVisible(bool visible) { }

        /// <summary>Hiérarchie commune : titre lisible, puis description secondaire.</summary>
        protected void PaintTitle(Graphics g, string title, string subtitle)
        {
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            string heading = title.Length > 0 ? title.Substring(0, 1) + title.Substring(1).ToLowerInvariant() : title;
            TextRenderer.DrawText(g, heading, FpsUi.H2, new Point(34, 24), FpsUi.Ink, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            if (!string.IsNullOrEmpty(subtitle))
                TextRenderer.DrawText(g, subtitle, FpsUi.Body, new Rectangle(34, 58, Math.Max(1, Width - 68), 24), FpsUi.Dim,
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }

        // Opt-in explicite : la page Actus continue d'utiliser PaintTitle.
        protected void PaintPremiumTitle(Graphics g, string title, string subtitle)
        {
            OnyxDesign.Heading(g, title, subtitle, Width);
        }
    }

    // ----------------------------------------------------------------------
    //  Icone de navigation.
    // ----------------------------------------------------------------------
    /// <summary>
    /// Item de la barre latérale. Deux rendus selon l'état du rail : icône seule (replié) ou
    /// icône + libellé (déplié). L'item actif est ENCADRÉ en néon (repère net, façon FPS Doctor),
    /// et un badge chiffré peut signaler du nouveau (jeux détectés, badges gagnés…).
    /// </summary>
    /// <summary>
    /// Panneau double-bufferisé et repeint intégralement au redimensionnement.
    /// Indispensable pour animer une largeur sans scintillement ni traînées.
    /// </summary>
    internal class BufferedPanel : Panel
    {
        public BufferedPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;   // sans ça, l'ancien contenu reste affiché après un resize
            Theme.BarresSombres(this);
        }
    }

    /// <summary>
    /// Pastille de la barre d'outils du bas de page. Dessinée en propre (coins pleins, contour
    /// discret, teinte néon au survol) pour s'intégrer au thème au lieu du bouton gris « plaqué ».
    /// </summary>
    internal class PillButton : Button
    {
        private readonly Glissade _hover;

        public PillButton(string text)
        {
            _hover = new Glissade(Invalidate);
            Text = text;
            Font = FpsUi.Small;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = FpsUi.BgMain;
            ForeColor = FpsUi.Dim;
            Cursor = Cursors.Hand;
            AutoSize = false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                     | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            MouseEnter += (s, e) => _hover.Vers(1f, Mouvement.Survol);
            MouseLeave += (s, e) => _hover.Vers(0f, Mouvement.Survol);
        }

        /// <summary>Ajuste la largeur au texte (pastille compacte).</summary>
        public void FitWidth() { Width = TextRenderer.MeasureText(Text, Font).Width + 30; }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color fond = Parent != null ? Parent.BackColor : FpsUi.BgMain;
            float h = _hover.Valeur;
            g.Clear(fond);

            var rf = new RectangleF(0.5f, 1.5f, Width - 1.5f, Height - 3f);
            using (var path = FpsUi.Round(rf, 6f))
            {
                using (var fill = new SolidBrush(Theme.Blend(FpsUi.Card, FpsUi.BlendGold(fond, 32 / 255f), h)))
                    g.FillPath(fill, path);
                using (var pen = new Pen(Theme.Blend(FpsUi.Border, FpsUi.Gold, h), 1f))
                    g.DrawPath(pen, path);
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, Theme.Blend(FpsUi.Dim, FpsUi.Ink, h),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    internal class NavCell : Panel
    {
        private static ToolTip _infobulle;
        private readonly string _glyph;
        private readonly Glissade _hover;
        private bool _active, _expanded;
        private int _badge;

        /// <summary>Libellé affiché quand le rail est déplié (par défaut : l'info-bulle).</summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string Label { get; set; }

        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool Active { get { return _active; } set { _active = value; Invalidate(); } }

        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool Expanded { get { return _expanded; } set { _expanded = value; Invalidate(); } }

        /// <summary>Icône vectorielle à dessiner (voir NavIcons) ; -1 = garder le glyphe emoji.</summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public int IconId { get; set; }

        /// <summary>Pastille chiffrée (0 = aucune).</summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public int Badge { get { return _badge; } set { _badge = value; Invalidate(); } }

        /// <summary>Repère de la page ouverte, en coordonnées de la barre (il peut être à cheval sur deux cellules).</summary>
        internal Func<Rectangle> Repere;

        public NavCell(string glyph, string tip)
        {
            _hover = new Glissade(Invalidate);
            _glyph = glyph;
            Label = tip;
            IconId = -1;                 // par défaut : ancien rendu emoji
            DoubleBuffered = true;
            ResizeRedraw = true;
            // Fond OPAQUE (couleur du rail) et non Transparent : un fond transparent ne fait pas
            // repeindre la zone du parent quand la cellule est redimensionnée → l'ancien contour
            // arrondi reste à l'écran et on obtient des traînées pendant l'animation.
            BackColor = FpsUi.RailBg;
            Cursor = Cursors.Hand;
            // Info-bulle partagée par toutes les cellules : une fenêtre de moins par cellule.
            (_infobulle ?? (_infobulle = new ToolTip())).SetToolTip(this, tip);
            MouseEnter += (s, e) => _hover.Vers(1f, Mouvement.Survol);
            MouseLeave += (s, e) => _hover.Vers(0f, Mouvement.Survol);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rf = new RectangleF(5f, 2f, Width - 10f, Height - 4f);

            // Fond teinté et trait or : l'item courant se repère d'un coup d'œil, barre repliée comme dépliée.
            Rectangle repere = Repere == null ? Rectangle.Empty : Repere();
            if (!repere.IsEmpty && repere.IntersectsWith(Bounds))
            {
                repere.Offset(-Left, -Top);
                DashboardForm.DessineRepere(g, repere);
            }
            float survol = _hover.Valeur;
            if (!_active && survol > 0f)
            {
                using (var path = FpsUi.Round(rf, 7f))
                using (var br = new SolidBrush(Color.FromArgb((int)(16 * survol), 255, 255, 255))) g.FillPath(br, path);
            }

            Color fg = _active ? FpsUi.Gold : Theme.Blend(FpsUi.Dim, FpsUi.Ink, survol);

            const int IcoSz = 21;
            if (_expanded)
            {
                DrawIcon(g, new Rectangle(14, (Height - IcoSz) / 2, IcoSz, IcoSz), fg);
                var textR = new Rectangle(46, 0, Math.Max(10, Width - 46 - 26), Height);
                TextRenderer.DrawText(g, Label ?? "", FpsUi.Body, textR, fg,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
            else
            {
                DrawIcon(g, new Rectangle((Width - IcoSz) / 2, (Height - IcoSz) / 2, IcoSz, IcoSz), fg);
            }

            if (_badge > 0) PaintBadge(g);
        }

        /// <summary>Icône vectorielle si un id est fourni, sinon repli sur le glyphe d'origine.</summary>
        private void DrawIcon(Graphics g, Rectangle r, Color fg)
        {
            if (IconId >= 0) NavIcons.Draw(g, IconId, new RectangleF(r.X, r.Y, r.Width, r.Height), fg);
            else TextRenderer.DrawText(g, _glyph, FpsUi.Glyph, r, fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        private void PaintBadge(Graphics g)
        {
            string txt = _badge > 99 ? "99+" : _badge.ToString();
            int d = 17;
            // Déplié : à droite de la ligne. Replié : en pastille sur le coin de l'icône.
            int bx = _expanded ? Width - d - 12 : Width / 2 + 6;
            int by = _expanded ? (Height - d) / 2 : 5;
            var circ = new Rectangle(bx, by, d, d);
            using (var br = new SolidBrush(FpsUi.Gold)) g.FillEllipse(br, circ);
            TextRenderer.DrawText(g, txt, FpsUi.Tiny, circ, FpsUi.RailBg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }
}
