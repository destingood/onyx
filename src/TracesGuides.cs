using System;
using System.Collections.Generic;

namespace BTOptimizer
{
    /// <summary>
    /// Traces laissées par des guides « optimisation » : politiques qui coupent les mises à jour ou une
    /// protection, cache d'écriture coupé, version figée. PUR : la lecture est dans TracesGuidesMachine.
    /// Une valeur absente ou illisible n'accuse jamais. Sur un PC géré par une entreprise, les politiques de
    /// mise à jour sont le choix de l'administrateur : on n'y touche pas.
    /// </summary>
    internal static class TracesGuides
    {
        private static bool Vaut(object v, int attendu) { return v is int && (int)v == attendu; }

        /// <summary>NoAutoUpdate=1 coupe les mises à jour automatiques.
        /// https://learn.microsoft.com/windows/deployment/update/waas-wu-settings</summary>
        public static bool MajAutoCoupees(object noAutoUpdate, bool gere) { return !gere && Vaut(noAutoUpdate, 1); }

        /// <summary>DisableWUfBSafeguards=1 : Windows propose une version même si un défaut connu touche ce PC.
        /// https://learn.microsoft.com/windows/deployment/update/safeguard-opt-out</summary>
        public static bool MajSansFilet(object sansBlocage, bool gere) { return !gere && Vaut(sansBlocage, 1); }

        /// <summary>Windows 11 22H2 et suivants limitent la cadence des lectures de souris des applications en
        /// arrière-plan (8 ms par défaut) : Microsoft y a corrigé des saccades en jeu. Coupé ou desserré, elles reviennent.
        /// https://blogs.windows.com/windowsdeveloper/2023/05/26/delivering-delightful-performance-for-more-than-one-billion-users-worldwide/</summary>
        public static bool SourisFondSansFrein(object actif, object dureeMs, int build)
        {
            if (build < 22621) return false;
            return Vaut(actif, 0) || (dureeMs is int && (int)dureeMs > 0 && (int)dureeMs < 8);
        }

        /// <summary>Options de démarrage que Microsoft réserve au débogage et qui changent l'horloge de Windows. « Default »
        /// et « No » sont le réglage normal. bcdedit ne traduit ni les noms ni ces valeurs.
        /// https://learn.microsoft.com/en-us/windows-hardware/drivers/devtest/bcdedit--set</summary>
        public static List<string> HorlogeForcee(string sortieBcdedit)
        {
            Dictionary<string, string> valeurs = OptionsDemarrage(sortieBcdedit);
            var forcees = new List<string>();
            string v;
            foreach (string option in new[] { "useplatformclock", "useplatformtick" })
                if (valeurs.TryGetValue(option, out v) && (v == "yes" || v == "true")) forcees.Add(option);
            if (valeurs.TryGetValue("tscsyncpolicy", out v) && (v == "legacy" || v == "enhanced")) forcees.Add("tscsyncpolicy");
            return forcees;
        }

        private static Dictionary<string, string> OptionsDemarrage(string sortieBcdedit)
        {
            var valeurs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string ligne in (sortieBcdedit ?? "").Split('\n'))
            {
                string[] mots = ligne.Split(new[] { ' ', '\t', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                if (mots.Length == 2) valeurs[mots[0]] = mots[1].ToLowerInvariant();
            }
            return valeurs;
        }

        /// <summary>« nx AlwaysOff » coupe DEP pour tout Windows (réglage normal : OptIn). Riot demande que cette protection
        /// soit active pour Vanguard. https://learn.microsoft.com/en-us/windows-hardware/drivers/devtest/bcdedit--set
        /// https://support.riotgames.com/en-us/riot/client/error-van-9002</summary>
        public static bool DepCoupee(string sortieBcdedit)
        {
            string v;
            return OptionsDemarrage(sortieBcdedit).TryGetValue("nx", out v) && v == "alwaysoff";
        }

        /// <summary>Service ou pilote désactivé (Start=4). Absent : rien à dire.</summary>
        public static bool ServiceCoupe(object start) { return Vaut(start, 4); }

        /// <summary>DPC threadés actifs par défaut. À 0, ils s'exécutent comme des DPC ordinaires, que rien ne peut interrompre
        /// sauf une interruption : Microsoft les a créés pour réduire cette latence.
        /// https://learn.microsoft.com/en-us/windows-hardware/drivers/kernel/introduction-to-threaded-dpcs</summary>
        public static bool DpcThreadesCoupes(object threadDpcEnable) { return Vaut(threadDpcEnable, 0); }

        /// <summary>Réserve de la souris ou du clavier (100 par défaut). Sous 30, un testeur a vu des sauts et des clics perdus ;
        /// aucune source officielle ne donne de seuil. https://www.xbitlabs.com/blog/mousedataqueuesize</summary>
        public static bool FileEntreeTropPetite(object taille) { return taille is int && (int)taille >= 1 && (int)taille < 30; }

        public static bool UacCoupe(object enableLua) { return Vaut(enableLua, 0); }

        public static bool DefenderCoupe(object disableAntiSpyware, object disableRealtime)
        {
            return Vaut(disableAntiSpyware, 1) || Vaut(disableRealtime, 1);
        }

        /// <summary>TargetReleaseVersion retient Windows sur une version jusqu'à sa fin de prise en charge. La politique
        /// est documentée à partir de l'édition Pro.
        /// https://learn.microsoft.com/windows/client-management/mdm/policy-csp-update#targetreleaseversion</summary>
        public static string VersionFigee(object actif, string cible, string installee, string edition, bool gere)
        {
            if (gere || !Vaut(actif, 1)) return null;
            if ((edition ?? "").StartsWith("Core", StringComparison.OrdinalIgnoreCase)) return null;
            string c = (cible ?? "").Trim().ToUpperInvariant(), i = (installee ?? "").Trim().ToUpperInvariant();
            // L'ordre des caractères suffit : 1909 < 2004 < 20H2 < 24H2. Une cible plus récente ne retient rien.
            if (c.Length == 0 || i.Length == 0 || string.CompareOrdinal(c, i) > 0) return null;
            return "Une politique retient Windows en version " + c + " (TargetReleaseVersion). Windows ne propose pas la version "
                 + "suivante tant que celle-ci est prise en charge. Si c'est ton choix, ne change rien. Sinon, supprime "
                 + "TargetReleaseVersion et TargetReleaseVersionInfo dans HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate.";
        }

        public sealed class Disque
        {
            public string Nom;
            public int Bus;               // MSFT_PhysicalDisk.BusType : 17 = NVMe, 11 = SATA, 7 = USB
            public int? CacheEcriture;    // UserWriteCacheSetting ; null = jamais réglé
        }

        /// <summary>UserWriteCacheSetting=0 : le pilote disk.sys coupe le cache d'écriture à chaque démarrage.
        /// https://github.com/microsoft/Windows-driver-samples/blob/main/storage/class/disk/src/pnp.c
        /// Un disque USB est exclu : sans cache, on peut le débrancher à chaud, c'est le réglage normal.</summary>
        public static string CacheCoupe(IEnumerable<Disque> disques)
        {
            if (disques == null) return null;
            var noms = new List<string>();
            foreach (Disque d in disques)
                if (d != null && d.CacheEcriture == 0 && (d.Bus == 17 || d.Bus == 11)) noms.Add(d.Nom);
            if (noms.Count == 0) return null;
            return "Cache d'écriture coupé sur " + string.Join(", ", noms.ToArray()) + ". Les écritures (installation, mise à jour "
                 + "d'un jeu) peuvent être bien plus lentes. Pour le remettre : Gestionnaire de périphériques → Lecteurs de disque → "
                 + "ton disque → Propriétés → Stratégies → « Activer la mise en cache de l'écriture ». Garde-le coupé seulement si tu "
                 + "crains de perdre des données lors d'une coupure de courant.";
        }

        /// <summary>Étiquette du support. Un bus inconnu (RAID, espace de stockage) reste « SSD » : on ne devine pas.</summary>
        public static string TypeDisque(int media, int bus)
        {
            if (media == 3) return bus == 7 ? "disque MÉCANIQUE externe USB (HDD)" : "disque MÉCANIQUE (HDD)";
            if (media == 4) return bus == 17 ? "SSD NVMe (le plus rapide)" : bus == 11 ? "SSD SATA" : bus == 7 ? "SSD externe USB" : "SSD";
            return bus == 7 ? "disque externe/USB" : "type inconnu";
        }
    }
}
