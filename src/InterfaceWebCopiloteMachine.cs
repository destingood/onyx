using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BTOptimizer
{
    /// <summary>
    /// Copilote NIX : réponses à la page. Une écriture suit toujours le même chemin : proposition (rien n'est changé), ticket à usage unique,
    /// accord dans la page, second accord dans une fenêtre Windows si elle touche le système, état relu, ligne au journal avec son retour.
    /// </summary>
    internal partial class DashboardForm
    {
        private readonly Copilote.Guichet _guichet = new Copilote.Guichet();
        private DocAssistant.Reply _derniereReponse;
        private volatile string _viseeCopilote;
        private static readonly Lazy<HwProfile> _materielCopilote = new Lazy<HwProfile>(Hardware.Detect);

        /// <summary>Vrai si la commande est une de celles du Copilote. Tout est déjà validé par InterfaceWeb.Autorise.</summary>
        private bool RecoitCopilote(InterfaceWeb.Demande d)
        {
            switch (d.Cmd)
            {
                case "copilote-etat": Releve(d, () => { ReprendServeurCopilote(); return EtatCopilote(); }); return true;
                case "copilote-regle": Releve(d, () => { CopiloteMachine.Change(r => Copilote.Regle(r, d.Nom, d.Texte)); if (d.Nom == "serveurMcp") OuvreServeurCopilote(); return EtatCopilote(); }); return true;
                case "copilote-cle": Apres(null, () => { SaisitCle(d.Nom); Releve(d, EtatCopilote); }); return true;
                case "copilote-sans-cle": Releve(d, () => { OublieMoteur(d.Nom); return EtatCopilote(); }); return true;
                case "copilote-test": Suit(d, async () => await CopiloteMachine.Essaie(d.Nom)); return true;
                case "copilote-ia": EnvoieCopilote(d); return true;
                case "copilote-stop": CopiloteMachine.Arrete(d.Nom); Repond(d.Id, null); return true;
                case "copilote-lit": Releve(d, () => LitCopilote(d.Nom, d.Texte)); return true;
                case "copilote-demande": Releve(d, () => DemandeCopilote(d.Texte)); return true;
                case "copilote-propose": Suit(d, () => ProposeCopilote(d.Nom, d.Texte)); return true;
                case "copilote-execute": Suit(d, () => ExecuteCopilote(d.Nom)); return true;
                case "copilote-refuse": Releve(d, () => RefuseCopilote(d.Nom)); return true;
                case "copilote-annule": Suit(d, () => AnnuleCopilote(d.Nom)); return true;
                case "copilote-journal": Releve(d, () => JournalCopilote(d.Nom, d.Texte)); return true;
                case "copilote-journal-vide": Releve(d, () => { CopiloteMachine.VideJournal(); return JournalCopilote(null, null); }); return true;
                case "copilote-mcp": Apres(null, () => { RegleMcp(d.Nom, d.Texte); Releve(d, EtatCopilote); }); return true;
                case "copilote-mcp-outils": Suit(d, () => OutilsMcp(d.Nom)); return true;
                case "copilote-dictee": DicteeCopilote(d); return true;
                case "copilote-lien": Apres(d, () => OuvreLien(d.Texte)); return true;
                case "copilote-visee": _viseeCopilote = d.Texte; Repond(d.Id, null); return true;
                case "copilote-exporte": Apres(null, () => { d.Nom = "onyx-copilote-memoire.json"; ExporteViseeWeb(d); }); return true;
                default: return false;
            }
        }

        /// <summary>Refus dont le texte est écrit pour le joueur : il s'affiche tel quel.</summary>
        private sealed class Refus : Exception { public Refus(string texte) : base(texte) { } }

        private void Suit(InterfaceWeb.Demande d, Func<Task<object>> travail)
        {
            Task.Run(async () =>
            {
                try { Repond(d.Id, await travail()); }
                catch (Refus ex) { RefuseWeb(d.Id, ex.Message); }
                catch (InvalidOperationException ex) { RefuseWeb(d.Id, ex.Message); }
                catch (Exception ex) { JournalTechnique.Echec("Copilote : " + d.Cmd, ex); RefuseWeb(d.Id, "L'action n'a pas abouti. Le détail est dans le journal."); }
            });
        }

        private T SurFil<T>(Func<T> lit) { return (T)Invoke(lit); }

        private bool Accepte(string question)
        {
            return SurFil(() => MessageBox.Show(this, question, "ONYX : Copilote", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2)) == DialogResult.Yes;
        }

        // ------------------------------------------------------------------ état et réglages
        private object EtatCopilote()
        {
            Copilote.Reglages r = CopiloteMachine.Reglages();
            Uri perso = Copilote.Adresse(r.Adresse);
            return InterfaceWeb.Objet("mode", r.Mode, "moteurLocal", r.MoteurLocal, "moteurCloud", r.MoteurCloud, "modeleLocal", r.ModeleLocal, "modeleCloud", r.ModeleCloud, "effort", r.Effort,
                "decharge", r.Decharge, "cachesDirects", r.CachesDirects, "micro", r.Micro, "lecture", r.Lecture, "serveurMcp", r.ServeurMcp, "portMcp", CopiloteServeur.Port, "partie", PartieEnCours(),
                "moteurs", Copilote.Moteurs.Select(m => InterfaceWeb.Objet("id", m.Id, "nom", Langue.T(m.Nom), "local", Copilote.EstLocal(m.Id, r.Adresse), "cle", m.Cle,
                    "pret", m.Id == "perso" ? perso != null : !m.Cle || CopiloteMachine.ACle(m.Id), "hote", m.Id == "perso" ? perso == null ? null : perso.Authority : new Uri(m.Base).Authority)).ToArray(),
                "serveurs", r.Serveurs.Select(s => InterfaceWeb.Objet("id", s.Id, "nom", s.Nom, "adresse", s.Adresse, "actif", s.Actif, "lecture", s.Lecture.ToArray())).ToArray());
        }

        private static void OublieMoteur(string moteur)
        {
            CopiloteMachine.OublieCle(moteur);
            if (moteur == "perso") CopiloteMachine.Change(r => r.Adresse = null);
        }

        /// <summary>Fenêtre Windows : la clé va du clavier au coffre de Windows, sans passer par la page ni par le journal.</summary>
        private void SaisitCle(string moteur)
        {
            Copilote.Moteur m = Copilote.MoteurDe(moteur);
            bool perso = moteur == "perso";
            if (!perso && !m.Cle) return;
            using (var f = new Form { Text = "Copilote : " + Langue.T(m.Nom), ClientSize = new Size(460, perso ? 250 : 190), FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, BackColor = Theme.PanelColor, ForeColor = Theme.InkColor })
            {
                int y = 16;
                var adresse = new TextBox { Location = new Point(16, 42), Width = 428, Text = CopiloteMachine.Reglages().Adresse ?? "", BackColor = Theme.FieldColor, ForeColor = Theme.InkColor, BorderStyle = BorderStyle.FixedSingle };
                if (perso)
                {
                    f.Controls.Add(new Label { Text = "Adresse du service (https, ou http sur ce PC)", AutoSize = true, Location = new Point(16, y) });
                    f.Controls.Add(adresse);
                    y = 80;
                }
                var cle = new TextBox { Location = new Point(16, y + 26), Width = 428, UseSystemPasswordChar = true, MaxLength = 400, BackColor = Theme.FieldColor, ForeColor = Theme.InkColor, BorderStyle = BorderStyle.FixedSingle };
                f.Controls.Add(new Label { Text = perso ? "Clé (facultative)" : "Clé API", AutoSize = true, Location = new Point(16, y) });
                f.Controls.Add(cle);
                f.Controls.Add(new Label { Text = "Chiffrée par Windows pour ta session, sur ce PC. Tes questions partiront vers ce service, et c'est lui qui te les facture.", Location = new Point(16, y + 58), Size = new Size(428, 40), ForeColor = Theme.InkDimColor });
                var ok = new Button { Text = "Enregistrer", DialogResult = DialogResult.OK, Size = new Size(110, 30), Location = new Point(334, f.ClientSize.Height - 44), FlatStyle = FlatStyle.Flat, BackColor = Theme.AccentColor, ForeColor = Color.Black };
                var non = new Button { Text = "Annuler", DialogResult = DialogResult.Cancel, Size = new Size(96, 30), Location = new Point(230, f.ClientSize.Height - 44), FlatStyle = FlatStyle.Flat };
                f.Controls.Add(ok); f.Controls.Add(non);
                f.AcceptButton = ok; f.CancelButton = non;
                if (f.ShowDialog(this) != DialogResult.OK) return;
                if (perso)
                {
                    if (Copilote.Adresse(adresse.Text) == null) { MessageBox.Show(this, "Adresse refusée : il faut https://, ou http:// sur ce PC (127.0.0.1).", "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                    // Nouvelle adresse : l'ancienne clé n'y part jamais.
                    if (!string.Equals(CopiloteMachine.Reglages().Adresse, adresse.Text.Trim(), StringComparison.Ordinal)) CopiloteMachine.OublieCle("perso");
                    CopiloteMachine.Change(r => r.Adresse = adresse.Text.Trim());
                }
                string saisie = cle.Text.Trim();
                if (saisie.Length > 0 && saisie.All(c => c > ' ' && c < 127)) CopiloteMachine.GardeCle(moteur, saisie);
                else if (saisie.Length > 0) MessageBox.Show(this, "Cette clé contient un caractère impossible. Recopie-la.", "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void EnvoieCopilote(InterfaceWeb.Demande d)
        {
            string id = Copilote.Numero();
            Repond(d.Id, InterfaceWeb.Objet("id", id));
            Task.Run(() => CopiloteMachine.Envoie(id, d.Nom, d.Texte, PartieEnCours, o => EvenementWeb("copilote-flux", o)));
        }

        private void DicteeCopilote(InterfaceWeb.Demande d)
        {
            Repond(d.Id, null);
            if (!d.On || !CopiloteMachine.Reglages().Micro) { CopiloteMachine.Tais(); return; }
            Task.Run(() => CopiloteMachine.Ecoute(o => EvenementWeb("copilote-dictee", o)));
        }

        private void OuvreLien(string texte)
        {
            Uri u = Copilote.Lien(texte);
            if (MessageBox.Show(this, "Ouvrir cette adresse dans ton navigateur ?\n\n" + u.AbsoluteUri, "ONYX", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
                ChatActions.OpenUrlAction("", u.AbsoluteUri, "").Run(Log);
        }

        // ------------------------------------------------------------------ lectures
        private object LitCopilote(string nom, string texte)
        {
            switch (nom)
            {
                case "systeme": return SystemeCopilote();
                case "disques": return DisquesCopilote();
                case "nettoyage":
                    return Sys.CleanTargets().Where(t => t.SizeMB > 0).Select(t => InterfaceWeb.Objet("id", Copilote.Empreinte(t.Path ?? t.Name), "nom", Langue.T(t.Name), "mo", t.SizeMB, "nettoyable", Nettoyable(t))).ToArray();
                case "demarrage":
                    return Sys.ListStartup().Select(e => InterfaceWeb.Objet("id", IdDemarrage(e), "nom", e.Name, "actif", e.Enabled)).ToArray();
                case "dns":
                    return InterfaceWeb.Objet("actuel", DnsActuel(Sys.SnapshotDns()), "choix", Copilote.Resolveurs.Select(r => InterfaceWeb.Objet("id", r.Id, "nom", Langue.T(r.Nom), "serveurs", r.Serveurs ?? new string[0])).ToArray());
                default:
                    // Une recherche peut venir d'une IA : extraits de la base locale seulement, ni internet, ni action, ni mémoire écrite.
                    if (string.IsNullOrWhiteSpace(texte)) return null;
                    WebPrefs.CoupeIci = true;
                    try { return InterfaceWeb.Objet("texte", KnowledgeBase.Search(texte, 5)); }
                    finally { WebPrefs.CoupeIci = false; }
            }
        }

        private object SystemeCopilote()
        {
            HwProfile p = _materielCopilote.Value;
            HwSample s = Echantillon();
            bool lu = s != null;
            return InterfaceWeb.Objet("processeur", p.CpuName == "-" ? null : p.CpuName, "carteGraphique", p.GpuName == "-" ? null : p.GpuName, "memoireGo", p.RamGB > 0 ? p.RamGB : (object)null,
                "portable", p.IsLaptop, "hertzMax", p.MaxHz > 0 ? p.MaxHz : (object)null, "windows", Environment.OSVersion.Version.Build,
                "chargeProcesseur", lu && s.CpuLoad >= 0 ? Math.Round(s.CpuLoad) : (object)null, "chargeMemoire", lu && s.RamTotalMB > 0 ? Math.Round(s.RamLoad) : (object)null,
                "temperatureProcesseur", lu && !double.IsNaN(s.CpuTempC) ? Math.Round(s.CpuTempC) : (object)null, "temperatureCarte", lu && s.Gpu.Ok && s.Gpu.TempC > 0 ? s.Gpu.TempC : (object)null,
                "modeJeu", GameBoost.IsActive, "lu", DateTime.Now);
        }

        private static object[] DisquesCopilote()
        {
            var l = new List<object>();
            foreach (DriveInfo d in DriveInfo.GetDrives())
            {
                try
                {
                    if (!d.IsReady || d.DriveType != DriveType.Fixed || d.TotalSize <= 0) continue;
                    InterfaceWeb.Disque x = DisqueWeb(d);
                    l.Add(InterfaceWeb.Objet("nom", x.Nom, "libreGo", Math.Round(x.Libre / 1073741824.0, 1), "totalGo", Math.Round(x.Total / 1073741824.0, 1),
                        "pris", (int)Math.Round(100.0 * (x.Total - x.Libre) / x.Total), "type", x.Type, "systeme", x.Systeme));
                }
                catch (IOException) { }   // disque retiré pendant la lecture
                catch (UnauthorizedAccessException) { }
            }
            return l.ToArray();
        }

        private static bool Nettoyable(Sys.CleanTarget t) { return t.Kind == "temp" && t.Safety == 0 && !t.IsRecycleBin && !string.IsNullOrEmpty(t.Path); }

        private static string IdDemarrage(Sys.StartupEntry e) { return Copilote.Empreinte(e.Name + "|" + e.Command + "|" + e.Machine); }

        private static string DnsActuel(Dictionary<string, string[]> photo)
        {
            if (photo.Count == 0) return null;
            return string.Join(" ; ", photo.Values.Select(v =>
            {
                if (v == null) return Langue.T("Automatique (box)");
                Copilote.Dns connu = Array.Find(Copilote.Resolveurs, r => r.Serveurs != null && v.Length > 0 && r.Serveurs[0] == v[0]);
                return (connu == null ? "" : Langue.T(connu.Nom) + " : ") + string.Join(", ", v);
            }).Distinct());
        }

        // ------------------------------------------------------------------ moteur à règles (sans IA)
        private object DemandeCopilote(string texte)
        {
            DocAssistant.Reply r = DocAssistant.SafeAnswer(texte, null, Log, _derniereReponse);
            return Presente(r);
        }

        /// <summary>Une mesure part d'elle-même et sa suite arrive par événement ; un changement devient une proposition, comme tous les autres.</summary>
        private object Presente(DocAssistant.Reply r)
        {
            _derniereReponse = r;
            string suite = null;
            if (r.Action != null && r.Action.AutoRun && !r.Action.IsChange)
            {
                suite = Copilote.Numero();
                string id = suite; DocAssistant.ChatAction a = r.Action;
                Task.Run(() =>
                {
                    object o;
                    try { DocAssistant.Reply s = a.Run((m, n) => { Log(m, n); EvenementWeb("copilote-suite", InterfaceWeb.Objet("id", id, "etape", Langue.T(m))); }); o = s == null ? null : Presente(s); }
                    catch (Exception ex) { JournalTechnique.Echec("Copilote : mesure", ex); o = InterfaceWeb.Objet("texte", Langue.T("La mesure n'a pas abouti. Le détail est dans le journal."), "actions", new object[0]); }
                    EvenementWeb("copilote-suite", InterfaceWeb.Objet("id", id, "fin", true, "reponse", o));
                });
            }
            var actions = new List<DocAssistant.ChatAction>();
            if (r.Action != null && suite == null) actions.Add(r.Action);
            if (r.Plan != null) actions.AddRange(r.Plan.Where(a => a != null));
            if (r.Cards != null) actions.AddRange(r.Cards.Where(c => c != null && c.Fix != null).Select(c => c.Fix));
            string texte = string.Join("\n\n", new[] { r.Text }.Concat(r.Cards == null ? new string[0] : r.Cards.Where(c => c != null).Select(c => "- " + c.Text)).Concat(new[] { r.Footer }).Where(x => !string.IsNullOrWhiteSpace(x)).Select(Langue.T));
            return InterfaceWeb.Objet("texte", texte, "suite", suite, "outil", r.Tool == null ? null : r.Tool.Tool, "actions", actions.Where(a => a.Run != null).Distinct().Take(8).Select(a => Billet(new Copilote.Ticket
            {
                Outil = "regle", Titre = a.Label, Avant = "État actuel de ce PC", Apres = a.Label, Detail = a.Warning, Etat = a, Retour = false,
                Origine = "regles", Risque = a.IsChange ? Copilote.Risque.Privilegie : Copilote.Risque.Lecture,
            })).ToArray());
        }

        // ------------------------------------------------------------------ proposer, accepter, annuler
        private object Billet(Copilote.Ticket t)
        {
            string id = _guichet.Ajoute(t, DateTime.Now);
            return InterfaceWeb.Objet("ticket", id, "outil", t.Outil, "titre", Langue.T(t.Titre), "avant", Langue.T(t.Avant), "apres", Langue.T(t.Apres), "detail", Langue.T(t.Detail), "risque", Copilote.Code(t.Risque), "retour", t.Retour, "expire", 300);
        }

        private async Task<object> ProposeCopilote(string outil, string json)
        {
            Copilote.Parametres p = Copilote.LitParametres(outil, json);
            var t = new Copilote.Ticket { Outil = outil, P = p, Risque = Copilote.RisqueDe(outil), Retour = true };
            switch (outil)
            {
                case "nettoyage":
                    List<Sys.CleanTarget> c = Sys.CleanTargets().Where(x => Nettoyable(x) && p.Cibles.Contains(Copilote.Empreinte(x.Path)) && x.SizeMB > 0).ToList();
                    if (c.Count == 0) throw new Refus("Rien à nettoyer parmi ces dossiers.");
                    bool direct = CopiloteMachine.Reglages().CachesDirects;
                    t.Titre = "Nettoyer les fichiers temporaires"; t.Etat = c; t.Retour = false;
                    t.Avant = Copilote.Taille(c.Sum(x => x.SizeMB)) + " : " + string.Join(", ", c.Select(x => Langue.T(x.Name)));
                    t.Apres = direct ? "Fichiers supprimés, sauf ceux en cours d'utilisation" : "Fichiers mis à la Corbeille, sauf ceux en cours d'utilisation";
                    t.Detail = direct ? "Suppression définitive : sans retour." : "La place est rendue quand tu vides la Corbeille. D'ici là, tu peux y reprendre un fichier.";
                    break;
                case "profil-jeu":
                    BTOptimizer.EnJeu.Etat e; lock (_verrouEnJeu) e = EtatEnJeu();
                    if (e.Profil == p.Id) throw new Refus("Ce profil est déjà en place.");
                    t.Titre = "Changer de profil En jeu"; t.Avant = NomProfil(e.Profil); t.Apres = NomProfil(p.Id); t.Etat = e.Profil;
                    t.Detail = "Change le viseur et les préférences de ce profil, rien dans le jeu lui-même.";
                    break;
                case "mode-jeu":
                    if (GameBoost.IsActive == p.On) throw new Refus(p.On ? "Le mode jeu est déjà actif." : "Le mode jeu est déjà coupé.");
                    t.Titre = p.On ? "Activer le mode jeu" : "Couper le mode jeu"; t.Avant = p.On ? "Mode jeu coupé" : "Mode jeu actif"; t.Apres = p.On ? "Mode jeu actif" : "Mode jeu coupé";
                    t.Detail = "Met en pause les programmes de fond choisis dans ONYX, et les relance ensuite.";
                    break;
                case "alerte-prix":
                    int app = 0; int? vise = null;
                    string nom = SurFil(() => PageOffres().NomOffre(p.Id, out app, out vise));
                    if (nom == null) throw new Refus("Cette offre n'a pas de fiche Steam, ou la liste a changé : relance la recherche.");
                    t.Titre = "Alerte de prix"; t.Avant = nom + " : " + (vise.HasValue ? vise > 0 ? Euros(vise.Value) : "suivi, sans prix visé" : "aucune alerte"); t.Apres = nom + " : " + Euros(p.Centimes);
                    t.Detail = "ONYX compare le prix Steam et te prévient. Aucun achat."; t.Etat = new[] { app, vise ?? -1 };
                    break;
                case "demarrage":
                    Sys.StartupEntry s = Sys.ListStartup().Find(x => IdDemarrage(x) == p.Id);
                    if (s == null) throw new Refus("Ce programme n'est plus dans la liste de démarrage.");
                    if (s.Enabled == p.On) throw new Refus(p.On ? "Ce programme démarre déjà avec Windows." : "Ce programme ne démarre déjà plus avec Windows.");
                    t.Titre = p.On ? "Laisser démarrer avec Windows" : "Ne plus démarrer avec Windows"; t.Etat = s;
                    t.Avant = s.Name + " : " + (s.Enabled ? "démarre avec Windows" : "ne démarre pas"); t.Apres = s.Name + " : " + (p.On ? "démarre avec Windows" : "ne démarre pas");
                    t.Detail = "Le programme n'est pas désinstallé. Effet à la prochaine ouverture de session.";
                    break;
                case "dns":
                    Dictionary<string, string[]> photo = Sys.SnapshotDns();
                    if (photo.Count == 0) throw new Refus("Aucune carte réseau active n'a été lue.");
                    Copilote.Dns r = Array.Find(Copilote.Resolveurs, x => x.Id == p.Id);
                    t.Titre = "Changer de DNS"; t.Avant = DnsActuel(photo); t.Apres = Langue.T(r.Nom) + (r.Serveurs == null ? "" : " : " + string.Join(", ", r.Serveurs)); t.Etat = r;
                    t.Detail = "Peut accélérer l'ouverture des pages, pas le ping en jeu. Si le nouveau DNS ne répond pas, ONYX remet l'ancien.";
                    break;
                case "mcp":
                    Copilote.ServeurMcp m = CopiloteMachine.Reglages().Serveurs.Find(x => x.Id == p.Id && x.Actif);
                    if (m == null) throw new Refus("Ce serveur n'est pas actif.");
                    t.Risque = CopiloteMcp.RisqueDe(m, p.Nom);
                    if (t.Risque == Copilote.Risque.Lecture) return InterfaceWeb.Objet("resultat", await AppelleMcp(m, p));
                    t.Titre = "Outil externe : " + p.Nom; t.Avant = m.Nom; t.Apres = CopiloteMcp.Court(p.Arguments, 400); t.Etat = m; t.Retour = false;
                    t.Detail = "Ce programme n'est pas celui d'ONYX : ONYX ne sait pas ce qu'il change, ni l'annuler.";
                    break;
            }
            if (t.Risque == Copilote.Risque.Privilegie && PartieEnCours()) throw new Refus("Partie en cours : ce changement attendra la fin.");
            return Billet(t);
        }

        private static string Euros(int centimes) { return (centimes / 100.0).ToString("0.00", Langue.Culture) + " €"; }
        private static string NomProfil(string id) { BTOptimizer.EnJeu.Profil p = BTOptimizer.EnJeu.Trouve(id); return p == null ? id : Langue.T(p.Nom); }

        private static Task<string> AppelleMcp(Copilote.ServeurMcp m, Copilote.Parametres p)
        {
            return CopiloteMachine.Mcp(m, "tools/call", "{\"name\":" + JsonSerializer.Serialize(p.Nom) + ",\"arguments\":" + p.Arguments + "}");
        }

        private object RefuseCopilote(string id)
        {
            Copilote.Ticket t = _guichet.Prend(id, DateTime.Now);
            if (t != null) CopiloteMachine.Note(LigneDe(t, "refuse", null, null));
            return null;
        }

        private static Copilote.Ligne LigneDe(Copilote.Ticket t, string statut, string detail, string retour)
        {
            return new Copilote.Ligne { Outil = t.Outil, Titre = t.Titre, Avant = t.Avant, Apres = t.Apres, Detail = detail, Statut = statut, Retour = retour, Risque = Copilote.Code(t.Risque), Origine = t.Origine };
        }

        private async Task<object> ExecuteCopilote(string id)
        {
            Copilote.Ticket t = _guichet.Prend(id, DateTime.Now);
            if (t == null) throw new Refus("Cette proposition a expiré ou a déjà servi. Redemande-la.");
            if (t.Risque == Copilote.Risque.Lecture)
            {
                // Mesure du moteur à règles, lancée par le clic du joueur.
                DocAssistant.Reply m = ((DocAssistant.ChatAction)t.Etat).Run(Log);
                return InterfaceWeb.Objet("statut", "fait", "detail", null, "ligne", null, "reponse", m == null ? null : Presente(m));
            }
            if (t.Risque == Copilote.Risque.Privilegie)
            {
                if (PartieEnCours()) throw new Refus("Partie en cours : ce changement attendra la fin.");
                if (!Accepte(Langue.T(t.Titre) + "\n\n" + Langue.T("Avant :") + " " + Langue.T(t.Avant) + "\n" + Langue.T("Après :") + " " + Langue.T(t.Apres) + "\n\n" + Langue.T(t.Detail) + "\n\n" + Langue.T("Confirmer ce changement ?")))
                {
                    CopiloteMachine.Note(LigneDe(t, "refuse", null, null));
                    return InterfaceWeb.Objet("statut", "refuse", "detail", Langue.T("Rien n'a été changé."), "ligne", null);
                }
            }
            if (!PrendLot("Copilote : changement en cours…")) throw new Refus("Une opération est déjà en cours.");
            Copilote.Ligne l;
            object reponse = null;
            try
            {
                if (t.Outil == "dns" || t.Outil == "demarrage") PointAvant(t);
                string detail, retour = null, statut = "fait";
                if (t.Outil == "mcp") { reponse = await AppelleMcp((Copilote.ServeurMcp)t.Etat, t.P); detail = "Le serveur a répondu."; }
                else if (t.Outil == "regle") { DocAssistant.Reply r = ((DocAssistant.ChatAction)t.Etat).Run(Log); detail = r == null ? "" : r.Text; reponse = r == null ? null : Presente(r); }
                else detail = Applique(t, out statut, out retour);
                l = LigneDe(t, statut, detail, retour);
            }
            catch (Refus ex) { l = LigneDe(t, "echec", ex.Message, null); }
            catch (Exception ex) { JournalTechnique.Echec("Copilote : " + t.Outil, ex); l = LigneDe(t, "echec", ex.Message, null); }
            finally { RendLot(); }
            CopiloteMachine.Note(l);
            return InterfaceWeb.Objet("statut", l.Statut, "detail", Langue.T(l.Detail), "ligne", LigneWeb(l), "reponse", reponse);
        }

        /// <summary>Point de restauration de Windows avant un changement du système. Refusé par Windows : le joueur décide, ONYX garde de toute façon l'état d'avant.</summary>
        private void PointAvant(Copilote.Ticket t)
        {
            try { Sys.CreateRestorePoint("ONYX : " + t.Titre, Log); }
            catch (Exception ex)
            {
                JournalTechnique.Echec("Copilote : point de restauration", ex);
                if (!Accepte("Windows n'a pas créé de point de restauration.\n\nONYX a noté l'état d'avant et saura le remettre. Continuer quand même ?")) throw new Refus("Rien n'a été changé.");
            }
        }

        /// <summary>Applique, relit, et rend ce qui permet de revenir. Le verdict vient de la relecture.</summary>
        private string Applique(Copilote.Ticket t, out string statut, out string retour)
        {
            statut = "fait"; retour = null;
            switch (t.Outil)
            {
                case "nettoyage":
                    var cibles = (List<Sys.CleanTarget>)t.Etat;
                    bool direct = CopiloteMachine.Reglages().CachesDirects;
                    long avant = cibles.Sum(c => c.SizeMB);
                    foreach (Sys.CleanTarget c in cibles) { c.VersCorbeille = !direct; Sys.CleanTargetNow(c, Log); }
                    HashSet<string> noms = cibles.Select(c => c.Path).ToHashSet();
                    long reste = Sys.CleanTargets().Where(c => c.Path != null && noms.Contains(c.Path)).Sum(c => c.SizeMB), parti = Math.Max(0, avant - reste);
                    statut = parti == 0 ? "echec" : reste > 0 ? "partiel" : "fait";
                    return parti == 0 ? "Aucun fichier n'a pu être déplacé : tous sont en cours d'utilisation, ou un jeu est ouvert."
                        : direct ? Copilote.Taille(parti) + " supprimés, " + Copilote.Taille(reste) + " encore en cours d'utilisation."
                        : Copilote.Taille(parti) + " mis à la Corbeille, " + Copilote.Taille(reste) + " encore en cours d'utilisation.";
                case "profil-jeu":
                    RegleEnJeu("profil|" + t.P.Id);
                    lock (_verrouEnJeu) if (EtatEnJeu().Profil != t.P.Id) throw new Refus("Le profil n'a pas changé à la relecture.");
                    retour = "{\"id\":" + JsonSerializer.Serialize((string)t.Etat) + "}";
                    return "Profil en place, relu.";
                case "mode-jeu":
                    BasculeModeJeu(t.P.On);
                    retour = "{\"on\":" + (t.P.On ? "false" : "true") + "}";
                    return t.P.On ? "Mode jeu actif." : "Mode jeu coupé.";
                case "alerte-prix":
                    var a = (int[])t.Etat;
                    int app = 0; int? vise = null;
                    SurFil<object>(() => { PageOffres().GesteWeb(new[] { "objectif", t.P.Id, t.P.Centimes.ToString(System.Globalization.CultureInfo.InvariantCulture) }); PageOffres().NomOffre(t.P.Id, out app, out vise); return null; });
                    if (app != a[0] || vise != t.P.Centimes) throw new Refus("L'alerte n'a pas été enregistrée : la liste des offres a changé.");
                    retour = "{\"app\":" + a[0] + ",\"centimes\":" + a[1] + "}";
                    return "Alerte enregistrée.";
                case "demarrage":
                    var s = (Sys.StartupEntry)t.Etat;
                    PoseDemarrage(IdDemarrage(s), t.P.On);
                    retour = "{\"id\":\"" + IdDemarrage(s) + "\",\"on\":" + (t.P.On ? "false" : "true") + "}";
                    return "Changement relu dans Windows.";
                case "dns":
                    var r = (Copilote.Dns)t.Etat;
                    Dictionary<string, string[]> photo = Sys.SnapshotDns();
                    Sys.SetDns(r.Serveurs, Log);
                    bool repond = r.Serveurs == null || r.Serveurs.Any(x => DnsBench.QueryMs(x, "www.google.com", 900, 2) >= 0);
                    bool pose = r.Serveurs == null || Sys.SnapshotDns().Values.Any(v => v != null && v.Length > 0 && v[0] == r.Serveurs[0]);
                    if (!repond || !pose) { Sys.RestoreDnsSnapshot(photo, Log); throw new Refus(repond ? "Windows n'a pas pris ce DNS : l'ancien est remis." : "Ce DNS ne répond pas depuis ton réseau : l'ancien est remis."); }
                    retour = JsonSerializer.Serialize(photo);
                    return "DNS en place, et il répond.";
                default: throw new Refus("Action bloquée.");
            }
        }

        private void BasculeModeJeu(bool on)
        {
            AutoJeu.Desapproprie();   // le joueur a choisi : l'automatique ne coupera plus ce mode tout seul
            if (on) GameBoost.Activate(Log); else GameBoost.Deactivate(Log);
            EvenementWeb("mode-jeu", GameBoost.IsActive);
            if (GameBoost.IsActive != on) throw new Refus("Le mode jeu n'a pas changé d'état.");
        }

        private static void PoseDemarrage(string id, bool on)
        {
            Sys.StartupEntry e = Sys.ListStartup().Find(x => IdDemarrage(x) == id);
            if (e == null) throw new Refus("Ce programme n'est plus dans la liste de démarrage.");
            Sys.SetStartupEnabled(e, on);
            e = Sys.ListStartup().Find(x => IdDemarrage(x) == id);
            if (e == null || e.Enabled != on) throw new Refus("Windows n'a pas gardé ce changement.");
        }

        /// <summary>Revenir en arrière n'est jamais bloqué : ni par une partie, ni par un second accord.</summary>
        private Task<object> AnnuleCopilote(string id)
        {
            Copilote.Ligne l = CopiloteMachine.Journal().Find(x => x.Id == id);
            if (l == null || !l.Annulable) throw new Refus("Cette action ne peut plus être annulée.");
            using (JsonDocument doc = JsonDocument.Parse(l.Retour))
            {
                JsonElement r = doc.RootElement;
                switch (l.Outil)
                {
                    case "profil-jeu": RegleEnJeu("profil|" + r.GetProperty("id").GetString()); break;
                    case "mode-jeu": if (GameBoost.IsActive != r.GetProperty("on").GetBoolean()) BasculeModeJeu(r.GetProperty("on").GetBoolean()); break;
                    case "alerte-prix":
                        int app = r.GetProperty("app").GetInt32(), cts = r.GetProperty("centimes").GetInt32();
                        if (!SurFil(() => PageOffres().RemetAlerte(app, cts < 0 ? (int?)null : cts))) throw new Refus("Ce jeu n'est plus suivi.");
                        break;
                    case "demarrage": PoseDemarrage(r.GetProperty("id").GetString(), r.GetProperty("on").GetBoolean()); break;
                    case "dns": Sys.RestoreDnsSnapshot(JsonSerializer.Deserialize<Dictionary<string, string[]>>(l.Retour), Log); break;
                    default: throw new Refus("Cette action ne peut plus être annulée.");
                }
            }
            CopiloteMachine.Statut(id, "annule");
            return Task.FromResult(JournalCopilote(null, null));
        }

        private object JournalCopilote(string nom, string texte)
        {
            if (nom == "bloque") CopiloteMachine.Note(new Copilote.Ligne { Outil = texte, Titre = "Action bloquée", Statut = "bloque", Risque = "blocked", Detail = "ONYX n'a pas d'outil pour cela, et n'en aura pas." });
            return CopiloteMachine.Journal().Select(LigneWeb).ToArray();
        }

        private static object LigneWeb(Copilote.Ligne l)
        {
            return InterfaceWeb.Objet("id", l.Id, "outil", l.Outil, "titre", Langue.T(l.Titre), "avant", Langue.T(l.Avant), "apres", Langue.T(l.Apres), "detail", Langue.T(l.Detail), "statut", l.Statut, "risque", l.Risque, "quand", l.Quand, "annulable", l.Annulable);
        }

        // ------------------------------------------------------------------ MCP
        private async Task<object> OutilsMcp(string id)
        {
            Copilote.ServeurMcp s = CopiloteMachine.Reglages().Serveurs.Find(x => x.Id == id && x.Actif);
            if (s == null) throw new Refus("Ce serveur n'est pas actif.");
            return CopiloteMcp.Outils(await CopiloteMachine.Mcp(s, "tools/list", null)).Select(o => InterfaceWeb.Objet("nom", o.Nom, "description", o.Description, "schema", o.Schema, "ditLecture", o.ditLecture, "lecture", s.Lecture.Contains(o.Nom))).ToArray();
        }

        private void RegleMcp(string geste, string texte)
        {
            string[] p = (texte ?? "").Split(new[] { '|' }, 2);
            switch (geste)
            {
                case "ajoute":
                    if (p.Length < 2 || p[0].Trim().Length == 0 || CopiloteMcp.Adresse(p[1]) == null)
                    { MessageBox.Show(this, "Adresse refusée : ONYX n'accepte qu'un serveur ouvert sur ce PC, par exemple http://127.0.0.1:3000/mcp.", "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                    CopiloteMachine.Change(r => { if (r.Serveurs.Count < 8) r.Serveurs.Add(new Copilote.ServeurMcp { Id = Copilote.Numero().Substring(0, 8), Nom = CopiloteMcp.Court(p[0].Trim(), 40), Adresse = p[1].Trim(), Actif = true }); });
                    break;
                case "retire": CopiloteMachine.Change(r => r.Serveurs.RemoveAll(s => s.Id == p[0])); break;
                case "bascule": CopiloteMachine.Change(r => { Copilote.ServeurMcp s = r.Serveurs.Find(x => x.Id == p[0]); if (s != null) s.Actif = !s.Actif; }); break;
                case "lecture":
                    Copilote.ServeurMcp cible = CopiloteMachine.Reglages().Serveurs.Find(x => x.Id == p[0]);
                    if (cible == null || p.Length < 2 || !Copilote.NomOutilMcp(p[1])) return;
                    bool ajoute = !cible.Lecture.Contains(p[1]);
                    // Un droit donné à un programme étranger : la confirmation est celle de Windows, pas celle de la page.
                    if (ajoute && MessageBox.Show(this, "Autoriser « " + p[1] + " » sans demander à chaque fois ?\n\nFais-le seulement si cet outil ne fait que lire.", "ONYX", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                    CopiloteMachine.Change(r => { Copilote.ServeurMcp s = r.Serveurs.Find(x => x.Id == p[0]); if (s == null) return; if (ajoute) s.Lecture.Add(p[1]); else s.Lecture.Remove(p[1]); });
                    break;
                case "jeton":
                    Clipboard.SetText("{\"mcpServers\":{\"onyx\":{\"type\":\"http\",\"url\":\"http://127.0.0.1:" + CopiloteServeur.Port + "/\",\"headers\":{\"Authorization\":\"Bearer " + CopiloteMachine.Jeton() + "\"}}}}");
                    MessageBox.Show(this, "La configuration est copiée, avec son jeton. Ne la donne qu'à une application de ce PC en qui tu as confiance.", "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    break;
            }
        }

        private int _serveurRepris;
        private void ReprendServeurCopilote() { if (System.Threading.Interlocked.Exchange(ref _serveurRepris, 1) == 0 && CopiloteMachine.Reglages().ServeurMcp) OuvreServeurCopilote(); }

        private void OuvreServeurCopilote()
        {
            string empeche = CopiloteMachine.Serveur(CopiloteMachine.Reglages().ServeurMcp, System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.ToString(2), OutilServeur);
            if (empeche == null) return;
            CopiloteMachine.Change(r => r.ServeurMcp = false);
            EvenementWeb("notice", Langue.T(empeche));
        }

        private string OutilServeur(string nom, string arguments)
        {
            switch (nom)
            {
                case "onyx_systeme": return JsonSerializer.Serialize(SystemeCopilote());
                case "onyx_disques": return JsonSerializer.Serialize(DisquesCopilote());
                // Le résumé vient de la page, qui garde l'entraînement : absent tant que le Copilote n'a pas été ouvert.
                case "onyx_visee": case "onyx_sensibilite":
                    string v = _viseeCopilote;
                    if (v == null) return null;
                    using (JsonDocument doc = JsonDocument.Parse(v)) { JsonElement e; return doc.RootElement.TryGetProperty(nom == "onyx_visee" ? "visee" : "sensibilite", out e) ? e.GetRawText() : null; }
                default: return null;
            }
        }
    }
}
