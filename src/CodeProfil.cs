using System;
using System.Linq;
using System.Text;

namespace BTOptimizer
{
    /// <summary>
    /// Profil d'un jeu dans un code à coller (Discord, message). PUR. Rien ne passe par un serveur.
    ///
    /// Un code vient d'un inconnu : il ne porte ni programme, ni dossier, ni réglage Windows. Seuls voyagent le mode de cœurs
    /// et des arguments de lancement, lus par une liste de caractères permis.
    /// </summary>
    internal static class CodeProfil
    {
        public sealed class Contenu { public string Jeu, Mode, Arguments; }

        private const string Prefixe = "ONYX1.";
        private const int LongueurMax = 1200, NomMax = 80, ArgumentsMax = 200;

        /// <summary>Code du profil ; null si les arguments ne pourraient pas être relus chez l'autre joueur.</summary>
        public static string Ecrit(string jeu, string mode, string arguments)
        {
            jeu = Propre(jeu); arguments = Propre(arguments);
            if (jeu.Length == 0 || jeu.Length > NomMax || !ArgumentsSurs(arguments)) return null;
            // « Manuel » désigne des cœurs par leur numéro : sur un autre processeur, ce sont d'autres cœurs.
            string m = string.Equals(mode, "Auto", StringComparison.OrdinalIgnoreCase) || string.Equals(mode, "Manual", StringComparison.OrdinalIgnoreCase) ? "Auto" : "Disabled";
            return Emballe(Encoding.UTF8.GetBytes(jeu + "\t" + m + "\t" + arguments));
        }

        internal static string Emballe(byte[] b)
        {
            return Prefixe + Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_') + "." + Somme(b).ToString("x4");
        }

        /// <summary>Contenu du code, ou null avec la raison.</summary>
        public static Contenu Lit(string code, out string erreur)
        {
            erreur = "Ce n'est pas un code de profil ONYX, ou il est incomplet.";
            code = (code ?? "").Trim();
            if (code.Length > LongueurMax || !code.StartsWith(Prefixe, StringComparison.Ordinal)) return null;
            string[] p = code.Substring(Prefixe.Length).Split('.');
            if (p.Length != 2 || p[0].Length == 0) return null;
            string texte;
            try
            {
                string b64 = p[0].Replace('-', '+').Replace('_', '/');
                byte[] b = Convert.FromBase64String(b64.PadRight((b64.Length + 3) / 4 * 4, '='));
                if (Somme(b).ToString("x4") != p[1]) return null;
                texte = new UTF8Encoding(false, true).GetString(b);
            }
            catch (Exception) { return null; }   // base64 ou UTF-8 invalide : le message ci-dessus le dit

            string[] c = texte.Split('\t');
            if (c.Length != 3) return null;
            var r = new Contenu { Jeu = c[0].Trim(), Mode = c[1], Arguments = c[2].Trim() };
            if (r.Jeu.Length == 0 || r.Jeu.Length > NomMax || r.Jeu.Any(char.IsControl) || (r.Mode != "Auto" && r.Mode != "Disabled")) return null;
            if (!ArgumentsSurs(r.Arguments)) { erreur = "Ce code contient des arguments de lancement qu'ONYX refuse. Rien n'a été importé."; return null; }
            erreur = null;
            return r;
        }

        /// <summary>
        /// Vrai si ces arguments ne peuvent ni lancer un autre programme, ni ouvrir un chemin, ni jouer des commandes du jeu
        /// (« +exec », « +connect »), ni couper l'anticheat (« -insecure » dans les jeux Valve).
        /// </summary>
        public static bool ArgumentsSurs(string a)
        {
            if (string.IsNullOrEmpty(a)) return true;
            if (a.Length > ArgumentsMax) return false;
            if (a.Any(ch => !(ch < 128 && char.IsLetterOrDigit(ch)) && " _-+.=".IndexOf(ch) < 0)) return false;
            foreach (string mot in a.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (mot[0] == '+' && mot != "+fps_max") return false;
                if (mot.Contains("exec") || mot.Contains("insecure") || mot.Contains("third_party") || mot.Contains("applaunch")) return false;
            }
            return true;
        }

        private static string Propre(string s) { return new string((s ?? "").Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim(); }

        /// <summary>Repère un code mal copié. Ce n'est pas une signature : le contenu est contrôlé dans tous les cas.</summary>
        private static int Somme(byte[] b)
        {
            int a = 1, c = 0;
            foreach (byte x in b) { a = (a + x) % 251; c = (c + a) % 251; }
            return (c << 8) | a;
        }
    }
}
