using System;

namespace BTOptimizer.Tests
{
    /// <summary>Surcouches de jeu : le fichier de Steam n'est changé que d'une ligne, et revient à l'identique.</summary>
    internal static class SurcouchesTests
    {
        private const string Sans = "\"UserLocalConfigStore\"\n{\n\t\"friends\"\n\t{\n\t\t\"system\"\n\t\t{\n\t\t\t\"EnableGameOverlay\"\t\t\"1\"\n\t\t}\n\t}\n"
            + "\t\"system\"\n\t{\n\t\t\"PushToTalkKey\"\t\t\"0\"\n\t}\n}\n";

        private static void Egal(string quoi, object attendu, object obtenu)
        {
            System.Func<object, string> t = x => System.Convert.ToString(x, System.Globalization.CultureInfo.InvariantCulture);
            Banc.Egal(quoi, t(attendu), t(obtenu));
        }

        public static void Tout()
        {
            Banc.Titre("Surcouches de jeu");
            Egal("clé absente : Steam l'active d'origine", "absent", Surcouches.Valeur(Sans));
            string coupe = Surcouches.Pose(Sans, "0");
            Egal("coupée", "0", Surcouches.Valeur(coupe));
            Banc.Verifie("le bloc du même nom ailleurs n'est pas touché", true, coupe.Contains("\t\t\t\"EnableGameOverlay\"\t\t\"1\"\n"));
            Egal("une seule ligne ajoutée", Sans.Split('\n').Length + 1, coupe.Split('\n').Length);
            Egal("retour à l'identique", Sans, Surcouches.Pose(coupe, "absent"));
            Egal("couper deux fois ne change rien", coupe, Surcouches.Pose(coupe, "0"));

            string avec = coupe.Replace("\t\t\"EnableGameOverlay\"\t\t\"0\"", "\t\t\"EnableGameOverlay\"\t\t\"1\"");
            Egal("valeur existante : relue", "1", Surcouches.Valeur(avec));
            Egal("valeur existante : remplacée puis remise", avec, Surcouches.Pose(Surcouches.Pose(avec, "0"), "1"));
            string crlf = Sans.Replace("\n", "\r\n");
            Egal("fins de ligne Windows gardées", crlf, Surcouches.Pose(Surcouches.Pose(crlf, "0"), "absent"));
            Banc.Verifie("fins de ligne non mélangées", false, Surcouches.Pose(crlf, "0").Replace("\r\n", "").Contains("\n"));

            foreach (string s in new[] { null, "", "{}", "\"UserLocalConfigStore\"\n{\n\t\"friends\"\n\t{\n\t}\n}\n", Sans.Substring(0, Sans.Length - 6) })
            {
                Egal("fichier inattendu : illisible", null, Surcouches.Valeur(s));
                Egal("fichier inattendu : jamais réécrit", null, Surcouches.Pose(s, "0"));
            }
            Egal("valeur inconnue refusée", null, Surcouches.Pose(Sans, "2\"\n"));

            Egal("état noté", "12345|absent", Surcouches.EcritEtat("12345", "absent"));
            string compte, valeur;
            Banc.Verifie("état relu", true, Surcouches.LitEtat("12345|1\r\n", out compte, out valeur) && compte == "12345" && valeur == "1");
            Banc.Verifie("état abîmé : rien n'est tenté", false, Surcouches.LitEtat("..\\x|1", out compte, out valeur) || Surcouches.LitEtat("1|9", out compte, out valeur) || Surcouches.LitEtat(null, out compte, out valeur));

            Banc.Verifie("autre compte déjà coupé : refusé", true, Surcouches.AutreCompte("111|absent", "222") && Surcouches.AutreCompte("abîmé", "222"));
            Banc.Verifie("même compte, ou rien de noté : permis", false, Surcouches.AutreCompte("222|1", "222") || Surcouches.AutreCompte(null, "222"));
            Banc.Verifie("« Tout rétablir » remet aussi Steam", true, CatalogueTests.Source("RetourMachine.cs").Contains("Surcouches.RetablitSteam("));
            string m = CatalogueTests.Source("SurcouchesMachine.cs");
            Banc.Verifie("l'état d'origine est noté avant d'écrire", true, m.IndexOf("EcritEtat(") > 0 && m.IndexOf("EcritEtat(") < m.IndexOf("EcritSteam(chemin"));
            Banc.Verifie("Steam n'est jamais fermé de force", false, m.Contains(".Kill("));
        }
    }
}
