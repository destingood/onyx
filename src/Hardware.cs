using System;
using System.Collections.Generic;
using System.Management;

namespace BTOptimizer
{
    public class HwProfile
    {
        public int DiskCount;
        public bool AllSsd;
        public bool AnyHdd;
        public string GpuVendor = "?";   // NVIDIA / AMD / Intel / ?
        public string GpuName = "-";
        public int RamGB;
        public string CpuName = "-";
        public bool CpuUnlocked;
        public int MaxHz;                // meilleure fréquence supportée parmi les écrans (500 Hz...)
        public int ScreensBelowMax;      // écrans qui tournent SOUS leur fréquence max (à corriger)
        // Signaux additionnels pour l'auto-tune intelligent
        public bool IsLaptop;
        public bool IsWin11;
        public bool HasBluetooth;
        public bool HasPrinter;
        public bool HasTouch;
        public bool HypervisorActive;    // VBS/Hyper-V en cours (coûte quelques % de CPU)
        public int RamRatedMTs;          // vitesse max des barrettes (XMP)
        public int RamRunningMTs;        // vitesse réellement configurée

        public string Summary()
        {
            string disk = DiskCount == 0 ? "disque : ?" :
                (AllSsd ? "disque : SSD" : (AnyHdd ? "disque : SSD+HDD mixte" : "disque : ?"));
            string screen = MaxHz > 0 ? "  ·  écran " + MaxHz + " Hz" : "";
            return CpuName + "  ·  " + RamGB + " Go RAM  ·  " + GpuName + "  ·  " + disk
                + "  ·  " + (IsLaptop ? "portable" : "fixe") + "  ·  " + (IsWin11 ? "Windows 11" : "Windows 10") + screen;
        }
    }

    /// <summary>Détection matérielle (disque SSD/HDD, GPU, RAM, CPU) pour l'auto-tune intelligent.</summary>
    internal static class Hardware
    {
        /// <summary>PC portable ou tablette, d'après Windows. Instantané, contrairement à Detect() : le catalogue
        /// s'en sert à chaque chargement. Illisible = PC fixe, donc rien d'écarté.</summary>
        public static readonly Lazy<bool> Portable = new Lazy<bool>(() =>
        {
            try { int role = PowerDeterminePlatformRoleEx(2); return role == 2 || role == 8; }   // Mobile, Slate
            catch { return false; }
        });

        /// <summary>Pilote NVIDIA installé. Illisible = présent, donc rien d'écarté.</summary>
        public static readonly Lazy<bool> PiloteNvidia = new Lazy<bool>(() =>
        {
            try { return Sys.MachineKeyExists(@"SYSTEM\CurrentControlSet\Services\nvlddmkm"); } catch { return true; }
        });

        [System.Runtime.InteropServices.DllImport("powrprof.dll")]
        private static extern int PowerDeterminePlatformRoleEx(uint version);

        public static HwProfile Detect()
        {
            var hw = new HwProfile();

            // Disques : SSD (MediaType=4) vs HDD (3).
            try
            {
                using (var s = new ManagementObjectSearcher(
                    @"root\Microsoft\Windows\Storage", "SELECT MediaType FROM MSFT_PhysicalDisk"))
                {
                    foreach (ManagementObject mo in s.Get())
                    {
                        object mt = mo["MediaType"];
                        if (mt == null) continue;
                        int t = Convert.ToInt32(mt);
                        hw.DiskCount++;
                        if (t == 3) hw.AnyHdd = true;
                    }
                }
                hw.AllSsd = hw.DiskCount > 0 && !hw.AnyHdd;
            }
            catch { }

            // GPU : nvidia-smi donne le vrai nom NVIDIA (évite les adaptateurs virtuels type Parsec).
            if (Sys.NvSmiPath() != null)
            {
                hw.GpuVendor = "NVIDIA";
                Sys.GpuOcInfo g = Sys.QueryGpuOc();
                if (g.Ok && !string.IsNullOrEmpty(g.Name)) hw.GpuName = g.Name;
            }
            try
            {
                string firstReal = null, firstAny = null;
                using (var s = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController"))
                {
                    foreach (ManagementObject mo in s.Get())
                    {
                        string name = Convert.ToString(mo["Name"]);
                        if (string.IsNullOrEmpty(name)) continue;
                        string low = name.ToLowerInvariant();
                        if (low.Contains("microsoft") || low.Contains("basic")) continue;
                        if (firstAny == null) firstAny = name;
                        bool real = low.Contains("nvidia") || low.Contains("geforce") || low.Contains("rtx") || low.Contains("gtx")
                                 || low.Contains("amd") || low.Contains("radeon") || low.Contains("arc") || low.Contains("iris");
                        // On ignore les écrans virtuels (Parsec, Spacedesk, Remote, Meta, DisplayLink...).
                        bool virt = low.Contains("virtual") || low.Contains("parsec") || low.Contains("spacedesk")
                                 || low.Contains("remote") || low.Contains("displaylink") || low.Contains("idd") || low.Contains("meta");
                        if (real && !virt) { firstReal = name; break; }
                    }
                }
                string pick = firstReal ?? firstAny;
                if (pick != null)
                {
                    if (hw.GpuVendor != "NVIDIA" || hw.GpuName == "-") hw.GpuName = firstReal ?? hw.GpuName;
                    if (hw.GpuName == "-") hw.GpuName = pick;
                    string low = pick.ToLowerInvariant();
                    if (hw.GpuVendor == "?")
                    {
                        if (low.Contains("nvidia") || low.Contains("geforce") || low.Contains("rtx") || low.Contains("gtx")) hw.GpuVendor = "NVIDIA";
                        else if (low.Contains("amd") || low.Contains("radeon")) hw.GpuVendor = "AMD";
                        else if (low.Contains("intel")) hw.GpuVendor = "Intel";
                    }
                }
            }
            catch { }

            // Écrans : la fréquence max supportée décide du profil « très hauts FPS ».
            try
            {
                foreach (DisplayInfo.DisplayMode d in DisplayInfo.Query())
                {
                    if (d.MaxHz > hw.MaxHz) hw.MaxHz = d.MaxHz;
                    if (d.BelowMax) hw.ScreensBelowMax++;
                }
            }
            catch { }

            // Hyperviseur actif (VBS / Hyper-V) : coûte quelques % de CPU en jeu.
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT HypervisorPresent FROM Win32_ComputerSystem"))
                    foreach (ManagementObject mo in s.Get())
                    {
                        object hv = mo["HypervisorPresent"];
                        if (hv != null && Convert.ToBoolean(hv)) hw.HypervisorActive = true;
                    }
            }
            catch { }

            Sys.RamInfo ram = Sys.QueryRam();
            hw.RamGB = (int)Math.Round(ram.TotalMB / 1024.0);
            hw.RamRatedMTs = ram.SpeedRated;
            hw.RamRunningMTs = ram.SpeedRunning;
            Sys.CpuInfo cpu = Sys.QueryCpu();
            hw.CpuName = cpu.Name;
            string cl = (cpu.Name ?? "").ToLowerInvariant();
            hw.CpuUnlocked = cl.Contains("ryzen") || cl.EndsWith("k") || cl.Contains("k ") ||
                             cl.Contains("kf") || cl.Contains("ks") || cl.Contains("x ") || cl.Contains("threadripper");

            // Windows 11 = build >= 22000 (instantané).
            try { hw.IsWin11 = Environment.OSVersion.Version.Build >= 22000; } catch { }

            // Écran tactile (instantané) : SM_MAXIMUMTOUCHES.
            try { hw.HasTouch = GetSystemMetrics(SM_MAXIMUMTOUCHES) > 0; } catch { }

            // Portable vs fixe : type de châssis (Win32_SystemEnclosure).
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT ChassisTypes FROM Win32_SystemEnclosure"))
                    foreach (ManagementObject mo in s.Get())
                    {
                        var types = mo["ChassisTypes"] as ushort[];
                        if (types == null) continue;
                        foreach (ushort t in types)
                            if (t == 8 || t == 9 || t == 10 || t == 11 || t == 12 || t == 14 || t == 30 || t == 31 || t == 32)
                                hw.IsLaptop = true;
                    }
            }
            catch { }

            // Bluetooth présent (radio/périphérique).
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT Name FROM Win32_PnPEntity WHERE PNPClass='Bluetooth'"))
                    foreach (ManagementObject mo in s.Get()) { hw.HasBluetooth = true; break; }
            }
            catch { }

            // Imprimante réelle (hors PDF/XPS/OneNote/Fax et ports virtuels).
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT Name,PortName FROM Win32_Printer"))
                    foreach (ManagementObject mo in s.Get())
                    {
                        string n = (Convert.ToString(mo["Name"]) ?? "").ToLowerInvariant();
                        string port = (Convert.ToString(mo["PortName"]) ?? "").ToLowerInvariant();
                        if (n.Contains("pdf") || n.Contains("xps") || n.Contains("onenote") || n.Contains("fax") || n.Contains("clipboard")) continue;
                        if (port.StartsWith("portprompt") || port.StartsWith("nul") || port.StartsWith("shrfax") || port.Length == 0) continue;
                        hw.HasPrinter = true; break;
                    }
            }
            catch { }

            return hw;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);
        private const int SM_MAXIMUMTOUCHES = 95;

        public const int LevelPrudent = 0, LevelBalanced = 1, LevelAggressive = 2;

        /// <summary>
        /// Réglages EXPÉRIMENTAUX / haute chaleur (C-States off) :
        /// JAMAIS inclus dans une sélection automatique — ni Auto (Prudent/Équilibré/Agressif),
        /// ni ⚡ TOUT OPTIMISER, ni preset eSport, ni packs Latence/500 FPS, ni Benchmark.
        /// L'utilisateur doit les cocher lui-même (demande explicite). Restent disponibles à la
        /// main et via « Tout cocher ».
        /// L'état minimal du processeur à 100 % (proc_min_100) en faisait partie depuis la v14.4 ;
        /// il est coché par tous les presets depuis la 16.01 (décision du 24/11/2026), sur secteur
        /// seulement, et reste écarté du mode Auto sur portable.
        /// </summary>
        public static readonly string[] NeverAuto = { "cpu_idle_disable" };

        // Extras sûrs et réversibles ajoutés au niveau Agressif (le matériel filtre ensuite).
        private static readonly string[] AggroExtras =
        {
            "disk_timeout_off",
            "ssdp_off", "wcncsvc_off", "dot3svc_off", "wfds_off", "diag_collector_off", "ajrouter_off",
            "fax_off", "wallet_service_off", "wisvc_off", "wmp_network_off", "dmwappush_off", "retail_demo_off",
            "semgr_off", "ndu_off", "geo_service_off", "phone_service_off", "smartcard_off",
            "first_logon_anim_off", "auto_end_tasks",
            "wait_kill_service", "recent_docs_off", "online_speech_off", "inking_personalization_off",
            "lang_list_access_off", "voice_activation_off", "clipboard_cloud_off",
            "settings_sync_off", "search_history_off", "find_my_device_off", "spooler_off", "printnotify_off",
            "sensor_service_off", "displayenhancement_off", "crash_dump_minimal",
            "llmnr_off", "smb_throttle_off", "numlock_boot"
        };

        /// <summary>Overload compat (niveau Équilibré).</summary>
        public static HashSet<string> AutoTuneIds(List<Tweak> all, HwProfile hw)
        {
            return AutoTuneIds(all, hw, LevelBalanced);
        }

        /// <summary>
        /// Sélection auto adaptée au matériel ET au niveau souhaité :
        /// 0 Prudent (recommandé, sans redémarrage), 1 Équilibré (latence/perf sûr),
        /// 2 Agressif (max sûr, réversible). Sécurité et MSI stockage jamais inclus.
        /// </summary>
        public static HashSet<string> AutoTuneIds(List<Tweak> all, HwProfile hw, int level)
        {
            var have = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Tweak t in all) if (t.HorsPortee == null) have.Add(t.Id);   // ni absent, ni ignoré par ce Windows

            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // Base selon le niveau
            foreach (Tweak t in all)
            {
                if (level == LevelPrudent) { if (t.Recommended && !t.Reboot) ids.Add(t.Id); }
                else if (t.Esport || t.Recommended) ids.Add(t.Id);
            }

            // Niveau Agressif : ajoute les extras sûrs (le matériel filtre juste après).
            if (level >= LevelAggressive)
                foreach (string id in AggroExtras) ids.Add(id);

            // --- Disque ---
            if (!hw.AllSsd) ids.Remove("disk_timeout_off");

            // --- RAM (combinaison de pages = redémarrage : pas au niveau Prudent) ---
            if (hw.RamGB >= 16 && level >= LevelBalanced)
                ids.Add("disable_paging_combining");
            else ids.Remove("disable_paging_combining");

            // --- GPU ---
            bool nvidia = hw.GpuVendor != null && hw.GpuVendor.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0;
            if (nvidia && level >= LevelBalanced) ids.Add("nvidia_telemetry_off");
            else ids.Remove("nvidia_telemetry_off");

            // --- Réseau : MSI carte réseau (redémarrage : pas au niveau Prudent) ---
            if (level >= LevelBalanced) ids.Add("msi_network"); else ids.Remove("msi_network");

            // --- Portable : préserver batterie/chaleur (gagne sur les extras Agressif) ---
            if (hw.IsLaptop)
            {
                ids.Remove("proc_min_100");
                ids.Remove("cpu_perf_boost_aggressive");
                ids.Remove("cpu_idle_disable");
            }
            else if (!hw.HasTouch && level >= LevelBalanced)
            {
                ids.Add("sensor_service_off");
                ids.Add("displayenhancement_off");
            }

            // --- Batterie et carte graphique : même règle que Recommandé et eSport ---
            foreach (string id in GardeMateriel.HorsPrereglages(hw.IsLaptop, nvidia)) ids.Remove(id);

            // --- Version de Windows --- : ce que ce Windows ignore est retiré à la fin (PorteeWindows, via have).
            if (level >= LevelBalanced) { ids.Add("widgets_off"); ids.Add("chat_taskbar_off"); ids.Add("copilot_off"); }

            // --- Bluetooth, imprimante, écran tactile : ne pas couper ce dont le PC se sert ---
            if (level >= LevelBalanced) { ids.Add("spooler_off"); ids.Add("printnotify_off"); }
            foreach (string id in GardeMateriel.AEcarter(hw.HasBluetooth, hw.HasPrinter, hw.HasTouch)) ids.Remove(id);

            // --- Jamais en auto (sécurité / avancé), quel que soit le niveau : appliqué EN DERNIER ---
            ids.Remove("spectre_off");
            ids.Remove("vbs_off");
            ids.Remove("wsearch_off");
            ids.Remove("msi_storage");

            // EXPÉRIMENTAL / haute chaleur : JAMAIS en auto, quel que soit le niveau ou l'écran.
            // Filet de sécurité final — même si une branche ci-dessus les avait ajoutés.
            foreach (string id in NeverAuto) ids.Remove(id);
            // Les mesures publiées n'y voient aucun gain, ou un risque (voir AvisReglages).
            foreach (string id in AvisReglages.HorsAuto) ids.Remove(id);

            ids.RemoveWhere(id => !have.Contains(id));
            return ids;
        }

        /// <summary>
        /// Réglages écartés du bouton « ⚡ TOUT OPTIMISER » : causes prouvées de crashs
        /// (HAGS → « dispositif de rendu perdu ») ou de boutiques en jeu cassées
        /// (applis UWP de fond, tunnels IPv6). Ils restent cochables à la main.
        /// </summary>
        public static readonly string[] OneClickExcluded = { "hags", "bg_apps", "ipv6_tunnels_off" };

        /// <summary>Sélection du bouton « ⚡ TOUT OPTIMISER » : l'auto-tune du niveau donné,
        /// moins les réglages à risque de compatibilité jeux/boutiques.</summary>
        public static HashSet<string> OneClickIds(List<Tweak> all, HwProfile hw, int level)
        {
            HashSet<string> ids = AutoTuneIds(all, hw, level);
            foreach (string id in OneClickExcluded) ids.Remove(id);
            return ids;
        }

        /// <summary>Jamais pris par un préréglage : confort et fonctions retirées (IA, navigateurs, Explorateur),
        /// sans effet attendu sur un benchmark ; puis ce qui casse une fonction que le PC ne montre pas
        /// (Game Pass, Wi-Fi, recherche, démarrage) et le turbo agressif. Lucas décide s'ils y entrent.</summary>
        public static readonly string[] AuChoix =
        {
            "notepad_ai_off", "paint_ai_off", "click_to_do_off", "chrome_ia_off", "edge_allege", "brave_allege",
            "device_apps_off", "logon_blur_off", "verbose_status", "bsod_details", "alttab_fenetres",
            "explorer_type_dossier", "explorer_sans_accueil", "taskbar_dernier_clic", "task_view_button_off",
            "xbox_services_off", "rmsvc_off", "wsearch_off", "msi_storage",
            "cpu_boost_aggressive", "cpu_perf_boost_aggressive",
            // Réservés à une IPv4 partagée : la réparation réseau les pose quand elle reconnaît ce lien.
            "ipv6_restore", "teredo_client",
            // Mises à jour retardées : aucun gain en jeu, et le PC reste moins à jour.
            "store_auto_update_off", "wu_reboot_off", "driver_search_off",
            // Alerte ou fonction retirée, sans gain.
            "low_disk_warning_off", "no_lock_screen", "clipboard_history_off",
            // Alimentation : aucune mesure en jeu publiée, et le mode peut défaire proc_min_100 sur AMD.
            "power_mode_max", "nvme_veille_off", "sata_veille_off",
        };

        /// <summary>Preset Benchmark : tout SAUF les réglages au choix, ceux que les avis publiés déconseillent, ceux qui réduisent la sécurité et
        /// les réglages expérimentaux/haute chaleur (jamais appliqués automatiquement).</summary>
        public static HashSet<string> BenchmarkIds(List<Tweak> all, HwProfile hw)
        {
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Tweak t in all) if (t.HorsPortee == null) ids.Add(t.Id);
            ids.Remove("spectre_off");
            ids.Remove("vbs_off");
            foreach (string id in NeverAuto) ids.Remove(id);
            foreach (string id in AuChoix) ids.Remove(id);
            foreach (string id in AvisReglages.HorsAuto) ids.Remove(id);
            foreach (string id in GardeMateriel.AEcarter(hw.HasBluetooth, hw.HasPrinter, hw.HasTouch)) ids.Remove(id);
            // Ryzen X3D à deux CCD : Performances ultimes déferait le plan Équilibré, et couper la
            // Game Bar empêche le pilote AMD de reconnaître les jeux.
            if (ids.Contains("x3d_plan_equilibre")) foreach (string id in ConstatsMateriel.ConflitsX3D) ids.Remove(id);
            return ids;
        }
    }
}
