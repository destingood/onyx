using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace BTOptimizer
{
    /// <summary>Ce que fait une carte de la page « Outils avancés » : ouvrir, ou basculer un réglage d'ONYX.</summary>
    internal sealed class ActionOutil
    {
        /// <summary>Lance l'outil ; la grille et le cadre de la carte servent à y accrocher un menu.</summary>
        public Action<Control, Rectangle> Lance;
        /// <summary>Interrupteur : état réel. Appelé hors du fil graphique (tâche planifiée, fichiers).</summary>
        public Func<bool> Lit;
        /// <summary>Interrupteur : écrit la valeur, hors du fil graphique lui aussi.</summary>
        public Action<bool> Ecrit;
        /// <summary>Interrupteur : question à poser avant (fil graphique). null = aucune.</summary>
        public Func<bool, bool> Confirme;
    }

    internal partial class DashboardForm
    {
        /// <summary>Une action par identifiant de RangementOutils ; le banc refuse une carte sans action, ou l'inverse.</summary>
        internal Dictionary<string, ActionOutil> ActionsOutils()
        {
            var d = new Dictionary<string, ActionOutil>();

            // Optimiser
            d["optimiseur"] = Ouvre(() => new MainForm());
            d["simple"] = Ouvre(() => new SimpleOptiForm(Catalog.All(), Log));
            d["auto"] = Ouvre(() => new AutoConfigForm(Log));
            d["gpu"] = Ouvre(() => new GpuTuningForm(Log));
            d["overclock"] = Ouvre(() => new OverclockForm(Log));
            d["bios"] = Ouvre(() => new BiosGuideForm(Log));
            d["restauration"] = Ouvre(() => new RestoreForm(Log));
            d["exporter"] = Fait(() => ExportProfile());
            d["importer"] = Fait(() => ImportProfile());
            d["problemes"] = Ouvre(() => new ProblemForm(Log));

            // Jeux
            d["mes-jeux"] = Ouvre(() => new GamesForm(Log));
            d["priorite"] = Ouvre(() => new GameProfileForm(Log));
            d["mode-jeu"] = Ouvre(() => new GameModeForm(Log));
            d["match"] = Ouvre(() => new TournamentForm(Log));
            d["compteur"] = Ouvre(() => new StatsOverlayForm(Log));
            d["reticule"] = Ouvre(() => new CrosshairForm(Log));
            d["sensibilite"] = Ouvre(() => new SensibiliteForm(Log));
            d["visee"] = Ouvre(() => new ViseeForm(Log));
            d["manette"] = Ouvre(() => new ControllerForm(Log));
            d["applis"] = Ouvre(() => new LibsForm(Log));
            d["prerequis"] = Ouvre(() => new AutoInstallForm(Log));
            d["reparer"] = Ouvre(() => new LauncherFixForm(Log));
            d["verifier-steam"] = Fait(() => ShowSteamValidate());
            d["boutiques"] = Ouvre(() => new ShopFixForm(Log));
            d["antivirus"] = Ouvre(() => new DefenderForm(Log));
            d["masques"] = Fait(ReafficheJeuxMasques);

            // FPS et latence
            d["fps-direct"] = Ouvre(() => new FpsMonForm(Log));
            d["bench-fps"] = Ouvre(() => new BenchmarkFpsForm(Log));
            d["fps500"] = Ouvre(() => new Fps500Form(Log));
            d["bench"] = Ouvre(() => new BenchForm(Log));
            d["latence-direct"] = Ouvre(() => new LiveMonForm(Log));
            d["latence-pilote"] = Fait(() => MesurerDpc());
            d["latence-guide"] = Ouvre(() => new LatencyGuideForm(Log));
            d["chaine"] = Ouvre(() => new ChaineEntreeForm(Log));
            d["ecran"] = Ouvre(() => new DisplayForm(Log));
            d["couleurs"] = Ouvre(() => new ColorFilterForm(Log));
            d["fenetres"] = Ouvre(() => new WindowLagForm(Log));
            d["streaming"] = Ouvre(() => new StreamGuideForm(Log));

            // Santé du PC
            d["aide"] = Ouvre(() => new HelpNavForm(Log));
            d["sante"] = Ouvre(() => new HealthForm(Log));
            d["ralentit"] = Ouvre(() => new BloatForm(Log));
            d["nefastes"] = Ouvre(() => new CheckupForm(Log));
            d["temperatures"] = Ouvre(() => new ThermalForm(Log));
            d["moniteur"] = Ouvre(() => new MonitorForm());
            d["stabilite"] = Ouvre(() => new StabilityForm(Log));
            d["pilote-gpu"] = Fait(() => ShowGpuStability());
            d["journaux"] = Fait(() => ShowLogDoctor());
            d["stress"] = Ouvre(() => new StressForm(Log));
            d["composants"] = Ouvre(() => new SystemInfoForm(Log));
            d["maquette"] = Ouvre(() => new MaquettePcForm(Log));
            d["peripheriques"] = Ouvre(() => new DeviceManagerForm(Log));
            d["rapport"] = Fait(() => GenerateHealthReport());

            // Stockage
            d["stockage"] = Fait(() => ShowPage(8));
            d["nettoyage"] = Ouvre(() => new CleanupForm(Log));
            d["nettoyage-applis"] = Ouvre(() => new Winapp2Form(Log));
            d["gros-fichiers"] = Ouvre(() => new StorageFilesForm(Log, null));
            d["applis-lourdes"] = Ouvre(() => new StorageAppsForm(Log));
            d["restes"] = Ouvre(() => new RestesForm(Log));
            d["dormants"] = Ouvre(() => new DormantGamesForm(Log));
            d["disques"] = Ouvre(() => new DiskForm(Log));
            d["vitesse-disques"] = Fait(() => MesureDisques());
            d["entretien"] = Ouvre(() => new MaintenanceForm(Log));
            d["reglages-stockage"] = Ouvre(() => new StorageConfigForm(StorageSettings.Load()));

            // Réseau
            d["reseau-jeu"] = Ouvre(() => new NetworkForm(Log));
            d["debit"] = Ouvre(() => new SpeedTestForm(Log));
            d["connexion"] = Ouvre(() => new MobileNetForm(Log));
            d["dns"] = Ouvre(() => new DnsForm(Log));
            d["tcp"] = Ouvre(() => new NetTuneForm(Log));
            d["trajet"] = Ouvre(() => new NetRouteForm(Log));
            d["operateur"] = Ouvre(() => new OperatorHelpForm(Log));
            d["wifi"] = Regle(() => WifiScan.GeleeParNous() != null,
                v => { if (v) WifiScan.Geler(Log); else WifiScan.Degeler(Log); }, ConfirmeGelWifi);

            // Windows
            d["demarrage"] = Ouvre(() => new StartupForm(Log));
            d["services"] = Ouvre(() => new ServicesForm(Log));
            d["inventaire-services"] = Ouvre(() => new InventaireServicesForm(Log));
            d["applis-windows"] = Ouvre(() => new BloatRemoveForm(Log));
            d["souris"] = Ouvre(() => new MouseForm(Log));
            d["audio"] = Ouvre(() => new AudioForm(Log));
            d["surcouches"] = Ouvre(() => new SurcouchesForm(Log));
            d["discord"] = Ouvre(() => new DiscordForm(Log));
            d["serveurs-discord"] = Ouvre(() => new ServeursDiscordForm());
            d["licence"] = Ouvre(() => new WindowsLicenseForm());
            d["smart-app"] = Ouvre(() => new SmartAppControlForm(Log));
            d["explorateur"] = Fait(() => RestartExplorerConfirm());

            // ONYX
            d["avec-windows"] = Regle(() => AppAutostart.IsEnabled(), v => AppAutostart.SetEnabled(v));
            d["reduit"] = Regle(() => TrayStartEnabled, v => TrayStartEnabled = v);
            d["page-ouverture"] = Deroule(ChoisitPageOuverture);
            d["raccourcis"] = Ouvre(() => new RaccourcisForm(this));
            d["notifications"] = Ouvre(() => new NotificationsForm());
            d["interface"] = Regle(() => InterfaceWebChoisie, ChoisitInterface);
            d["animations"] = Regle(() => AnimSettings.UserEnabled, v => AnimSettings.UserEnabled = v);
            d["maj"] = Fait(() => ShowUpdateCheck());
            d["maj-auto"] = Regle(() => Updater.Auto, EcritMajAuto);
            d["beta"] = Regle(() => Updater.CanalBeta, v =>
            {
                Updater.CanalBeta = v;
                Log(v ? "Mises à jour : les préversions seront aussi proposées (moins testées que les versions finales)."
                      : "Mises à jour : versions finales seulement.", 0);
            });
            d["nouveautes"] = Fait(() => WhatsNew.Montre(this));
            d["presence"] = Regle(() => DiscordPresence.Enabled,
                v => { DiscordPresence.Enabled = v; if (v) DiscordPresence.Start(); else DiscordPresence.Stop(); });
            d["presence-id"] = Fait(() => ConfigureDiscordAppId());
            d["statistiques"] = Regle(() => Audience.Active, v =>
            {
                Audience.Active = v;
                Log(v ? "Statistiques : une fois par jour au plus, un identifiant de machine haché, la version d'ONYX et celle de Windows. Rien d'autre."
                      : "Statistiques : plus aucun envoi.", 0);
            });
            d["statistiques-detail"] = Fait(() => ExpliqueAudience());
            d["a-propos"] = Ouvre(() => new AboutForm());
            return d;
        }

        private ActionOutil Ouvre(Func<Form> cree)
        {
            return new ActionOutil { Lance = (g, cadre) => OpenDialog(cree()) };
        }

        private static ActionOutil Fait(Action a) { return new ActionOutil { Lance = (g, cadre) => a() }; }

        private static ActionOutil Deroule(Action<Control, Rectangle> a) { return new ActionOutil { Lance = a }; }

        private static ActionOutil Regle(Func<bool> lit, Action<bool> ecrit, Func<bool, bool> confirme = null)
        {
            return new ActionOutil { Lit = lit, Ecrit = ecrit, Confirme = confirme };
        }

        private void ReafficheJeuxMasques()
        {
            int n = GameHidden.Count;
            if (n == 0)
            {
                MessageBox.Show(this, "Aucun jeu n'est masqué.", "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (MessageBox.Show(this, "Réafficher les " + n + " jeu(x) masqué(s) ?", "ONYX",
                    MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            GameHidden.ClearAll();
            ShowPage(PageJeuxIdx);   // elle se redessine à l'affichage
        }

        /// <summary>Une seule page cochée ; prise en compte au prochain lancement.</summary>
        private void ChoisitPageOuverture(Control grille, Rectangle cadre)
        {
            var menu = new ContextMenuStrip();
            int actuelle = PageOuverture;
            for (int i = 0; i < PageDemarrage.Noms.Length; i++)
            {
                int page = i;
                var choix = new ToolStripMenuItem(PageDemarrage.Noms[i].Replace("&", "&&")) { Checked = i == actuelle };
                choix.Click += (s, e) =>
                {
                    PageOuverture = page;
                    Log("ONYX s'ouvrira sur « " + PageDemarrage.Noms[page] + " » au prochain lancement.", 0);
                };
                menu.Items.Add(choix);
            }
            // Pas de Dispose direct dans Closed : le clic sur un choix arrive après la fermeture.
            menu.Closed += (s, e) => { try { BeginInvoke((Action)menu.Dispose); } catch { } };
            menu.Show(grille, new Point(cadre.Left, cadre.Bottom));
        }

        private bool ConfirmeGelWifi(bool active)
        {
            if (!active) return true;   // rétablir n'est jamais bloqué
            return MessageBox.Show(this,
                "Geler la recherche de réseaux Wi-Fi pendant la partie ?\n\n"
                + "• Supprime le pic de ping périodique dû au balayage des canaux.\n"
                + "• PENDANT CE TEMPS, ta carte ne verra aucun autre réseau et ne se "
                + "reconnectera PAS toute seule si le lien tombe.\n"
                + "• ONYX rétablit tout seul à la fermeture de l'app — et au prochain "
                + "lancement s'il se ferme mal.",
                "Recherche de réseaux Wi-Fi", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) == DialogResult.OK;
        }

        private void EcritMajAuto(bool active)
        {
            Updater.Auto = active;
            try
            {
                Journal.Add(active ? "Mises à jour : installation automatique activée (hors partie, ONYX réduit dans la zone de notification)."
                                   : "Mises à jour : installation automatique coupée. ONYX prévient et attend ton clic.");
            }
            catch { }   // le journal n'est qu'une trace : le réglage, lui, est relu par la page
            if (!active) { MajAuto.Oublie(); return; }
            // Une version attend peut-être déjà : on n'attend pas la prochaine vérification (6 heures).
            System.Threading.Tasks.Task.Run(() => { try { VerifieMiseAJour(true); } catch { } });
        }
    }
}
