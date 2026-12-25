using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BTOptimizer
{
    /// <summary>Ce qu'est devenue une appli après la demande de retrait.</summary>
    internal enum RetraitAppli { Retiree, Absente, Echec }

    /// <summary>
    /// Retrait des applis préinstallées : quoi garder, quelle commande lancer, comment lire son
    /// résultat. Logique pure ; l'exécution est dans <c>Sys.RemoveAppxByName</c>.
    /// </summary>
    internal static class ApplisWindows
    {
        // Le motif « Microsoft.Xbox » attrape aussi ces composants. Sans XboxIdentityProvider, l'appli
        // Xbox ne fonctionne plus (learn.microsoft.com/answers/questions/6100114, décembre 2026).
        // TCUI et GameCallableUI sont les fenêtres de compte et d'amis que les jeux ouvrent.
        private static readonly string[] Gardees =
        {
            "Microsoft.XboxIdentityProvider", "Microsoft.Xbox.TCUI", "Microsoft.XboxGameCallableUI"
        };

        private const string BarreDeJeu = "Microsoft.XboxGamingOverlay";

        public static bool EstGardee(string nom)
        {
            return Array.Exists(Gardees, g => g.Equals(nom, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Script PowerShell : retire les applis du motif sauf celles à garder, puis relit. Code de
        /// sortie : 0 retirée, 3 absente au départ, 4 toujours là. Null si le motif n'est pas un nom de paquet.
        /// </summary>
        public static string Commande(string motif)
        {
            if (motif == null || !Regex.IsMatch(motif, @"^[A-Za-z0-9.]+\z")) return null;
            string lire = "@(Get-AppxPackage -Name '" + motif + "*' | Where-Object { $g -notcontains $_.Name })";
            return "$g = '" + string.Join("','", Gardees) + "'; "
                 + "$p = " + lire + "; if ($p.Count -eq 0) { exit 3 }; "
                 + "$p | Remove-AppxPackage -ErrorAction SilentlyContinue; "
                 + "if (" + lire + ".Count -gt 0) { exit 4 }; exit 0";
        }

        public static RetraitAppli Lire(int code)
        {
            return code == 0 ? RetraitAppli.Retiree : code == 3 ? RetraitAppli.Absente : RetraitAppli.Echec;
        }

        public static string Bilan(int retirees, int absentes, int echecs)
        {
            return retirees + " retirée(s)"
                 + (absentes > 0 ? " · " + absentes + " déjà absente(s)" : "")
                 + (echecs > 0 ? " · " + echecs + " en échec" : "");
        }

        /// <summary>À dire avant de confirmer, ou "". Sans la barre de jeu, Windows peut réclamer une appli
        /// pour ouvrir « ms-gamebar » au lancement d'un jeu ou à la connexion d'une manette
        /// (windowsdigitals.com/get-an-app-to-open-this-ms-gamebar-link-pop-up).</summary>
        public static string Avertissement(IEnumerable<string> motifs, bool x3dDeuxCcd)
        {
            bool barre = false;
            foreach (string m in motifs)
                if (!string.IsNullOrEmpty(m) && BarreDeJeu.StartsWith(m, StringComparison.OrdinalIgnoreCase)) barre = true;
            if (!barre) return "";
            return "Barre de jeu Xbox : sans elle, Windows peut afficher « Obtenir une application pour ouvrir ce lien "
                 + "ms-gamebar » au lancement d'un jeu ou quand tu branches une manette. Pour l'éviter, active aussi le "
                 + "réglage « Désactiver Game DVR »."
                 + (x3dDeuxCcd
                    ? "\r\n\r\nTon processeur X3D à deux CCD a besoin de la barre de jeu : Windows s'en sert pour "
                      + "reconnaître les jeux et les placer sur les bons cœurs. Garde-la."
                    : "");
        }
    }
}
