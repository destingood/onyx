using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace BTOptimizer
{
    /// <summary>Lit le PC pour les pages Optimiser Windows, Entretien, Examens et Mes jeux (<see cref="InterfaceWeb"/> les compose)
    /// et exécute leurs gestes : un réglage seul par le moteur commun, l'entretien par <see cref="EntretienMachine"/>.</summary>
    internal partial class DashboardForm
    {
        // ------------------------------------------------------------------ réglages un par un
        private object ContenuOptimisations()
        {
            List<Tweak> tous = TweaksWeb();
            return InterfaceWeb.Optimisations(tous, ChoisisWeb(), Etat, OffreProMachine.Verrouille);
        }

        /// <summary>Un seul réglage. La page reçoit l'état relu, jamais celui qu'elle a demandé.</summary>
        private void RegleWeb(InterfaceWeb.Demande d)
        {
            Tweak t = TweaksWeb().Find(x => x.Id == d.Nom);
            string refus = InterfaceWeb.RefusReglage(t, d.On);
            if (refus != null) { RefuseWeb(d.Id, Langue.T(refus)); return; }
            Func<string, object> etatSeul = message => InterfaceWeb.Objet("on", Etat(t), "message", message);
            if (d.On && OffreProMachine.Verrouille(t.Id) && !OffreProMachine.Demande(this, FonctionPro.ProfilsJeu)) { Releve(d, () => etatSeul(null)); return; }
            if (d.On && t.Risque != Risque.Aucun && MessageBox.Show(this,
                    t.Name + "\n\n" + t.Desc + "\n\nContrepartie : " + FicheReglage.Contrepartie(t.Risque) + ".\n\nAppliquer ce réglage ?",
                    "ONYX", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            { Releve(d, () => etatSeul(null)); return; }
            if (!PrendLot("Réglage en cours…")) { Releve(d, () => etatSeul(null)); return; }
            Releve(d, () =>
            {
                try
                {
                    EngineResult r = Engine.Run(new List<Tweak> { t }, d.On, true, false, Log);
                    lock (_verrouReglages) _webObjectifs = null;
                    AppStats.Invalidate();
                    return etatSeul(Langue.T(r.Bilan(d.On) + r.Details()));
                }
                finally { RendLot(); }
            });
        }

        // ------------------------------------------------------------------ entretien
        private static object ContenuEntretien()
        {
            int? points = null; DateTime? dernier = null;
            try
            {
                bool lu;
                List<Sys.RestorePoint> l = Sys.ListRestorePoints(out lu);
                if (lu) points = l.Count;
                if (l.Count > 0) dernier = l.Max(p => p.When);
            }
            catch (Exception ex) { JournalTechnique.Echec("Interface web : points de restauration", ex); }   // nombre inconnu, la page l'écrit
            return InterfaceWeb.PageEntretien(EntretienMachine.Dates(), points, dernier, RappelNettoyage.Charge().Active, DateTime.Now);
        }

        private void EntretientWeb(InterfaceWeb.Demande d)
        {
            List<Entretien.Routine> l = Entretien.Ids(d.Nom).Select(id => Entretien.Routines.First(r => r.Id == id)).ToList();
            bool efface = l.Any(r => r.Confirme);
            string question = "Routines à lancer :\n\n" + string.Join("\n", l.Select(r => "• " + Langue.T(r.Nom)))
                + (efface ? "\n\nL'historique comprend les éléments épinglés des Jump Lists : ils sont effacés, puis se reconstruisent à l'usage." : "") + "\n\nContinuer ?";
            if (MessageBox.Show(this, question, "Entretien du PC", MessageBoxButtons.YesNo, efface ? MessageBoxIcon.Warning : MessageBoxIcon.Question) != DialogResult.Yes
                || !PrendLot("Entretien en cours…")) { Releve(d, ContenuEntretien); return; }
            Releve(d, () =>
            {
                var echecs = new List<string>();
                try
                {
                    foreach (Entretien.Routine r in l)
                    {
                        EvenementWeb("travail", Langue.T(r.Nom));
                        try { EntretienMachine.Lance(r.Id, Log); }
                        catch (Exception ex) { JournalTechnique.Echec("Entretien : " + r.Nom, ex); echecs.Add(Langue.T(r.Nom) + " (" + ex.Message + ")"); }
                    }
                }
                finally { RendLot(); }
                EvenementWeb("notice", echecs.Count == 0 ? Langue.T("Entretien terminé.") : Langue.T("À refaire : ") + string.Join(", ", echecs));
                return ContenuEntretien();
            });
        }

        // ------------------------------------------------------------------ examens
        private object ContenuExamens()
        {
            var f = new InterfaceWeb.FaitsExamens { Maintenant = DateTime.Now, Bilan = HealthForm.DernierBilan() };
            Dictionary<string, int[]> o = ObjectifsWeb();
            f.Actifs = o.Values.Sum(x => x[0]); f.Total = o.Values.Sum(x => x[1]);
            HwSample s = Echantillon();
            if (s != null)
            {
                if (s.RamTotalMB > 0) f.MemoirePct = s.RamLoad;
                if (s.Gpu.Ok && s.Gpu.TempC > 0) f.GpuTemp = s.Gpu.TempC;
            }
            foreach (DriveInfo d in DriveInfo.GetDrives())
                try
                {
                    if (d.DriveType != DriveType.Fixed || !d.IsReady || d.TotalSize <= 0) continue;
                    double libre = d.TotalFreeSpace * 100.0 / d.TotalSize;
                    if (f.DisquePlein == null || libre < f.DisquePlein) f.DisquePlein = libre;
                }
                catch (IOException) { }   // disque retiré entre-temps
            double cpu, gpu; DateTime quand;
            if (Bottleneck.LastMeasure(out cpu, out gpu, out quand)) { f.GoulotCpu = cpu; f.GoulotGpu = gpu; f.GoulotLe = quand; }
            LatenceReelle.Releve l = LatenceMesure.Precedente();
            if (l != null)
            {
                f.Latence = l.EntreeMediane;
                if (DateTime.TryParseExact(l.Quand, "dd/MM/yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out quand)) f.LatenceLe = quand;
            }
            return InterfaceWeb.PageExamens(f);
        }

        // ------------------------------------------------------------------ jeux
        private readonly object _verrouJeux = new object();
        private Dictionary<string, GameScan.GameInfo> _webJeux;

        private Dictionary<string, GameScan.GameInfo> JeuxWeb(bool relire)
        {
            lock (_verrouJeux)
            {
                if (_webJeux != null && !relire) return _webJeux;
                List<GameScan.GameInfo> l = GameScan.Known(); GameScan.Detect(l); PageGames.MergeScanned(l);
                l = l.Where(g => g.Detected && !string.IsNullOrWhiteSpace(g.Name)).ToList();
                HashSet<int> logiciels = PageGames.LogicielsSteam(l.Where(g => g.SteamId > 0).Select(g => g.SteamId).ToList());
                var d = new Dictionary<string, GameScan.GameInfo>();
                foreach (GameScan.GameInfo g in l)
                {
                    string cle = BibliothequeJeux.Cle(g.Name);
                    if (cle.Length > 0 && !logiciels.Contains(g.SteamId) && !GameHidden.IsHidden(g.Name) && !d.ContainsKey(cle)) d[cle] = g;
                }
                return _webJeux = d;
            }
        }

        private GameScan.GameInfo JeuWeb(string cle)
        {
            GameScan.GameInfo g;
            if (!JeuxWeb(false).TryGetValue(cle, out g)) throw new InvalidOperationException("Ce jeu n'est plus dans la bibliothèque.");
            return g;
        }

        private static InterfaceWeb.Jeu EnJeu(string cle, GameScan.GameInfo g, List<JournalJeu.Partie> parties, Dictionary<string, Tuple<string, long>> profils)
        {
            return new InterfaceWeb.Jeu
            {
                Cle = cle, Nom = g.Name, Boutique = g.Store, Favori = JeuxFavoris.Est(g.Name), Profil = profils.ContainsKey(g.Name),
                Secondes = parties.Sum(p => p.Secondes), Derniere = parties.Count == 0 ? (DateTime?)null : parties.Max(p => p.Debut)
            };
        }

        private object ContenuJeux()
        {
            List<JournalJeu.Partie> parties = ProgressionMachine.Parties();
            Dictionary<string, Tuple<string, long>> profils = Sys.LoadGameAffinity();
            return InterfaceWeb.PageJeux(JeuxWeb(true).Select(kv => EnJeu(kv.Key, kv.Value, PageGames.PartiesDe(parties, kv.Value), profils)).ToList());
        }

        private object ContenuJeu(string cle)
        {
            GameScan.GameInfo g = JeuWeb(cle);
            List<JournalJeu.Partie> parties = PageGames.PartiesDe(ProgressionMachine.Parties(), g);
            double? libre = null; bool? ssd = null;
            string racine = string.IsNullOrEmpty(g.InstallPath) ? null : Path.GetPathRoot(g.InstallPath);
            if (racine != null && racine.Length >= 2 && racine[1] == ':')
            {
                try { var d = new DriveInfo(racine); if (d.IsReady && d.TotalSize > 0) libre = d.TotalFreeSpace * 100.0 / d.TotalSize; }
                catch (IOException) { }   // disque débranché : place inconnue
                Diagnostics.DriveKind k;
                if (Diagnostics.DriveTypes().TryGetValue(char.ToUpperInvariant(racine[0]), out k) && (k.MediaType == 3 || k.MediaType == 4)) ssd = k.IsSsd;
            }
            int[] priorite;
            ObjectifsWeb().TryGetValue("jeu", out priorite);
            return InterfaceWeb.FicheJeu(EnJeu(cle, g, parties, Sys.LoadGameAffinity()), parties, libre, ssd, priorite);
        }

        private void JoueWeb(string cle)
        {
            GameScan.GameInfo g = JeuWeb(cle);
            if (!GameDetailForm.Demarre(g)) EvenementWeb("notice", Langue.T("Aucun exécutable trouvé pour ce jeu : lance-le depuis sa boutique."));
        }

        private object FavoriWeb(InterfaceWeb.Demande d)
        {
            GameScan.GameInfo g = JeuWeb(d.Nom);
            if (JeuxFavoris.Est(g.Name) != d.On) JeuxFavoris.Bascule(g.Name);
            return InterfaceWeb.Objet("on", JeuxFavoris.Est(g.Name));
        }

        private void OptionsJeuWeb(string cle)
        {
            OpenDialog(new GameDetailForm(JeuWeb(cle), Log));
            EvenementWeb("change", null);
        }

        /// <summary>Jaquette du cache d'ONYX, ou téléchargée comme le fait la bibliothèque. 404 si rien n'arrive : la page a son propre repli.</summary>
        private async void SertJaquette(CoreWebView2WebResourceRequestedEventArgs e, string cle)
        {
            CoreWebView2Deferral attente = e.GetDeferral();
            try
            {
                GameScan.GameInfo g = await Task.Run(() => { GameScan.GameInfo x; return JeuxWeb(false).TryGetValue(cle, out x) ? x : null; });
                byte[] octets = null;
                // L'index des titres, puis l'image : chacun rappelle quand il est prêt, d'où plusieurs essais.
                for (int essai = 0; g != null && essai < 4; essai++)
                {
                    var pret = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    Action rappel = () => pret.TrySetResult(true);
                    bool parAdresse = g.SteamId <= 0 && g.ImageUrl != null && !GameArt.EchecUrl(g.ImageUrl);
                    Image i = JaquettesPerso.Pour(g.Name) ?? (parAdresse ? GameArt.GetUrl(g.ImageUrl, rappel) : GameArt.ForGame(g.Name, g.SteamId, rappel));
                    if (i != null)
                    {
                        // Encodée sur ce fil, le seul à dessiner ces images : GDI+ refuse deux usages à la fois.
                        using (var m = new MemoryStream()) { i.Save(m, System.Drawing.Imaging.ImageFormat.Jpeg); octets = m.ToArray(); }
                        break;
                    }
                    if (await Task.WhenAny(pret.Task, Task.Delay(6000)) != pret.Task) break;
                }
                if (_webEnv == null) return;
                e.Response = octets == null
                    ? _webEnv.CreateWebResourceResponse(null, 404, "Not Found", "")
                    : _webEnv.CreateWebResourceResponse(new MemoryStream(octets), 200, "OK", "Content-Type: image/jpeg\r\nX-Content-Type-Options: nosniff\r\nCache-Control: max-age=600");
            }
            catch (Exception ex) { JournalTechnique.Echec("Interface web : jaquette", ex); }   // la page garde son repli
            finally { try { attente.Complete(); } catch (Exception) { } }   // page fermée entre-temps : plus personne n'attend
        }
    }
}
