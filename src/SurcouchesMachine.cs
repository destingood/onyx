using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace BTOptimizer
{
    internal static partial class Surcouches
    {
        // Un octet = un caractère : le fichier de Steam ressort identique, même s'il contient autre chose que de l'UTF-8.
        private static readonly Encoding Octets = Encoding.Latin1;

        private static string FichierEtat { get { return AppPaths.File("bt-surcouches.txt"); } }

        public static bool Tourne(string processus)
        {
            Process[] p = Process.GetProcessesByName(processus);
            foreach (Process x in p) x.Dispose();
            return p.Length > 0;
        }

        private static string Chemin(string compte)
        {
            string steam = SteamGames.SteamPath();
            return steam == null || compte == null ? null : Path.Combine(steam, "userdata", compte, "config", "localconfig.vdf");
        }

        /// <summary>Compte Steam utilisé en dernier sur ce PC, ou null.</summary>
        private static string CompteActif()
        {
            string steam = SteamGames.SteamPath();
            string login = steam == null ? null : Path.Combine(steam, "config", "loginusers.vdf");
            return login == null || !File.Exists(login) ? null : JeuxCompteSteam.Compte(ListeSouhaits.SteamId64(File.ReadAllText(login, Encoding.UTF8)));
        }

        /// <summary>« 0 », « 1 », « absent » ; null si Steam, son compte ou son fichier est introuvable. Bloquant.</summary>
        public static string EtatSteam()
        {
            try
            {
                string c = Chemin(CompteActif());
                return c == null || !File.Exists(c) ? null : Valeur(File.ReadAllText(c, Octets));
            }
            catch (Exception ex) { JournalTechnique.Echec("Surcouches/lecture", ex); return null; }
        }

        public static bool SteamModifie { get { return File.Exists(FichierEtat); } }

        /// <summary>Coupe l'overlay de Steam. Texte de l'erreur, ou null si la relecture confirme.</summary>
        public static string CoupeSteam()
        {
            try
            {
                if (Tourne("steam")) return "Quitte Steam d'abord (menu Steam, Quitter) : ouvert, il réécrirait son réglage.";
                string compte = CompteActif(), chemin = Chemin(compte);
                string vdf = chemin != null && File.Exists(chemin) ? File.ReadAllText(chemin, Octets) : null;
                string avant = Valeur(vdf), neuf = Pose(vdf, "0");
                if (neuf == null) return "Le fichier de réglages de Steam n'a pas la forme attendue : rien n'a été modifié.";
                if (avant == "0") return null;
                if (AutreCompte(SteamModifie ? File.ReadAllText(FichierEtat) : null, compte))
                    return "L'overlay est déjà coupé pour un autre compte Steam de ce PC. Rétablis-le d'abord avec « Tout rétablir ».";
                // Seul le premier état compte : recouper après coup ne doit pas l'effacer.
                if (!SteamModifie) EcritureSure.Texte(FichierEtat, EcritEtat(compte, avant));
                EcritSteam(chemin, neuf);
                return EtatSteam() == "0" ? null : "Steam n'a pas gardé le réglage.";
            }
            catch (Exception ex) { JournalTechnique.Echec("Surcouches/couper", ex); return ex.Message; }
        }

        /// <summary>Remet la valeur d'avant. Texte de l'erreur, ou null si c'est fait (ou s'il n'y avait rien à faire).</summary>
        public static string RetablitSteam(Action<string, int> log)
        {
            try
            {
                if (!SteamModifie) return null;
                string compte, valeur;
                if (!LitEtat(File.ReadAllText(FichierEtat), out compte, out valeur)) return "L'état d'origine de Steam est illisible.";
                if (Tourne("steam")) return "Quitte Steam d'abord (menu Steam, Quitter) : ouvert, il réécrirait son réglage.";
                string chemin = Chemin(compte);
                if (chemin != null && File.Exists(chemin))   // Steam désinstallé depuis : plus rien à remettre
                {
                    string neuf = Pose(File.ReadAllText(chemin, Octets), valeur);
                    if (neuf == null) return "Le fichier de réglages de Steam n'a pas la forme attendue : rien n'a été modifié.";
                    EcritSteam(chemin, neuf);
                    if (Valeur(File.ReadAllText(chemin, Octets)) != valeur) return "Steam n'a pas gardé le réglage.";
                }
                File.Delete(FichierEtat);
                if (log != null) log("Overlay Steam : réglage d'origine remis.", 1);
                return null;
            }
            catch (Exception ex) { JournalTechnique.Echec("Surcouches/rétablir", ex); return ex.Message; }
        }

        private static void EcritSteam(string chemin, string texte)
        {
            string tmp = chemin + ".onyx.tmp";
            File.WriteAllText(tmp, texte, Octets);
            File.Move(tmp, chemin, true);   // d'un seul coup : une coupure ne laisse pas un fichier à moitié écrit
        }
    }
}
