using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace BTOptimizer
{
    /// <summary>
    /// Ce qu'il faut régler après l'installation des outils libres (<see cref="OutilsLibres"/>). Pur :
    /// ni registre ni disque, l'état réel est lu par <see cref="ConfigOutilsMachine"/>.
    /// Sources : la documentation officielle de chaque projet, relue le 25/12/2026.
    /// </summary>
    public static class ConfigOutils
    {
        /// <summary>Étapes que seul l'utilisateur peut faire (compte, mot de passe, code), et la page locale qui y mène.</summary>
        public class Fiche { public string Id; public string[] Etapes; public string Page; }

        private const string Aucun = "Rien d'obligatoire à régler : son auteur ne demande aucune étape après l'installation.";

        private static readonly Fiche[] Fiches =
        {
            F("shadijhade.Glint", Aucun),
            F("sxyazi.yazi", "Ouvre un nouveau terminal et tape : yazi"),
            F("qarmin.krokiet", "Rien d'obligatoire à régler. Seule la recherche de vidéos semblables demande FFmpeg en plus."),
            F("LocalSend.LocalSend", "Au premier lancement, accepte la demande du pare-feu Windows pour les réseaux privés.",
                "Installe LocalSend sur l'autre appareil et mets les deux sur le même réseau."),
            F("Clement.bottom", "Ouvre un nouveau terminal et tape : btm"),
            F("glzr-io.glazewm", "Ouvre-le une première fois et accepte la création de son fichier de configuration.",
                "Reviens ensuite ici pour qu'ONYX lui dise de laisser les jeux tranquilles."),
            F("Klocman.BulkCrapUninstaller", Aucun),
            F("Devolutions.UniGetUI", Aucun),
            F("ShareX.ShareX", Aucun),
            F("HandBrake.HandBrake", Aucun),
            F("Intel.PresentMon", "Ouvert depuis ONYX, il fonctionne tel quel : ONYX lui passe ses droits administrateur."),
            new Fiche { Id = "LizardByte.Sunshine", Page = "https://localhost:47990", Etapes = new[]
            {
                "Ouvre https://localhost:47990 sur ce PC. L'avertissement du navigateur est normal : le certificat est créé par ton PC.",
                "Crée le nom d'utilisateur et le mot de passe de Sunshine. ONYX ne les demande jamais et ne les voit pas.",
                "Dans l'onglet PIN, tape le code affiché par Moonlight sur l'autre appareil."
            } },
            F("MoonlightGameStreamingProject.Moonlight", "Choisis ton PC dans Moonlight, puis tape le code affiché dans l'onglet PIN de Sunshine sur ce PC."),
            F("HeroicGamesLauncher.HeroicGamesLauncher", "Connecte ton compte Epic, GOG ou Amazon dans Heroic."),
            F("PrismLauncher.PrismLauncher", "Ajoute ton compte Microsoft (celui de Minecraft) dans Prism Launcher.")
        };

        private static Fiche F(string id, params string[] etapes) { return new Fiche { Id = id, Etapes = etapes }; }

        /// <summary>Fiche de l'outil ; null pour une bibliothèque ou une appli hors de cette liste.</summary>
        public static Fiche De(string id)
        {
            return Fiches.FirstOrDefault(f => string.Equals(f.Id, id, StringComparison.OrdinalIgnoreCase));
        }

        // ---- GlazeWM : sans cette règle, il range aussi les fenêtres des jeux en mosaïque ----

        private const string Marque = "  # ONYX : les jeux gardent leur fenêtre, GlazeWM ne les range pas.";

        public static bool GlazeSuitLesJeux(string yaml) { return yaml != null && yaml.Contains(Marque); }

        /// <summary>
        /// Fichier de GlazeWM avec une règle « ignore » pour les jeux, en tête de window_rules ; null si la
        /// règle y est déjà ou si le fichier n'a pas la forme du modèle officiel (on n'y touche alors pas).
        /// </summary>
        public static string AjouteJeuxGlaze(string yaml, IEnumerable<string> exes)
        {
            if (string.IsNullOrEmpty(yaml) || GlazeSuitLesJeux(yaml)) return null;
            Match m = Regex.Match(yaml, @"^window_rules:[ \t]*(\r?\n)(?=(?:[ \t]*(?:#[^\n]*)?\r?\n)*  - )", RegexOptions.Multiline);
            if (!m.Success) return null;
            // GlazeWM coupe le nom du programme au premier point (native_window.rs, process_name).
            string[] noms = exes.Select(e => e.Split('.')[0]).Where(n => Regex.IsMatch(n, @"^[A-Za-z0-9 _-]+$"))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if (noms.Length == 0) return null;
            string f = m.Groups[1].Value;
            string regle = Marque + f + "  - commands: ['ignore']" + f + "    match:" + f
                + "      - window_process: { regex: '^(?i:" + string.Join("|", noms) + ")$' }" + f;
            return yaml.Insert(m.Index + m.Length, regle);
        }

        /// <summary>Fichier sans la règle d'ONYX, le reste intact ; null si elle n'y est pas.</summary>
        public static string RetireJeuxGlaze(string yaml)
        {
            if (!GlazeSuitLesJeux(yaml)) return null;
            string neuf = Regex.Replace(yaml, Regex.Escape(Marque)
                + @"\r?\n  - commands: \['ignore'\]\r?\n    match:\r?\n      - window_process: \{ regex: '[^'\n]*' \}\r?\n", "");
            return neuf == yaml ? null : neuf;
        }

        // ---- Retrouver un outil installé ----

        /// <summary>
        /// Raccourci du menu Démarrer d'un outil : son nom exact, sinon son nom en mot entier
        /// (« Intel PresentMon »). Jamais un raccourci de désinstallation.
        /// </summary>
        public static string ChoisirRaccourci(string nom, IEnumerable<string> liens)
        {
            if (string.IsNullOrEmpty(nom) || liens == null) return null;
            string[] bons = liens.Where(l => !Regex.IsMatch(Path.GetFileNameWithoutExtension(l), @"uninstall|désinstall", RegexOptions.IgnoreCase)).ToArray();
            return bons.FirstOrDefault(l => string.Equals(Path.GetFileNameWithoutExtension(l), nom, StringComparison.OrdinalIgnoreCase))
                ?? bons.Where(l => Regex.IsMatch(Path.GetFileNameWithoutExtension(l), @"(?<!\w)" + Regex.Escape(nom) + @"(?!\w)", RegexOptions.IgnoreCase))
                    .OrderBy(l => Path.GetFileName(l).Length).FirstOrDefault();
        }

        /// <summary>Dossiers où winget range les programmes portables : portée utilisateur, puis portée machine.</summary>
        public static string[] RacinesPortables(string local, string programFiles)
        {
            return new[] { Path.Combine(local, @"Microsoft\WinGet\Packages"), Path.Combine(programFiles, @"WinGet\Packages") };
        }
    }
}
