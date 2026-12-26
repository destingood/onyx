using System;
using System.Collections.Generic;

namespace BTOptimizer
{
    /// <summary>Ce qu'un réglage a réellement donné, une fois relu.</summary>
    internal enum Effet
    {
        Applique,      // en place (ou impossible à relire)
        NonConfirme,   // écrit sans erreur, mais Windows ne montre pas la valeur attendue
        SansObjet      // tous les services visés sont absents de ce Windows
    }

    /// <summary>Le Windows visé. Build 0 ou édition vide = illisible : aucune règle n'écarte alors quoi que ce soit.</summary>
    internal sealed class CibleWindows
    {
        public int Build;
        public string Edition = "";   // EditionID du registre : Core (Famille), Professional, EnterpriseS (LTSC)…
    }

    /// <summary>
    /// Portée Windows des réglages : quelles versions et éditions les prennent en compte. Module pur,
    /// testé sur une matrice de versions (tests/PorteeWindowsTests.cs) ; Sys.Cible lit le vrai PC.
    ///
    /// Principe : n'écarter un réglage que si le composant n'existe pas dans ce Windows, ou si Microsoft
    /// documente que la valeur y est ignorée. Dans le doute il reste proposé : c'est la relecture
    /// (Juge) qui tranche après écriture. Chaque règle porte sa source.
    /// </summary>
    internal static class PorteeWindows
    {
        private sealed class Regle
        {
            public int Min;                    // premier build qui le prend en compte (0 = pas de borne)
            public int Max = int.MaxValue;     // dernier build
            public string ApresMax;            // pourquoi il ne sert plus au-delà de Max
            public bool HorsProEtFamille;      // stratégie réservée à Entreprise / Éducation / Server
        }

        private static readonly Dictionary<string, Regle> Regles = new Dictionary<string, Regle>(StringComparer.Ordinal)
        {
            // support.microsoft.com « Optimizations for windowed games in Windows 11 »
            { "windowed_flip", new Regle { Min = 22000 } },
            // Menu contextuel, disposition Snap, menu Démarrer « Nos recommandations », bouton Chat : interface de Windows 11.
            { "classic_context_menu", new Regle { Min = 22000 } },
            { "snap_assist_off", new Regle { Min = 22000 } },
            { "start_recommendations_off", new Regle { Min = 22000 } },
            { "chat_taskbar_off", new Regle { Min = 22000 } },
            // GlobalTimerResolutionRequests : Server 2022 et Windows 11. Source secondaire (github.com/valleyofdoom/TimerResolution).
            { "timer_global", new Regle { Min = 20348 } },
            // « Fin de tâche » de la barre des tâches. Source secondaire : 22H2/23H2 selon les guides, borne basse prudente.
            { "taskbar_end_task", new Regle { Min = 22621 } },
            // Limite de cadence des lectures de souris en arrière-plan : Windows 11 22H2 (22621.1928, KB5027303),
            // blogs.windows.com/windowsdeveloper, 26/05/2023. Valeurs relues dans win32kbase.sys (26300).
            { "raw_mouse_fond", new Regle { Min = 22621 } },
            // Modèle de congestion bbr2 de netsh : Windows 11 22H2.
            { "tcp_bbr2", new Regle { Min = 22621 } },
            // learn.microsoft.com policy-csp-windowsai, DisableAIDataAnalysis
            { "recall_off", new Regle { Min = 26100 } },
            // Même page, TurnOffWindowsCopilot : 10 21H2 à 11 23H2, « isn't for the new Copilot experience ».
            { "copilot_off", new Regle { Min = 19044, Max = 26099,
                ApresMax = "Copilot y est une application à désinstaller, cette stratégie ne l'atteint plus" } },
            // devblogs.microsoft.com/directx/os-variable-refresh-rate
            { "dx_vrr", new Regle { Min = 18362 } },
            // learn.microsoft.com/windows/win32/api/powrprof/nf-powrprof-powersetuserconfiguredacpowermode : Windows 11.
            { "power_mode_max", new Regle { Min = 22000 } },
            // Planification GPU à accélération matérielle : Windows 10 2004.
            { "hags", new Regle { Min = 19041 } },
            // learn.microsoft.com/windows/client-management/manage-notepad : Windows 11 22H2, Bloc-notes 11.2503.16.0.
            // TabletInputService n'existe plus à partir de 22H2 (remplacé par TextInputManagementService) :
            // github.com/Open-Shell/Open-Shell-Menu/issues/1725, et absent du PC de test (26300).
            { "tablet_service_off", new Regle { Max = 22620,
                ApresMax = "ce service n'y existe plus" } },
            { "notepad_ai_off", new Regle { Min = 22621 } },
            // policy-csp-windowsai, DisableCocreator / DisableGenerativeFill / DisableImageCreator : 22621.4870 et 26100.3360.
            // Famille absente du tableau « Editions » mais pas déclarée ignorée : laissée, la fiche le dit.
            { "paint_ai_off", new Regle { Min = 22621 } },
            // Même page, DisableClickToDo.
            { "click_to_do_off", new Regle { Min = 26100 } },
            // Accueil (22H2) et Galerie (23H2) : volet de l'Explorateur de Windows 11.
            { "explorer_sans_accueil", new Regle { Min = 22621 } },
            // learn.microsoft.com policy-csp-experience, AllowWindowsConsumerFeatures : Pro non pris en charge.
            { "consumer_features_off", new Regle { HorsProEtFamille = true } },
        };

        public static IEnumerable<string> Ids { get { return Regles.Keys; } }

        /// <summary>Pourquoi ce Windows ignore le réglage, ou null s'il le prend en compte.</summary>
        public static string Raison(string id, CibleWindows w)
        {
            Regle r;
            if (w == null || id == null || !Regles.TryGetValue(id, out r)) return null;
            if (w.Build > 0)
            {
                if (w.Build < r.Min) return "demande " + NomVersion(r.Min) + " ou plus récent";
                if (w.Build > r.Max) return "sans effet depuis " + NomVersion(r.Max + 1) + " : " + r.ApresMax;
            }
            if (r.HorsProEtFamille && EstProOuFamille(w.Edition))
                return "stratégie prise en compte seulement par les éditions Entreprise et Éducation";
            return null;
        }

        /// <summary>
        /// Note la portée sur chaque réglage et sort des préréglages ceux que ce Windows ignore. Fait une
        /// fois, dans Catalog.All() : tous les sélecteurs (interface, CLI, Copilote) en héritent.
        /// nonLue : raison tirée des fichiers de ce Windows (ValeursLuesMachine.Raison) quand aucune règle ne s'applique.
        /// </summary>
        public static void Marque(IEnumerable<Tweak> tous, CibleWindows w, Func<string, string> nonLue = null)
        {
            foreach (Tweak t in tous)
            {
                t.HorsPortee = Raison(t.Id, w) ?? (nonLue == null ? null : nonLue(t.Id));
                if (t.HorsPortee == null) continue;
                t.Recommended = false;
                t.Esport = false;
                t.Desc = "Sans effet sur ton Windows : " + t.HorsPortee + ". " + t.Desc;   // visible dans la liste et le Copilote
            }
        }

        /// <summary>
        /// Verdict après une application sans erreur. relu = Check() rejoué après l'écriture ;
        /// null = le réglage ne sait pas se relire.
        /// </summary>
        public static Effet Juge(int servicesTrouves, int servicesAbsents, bool? relu)
        {
            if (servicesAbsents > 0 && servicesTrouves == 0 && relu != true) return Effet.SansObjet;
            return relu == false ? Effet.NonConfirme : Effet.Applique;
        }

        /// <summary>« Windows 11 24H2 » pour un build ; le numéro seul si la version n'est pas connue.</summary>
        public static string NomVersion(int build)
        {
            // 26H1 (28000) n'équipe que des appareils neufs ; 26H2 (26300) est sortie après, avec un numéro plus bas.
            if (build >= 28000 && build < 29000) return "Windows 11 26H1";
            if (build >= 26400) return "Windows 11 (build " + build + ")";
            if (build >= 26300) return "Windows 11 26H2";
            if (build >= 26200) return "Windows 11 25H2";
            if (build >= 26100) return "Windows 11 24H2";
            if (build >= 22631) return "Windows 11 23H2";
            if (build >= 22621) return "Windows 11 22H2";
            if (build >= 22000) return "Windows 11";
            if (build >= 20348) return "Windows 11 ou Server 2022";
            if (build >= 19045) return "Windows 10 22H2";
            if (build >= 19044) return "Windows 10 21H2";
            if (build >= 19041) return "Windows 10 2004";
            if (build >= 18362) return "Windows 10 1903";
            return "Windows (build " + build + ")";
        }

        private static bool EstProOuFamille(string edition)
        {
            string e = edition ?? "";
            // ProfessionalEducation : non tranché par la documentation, donc pas écarté.
            if (e.StartsWith("ProfessionalEducation", StringComparison.OrdinalIgnoreCase)) return false;
            return e.StartsWith("Core", StringComparison.OrdinalIgnoreCase)
                || e.StartsWith("Professional", StringComparison.OrdinalIgnoreCase);
        }
    }
}
