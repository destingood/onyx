using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BTOptimizer
{
    /// <summary>
    /// Le contrat de mise à jour entre ONYX et son interface web : une photo complète, renvoyée à chaque changement. PUR.
    /// Bandeau, mascotte et Réglages lisent cette même photo : ils ne peuvent pas se contredire.
    /// Même contrat côté page : interface/src/services/updater/contract.ts.
    /// </summary>
    internal static class MajEtat
    {
        public enum Etape { Repos, Recherche, AJour, Disponible, Telechargement, Pause, Controle, Prete, Reportee, Installation, Erreur }

        private static readonly string[] Noms =
            { "idle", "checking", "up-to-date", "available", "downloading", "paused", "verifying", "ready", "deferred-in-game", "installing", "error" };
        public static string Nom(Etape e) { return Noms[(int)e]; }

        // ------------------------------------------------------------------ erreurs
        public enum Code { Aucun, Annule, Reseau, Proxy, Serveur, Limite, Espace, Lien, Incomplet, Empreinte, Signature, Installation, Absente }

        public static string NomCode(Code c) { return c == Code.Aucun ? null : c.ToString().ToLowerInvariant(); }

        public static string Message(Code c)
        {
            switch (c)
            {
                case Code.Reseau: return "Pas de connexion au serveur des mises à jour. ONYX continue de fonctionner normalement.";
                case Code.Proxy: return "Un proxy ou un pare-feu refuse la connexion. Vérifie les réglages de proxy de Windows.";
                case Code.Serveur: return "Le serveur des mises à jour ne répond pas correctement. Réessaie dans quelques minutes.";
                case Code.Limite: return "GitHub limite temporairement les demandes. Réessaie dans une heure.";
                case Code.Espace: return "Pas assez de place sur le disque. Rien n'a été téléchargé.";
                case Code.Lien: return "Le lien de téléchargement n'est pas sûr : rien n'a été téléchargé.";
                case Code.Incomplet: return "Le téléchargement est incomplet : rien n'a été installé.";
                case Code.Empreinte: return "Le fichier reçu n'est pas celui qui a été publié. Il a été supprimé, rien n'a été installé.";
                case Code.Signature: return "La signature du fichier n'est pas celle d'ONYX. Il a été supprimé, rien n'a été installé.";
                case Code.Installation: return "L'installateur n'a pas pu être lancé. Ta version actuelle est intacte.";
                case Code.Absente: return "Aucune version publiée n'est visible pour le moment.";
                default: return null;
            }
        }

        /// <summary>Réessayer seul n'a de sens que pour une panne passagère : un mauvais fichier le restera.</summary>
        public static bool Reessayable(Code c) { return c == Code.Reseau || c == Code.Serveur || c == Code.Incomplet; }

        public const int Essais = 4;

        /// <summary>2, 4, 8, 16… secondes, une minute au plus.</summary>
        public static TimeSpan Attente(int essai) { return TimeSpan.FromSeconds(Math.Min(60, 2 * Math.Pow(2, Math.Max(0, essai)))); }

        public static Code CodeHttp(int statut)
        {
            if (statut == 407) return Code.Proxy;
            if (statut == 403 || statut == 429) return Code.Limite;
            return Code.Serveur;
        }

        // ------------------------------------------------------------------ partie en cours
        /// <summary>Une version prête attend la fin de la partie ; elle redevient prête quand le jeu se ferme.</summary>
        public static Etape Suit(Etape e, bool enJeu)
        {
            if (e == Etape.Prete && enJeu) return Etape.Reportee;
            if (e == Etape.Reportee && !enJeu) return Etape.Prete;
            return e;
        }

        /// <summary>Installer ferme ONYX : jamais pendant une partie, jamais un fichier non contrôlé.</summary>
        public static bool Installable(Etape e, bool enJeu) { return e == Etape.Prete && !enJeu; }

        /// <summary>Télécharger sans clic : option cochée, et pas sur la connexion d'une partie si le report est coché.</summary>
        public static bool FondPermis(bool option, bool reportEnJeu, bool enJeu) { return option && !(reportEnJeu && enJeu); }

        // ------------------------------------------------------------------ avancement
        /// <summary>0 à 100 ; 100 seulement quand tout est là.</summary>
        public static int Pourcent(long fait, long total) { return total <= 0 || fait <= 0 ? 0 : (int)Math.Min(100, fait * 100 / total); }

        /// <summary>Débit lissé : le chiffre affiché ne saute pas à chaque paquet.</summary>
        public sealed class Debit
        {
            private long _octets; private double _t; private bool _commence;
            public double ParSeconde { get; private set; }

            public void Note(long octets, double secondes)
            {
                if (!_commence) { _commence = true; _octets = octets; _t = secondes; return; }
                double dt = secondes - _t;
                if (dt <= 0) return;
                double v = Math.Max(0, octets - _octets) / dt;
                ParSeconde = ParSeconde <= 0 ? v : ParSeconde + (v - ParSeconde) * (1 - Math.Exp(-dt / 2));
                _octets = octets; _t = secondes;
            }

            public int? Reste(long fait, long total) { return ParSeconde < 1 || total <= 0 ? (int?)null : (int)Math.Ceiling(Math.Max(0, total - fait) / ParSeconde); }
        }

        // ------------------------------------------------------------------ photo envoyée à la page
        public sealed class Instantane
        {
            public Etape Etape;
            public Code Erreur;
            public string Courante, Derniere, Precedente, Message, Date, Verifiee;
            public bool Beta, Obligatoire, Fond, ReportEnJeu = true, Auto, Signee;
            public long Fait, Total;
            public double ParSeconde;
            public int? Reste;
            public List<NotesVersion.Point> Notes;
            /// <summary>Empreinte publiée ; version précédente publiée ; release-pack.json tel que publié (la page le contrôle).</summary>
            public string Sha256, Avant, Pack;
            /// <summary>Donnés par le manifeste ou lus sur le disque ; null = inconnu, la page n'affiche rien.</summary>
            public long? Complet, Libre;
            public int? Fichiers;
            public bool EnRetour, AttendUac, Premier;
            public List<Passage> Journal = new List<Passage>();
            public Instantane Copie() { return (Instantane)MemberwiseClone(); }
        }

        public static Dictionary<string, object> Objet(Instantane i)
        {
            return InterfaceWeb.Objet("state", Nom(i.Etape), "currentVersion", i.Courante, "latestVersion", i.Derniere, "channel", i.Beta ? "beta" : "stable",
                "percent", Pourcent(i.Fait, i.Total), "bytesPerSecond", (long)i.ParSeconde, "transferredBytes", i.Fait, "totalBytes", i.Total, "etaSeconds", i.Reste,
                "releaseDate", i.Date, "releaseNotes", NotesVersion.Objets(i.Notes), "mandatory", i.Obligatoire, "lastCheckedAt", i.Verifiee,
                "errorCode", NomCode(i.Erreur), "message", i.Message == null ? null : Langue.T(i.Message), "previousVersion", i.Precedente, "signed", i.Signee,
                "sha256", i.Sha256, "fullBytes", i.Complet, "changedFiles", i.Fichiers, "diskFreeBytes", i.Libre, "rollbackVersion", i.Avant, "rollback", i.EnRetour,
                "waitingForUac", i.AttendUac, "firstRun", i.Premier, "pack", i.Pack,
                "log", i.Journal.Select(p => InterfaceWeb.Objet("at", p.Quand, "state", Nom(p.Etape), "version", p.Version, "errorCode", NomCode(p.Code))).ToList(),
                "options", InterfaceWeb.Objet("background", i.Fond, "deferInGame", i.ReportEnJeu, "autoInstall", i.Auto));
        }

        // ------------------------------------------------------------------ journal des étapes
        public sealed class Passage { public string Quand, Version; public Etape Etape; public Code Code; }

        private const int LignesGardees = 40;

        /// <summary>Note une étape franchie. Une recherche ou l'attente ne s'écrivent pas : elles reviennent toutes les 6 heures.</summary>
        public static bool Inscrit(List<Passage> journal, Etape e, string version, Code code, DateTime utc)
        {
            if (e == Etape.Repos || e == Etape.Recherche || e == Etape.AJour) return false;
            Passage d = journal.Count == 0 ? null : journal[journal.Count - 1];
            if (d != null && d.Etape == e && d.Version == version && d.Code == code) return false;
            journal.Add(new Passage { Quand = utc.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture), Etape = e, Version = version, Code = code });
            if (journal.Count > LignesGardees) journal.RemoveRange(0, journal.Count - LignesGardees);
            return true;
        }

        public static string Ligne(Passage p) { return p.Quand + "|" + Nom(p.Etape) + "|" + p.Version + "|" + NomCode(p.Code); }

        /// <summary>Relit une ligne du journal ; null si elle est abîmée.</summary>
        public static Passage Passe(string ligne)
        {
            string[] c = (ligne ?? "").Split('|');
            DateTime quand;
            int e = c.Length == 4 ? Array.IndexOf(Noms, c[1]) : -1;
            if (e < 0 || !DateTime.TryParseExact(c[0], "yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture, DateTimeStyles.None, out quand)) return null;
            Code code = Code.Aucun;
            if (c[3].Length > 0 && !Enum.TryParse(c[3], true, out code)) return null;
            return new Passage { Quand = c[0], Etape = (Etape)e, Version = c[2].Length == 0 ? null : c[2], Code = code };
        }

        // ------------------------------------------------------------------ demandes de la page
        private static readonly string[] Gestes = { "verifier", "telecharger", "annuler", "installer", "ignorer", "notes-vues", "pause", "revenir" };
        private static readonly string[] Options = { "beta", "fond", "jeu", "auto" };
        public static bool GesteConnu(string nom) { return Array.IndexOf(Gestes, nom) >= 0; }
        public static bool OptionConnue(string nom) { return Array.IndexOf(Options, nom) >= 0; }
    }
}
