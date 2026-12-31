using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BTOptimizer
{
    /// <summary>
    /// Contrôles réguliers d'ONYX ouvert : réglages annulés (un par jour), résumé de la semaine et bilan du PC (un tous
    /// les sept jours). Reportés tant qu'un jeu tourne. Une catégorie coupée ne calcule plus rien. Aucune connexion.
    /// </summary>
    internal static class RendezVous
    {
        public const string FichierAnnules = "bt-reglages-annules.txt", FichierResume = "bt-resume-hebdo.txt", FichierBilan = "bt-bilan-auto.txt";
        private static readonly TimeSpan PremierDelai = TimeSpan.FromMinutes(3), Ensuite = TimeSpan.FromHours(1);

        private static readonly object _verrou = new object();
        private static DashboardForm _host;
        private static Timer _minuteur;
        private static DateTime _prochainUtc;
        private static volatile bool _enCours;

        /// <summary>Appelé une fois au démarrage, sur le thread d'interface.</summary>
        public static void Demarre(DashboardForm host)
        {
            if (_minuteur != null || host == null) return;
            _host = host;
            _prochainUtc = DateTime.UtcNow + PremierDelai;
            _minuteur = new Timer { Interval = 60 * 1000 };
            _minuteur.Tick += (s, e) =>
            {
                if (_enCours || DateTime.UtcNow < _prochainUtc) return;
                _enCours = true;
                Task.Run(() =>
                {
                    try { if (Passe()) _prochainUtc = DateTime.UtcNow + Ensuite; }
                    catch (Exception ex) { JournalTechnique.Echec("RendezVous", ex); _prochainUtc = DateTime.UtcNow + Ensuite; }
                    finally { _enCours = false; }
                });
            };
            _minuteur.Start();
        }

        /// <summary>Faux si un jeu tourne : on repasse dans une minute, et les contrôles restent dus.</summary>
        private static bool Passe()
        {
            if (GameBoost.IsActive || Native.IsGameFullscreen() || GameScan.RunningKnownGame() != null) return false;
            DateTime maintenant = DateTime.Now;
            if (NotifReglages.Active(NotifCategories.ReglagesAnnules) && !Guardian.AlertsMuted()) Annules(maintenant);
            if (NotifReglages.Active(NotifCategories.Resume)) Resume(maintenant);
            if (NotifReglages.Active(NotifCategories.BilanPC)) Bilan(maintenant);
            return true;
        }

        private static void Annules(DateTime maintenant)
        {
            string texte;
            lock (_verrou)
            {
                ReglagesAnnules.Etat avant = ReglagesAnnules.Lit(LitFichier(FichierAnnules));
                if (!ReglagesAnnules.Du(avant.Jour, maintenant)) return;
                ReglagesAnnules.Avis avis = ReglagesAnnules.Decide(avant, Constats(TweakDrift.Detect()), maintenant,
                    maintenant.AddMilliseconds(-Environment.TickCount64), VersionWindows());
                // Noté avant de prévenir : si l'écriture échoue, mieux vaut se taire que répéter chaque heure.
                EcritureSure.Texte(AppPaths.File(FichierAnnules), ReglagesAnnules.Ecrit(avis.Suite));
                texte = avis.Texte;
            }
            Previens("ONYX — Réglages annulés", texte);
        }

        private static void Resume(DateTime maintenant)
        {
            ResumeHebdo.Geste g = ResumeHebdo.Decide(ResumeHebdo.Lit(LitFichier(FichierResume)), maintenant);
            if (g == ResumeHebdo.Geste.Rien) return;
            EcritureSure.Texte(AppPaths.File(FichierResume), ResumeHebdo.Ecrit(maintenant));
            if (g != ResumeHebdo.Geste.Resumer) return;
            BilanJeu.Resultat r = BilanJeu.Calcule(JournalJeu.Parties, maintenant, ResumeHebdo.Jours);
            if (r.Parties == 0) return;   // rien à dire : inutile de relire les réglages
            Previens("ONYX — Ta semaine de jeu", ResumeHebdo.Texte(r, TweakDrift.Detect().Count, TweakDrift.Load().Count));
        }

        private static void Bilan(DateTime maintenant)
        {
            BilanAuto.Releve avant = DernierBilan();
            if (!BilanAuto.Du(avant, maintenant)) return;
            BilanAuto.Releve apres = HealthForm.Passage(maintenant);
            EcritureSure.Texte(AppPaths.File(FichierBilan), BilanAuto.Ecrit(apres));
            Previens("ONYX — Bilan de ton PC", BilanAuto.Alerte(avant, apres));
        }

        /// <summary>Dernier bilan automatique ; null si aucun. Lit un fichier : fil de fond.</summary>
        internal static BilanAuto.Releve DernierBilan() { return BilanAuto.Lit(LitFichier(FichierBilan)); }

        /// <summary>L'alerte « pilote graphique » du Gardien vient de citer ces réglages : ne pas les annoncer une seconde fois.</summary>
        public static void DejaSignales()
        {
            try
            {
                lock (_verrou)
                {
                    ReglagesAnnules.Etat e = ReglagesAnnules.Lit(LitFichier(FichierAnnules));
                    foreach (string id in TweakDrift.Ids(TweakDrift.Detect())) e.Signales.Add(id);
                    e.Jour = DateTime.Today;
                    if (string.IsNullOrEmpty(e.Windows)) e.Windows = VersionWindows();
                    EcritureSure.Texte(AppPaths.File(FichierAnnules), ReglagesAnnules.Ecrit(e));
                }
            }
            catch (Exception ex) { JournalTechnique.Echec("RendezVous.DejaSignales", ex); }
        }

        private static List<ReglagesAnnules.Constat> Constats(List<TweakDrift.Drifted> derive)
        {
            var l = new List<ReglagesAnnules.Constat>();
            foreach (TweakDrift.Drifted d in derive)
                l.Add(new ReglagesAnnules.Constat { Id = d.Id, Nom = d.Name, Applique = d.When, Redemarrage = d.Reboot });
            return l;
        }

        /// <summary>« build.révision » : la révision change à chaque mise à jour cumulative.</summary>
        private static string VersionWindows()
        {
            object ubr = Sys.GetMachine(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "UBR");
            return Environment.OSVersion.Version.Build + "." + (ubr ?? "0");
        }

        private static string LitFichier(string nom)
        {
            string p = AppPaths.File(nom);
            return File.Exists(p) ? File.ReadAllText(p) : null;
        }

        private static void Previens(string titre, string texte)
        {
            if (texte != null && _host != null && !_host.IsDisposed) _host.Notifie(titre, texte);
        }
    }
}
