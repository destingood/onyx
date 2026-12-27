using System;
using System.Text;

namespace BTOptimizer.Tests
{
    /// <summary>Partage d'un profil de jeu par code : ce qui vient d'un inconnu est contrôlé avant d'être montré.</summary>
    internal static class CodeProfilTests
    {
        private static void Egal(string quoi, object attendu, object obtenu)
        {
            System.Func<object, string> t = x => System.Convert.ToString(x, System.Globalization.CultureInfo.InvariantCulture);
            Banc.Egal(quoi, t(attendu), t(obtenu));
        }

        public static void Tout()
        {
            Banc.Titre("Partage de profil par code");
            string erreur;
            string code = CodeProfil.Ecrit("Counter-Strike 2", "Auto", "-novid +fps_max 0");
            Banc.Verifie("code sur une seule ligne, facile à coller", true, code.StartsWith("ONYX1.") && !code.Contains(" ") && !code.Contains("\n"));
            CodeProfil.Contenu c = CodeProfil.Lit(code, out erreur);
            Egal("aller-retour", "Counter-Strike 2|Auto|-novid +fps_max 0", c == null ? erreur : c.Jeu + "|" + c.Mode + "|" + c.Arguments);
            Banc.Verifie("espaces et retours autour du code acceptés", true, CodeProfil.Lit("  " + code + "\r\n", out erreur) != null);
            Egal("accents conservés", "Éclipse", CodeProfil.Lit(CodeProfil.Ecrit("Éclipse", "Disabled", ""), out erreur).Jeu);

            // Les cœurs choisis à la main n'ont de sens que sur le processeur d'origine.
            Egal("mode manuel : partagé en automatique", "Auto", CodeProfil.Lit(CodeProfil.Ecrit("X", "Manual", ""), out erreur).Mode);
            Egal("sans mode : désactivé", "Disabled", CodeProfil.Lit(CodeProfil.Ecrit("X", null, null), out erreur).Mode);

            foreach (string faux in new[] { null, "", "bonjour", "ONYX1.", "ONYX1.abc", "ONYX2.YQ.0000", code.Substring(0, code.Length - 1),
                                            code.Replace("ONYX1.Q", "ONYX1.R"), new string('A', 5000) })
                Banc.Verifie("code abîmé refusé : " + (faux == null ? "null" : faux.Substring(0, Math.Min(12, faux.Length))), true,
                    CodeProfil.Lit(faux, out erreur) == null && !string.IsNullOrEmpty(erreur));

            // Un code bien formé mais hostile : fabriqué hors de l'écran d'ONYX, donc avec une somme juste.
            foreach (string args in new[] { "-insecure", "+exec triche.cfg", "+connect 1.2.3.4", "-novid & calc", "\"C:\\x.exe\"", "-x \\\\serveur\\p",
                                            "-ExecCmds=quit", "a|b", "-allow_third_party_software", "steam://run/1", new string('a', 300) })
                Banc.Verifie("argument refusé : " + args.Substring(0, Math.Min(26, args.Length)), true, CodeProfil.Lit(Brut("Jeu\tAuto\t" + args), out erreur) == null);
            Banc.Verifie("mode inconnu refusé", true, CodeProfil.Lit(Brut("Jeu\tManual\t"), out erreur) == null);
            Banc.Verifie("jeu sans nom refusé", true, CodeProfil.Lit(Brut(" \tAuto\t"), out erreur) == null);
            Banc.Verifie("champ en trop refusé", true, CodeProfil.Lit(Brut("Jeu\tAuto\t\tcible.exe"), out erreur) == null);
            Banc.Verifie("arguments courants acceptés", true,
                CodeProfil.ArgumentsSurs("-novid -high -freq 240 -dx11 +fps_max 0 -windowed -w 1920 -h 1080 -useallavailablecores") && CodeProfil.ArgumentsSurs(""));
            Banc.Verifie("arguments refusés à la lecture : non partagés à l'écriture", true, CodeProfil.Ecrit("Jeu", "Auto", "+exec moi.cfg") == null);

            string f = CatalogueTests.Source("GameProfileForm.cs");
            Banc.Verifie("le contenu est montré avant d'être accepté", true,
                f.IndexOf("CodeProfil.Lit(") >= 0 && f.IndexOf("MessageBox", f.IndexOf("CodeProfil.Lit(")) < f.IndexOf("OptionsJeu.Enregistre("));
        }

        private static string Brut(string texte)
        {
            byte[] b = Encoding.UTF8.GetBytes(texte);
            return CodeProfil.Emballe(b);
        }
    }
}
