using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace BTOptimizer
{
    /// <summary>
    /// Le logo qu'un jeu Xbox déclare dans son MicrosoftGame.config. Pur. Leur exécutable n'a souvent pas d'icône,
    /// et Windows rend alors une page blanche. Seul un chemin à l'intérieur du dossier du jeu est accepté.
    /// </summary>
    internal static class LogoXbox
    {
        private static readonly string[] Ordre = { "Square480x480Logo", "Square150x150Logo", "StoreLogo", "Square44x44Logo" };

        public static string Chemin(string xml)
        {
            if (string.IsNullOrEmpty(xml)) return null;
            XElement v;
            try { v = XDocument.Parse(xml).Descendants().FirstOrDefault(e => e.Name.LocalName == "ShellVisuals"); }
            catch (System.Xml.XmlException) { return null; }
            if (v == null) return null;
            foreach (string nom in Ordre)
            {
                string p = (string)v.Attribute(nom);
                if (!string.IsNullOrWhiteSpace(p) && !Path.IsPathRooted(p) && !p.Contains("..") && !p.Contains(':')) return p;
            }
            return null;
        }
    }
}
