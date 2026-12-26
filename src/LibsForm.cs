using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace BTOptimizer
{
    /// <summary>
    /// Bibliothèques & applis de jeu : détecte en local (fichiers/registre, instantané)
    /// les runtimes que les jeux réclament (« vcruntime140.dll manquant »,
    /// « d3dx9_43.dll introuvable »…) et installe ce qui manque via WINGET, le
    /// gestionnaire de paquets OFFICIEL Microsoft — aucun téléchargement douteux.
    /// </summary>
    internal static class LibScan
    {
        internal class LibItem
        {
            public string Name;           // libellé court
            public string Why;            // à quoi ça sert côté jeux
            public string WingetId;       // identifiant winget exact
            public bool Essential;        // bibliothèque (pré-cochée si absente) vs appli optionnelle
            public Func<bool> Installed;  // détection locale rapide
            public bool Libre;            // projet libre publié sur GitHub
        }

        private static string Sys32(string file) { return Path.Combine(Environment.SystemDirectory, file); }
        private static string WowDir(string file)
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"SysWOW64\" + file);
        }
        private static bool VcRuntimes(string arch)
        {
            return Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\" + arch, "Installed"), 1);
        }

        public static List<LibItem> Items()
        {
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var liste = new List<LibItem>
            {
                // ---- Bibliothèques indispensables aux jeux ----
                new LibItem { Name = "Visual C++ 2015-2022 (64 bits)", Essential = true, WingetId = "Microsoft.VCRedist.2015+.x64",
                    Why = "réclamé par la majorité des jeux récents (vcruntime140.dll)",
                    Installed = () => VcRuntimes("x64") },
                new LibItem { Name = "Visual C++ 2015-2022 (32 bits)", Essential = true, WingetId = "Microsoft.VCRedist.2015+.x86",
                    Why = "jeux/lanceurs 32 bits (vcruntime140.dll en SysWOW64)",
                    Installed = () => VcRuntimes("x86") },
                new LibItem { Name = "Visual C++ 2013 (64 + 32 bits)", Essential = true, WingetId = "Microsoft.VCRedist.2013.x64",
                    Why = "jeux 2013-2016 (msvcr120.dll)",
                    Installed = () => File.Exists(Sys32("msvcr120.dll")) },
                new LibItem { Name = "Visual C++ 2012 (64 + 32 bits)", Essential = true, WingetId = "Microsoft.VCRedist.2012.x64",
                    Why = "jeux 2012-2015 (msvcr110.dll)",
                    Installed = () => File.Exists(Sys32("msvcr110.dll")) },
                new LibItem { Name = "Visual C++ 2010 (64 + 32 bits)", Essential = true, WingetId = "Microsoft.VCRedist.2010.x64",
                    Why = "vieux jeux et mods (msvcr100.dll)",
                    Installed = () => File.Exists(Sys32("msvcr100.dll")) },
                new LibItem { Name = "DirectX runtime juin 2010 (d3dx9 / XAudio2)", Essential = true, WingetId = "Microsoft.DirectX",
                    Why = "TOUS les jeux DX9-DX11 d'avant 2015 (d3dx9_43.dll, xaudio2_7.dll, xinput1_3.dll)",
                    Installed = () => File.Exists(Sys32("d3dx9_43.dll")) && File.Exists(Sys32("xaudio2_7.dll")) },
                new LibItem { Name = ".NET Desktop Runtime 8", Essential = true, WingetId = "Microsoft.DotNet.DesktopRuntime.8",
                    Why = "lanceurs et outils de jeux écrits en .NET",
                    Installed = () =>
                    {
                        try
                        {
                            string d = Path.Combine(pf, @"dotnet\shared\Microsoft.WindowsDesktop.App");
                            return Directory.Exists(d) && Directory.GetDirectories(d, "8.*").Length > 0;
                        }
                        catch { return false; }
                    } },
                new LibItem { Name = "OpenAL (audio 3D)", Essential = true, WingetId = "CreativeTechnology.OpenAL",
                    Why = "audio de nombreux jeux (OpenAL32.dll)",
                    Installed = () => File.Exists(Sys32("OpenAL32.dll")) || File.Exists(WowDir("OpenAL32.dll")) },
                new LibItem { Name = ".NET Desktop Runtime 6", Essential = true, WingetId = "Microsoft.DotNet.DesktopRuntime.6",
                    Why = "beaucoup de lanceurs et d'outils de jeu (encore très répandu)",
                    Installed = () => DotNetDesktop(pf, "6.") },

                // ---- Runtimes optionnels (selon tes jeux) ----
                new LibItem { Name = ".NET Desktop Runtime 9", WingetId = "Microsoft.DotNet.DesktopRuntime.9",
                    Why = "jeux/outils tout récents en .NET 9",
                    Installed = () => DotNetDesktop(pf, "9.") },
                new LibItem { Name = "Java (Temurin 21 JRE)", WingetId = "EclipseAdoptium.Temurin.21.JRE",
                    Why = "Minecraft Java et jeux/mods en Java",
                    Installed = () => Directory.Exists(Path.Combine(pf, "Eclipse Adoptium")) },

                // ---- Applis utiles (jamais pré-cochées : ton choix) ----
                new LibItem { Name = "7-Zip (archives / mods)", WingetId = "7zip.7zip",
                    Why = "décompresser mods et packs (7z/rar) — libre et léger",
                    Installed = () => File.Exists(Path.Combine(pf, @"7-Zip\7z.exe")) },
                new LibItem { Name = "OBS Studio (clips / stream)", WingetId = "OBSProject.OBSStudio",
                    Why = "remplace Game DVR (coupé par l'optimiseur) pour clipper sans perte de FPS notable",
                    Installed = () => File.Exists(Path.Combine(pf, @"obs-studio\bin\64bit\obs64.exe")) },
                new LibItem { Name = "Discord", WingetId = "Discord.Discord",
                    Why = "vocal d'équipe",
                    Installed = () => Directory.Exists(Path.Combine(local, "Discord")) },
                new LibItem { Name = "Steam", WingetId = "Valve.Steam",
                    Why = "la plateforme de jeux PC de référence",
                    Installed = () => Sys.GetUser(@"Software\Valve\Steam", "SteamPath") != null || File.Exists(Path.Combine(pf86, @"Steam\steam.exe")) },
                new LibItem { Name = "Epic Games Launcher", WingetId = "EpicGames.EpicGamesLauncher",
                    Why = "Fortnite, Rocket League et les jeux gratuits Epic",
                    Installed = () => Directory.Exists(Path.Combine(pf86, @"Epic Games")) || Directory.Exists(Path.Combine(pf, @"Epic Games")) },
                new LibItem { Name = "MSI Afterburner (OC + overlay FPS)", WingetId = "Guru3D.Afterburner",
                    Why = "réglage GPU + overlay FPS/temp en jeu (avec RivaTuner)",
                    Installed = () => File.Exists(Path.Combine(pf86, @"MSI Afterburner\MSIAfterburner.exe")) },
                new LibItem { Name = "HWiNFO (surveillance matérielle)", WingetId = "REALiX.HWiNFO",
                    Why = "capteurs détaillés (températures, tensions, horloges)",
                    Installed = () => File.Exists(Path.Combine(pf, @"HWiNFO64\HWiNFO64.exe")) },
                new LibItem { Name = "CapFrameX (capture de frametimes)", WingetId = "CXWorld.CapFrameX",
                    Why = "mesure 1%/0,1% low façon labo pour comparer tes réglages",
                    Installed = () => Directory.Exists(Path.Combine(local, "CapFrameX")) },
                new LibItem { Name = "CrystalDiskInfo (santé SSD/HDD)", WingetId = "CrystalDewWorld.CrystalDiskInfo",
                    Why = "état S.M.A.R.T. de tes disques (usure, température)",
                    Installed = () => Directory.Exists(Path.Combine(pf, "CrystalDiskInfo")) || Directory.Exists(Path.Combine(pf86, "CrystalDiskInfo")) },
                new LibItem { Name = "Display Driver Uninstaller (DDU)", WingetId = "Wagnardsoft.DisplayDriverUninstaller",
                    Why = "désinstalle proprement un pilote GPU (crashs après mise à jour de pilote)",
                    Installed = () => false },
                new LibItem { Name = "PowerToys (utilitaires Windows)", WingetId = "Microsoft.PowerToys",
                    Why = "outils avancés (FancyZones, Awake pour éviter la veille en jeu…)",
                    Installed = () => Directory.Exists(Path.Combine(local, @"Microsoft\PowerToys")) || Directory.Exists(Path.Combine(pf, "PowerToys")) },
                new LibItem { Name = "Playnite (bibliothèque de jeux unifiée)", WingetId = "Playnite.Playnite",
                    Why = "regroupe Steam/Epic/GOG/Xbox dans une seule bibliothèque",
                    Installed = () => Directory.Exists(Path.Combine(local, "Playnite")) },

                // ---- Diagnostic, thermiques & test de stabilité (surveille et éprouve ton PC) ----
                new LibItem { Name = "Fan Control (courbes de ventilation)", WingetId = "Rem0o.FanControl",
                    Why = "pilote les ventilos selon la température CPU/GPU — le meilleur outil GRATUIT contre le throttling thermique et le bruit",
                    Installed = () => Uninstall("Fan Control") || WingetPkg("Rem0o.FanControl") || Directory.Exists(Path.Combine(local, "FanControl")) },
                new LibItem { Name = "CPU-Z (infos CPU / RAM / carte mère)", WingetId = "CPUID.CPU-Z",
                    Why = "vérifie la vitesse RAM RÉELLE (profil XMP/EXPO actif ?) et le modèle exact de tes composants",
                    Installed = () => File.Exists(Path.Combine(pf, @"CPUID\CPU-Z\cpuz.exe")) || Uninstall("CPU-Z") },
                new LibItem { Name = "GPU-Z (capteurs GPU + lien PCIe)", WingetId = "TechPowerUp.GPU-Z",
                    Why = "température/charge GPU AMD/Intel (que Windows n'expose pas) et contrôle du lien PCIe (x16 Gen4 vs bridé)",
                    Installed = () => Uninstall("GPU-Z") || WingetPkg("TechPowerUp.GPU-Z") },
                new LibItem { Name = "LatencyMon (latence DPC / micro-coupures)", WingetId = "Resplendence.LatencyMon",
                    Why = "identifie le pilote qui provoque grésillements audio et micro-freezes (DPC trop élevés)",
                    Installed = () => Directory.Exists(Path.Combine(pf, "Resplendence")) || Uninstall("LatencyMon") },
                new LibItem { Name = "HWMonitor (capteurs, léger)", WingetId = "CPUID.HWMonitor",
                    Why = "températures / tensions / vitesses de ventilos en un coup d'œil — plus léger que HWiNFO",
                    Installed = () => File.Exists(Path.Combine(pf, @"CPUID\HWMonitor\HWMonitor_x64.exe")) || Uninstall("HWMonitor") || WingetPkg("CPUID.HWMonitor") },
                new LibItem { Name = "ThrottleStop (Intel : throttling / undervolt)", WingetId = "TechPowerUp.ThrottleStop",
                    Why = "diagnostique et lève le bridage thermique des CPU Intel (undervolt, limites de puissance) — surtout sur portable",
                    Installed = () => Uninstall("ThrottleStop") || WingetPkg("TechPowerUp.ThrottleStop") },
                new LibItem { Name = "FurMark 2 (stress-test GPU)", WingetId = "Geeks3D.FurMark.2",
                    Why = "pousse le GPU à fond pour révéler surchauffe/instabilité (crashs « dispositif de rendu perdu »)",
                    Installed = () => Uninstall("FurMark 2") || WingetPkg("Geeks3D.FurMark.2") },
                new LibItem { Name = "OCCT (stress CPU/GPU/RAM/alim)", WingetId = "OCBase.OCCT.Personal",
                    Why = "test de stabilité complet : démasque une alim (PSU) faiblarde, une RAM instable ou un OC bancal",
                    Installed = () => Uninstall("OCCT") || WingetPkg("OCBase.OCCT.Personal") },
                new LibItem { Name = "WizTree (analyse l'espace disque)", WingetId = "AntibodySoftware.WizTree",
                    Why = "trouve en 2 s ce qui remplit ton SSD (jeux, caches de shaders, captures) — bien plus rapide que l'Explorateur",
                    Installed = () => File.Exists(Path.Combine(pf, @"WizTree\WizTree.exe")) || File.Exists(Path.Combine(pf86, @"WizTree\WizTree.exe")) || Uninstall("WizTree") },
                new LibItem { Name = "CrystalDiskMark (benchmark disque)", WingetId = "CrystalDewWorld.CrystalDiskMark",
                    Why = "mesure la vitesse RÉELLE de ton SSD/HDD (lecture/écriture) — complément de CrystalDiskInfo qui, lui, surveille la santé",
                    Installed = () => Uninstall("CrystalDiskMark") || WingetPkg("CrystalDewWorld.CrystalDiskMark") },

                // ---- Optimisation avancée (experts, à la main) ----
                new LibItem { Name = "Process Lasso (priorité/affinité CPU auto)", WingetId = "BitSum.ProcessLasso",
                    Why = "ProBalance empêche un process de fond de faire saccader ton jeu ; gère priorité, affinité et core parking automatiquement",
                    Installed = () => Uninstall("Process Lasso") || WingetPkg("BitSum.ProcessLasso") },
                new LibItem { Name = "f.lux (confort visuel, moins de fatigue oculaire)", WingetId = "flux.flux",
                    Why = "adapte la température de couleur de l'écran à l'heure — repos des yeux lors des longues sessions de jeu",
                    Installed = () => Uninstall("f.lux") || WingetPkg("flux.flux") },
                new LibItem { Name = "Autoruns (gestionnaire de démarrage Sysinternals)", WingetId = "Microsoft.Sysinternals.Autoruns",
                    Why = "voit et coupe TOUT ce qui se lance au démarrage (bien plus complet que le Gestionnaire des tâches) — outil Microsoft officiel",
                    Installed = () => WingetPkg("Microsoft.Sysinternals.Autoruns") },
                new LibItem { Name = "ZoomIt (zoom & annotation d'écran, Sysinternals)", WingetId = "Microsoft.Sysinternals.ZoomIt",
                    Why = "zoom et dessin à l'écran pour présenter/streamer — l'outil de CAPET pour montrer un détail en direct",
                    Installed = () => WingetPkg("Microsoft.Sysinternals.ZoomIt") },
                new LibItem { Name = "ISLC — nettoyeur de liste de veille mémoire", WingetId = "Wagnardsoft.ISLC",
                    Why = "vide la « standby list » RAM automatiquement : remède connu aux micro-saccades (stutter) en session de jeu prolongée",
                    Installed = () => Uninstall("Intelligent standby") || WingetPkg("Wagnardsoft.ISLC") },
                // Le serveur d'IA locale a été RETIRÉ de cette liste avec l'IA locale.
                // Sa seule justification ici était « le cerveau étendu du Copilote » : le
                // proposer encore ferait installer un serveur résident dont ONYX ne se sert
                // plus — et sur une machine dont tout le produit traque ce qui coûte des
                // microsecondes, c'est le pire conseil possible.

                // ---- Lanceurs de jeux (regroupe toute ta bibliothèque) ----
                new LibItem { Name = "GOG Galaxy", WingetId = "GOG.Galaxy",
                    Why = "jeux GOG (sans DRM) + regroupe Steam/Epic/Xbox dans une seule interface",
                    Installed = () => Directory.Exists(Path.Combine(pf86, "GOG Galaxy")) || Uninstall("GOG Galaxy") },
                new LibItem { Name = "EA app", WingetId = "ElectronicArts.EADesktop",
                    Why = "jeux EA (Battlefield, Apex Legends, EA Sports FC, Les Sims)",
                    Installed = () => Directory.Exists(Path.Combine(pf, "Electronic Arts")) || Uninstall("EA app") || Uninstall("EA Desktop") },
                new LibItem { Name = "Ubisoft Connect", WingetId = "Ubisoft.Connect",
                    Why = "jeux Ubisoft (Rainbow Six Siege, Assassin's Creed, Far Cry)",
                    Installed = () => Directory.Exists(Path.Combine(pf86, @"Ubisoft\Ubisoft Game Launcher")) || Uninstall("Ubisoft Connect") },
                new LibItem { Name = "Battle.net (Blizzard)", WingetId = "Blizzard.BattleNet",
                    Why = "jeux Blizzard/Activision (Overwatch 2, Diablo, Call of Duty, WoW)",
                    Installed = () => File.Exists(Path.Combine(pf86, @"Battle.net\Battle.net.exe")) || Uninstall("Battle.net") },
            };
            foreach (OutilLibre o in OutilsLibres.Tous)
            {
                OutilLibre outil = o;   // copie : la détection est rejouée plus tard
                liste.Add(new LibItem { Name = outil.Libelle, Why = outil.Pourquoi, WingetId = outil.Id, Libre = true,
                    Installed = () => Uninstall(outil.NomAffiche) || WingetPkg(outil.Id) });
            }
            return liste;
        }

        /// <summary>Vrai si un programme dont le nom d'affichage contient <paramref name="namePart"/>
        /// figure dans les clés de désinstallation (HKLM/HKCU, 64 et 32 bits). Détection fiable
        /// quel que soit le dossier d'installation.</summary>
        private static bool Uninstall(string namePart)
        {
            string[] roots =
            {
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
                @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
            };
            foreach (string root in roots)
            {
                if (UninstallIn(Registry.LocalMachine, root, namePart)) return true;
                if (UninstallIn(Registry.CurrentUser, root, namePart)) return true;
            }
            return false;
        }

        private static bool UninstallIn(RegistryKey hive, string root, string namePart)
        {
            try
            {
                using (RegistryKey k = hive.OpenSubKey(root))
                {
                    if (k == null) return false;
                    foreach (string sub in k.GetSubKeyNames())
                    {
                        try
                        {
                            using (RegistryKey s = k.OpenSubKey(sub))
                            {
                                string n = s == null ? null : Convert.ToString(s.GetValue("DisplayName"));
                                if (!string.IsNullOrEmpty(n) && n.IndexOf(namePart, StringComparison.OrdinalIgnoreCase) >= 0)
                                    return true;
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
            return false;
        }

        // Vrai si winget a installé ce paquet en mode PORTABLE / archive (aucune clé de
        // désinstallation créée : Fan Control, GPU-Z, OCCT, FurMark…). winget dépose alors
        // le dossier dans %LOCALAPPDATA%\Microsoft\WinGet\Packages\<Id>_...
        // Dossiers <Id>_... d'un paquet portable, en portée utilisateur ou machine : une seule règle pour détecter et ouvrir.
        private static IEnumerable<string> DossiersPortables(string wingetId)
        {
            foreach (string racine in ConfigOutils.RacinesPortables(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                                                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)))
                if (Directory.Exists(racine))
                    foreach (string dir in Directory.GetDirectories(racine, wingetId + "_*")) yield return dir;
        }

        private static bool WingetPkg(string wingetId)
        {
            try { foreach (string dir in DossiersPortables(wingetId)) return true; }
            catch { }   // dossier illisible : paquet considéré absent
            return false;
        }

        // ---- Lancement des outils installés (cycle natif : installer PUIS ouvrir depuis l'app) ----

        // Nom court d'un outil (avant " (", " —", " :") pour retrouver son entrée de désinstallation.
        public static string ShortName(LibItem it)
        {
            string n = it.Name ?? "";
            int cut = n.Length;
            foreach (string sep in new[] { " (", " —", " -", " :" })
            {
                int i = n.IndexOf(sep, StringComparison.Ordinal);
                if (i > 0 && i < cut) cut = i;
            }
            return n.Substring(0, cut).Trim();
        }

        // Exe principal via le DisplayIcon de la base de désinstallation ("C:\...\app.exe,0").
        private static string UninstallDisplayIcon(string namePart)
        {
            string[] roots =
            {
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
                @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
            };
            RegistryKey[] hives = { Registry.LocalMachine, Registry.CurrentUser };
            foreach (string root in roots)
                foreach (RegistryKey hive in hives)
                {
                    try
                    {
                        using (RegistryKey k = hive.OpenSubKey(root))
                        {
                            if (k == null) continue;
                            foreach (string sub in k.GetSubKeyNames())
                            {
                                try
                                {
                                    using (RegistryKey s = k.OpenSubKey(sub))
                                    {
                                        if (s == null) continue;
                                        string n = Convert.ToString(s.GetValue("DisplayName"));
                                        if (string.IsNullOrEmpty(n) || n.IndexOf(namePart, StringComparison.OrdinalIgnoreCase) < 0) continue;
                                        string icon = Convert.ToString(s.GetValue("DisplayIcon"));
                                        if (string.IsNullOrEmpty(icon)) continue;
                                        icon = icon.Trim().Trim('"');
                                        int comma = icon.LastIndexOf(',');
                                        if (comma > 2) icon = icon.Substring(0, comma).Trim().Trim('"');   // retire ",0"
                                        if (icon.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(icon)) return icon;
                                    }
                                }
                                catch { }
                            }
                        }
                    }
                    catch { }
                }
            return null;
        }

        // Résout l'exe à lancer : DisplayIcon (installés classiques), dossier winget (portables), puis menu Démarrer.
        public static string ResolveExe(LibItem it)
        {
            try { string byIcon = UninstallDisplayIcon(ShortName(it)); if (byIcon != null) return byIcon; }
            catch { }
            try
            {
                foreach (string dir in DossiersPortables(it.WingetId))
                {
                    string exe = OutilsLibres.ChoisirExe(it.WingetId, Directory.GetFiles(dir, "*.exe", SearchOption.AllDirectories));
                    if (exe != null) return exe;
                }
            }
            catch { }
            // Installeur MSI sans icône déclarée (GlazeWM, PresentMon) : son raccourci du menu Démarrer.
            try
            {
                var liens = new List<string>();
                foreach (Environment.SpecialFolder menu in new[] { Environment.SpecialFolder.CommonPrograms, Environment.SpecialFolder.Programs })
                {
                    string d = Environment.GetFolderPath(menu);
                    if (Directory.Exists(d)) liens.AddRange(Directory.GetFiles(d, "*.lnk", SearchOption.AllDirectories));
                }
                return ConfigOutils.ChoisirRaccourci(ShortName(it), liens);
            }
            catch { }
            return null;
        }

        /// <summary>Ouvre un outil installé depuis l'app (cycle natif : install puis lancement).
        /// Vrai si lancé.</summary>
        public static bool TryLaunch(LibItem it)
        {
            string exe = ResolveExe(it);
            if (exe == null) return false;
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe)
                { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) });
                return true;
            }
            catch { return false; }
        }

        // Vrai si un runtime .NET Desktop de la version demandée (ex. "6.", "9.") est présent.
        private static bool DotNetDesktop(string programFiles, string prefix)
        {
            try
            {
                string d = Path.Combine(programFiles, @"dotnet\shared\Microsoft.WindowsDesktop.App");
                return Directory.Exists(d) && Directory.GetDirectories(d, prefix + "*").Length > 0;
            }
            catch { return false; }
        }

        /// <summary>Vrai si l'appli d'ID winget donné est détectée installée localement.
        /// Permet à un panneau de diagnostic de savoir si l'outil qu'il conseille est déjà là.</summary>
        public static bool InstalledById(string wingetId)
        {
            try
            {
                foreach (LibItem it in Items())
                    if (string.Equals(it.WingetId, wingetId, StringComparison.OrdinalIgnoreCase))
                    { try { return it.Installed(); } catch { return false; } }
            }
            catch { }
            return false;
        }

        /// <summary>Ouvre le panneau Bibliothèques focalisé sur des outils conseillés par un autre
        /// panneau (met en avant + pré-coche s'ils manquent) : le lien fonction → outil.</summary>
        public static void OpenTools(Form owner, Action<string, int> log, string[] wingetIds)
        {
            try { using (var f = new LibsForm(log, wingetIds)) f.ShowDialog(owner); } catch { }
        }

        /// <summary>Installe UN outil directement (sans ouvrir la liste) : l'app s'en charge en un
        /// clic via winget, en arrière-plan, avec confirmation et compte-rendu. « Installe les apps
        /// pour toi » = intégration transparente depuis le panneau qui en a besoin.</summary>
        public static void QuickInstall(Form owner, Action<string, int> log, string wingetId)
        {
            LibItem item = null;
            try { foreach (LibItem it in Items()) if (string.Equals(it.WingetId, wingetId, StringComparison.OrdinalIgnoreCase)) { item = it; break; } }
            catch { }
            if (item == null) { OpenTools(owner, log, new[] { wingetId }); return; }

            bool installed = false; try { installed = item.Installed(); } catch { }
            if (installed)
            {
                if (MessageBox.Show(owner, item.Name + " est déjà installé. ✔\n\nL'ouvrir maintenant ?",
                        "ONYX", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes && !TryLaunch(item))
                    MessageBox.Show(owner, "Impossible de le localiser automatiquement — ouvre-le depuis le menu Démarrer.",
                        "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string winget = WingetPath();
            if (winget == null)
            {
                MessageBox.Show(owner,
                    "winget est introuvable.\n\nInstalle « App Installer » (gratuit, Microsoft) depuis le Microsoft Store, puis réessaie.",
                    "winget requis", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (MessageBox.Show(owner,
                    "Installer « " + item.Name + " » maintenant ?\n\n" + item.Why + "\n\n"
                    + "L'app s'en occupe : installation via winget (Microsoft), en arrière-plan.",
                    "Installer l'outil", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
                return;

            if (log != null) log("Installation de " + item.Name + " (winget)...", 0);
            System.Threading.Tasks.Task.Run(() =>
            {
                bool ok = false;
                try { ok = Install(winget, item, log); } catch { }
                bool res = ok;
                try
                {
                    owner.BeginInvoke((Action)(() =>
                    {
                        if (res)
                        {
                            if (MessageBox.Show(owner, item.Name + " installé. ✔\n\nL'ouvrir maintenant ?",
                                    "ONYX", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes && !TryLaunch(item))
                                MessageBox.Show(owner, "Installé — ouvre-le depuis le menu Démarrer.",
                                    "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }
                        else
                            MessageBox.Show(owner,
                                item.Name + " : l'installation a échoué. Réessaie, ou installe-le depuis le site de l'éditeur.",
                                "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }));
                }
                catch { }
            });
        }

        /// <summary>Nombre d'outils (parmi wingetIds) NON installés. Construit le catalogue une
        /// seule fois. À appeler en arrière-plan (accès registre/disque).</summary>
        public static int MissingCount(string[] wingetIds)
        {
            int missing = 0;
            try
            {
                List<LibItem> items = Items();
                foreach (string id in wingetIds)
                {
                    bool inst = false;
                    foreach (LibItem it in items)
                        if (string.Equals(it.WingetId, id, StringComparison.OrdinalIgnoreCase))
                        { try { inst = it.Installed(); } catch { inst = false; } break; }
                    if (!inst) missing++;
                }
            }
            catch { }
            return missing;
        }

        /// <summary>Câble un bouton « outils conseillés » : clic → ouverture ciblée des Bibliothèques ;
        /// et en fond, ajoute une pastille d'état (✔ tous là / ○ N à installer). Réutilisable.</summary>
        public static void WireToolButton(Button btn, Form owner, Action<string, int> log, string baseText, string[] wingetIds)
        {
            btn.Text = baseText;
            // Un seul outil -> l'app l'installe DIRECTEMENT (transparent, natif). Plusieurs -> la
            // liste ciblée, pour choisir.
            btn.Click += (s, e) =>
            {
                if (wingetIds != null && wingetIds.Length == 1) QuickInstall(owner, log, wingetIds[0]);
                else OpenTools(owner, log, wingetIds);
            };
            // Différé à l'affichage de la fenêtre : garantit que le handle du bouton EXISTE avant
            // le BeginInvoke (pas de course), et le calcul (accès registre/disque) reste en fond.
            owner.Shown += (s, e) => System.Threading.Tasks.Task.Run(() =>
            {
                int missing = MissingCount(wingetIds);
                string txt = baseText + (missing == 0 ? "  ✔" : "  ○ " + missing);
                // Un bouton DÉSACTIVÉ porte déjà un libellé qui explique pourquoi (pilote refusé
                // par Windows, voir PilotesRefuses). L'écraser par le décompte d'installation
                // remettrait « installer » sur un outil qui ne peut pas tourner.
                try { btn.BeginInvoke((Action)(() => { try { if (btn.Enabled) btn.Text = txt; } catch { } })); }
                catch { }   // fenêtre fermée entre-temps : sans conséquence
            });
        }

        /// <summary>Nombre de bibliothèques ESSENTIELLES (runtimes réclamés par les jeux : VC++,
        /// DirectX, .NET…) absentes du PC. Sert à unifier les applis avec ⚡ TOUT OPTIMISER :
        /// un PC « optimisé » doit aussi avoir ses runtimes. À appeler en arrière-plan (I/O).</summary>
        public static int MissingEssentialCount()
        {
            int n = 0;
            try
            {
                foreach (LibItem it in Items())
                {
                    if (!it.Essential) continue;
                    bool here;
                    try { here = it.Installed(); } catch { here = true; }   // en cas de doute : ne pas alerter
                    if (!here) n++;
                }
            }
            catch { }
            return n;
        }

        /// <summary>Chemin de winget, ou null s'il est absent (App Installer non présent).</summary>
        public static string WingetPath()
        {
            string alias = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                @"Microsoft\WindowsApps\winget.exe");
            if (File.Exists(alias)) return alias;
            try { return Sys.Run("winget.exe", "--version").ExitCode == 0 ? "winget.exe" : null; }
            catch { return null; }
        }

        /// <summary>Rafraîchit l'index de la source winget (une fois par série ; échec toléré).</summary>
        public static void RefreshSource(string winget, Action<string, int> log)
        {
            log("Mise à jour de l'index winget...", 0);
            Sys.Run(winget, "source update --disable-interactivity");
        }

        private static string InstallArgs(string id, string scope)
        {
            return "install --id " + id + " -e --silent --source winget"
                 + " --accept-source-agreements --accept-package-agreements --disable-interactivity"
                 + (scope == null ? "" : " --scope " + scope);
        }

        /// <summary>Raison d'échec lisible : code winget décodé + dernières lignes de sa sortie.</summary>
        private static string WingetReason(NativeResult r)
        {
            uint code = unchecked((uint)r.ExitCode);
            string known = code == 0x8A150014 ? "paquet introuvable dans la source"
                         : code == 0x8A15002B ? "aucun installeur applicable dans ce contexte"
                         : null;
            string tail = "";
            try
            {
                string[] lines = (r.Output ?? "").Split('\n');
                for (int i = lines.Length - 1; i >= 0 && tail.Length < 160; i--)
                {
                    string l = lines[i].Trim().Trim('\b', '-', '\\', '|', '/');
                    if (l.Length < 4) continue;
                    tail = (tail.Length == 0) ? l : l + " | " + tail;
                    if (tail.Length > 40) break;
                }
            }
            catch { }
            return " (code 0x" + code.ToString("X8")
                 + (known != null ? " — " + known : "")
                 + (tail.Length > 0 ? " ; winget : " + tail : "") + ")";
        }

        /// <summary>
        /// Plan B pour les Visual C++ : téléchargement de l'installeur OFFICIEL via
        /// « winget download » (hash vérifié par winget) puis exécution directe en
        /// silencieux — contourne les refus d'installation de winget en contexte élevé.
        /// </summary>
        private static bool DownloadAndRunRedist(string winget, LibItem item, Action<string, int> log)
        {
            try
            {
                string dir = Path.Combine(Path.GetTempPath(), @"destingood-libs\" + item.WingetId.Replace('+', '_'));
                Directory.CreateDirectory(dir);
                log(item.Name + " : plan B — téléchargement vérifié (winget download) puis installation directe...", 0);
                NativeResult d = Sys.Run(winget,
                    "download --id " + item.WingetId + " -e --accept-source-agreements --accept-package-agreements -d \"" + dir + "\"");
                if (d.ExitCode != 0) { log(item.Name + " : téléchargement impossible" + WingetReason(d), 2); return false; }

                string exe = null;
                foreach (string f in Directory.GetFiles(dir, "*.exe")) exe = f;
                if (exe == null) { log(item.Name + " : installeur téléchargé introuvable.", 2); return false; }

                NativeResult inst = Sys.Run(exe, "/install /quiet /norestart");
                bool ok = inst.ExitCode == 0 || inst.ExitCode == 3010 || item.Installed();
                if (!ok) log(item.Name + " : l'installeur a retourné le code " + inst.ExitCode + ".", 2);
                return ok;
            }
            catch (Exception ex) { log(item.Name + " : plan B impossible — " + ex.Message, 2); return false; }
        }

        /// <summary>Installe un paquet ; vrai si OK (ou déjà présent). Journalise la vraie raison en cas d'échec.</summary>
        public static bool Install(string winget, LibItem item, Action<string, int> log)
        {
            log("Installation de " + item.Name + " (winget " + item.WingetId + ")...", 0);
            NativeResult r = Sys.Run(winget, InstallArgs(item.WingetId, null));

            // Nouvel essai en portée machine — pour TOUTE appli, pas seulement les bibliothèques :
            // en contexte élevé, l'installeur « utilisateur » est souvent refusé (0x8A15002B) alors
            // que la portée machine passe. Sans risque : on ne réessaie que si le 1er essai a échoué.
            if (r.ExitCode != 0 && !item.Installed())
            {
                log(item.Name + " : premier essai refusé" + WingetReason(r) + " — nouvel essai portée machine...", 0);
                r = Sys.Run(winget, InstallArgs(item.WingetId, "machine"));
            }

            // 3010 = installé mais redémarrage requis (souvent VC++/DirectX) : c'est un SUCCÈS,
            // pas un échec — cohérent avec le plan B ci-dessous qui traite déjà 3010 ainsi.
            bool ok = r.ExitCode == 0 || r.ExitCode == 3010 || item.Installed();

            // Visual C++ : plan B téléchargement vérifié + exécution directe (l'app est déjà admin).
            if (!ok && item.WingetId.StartsWith("Microsoft.VCRedist", StringComparison.OrdinalIgnoreCase))
                ok = DownloadAndRunRedist(winget, item, log);

            log(ok ? item.Name + " : installé. ✔"
                   : item.Name + " : échec" + WingetReason(r) + " — installe-le depuis le site officiel de l'éditeur.",
                ok ? 1 : 2);
            if (ok) ConfigOutilsMachine.ApresInstallation(item.WingetId, log);
            return ok;
        }

        /// <summary>winget avec sa sortie lue en UTF-8 (description et éditeur accentués) ; null si le
        /// processus ne démarre pas. Sert à la fiche : lecture seule, rien n'est modifié.</summary>
        public static string Lit(string winget, string args, int delaiMs)
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = winget, Arguments = args, UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = System.Text.Encoding.UTF8, StandardErrorEncoding = System.Text.Encoding.UTF8
                };
                using (var p = System.Diagnostics.Process.Start(psi))
                {
                    var sortie = p.StandardOutput.ReadToEndAsync();
                    var erreurs = p.StandardError.ReadToEndAsync();
                    if (!p.WaitForExit(delaiMs)) { try { p.Kill(true); } catch { } return null; }
                    try { return (sortie.Result ?? "") + (erreurs.Result ?? ""); } catch { return null; }
                }
            }
            catch { return null; }
        }

        /// <summary>Désinstalle une appli par winget (commande déjà construite par FicheAppli, après
        /// confirmation de l'utilisateur). Réussi = winget l'annonce, ou l'appli n'est plus détectée.</summary>
        public static bool Uninstall(string winget, LibItem item, string args, Action<string, int> log)
        {
            log("Désinstallation de " + item.Name + " (winget " + item.WingetId + ")...", 0);
            NativeResult r = Sys.Run(winget, args);
            bool encoreLa = true;
            try { encoreLa = item.Installed(); } catch { }
            bool ok = r.ExitCode == 0 || !encoreLa;
            log(ok ? item.Name + " : désinstallé. ✔"
                   : item.Name + " : désinstallation refusée" + WingetReason(r) + " — passe par Paramètres > Applications.",
                ok ? 1 : 2);
            if (ok) ConfigOutilsMachine.ApresDesinstallation(item.WingetId, log);
            return ok;
        }
    }

    /// <summary>Panneau « Bibliothèques & applis de jeu » : détection locale + installation winget.</summary>
    internal class LibsForm : Form
    {
        private readonly Action<string, int> _log;
        private readonly List<string> _suivi = new List<string>();   // messages de l'opération en cours
        private ListBox _vues, _list;
        private TextBox _cherche;
        private Label _summary, _aide;
        private Button _btnScan, _btnInstall, _btnClose, _btnOuvre, _btnFiche, _btnRetire, _btnConfig;
        private List<LibScan.LibItem> _items = new List<LibScan.LibItem>();
        private List<bool> _installed = new List<bool>();
        private Dictionary<string, ConfigOutilsMachine.Etat> _config = new Dictionary<string, ConfigOutilsMachine.Etat>();
        private readonly List<RangementApplis.Element> _elements = new List<RangementApplis.Element>();
        // Cochés par identifiant : la sélection survit au changement de catégorie et à la recherche.
        private readonly HashSet<string> _coches = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private bool _premier = true, _occupe;
        private string _winget;

        private static readonly Color Accent = Theme.AccentColor;

        private readonly string[] _highlight;

        public LibsForm(Action<string, int> log) : this(log, null) { }

        /// <summary>Ouvre le panneau en mettant en avant (et pré-cochant si absents) des outils
        /// conseillés par un autre panneau — le « lien » entre une fonction et son outil.</summary>
        public LibsForm(Action<string, int> log, string[] highlightWingetIds)
        {
            _log = (m, l) =>
            {
                log(m, l);
                lock (_suivi) _suivi.Add(m);
                try { if (IsHandleCreated) BeginInvoke((Action)(() => { if (_occupe) _summary.Text = m; })); }
                catch (InvalidOperationException) { }   // fenêtre fermée pendant l'opération
            };
            _highlight = highlightWingetIds;
            Build();
            Scan();
            Theme.Apply(this);
        }

        private void Build()
        {
            Text = "ONYX — Bibliothèques & applis de jeu";
            ClientSize = new Size(940, 632);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            BackColor = Color.FromArgb(245, 246, 248);
            Font = new Font("Segoe UI", 9f);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            var banner = new Panel { Dock = DockStyle.Top, Height = 50, BackColor = Color.FromArgb(28, 30, 38) };
            banner.Controls.Add(new Label
            {
                Text = "  Bibliothèques & applis de jeu",
                Dock = DockStyle.Fill, ForeColor = Color.White,
                Font = new Font("Segoe UI Semibold", 12f), TextAlign = ContentAlignment.MiddleLeft
            });
            Controls.Add(banner);

            _vues = new ListBox
            {
                Location = new Point(18, 64), Size = new Size(228, 38 * 10 + 4), DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 38,
                BorderStyle = BorderStyle.FixedSingle, IntegralHeight = false, AccessibleName = "Catégories"
            };
            _vues.DrawItem += DessineVue;
            _vues.SelectedIndexChanged += (s, e) => Montre();
            Controls.Add(_vues);

            _btnScan = MakeBtn("Actualiser", 18, 462, 228, 34, false);
            _btnScan.Click += (s, e) => Scan();
            var extensions = MakeBtn("Extensions de navigateur…", 18, 504, 228, 34, false);
            extensions.Click += (s, e) => ExtensionsNavigateurForm.Montre(this);

            _cherche = new TextBox
            {
                Location = new Point(262, 64), Size = new Size(660, 26), Font = new Font("Segoe UI", 10.5f),
                PlaceholderText = "Rechercher : explorateur, température, clips…", AccessibleName = "Rechercher une bibliothèque ou une appli"
            };
            _cherche.TextChanged += (s, e) =>
            {
                // La recherche porte sur tout : chercher dans la seule catégorie ouverte ferait croire à une absence.
                int tout = _vues.Items.IndexOf(RangementApplis.Tout);
                if (_cherche.Text.Trim().Length > 0 && tout >= 0 && _vues.SelectedIndex != tout) _vues.SelectedIndex = tout;
                else Montre();
            };
            Controls.Add(_cherche);

            _aide = new Label { Location = new Point(262, 98), Size = new Size(660, 20), ForeColor = Color.FromArgb(60, 64, 72) };
            Controls.Add(_aide);

            _list = new ListBox
            {
                Location = new Point(262, 122), Size = new Size(660, 416), DrawMode = DrawMode.OwnerDrawFixed,
                BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 9f), IntegralHeight = false, AccessibleName = "Bibliothèques et applis"
            };
            _list.ItemHeight = PoliceNom.Height + 2 * PoliceTexte.Height + 16;
            _list.DrawItem += DessineLigne;
            _list.SelectedIndexChanged += (s, e) => MajBoutons();
            _list.DoubleClick += OnListDoubleClick;   // double-clic sur un outil installé -> l'ouvrir depuis l'app
            _list.MouseDown += (s, e) =>
            {
                int i = _list.IndexFromPoint(e.Location);
                if (e.Button == MouseButtons.Left && i >= 0 && e.X < LargeurCase) Bascule(i);
            };
            _list.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Space || _list.SelectedIndex < 0) return;
                Bascule(_list.SelectedIndex);
                e.Handled = true; e.SuppressKeyPress = true;
            };
            // Sans effet si ce Windows ignore ce thème : la barre de défilement reste claire, rien d'autre ne change.
            _list.HandleCreated += (s, e) => { try { if (Theme.Dark) SetWindowTheme(_list.Handle, "DarkMode_Explorer", null); } catch { } };
            Controls.Add(_list);

            _summary = new Label
            {
                Location = new Point(18, 550), Size = new Size(904, 22),
                Font = new Font("Segoe UI Semibold", 9.5f), ForeColor = Color.FromArgb(60, 64, 72)
            };
            Controls.Add(_summary);

            _btnInstall = MakeBtn("Installer", 18, 580, 228, 38, true);
            _btnInstall.Click += OnInstall;
            _btnOuvre = MakeBtn("Ouvrir", 262, 580, 100, 38, false);
            _btnOuvre.Click += OnListDoubleClick;
            _btnFiche = MakeBtn("Fiche…", 370, 580, 100, 38, false);
            _btnFiche.Click += OnFiche;
            _btnRetire = MakeBtn("Désinstaller…", 478, 580, 120, 38, false);
            _btnRetire.Click += OnDesinstalle;
            _btnConfig = MakeBtn("Configurer…", 606, 580, 120, 38, false);
            _btnConfig.Click += OnConfigure;
            _btnClose = MakeBtn("Fermer", 822, 580, 100, 38, false);
            _btnClose.Click += (s, e) => Close();
            Controls.Add(_btnScan); Controls.Add(extensions); Controls.Add(_btnInstall); Controls.Add(_btnOuvre);
            Controls.Add(_btnFiche); Controls.Add(_btnRetire); Controls.Add(_btnConfig); Controls.Add(_btnClose);
        }

        // ------------------------------------------------------------------
        //  Affichage : catégories à gauche, éléments de la catégorie à droite.
        // ------------------------------------------------------------------
        [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr fenetre, string appli, string ids);

        private const int LargeurCase = 42;
        private static readonly Font PoliceNom = new Font("Segoe UI Semibold", 10f);
        private static readonly Font PoliceTexte = new Font("Segoe UI", 8.75f);

        /// <summary>Une ligne de la liste. ToString est ce que lit un lecteur d'écran.</summary>
        private sealed class Ligne
        {
            public int I;
            public LibsForm F;
            public override string ToString()
            {
                RangementApplis.Element e = F._elements[I];
                return e.Nom + ", " + F.Etat(e) + (F._coches.Contains(e.Id) ? ", coché" : "") + ". " + e.Pourquoi;
            }
        }

        private string Etat(RangementApplis.Element e)
        {
            return ARegler(e.Id) ? "à configurer" : e.Installe ? "installé" : e.Essentiel ? "manquant" : e.Conseille ? "conseillé" : "non installé";
        }

        private ConfigOutilsMachine.Etat Config(string id)
        {
            ConfigOutilsMachine.Etat e;
            return _config.TryGetValue(id, out e) ? e : ConfigOutilsMachine.Etat.SansObjet;
        }

        private bool ARegler(string id)
        {
            ConfigOutilsMachine.Etat e = Config(id);
            return !ConfigOutilsMachine.Facultatif(id) && (e == ConfigOutilsMachine.Etat.AFaire || e == ConfigOutilsMachine.Etat.ManqueGit);
        }

        private string VueCourante { get { return _vues.SelectedItem as string ?? RangementApplis.Tout; } }

        private void Montre()
        {
            string vue = VueCourante;
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (int i in RangementApplis.Range(_elements, vue, _cherche.Text)) _list.Items.Add(new Ligne { I = i, F = this });
            _list.EndUpdate();
            string aide = vue == RangementApplis.Tout ? "Toutes les catégories."
                : vue == RangementApplis.Installes ? "Ce qui est déjà sur ce PC : double-clic pour ouvrir."
                : vue == RangementApplis.Conseilles ? "Conseillés par l'écran d'où tu viens." : "";
            foreach (RangementApplis.Categorie c in RangementApplis.Categories) if (c.Nom == vue) aide = c.Aide;
            if (_elements.Count > 0 && _list.Items.Count == 0)
                aide = _cherche.Text.Trim().Length > 0 ? "Rien ne correspond à cette recherche." : "Rien ici pour l'instant.";
            _aide.Text = aide;
            MajBoutons();
        }

        private void MajBoutons()
        {
            var l = _list.SelectedItem as Ligne;
            bool la = l != null && !_occupe, ici = la && _elements[l.I].Installe;
            _btnOuvre.Enabled = ici;
            _btnFiche.Enabled = la;
            _btnConfig.Enabled = ici && ConfigOutils.De(_elements[l.I].Id) != null;
            _btnRetire.Enabled = ici && !_elements[l.I].Essentiel;
            _btnInstall.Text = _coches.Count > 0 ? "Installer la sélection (" + _coches.Count + ")" : "Installer la sélection";
            _btnInstall.Enabled = !_occupe && _coches.Count > 0;
        }

        private void Bascule(int ligne)
        {
            string id = _elements[((Ligne)_list.Items[ligne]).I].Id;
            if (!_coches.Remove(id)) _coches.Add(id);
            _list.Invalidate(_list.GetItemRectangle(ligne));
            MajBoutons();
        }

        private static Color Voile(Color fond, Color teinte, int pourcent)
        {
            return Color.FromArgb((fond.R * (100 - pourcent) + teinte.R * pourcent) / 100,
                (fond.G * (100 - pourcent) + teinte.G * pourcent) / 100, (fond.B * (100 - pourcent) + teinte.B * pourcent) / 100);
        }

        private const TextFormatFlags UneLigne = TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;

        private void DessineVue(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            string vue = (string)_vues.Items[e.Index];
            bool choisie = (e.State & DrawItemState.Selected) != 0;
            using (var fond = new SolidBrush(choisie ? Voile(_vues.BackColor, Theme.AccentColor, 18) : _vues.BackColor)) e.Graphics.FillRectangle(fond, e.Bounds);
            if (choisie) using (var trait = new SolidBrush(Theme.AccentColor)) e.Graphics.FillRectangle(trait, e.Bounds.X, e.Bounds.Y, 3, e.Bounds.Height);

            int total = 0, manquants = 0;
            foreach (int i in RangementApplis.Range(_elements, vue, null)) { total++; if (RangementApplis.Manque(_elements[i])) manquants++; }
            bool alerte = manquants > 0 && vue == RangementApplis.Bibliotheques;
            var r = new Rectangle(e.Bounds.X + 12, e.Bounds.Y, e.Bounds.Width - 20, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, alerte ? "⚠ " + manquants : total.ToString(), PoliceTexte, r,
                alerte ? Theme.AccentColor : Theme.InkDimColor, UneLigne | TextFormatFlags.Right);
            r.Width -= 40;
            TextRenderer.DrawText(e.Graphics, vue, choisie ? PoliceNom : _vues.Font, r, Theme.InkColor, UneLigne);
            if ((e.State & DrawItemState.Focus) != 0 && (e.State & DrawItemState.NoFocusRect) == 0) e.DrawFocusRectangle();
        }

        private void DessineLigne(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            int n = ((Ligne)_list.Items[e.Index]).I;
            RangementApplis.Element el = _elements[n];
            Graphics g = e.Graphics;
            Rectangle b = e.Bounds;
            bool choisie = (e.State & DrawItemState.Selected) != 0;
            using (var fond = new SolidBrush(choisie ? Voile(_list.BackColor, Theme.AccentColor, 14) : _list.BackColor)) g.FillRectangle(fond, b);
            using (var trait = new Pen(Theme.LineColor)) g.DrawLine(trait, b.X + 10, b.Bottom - 1, b.Right - 10, b.Bottom - 1);

            // Case à cocher dessinée : celle de Windows reste blanche en thème sombre.
            bool coche = _coches.Contains(el.Id);
            var c = new Rectangle(b.X + 14, b.Y + (b.Height - 17) / 2, 17, 17);
            if (coche) using (var plein = new SolidBrush(Theme.AccentColor)) g.FillRectangle(plein, c);
            using (var bord = new Pen(coche ? Theme.AccentColor : Theme.InkDimColor)) g.DrawRectangle(bord, c);
            if (coche)
            {
                var avant = g.SmoothingMode;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var v = new Pen(_list.BackColor, 2f))
                    g.DrawLines(v, new[] { new Point(c.X + 4, c.Y + 9), new Point(c.X + 7, c.Y + 12), new Point(c.X + 13, c.Y + 5) });
                g.SmoothingMode = avant;
            }

            int x = b.X + LargeurCase, etatL = 104, l = b.Width - LargeurCase - 14;
            var nom = new Rectangle(x, b.Y + 6, l - etatL, PoliceNom.Height);
            TextRenderer.DrawText(g, el.Nom, PoliceNom, nom, Theme.InkColor, UneLigne);
            bool regler = ARegler(el.Id);
            Color teinte = regler ? Theme.AccentColor : el.Installe ? Theme.OkColor : el.Essentiel || el.Conseille ? Theme.AccentColor : Theme.InkDimColor;
            string etat = regler ? "⚙ À configurer" : Config(el.Id) == ConfigOutilsMachine.Etat.Fait ? "✔ Configuré" : el.Installe ? "✔ Installé" : el.Essentiel ? "⚠ Manquant" : el.Conseille ? "➜ Conseillé" : _items[n].Libre ? "Libre" : "";
            TextRenderer.DrawText(g, etat, PoliceTexte, new Rectangle(nom.Right, nom.Y, etatL, nom.Height), teinte, UneLigne | TextFormatFlags.Right);
            TextRenderer.DrawText(g, el.Pourquoi, PoliceTexte, new Rectangle(x, nom.Bottom + 2, l, 2 * PoliceTexte.Height + 2), Theme.InkDimColor,
                TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
            if ((e.State & DrawItemState.Focus) != 0 && (e.State & DrawItemState.NoFocusRect) == 0) e.DrawFocusRectangle();
        }

        private static Button MakeBtn(string text, int x, int y, int w, int h, bool primary)
        {
            var b = new Button
            {
                Text = text, Location = new Point(x, y), Size = new Size(w, h), FlatStyle = FlatStyle.Flat,
                BackColor = primary ? Accent : Color.White, ForeColor = primary ? Color.White : Color.FromArgb(40, 44, 52),
                Font = primary ? new Font("Segoe UI Semibold", 9.5f) : new Font("Segoe UI", 9f)
            };
            b.FlatAppearance.BorderColor = Color.FromArgb(200, 204, 210);
            return b;
        }

        /// <summary>
        /// Fin d'une opération : dit ce qui a réussi, échoué ou reste à faire. La fenêtre principale
        /// n'affiche aucun journal, donc sans ce bilan un échec passerait inaperçu.
        /// </summary>
        private void Bilan(string titre, bool ok)
        {
            string texte;
            lock (_suivi)
            {
                // « … en cours... » n'apprend plus rien une fois l'opération finie.
                _suivi.RemoveAll(m => m.EndsWith("..."));
                texte = string.Join("\n\n", _suivi.ToArray());
            }
            try
            {
                BeginInvoke((Action)(() =>
                {
                    MessageBox.Show(this, texte.Length > 0 ? texte : ok ? "Terminé." : "L'opération n'a pas abouti.", titre,
                        MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                    Scan();
                }));
            }
            catch (InvalidOperationException) { }   // fenêtre fermée entre-temps : personne à qui le dire
        }

        private void SetBusy(bool busy)
        {
            if (busy) lock (_suivi) _suivi.Clear();
            Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
            _occupe = busy;
            _btnScan.Enabled = !busy; _list.Enabled = !busy;
            MajBoutons();
        }

        private void Scan()
        {
            SetBusy(true);
            _summary.Text = "Détection en cours...";
            Task.Run(() =>
            {
                List<LibScan.LibItem> items = LibScan.Items();
                var installed = new List<bool>();
                var config = new Dictionary<string, ConfigOutilsMachine.Etat>();
                foreach (LibScan.LibItem it in items)
                {
                    bool ok;
                    try { ok = it.Installed(); } catch { ok = false; }
                    installed.Add(ok);
                    if (ok && it.Libre) config[it.WingetId] = ConfigOutilsMachine.Lire(it.WingetId);
                }
                string winget = LibScan.WingetPath();
                try { BeginInvoke((Action)(() => { _config = config; Populate(items, installed, winget); })); } catch { }
            });
        }

        private void Populate(List<LibScan.LibItem> items, List<bool> installed, string winget)
        {
            _items = items;
            _installed = installed;
            _winget = winget;
            _elements.Clear();
            int missing = 0;
            bool conseilles = false;
            var regler = new List<string>();
            for (int i = 0; i < items.Count; i++)
            {
                LibScan.LibItem it = items[i];
                bool here = installed[i];
                bool hi = _highlight != null && Array.IndexOf(_highlight, it.WingetId) >= 0;
                if (hi) conseilles = true;
                if (!here && it.Essential) missing++;
                if (ARegler(it.WingetId)) regler.Add(LibScan.ShortName(it));
                _elements.Add(new RangementApplis.Element
                {
                    Id = it.WingetId, Nom = it.Name, Pourquoi = it.Why, Essentiel = it.Essential, Installe = here, Conseille = hi
                });
                // Coché d'avance, à l'ouverture seulement : bibliothèque essentielle ou outil conseillé absent.
                if (_premier && !here && (it.Essential || hi)) _coches.Add(it.WingetId);
                if (!_premier && here) _coches.Remove(it.WingetId);
            }
            _summary.Text = (missing == 0
                ? "Toutes les bibliothèques de jeu essentielles sont présentes. ✔"
                : Lexique.Compte(missing, "bibliothèque essentielle manquante") + ", cause classique des jeux qui ne se lancent pas.")
                + (regler.Count > 0 ? "   À configurer : " + string.Join(", ", regler.ToArray()) + "." : "")
                + (winget == null ? "   winget absent : installe « App Installer » depuis le Microsoft Store." : "");

            if (_premier)
            {
                if (conseilles) _vues.Items.Add(RangementApplis.Conseilles);
                foreach (RangementApplis.Categorie c in RangementApplis.Categories) _vues.Items.Add(c.Nom);
                _vues.Items.Add(RangementApplis.Installes);
                _vues.Items.Add(RangementApplis.Tout);
                _premier = false;
                // Une recherche tapée pendant l'analyse porte sur tout ; sinon la première vue.
                _vues.SelectedIndex = _cherche.Text.Trim().Length > 0 ? _vues.Items.Count - 1 : 0;
            }
            else Montre();
            _vues.Invalidate();
            SetBusy(false);
        }

        // Double-clic sur un outil DÉJÀ installé -> l'ouvrir depuis l'app (cycle natif).
        private void OnListDoubleClick(object sender, EventArgs e)
        {
            var ligne = _list.SelectedItem as Ligne;
            if (ligne == null) return;
            // Deux clics rapides sur la case la cochent puis la décochent : ils n'ouvrent rien.
            if (sender == _list && _list.PointToClient(Cursor.Position).X < LargeurCase) return;
            LibScan.LibItem it = _items[ligne.I];
            bool here = false; try { here = it.Installed(); } catch { }
            if (!here) { if (sender == _list) Bascule(_list.SelectedIndex); return; }   // absent : le double-clic coche
            if (!LibScan.TryLaunch(it))
                MessageBox.Show(this, it.Name + " est installé mais introuvable automatiquement — ouvre-le depuis le menu Démarrer.",
                    "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private bool WingetLa()
        {
            if (_winget != null) return true;
            MessageBox.Show(this,
                "winget est introuvable sur ce PC.\n\nInstalle « App Installer » (gratuit, Microsoft) depuis le "
                + "Microsoft Store, puis relance l'analyse.",
                "winget requis", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        /// <summary>Élément de la ligne sélectionnée (surlignée, pas seulement cochée) ; -1 avec un message sinon.</summary>
        private int Selection()
        {
            var ligne = _list.SelectedItem as Ligne;
            if (ligne != null) return ligne.I;
            MessageBox.Show(this, "Clique d'abord sur une ligne de la liste.", "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return -1;
        }

        // Fiche de l'appli : version, éditeur, description, licence, lus par « winget show ».
        private void OnFiche(object sender, EventArgs e)
        {
            int i = Selection();
            if (i < 0 || !WingetLa()) return;
            LibScan.LibItem it = _items[i];
            string winget = _winget, args = FicheAppli.ArgsFiche(it.WingetId);
            SetBusy(true);
            _summary.Text = "Lecture de la fiche de " + it.Name + "...";
            Task.Run(() =>
            {
                string fiche = FicheAppli.Nettoie(LibScan.Lit(winget, args, 30000), it.WingetId);
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        SetBusy(false);
                        _summary.Text = "";
                        MessageBox.Show(this, fiche.Length > 0 ? fiche : "Fiche indisponible (pas de connexion, ou winget n'a pas répondu en 30 s).",
                            it.Name, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }));
                }
                catch { }
            });
        }

        // Configuration : ce qu'ONYX peut régler (relu après écriture, retirable), et ce qui reste à l'utilisateur.
        private void OnConfigure(object sender, EventArgs e)
        {
            int i = Selection();
            if (i < 0) return;
            LibScan.LibItem it = _items[i];
            string id = it.WingetId, nom = LibScan.ShortName(it);
            ConfigOutils.Fiche fiche = ConfigOutils.De(id);
            if (fiche == null) return;
            SetBusy(true);
            Task.Run(() =>
            {
                ConfigOutilsMachine.Etat etat = ConfigOutilsMachine.Lire(id);
                bool retirable = ConfigOutilsMachine.PeutRetirer(id);
                try { BeginInvoke((Action)(() => { SetBusy(false); ProposeConfig(nom, fiche, etat, retirable); })); } catch { }
            });
        }

        private void ProposeConfig(string nom, ConfigOutils.Fiche fiche, ConfigOutilsMachine.Etat etat, bool retirable)
        {
            string id = fiche.Id, action = ConfigOutilsMachine.Action(id);
            bool aFaire = etat == ConfigOutilsMachine.Etat.AFaire, git = etat == ConfigOutilsMachine.Etat.ManqueGit;
            string texte = aFaire ? "ONYX peut le faire pour toi" + (ConfigOutilsMachine.Facultatif(id) ? " (facultatif)" : "") + " :\n" + action + "\n\n"
                : git ? "Il manque Git for Windows, dont Yazi a besoin sous Windows pour reconnaître les fichiers.\n\n"
                : etat == ConfigOutilsMachine.Etat.Fait ? "✔ Réglage en place, relu à l'instant sur ce PC.\n\n" : "";
            texte += "À savoir ou à faire par toi :\n  • " + string.Join("\n  • ", fiche.Etapes);
            string question = aFaire ? "Configurer maintenant ?" : git ? "Installer Git for Windows et configurer " + nom + " maintenant ?"
                : retirable ? "Retirer le réglage posé par ONYX ?" : fiche.Page != null ? "Ouvrir la page de réglage de " + nom + " ?" : null;
            if (question == null) { MessageBox.Show(this, texte, "Configurer " + nom, MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            if (git && !WingetLa()) return;
            if (MessageBox.Show(this, texte + "\n\n" + question, "Configurer " + nom, MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                    retirable ? MessageBoxDefaultButton.Button2 : MessageBoxDefaultButton.Button1) != DialogResult.Yes) return;
            if (!aFaire && !git && !retirable)
            {
                if (!ConfigOutilsMachine.OuvrePage(fiche)) MessageBox.Show(this, "Page impossible à ouvrir : " + fiche.Page, "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            string winget = _winget;
            SetBusy(true);
            _summary.Text = "Configuration de " + nom + "...";
            Task.Run(() =>
            {
                if (git) LibScan.Install(winget, ConfigOutilsMachine.Git, _log);
                bool ok = aFaire || git ? ConfigOutilsMachine.Configure(id, _log) : ConfigOutilsMachine.Retire(id, _log);
                Bilan("Configurer " + nom, ok);
            });
        }

        // Désinstallation d'une appli du catalogue : jamais une bibliothèque essentielle, toujours après confirmation.
        private void OnDesinstalle(object sender, EventArgs e)
        {
            int i = Selection();
            if (i < 0) return;
            LibScan.LibItem it = _items[i];
            bool here = i < _installed.Count && _installed[i];
            string refus = FicheAppli.Refus(it.Essential, here);
            if (refus != null)
            {
                MessageBox.Show(this, refus, it.Name, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (!WingetLa()) return;
            if (MessageBox.Show(this,
                    "Désinstaller « " + it.Name + " » de ce PC ?\n\nSes réglages et ses données peuvent partir avec lui. "
                    + "Tu pourras le réinstaller d'ici, mais pas retrouver ce qu'il aura effacé.",
                    "Désinstallation", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.OK)
                return;
            string winget = _winget, args = FicheAppli.ArgsDesinstalle(it.WingetId);
            SetBusy(true);
            _summary.Text = "Désinstallation en cours...";
            Task.Run(() =>
            {
                bool ok = LibScan.Uninstall(winget, it, args, _log);
                Bilan("Désinstallation", ok);
            });
        }

        private void OnInstall(object sender, EventArgs e)
        {
            var sel = new List<LibScan.LibItem>();
            foreach (LibScan.LibItem it in _items) if (_coches.Contains(it.WingetId)) sel.Add(it);
            if (sel.Count == 0)
            {
                MessageBox.Show(this, "Coche au moins un élément à installer.", "ONYX",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (_winget == null)
            {
                MessageBox.Show(this,
                    "winget est introuvable sur ce PC.\n\nInstalle « App Installer » (gratuit, Microsoft) depuis le "
                    + "Microsoft Store, puis relance l'analyse.",
                    "winget requis", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            var names = new List<string>();
            foreach (LibScan.LibItem it in sel) names.Add("  • " + it.Name);
            if (MessageBox.Show(this,
                    "Installer " + sel.Count + " élément(s) via winget (Microsoft) ?\n\n" + string.Join("\n", names.ToArray())
                    + "\n\nConnexion internet requise ; quelques minutes selon la taille.",
                    "Bibliothèques & applis", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
                return;

            SetBusy(true);
            _summary.Text = "Installation en cours...";
            string winget = _winget;
            Task.Run(() =>
            {
                LibScan.RefreshSource(winget, _log);   // index à jour (échec toléré)
                int ok = 0;
                foreach (LibScan.LibItem it in sel)
                    if (LibScan.Install(winget, it, _log)) ok++;
                _log("Bibliothèques & applis : " + ok + "/" + sel.Count + " installée(s).", ok == sel.Count ? 1 : 2);
                Bilan("Installation", ok == sel.Count);
            });
        }
    }

    /// <summary>Fenêtre des extensions de navigateur (voir <see cref="ExtensionsNavigateur"/>).</summary>
    internal static class ExtensionsNavigateurForm
    {
        public static bool Ouvre(string url)
        {
            if (!ExtensionsNavigateur.UrlSure(url)) return false;
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); return true; }
            catch { return false; }
        }

        public static void Montre(IWin32Window owner)
        {
            using (var f = new Form
            {
                Text = "ONYX — Extensions de navigateur pour joueurs", ClientSize = new Size(560, 96 + ExtensionsNavigateur.Liste.Length * 54),
                StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false, MinimizeBox = false, BackColor = Color.FromArgb(245, 246, 248), Font = new Font("Segoe UI", 9f),
                ShowInTaskbar = false
            })
            {
                f.Controls.Add(new Label
                {
                    Text = "ONYX n'installe rien dans ton navigateur : le lien ouvre la page officielle de l'extension, "
                         + "qui mène au magasin de Chrome, Firefox ou Edge.",
                    Location = new Point(18, 12), Size = new Size(524, 36), ForeColor = Color.FromArgb(60, 64, 72)
                });
                int y = 54;
                foreach (ExtensionsNavigateur.Extension e in ExtensionsNavigateur.Liste)
                {
                    var lien = new LinkLabel { Text = e.Nom, Location = new Point(18, y), AutoSize = true, Font = new Font("Segoe UI Semibold", 10f) };
                    string url = e.Url;
                    lien.AccessibleName = "Ouvrir la page officielle de " + e.Nom;
                    lien.LinkClicked += (s, a) =>
                    {
                        if (!Ouvre(url)) MessageBox.Show(f, "Impossible d'ouvrir " + url, "ONYX", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    };
                    f.Controls.Add(lien);
                    f.Controls.Add(new Label { Text = e.Pourquoi, Location = new Point(18, y + 22), Size = new Size(524, 20), ForeColor = Color.FromArgb(60, 64, 72) });
                    y += 54;
                }
                var fermer = new Button { Text = "Fermer", Location = new Point(462, y + 4), Size = new Size(80, 30), FlatStyle = FlatStyle.Flat, DialogResult = DialogResult.OK };
                f.Controls.Add(fermer); f.AcceptButton = fermer; f.CancelButton = fermer;
                try { Theme.Apply(f); } catch { }
                f.ShowDialog(owner);
            }
        }
    }
}
