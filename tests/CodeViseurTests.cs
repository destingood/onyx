using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace BTOptimizer.Tests
{
    internal static class CodeViseurTests
    {
        private static void Egal(string nom, object attendu, object obtenu) { Banc.Verifie(nom + "   (attendu " + attendu + ", obtenu " + obtenu + ")", true, Equals(Convert.ToString(attendu), Convert.ToString(obtenu))); }

        public static void Tout()
        {
            Banc.Titre("Viseur : modèles et partage par code");
            // Le thème repeint les boutons : relire leur fond rendait le viseur presque noir à l'enregistrement.
            Banc.Verifie("la couleur du viseur ne se lit jamais sur le bouton", false, CatalogueTests.Source("CrosshairForm.cs").Contains("_color.BackColor"));
            foreach (CodeViseur.Viseur m in CodeViseur.Modeles)
            {
                Egal(m.Nom + " : dans les bornes de l'interface", true, CodeViseur.Valide(m));
                CodeViseur.Viseur r = CodeViseur.Lit(CodeViseur.Ecrit(m));
                Egal(m.Nom + " : aller-retour par le code", CodeViseur.Ecrit(m), r == null ? null : CodeViseur.Ecrit(r));
            }
            Egal("noms uniques", CodeViseur.Modeles.Length, CodeViseur.Modeles.Select(m => m.Nom).Distinct().Count());
            Egal("code court et lisible", "ONYX-V1-1-00E676-12-2-4-3-90-1", CodeViseur.Ecrit(CodeViseur.Modeles[0]));
            Egal("espaces et minuscules acceptés", true, CodeViseur.Lit("  onyx-v1-1-00e676-12-2-4-3-90-1\n") != null);
            foreach (string mauvais in new[] { null, "", "ONYX-V1", "ONYX-V1-1-00E676-12-2-4-3-90", "ONYX-V1-1-00E676-4000-2-4-3-90-1", "ONYX-V1-9-00E676-12-2-4-3-90-1",
                "ONYX-V1-1-00E676-12-2-4-3-90-2", "ONYX-V1-1-ZZZZZZ-12-2-4-3-90-1", "ONYX-V1-1-00E676-12-2-4-3-0-1", "ONYX-V1-1-00E676-12--2-4-3-90-1", "bonjour", new string('9', 500) })
                Egal("code refusé : " + (mauvais ?? "null").Substring(0, Math.Min(34, (mauvais ?? "null").Length)), null, CodeViseur.Lit(mauvais));
            Egal("magenta pur : invisible, donc décalé d'un cran", 0xFE00FF, CodeViseur.Lit("ONYX-V1-1-FF00FF-12-2-4-3-90-1").Couleur);

            // Les bornes sont écrites deux fois (curseurs et code partagé) : elles doivent rester les mêmes.
            string f = CatalogueTests.Source("CrosshairForm.cs");
            var b = new[] { "_size", "_thick", "_gap", "_dot", "_opacity" }.Select(n => Regex.Match(f, n + "\\s*= MakeSlider\\((\\d+), (\\d+)")).ToArray();
            for (int i = 0; i < b.Length; i++)
                foreach (int cote in new[] { 0, 1 })
                {
                    var n = new[] { 12, 2, 4, 3, 90 };
                    n[i] = int.Parse(b[i].Groups[1 + cote].Value);
                    Egal("borne acceptée", true, CodeViseur.Lit("ONYX-V1-1-00E676-" + string.Join("-", n) + "-1") != null);
                    n[i] += cote == 0 ? -1 : 1;
                    Egal("au-delà de la borne : refusé", null, CodeViseur.Lit("ONYX-V1-1-00E676-" + string.Join("-", n) + "-1"));
                }
        }
    }
}
