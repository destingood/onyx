using System;
using System.Collections.Generic;

namespace BTOptimizer
{
    /// <summary>
    /// Le contrat de mise à jour entre ONYX et son interface web : une photo complète, renvoyée à chaque changement. PUR.
    /// Bandeau, mascotte et Réglages lisent cette même photo : ils ne peuvent pas se contredire.
    /// Même contrat côté page : interface/src/services/updater/contract.ts.
    /// </summary>
    internal static class MajEtat
    {
        public enum Etape { Repos, Recherche, AJour, Disponible, Telechargement, Controle, Prete, Reportee, Installation, Erreur }

        private static readonly string[] Noms =
            { "idle", "checking", "up-to-date", "available", "downloading", "verifying", "ready", "deferred-in-game", "installing", "error" };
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
            public Instantane Copie() { return (Instantane)MemberwiseClone(); }
        }

        public static Dictionary<string, object> Objet(Instantane i)
        {
            return InterfaceWeb.Objet("state", Nom(i.Etape), "currentVersion", i.Courante, "latestVersion", i.Derniere, "channel", i.Beta ? "beta" : "stable",
                "percent", Pourcent(i.Fait, i.Total), "bytesPerSecond", (long)i.ParSeconde, "transferredBytes", i.Fait, "totalBytes", i.Total, "etaSeconds", i.Reste,
                "releaseDate", i.Date, "releaseNotes", NotesVersion.Objets(i.Notes), "mandatory", i.Obligatoire, "lastCheckedAt", i.Verifiee,
                "errorCode", NomCode(i.Erreur), "message", i.Message == null ? null : Langue.T(i.Message), "previousVersion", i.Precedente, "signed", i.Signee,
                "options", InterfaceWeb.Objet("background", i.Fond, "deferInGame", i.ReportEnJeu, "autoInstall", i.Auto));
        }

        // ------------------------------------------------------------------ demandes de la page
        private static readonly string[] Gestes = { "verifier", "telecharger", "annuler", "installer", "ignorer", "notes-vues" };
        private static readonly string[] Options = { "beta", "fond", "jeu", "auto" };
        public static bool GesteConnu(string nom) { return Array.IndexOf(Gestes, nom) >= 0; }
        public static bool OptionConnue(string nom) { return Array.IndexOf(Options, nom) >= 0; }
    }
}
