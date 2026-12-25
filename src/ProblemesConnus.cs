using System;

namespace BTOptimizer
{
    /// <summary>
    /// Problèmes connus et publiés : une mise à jour Windows précise qui, avec un pilote trop
    /// ancien, fait perdre des images. Logique pure, lecture seule. Chaque entrée se tait dès
    /// qu'une condition manque ou ne se lit pas. Pour en ajouter une, une ligne dans
    /// <see cref="Table"/> suffit, avec sa source dans le commentaire.
    /// </summary>
    internal static class ProblemesConnus
    {
        private sealed class Probleme
        {
            public int[] Builds;          // builds Windows concernés (26100 = 24H2, 26200 = 25H2)
            public int RevisionMin;       // première révision (UBR) qui porte la mise à jour
            public string Carte;          // texte cherché dans le nom de la carte graphique
            public int PiloteCorrige;     // première version NVIDIA corrigée, 581.94 = 58194
            public string Texte;
        }

        private static readonly Probleme[] Table =
        {
            // KB5066835, 14 octobre 2025 : builds 26100.6899 et 26200.6899. NVIDIA, note du
            // pilote correctif 581.94 (19 novembre 2025) : « Lower performance may be observed in
            // some games after updating to Windows 11 October 2025 KB5066835 ». Jusqu'à −50 %
            // relevé (Notebookcheck, TweakTown).
            new Probleme
            {
                Builds = new[] { 26100, 26200 }, RevisionMin = 6899, Carte = "NVIDIA", PiloteCorrige = 58194,
                Texte = "La mise à jour Windows d'octobre 2025 (KB5066835) fait chuter les FPS dans certains "
                      + "jeux avec un pilote NVIDIA antérieur au 581.94 (jusqu'à −50 % relevé dans un jeu). "
                      + "Installe le pilote NVIDIA 581.94 ou plus récent."
            },
        };

        /// <summary>Version NVIDIA lue dans la version Windows du pilote : les cinq derniers
        /// chiffres des deux derniers blocs (32.0.15.8194 → 58194, soit 581.94). −1 si illisible.</summary>
        public static int VersionNvidia(string versionWindows)
        {
            if (string.IsNullOrEmpty(versionWindows)) return -1;
            string[] p = versionWindows.Split('.');
            if (p.Length < 4) return -1;
            string chiffres = p[p.Length - 2] + p[p.Length - 1].PadLeft(4, '0');
            if (chiffres.Length < 5) return -1;
            int v;
            return int.TryParse(chiffres.Substring(chiffres.Length - 5), out v) ? v : -1;
        }

        /// <summary>
        /// Logiciel de carte mère qui coûte du temps noyau en arrière-plan, ou null.
        ///
        /// Gigabyte Control Center (GCC.exe) : sur la machine de test (carte Gigabyte B850,
        /// 24/11/2026), il interrogeait sans arrêt le contrôleur RGB par USB. Relevés LatencyMon de
        /// 60 s au bureau, avant puis après sa désinstallation : Wdf01000.sys de 8 358 à 367
        /// interruptions et de 51,53 ms à 6,10 ms. Un seul PC mesuré.
        ///
        /// Le nom seul ne suffit pas (« gcc.exe » est aussi le compilateur GNU) : il faut le chemin
        /// d'installation Gigabyte. Chemin illisible : on se tait.
        /// </summary>
        public static string LogicielCarteMere(System.Collections.Generic.IList<string> processus,
                                               System.Collections.Generic.IList<string> chemins)
        {
            if (processus == null || chemins == null) return null;
            for (int i = 0; i < processus.Count && i < chemins.Count; i++)
            {
                string nom = processus[i] ?? "";
                if (nom.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) nom = nom.Substring(0, nom.Length - 4);
                if (!nom.Equals("GCC", StringComparison.OrdinalIgnoreCase)) continue;
                if (chemins[i] == null || chemins[i].IndexOf(@"\GIGABYTE\", StringComparison.OrdinalIgnoreCase) < 0) continue;
                return "Gigabyte Control Center tourne en arrière-plan. Sur le PC de test, il interrogeait sans arrêt "
                     + "le contrôleur RGB de la carte mère par USB : après sa désinstallation, le temps noyau du "
                     + "pilote Wdf01000.sys (par lequel passe l'USB) est tombé de 51,5 ms à 6,1 ms sur 60 s au "
                     + "bureau (un seul PC mesuré). Ferme-le avant de jouer, ou désinstalle-le si tu ne t'en sers "
                     + "pas. ONYX ne le ferme pas à ta place.";
            }
            return null;
        }

        /// <summary>
        /// Souris qui saccade dans certains jeux, ou null. Défaut de Windows 11 24H2, 25H2 et 26H2,
        /// corrigé par KB5127648 (13 octobre 2026, révision 9711 des trois builds) :
        /// support.microsoft.com, « KB5127648 (OS Builds 26300.9711, 26200.9711, 26100.9711) ».
        /// </summary>
        public static string SourisSaccadee(int build, int ubr)
        {
            if (build != 26100 && build != 26200 && build != 26300) return null;
            if (ubr <= 0 || ubr >= 9711) return null;
            return "Il te manque la mise à jour Windows KB5127648 (13/10/2026). Elle corrige un défaut de Windows qui "
                 + "peut faire saccader la souris dans certains jeux. Mets Windows à jour.";
        }

        /// <summary>
        /// Pilotes NVIDIA 621.14 à 621.34 : le service d'affichage réécrit sans arrêt son journal, ou null.
        /// NVIDIA, annonce du correctif 621.35 (20/11/2026) : « Excessive writes to file nvlog.nvlgstg may
        /// occur in background [7116722] » ; repris dans le pilote certifié 621.40 (24/11/2026). Début du
        /// défaut à 621.14 et relevé de 3 Go par heure : pureinfotech.com (mesure d'un seul PC).
        /// </summary>
        public static string EcrituresNvidia(string gpu, string versionPilote)
        {
            if (gpu == null || gpu.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) < 0) return null;
            int v = VersionNvidia(versionPilote);
            if (v < 62114 || v >= 62135) return null;
            return "Ton pilote NVIDIA (" + (v / 100) + "." + (v % 100).ToString("00") + ") a un défaut reconnu par NVIDIA : il peut "
                 + "écrire sans arrêt dans un journal (nvlog.nvlgstg), même PC au repos, et user le SSD pour rien "
                 + "(environ 3 Go par heure relevés sur un PC). Installe le pilote 621.40 ou plus récent.";
        }

        /// <summary>
        /// Adrenalin 26.12.1 (16/12/2026) : vidéos qui saccadent ou bouclent sur RX 6000 et RX 7000, ou null.
        /// Signalements de joueurs repris par notebookcheck.net (19/12/2026) ; absent des problèmes connus
        /// d'AMD (note RN-RAD-WIN-26-12-1) : le texte le dit et ne conseille d'agir que si le défaut se voit.
        /// </summary>
        public static string VideoAmd(string gpu, string adrenalin)
        {
            if (gpu == null || adrenalin == null || adrenalin.Trim() != "26.12.1") return null;
            if (!System.Text.RegularExpressions.Regex.IsMatch(gpu, @"\bRX\s*[67]\d{3}",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase)) return null;
            return "Pilote AMD 26.12.1 : des joueurs en RX 6000 et RX 7000 signalent des vidéos qui saccadent ou tournent en "
                 + "boucle (navigateur, Discord, Steam). AMD ne l'a pas inscrit dans ses problèmes connus. Si tu le vois, coupe "
                 + "l'accélération matérielle dans l'application, ou reviens au pilote 26.11.2. Sinon, ne change rien.";
        }

        /// <summary>
        /// Service de saisie désactivé (Start = 4), ou null. Jusqu'à Windows 11 21H2, TabletInputService
        /// lance ctfmon.exe : sans lui, la recherche de Windows et des fenêtres de connexion ignorent le
        /// clavier (github.com/Open-Shell/Open-Shell-Menu/issues/1725). Un ancien préréglage d'ONYX le coupait.
        /// </summary>
        public static string SaisieCoupee(int build, int demarrage)
        {
            if (build >= 22621 || demarrage != 4) return null;
            return "Le service de saisie de Windows (TabletInputService) est désactivé. La recherche du menu Démarrer et "
                 + "certaines fenêtres de connexion peuvent ne plus accepter le clavier. Rétablis le réglage « Désactiver "
                 + "le service clavier tactile / manuscrit », puis redémarre le PC.";
        }

        /// <summary>Premier problème connu qui s'applique, ou null.</summary>
        public static string Constat(int build, int ubr, string gpu, string versionPilote)
        {
            if (gpu == null) return null;
            int pilote = VersionNvidia(versionPilote);
            foreach (Probleme p in Table)
            {
                if (Array.IndexOf(p.Builds, build) < 0 || ubr < p.RevisionMin) continue;
                if (gpu.IndexOf(p.Carte, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (pilote < 0 || pilote >= p.PiloteCorrige) continue;
                return p.Texte;
            }
            return null;
        }
    }
}
