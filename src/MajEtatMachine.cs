using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace BTOptimizer
{
    /// <summary>
    /// Fait avancer la mise à jour et publie une photo à chaque changement (voir MajEtat). Un seul téléchargement à la fois,
    /// quelle que soit son origine : bouton de la page, arrière-plan ou installation automatique.
    /// </summary>
    internal static class MajEtatMachine
    {
        private static readonly object Verrou = new object();
        private static readonly MajEtat.Instantane I = Depart();
        private static Updater.Release _rel;
        private static string _fichier;
        private static Updater.Release _avant;
        private static CancellationTokenSource _arret;
        private static bool _pause;
        private static Timer _veille;
        private static readonly Stopwatch Montre = Stopwatch.StartNew();
        private static long _publie = -1000;

        /// <summary>Reçoit chaque photo (la page web).</summary>
        public static Action<Dictionary<string, object>> Publie;
        /// <summary>Un jeu tourne-t-il ? Dans le doute, oui : rien ne s'installe.</summary>
        public static Func<bool> EnJeu = () => true;
        /// <summary>Une version prête attendait la fin de la partie, et la partie est finie.</summary>
        public static Action<string> FinDePartie;
        /// <summary>Harnais : pas d'attente entre deux essais.</summary>
        internal static bool SansAttente;

        private static MajEtat.Instantane Depart()
        {
            Version v = Updater.CurrentVersion();
            var i = new MajEtat.Instantane { Courante = v == null ? "" : Texte(v), Signee = SignatureMaj.Exigee };
            if (Environment.GetEnvironmentVariable("BT_UITEST") != "1") { i.Premier = WhatsNew.PremiereFois; i.Precedente = WhatsNew.Precedente(); }
            i.Libre = Updater.PlaceLibre();
            try { if (File.Exists(CheminJournal)) i.Journal.AddRange(File.ReadLines(CheminJournal).Select(MajEtat.Passe).Where(p => p != null)); }
            catch (Exception ex) { JournalTechnique.Echec("Journal des mises à jour", ex); }
            string attente = UpdateFlag.EnAttente();
            if (attente != null) { i.Etape = MajEtat.Etape.Disponible; i.Derniere = attente; }   // trouvée lors d'un lancement précédent
            return i;
        }

        private static string CheminJournal { get { return AppPaths.File("bt-maj-journal.txt"); } }

        private static string Texte(Version v) { return v.Major + "." + v.Minor.ToString("00"); }

        private static bool Occupe(MajEtat.Etape e)
        {
            return e == MajEtat.Etape.Recherche || e == MajEtat.Etape.Telechargement || e == MajEtat.Etape.Controle || e == MajEtat.Etape.Installation;
        }

        public static Dictionary<string, object> Etat()
        {
            lock (Verrou)
            {
                I.Beta = Updater.CanalBeta; I.Fond = Updater.EnFond; I.ReportEnJeu = Updater.ReportEnJeu; I.Auto = Updater.Auto;
                I.Verifiee = Updater.DerniereVerification();
                return MajEtat.Objet(I.Copie());
            }
        }

        private static void Annonce()
        {
            _publie = Montre.ElapsedMilliseconds;
            List<string> lignes = null;
            lock (Verrou) { if (!SansAttente && MajEtat.Inscrit(I.Journal, I.Etape, I.Derniere, I.Erreur, DateTime.UtcNow)) lignes = I.Journal.Select(MajEtat.Ligne).ToList(); }
            if (lignes != null) { try { EcritureSure.Lignes(CheminJournal, lignes); } catch (Exception ex) { JournalTechnique.Echec("Journal des mises à jour", ex); } }
            Action<Dictionary<string, object>> p = Publie;
            if (p != null) p(Etat());
        }

        private static void Change(Action<MajEtat.Instantane> geste) { lock (Verrou) geste(I); Annonce(); }

        private static void Echoue(MajEtat.Instantane i, MajEtat.Code code, string message)
        {
            i.Etape = MajEtat.Etape.Erreur; i.Erreur = code; i.Message = string.IsNullOrEmpty(message) ? MajEtat.Message(code) : message;
        }

        private static void Net(MajEtat.Instantane i) { i.Erreur = MajEtat.Code.Aucun; i.Message = null; i.ParSeconde = 0; i.Reste = null; }

        /// <summary>Attend entre deux essais ; faux si l'utilisateur a annulé.</summary>
        private static bool Patiente(int essai, CancellationToken arret)
        {
            TimeSpan t = MajEtat.Attente(essai);
            Change(i => { i.ParSeconde = 0; i.Reste = null; i.Message = "Connexion coupée : nouvel essai dans " + (int)t.TotalSeconds + " secondes."; });
            bool continuer = !arret.WaitHandle.WaitOne(SansAttente ? TimeSpan.Zero : t);
            lock (Verrou) I.Message = null;
            return continuer;
        }

        // ------------------------------------------------------------------ chercher
        /// <summary>Interroge le serveur (bloquant : hors du fil graphique). Une panne ne se montre que si l'utilisateur a demandé.</summary>
        public static Updater.Release Cherche(bool manuel)
        {
            MajEtat.Etape avant;
            lock (Verrou)
            {
                // Un retour en arrière demandé par l'utilisateur ne se fait pas remplacer par la vérification périodique.
                if (Occupe(I.Etape) || (I.EnRetour && !manuel)) return null;
                avant = I.Etape;
                Net(I);
                I.Etape = MajEtat.Etape.Recherche;
            }
            Annonce();
            Updater.Release rel = null;
            MajEtat.Code code = MajEtat.Code.Reseau;
            string texte = null;
            try
            {
                for (int essai = 0; ; essai++)
                {
                    rel = Updater.Check(out texte, out code);
                    if (rel != null || !MajEtat.Reessayable(code) || essai == 2) break;
                    Patiente(essai, CancellationToken.None);
                }
            }
            finally
            {
                if (rel == null) Change(i =>
                {
                    if (manuel) Echoue(i, code, null);
                    else i.Etape = avant == MajEtat.Etape.Erreur ? MajEtat.Etape.Repos : avant;
                });
            }
            if (rel == null) { if (manuel) JournalTechnique.Echec("Mise à jour", texte); return null; }
            rel.Pack = Updater.LitPack(rel);
            if (_avant == null) _avant = rel.Avant ?? Updater.ChercheAvant();
            Note(rel, avant);
            return rel;
        }

        /// <summary>Ce que la page montre de la version traitée.</summary>
        private static void Decrit(MajEtat.Instantane i, Updater.Release rel)
        {
            i.Derniere = Texte(rel.Ver); i.Total = rel.Size; i.Sha256 = rel.Sha256; i.Complet = rel.Complet; i.Fichiers = rel.Fichiers; i.Pack = rel.Pack;
            i.Libre = Updater.PlaceLibre();
        }

        private static void Note(Updater.Release rel, MajEtat.Etape avant)
        {
            bool enJeu = EnJeu();
            Change(i =>
            {
                bool retour = i.EnRetour;
                Decrit(i, rel); i.EnRetour = false; i.Avant = _avant == null ? null : Texte(_avant.Ver);
                i.Date = rel.Date; i.Notes = NotesVersion.Points(rel.Notes, Langue.Traduite ? Langue.T : null); i.Obligatoire = rel.Obligatoire;
                if (!Updater.IsNewer(Updater.CurrentVersion(), rel.Ver)) { _rel = null; _fichier = null; i.Etape = MajEtat.Etape.AJour; return; }
                bool meme = !retour && _rel != null && MajLogique.MemeVersion(_rel.Tag, rel.Tag) && _rel.Sha256 == rel.Sha256;
                _rel = rel;
                if (meme && avant == MajEtat.Etape.Pause) { i.Etape = avant; return; }
                if (meme && _fichier != null && File.Exists(_fichier)) { i.Fait = rel.Size; i.Etape = MajEtat.Suit(MajEtat.Etape.Prete, enJeu); return; }
                _fichier = null; i.Fait = 0;
                i.Etape = MajEtat.Etape.Disponible;
            });
        }

        /// <summary>Version ignorée : plus rien à montrer jusqu'à la suivante.</summary>
        public static void Oublie() { Change(i => { if (!Occupe(i.Etape)) Efface(i); }); }

        private static void Efface(MajEtat.Instantane i)
        {
            _rel = null; _fichier = null; Net(i);
            i.Derniere = null; i.Notes = null; i.Date = null; i.Pack = null; i.Sha256 = null; i.Complet = null; i.Fichiers = null; i.EnRetour = false; i.Fait = 0; i.Total = 0;
            i.Etape = MajEtat.Etape.Repos;
        }

        // ------------------------------------------------------------------ télécharger
        /// <summary>Télécharge et contrôle (bloquant). Chemin du fichier, ou null avec la raison (vide si annulé ou déjà occupé).</summary>
        public static string TelechargeVersion(Updater.Release rel, bool fond, out string erreur)
        {
            erreur = "";
            CancellationTokenSource arret;
            lock (Verrou)
            {
                // L'arrière-plan ne relance pas ce que l'utilisateur a mis en pause, et ne remplace pas un retour en arrière.
                if (rel == null || Occupe(I.Etape) || (fond && (I.Etape == MajEtat.Etape.Pause || I.EnRetour))) return null;
                arret = _arret = new CancellationTokenSource();
                _rel = rel; _pause = false;
                Net(I); Decrit(I, rel);
                I.EnRetour = !Updater.IsNewer(Updater.CurrentVersion(), rel.Ver);
                I.Fait = Updater.DejaRecu(rel);
                I.Etape = MajEtat.Etape.Telechargement;
            }
            Annonce();
            string f = null;
            MajEtat.Code code = MajEtat.Code.Aucun;
            var debit = new MajEtat.Debit();
            var t = Stopwatch.StartNew();
            long partieVue = 0;
            Action<long, long> avance = (fait, total) =>
            {
                lock (Verrou)
                {
                    debit.Note(fait, t.Elapsed.TotalSeconds);
                    I.Fait = fait; I.Total = total; I.ParSeconde = debit.ParSeconde; I.Reste = debit.Reste(fait, total);
                }
                if (Montre.ElapsedMilliseconds - _publie >= 250) Annonce();
                // Une partie commence pendant un téléchargement que personne n'a demandé : la connexion est pour le jeu.
                if (fond && t.ElapsedMilliseconds - partieVue > 5000) { partieVue = t.ElapsedMilliseconds; if (Updater.ReportEnJeu && EnJeu()) arret.Cancel(); }
            };
            try
            {
                for (int essai = 0; ; essai++)
                {
                    Change(i => i.Etape = MajEtat.Etape.Telechargement);
                    f = Updater.Download(rel, avance, arret.Token, () => Change(i => { i.ParSeconde = 0; i.Reste = null; i.Etape = MajEtat.Etape.Controle; }), out erreur, out code);
                    if (f != null || !MajEtat.Reessayable(code) || essai == MajEtat.Essais - 1) break;
                    if (!Patiente(essai, arret.Token)) { code = MajEtat.Code.Annule; erreur = ""; break; }
                    debit = new MajEtat.Debit();
                }
            }
            catch (Exception ex) { code = MajEtat.Code.Reseau; erreur = ex.Message; }
            bool enJeu = EnJeu();
            string raison = erreur;
            Change(i =>
            {
                _arret = null;
                i.ParSeconde = 0; i.Reste = null;
                if (f != null) { _fichier = f; i.Fait = i.Total; i.Etape = MajEtat.Suit(MajEtat.Etape.Prete, enJeu); return; }
                if (_pause) { i.Fait = Updater.DejaRecu(rel); i.Etape = MajEtat.Etape.Pause; return; }
                i.Fait = 0;
                if (arret.IsCancellationRequested && !fond) { Updater.EffaceDebut(rel); Abandonne(i); }
                else if (fond) i.Etape = MajEtat.Etape.Disponible;   // en fond, l'échec reste discret : on réessaiera
                else Echoue(i, code, raison);
            });
            if (f != null) Veille();
            return f;
        }

        /// <summary>Téléchargement annulé : la nouveauté reste proposée, mais une ancienne version ne l'est jamais.</summary>
        private static void Abandonne(MajEtat.Instantane i) { if (i.EnRetour) Efface(i); else i.Etape = MajEtat.Etape.Disponible; }

        /// <summary>Bouton « Mettre à jour » ou « Reprendre » : cherche d'abord si la version vient d'un lancement précédent.</summary>
        public static void Telecharge()
        {
            Updater.Release rel;
            lock (Verrou) rel = _rel;
            if (rel == null) { rel = Cherche(true); lock (Verrou) rel = rel == null ? null : _rel; }
            string e;
            if (rel != null) TelechargeVersion(rel, false, out e);
        }

        /// <summary>Option « en arrière-plan » : télécharge la version trouvée, hors partie.</summary>
        public static void AvanceFond()
        {
            Updater.Release rel;
            lock (Verrou) { if (I.Etape != MajEtat.Etape.Disponible) return; rel = _rel; }
            if (rel == null || !MajEtat.FondPermis(Updater.EnFond, Updater.ReportEnJeu, EnJeu())) return;
            string e;
            TelechargeVersion(rel, true, out e);
        }

        /// <summary>Abandonne le téléchargement en cours ou en pause, et efface ce qui était reçu.</summary>
        public static void Annule()
        {
            bool pause;
            lock (Verrou) { _pause = false; if (_arret != null) _arret.Cancel(); pause = I.Etape == MajEtat.Etape.Pause; }
            if (!pause) return;
            Updater.EffaceDebut(_rel);
            Change(i => { i.Fait = 0; Abandonne(i); });
        }

        /// <summary>Arrête de recevoir, garde ce qui est reçu : « Reprendre » repart du même octet.</summary>
        public static void Pause() { lock (Verrou) { if (I.Etape == MajEtat.Etape.Telechargement && _arret != null) { _pause = true; _arret.Cancel(); } } }

        // ------------------------------------------------------------------ revenir en arrière
        /// <summary>Télécharge et contrôle la version publiée juste avant celle-ci ; elle s'installe ensuite comme une mise à jour.</summary>
        public static void Revenir()
        {
            if (_avant == null) _avant = Updater.ChercheAvant();
            if (_avant == null) { Change(i => { if (!Occupe(i.Etape)) Echoue(i, MajEtat.Code.Absente, "La version précédente n'est pas publiée, ou le serveur ne répond pas. Ta version actuelle est intacte."); }); return; }
            string e;
            TelechargeVersion(_avant, false, out e);
        }

        public static bool EnRetour { get { lock (Verrou) return I.EnRetour; } }

        /// <summary>Image ou vidéo de l'habillage publié ; null s'il n'y en a pas.</summary>
        public static byte[] Media(string champ, out string type)
        {
            string pack;
            lock (Verrou) pack = I.Pack;
            type = null;
            return pack == null ? null : Updater.LitMedia(pack, champ, out type);
        }

        // ------------------------------------------------------------------ installer
        /// <summary>Toutes les 15 secondes tant qu'une version attend : la partie a-t-elle commencé ou fini ?</summary>
        private static void Veille()
        {
            lock (Verrou) { if (_veille == null) _veille = new Timer(_ => Regarde(), null, 15000, 15000); }
        }

        internal static void Regarde()
        {
            bool enJeu = EnJeu(), change, fini;
            string version;
            lock (Verrou)
            {
                if (I.Etape != MajEtat.Etape.Prete && I.Etape != MajEtat.Etape.Reportee) { if (_veille != null) { _veille.Dispose(); _veille = null; } return; }
                MajEtat.Etape e = MajEtat.Suit(I.Etape, enJeu);
                change = e != I.Etape; fini = change && e == MajEtat.Etape.Prete;
                I.Etape = e; version = I.Derniere;
            }
            if (change) Annonce();
            if (fini && FinDePartie != null) FinDePartie(version);
        }

        /// <summary>Le fichier à lancer, ou null s'il n'est pas prêt ou qu'un jeu tourne. La partie est relue ici, pas à l'affichage du bouton.</summary>
        public static string PourInstaller(out Updater.Release rel)
        {
            bool enJeu = EnJeu();
            string f = null;
            lock (Verrou)
            {
                rel = _rel;
                I.Etape = MajEtat.Suit(I.Etape, enJeu);
                if (MajEtat.Installable(I.Etape, enJeu) && _fichier != null) { f = _fichier; I.Etape = MajEtat.Etape.Installation; }
            }
            Annonce();
            return f;
        }

        /// <summary>Windows va demander l'accord de l'utilisateur (ONYX n'est pas administrateur) : la page le dit.</summary>
        public static void AttendAccord(bool oui) { Change(i => i.AttendUac = oui); }

        public static void InstallationRefusee(string raison)
        {
            JournalTechnique.Echec("Mise à jour", raison);
            Change(i => { i.AttendUac = false; _fichier = null; i.Fait = 0; Echoue(i, MajEtat.Code.Installation, null); });
        }

        // ------------------------------------------------------------------ nouveautés
        public static void NotesVues() { WhatsNew.MarqueVue(); Change(i => i.Precedente = null); }

        public static object Historique()
        {
            return WhatsNew.Editions(15).Select(v => InterfaceWeb.Objet("version", v.Numero, "title", v.Titre, "seconds", NotesVersion.Secondes(NotesVersion.Resume(v.Points)),
                "highlights", NotesVersion.Objets(NotesVersion.Resume(v.Points)), "notes", NotesVersion.Objets(v.Points))).ToList();
        }
    }
}
