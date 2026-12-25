using System;
using System.Collections.Generic;
using System.IO;

namespace BTOptimizer
{
    /// <summary>Un outil libre publié sur GitHub et installable par winget.</summary>
    public class OutilLibre
    {
        public string NomAffiche;   // nom dans « Applications installées » : sert à le détecter et à l'ouvrir
        public string Libelle;      // commence par NomAffiche puis « ( »
        public string Id;           // identifiant winget exact
        public string Depot;        // propriétaire/dépôt GitHub
        public string Pourquoi;
    }

    /// <summary>
    /// Outils libres proposés dans « Bibliothèques &amp; applis ». Vérifiés le 25/12/2026 : présents dans
    /// winget, installateur servi par le projet lui-même. Jamais pré-cochés. Écartés exprès : ce qui s'injecte
    /// dans un jeu (Special K, Windhawk) et ce qui pose un pilote noyau (LibreHardwareMonitor, System Informer).
    /// </summary>
    public static class OutilsLibres
    {
        public static readonly List<OutilLibre> Tous = new List<OutilLibre>
        {
            // ---- Fichiers ----
            new OutilLibre { NomAffiche = "Glint", Libelle = "Glint (explorateur de fichiers en Rust)", Id = "shadijhade.Glint", Depot = "shadijhade/glint",
                Pourquoi = "explorateur graphique écrit en Rust, à côté de celui de Windows (il ne le remplace pas) ; projet jeune, garde l'Explorateur sous la main" },
            new OutilLibre { NomAffiche = "Yazi", Libelle = "Yazi (explorateur en Rust, au clavier dans un terminal)", Id = "sxyazi.yazi", Depot = "sxyazi/yazi",
                Pourquoi = "parcourt les gros dossiers sans figer, tout au clavier ; pour ceux que le terminal ne gêne pas" },
            new OutilLibre { NomAffiche = "Krokiet", Libelle = "Krokiet (fichiers en double, en Rust)", Id = "qarmin.krokiet", Depot = "qarmin/czkawka",
                Pourquoi = "trouve doublons, dossiers vides et gros fichiers pour libérer du disque ; relis la liste avant de supprimer" },
            new OutilLibre { NomAffiche = "LocalSend", Libelle = "LocalSend (envoi de fichiers entre appareils)", Id = "LocalSend.LocalSend", Depot = "localsend/localsend",
                Pourquoi = "PC, téléphone et tablette par le réseau local, sans compte ni serveur" },

            // ---- Système ----
            new OutilLibre { NomAffiche = "bottom", Libelle = "bottom (moniteur système en Rust, dans un terminal)", Id = "Clement.bottom", Depot = "ClementTsang/bottom",
                Pourquoi = "processeur, mémoire, disque, réseau et processus sur un seul écran ; se lance avec la commande btm" },
            new OutilLibre { NomAffiche = "GlazeWM", Libelle = "GlazeWM (fenêtres rangées en mosaïque, en Rust)", Id = "glzr-io.glazewm", Depot = "glzr-io/glazewm",
                Pourquoi = "range les fenêtres au clavier, utile sur grand écran ; quitte-le avant de jouer, il gère aussi la fenêtre du jeu" },
            new OutilLibre { NomAffiche = "BCUninstaller", Libelle = "BCUninstaller (désinstallation avec les restes)", Id = "Klocman.BulkCrapUninstaller", Depot = "Klocman/Bulk-Crap-Uninstaller",
                Pourquoi = "désinstalle plusieurs logiciels d'un coup et montre les dossiers et clés laissés derrière" },
            new OutilLibre { NomAffiche = "UniGetUI", Libelle = "UniGetUI (mises à jour des logiciels)", Id = "Devolutions.UniGetUI", Depot = "Devolutions/UniGetUI",
                Pourquoi = "interface pour winget : voit et met à jour tous tes logiciels au même endroit" },
            new OutilLibre { NomAffiche = "ShareX", Libelle = "ShareX (captures d'écran et GIF)", Id = "ShareX.ShareX", Depot = "ShareX/ShareX",
                Pourquoi = "capture, annote et enregistre une zone ; vérifie la destination avant un envoi en ligne" },
            new OutilLibre { NomAffiche = "HandBrake", Libelle = "HandBrake (compression vidéo)", Id = "HandBrake.HandBrake", Depot = "HandBrake/HandBrake",
                Pourquoi = "réduit le poids des clips avant de les partager, avec l'encodeur de la carte graphique si elle en a un" },

            // ---- Jeu ----
            new OutilLibre { NomAffiche = "PresentMon", Libelle = "PresentMon (mesure FPS et latence, Intel)", Id = "Intel.PresentMon", Depot = "GameTechDev/PresentMon",
                Pourquoi = "mesure de référence des images par seconde et de la latence, pour toutes les cartes graphiques" },
            new OutilLibre { NomAffiche = "Sunshine", Libelle = "Sunshine (serveur de jeu à distance)", Id = "LizardByte.Sunshine", Depot = "LizardByte/Sunshine",
                Pourquoi = "diffuse les jeux de ce PC vers Moonlight ; tourne en service et ouvre des ports : choisis un mot de passe solide" },
            new OutilLibre { NomAffiche = "Moonlight", Libelle = "Moonlight (jouer à distance)", Id = "MoonlightGameStreamingProject.Moonlight", Depot = "moonlight-stream/moonlight-qt",
                Pourquoi = "affiche sur cet appareil les jeux d'un autre PC équipé de Sunshine" },
            new OutilLibre { NomAffiche = "Heroic", Libelle = "Heroic (lanceur Epic, GOG et Amazon)", Id = "HeroicGamesLauncher.HeroicGamesLauncher", Depot = "Heroic-Games-Launcher/HeroicGamesLauncher",
                Pourquoi = "un seul lanceur libre pour trois boutiques ; certains jeux en ligne exigent quand même le lanceur officiel" },
            new OutilLibre { NomAffiche = "Prism Launcher", Libelle = "Prism Launcher (Minecraft et ses mods)", Id = "PrismLauncher.PrismLauncher", Depot = "PrismLauncher/PrismLauncher",
                Pourquoi = "sépare chaque installation de Minecraft Java avec ses mods et sa mémoire ; compte Minecraft requis" },
        };

        /// <summary>
        /// Exe à ouvrir dans un paquet qui en contient plusieurs : celui qui porte le nom du paquet
        /// (yazi.exe et non ya.exe), sinon le premier qui n'est pas un installateur ; null si aucun.
        /// </summary>
        public static string ChoisirExe(string id, IEnumerable<string> exes)
        {
            string nom = (id ?? "").Substring((id ?? "").LastIndexOf('.') + 1);
            string premier = null;
            foreach (string exe in exes)
            {
                string b = Path.GetFileNameWithoutExtension(exe).ToLowerInvariant();
                if (b.Contains("unins") || b.Contains("setup") || b.Contains("install")) continue;
                if (string.Equals(b, nom, StringComparison.OrdinalIgnoreCase)) return exe;
                if (premier == null) premier = exe;
            }
            return premier;
        }
    }
}
