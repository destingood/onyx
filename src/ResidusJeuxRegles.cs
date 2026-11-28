using System;
using System.Collections.Generic;

namespace BTOptimizer
{
    /// <summary>
    /// Résidus des jeux proposés au nettoyage (liste courte, à part des caches : jamais vidés par une
    /// routine, jamais cochés d'avance, envoyés à la Corbeille) :
    /// - jeux Unreal Engine : %LOCALAPPDATA%\&lt;Jeu&gt;\Saved\Logs (journaux) et \Saved\Crashes
    ///   (rapports de plantage), recréés par le jeu ; jamais Saved\Config ni Saved\SaveGames ;
    /// - Steam : dossier « dumps » (vidages de plantage du client) ;
    /// - journaux des lanceurs et applis de jeu (<see cref="JournauxApplis"/>) ;
    /// - jeux Unity : Player.log et Player-prev.log de %USERPROFILE%\AppData\LocalLow\&lt;Studio&gt;\&lt;Jeu&gt;.
    /// Un dossier n'est retenu comme jeu Unreal que s'il a la forme du moteur (Saved\Config\Windows…).
    /// Partie logique, sans machine : testée par le banc.
    /// </summary>
    internal static class ResidusJeuxRegles
    {
        /// <summary>Sous-dossiers de « Saved » vidables. Rien d'autre.</summary>
        public static readonly string[] SousDossiers = { "Logs", "Crashes" };

        // Dossier de configuration d'Unreal Engine sous Windows (nom selon la version du moteur).
        private static readonly string[] ConfigUnreal = { "Windows", "WindowsNoEditor", "WindowsClient" };

        // Noms de dossier → nom du jeu, quand le dossier ne le dit pas.
        private static readonly Dictionary<string, string> Noms = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "FortniteGame", "Fortnite" }, { "EpicGamesLauncher", "Epic Games Launcher" }, { "Pal", "Palworld" },
        };

        /// <summary>Le dossier « Saved\Config » contient-il un sous-dossier propre à Unreal Engine ?</summary>
        public static bool EstUnreal(IEnumerable<string> sousDossiersConfig)
        {
            if (sousDossiersConfig == null) return false;
            foreach (string d in sousDossiersConfig)
                foreach (string u in ConfigUnreal)
                    if (string.Equals(d, u, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>
        /// Dossiers retenus par leur nom, sans la forme « jeu » : le lanceur Epic (configuration « WindowsEditor »).
        /// Les éditeurs (UEFN, Unreal Editor) restent hors liste : leurs journaux servent au créateur.
        /// </summary>
        public static bool RetenuParNom(string dossier)
        {
            return string.Equals(dossier, "EpicGamesLauncher", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>« FortniteGame » → « Fortnite » ; « MonJeuGame » → « MonJeu » ; sinon le nom du dossier.</summary>
        public static string NomJeu(string dossier)
        {
            string n;
            if (string.IsNullOrEmpty(dossier)) return "";
            if (Noms.TryGetValue(dossier, out n)) return n;
            return dossier.Length > 6 && dossier.EndsWith("Game", StringComparison.Ordinal) ? dossier.Substring(0, dossier.Length - 4) : dossier;
        }

        public static string Libelle(string jeu, string sousDossier)
        {
            return jeu + " — " + (sousDossier == "Crashes" ? "rapports de plantage" : "journaux");
        }

        // ---------------------------------------------------------------- journaux des lanceurs et applis de jeu

        public sealed class Journal
        {
            public string Libelle, Base, Chemin;   // Base : local | roaming | programdata | steam
            public Journal(string libelle, string b, string chemin) { Libelle = libelle; Base = b; Chemin = chemin; }
        }

        /// <summary>
        /// Dossiers de journaux seulement (texte recréé par l'appli), relevés sur un vrai PC le 28/11/2026.
        /// Jamais de cache, de configuration ni de base de données : ce qui est libre part à la Corbeille,
        /// le journal en cours d'écriture reste en place (fichier verrouillé).
        /// </summary>
        public static readonly Journal[] JournauxApplis =
        {
            new Journal("Steam — journaux du client", "steam", "logs"),
            new Journal("EA app — journaux", "local", @"Electronic Arts\EA Desktop\Logs"),
            new Journal("Battle.net — journaux", "local", @"Battle.net\Logs"),
            new Journal("Discord — journaux", "roaming", @"discord\logs"),
            new Journal("NVIDIA app — journaux", "programdata", @"NVIDIA Corporation\NVIDIA app\logs"),
        };

        /// <summary>Chemin complet du journal, ou null si sa base est inconnue ou vide (Steam absent).</summary>
        public static string CheminJournal(Journal j, string local, string roaming, string programData, string steam)
        {
            if (j == null) return null;
            string b = j.Base == "local" ? local : j.Base == "roaming" ? roaming : j.Base == "programdata" ? programData : j.Base == "steam" ? steam : null;
            return string.IsNullOrWhiteSpace(b) ? null : System.IO.Path.Combine(b, j.Chemin);
        }

        /// <summary>Journal d'un jeu Unity : exactement « Player.log » ou « Player-prev.log ».</summary>
        public static bool EstJournalUnity(string fichier)
        {
            return string.Equals(fichier, "Player.log", StringComparison.OrdinalIgnoreCase)
                || string.Equals(fichier, "Player-prev.log", StringComparison.OrdinalIgnoreCase);
        }

        public static string LibelleUnity(string jeu) { return jeu + " — journaux (Unity)"; }
    }
}
