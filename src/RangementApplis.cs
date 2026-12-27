using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BTOptimizer
{
    /// <summary>Rangement de « Bibliothèques &amp; applis ». Pur : ni détection, ni winget.</summary>
    public static class RangementApplis
    {
        public class Element
        {
            public string Id, Nom, Pourquoi;
            public bool Essentiel, Installe, Conseille;
        }

        public class Categorie
        {
            public string Nom, Aide;
            public string[] Ids;
        }

        public const string Bibliotheques = "Pour lancer les jeux";
        public const string Lanceurs = "Lanceurs de jeux";
        // Vues qui ne sont pas des catégories.
        public const string Conseilles = "Conseillés ici", Tout = "Tout", Installes = "Déjà installés";

        public static readonly Categorie[] Categories =
        {
            new Categorie { Nom = Bibliotheques, Aide = "Un jeu qui refuse de démarrer : c'est souvent un de ces composants qui manque.", Ids = new[] {
                "Microsoft.VCRedist.2015+.x64", "Microsoft.VCRedist.2015+.x86", "Microsoft.VCRedist.2013.x64", "Microsoft.VCRedist.2012.x64",
                "Microsoft.VCRedist.2010.x64", "Microsoft.DirectX", "Microsoft.DotNet.DesktopRuntime.6", "Microsoft.DotNet.DesktopRuntime.8",
                "Microsoft.DotNet.DesktopRuntime.9", "CreativeTechnology.OpenAL", "EclipseAdoptium.Temurin.21.JRE" } },
            new Categorie { Nom = Lanceurs, Aide = "Les boutiques officielles, et de quoi regrouper tous tes jeux au même endroit.", Ids = new[] {
                "Valve.Steam", "EpicGames.EpicGamesLauncher", "GOG.Galaxy", "ElectronicArts.EADesktop", "Ubisoft.Connect", "Blizzard.BattleNet",
                "Playnite.Playnite", "HeroicGamesLauncher.HeroicGamesLauncher", "PrismLauncher.PrismLauncher" } },
            new Categorie { Nom = "FPS et réglages", Aide = "Mesurer les images par seconde, régler la carte graphique, le processeur et les ventilateurs.", Ids = new[] {
                "Guru3D.Afterburner", "CXWorld.CapFrameX", "Intel.PresentMon", "BitSum.ProcessLasso", "Wagnardsoft.ISLC",
                "Wagnardsoft.DisplayDriverUninstaller", "TechPowerUp.ThrottleStop", "Rem0o.FanControl" } },
            new Categorie { Nom = "Surveillance et tests", Aide = "Températures, santé des composants et tests de stabilité.", Ids = new[] {
                "REALiX.HWiNFO", "CPUID.HWMonitor", "CPUID.CPU-Z", "TechPowerUp.GPU-Z", "Resplendence.LatencyMon", "CrystalDewWorld.CrystalDiskInfo",
                "CrystalDewWorld.CrystalDiskMark", "Geeks3D.FurMark.2", "OCBase.OCCT.Personal", "Clement.bottom" } },
            new Categorie { Nom = "Vocal, clips et streaming", Aide = "Parler avec ton équipe, filmer, diffuser ou jouer à distance.", Ids = new[] {
                "Discord.Discord", "OBSProject.OBSStudio", "ShareX.ShareX", "HandBrake.HandBrake", "LizardByte.Sunshine",
                "MoonlightGameStreamingProject.Moonlight", "Microsoft.Sysinternals.ZoomIt" } },
            new Categorie { Nom = "Fichiers et disque", Aide = "Explorer, trier, envoyer des fichiers et retrouver de la place.", Ids = new[] {
                "7zip.7zip", "AntibodySoftware.WizTree", "shadijhade.Glint", "sxyazi.yazi", "qarmin.krokiet", "LocalSend.LocalSend" } },
            new Categorie { Nom = "Confort Windows", Aide = "Démarrage, mises à jour, désinstallation et fenêtres.", Ids = new[] {
                "Microsoft.PowerToys", "Microsoft.Sysinternals.Autoruns", "Klocman.BulkCrapUninstaller", "Devolutions.UniGetUI",
                "glzr-io.glazewm", "flux.flux" } },
        };

        public static IEnumerable<string> Ranges
        {
            get { foreach (Categorie c in Categories) foreach (string id in c.Ids) yield return id; }
        }

        private static int Rang(string id)
        {
            for (int i = 0; i < Categories.Length; i++)
                if (Array.IndexOf(Categories[i].Ids, id) >= 0) return i;
            return Categories.Length;
        }

        /// <summary>Catégorie d'un identifiant winget ; null si personne ne l'a rangé (il reste visible dans « Tout »).</summary>
        public static string De(string id)
        {
            int r = Rang(id);
            return r < Categories.Length ? Categories[r].Nom : null;
        }

        /// <summary>Numéros des éléments à montrer, dans l'ordre : catégorie, puis indispensables manquants,
        /// puis ordre du catalogue pour les bibliothèques et alphabétique pour les applis.</summary>
        public static List<int> Range(IList<Element> l, string vue, string recherche)
        {
            string[] mots = Plat(recherche).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var r = new List<int>();
            for (int i = 0; i < l.Count; i++)
            {
                Element e = l[i];
                string cat = De(e.Id);
                bool dedans = vue == Tout || (vue == Installes ? e.Installe : vue == Conseilles ? e.Conseille : vue == cat);
                if (!dedans) continue;
                string texte = Plat(Langue.Deux(e.Nom) + " " + Langue.Deux(e.Pourquoi) + " " + Langue.Deux(cat));
                bool trouve = true;
                foreach (string m in mots) if (!texte.Contains(m)) { trouve = false; break; }
                if (trouve) r.Add(i);
            }
            r.Sort(delegate (int a, int b)
            {
                int ca = Rang(l[a].Id), c = ca.CompareTo(Rang(l[b].Id));
                if (c != 0) return c;
                c = Manque(l[b]).CompareTo(Manque(l[a]));
                if (c != 0) return c;
                if (ca > 0) c = string.Compare(l[a].Nom, l[b].Nom, StringComparison.OrdinalIgnoreCase);
                return c != 0 ? c : a.CompareTo(b);
            });
            return r;
        }

        public static bool Manque(Element e) { return e.Essentiel && !e.Installe; }

        internal static string Plat(string s)
        {
            var b = new StringBuilder();
            foreach (char ch in (s ?? "").Normalize(NormalizationForm.FormD))
                if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) b.Append(char.ToLowerInvariant(ch));
            return b.ToString();
        }
    }
}
