using System;
using System.Collections.Generic;
using System.Text;

namespace BTOptimizer
{
    /// <summary>Ce qu'on a trouvé dans un fichier de Windows.</summary>
    internal enum LectureFichier { Absent, Illisible, SansLaValeur, AvecLaValeur }

    /// <summary>
    /// Une valeur de registre dont le nom n'apparaît dans aucun composant capable de la lire ne fait rien. Relevé le
    /// 26/12/2026 : quatre réglages d'ONYX étaient dans ce cas sur le build 26300. Plutôt qu'une liste de versions,
    /// invérifiable sans avoir chaque Windows sous la main, ONYX regarde les fichiers du PC où il tourne.
    ///
    /// Trouver le nom ne prouve pas un gain, seulement que Windows connaît la valeur. Module pur ; ValeursLuesMachine lit.
    /// </summary>
    internal static class ValeursLues
    {
        private sealed class Lecteurs
        {
            public string Valeur;
            public string[] Fichiers;   // relatifs au dossier de Windows : tous ceux qui ont pu la lire, versions anciennes comprises
        }

        private const string Noyau = @"System32\ntoskrnl.exe";
        private const string Mmcss = @"System32\drivers\mmcss.sys";

        private static readonly Dictionary<string, Lecteurs> Table = new Dictionary<string, Lecteurs>(StringComparer.Ordinal)
        {
            { "distribuer_minuteurs", new Lecteurs { Valeur = "DistributeTimers", Fichiers = new[] { Noyau } } },
            { "disable_paging_combining", new Lecteurs { Valeur = "DisablePageCombining", Fichiers = new[] { Noyau } } },
            { "timer_global", new Lecteurs { Valeur = "GlobalTimerResolutionRequests", Fichiers = new[] { Noyau } } },
            { "power_throttling", new Lecteurs { Valeur = "PowerThrottlingOff", Fichiers = new[] { Noyau } } },
            { "modern_standby_off", new Lecteurs { Valeur = "PlatformAoAcOverride", Fichiers = new[] { Noyau } } },
            { "mmcss_no_lazy", new Lecteurs { Valeur = "NoLazyMode", Fichiers = new[] { Mmcss } } },
            { "tcp_wsd_off", new Lecteurs { Valeur = "EnableWsd", Fichiers = new[] { @"System32\drivers\tcpip.sys" } } },
            { "auto_end_tasks", new Lecteurs { Valeur = "AutoEndTasks", Fichiers = new[] {
                @"System32\winsrvext.dll", @"System32\winsrv.dll", @"System32\csrsrv.dll", @"System32\user32.dll",
                @"System32\winlogon.exe", @"System32\win32kbase.sys", @"System32\win32kfull.sys" } } },
            { "mouse_hover_taskbar", new Lecteurs { Valeur = "ExtendedUIHoverTime", Fichiers = new[] {
                "explorer.exe", @"System32\Taskbar.dll", @"System32\twinui.pcshell.dll" } } },
        };

        /// <summary>Réglage suivi → valeur cherchée.</summary>
        public static IEnumerable<KeyValuePair<string, string>> Suivies
        {
            get { foreach (KeyValuePair<string, Lecteurs> p in Table) yield return new KeyValuePair<string, string>(p.Key, p.Value.Valeur); }
        }

        /// <summary>Met les lettres en minuscules, sur place : le registre ignore la casse, le code de Windows aussi.</summary>
        public static byte[] Prepare(byte[] contenu)
        {
            for (int i = 0; i < contenu.Length; i++)
                if ((uint)(contenu[i] - 'A') <= 'Z' - 'A') contenu[i] |= 0x20;
            return contenu;
        }

        /// <summary>Le nom figure-t-il dans ce fichier déjà préparé ? Un nom contenu dans un plus long compte aussi : dans le
        /// doute, le réglage reste proposé.</summary>
        public static bool Contient(byte[] prepare, string valeur)
        {
            return prepare.AsSpan().IndexOf(Encoding.Unicode.GetBytes(valeur.ToLowerInvariant())) >= 0;
        }

        /// <summary>Pourquoi ce Windows ignore le réglage, ou null. Au moins un fichier lu, tous sans la valeur, aucun illisible.</summary>
        public static string Raison(string id, Func<string, string, LectureFichier> cherche)
        {
            Lecteurs l;
            if (id == null || !Table.TryGetValue(id, out l)) return null;
            bool lu = false;
            foreach (string f in l.Fichiers)
            {
                LectureFichier r = cherche(f, l.Valeur);
                if (r == LectureFichier.AvecLaValeur || r == LectureFichier.Illisible) return null;
                if (r == LectureFichier.SansLaValeur) lu = true;
            }
            return lu ? "aucun des composants concernés n'y lit la valeur « " + l.Valeur + " »" : null;
        }
    }
}
