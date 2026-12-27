using System;
using System.Collections.Generic;
using System.IO;
using System.Management;

namespace BTOptimizer
{
    /// <summary>Action corrective proposée à côté d'un constat.</summary>
    public enum FixKind { None, CleanDisk, Timer1ms, DisableVbs, OpenRestore, WindowsUpdate, DisableCoreSync, DisableSdm, DisplaySettings, BiosGuide, CleanJunk, ReapplyTweaks, DeviceManager, NvLatencySafe, AudioPanel, CleanPowerPlans, CbsReport, SettingsCrash, HyperviseurInfo,
        ServicesDeJeux, SecuriteWindows, CarteParAppli }

    /// <summary>Analyse l'état du système et produit des constats actionnables (niveau : 0 OK, 1 attention, 2 problème).</summary>
    internal static class Diagnostics
    {
        public class Finding
        {
            public int Level;
            public string Text;
            public FixKind Fix = FixKind.None;
            public string FixLabel = "";
            public Finding(int lvl, string t) { Level = lvl; Text = t; }
            public Finding(int lvl, string t, FixKind fix, string fixLabel) { Level = lvl; Text = t; Fix = fix; FixLabel = fixLabel; }
        }

        public static List<Finding> Run()
        {
            var f = new List<Finding>();

            // Espace disque — TOUS les disques fixes, pas seulement le disque système. Les jeux vivent
            // sur D:/E:/F: et c'est justement là que le manque de place fait le plus mal : sous ~10 %
            // de libre, un SSD voit son cache d'écriture fondre, le ramasse-miettes tourne en boucle
            // et le débit s'effondre à quelques Mo/s — chargements interminables et disque « à 100 % »
            // dans le Gestionnaire des tâches alors que rien de lourd ne tourne. Ne regarder que C:
            // laissait passer exactement ce cas-là.
            try
            {
                string sysRoot = (Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\").ToUpperInvariant();
                foreach (DriveInfo d in DriveInfo.GetDrives())
                {
                    try
                    {
                        if (d.DriveType != DriveType.Fixed || !d.IsReady) continue;
                        string root = d.RootDirectory.FullName;
                        bool isSystem = string.Equals(root.ToUpperInvariant(), sysRoot, StringComparison.Ordinal);
                        long freeGB = d.AvailableFreeSpace / 1000000000;
                        double pct = d.TotalSize > 0 ? 100.0 * d.AvailableFreeSpace / d.TotalSize : 100;
                        string who = isSystem ? "Disque système (" + root.TrimEnd('\\') + ")" : "Disque " + root.TrimEnd('\\');
                        string etat = freeGB + " Go libres, " + Math.Round(pct) + " %";

                        // Le disque système a besoin d'un matelas en valeur absolue (mises à jour,
                        // fichier d'échange, points de restauration) ; les disques de données, eux,
                        // ne souffrent que du pourcentage.
                        if (pct < 10 || (isSystem && freeGB < 20))
                            f.Add(new Finding(2, who + " presque plein (" + etat + ") — sous 10 % de libre, un SSD s'effondre : chargements lents et disque bloqué à 100 %.",
                                isSystem ? FixKind.CleanDisk : FixKind.CleanJunk, isSystem ? "Nettoyer" : "Trouver le poids mort"));
                        else if (pct < 15)
                            f.Add(new Finding(1, who + " se remplit (" + etat + ") — vise 15 % de libre pour garder ses performances.",
                                isSystem ? FixKind.CleanDisk : FixKind.CleanJunk, isSystem ? "Nettoyer" : "Trouver le poids mort"));
                        else
                            f.Add(new Finding(0, who + " : espace correct (" + etat + ")."));
                    }
                    catch { }
                }
            }
            catch { }

            // Type de disque
            HwProfile hw = Hardware.Detect();
            if (hw.AnyHdd)
                f.Add(new Finding(1, "Disque mécanique (HDD) présent — évite SysMain/Prefetch off dessus (l'auto-tune le gère)."));
            else if (hw.AllSsd)
                f.Add(new Finding(0, "Stockage 100 % SSD : tweaks disque sûrs."));

            // Vitesse RAM (XMP/EXPO)
            Sys.RamInfo ram = Sys.QueryRam();
            if (ram.SpeedRated > 0 && ram.SpeedRunning > 0 && ram.SpeedRunning < ram.SpeedRated - 50)
            {
                // Constat de niveau 2 quand la perte dépasse 20 % : sur un PC bridé par le processeur,
                // c'est LE gain gratuit le plus important (jusqu'à 10-20 % de FPS déjà payés). Le
                // profil se règle dans le firmware, donc aucune correction automatique n'est possible :
                // le bouton ouvre le guide BIOS pas-à-pas au lieu de laisser l'utilisateur sans issue.
                int perte = (int)Math.Round(100.0 * (ram.SpeedRated - ram.SpeedRunning) / ram.SpeedRated);
                f.Add(new Finding(perte >= 20 ? 2 : 1,
                    "RAM à " + ram.SpeedRunning + " MT/s au lieu des " + ram.SpeedRated + " MT/s de tes barrettes (−" + perte
                    + " %) — le profil XMP/EXPO n'est pas activé dans le BIOS : ce sont des FPS gratuits que tu as déjà payés.",
                    FixKind.BiosGuide, "Guide BIOS"));
            }
            else if (ram.SpeedRunning > 0)
                f.Add(new Finding(0, "RAM à sa vitesse nominale (" + ram.SpeedRunning + " MT/s)."));

            // Logiciel de carte mère coûteux en arrière-plan (logique et mesure dans ProblemesConnus).
            try
            {
                var noms = new List<string>();
                var chemins = new List<string>();
                foreach (System.Diagnostics.Process p in System.Diagnostics.Process.GetProcessesByName("GCC"))
                    using (p)
                    {
                        string chemin = null;
                        try { chemin = p.MainModule.FileName; } catch { }
                        noms.Add(p.ProcessName);
                        chemins.Add(chemin);
                    }
                string fond = ProblemesConnus.LogicielCarteMere(noms, chemins);
                if (fond != null) f.Add(new Finding(1, fond));
            }
            catch { }

            // Constats matériels sans correction automatique (logique dans ConstatsMateriel).
            try
            {
                var batterie = System.Windows.Forms.SystemInformation.PowerStatus.BatteryChargeStatus;
                bool portable = (batterie & System.Windows.Forms.BatteryChargeStatus.NoSystemBattery) == 0
                             && batterie != System.Windows.Forms.BatteryChargeStatus.Unknown;
                string canal = ConstatsMateriel.SimpleCanal(ram.Modules, ram.Emplacements, portable);
                if (canal != null) f.Add(new Finding(1, canal));
                string kits = ConstatsMateriel.KitsMelanges(ram.References, ram.Capacites);
                if (kits != null) f.Add(new Finding(1, kits));
            }
            catch { }
            try
            {
                // 2 = actif, 1 = coupé ; valeur absente = le pilote décide, on n'affirme rien.
                object mode = Sys.GetMachine(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode");
                bool? hags = Sys.IntEquals(mode, 2) ? true : Sys.IntEquals(mode, 1) ? false : (bool?)null;
                using (var s = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController"))
                    foreach (ManagementObject mo in s.Get())
                    {
                        string sansHags = ConstatsMateriel.HagsManquant(Convert.ToString(mo["Name"]), hags);
                        if (sansHags != null) { f.Add(new Finding(1, sansHags)); break; }
                    }
            }
            catch { }
            try
            {
                object ubr = Sys.GetMachine(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "UBR");
                string retard = ConstatsMateriel.WindowsEnRetard(Sys.QueryCpu().Name,
                    Environment.OSVersion.Version.Build, ubr == null ? 0 : Convert.ToInt32(ubr));
                if (retard != null) f.Add(new Finding(1, retard, FixKind.WindowsUpdate, "Windows Update"));
                string fin = SupportWindows.Constat(Environment.OSVersion.Version.Build,
                    ubr == null ? 0 : Convert.ToInt32(ubr), Sys.Cible.Edition, DateTime.Today);
                if (fin != null) f.Add(new Finding(2, fin, FixKind.WindowsUpdate, "Windows Update"));
                string souris = ProblemesConnus.SourisSaccadee(Environment.OSVersion.Version.Build,
                    ubr == null ? 0 : Convert.ToInt32(ubr));
                if (souris != null) f.Add(new Finding(1, souris, FixKind.WindowsUpdate, "Windows Update"));
                string saisie = ProblemesConnus.SaisieCoupee(Environment.OSVersion.Version.Build,
                    Sys.GetServiceStart("TabletInputService"));
                if (saisie != null) f.Add(new Finding(2, saisie));
                // Problème connu : mise à jour Windows précise + pilote trop ancien.
                GpuDrv gd = GpuDriver();
                string connu = gd == null ? null : ProblemesConnus.Constat(Environment.OSVersion.Version.Build,
                    ubr == null ? 0 : Convert.ToInt32(ubr), gd.Name, gd.Version);
                if (connu != null) f.Add(new Finding(2, connu));
                string ecritures = gd == null ? null : ProblemesConnus.EcrituresNvidia(gd.Name, gd.Version);
                if (ecritures != null) f.Add(new Finding(2, ecritures));
                string videoAmd = gd == null ? null : ProblemesConnus.VideoAmd(gd.Name, VersionAdrenalin());
                if (videoAmd != null) f.Add(new Finding(1, videoAmd));
                // Shaders précompilés (Advanced Shader Delivery) : Windows 24H2 et pilote minimum.
                int build = Environment.OSVersion.Version.Build;
                string gpuNom = gd == null ? null : gd.Name;
                string asdWin = ShadersPrecompiles.WindowsTropAncien(build, gpuNom);
                if (asdWin != null) f.Add(new Finding(1, asdWin, FixKind.WindowsUpdate, "Windows Update"));
                string asdPil = gd == null ? null : ShadersPrecompiles.PiloteTropAncien(build, gd.Name, gd.Version,
                    ShadersPrecompiles.CarteEligible(gd.Name) == "amd" ? VersionAdrenalin() : null);
                if (asdPil != null) f.Add(new Finding(1, asdPil));
                // Mode Xbox : mémoire libérée sur les PC où elle compte (aucun FPS promis).
                string xbox = ModeXbox.Conseil(NativeMem.TotalPhysMB(), NomsCartes(), build,
                    ubr == null ? 0 : Convert.ToInt32(ubr));
                if (xbox != null) f.Add(new Finding(1, xbox));
            }
            catch { }
            // Ryzen X3D à deux CCD : ce qui empêche le pilote AMD de garer le CCD sans V-Cache.
            try
            {
                string cpu = Sys.QueryCpu().Name;
                if (ConstatsMateriel.X3DDeuxCcd(cpu))
                {
                    bool? pilote = null;
                    try
                    {
                        using (var s = new ManagementObjectSearcher("SELECT Name FROM Win32_SystemDriver WHERE Name = 'amd3dvcache'"))
                            pilote = s.Get().Count > 0;
                    }
                    catch { }
                    string plan = null;
                    if (Sys.UltimateActive()) plan = "Performances ultimes";
                    else if (string.Equals(Sys.GetActiveSchemeGuid(), "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", StringComparison.OrdinalIgnoreCase))
                        plan = "Performances élevées";
                    // Absent = mode Jeu actif (valeur par défaut de Windows 10 et 11).
                    bool modeJeuCoupe = Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\GameBar", "AutoGameModeEnabled"), 0);
                    // Stratégie posée par gamedvr_off ou gamedvr_policy_off : coupe la Game Bar
                    // par laquelle Windows reconnaît les jeux pour le pilote AMD.
                    bool dvrCoupe = Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR"), 0);
                    string x3d = ConstatsMateriel.X3DSansParcage(cpu, pilote, plan, modeJeuCoupe, dvrCoupe);
                    if (x3d != null) f.Add(new Finding(1, x3d));
                }
            }
            catch { }
            // BIOS de plus d'un an sur AM5 : conseil seulement.
            try
            {
                DateTime? dateBios = null;
                using (var s = new ManagementObjectSearcher("SELECT ReleaseDate FROM Win32_BIOS"))
                    foreach (ManagementObject mo in s.Get())
                    {
                        string d = Convert.ToString(mo["ReleaseDate"]);
                        DateTime lu;
                        if (d != null && d.Length >= 8 && DateTime.TryParseExact(d.Substring(0, 8), "yyyyMMdd",
                                System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out lu))
                            dateBios = lu;
                        break;
                    }
                string bios = ConstatsMateriel.BiosAncienAm5(Sys.QueryCpu().Name, dateBios, DateTime.Now);
                if (bios != null) f.Add(new Finding(0, bios));
            }
            catch { }
            // Touches filtres actives : seule option d'accessibilité qui retarde le clavier. Signalée, jamais coupée.
            try
            {
                string filtres = ClavierJeu.ConstatFiltresSession();
                if (filtres != null) f.Add(new Finding(1, filtres));
            }
            catch (Exception ex) { JournalTechnique.Echec("Diagnostics.TouchesFiltres", ex); }
            // Microcode Intel de 13e et 14e génération : lecture du registre, sans effet sur les autres.
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
                {
                    string microcode = k == null ? null : ConstatsMateriel.MicrocodeIntel(k.GetValue("ProcessorNameString") as string,
                        k.GetValue("Identifier") as string, k.GetValue("Update Revision") as byte[]);
                    if (microcode != null) f.Add(new Finding(2, microcode, FixKind.BiosGuide, "Guide BIOS"));
                }
            }
            catch { } // constat facultatif : le reste du diagnostic continue
            // Certificats Secure Boot de 2023.
            try
            {
                const string sb = @"SYSTEM\CurrentControlSet\Control\SecureBoot\";
                using (Microsoft.Win32.RegistryKey etat = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(sb + "State"))
                using (Microsoft.Win32.RegistryKey maj = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(sb + "Servicing"))
                {
                    object actif = etat == null ? null : etat.GetValue("UEFISecureBootEnabled");
                    object err = maj == null ? null : maj.GetValue("UEFICA2023Error");
                    string certificats = maj == null ? null : ConstatsMateriel.CertificatsDemarrage(actif is int && (int)actif == 1,
                        maj.GetValue("UEFICA2023Status") as string, err is int ? (long)(uint)(int)err : (long?)null);
                    if (certificats != null) f.Add(new Finding(1, certificats, FixKind.WindowsUpdate, "Windows Update"));
                }
            }
            catch { } // constat facultatif : le reste du diagnostic continue
            // Disque qui cesse de répondre (événement 129) : cause de blocages que le SMART ne montre pas.
            try
            {
                string blocages = BlocagesDisqueMachine.Constat();
                if (blocages != null) f.Add(new Finding(2, blocages));
            }
            catch (Exception ex) { JournalTechnique.Echec("Diagnostics.BlocagesDisque", ex); }
            // Traces de guides « optimisation » : cache d'écriture coupé, version de Windows retenue.
            try
            {
                string cache = TracesGuidesMachine.CacheCoupe();
                if (cache != null) f.Add(new Finding(1, cache, FixKind.DeviceManager, "Gestionnaire de périphériques"));
            }
            catch (Exception ex) { JournalTechnique.Echec("Diagnostics.CacheEcriture", ex); }
            try
            {
                string figee = TracesGuidesMachine.VersionFigee();
                if (figee != null) f.Add(new Finding(1, figee));
            }
            catch (Exception ex) { JournalTechnique.Echec("Diagnostics.VersionFigee", ex); }
            // Réglages de Windows qui gênent un jeu : démarrage, sauvegardes, Game Pass, carte utilisée, micro.
            try
            {
                string gene = ConstatsJeuxMachine.ModeTest();
                if (gene != null) f.Add(new Finding(2, gene));
            }
            catch (Exception ex) { JournalTechnique.Echec("Diagnostics.ModeTest", ex); }
            try
            {
                string gene = ConstatsJeuxMachine.DossiersProteges();
                if (gene != null) f.Add(new Finding(1, gene, FixKind.SecuriteWindows, "Sécurité Windows"));
            }
            catch (Exception ex) { JournalTechnique.Echec("Diagnostics.DossiersProteges", ex); }
            try
            {
                string gene = ConstatsJeuxMachine.ServicesDeJeux();
                if (gene != null) f.Add(new Finding(1, gene, FixKind.ServicesDeJeux, "Microsoft Store"));
            }
            catch (Exception ex) { JournalTechnique.Echec("Diagnostics.ServicesDeJeux", ex); }
            try
            {
                string compat, carte;
                ConstatsJeuxMachine.ReglagesParJeu(out compat, out carte);
                if (compat != null) f.Add(new Finding(1, compat));
                if (carte != null) f.Add(new Finding(1, carte, FixKind.CarteParAppli, "Régler la carte"));
            }
            catch (Exception ex) { JournalTechnique.Echec("Diagnostics.ReglagesParJeu", ex); }
            try
            {
                string gene = ConstatsJeuxMachine.MicroBluetooth();
                if (gene != null) f.Add(new Finding(1, gene, FixKind.AudioPanel, "Panneau Son"));
            }
            catch (Exception ex) { JournalTechnique.Echec("Diagnostics.MicroBluetooth", ex); }
            // Carte NVIDIA : Resizable BAR (taille BAR1 lue par nvidia-smi) et Reflex dans Fortnite.
            try
            {
                GpuDrv carte = GpuDriver();
                if (carte != null && carte.Name.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    string smi = Sys.Sys32("nvidia-smi.exe");
                    if (System.IO.File.Exists(smi))
                    {
                        string rebar = ConstatsMateriel.ReBarCoupe(carte.Name, ConstatsMateriel.Bar1Mio(Sys.Run(smi, "-q -d MEMORY", 5000).Output));
                        if (rebar != null) f.Add(new Finding(0, rebar));
                    }
                    string ini = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        @"FortniteGame\Saved\Config\WindowsClient\GameUserSettings.ini");
                    if (System.IO.File.Exists(ini))
                    {
                        string texte;
                        using (var fs = new System.IO.FileStream(ini, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite | System.IO.FileShare.Delete))
                        using (var sr = new System.IO.StreamReader(fs))
                            texte = sr.ReadToEnd();
                        string reflex = ConstatsMateriel.ReflexCoupeFortnite(carte.Name, ConstatsMateriel.ReflexFortnite(texte));
                        if (reflex != null) f.Add(new Finding(1, reflex));
                    }
                }
            }
            catch { }
            // Reflex / Anti-Lag 2 coupés dans d'autres jeux (fichiers de réglages, lecture seule).
            try
            {
                GpuDrv carte = GpuDriver();
                string gpu = carte == null ? null : carte.Name;
                if (ReflexJeux.Marque(gpu) != null)
                {
                    string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                    string ow = LitPartage(System.IO.Path.Combine(docs, @"Overwatch\Settings\Settings_v0.ini"));
                    string bf = LitPartage(System.IO.Path.Combine(docs, @"Battlefield 6\settings\PROFSAVEbf6mp_profile"));
                    string cod = LitPartage(System.IO.Path.Combine(docs, @"Call of Duty BO6\players\s.1.0.cod24.txt0"));
                    string[] constats =
                    {
                        ReflexJeux.Constat("Overwatch", gpu, ReflexJeux.OverwatchReflex(ow), null, null),
                        ReflexJeux.Constat("Battlefield 6", gpu, ReflexJeux.Battlefield6Reflex(bf),
                            ReflexJeux.Battlefield6AntiLag(bf), "AMD Low Latency"),
                        ReflexJeux.Constat("Black Ops 6", gpu, ReflexJeux.Bo6Reflex(cod),
                            ReflexJeux.Bo6AntiLag2(cod), "AMD Anti-Lag 2"),
                    };
                    foreach (string c in constats) if (c != null) f.Add(new Finding(1, c));
                }
            }
            catch { }
            // Plafond FPS réellement atteignable (V-Sync pilote + G-SYNC + Reflex, rafraîchissement).
            try { foreach (string c in CoherenceOverwatch()) f.Add(new Finding(1, c)); }
            catch { }

            // « SERVICE HÔTE » QUI CONSOMME : on nomme le service, pas le conteneur. Dire
            // « svchost mange du CPU » n'aide personne — c'est un conteneur, et c'est le service
            // qu'il héberge qui travaille.
            try
            {
                SvcHost.Groupe g = SvcHost.PlusGourmand(SvcHost.Mesure(800));
                string sv = SvcHost.Verdict(g, 6.0);
                if (sv != null)
                    f.Add(new Finding(SvcHost.EstTravailLegitime(g.Services) ? 0 : 1, sv));
            }
            catch { }

            // LOGICIELS QUI INTERROGENT LES CAPTEURS — sur une machine dont les réglages sont
            // déjà faits, c'est ce qui reste, et aucun réglage ne peut le compenser.
            try
            {
                var sondes = SondesMaterielles.EnCours();
                string ts = SondesMaterielles.Texte(sondes);
                if (ts != null) f.Add(new Finding(SondesMaterielles.Niveau(sondes.Count), ts));
            }
            catch { }

            // PÉRIPHÉRIQUE EN PANNE — la première chose à regarder devant des saccades.
            //
            // Un appareil dont le pilote a échoué à démarrer, ou qui se dispute une ressource avec
            // un autre, ne se contente pas de « ne pas marcher » : son pilote peut réessayer en
            // boucle et monopoliser un cœur en interruption. C'est une des causes les plus
            // fréquentes de latence DPC, et l'une des rares qui se voient d'un coup d'œil.
            //
            // ONYX savait déjà les détecter — mais seulement dans une fenêtre qu'il fallait penser
            // à ouvrir. Le constat remonte maintenant tout seul dans le diagnostic.
            try
            {
                var soucis = DeviceInfo.Problems(DeviceInfo.ListAll());
                if (soucis != null && soucis.Count > 0)
                {
                    string liste = "";
                    for (int i = 0; i < soucis.Count && i < 3; i++)
                        liste += (liste.Length > 0 ? ", " : "") + soucis[i].Name;
                    if (soucis.Count > 3) liste += "…";
                    f.Add(new Finding(1, soucis.Count + " périphérique(s) en panne (" + liste
                        + ") — un pilote qui échoue peut réessayer en boucle et monopoliser un cœur, "
                        + "ce qui se voit en saccades audio et vidéo.",
                        FixKind.DeviceManager, "Voir les périphériques"));
                }
            }
            catch { }

            // Wi-Fi alors qu'une prise Ethernet dort derrière la machine : le gain de latence le
            // plus net, et le seul qui ne se règle pas dans un menu — il se branche.
            try
            {
                LienReseau.Etat lien = LienReseau.Lire();
                string verdict = LienReseau.Verdict(lien);
                if (verdict != null) f.Add(new Finding(1, verdict, FixKind.DeviceManager, "Gestionnaire de périphériques"));
                else if (lien.FilaireActif) f.Add(new Finding(0, "Connexion filaire active — pas de gigue Wi-Fi."));

                // QUALITÉ du lien radio. « Tu es en Wi-Fi » ne suffit pas : un lien à 93 % sur
                // 5 GHz et un lien à 35 % sur 2,4 GHz saturé n'ont rien à voir. Et quand le lien
                // est bon, on le dit — pour cesser de chercher de ce côté.
                if (lien.SansFilActif)
                {
                    WifiLink.Etat radio = WifiLink.Lire();
                    string vw = WifiLink.Verdict(radio);
                    if (vw != null) f.Add(new Finding(WifiLink.Niveau(radio), vw));
                }
            }
            catch { }

            // Cartes réseau apparues APRÈS l'application du réglage anti-Nagle : elles ne l'ont pas.
            try
            {
                string nagle = NagleGuard.Texte(NagleGuard.Inventaire());
                if (nagle != null) f.Add(new Finding(1, nagle, FixKind.ReapplyTweaks, "Réappliquer"));
            }
            catch { }

            // Âge du pilote GPU
            int days = GpuDriverAgeDays();
            if (days > 270)
                f.Add(new Finding(1, "Pilote GPU ancien (~" + Math.Max(1, days / 30) + " mois) — une mise à jour peut améliorer perfs et stabilité.", FixKind.WindowsUpdate, "Windows Update"));
            else if (days >= 0)
                f.Add(new Finding(0, "Pilote GPU récent (~" + days + " jour(s))."));

            // Intégrité mémoire (VBS/HVCI)
            object hvci = Sys.GetMachine(@"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled");
            if (Sys.IntEquals(hvci, 1))
            {
                // Activée d'office depuis octobre 2026 là où rien n'était réglé ; jamais sur un PC où
                // elle avait été coupée. Le texte dit laquelle des deux situations, et laisse le choix.
                bool parOnyx = TweakDrift.Load().Exists(e => IntegriteMemoire.AvisSepare(e.Id));
                f.Add(new Finding(1, IntegriteMemoire.Constat(true, parOnyx), FixKind.DisableVbs, "Désactiver"));
            }

            // L'hyperviseur qui tourne SANS que HVCI soit actif : le test ci-dessus le ratait
            // entièrement. Sur une machine où WSL2 ou Docker a été installé, c'est la « Plateforme
            // de machine virtuelle » qui démarre l'hyperviseur au boot — les clés de registre VBS
            // n'y changent rien, et Windows continue de s'exécuter au-dessus de lui.
            try
            {
                Hyperviseur.Etat hv = Hyperviseur.Lire();
                if (hv.HyperviseurActif && !Sys.IntEquals(hvci, 1))
                {
                    // Niveau 2 seulement quand il ne rend RIEN : payer pour une protection réelle
                    // est un choix défendable, payer pour rien ne l'est pas.
                    bool pure = Hyperviseur.CouteSansRienRendre(hv.HyperviseurActif, hv.ServicesEnCours);
                    f.Add(new Finding(pure ? 2 : 1, Hyperviseur.Explique(hv), FixKind.HyperviseurInfo,
                        "Comprendre"));
                }
            }
            catch { }

            // Samsung CoreSync (synchro d'éclairage des moniteurs Odyssey) — capture
            // l'écran en continu : cause connue de saccades / pertes de FPS en jeu.
            try
            {
                CoreSyncCheck.Status cs = CoreSyncCheck.Probe();
                string mon = cs.SamsungMonitor != null ? " (écran " + cs.SamsungMonitor + ")" : "";
                if (cs.Running > 0)
                    f.Add(new Finding(1, "Samsung CoreSync tourne en fond" + mon + " — la synchro d'éclairage capture l'écran en continu : saccades et pertes de FPS en jeu.", FixKind.DisableCoreSync, "Désactiver"));
                else if (cs.StartupEnabled)
                    f.Add(new Finding(1, "Samsung CoreSync démarre avec Windows" + mon + " — source connue de saccades en jeu ; il reviendra au prochain redémarrage.", FixKind.DisableCoreSync, "Désactiver"));
                else if (cs.Installed)
                    f.Add(new Finding(0, "Samsung CoreSync présent mais inactif" + mon + " : aucun impact."));
                else if (cs.SamsungMonitor != null)
                    f.Add(new Finding(0, "Écran Samsung détecté (" + cs.SamsungMonitor + "), logiciel CoreSync absent : OK. Saccades liées à l'éclairage ? Désactive CoreSync dans le menu du moniteur (Jeu → Éclairage Core)."));
            }
            catch { }

            // Samsung Display Manager + service MAPT — appli compagnon inutile pour
            // CoreSync (l'éclairage est calculé par le moniteur) ; MAPT = pont réseau
            // B2B via la prise LAN du moniteur, sans intérêt à la maison.
            try
            {
                SdmCheck.Status sd = SdmCheck.Probe();
                if (sd.MaptRunning || sd.MaptInstalled)
                    f.Add(new Finding(1, "Service Samsung MAPT " + (sd.MaptRunning ? "actif" : "installé") + " (pont réseau B2B via le moniteur) — inutile à la maison, à désactiver.", FixKind.DisableSdm, "Désactiver"));
                else if (sd.Running > 0)
                    f.Add(new Finding(1, "Samsung Display Manager tourne en fond — inutile pour CoreSync (géré par l'écran) ; un logiciel de fond en moins = moins de saccades.", FixKind.DisableSdm, "Désactiver"));
                else if (sd.StartupEnabled)
                    f.Add(new Finding(1, "Samsung Display Manager démarre avec Windows — inutile pour CoreSync (géré par l'écran).", FixKind.DisableSdm, "Désactiver"));
                else if (sd.Installed)
                    f.Add(new Finding(0, "Samsung Display Manager présent mais inactif : aucun impact."));
            }
            catch { }

            // Résolution du timer
            double t = Native.CurrentTimerMs();
            if (t > 1.2)
                f.Add(new Finding(1, "Timer système à " + t.ToString("0.0") + " ms — force 1 ms pour plus de réactivité.", FixKind.Timer1ms, "Forcer 1 ms"));
            else if (t > 0)
                f.Add(new Finding(0, "Timer système à " + t.ToString("0.0") + " ms."));

            // Écrans sous leur fréquence maximale (gros levier d'input lag, souvent oublié)
            try
            {
                foreach (DisplayInfo.DisplayMode d in DisplayInfo.Query())
                {
                    if (d.BelowMax)
                        f.Add(new Finding(1,
                            "Écran " + d.Name + (d.Primary ? " (principal)" : "") + " à " + d.CurrentHz
                            + " Hz alors qu'il supporte " + d.MaxHz + " Hz en " + d.Width + "×" + d.Height
                            + " — règle-le au maximum.", FixKind.DisplaySettings, "Régler l'écran"));
                    else
                        f.Add(new Finding(0, "Écran " + d.Name + (d.Primary ? " (principal)" : "")
                            + " à " + d.CurrentHz + " Hz (max " + d.MaxHz + " Hz : OK)."));
                }
            }
            catch { }

            // Réglages ONYX annulés par Windows. Une mise à jour de fonctionnalité, une
            // réinstallation de pilote graphique ou un autre « optimiseur » remettent
            // silencieusement des valeurs par défaut : l'utilisateur croit son PC réglé alors que
            // la moitié des optimisations est retombée, et il cherche la perte d'images ailleurs.
            try
            {
                List<TweakDrift.Drifted> drift = TweakDrift.Detect();
                if (drift.Count > 0)
                {
                    string quand = "";
                    DateTime plus = DateTime.MinValue;
                    foreach (var d in drift) if (d.When > plus) plus = d.When;
                    if (plus != DateTime.MinValue) quand = ", appliqué(s) le " + plus.ToString("dd/MM/yyyy");
                    f.Add(new Finding(drift.Count >= 5 ? 2 : 1,
                        drift.Count + " réglage(s) ONYX ont été ANNULÉS par Windows" + quand
                        + " — souvent après une mise à jour ou une réinstallation de pilote.",
                        FixKind.ReapplyTweaks, "Ré-appliquer"));
                }
            }
            catch { }

            // Profil pilote NVIDIA « Ultra faible latence » posé par ONYX alors que la machine est
            // limitée par le PROCESSEUR. Ultra + 1 image pré-rendue suppriment la file d'attente de
            // rendu — or c'est ce tampon qui absorbe les à-coups du CPU. Sur une machine limitée par
            // le processeur, l'app faisait donc PERDRE des images en croyant gagner de la latence :
            // GPU qui traîne à 40 % pendant que le CPU sature, et des chutes brutales à chaque pic.
            try
            {
                NvProfile.Kind pose; DateTime posele;
                if (NvProfile.Applique(out pose, out posele) && pose == NvProfile.Kind.Ultra)
                {
                    double cpuAvg, gpuAvg; DateTime quand;
                    bool mesure = Bottleneck.LastMeasure(out cpuAvg, out gpuAvg, out quand);
                    string le = posele == DateTime.MinValue ? "" : " (appliqué le " + posele.ToString("dd/MM/yyyy") + ")";
                    if (mesure && NvProfile.UltraNocif(cpuAvg, gpuAvg))
                        f.Add(new Finding(2,
                            "Profil NVIDIA « Ultra faible latence »" + le + " alors que ta machine est limitée par le PROCESSEUR "
                            + "(CPU " + Math.Round(cpuAvg) + " %, GPU " + Math.Round(gpuAvg) + " % en jeu) — il supprime la file de rendu "
                            + "qui amortit les à-coups du CPU : tu perds des images et tu prends des chutes brutales.",
                            FixKind.NvLatencySafe, "Profil sûr"));
                    else if (!mesure)
                        f.Add(new Finding(1,
                            "Profil NVIDIA « Ultra faible latence »" + le + " : bénéfique seulement si ta carte graphique travaille à fond. "
                            + "Si c'est ton processeur qui limite, il te COÛTE des images. Lance la mesure « qui me limite ? » en jeu pour trancher.",
                            FixKind.NvLatencySafe, "Profil sûr"));
                }
            }
            catch { }

            // Écran virtuel actif (Parsec, spacedesk, Sunshine…). Ces cartes graphiques factices
            // restent branchées longtemps après qu'on a cessé de s'en servir : le jeu peut se
            // retrouver rendu dessus (donc recomposé au lieu d'aller droit à l'écran), et elles
            // sont une cause connue d'erreurs de pilote à répétition et de saccades.
            try
            {
                foreach (string v in VirtualDisplays())
                    f.Add(new Finding(1, "Écran virtuel actif : « " + v + " » — un jeu lancé dessus perd des images, "
                        + "et ces cartes factices provoquent des erreurs de pilote à répétition. Désactive-la si tu ne joues pas à distance.",
                        FixKind.DeviceManager, "Gestionnaire"));
            }
            catch { }

            // Une page des Paramètres Windows qui plante. Le journal d'événements ne donne qu'une
            // enveloppe (0xc000027b) ; le motif réel est dans le vidage mémoire, et il désigne
            // souvent un service désactivé par un « optimiseur » — le nôtre compris.
            try
            {
                SettingsCrash.Rapport rc = SettingsCrash.DernierRapport();
                if (rc != null)
                {
                    List<SettingsCrash.Suspect> sus = SettingsCrash.SuspectsMachine(rc);
                    string quoi = "Une page des Paramètres Windows plante (" + rc.Page + ")";
                    if (sus.Count > 0)
                        f.Add(new Finding(2, quoi + " — un service désactivé est en cause. ONYX sait lequel et peut le "
                            + "réparer sans annuler tes optimisations.", FixKind.SettingsCrash, "Enquêter"));
                    else
                        f.Add(new Finding(1, quoi + " — ONYX a lu la cause exacte dans le rapport de plantage.",
                            FixKind.SettingsCrash, "Voir la cause"));
                }
            }
            catch { }

            // Réparations Windows restées en échec. « Windows Resource Protection a trouvé des
            // fichiers endommagés mais n'a pas pu en réparer certains » : le message s'arrête là et
            // l'utilisateur relance SFC en boucle. La raison est écrite dans CBS.log — on la lit.
            try
            {
                List<CbsLog.Constat> cbs = CbsLog.AnalyseMachine();
                if (CbsLog.Grave(cbs))
                    f.Add(new Finding(2, "Le journal de réparation de Windows signale des fichiers système que SFC "
                        + "n'a PAS pu réparer — relancer SFC seul n'y changera rien tant que l'image n'est pas restaurée.",
                        FixKind.CbsReport, "Voir la cause"));
            }
            catch { }

            // Latence audio : deux réglages coûtent réellement des millisecondes. On ne signale que
            // ce qui est EXPLICITEMENT mauvais dans le registre — une valeur absente signifie que
            // Windows applique son défaut, ce qui ne prouve rien et ne mérite pas d'alerte.
            try
            {
                List<AudioLatency.Sortie> sorties = AudioLatency.Sorties();
                List<AudioLatency.Sortie> excl = AudioLatency.ExclusifRefuse(sorties);
                if (excl.Count > 0)
                    f.Add(new Finding(1, "Mode exclusif refusé sur " + AudioLatency.Noms(excl, 2)
                        + " — une application (jeu, logiciel audio) ne peut pas parler directement à la carte son : "
                        + "tout repasse par le mélangeur de Windows.", FixKind.AudioPanel, "Panneau Son"));
                List<AudioLatency.Sortie> amel = AudioLatency.AmeliorationsActives(sorties);
                if (amel.Count > 0)
                    f.Add(new Finding(1, "Améliorations audio actives sur " + AudioLatency.Noms(amel, 2)
                        + " — chaque effet (égalisation, spatialisation, réduction de bruit) est un calcul de plus "
                        + "avant la sortie du son.", FixKind.AudioPanel, "Panneau Son"));
            }
            catch { }

            // Plans d'alimentation en double : chaque script « boost » qui fait un
            // powercfg -duplicatescheme en crée un de plus, même nom, GUID différent. Sans gravité
            // pour les performances, mais on ne sait plus lequel on règle.
            try
            {
                List<PowerPlans.Plan> doublons = PowerPlans.Doublons(PowerPlans.Lister());
                if (doublons.Count > 0)
                    f.Add(new Finding(1, doublons.Count + " plan(s) d'alimentation en double — laissés par des scripts "
                        + "d'optimisation successifs. Le plan actif et ceux de Windows ne sont pas concernés.",
                        FixKind.CleanPowerPlans, "Nettoyer"));
            }
            catch { }

            // Restauration système
            try
            {
                object srDisabled = Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Windows NT\SystemRestore", "DisableSR");
                if (Sys.IntEquals(srDisabled, 1))
                    f.Add(new Finding(1, "La restauration système semble désactivée — active-la pour pouvoir revenir en arrière.", FixKind.OpenRestore, "Ouvrir"));
            }
            catch { }

            return f;
        }

        // Cartes graphiques factices créées par les logiciels de jeu à distance / d'écran
        // déporté. « Basic Display Adapter » n'est PAS dans la liste : c'est un pilote manquant,
        // un autre sujet, traité ailleurs.
        private static readonly string[] VirtualGpuMarks =
        {
            "parsec", "spacedesk", "sunshine", "virtual display", "idd driver",
            "usb display", "duet display", "amyuni", "mirage driver"
        };

        /// <summary>Noms des adaptateurs d'affichage virtuels ACTIFS (code d'erreur 0 = en service).</summary>
        public static List<string> VirtualDisplays()
        {
            var list = new List<string>();
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT Name,ConfigManagerErrorCode FROM Win32_VideoController"))
                    foreach (ManagementObject mo in s.Get())
                    {
                        string name = Convert.ToString(mo["Name"]) ?? "";
                        if (name.Length == 0) continue;
                        string low = name.ToLowerInvariant();
                        bool virtuel = false;
                        foreach (var m in VirtualGpuMarks) if (low.Contains(m)) { virtuel = true; break; }
                        if (!virtuel) continue;
                        int err = -1;
                        try { err = Convert.ToInt32(mo["ConfigManagerErrorCode"]); } catch { }
                        if (err != 0) continue;      // déjà désactivé : rien à signaler
                        list.Add(name);
                    }
            }
            catch { }
            return list;
        }

        public sealed class DriveKind
        {
            public string Name;          // modèle du disque physique
            public int MediaType;        // 3 = HDD, 4 = SSD
            public int BusType;          // 17 = NVMe, 11 = SATA, 7 = USB…
            public bool IsSsd { get { return MediaType == 4; } }
            public bool IsNvme { get { return BusType == 17; } }
            /// <summary>Étiquette lisible : ce qui change VRAIMENT les temps de chargement.</summary>
            public string Label
            {
                get
                {
                    return TracesGuides.TypeDisque(MediaType, BusType);
                }
            }
        }

        /// <summary>Type de disque PAR LETTRE de lecteur (C:, D:…) — via partition → disque physique.
        /// Sert à dire si un jeu est installé sur un support lent.</summary>
        public static System.Collections.Generic.Dictionary<char, DriveKind> DriveTypes()
        {
            var map = new System.Collections.Generic.Dictionary<char, DriveKind>();
            try
            {
                var scope = new ManagementScope(@"\\.\root\microsoft\windows\storage");
                scope.Connect();
                var byDisk = new System.Collections.Generic.Dictionary<int, DriveKind>();
                using (var s = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT DeviceId, MediaType, BusType, FriendlyName FROM MSFT_PhysicalDisk")))
                    foreach (ManagementObject mo in s.Get())
                    {
                        int id; if (!int.TryParse(Convert.ToString(mo["DeviceId"]), out id)) continue;
                        int mt = 0, bt = 0;
                        try { mt = Convert.ToInt32(mo["MediaType"]); } catch { }
                        try { bt = Convert.ToInt32(mo["BusType"]); } catch { }
                        byDisk[id] = new DriveKind { Name = Convert.ToString(mo["FriendlyName"]) ?? "", MediaType = mt, BusType = bt };
                    }
                using (var s = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT DriveLetter, DiskNumber FROM MSFT_Partition")))
                    foreach (ManagementObject mo in s.Get())
                    {
                        string dl = Convert.ToString(mo["DriveLetter"]);
                        if (string.IsNullOrEmpty(dl) || dl == "\0") continue;
                        int dn; if (!int.TryParse(Convert.ToString(mo["DiskNumber"]), out dn)) continue;
                        DriveKind k;
                        if (byDisk.TryGetValue(dn, out k)) map[char.ToUpperInvariant(dl[0])] = k;
                    }
            }
            catch { }
            return map;
        }

        public sealed class DiskHp { public string Name; public int Status; public int SizeGb; public bool IsSsd; }

        /// <summary>Santé SMART des disques physiques (WMI Storage : HealthStatus 0=sain, 1=avertissement,
        /// 2=défaillant). Windows la connaît mais ne la montre jamais — ONYX prévient AVANT la panne.</summary>
        public static System.Collections.Generic.List<DiskHp> DiskHealth()
        {
            var list = new System.Collections.Generic.List<DiskHp>();
            try
            {
                var scope = new ManagementScope(@"\\.\root\microsoft\windows\storage");
                scope.Connect();
                using (var s = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT FriendlyName, MediaType, HealthStatus, Size FROM MSFT_PhysicalDisk")))
                    foreach (ManagementObject mo in s.Get())
                    {
                        string name = Convert.ToString(mo["FriendlyName"]) ?? "";
                        if (name.Length == 0) continue;
                        int st = 0, mt = 0; long size = 0;
                        try { st = Convert.ToInt32(mo["HealthStatus"]); } catch { }
                        try { mt = Convert.ToInt32(mo["MediaType"]); } catch { }
                        try { size = Convert.ToInt64(mo["Size"]); } catch { }
                        int gb = (int)(size / 1073741824);
                        if (gb < 32 && st == 0) continue;   // clés USB & lecteurs de cartes : hors-sujet si sains
                        list.Add(new DiskHp { Name = name, Status = st, SizeGb = gb, IsSsd = mt == 4 });
                    }
            }
            catch { }
            return list;
        }

        /// <summary>0 → « sain », 1 → « avertissement », 2 → « DÉFAILLANT ». Français, sans jargon.</summary>
        public static string DiskHealthLabel(int status)
        {
            switch (status)
            {
                case 0: return "sain";
                case 1: return "avertissement (pré-panne possible)";
                case 2: return "DÉFAILLANT — panne imminente";
                default: return "état inconnu (" + status + ")";
            }
        }

        public sealed class GpuDrv { public string Name; public string Version; public int AgeDays; }

        /// <summary>Version Adrenalin d'AMD (« 26.6.1 ») lue dans la clé du pilote d'affichage
        /// (valeur « RadeonSoftwareVersion »). Lecture seule ; null si absente ou illisible.</summary>
        private static string VersionAdrenalin()
        {
            try
            {
                using (var cls = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                    @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                {
                    if (cls == null) return null;
                    foreach (string nom in cls.GetSubKeyNames())
                    {
                        try
                        {
                            using (var k = cls.OpenSubKey(nom))
                            {
                                string v = k == null ? null : k.GetValue("RadeonSoftwareVersion") as string;
                                if (!string.IsNullOrEmpty(v)) return v.Trim();
                            }
                        }
                        catch { }   // sous-clé « Properties » protégée : ignorée
                    }
                }
            }
            catch { }
            return null;
        }

        /// <summary>Contenu d'un fichier de réglages qu'un jeu peut tenir ouvert ; null si absent ou
        /// illisible. Lecture seule, partage complet.</summary>
        private static string LitPartage(string chemin)
        {
            try
            {
                if (!System.IO.File.Exists(chemin)) return null;
                using (var fs = new System.IO.FileStream(chemin, System.IO.FileMode.Open, System.IO.FileAccess.Read,
                                                         System.IO.FileShare.ReadWrite | System.IO.FileShare.Delete))
                using (var sr = new System.IO.StreamReader(fs))
                    return sr.ReadToEnd();
            }
            catch { return null; }
        }

        /// <summary>
        /// Overwatch : le plafond FPS demandé est-il atteignable avec l'écran et le panneau NVIDIA
        /// tels qu'ils sont ? Lecture seule (fichier du jeu, NVAPI). Liste vide si Overwatch n'est
        /// pas installé ou si l'écran est illisible.
        /// </summary>
        internal static System.Collections.Generic.List<string> CoherenceOverwatch()
        {
            CoherenceFps.Contexte c = ContexteOverwatch();
            return c == null ? new System.Collections.Generic.List<string>() : CoherenceFps.Constats(c);
        }

        /// <summary>Le contexte relu pour Overwatch (fichier du jeu, écran, NVAPI) ; null si le jeu
        /// n'est pas installé.</summary>
        internal static CoherenceFps.Contexte ContexteOverwatch()
        {
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            CoherenceFps.ReglagesJeu ow = CoherenceFps.LitOverwatch(LitPartage(System.IO.Path.Combine(docs, @"Overwatch\Settings\Settings_v0.ini")));
            if (ow == null) return null;
            int hz = 0;
            foreach (DisplayInfo.DisplayMode m in DisplayInfo.Query())
                if (m.Primary || hz == 0) hz = m.CurrentHz;
            var c = new CoherenceFps.Contexte { Jeu = "Overwatch", HzEcran = hz, HzJeu = ow.Hz, Plafond = ow.Plafond, Reflex = ow.Reflex };
            GpuDrv carte = GpuDriver();
            if (carte != null && ReflexJeux.Marque(carte.Name) == "nvidia")
            {
                NvDrs.Lecture l = NvDrs.Lit("Overwatch.exe");
                c.VSync = CoherenceFps.DepuisPilote(l.VSync);
                if (l.Limiteur != null) c.LimiteurPilote = (int)l.Limiteur.Value;
                if (l.GSync != null) c.GSync = l.GSync.Value != 0;
            }
            return c;
        }

        /// <summary>Noms de toutes les cartes d'affichage réelles (WMI, mêmes exclusions que
        /// GpuDriver). Tableau vide si illisible.</summary>
        private static string[] NomsCartes()
        {
            var noms = new List<string>();
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController"))
                    foreach (ManagementObject mo in s.Get())
                    {
                        string name = Convert.ToString(mo["Name"]) ?? "";
                        string low = name.ToLowerInvariant();
                        if (name.Length == 0 || low.Contains("microsoft") || low.Contains("basic")
                            || low.Contains("parsec") || low.Contains("virtual")) continue;
                        noms.Add(name);
                    }
            }
            catch { }
            return noms.ToArray();
        }

        /// <summary>Pilote GPU principal : nom, version, âge en jours (WMI). null si illisible.
        /// Sert au « bilan mises à jour » du Copilote : il MESURE avant de proposer quoi que ce soit.</summary>
        public static GpuDrv GpuDriver()
        {
            try
            {
                var noms = new List<string>();
                var cartes = new List<GpuDrv>();
                using (var s = new ManagementObjectSearcher("SELECT Name,DriverVersion,DriverDate FROM Win32_VideoController"))
                {
                    foreach (ManagementObject mo in s.Get())
                    {
                        string name = Convert.ToString(mo["Name"]) ?? "";
                        int age = -1;
                        string dd = Convert.ToString(mo["DriverDate"]);
                        if (dd != null && dd.Length >= 8)
                        {
                            try
                            {
                                var date = new DateTime(int.Parse(dd.Substring(0, 4)), int.Parse(dd.Substring(4, 2)), int.Parse(dd.Substring(6, 2)));
                                age = (int)(DateTime.Now - date).TotalDays;
                            }
                            catch { }
                        }
                        noms.Add(name);
                        cartes.Add(new GpuDrv { Name = name, Version = Convert.ToString(mo["DriverVersion"]) ?? "", AgeDays = age });
                    }
                }
                // La carte du jeu : WMI liste souvent la puce intégrée au processeur en premier.
                int i = ConstatsMateriel.IndexCartePilote(noms);
                if (i >= 0) return cartes[i];
            }
            catch { }
            return null;
        }

        /// <summary>Âge du pilote GPU en jours (WMI DriverDate), −1 si illisible. Public :
        /// le Copilote s'en sert aussi (pilote très vieux = FPS et correctifs manqués).</summary>
        public static int GpuDriverAgeDays()
        {
            try
            {
                var noms = new List<string>();
                var dates = new List<DateTime>();
                using (var s = new ManagementObjectSearcher("SELECT Name,DriverDate FROM Win32_VideoController"))
                {
                    foreach (ManagementObject mo in s.Get())
                    {
                        string dd = Convert.ToString(mo["DriverDate"]);
                        if (dd == null || dd.Length < 8) continue;
                        int y = int.Parse(dd.Substring(0, 4)), m = int.Parse(dd.Substring(4, 2)), day = int.Parse(dd.Substring(6, 2));
                        noms.Add(Convert.ToString(mo["Name"]) ?? "");
                        dates.Add(new DateTime(y, m, day));
                    }
                }
                // La carte du jeu, pas l'iGPU que WMI liste souvent en premier.
                int i = ConstatsMateriel.IndexCartePilote(noms);
                if (i >= 0) return (int)(DateTime.Now - dates[i]).TotalDays;
            }
            catch { }
            return -1;
        }
    }
}
