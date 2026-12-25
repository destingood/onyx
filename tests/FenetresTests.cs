using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace BTOptimizer.Tests
{
    /// <summary>Une fenêtre que rien n'ouvre est une fonction annoncée que personne ne peut utiliser :
    /// c'est arrivé de la 16.12 à la 16.17 aux options du Mode Jeu.</summary>
    internal static class FenetresTests
    {
        public static void Tout()
        {
            Banc.Titre("Fenêtres accessibles depuis l'app");
            string dossier = null;
            for (DirectoryInfo d = new DirectoryInfo(AppContext.BaseDirectory); d != null && dossier == null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "src", "Tweaks.cs"))) dossier = Path.Combine(d.FullName, "src");
            Banc.Verifie("src trouvé", true, dossier != null);
            if (dossier == null) return;

            var sources = new Dictionary<string, string>();
            foreach (string f in Directory.GetFiles(dossier, "*.cs")) sources[Path.GetFileName(f)] = File.ReadAllText(f);

            var orphelines = new List<string>();
            int vues = 0;
            foreach (string src in sources.Values)
                foreach (Match m in Regex.Matches(src, @"\bclass (\w+) : Form\b"))
                {
                    string nom = m.Groups[1].Value;
                    if (nom == "DashboardForm") continue;   // la fenêtre principale, ouverte par Program.cs
                    vues++;
                    bool ouverte = false;
                    // Program.cs ne compte pas : il fabrique les fenêtres pour les captures et le harnais.
                    foreach (KeyValuePair<string, string> kv in sources)
                        if (kv.Key != "Program.cs" && Regex.IsMatch(kv.Value, @"\bnew " + nom + @"\(")) { ouverte = true; break; }
                    if (!ouverte) orphelines.Add(nom);
                }
            Banc.Verifie("fenêtres trouvées dans le source", true, vues > 20);
            Banc.Egal("aucune fenêtre que rien n'ouvre", "", string.Join(", ", orphelines));

            string jeu = sources["GameModeForm.cs"];
            foreach (string option in new[] { "GameBoost.EquilibrageDynamique", "NvProfilMachine.Actif", "GameBoost.LanceurPrioritaire" })
                Banc.Verifie("Réglages Mode Jeu : " + option + " se lit et s'écrit", true,
                    Regex.IsMatch(jeu, @"Checked = " + Regex.Escape(option) + @"\b") && Regex.IsMatch(jeu, Regex.Escape(option) + @" = \w+\.Checked;"));
            Banc.Verifie("Réglages Mode Jeu : couper le profil NVIDIA rend les réglages d'origine", true, jeu.Contains("NvProfilMachine.Retablit("));
            Banc.Verifie("Réglages Mode Jeu : liste enregistrée et chargée", true,
                jeu.Contains("ListeModeJeu.Ecrit(") && jeu.Contains("ListeModeJeu.Lit("));
        }
    }
}
