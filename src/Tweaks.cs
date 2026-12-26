using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace BTOptimizer
{
    /// <summary>Catalogue des optimisations. Chaque entrée sait s'appliquer, se rétablir et se détecter.</summary>
    internal static class Catalog
    {
        private const string MMKey    = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile";
        private const string TcpipKey = @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters";
        private const string GfxDriversKey = @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers";
        private const string DiagtrackAutologger = @"SYSTEM\CurrentControlSet\Control\WMI\Autologger\AutoLogger-Diagtrack-Listener";
        private const string Tcpip6Key = @"SYSTEM\CurrentControlSet\Services\Tcpip6\Parameters";
        private const string DoPolicyKey = @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization";
        private const string GamesKey = MMKey + @"\Tasks\Games";
        private const string AudioKey = MMKey + @"\Tasks\Audio";
        private const string ProAudioKey = MMKey + @"\Tasks\Pro Audio";

        // Tâches planifiées de télémétrie/diagnostic connues pour leurs pics disque/CPU au repos.
        private static readonly string[] TelemetryTasks =
        {
            @"\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser",
            @"\Microsoft\Windows\Application Experience\ProgramDataUpdater",
            @"\Microsoft\Windows\Customer Experience Improvement Program\Consolidator",
            @"\Microsoft\Windows\Customer Experience Improvement Program\UsbCeip",
            @"\Microsoft\Windows\DiskDiagnostic\Microsoft-Windows-DiskDiagnosticDataCollector"
        };

        // Courbes SmoothMouse « MarkC » : mapping strictement 1:1 (aucune accélération résiduelle),
        // et courbes par défaut de Windows pour le rétablissement. 40 octets chacune (5 × 8).
        private static readonly byte[] MarkCX_1to1 = {
            0x00,0x00,0x00,0x00,0x00,0x00,0x00,0x00, 0xC0,0xCC,0x0C,0x00,0x00,0x00,0x00,0x00,
            0x80,0x99,0x19,0x00,0x00,0x00,0x00,0x00, 0x40,0x66,0x26,0x00,0x00,0x00,0x00,0x00,
            0x00,0x33,0x33,0x00,0x00,0x00,0x00,0x00 };
        private static readonly byte[] MarkCY_1to1 = {
            0x00,0x00,0x00,0x00,0x00,0x00,0x00,0x00, 0x00,0x00,0x38,0x00,0x00,0x00,0x00,0x00,
            0x00,0x00,0x70,0x00,0x00,0x00,0x00,0x00, 0x00,0x00,0xA8,0x00,0x00,0x00,0x00,0x00,
            0x00,0x00,0xE0,0x00,0x00,0x00,0x00,0x00 };
        private static readonly byte[] MarkCX_Default = {
            0x00,0x00,0x00,0x00,0x00,0x00,0x00,0x00, 0x15,0x6E,0x00,0x00,0x00,0x00,0x00,0x00,
            0x00,0x40,0x01,0x00,0x00,0x00,0x00,0x00, 0x29,0xDC,0x03,0x00,0x00,0x00,0x00,0x00,
            0x00,0x00,0x28,0x00,0x00,0x00,0x00,0x00 };
        private static readonly byte[] MarkCY_Default = {
            0x00,0x00,0x00,0x00,0x00,0x00,0x00,0x00, 0xFD,0x11,0x01,0x00,0x00,0x00,0x00,0x00,
            0x00,0x24,0x04,0x00,0x00,0x00,0x00,0x00, 0x00,0xFC,0x12,0x00,0x00,0x00,0x00,0x00,
            0x00,0xC0,0xBB,0x01,0x00,0x00,0x00,0x00 };

        // Ryzen X3D à deux CCD : le pilote AMD gare le CCD sans V-Cache pendant un jeu, dans le
        // plan Équilibré (recommandation AMD). Performances ultimes y perd ses marques
        // Recommandé/eSport (donc toute sélection d'office), pas sa case.
        private static readonly Lazy<bool> X3DDeuxCcd = new Lazy<bool>(() =>
        {
            try { return ConstatsMateriel.X3DDeuxCcd(Sys.QueryCpu().Name); } catch { return false; }
        });

        /// <summary>Vrai sur un Ryzen X3D à deux CCD : les écrans y conseillent le plan Équilibré,
        /// jamais Performances ultimes.</summary>
        public static bool PlanEquilibreConseille { get { return X3DDeuxCcd.Value; } }

        private const string NoteX3D = " Sur Ryzen X3D à deux CCD, non coché d'office : AMD recommande le plan Équilibré pour que son pilote réserve au jeu le CCD à V-Cache.";
        private const string NoteX3DGameBar = " Sur Ryzen X3D à deux CCD, non coché d'office : Windows reconnaît les jeux par la Game Bar, et le pilote AMD s'en sert pour réserver au jeu le CCD à V-Cache.";

        public static List<Tweak> All()
        {
            var list = new List<Tweak>();

            // ================= SOURIS & CLAVIER =================
            list.Add(new Tweak
            {
                Id = "mouse_accel", Category = Cat.Souris, Recommended = true, Esport = true,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Désactiver l'accélération de la souris (précision du pointeur)",
                Desc = "Déplacement 1:1 de la souris, indispensable pour la visée. Ne touche pas au curseur de vitesse. Effet immédiat.",
                BackupKeys = new[] { @"HKCU\Control Panel\Mouse" },
                Apply = () =>
                {
                    Sys.SetUser(@"Control Panel\Mouse", "MouseSpeed", "0", RegistryValueKind.String);
                    Sys.SetUser(@"Control Panel\Mouse", "MouseThreshold1", "0", RegistryValueKind.String);
                    Sys.SetUser(@"Control Panel\Mouse", "MouseThreshold2", "0", RegistryValueKind.String);
                    if (Sys.SameUser) Native.SetMouseParams(0, 0, 0);
                },
                Revert = () =>
                {
                    Sys.SetUser(@"Control Panel\Mouse", "MouseSpeed", "1", RegistryValueKind.String);
                    Sys.SetUser(@"Control Panel\Mouse", "MouseThreshold1", "6", RegistryValueKind.String);
                    Sys.SetUser(@"Control Panel\Mouse", "MouseThreshold2", "10", RegistryValueKind.String);
                    if (Sys.SameUser) Native.SetMouseParams(6, 10, 1);
                },
                Check = () => Sys.StrEquals(Sys.GetUser(@"Control Panel\Mouse", "MouseSpeed"), "0")
            });

            // Interruptions audio empilées sur le cœur 0. Mesuré sur une machine réelle : cœur 0 à
            // 15,8 % de DPC et 8 % d'interruptions, les quinze autres à zéro — et c'est le cœur où
            // tourne le thread principal du jeu. Répartir ne change PAS le mécanisme d'interruption,
            // donc aucun risque de perte de son : on demande seulement à Windows de ne pas tout
            // poser au même endroit. C'est déjà ce que fait le stockage sur cette machine.
            list.Add(new Tweak
            {
                Id = "audio_irq_spread", Category = Cat.Audio, Recommended = true, Esport = true, Reboot = true,
                Name = "Répartir les interruptions audio sur tous les cœurs",
                Desc = "Les contrôleurs audio (carte mère et sortie HDMI de la carte graphique) empilent souvent "
                     + "leurs interruptions sur le cœur 0 — celui-là même où tourne le thread principal du jeu. "
                     + "Ce réglage demande à Windows de les étaler. Le mécanisme d'interruption n'est PAS modifié : "
                     + "aucun risque pour le son. Effet au prochain redémarrage. « Rétablir » rend la main à Windows.",
                Apply = () =>
                {
                    IrqTuning.Resultat r = IrqTuning.Repartir(null);
                    if (r.Total > 0 && r.Ok == 0)
                        throw new InvalidOperationException("aucun contrôleur audio n'a accepté l'écriture (clés protégées).");
                },
                Revert = () => IrqTuning.NePlusRepartir(null),
                Check = () => IrqTuning.EtatRepartition()
            });

            // Le MÊME geste, étendu à ce qui produit vraiment le plus d'interruptions. Mesuré sur
            // une machine réelle : le pilote graphique produit à lui seul 129 424 travaux différés,
            // deux fois plus que le suivant — et il n'avait AUCUNE politique d'affinité, quand
            // l'audio et le stockage en avaient une.
            list.Add(new Tweak
            {
                Id = "irq_spread_producteurs", Category = Cat.Systeme, Esport = true, Reboot = true,
                Name = "Répartir les interruptions de la carte graphique, du réseau et du stockage",
                Desc = "Même geste que pour l'audio, appliqué à ce qui produit RÉELLEMENT le plus d'interruptions. "
                     + "Sur la machine de référence, le pilote graphique génère à lui seul 129 424 travaux différés — "
                     + "deux fois plus que le suivant — et n'avait aucune politique d'affinité : ses interruptions "
                     + "tombaient donc là où Windows les met, en pratique le cœur 0, celui-là même où tourne le fil "
                     + "principal du jeu. Ce réglage demande à Windows de les étaler sur tous les cœurs. "
                     + "Le mécanisme d'interruption n'est PAS modifié (contrairement à MSI) : c'est exactement le "
                     + "réglage déjà appliqué à l'audio, sur d'autres périphériques. Une carte graphique placée sur "
                     + "un cœur dédié (réglage voisin) n'est pas touchée. Effet au redémarrage. "
                     + "« Rétablir » rend la main à Windows. Hors du préréglage Recommandé : il touche la carte "
                     + "graphique et exige un redémarrage, deux raisons de le choisir plutôt que de le subir.",
                Apply = () =>
                {
                    IrqTuning.Resultat r = IrqTuning.RepartirProducteurs(null);
                    if (r.Total > 0 && r.Ok == 0)
                        throw new InvalidOperationException("aucun périphérique n'a accepté l'écriture (clés protégées par le système).");
                },
                Revert = () => IrqTuning.NePlusRepartirProducteurs(null),
                Check = () => IrqTuning.EtatRepartitionProducteurs()
            });

            // Répartir dit OÙ ; prioriser dit QUAND. Deux réglages voisins dans la même clé, deux
            // effets distincts, et celui-ci ne coûte rien : il ne change ni le mécanisme
            // d'interruption ni le pilote, il donne un rang dans la file.
            list.Add(new Tweak
            {
                // Les interruptions de PÉRIPHÉRIQUES sont réparties par les deux réglages ci-dessus.
                // Restent les interruptions de MINUTEUR, qui sont la majorité sur une machine au
                // minuteur fin — 53 % du total mesuré. Elles se répartissent par un autre chemin.
                Id = "distribuer_minuteurs", Category = Cat.Systeme, Esport = true, Reboot = true,
                Preuve = NiveauPreuve.NonMesure,
                Name = "Répartir l'expiration des minuteurs sur tous les cœurs",
                Desc = "Les deux réglages de répartition d'interruptions ne touchent que les PÉRIPHÉRIQUES. "
                     + "Or sur une machine au minuteur fin, ce sont les MINUTEURS qui dominent : mesuré à "
                     + "18 000 interruptions par seconde, soit 53 % du total, plus que la carte graphique, le "
                     + "réseau et le stockage réunis. Ce réglage demande au noyau de répartir leur expiration "
                     + "au lieu de la concentrer. "
                     + "CE QUI EST SÛR, ET CE QUI NE L'EST PAS. Cette valeur est bien moins documentée par "
                     + "Microsoft que les autres réglages de cette app : si le noyau de ta version la lit, elle "
                     + "répartit ; s'il l'ignore, il ne se passe rien. Dans les deux cas il n'y a RIEN À CASSER, "
                     + "et « Rétablir » supprime la valeur. Une comparaison faite sur une machine réelle n'a pas "
                     + "pu démontrer de gain : les temps mesurés avaient baissé, mais le nombre d'événements aussi, "
                     + "et un pire temps se mesure sur moins de tirages — huit pilotes sur neuf variaient dans le "
                     + "même sens que leur nombre d'exécutions. Le seul indicateur indépendant de l'activité, la "
                     + "répartition entre cœurs, n'avait pas bougé dans le bon sens. Le réglage est donc offert "
                     + "dans le préréglage eSport, sans promesse : mesure la latence DPC avant et après, avec la "
                     + "MÊME charge des deux côtés — un jeu qui tourne, pas un bureau au repos — et décoche-le "
                     + "s'il ne te donne rien.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\kernel" },
                Apply  = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control\Session Manager\kernel", "DistributeTimers", 1, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SYSTEM\CurrentControlSet\Control\Session Manager\kernel", "DistributeTimers"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Control\Session Manager\kernel", "DistributeTimers"), 1)
            });

            list.Add(new Tweak
            {
                Id = "irq_priorite_gpu", Category = Cat.Gpu, Esport = true, Reboot = true,
                Preuve = NiveauPreuve.NonMesure,
                Name = "Servir les interruptions de la carte graphique en priorité",
                Desc = "Répartir les interruptions dit à Windows OÙ les traiter ; ce réglage-ci dit QUAND, "
                     + "lorsque plusieurs se présentent en même temps. La carte graphique passe en tête de file : "
                     + "elle cesse d'attendre son tour derrière un contrôleur qui n'a rien d'urgent à dire. "
                     + "HONNÊTETÉ SUR CE QU'ON EN SAIT : c'est un réglage d'ORDONNANCEMENT, pas de durée. Il ne "
                     + "raccourcit aucune exécution — il évite des attentes. Le gain se voit sur le PIRE temps "
                     + "d'exécution, ou ne se voit pas du tout ; mesure avant et après plutôt que de me croire. "
                     + "Le mécanisme d'interruption et le pilote ne sont pas touchés : rien à casser. "
                     + "Effet au redémarrage. « Rétablir » supprime la valeur et rend le rang à Windows.",
                Apply = () =>
                {
                    IrqTuning.Resultat r = IrqTuning.PrioriserGraphique(null);
                    if (r.Total > 0 && r.Ok == 0)
                        throw new InvalidOperationException("la carte graphique n'a pas accepté l'écriture (clé protégée par le système).");
                },
                Revert = () => IrqTuning.NePlusPrioriserGraphique(null),
                Check = () => IrqTuning.EtatPrioriteGraphique()
            });

            // Là où « répartir » ne peut rien (carte à vecteur unique), on DÉSIGNE le cœur. Coché par
            // tous les presets depuis la 16.03 (décision du 24/11/2026). Ce réglage gagne sur la
            // répartition, qui ne touche plus une carte épinglée (CoeurDedie.ARepartir).
            list.Add(new Tweak
            {
                Id = "gpu_coeur_dedie", Category = Cat.Gpu, Recommended = true, Esport = true, Reboot = true,
                Preuve = NiveauPreuve.NonMesure,
                Name = "Carte graphique : interruptions sur un cœur dédié",
                Desc = "Beaucoup de cartes graphiques n'exposent qu'un seul vecteur d'interruption : « répartir » "
                     + "n'y change rien, et tout leur travail noyau tombe sur le cœur 0, celui du fil principal du "
                     + "jeu. Ce réglage désigne à Windows UN cœur pour la carte graphique, choisi d'après ton "
                     + "processeur : le dernier cœur du CCD V-Cache sur un Ryzen X3D à deux CCD, le dernier cœur P "
                     + "sur un Intel hybride, le dernier cœur ailleurs. Sur le PC de test (Ryzen 9 9950X3D, RTX "
                     + "4080 SUPER), 65 % des travaux différés de la machine tombent sur ce cœur au lieu du "
                     + "cœur 0 après redémarrage. HONNÊTETÉ : c'est le DÉPLACEMENT qui est constaté, sur un seul PC ; le gain "
                     + "en latence ressentie est non mesuré. Le mécanisme d'interruption et le pilote ne sont pas "
                     + "touchés. Effet au redémarrage. « Rétablir » rend le choix du cœur à Windows.",
                Apply = () =>
                {
                    IrqTuning.Resultat r = IrqTuning.EpinglerGraphique(null);
                    if (r.Total > 0 && r.Ok == 0)
                        throw new InvalidOperationException("la carte graphique n'a pas accepté l'écriture (clé protégée par le système).");
                },
                Revert = () => IrqTuning.NePlusEpinglerGraphique(null),
                Check = () => IrqTuning.EtatEpingleGraphique()
            });

            // Le même sujet, mais en changeant le MÉCANISME. Gain supérieur, risque réel : certains
            // pilotes audio démarrent sans son en MSI. Coché par tous les presets depuis la 16.03
            // (décision du 24/11/2026, après essai concluant sur le PC de test) ; le risque reste
            // annoncé dans le nom et la description, avec la marche arrière.
            list.Add(new Tweak
            {
                Id = "audio_msi", Category = Cat.Audio, Recommended = true, Esport = true, Reboot = true,
                Risque = Risque.Fonction,
                Preuve = NiveauPreuve.Mesure,
                Name = "⚠ Interruptions audio par message (MSI) — RISQUE de perte de son",
                Desc = "Fait passer les contrôleurs audio des interruptions par ligne (ancien mécanisme, qui se "
                     + "concentre sur le cœur 0) aux interruptions par message. Gain de latence supérieur à la simple "
                     + "répartition. MAIS : certains pilotes audio gèrent mal MSI et démarrent SANS SON. "
                     + "Vérifié sur un seul PC (son intact après redémarrage, pilote audio disparu du relevé des "
                     + "interruptions) : rien ne garantit le même résultat sur le tien. Si le son disparaît après "
                     + "le redémarrage : décoche ce réglage puis redémarre, ou lance "
                     + "« BTOptimizer.exe -revert ids=audio_msi » puis redémarre — la manœuvre se fait sans entendre le PC.",
                Apply = () =>
                {
                    IrqTuning.Resultat r = IrqTuning.ActiverMsi(null);
                    if (r.Total > 0 && r.Ok == 0)
                        throw new InvalidOperationException("aucun contrôleur audio n'a accepté l'écriture (clés protégées).");
                },
                Revert = () => IrqTuning.DesactiverMsi(null),
                Check = () => IrqTuning.EtatMsi()
            });

            // Équivalent du « K-Boost » d'EVGA Precision X1 : la carte reste en fréquence maximale
            // au lieu de redescendre entre deux scènes. Volontairement HORS PRESETS — ça consomme,
            // ça chauffe et ça fait du bruit en permanence, et ça ne rapporte rien à qui joue déjà
            // avec une carte à 100 %. Ça se choisit.
            list.Add(new Tweak
            {
                Id = "gpu_kboost", Category = Cat.Gpu,
                Risque = Risque.AnnulationNonGarantie,
                Name = "⚡ Verrouiller les fréquences GPU au maximum (façon K-Boost)",
                Desc = "Empêche la carte de faire redescendre sa fréquence entre deux scènes : plus de montées ni de "
                     + "descentes, donc des creux d'images plus réguliers. Ce n'est PAS un gain de FPS moyen — une "
                     + "carte déjà à 100 % tourne déjà au maximum. En échange : consommation, chaleur et bruit de "
                     + "ventilateurs en hausse, en permanence. Cartes NVIDIA uniquement. « Rétablir » rend la main au pilote.",
                Apply = () =>
                {
                    if (!KBoost.Disponible()) return;   // pas de GPU NVIDIA : sans objet, pas une erreur
                    if (!KBoost.Activer(null))
                        throw new InvalidOperationException("le pilote a refusé le verrouillage des fréquences.");
                },
                Revert = () => { if (KBoost.Disponible()) KBoost.Desactiver(null); },
                Check = () => KBoost.Etat()
            });

            // Vitesse du pointeur au 6ᵉ cran. À ne pas confondre avec l'accélération ci-dessus :
            // c'est le CURSEUR de vitesse. Seule la valeur 10 donne un rapport 1:1 — aux autres
            // crans Windows multiplie le déplacement et se met à sauter ou dupliquer des pixels,
            // donc la souris perd en précision même accélération coupée.
            list.Add(new Tweak
            {
                Id = "mouse_pointer_speed", Category = Cat.Souris, Recommended = true, Esport = true,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Vitesse du pointeur au 6ᵉ cran (rapport 1:1, sans perte de pixels)",
                Desc = "Met le curseur de vitesse de la souris exactement au milieu (valeur 10). C'est le seul cran où "
                     + "Windows ne multiplie pas ton déplacement : au-dessus il saute des pixels, en dessous il en duplique. "
                     + "Règle ta sensibilité dans le jeu et via le DPI de la souris, pas ici. Effet immédiat. "
                     + "« Rétablir » remet la valeur par défaut de Windows (qui est déjà 10).",
                BackupKeys = new[] { @"HKCU\Control Panel\Mouse" },
                Apply = () =>
                {
                    Sys.SetUser(@"Control Panel\Mouse", "MouseSensitivity", "10", RegistryValueKind.String);
                    if (Sys.SameUser) Native.SetMouseSpeed(10);
                },
                Revert = () =>
                {
                    Sys.SetUser(@"Control Panel\Mouse", "MouseSensitivity", "10", RegistryValueKind.String);
                    if (Sys.SameUser) Native.SetMouseSpeed(10);
                },
                Check = () => Sys.StrEquals(Sys.GetUser(@"Control Panel\Mouse", "MouseSensitivity"), "10")
            });

            // Veille USB au niveau du PÉRIPHÉRIQUE — l'étage que le plan d'alimentation ne couvre
            // pas. Chaque concentrateur porte sa propre case « Autoriser l'ordinateur à éteindre ce
            // périphérique » : tant qu'elle est cochée, le réveil d'un hub inactif coûte quelques
            // millisecondes au premier mouvement, pile quand on tenait une visée immobile.
            list.Add(new Tweak
            {
                Id = "usb_device_power", Category = Cat.Souris, Recommended = true, Esport = true,
                Name = "Interdire la mise en veille des concentrateurs USB (par périphérique)",
                Desc = "Refuse la mise en veille de CHAQUE concentrateur USB — "
                     + "ce que le réglage du plan d'alimentation ne fait pas, et qui survit au changement de plan. "
                     + "Windows n'endort un concentrateur que si tous ses appareils dorment déjà : une souris en cours d'usage n'y gagne rien. "
                     + "C'est la case « Autoriser l'ordinateur à éteindre ce périphérique » du Gestionnaire de périphériques. "
                     + "« Rétablir » la remet comme avant.",
                Apply = () =>
                {
                    UsbPower.Result r = UsbPower.Applique(0, null);
                    if (r.Total > 0 && r.Ok == 0)
                        throw new InvalidOperationException("aucun concentrateur n'a accepté le changement.");
                },
                Revert = () => UsbPower.Applique(1, null),
                Check = () => UsbPower.Etat()
            });

            list.Add(new Tweak
            {
                Id = "input_queues", Category = Cat.Souris, Reboot = true,
                Name = "Réduire les files d'attente souris/clavier (32 au lieu de 100)",
                Desc = "Réduit la réserve où Windows garde les mouvements en attente. Cela ne rend pas la souris plus rapide : la réserve ne sert que si le PC prend du retard. Expérimental.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Services\mouclass\Parameters",
                                     @"HKLM\SYSTEM\CurrentControlSet\Services\kbdclass\Parameters" },
                Apply = () =>
                {
                    Sys.SetMachine(@"SYSTEM\CurrentControlSet\Services\mouclass\Parameters", "MouseDataQueueSize", 32, RegistryValueKind.DWord);
                    Sys.SetMachine(@"SYSTEM\CurrentControlSet\Services\kbdclass\Parameters", "KeyboardDataQueueSize", 32, RegistryValueKind.DWord);
                },
                Revert = () =>
                {
                    Sys.SetMachine(@"SYSTEM\CurrentControlSet\Services\mouclass\Parameters", "MouseDataQueueSize", 100, RegistryValueKind.DWord);
                    Sys.SetMachine(@"SYSTEM\CurrentControlSet\Services\kbdclass\Parameters", "KeyboardDataQueueSize", 100, RegistryValueKind.DWord);
                },
                // Souris ET clavier : ce sont deux clés de service distinctes, l'une peut être
                // refusée sans l'autre, et l'app annonçait « appliqué » sur la foi de la souris seule.
                Check = () => Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Services\mouclass\Parameters", "MouseDataQueueSize"), 32)
                           && Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Services\kbdclass\Parameters", "KeyboardDataQueueSize"), 32)
            });

            list.Add(new Tweak
            {
                Id = "raw_mouse_fond", Category = Cat.Souris, Reboot = true,
                Name = "Souris rapide : moins de messages aux applications en arrière-plan (20 ms)",
                Desc = "Windows 11 limite déjà à 125 fois par seconde les mouvements envoyés aux applications en arrière-plan (chat vocal, logiciels RGB, enregistreurs) ; ici, 50 fois. "
                     + "Cela ne change pas la souris dans le jeu : cela peut libérer un peu de processeur avec une souris de 2000 à 8000 Hz et beaucoup d'applications ouvertes. "
                     + "N'aide que dans de rares cas. Contrepartie : un outil en arrière-plan qui suit la souris la voit moins souvent. Aucune mesure en jeu publiée ; Microsoft ne documente pas cette valeur.",
                BackupKeys = new[] { @"HKCU\Control Panel\Mouse" },
                Apply  = () => Sys.SetUser(@"Control Panel\Mouse", "RawMouseThrottleDuration", 20, RegistryValueKind.DWord),
                Revert = () => Sys.DelUser(@"Control Panel\Mouse", "RawMouseThrottleDuration"),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Control Panel\Mouse", "RawMouseThrottleDuration"), 20)
            });

            list.Add(new Tweak
            {
                Id = "sticky_keys_off", Category = Cat.Souris, Recommended = true, Esport = true,
                Name = "Désactiver les popups touches rémanentes / filtres (Shift x5)",
                Desc = "Plus de fenêtre « touches rémanentes » qui vole le focus en pleine partie quand on spamme Shift ou qu'on maintient une touche. "
                     + "Seul le raccourci est coupé : si tu te sers de ces fonctions, elles restent actives. Effet immédiat, aucun gain de latence.",
                BackupKeys = new[] { @"HKCU\Control Panel\Accessibility" },
                Apply = () =>
                {
                    ClavierJeu.CoupeDurablement(ClavierJeu.Remanentes, ClavierJeu.Filtres, ClavierJeu.Bascules);
                },
                Revert = () =>
                {
                    ClavierJeu.RemetDefaut(ClavierJeu.Remanentes, ClavierJeu.Filtres, ClavierJeu.Bascules);
                },
                Check = () => ClavierJeu.CoupeEnPlace(ClavierJeu.Remanentes, ClavierJeu.Filtres, ClavierJeu.Bascules)
            });

            list.Add(new Tweak
            {
                Id = "keyboard_delay", Category = Cat.Souris,
                Name = "Répétition clavier immédiate (KeyboardDelay = 0)",
                Desc = "Réduit le délai avant répétition d'une touche maintenue. Confort en édition/menus ; sans effet sur la latence d'une frappe simple.",
                BackupKeys = new[] { @"HKCU\Control Panel\Keyboard" },
                Apply = () => Sys.SetUser(@"Control Panel\Keyboard", "KeyboardDelay", "0", RegistryValueKind.String),
                Revert = () => Sys.SetUser(@"Control Panel\Keyboard", "KeyboardDelay", "1", RegistryValueKind.String),
                Check = () => Sys.StrEquals(Sys.GetUser(@"Control Panel\Keyboard", "KeyboardDelay"), "0")
            });

            // ================= ALIMENTATION & CPU =================
            list.Add(new Tweak
            {
                Id = "power_ultimate", Category = Cat.Alim, Recommended = !X3DDeuxCcd.Value, Esport = !X3DDeuxCcd.Value,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Activer le plan d'alimentation Performances ultimes",
                Desc = "Supprime les économies d'énergie qui endorment le CPU (latence de réveil des coeurs). Le plan est créé s'il n'existe pas." + (X3DDeuxCcd.Value ? NoteX3D : ""),
                Apply = () => Sys.EnableUltimatePlan(),
                Revert = () => Sys.RestoreBalancedPlan(),
                Check = () => Sys.UltimateActive()
            });

            // Seulement au catalogue des processeurs concernés. Placé ici, avant tous les réglages qui
            // écrivent dans le plan ACTIF : ils doivent tomber dans celui qui restera.
            if (X3DDeuxCcd.Value) list.Add(new Tweak
            {
                Id = "x3d_plan_equilibre", Category = Cat.Alim, Recommended = true, Esport = true,
                Risque = Risque.AnnulationNonGarantie, Preuve = NiveauPreuve.NonMesure,
                Name = "Ryzen X3D à deux CCD : plan Équilibré (le jeu garde le CCD à V-Cache)",
                Desc = "Ton processeur a deux groupes de cœurs (CCD), dont un seul porte le grand cache V-Cache, celui qui compte en jeu. "
                     + "Le pilote AMD met l'autre groupe au repos pendant un jeu pour que tout tienne à côté de ce cache. Les guides consacrés à ces processeurs conseillent pour cela le plan Équilibré ; "
                     + "des utilisateurs rapportent que ce repos n'a pas lieu en Performances élevées. Compte surtout quand un anticheat refuse le placement fait par ONYX. "
                     + "Gain non mesuré ici : compare avant et après dans ton jeu. Il faut aussi le Mode Jeu et la Game Bar. « Rétablir » remet le plan d'avant.",
                Apply = () => Sys.EnableBalancedPlan(),
                Revert = () => Sys.LeaveBalancedPlan(),
                // Pendant une partie, un profil de jeu peut avoir changé le plan : on juge celui d'avant.
                Check = () =>
                {
                    string plan = ProfilJeu.PlanHorsJeu();
                    return plan == null ? (bool?)null : string.Equals(plan, ProfilJeu.PlanEquilibre, StringComparison.OrdinalIgnoreCase);
                }
            });

            list.Add(new Tweak
            {
                Id = "power_throttling", Category = Cat.Alim, Recommended = true, Esport = true,
                Name = "Désactiver le Power Throttling (bridage énergétique des processus)",
                Desc = "Empêche Windows de brider les applications pour économiser l'énergie.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Control\Power\PowerThrottling" },
                Apply = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control\Power\PowerThrottling", "PowerThrottlingOff", 1, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SYSTEM\CurrentControlSet\Control\Power\PowerThrottling", "PowerThrottlingOff"),
                Check = () => Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Control\Power\PowerThrottling", "PowerThrottlingOff"), 1)
            });

            list.Add(new Tweak
            {
                Id = "usb_suspend", Category = Cat.Alim, Esport = true,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Désactiver la suspension sélective USB (plan actif)",
                Desc = "Évite que la souris/le clavier USB soient mis en veille par Windows. À appliquer après le plan Performances ultimes.",
                Apply = () => Sys.SetUsbSuspend(true),
                Revert = () => Sys.SetUsbSuspend(false),
                Check = () => Sys.PowerAcEquals("2a737441-1930-4402-8d77-b2bebba308a3", "48e6b7a6-50f5-4782-a5d4-53bb8f07e226", 0)
            });

            list.Add(new Tweak
            {
                Id = "hibernate_off", Category = Cat.Stockage,
                Risque = Risque.Fonction,
                Name = "Désactiver la veille prolongée (libère hiberfil.sys)",
                Desc = "Supprime l'hibernation ET le démarrage rapide : libère plusieurs Go sur le disque, arrêts 100 % « propres ». Optionnel.",
                Apply = () => Sys.RunThrow(Sys.Sys32("powercfg.exe"), "/hibernate off", "Désactivation de la veille prolongée"),
                Revert = () => Sys.RunThrow(Sys.Sys32("powercfg.exe"), "/hibernate on", "Réactivation de la veille prolongée"),
                Check = () => Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Control\Power", "HibernateEnabled"), 0)
            });

            list.Add(new Tweak
            {
                Id = "pcie_aspm_off", Category = Cat.Alim, Esport = true,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Désactiver l'économie d'énergie PCI Express (ASPM)",
                Desc = "Les liens PCIe (GPU, SSD NVMe, carte réseau) restent à pleine vitesse au lieu de se rendormir : supprime des micro-latences de réveil. « Rétablir » remet le niveau Modéré.",
                Apply = () => Sys.SetPowerValue("501a4d13-42af-4429-9fd1-a8218c268e20", "ee12f906-d277-404b-b6da-e5fa1a576df5", 0, 0),
                Revert = () => Sys.SetPowerValue("501a4d13-42af-4429-9fd1-a8218c268e20", "ee12f906-d277-404b-b6da-e5fa1a576df5", 1, 1),
                Check = () => Sys.PowerAcEquals("501a4d13-42af-4429-9fd1-a8218c268e20", "ee12f906-d277-404b-b6da-e5fa1a576df5", 0)
            });

            // ================= GPU & JEUX =================
            list.Add(new Tweak
            {
                Id = "hags", Category = Cat.Gpu, Reboot = true,
                Name = "Activer la planification GPU accélérée par matériel (HAGS)",
                Desc = "Confie la file d'attente de la carte graphique à la carte elle-même (NVIDIA GTX 10xx et plus, AMD RX 5000 et plus). À activer si tu utilises la génération d'images DLSS (Frame Generation), qui l'exige ; sinon l'écart est minime. Si un jeu affiche « dispositif de rendu perdu » (Overwatch…) : décoche, ou ☰ → Boutiques/crashs pour le couper avec preuve à l'appui.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Control\GraphicsDrivers" },
                Apply = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", 2, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode"),
                Check = () => Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode"), 2)
            });

            // Profil pilote NVIDIA à faible latence, CHOISI d'après la machine. Le mode « Ultra »
            // (+ 1 image pré-rendue) supprime la file d'attente de rendu, or c'est ce tampon qui
            // absorbe les à-coups du processeur : sur un PC limité par le CPU, il fait PERDRE des
            // images. On applique donc le profil sûr, et Ultra seulement quand la mesure en jeu
            // montre une carte graphique réellement à fond.
            list.Add(new Tweak
            {
                Id = "nv_latency_profile", Category = Cat.Gpu, Recommended = true, Esport = true,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Profil pilote NVIDIA à faible latence (adapté à ta machine)",
                Desc = "Réduit la latence côté pilote sans assécher la file de rendu : « Mode faible latence = Activé » "
                     + "et images pré-rendues laissées au jeu. Le mode « Ultra » n'est retenu QUE si la mesure « qui me "
                     + "limite ? » montre ta carte graphique à fond — sur un PC limité par le processeur, Ultra coûte des "
                     + "images et provoque des chutes brutales. Sans mesure : profil sûr, jamais Ultra à l'aveugle. "
                     + "Sans effet si tu n'as pas de GPU NVIDIA. « Rétablir » remet les réglages d'usine du pilote.",
                Apply = () =>
                {
                    if (!Sys.NvpiAvailable()) return;          // pas de GPU NVIDIA / outil absent : sans objet
                    double c, g; DateTime q;
                    if (!Bottleneck.LastMeasure(out c, out g, out q)) { c = -1; g = -1; }
                    if (!NvProfile.Applique(NvProfile.Recommande(c, g), null))
                        throw new InvalidOperationException("nvidiaProfileInspector a refusé le profil.");
                },
                Revert = () =>
                {
                    if (!Sys.NvpiAvailable()) return;
                    if (!NvProfile.Retire(null))
                        throw new InvalidOperationException("nvidiaProfileInspector a refusé le retour aux réglages d'usine.");
                },
                Check = () =>
                {
                    // « Indéterminé » quand on ne peut rien affirmer : pas d'outil, ou aucun profil
                    // encore posé par ONYX. Un Check qui répond null n'est JAMAIS compté comme une
                    // dérive — on ne crie pas au loup sans preuve.
                    if (!Sys.NvpiAvailable()) return null;
                    NvProfile.Kind pose; DateTime quand;
                    if (!NvProfile.Applique(out pose, out quand)) return null;
                    double c, g; DateTime q;
                    if (!Bottleneck.LastMeasure(out c, out g, out q)) { c = -1; g = -1; }
                    return pose == NvProfile.Recommande(c, g);
                }
            });

            list.Add(new Tweak
            {
                Id = "fso_disable", Category = Cat.Gpu,
                Preuve = NiveauPreuve.NonMesure,
                Name = "Désactiver les optimisations plein écran (vrai plein écran exclusif)",
                Desc = "Force l'ancien plein écran exclusif. Pour dépanner un jeu ancien qui saccade ou scintille en plein écran ; inutile si tes jeux tournent bien.",
                BackupKeys = new[] { @"HKCU\System\GameConfigStore" },
                Apply = () =>
                {
                    Sys.SetUser(@"System\GameConfigStore", "GameDVR_FSEBehaviorMode", 2, RegistryValueKind.DWord);
                    Sys.SetUser(@"System\GameConfigStore", "GameDVR_HonorUserFSEBehaviorMode", 1, RegistryValueKind.DWord);
                    Sys.SetUser(@"System\GameConfigStore", "GameDVR_DXGIHonorFSEWindowsCompatible", 1, RegistryValueKind.DWord);
                    Sys.SetUser(@"System\GameConfigStore", "GameDVR_EFSEFeatureFlags", 0, RegistryValueKind.DWord);
                },
                Revert = () =>
                {
                    Sys.DelUser(@"System\GameConfigStore", "GameDVR_FSEBehaviorMode");
                    Sys.DelUser(@"System\GameConfigStore", "GameDVR_HonorUserFSEBehaviorMode");
                    Sys.DelUser(@"System\GameConfigStore", "GameDVR_DXGIHonorFSEWindowsCompatible");
                    Sys.DelUser(@"System\GameConfigStore", "GameDVR_EFSEFeatureFlags");
                },
                Check = () => Sys.IntEquals(Sys.GetUser(@"System\GameConfigStore", "GameDVR_FSEBehaviorMode"), 2)
            });

            list.Add(new Tweak
            {
                Id = "profils_jeux_auto", Category = Cat.Gpu, Recommended = true, Esport = true,
                Preuve = NiveauPreuve.NonMesure,
                Name = "Profil automatique pour tous les jeux installés",
                Desc = "Au lancement d'un jeu, ONYX le met en priorité Haute, l'oriente vers les meilleurs cœurs (CCD à V-Cache, cœurs P) et choisit le plan d'alimentation, "
                     + "puis remet tout à la sortie. Sans ce réglage, seuls les jeux choisis un par un dans « Priorité CPU par jeu » en profitent. "
                     + "ONYX doit rester ouvert (zone de notification). Aucune injection, aucune lecture du jeu ; si un anticheat refuse, le jeu est laissé tel quel. "
                     + "Un jeu mis sur « Désactivé » dans « Priorité CPU par jeu » n'est jamais touché. Gain non mesuré : il dépend du jeu et du processeur.",
                Apply = () =>
                {
                    // Un simple fichier d'ONYX : rien au journal d'origine, donc « Rétablir » passe par Revert().
                    EtatOrigineMachine.RevertRequis();
                    ProfilJeu.PourTous = true;
                },
                Revert = () => ProfilJeu.PourTous = false,
                Check = () => ProfilJeu.PourTous
            });

            list.Add(new Tweak
            {
                Id = "game_mode", Category = Cat.Gpu, Recommended = true, Esport = true,
                Name = "Activer le Mode Jeu de Windows",
                Desc = "Windows donne la priorité CPU/GPU au jeu au premier plan et suspend certaines tâches de fond.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\GameBar" },
                Apply = () =>
                {
                    Sys.SetUser(@"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1, RegistryValueKind.DWord);
                    Sys.SetUser(@"Software\Microsoft\GameBar", "AllowAutoGameMode", 1, RegistryValueKind.DWord);
                },
                Revert = () =>
                {
                    Sys.DelUser(@"Software\Microsoft\GameBar", "AutoGameModeEnabled");
                    Sys.DelUser(@"Software\Microsoft\GameBar", "AllowAutoGameMode");
                },
                Check = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\GameBar", "AutoGameModeEnabled"), 1)
            });

            list.Add(new Tweak
            {
                Id = "gamedvr_off", Category = Cat.Gpu, Recommended = !X3DDeuxCcd.Value, Esport = !X3DDeuxCcd.Value,
                Risque = Risque.Fonction,
                Name = "Désactiver Game DVR / captures Xbox Game Bar",
                Desc = "Supprime l'enregistrement d'écran en arrière-plan (source classique de stutter et de latence)." + (X3DDeuxCcd.Value ? NoteX3DGameBar : ""),
                BackupKeys = new[] { @"HKCU\System\GameConfigStore",
                                     @"HKCU\Software\Microsoft\Windows\CurrentVersion\GameDVR",
                                     @"HKLM\SOFTWARE\Policies\Microsoft\Windows\GameDVR" },
                Apply = () =>
                {
                    Sys.SetUser(@"System\GameConfigStore", "GameDVR_Enabled", 0, RegistryValueKind.DWord);
                    Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0, RegistryValueKind.DWord);
                    Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR", 0, RegistryValueKind.DWord);
                },
                Revert = () =>
                {
                    Sys.SetUser(@"System\GameConfigStore", "GameDVR_Enabled", 1, RegistryValueKind.DWord);
                    Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 1, RegistryValueKind.DWord);
                    Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR");
                },
                // La valeur utilisateur passe presque toujours ; c'est la STRATÉGIE en HKLM qui peut
                // être refusée ou réécrite par une politique d'entreprise. Vérifier les deux.
                Check = () => Sys.IntEquals(Sys.GetUser(@"System\GameConfigStore", "GameDVR_Enabled"), 0)
                           && Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR"), 0)
            });

            list.Add(new Tweak
            {
                // L'inverse de gamedvr_off : jamais dans un préréglage. Refusé tant que la capture est
                // coupée par ONYX ou par une stratégie (il ne servirait à rien et laisserait croire l'inverse).
                Id = CaptureFond.IdReglage, Category = Cat.Gpu,
                Name = "Garder les 30 dernières secondes (Win+Alt+G)",
                Desc = "Windows garde en mémoire les 30 dernières secondes. Coût non mesuré sur ton PC : mesure-le.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\GameDVR" },
                Apply = () =>
                {
                    string refus = CaptureFond.Refus();
                    if (refus != null) throw new InvalidOperationException(refus);
                    Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 1, RegistryValueKind.DWord);
                    Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\GameDVR", "HistoricalCaptureEnabled", 1, RegistryValueKind.DWord);
                    Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\GameDVR", "HistoricalBufferLength", 30, RegistryValueKind.DWord);
                    Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\GameDVR", "HistoricalBufferLengthUnit", 1, RegistryValueKind.DWord);   // 1 = secondes
                },
                // Repli si l'état d'origine manque : « coupé », le réglage par défaut de Windows.
                Revert = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\GameDVR", "HistoricalCaptureEnabled", 0, RegistryValueKind.DWord),
                Check = () => CaptureFond.Lit() == CaptureFond.Etat.Active
            });

            list.Add(new Tweak
            {
                // Hors de tout preset depuis la 16.03 : c'est un correctif d'affichage, pas un gain.
                // Sur le PC de test, son effet sur le temps du pilote graphique n'a pas pu être
                // tranché (deux outils de mesure se contredisent). Voir aussi LeviersLatence.
                Id = "mpo_off", Category = Cat.Gpu, Reboot = true,
                Preuve = NiveauPreuve.NonMesure,
                Name = "Désactiver le MultiPlane Overlay (MPO)",
                Desc = "Corrige scintillements, stutter et frame pacing irrégulier liés au MPO sur certains écrans/GPU "
                     + "(fix historiquement conseillé par NVIDIA). À cocher seulement si tu as ces symptômes : sans "
                     + "MPO, Windows compose toute l'image par le chemin de rendu de la carte graphique. Effet sur la "
                     + "latence non tranché sur le PC de test, donc dans aucun preset.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Microsoft\Windows\Dwm" },
                Apply = () => Sys.SetMachine(@"SOFTWARE\Microsoft\Windows\Dwm", "OverlayTestMode", 5, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SOFTWARE\Microsoft\Windows\Dwm", "OverlayTestMode"),
                Check = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Microsoft\Windows\Dwm", "OverlayTestMode"), 5)
            });

            list.Add(new Tweak
            {
                Id = "gamebar_popup", Category = Cat.Gpu, Esport = true,
                Risque = Risque.Fonction,
                Name = "Désactiver l'ouverture de la Xbox Game Bar (Win+G / bouton manette)",
                Desc = "La Game Bar ne s'ouvre plus par-dessus le jeu (touche Win+G ou bouton Xbox de la manette).",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\GameBar" },
                Apply = () =>
                {
                    Sys.SetUser(@"Software\Microsoft\GameBar", "UseNexusForGameBarEnabled", 0, RegistryValueKind.DWord);
                    Sys.SetUser(@"Software\Microsoft\GameBar", "ShowStartupPanel", 0, RegistryValueKind.DWord);
                },
                Revert = () =>
                {
                    Sys.DelUser(@"Software\Microsoft\GameBar", "UseNexusForGameBarEnabled");
                    Sys.DelUser(@"Software\Microsoft\GameBar", "ShowStartupPanel");
                },
                Check = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\GameBar", "UseNexusForGameBarEnabled"), 0)
            });

            list.Add(new Tweak
            {
                Id = "windowed_flip", Category = Cat.Gpu, Recommended = true, Esport = true,
                Preuve = NiveauPreuve.Mesure,
                Name = "Optimisations pour les jeux en fenêtré (modèle flip, Windows 11)",
                Desc = "Active le nouveau modèle de présentation pour les jeux en fenêtré/borderless : latence proche du plein écran exclusif. Sans effet sur Windows 10.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\DirectX\UserGpuPreferences" },
                Apply = () => Sys.SetDxToken("SwapEffectUpgradeEnable", "1"),
                Revert = () => Sys.SetDxToken("SwapEffectUpgradeEnable", null),
                Check = () => Sys.DxTokenEquals("SwapEffectUpgradeEnable", "1")
            });

            // ================= SYSTÈME & PLANIFICATEUR =================
            list.Add(new Tweak
            {
                Id = "sysresp", Category = Cat.Systeme,
                Preuve = NiveauPreuve.NonMesure,
                Name = "SystemResponsiveness = 10 (priorité aux applications)",
                Desc = "Réserve moins de CPU aux tâches multimédia de fond (20 % par défaut, 10 % ici). Effet non démontré en jeu : ne joue que sur les fils inscrits au service multimédia (MMCSS). À garder si ta mesure avant/après le confirme.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile" },
                Apply = () => Sys.SetMachine(MMKey, "SystemResponsiveness", 10, RegistryValueKind.DWord),
                Revert = () => Sys.SetMachine(MMKey, "SystemResponsiveness", 20, RegistryValueKind.DWord),
                Check = () => Sys.IntEquals(Sys.GetMachine(MMKey, "SystemResponsiveness"), 10)
            });

            list.Add(new Tweak
            {
                Id = "w32ps", Category = Cat.Systeme,
                Preuve = NiveauPreuve.NonMesure,
                Name = "Win32PrioritySeparation = 38 (quanta courts, priorité premier plan)",
                Desc = "Demande des tours de processeur courts, avec priorité au programme au premier plan. Sur un Windows de bureau, la valeur d'origine (2) donne déjà le même partage : utile seulement si un autre outil l'a changée.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Control\PriorityControl" },
                Apply = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control\PriorityControl", "Win32PrioritySeparation", 38, RegistryValueKind.DWord),
                Revert = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control\PriorityControl", "Win32PrioritySeparation", 2, RegistryValueKind.DWord),
                Check = () => Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Control\PriorityControl", "Win32PrioritySeparation"), 38)
            });

            list.Add(new Tweak
            {
                Id = "games_task", Category = Cat.Systeme,
                Name = "Profil MMCSS 'Games' : priorité CPU/GPU haute pour les jeux",
                Desc = "Monte la priorité du profil multimédia « Games » de Windows. Ne change rien pour un jeu qui ne s'inscrit pas à ce profil, et aucun n'a été vu le faire.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile" },
                Apply = () =>
                {
                    Sys.SetMachine(GamesKey, "GPU Priority", 8, RegistryValueKind.DWord);
                    Sys.SetMachine(GamesKey, "Priority", 6, RegistryValueKind.DWord);
                    Sys.SetMachine(GamesKey, "Scheduling Category", "High", RegistryValueKind.String);
                    Sys.SetMachine(GamesKey, "SFIO Priority", "High", RegistryValueKind.String);
                },
                Revert = () =>
                {
                    Sys.SetMachine(GamesKey, "GPU Priority", 8, RegistryValueKind.DWord);
                    Sys.SetMachine(GamesKey, "Priority", 2, RegistryValueKind.DWord);
                    Sys.SetMachine(GamesKey, "Scheduling Category", "Medium", RegistryValueKind.String);
                    Sys.SetMachine(GamesKey, "SFIO Priority", "Normal", RegistryValueKind.String);
                },
                Check = () => Sys.StrEquals(Sys.GetMachine(GamesKey, "Scheduling Category"), "High")
            });

            list.Add(new Tweak
            {
                Id = "netthrottle", Category = Cat.Systeme,
                Preuve = NiveauPreuve.NonMesure,
                Name = "Désactiver le NetworkThrottlingIndex (bridage réseau multimédia)",
                Desc = "Supprime la limite de paquets réseau traités par milliseconde pendant la lecture multimédia. Effet non démontré sur le ping : la limite ne s'applique que pendant une lecture multimédia. À garder si ta mesure avant/après le confirme.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile" },
                Apply = () => Sys.SetMachine(MMKey, "NetworkThrottlingIndex", unchecked((int)0xFFFFFFFF), RegistryValueKind.DWord),
                Revert = () => Sys.SetMachine(MMKey, "NetworkThrottlingIndex", 10, RegistryValueKind.DWord),
                Check = () => Sys.IntEquals(Sys.GetMachine(MMKey, "NetworkThrottlingIndex"), -1)
            });

            list.Add(new Tweak
            {
                // SORTI DU PRÉRÉGLAGE eSPORT. Son propre nom dit « EXPÉRIMENTAL » et sa
                // description dit « à tester » : un réglage dont on ignore l'effet n'a pas sa place
                // dans un lot qui s'applique sans qu'on le regarde. Et sa mesure est sans ambiguïté
                // — il AUGMENTE les interruptions de 40 % sur une machine 16 threads, alors que le
                // préréglage eSport est censé réduire la latence. Il reste offert et explicité.
                Id = "dynamic_tick", Category = Cat.Systeme, Reboot = true,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Désactiver le tick dynamique du noyau (bcdedit) — EXPÉRIMENTAL",
                Desc = "Timer noyau à cadence fixe : chaque cœur reçoit un tick régulier au lieu de rester silencieux quand il est inactif. Peut lisser la latence sur certaines machines. LE COÛT EST MESURABLE ET IL EST GROS : sur une machine 16 threads avec un minuteur à 0,5 ms, forcer le tick constant fait passer les interruptions de ~34 000 à ~48 000 par seconde, soit +40 %. Chacune préempte le cœur où elle tombe. Si ton objectif est de RÉDUIRE les préemptions, laisse ce réglage éteint : il fait l'inverse. Il ne se justifie que si tu constates, mesure à l'appui, une latence plus régulière avec. À tester, réversible.",
                Apply = () => Sys.RunThrow(Sys.Sys32("bcdedit.exe"), "/set disabledynamictick yes", "bcdedit disabledynamictick"),
                Revert = () => Sys.RunThrow(Sys.Sys32("bcdedit.exe"), "/deletevalue disabledynamictick", "bcdedit deletevalue"),
                Check = () =>
                {
                    NativeResult r = Sys.Run(Sys.Sys32("bcdedit.exe"), "/enum {current}");
                    if (r.ExitCode != 0) return null; // pas admin (mode test) ou accès refusé
                    Match m = Regex.Match(r.Output, @"disabledynamictick\s+(\S+)", RegexOptions.IgnoreCase);
                    if (!m.Success) return false;
                    string v = m.Groups[1].Value;
                    return v.Equals("Yes", StringComparison.OrdinalIgnoreCase)
                        || v.Equals("Oui", StringComparison.OrdinalIgnoreCase)
                        || v.Equals("True", StringComparison.OrdinalIgnoreCase);
                }
            });

            list.Add(new Tweak
            {
                Id = "timer_global", Category = Cat.Systeme, Reboot = true,
                Preuve = NiveauPreuve.NonMesure,
                Name = "Timer haute résolution GLOBAL (Windows 11)",
                Desc = "Depuis Windows 10 2004, une demande de minuteur fin ne s'applique QU'AU PROCESSUS qui la fait. Ce réglage restaure l'ancien comportement : la demande la plus fine s'impose à toute la machine. LE COÛT, MESURÉ : un seul logiciel demandant 0,5 ms fait ticker tous les cœurs actifs à 2 000 Hz. Sur une machine 16 threads, cela représentait 18 000 interruptions par seconde, soit 53 % de TOUTES les interruptions de la machine — plus que la carte graphique, le réseau et le stockage réunis. En échange, l'ordonnanceur est plus réactif partout, pas seulement dans le jeu. C'est un arbitrage, pas une évidence : mesure les deux avant de trancher. Complète la case « Timer 1 ms » de cette app.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\kernel" },
                Apply = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control\Session Manager\kernel", "GlobalTimerResolutionRequests", 1, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SYSTEM\CurrentControlSet\Control\Session Manager\kernel", "GlobalTimerResolutionRequests"),
                Check = () => Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Control\Session Manager\kernel", "GlobalTimerResolutionRequests"), 1)
            });

            list.Add(new Tweak
            {
                Id = "paging_executive", Category = Cat.Systeme, Reboot = true,
                Name = "Garder le noyau en RAM (DisablePagingExecutive)",
                Desc = "Empêche Windows de paginer le code noyau/pilotes vers le disque. Avec assez de mémoire, Windows ne le fait déjà pas : aucun gain attendu. À éviter sous 16 Go de RAM.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management" },
                Apply = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management", "DisablePagingExecutive", 1, RegistryValueKind.DWord),
                Revert = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management", "DisablePagingExecutive", 0, RegistryValueKind.DWord),
                Check = () => Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management", "DisablePagingExecutive"), 1)
            });

            list.Add(new Tweak
            {
                Id = "hpet_cleanup", Category = Cat.Systeme, Recommended = true, Esport = true, Reboot = true,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Nettoyage : retirer useplatformclock / useplatformtick (HPET forcé)",
                Desc = "D'anciens guides forçaient l'HPET, ce qui DÉGRADE la latence sur les PC modernes. Ce nettoyage supprime ces réglages s'ils existent. « Rétablir » n'a rien à faire : leur absence EST le défaut Windows.",
                Apply = () =>
                {
                    // Tolérant : code retour non nul = la valeur n'existait pas (déjà propre).
                    Sys.Run(Sys.Sys32("bcdedit.exe"), "/deletevalue useplatformclock");
                    Sys.Run(Sys.Sys32("bcdedit.exe"), "/deletevalue useplatformtick");
                },
                Revert = () => { /* rien à rétablir : l'absence est le défaut Windows */ },
                Check = () =>
                {
                    NativeResult r = Sys.Run(Sys.Sys32("bcdedit.exe"), "/enum {current}");
                    if (r.ExitCode != 0) return null;
                    bool dirty = r.Output.IndexOf("useplatformclock", StringComparison.OrdinalIgnoreCase) >= 0
                              || r.Output.IndexOf("useplatformtick", StringComparison.OrdinalIgnoreCase) >= 0;
                    return !dirty;
                }
            });

            list.Add(new Tweak
            {
                Id = "svchost_group", Category = Cat.Systeme, Reboot = true,
                Name = "Regrouper les services système (svchost) — moins de processus, un peu moins de RAM",
                Desc = "Depuis Windows 10, chaque service tourne dans son propre processus svchost sur les PC de 3,5 Go de RAM ou plus (meilleure isolation, mais des dizaines de processus et un surcoût mémoire). Ce réglage les regroupe : moins de lignes dans le Gestionnaire des tâches et quelques dizaines de Mo de RAM récupérés. Contrepartie : un service fautif est un peu moins isolé. 100 % réversible (« Rétablir » remet le comportement Windows par défaut), effet au redémarrage.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Control" },
                Apply = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control", "SvcHostSplitThresholdInKB", unchecked((int)0xFFFFFFFF), RegistryValueKind.DWord),
                Revert = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control", "SvcHostSplitThresholdInKB", 3670016, RegistryValueKind.DWord),
                Check = () => Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Control", "SvcHostSplitThresholdInKB"), -1)
            });

            // ================= RAPIDITÉ & DÉMARRAGE =================
            list.Add(new Tweak
            {
                Id = "visualfx", Category = Cat.Rapidite, Esport = true,
                Name = "Effets visuels : réglé sur « Meilleures performances »",
                Desc = "Désactive animations et ombres de Windows : interface plus sèche mais plus rapide. Prend pleinement effet à la prochaine session.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects" },
                Apply = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting", 2, RegistryValueKind.DWord),
                Revert = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting", 0, RegistryValueKind.DWord),
                Check = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting"), 2)
            });

            list.Add(new Tweak
            {
                Id = "startup_delay", Category = Cat.Rapidite, Esport = true,
                Name = "Supprimer le délai de lancement des applis au démarrage",
                Desc = "Windows retarde artificiellement les applications du démarrage ; ce réglage supprime ce délai (StartupDelayInMSec = 0).",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize" },
                Apply = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize", "StartupDelayInMSec", 0, RegistryValueKind.DWord),
                Revert = () => Sys.DelUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize", "StartupDelayInMSec"),
                Check = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize", "StartupDelayInMSec"), 0)
            });

            list.Add(new Tweak
            {
                Id = "menu_delay", Category = Cat.Rapidite,
                Name = "Menus instantanés (MenuShowDelay = 0)",
                Desc = "Ne change rien en jeu, mais l'interface Windows répond immédiatement. Prend effet à la prochaine session.",
                BackupKeys = new[] { @"HKCU\Control Panel\Desktop" },
                Apply = () => Sys.SetUser(@"Control Panel\Desktop", "MenuShowDelay", "0", RegistryValueKind.String),
                Revert = () => Sys.SetUser(@"Control Panel\Desktop", "MenuShowDelay", "400", RegistryValueKind.String),
                Check = () => Sys.StrEquals(Sys.GetUser(@"Control Panel\Desktop", "MenuShowDelay"), "0")
            });

            list.Add(new Tweak
            {
                Id = "transparency", Category = Cat.Rapidite,
                Name = "Désactiver la transparence de l'interface",
                Desc = "Moins de travail de composition pour le GPU sur le bureau. Effet purement cosmétique en jeu.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize" },
                Apply = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 0, RegistryValueKind.DWord),
                Revert = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 1, RegistryValueKind.DWord),
                Check = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency"), 0)
            });

            list.Add(new Tweak
            {
                Id = "fastboot_off", Category = Cat.Rapidite, Reboot = true,
                Risque = Risque.Fonction,
                Name = "Désactiver le démarrage rapide (Fast Startup)",
                Desc = "Le démarrage rapide peut laisser pilotes/services dans un état dégradé au fil des arrêts. Boot un peu plus long mais plus « propre ». Optionnel.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Power" },
                Apply = () =>
                {
                    // « Rétablir » passe par le Revert() ci-dessous avant le journal : il réactive la
                    // veille prolongée avant HiberbootEnabled=1 (sinon la page Marche/Arrêt peut planter).
                    EtatOrigineMachine.RevertRequis();
                    Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled", 0, RegistryValueKind.DWord);
                },
                Revert = () =>
                {
                    // Le démarrage rapide REPOSE sur la veille prolongée : il range la session
                    // système dans hiberfil.sys. Réactiver l'un pendant que l'autre est coupé
                    // écrit un état que Windows ne produit jamais (HiberbootEnabled=1 avec
                    // HibernateEnabled=0) — et la page « Marche/Arrêt » des Paramètres, qui
                    // affiche justement ces deux options, peut alors planter en la lisant.
                    if (!Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Control\Power", "HibernateEnabled"), 1))
                        Sys.RunThrow(Sys.Sys32("powercfg.exe"), "/hibernate on", "Réactivation de la veille prolongée (requise par le démarrage rapide)");
                    Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled", 1, RegistryValueKind.DWord);
                },
                Check = () => Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled"), 0)
            });

            list.Add(new Tweak
            {
                Id = "edge_background", Category = Cat.Rapidite,
                Name = "Empêcher Microsoft Edge de tourner en fond / au démarrage",
                Desc = "Coupe le « Startup Boost » et le mode arrière-plan d'Edge : moins de processus et de RAM utilisés quand Edge est fermé.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\Microsoft\Edge" },
                Apply = () =>
                {
                    Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Edge", "StartupBoostEnabled", 0, RegistryValueKind.DWord);
                    Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Edge", "BackgroundModeEnabled", 0, RegistryValueKind.DWord);
                },
                Revert = () =>
                {
                    Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Edge", "StartupBoostEnabled");
                    Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Edge", "BackgroundModeEnabled");
                },
                Check = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Edge", "StartupBoostEnabled"), 0)
            });

            list.Add(new Tweak
            {
                Id = "chrome_bg_off", Category = Cat.Rapidite,
                Name = "Empêcher Google Chrome de tourner en arrière-plan",
                Desc = "Chrome garde des processus et le GPU actifs même fenêtre fermée. Cette politique coupe le mode arrière-plan : autant de ressources rendues au jeu. Sans effet si tu n'as pas Chrome. « Rétablir » l'annule.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\Google\Chrome" },
                Apply = () => Sys.SetMachine(@"SOFTWARE\Policies\Google\Chrome", "BackgroundModeEnabled", 0, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SOFTWARE\Policies\Google\Chrome", "BackgroundModeEnabled"),
                Check = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Google\Chrome", "BackgroundModeEnabled"), 0)
            });

            list.Add(new Tweak
            {
                Id = "widgets_off", Category = Cat.Rapidite,
                Risque = Risque.Fonction,
                Name = "Désactiver les Widgets (Windows 11) / Actualités (Windows 10)",
                Desc = "Supprime le processus Widgets/Actualités qui tourne en permanence en arrière-plan. Plein effet à la prochaine session.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\Microsoft\Dsh", @"HKLM\SOFTWARE\Policies\Microsoft\Windows\Windows Feeds" },
                // Deux stratégies : Dsh pour Windows 11, Windows Feeds pour Windows 10. Les deux sont écrites
                // (chacune est ignorée par l'autre Windows), la relecture porte sur celle qui compte ici.
                Apply = () =>
                {
                    Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", 0, RegistryValueKind.DWord);
                    Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Windows\Windows Feeds", "EnableFeeds", 0, RegistryValueKind.DWord);
                },
                Revert = () =>
                {
                    Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests");
                    Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Windows\Windows Feeds", "EnableFeeds");
                },
                Check = () => Sys.EstWindows10
                    ? Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Windows\Windows Feeds", "EnableFeeds"), 0)
                    : Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests"), 0)
            });

            list.Add(new Tweak
            {
                Id = "search_bing_off", Category = Cat.Rapidite,
                Risque = Risque.Fonction,
                Name = "Recherche du menu Démarrer 100 % locale (sans Bing)",
                Desc = "Le menu Démarrer ne consulte plus le web à chaque frappe : résultats instantanés et moins de réseau en fond.",
                BackupKeys = new[] { @"HKCU\Software\Policies\Microsoft\Windows\Explorer" },
                Apply = () => Sys.SetUser(@"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", 1, RegistryValueKind.DWord),
                Revert = () => Sys.DelUser(@"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions"),
                Check = () => Sys.IntEquals(Sys.GetUser(@"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions"), 1)
            });

            list.Add(new Tweak
            {
                Id = "fast_shutdown", Category = Cat.Rapidite,
                Risque = Risque.Fonction,
                Name = "Arrêt / redémarrage du PC plus rapide",
                Desc = "Réduit le délai d'attente des services à l'arrêt (5 s -> 2 s) et ferme automatiquement les applications qui bloquent. (Valeur d'origine : 5000, rétablie par le bouton Rétablir.) Windows 11 26H2 ne lit pas AutoEndTasks : seul le délai des services y agit.",
                BackupKeys = new[] { @"HKCU\Control Panel\Desktop" },
                Apply = () =>
                {
                    Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control", "WaitToKillServiceTimeout", "2000", RegistryValueKind.String);
                    Sys.SetUser(@"Control Panel\Desktop", "AutoEndTasks", "1", RegistryValueKind.String);
                },
                Revert = () =>
                {
                    Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control", "WaitToKillServiceTimeout", "5000", RegistryValueKind.String);
                    Sys.DelUser(@"Control Panel\Desktop", "AutoEndTasks");
                },
                // Les deux ruches : la valeur machine peut être refusée pendant que la valeur
                // utilisateur passe. N'en vérifier qu'une affichait « appliqué » sur une moitié.
                Check = () => Sys.StrEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Control", "WaitToKillServiceTimeout"), "2000")
                           && Sys.StrEquals(Sys.GetUser(@"Control Panel\Desktop", "AutoEndTasks"), "1")
            });

            list.Add(new Tweak
            {
                Id = "mousehover_fast", Category = Cat.Rapidite,
                Name = "Infobulles et survol instantanés (MouseHoverTime = 10)",
                Desc = "La barre des tâches et l'Explorateur réagissent au survol sans le délai de 400 ms. Confort uniquement.",
                BackupKeys = new[] { @"HKCU\Control Panel\Mouse" },
                Apply = () => Sys.SetUser(@"Control Panel\Mouse", "MouseHoverTime", "10", RegistryValueKind.String),
                Revert = () => Sys.SetUser(@"Control Panel\Mouse", "MouseHoverTime", "400", RegistryValueKind.String),
                Check = () => Sys.StrEquals(Sys.GetUser(@"Control Panel\Mouse", "MouseHoverTime"), "10")
            });

            list.Add(new Tweak
            {
                Id = "ntfs_memoryusage", Category = Cat.Rapidite, Reboot = true,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Augmenter le cache NTFS (NtfsMemoryUsage = 2)",
                Desc = "Windows garde plus de métadonnées de fichiers en RAM : navigation disque plus rapide. Conseillé avec 16 Go de RAM ou plus.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Control\FileSystem" },
                Apply = () => Sys.RunThrow(Sys.Sys32("fsutil.exe"), "behavior set memoryusage 2", "Réglage du cache NTFS"),
                Revert = () => Sys.RunThrow(Sys.Sys32("fsutil.exe"), "behavior set memoryusage 1", "Réglage du cache NTFS"),
                Check = () => Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Control\FileSystem", "NtfsMemoryUsage"), 2)
            });

            list.Add(new Tweak
            {
                Id = "ntfs_83_off", Category = Cat.Rapidite,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Désactiver les noms courts 8.3 (NTFS)",
                Desc = "Supprime la génération des noms de fichiers hérités du DOS : créations/listages plus rapides dans les gros dossiers. Seuls de très vieux logiciels 16 bits en dépendent.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Control\FileSystem" },
                Apply = () => Sys.RunThrow(Sys.Sys32("fsutil.exe"), "behavior set disable8dot3 1", "Désactivation des noms 8.3"),
                Revert = () => Sys.RunThrow(Sys.Sys32("fsutil.exe"), "behavior set disable8dot3 2", "Rétablissement des noms 8.3 (défaut par volume)"),
                Check = () => Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Control\FileSystem", "NtfsDisable8dot3NameCreation"), 1)
            });

            // ================= SERVICES & ARRIÈRE-PLAN =================
            list.Add(new Tweak
            {
                Id = "bg_apps", Category = Cat.Services,
                Risque = Risque.Fonction,
                Name = "Désactiver les applications en arrière-plan (UWP)",
                Desc = "Empêche les applications du Store de tourner en fond. Peut retarder certaines notifications d'applis du Store. Si un jeu Store/Game Pass a une boutique qui charge à l'infini, rétablis ce réglage (ou menu ☰ → Boutiques en jeu).",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications" },
                Apply = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled", 1, RegistryValueKind.DWord),
                Revert = () => Sys.DelUser(@"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled"),
                Check = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled"), 1)
            });

            list.Add(new Tweak
            {
                Id = "sysmain_off", Category = Cat.Services,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Désactiver SysMain / Superfetch",
                Desc = "Coupe le préchargement des applications que tu ouvres souvent. À essayer seulement si SysMain occupe vraiment ton disque ou ton processeur. Sur un disque dur mécanique : à ÉVITER, les chargements ralentissent.",
                Apply = () => Sys.ConfigureService("SysMain", "disabled", true, false),
                Revert = () => Sys.ConfigureService("SysMain", "auto", false, true),
                Check = () => Sys.ServiceDisabled("SysMain")
            });

            list.Add(new Tweak
            {
                Id = "diagtrack_off", Category = Cat.Services,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Désactiver la télémétrie (service DiagTrack)",
                Desc = "Arrête le service « Expériences utilisateur connectées et télémétrie » : moins d'activité disque/réseau en fond.",
                Apply = () => Sys.ConfigureService("DiagTrack", "disabled", true, false),
                Revert = () => Sys.ConfigureService("DiagTrack", "delayed-auto", false, true),
                Check = () => Sys.ServiceDisabled("DiagTrack")
            });

            list.Add(new Tweak
            {
                Id = "wsearch_off", Category = Cat.Services,
                Risque = Risque.Fonction,
                Name = "Désactiver l'indexation de la recherche (service Windows Search)",
                Desc = "Supprime l'activité disque/CPU de l'indexeur. CONTREPARTIE : la recherche de fichiers dans l'Explorateur devient lente. À réserver aux PC 100 % jeu.",
                Apply = () => Sys.ConfigureService("WSearch", "disabled", true, false),
                Revert = () => Sys.ConfigureService("WSearch", "delayed-auto", false, true),
                Check = () => Sys.ServiceDisabled("WSearch")
            });

            list.Add(new Tweak
            {
                Id = "delivery_opt_off", Category = Cat.Services,
                Name = "Désactiver le partage P2P des mises à jour (Delivery Optimization)",
                Desc = "Windows n'envoie plus les mises à jour aux autres PC via votre connexion : moins de réseau et de disque en arrière-plan.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization" },
                Apply = () => Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode", 0, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode"),
                Check = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode"), 0)
            });

            list.Add(new Tweak
            {
                Id = "content_delivery_off", Category = Cat.Services, Recommended = true, Esport = true,
                Name = "Bloquer les suggestions et applis sponsorisées de Windows",
                Desc = "Stoppe les « suggestions », conseils et applications promues que Windows installe/affiche tout seul en arrière-plan.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager" },
                Apply = () =>
                {
                    string cdm = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
                    Sys.SetUser(cdm, "SilentInstalledAppsEnabled", 0, RegistryValueKind.DWord);
                    Sys.SetUser(cdm, "SystemPaneSuggestionsEnabled", 0, RegistryValueKind.DWord);
                    Sys.SetUser(cdm, "SoftLandingEnabled", 0, RegistryValueKind.DWord);
                    Sys.SetUser(cdm, "SubscribedContent-338388Enabled", 0, RegistryValueKind.DWord);
                },
                Revert = () =>
                {
                    string cdm = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
                    Sys.DelUser(cdm, "SilentInstalledAppsEnabled");
                    Sys.DelUser(cdm, "SystemPaneSuggestionsEnabled");
                    Sys.DelUser(cdm, "SoftLandingEnabled");
                    Sys.DelUser(cdm, "SubscribedContent-338388Enabled");
                },
                Check = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SilentInstalledAppsEnabled"), 0)
            });

            list.Add(new Tweak
            {
                Id = "wer_off", Category = Cat.Services,
                Name = "Désactiver le rapport d'erreurs Windows (WER)",
                Desc = "Plus de collecte/envoi de rapports après un plantage : évite les pics disque/CPU de WerFault en pleine session.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Microsoft\Windows\Windows Error Reporting" },
                Apply = () => Sys.SetMachine(@"SOFTWARE\Microsoft\Windows\Windows Error Reporting", "Disabled", 1, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SOFTWARE\Microsoft\Windows\Windows Error Reporting", "Disabled"),
                Check = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Microsoft\Windows\Windows Error Reporting", "Disabled"), 1)
            });

            // ================= RÉSEAU =================
            list.Add(new Tweak
            {
                Id = "nagle", Category = Cat.Reseau,
                Preuve = NiveauPreuve.NonMesure,
                Name = "Désactiver l'algorithme de Nagle (TcpAckFrequency / TCPNoDelay)",
                Desc = "Envoi TCP immédiat sans regroupement de paquets : utile pour les jeux en ligne TCP. Sans effet sur les jeux en UDP. Sur Windows 11 26H2, seule TcpAckFrequency est lue : les accusés de réception partent tout de suite, mais le regroupement des envois (Nagle) reste décidé par chaque jeu.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces" },
                Apply = () => Sys.SetNagle(true),
                Revert = () => Sys.SetNagle(false),
                Check = () => Sys.NagleActive()
            });

            list.Add(new Tweak
            {
                Id = "rsc_off", Category = Cat.Reseau, Esport = true,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Désactiver la coalescence de segments réseau (RSC)",
                Desc = "Les paquets reçus sont traités immédiatement au lieu d'être regroupés : moins d'attente pour les jeux en TCP, un peu plus de travail pour le processeur. Les jeux en UDP ne sont pas concernés.",
                Apply = () => Sys.RunThrow(Sys.Sys32("netsh.exe"), "interface tcp set global rsc=disabled", "Désactivation du RSC"),
                Revert = () => Sys.RunThrow(Sys.Sys32("netsh.exe"), "interface tcp set global rsc=enabled", "Réactivation du RSC"),
                Check = () => Sys.RscDisabled()
            });

            list.Add(new Tweak
            {
                Id = "nic_power_off", Category = Cat.Reseau, Esport = true, Reboot = true,
                Name = "Empêcher Windows d'éteindre la carte réseau (économie d'énergie NIC)",
                Desc = "Coupe la mise en veille de l'adaptateur réseau : évite micro-coupures et pics de ping après une période calme.",
                Apply = () => Sys.SetNicPowerSaving(true),
                Revert = () => Sys.SetNicPowerSaving(false),
                Check = () => Sys.NicPowerDisabled()
            });

            list.Add(new Tweak
            {
                // HORS PRÉRÉGLAGES, ET C'EST VOULU. Sur un écran à fréquence variable, plafonner
                // sous la fréquence maximale RÉDUIT la latence. Sur un écran SANS fréquence
                // variable et sans V-Sync, le même plafond l'AUGMENTE par rapport à un rendu
                // débridé. Le bon choix dépend donc du moniteur, et ONYX ne sait pas lire de façon
                // fiable si la synchronisation adaptative est active. Mettre ce réglage dans un lot
                // automatique reviendrait à parier sur l'écran de l'utilisateur, et à faire perdre
                // des images à la moitié d'entre eux. Il reste offert, expliqué, et choisi.
                Id = "frame_cap", Category = Cat.Gpu,
                Risque = Risque.AnnulationNonGarantie,
                Preuve = NiveauPreuve.Mesure,
                Name = "Plafonner les images juste sous la fréquence de l'écran",
                Desc = "La réponse SANS INJECTION au problème que résout le « Scanline Sync » de RTSS. Sur un écran à fréquence variable (G-Sync / FreeSync), la recette de référence est de garder la synchronisation adaptative ACTIVE et de plafonner les images juste en dessous de la fréquence maximale : le plafond empêche le jeu d'atteindre le haut de la plage, là où l'écran retombe en V-Sync classique et où la latence saute d'un coup. Image sans déchirure, et sans l'attente de la V-Sync. Le plafond est calculé pour TON écran (fréquence moins Hz²/3600 — la règle qui redonne 138 à 144 Hz et 224 à 240 Hz) et posé par le pilote lui-même, sans rien injecter dans le jeu. À SAVOIR : sur un écran SANS fréquence variable, le plafond régularise les images mais ne supprime pas la déchirure. « Rétablir » rend la main au pilote.",
                Apply  = () => FrameCap.Applique(FrameCap.Recommande(FrameCap.FrequenceEcran()), null),
                Revert = () => FrameCap.Applique(0, null),
                Check  = () => FrameCap.Pose() > 0
            });

            list.Add(new Tweak
            {
                Id = "nic_latency", Category = Cat.Reseau, Recommended = true, Esport = true, Reboot = true,
                Name = "Réglages de latence de la carte réseau (modération d'interruptions, regroupements…)",
                Desc = "Coupe les mécanismes par lesquels la carte réseau ÉCONOMISE DU PROCESSEUR EN AJOUTANT DU DÉLAI : modération d'interruptions, contrôle de flux, Ethernet écoénergétique, regroupement de segments reçus (RSC), regroupement de paquets, veille sélective. C'est le même marché à chaque fois — moins de travail pour le processeur, un peu plus d'attente pour les paquets — et pour du temps réel, le mauvais côté du marché. Ne touche QUE ce que ta carte expose réellement, et uniquement des réglages NORMALISÉS par Microsoft : les options propriétaires des cartes Wi-Fi (itinérance, MIMO, largeur de canal) portent des encodages différents selon le fabricant et restent à ta main. Les valeurs d'origine sont sauvegardées ; « Rétablir » les remet exactement. Effet au redémarrage de la carte.",
                Apply  = () => NicLatency.Applique(true, null),
                Revert = () => NicLatency.Applique(false, null),
                Check  = () => NicLatency.Etat()
            });

            list.Add(new Tweak
            {
                Id = "qos_dscp_jeux", Category = Cat.Reseau, Recommended = true, Esport = true,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Marquer les paquets de tes jeux comme prioritaires (DSCP 46)",
                Desc = "Pose la marque « urgent » (Expedited Forwarding) sur les paquets sortants de tes jeux INSTALLÉS — pas sur tous les programmes. C'est la différence qui compte : la recette qui circule vise « *.exe », donc navigateur et téléchargements compris, et une priorité que tout le monde a n'est plus une priorité. ONYX écrit aussi le réglage documenté par Microsoft sans lequel Windows ignore purement et simplement ces politiques hors réseau d'entreprise — l'oubli qui rend la manœuvre inerte chez soi. HONNÊTETÉ : la marque est une demande, pas un ordre. Beaucoup de box l'ignorent et les opérateurs la réécrivent souvent en sortie. Le gain est réel sur un routeur qui en tient compte, nul ailleurs, jamais négatif — et ça ne remplace pas un routeur qui gère sa file d'attente (SQM). Effet au redémarrage. « Rétablir » retire les politiques d'ONYX, et elles seules.",
                Reboot = true,
                BackupKeys = new[] { @"HKLM\" + QosGaming.Racine },
                Apply  = () => QosGaming.Appliquer(QosGaming.ExesDesJeuxDetectes(), null),
                Revert = () => QosGaming.Retirer(null),
                Check  = () => QosGaming.Existantes().Count > 0
            });

            list.Add(new Tweak
            {
                Id = "qos_reserve_off", Category = Cat.Reseau,
                Name = "Lever le plafond QoS (NonBestEffortLimit) — sans effet dans presque tous les cas",
                Desc = "MISE AU POINT : « Windows réserve 20 % de ta bande passante » est un des plus vieux mythes du réglage Windows, et cette description le répétait. Microsoft l'a démenti explicitement : la réserve ne s'applique QU'AUX applications qui demandent de la bande passante via l'API QoS, et même là, elle reste disponible pour les autres tant qu'elle n'est pas utilisée. Aucun jeu ne passe par cette API. Ce réglage lève quand même le plafond, pour les rares logiciels concernés (visioconférence d'entreprise, streaming professionnel) — mais n'attends AUCUN gain en jeu, et méfie-toi de tout guide qui te le vend comme tel. Il est pour cette raison sorti du préréglage eSport. « Rétablir » supprime la valeur.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\Microsoft\Windows\Psched" },
                Apply  = () => Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Windows\Psched", "NonBestEffortLimit", 0, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Windows\Psched", "NonBestEffortLimit"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Windows\Psched", "NonBestEffortLimit"), 0)
            });

            list.Add(new Tweak
            {
                Id = "ephemeral_ports", Category = Cat.Reseau,
                Name = "Plus de ports réseau + réutilisation plus rapide (jeux en ligne)",
                Desc = "Augmente le nombre de ports sortants (MaxUserPort=65534) et réduit le délai avant réutilisation (TcpTimedWaitDelay=30 s). Utile quand beaucoup de connexions s'ouvrent.",
                Reboot = true,
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters" },
                Apply = () =>
                {
                    Sys.SetMachine(@"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters", "MaxUserPort", 65534, RegistryValueKind.DWord);
                    Sys.SetMachine(@"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters", "TcpTimedWaitDelay", 30, RegistryValueKind.DWord);
                },
                Revert = () =>
                {
                    Sys.DelMachine(@"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters", "MaxUserPort");
                    Sys.DelMachine(@"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters", "TcpTimedWaitDelay");
                },
                Check = () => Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters", "MaxUserPort"), 65534)
            });

            list.Add(new Tweak
            {
                Id = "dns_negative_cache_off", Category = Cat.Reseau, Esport = true, Reboot = true,
                Name = "Ne pas mémoriser les échecs DNS (réessai immédiat)",
                Desc = "Windows garde en cache les résolutions DNS échouées pendant 5 s. Ce réglage les oublie aussitôt (MaxNegativeCacheTtl=0) : une résolution qui a raté un instant est retentée tout de suite au lieu d'échouer 5 s. « Rétablir » remet le comportement par défaut.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Services\Dnscache\Parameters" },
                Apply = () =>
                {
                    Sys.SetMachine(@"SYSTEM\CurrentControlSet\Services\Dnscache\Parameters", "MaxNegativeCacheTtl", 0, RegistryValueKind.DWord);
                    Sys.SetMachine(@"SYSTEM\CurrentControlSet\Services\Dnscache\Parameters", "NegativeCacheTime", 0, RegistryValueKind.DWord);
                },
                Revert = () =>
                {
                    Sys.DelMachine(@"SYSTEM\CurrentControlSet\Services\Dnscache\Parameters", "MaxNegativeCacheTtl");
                    Sys.DelMachine(@"SYSTEM\CurrentControlSet\Services\Dnscache\Parameters", "NegativeCacheTime");
                },
                Check = () => Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Services\Dnscache\Parameters", "MaxNegativeCacheTtl"), 0)
            });

            list.Add(new Tweak
            {
                Id = "ipv6_tunnels_off", Category = Cat.Reseau, Reboot = true,
                Risque = Risque.Fonction,
                Name = "Désactiver les tunnels IPv6 (Teredo / 6to4 / ISATAP)",
                Desc = "Coupe les tunnels IPv6 (Teredo, 6to4, ISATAP) et garde l'IPv6 natif et l'IPv4 (DisabledComponents=0x01). Aucun gain de latence démontré. Contrepartie : le multijoueur et le chat vocal de certains jeux Xbox passent par Teredo et ne marchent plus sans lui. Microsoft déconseille de désactiver des composants d'IPv6. « Rétablir » réactive les tunnels.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Services\Tcpip6\Parameters" },
                Apply  = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Services\Tcpip6\Parameters", "DisabledComponents", 1, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SYSTEM\CurrentControlSet\Services\Tcpip6\Parameters", "DisabledComponents"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Services\Tcpip6\Parameters", "DisabledComponents"), 1)
            });

            list.Add(new Tweak
            {
                Id = "smb_throttle_off", Category = Cat.Reseau, Reboot = true,
                Name = "SMB : débit maximal sur le réseau local (NAS / partages)",
                Desc = "Désactive le bridage de bande passante SMB (DisableBandwidthThrottling=1) pour de meilleurs débits vers un NAS ou un partage Windows sur le LAN. Sans effet si tu ne fais pas de transfert de fichiers réseau. « Rétablir » remet le comportement par défaut.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Services\LanmanWorkstation\Parameters" },
                Apply  = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Services\LanmanWorkstation\Parameters", "DisableBandwidthThrottling", 1, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SYSTEM\CurrentControlSet\Services\LanmanWorkstation\Parameters", "DisableBandwidthThrottling"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Services\LanmanWorkstation\Parameters", "DisableBandwidthThrottling"), 1)
            });

            list.Add(new Tweak
            {
                Id = "hung_timeout", Category = Cat.Rapidite,
                Risque = Risque.Fonction,
                Name = "Fermer plus vite les applications qui ne répondent pas",
                Desc = "Réduit les délais avant que Windows considère une appli figée (HungAppTimeout, WaitToKillAppTimeout). Récupération plus rapide en cas de blocage. Windows 11 26H2 ne lit pas WaitToKillAppTimeout : seul HungAppTimeout y agit.",
                BackupKeys = new[] { @"HKCU\Control Panel\Desktop" },
                Apply = () =>
                {
                    Sys.SetUser(@"Control Panel\Desktop", "HungAppTimeout", "1000", RegistryValueKind.String);
                    Sys.SetUser(@"Control Panel\Desktop", "WaitToKillAppTimeout", "2000", RegistryValueKind.String);
                },
                Revert = () =>
                {
                    Sys.SetUser(@"Control Panel\Desktop", "HungAppTimeout", "5000", RegistryValueKind.String);
                    Sys.SetUser(@"Control Panel\Desktop", "WaitToKillAppTimeout", "20000", RegistryValueKind.String);
                },
                Check = () => Sys.StrEquals(Sys.GetUser(@"Control Panel\Desktop", "HungAppTimeout"), "1000")
            });

            list.Add(new Tweak
            {
                Id = "explorer_separate", Category = Cat.Rapidite,
                Name = "Explorateur : fenêtres de dossiers dans des processus séparés",
                Desc = "Une fenêtre de l'Explorateur qui plante n'entraîne plus les autres. Interface plus stable, coût mémoire léger.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced" },
                Apply  = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "SeparateProcess", 1, RegistryValueKind.DWord),
                Revert = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "SeparateProcess", 0, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "SeparateProcess"), 1)
            });

            list.Add(new Tweak
            {
                Id = "storage_sense_off", Category = Cat.Stockage,
                Name = "Désactiver l'Assistant Stockage (Storage Sense)",
                Desc = "Empêche le nettoyage automatique en arrière-plan. Sans effet sur l'espace disque tant que tu ne nettoies pas toi-même.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\Microsoft\Windows\StorageSense" },
                Apply  = () => Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Windows\StorageSense", "AllowStorageSenseGlobal", 0, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Windows\StorageSense", "AllowStorageSenseGlobal"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Windows\StorageSense", "AllowStorageSenseGlobal"), 0)
            });

            // Stockage réservé : Windows met de côté ~7 Go en permanence pour ses mises à jour. Sur
            // un SSD de 256 Go c'est énorme. Le désactiver est OFFICIEL (DISM) et réversible ; les
            // mises à jour continuent, elles utilisent simplement l'espace libre du disque.
            list.Add(new Tweak
            {
                Id = "reserved_storage_off", Category = Cat.Stockage,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Libérer le stockage réservé de Windows (~7 Go)",
                Desc = "Windows garde en permanence plusieurs Go rien que pour ses mises à jour. Commande OFFICIELLE (DISM), réversible. Le gain apparaît après un redémarrage.",
                Reboot = true,
                Apply  = () => Sys.RunThrow(Sys.Sys32("Dism.exe"), "/Online /Set-ReservedStorageState /State:Disabled", "Désactivation du stockage réservé"),
                Revert = () =>
                {
                    Sys.RunThrow(Sys.Sys32("Dism.exe"), "/Online /Set-ReservedStorageState /State:Enabled", "Réactivation du stockage réservé");
                    // Ancienne variante de ce réglage (même Id, retirée) : ShippedWithReserves = 0.
                    // Remise à 1 pour que « Rétablir » couvre aussi ceux qui l'avaient appliquée.
                    if (Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Microsoft\Windows\CurrentVersion\ReserveManager", "ShippedWithReserves"), 0))
                        Sys.SetMachine(@"SOFTWARE\Microsoft\Windows\CurrentVersion\ReserveManager", "ShippedWithReserves", 1, RegistryValueKind.DWord);
                },
                // PassedPolicy passe à 0 quand la réservation est levée ; valeur absente = on ne sait pas.
                Check  = () =>
                {
                    object v = Sys.GetMachine(@"SOFTWARE\Microsoft\Windows\CurrentVersion\ReserveManager", "PassedPolicy");
                    if (v == null) return (bool?)null;
                    try { return Convert.ToInt32(v) == 0; } catch { return (bool?)null; }
                }
            });

            // Vidage mémoire : par défaut Windows peut écrire un dump « automatique » de la taille de
            // la RAM à chaque écran bleu. Le minidump suffit largement — c'est d'ailleurs ce que lit
            // l'analyseur de plantages de ONYX.
            list.Add(new Tweak
            {
                Id = "crashdump_small", Category = Cat.Stockage,
                Name = "Limiter les vidages mémoire aux minidumps",
                Desc = "À chaque écran bleu, Windows peut écrire un fichier de la taille de ta RAM (16, 32 Go…). Le minidump fait quelques Mo et garde tout ce qu'il faut pour diagnostiquer.",
                Reboot = true,
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Control\CrashControl" },
                Apply  = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control\CrashControl", "CrashDumpEnabled", 3, RegistryValueKind.DWord),
                Revert = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control\CrashControl", "CrashDumpEnabled", 7, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Control\CrashControl", "CrashDumpEnabled"), 3)
            });

            list.Add(new Tweak
            {
                Id = "wu_reboot_off", Category = Cat.Systeme,
                Risque = Risque.Securite,
                Name = "Empêcher le redémarrage auto de Windows Update en session",
                Desc = "Windows ne redémarre plus tout seul pour les mises à jour tant qu'un utilisateur est connecté (fini le reboot en pleine partie).",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU" },
                Apply  = () => Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "NoAutoRebootWithLoggedOnUsers", 1, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "NoAutoRebootWithLoggedOnUsers"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "NoAutoRebootWithLoggedOnUsers"), 1)
            });

            list.Add(new Tweak
            {
                Id = "ceip_off", Category = Cat.Privacy, Esport = true,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Désactiver le programme d'amélioration (CEIP) et ses tâches",
                Desc = "Coupe la collecte « expérience utilisateur » et ses tâches planifiées en arrière-plan.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Microsoft\SQMClient\Windows" },
                Apply = () =>
                {
                    Sys.SetMachine(@"SOFTWARE\Microsoft\SQMClient\Windows", "CEIPEnable", 0, RegistryValueKind.DWord);
                    Sys.SetScheduledTask(@"\Microsoft\Windows\Customer Experience Improvement Program\Consolidator", false);
                    Sys.SetScheduledTask(@"\Microsoft\Windows\Customer Experience Improvement Program\UsbCeip", false);
                    Sys.SetScheduledTask(@"\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser", false);
                },
                Revert = () =>
                {
                    Sys.SetMachine(@"SOFTWARE\Microsoft\SQMClient\Windows", "CEIPEnable", 1, RegistryValueKind.DWord);
                    Sys.SetScheduledTask(@"\Microsoft\Windows\Customer Experience Improvement Program\Consolidator", true);
                    Sys.SetScheduledTask(@"\Microsoft\Windows\Customer Experience Improvement Program\UsbCeip", true);
                    Sys.SetScheduledTask(@"\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser", true);
                },
                Check = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Microsoft\SQMClient\Windows", "CEIPEnable"), 0)
            });

            list.Add(new Tweak
            {
                Id = "app_tracking_off", Category = Cat.Privacy, Esport = true,
                Risque = Risque.Fonction,
                Name = "Ne plus suivre les applications lancées",
                Desc = "Windows n'enregistre plus quelles applis tu ouvres pour « personnaliser » Démarrer. Menu Démarrer plus léger.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced" },
                Apply  = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_TrackProgs", 0, RegistryValueKind.DWord),
                Revert = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_TrackProgs", 1, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_TrackProgs"), 0)
            });

            list.Add(new Tweak
            {
                Id = "taskbar_anim_off", Category = Cat.Rapidite,
                Name = "Désactiver les animations de la barre des tâches et des fenêtres",
                Desc = "Interface plus sèche et plus rapide (ouverture/minimisation instantanées). Purement visuel.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced" },
                Apply  = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAnimations", 0, RegistryValueKind.DWord),
                Revert = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAnimations", 1, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAnimations"), 0)
            });

            list.Add(new Tweak
            {
                Id = "search_highlights_off", Category = Cat.Privacy,
                Name = "Désactiver les « contenus dynamiques » de la recherche",
                Desc = "Supprime les images/suggestions animées dans la zone de recherche : moins de réseau et de fond.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\SearchSettings" },
                Apply  = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsDynamicSearchBoxEnabled", 0, RegistryValueKind.DWord),
                Revert = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsDynamicSearchBoxEnabled", 1, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsDynamicSearchBoxEnabled"), 0)
            });

            list.Add(new Tweak
            {
                Id = "mouse_hover_taskbar", Category = Cat.Rapidite,
                Name = "Aperçus de la barre des tâches instantanés",
                Desc = "Réduit le délai avant l'affichage des vignettes/aperçus au survol de la barre des tâches (ExtendedUIHoverTime).",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced" },
                Apply  = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ExtendedUIHoverTime", 100, RegistryValueKind.DWord),
                Revert = () => Sys.DelUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ExtendedUIHoverTime"),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ExtendedUIHoverTime"), 100)
            });

            list.Add(new Tweak
            {
                Id = "foreground_lock", Category = Cat.Systeme, Reboot = true,
                Name = "Laisser une application prendre le premier plan sans délai (ForegroundLockTimeout = 0)",
                Desc = "Déconseillé en jeu : ce délai est la protection de Windows contre les fenêtres qui s'imposent. À 0, une application peut passer devant ton jeu en pleine partie et lui prendre le clavier et la souris. "
                     + "Ne réduit pas l'input lag. « Rétablir » remet la protection.",
                BackupKeys = new[] { @"HKCU\Control Panel\Desktop" },
                Apply  = () => Sys.SetUser(@"Control Panel\Desktop", "ForegroundLockTimeout", 0, RegistryValueKind.DWord),
                Revert = () => Sys.SetUser(@"Control Panel\Desktop", "ForegroundLockTimeout", 200000, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Control Panel\Desktop", "ForegroundLockTimeout"), 0)
            });

            list.Add(new Tweak
            {
                Id = "long_paths", Category = Cat.Systeme, Reboot = true,
                Name = "Activer les chemins de fichiers longs (Win32 > 260 caractères)",
                Desc = "Autorise les chemins longs pour les jeux/outils qui installent dans des arborescences profondes. Sans effet négatif.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Control\FileSystem" },
                Apply  = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control\FileSystem", "LongPathsEnabled", 1, RegistryValueKind.DWord),
                Revert = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control\FileSystem", "LongPathsEnabled", 0, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Control\FileSystem", "LongPathsEnabled"), 1)
            });

            list.Add(new Tweak
            {
                Id = "tailored_experiences_off", Category = Cat.Privacy, Recommended = true, Esport = true,
                Name = "Désactiver les « expériences personnalisées » (pubs ciblées)",
                Desc = "Windows n'utilise plus tes données de diagnostic pour afficher des conseils/pubs personnalisés.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\Privacy" },
                Apply  = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0, RegistryValueKind.DWord),
                Revert = () => Sys.DelUser(@"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled"),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled"), 0)
            });

            list.Add(new Tweak
            {
                Id = "suggested_content_off", Category = Cat.Privacy,
                Name = "Désactiver les suggestions dans les Paramètres",
                Desc = "Supprime les « contenus suggérés » (bannières/astuces) affichés dans l'application Paramètres.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager" },
                Apply = () =>
                {
                    string cdm = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
                    Sys.SetUser(cdm, "SubscribedContent-338393Enabled", 0, RegistryValueKind.DWord);
                    Sys.SetUser(cdm, "SubscribedContent-353694Enabled", 0, RegistryValueKind.DWord);
                    Sys.SetUser(cdm, "SubscribedContent-353696Enabled", 0, RegistryValueKind.DWord);
                },
                Revert = () =>
                {
                    string cdm = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
                    Sys.DelUser(cdm, "SubscribedContent-338393Enabled");
                    Sys.DelUser(cdm, "SubscribedContent-353694Enabled");
                    Sys.DelUser(cdm, "SubscribedContent-353696Enabled");
                },
                Check = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338393Enabled"), 0)
            });

            list.Add(new Tweak
            {
                Id = "lockscreen_tips_off", Category = Cat.Privacy,
                Name = "Désactiver les astuces/pubs de l'écran de verrouillage",
                Desc = "Plus de « faits amusants », astuces ou promotions sur l'écran de verrouillage.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager" },
                Apply = () =>
                {
                    string cdm = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
                    Sys.SetUser(cdm, "RotatingLockScreenOverlayEnabled", 0, RegistryValueKind.DWord);
                    Sys.SetUser(cdm, "SubscribedContent-338387Enabled", 0, RegistryValueKind.DWord);
                },
                Revert = () =>
                {
                    string cdm = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
                    Sys.DelUser(cdm, "RotatingLockScreenOverlayEnabled");
                    Sys.DelUser(cdm, "SubscribedContent-338387Enabled");
                },
                Check = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338387Enabled"), 0)
            });

            list.Add(new Tweak
            {
                Id = "wu_driver_exclude", Category = Cat.Systeme, Esport = true,
                Risque = Risque.Securite,
                Name = "Empêcher Windows Update de remplacer tes pilotes",
                Desc = "Windows Update n'installe plus de pilotes (GPU, etc.) par-dessus les tiens : fini les régressions de pilote NVIDIA/AMD après une mise à jour.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate" },
                Apply  = () => Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "ExcludeWUDriversInQualityUpdate", 1, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "ExcludeWUDriversInQualityUpdate"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "ExcludeWUDriversInQualityUpdate"), 1)
            });

            // ================= SON & AUDIO =================
            list.Add(new Tweak
            {
                Id = "audio_ducking_off", Category = Cat.Audio, Esport = true,
                Name = "Ne plus baisser le son des jeux pendant une « communication »",
                Desc = "Windows n'atténue plus automatiquement le volume des autres applis quand il détecte un appel/vocal (Discord, etc.).",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Multimedia\Audio" },
                Apply  = () => Sys.SetUser(@"Software\Microsoft\Multimedia\Audio", "UserDuckingPreference", 3, RegistryValueKind.DWord),
                Revert = () => Sys.DelUser(@"Software\Microsoft\Multimedia\Audio", "UserDuckingPreference"),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Multimedia\Audio", "UserDuckingPreference"), 3)
            });

            list.Add(new Tweak
            {
                Id = "audio_mmcss_high", Category = Cat.Audio, Esport = true, Reboot = true,
                Name = "Priorité MMCSS de la tâche « Audio » → Haute (moins de coupures)",
                Desc = "Le planificateur multimédia (MMCSS) traite le flux audio en priorité Haute et E/S Haute au lieu de Moyenne. Réduit les micro-coupures / crépitements audio quand le CPU est chargé (jeu + Discord + stream). Réversible (valeurs Windows par défaut restaurées).",
                BackupKeys = new[] { @"HKLM\" + AudioKey },
                Apply = () =>
                {
                    Sys.SetMachine(AudioKey, "Scheduling Category", "High", RegistryValueKind.String);
                    Sys.SetMachine(AudioKey, "SFIO Priority", "High", RegistryValueKind.String);
                },
                Revert = () =>
                {
                    Sys.SetMachine(AudioKey, "Scheduling Category", "Medium", RegistryValueKind.String);
                    Sys.SetMachine(AudioKey, "SFIO Priority", "Normal", RegistryValueKind.String);
                },
                Check = () => Sys.StrEquals(Sys.GetMachine(AudioKey, "Scheduling Category"), "High")
            });

            list.Add(new Tweak
            {
                Id = "audio_startup_sound_off", Category = Cat.Audio,
                Name = "Désactiver le son de démarrage de Windows",
                Desc = "Coupe le jingle joué à l'ouverture de session. Purement cosmétique, sans effet sur le reste du son.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Authentication\LogonUI\BootAnimation" },
                Apply  = () => Sys.SetMachine(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Authentication\LogonUI\BootAnimation", "DisableStartupSound", 1, RegistryValueKind.DWord),
                Revert = () => Sys.SetMachine(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Authentication\LogonUI\BootAnimation", "DisableStartupSound", 0, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Authentication\LogonUI\BootAnimation", "DisableStartupSound"), 1)
            });

            list.Add(new Tweak
            {
                Id = "audio_bt_absolute_volume_off", Category = Cat.Audio, Reboot = true,
                Risque = Risque.Fonction,
                Name = "Bluetooth : désactiver le « volume absolu » (contrôle fin du casque)",
                Desc = "Sépare le volume Windows de celui du casque Bluetooth. Utile si ton casque BT saute directement de trop bas à trop fort, ou si le réglage est trop grossier. Sans effet si tu n'utilises pas d'audio Bluetooth.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Control\Bluetooth\Audio\AVRCP\CT" },
                Apply  = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control\Bluetooth\Audio\AVRCP\CT", "DisableAbsoluteVolume", 1, RegistryValueKind.DWord),
                Revert = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control\Bluetooth\Audio\AVRCP\CT", "DisableAbsoluteVolume", 0, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Control\Bluetooth\Audio\AVRCP\CT", "DisableAbsoluteVolume"), 1)
            });

            list.Add(new Tweak
            {
                Id = "consumer_features_off", Category = Cat.Privacy, Recommended = true, Esport = true,
                Name = "Bloquer l'installation automatique d'applications promues",
                Desc = "Windows n'installe plus tout seul de jeux/applis sponsorisés (Candy Crush & co.).",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\Microsoft\Windows\CloudContent" },
                Apply  = () => Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableWindowsConsumerFeatures", 1, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableWindowsConsumerFeatures"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableWindowsConsumerFeatures"), 1)
            });

            list.Add(new Tweak
            {
                Id = "explorer_ads_off", Category = Cat.Privacy,
                Name = "Supprimer les pubs OneDrive/Office dans l'Explorateur",
                Desc = "Plus de « notifications du fournisseur de synchronisation » (promotions OneDrive/Office 365) dans les fenêtres de fichiers.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced" },
                Apply  = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowSyncProviderNotifications", 0, RegistryValueKind.DWord),
                Revert = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowSyncProviderNotifications", 1, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowSyncProviderNotifications"), 0)
            });

            list.Add(new Tweak
            {
                Id = "quick_access_off", Category = Cat.Rapidite,
                Risque = Risque.Fonction,
                Name = "Explorateur : ne plus lister les fichiers récents/fréquents",
                Desc = "Accès rapide plus léger et plus privé : Windows n'affiche/n'enregistre plus les fichiers et dossiers récemment ouverts.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer" },
                Apply = () =>
                {
                    Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer", "ShowRecent", 0, RegistryValueKind.DWord);
                    Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer", "ShowFrequent", 0, RegistryValueKind.DWord);
                },
                Revert = () =>
                {
                    Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer", "ShowRecent", 1, RegistryValueKind.DWord);
                    Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer", "ShowFrequent", 1, RegistryValueKind.DWord);
                },
                Check = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer", "ShowRecent"), 0)
            });

            list.Add(new Tweak
            {
                Id = "auto_maintenance_off", Category = Cat.Systeme,
                Risque = Risque.Fonction,
                Name = "Désactiver la maintenance automatique de Windows",
                Desc = "Windows ne lance plus ses tâches de maintenance (défrag, analyses…) en arrière-plan de façon imprévisible. À relancer manuellement au besoin.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Schedule\Maintenance" },
                Apply  = () => Sys.SetMachine(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Schedule\Maintenance", "MaintenanceDisabled", 1, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Schedule\Maintenance", "MaintenanceDisabled"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Schedule\Maintenance", "MaintenanceDisabled"), 1)
            });

            list.Add(new Tweak
            {
                Id = "fth_off", Category = Cat.Systeme,
                Name = "Désactiver le tas tolérant aux pannes (Fault Tolerant Heap)",
                Desc = "Supprime une couche de compatibilité qui peut ralentir certaines applications qui ont planté par le passé. « Rétablir » le réactive.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Microsoft\FTH" },
                Apply  = () => Sys.SetMachine(@"SOFTWARE\Microsoft\FTH", "Enabled", 0, RegistryValueKind.DWord),
                Revert = () => Sys.SetMachine(@"SOFTWARE\Microsoft\FTH", "Enabled", 1, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Microsoft\FTH", "Enabled"), 0)
            });

            list.Add(new Tweak
            {
                Id = "aero_shake_off", Category = Cat.Rapidite,
                Name = "Désactiver « Aero Shake » (secouer pour réduire les fenêtres)",
                Desc = "Empêche la réduction accidentelle de toutes les fenêtres quand tu bouges vite une fenêtre.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced" },
                Apply  = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "DisallowShaking", 1, RegistryValueKind.DWord),
                Revert = () => Sys.DelUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "DisallowShaking"),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "DisallowShaking"), 1)
            });

            // ===================================================================
            //  BLOC AVANCÉ (« zéro limite ») — tout réversible, sauvegardé
            // ===================================================================
            const string SubProc = "54533251-82be-4824-96c1-47b60b740d00";
            const string MemMgmt  = @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management";

            // ---- Alimentation & CPU (avancé) ----
            list.Add(new Tweak
            {
                Id = "proc_min_100", Category = Cat.Alim, Recommended = true, Esport = true,
                Risque = Risque.AnnulationNonGarantie,
                Name = "État minimal du processeur à 100 % (pas de sous-cadençage)",
                Desc = "Le CPU reste à pleine fréquence sur secteur au lieu de descendre puis remonter, sans changer de plan d'alimentation. Gain non démontré : à mesurer chez toi. Coût : chaleur, consommation et ventilation en hausse au repos. Sur batterie, la valeur reste à 5 %. « Rétablir » remet 5 %.",
                Apply  = () => Sys.SetPowerValue(SubProc, "893dee8e-2bef-41e0-89c6-b55d0929964c", 100, 5),
                Revert = () => Sys.SetPowerValue(SubProc, "893dee8e-2bef-41e0-89c6-b55d0929964c", 5, 5),
                Check  = () => Sys.PowerAcEquals(SubProc, "893dee8e-2bef-41e0-89c6-b55d0929964c", 100)
            });

            list.Add(new Tweak
            {
                Id = "cpu_idle_disable", Category = Cat.Alim,
                Risque = Risque.AnnulationNonGarantie, Preuve = NiveauPreuve.NonMesure,
                Name = "Désactiver les états de repos du CPU (C-States) — EXPÉRIMENTAL",
                Desc = "Le CPU ne s'endort jamais. Gain de latence non démontré : sur le PC de test (Ryzen 9 9950X3D, au bureau, un seul essai), la durée des interruptions n'a pas baissé, le processeur est passé de 49 W à 171 W et un cœur seul a calculé 9 % moins vite. À réserver à un essai mesuré, sur un desktop bien refroidi. « Rétablir » réactive le repos. JAMAIS coché automatiquement (ni Auto, ni ⚡ TOUT OPTIMISER, ni packs) : à activer soi-même.",
                Apply  = () => Sys.SetPowerValue(SubProc, "5d76a2ca-e8c0-402f-a133-2158492d58ad", 1, 1),
                Revert = () => Sys.SetPowerValue(SubProc, "5d76a2ca-e8c0-402f-a133-2158492d58ad", 0, 0),
                Check  = () => Sys.PowerAcEquals(SubProc, "5d76a2ca-e8c0-402f-a133-2158492d58ad", 1)
            });

            // Boost CPU (les vrais leviers Windows — le multiplicateur reste au BIOS)
            const string PerfBoostMode = "be337238-0d82-4146-a960-4f3749d470c7";
            const string CpMinCores = "0cc5b647-c1df-4637-891a-dec35c318583";

            list.Add(new Tweak
            {
                Id = "cpu_boost_aggressive", Category = Cat.Alim,
                Risque = Risque.AnnulationNonGarantie, Preuve = NiveauPreuve.NonMesure,
                Name = "Turbo boost CPU en mode Agressif (montée immédiate en fréquence)",
                Desc = "Windows demande d'emblée le boost maximal du CPU dès qu'une charge arrive, au lieu d'une montée progressive économe. Gain non démontré : sur le PC de test (Ryzen 9 9950X3D, au bureau, un seul essai), repasser d'Agressif à Efficace n'a pas changé la fréquence au repos (96-97 % du maximum). Dans aucun preset : à activer soi-même. « Rétablir » remet le mode efficace de Windows.",
                Apply  = () => Sys.SetPowerValue(SubProc, PerfBoostMode, 2, 2),
                Revert = () => Sys.SetPowerValue(SubProc, PerfBoostMode, 3, 3),
                Check  = () => Sys.PowerAcEquals(SubProc, PerfBoostMode, 2)
            });

            list.Add(new Tweak
            {
                Id = "cpu_unpark_cores", Category = Cat.Alim, Esport = true,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Déparquer tous les cœurs CPU (core parking off)",
                Desc = "Tous les cœurs restent actifs au lieu d'être « garés » puis réveillés à la demande : supprime la latence de réveil des cœurs sous charge irrégulière (typique des jeux). « Rétablir » remet la valeur d'origine de Windows, qui dépend du plan et du processeur (déjà 100 % sur certains : le réglage n'y change alors rien).",
                Apply  = () => Sys.SetPowerValue(SubProc, CpMinCores, 100, 100),
                Revert = () => Sys.RestorePowerDefault(SubProc, CpMinCores, 10, 10),
                Check  = () => Sys.PowerAcEquals(SubProc, CpMinCores, 100)
            });

            // ---- GPU & jeux (avancé) ----
            list.Add(new Tweak
            {
                Id = "gpu_msi", Category = Cat.Gpu, Esport = true, Reboot = true,
                Preuve = NiveauPreuve.DependDuPc,
                Name = "Activer le MSI mode sur le GPU (interruptions par message)",
                Desc = "Le GPU utilise des interruptions modernes (MSI) au lieu des IRQ à ligne : réduit la latence et le stutter d'interruption. Standard sur GPU récents : déjà en MSI, ONYX n'écrit rien. « Rétablir » remet la valeur notée avant l'application ; il ne supprime jamais une valeur qu'ONYX n'a pas notée (celle du pilote).",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Enum\PCI" },
                Apply  = () => Sys.SetGpuMsi(null),
                // Sans entrée au journal, l'origine est inconnue : supprimer MSISupported ferait repasser
                // un GPU que le pilote avait mis en MSI en IRQ à ligne (DPC p99 8,5 → 116 µs, RigPolice).
                Revert = () => { },
                Check  = () => Sys.GpuMsiActive()
            });

            // ---- Système & planificateur (avancé / sécurité) ----
            list.Add(new Tweak
            {
                Id = "spectre_off", Category = Cat.Systeme, Reboot = true,
                Risque = Risque.Securite,
                Name = "Désactiver les mitigations Spectre/Meltdown — EXPÉRIMENTAL / SÉCURITÉ",
                Desc = "Gros gain CPU sur les processeurs anciens (ex : 9900K), MAIS réduit la protection contre les failles Spectre/Meltdown. À n'activer qu'en connaissance de cause. Entièrement réversible.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management" },
                Apply = () =>
                {
                    Sys.SetMachine(MemMgmt, "FeatureSettingsOverride", 1, RegistryValueKind.DWord);
                    Sys.SetMachine(MemMgmt, "FeatureSettingsOverrideMask", 3, RegistryValueKind.DWord);
                },
                Revert = () =>
                {
                    Sys.DelMachine(MemMgmt, "FeatureSettingsOverride");
                    Sys.DelMachine(MemMgmt, "FeatureSettingsOverrideMask");
                },
                Check = () => Sys.IntEquals(Sys.GetMachine(MemMgmt, "FeatureSettingsOverride"), 1)
            });

            list.Add(new Tweak
            {
                Id = "vbs_off", Category = Cat.Systeme, Reboot = true,
                Risque = Risque.Securite,
                Name = "Désactiver VBS / Intégrité de la mémoire (HVCI) — SÉCURITÉ",
                Desc = "La sécurité basée sur la virtualisation coûte des performances en jeu (elle génère des DPC hyperviseur, visibles dans l'analyse de latence). La désactiver les récupère, au prix d'une protection noyau réduite. Gain mesuré par Tom's Hardware (2023, RTX 4090, 15 jeux) : 2 à 5 % selon la résolution, 10 % dans Flight Simulator. " + IntegriteMemoire.Anticheats + " Réversible.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Control\DeviceGuard" },
                Apply = () =>
                {
                    Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control\DeviceGuard", "EnableVirtualizationBasedSecurity", 0, RegistryValueKind.DWord);
                    Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled", 0, RegistryValueKind.DWord);
                },
                Revert = () =>
                {
                    // SUPPRIME les surcharges (retour à « non configuré », l'état d'origine sur la
                    // plupart des PC de jeu) au lieu de FORCER VBS/HVCI à 1 : forcer l'activation
                    // pouvait bloquer les anti-triche noyau et réintroduire des DPC hyperviseur sur
                    // une machine qui n'avait jamais eu VBS. La photo .reg (BackupKeys) garde l'état exact.
                    Sys.DelMachine(@"SYSTEM\CurrentControlSet\Control\DeviceGuard", "EnableVirtualizationBasedSecurity");
                    Sys.DelMachine(@"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled");
                },
                // Les DEUX valeurs, pas une. L'intégrité mémoire peut être coupée pendant que la
                // sécurité par virtualisation reste active — état constaté sur une machine réelle,
                // et l'ancien contrôle l'aurait affiché comme « appliqué ».
                Check = () => Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled"), 0)
                           && Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Control\DeviceGuard", "EnableVirtualizationBasedSecurity"), 0)
            });

            list.Add(new Tweak
            {
                Id = "prefetch_off", Category = Cat.Systeme,
                Name = "Désactiver Prefetch/Superfetch (registre) — SSD uniquement",
                Desc = "Coupe le préchargement disque au niveau noyau. Un peu moins d'écritures sur un SSD, mais les applications peuvent s'ouvrir plus lentement. Sur disque mécanique : à ÉVITER. « Rétablir » remet la valeur 3.",
                BackupKeys = new[] { MemMgmt + @"\PrefetchParameters" },
                Apply = () =>
                {
                    Sys.SetMachine(MemMgmt + @"\PrefetchParameters", "EnablePrefetcher", 0, RegistryValueKind.DWord);
                    Sys.SetMachine(MemMgmt + @"\PrefetchParameters", "EnableSuperfetch", 0, RegistryValueKind.DWord);
                },
                Revert = () =>
                {
                    Sys.SetMachine(MemMgmt + @"\PrefetchParameters", "EnablePrefetcher", 3, RegistryValueKind.DWord);
                    Sys.SetMachine(MemMgmt + @"\PrefetchParameters", "EnableSuperfetch", 3, RegistryValueKind.DWord);
                },
                Check = () => Sys.IntEquals(Sys.GetMachine(MemMgmt + @"\PrefetchParameters", "EnablePrefetcher"), 0)
            });

            list.Add(new Tweak
            {
                Id = "lastaccess_off", Category = Cat.Systeme,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Désactiver l'horodatage « dernier accès » NTFS",
                Desc = "Windows n'écrit plus la date de dernier accès à chaque lecture de fichier : moins d'écritures disque. « Rétablir » remet le mode géré par le système.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Control\FileSystem" },
                Apply  = () => Sys.RunThrow(Sys.Sys32("fsutil.exe"), "behavior set disablelastaccess 1", "NTFS last-access off"),
                Revert = () => Sys.RunThrow(Sys.Sys32("fsutil.exe"), "behavior set disablelastaccess 2", "NTFS last-access system-managed"),
                Check  = () =>
                {
                    object v = Sys.GetMachine(@"SYSTEM\CurrentControlSet\Control\FileSystem", "NtfsDisableLastAccessUpdate");
                    return (v is int) && (((int)v) == 1 || ((int)v) == 3);
                }
            });

            // ---- Confidentialité ----
            list.Add(new Tweak
            {
                Id = "advertising_id_off", Category = Cat.Privacy, Recommended = true, Esport = true,
                Name = "Désactiver l'identifiant de publicité",
                Desc = "Coupe l'ID publicitaire utilisé pour le suivi entre applications.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\Microsoft\Windows\AdvertisingInfo" },
                Apply  = () => Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Windows\AdvertisingInfo", "DisabledByGroupPolicy", 1, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Windows\AdvertisingInfo", "DisabledByGroupPolicy"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Windows\AdvertisingInfo", "DisabledByGroupPolicy"), 1)
            });

            list.Add(new Tweak
            {
                Id = "telemetry_policy", Category = Cat.Privacy, Recommended = true, Esport = true,
                Name = "Télémétrie au minimum (stratégie AllowTelemetry = 0)",
                Desc = "Réduit la collecte de données de diagnostic au niveau stratégie (complète la désactivation du service DiagTrack). Sur Windows Famille et Pro, Microsoft traite 0 comme 1 : les données de diagnostic obligatoires partent encore.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\Microsoft\Windows\DataCollection" },
                Apply  = () => Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 0, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry"), 0)
            });

            list.Add(new Tweak
            {
                Id = "activity_history_off", Category = Cat.Privacy, Esport = true,
                Risque = Risque.Fonction,
                Name = "Désactiver l'historique d'activité / Timeline",
                Desc = "Windows n'enregistre ni n'envoie plus l'historique de tes activités.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\Microsoft\Windows\System" },
                Apply = () =>
                {
                    Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Windows\System", "EnableActivityFeed", 0, RegistryValueKind.DWord);
                    Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Windows\System", "PublishUserActivities", 0, RegistryValueKind.DWord);
                    Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Windows\System", "UploadUserActivities", 0, RegistryValueKind.DWord);
                },
                Revert = () =>
                {
                    Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Windows\System", "EnableActivityFeed");
                    Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Windows\System", "PublishUserActivities");
                    Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Windows\System", "UploadUserActivities");
                },
                Check = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Windows\System", "EnableActivityFeed"), 0)
            });

            list.Add(new Tweak
            {
                Id = "location_off", Category = Cat.Privacy,
                Risque = Risque.Fonction,
                Name = "Désactiver le service de localisation",
                Desc = "Bloque l'accès à la localisation pour le système et les applications.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\location" },
                Apply  = () => Sys.SetMachine(@"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\location", "Value", "Deny", RegistryValueKind.String),
                Revert = () => Sys.SetMachine(@"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\location", "Value", "Allow", RegistryValueKind.String),
                Check  = () => Sys.StrEquals(Sys.GetMachine(@"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\location", "Value"), "Deny")
            });

            list.Add(new Tweak
            {
                Id = "feedback_off", Category = Cat.Privacy,
                Name = "Ne plus demander de commentaires (feedback Windows)",
                Desc = "Windows ne t'interrompt plus pour demander ton avis.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Siuf\Rules" },
                Apply  = () => Sys.SetUser(@"Software\Microsoft\Siuf\Rules", "NumberOfSIUFInPeriod", 0, RegistryValueKind.DWord),
                Revert = () => Sys.DelUser(@"Software\Microsoft\Siuf\Rules", "NumberOfSIUFInPeriod"),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Siuf\Rules", "NumberOfSIUFInPeriod"), 0)
            });

            list.Add(new Tweak
            {
                Id = "cortana_off", Category = Cat.Privacy,
                Risque = Risque.Fonction,
                Name = "Désactiver Cortana",
                Desc = "Désactive l'assistant Cortana au niveau stratégie.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\Microsoft\Windows\Windows Search" },
                Apply  = () => Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Windows\Windows Search", "AllowCortana", 0, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Windows\Windows Search", "AllowCortana"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Windows\Windows Search", "AllowCortana"), 0)
            });

            // ---- Services & arrière-plan (avancé) ----
            list.Add(new Tweak
            {
                Id = "xbox_services_off", Category = Cat.Services,
                Risque = Risque.Fonction,
                Name = "Désactiver les services Xbox (si tu ne joues pas à des jeux Xbox/PC Game Pass)",
                Desc = "Arrête les services Xbox : connexion Xbox Live, sauvegardes en ligne, multijoueur et accessoires Xbox. À ÉVITER si tu utilises le Game Pass, des jeux du Microsoft Store ou une manette Xbox. Aucun gain de FPS mesuré : ces services ne démarrent qu'à la demande. Dans aucun préréglage. Réversible.",
                Apply = () =>
                {
                    Sys.ConfigureService("XblAuthManager", "disabled", true, false);
                    Sys.ConfigureService("XblGameSave", "disabled", true, false);
                    Sys.ConfigureService("XboxGipSvc", "disabled", true, false);
                    Sys.ConfigureService("XboxNetApiSvc", "disabled", true, false);
                },
                Revert = () =>
                {
                    Sys.ConfigureService("XblAuthManager", "demand", false, false);
                    Sys.ConfigureService("XblGameSave", "demand", false, false);
                    Sys.ConfigureService("XboxGipSvc", "demand", false, false);
                    Sys.ConfigureService("XboxNetApiSvc", "demand", false, false);
                },
                Check = () => Sys.ServiceDisabled("XblAuthManager")
            });

            list.Add(new Tweak
            {
                Id = "mapsbroker_off", Category = Cat.Services,
                Risque = Risque.Fonction,
                Name = "Désactiver le service des cartes hors ligne (MapsBroker)",
                Desc = "Coupe le téléchargement/mise à jour des cartes hors ligne en arrière-plan. Sans effet si tu n'utilises pas l'appli Cartes.",
                Apply  = () => Sys.ConfigureService("MapsBroker", "disabled", true, false),
                Revert = () => Sys.ConfigureService("MapsBroker", "delayed-auto", false, false),
                Check  = () => Sys.ServiceDisabled("MapsBroker")
            });

            list.Add(new Tweak
            {
                Id = "remote_registry_off", Category = Cat.Services,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Désactiver le Registre à distance (surface d'attaque)",
                Desc = "Empêche la modification du registre depuis le réseau. Recommandé pour un PC personnel.",
                Apply  = () => Sys.ConfigureService("RemoteRegistry", "disabled", true, false),
                Revert = () => Sys.ConfigureService("RemoteRegistry", "demand", false, false),
                Check  = () => Sys.ServiceDisabled("RemoteRegistry")
            });

            // ================= LOT SUPPLÉMENTAIRE =================

            list.Add(new Tweak
            {
                Id = "filter_toggle_keys_off", Category = Cat.Souris, Recommended = true, Esport = true,
                Name = "Empêcher les touches Filtres/Bascules (pop-ups accidentels en jeu)",
                Desc = "Coupe le raccourci de « Touches filtres » et de « Touches bascules », pas les fonctions elles-mêmes si tu t'en sers : plus de fenêtre parasite ni de bip quand tu maintiens Maj ou appuies vite en jeu. « Rétablir » remet les valeurs Windows.",
                BackupKeys = new[] { @"HKCU\Control Panel\Accessibility\Keyboard Response", @"HKCU\Control Panel\Accessibility\ToggleKeys" },
                Apply = () =>
                {
                    ClavierJeu.CoupeDurablement(ClavierJeu.Filtres, ClavierJeu.Bascules);
                },
                Revert = () =>
                {
                    ClavierJeu.RemetDefaut(ClavierJeu.Filtres, ClavierJeu.Bascules);
                },
                Check = () => ClavierJeu.CoupeEnPlace(ClavierJeu.Filtres, ClavierJeu.Bascules)
            });

            list.Add(new Tweak
            {
                Id = "taskbar_end_task", Category = Cat.Rapidite,
                Name = "Ajouter « Fin de tâche » au clic droit sur la barre des tâches (Win11)",
                Desc = "Active l'option développeur « Fin de tâche » : tuer une appli figée directement depuis sa vignette dans la barre des tâches, sans passer par le Gestionnaire des tâches.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\TaskbarDeveloperSettings" },
                Apply  = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\TaskbarDeveloperSettings", "TaskbarEndTask", 1, RegistryValueKind.DWord),
                Revert = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\TaskbarDeveloperSettings", "TaskbarEndTask", 0, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\TaskbarDeveloperSettings", "TaskbarEndTask"), 1)
            });

            list.Add(new Tweak
            {
                Id = "online_speech_off", Category = Cat.Privacy, Recommended = true,
                Risque = Risque.Fonction,
                Name = "Désactiver la reconnaissance vocale en ligne",
                Desc = "Empêche l'envoi de ta voix aux services cloud Microsoft pour la reconnaissance vocale. La dictée hors-ligne reste possible. « Rétablir » réactive.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy" },
                Apply  = () => Sys.SetUser(@"Software\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy", "HasAccepted", 0, RegistryValueKind.DWord),
                Revert = () => Sys.SetUser(@"Software\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy", "HasAccepted", 1, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy", "HasAccepted"), 0)
            });

            list.Add(new Tweak
            {
                Id = "inking_personalization_off", Category = Cat.Privacy, Recommended = true,
                Name = "Désactiver la personnalisation saisie/manuscrite (collecte de frappe)",
                Desc = "Windows n'analyse plus ce que tu tapes/écris pour « personnaliser » (collecte implicite de texte et de contacts). « Rétablir » remet les valeurs par défaut.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\InputPersonalization", @"HKCU\Software\Microsoft\Personalization\Settings" },
                Apply = () =>
                {
                    Sys.SetUser(@"Software\Microsoft\InputPersonalization", "RestrictImplicitInkCollection", 1, RegistryValueKind.DWord);
                    Sys.SetUser(@"Software\Microsoft\InputPersonalization", "RestrictImplicitTextCollection", 1, RegistryValueKind.DWord);
                    Sys.SetUser(@"Software\Microsoft\InputPersonalization\TrainedDataStore", "HarvestContacts", 0, RegistryValueKind.DWord);
                    Sys.SetUser(@"Software\Microsoft\Personalization\Settings", "AcceptedPrivacyPolicy", 0, RegistryValueKind.DWord);
                },
                Revert = () =>
                {
                    Sys.SetUser(@"Software\Microsoft\InputPersonalization", "RestrictImplicitInkCollection", 0, RegistryValueKind.DWord);
                    Sys.SetUser(@"Software\Microsoft\InputPersonalization", "RestrictImplicitTextCollection", 0, RegistryValueKind.DWord);
                    Sys.SetUser(@"Software\Microsoft\InputPersonalization\TrainedDataStore", "HarvestContacts", 1, RegistryValueKind.DWord);
                    Sys.SetUser(@"Software\Microsoft\Personalization\Settings", "AcceptedPrivacyPolicy", 1, RegistryValueKind.DWord);
                },
                Check = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\InputPersonalization", "RestrictImplicitInkCollection"), 1)
            });

            list.Add(new Tweak
            {
                Id = "recent_docs_off", Category = Cat.Privacy,
                Risque = Risque.Fonction,
                Name = "Ne pas mémoriser les documents/fichiers récents",
                Desc = "Empêche Windows de tenir l'historique des fichiers récemment ouverts (Explorateur, menu Démarrer). « Rétablir » réactive l'historique.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer" },
                Apply  = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer", "NoRecentDocsHistory", 1, RegistryValueKind.DWord),
                Revert = () => Sys.DelUser(@"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer", "NoRecentDocsHistory"),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer", "NoRecentDocsHistory"), 1)
            });

            list.Add(new Tweak
            {
                Id = "store_auto_update_off", Category = Cat.Services,
                Risque = Risque.Securite,
                Name = "Désactiver les mises à jour automatiques du Microsoft Store",
                Desc = "Le Store ne télécharge plus les apps en arrière-plan (moins d'E/S disque et réseau surprises). Tu peux toujours mettre à jour à la main. « Rétablir » réactive.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\Microsoft\WindowsStore" },
                Apply  = () => Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\WindowsStore", "AutoDownload", 2, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\WindowsStore", "AutoDownload"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\WindowsStore", "AutoDownload"), 2)
            });

            list.Add(new Tweak
            {
                Id = "ndu_off", Category = Cat.Services, Reboot = true,
                Name = "Désactiver le pilote de suivi de consommation réseau (Ndu)",
                Desc = "Coupe le service Ndu qui surveille l'usage réseau par appli (mémoire en moins, moins de fond). « Rétablir » le remet en démarrage automatique. Optionnel.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Services\Ndu" },
                Apply  = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Services\Ndu", "Start", 4, RegistryValueKind.DWord),
                Revert = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Services\Ndu", "Start", 2, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Services\Ndu", "Start"), 4)
            });

            list.Add(new Tweak
            {
                Id = "spooler_off", Category = Cat.Services,
                Risque = Risque.Fonction,
                Name = "Désactiver le spouleur d'impression (si aucune imprimante)",
                Desc = "Arrête le service d'impression : moins de fond et surface d'attaque réduite. À N'ACTIVER QUE si tu n'imprimes pas. « Rétablir » relance l'impression.",
                Apply  = () => Sys.ConfigureService("Spooler", "disabled", true, false),
                Revert = () => Sys.ConfigureService("Spooler", "auto", false, false),
                Check  = () => Sys.ServiceDisabled("Spooler")
            });

            list.Add(new Tweak
            {
                Id = "tablet_service_off", Category = Cat.Services,
                Risque = Risque.Fonction,
                Name = "Désactiver le service clavier tactile / manuscrit (PC sans tactile)",
                Desc = "Arrête TabletInputService (clavier tactile, saisie manuscrite). Déconseillé : sous Windows 10 et Windows 11 21H2, la recherche du menu Démarrer peut alors ne plus accepter le clavier. « Rétablir » le remet à la demande.",
                Apply  = () => Sys.ConfigureService("TabletInputService", "disabled", true, false),
                Revert = () => Sys.ConfigureService("TabletInputService", "demand", false, false),
                Check  = () => Sys.ServiceDisabled("TabletInputService")
            });

            // ================= LOT SUPPLÉMENTAIRE 2 =================
            const string SubDisk   = "0012ee47-9041-4b5d-9b77-535fba8b1442";
            const string DiskIdle  = "6738e2c4-e8a5-4a42-b16a-e040e769756e";

            list.Add(new Tweak
            {
                Id = "disk_timeout_off", Category = Cat.Alim, Esport = true,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Ne jamais mettre les disques en veille (pas de micro-freeze au réveil)",
                Desc = "Empêche l'arrêt automatique des disques : supprime le petit gel quand un disque « se réveille ». « Rétablir » remet 20 min (défaut).",
                Apply  = () => Sys.SetPowerValue(SubDisk, DiskIdle, 0, 0),
                Revert = () => Sys.SetPowerValue(SubDisk, DiskIdle, 1200, 1200),
                Check  = () => Sys.PowerAcEquals(SubDisk, DiskIdle, 0)
            });

            // Valeurs d'usine lues dans Windows (26300) : Performances élevées met 0 sur secteur, Équilibré 15 et 100 ms.
            // learn.microsoft.com/windows-hardware/design/component-guidelines/power-management-for-storage-hardware-devices-nvme
            const string NvmePrimaire   = "fc95af4d-40e7-4b6d-835a-56d131dbc80e";
            const string NvmeSecondaire = "dbc9e238-6de9-49e3-92cd-8c2b4946b472";

            list.Add(new Tweak
            {
                Id = "nvme_veille_off", Category = Cat.Alim,
                Risque = Risque.AnnulationNonGarantie, Preuve = NiveauPreuve.NonMesure,
                Name = "SSD NVMe toujours éveillé (sur secteur)",
                Desc = "Interdit à Windows d'endormir le SSD NVMe entre deux lectures, comme le fait le plan Performances élevées. "
                     + "Utile seulement avec le plan Équilibré : Performances élevées et ultimes le font déjà. "
                     + "Le réveil évité se compte en millièmes de seconde et aucun gain en jeu n'est mesuré. "
                     + "Contrepartie : le SSD consomme et chauffe un peu plus au repos. Sur batterie, rien ne change.",
                Apply  = () => { Sys.SetPowerValue(SubDisk, NvmePrimaire, 0, 50); Sys.SetPowerValue(SubDisk, NvmeSecondaire, 0, 100); },
                Revert = () => { Sys.RestorePowerDefault(SubDisk, NvmePrimaire, 15, 50); Sys.RestorePowerDefault(SubDisk, NvmeSecondaire, 100, 100); },
                Check  = () =>
                {
                    bool? un = Sys.PowerAcEquals(SubDisk, NvmePrimaire, 0), deux = Sys.PowerAcEquals(SubDisk, NvmeSecondaire, 0);
                    if (un == false || deux == false) return false;
                    return un == null || deux == null ? (bool?)null : true;
                }
            });

            // 0 = « Link power management is not used » ; Performances élevées l'utilise, Équilibré met 1 (HIPM).
            // learn.microsoft.com/windows-hardware/customize/power-settings/disk-settings-link-power-management-mode---hipm-dipm
            const string SataLien = "0b2d69d7-a2a1-449c-9680-f91c70521c60";

            list.Add(new Tweak
            {
                Id = "sata_veille_off", Category = Cat.Alim,
                Risque = Risque.AnnulationNonGarantie, Preuve = NiveauPreuve.NonMesure,
                Name = "Liaison SATA toujours active (SSD et disques SATA, sur secteur)",
                Desc = "Garde la liaison SATA éveillée, comme le fait le plan Performances élevées. À essayer si un SSD ou un disque SATA "
                     + "provoque de petits gels. Inutile si tous tes disques sont en NVMe. Aucun gain en jeu n'est mesuré. "
                     + "Contrepartie : un peu plus de consommation. Sur batterie, rien ne change.",
                Apply  = () => Sys.SetPowerValue(SubDisk, SataLien, 0, 1),
                Revert = () => Sys.RestorePowerDefault(SubDisk, SataLien, 1, 1),
                Check  = () => Sys.PowerAcEquals(SubDisk, SataLien, 0)
            });

            list.Add(new Tweak
            {
                Id = "power_mode_max", Category = Cat.Alim,
                Preuve = NiveauPreuve.NonMesure,
                Name = "Mode d'alimentation « Meilleures performances » (Windows 11)",
                Desc = "Le même choix que dans Paramètres, Système, Alimentation, sur secteur. Il ne vaut qu'avec le plan Équilibré "
                     + "ou un plan qui en dérive : avec Performances élevées ou ultimes, Windows l'ignore et ONYX ne l'applique pas. "
                     + "Le processeur monte plus vite en fréquence. Attention sur AMD : Windows y prévoit aussi un état minimal du processeur à 0 %, "
                     + "ce qui peut annuler le réglage ONYX qui le met à 100 %. Gain non mesuré : compare avant et après dans ton jeu. "
                     + "Contrepartie : plus de chaleur et de consommation. Windows peut passer outre, par exemple en économie d'énergie.",
                Apply  = () => Sys.ActiveModePerformances(),
                Revert = () => Sys.SetModeAlim(ModeAlimentation.Equilibre),
                Check  = () => Sys.ModeAlimEst(ModeAlimentation.Performances)
            });

            list.Add(new Tweak
            {
                Id = "llmnr_off", Category = Cat.Reseau, Recommended = true,
                Risque = Risque.Fonction,
                Name = "Désactiver LLMNR (résolution multicast) — sécurité",
                Desc = "Coupe la résolution de noms multicast LLMNR : réduit une surface d'attaque connue. Le DNS classique reste intact. Contrepartie : sur un réseau local, un ancien PC ou NAS peut ne plus être trouvé par son nom. « Rétablir » réactive.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\Microsoft\Windows NT\DNSClient" },
                Apply  = () => Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Windows NT\DNSClient", "EnableMulticast", 0, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Windows NT\DNSClient", "EnableMulticast"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Windows NT\DNSClient", "EnableMulticast"), 0)
            });

            list.Add(new Tweak
            {
                Id = "crash_dump_minimal", Category = Cat.Systeme,
                Name = "Vidage mémoire minimal en cas de BSOD (moins de disque)",
                Desc = "En cas d'écran bleu, Windows n'écrit qu'un petit fichier minidump au lieu d'un vidage complet (plus rapide, moins d'espace). « Rétablir » remet le vidage automatique.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Control\CrashControl" },
                Apply  = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control\CrashControl", "CrashDumpEnabled", 3, RegistryValueKind.DWord),
                Revert = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control\CrashControl", "CrashDumpEnabled", 7, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Control\CrashControl", "CrashDumpEnabled"), 3)
            });

            list.Add(new Tweak
            {
                Id = "first_logon_anim_off", Category = Cat.Rapidite,
                Name = "Désactiver l'animation de première connexion",
                Desc = "Supprime l'animation d'accueil (« Bonjour... ») à la première ouverture de session : connexion plus directe. « Rétablir » la réactive.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System" },
                Apply  = () => Sys.SetMachine(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "EnableFirstLogonAnimation", 0, RegistryValueKind.DWord),
                Revert = () => Sys.SetMachine(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "EnableFirstLogonAnimation", 1, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "EnableFirstLogonAnimation"), 0)
            });

            list.Add(new Tweak
            {
                Id = "low_disk_warning_off", Category = Cat.Rapidite,
                Risque = Risque.Fonction,
                Name = "Désactiver l'avertissement « disque presque plein »",
                Desc = "Supprime la bulle d'avertissement d'espace disque faible. « Rétablir » la réactive.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer" },
                Apply  = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer", "NoLowDiskSpaceChecks", 1, RegistryValueKind.DWord),
                Revert = () => Sys.DelUser(@"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer", "NoLowDiskSpaceChecks"),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer", "NoLowDiskSpaceChecks"), 1)
            });

            list.Add(new Tweak
            {
                Id = "numlock_boot", Category = Cat.Systeme,
                Name = "Activer le Verr. Num au démarrage",
                Desc = "Le pavé numérique est actif dès l'écran de connexion. « Rétablir » remet le comportement par défaut.",
                BackupKeys = new[] { @"HKCU\Control Panel\Keyboard" },
                Apply  = () => Sys.SetUser(@"Control Panel\Keyboard", "InitialKeyboardIndicators", "2147483650", RegistryValueKind.String),
                Revert = () => Sys.SetUser(@"Control Panel\Keyboard", "InitialKeyboardIndicators", "2147483648", RegistryValueKind.String),
                Check  = () => Sys.StrEquals(Sys.GetUser(@"Control Panel\Keyboard", "InitialKeyboardIndicators"), "2147483650")
            });

            list.Add(new Tweak
            {
                Id = "find_my_device_off", Category = Cat.Privacy,
                Risque = Risque.Fonction,
                Name = "Désactiver « Localiser mon appareil »",
                Desc = "Windows ne synchronise plus la position de l'appareil pour la localisation à distance. « Rétablir » réactive.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Microsoft\Settings\FindMyDevice" },
                Apply  = () => Sys.SetMachine(@"SOFTWARE\Microsoft\Settings\FindMyDevice", "LocationSyncEnabled", 0, RegistryValueKind.DWord),
                Revert = () => Sys.SetMachine(@"SOFTWARE\Microsoft\Settings\FindMyDevice", "LocationSyncEnabled", 1, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Microsoft\Settings\FindMyDevice", "LocationSyncEnabled"), 0)
            });

            list.Add(new Tweak
            {
                Id = "wersvc_off", Category = Cat.Services,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Désactiver le service Rapport d'erreurs Windows (WerSvc)",
                Desc = "Arrête l'envoi automatique des rapports de plantage à Microsoft (moins de fond). « Rétablir » le remet à la demande.",
                Apply  = () => Sys.ConfigureService("WerSvc", "disabled", true, false),
                Revert = () => Sys.ConfigureService("WerSvc", "demand", false, false),
                Check  = () => Sys.ServiceDisabled("WerSvc")
            });

            list.Add(new Tweak
            {
                Id = "retail_demo_off", Category = Cat.Services,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Désactiver le service Mode Démo magasin (RetailDemo)",
                Desc = "Coupe un service destiné aux PC de démonstration en magasin, inutile sur un PC personnel. « Rétablir » le remet à la demande.",
                Apply  = () => Sys.ConfigureService("RetailDemo", "disabled", true, false),
                Revert = () => Sys.ConfigureService("RetailDemo", "demand", false, false),
                Check  = () => Sys.ServiceDisabled("RetailDemo")
            });

            // ================= LOT SUPPLÉMENTAIRE 3 =================

            list.Add(new Tweak
            {
                Id = "show_file_extensions", Category = Cat.Rapidite, Recommended = true,
                Name = "Afficher les extensions de fichiers (anti-piège .exe)",
                Desc = "Windows affiche l'extension réelle des fichiers : un « photo.jpg.exe » ne peut plus se déguiser en image. Sécurité + confort. « Rétablir » les masque à nouveau.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced" },
                Apply  = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideFileExt", 0, RegistryValueKind.DWord),
                Revert = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideFileExt", 1, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideFileExt"), 0)
            });

            list.Add(new Tweak
            {
                Id = "explorer_launch_to_thispc", Category = Cat.Rapidite,
                Name = "Ouvrir l'Explorateur sur « Ce PC » (pas « Accès rapide »)",
                Desc = "L'Explorateur s'ouvre directement sur Ce PC (disques) au lieu de l'Accès rapide : plus rapide et sans historique de fichiers récents affiché. « Rétablir » remet l'Accès rapide.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced" },
                Apply  = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "LaunchTo", 1, RegistryValueKind.DWord),
                Revert = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "LaunchTo", 2, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "LaunchTo"), 1)
            });

            list.Add(new Tweak
            {
                Id = "auto_end_tasks", Category = Cat.Rapidite,
                Risque = Risque.Fonction,
                Name = "Fermer automatiquement les applis figées à l'arrêt (arrêt plus rapide)",
                Desc = "À l'extinction/redémarrage, Windows ne bloque plus sur une appli qui ne répond pas : il la ferme tout seul. « Rétablir » remet la demande de confirmation.",
                BackupKeys = new[] { @"HKCU\Control Panel\Desktop" },
                Apply  = () => Sys.SetUser(@"Control Panel\Desktop", "AutoEndTasks", "1", RegistryValueKind.String),
                Revert = () => Sys.DelUser(@"Control Panel\Desktop", "AutoEndTasks"),
                Check  = () => Sys.StrEquals(Sys.GetUser(@"Control Panel\Desktop", "AutoEndTasks"), "1")
            });

            list.Add(new Tweak
            {
                Id = "wait_kill_service", Category = Cat.Rapidite,
                Name = "Réduire le délai d'arrêt des services (arrêt plus rapide)",
                Desc = "Windows attend moins longtemps un service récalcitrant avant de l'arrêter (2 s au lieu de 5). Ne change rien en jeu. Contrepartie : un service encore en train d'écrire est coupé plus tôt. « Rétablir » remet 5 s.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Control" },
                Apply  = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control", "WaitToKillServiceTimeout", "2000", RegistryValueKind.String),
                Revert = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control", "WaitToKillServiceTimeout", "5000", RegistryValueKind.String),
                Check  = () => Sys.StrEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Control", "WaitToKillServiceTimeout"), "2000")
            });

            list.Add(new Tweak
            {
                Id = "voice_activation_off", Category = Cat.Privacy, Recommended = true,
                Risque = Risque.Fonction,
                Name = "Désactiver l'activation vocale des applis (micro en écoute)",
                Desc = "Empêche les applis de rester à l'écoute du micro pour un mot-clé vocal. « Rétablir » réactive.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Speech_OneCore\Settings\VoiceActivation\UserPreferenceForAllApps" },
                Apply  = () => Sys.SetUser(@"Software\Microsoft\Speech_OneCore\Settings\VoiceActivation\UserPreferenceForAllApps", "AgentActivationEnabled", 0, RegistryValueKind.DWord),
                Revert = () => Sys.SetUser(@"Software\Microsoft\Speech_OneCore\Settings\VoiceActivation\UserPreferenceForAllApps", "AgentActivationEnabled", 1, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Speech_OneCore\Settings\VoiceActivation\UserPreferenceForAllApps", "AgentActivationEnabled"), 0)
            });

            list.Add(new Tweak
            {
                Id = "clipboard_cloud_off", Category = Cat.Privacy,
                Risque = Risque.Fonction,
                Name = "Désactiver le presse-papiers cloud (synchronisation entre appareils)",
                Desc = "Ce que tu copies ne part plus dans le cloud Microsoft pour être partagé entre appareils. Le presse-papiers local reste normal. « Rétablir » réactive.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\Microsoft\Windows\System" },
                Apply  = () => Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Windows\System", "AllowCrossDeviceClipboard", 0, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Windows\System", "AllowCrossDeviceClipboard"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Windows\System", "AllowCrossDeviceClipboard"), 0)
            });

            list.Add(new Tweak
            {
                Id = "dmwappush_off", Category = Cat.Services,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Désactiver le service de routage WAP Push (dmwappushservice)",
                Desc = "Coupe un service lié à la télémétrie/messages WAP, inutile pour un usage bureautique/jeu. « Rétablir » le remet à la demande.",
                Apply  = () => Sys.ConfigureService("dmwappushservice", "disabled", true, false),
                Revert = () => Sys.ConfigureService("dmwappushservice", "demand", false, false),
                Check  = () => Sys.ServiceDisabled("dmwappushservice")
            });

            list.Add(new Tweak
            {
                Id = "phone_service_off", Category = Cat.Services,
                Risque = Risque.Fonction,
                Name = "Désactiver le service Téléphone (PhoneSvc)",
                Desc = "Arrête le service de gestion de téléphonie, inutile si tu ne relies pas de téléphone à Windows. « Rétablir » le remet à la demande.",
                Apply  = () => Sys.ConfigureService("PhoneSvc", "disabled", true, false),
                Revert = () => Sys.ConfigureService("PhoneSvc", "demand", false, false),
                Check  = () => Sys.ServiceDisabled("PhoneSvc")
            });

            list.Add(new Tweak
            {
                Id = "printnotify_off", Category = Cat.Services,
                Risque = Risque.Fonction,
                Name = "Désactiver les notifications d'imprimante (PrintNotify)",
                Desc = "Coupe le service de notifications d'impression. À laisser actif si tu imprimes régulièrement. « Rétablir » le remet à la demande.",
                Apply  = () => Sys.ConfigureService("PrintNotify", "disabled", true, false),
                Revert = () => Sys.ConfigureService("PrintNotify", "demand", false, false),
                Check  = () => Sys.ServiceDisabled("PrintNotify")
            });

            // ================= GPU & AUDIO (compléments) =================

            list.Add(new Tweak
            {
                Id = "dx_vrr", Category = Cat.Gpu, Esport = true,
                Name = "Fréquence d'actualisation variable (VRR) pour les jeux DirectX 11 plein écran",
                Desc = "Active le VRR de Windows pour les jeux DirectX 11 en plein écran qui ne le gèrent pas eux-mêmes : moins de déchirure sur un écran G-Sync/FreeSync. Sans effet si l'écran ne gère pas le VRR. « Rétablir » la retire.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\DirectX\UserGpuPreferences" },
                Apply  = () => Sys.SetDxToken("VRROptimizeEnable", "1"),
                Revert = () => Sys.SetDxToken("VRROptimizeEnable", null),
                Check  = () => Sys.DxTokenEquals("VRROptimizeEnable", "1")
            });

            list.Add(new Tweak
            {
                Id = "audio_proaudio_mmcss", Category = Cat.Audio,
                Name = "Priorité MMCSS « Pro Audio » → Haute (Voicemeeter, DAW, ASIO)",
                Desc = "Vise les applis audio à faible latence (Voicemeeter, stations audio). Windows leur donne déjà la priorité de planification Haute ; seule la priorité d'E/S change, et Microsoft indique qu'elle n'est pas utilisée. « Rétablir » remet les valeurs Windows.",
                BackupKeys = new[] { @"HKLM\" + ProAudioKey },
                Apply = () =>
                {
                    Sys.SetMachine(ProAudioKey, "Scheduling Category", "High", RegistryValueKind.String);
                    Sys.SetMachine(ProAudioKey, "SFIO Priority", "High", RegistryValueKind.String);
                },
                Revert = () =>
                {
                    Sys.SetMachine(ProAudioKey, "Scheduling Category", "High", RegistryValueKind.String);
                    Sys.SetMachine(ProAudioKey, "SFIO Priority", "Normal", RegistryValueKind.String);
                },
                Check = () => Sys.StrEquals(Sys.GetMachine(ProAudioKey, "SFIO Priority"), "High")
            });

            // ================= MODE MSI (interruptions par message) =================

            list.Add(new Tweak
            {
                Id = "msi_usb", Category = Cat.Souris, Esport = true, Reboot = true,
                Preuve = NiveauPreuve.DependDuPc,
                Name = "Mode MSI sur les contrôleurs USB (latence souris/clavier)",
                Desc = "Passe les contrôleurs USB en interruptions par message (MSI) au lieu des IRQ classiques : traitement plus direct des périphériques USB, dont ta souris et ton clavier. Réduit la latence et le jitter d'entrée. Contrôleur déjà en MSI (cas normal) : ONYX n'écrit rien. « Rétablir » remet la valeur notée avant l'application, sans jamais supprimer celle du pilote. Redémarrage requis.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Enum\PCI" },
                Apply  = () => Sys.SetMsiForClass(Sys.MsiUsbClass, null),
                Revert = () => { },   // voir gpu_msi : sans journal, ne rien supprimer
                Check  = () => Sys.MsiActiveForClass(Sys.MsiUsbClass)
            });

            list.Add(new Tweak
            {
                Id = "msi_network", Category = Cat.Reseau, Reboot = true,
                Preuve = NiveauPreuve.DependDuPc,
                Name = "Mode MSI sur les cartes réseau (latence réseau)",
                Desc = "Passe les cartes réseau en interruptions par message (MSI) : traitement des paquets plus direct, moins de DPC réseau. Carte déjà en MSI (cas normal) : ONYX n'écrit rien. « Rétablir » remet la valeur notée avant l'application, sans jamais supprimer celle du pilote. Redémarrage requis.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Enum\PCI" },
                Apply  = () => Sys.SetMsiForClass(Sys.MsiNetClass, null),
                Revert = () => { },   // voir gpu_msi : sans journal, ne rien supprimer
                Check  = () => Sys.MsiActiveForClass(Sys.MsiNetClass)
            });

            list.Add(new Tweak
            {
                Id = "msi_storage", Category = Cat.Systeme, Reboot = true,
                Risque = Risque.Fonction,
                Preuve = NiveauPreuve.DependDuPc,
                Name = "Mode MSI sur les contrôleurs de stockage (avancé)",
                Desc = "Passe les contrôleurs NVMe/SATA en interruptions par message (MSI) : moins de latence disque sous charge. AVANCÉ : sur de rares configurations, un contrôleur gère mal le MSI — teste au redémarrage ; si souci, « Rétablir » depuis l'app (ou Mode sans échec) remet la valeur notée avant l'application ; un réglage appliqué par une version antérieure à 15.77 n'a pas de valeur notée et reste en place. Contrôleur déjà en MSI (cas normal d'un NVMe) : ONYX n'écrit rien. « Rétablir » remet la valeur notée avant l'application, sans jamais supprimer celle du pilote. Redémarrage requis.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Enum\PCI" },
                Apply  = () => Sys.SetMsiForClass(Sys.MsiStorageClass, null),
                Revert = () => { },   // voir gpu_msi : sans journal, ne rien supprimer
                Check  = () => Sys.MsiActiveForClass(Sys.MsiStorageClass)
            });

            // ================= LOT SUPPLÉMENTAIRE 4 =================

            list.Add(new Tweak
            {
                Id = "disable_paging_combining", Category = Cat.Systeme, Reboot = true,
                Name = "Désactiver la combinaison de pages mémoire (PC avec beaucoup de RAM)",
                Desc = "Windows cherche en arrière-plan les pages de mémoire identiques pour les fusionner : utile si la RAM manque, "
                     + "inutile si tu en as beaucoup (16 Go et plus). Ce réglage arrête cette recherche. Aucun gain en jeu n'a été mesuré. « Rétablir » la réactive.",
                BackupKeys = new[] { @"HKLM\" + MemMgmt },
                // Le noyau lit DisablePageCombining. Avant la 16.25, ONYX écrivait DisablePagingCombining, que rien ne lit.
                Apply  = () => Sys.SetMachine(MemMgmt, "DisablePageCombining", 1, RegistryValueKind.DWord),
                Revert = () =>
                {
                    Sys.DelMachine(MemMgmt, "DisablePageCombining");
                    Sys.DelMachine(MemMgmt, "DisablePagingCombining");
                },
                Check  = () => Sys.IntEquals(Sys.GetMachine(MemMgmt, "DisablePageCombining"), 1)
            });

            list.Add(new Tweak
            {
                Id = "copilot_off", Category = Cat.Privacy,
                Risque = Risque.Fonction,
                Name = "Désactiver Windows Copilot",
                Desc = "Retire l'assistant Copilot (bouton barre des tâches + processus de fond). « Rétablir » le réactive.",
                BackupKeys = new[] { @"HKCU\Software\Policies\Microsoft\Windows\WindowsCopilot" },
                Apply  = () => Sys.SetUser(@"Software\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1, RegistryValueKind.DWord),
                Revert = () => Sys.DelUser(@"Software\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot"),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Software\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot"), 1)
            });

            list.Add(new Tweak
            {
                Id = "chat_taskbar_off", Category = Cat.Rapidite,
                Risque = Risque.Fonction,
                Name = "Retirer l'icône Chat (Teams) de la barre des tâches",
                Desc = "Enlève le bouton Chat/Teams de la barre des tâches. « Rétablir » le remet.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced" },
                Apply  = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarMn", 0, RegistryValueKind.DWord),
                Revert = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarMn", 1, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarMn"), 0)
            });

            list.Add(new Tweak
            {
                Id = "taskbar_search_hide", Category = Cat.Rapidite,
                Risque = Risque.Fonction,
                Name = "Masquer la barre de recherche de la barre des tâches",
                Desc = "Retire la zone de recherche (gain de place, moins de suggestions web/télémétrie). La recherche reste accessible via le menu Démarrer. « Rétablir » la réaffiche.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\Search" },
                Apply  = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Search", "SearchboxTaskbarMode", 0, RegistryValueKind.DWord),
                Revert = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Search", "SearchboxTaskbarMode", 1, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\Search", "SearchboxTaskbarMode"), 0)
            });

            list.Add(new Tweak
            {
                Id = "lang_list_access_off", Category = Cat.Privacy,
                Name = "Ne pas exposer ta liste de langues aux sites web",
                Desc = "Empêche les sites de lire ta liste de langues préférées (utilisée pour le pistage). « Rétablir » réactive.",
                BackupKeys = new[] { @"HKCU\Control Panel\International\User Profile" },
                Apply  = () => Sys.SetUser(@"Control Panel\International\User Profile", "HttpAcceptLanguageOptOut", 1, RegistryValueKind.DWord),
                Revert = () => Sys.DelUser(@"Control Panel\International\User Profile", "HttpAcceptLanguageOptOut"),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Control Panel\International\User Profile", "HttpAcceptLanguageOptOut"), 1)
            });

            list.Add(new Tweak
            {
                Id = "wisvc_off", Category = Cat.Services,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Désactiver le service Windows Insider (wisvc)",
                Desc = "Coupe le service du programme Windows Insider, inutile si tu n'es pas dans les préversions. « Rétablir » le remet à la demande.",
                Apply  = () => Sys.ConfigureService("wisvc", "disabled", true, false),
                Revert = () => Sys.ConfigureService("wisvc", "demand", false, false),
                Check  = () => Sys.ServiceDisabled("wisvc")
            });

            list.Add(new Tweak
            {
                Id = "wmp_network_off", Category = Cat.Services,
                Risque = Risque.Fonction,
                Name = "Désactiver le partage réseau Windows Media Player",
                Desc = "Coupe WMPNetworkSvc (partage de médias en réseau), inutile pour la plupart. « Rétablir » le remet à la demande.",
                Apply  = () => Sys.ConfigureService("WMPNetworkSvc", "disabled", true, false),
                Revert = () => Sys.ConfigureService("WMPNetworkSvc", "demand", false, false),
                Check  = () => Sys.ServiceDisabled("WMPNetworkSvc")
            });

            list.Add(new Tweak
            {
                Id = "smartcard_off", Category = Cat.Services,
                Risque = Risque.Fonction,
                Name = "Désactiver le service Carte à puce (si non utilisé)",
                Desc = "Coupe SCardSvr, inutile sans lecteur de carte à puce. À laisser actif en entreprise. « Rétablir » le remet à la demande.",
                Apply  = () => Sys.ConfigureService("SCardSvr", "disabled", true, false),
                Revert = () => Sys.ConfigureService("SCardSvr", "demand", false, false),
                Check  = () => Sys.ServiceDisabled("SCardSvr")
            });

            list.Add(new Tweak
            {
                Id = "geo_service_off", Category = Cat.Services,
                Risque = Risque.Fonction,
                Name = "Désactiver le service de géolocalisation (lfsvc)",
                Desc = "Coupe le service de localisation Windows. Les applis météo/carte ne connaîtront plus ta position. « Rétablir » le remet à la demande. Optionnel.",
                Apply  = () => Sys.ConfigureService("lfsvc", "disabled", true, false),
                Revert = () => Sys.ConfigureService("lfsvc", "demand", false, false),
                Check  = () => Sys.ServiceDisabled("lfsvc")
            });

            // ================= LOT SUPPLÉMENTAIRE 5 =================

            list.Add(new Tweak
            {
                Id = "cpu_perf_boost_aggressive", Category = Cat.Alim,
                Risque = Risque.AnnulationNonGarantie, Preuve = NiveauPreuve.NonMesure,
                Name = "Turbo processeur agressif (Perf Boost = Aggressive)",
                Desc = "Le CPU monte en turbo plus tôt et plus fort au lieu d'attendre, et consomme un peu plus. Gain non démontré : sur le PC de test (Ryzen 9 9950X3D, au bureau, un seul essai), la fréquence au repos est restée la même en mode Efficace (96-97 % du maximum). Dans aucun preset : à activer soi-même. « Rétablir » remet le mode efficace.",
                Apply  = () => Sys.SetPowerValue(SubProc, "be337238-0d82-4146-a960-4f3749d470c7", 2, 2),
                Revert = () => Sys.SetPowerValue(SubProc, "be337238-0d82-4146-a960-4f3749d470c7", 3, 3),
                Check  = () => Sys.PowerAcEquals(SubProc, "be337238-0d82-4146-a960-4f3749d470c7", 2)
            });

            list.Add(new Tweak
            {
                Id = "no_lock_screen", Category = Cat.Rapidite,
                Risque = Risque.Fonction,
                Name = "Passer l'écran de verrouillage (connexion plus directe)",
                Desc = "Va directement à la saisie du mot de passe sans l'écran de verrouillage intermédiaire. « Rétablir » le remet.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\Microsoft\Windows\Personalization" },
                Apply  = () => Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Windows\Personalization", "NoLockScreen", 1, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Windows\Personalization", "NoLockScreen"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Windows\Personalization", "NoLockScreen"), 1)
            });

            list.Add(new Tweak
            {
                Id = "clipboard_history_off", Category = Cat.Privacy,
                Risque = Risque.Fonction,
                Name = "Désactiver l'historique du presse-papiers",
                Desc = "Windows ne garde plus l'historique (Win+V) de ce que tu copies. « Rétablir » le réactive. Optionnel — pratique pour certains.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\Microsoft\Windows\System" },
                Apply  = () => Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Windows\System", "AllowClipboardHistory", 0, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Windows\System", "AllowClipboardHistory"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Windows\System", "AllowClipboardHistory"), 0)
            });

            list.Add(new Tweak
            {
                Id = "lmhosts_off", Category = Cat.Reseau, Reboot = true,
                Risque = Risque.Fonction,
                Name = "Désactiver la recherche LMHOSTS (NetBIOS hérité)",
                Desc = "Coupe la résolution de noms via le fichier LMHOSTS, héritage inutile aujourd'hui : petite réduction de surface et de requêtes. « Rétablir » la réactive.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Services\NetBT\Parameters" },
                Apply  = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Services\NetBT\Parameters", "EnableLMHOSTS", 0, RegistryValueKind.DWord),
                Revert = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Services\NetBT\Parameters", "EnableLMHOSTS", 1, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Services\NetBT\Parameters", "EnableLMHOSTS"), 0)
            });

            list.Add(new Tweak
            {
                Id = "ajrouter_off", Category = Cat.Services,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Désactiver le routeur AllJoyn (AJRouter)",
                Desc = "Coupe un service d'objets connectés (IoT AllJoyn) inutile sur un PC de jeu/bureautique. « Rétablir » le remet à la demande.",
                Apply  = () => Sys.ConfigureService("AJRouter", "disabled", true, false),
                Revert = () => Sys.ConfigureService("AJRouter", "demand", false, false),
                Check  = () => Sys.ServiceDisabled("AJRouter")
            });

            list.Add(new Tweak
            {
                Id = "fax_off", Category = Cat.Services,
                Risque = Risque.Fonction,
                Name = "Désactiver le service Fax",
                Desc = "Coupe le service de télécopie, inutile pour la quasi-totalité des usages. « Rétablir » le remet à la demande.",
                Apply  = () => Sys.ConfigureService("Fax", "disabled", true, false),
                Revert = () => Sys.ConfigureService("Fax", "demand", false, false),
                Check  = () => Sys.ServiceDisabled("Fax")
            });

            list.Add(new Tweak
            {
                Id = "wallet_service_off", Category = Cat.Services,
                Risque = Risque.Fonction,
                Name = "Désactiver le service Portefeuille (WalletService)",
                Desc = "Coupe le service Portefeuille Windows, rarement utilisé. « Rétablir » le remet à la demande. Optionnel.",
                Apply  = () => Sys.ConfigureService("WalletService", "disabled", true, false),
                Revert = () => Sys.ConfigureService("WalletService", "demand", false, false),
                Check  = () => Sys.ServiceDisabled("WalletService")
            });

            // ================= LOT SUPPLÉMENTAIRE 6 =================
            const string SubSleep  = "238c9fa8-0aad-41ed-83f4-97be242c8f20";
            const string WakeTimer = "bd3b718a-0680-4d9d-8ab2-e1d2b4ac806d";

            list.Add(new Tweak
            {
                Id = "wake_timers_off", Category = Cat.Alim,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Interdire les minuteries de réveil (pas de réveil surprise)",
                Desc = "Empêche Windows de sortir le PC de veille tout seul (tâches planifiées, mises à jour). « Rétablir » les réautorise.",
                Apply  = () => Sys.SetPowerValue(SubSleep, WakeTimer, 0, 0),
                Revert = () => Sys.SetPowerValue(SubSleep, WakeTimer, 1, 1),
                Check  = () => Sys.PowerAcEquals(SubSleep, WakeTimer, 0)
            });

            list.Add(new Tweak
            {
                Id = "settings_sync_off", Category = Cat.Privacy,
                Risque = Risque.Fonction,
                Name = "Désactiver la synchronisation des paramètres (cloud)",
                Desc = "Tes paramètres Windows (thème, mots de passe, préférences) ne sont plus synchronisés vers le cloud Microsoft. « Rétablir » réactive.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\Microsoft\Windows\SettingSync" },
                Apply  = () => Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Windows\SettingSync", "DisableSettingSync", 2, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Windows\SettingSync", "DisableSettingSync"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Windows\SettingSync", "DisableSettingSync"), 2)
            });

            list.Add(new Tweak
            {
                Id = "nvidia_telemetry_off", Category = Cat.Services,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Désactiver la télémétrie NVIDIA (NvTelemetryContainer)",
                Desc = "Coupe le service de télémétrie du pilote NVIDIA, sans effet sur les jeux ni les performances. Sans effet si tu n'as pas de GPU NVIDIA. « Rétablir » le remet.",
                Apply  = () => Sys.ConfigureService("NvTelemetryContainer", "disabled", true, false),
                Revert = () => Sys.ConfigureService("NvTelemetryContainer", "auto", false, false),
                Check  = () => Sys.ServiceDisabled("NvTelemetryContainer")
            });

            list.Add(new Tweak
            {
                Id = "ssdp_off", Category = Cat.Services,
                Risque = Risque.Fonction,
                Name = "Désactiver la découverte SSDP/UPnP",
                Desc = "Coupe SSDPSRV (découverte de périphériques UPnP sur le réseau). Peut gêner le partage média/DLNA — optionnel. « Rétablir » le remet à la demande.",
                Apply  = () => Sys.ConfigureService("SSDPSRV", "disabled", true, false),
                Revert = () => Sys.ConfigureService("SSDPSRV", "demand", false, false),
                Check  = () => Sys.ServiceDisabled("SSDPSRV")
            });

            list.Add(new Tweak
            {
                Id = "trkwks_off", Category = Cat.Services,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Désactiver le suivi de liens distribués (TrkWks)",
                Desc = "Coupe le service qui suit les fichiers liés déplacés sur le réseau NTFS, rarement utile en usage personnel. « Rétablir » le remet en automatique.",
                Apply  = () => Sys.ConfigureService("TrkWks", "disabled", true, false),
                Revert = () => Sys.ConfigureService("TrkWks", "auto", false, false),
                Check  = () => Sys.ServiceDisabled("TrkWks")
            });

            list.Add(new Tweak
            {
                Id = "icssvc_off", Category = Cat.Services,
                Risque = Risque.Fonction,
                Name = "Désactiver le point d'accès mobile (icssvc)",
                Desc = "Coupe le service de partage de connexion (hotspot Windows). À laisser actif si tu partages ta connexion. « Rétablir » le remet à la demande.",
                Apply  = () => Sys.ConfigureService("icssvc", "disabled", true, false),
                Revert = () => Sys.ConfigureService("icssvc", "demand", false, false),
                Check  = () => Sys.ServiceDisabled("icssvc")
            });

            list.Add(new Tweak
            {
                Id = "semgr_off", Category = Cat.Services,
                Risque = Risque.Fonction,
                Name = "Désactiver le gestionnaire de paiements/NFC (SEMgrSvc)",
                Desc = "Coupe le service de paiements sans contact et éléments sécurisés, inutile sur un PC de bureau. « Rétablir » le remet à la demande.",
                Apply  = () => Sys.ConfigureService("SEMgrSvc", "disabled", true, false),
                Revert = () => Sys.ConfigureService("SEMgrSvc", "demand", false, false),
                Check  = () => Sys.ServiceDisabled("SEMgrSvc")
            });

            list.Add(new Tweak
            {
                Id = "sensor_service_off", Category = Cat.Services,
                Risque = Risque.Fonction,
                Name = "Mettre le service de capteurs en veille (PC sans capteur)",
                // DÉSACTIVÉ, ce service FAIT PLANTER une page de Windows. Constaté et prouvé par
                // bissection sur une machine réelle : Paramètres → Système → Marche/Arrêt s'ouvre
                // sur un rectangle vide. Le réglage « Économiseur d'énergie » interroge les
                // capteurs (luminosité ambiante) ; service désactivé = aucun endpoint RPC =
                // exception non rattrapée dans le modèle de vue XAML = page morte.
                //
                // « Manuel » donne le même résultat sans le bug : le service ne démarre PAS tout
                // seul, il ne consomme rien, et Windows le lance uniquement si une page en a besoin.
                Desc = "Met SensorService en démarrage MANUEL (luminosité auto, orientation) : il ne tourne plus de "
                     + "lui-même sur un PC fixe sans capteur, donc le gain est le même qu'en le désactivant. "
                     + "On ne le DÉSACTIVE pas : Windows en a besoin pour afficher la page « Marche/Arrêt » des "
                     + "Paramètres, qui plante sans lui. « Rétablir » le remet en automatique.",
                Apply  = () => Sys.ConfigureService("SensorService", "demand", true, false),
                Revert = () => Sys.ConfigureService("SensorService", "auto", false, true),
                // « Appliqué » = le service ne démarre plus tout seul. Manuel ET désactivé
                // remplissent ce contrat : une machine déjà réglée par une ancienne version d'ONYX
                // (donc désactivée) n'est pas signalée comme dérivée pour autant.
                Check  = () => !Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Services\SensorService", "Start"), 2)
            });

            // ================= LOT SUPPLÉMENTAIRE 7 =================

            list.Add(new Tweak
            {
                Id = "hybrid_sleep_off", Category = Cat.Alim,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Désactiver la veille hybride (mise en veille plus rapide)",
                Desc = "La veille hybride écrit la RAM sur le disque à chaque mise en veille (lent, usure SSD). La désactiver rend la veille immédiate. « Rétablir » la réactive.",
                Apply  = () => Sys.SetPowerValue(SubSleep, "94ac6d29-73ce-41a6-809f-6363ba21b47e", 0, 0),
                Revert = () => Sys.SetPowerValue(SubSleep, "94ac6d29-73ce-41a6-809f-6363ba21b47e", 1, 1),
                Check  = () => Sys.PowerAcEquals(SubSleep, "94ac6d29-73ce-41a6-809f-6363ba21b47e", 0)
            });

            list.Add(new Tweak
            {
                Id = "search_history_off", Category = Cat.Privacy,
                Name = "Ne pas mémoriser l'historique de recherche de l'appareil",
                Desc = "Windows ne garde plus la trace de tes recherches locales. « Rétablir » réactive.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\SearchSettings" },
                Apply  = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsDeviceSearchHistoryEnabled", 0, RegistryValueKind.DWord),
                Revert = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsDeviceSearchHistoryEnabled", 1, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsDeviceSearchHistoryEnabled"), 0)
            });

            list.Add(new Tweak
            {
                Id = "snap_assist_off", Category = Cat.Rapidite,
                Risque = Risque.Fonction,
                Name = "Désactiver les suggestions d'ancrage de fenêtres (Snap flyout)",
                Desc = "Retire le petit menu de dispositions qui apparaît au survol du bouton agrandir. « Rétablir » le remet.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced" },
                Apply  = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "EnableSnapAssistFlyout", 0, RegistryValueKind.DWord),
                Revert = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "EnableSnapAssistFlyout", 1, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "EnableSnapAssistFlyout"), 0)
            });

            list.Add(new Tweak
            {
                Id = "wcncsvc_off", Category = Cat.Services,
                Risque = Risque.Fonction,
                Name = "Désactiver Windows Connect Now (wcncsvc)",
                Desc = "Coupe un service de configuration sans fil hérité (WPS), rarement utile. « Rétablir » le remet à la demande.",
                Apply  = () => Sys.ConfigureService("wcncsvc", "disabled", true, false),
                Revert = () => Sys.ConfigureService("wcncsvc", "demand", false, false),
                Check  = () => Sys.ServiceDisabled("wcncsvc")
            });

            list.Add(new Tweak
            {
                Id = "dot3svc_off", Category = Cat.Services,
                Risque = Risque.Fonction,
                Name = "Désactiver l'authentification filaire 802.1X (dot3svc)",
                Desc = "Coupe le service d'authentification réseau filaire (802.1X), inutile hors entreprise. « Rétablir » le remet à la demande.",
                Apply  = () => Sys.ConfigureService("dot3svc", "disabled", true, false),
                Revert = () => Sys.ConfigureService("dot3svc", "demand", false, false),
                Check  = () => Sys.ServiceDisabled("dot3svc")
            });

            list.Add(new Tweak
            {
                Id = "wfds_off", Category = Cat.Services,
                Risque = Risque.Fonction,
                Name = "Désactiver les services Wi-Fi Direct (WFDSConMgrSvc)",
                Desc = "Coupe le gestionnaire Wi-Fi Direct (partage sans fil pair-à-pair). À laisser si tu utilises Miracast/impression Wi-Fi Direct. « Rétablir » le remet à la demande.",
                Apply  = () => Sys.ConfigureService("WFDSConMgrSvc", "disabled", true, false),
                Revert = () => Sys.ConfigureService("WFDSConMgrSvc", "demand", false, false),
                Check  = () => Sys.ServiceDisabled("WFDSConMgrSvc")
            });

            list.Add(new Tweak
            {
                Id = "diag_collector_off", Category = Cat.Services,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Désactiver le collecteur de diagnostics Microsoft",
                Desc = "Coupe diagnosticshub.standardcollector.service (collecte de traces de diagnostic). « Rétablir » le remet à la demande.",
                Apply  = () => Sys.ConfigureService("diagnosticshub.standardcollector.service", "disabled", true, false),
                Revert = () => Sys.ConfigureService("diagnosticshub.standardcollector.service", "demand", false, false),
                Check  = () => Sys.ServiceDisabled("diagnosticshub.standardcollector.service")
            });

            list.Add(new Tweak
            {
                Id = "displayenhancement_off", Category = Cat.Services,
                Risque = Risque.Fonction,
                Name = "Désactiver le service d'amélioration d'affichage (PC fixe)",
                Desc = "Coupe DisplayEnhancementService (luminosité adaptative / veilleuse). À laisser actif sur un portable. « Rétablir » le remet à la demande.",
                Apply  = () => Sys.ConfigureService("DisplayEnhancementService", "disabled", true, false),
                Revert = () => Sys.ConfigureService("DisplayEnhancementService", "demand", false, false),
                Check  = () => Sys.ServiceDisabled("DisplayEnhancementService")
            });

            // ================= LOT CIBLÉ (impact réel) =================

            list.Add(new Tweak
            {
                Id = "gamedvr_policy_off", Category = Cat.Gpu, Esport = !X3DDeuxCcd.Value,
                Risque = Risque.Fonction,
                Name = "Désactiver GameDVR par stratégie (verrou machine)",
                Desc = "Force GameDVR à OFF au niveau machine (stratégie), en plus du réglage utilisateur : certains jeux/MAJ réactivent GameDVR côté utilisateur, ceci l'empêche. Gain de FPS et moins d'overhead de capture. « Rétablir » lève la stratégie." + (X3DDeuxCcd.Value ? NoteX3DGameBar : ""),
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\Microsoft\Windows\GameDVR" },
                Apply  = () => Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR", 0, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR"), 0)
            });

            list.Add(new Tweak
            {
                Id = "dns_priority", Category = Cat.Reseau, Reboot = true,
                Name = "Prioriser la résolution locale des noms (même ordre que Windows)",
                Desc = "Baisse les quatre priorités de résolution des noms en gardant leur ordre d'origine (cache, hosts, DNS, NetBIOS) : aucun gain attendu. « Rétablir » remet les priorités Windows.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Services\Tcpip\ServiceProvider" },
                Apply = () =>
                {
                    Sys.SetMachine(@"SYSTEM\CurrentControlSet\Services\Tcpip\ServiceProvider", "LocalPriority", 4, RegistryValueKind.DWord);
                    Sys.SetMachine(@"SYSTEM\CurrentControlSet\Services\Tcpip\ServiceProvider", "HostsPriority", 5, RegistryValueKind.DWord);
                    Sys.SetMachine(@"SYSTEM\CurrentControlSet\Services\Tcpip\ServiceProvider", "DnsPriority", 6, RegistryValueKind.DWord);
                    Sys.SetMachine(@"SYSTEM\CurrentControlSet\Services\Tcpip\ServiceProvider", "NetbtPriority", 7, RegistryValueKind.DWord);
                },
                Revert = () =>
                {
                    Sys.SetMachine(@"SYSTEM\CurrentControlSet\Services\Tcpip\ServiceProvider", "LocalPriority", 499, RegistryValueKind.DWord);
                    Sys.SetMachine(@"SYSTEM\CurrentControlSet\Services\Tcpip\ServiceProvider", "HostsPriority", 500, RegistryValueKind.DWord);
                    Sys.SetMachine(@"SYSTEM\CurrentControlSet\Services\Tcpip\ServiceProvider", "DnsPriority", 2000, RegistryValueKind.DWord);
                    Sys.SetMachine(@"SYSTEM\CurrentControlSet\Services\Tcpip\ServiceProvider", "NetbtPriority", 2001, RegistryValueKind.DWord);
                },
                Check = () => Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Services\Tcpip\ServiceProvider", "LocalPriority"), 4)
            });

            list.Add(new Tweak
            {
                Id = "edge_startup_boost_off", Category = Cat.Rapidite, Recommended = true, Esport = true,
                Name = "Désactiver le « démarrage rapide » d'Edge (Startup Boost)",
                Desc = "Edge ne se pré-lance plus en arrière-plan à l'ouverture de session : RAM et CPU libérés au démarrage. « Rétablir » réactive.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\Microsoft\Edge" },
                Apply  = () => Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Edge", "StartupBoostEnabled", 0, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Edge", "StartupBoostEnabled"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Edge", "StartupBoostEnabled"), 0)
            });

            list.Add(new Tweak
            {
                Id = "remote_assistance_off", Category = Cat.Services, Recommended = true,
                Risque = Risque.Fonction,
                Name = "Désactiver l'Assistance à distance (surface d'attaque)",
                Desc = "Empêche les invitations d'assistance à distance entrantes. Recommandé pour un PC personnel. « Rétablir » la réautorise.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Control\Remote Assistance" },
                Apply  = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control\Remote Assistance", "fAllowToGetHelp", 0, RegistryValueKind.DWord),
                Revert = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control\Remote Assistance", "fAllowToGetHelp", 1, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Control\Remote Assistance", "fAllowToGetHelp"), 0)
            });

            list.Add(new Tweak
            {
                Id = "modern_standby_off", Category = Cat.Alim, Reboot = true,
                Name = "Forcer la veille S3 classique (corrige la veille moderne)",
                Desc = "Désactive la « veille moderne » (S0) au profit de la veille S3 : corrige la décharge de batterie en veille et les réveils intempestifs sur les machines où S0 est mal géré. « Rétablir » remet la veille moderne. Avancé.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Control\Power" },
                Apply  = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control\Power", "PlatformAoAcOverride", 0, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SYSTEM\CurrentControlSet\Control\Power", "PlatformAoAcOverride"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Control\Power", "PlatformAoAcOverride"), 0)
            });

            // ================= OBJECTIF 500 FPS =================

            list.Add(new Tweak
            {
                Id = "mmcss_no_lazy", Category = Cat.Systeme,
                Name = "MMCSS : désactiver le mode paresseux (NoLazyMode)",
                Desc = "Empêche le planificateur multimédia de regrouper ses réveils pour économiser l'énergie : il reste réactif en continu pendant le jeu. Aucun gain mesuré n'a été publié. Expérimental, réversible.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile" },
                Apply  = () => Sys.SetMachine(MMKey, "NoLazyMode", 1, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(MMKey, "NoLazyMode"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(MMKey, "NoLazyMode"), 1)
            });

            list.Add(new Tweak
            {
                Id = "games_cpu_priority_high", Category = Cat.Systeme, Esport = true,
                Name = "Priorité CPU « Haute » pour les jeux compétitifs (CS2, OW2, Valorant…)",
                Desc = "Windows lance ces jeux en priorité processeur Haute (PerfOptions, mécanisme officiel — aucune injection, compatible anti-cheat) : quand le processeur sature, le jeu passe devant les tâches de fond. Utile seulement si d'autres programmes chargent le processeur pendant la partie ; aucun effet attendu quand c'est la carte graphique qui limite. Contrepartie : un jeu qui prend tout le processeur peut faire attendre le reste (voix, enregistrement). Réversible.",
                BackupKeys = new[] { @"HKLM\" + GameScan.IfeoKey },
                Apply = () =>
                {
                    foreach (string exe in GameScan.PriorityExes())
                        Sys.SetMachine(GameScan.IfeoKey + "\\" + exe + "\\PerfOptions", "CpuPriorityClass", 3, RegistryValueKind.DWord);
                },
                Revert = () =>
                {
                    foreach (string exe in GameScan.PriorityExes())
                        Sys.DelMachine(GameScan.IfeoKey + "\\" + exe + "\\PerfOptions", "CpuPriorityClass");
                },
                Check = () =>
                {
                    foreach (string exe in GameScan.PriorityExes())
                        if (!Sys.IntEquals(Sys.GetMachine(GameScan.IfeoKey + "\\" + exe + "\\PerfOptions", "CpuPriorityClass"), 3))
                            return false;
                    return true;
                }
            });

            // ================= LOT v10.8 =================

            list.Add(new Tweak
            {
                Id = "telemetry_tasks_off", Category = Cat.Services, Recommended = true, Esport = true,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Désactiver les tâches planifiées de télémétrie (Compatibility Appraiser…)",
                Desc = "Coupe les tâches Windows qui analysent le PC en arrière-plan (Microsoft Compatibility Appraiser, CEIP, DiskDiagnostic) : gros pics disque/CPU au repos en moins. « Rétablir » les réactive.",
                Apply = () => { foreach (string t in TelemetryTasks) Sys.SetScheduledTask(t, false); },
                Revert = () => { foreach (string t in TelemetryTasks) Sys.SetScheduledTask(t, true); },
                Check = () => Sys.ScheduledTaskDisabled(TelemetryTasks[0]) == true
            });

            list.Add(new Tweak
            {
                Id = "restart_apps_off", Category = Cat.Rapidite, Recommended = true, Esport = true,
                Name = "Ne pas relancer les applications à l'ouverture de session",
                Desc = "Windows ne rouvre plus automatiquement les applis de la session précédente : ouverture de session plus rapide et plus propre avant de jouer. « Rétablir » remet le comportement Windows.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows NT\CurrentVersion\Winlogon" },
                Apply  = () => Sys.SetUser(@"Software\Microsoft\Windows NT\CurrentVersion\Winlogon", "RestartApps", 0, RegistryValueKind.DWord),
                Revert = () => Sys.DelUser(@"Software\Microsoft\Windows NT\CurrentVersion\Winlogon", "RestartApps"),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows NT\CurrentVersion\Winlogon", "RestartApps"), 0)
            });

            list.Add(new Tweak
            {
                Id = "recall_off", Category = Cat.Privacy, Recommended = true, Esport = true,
                Risque = Risque.Fonction,
                Name = "Désactiver Windows Recall / analyse IA des captures (Windows 11 24H2+)",
                Desc = "Empêche Recall de capturer et d'analyser l'écran en continu (disque, CPU et confidentialité). Sans effet si Recall est absent du PC. « Rétablir » retire la politique.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsAI" },
                Apply  = () => Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis", 1, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis"), 1)
            });

            list.Add(new Tweak
            {
                Id = "typing_insights_off", Category = Cat.Privacy, Recommended = true,
                Name = "Désactiver les suggestions de frappe basées sur l'analyse (Typing Insights)",
                Desc = "Windows n'analyse plus ta frappe pour ses statistiques et suggestions. « Rétablir » réactive.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Input\Settings" },
                Apply  = () => Sys.SetUser(@"Software\Microsoft\Input\Settings", "InsightsEnabled", 0, RegistryValueKind.DWord),
                Revert = () => Sys.DelUser(@"Software\Microsoft\Input\Settings", "InsightsEnabled"),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Input\Settings", "InsightsEnabled"), 0)
            });

            list.Add(new Tweak
            {
                Id = "onedrive_autostart_off", Category = Cat.Services,
                Risque = Risque.Fonction,
                Name = "Empêcher OneDrive de démarrer avec Windows (si tu ne t'en sers pas)",
                Desc = "Retire OneDrive du démarrage automatique : RAM et réseau libérés. Ne désinstalle rien — OneDrive reste lançable à la main ; la synchro ne tourne plus en fond. « Rétablir » remet le démarrage automatique.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\Run" },
                Apply = () => Sys.DelUser(@"Software\Microsoft\Windows\CurrentVersion\Run", "OneDrive"),
                Revert = () =>
                {
                    string exe = Environment.ExpandEnvironmentVariables(@"%LocalAppData%\Microsoft\OneDrive\OneDrive.exe");
                    if (System.IO.File.Exists(exe))
                        Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Run", "OneDrive",
                            "\"" + exe + "\" /background", RegistryValueKind.String);
                },
                Check = () => Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\Run", "OneDrive") == null
            });

            list.Add(new Tweak
            {
                Id = "pca_off", Category = Cat.Services,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Désactiver l'Assistant Compatibilité des programmes (PcaSvc)",
                Desc = "Coupe le service qui surveille chaque lancement d'application pour détecter les problèmes de compatibilité. Un service de fond en moins ; à éviter si tu installes souvent de très vieux logiciels. Réversible.",
                Apply  = () => Sys.ConfigureService("PcaSvc", "disabled", true, false),
                Revert = () => Sys.ConfigureService("PcaSvc", "demand", false, false),
                Check  = () => Sys.ServiceDisabled("PcaSvc")
            });

            list.Add(new Tweak
            {
                Id = "toast_notifications_off", Category = Cat.Rapidite,
                Risque = Risque.Fonction,
                Name = "Désactiver les notifications (bulles) — plus d'interruptions en jeu",
                Desc = "Coupe les notifications « toast » de Windows : plus de bulle qui vole le focus ou provoque une micro-saccade en pleine partie. « Rétablir » les réactive. (Les notifications restent visibles dans le centre de notifications.)",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\PushNotifications" },
                Apply  = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\PushNotifications", "ToastEnabled", 0, RegistryValueKind.DWord),
                Revert = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\PushNotifications", "ToastEnabled", 1, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\PushNotifications", "ToastEnabled"), 0)
            });

            // Menu contextuel classique de Windows 11 (pack CAPET « OPTI W11 », .reg vérifié) :
            // clé CLSID à InprocServer32 vide → clic droit complet façon Windows 10.
            list.Add(new Tweak
            {
                Id = "classic_context_menu", Category = Cat.Rapidite, Recommended = true,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Menu clic droit classique (fin de « Afficher plus d'options »)",
                Desc = "Restaure le menu contextuel COMPLET de Windows 10 au clic droit : toutes les entrées "
                     + "directement, sans passer par « Afficher plus d'options ». Prend effet après un "
                     + "redémarrage de l'Explorateur (Gestionnaire des tâches → « Redémarrer l'Explorateur », "
                     + "ou déconnexion/reconnexion). « Rétablir » remet le menu réduit de Windows 11.",
                BackupKeys = new[] { @"HKCU\Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}" },
                Apply  = () => Sys.SetUser(@"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32", "", "", RegistryValueKind.String),
                Revert = () => Sys.DelUserSubKeyTree(@"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}"),
                Check  = () => Sys.UserKeyExists(@"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32")
            });

            // Filtre de netteté NVIDIA « ancien » (cadeau CAPET, .reg vérifié) : force l'ancien
            // filtre Freestyle Sharpen via nvlddmkm\FTS\EnableGR535=0. NVIDIA uniquement.
            list.Add(new Tweak
            {
                Id = "nvidia_sharpen_old", Category = Cat.Gpu, Reboot = true,
                Name = "Filtre de netteté NVIDIA « ancien » (Freestyle Sharpen, préféré en compétitif)",
                Desc = "Force l'ANCIEN filtre de netteté NVIDIA (Freestyle « Netteté ») : image plus nette et "
                     + "moins floue que le nouveau filtre, apprécié sur les jeux compétitifs (Valorant, CS…). "
                     + "NVIDIA uniquement — sans effet sur un GPU AMD/Intel. Prend effet après redémarrage. "
                     + "« Rétablir » remet le nouveau filtre par défaut.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Services\nvlddmkm\FTS" },
                Apply  = () => { if (Sys.MachineKeyExists(@"SYSTEM\CurrentControlSet\Services\nvlddmkm")) Sys.SetMachine(@"SYSTEM\CurrentControlSet\Services\nvlddmkm\FTS", "EnableGR535", 0, RegistryValueKind.DWord); },
                Revert = () => { if (Sys.MachineKeyExists(@"SYSTEM\CurrentControlSet\Services\nvlddmkm")) Sys.SetMachine(@"SYSTEM\CurrentControlSet\Services\nvlddmkm\FTS", "EnableGR535", 1, RegistryValueKind.DWord); },
                Check  = () => Sys.MachineKeyExists(@"SYSTEM\CurrentControlSet\Services\nvlddmkm") ? (bool?)Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Services\nvlddmkm\FTS", "EnableGR535"), 0) : null
            });

            list.Add(new Tweak
            {
                Id = "start_recommendations_off", Category = Cat.Rapidite,
                Risque = Risque.Fonction,
                Name = "Masquer les recommandations du menu Démarrer (fichiers/applis suggérés)",
                Desc = "Retire la section « Recommandé » du menu Démarrer de Windows 11 (fichiers récents et applications suggérées) : menu plus net qui s'ouvre sans fouiller ton historique. « Rétablir » remet l'affichage par défaut.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced" },
                Apply = () =>
                {
                    Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_IrisRecommendations", 0, RegistryValueKind.DWord);
                    Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_TrackDocs", 0, RegistryValueKind.DWord);
                },
                Revert = () =>
                {
                    Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_IrisRecommendations", 1, RegistryValueKind.DWord);
                    Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_TrackDocs", 1, RegistryValueKind.DWord);
                },
                Check = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_IrisRecommendations"), 0)
            });

            list.Add(new Tweak
            {
                Id = "store_open_with_off", Category = Cat.Rapidite,
                Name = "Ne plus proposer « Rechercher dans le Store » pour ouvrir un fichier",
                Desc = "Fichier à l'extension inconnue : Windows n'ouvre plus le Microsoft Store et la fenêtre « Ouvrir avec » va droit à la liste de tes applications. « Rétablir » remet le comportement par défaut.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\Microsoft\Windows\Explorer" },
                Apply  = () => Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Windows\Explorer", "NoUseStoreOpenWith", 1, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Windows\Explorer", "NoUseStoreOpenWith"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Windows\Explorer", "NoUseStoreOpenWith"), 1)
            });

            list.Add(new Tweak
            {
                Id = "tcp_ctcp", Category = Cat.Reseau,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Contrôle de congestion TCP « CTCP » (ancien algorithme de Windows)",
                Desc = "Remplace CUBIC, l'algorithme par défaut de Windows, par CTCP, l'ancien. Aucune mesure ne montre un gain en jeu, et la plupart des jeux en ligne utilisent l'UDP, que ce réglage ne touche pas. « Rétablir » remet CUBIC.",
                Apply  = () => Sys.RunThrow(Sys.Sys32("netsh.exe"), "interface tcp set supplemental template=internet congestionprovider=ctcp", "Activation de CTCP"),
                Revert = () => Sys.RunThrow(Sys.Sys32("netsh.exe"), "interface tcp set supplemental template=internet congestionprovider=cubic", "Retour à CUBIC"),
                Check  = () => Sys.CongestionCtcp()
            });

            list.Add(new Tweak
            {
                Id = "amd_ulps_off", Category = Cat.Gpu, Reboot = true,
                Name = "Désactiver l'ULPS des GPU AMD (micro-latences de réveil)",
                Desc = "Coupe l'Ultra Low Power State des cartes AMD/Radeon : le GPU ne s'endort plus en profondeur, ce qui évite stutters et réveils lents (surtout en multi-GPU). Sans effet s'il n'y a pas de GPU AMD ; sur portable, l'économie d'énergie diminue. « Rétablir » réactive l'ULPS.",
                Apply  = () => Sys.SetAmdUlps(true),
                Revert = () => Sys.SetAmdUlps(false),
                Check  = () => Sys.AmdUlpsDisabled()
            });

            // ---- Issus du kit CAPET (TUTO 2 + filtres) : réversibles, hors presets ----
            list.Add(new Tweak
            {
                Id = "fast_close", Category = Cat.Rapidite,
                Risque = Risque.Fonction,
                Name = "Fermetures et menus plus rapides (délais Windows raccourcis)",
                Desc = "Menus sans délai (0 ms au lieu de 400) et arrêt du PC plus rapide : les applis qui ne répondent "
                     + "pas sont fermées après 1-2 s au lieu de 5-20. ATTENTION : à l'arrêt, Windows peut fermer d'office "
                     + "une appli avec du travail non enregistré (AutoEndTasks). « Rétablir » remet les valeurs par défaut. Windows 11 26H2 ne lit ni AutoEndTasks ni WaitToKillAppTimeout : les autres valeurs y agissent.",
                BackupKeys = new[] { @"HKCU\Control Panel\Desktop", @"HKLM\SYSTEM\CurrentControlSet\Control" },
                Apply = () =>
                {
                    Sys.SetUser(@"Control Panel\Desktop", "AutoEndTasks", "1", RegistryValueKind.String);
                    Sys.SetUser(@"Control Panel\Desktop", "HungAppTimeout", "1000", RegistryValueKind.String);
                    Sys.SetUser(@"Control Panel\Desktop", "WaitToKillAppTimeout", "2000", RegistryValueKind.String);
                    Sys.SetUser(@"Control Panel\Desktop", "MenuShowDelay", "0", RegistryValueKind.String);
                    Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control", "WaitToKillServiceTimeout", "2000", RegistryValueKind.String);
                },
                Revert = () =>
                {
                    Sys.SetUser(@"Control Panel\Desktop", "AutoEndTasks", "0", RegistryValueKind.String);
                    Sys.DelUser(@"Control Panel\Desktop", "HungAppTimeout");
                    Sys.SetUser(@"Control Panel\Desktop", "WaitToKillAppTimeout", "20000", RegistryValueKind.String);
                    Sys.SetUser(@"Control Panel\Desktop", "MenuShowDelay", "400", RegistryValueKind.String);
                    Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control", "WaitToKillServiceTimeout", "5000", RegistryValueKind.String);
                },
                // Idem : le délai de menu est en ruche utilisateur, le délai des services en ruche
                // machine. Les deux ou rien.
                // « 8 » : valeur posée jusqu'à la 16.21, avant l'accord avec « Menus instantanés ».
                Check = () => (Sys.StrEquals(Sys.GetUser(@"Control Panel\Desktop", "MenuShowDelay"), "0")
                               || Sys.StrEquals(Sys.GetUser(@"Control Panel\Desktop", "MenuShowDelay"), "8"))
                           && Sys.StrEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Control", "WaitToKillServiceTimeout"), "2000")
            });

            list.Add(new Tweak
            {
                Id = "driver_search_off", Category = Cat.Gpu,
                Risque = Risque.Securite,
                Name = "Empêcher Windows Update d'écraser tes pilotes",
                Desc = "Windows Update remplace parfois ton pilote GPU fraîchement installé par une version à lui (souvent "
                     + "plus vieille) — la cause classique du pilote qui « revient tout seul » après un nettoyage DDU. Ce "
                     + "réglage lui interdit d'installer des pilotes : tu les mets à jour toi-même (NVIDIA/AMD/Intel). "
                     + "« Rétablir » réautorise Windows Update à le faire.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\DriverSearching" },
                Apply  = () => Sys.SetMachine(@"SOFTWARE\Microsoft\Windows\CurrentVersion\DriverSearching", "SearchOrderConfig", 0, RegistryValueKind.DWord),
                Revert = () => Sys.SetMachine(@"SOFTWARE\Microsoft\Windows\CurrentVersion\DriverSearching", "SearchOrderConfig", 1, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Microsoft\Windows\CurrentVersion\DriverSearching", "SearchOrderConfig"), 0)
            });

            list.Add(new Tweak
            {
                Id = "nv_sharpen_legacy", Category = Cat.Gpu, Reboot = true,
                Name = "NVIDIA : retrouver l'ancien filtre de netteté (sharpen)",
                Desc = "Ramène l'ancien filtre « Image Sharpening » du panneau NVIDIA (réglage de netteté par jeu, léger). "
                     + "Réglage communautaire connu (EnableGR535). Cartes NVIDIA uniquement ; prend effet après "
                     + "redémarrage. « Rétablir » remet le comportement récent du pilote.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Services\nvlddmkm\FTS" },
                Apply  = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Services\nvlddmkm\FTS", "EnableGR535", 0, RegistryValueKind.DWord),
                Revert = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Services\nvlddmkm\FTS", "EnableGR535", 1, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Services\nvlddmkm\FTS", "EnableGR535"), 0)
            });

            // ---- Services CAPET supplémentaires (non-recommandés, hors presets, avertissement) ----
            list.Add(new Tweak
            {
                Id = "dps_off", Category = Cat.Services,
                Risque = Risque.Fonction,
                Name = "⚠ Désactiver le service Diagnostic Policy (DPS)",
                Desc = "RISQUÉ : coupe le service de diagnostic Windows. Un service de fond en moins, MAIS le "
                     + "dépannage réseau automatique de Windows cesse de fonctionner. À éviter si tu utilises "
                     + "le diagnostic Windows. « Rétablir » le remet en démarrage automatique.",
                Apply  = () => Sys.ConfigureService("DPS", "disabled", true, false),
                Revert = () => Sys.ConfigureService("DPS", "auto", false, true),
                Check  = () => Sys.ServiceDisabled("DPS")
            });

            list.Add(new Tweak
            {
                Id = "rmsvc_off", Category = Cat.Services,
                Risque = Risque.Fonction,
                Name = "⚠ Désactiver le service Radio Management (RmSvc)",
                Desc = "RISQUÉ : coupe la gestion des radios. Sur un PORTABLE, peut casser le Wi-Fi, le Bluetooth "
                     + "ou le mode Avion. À n'activer que sur un PC fixe sans Wi-Fi/BT. « Rétablir » le remet en "
                     + "démarrage manuel (à la demande).",
                Apply  = () => Sys.ConfigureService("RmSvc", "disabled", true, false),
                Revert = () => Sys.ConfigureService("RmSvc", "demand", false, false),
                Check  = () => Sys.ServiceDisabled("RmSvc")
            });

            // ---- Compléments du pack CAPET (TUTO 2/3) non encore couverts ----
            list.Add(new Tweak
            {
                Id = "background_apps_policy", Category = Cat.Services,
                Risque = Risque.Fonction,
                Name = "Forcer l'arrêt des applications en arrière-plan (stratégie Windows 11)",
                Desc = "Complète « applications en arrière-plan » par la stratégie MACHINE de Windows 11 "
                     + "(LetAppsRunInBackground) + le nouvel interrupteur de recherche : les applis du Store ne "
                     + "tournent plus en fond, même après une mise à jour qui réactive le réglage par utilisateur. "
                     + "Peut bloquer la boutique ou la connexion d'un jeu Store ou Game Pass. « Rétablir » enlève la stratégie.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\Microsoft\Windows\AppPrivacy",
                                     @"HKCU\Software\Microsoft\Windows\CurrentVersion\Search" },
                Apply = () =>
                {
                    Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsRunInBackground", 2, RegistryValueKind.DWord);
                    Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Search", "BackgroundAppGlobalToggle", 0, RegistryValueKind.DWord);
                },
                Revert = () =>
                {
                    Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsRunInBackground");
                    Sys.DelUser(@"Software\Microsoft\Windows\CurrentVersion\Search", "BackgroundAppGlobalToggle");
                },
                // La stratégie (machine) ET l'interrupteur global (utilisateur) : Windows regarde
                // les deux, et l'un sans l'autre laisse des applications tourner en fond.
                Check = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsRunInBackground"), 2)
                           && Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\Search", "BackgroundAppGlobalToggle"), 0)
            });

            list.Add(new Tweak
            {
                Id = "mouse_markc_curve", Category = Cat.Souris, Recommended = true, Esport = true,
                Name = "Courbe de souris 1:1 (fix MarkC, zéro accélération résiduelle)",
                Desc = "Complète « désactiver l'accélération » avec les courbes SmoothMouse 1:1 de MarkC : déplacement "
                     + "strictement proportionnel, sans la moindre accélération résiduelle de Windows. Prisé pour la visée. "
                     + "« Rétablir » remet les courbes par défaut de Windows. Prend effet à la prochaine ouverture de session.",
                BackupKeys = new[] { @"HKCU\Control Panel\Mouse" },
                Apply = () =>
                {
                    Sys.SetUser(@"Control Panel\Mouse", "SmoothMouseXCurve", MarkCX_1to1, RegistryValueKind.Binary);
                    Sys.SetUser(@"Control Panel\Mouse", "SmoothMouseYCurve", MarkCY_1to1, RegistryValueKind.Binary);
                },
                Revert = () =>
                {
                    Sys.SetUser(@"Control Panel\Mouse", "SmoothMouseXCurve", MarkCX_Default, RegistryValueKind.Binary);
                    Sys.SetUser(@"Control Panel\Mouse", "SmoothMouseYCurve", MarkCY_Default, RegistryValueKind.Binary);
                },
                Check = () =>
                {
                    byte[] v = Sys.GetUser(@"Control Panel\Mouse", "SmoothMouseXCurve") as byte[];
                    if (v == null || v.Length <= 8) return null;   // valeur absente = indéterminé
                    return v[8] == 0xC0;                           // 0xC0 = courbe 1:1 MarkC ; 0x15 = défaut Windows
                }
            });

            // ---- v15.29 : réglages qui manquaient encore (tous réversibles, hors presets sauf mention) ----
            list.Add(new Tweak
            {
                Id = "tcp_wsd_off", Category = Cat.Reseau,
                Name = "Fenêtre TCP : arrêter les « heuristiques » qui brident le débit",
                Desc = "Windows peut réduire tout seul la fenêtre de réception TCP quand il croit détecter un équipement capricieux — résultat : des téléchargements qui plafonnent sans raison. Ce réglage (EnableWsd) coupe cette devinette et laisse le réglage automatique normal faire son travail. Microsoft précise que cette option n'est plus utilisée par les versions récentes de Windows. « Rétablir » remet le comportement d'origine.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters" },
                Apply  = () => Sys.SetMachine(TcpipKey, "EnableWsd", 0, RegistryValueKind.DWord),
                Revert = () => Sys.SetMachine(TcpipKey, "EnableWsd", 1, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetMachine(TcpipKey, "EnableWsd"), 0)
            });

            list.Add(new Tweak
            {
                Id = "netbios_off", Category = Cat.Reseau, Esport = true, Reboot = true,
                Risque = Risque.Fonction,
                Name = "Désactiver NetBIOS sur TCP/IP (diffusions parasites en moins)",
                Desc = "NetBIOS est un mécanisme de nommage des années 90 que Windows garde actif : il envoie régulièrement des diffusions sur le réseau local et expose un service de plus. Le couper allège le trafic local et réduit la surface d'attaque. À laisser actif si tu utilises des partages de fichiers très anciens (NAS ou imprimante d'avant Windows 7) qui refusent de s'afficher sans lui. « Rétablir » remet le réglage par défaut (décidé par le DHCP).",
                Apply  = () => Sys.SetNetbios(true),
                Revert = () => Sys.SetNetbios(false),
                Check  = () => Sys.NetbiosDisabled()
            });

            list.Add(new Tweak
            {
                Id = "mem_compression_off", Category = Cat.Systeme, Reboot = true,
                Risque = Risque.AnnulationNonGarantie,
                Name = "Désactiver la compression mémoire (PC avec beaucoup de RAM)",
                Desc = "Windows compresse les pages mémoire inactives pour éviter d'écrire sur le disque : c'est un excellent compromis… quand la RAM manque. Avec 16 Go ou plus, cette compression coûte du CPU (pics pendant les chargements) pour un bénéfice quasi nul. À ÉVITER en dessous de 16 Go : sans elle, Windows ira écrire sur le disque, ce qui est bien plus lent. Hors presets : à cocher en connaissance de cause. « Rétablir » réactive la compression.",
                Apply  = () => Sys.SetMemoryCompression(false),
                Revert = () => Sys.SetMemoryCompression(true),
                Check  = () => Sys.MemoryCompressionDisabled()
            });

            list.Add(new Tweak
            {
                Id = "etw_diagtrack_off", Category = Cat.Privacy, Esport = true,
                Name = "Couper la session d'enregistrement permanente de télémétrie (ETW)",
                Desc = "Windows démarre au boot une session de traçage (AutoLogger « Diagtrack-Listener ») qui écrit en continu l'activité du système sur le disque, même quand le service de télémétrie est arrêté. La couper supprime ces écritures de fond — utile pendant le jeu et pour la durée de vie d'un SSD. Aucun impact sur les mises à jour ni sur le fonctionnement de Windows. « Rétablir » relance la session.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Control\WMI\Autologger\AutoLogger-Diagtrack-Listener" },
                Apply  = () => Sys.SetMachine(DiagtrackAutologger, "Start", 0, RegistryValueKind.DWord),
                Revert = () => Sys.SetMachine(DiagtrackAutologger, "Start", 1, RegistryValueKind.DWord),
                // Clé absente (supprimée par Windows ou un autre outil) : la session ne démarre
                // plus, le réglage est acquis. Avant, il ressortait « à appliquer » à chaque preuve.
                Check  = () => EtatReglage.AutologgerCoupe(Sys.MachineKeyExists(DiagtrackAutologger), Sys.GetMachine(DiagtrackAutologger, "Start"))
            });

            list.Add(new Tweak
            {
                Id = "tdr_delay", Category = Cat.Gpu, Reboot = true,
                Name = "Laisser plus de temps au GPU avant « le pilote ne répond plus »",
                Desc = "Quand le GPU met plus de 2 secondes à répondre, Windows réinitialise le pilote : c'est l'écran noir suivi de « dispositif de rendu perdu » qui tue la partie. Ce réglage porte le délai à 10 secondes, ce qui évite les réinitialisations abusives sur les scènes très lourdes ou pendant la compilation des shaders. HONNÊTEMENT : ça ne RÉPARE rien — si les crashs viennent d'un overclock instable, d'une surchauffe ou d'un pilote abîmé, il faut traiter la cause (panneaux Températures et Bibliothèques). Hors presets. « Rétablir » remet le délai standard.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Control\GraphicsDrivers" },
                Apply  = () => Sys.SetMachine(GfxDriversKey, "TdrDelay", 10, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(GfxDriversKey, "TdrDelay"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(GfxDriversKey, "TdrDelay"), 10)
            });

            // ---- v15.30 : spécial liens 4G/5G (box mobile, partage de connexion) ----
            // Ces réglages ne sont PAS dans les presets : ils n'ont de sens que sur un accès
            // mobile (ou en IPv4 partagée). Sur fibre/ADSL, ils n'apportent rien.
            list.Add(new Tweak
            {
                Id = "tcp_bbr2", Category = Cat.Reseau,
                Risque = Risque.AnnulationNonGarantie,
                Preuve = NiveauPreuve.NonMesure,
                Name = "5G/4G : contrôle de congestion BBR2 (au lieu de CUBIC)",
                Desc = "CUBIC, l'algorithme par défaut de Windows, interprète toute perte de paquet comme un embouteillage et casse son débit — or sur un lien RADIO, des paquets se perdent sans qu'il y ait le moindre embouteillage. BBR2 raisonne en débit et en temps de trajet plutôt qu'en pertes : sur une box 4G/5G, il tient un débit bien plus stable et remplit moins les files d'attente (donc moins de bufferbloat). Inutile sur fibre/ADSL, où CUBIC fait très bien l'affaire. Demande Windows 11 22H2 ou plus récent ; si ta version ne connaît pas BBR2, l'application échouera proprement sans rien casser. Défaut signalé par des utilisateurs sous Windows 11 24H2 et 25H2 : les applis qui se parlent en boucle locale se bloquent. Steam peut ne plus afficher de fenêtre et Battle.net dire que son agent dort ; dans ce cas, « Rétablir ». Remplace le réglage « CTCP » (même paramètre). « Rétablir » remet CUBIC. Effet non démontré par une mesure d'ONYX : à garder si ton débit et ton ping, mesurés avant/après sur ta box, le confirment.",
                Apply  = () => Sys.RunThrow(Sys.Sys32("netsh.exe"), "interface tcp set supplemental template=internet congestionprovider=bbr2", "Activation de BBR2"),
                Revert = () => Sys.RunThrow(Sys.Sys32("netsh.exe"), "interface tcp set supplemental template=internet congestionprovider=cubic", "Retour à CUBIC"),
                Check  = () => Sys.CongestionProviderIs("bbr2")
            });

            list.Add(new Tweak
            {
                Id = "ipv6_restore", Category = Cat.Reseau, Reboot = true,
                Name = "IPv4 partagée (CGNAT) : rendre l'IPv6 complète au système",
                Desc = "Sur une box 4G/5G, ton adresse IPv4 est PARTAGÉE avec d'autres abonnés (CGNAT) : aucune redirection de port ne fonctionne et le NAT reste « strict » dans les jeux. L'IPv6, elle, te donne une adresse à toi — c'est la seule sortie propre. Or beaucoup d'« optimiseurs » (et le réglage « tunnels IPv6 » de cette app) écrivent DisabledComponents et brident l'IPv6. Ceci l'efface et rend l'IPv6 entière. Sur un Windows d'origine, il n'y a rien à rétablir. Les deux touchent la MÊME valeur : activer l'un désactive l'autre, c'est normal.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Services\Tcpip6\Parameters" },
                Apply  = () => Sys.DelMachine(Tcpip6Key, "DisabledComponents"),
                // Le journal remet la valeur trouvée. Sans journal, écrire 1 couperait les tunnels d'un PC sain.
                Revert = () => { },
                Check  = () => Sys.GetMachine(Tcpip6Key, "DisabledComponents") == null
                            || Sys.IntEquals(Sys.GetMachine(Tcpip6Key, "DisabledComponents"), 0)
            });

            list.Add(new Tweak
            {
                Id = "teredo_client", Category = Cat.Reseau,
                Risque = Risque.AnnulationNonGarantie,
                Name = "CGNAT : activer Teredo (NAT Xbox / multijoueur derrière IPv4 partagée)",
                Desc = "Les jeux Xbox / PC Game Pass et le multijoueur Microsoft passent par Teredo pour se connecter quand l'adresse IPv4 est partagée. Derrière le CGNAT d'une box 4G/5G, sans Teredo le NAT est annoncé « strict » ou « Teredo impossible » et les parties en groupe échouent. Ceci le remet en mode client. Ne sert à rien sur fibre avec une IPv4 à toi. Inverse exact de l'optimisation « tunnels IPv6 coupés » : les deux ne peuvent pas être actives ensemble. « Rétablir » remet Teredo à l'état par défaut de Windows.",
                Apply  = () => Sys.SetTeredo("client"),
                Revert = () => Sys.SetTeredo("default"),
                Check  = () => Sys.TeredoTypeIs("client")
            });

            list.Add(new Tweak
            {
                Id = "do_bg_bandwidth", Category = Cat.Reseau, Recommended = true, Esport = true,
                Risque = Risque.Securite,
                Name = "Brider les téléchargements Windows en arrière-plan (10 % du débit)",
                Desc = "Windows Update et le Store téléchargent en arrière-plan à pleine vitesse : sur une box 4G/5G — dont la file d'attente sature très vite — cela suffit à faire exploser le ping de toute la maison en pleine partie. Cette stratégie officielle (Delivery Optimization) leur laisse 10 % du débit en arrière-plan : les mises à jour se font quand même, sans écraser le jeu. Utile aussi en ADSL et sur toute connexion partagée à plusieurs. « Rétablir » retire la limite.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization" },
                Apply  = () => Sys.SetMachine(DoPolicyKey, "DOPercentageMaxBackgroundBandwidth", 10, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(DoPolicyKey, "DOPercentageMaxBackgroundBandwidth"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(DoPolicyKey, "DOPercentageMaxBackgroundBandwidth"), 10)
            });

            // ---- Repris de dépôts GitHub (ChrisTitusTech/winutil, Raphire/Win11Debloat) le 25/12/2026 ----
            // Chaque valeur est documentée par l'éditeur, ou marquée « source communautaire » dans sa fiche.
            // Aucun préréglage ne les coche : ils retirent des fonctions ou changent des habitudes.

            list.Add(new Tweak
            {
                Id = "notepad_ai_off", Category = Cat.Privacy,
                Risque = Risque.Fonction,
                Name = "Retirer l'IA du Bloc-notes",
                Desc = "Enlève les fonctions d'IA du Bloc-notes (réécriture, résumé). Stratégie documentée par Microsoft. Inutile si ton Bloc-notes n'affiche pas ces boutons. Aucun effet sur les FPS. « Rétablir » les remet.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\WindowsNotepad" },
                Apply  = () => Sys.SetMachine(@"SOFTWARE\Policies\WindowsNotepad", "DisableAIFeatures", 1, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SOFTWARE\Policies\WindowsNotepad", "DisableAIFeatures"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\WindowsNotepad", "DisableAIFeatures"), 1)
            });

            // policy-csp-windowsai (Microsoft Learn)
            var PaintIa = new Dictionary<string, int> { { "DisableCocreator", 1 }, { "DisableGenerativeFill", 1 }, { "DisableImageCreator", 1 } };
            list.Add(new Tweak
            {
                Id = "paint_ai_off", Category = Cat.Privacy,
                Risque = Risque.Fonction,
                Name = "Retirer l'IA de Paint",
                Desc = "Coupe Cocreator, le remplissage génératif et le créateur d'images de Paint. Documenté par Microsoft pour Pro, Entreprise et Éducation ; rien n'est garanti sur l'édition Famille. Aucun effet sur les FPS. « Rétablir » les remet.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint" },
                Apply  = () => { foreach (var v in PaintIa) Sys.SetMachine(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint", v.Key, v.Value, RegistryValueKind.DWord); },
                Revert = () => { foreach (var v in PaintIa) Sys.DelMachine(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint", v.Key); },
                Check  = () => { foreach (var v in PaintIa) if (!Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint", v.Key), v.Value)) return false; return true; }
            });

            list.Add(new Tweak
            {
                Id = "click_to_do_off", Category = Cat.Privacy,
                Risque = Risque.Fonction,
                Name = "Désactiver « Cliquer pour agir » (Click to Do)",
                Desc = "Coupe l'analyse de l'écran qui propose des actions sur le texte et les images (PC Copilot+). Inutile sur un PC sans cette fonction. Documenté par Microsoft pour Pro, Entreprise et Éducation. « Rétablir » la remet.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsAI" },
                Apply  = () => Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableClickToDo", 1, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableClickToDo"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableClickToDo"), 1)
            });

            // chromium/components/policy : GenAiDefaultSettings 2 = interdit ; modèles locaux 1 = ni téléchargés ni gardés.
            var ChromeIa = new Dictionary<string, int> { { "GenAiDefaultSettings", 2 }, { "GenAILocalFoundationalModelSettings", 1 } };
            list.Add(new Tweak
            {
                Id = "chrome_ia_off", Category = Cat.Rapidite,
                Risque = Risque.Fonction,
                Name = "Google Chrome : couper l'IA et supprimer ses modèles du disque",
                Desc = "Chrome peut télécharger des modèles d'IA sur ton disque (Gemini Nano). GenAILocalFoundationalModelSettings l'interdit et efface ceux déjà là ; GenAiDefaultSettings coupe Gemini, Google Lens et le mode IA. Chrome affichera « Géré par votre organisation ». Inutile sans Chrome. « Rétablir » rend la main à Chrome.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\Google\Chrome" },
                Apply  = () => { foreach (var v in ChromeIa) Sys.SetMachine(@"SOFTWARE\Policies\Google\Chrome", v.Key, v.Value, RegistryValueKind.DWord); },
                Revert = () => { foreach (var v in ChromeIa) Sys.DelMachine(@"SOFTWARE\Policies\Google\Chrome", v.Key); },
                Check  = () => { foreach (var v in ChromeIa) if (!Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Google\Chrome", v.Key), v.Value)) return false; return true; }
            });

            // learn.microsoft.com/deployedge/microsoft-edge-browser-policies : encore prises en charge. Les stratégies
            // obsolètes ou réservées aux comptes Entra, que d'autres outils écrivent encore, sont laissées de côté.
            var EdgeAllege = new Dictionary<string, int>
            {
                { "HubsSidebarEnabled", 0 },
                { "EdgeShoppingAssistantEnabled", 0 },
                { "NewTabPageContentEnabled", 0 },
                { "NewTabPagePrerenderEnabled", 0 },
                { "ShowRecommendationsEnabled", 0 },
                { "PersonalizationReportingEnabled", 0 },
                { "SpotlightExperiencesAndRecommendationsEnabled", 0 },
                { "ShowMicrosoftRewards", 0 },
                { "MicrosoftEdgeInsiderPromotionEnabled", 0 },
            };
            list.Add(new Tweak
            {
                Id = "edge_allege", Category = Cat.Rapidite,
                Risque = Risque.Fonction,
                Name = "Microsoft Edge : retirer barre latérale, achats, actualités et promotions",
                Desc = "Neuf stratégies documentées : barre latérale, assistant d'achat, actualités et préchargement de la page Nouvel onglet, recommandations, personnalisation, Rewards. Limite donnée par Microsoft : si Edge est connecté à un compte Microsoft, seules la personnalisation et les suggestions sont prises en compte. Edge affichera « Géré par votre organisation ». Gain non mesuré. « Rétablir » remet tout.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\Microsoft\Edge" },
                Apply  = () => { foreach (var v in EdgeAllege) Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Edge", v.Key, v.Value, RegistryValueKind.DWord); },
                Revert = () => { foreach (var v in EdgeAllege) Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Edge", v.Key); },
                Check  = () => { foreach (var v in EdgeAllege) if (!Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Edge", v.Key), v.Value)) return false; return true; }
            });

            // brave-core/components/policy : définitions des stratégies de Brave.
            var BraveAllege = new Dictionary<string, int>
            {
                { "BraveRewardsDisabled", 1 }, { "BraveWalletDisabled", 1 }, { "BraveVPNDisabled", 1 },
                { "BraveTalkDisabled", 1 }, { "BraveNewsDisabled", 1 }, { "BraveAIChatEnabled", 0 },
            };
            list.Add(new Tweak
            {
                Id = "brave_allege", Category = Cat.Rapidite,
                Risque = Risque.Fonction,
                Name = "Brave : retirer Rewards, portefeuille crypto, VPN, Talk, News et l'IA",
                Desc = "Pose les stratégies de Brave (dont BraveAIChatEnabled) : le navigateur garde son bloqueur de publicités, sans les modules annexes. Ne le prends pas si tu utilises le portefeuille ou Rewards. Inutile sans Brave. Gain non mesuré. « Rétablir » les remet.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\BraveSoftware\Brave" },
                Apply  = () => { foreach (var v in BraveAllege) Sys.SetMachine(@"SOFTWARE\Policies\BraveSoftware\Brave", v.Key, v.Value, RegistryValueKind.DWord); },
                Revert = () => { foreach (var v in BraveAllege) Sys.DelMachine(@"SOFTWARE\Policies\BraveSoftware\Brave", v.Key); },
                Check  = () => { foreach (var v in BraveAllege) if (!Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\BraveSoftware\Brave", v.Key), v.Value)) return false; return true; }
            });

            list.Add(new Tweak
            {
                Id = "device_apps_off", Category = Cat.Rapidite,
                Risque = Risque.Fonction,
                Name = "Empêcher Windows d'installer seul les applis des périphériques",
                Desc = "Brancher une souris ou un casque peut faire installer l'appli de la marque sans te demander. Cette stratégie documentée par Microsoft bloque ce téléchargement ; les pilotes ne sont pas touchés. Si tu veux l'appli, prends-la sur le site de la marque. « Rétablir » réautorise.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\Microsoft\Windows\Device Metadata" },
                Apply  = () => Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Windows\Device Metadata", "PreventDeviceMetadataFromNetwork", 1, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Windows\Device Metadata", "PreventDeviceMetadataFromNetwork"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Windows\Device Metadata", "PreventDeviceMetadataFromNetwork"), 1)
            });

            list.Add(new Tweak
            {
                Id = "logon_blur_off", Category = Cat.Rapidite,
                Name = "Écran de connexion net (sans flou)",
                Desc = "Retire l'effet de flou derrière le mot de passe. Purement visuel : aucun gain en jeu. « Rétablir » le remet.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Policies\Microsoft\Windows\System" },
                Apply  = () => Sys.SetMachine(@"SOFTWARE\Policies\Microsoft\Windows\System", "DisableAcrylicBackgroundOnLogon", 1, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SOFTWARE\Policies\Microsoft\Windows\System", "DisableAcrylicBackgroundOnLogon"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Policies\Microsoft\Windows\System", "DisableAcrylicBackgroundOnLogon"), 1)
            });

            list.Add(new Tweak
            {
                Id = "verbose_status", Category = Cat.Rapidite,
                Name = "Afficher ce que fait Windows au démarrage et à l'arrêt",
                Desc = "Remplace « Veuillez patienter » par l'étape en cours : utile pour savoir quel service ralentit le démarrage. N'accélère rien par lui-même. « Rétablir » remet les messages courts.",
                BackupKeys = new[] { @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System" },
                Apply  = () => Sys.SetMachine(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "VerboseStatus", 1, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "VerboseStatus"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "VerboseStatus"), 1)
            });

            // support.microsoft.com « Stop error information isn't displayed on the blue screen in Windows »
            list.Add(new Tweak
            {
                Id = "bsod_details", Category = Cat.Systeme, Reboot = true,
                Name = "Écran bleu : afficher les codes détaillés",
                Desc = "Ajoute les quatre paramètres techniques à l'écran d'erreur, pour trouver la cause d'un plantage (overclocking, pilote, mémoire). N'évite aucun plantage. « Rétablir » remet l'écran simple.",
                BackupKeys = new[] { @"HKLM\SYSTEM\CurrentControlSet\Control\CrashControl" },
                Apply  = () => Sys.SetMachine(@"SYSTEM\CurrentControlSet\Control\CrashControl", "DisplayParameters", 1, RegistryValueKind.DWord),
                Revert = () => Sys.DelMachine(@"SYSTEM\CurrentControlSet\Control\CrashControl", "DisplayParameters"),
                Check  = () => Sys.IntEquals(Sys.GetMachine(@"SYSTEM\CurrentControlSet\Control\CrashControl", "DisplayParameters"), 1)
            });

            list.Add(new Tweak
            {
                Id = "alttab_fenetres", Category = Cat.Rapidite,
                Name = "Alt+Tab : seulement les fenêtres, pas les onglets",
                Desc = "Retire les onglets de Microsoft Edge de la liste Alt+Tab : tu retrouves ton jeu plus vite. Inutile si Edge est fermé. Même réglage que Paramètres > Système > Multitâche ; valeur de source communautaire (Win11Debloat). « Rétablir » rend le choix à Windows.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced" },
                Apply  = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "MultiTaskingAltTabFilter", 3, RegistryValueKind.DWord),
                Revert = () => Sys.DelUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "MultiTaskingAltTabFilter"),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "MultiTaskingAltTabFilter"), 3)
            });

            list.Add(new Tweak
            {
                Id = "explorer_type_dossier", Category = Cat.Rapidite,
                Name = "Explorateur : ne plus deviner le type de chaque dossier",
                Desc = "Windows examine le contenu d'un dossier pour choisir un affichage (photos, musique…), ce qui peut faire attendre sur un gros dossier de clips ou de téléchargements. Tous les dossiers prennent l'affichage général. Les dossiers déjà ouverts gardent leur vue. Source communautaire (winutil, Win11Debloat), gain non mesuré. « Rétablir » remet la détection.",
                BackupKeys = new[] { @"HKCU\Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\Bags\AllFolders\Shell" },
                Apply  = () => Sys.SetUser(@"Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\Bags\AllFolders\Shell", "FolderType", "NotSpecified", RegistryValueKind.String),
                Revert = () => Sys.DelUser(@"Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\Bags\AllFolders\Shell", "FolderType"),
                Check  = () => Sys.StrEquals(Sys.GetUser(@"Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\Bags\AllFolders\Shell", "FolderType"), "NotSpecified")
            });

            // System.IsPinnedToNameSpaceTree : learn.microsoft.com « Integrate a Cloud Storage Provider ».
            list.Add(new Tweak
            {
                Id = "explorer_sans_accueil", Category = Cat.Rapidite,
                Risque = Risque.Fonction,
                Name = "Explorateur : retirer Accueil et Galerie du volet de gauche",
                Desc = "Enlève ces deux entrées de Windows 11 ; tes fichiers et tes photos ne bougent pas. Confort seulement. Prend effet au redémarrage de l'Explorateur. « Rétablir » les remet.",
                BackupKeys = new[] { @"HKCU\Software\Classes\CLSID\{f874310e-b6b7-47dc-bc84-b9e6b38f5903}", @"HKCU\Software\Classes\CLSID\{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}" },
                Apply  = () =>
                {
                    Sys.SetUser(@"Software\Classes\CLSID\{f874310e-b6b7-47dc-bc84-b9e6b38f5903}", "System.IsPinnedToNameSpaceTree", 0, RegistryValueKind.DWord);
                    Sys.SetUser(@"Software\Classes\CLSID\{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}", "System.IsPinnedToNameSpaceTree", 0, RegistryValueKind.DWord);
                },
                Revert = () =>
                {
                    Sys.DelUser(@"Software\Classes\CLSID\{f874310e-b6b7-47dc-bc84-b9e6b38f5903}", "System.IsPinnedToNameSpaceTree");
                    Sys.DelUser(@"Software\Classes\CLSID\{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}", "System.IsPinnedToNameSpaceTree");
                },
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Software\Classes\CLSID\{f874310e-b6b7-47dc-bc84-b9e6b38f5903}", "System.IsPinnedToNameSpaceTree"), 0)
                            && Sys.IntEquals(Sys.GetUser(@"Software\Classes\CLSID\{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}", "System.IsPinnedToNameSpaceTree"), 0)
            });

            list.Add(new Tweak
            {
                Id = "taskbar_dernier_clic", Category = Cat.Rapidite,
                Name = "Barre des tâches : un clic rouvre la dernière fenêtre",
                Desc = "Avec plusieurs fenêtres d'une même appli, un clic revient à la dernière utilisée au lieu d'afficher les miniatures. Confort seulement. Source communautaire (Win11Debloat). Prend effet au redémarrage de l'Explorateur. « Rétablir » remet les miniatures.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced" },
                Apply  = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "LastActiveClick", 1, RegistryValueKind.DWord),
                Revert = () => Sys.DelUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "LastActiveClick"),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "LastActiveClick"), 1)
            });

            list.Add(new Tweak
            {
                Id = "task_view_button_off", Category = Cat.Rapidite,
                Name = "Barre des tâches : masquer le bouton Vue des tâches",
                Desc = "Libère une place dans la barre ; Win+Tab marche toujours. Confort seulement. « Rétablir » remet le bouton.",
                BackupKeys = new[] { @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced" },
                Apply  = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowTaskViewButton", 0, RegistryValueKind.DWord),
                Revert = () => Sys.SetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowTaskViewButton", 1, RegistryValueKind.DWord),
                Check  = () => Sys.IntEquals(Sys.GetUser(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowTaskViewButton"), 0)
            });

            // Règle de fin : Confidentialité et Souris ne sont pas des réglages de performance, leur
            // preuve est « sans objet ». Ne remplace que NonMesure : une preuve posée plus haut
            // (msi_usb : dépend du PC) reste telle quelle.
            foreach (Tweak t in list)
                if (t.Preuve == NiveauPreuve.NonMesure && (t.Category == Cat.Privacy || t.Category == Cat.Souris))
                    t.Preuve = NiveauPreuve.SansObjet;

            // Batterie et carte graphique de ce PC : Recommandé et eSport s'y adaptent partout.
            GardeMateriel.Marque(list, Hardware.Portable.Value, Hardware.PiloteNvidia.Value);

            // Portée Windows, en dernier : ce que cette version ou cette édition ignore sort des préréglages.
            PorteeWindows.Marque(list, Sys.Cible, ValeursLuesMachine.Raison);

            return list;
        }
    }
}
