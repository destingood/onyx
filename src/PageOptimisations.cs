using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BTOptimizer
{
    // Page Optimisations, deux vues du même moteur (Engine.Run applique/retablit chaque optimisation) :
    // Simple = six objectifs en mots courants (PanneauObjectifs) ; Expert = toutes les cartes, peintes
    // par un seul controle virtualise (TweakListe) : ouverture < 150 ms.
    internal class PageOptimisations : FpsPage
    {
        private readonly List<Tweak> _tweaks;
        private TweakListe _liste;
        private Panel _chips;
        private string _filter = null; // null = tout
        private readonly List<Button> _chipBtns = new List<Button>();
        private bool _built;
        private bool _statesLoaded;
        private TextBox _search;
        private string _query = "";
        private readonly BufferedPanel _boiteRecherche = new BufferedPanel();

        // Vue Simple : panneau créé à la première demande, sélection calculée une fois (elle interroge le matériel).
        private PanneauObjectifs _objectifs;
        private VueReglages.Objectif _detail;      // objectif ouvert en détail ; null = les six objectifs
        private HashSet<string> _choisis;
        private Button _bSimple, _bExpert, _bRetour;
        private bool _simple;

        private EtatVoulu _etatVoulu = EtatVoulu.Tous;
        private readonly Dictionary<string, bool?> _connus = new Dictionary<string, bool?>();   // dernier état relu ; fil graphique seulement

        public PageOptimisations(DashboardForm host) : base(host)
        {
            _tweaks = Catalog.All();
            Build();
        }

        public override void OnShown()
        {
            _simple = VueMachine.Actuelle == Vue.Simple;
            MarquePro();
            PoseVue();
        }

        private void Choisit(Vue v)
        {
            if ((v == Vue.Simple) == _simple) return;
            VueMachine.Choisit(v);
            _simple = v == Vue.Simple;
            _detail = null;
            PoseVue();
        }

        private void PoseVue()
        {
            if (_simple && _objectifs == null)
            {
                _objectifs = new PanneauObjectifs();
                _objectifs.Applique += AppliqueObjectif;
                _objectifs.Detaille += o => { _detail = o; PoseVue(); };
                Controls.Add(_objectifs);
            }
            bool objectifs = _simple && _detail == null;
            StyleChip(_bSimple, _simple); StyleChip(_bExpert, !_simple);
            _bSimple.AccessibleDescription = _simple ? "Vue actuelle" : ""; _bExpert.AccessibleDescription = _simple ? "" : "Vue actuelle";
            _liste.Technique = !_simple;
            _liste.Visible = !objectifs;
            if (_objectifs != null) _objectifs.Visible = objectifs;
            foreach (Control c in new Control[] { _chips, _boiteRecherche, _bProve, _bAuto, _bSur, _bReco, _bEsport, _bCompet }) c.Visible = !_simple;
            _bRevoir.Visible = !_simple && _filter == FiltreAvis;
            _bRetour.Visible = _simple && _detail != null;
            if (Host != null) Host.SetPageToolsVisible(!_simple);
            DoLayout();
            if (!objectifs) { Populate(); _built = true; }
            Invalidate();
            RefreshStatesAsync();
        }

        /// <summary>Un objectif, ou tous : seulement ce qui n'est pas déjà en place.</summary>
        private void AppliqueObjectif(VueReglages.Objectif o)
        {
            if (_choisis == null) return;
            var ids = new HashSet<string>();
            foreach (Tweak t in VueReglages.AAppliquer(VueReglages.De(o, _tweaks, _choisis), Connu)) ids.Add(t.Id);
            Batch(t => ids.Contains(t.Id), true, o == null ? "Optimiser mon PC" : o.Nom);
        }

        private bool? Connu(Tweak t) { bool? v; return _connus.TryGetValue(t.Id, out v) ? v : null; }

        private void Build()
        {
            _chips = new Panel();
            _chips.SetBounds(34, 90, 10, 40);   // sous le sous-titre (compteur d'actives) dessiné à y=64
            _chips.BackColor = Color.Transparent;
            Controls.Add(_chips);

            _liste = new TweakListe();
            _liste.Bascule += OnToggle;
            Controls.Add(_liste);

            _search = new TextBox();
            _search.PlaceholderText = "Rechercher une optimisation…"; _search.AccessibleName = "Rechercher une optimisation : nom, mot courant, identifiant ou clé de registre";
            _search.BackColor = FpsUi.Card; _search.ForeColor = FpsUi.Ink;
            _search.BorderStyle = BorderStyle.None; _search.Font = FpsUi.Body;
            _search.TextChanged += (s, e) => { _query = _search.Text.Trim(); if (_built) { Populate(); RefreshStatesAsync(); } };
            _search.GotFocus += (s, e) => _boiteRecherche.Invalidate(); _search.LostFocus += (s, e) => _boiteRecherche.Invalidate();
            _boiteRecherche.BackColor = Color.Transparent;
            _boiteRecherche.Paint += (s, e) => OnyxDesign.PaintCard(e.Graphics, _boiteRecherche.ClientRectangle, FpsUi.Card, _search.Focused ? FpsUi.GoldDim : FpsUi.Border, 8);
            _boiteRecherche.Controls.Add(_search); Controls.Add(_boiteRecherche);

            _bSimple = OnyxDesign.Button("Simple"); _bExpert = OnyxDesign.Button("Expert"); _bRetour = OnyxDesign.Button("← Tous les objectifs");
            foreach (Button b in new[] { _bSimple, _bExpert }) { b.Size = new Size(74, 32); b.FlatAppearance.BorderSize = 1; Controls.Add(b); }
            _bSimple.Name = "vue-simple"; _bExpert.Name = "vue-expert";
            _bSimple.Click += (s, e) => Choisit(Vue.Simple); _bExpert.Click += (s, e) => Choisit(Vue.Expert);
            _tip.SetToolTip(_bSimple, "Des objectifs en mots courants : ONYX choisit les réglages.");
            _tip.SetToolTip(_bExpert, "Chaque réglage, avec ses clés de registre, son niveau de preuve et sa commande.");
            _bRetour.Size = new Size(160, 32); _bRetour.Visible = false; _bRetour.Name = "objectifs-retour";
            _bRetour.Click += (s, e) => { _detail = null; PoseVue(); };
            Controls.Add(_bRetour);

            BuildPresets();
            BuildChips();
            Resize += (s, e) => DoLayout();
            DoLayout();
        }

        // Puce qui ne montre que les réglages discutés ; ce n'est pas une catégorie du catalogue.
        private const string FiltreAvis = "avis";
        private Button _bRevoir, _bCompet, _bProve, _bAuto, _bReco, _bSur, _bEsport, _bReset, _bLot;
        private readonly ToolTip _tip = new ToolTip { AutoPopDelay = 15000, InitialDelay = 300 };

        private void BuildPresets()
        {
            _bReco = OnyxDesign.AccentButton("Recommandé"); _bReco.Height = 30; _bReco.Width = 118;
            _bReco.Click += (s, e) => Batch(t => t.Recommended, true, "Recommandé");
            // « Sûr » : seulement ce qui s'annule à l'identique, sans effet de bord, au gain mesuré ou sans enjeu de performance.
            _bSur = OnyxDesign.Button("Sûr"); _bSur.Height = 30; _bSur.Width = 70; _bSur.ForeColor = FpsUi.Gold;
            _bSur.Click += (s, e) => Batch(t => t.Sur, true, "Sûr — annulable à l'identique");
            _tip.SetToolTip(_bSur, "Seulement des réglages sans effet de bord, annulables à l'identique, au gain mesuré ou sans enjeu de performance.");
            _bEsport = OnyxDesign.Button("eSport"); _bEsport.Height = 30; _bEsport.Width = 82; _bEsport.ForeColor = FpsUi.Gold;
            _bEsport.Click += (s, e) => { if (OffreProMachine.Demande(FindForm(), FonctionPro.PresetEsport)) Batch(t => t.Esport, true, "eSport"); MarquePro(); };
            // Seulement ce qu'ONYX a posé : réécrire tout le catalogue écraserait des réglages que l'utilisateur a faits lui-même.
            _bReset = OnyxDesign.Button("Tout rétablir"); _bReset.Height = 30; _bReset.Width = 108; _bReset.ForeColor = FpsUi.Err;
            _bReset.Click += (s, e) => ToutRetablir();
            _tip.SetToolTip(_bReset, "Défait tout ce qu'ONYX a changé sur ce PC, et rien d'autre.");
            _bLot = OnyxDesign.Button("↩ Annuler le dernier lot"); _bLot.Height = 30; _bLot.Width = 178;
            _bLot.Visible = false;   // montré par RefreshStatesAsync : le lot peut venir d'un autre écran
            _bLot.Click += (s, e) => { List<string> ids = RetourMachine.Lot(); Batch(t => ids.Contains(t.Id), false, "dernier lot appliqué"); };
            _tip.SetToolTip(_bLot, "Ton PC va moins bien depuis la dernière application ? Remet ce qu'elle a changé, sans toucher au reste.");
            Controls.Add(_bLot);
            _bAuto = OnyxDesign.AccentButton("⚙ Auto"); _bAuto.Height = 30; _bAuto.Width = 92;
            _bAuto.Click += (s, e) => ApplyAuto();
            // Optimisation PROUVÉE : applique par lots, mesure, annule ce qui dégrade (PreuveRun).
            _bProve = OnyxDesign.PrimaryButton("Optimiser et mesurer"); _bProve.Height = 30; _bProve.Width = 172;
            _bProve.Click += (s, e) =>
            {
                using (var f = new PreuveForm(_tweaks)) f.ShowDialog(FindForm());
                MarquePro();
                try { AppStats.Invalidate(); } catch { }
                RefreshStatesAsync();
            };
            // Mode COMPÉTITION : profils, Mode Jeu auto, eSport prouvé, plafond — annulable d'un clic.
            _bCompet = OnyxDesign.Button("🏁 Compétition"); _bCompet.Height = 30; _bCompet.Width = 130; _bCompet.ForeColor = FpsUi.Gold;
            _bCompet.Click += (s, e) =>
            {
                using (var f = new CompetitionForm(_tweaks)) f.ShowDialog(FindForm());
                MarquePro();
                try { AppStats.Invalidate(); } catch { }
                RefreshStatesAsync();
            };
            _bRevoir = OnyxDesign.AccentButton("Rétablir les déconseillés"); _bRevoir.Height = 30; _bRevoir.Width = 190; _bRevoir.Visible = false;
            _bRevoir.Click += (s, e) => RetablitDeconseilles();
            _tip.SetToolTip(_bRevoir, "Remet la valeur d'origine des réglages en place que les mesures publiées déconseillent.");
            Controls.Add(_bRevoir); Controls.Add(_bCompet); Controls.Add(_bProve); Controls.Add(_bAuto); Controls.Add(_bReco); Controls.Add(_bSur); Controls.Add(_bEsport); Controls.Add(_bReset);
        }

        // Auto-tune : détecte le matériel et applique la sélection adaptée (niveau équilibré).
        // « PRO » sur les boutons fermés : on sait avant de cliquer. Relu à chaque affichage, une clé peut venir d'être saisie.
        private void MarquePro()
        {
            string s = OffreProMachine.Permis(FonctionPro.PresetEsport) ? "" : " · PRO";
            int plus = s.Length > 0 ? 42 : 0;
            if (LangueMachine.Origine(_bEsport) == "eSport" + s) return;
            _bEsport.Text = "eSport" + s; _bEsport.Width = 82 + plus;
            _bProve.Text = "Optimiser et mesurer" + s; _bProve.Width = 172 + plus;
            _bCompet.Text = "🏁 Compétition" + s; _bCompet.Width = 130 + plus;
            _choisis = null;   // la sélection automatique dépend de l'offre
            DoLayout();
        }

        private void ApplyAuto()
        {
            Cursor = Cursors.WaitCursor;
            Task.Run(() =>
            {
                var ids = new HashSet<string>();
                try { HwProfile hw = Hardware.Detect(); ids = OffreProMachine.Ouverts(Hardware.AutoTuneIds(_tweaks, hw, Hardware.LevelBalanced), _tweaks); } catch { }
                try { BeginInvoke((Action)(() => { Cursor = Cursors.Default; Batch(t => ids.Contains(t.Id), true, "Auto — adapté à ton PC"); })); } catch { }
            });
        }


        // Réglages en place que les avis publiés déconseillent : l'état est relu, puis Batch demande l'accord.
        private void RetablitDeconseilles()
        {
            Cursor = Cursors.WaitCursor;
            _bRevoir.Enabled = false;
            Task.Run(() =>
            {
                var ids = new HashSet<string>();
                foreach (Tweak t in _tweaks)
                    try { if (AvisReglages.EstHorsAuto(t.Id) && t.Check != null && AvisReglages.ARevoir(t.Id, t.Check() == true)) ids.Add(t.Id); }
                    catch { }   // état illisible : le réglage n'est pas proposé
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        Cursor = Cursors.Default;
                        _bRevoir.Enabled = true;
                        if (ids.Count == 0) MessageBox.Show(FindForm(), "Aucun réglage déconseillé n'est en place.", "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        else Batch(t => ids.Contains(t.Id), false, "déconseillés par les mesures publiées");
                    }));
                }
                catch { }   // page fermée entre-temps
            });
        }

        private void Batch(Func<Tweak, bool> selector, bool apply, string label)
        {
            var list = new List<Tweak>();
            foreach (Tweak t in _tweaks) if (selector(t)) list.Add(t);
            if (list.Count == 0) return;
            // L'aperçu annonce ce qui est déjà en place : relu maintenant, hors du fil graphique, pas repris de l'écran.
            LotsActifs(false); Cursor = Cursors.WaitCursor;
            Task.Run(() =>
            {
                var etats = Relit(list);
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        Cursor = Cursors.Default; LotsActifs(true);
                        string apercu = VueReglages.Apercu(apply, label, list, t => etats[t.Id]);
                        if (MessageBox.Show(FindForm(), apercu, "ONYX", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
                        EnFond(() =>
                        {
                            EngineResult r = Engine.Run(list, apply, apply, false, Host.Log);  // backup .reg oui, point de restauration non (trop lent)
                            return r.Bilan(apply) + r.Details();
                        });
                    }));
                }
                catch (InvalidOperationException) { }   // page fermée entre-temps
            });
        }

        private static Dictionary<string, bool?> Relit(IEnumerable<Tweak> l)
        {
            var r = new Dictionary<string, bool?>();
            foreach (Tweak t in l)
            {
                bool? v = null;
                try { if (t.Check != null) v = t.Check(); } catch (Exception) { }   // état illisible : « je ne sais pas »
                r[t.Id] = v;
            }
            return r;
        }

        private void ToutRetablir()
        {
            if (MessageBox.Show(FindForm(), "Remettre ce PC comme avant ONYX ?\n\n"
                + "Ce qu'ONYX a changé est remis : optimisations, pilote NVIDIA, réseau, services et réglages de jeux. "
                + "Ce qu'il n'a pas touché reste tel quel.\n\nUne sauvegarde du registre est faite avant.",
                "ONYX", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            EnFond(() => RetourMachine.Tout(_tweaks, Host.Log).Texte());
        }

        // Travail long : boutons coupés pendant, bilan réel affiché à la fin, y compris en cas d'erreur.
        private void EnFond(Func<string> travail)
        {
            LotsActifs(false);
            Task.Run(() =>
            {
                string bilan;
                try { bilan = travail(); }
                catch (Exception ex) { bilan = "Opération interrompue : " + ex.Message; Host.Log(bilan, 3); }
                try { AppStats.Invalidate(); } catch { }  // l'état opti a changé : dashboard/collection recalculeront
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        LotsActifs(true);
                        RefreshStatesAsync();
                        MessageBox.Show(FindForm(), bilan, "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }));
                }
                catch { }   // page fermée entre-temps
            });
        }

        private void LotsActifs(bool oui)
        {
            _bAuto.Enabled = _bReco.Enabled = _bSur.Enabled = _bEsport.Enabled = _bReset.Enabled = _bLot.Enabled = oui;
            if (_objectifs != null) _objectifs.Actifs(oui);
        }

        private void BuildChips()
        {
            int x = 0;
            AddChip("Tout", null, ref x);
            AddChip("Avis", FiltreAvis, ref x);
            foreach (string c in Cat.Order) AddChip(Short(c), c, ref x);
            x += 12;   // l'état n'est pas une catégorie : il s'ajoute au filtre choisi
            AjouteEtat("Actifs", EtatVoulu.Actifs, "Seulement ce qui est en place", ref x);
            AjouteEtat("Inactifs", EtatVoulu.Inactifs, "Seulement ce qui peut encore être activé sur ce PC", ref x);
            AjouteEtat("Sans effet ici", EtatVoulu.SansEffet, "Ce que ce Windows ignore : ni compté, ni appliqué", ref x);
            _chips.Width = x;
        }

        private readonly List<Button> _etatBtns = new List<Button>();

        private void AjouteEtat(string texte, EtatVoulu etat, string aide, ref int x)
        {
            Button b = Puce(texte, ref x);
            b.Tag = etat; b.Name = "etat-" + etat; _tip.SetToolTip(b, aide);
            b.Click += (s, e) =>
            {
                _etatVoulu = _etatVoulu == etat ? EtatVoulu.Tous : etat;   // un second clic retire le filtre
                foreach (Button c in _etatBtns) StyleChip(c, (EtatVoulu)c.Tag == _etatVoulu);
                Populate(); RefreshStatesAsync();
            };
            _etatBtns.Add(b);
            StyleChip(b, false);
        }

        private static string Short(string cat)
        {
            // Retire l'emoji de tete pour les puces.
            int sp = cat.IndexOf(' ');
            return sp > 0 && sp <= 3 ? cat.Substring(sp + 1) : cat;
        }

        private Button Puce(string text, ref int x)
        {
            var b = OnyxDesign.Button(text);
            b.Text = text;
            b.AutoSize = false;
            b.Height = 30;
            b.Width = TextRenderer.MeasureText(text, FpsUi.Small).Width + 26;
            b.Left = x; b.Top = 4;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 1;
            b.Font = FpsUi.Small;
            b.Cursor = Cursors.Hand;
            _chips.Controls.Add(b);
            _chipBtns.Add(b);
            x += b.Width + 8;
            return b;
        }

        private void AddChip(string text, string cat, ref int x)
        {
            Button b = Puce(text, ref x);
            b.Tag = cat;
            b.Click += (s, e) => { _filter = (string)((Button)s).Tag; StyleChips(); _bRevoir.Visible = _filter == FiltreAvis; DoLayout(); Populate(); RefreshStatesAsync(); };
            StyleChip(b, cat == _filter);
        }

        private void StyleChips() { foreach (var b in _chipBtns) if (!_etatBtns.Contains(b)) StyleChip(b, (string)b.Tag == _filter); }

        private void StyleChip(Button b, bool on)
        {
            b.FlatAppearance.BorderColor = on ? FpsUi.Gold : FpsUi.Border;
            b.BackColor = on ? FpsUi.BlendGold(FpsUi.Card, 0.12f) : FpsUi.Card;
            b.ForeColor = on ? FpsUi.Gold : FpsUi.Dim;
        }

        private void Populate()
        {
            _liste.Definir(Visibles());
            Invalidate(new Rectangle(0, 0, ClientSize.Width, 90));   // sous-titre (compteur)
        }

        private List<Tweak> Visibles()
        {
            if (_simple) return _detail == null || _choisis == null ? new List<Tweak>() : VueReglages.De(_detail, _tweaks, _choisis);
            var visibles = new List<Tweak>();
            foreach (Tweak t in _tweaks)
            {
                if (_filter == FiltreAvis ? AvisReglages.De(t.Id) == null : _filter != null && t.Category != _filter) continue;
                if (!FicheReglage.Correspond(t, _query) || !VueReglages.Garde(_etatVoulu, t.HorsPortee != null, Connu(t))) continue;
                visibles.Add(t);
            }
            // Les déconseillés d'abord : c'est eux que l'on vient vérifier. Le tri de List n'étant pas stable, deux passes.
            if (_filter == FiltreAvis)
            {
                var tries = visibles.FindAll(t => AvisReglages.EstHorsAuto(t.Id));
                tries.AddRange(visibles.FindAll(t => !AvisReglages.EstHorsAuto(t.Id)));
                visibles = tries;
            }
            return visibles;
        }

        private void OnToggle(Tweak t, bool apply)
        {
            if (apply && OffrePro.ReglagePro(t.Id) && !OffreProMachine.Demande(FindForm(), FonctionPro.ProfilsJeu)) { _liste.Etat(t.Id, false); return; }
            _liste.Occupe(t.Id, true);
            var list = new List<Tweak>(); list.Add(t);
            Task.Run(() =>
            {
                try { Engine.Run(list, apply, false, false, Host.Log); } catch { }
                try { AppStats.Invalidate(); } catch { }  // une opti a changé : invalide le cache partagé
                bool? st = null; try { st = t.Check != null ? t.Check() : (bool?)apply; } catch { }
                bool final = st ?? apply;
                try { BeginInvoke((Action)(() => { _connus[t.Id] = st; _liste.Etat(t.Id, final); _liste.Occupe(t.Id, false); Invalidate(new Rectangle(0, 0, ClientSize.Width, 90)); })); } catch { }
            });
        }

        // Champ et non _bLot.Visible : ce dernier rend « faux » tant que la page elle-même est cachée.
        private bool _aUnLot;

        private void MontreLot(bool oui)
        {
            _aUnLot = oui;
            _bLot.Visible = oui;
            DoLayout();
        }

        private void RefreshStatesAsync()
        {
            // Vue Simple ou filtre par état : il faut tout connaître. Sinon, relire ce qui est affiché suffit.
            bool simple = _simple, tout = simple || _etatVoulu != EtatVoulu.Tous;
            var snapshot = new List<Tweak>();
            if (tout) snapshot.AddRange(_tweaks); else for (int i = 0; i < _liste.Nombre; i++) snapshot.Add(_liste.At(i));
            HashSet<string> choisis = _choisis;
            Task.Run(() =>
            {
                bool lot = RetourMachine.Lot().Count > 0;
                try { BeginInvoke((Action)(() => MontreLot(lot))); } catch { }   // page fermée entre-temps
                if (simple)
                {
                    // Sélection prudente : celle du bouton « Tout optimiser », sans ce qui a déjà cassé des jeux ou des boutiques.
                    if (choisis == null)
                        try { choisis = OffreProMachine.Ouverts(Hardware.OneClickIds(_tweaks, Hardware.Detect(), Hardware.LevelBalanced), _tweaks); }
                        catch (Exception ex) { Host.Log("Sélection pour ce PC impossible : " + ex.Message, 3); }
                    if (choisis != null) snapshot = VueReglages.De(null, _tweaks, choisis);
                }
                Dictionary<string, bool?> res = Relit(snapshot);
                try { BeginInvoke((Action)(() => MontreEtats(res, choisis))); }
                catch { }
            });
        }

        private void MontreEtats(Dictionary<string, bool?> res, HashSet<string> choisis)
        {
            bool premiere = _choisis == null && choisis != null;
            if (choisis != null) _choisis = choisis;
            foreach (KeyValuePair<string, bool?> kv in res)
            {
                _connus[kv.Key] = kv.Value;
                if (kv.Value.HasValue) _liste.Etat(kv.Key, kv.Value.Value);
            }
            _statesLoaded = true; _liste.EtatsCharges();
            if (_objectifs != null && _choisis != null) _objectifs.Montre(_tweaks, _choisis, Connu);
            if (_etatVoulu != EtatVoulu.Tous || premiere) Populate();   // Definir ne bouge rien si la liste est la même
            Invalidate(new Rectangle(0, 0, ClientSize.Width, 90));
        }

        private void DoLayout()
        {
            if (_liste == null) return;
            int right = ClientSize.Width - 34;
            int y = Host != null && !_simple ? Host.ContentTop(96) : 96;   // vue Simple : pas de rangée d'outils
            _boiteRecherche.SetBounds(right - 250, 22, 250, 36);
            _search.SetBounds(12, 9, 226, 20);
            int vx = (_simple ? right : right - 262) - _bExpert.Width;
            _bExpert.Location = new Point(vx, 24); _bSimple.Location = new Point(vx - _bSimple.Width - 6, 24);
            if (_simple) { PlaceSimple(y, right); return; }
            if (_bReset != null)
            {
                int x = 34;
                foreach (Button b in new[] { _bRevoir, _bProve, _bAuto, _bSur, _bReco, _bEsport, _bCompet, _bLot, _bReset })
                {
                    if (b == _bRevoir && _filter != FiltreAvis) continue;
                    if (b == _bLot && !_aUnLot) continue;
                    if (x + b.Width > right && x > 34) { x = 34; y += 40; }
                    b.Location = new Point(x, y);
                    b.Height = 32;
                    x += b.Width + 8;
                }
                y += 48;
            }
            // Toutes les catégories restent accessibles, même dans une petite fenêtre.
            int chipX = 0, chipY = 0, chipWidth = Math.Max(200, right - 34);
            foreach (Button b in _chipBtns)
            {
                if (chipX + b.Width > chipWidth && chipX > 0) { chipX = 0; chipY += 36; }
                b.Location = new Point(chipX, chipY);
                chipX += b.Width + 8;
            }
            _chips.SetBounds(34, y, chipWidth, chipY + 32);
            // Un bouton passé à la ligne arrive là où étaient encore les filtres : sans cela, il garde leur dessin.
            if (_bReset != null)
                foreach (Button b in new[] { _bRevoir, _bProve, _bAuto, _bSur, _bReco, _bEsport, _bCompet, _bLot, _bReset }) b.Invalidate();
            int ft = _chips.Bottom + 16;
            var cible = new Rectangle(34, ft, ClientSize.Width - 50, Math.Max(80, ClientSize.Height - ft - 16));
            if (_liste.Bounds != cible) _liste.Bounds = cible;
        }

        // Le retour en arrière reste au même endroit, toujours visible : c'est ce qui rassure avant de cliquer.
        private void PlaceSimple(int y, int right)
        {
            int bas = ClientSize.Height - 48, x = right;
            foreach (Button b in new[] { _bReset, _bLot })
            {
                if (b == _bLot && !_aUnLot) continue;
                x -= b.Width; b.Location = new Point(x, bas); b.Height = 32; x -= 8;
            }
            if (_detail != null) { _bRetour.Location = new Point(34, y); y += 46; }
            var cible = new Rectangle(34, y, ClientSize.Width - 50, Math.Max(80, bas - y - 10));
            if (_detail != null) { if (_liste.Bounds != cible) _liste.Bounds = cible; }
            else if (_objectifs != null && _objectifs.Bounds != cible) _objectifs.Bounds = cible;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            PaintPremiumTitle(e.Graphics, "Optimiser Windows", Subtitle());
            if (_simple)
                OnyxDesign.Text(e.Graphics, "Quelque chose ne va pas ? Tout se défait ici.", FpsUi.Body, FpsUi.Dim,
                    new Rectangle(34, ClientSize.Height - 42, Math.Max(1, (_aUnLot ? _bLot.Left : _bReset.Left) - 50), 22));
        }

        // Sous-titre vivant : nombre d'optimisations actives (vue complète) ou nombre affiché (vue filtrée).
        private string Subtitle()
        {
            if (_simple) return _detail == null ? "Choisis un objectif, ou laisse ONYX tout régler." : _detail.Nom + ". " + _detail.Phrase;
            if (!_built || _liste == null) return null;
            int shown = _liste.Nombre;
            if (_filter == null && _query.Length == 0 && _etatVoulu == EtatVoulu.Tous)
            {
                if (!_statesLoaded) return shown + " optimisations";
                // Même compte que l'accueil : ce que ce Windows ignore n'est pas « à faire ».
                int ignores = _tweaks.FindAll(t => t.HorsPortee != null).Count;
                return _liste.Actives() + " / " + (shown - ignores) + " optimisations actives" + (ignores > 0 ? "  ·  " + ignores + " sans effet sur ce Windows" : "");
            }
            string s = shown + (shown > 1 ? " optimisations affichées" : " optimisation affichée");
            if (_query.Length > 0 && _search != null) s += "  ·  « " + _search.Text.Trim() + " »";
            return s;
        }
    }
}
