using System;
using System.Collections.Generic;

namespace BTOptimizer
{
    /// <summary>Ce que disent les mesures et les retours publiés d'un réglage.</summary>
    internal enum VerdictAvis { Utile, SelonLePc, SansEffetMontre, PeutNuire }

    /// <summary>Le pour, le contre et la source d'un réglage discuté.</summary>
    internal sealed class AvisReglage
    {
        public string Id, Pour, Contre, Source, Url;
        public VerdictAvis Verdict;
        /// <summary>Jamais pris par une sélection automatique ni un préréglage : l'utilisateur l'active lui-même.</summary>
        public bool HorsAuto;
    }

    /// <summary>Avis et mesures publiés, relevés le 25/12/2026. Un réglage sans source fiable n'a pas d'avis :
    /// mieux vaut se taire qu'inventer. Écarter un réglage se décide ici et nulle part ailleurs.</summary>
    internal static class AvisReglages
    {
        private const string Mmcss = "https://learn.microsoft.com/en-us/windows/win32/procthread/multimedia-class-scheduler-service";
        private const string ServicesGpcs = "https://github.com/djdallmann/GamingPCSetup/blob/master/CONTENT/RESEARCH/WINSERVICES/README.md";
        private const string ReseauGpcs = "https://github.com/djdallmann/GamingPCSetup/blob/master/CONTENT/RESEARCH/NETWORK/README.md";
        private const string SysMain = "https://www.windowslatest.com/2026/10/26/everyone-says-disabling-sysmain-speeds-up-windows-11-so-i-benchmarked-it-on-two-pcs-k4l9/";
        private const string X3DEquilibre = "https://windowsforum.com/news/amd-ryzen-dual-ccd-x3d-gaming-why-windows-balanced-power-plan-matters.449796/";

        public static readonly AvisReglage[] Tous =
        {
            // ---- Écartés des sélections automatiques ----
            new AvisReglage { Id = "netthrottle", Verdict = VerdictAvis.PeutNuire, HorsAuto = true,
                Pour = "Lève un plafond d'environ 10 000 paquets par seconde pendant une lecture multimédia. Peut servir à un très gros téléchargement avec de la musique.",
                Contre = "Un jeu envoie bien moins de paquets que ce plafond. Une analyse publiée relève que les interruptions réseau durent nettement plus longtemps une fois la limite retirée.",
                Source = "GamingPCSetup, recherche réseau", Url = ReseauGpcs },
            new AvisReglage { Id = "foreground_lock", Verdict = VerdictAvis.PeutNuire, HorsAuto = true,
                Pour = "Une application qui demande le premier plan l'obtient tout de suite, au lieu de clignoter dans la barre des tâches.",
                Contre = "Ce délai empêche justement une application de s'imposer pendant que tu utilises le clavier ou la souris. À 0, une fenêtre peut passer devant ton jeu en pleine partie. Aucun effet sur l'input lag.",
                Source = "Microsoft, SystemParametersInfo", Url = "https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-systemparametersinfow" },
            new AvisReglage { Id = "raw_mouse_fond", Verdict = VerdictAvis.SansEffetMontre, HorsAuto = true,
                Pour = "Moins de travail pour les applications en arrière-plan quand la souris envoie des milliers de messages par seconde. La souris du jeu n'est pas concernée.",
                Contre = "Windows 11 fait déjà l'essentiel (125 messages par seconde). Aller à 50 n'aiderait que dans de rares cas : processeur très lent et souris à 8000 Hz. Aucune mesure en jeu publiée.",
                Source = "RepairBadTweaks, Raw Mouse Throttle", Url = "https://github.com/zoicware/RepairBadTweaks" },
            new AvisReglage { Id = "dynamic_tick", Verdict = VerdictAvis.PeutNuire, HorsAuto = true,
                Pour = "Des joueurs disent sentir une souris plus régulière.",
                Contre = "Sur un forum spécialisé, un utilisateur qui l'a testé plusieurs fois sous Windows 11 n'y voit aucun effet. ONYX a mesuré 40 % d'interruptions en plus sur un PC à 16 threads.",
                Source = "Forum Blur Busters, août 2026", Url = "https://forums.blurbusters.com/viewtopic.php?t=15665" },
            new AvisReglage { Id = "bg_apps", Verdict = VerdictAvis.PeutNuire, HorsAuto = true,
                Pour = "Les applications du Store ne consomment plus rien en fond.",
                Contre = "Les notifications n'arrivent plus, et la boutique ou la connexion d'un jeu Store ou Game Pass peut rester bloquée. Aucun gain en jeu mesuré n'a été trouvé.",
                Source = "Microsoft, stratégies de confidentialité", Url = "https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-privacy" },
            new AvisReglage { Id = "background_apps_policy", Verdict = VerdictAvis.PeutNuire, HorsAuto = true,
                Pour = "Même effet que l'interrupteur par utilisateur, mais une mise à jour de Windows ne peut pas l'annuler.",
                Contre = "Même risque pour les boutiques et la connexion des jeux Store ou Game Pass, et l'option disparaît des Paramètres. Aucun gain en jeu mesuré n'a été trouvé.",
                Source = "Microsoft, stratégies de confidentialité", Url = "https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-privacy" },
            new AvisReglage { Id = "cpu_idle_disable", Verdict = VerdictAvis.PeutNuire, HorsAuto = true,
                Pour = "Supprime le temps de réveil des cœurs, d'où sa place dans beaucoup de guides de latence.",
                Contre = "Mesuré par ONYX sur un Ryzen 9 9950X3D : 171 W au repos au lieu de 49 W, et un cœur seul 9 % plus lent.",
                Source = "Guide PC-Tuning (pour) et mesure ONYX (contre)", Url = "https://github.com/valleyofdoom/PC-Tuning" },
            new AvisReglage { Id = "sysmain_off", Verdict = VerdictAvis.SansEffetMontre, HorsAuto = true,
                Pour = "Sur une machine d'essai limitée à 4 Go de mémoire, le redémarrage est passé de 42,8 à 35,2 secondes.",
                Contre = "Sur la même machine, une application s'est ouverte en 8,5 secondes au lieu de 3,1. Avec 16 Go, presque aucune différence.",
                Source = "Windows Latest, octobre 2026", Url = SysMain },
            new AvisReglage { Id = "prefetch_off", Verdict = VerdictAvis.SansEffetMontre, HorsAuto = true,
                Pour = "Un peu moins d'écritures sur le disque.",
                Contre = "Même mécanisme que SysMain : aucun gain en jeu mesuré n'a été trouvé, et les applications peuvent s'ouvrir plus lentement.",
                Source = "Windows Latest, octobre 2026", Url = SysMain },
            new AvisReglage { Id = "input_queues", Verdict = VerdictAvis.SansEffetMontre, HorsAuto = true,
                Pour = "Certains joueurs trouvent la souris plus directe.",
                Contre = "Cette valeur ne règle que la taille d'une réserve, pas la vitesse. Aucun outil n'a montré de différence ; trop basse, la souris saccade ou perd des clics.",
                Source = "XbitLabs, juillet 2025", Url = "https://www.xbitlabs.com/blog/mousedataqueuesize" },
            new AvisReglage { Id = "fso_disable", Verdict = VerdictAvis.SansEffetMontre, HorsAuto = true,
                Pour = "Peut dépanner un ancien jeu qui saccade en plein écran.",
                Contre = "Microsoft mesure des performances égales au plein écran exclusif pour presque tous les joueurs. Tu perds le passage rapide vers le bureau et les superpositions.",
                Source = "Microsoft, équipe DirectX", Url = "https://devblogs.microsoft.com/directx/demystifying-full-screen-optimizations/" },
            new AvisReglage { Id = "power_mode_max", Verdict = VerdictAvis.SelonLePc,
                Pour = "Microsoft le décrit comme le mode qui privilégie la performance et la réactivité, compatible avec le plan Équilibré.",
                Contre = "Sans effet hors du plan Équilibré, plus de chaleur, et aucune mesure indépendante d'un gain en jeu trouvée.",
                Source = "Microsoft Learn, curseur de performance", Url = "https://learn.microsoft.com/en-us/windows-hardware/customize/desktop/customize-power-slider" },
            new AvisReglage { Id = "hags", Verdict = VerdictAvis.SelonLePc, HorsAuto = true,
                Pour = "Obligatoire pour la génération d'images DLSS (Frame Generation).",
                Contre = "Sans elle, les essais montrent des écarts minimes, dans un sens ou dans l'autre, et des plantages ont été signalés dans certains jeux.",
                Source = "PC Games Hardware, essai de 2020", Url = "https://www.pcgameshardware.de/Windows-Software-277633/Specials/HAGS-Benchmark-Test-1352947/" },
            new AvisReglage { Id = "mpo_off", Verdict = VerdictAvis.SelonLePc, HorsAuto = true,
                Pour = "Règle des scintillements et des saccades sur certains PC, surtout à plusieurs écrans.",
                Contre = "Aucun gain de latence mesuré n'a été trouvé. Sans défaut visible, laisse-le éteint.",
                Source = "Forum TechPowerUp", Url = "https://www.techpowerup.com/forums/threads/disabling-mpo-multiplane-overlay-in-2025.331858/" },
            new AvisReglage { Id = "tablet_service_off", Verdict = VerdictAvis.PeutNuire, HorsAuto = true,
                Pour = "Un petit service de moins en fond sur un PC sans écran tactile.",
                Contre = "Sous Windows 10 et Windows 11 21H2, c'est lui qui lance la saisie de texte : sans lui, la recherche du menu Démarrer et des fenêtres de connexion peuvent ne plus accepter le clavier.",
                Source = "Open-Shell, ticket 1725, octobre 2023", Url = "https://github.com/Open-Shell/Open-Shell-Menu/issues/1725" },
            new AvisReglage { Id = "ipv6_tunnels_off", Verdict = VerdictAvis.PeutNuire, HorsAuto = true,
                Pour = "Quelques interfaces réseau virtuelles de moins ; aucun gain de latence mesuré trouvé.",
                Contre = "Teredo sert au multijoueur et au chat vocal de certains jeux Xbox : sans lui, ils ne se connectent plus. Microsoft déconseille aussi de désactiver des composants d'IPv6.",
                Source = "Assistance Xbox", Url = "https://support.xbox.com/en-US/help/hardware-network/connect-network/troubleshoot-party-chat" },
            new AvisReglage { Id = "tcp_bbr2", Verdict = VerdictAvis.PeutNuire, HorsAuto = true,
                Pour = "Conçu pour mieux tenir le débit sur un lien qui perd des paquets, comme la 4G ou la 5G.",
                Contre = "Sous Windows 11 24H2 et 25H2, des utilisateurs signalent des connexions locales bloquées : Battle.net dit que son agent dort, Steam n'affiche plus de fenêtre. Revenir à CUBIC règle le problème.",
                Source = "Forum Blizzard, avril 2026", Url = "https://us.forums.blizzard.com/en/blizzard/t/bbr2-congestion-provider-stalls-loopback-tls-ipc/58112" },
            new AvisReglage { Id = "tcp_wsd_off", Verdict = VerdictAvis.SansEffetMontre, HorsAuto = true,
                Pour = "Évitait que Windows réduise la fenêtre TCP devant un équipement réseau ancien.",
                Contre = "Microsoft indique que cette option n'est plus utilisée et n'a aucun effet.",
                Source = "Microsoft, commande netsh interface", Url = "https://learn.microsoft.com/en-us/windows-server/administration/windows-commands/netsh-interface" },
            new AvisReglage { Id = "tcp_ctcp", Verdict = VerdictAvis.SansEffetMontre, HorsAuto = true,
                Pour = "Aucune mesure favorable au jeu trouvée.",
                Contre = "Microsoft a remplacé CTCP par CUBIC, le choix par défaut. La plupart des jeux en ligne utilisent l'UDP, que ce réglage ne touche pas.",
                Source = "Microsoft, blog réseau, novembre 2018", Url = "https://techcommunity.microsoft.com/blog/networkingblog/windows-transport-converges-on-two-congestion-providers-cubic-and-ledbat/339819" },
            new AvisReglage { Id = "vbs_off", Verdict = VerdictAvis.SelonLePc, HorsAuto = true,
                Pour = "Coût de cette protection mesuré en jeu : environ 5 % en moyenne sur un Intel de 11e génération, 4 % sur un Ryzen 5000.",
                Contre = "Windows est moins protégé, et certains anticheats refusent alors de lancer le jeu.",
                Source = "Tom's Hardware, 2021", Url = "https://www.tomshardware.com/news/windows-11-gaming-benchmarks-performance-vbs-hvci-security" },

            // ---- Restent dans les préréglages, avec un avis honnête ----
            new AvisReglage { Id = "windowed_flip", Verdict = VerdictAvis.Utile,
                Pour = "Microsoft annonce une latence d'affichage réduite pour les jeux DirectX 10 et 11 en fenêtre, et l'accès à la fréquence variable.",
                Contre = "Sans effet en plein écran exclusif ni en DirectX 12. À couper pour un jeu dont l'image devient anormale.",
                Source = "Microsoft, jeux en fenêtre", Url = "https://support.microsoft.com/en-us/windows/optimizations-for-windowed-games-in-windows-11-3f006843-2c7e-4ed0-9a5e-f9389e535952" },
            new AvisReglage { Id = "frame_cap", Verdict = VerdictAvis.Utile,
                Pour = "Sur un écran à fréquence variable, rester juste sous la fréquence maximale évite l'attente de la synchronisation verticale.",
                Contre = "Moins d'images par seconde affichées. Inutile si ton jeu n'atteint jamais la fréquence de l'écran.",
                Source = "Blur Busters, G-SYNC 101", Url = "https://blurbusters.com/gsync/gsync101-input-lag-tests-and-settings/" },
            new AvisReglage { Id = "gamedvr_off", Verdict = VerdictAvis.SelonLePc,
                Pour = "Xbox reconnaît que l'enregistrement en arrière-plan peut réduire les performances d'un jeu.",
                Contre = "Sans effet si cet enregistrement est déjà coupé. Sur un Ryzen X3D à deux CCD, garde la Game Bar : elle sert à reconnaître les jeux.",
                Source = "Assistance Xbox", Url = "https://support.xbox.com/en-US/help/games-apps/game-setup-and-play/adjust-capture-settings-windows-10" },
            new AvisReglage { Id = "x3d_plan_equilibre", Verdict = VerdictAvis.SelonLePc,
                Pour = "AMD conseille le plan Équilibré sur ces processeurs. Des joueurs rapportent que les cœurs sans V-Cache ne se mettent au repos qu'avec lui.",
                Contre = "Aucun essai publié ne chiffre la perte avec Performances élevées : compare dans ton jeu.",
                Source = "WindowsForum, octobre 2026", Url = X3DEquilibre },
            new AvisReglage { Id = "power_ultimate", Verdict = VerdictAvis.SelonLePc,
                Pour = "Sur la plupart des PC de bureau, sans danger ; les cœurs restent prêts à répondre.",
                Contre = "Consomme et chauffe plus. À éviter sur un Ryzen X3D à deux CCD, où il peut empêcher le jeu de rester près du V-Cache.",
                Source = "WindowsForum, octobre 2026", Url = X3DEquilibre },
            new AvisReglage { Id = "game_mode", Verdict = VerdictAvis.SelonLePc,
                Pour = "Utile sur un PC modeste ou chargé en arrière-plan. Il aide aussi un Ryzen X3D à deux CCD à garder le jeu près du V-Cache.",
                Contre = "Un essai sur plusieurs jeux trouve une moyenne d'images presque identique, mais plus régulière sans lui.",
                Source = "iGeeksBlog, août 2026", Url = "https://www.igeeksblog.com/turning-off-windows-game-mode-improved-gaming-performance/" },
            new AvisReglage { Id = "nic_latency", Verdict = VerdictAvis.SelonLePc,
                Pour = "Chaque interruption réseau est traitée plus vite.",
                Contre = "Elles deviennent beaucoup plus nombreuses, ce qui charge un petit processeur. L'essai publié préfère un réglage moyen. Sans effet en Wi-Fi si la carte n'expose pas ces options.",
                Source = "GamingPCSetup, recherche réseau", Url = ReseauGpcs },
            new AvisReglage { Id = "nagle", Verdict = VerdictAvis.SansEffetMontre,
                Pour = "Supprime une courte attente pour les jeux qui communiquent en TCP.",
                Contre = "La plupart des jeux de tir utilisent l'UDP, que ce réglage ne touche pas. Le débit peut baisser un peu.",
                Source = "SpeedGuide, réglages TCP", Url = "https://www.speedguide.net/articles/windows-10-tcpip-tweaks-5077" },
            new AvisReglage { Id = "timer_global", Verdict = VerdictAvis.SansEffetMontre,
                Pour = "Rend à Windows son ancien comportement : le minuteur le plus fin vaut pour tout le PC.",
                Contre = "Un jeu qui demande un minuteur fin l'obtient déjà pour lui. Le reste du PC se réveille plus souvent, sans gain mesuré en jeu.",
                Source = "Microsoft, timeBeginPeriod", Url = "https://learn.microsoft.com/en-us/windows/win32/api/timeapi/nf-timeapi-timebeginperiod" },
            new AvisReglage { Id = "sysresp", Verdict = VerdictAvis.SansEffetMontre,
                Pour = "Laisse un peu plus de processeur aux tâches multimédias prioritaires.",
                Contre = "N'agit que sur les programmes inscrits au service multimédia de Windows. En dessous de 10, Windows revient à 20.",
                Source = "Microsoft, service MMCSS", Url = Mmcss },
            new AvisReglage { Id = "games_task", Verdict = VerdictAvis.SansEffetMontre,
                Pour = "Donnerait la priorité à un jeu inscrit sous ce profil.",
                Contre = "L'analyse publiée n'a vu aucun jeu, ancien ou récent, l'utiliser. Microsoft indique que deux des quatre valeurs ne servent à rien.",
                Source = "GamingPCSetup, services Windows", Url = ServicesGpcs },
            new AvisReglage { Id = "w32ps", Verdict = VerdictAvis.SansEffetMontre,
                Pour = "Remet le bon partage si un autre outil l'a réglé pour un serveur.",
                Contre = "Sur un Windows de bureau, 38 et la valeur d'origine donnent le même partage du processeur.",
                Source = "JINSHI Tweaks, référence Win32PrioritySeparation", Url = "https://jinshitweaks.com/reference/win32priorityseparation/" },
            new AvisReglage { Id = "dns_priority", Verdict = VerdictAvis.SansEffetMontre,
                Pour = "Aucun gain trouvé dans les sources lues.",
                Contre = "Seul l'ordre des quatre valeurs compte, et il reste celui d'origine. Microsoft ne les documente que pour d'anciens programmes 16 bits.",
                Source = "Microsoft, article KB250662 (archive)", Url = "https://legacyupdate.net/kb/article/250662/description-of-the-tcp-ip-registry-entries-in-the-mstcpserviceprovider-subkey" },
            new AvisReglage { Id = "paging_executive", Verdict = VerdictAvis.SansEffetMontre,
                Pour = "Garde en mémoire la partie de Windows qui pourrait aller sur le disque.",
                Contre = "Avec assez de mémoire, Windows ne la déplace déjà pas. Avec peu de mémoire, il en reste moins pour le jeu.",
                Source = "Server Fault, DisablePagingExecutive", Url = "https://serverfault.com/questions/12150/does-the-disablepagingexecutive-registry-change-have-any-actual-effect" },
            new AvisReglage { Id = "audio_proaudio_mmcss", Verdict = VerdictAvis.SansEffetMontre,
                Pour = "Remet la priorité Haute si un autre outil l'a baissée.",
                Contre = "La priorité Haute est déjà celle d'origine. L'autre valeur écrite n'est pas utilisée, selon Microsoft.",
                Source = "Microsoft, service MMCSS", Url = Mmcss },
            new AvisReglage { Id = "mmcss_no_lazy", Verdict = VerdictAvis.SansEffetMontre,
                Pour = "Le réglage existe bien : Windows le lit.",
                Contre = "Il n'est pas documenté par Microsoft, et aucune mesure concluante n'a été publiée.",
                Source = "GamingPCSetup, services Windows", Url = ServicesGpcs },
            new AvisReglage { Id = "games_cpu_priority_high", Verdict = VerdictAvis.SelonLePc,
                Pour = "Windows sert d'abord les programmes de priorité haute : le jeu passe devant les logiciels de fond quand le processeur sature.",
                Contre = "Microsoft demande de la prudence avec cette classe : un programme qui l'occupe en continu prend presque tout le "
                       + "processeur aux autres. Aucun essai contrôlé ne montre un gain général.",
                Source = "Microsoft, Scheduling Priorities", Url = "https://learn.microsoft.com/en-us/windows/win32/procthread/scheduling-priorities" },
        };

        private static readonly Dictionary<string, AvisReglage> ParId = Indexe();

        /// <summary>Réglages qu'aucune sélection automatique ne prend.</summary>
        public static readonly string[] HorsAuto = Ecartes();

        private static Dictionary<string, AvisReglage> Indexe()
        {
            var d = new Dictionary<string, AvisReglage>(StringComparer.OrdinalIgnoreCase);
            foreach (AvisReglage a in Tous) d[a.Id] = a;
            return d;
        }

        private static string[] Ecartes()
        {
            var l = new List<string>();
            foreach (AvisReglage a in Tous) if (a.HorsAuto) l.Add(a.Id);
            return l.ToArray();
        }

        public static AvisReglage De(string id)
        {
            AvisReglage a;
            return id != null && ParId.TryGetValue(id, out a) ? a : null;
        }

        public static bool EstHorsAuto(string id)
        {
            AvisReglage a = De(id);
            return a != null && a.HorsAuto;
        }

        /// <summary>Le pour et le contre, sans la source.</summary>
        public static string Points(string id)
        {
            AvisReglage a = De(id);
            return a == null ? "" : "Pour : " + a.Pour + "\nContre : " + a.Contre;
        }

        /// <summary>Pour, contre et source ; vide sans avis.</summary>
        public static string Texte(string id)
        {
            AvisReglage a = De(id);
            return a == null ? "" : Points(id) + "\nSource : " + a.Source;
        }

        /// <summary>Description suivie de l'avis, pour une infobulle ou le Copilote.</summary>
        public static string Complet(Tweak t)
        {
            string avis = Texte(t.Id);
            return (t.Desc ?? "") + (avis == "" ? "" : "\n\n" + avis);
        }

        /// <summary>En place alors que les sources le déconseillent. « Selon le PC » n'en fait jamais partie :
        /// l'utilisateur a pu avoir une bonne raison (HAGS pour Frame Generation).</summary>
        public static bool ARevoir(string id, bool actif)
        {
            AvisReglage a = De(id);
            return actif && a != null && a.HorsAuto && a.Verdict != VerdictAvis.SelonLePc;
        }

        /// <summary>Niveau d'une ligne de guide : 0 bon, 1 à régler, 2 simple information. Un réglage écarté ou
        /// sans effet montré n'est jamais réclamé : les guides disaient l'inverse des avis d'ONYX.</summary>
        public static int NiveauGuide(string id, bool enPlace)
        {
            AvisReglage a = De(id);
            if (a != null && (a.HorsAuto || a.Verdict == VerdictAvis.SansEffetMontre)) return 2;
            return enPlace ? 0 : 1;
        }

        /// <summary>État puis raison, pour une ligne d'information d'un guide ; vide sans avis.</summary>
        public static string TexteGuide(string id, bool enPlace)
        {
            AvisReglage a = De(id);
            if (a == null) return "";
            return (enPlace ? "En place. " : "Pas en place, et ce n'est pas un défaut. ")
                 + (a.Verdict == VerdictAvis.SelonLePc ? a.Pour : a.Contre);
        }

        /// <summary>Verdict en quelques mots, pour la carte du réglage.</summary>
        public static string Etiquette(string id, bool actif)
        {
            AvisReglage a = De(id);
            if (a == null) return "";
            string v = a.Verdict == VerdictAvis.Utile ? "Utile"
                : a.Verdict == VerdictAvis.SelonLePc ? "Dépend du PC"
                : a.Verdict == VerdictAvis.PeutNuire ? "Peut nuire" : "Aucun effet montré";
            return (ARevoir(id, actif) ? "À revoir : " : "Avis : ") + v;
        }
    }
}
