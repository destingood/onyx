using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace BTOptimizer
{
    /// <summary>
    /// L'interface web dans la fenêtre d'ONYX. Elle affiche et demande ; tout ce qui lit ou change le PC passe par les mêmes
    /// chemins que l'interface classique (Engine, ActionsOutils, RetourMachine). Si WebView2 manque ou tombe, l'interface
    /// classique prend le relais : ONYX ne doit jamais rester sur une fenêtre vide.
    /// </summary>
    internal partial class DashboardForm
    {
        private const string FichierInterface = "bt-interface-web.txt";
        private const int BandeHaut = 4;   // au-dessus de la page web, pour attraper le bord et agrandir la fenêtre

        private WebView2 _web;
        private CoreWebView2Environment _webEnv;
        private Label _webAttente;
        private Timer _webDelai, _webRepos;
        private bool _webActif, _webPret, _webVoile;
        private RectangleF _webZone;          // place d'une page d'ONYX, envoyée par la page web
        private string _majWeb;               // mise à jour en attente, montrée par la page web
        private int _webLot;                  // 1 : un lot de réglages est en cours
        private int _webRechutes;
        private Dictionary<string, ActionOutil> _webOutils;
        private GameScan.GameInfo _webJeu;    // jeu de la dernière partie, pour « Rejouer »

        // ------------------------------------------------------------------ choix et disponibilité
        /// <summary>Choix de l'utilisateur ; la nouvelle interface par défaut.</summary>
        internal static bool InterfaceWebChoisie
        {
            get
            {
                try { string f = AppPaths.File(FichierInterface); return !File.Exists(f) || File.ReadAllText(f).Trim() != "0"; }
                catch (Exception) { return true; }   // fichier illisible : même chose qu'absent
            }
            set { EcritureSure.Texte(AppPaths.File(FichierInterface), value ? "1" : "0"); }
        }

        /// <summary>Voulue, embarquée dans cet exe, et WebView2 présent. Le harnais teste l'interface classique, sauf BT_WEB_UI=1.</summary>
        private static bool InterfaceWebPossible()
        {
            bool force = Environment.GetEnvironmentVariable("BT_WEB_UI") == "1";
#if BTTEST
            if (!force) return false;
#endif
            if (!force && (!InterfaceWebChoisie || Environment.GetEnvironmentVariable("BT_UITEST") == "1" || Environment.GetEnvironmentVariable("BT_UISHOT") != null)) return false;
            if (typeof(DashboardForm).Assembly.GetManifestResourceInfo("interface/index.html") == null) return false;
            try { return !string.IsNullOrEmpty(CoreWebView2Environment.GetAvailableBrowserVersionString()); }
            catch (Exception) { return false; }   // WebView2 absent : l'interface classique suffit
        }

        // ------------------------------------------------------------------ données de WebView2
        [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint acces, bool herite, uint pid);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
        [DllImport("advapi32.dll")] private static extern bool OpenProcessToken(IntPtr processus, uint acces, out IntPtr jeton);
        [DllImport("shell32.dll")] private static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint options, IntPtr jeton, out IntPtr chemin);
        private static readonly Guid LocalAppData = new Guid("F1B32785-6FBA-4FCF-9D55-7B8E7F157091");

        /// <summary>
        /// ONYX tourne en administrateur, mais WebView2 lance toujours ses processus avec les droits ordinaires de l'utilisateur de la
        /// session (MicrosoftEdge/WebView2Feedback, demandes 932 et 5873). Dans Program Files, ou dans le profil d'un autre compte
        /// administrateur, il ne peut rien écrire et la page ne s'ouvre pas : ses données vont donc dans le profil de cet utilisateur.
        /// </summary>
        private static string DossierWebView2()
        {
            string local = LocalDeLaSession() ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string d = Path.Combine(local, "ONYX", "bt-interface");
            Directory.CreateDirectory(d);
            return d;
        }

        /// <summary>AppData\Local du compte qui a ouvert le bureau, lu sur l'Explorateur ; null si illisible.</summary>
        private static string LocalDeLaSession()
        {
            IntPtr processus = IntPtr.Zero, jeton = IntPtr.Zero, chemin = IntPtr.Zero;
            try
            {
                uint pid;
                if (GetWindowThreadProcessId(GetShellWindow(), out pid) == 0) return null;
                processus = OpenProcess(0x1000, false, pid);                                        // PROCESS_QUERY_LIMITED_INFORMATION
                if (processus == IntPtr.Zero || !OpenProcessToken(processus, 0x000C, out jeton)) return null;   // TOKEN_QUERY | TOKEN_IMPERSONATE
                return SHGetKnownFolderPath(LocalAppData, 0, jeton, out chemin) == 0 ? Marshal.PtrToStringUni(chemin) : null;
            }
            finally
            {
                Marshal.FreeCoTaskMem(chemin);
                if (jeton != IntPtr.Zero) CloseHandle(jeton);
                if (processus != IntPtr.Zero) CloseHandle(processus);
            }
        }

        // ------------------------------------------------------------------ vie de la page web
        /// <summary>Faux : l'appelant ouvre l'interface classique.</summary>
        private bool DemarreInterfaceWeb()
        {
            if (_webActif) return true;
            if (!InterfaceWebPossible()) return false;
            _webActif = true;
            if (_railOpen) { _railPinned = false; SetRail(false); }
            _rail.Visible = false;
            RetireBandeauMaj();
            _host.Dock = DockStyle.None; _host.Visible = false;
            Padding = new Padding(0, WindowState == FormWindowState.Maximized ? 0 : BandeHaut, 0, 0);
            RecadreFenetre();
            if (Visible) CreeWeb();   // réduit au démarrage : créée quand la fenêtre se montre
            return true;
        }

        private async void CreeWeb()
        {
            if (!_webActif || _web != null || IsDisposed) return;
            _webPret = false;
            _webAttente = new Label { Dock = DockStyle.Fill, BackColor = FpsUi.BgMain, ForeColor = FpsUi.Dim, TextAlign = ContentAlignment.MiddleCenter, Text = "Ouverture d'ONYX…" };
            Controls.Add(_webAttente); _webAttente.BringToFront();
            var web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = FpsUi.BgMain, Visible = true };
            _web = web;
            Controls.Add(web); _webAttente.BringToFront();
            _webDelai = new Timer { Interval = 15000 };
            _webDelai.Tick += (s, e) => RevientAuClassique("la page n'a pas répondu en 15 secondes");
            _webDelai.Start();
            try
            {
                if (_webEnv == null)
                {
                    // Réseau d'arrière-plan coupé et rapports de plantage gardés ici : rien ne sort du PC sans un clic.
                    var o = new CoreWebView2EnvironmentOptions("--disable-background-networking --disable-component-update") { IsCustomCrashReportingEnabled = true };
                    _webEnv = await CoreWebView2Environment.CreateAsync(null, DossierWebView2(), o);
                }
                if (_web != web) return;   // refermée pendant l'attente
                await web.EnsureCoreWebView2Async(_webEnv);
                if (_web != web) return;
                RegleWeb(web.CoreWebView2);
                web.CoreWebView2.Navigate(InterfaceWeb.Origine + "index.html?langue=" + LangueMachine.Actuelle);
            }
            catch (Exception ex)
            {
                if (_web != web) return;
                JournalTechnique.Echec("Interface web", ex);
                RevientAuClassique(ex.Message);
            }
        }

#if BTTEST
        internal bool WebPret { get { return _webPret && _webAttente == null; } }
        internal Task<string> EvalueWeb(string js) { return _web.CoreWebView2.ExecuteScriptAsync(js); }
        internal Task<string> GesteWeb(string js)
        {
            return _web.CoreWebView2.CallDevToolsProtocolMethodAsync("Runtime.evaluate", System.Text.Json.JsonSerializer.Serialize(new { expression = js, userGesture = true }));
        }
#endif

        private void RegleWeb(CoreWebView2 c)
        {
            CoreWebView2Settings s = c.Settings;
#if !BTTEST
            s.AreDevToolsEnabled = false;
#else
            // Le harnais relit ce que la page a signalé : une erreur de script ne se voit pas sur une image.
            _ = c.AddScriptToExecuteOnDocumentCreatedAsync(BancInterfaceWeb.Temoin);
#endif
            s.AreDefaultContextMenusEnabled = false; s.AreBrowserAcceleratorKeysEnabled = false; s.IsStatusBarEnabled = false;
            s.IsZoomControlEnabled = false; s.IsPinchZoomEnabled = false; s.IsSwipeNavigationEnabled = false;
            s.IsGeneralAutofillEnabled = false; s.IsPasswordAutosaveEnabled = false; s.AreHostObjectsAllowed = false;
            s.IsReputationCheckingRequired = false;   // une seule page, embarquée : aucune adresse à faire vérifier en ligne
            s.IsNonClientRegionSupportEnabled = true; // la barre du haut de la page déplace la fenêtre
            c.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
            c.WebResourceRequested += SertRessource;
            c.NavigationStarting += (o, e) => { if (!InterfaceWeb.VientDOnyx(e.Uri)) e.Cancel = true; };
            c.FrameNavigationStarting += (o, e) => e.Cancel = true;
            c.ContainsFullScreenElementChanged += (o, e) => { bool plein = c.ContainsFullScreenElement; BeginInvoke((Action)(() => PleinEcranWeb(plein))); };
            c.NewWindowRequested += (o, e) => e.Handled = true;
            c.DownloadStarting += (o, e) => e.Cancel = true;
            c.PermissionRequested += (o, e) => e.State = CoreWebView2PermissionState.Deny;
            c.WebMessageReceived += (o, e) => Recoit(e.Source, e.WebMessageAsJson);
            c.ProcessFailed += (o, e) =>
            {
                JournalTechnique.Echec("Interface web", "processus arrêté : " + e.ProcessFailedKind);
                if (e.ProcessFailedKind != CoreWebView2ProcessFailedKind.BrowserProcessExited && e.ProcessFailedKind != CoreWebView2ProcessFailedKind.RenderProcessExited) return;
                BeginInvoke((Action)(() =>
                {
                    if (_web == null) return;
                    // Une rechute se relance ; trois, c'est un PC où WebView2 ne tient pas.
                    if (++_webRechutes > 2) { RevientAuClassique("WebView2 s'est arrêté plusieurs fois"); return; }
                    LibereWeb(); CreeWeb();
                }));
            };
        }

        private void SertRessource(object sender, CoreWebView2WebResourceRequestedEventArgs e)
        {
            string jeu = InterfaceWeb.Jaquette(e.Request.Uri);
            if (jeu != null) { SertJaquette(e, jeu); return; }
            if (SertImageCarte(e)) return;
            string nom = InterfaceWeb.Ressource(e.Request.Uri);
            Stream s = nom == null ? null : typeof(DashboardForm).Assembly.GetManifestResourceStream(nom);
            e.Response = s == null
                ? _webEnv.CreateWebResourceResponse(null, 404, "Not Found", "")
                : _webEnv.CreateWebResourceResponse(s, 200, "OK", "Content-Type: " + InterfaceWeb.TypeMime(nom)
                    + "\r\nX-Content-Type-Options: nosniff\r\nCache-Control: no-store\r\nContent-Security-Policy: default-src 'none'; script-src 'self'; "
                    + "style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self' data:; media-src 'self'; connect-src 'self'; base-uri 'none'; form-action 'none'");
        }

        private void LibereWeb()
        {
            if (_webDelai != null) { _webDelai.Dispose(); _webDelai = null; }
            if (_webAttente != null) { Controls.Remove(_webAttente); _webAttente.Dispose(); _webAttente = null; }
            WebView2 w = _web; _web = null; _webPret = false;
            if (_webMesure != null) { HwMonitor m = _webMesure; _webMesure = null; Task.Run(() => { lock (_verrouMesure) m.Dispose(); }); }
            if (w == null) return;
            Controls.Remove(w);
            try { w.Dispose(); } catch (Exception ex) { JournalTechnique.Echec("Interface web", ex); }
        }

        /// <summary>Rend la fenêtre à l'interface classique. « raison » null : choix de l'utilisateur.</summary>
        private void RevientAuClassique(string raison)
        {
            if (!_webActif) return;
            if (raison != null) JournalTechnique.Echec("Interface web", "retour à l'interface classique : " + raison);
            if (_console) BasculeConsole();
            _webActif = false; _webVoile = false;
            LibereWeb();
            _rail.Visible = true;
            Padding = new Padding(RailNarrow, 0, 0, 0);
            RecadreFenetre();
            _host.Dock = DockStyle.Fill; _host.Visible = true;
            _rail.Height = ClientSize.Height; _rail.BringToFront();
            if (_majWeb != null) MonteBandeauMaj(_majWeb);
            ShowPage(_current >= 0 ? _current : PageOuverture);
        }

        private void ChoisitInterface(bool web)
        {
            InterfaceWebChoisie = web;
            try
            {
                BeginInvoke((Action)(() =>
                {
                    if (!web) { RevientAuClassique(null); return; }
                    if (_webActif) return;
                    if (DemarreInterfaceWeb()) RetireePageNative();
                    else MessageBox.Show(this, "La nouvelle interface a besoin de WebView2, le composant web de Microsoft, absent de ce PC. ONYX garde l'interface classique.", "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }));
            }
            catch (InvalidOperationException) { }   // fenêtre fermée entre-temps : le choix est enregistré
        }

        /// <summary>Fenêtre rangée : la page web est libérée après une minute, elle pèse trop pour rester derrière un jeu.</summary>
        private void WebVisible(bool visible)
        {
            if (!_webActif) return;
            if (_webRepos != null) { _webRepos.Dispose(); _webRepos = null; }
            if (visible) { if (IsHandleCreated) CreeWeb(); return; }
            _webRepos = new Timer { Interval = 60000 };
            _webRepos.Tick += (s, e) => { _webRepos.Dispose(); _webRepos = null; if (!Visible) { _webRetour = VueActuelle(); LibereWeb(); } };
            _webRepos.Start();
        }

        // ------------------------------------------------------------------ pages d'ONYX dans la page web
        private bool _pageDuWeb;     // ShowPage appelé par la page web elle-même
        private string _webRetour;   // vue à remontrer quand la page web revient

        private string VueActuelle() { return _current > 0 ? InterfaceWeb.VueDe(_current) : null; }

        /// <summary>Appelé au début de ShowPage. Vrai : la page web s'en charge.</summary>
        private bool MontreDansLeWeb(int idx)
        {
            if (!_webActif || _console) return false;
            if (idx == 0) { RetireePageNative(); EvenementWeb("vue", "accueil"); return true; }
            // Les anciennes courbes ne s'ouvrent que si la page web les demande par leur nom.
            if (idx == InterfaceWeb.PageMateriel && !_pageDuWeb) { RetireePageNative(); EvenementWeb("vue", "materiel"); return true; }
            if (idx == InterfaceWeb.PageDesJeux && !_pageDuWeb) { RetireePageNative(); EvenementWeb("vue", "jeux"); return true; }
            if (idx == InterfaceWeb.PageCopilote || idx == InterfaceWeb.PageBonsPlans || idx == InterfaceWeb.PageActus) { RetireePageNative(); EvenementWeb("vue", InterfaceWeb.VueDe(idx)); return true; }
            return false;
        }

        private void PlacePageNative()
        {
            if (!_webActif || _console) return;
            Rectangle r = InterfaceWeb.Zone(_webZone.X, _webZone.Y, _webZone.Width, _webZone.Height, ClientSize, Padding.Top);
            if (!r.IsEmpty && _host.Bounds != r) { _host.Bounds = r; PositionPageTools(); }
            bool montre = _current >= 0 && !_webVoile && !r.IsEmpty;
            if (_host.Visible != montre) _host.Visible = montre;
            if (montre) _host.BringToFront();
        }

        private void RetireePageNative()
        {
            if (!_webActif) return;
            if (_current >= 0 && _pages[_current] != null) _pages[_current].Visible = false;
            _current = -1;
            _host.Visible = false;
        }

        /// <summary>Le mode console prend tout l'écran, puis la page web reprend sa place.</summary>
        private void ConsoleEtWeb()
        {
            if (!_webActif) return;
            if (_console) { _host.Dock = DockStyle.Fill; _host.Visible = true; _host.BringToFront(); return; }
            _rail.Visible = false; _host.Dock = DockStyle.None;
            RecadreFenetre();
            PlacePageNative();
        }

        // ------------------------------------------------------------------ messages
        private void EvenementWeb(string nom, object donnees)
        {
            if (!_webPret || _web == null) return;
            if (InvokeRequired) { try { BeginInvoke((Action)(() => EvenementWeb(nom, donnees))); } catch (InvalidOperationException) { } return; }
            Envoie(InterfaceWeb.Evenement(nom, donnees));
        }

        private void Envoie(string json)
        {
            if (_web == null || _web.CoreWebView2 == null) return;   // page refermée pendant un relevé
            try { _web.CoreWebView2.PostWebMessageAsJson(json); } catch (Exception ex) { JournalTechnique.Echec("Interface web", ex); }
        }

        private void Repond(int id, object donnees)
        {
            try { BeginInvoke((Action)(() => Envoie(InterfaceWeb.Reponse(id, donnees)))); } catch (InvalidOperationException) { }   // fenêtre fermée
        }

        private void RefuseWeb(int id, string pourquoi)
        {
            try { BeginInvoke((Action)(() => Envoie(InterfaceWeb.Erreur(id, Langue.T(pourquoi))))); } catch (InvalidOperationException) { }
        }

        private void Recoit(string source, string json)
        {
            if (!InterfaceWeb.VientDOnyx(source)) return;
            InterfaceWeb.Demande d = InterfaceWeb.Lit(json);
            if (d == null) return;
            if (!InterfaceWeb.Autorise(d)) { RefuseWeb(d.Id, "Demande inconnue."); return; }
            if (RecoitCopilote(d)) return;
            switch (d.Cmd)
            {
                case "pret": Repond(d.Id, Accueille()); break;
                case "zone": _webZone = new RectangleF((float)d.X, (float)d.Y, (float)d.L, (float)d.H); PlacePageNative(); break;
                case "voile": _webVoile = d.On; PlacePageNative(); break;
                case "web": RetireePageNative(); if (_web != null) _web.Focus(); break;
                // Tout ce qui ouvre une fenêtre attend la fin de ce message : WebView2 se bloquerait sinon.
                // Réponse après l'ouverture : la page sait ainsi que l'événement « vue » reçu entre-temps vient de sa propre demande.
                case "page": Apres(null, () => { _pageDuWeb = true; try { ShowPage(InterfaceWeb.PageDe(d.Nom)); } finally { _pageDuWeb = false; Envoie(InterfaceWeb.Reponse(d.Id, null)); } }); break;
                case "fenetre": Apres(d, () => ActionFenetre(d.Nom)); break;
                case "outil": Apres(d, () => LanceOutilWeb(d.Nom)); break;
                case "action": Apres(d, () => AgitWeb(d.Nom)); break;
                case "bascule": Apres(null, () => BasculeWeb(d)); break;
                case "accueil": Releve(d, () => ContenuAccueil()); break;
                case "plan": Releve(d, () => ContenuPlan()); break;
                case "partie": Releve(d, () => ContenuPartie()); break;
                case "vue": Releve(d, () => InterfaceWeb.Contenu(d.Nom, FaitsDe(d.Nom))); break;
                case "mesure": Releve(d, () => Mesure()); break;
                case "pc": Releve(d, () => MonPcMachine.Scene()); break;
                case "optimisations": Releve(d, () => ContenuOptimisations()); break;
                case "reglage": Apres(null, () => RegleWeb(d)); break;
                case "entretien": Releve(d, () => ContenuEntretien()); break;
                case "entretenir": Apres(null, () => EntretientWeb(d)); break;
                case "examens": Releve(d, () => ContenuExamens()); break;
                case "jeux": Releve(d, () => ContenuJeux()); break;
                case "jeu": Releve(d, () => ContenuJeu(d.Nom)); break;
                case "favori": Releve(d, () => FavoriWeb(d)); break;
                case "bons-plans": Apres(null, () => OffresWeb(d.Id)); break;
                case "bon-plan": Apres(d, () => PageOffres().GesteWeb(InterfaceWeb.Geste(d.Cmd, d.Nom))); break;
                case "actus": Apres(null, () => ActusWeb(d.Id)); break;
                case "actu": Apres(d, () => PageTitres().GesteWeb(InterfaceWeb.Geste(d.Cmd, d.Nom))); break;
                case "jouer": Apres(d, () => JoueWeb(d.Nom)); break;
                case "options-jeu": Apres(d, () => OptionsJeuWeb(d.Nom)); break;
                case "en-jeu": Releve(d, () => ContenuEnJeu()); break;
                case "en-jeu-regle": Releve(d, () => RegleEnJeu(d.Nom)); break;
                case "visee-seance": Releve(d, () => NoteViseeWeb(d.Nom)); break;
                case "visee-exporte": Apres(null, () => ExporteViseeWeb(d)); break;
                case "nouvelles": Releve(d, () => ContenuNouvelles()); break;
                case "maj-etat": Releve(d, () => MajEtatMachine.Etat()); break;
                case "maj-notes": Releve(d, () => MajEtatMachine.Historique()); break;
                case "maj-option": Releve(d, () => { OptionMaj(d.Nom, d.On); return MajEtatMachine.Etat(); }); break;
                case "maj-geste": Apres(d, () => GesteMaj(d.Nom)); break;
                case "fiches": Releve(d, () => { HwSample s = Echantillon(); return s == null ? null : MonPcMachine.Fiches(s); }); break;
            }
        }

        private void Apres(InterfaceWeb.Demande d, Action geste)
        {
            BeginInvoke((Action)(() =>
            {
                if (d != null) Envoie(InterfaceWeb.Reponse(d.Id, null));
                try { geste(); }
                catch (Exception ex) { JournalTechnique.Echec("Interface web", ex); MessageBox.Show(this, ex.Message, "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }));
        }

        private void Releve(InterfaceWeb.Demande d, Func<object> lit)
        {
            Task.Run(() =>
            {
                try { Repond(d.Id, lit()); }
                catch (Exception ex) { JournalTechnique.Echec("Interface web : " + d.Cmd, ex); RefuseWeb(d.Id, "Lecture impossible. Le détail est dans le journal."); }
            });
        }

        // ------------------------------------------------------------------ fenêtre
        private object Accueille()
        {
            if (_webDelai != null) { _webDelai.Dispose(); _webDelai = null; }
            _webPret = true;
            // La page a peint son premier écran : l'attente peut partir.
            BeginInvoke((Action)(() => { if (_webAttente != null) { Controls.Remove(_webAttente); _webAttente.Dispose(); _webAttente = null; } }));
            string vue = _webRetour ?? VueActuelle() ?? InterfaceWeb.VueOuverture(PageOuverture) ?? "accueil";
            _webRetour = null;
            return InterfaceWeb.Objet("version", Updater.CurrentVersion().ToString(2), "langue", LangueMachine.Actuelle, "vue", vue, "agrandie", WindowState == FormWindowState.Maximized,
                "pro", EtatPro(), "maj", _majWeb, "modeJeu", GameBoost.IsActive, "animations", AnimSettings.UserEnabled, "outils", InterfaceWeb.OutilsCherchables());
        }

        private static object EtatPro()
        {
            OffrePro.Statut s = OffreProMachine.Statut;
            return InterfaceWeb.Objet("permis", OffrePro.Permis(s), "proposee", s == OffrePro.Statut.Gratuit || s == OffrePro.Statut.Expiree, "formule", InterfaceWeb.Formule(s));
        }

        private void ActionFenetre(string nom)
        {
            if (nom == "close") Close();
            else if (nom == "minimize") WindowState = FormWindowState.Minimized;
            else WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
        }

        private void WebRedimensionne()
        {
            if (!_webActif || _console || _pleinWeb || WindowState == FormWindowState.Minimized) return;
            bool max = WindowState == FormWindowState.Maximized;
            int haut = max ? 0 : BandeHaut;
            if (Padding.Top != haut || Padding.Left != 0) Padding = new Padding(0, haut, 0, 0);
            EvenementWeb("fenetre", max);
        }

        [StructLayout(LayoutKind.Sequential)] private struct RectNatif { public int Gauche, Haut, Droite, Bas; }
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr apres, int x, int y, int l, int ht, uint options);
        [DllImport("user32.dll")] private static extern int GetSystemMetrics(int n);

        private void RecadreFenetre()
        {
            if (IsHandleCreated) SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x0020 | 0x0001 | 0x0002 | 0x0004 | 0x0010);   // SWP_FRAMECHANGED seul
        }

        /// <summary>Barre de titre dessinée par la page web : Windows garde ses bords, son ombre et ses raccourcis, seul le haut est repris.</summary>
        private bool CadreWeb(ref Message m)
        {
            if (!_webActif || _console || FormBorderStyle == FormBorderStyle.None) return false;
            if (m.Msg == 0x0083 && m.WParam != IntPtr.Zero)   // WM_NCCALCSIZE
            {
                var avant = Marshal.PtrToStructure<RectNatif>(m.LParam);
                base.WndProc(ref m);
                var r = Marshal.PtrToStructure<RectNatif>(m.LParam);
                r.Haut = avant.Haut;
                if (WindowState == FormWindowState.Maximized) r.Haut += GetSystemMetrics(33) + GetSystemMetrics(92);   // agrandie, elle dépasse de l'écran d'un bord
                Marshal.StructureToPtr(r, m.LParam, false);
                m.Result = IntPtr.Zero;
                return true;
            }
            if (m.Msg == 0x0084)   // WM_NCHITTEST
            {
                base.WndProc(ref m);
                if (m.Result != (IntPtr)1 || WindowState == FormWindowState.Maximized) return true;
                long l = m.LParam.ToInt64();
                Point p = PointToClient(new Point((short)(l & 0xFFFF), (short)((l >> 16) & 0xFFFF)));
                if (p.Y < BandeHaut) m.Result = (IntPtr)(p.X < 16 ? 13 : p.X >= ClientSize.Width - 16 ? 14 : 12);
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ relevés (hors du fil graphique)
        private Dictionary<string, ActionOutil> OutilsWeb()
        {
            if (_webOutils == null)
            {
                Dictionary<string, ActionOutil> d = ActionsOutils();
                d["jeu:viseur"] = Regle(() => Crosshair.IsVisible, v => SurLeFil(() => { if (Crosshair.IsVisible != v) Crosshair.Toggle(CrosshairSettings.Load()); }));
                d["jeu:compteur"] = Regle(() => StatsOverlayManager.IsVisible, v => SurLeFil(() => { if (StatsOverlayManager.IsVisible != v) ToggleOverlay(); }));
                d["jeu:couleurs"] = Regle(CouleursActives, EcritCouleurs);
                d["maj:notif"] = Regle(() => NotifReglages.Active(NotifCategories.MiseAJour), v => NotifReglages.Change(NotifCategories.MiseAJour, v));
                _webOutils = d;
            }
            return _webOutils;
        }

        private void SurLeFil(Action geste) { if (InvokeRequired) Invoke(geste); else geste(); }

        private static bool CouleursActives() { int i, v; bool vif; return ColorFilter.Load(out i, out v, out vif) && i > 0; }

        private static void EcritCouleurs(bool oui)
        {
            int i, v; bool vif;
            ColorFilter.Load(out i, out v, out vif);
            if (!oui) { ColorFilter.Disable(); ColorFilter.Save(0, v, vif); return; }
            if (i <= 0) i = EtatEnJeu().Filtre;   // le dernier choisi ; jamais réglé : le premier de la liste
            if (ColorFilter.Apply(i, v, vif)) ColorFilter.Save(i, v, vif);
        }

        private bool? LitBascule(string id)
        {
            ActionOutil a;
            if (!OutilsWeb().TryGetValue(id, out a) || a.Lit == null) return null;
            try { return a.Lit(); } catch (Exception) { return null; }   // illisible : affiché comme tel
        }

        private List<Tweak> _webTweaks;
        private Dictionary<string, int[]> _webObjectifs;
        private DateTime _webObjectifsLe;
        private readonly object _verrouReglages = new object(), _verrouMesure = new object();

        private List<Tweak> TweaksWeb() { lock (_verrouReglages) return _webTweaks ?? (_webTweaks = Catalog.All()); }

        private HashSet<string> ChoisisWeb()
        {
            List<Tweak> l = TweaksWeb();
            return OffreProMachine.Ouverts(Hardware.OneClickIds(l, Hardware.Detect(), Hardware.LevelBalanced), l);
        }

        /// <summary>Par objectif : réglages en place, réglages choisis. Gardé 45 s, comme AppStats : relire tout le catalogue prend du temps.</summary>
        private Dictionary<string, int[]> ObjectifsWeb()
        {
            lock (_verrouReglages)
            {
                if (_webObjectifs != null && (DateTime.Now - _webObjectifsLe).TotalSeconds < 45) return _webObjectifs;
                List<Tweak> tous = TweaksWeb();
                HashSet<string> choisis = ChoisisWeb();
                var etats = new Dictionary<string, bool?>();
                var r = new Dictionary<string, int[]>();
                foreach (VueReglages.Objectif o in VueReglages.Objectifs)
                {
                    List<Tweak> l = VueReglages.De(o, tous, choisis);
                    foreach (Tweak t in l) if (!etats.ContainsKey(t.Id)) etats[t.Id] = Etat(t);
                    r[o.Id] = new[] { l.Count(t => etats[t.Id] == true), l.Count };
                }
                _webObjectifs = r; _webObjectifsLe = DateTime.Now;
                return r;
            }
        }

        private static bool? Etat(Tweak t) { try { return t.Check == null ? (bool?)null : t.Check(); } catch (Exception) { return null; } }   // état illisible : « je ne sais pas »

        private static AppStats.Snap StatsWeb()
        {
            AppStats.Snap r = null;
            var pret = new System.Threading.ManualResetEventSlim();
            AppStats.Get(s => { r = s; pret.Set(); });
            pret.Wait(20000);
            return r;
        }

        private InterfaceWeb.Faits FaitsDe(string vue)
        {
            var f = new InterfaceWeb.Faits { Maintenant = DateTime.Now, Pro = OffreProMachine.Statut, Version = Updater.CurrentVersion().ToString(2), Maj = _majWeb };
            foreach (string id in InterfaceWeb.BasculesDe(vue)) f.Interrupteurs[id] = LitBascule(id);
            if (vue == "accueil" || vue == "sante" || vue == "optimiser") f.Bilan = HealthForm.DernierBilan();
            if (vue == "optimiser")
            {
                f.DernierLot = RetourMachine.Lot().Count;
                f.Objectifs = ObjectifsWeb();
                AppStats.Snap s = StatsWeb();
                if (s != null) { f.Actifs = s.OptiActive; f.Total = s.OptiTotal; }
            }
            if (vue == "stockage")
                foreach (DriveInfo d in DriveInfo.GetDrives())
                {
                    try { if (d.DriveType == DriveType.Fixed && d.IsReady) f.Disques.Add(DisqueWeb(d)); }
                    catch (IOException) { }   // disque retiré pendant la lecture
                    catch (UnauthorizedAccessException) { }
                }
            if (vue == "performances") { f.Parties = JournalJeu.Dernieres(ProgressionMachine.Parties(), 5); }
            if (vue == "compte") { ProgressionMachine.Vue v = ProgressionMachine.Compte(); if (v != null) { f.Niveau = v.Niveau; f.Serie = v.Serie; } }
            return f;
        }

        private object ContenuAccueil()
        {
            InterfaceWeb.Faits f = FaitsDe("accueil");
            ProgressionMachine.Vue v = ProgressionMachine.Compte();
            return InterfaceWeb.Objet(
                "note", f.Bilan == null ? (object)null : f.Bilan.Note, "graves", f.Bilan == null ? (object)null : f.Bilan.Graves, "quand", Langue.T(InterfaceWeb.Quand(f)),
                "dernierLot", RetourMachine.Lot().Count, "bascules", InterfaceWeb.BasculesAccueil(f), "pro", EtatPro(), "maj", _majWeb, "modeJeu", GameBoost.IsActive,
                "niveau", v == null ? null : InterfaceWeb.Objet("numero", v.Niveau, "rang", Langue.T(Progression.Rang(v.Niveau)), "xp", Progression.DansNiveau(v.Xp), "taille", Progression.TailleNiveau(v.Xp), "serie", v.Serie,
                    "defis", v.Defis.Select((x, i) => InterfaceWeb.Objet("titre", Langue.T(x.Titre), "detail", Langue.T(x.Detail), "fait", Math.Min(v.Faits[i], x.But), "but", x.But, "xp", x.Xp)).ToArray()));
        }

        private object ContenuPlan()
        {
            var f = new InterfaceWeb.Faits { Objectifs = ObjectifsWeb() };
            AppStats.Snap s = StatsWeb();
            return InterfaceWeb.Objet("etapes", InterfaceWeb.Plan(f, HealthForm.DernierBilan(), DateTime.Now),
                "actifs", s == null ? (object)null : s.OptiActive, "total", s == null ? (object)null : s.OptiTotal);
        }

        private object ContenuPartie()
        {
            AccueilJeu.Carte c = AccueilJeu.De(ProgressionMachine.Parties(), DateTime.Now);
            if (c == null) return null;
            GameScan.GameInfo jeu = null; string image = null;
            try
            {
                List<GameScan.GameInfo> jeux = GameScan.Known(); GameScan.Detect(jeux); PageGames.MergeScanned(jeux);
                jeu = jeux.Find(g => g.Detected && (g.SteamId > 0 || g.InstallPath != null) && BibliothequeJeux.MemeJeu(g.Name, g.SteamId, g.Keywords, c.Jeu, 0));
                if (jeu != null)
                    using (Image i = GameArt.Locale(jeu.SteamId))
                        if (i != null)
                            using (var m = new MemoryStream()) { i.Save(m, System.Drawing.Imaging.ImageFormat.Jpeg); image = "data:image/jpeg;base64," + Convert.ToBase64String(m.ToArray()); }
            }
            catch (Exception ex) { JournalTechnique.Echec("Interface web : jeu", ex); }   // sans jaquette, la carte garde son texte
            _webJeu = jeu;
            return InterfaceWeb.Objet("jeu", c.Jeu, "quand", Langue.T(c.Quand), "bilan", Langue.T(c.Bilan), "comparaison", c.Comparaison == null ? null : Langue.T(c.Comparaison),
                "sens", c.Sens, "image", image, "rejouable", jeu != null);
        }

        private HwMonitor _webMesure;

        private HwSample _webReleve;
        private long _webReleveA;

        /// <summary>Un seul relevé pour les courbes et les fiches : deux lectures rapprochées fausseraient la charge du processeur.</summary>
        private HwSample Echantillon()
        {
            lock (_verrouMesure)
            {
                if (_web == null) return null;
                if (_webMesure == null) { _webMesure = new HwMonitor(); _webReleve = null; }
                if (_webReleve != null && Environment.TickCount64 - _webReleveA < 800) return _webReleve;
                _webReleve = _webMesure.Sample(); _webReleveA = Environment.TickCount64;
                return _webReleve;
            }
        }

        private object Mesure()
        {
            HwSample s = Echantillon();
            if (s == null) return null;
            bool gpu = s.Gpu != null && s.Gpu.Ok;
            return InterfaceWeb.Objet("cpu", Valeur(s.CpuLoad, s.CpuLoad >= 0), "gpu", gpu ? Valeur(s.Gpu.Util, s.Gpu.Util >= 0) : null, "ram", Valeur(s.RamLoad, s.RamTotalMB > 0),
                "temp", gpu ? Valeur(s.Gpu.TempC, s.Gpu.TempC > 0) : null, "modeJeu", GameBoost.IsActive);
        }

        private static object Valeur(double v, bool lue) { return lue && !double.IsNaN(v) && !double.IsInfinity(v) ? (object)Math.Round(v, 1) : null; }

        // ------------------------------------------------------------------ gestes
        private void ToutARelire()
        {
            lock (_verrouReglages) _webObjectifs = null;
            AppStats.Invalidate();
            EvenementWeb("change", null);
        }

        private void LanceOutilWeb(string id)
        {
            ActionOutil a = OutilsWeb()[id];
            Point p = _web == null ? Point.Empty : _web.PointToClient(Cursor.Position);
            a.Lance((Control)_web ?? this, new Rectangle(p, new Size(1, 1)));
            ToutARelire();   // la fenêtre fermée, ce qu'elle a changé doit se voir
        }

        private void BasculeWeb(InterfaceWeb.Demande d)
        {
            ActionOutil a = OutilsWeb()[d.Nom];
            if (a.Confirme != null && !a.Confirme(d.On)) { Releve(d, () => InterfaceWeb.Objet("on", LitBascule(d.Nom))); return; }
            Releve(d, () => { a.Ecrit(d.On); return InterfaceWeb.Objet("on", LitBascule(d.Nom)); });   // l'état affiché est celui relu
        }

        private void AgitWeb(string nom)
        {
            VueReglages.Objectif o = InterfaceWeb.Objectif(nom);
            if (o != null) { LotObjectif(o, o.Nom); return; }
            switch (nom)
            {
                case "tout-optimiser": LotObjectif(null, "Optimiser mon PC"); break;
                case "auto": Lot(l => { HashSet<string> ids = OffreProMachine.Ouverts(Hardware.AutoTuneIds(l, Hardware.Detect(), Hardware.LevelBalanced), l); return t => ids.Contains(t.Id); }, true, "Auto — adapté à ton PC"); break;
                case "recommande": Lot(l => t => t.Recommended, true, "Recommandé"); break;
                case "sur": Lot(l => t => t.Sur, true, "Sûr — annulable à l'identique"); break;
                case "esport": if (OffreProMachine.Demande(this, FonctionPro.PresetEsport)) Lot(l => t => t.Esport, true, "eSport"); break;
                case "dernier-lot": Lot(l => { List<string> ids = RetourMachine.Lot(); return t => ids.Contains(t.Id); }, false, "dernier lot appliqué"); break;
                case "tout-retablir":
                    if (MessageBox.Show(this, "Remettre ce PC comme avant ONYX ?\n\n"
                        + "Ce qu'ONYX a changé est remis : optimisations, pilote NVIDIA, réseau, services et réglages de jeux. "
                        + "Ce qu'il n'a pas touché reste tel quel.\n\nUne sauvegarde du registre est faite avant.",
                        "ONYX", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK)
                        TravailWeb(() => RetourMachine.Tout(TweaksWeb(), Log).Texte());
                    break;
                case "prouver": OpenDialog(new PreuveForm(TweaksWeb())); ToutARelire(); break;
                case "competition": OpenDialog(new CompetitionForm(TweaksWeb())); ToutARelire(); break;
                case "rejouer":
                    if (_webJeu != null && !GameDetailForm.Demarre(_webJeu))
                        MessageBox.Show(this, "Exécutable introuvable. Lance le jeu depuis la page Jeux.", "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    break;
                case "offre": OpenDialog(new OffreProForm()); ToutARelire(); break;
                case "compte": OpenDialog(new AccountForm()); ToutARelire(); break;
                case "annee": OpenDialog(new MonAnneeForm()); break;
                case "langue": MenuLangue(); break;
                case "maj": ShowUpdateCheck(); break;
                case "mode-jeu": ToggleBoost(); break;
                case "memoire": LibereMemoire(); break;
                case "console": BasculeConsole(); break;
            }
        }

        private void LotObjectif(VueReglages.Objectif o, string titre)
        {
            Lot(l =>
            {
                HashSet<string> choisis = ChoisisWeb();
                var ids = new HashSet<string>(VueReglages.AAppliquer(VueReglages.De(o, l, choisis), Etat).Select(t => t.Id));
                return t => ids.Contains(t.Id);
            }, true, titre);
        }

        /// <summary>Même chemin que la page « Optimiser Windows » : état relu, aperçu, accord, moteur, bilan réel.</summary>
        private void Lot(Func<List<Tweak>, Func<Tweak, bool>> choix, bool apply, string titre)
        {
            if (!PrendLot("Lecture de l'état actuel…")) return;
            Task.Run(() =>
            {
                List<Tweak> lot = null; Dictionary<string, bool?> etats = null; string erreur = null;
                try { List<Tweak> l = TweaksWeb(); lot = l.Where(choix(l)).ToList(); etats = lot.ToDictionary(t => t.Id, Etat); }
                catch (Exception ex) { JournalTechnique.Echec("Interface web : lot", ex); erreur = ex.Message; }
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        RendLot();
                        if (erreur != null) { MessageBox.Show(this, erreur, "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Error); return; }
                        if (lot.Count == 0) { MessageBox.Show(this, apply ? "Rien à appliquer : tout est déjà en place." : "Rien à annuler.", "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
                        if (MessageBox.Show(this, VueReglages.Apercu(apply, titre, lot, t => etats[t.Id]), "ONYX", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
                        TravailWeb(() => { EngineResult r = Engine.Run(lot, apply, apply, false, Log); return r.Bilan(apply) + r.Details(); });
                    }));
                }
                catch (InvalidOperationException) { }   // fenêtre fermée entre-temps
            });
        }

        private bool PrendLot(string texte)
        {
            if (System.Threading.Interlocked.Exchange(ref _webLot, 1) == 1) { EvenementWeb("notice", Langue.T("Une opération est déjà en cours.")); return false; }
            EvenementWeb("travail", Langue.T(texte));
            return true;
        }

        private void RendLot() { System.Threading.Interlocked.Exchange(ref _webLot, 0); EvenementWeb("travail", null); }

        private void TravailWeb(Func<string> travail)
        {
            if (!PrendLot("Réglages en cours…")) return;
            Task.Run(() =>
            {
                string bilan;
                try { bilan = travail(); }
                catch (Exception ex) { JournalTechnique.Echec("Interface web : lot", ex); bilan = "Opération interrompue : " + ex.Message; }
                try { BeginInvoke((Action)(() => { RendLot(); ToutARelire(); MessageBox.Show(this, bilan, "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Information); })); }
                catch (InvalidOperationException) { }   // fenêtre fermée entre-temps
            });
        }
    }
}
