using System;
using System.Collections.Generic;
using System.IO;
using System.Management;
using Microsoft.Win32;

namespace BTOptimizer
{
    /// <summary>
    /// Boutiques &amp; contenu en jeu qui chargent à l'infini (Steam, Game Pass, boutiques
    /// intégrées) : diagnostic des causes connues côté Windows et réparations ciblées,
    /// idempotentes et sans danger. Chaque point est indépendant et journalisé.
    /// </summary>
    internal static class ShopFix
    {
        /// <summary>Un point de contrôle : état détecté + réparation associée.</summary>
        internal class Item
        {
            public string Id;
            public string Name;                        // libellé court (liste)
            public string Status;                      // état constaté à l'analyse
            public bool Problem;                       // ⚠ cause probable détectée
            public bool DefaultCheck;                  // pré-coché dans la liste
            public bool NeedReboot;                    // la réparation demande un redémarrage
            public bool ClosesSteam;                   // la réparation ferme Steam (à confirmer)
            public bool SecuritySensitive;             // retire une protection choisie (jamais pré-coché)
            public Action<Action<string, int>> Repair; // action de réparation (log niveau 0..3)
        }

        // Résolveurs DNS filtrants connus (anti-pub / anti-malware / familial) : un domaine
        // de boutique ou de CDN bloqué par le résolveur = page qui tourne à l'infini.
        private static readonly string[] FilteringDns =
        {
            "94.140.14.14", "94.140.15.15",            // AdGuard anti-pub
            "94.140.14.15", "94.140.15.16",            // AdGuard famille
            "1.1.1.2", "1.0.0.2", "1.1.1.3", "1.0.0.3",// Cloudflare anti-malware / famille
            "9.9.9.9", "149.112.112.112", "9.9.9.11"   // Quad9 (liste de blocage)
        };

        // Services nécessaires aux boutiques / licences / téléchargements du Microsoft Store
        // et de Windows (un seul désactivé peut suffire à bloquer une boutique en jeu).
        private static readonly string[][] StoreServices =
        {
            // nom, type de démarrage Windows par défaut
            new[] { "ClipSVC",        "demand" },       // licences des applis/jeux du Store
            new[] { "LicenseManager", "demand" },       // gestion des licences Windows
            new[] { "wlidsvc",        "demand" },       // connexion compte Microsoft
            new[] { "TokenBroker",    "demand" },       // jetons d'authentification web
            new[] { "InstallService", "demand" },       // installation des applis du Store
            new[] { "AppXSvc",        "demand" },       // déploiement des paquets AppX
            new[] { "BITS",           "demand" },       // transferts en arrière-plan
            new[] { "wuauserv",       "demand" },       // Windows Update (dépendance Store)
            new[] { "DoSvc",          "delayed-auto" }  // Optimisation de livraison (téléchargements Store/Game Pass)
        };

        private static readonly string[] XboxServices =
        {
            "XblAuthManager", "XblGameSave", "XboxNetApiSvc", "XboxGipSvc"
        };

        // Domaines de boutiques/lanceurs (suffixes exacts) : une entrée hosts qui les envoie
        // vers 0.0.0.0 / 127.0.0.1 (reste d'un guide « anti-pub ») bloque boutique/connexion.
        // Volontairement restreint aux domaines de JEU — on ne touche pas aux blocages
        // télémétrie/pub génériques (microsoft.com, akamai...) qui peuvent être voulus.
        private static readonly string[] StoreDomainSuffixes =
        {
            "steampowered.com", "steamstatic.com", "steamcommunity.com", "steamcontent.com",
            "steamusercontent.com", "steamserver.net",
            "epicgames.com", "unrealengine.com",
            "xboxlive.com", "xbox.com", "xboxservices.com",
            "riotgames.com", "rockstargames.com",
            "ea.com", "origin.com", "battle.net", "blizzard.com",
            "ubisoft.com", "ubi.com", "playstation.net", "playstation.com", "nintendo.net"
        };

        // ------------------------------------------------------------------
        //  Analyse
        // ------------------------------------------------------------------
        public static List<Item> Analyze()
        {
            int drvErrors = NvlddmkmErrors7d(); // partagé par les points GPU (une seule lecture du journal)
            var items = new List<Item>();
            items.Add(CheckGpuOc(drvErrors));
            items.Add(CheckHags(drvErrors));
            items.Add(CheckDnsFilter());
            items.Add(CheckHosts());
            items.Add(CheckStoreServices());
            items.Add(CheckXboxServices());
            items.Add(CheckBackgroundApps());
            items.Add(CheckDeliveryPolicy());
            items.Add(CheckStorePolicy());
            items.Add(CheckIpv6());
            items.Add(CheckBbr2());
            items.Add(CheckProxy());
            items.Add(CheckFirewallBlocks());
            items.Add(CheckTime());
            items.Add(CheckSteamCache());
            items.Add(FlushDnsItem());
            return items;
        }

        // --- 0. Overclock GPU / erreurs pilote NVIDIA ------------------------
        // Un OC GPU instable (power limit monté, anciens verrous de fréquence) fait
        // crasher les jeux ET les vues web accélérées GPU (boutique Steam/overlay :
        // « chargement infini »). On détecte l'OC posé par l'outil + les erreurs
        // récentes du pilote (nvlddmkm) et on remet tout aux valeurs constructeur.
        private static List<string> GpuOcConfigFiles()
        {
            var files = new List<string>();
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            files.Add(Sys.GpuOcConfigPath);                                        // à côté de l'exe
            try { files.Add(Path.GetFullPath(Path.Combine(baseDir, @"..\bt-gpuoc.txt"))); } catch { } // résidu ancienne installation
            return files;
        }

        /// <summary>Erreurs du pilote NVIDIA (nvlddmkm) dans le journal Système sur 7 jours ; -1 si illisible.</summary>
        private static int NvlddmkmErrors7d()
        {
            NativeResult r = Sys.Run(Sys.Sys32("wevtutil.exe"),
                "qe System \"/q:*[System[Provider[@Name='nvlddmkm'] and TimeCreated[timediff(@SystemTime) <= 604800000]]]\" /c:25 /rd:true /f:xml");
            if (r.ExitCode != 0) return -1;
            int n = 0, i = 0;
            while ((i = r.Output.IndexOf("<Event ", i, StringComparison.Ordinal)) >= 0) { n++; i += 7; }
            return n;
        }

        private static Item CheckGpuOc(int drvErrors)
        {
            Sys.GpuOcInfo gpu = Sys.QueryGpuOc();
            bool plRaised = gpu.Ok && gpu.PowerDefault > 0 && gpu.PowerCur > gpu.PowerDefault + 1;

            bool ocFile = false, oldLocks = false;
            foreach (string f in GpuOcConfigFiles())
            {
                try
                {
                    if (!File.Exists(f)) continue;
                    ocFile = true;
                    foreach (string line in File.ReadAllLines(f))
                        if (line.TrimStart().StartsWith("lgc", StringComparison.OrdinalIgnoreCase)) oldLocks = true;
                }
                catch { }
            }

            bool ocTask = Sys.OcGuardExists();
            bool plTask = Sys.Run(Sys.Sys32("schtasks.exe"), "/query /tn GPU-PowerLimit-400W").ExitCode == 0;

            bool ocDetected = plRaised || ocFile || ocTask || plTask;
            var parts = new List<string>();
            if (plRaised) parts.Add("power limit " + (int)gpu.PowerCur + " W (défaut " + (int)gpu.PowerDefault + " W)");
            if (ocFile) parts.Add(oldLocks ? "fichier OC avec ANCIENS VERROUS de fréquence" : "fichier OC");
            if (ocTask) parts.Add("tâche BTOptimizerOC");
            if (plTask) parts.Add("tâche GPU-PowerLimit-400W");
            if (drvErrors > 0) parts.Add(drvErrors + " erreur(s) pilote NVIDIA sur 7 jours");

            string status;
            if (ocDetected)
                status = string.Join(" + ", parts.ToArray())
                       + " — réparer remet fréquences et power limit constructeur et retire la ré-application au démarrage";
            else if (drvErrors > 0)
                status = drvErrors + " erreur(s) pilote NVIDIA (7 j) sans OC de l'outil — vois le point HAGS ci-dessous ; "
                       + "sinon pilote propre, RAM/XMP, et profil NVIDIA « perf max » (panneau 🎯 500 FPS) à retirer";
            else
                status = "aucun overclock appliqué par l'outil, aucune erreur pilote récente";

            return new Item
            {
                Id = "gpu_oc",
                Name = "Overclock GPU / erreurs pilote NVIDIA (crashs de jeux)",
                Problem = ocDetected,
                // Pré-coché seulement si l'instabilité est PROUVÉE (erreurs pilote récentes) :
                // un power limit monté volontairement sans crash reste le choix du joueur.
                DefaultCheck = ocDetected && drvErrors > 0,
                Status = status,
                Repair = delegate(Action<string, int> log)
                {
                    Sys.ResetGpuLocks(log); // -rgc + power limit constructeur (nvidia-smi officiel)
                    foreach (string f in GpuOcConfigFiles())
                    {
                        try
                        {
                            if (!File.Exists(f)) continue;
                            if (!File.Exists(f + ".destingood.bak")) File.Copy(f, f + ".destingood.bak"); // garde l'original
                            File.Delete(f);
                            log("Fichier OC retiré : " + f + " (sauvegarde .destingood.bak).", 1);
                        }
                        catch (Exception ex) { log("Fichier OC « " + f + " » : " + ex.Message, 2); }
                    }
                    if (Sys.OcGuardExists()) Sys.SetOcGuard(false, null, log);
                    if (Sys.Run(Sys.Sys32("schtasks.exe"), "/delete /f /tn GPU-PowerLimit-400W").ExitCode == 0)
                        log("Tâche GPU-PowerLimit-400W supprimée (power limit constructeur au prochain démarrage).", 1);
                    log("GPU remis aux valeurs constructeur. Si les jeux crashent encore : pilote NVIDIA propre, "
                        + "RAM/XMP, et retirer le profil NVIDIA « perf max » (panneau 🎯 500 FPS).", 0);
                }
            };
        }

        // --- 0 bis. HAGS (planification GPU matérielle) -----------------------
        // HAGS (HwSchMode=2, activé par le tweak « hags » des presets eSport) est la
        // cause classique du message « Votre dispositif de rendu a été perdu »
        // (Overwatch & co) : quand le journal montre des erreurs pilote récentes,
        // on propose de le désactiver explicitement (HwSchMode=1, redémarrage).
        private static Item CheckHags(int drvErrors)
        {
            bool hagsOn = Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode"), 2);
            bool bad = hagsOn && drvErrors > 0;

            string status;
            if (bad)
                status = "activé + " + drvErrors + " erreur(s) pilote NVIDIA (7 j) — cause classique du "
                       + "« dispositif de rendu perdu » (Overwatch…) ; réparer le désactive (redémarrage)";
            else if (hagsOn)
                status = "activé, aucune erreur pilote récente — rien à faire";
            else
                status = "désactivé";

            return new Item
            {
                Id = "hags_crash",
                Name = "HAGS (planification GPU matérielle) — « dispositif de rendu perdu »",
                Problem = bad, DefaultCheck = bad, NeedReboot = true,
                Status = status,
                Repair = delegate(Action<string, int> log)
                {
                    Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", 1, RegistryValueKind.DWord);
                    log("HAGS désactivé (HwSchMode=1). Redémarrage nécessaire — la case « Activer la planification "
                        + "GPU (HAGS) » de la fenêtre principale repassera à « non actif ».", 2);
                }
            };
        }

        // --- 1. DNS filtrant -------------------------------------------------
        private static Item CheckDnsFilter()
        {
            var found = new List<string>();
            foreach (string s in CurrentDnsServers())
                if (Array.IndexOf(FilteringDns, s) >= 0 && !found.Contains(s)) found.Add(s);

            bool bad = found.Count > 0;
            return new Item
            {
                Id = "dns_filter",
                Name = "DNS filtrant (anti-pub / anti-malware)",
                // Jamais pré-coché : ce résolveur a pu être choisi exprès (contrôle
                // parental, anti-malware) — retirer cette protection reste TON choix.
                Problem = bad, DefaultCheck = false, SecuritySensitive = bad,
                Status = bad
                    ? "détecté : " + string.Join(", ", found.ToArray()) + " — peut bloquer boutiques/CDN ; coche pour revenir en automatique (retire ce filtre)"
                    : "aucun résolveur filtrant détecté",
                Repair = delegate(Action<string, int> log)
                {
                    Sys.SetDns(null, log); // retour automatique (DHCP) + cache vidé
                }
            };
        }

        // --- 2. Fichier hosts ------------------------------------------------
        private static string HostsPath()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),
                @"drivers\etc\hosts");
        }

        private static bool IsBlockingHostsLine(string line)
        {
            string t = line.Trim();
            if (t.Length == 0 || t.StartsWith("#")) return false;
            int hash = t.IndexOf('#');                       // commentaire en fin de ligne
            if (hash >= 0) t = t.Substring(0, hash).Trim();

            string[] fields = t.ToLowerInvariant().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length < 2) return false;
            string ip = fields[0];
            if (ip != "0.0.0.0" && ip != "127.0.0.1" && ip != "::" && ip != "::1") return false;

            // Correspondance par frontière de domaine (jamais de sous-chaîne brute) :
            // « store.steampowered.com » oui, « korea.com » non pour « ea.com ».
            for (int i = 1; i < fields.Length; i++)
            {
                string host = fields[i];
                if (host == "localhost" || host == "localhost.localdomain") continue;
                foreach (string suffix in StoreDomainSuffixes)
                    if (host == suffix || host.EndsWith("." + suffix, StringComparison.Ordinal))
                        return true;
            }
            return false;
        }

        private static Item CheckHosts()
        {
            int count = 0; string sample = null;
            try
            {
                foreach (string line in File.ReadAllLines(HostsPath()))
                    if (IsBlockingHostsLine(line)) { count++; if (sample == null) sample = line.Trim(); }
            }
            catch { }

            bool bad = count > 0;
            return new Item
            {
                Id = "hosts",
                Name = "Fichier hosts : domaines de boutiques bloqués",
                Problem = bad, DefaultCheck = bad,
                Status = bad
                    ? count + " ligne(s) bloquante(s), ex. « " + sample + " »"
                    : "aucun blocage de boutique dans hosts",
                Repair = delegate(Action<string, int> log)
                {
                    string path = HostsPath();
                    string[] lines;
                    try { lines = File.ReadAllLines(path); }
                    catch (Exception ex) { log("hosts illisible : " + ex.Message, 3); return; }

                    // Ne pas écraser un backup existant : le 1er = le vrai hosts d'origine (avant ONYX).
                    try { if (!File.Exists(path + ".destingood.bak")) File.Copy(path, path + ".destingood.bak"); }
                    catch (Exception ex) { log("Sauvegarde hosts impossible : " + ex.Message, 3); return; }

                    int fixedCount = 0;
                    for (int i = 0; i < lines.Length; i++)
                        if (IsBlockingHostsLine(lines[i]))
                        {
                            if (fixedCount < 10) log("hosts neutralisé : " + lines[i].Trim(), 0);
                            lines[i] = "# [ONYX boutiques] " + lines[i];
                            fixedCount++;
                        }
                    if (fixedCount > 10) log("hosts : ... et " + (fixedCount - 10) + " autre(s) ligne(s).", 0);
                    if (fixedCount == 0) { log("hosts : rien à corriger.", 0); return; }
                    try
                    {
                        File.WriteAllLines(path, lines);
                        Sys.FlushDns();
                        log("hosts : " + fixedCount + " ligne(s) neutralisée(s) (sauvegarde hosts.destingood.bak), cache DNS vidé.", 1);
                    }
                    catch (Exception ex) { log("Écriture hosts impossible : " + ex.Message, 3); }
                }
            };
        }

        // --- 3. Services boutique / licences --------------------------------
        private static Item CheckStoreServices()
        {
            var off = new List<string>();
            foreach (string[] svc in StoreServices)
                if (Sys.GetServiceStart(svc[0]) == 4) off.Add(svc[0]);

            bool bad = off.Count > 0;
            return new Item
            {
                Id = "svc_store",
                Name = "Services Boutique / licences désactivés",
                Problem = bad, DefaultCheck = bad,
                Status = bad
                    ? "désactivé(s) : " + string.Join(", ", off.ToArray())
                    : "tous en démarrage normal",
                Repair = delegate(Action<string, int> log)
                {
                    int n = 0;
                    foreach (string[] svc in StoreServices)
                    {
                        if (Sys.GetServiceStart(svc[0]) != 4) continue;
                        try { Sys.ConfigureService(svc[0], svc[1], false, false); n++; log("Service " + svc[0] + " rétabli (" + svc[1] + ").", 1); }
                        catch (Exception ex) { log("Service " + svc[0] + " : " + ex.Message, 2); }
                    }
                    if (n == 0) log("Services Boutique : rien à rétablir.", 0);
                }
            };
        }

        // --- 4. Services Xbox (Game Pass / Microsoft Store) ------------------
        private static Item CheckXboxServices()
        {
            var off = new List<string>();
            foreach (string svc in XboxServices)
                if (Sys.GetServiceStart(svc) == 4) off.Add(svc);

            bool bad = off.Count > 0;
            return new Item
            {
                Id = "svc_xbox",
                Name = "Services Xbox désactivés (connexion des jeux Store/Game Pass)",
                Problem = bad, DefaultCheck = bad,
                Status = bad
                    ? "désactivé(s) : " + string.Join(", ", off.ToArray())
                    : "tous en démarrage normal",
                Repair = delegate(Action<string, int> log)
                {
                    int n = 0;
                    foreach (string svc in XboxServices)
                    {
                        if (Sys.GetServiceStart(svc) != 4) continue;
                        try { Sys.ConfigureService(svc, "demand", false, false); n++; log("Service " + svc + " rétabli (manuel).", 1); }
                        catch (Exception ex) { log("Service " + svc + " : " + ex.Message, 2); }
                    }
                    if (n == 0) log("Services Xbox : rien à rétablir.", 0);
                }
            };
        }

        // --- 5. Applications UWP en arrière-plan -----------------------------
        private const string StrategieFond = @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy";

        private static Item CheckBackgroundApps()
        {
            bool utilisateur = Sys.IntEquals(Sys.GetUser(
                @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled"), 1);
            // La stratégie machine a le même effet et l'emporte sur l'interrupteur : la réparer aussi,
            // sinon ONYX annonçait « autorisées » alors qu'elles étaient coupées.
            bool strategie = Sys.IntEquals(Sys.GetMachine(StrategieFond, "LetAppsRunInBackground"), 2);
            bool bad = utilisateur || strategie;
            return new Item
            {
                Id = "bg_apps",
                Name = "Applications en arrière-plan (UWP) coupées",
                Problem = bad, DefaultCheck = bad,
                Status = bad
                    ? (strategie ? "coupées par une stratégie Windows" : "coupées globalement") + " — les jeux Store/Game Pass peuvent mal se connecter"
                    : "autorisées (réglage Windows par défaut)",
                Repair = delegate(Action<string, int> log)
                {
                    if (utilisateur) Sys.DelUser(@"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled");
                    if (strategie)
                    {
                        Sys.DelMachine(StrategieFond, "LetAppsRunInBackground");
                        Sys.DelUser(@"Software\Microsoft\Windows\CurrentVersion\Search", "BackgroundAppGlobalToggle");
                    }
                    log("Applications en arrière-plan (UWP) réautorisées.", 1);
                }
            };
        }

        // --- 6. Politique Optimisation de livraison --------------------------
        private static Item CheckDeliveryPolicy()
        {
            object v = Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode");
            bool bad = (v is int);
            return new Item
            {
                Id = "do_policy",
                Name = "Téléchargements Store/Game Pass bridés (politique DODownloadMode)",
                Problem = bad, DefaultCheck = bad,
                Status = bad
                    ? "politique forcée (DODownloadMode=" + v + ") — installations/boutique Store parfois bloquées"
                    : "aucune politique forcée",
                Repair = delegate(Action<string, int> log)
                {
                    Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode");
                    log("Politique DODownloadMode retirée (comportement Windows par défaut).", 1);
                }
            };
        }

        // --- 7. Politique Microsoft Store ------------------------------------
        private static Item CheckStorePolicy()
        {
            object v = Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\WindowsStore", "AutoDownload");
            bool bad = (v is int);
            return new Item
            {
                Id = "store_policy",
                Name = "Mises à jour du Microsoft Store bloquées (politique AutoDownload)",
                Problem = bad, DefaultCheck = bad,
                Status = bad
                    ? "politique forcée (AutoDownload=" + v + ") — jeux Store jamais mis à jour = contenu en jeu qui refuse de charger"
                    : "aucune politique forcée",
                Repair = delegate(Action<string, int> log)
                {
                    Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\WindowsStore", "AutoDownload");
                    log("Politique AutoDownload du Store retirée.", 1);
                }
            };
        }

        // --- 8. IPv6 bridé ----------------------------------------------------
        private static Item CheckIpv6()
        {
            object v = Sys.GetMachine(@"SYSTEM\CurrentControlSet\Services\Tcpip6\Parameters", "DisabledComponents");
            int val = (v is int) ? (int)v : 0;
            bool bad = val != 0;
            string detail = (val & 0x20) != 0 || (val & 0x10) != 0 || val == 0xFF
                ? "IPv6 largement désactivé (0x" + val.ToString("X") + ")"
                : "tunnels IPv6 coupés (0x" + val.ToString("X") + ")";
            return new Item
            {
                Id = "ipv6",
                Name = "IPv6 bridé (DisabledComponents)",
                Problem = bad, DefaultCheck = bad, NeedReboot = true,
                Status = bad
                    ? detail + " — certains jeux/boutiques en dépendent"
                    : "réglage Windows par défaut",
                Repair = delegate(Action<string, int> log)
                {
                    Sys.DelMachine(@"SYSTEM\CurrentControlSet\Services\Tcpip6\Parameters", "DisabledComponents");
                    log("IPv6 : valeur DisabledComponents retirée (défaut Windows). Redémarrage nécessaire.", 2);
                }
            };
        }

        // --- 8 bis. BBR2 ------------------------------------------------------
        // Les lanceurs parlent à leur propre service en boucle locale, que BBR2 peut bloquer sous Windows 11
        // (forums Blizzard et Steam, 2026). CUBIC est l'algorithme par défaut de Windows.
        private static Item CheckBbr2()
        {
            bool bad = Sys.CongestionProviderIs("bbr2") == true;
            return new Item
            {
                Id = "bbr2",
                Name = "Algorithme TCP BBR2 actif",
                Problem = bad, DefaultCheck = bad,
                Status = bad
                    ? "BBR2 peut bloquer Steam (aucune fenêtre) et Battle.net (« agent endormi ») sous Windows 11"
                    : "pas de BBR2",
                Repair = delegate(Action<string, int> log)
                {
                    Sys.RunThrow(Sys.Sys32("netsh.exe"), "interface tcp set supplemental template=internet congestionprovider=cubic", "Retour à CUBIC");
                    log("TCP : CUBIC remis, l'algorithme par défaut de Windows. Relance Steam ou Battle.net.", 1);
                }
            };
        }

        // --- 9. Proxy système -------------------------------------------------
        private static Item CheckProxy()
        {
            object en = Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings", "ProxyEnable");
            object pac = Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings", "AutoConfigURL");
            bool bad = Sys.IntEquals(en, 1) || (pac is string && ((string)pac).Length > 0);
            return new Item
            {
                Id = "proxy",
                Name = "Proxy système actif (reste d'un VPN/outil)",
                Problem = bad, DefaultCheck = bad,
                Status = bad
                    ? "proxy ou script PAC configuré — les boutiques passent par un intermédiaire peut-être mort"
                    : "accès direct (aucun proxy)",
                Repair = delegate(Action<string, int> log)
                {
                    Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings", "ProxyEnable", 0, RegistryValueKind.DWord);
                    Sys.DelUser(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings", "AutoConfigURL");
                    Sys.Run(Sys.Sys32("netsh.exe"), "winhttp reset proxy");
                    log("Proxy système désactivé (WinINET + WinHTTP remis en accès direct).", 1);
                }
            };
        }

        // --- 9bis. Mur pare-feu sortant posé par un durcisseur tiers ----------
        // SysHardener & co posent des dizaines de règles « Bloquer » en sortie,
        // programme par programme : le jeu tourne, mais ses processus web
        // (boutique intégrée, launcher, overlay) sont muets → « boutique en
        // cours de mise à jour » / monnaies en « Connexion... » dans TOUS les
        // jeux. On détecte les gros groupes de blocage (jamais les règles
        // système « @... ») et on propose de les DÉSACTIVER — rien n'est
        // supprimé, tout est réactivable à l'identique.
        private const string FwRulesKey =
            @"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\FirewallRules";
        private const int FwWallMin = 5;   // en dessous : règles isolées, pas un « mur »

        private static string FwFieldOf(string rule, string field)
        {
            int i = rule.IndexOf("|" + field + "=", StringComparison.OrdinalIgnoreCase);
            if (i < 0) return null;
            i += field.Length + 2;
            int j = rule.IndexOf('|', i);
            return j > i ? rule.Substring(i, j - i) : rule.Substring(i);
        }

        /// <summary>Groupes de règles sortantes « Bloquer » ACTIVES (hors groupes système « @... »).</summary>
        private static Dictionary<string, int> OutboundBlockGroups()
        {
            var groups = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(FwRulesKey))
                {
                    if (k == null) return groups;
                    foreach (string name in k.GetValueNames())
                    {
                        string rule = k.GetValue(name) as string;
                        if (rule == null) continue;
                        if (rule.IndexOf("|Action=Block|", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        if (rule.IndexOf("|Dir=Out|", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        if (rule.IndexOf("|Active=TRUE|", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        string group = FwFieldOf(rule, "EmbedCtxt");
                        if (string.IsNullOrEmpty(group) || group.StartsWith("@")) continue; // règles système
                        int n;
                        groups.TryGetValue(group, out n);
                        groups[group] = n + 1;
                    }
                }
            }
            catch { }
            return groups;
        }

        private static Item CheckFirewallBlocks()
        {
            Dictionary<string, int> groups = OutboundBlockGroups();
            var walls = new List<string>();
            int total = 0;
            foreach (KeyValuePair<string, int> g in groups)
                if (g.Value >= FwWallMin)
                {
                    walls.Add("« " + g.Key + " » (" + g.Value + " règles)");
                    total += g.Value;
                }

            bool bad = total > 0;
            return new Item
            {
                Id = "fw_blocks",
                Name = "Pare-feu : mur de blocage sortant tiers (SysHardener…)",
                // Jamais pré-coché : ce durcissement a pu être installé exprès —
                // le désactiver reste TON choix (Windows Defender reste actif).
                Problem = bad, DefaultCheck = false, SecuritySensitive = bad,
                Status = bad
                    ? total + " règle(s) « Bloquer » en sortie : " + string.Join(" · ", walls.ToArray())
                      + " — le jeu tourne mais ses processus web (boutique/launcher) sont coupés ; "
                      + "coche pour DÉSACTIVER ces groupes (rien n'est supprimé, réactivable)"
                    : "aucun mur de blocage sortant tiers détecté",
                Repair = delegate(Action<string, int> log)
                {
                    int done = 0;
                    foreach (KeyValuePair<string, int> g in OutboundBlockGroups())
                    {
                        if (g.Value < FwWallMin) continue;
                        NativeResult r = Sys.Run(Sys.Sys32("netsh.exe"),
                            "advfirewall firewall set rule group=\"" + g.Key + "\" new enable=no");
                        if (r.ExitCode == 0)
                        {
                            done++;
                            log("Pare-feu : groupe « " + g.Key + " » désactivé (" + g.Value
                                + " règles) — réactivable avec la même commande netsh et enable=yes.", 1);
                        }
                        else
                            log("Pare-feu : groupe « " + g.Key + " » — échec netsh (code " + r.ExitCode + ").", 2);
                    }
                    log(done > 0
                        ? "Mur sortant désactivé, rien n'est supprimé. Quitte complètement le launcher (zone de notification) puis relance : la boutique doit charger."
                        : "Pare-feu : aucun groupe de blocage à désactiver.", done > 0 ? 1 : 0);
                }
            };
        }

        // --- 10. Heure Windows (TLS) ------------------------------------------
        private static Item CheckTime()
        {
            bool disabled = Sys.GetServiceStart("W32Time") == 4;
            return new Item
            {
                Id = "time",
                Name = "Heure Windows (certificats TLS des boutiques)",
                Problem = disabled, DefaultCheck = disabled,
                Status = disabled
                    ? "service Temps Windows DÉSACTIVÉ — une horloge fausse casse le HTTPS"
                    : "service Temps Windows présent (resynchronisation possible)",
                Repair = delegate(Action<string, int> log)
                {
                    if (Sys.GetServiceStart("W32Time") == 4) Sys.ConfigureService("W32Time", "demand", false, false);
                    Sys.StartService("W32Time");
                    NativeResult r = Sys.Run(Sys.Sys32("w32tm.exe"), "/resync");
                    log(r.ExitCode == 0
                        ? "Heure Windows resynchronisée."
                        : "Resynchronisation de l'heure : code " + r.ExitCode + " (réessaie une fois connecté).",
                        r.ExitCode == 0 ? 1 : 2);
                }
            };
        }

        // --- 11. Cache web Steam ----------------------------------------------
        private static string SteamPath()
        {
            object p = Sys.GetUser(@"Software\Valve\Steam", "SteamPath");
            string s = p as string;
            if (string.IsNullOrEmpty(s)) return null;
            s = s.Replace('/', '\\');
            return Directory.Exists(s) ? s : null;
        }

        private static List<string> SteamCacheDirs()
        {
            var dirs = new List<string>();
            string steam = SteamPath();
            if (steam != null)
            {
                dirs.Add(Path.Combine(steam, @"config\htmlcache"));
                dirs.Add(Path.Combine(steam, @"appcache\httpcache"));
            }
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            dirs.Add(Path.Combine(local, @"Steam\htmlcache"));
            return dirs;
        }

        private static long DirSizeMB(string dir)
        {
            long bytes = 0;
            try
            {
                foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                    try { bytes += new FileInfo(f).Length; } catch { }
            }
            catch { }
            return bytes / (1024 * 1024);
        }

        private static Item CheckSteamCache()
        {
            bool installed = SteamPath() != null;
            long mb = 0;
            if (installed)
                foreach (string d in SteamCacheDirs())
                    if (Directory.Exists(d)) mb += DirSizeMB(d);

            return new Item
            {
                Id = "steam_cache",
                Name = "Vider le cache web Steam (boutique / overlay / inventaire)",
                Problem = false,
                DefaultCheck = false,           // opt-in : ferme Steam (confirmé dans le panneau)
                ClosesSteam = true,
                Status = !installed
                    ? "Steam non détecté sur ce PC"
                    : mb + " Mo en cache — LE remède classique quand la boutique Steam/en jeu tourne à l'infini (Steam sera fermé)",
                Repair = delegate(Action<string, int> log)
                {
                    string steam = SteamPath();
                    if (steam == null) { log("Steam non détecté : rien à faire.", 0); return; }

                    if (IsSteamRunning())
                    {
                        log("Fermeture de Steam en douceur (les téléchargements reprendront à la réouverture)...", 0);
                        try { System.Diagnostics.Process.Start(Path.Combine(steam, "steam.exe"), "-shutdown"); }
                        catch (Exception ex) { log("Impossible de demander l'arrêt de Steam : " + ex.Message, 3); return; }
                        for (int i = 0; i < 30 && IsSteamRunning(); i++) System.Threading.Thread.Sleep(500);
                        if (IsSteamRunning()) { log("Steam ne s'est pas fermé : cache non vidé. Ferme Steam puis relance la réparation.", 2); return; }
                    }

                    long freed = 0; int done = 0;
                    foreach (string d in SteamCacheDirs())
                    {
                        if (!Directory.Exists(d)) continue;
                        long size = DirSizeMB(d);
                        try
                        {
                            Directory.Delete(d, true);
                            freed += size; done++;
                        }
                        catch (Exception ex) { log("Cache « " + d + " » : " + ex.Message, 2); }
                    }
                    log(done > 0
                        ? "Cache web Steam vidé (" + freed + " Mo). Steam le reconstruira au prochain lancement."
                        : "Aucun cache Steam à vider.", done > 0 ? 1 : 0);
                }
            };
        }

        private static bool IsSteamRunning()
        {
            try { return System.Diagnostics.Process.GetProcessesByName("steam").Length > 0; }
            catch { return false; }
        }

        // --- 12. Cache DNS ----------------------------------------------------
        private static Item FlushDnsItem()
        {
            return new Item
            {
                Id = "dns_cache",
                Name = "Vider le cache DNS (résolutions mémorisées)",
                Problem = false, DefaultCheck = true,
                Status = "instantané et sans risque — oublie les mauvaises résolutions mémorisées",
                Repair = delegate(Action<string, int> log)
                {
                    Sys.FlushDns();
                    log("Cache DNS vidé.", 1);
                }
            };
        }

        // ------------------------------------------------------------------
        //  Outils
        // ------------------------------------------------------------------
        private static List<string> CurrentDnsServers()
        {
            var servers = new List<string>();
            try
            {
                using (var mos = new ManagementObjectSearcher(
                    "SELECT DNSServerSearchOrder FROM Win32_NetworkAdapterConfiguration WHERE IPEnabled=true"))
                {
                    foreach (ManagementObject mo in mos.Get())
                    {
                        string[] dns = mo["DNSServerSearchOrder"] as string[];
                        if (dns == null) continue;
                        foreach (string s in dns)
                            if (!string.IsNullOrEmpty(s) && !servers.Contains(s)) servers.Add(s);
                    }
                }
            }
            catch { }
            return servers;
        }
    }
}
