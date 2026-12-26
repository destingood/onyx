using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BTOptimizer.Tests
{
    /// <summary>Avis et mesures publiés : chaque avis est complet et sourcé, et ce qu'il déconseille
    /// n'entre dans aucune sélection automatique.</summary>
    internal static class AvisReglagesTests
    {
        public static void Tout()
        {
            Banc.Titre("Avis et mesures publiés");
            string src = CatalogueTests.Source("Tweaks.cs") ?? "";

            var vus = new HashSet<string>();
            foreach (AvisReglage a in AvisReglages.Tous)
            {
                Banc.Verifie(a.Id + " : un seul avis", true, vus.Add(a.Id));
                Banc.Verifie(a.Id + " : existe au catalogue", true, CatalogueTests.BlocDe(src, a.Id) != "");
                Banc.Verifie(a.Id + " : pour, contre et source remplis", true,
                    !string.IsNullOrWhiteSpace(a.Pour) && !string.IsNullOrWhiteSpace(a.Contre) && !string.IsNullOrWhiteSpace(a.Source));
                Uri u;
                Banc.Verifie(a.Id + " : lien https", true, Uri.TryCreate(a.Url, UriKind.Absolute, out u) && u.Scheme == "https");
                // Un gain chiffré sans mesure est interdit par la promesse 2.
                Banc.Verifie(a.Id + " : aucun gain d'images promis", false, Regex.IsMatch(a.Pour, @"\+\s*\d+\s*(FPS|images)"));
                Banc.Verifie(a.Id + " : « utile » n'est jamais écarté", false, a.Verdict == VerdictAvis.Utile && a.HorsAuto);
                Banc.Verifie(a.Id + " : « peut nuire » est toujours écarté", true, a.Verdict != VerdictAvis.PeutNuire || a.HorsAuto);
                if (!a.HorsAuto) continue;
                string bloc = CatalogueTests.BlocDe(src, a.Id);
                Banc.Verifie(a.Id + " : écarté, donc ni Recommandé ni eSport", false,
                    bloc.Contains("Recommended = true") || bloc.Contains("Esport = true"));
            }

            Banc.Verifie("priorité Haute des jeux : a un avis", true, AvisReglages.De("games_cpu_priority_high") != null);
            Banc.Verifie("priorité Haute des jeux : plus de gain annoncé sans mesure", false,
                CatalogueTests.BlocDe(src, "games_cpu_priority_high").Contains("Précieux"));

            // Liste figée : y ajouter ou en retirer un réglage est une décision.
            var hors = new List<string>(AvisReglages.HorsAuto);
            hors.Sort(StringComparer.Ordinal);
            Banc.Egal("réglages écartés des sélections automatiques",
                "background_apps_policy bg_apps cpu_idle_disable dynamic_tick foreground_lock fso_disable hags input_queues ipv6_tunnels_off "
                + "mpo_off netthrottle prefetch_off raw_mouse_fond sysmain_off tablet_service_off tcp_bbr2 tcp_ctcp tcp_wsd_off vbs_off", string.Join(" ", hors));

            Banc.Verifie("réglage sans avis : rien d'inventé", true, AvisReglages.De("numlock_boot") == null
                && AvisReglages.Texte("numlock_boot") == "" && AvisReglages.Etiquette("numlock_boot", true) == "");
            Banc.Verifie("identifiant absent : pas d'erreur", true, AvisReglages.De(null) == null && !AvisReglages.EstHorsAuto(null));

            string t = AvisReglages.Texte("sysmain_off");
            Banc.Verifie("texte : pour, contre et source", true, t.Contains("Pour : ") && t.Contains("Contre : ") && t.Contains("Source : "));

            // Déjà en place alors que les mesures le déconseillent : il faut le dire. HAGS dépend du PC
            // (Frame Generation l'exige) : jamais « à rétablir ».
            Banc.Verifie("actif et déconseillé : à revoir", true, AvisReglages.ARevoir("netthrottle", true));
            Banc.Verifie("inactif : rien à revoir", false, AvisReglages.ARevoir("netthrottle", false));
            Banc.Verifie("HAGS actif : rien à revoir", false, AvisReglages.ARevoir("hags", true));
            Banc.Verifie("MPO coupé : rien à revoir", false, AvisReglages.ARevoir("mpo_off", true));
            Banc.Verifie("étiquette d'un réglage à revoir", true, AvisReglages.Etiquette("netthrottle", true).StartsWith("À revoir"));
            Banc.Verifie("étiquette d'un réglage utile", true, AvisReglages.Etiquette("windowed_flip", true).Contains("Utile"));

            Banc.Verifie("préréglage « Sûr » : un réglage écarté n'y entre pas", false,
                new Tweak { Id = "input_queues", Preuve = NiveauPreuve.SansObjet }.Sur);
            Banc.Verifie("préréglage « Sûr » : les autres y restent", true,
                new Tweak { Id = "windowed_flip", Preuve = NiveauPreuve.Mesure }.Sur);

            Selections();
            Textes(src);
        }

        private static void Selections()
        {
            string mat = CatalogueTests.Source("Hardware.cs") ?? "";
            foreach (string id in new[] { "sysmain_off", "prefetch_off", "input_queues", "dynamic_tick" })
                Banc.Verifie("mode Auto : n'ajoute plus " + id, false, mat.Contains("ids.Add(\"" + id + "\")"));
            Banc.Egal("mode Auto et Benchmark : écartent tous deux la liste des avis", "2",
                Regex.Matches(mat, @"foreach \(string id in AvisReglages\.HorsAuto\) ids\.Remove\(id\);").Count.ToString());
            Banc.Verifie("tournoi : ne réclame plus un réglage déconseillé", false,
                (CatalogueTests.Source("TournamentForm.cs") ?? "").Contains("\"netthrottle\""));
            Banc.Verifie("journal de l'auto-tune : plus de promesse sur SysMain", false,
                (CatalogueTests.Source("MainForm.cs") ?? "").Contains("inutiles sur SSD"));
            Banc.Verifie("Boutiques : détecte aussi la stratégie machine", true,
                (CatalogueTests.Source("ShopFix.cs") ?? "").Contains("LetAppsRunInBackground"));
        }

        /// <summary>Les guides et le Copilote ne disent pas l'inverse des avis publiés.</summary>
        private static void Guides()
        {
            foreach (string id in new[] { "hags", "mpo_off", "fso_disable", "timer_global", "sysresp", "mmcss_no_lazy", "dynamic_tick" })
            {
                Banc.Egal("guide, " + id + " absent : simple information", "2", AvisReglages.NiveauGuide(id, false).ToString());
                Banc.Egal("guide, " + id + " en place : simple information", "2", AvisReglages.NiveauGuide(id, true).ToString());
            }
            foreach (string id in new[] { "windowed_flip", "game_mode", "gamedvr_off", "power_throttling", "mouse_accel" })
            {
                Banc.Egal("guide, " + id + " absent : à régler", "1", AvisReglages.NiveauGuide(id, false).ToString());
                Banc.Egal("guide, " + id + " en place : bon", "0", AvisReglages.NiveauGuide(id, true).ToString());
            }
            Banc.Verifie("guide, HAGS absent : dit à quoi il sert", true, AvisReglages.TexteGuide("hags", false).Contains("génération d'images DLSS")
                && AvisReglages.TexteGuide("hags", false).Contains("pas un défaut"));
            Banc.Verifie("guide, minuteur : dit pourquoi c'est inutile", true, AvisReglages.TexteGuide("timer_global", false).Contains("sans gain mesuré"));
            Banc.Egal("guide, réglage sans avis : pas de texte inventé", "", AvisReglages.TexteGuide("mouse_accel", false));

            string lat = CatalogueTests.Source("LatencyGuideForm.cs") ?? "", cinq = CatalogueTests.Source("Fps500Form.cs") ?? "";
            string savoir = CatalogueTests.Source("KnowledgeBase.cs") ?? "", princ = CatalogueTests.Source("MainForm.cs") ?? "";
            foreach (string id in new[] { "hags", "timer_global" })
                Banc.Verifie("guide latence : " + id + " passe par l'avis", true, lat.Contains("AddAvis(auto, \"" + id + "\""));
            foreach (string id in new[] { "hags", "fso_disable", "mpo_off", "sysresp", "mmcss_no_lazy", "timer_global" })
                Banc.Verifie("500 FPS : " + id + " passe par l'avis", true, cinq.Contains("AddAvis(gWin, \"" + id + "\""));
            Banc.Verifie("guide latence : ne réclame plus le plein écran exclusif", false, lat.Contains("Joue en plein écran exclusif"));
            Banc.Verifie("guide latence : MSI USB illisible n'est pas « non actif »", true, lat.Contains("msi == false"));
            Banc.Verifie("Copilote : ne dit plus que l'exclusif bat toujours le sans-bordure", false,
                savoir.Contains("EXCLUSIF donne moins de latence") || savoir.Contains("chouïa de latence"));
            Banc.Verifie("Copilote : souris 125 Hz, moyenne exacte", true, savoir.Contains("3,5 ms") && !savoir.Contains("~7 ms d'input lag"));
            foreach (string mot in new[] { "Frame Warp", "XeLL", "Anti-Lag 2", "Smooth Motion", "Low Latency Profile" })
                Banc.Verifie("Copilote : connaît " + mot, true, savoir.Contains(mot));
            Banc.Verifie("The Finals : la fiche cite Frame Warp", true, (CatalogueTests.Source("GameScan.cs") ?? "").Contains("Reflex Frame Warp"));

            // Le bouton du pack ne sert que si la fenêtre appelante sait l'appliquer.
            Banc.Verifie("500 FPS : bouton du pack masqué hors de l'Optimiseur complet", true, cinq.Contains("_btnPack.Visible = packPossible;"));
            Banc.Verifie("Optimiseur complet : demande le bouton du pack", true, princ.Contains("new Fps500Form(Log, true)"));
            Banc.Verifie("500 FPS : ne promet plus le plan Performances par le pack", false, cinq.Contains("ou clique Pack 500 FPS"));
            Banc.Verifie("packs : le message vient de la sélection réelle", true,
                Regex.Matches(princ, @"AnnoncePack\.Lignes\(").Count == 2 && !princ.Contains("MPO off"));
        }

        private static void Textes(string src)
        {
            Guides();
            Banc.Verifie("fso_disable : plus de latence promise", false, CatalogueTests.BlocDe(src, "fso_disable").Contains("moins de latence"));
            Banc.Verifie("hags : cite la Frame Generation", true, CatalogueTests.BlocDe(src, "hags").Contains("Frame Generation"));
            Banc.Verifie("hags : plus de latence promise", false, CatalogueTests.BlocDe(src, "hags").Contains("Réduit la latence"));
            Banc.Verifie("games_task : plus de priorité promise", false, CatalogueTests.BlocDe(src, "games_task").Contains("obtiennent une priorité"));
            Banc.Verifie("sysmain_off : plus de « recommandé »", false, CatalogueTests.BlocDe(src, "sysmain_off").Contains("recommandé seulement"));
            Banc.Verifie("prefetch_off : plus de « aucun intérêt »", false, CatalogueTests.BlocDe(src, "prefetch_off").Contains("aucun intérêt"));
            Banc.Verifie("input_queues : plus de « traitement plus direct »", false, CatalogueTests.BlocDe(src, "input_queues").Contains("plus direct"));
        }
    }
}
