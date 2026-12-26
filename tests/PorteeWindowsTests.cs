using System.Collections.Generic;
using System.Linq;

namespace BTOptimizer.Tests
{
    /// <summary>
    /// Portée Windows des réglages : un réglage que ce Windows ignore n'est ni coché, ni « Sûr »,
    /// ni compté comme appliqué. Vérifié sur une matrice de versions et d'éditions.
    /// </summary>
    internal static class PorteeWindowsTests
    {
        public static void Tout()
        {
            Banc.Titre("Portée Windows des réglages");

            // LTSC 2019, 10 22H2 Famille, 11 21H2 / 22H2 / 23H2 / 24H2 / 26H2.
            Bornes("windowed_flip", "Professional", new[] { 22000, 22631, 26300 }, new[] { 17763, 19045 });
            Bornes("classic_context_menu", "Core", new[] { 22000, 26100 }, new[] { 17763, 19045 });
            Bornes("snap_assist_off", "Core", new[] { 22000, 26100 }, new[] { 19045 });
            Bornes("start_recommendations_off", "Core", new[] { 22000, 26100 }, new[] { 19045 });
            Bornes("chat_taskbar_off", "Core", new[] { 22000 }, new[] { 19045 });
            Bornes("timer_global", "Professional", new[] { 20348, 22000, 26300 }, new[] { 19045 });
            Bornes("raw_mouse_fond", "Core", new[] { 22621, 26200 }, new[] { 19045, 22000 });
            Bornes("taskbar_end_task", "Core", new[] { 22621, 26100 }, new[] { 19045, 22000 });
            Bornes("tcp_bbr2", "Core", new[] { 22621, 26100 }, new[] { 19045, 22000 });
            Bornes("recall_off", "Core", new[] { 26100, 26300 }, new[] { 19045, 22631 });
            Bornes("copilot_off", "Professional", new[] { 19045, 22621, 22631 }, new[] { 17763, 26100, 26300 });
            Bornes("dx_vrr", "Core", new[] { 18362, 19045, 26300 }, new[] { 17763 });
            Bornes("hags", "Core", new[] { 19041, 19045, 26300 }, new[] { 17763 });
            Bornes("power_mode_max", "Core", new[] { 22000, 26300 }, new[] { 17763, 19045 });
            Bornes("tablet_service_off", "Core", new[] { 17763, 19045, 22000 }, new[] { 22621, 26300 });
            Bornes("notepad_ai_off", "Core", new[] { 22621, 26300 }, new[] { 19045, 22000 });
            Bornes("paint_ai_off", "Professional", new[] { 22621, 26300 }, new[] { 19045, 22000 });
            Bornes("click_to_do_off", "Professional", new[] { 26100, 26300 }, new[] { 19045, 22631 });
            Bornes("explorer_sans_accueil", "Core", new[] { 22621, 26300 }, new[] { 19045, 22000 });

            foreach (string e in new[] { "Enterprise", "EnterpriseS", "Education", "IoTEnterprise", "ServerStandard" })
                Banc.Verifie("consumer_features_off : pris en compte sur " + e, true, Raison("consumer_features_off", 26100, e) == null);
            foreach (string e in new[] { "Core", "CoreSingleLanguage", "Professional", "ProfessionalWorkstation" })
                Banc.Verifie("consumer_features_off : ignoré sur " + e, false, Raison("consumer_features_off", 26100, e) == null);

            // Dans le doute, ONYX n'écarte rien.
            Banc.Verifie("build illisible : rien n'est écarté", true, Raison("windowed_flip", 0, "") == null);
            Banc.Verifie("édition illisible : rien n'est écarté", true, Raison("consumer_features_off", 26100, "") == null);
            Banc.Verifie("réglage sans règle : valable partout", true, Raison("mouse_accel", 17763, "Core") == null);
            Banc.Verifie("la raison nomme la version de départ", true, Raison("recall_off", 22631, "Core").Contains("24H2"));

            Banc.Egal("noms : 26H2", "Windows 11 26H2", PorteeWindows.NomVersion(26300));
            Banc.Egal("noms : 25H2", "Windows 11 25H2", PorteeWindows.NomVersion(26200));
            Banc.Egal("noms : 26H1", "Windows 11 26H1", PorteeWindows.NomVersion(28000));
            Banc.Egal("noms : version encore inconnue", "Windows 11 (build 29000)", PorteeWindows.NomVersion(29000));

            // Marquage : décoché de tous les presets, donc jamais appliqué d'office.
            var flip = new Tweak { Id = "windowed_flip", Recommended = true, Esport = true, Preuve = NiveauPreuve.Mesure };
            var souris = new Tweak { Id = "mouse_accel", Recommended = true, Esport = true, Preuve = NiveauPreuve.SansObjet };
            PorteeWindows.Marque(new List<Tweak> { flip, souris }, new CibleWindows { Build = 19045, Edition = "Core" });
            Banc.Verifie("hors portée : sorti de Recommandé, eSport et Sûr", false, flip.Recommended || flip.Esport || flip.Sur);
            Banc.Verifie("hors portée : raison affichable", true, !string.IsNullOrEmpty(flip.HorsPortee));
            Banc.Verifie("hors portée : la description le dit d'emblée", true, (flip.Desc ?? "").StartsWith("Sans effet sur ton Windows"));
            Banc.Verifie("dans la portée : presets intacts", true, souris.Recommended && souris.Esport && souris.Sur && souris.HorsPortee == null);

            // Verdict après écriture : la relecture décide, pas l'absence d'erreur.
            Banc.Verifie("relu en place : appliqué", true, PorteeWindows.Juge(0, 0, true) == Effet.Applique);
            Banc.Verifie("sans relecture possible : appliqué", true, PorteeWindows.Juge(0, 0, null) == Effet.Applique);
            Banc.Verifie("relu absent : non confirmé", true, PorteeWindows.Juge(0, 0, false) == Effet.NonConfirme);
            Banc.Verifie("tous les services absents : sans objet, pas un échec", true, PorteeWindows.Juge(0, 2, false) == Effet.SansObjet);
            Banc.Verifie("un service sur deux absent, relu en place : appliqué", true, PorteeWindows.Juge(1, 1, true) == Effet.Applique);

            string src = CatalogueTests.Source();
            if (src == null) return;
            foreach (string id in PorteeWindows.Ids)
                Banc.Verifie(id + " : la règle vise un réglage du catalogue", true, src.Contains("Id = \"" + id + "\""));
            Banc.Verifie("le catalogue marque la portée avant d'être rendu", true, src.Contains("PorteeWindows.Marque(list, Sys.Cible"));
            string widgets = CatalogueTests.BlocDe(src, "widgets_off");
            Banc.Verifie("widgets_off : Windows 10 a sa propre stratégie (EnableFeeds)", true, widgets.Contains("EnableFeeds"));

            // Sur Pro et Famille, consumer_features_off est ignoré : son équivalent par utilisateur prend le relais.
            string suggestions = CatalogueTests.BlocDe(src, "content_delivery_off");
            Banc.Verifie("content_delivery_off : dans Recommandé et eSport", true, suggestions.Contains("Recommended = true") && suggestions.Contains("Esport = true"));
            Banc.Verifie("tcp_bbr2 : prévient du défaut de boucle locale", true, CatalogueTests.BlocDe(src, "tcp_bbr2").Contains("boucle locale"));

            string moteur = CatalogueTests.Source("Engine.cs") ?? "";
            Banc.Verifie("moteur : hors portée écarté à l'application seulement (Rétablir reste possible)", true,
                moteur.Contains("if (apply && t.HorsPortee != null)"));
            Banc.Verifie("moteur : relit chaque réglage après écriture", true, moteur.Contains("PorteeWindows.Juge("));
        }

        private static string Raison(string id, int build, string edition)
        {
            return PorteeWindows.Raison(id, new CibleWindows { Build = build, Edition = edition });
        }

        private static void Bornes(string id, string edition, int[] oui, int[] non)
        {
            foreach (int b in oui) Banc.Verifie(id + " : s'applique au build " + b, true, Raison(id, b, edition) == null);
            foreach (int b in non) Banc.Verifie(id + " : écarté au build " + b, false, Raison(id, b, edition) == null);
        }
    }
}
