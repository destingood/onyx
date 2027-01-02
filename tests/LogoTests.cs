using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BTOptimizer.Tests
{
    /// <summary>Un seul logo partout : la tête de NIX, décrite dans interface/src/components/brand/nix.json.</summary>
    internal static class LogoTests
    {
        public static void Tout()
        {
            Banc.Titre("Logo : même tracé partout");
            string racine = SiteTests.Chemin("");
            string logo = CatalogueTests.Source("Logo.cs");
            using (JsonDocument d = JsonDocument.Parse(File.ReadAllText(Path.Combine(racine, "interface", "src", "components", "brand", "nix.json"))))
                foreach (string taille in new[] { "grand", "petit" })
                    foreach (JsonProperty p in d.RootElement.GetProperty(taille).EnumerateObject())
                        Banc.Verifie("Logo.cs reprend " + taille + "." + p.Name, true, logo.Contains("\"" + p.Value.GetString() + "\""));

            string maitre = File.ReadAllText(Path.Combine(racine, "interface", "assets", "brand", "onyx-mascot-mark.svg"));
            string trace = Regex.Match(maitre, " d=\"([^\"]+)\"").Groups[1].Value;
            Banc.Verifie("le SVG maître a un tracé", true, trace.Length > 40);
            foreach (string page in new[] { "marketing/site/index.html", "marketing/landing.html", "marketing/pages/gabarit.html", "marketing/site/aide/index.html", "marketing/site/en/index.html" })
            {
                string html = File.ReadAllText(Path.Combine(racine, page));
                Banc.Verifie(page + " : tête de NIX", true, html.Contains(trace));
                Banc.Verifie(page + " : ancien anneau retiré", false, html.Contains("M10 2h12l8 8v12"));
            }

            string arene = File.ReadAllText(Path.Combine(racine, "interface", "src", "components", "in-game", "Arene3D.tsx"));
            Banc.Verifie("arène « En jeu » : emblème tiré du tracé de NIX, plus de chevron", true, arene.Contains("brand/nix.json") && !arene.Contains("[[18, 4], [46, 4]"));

            byte[] ico = File.ReadAllBytes(Path.Combine(racine, "src", "app.ico"));
            Banc.Verifie("app.ico : neuf tailles, de 16 à 256", true, ico[2] == 1 && ico[4] == 9 && ico[6] == 16);
        }
    }
}
