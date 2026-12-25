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
                "background_apps_policy bg_apps cpu_idle_disable dynamic_tick fso_disable hags input_queues ipv6_tunnels_off "
                + "mpo_off netthrottle prefetch_off sysmain_off tablet_service_off tcp_bbr2 tcp_ctcp vbs_off", string.Join(" ", hors));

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

        private static void Textes(string src)
        {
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
