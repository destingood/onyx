using System.Collections.Generic;

namespace BTOptimizer.Tests
{
    /// <summary>
    /// Réglages laissés par des guides « optimisation » trouvés sur le web : politiques qui coupent les mises
    /// à jour ou une protection, cache d'écriture coupé, version de Windows figée.
    /// </summary>
    internal static class TracesGuidesTests
    {
        public static void Tout()
        {
            Banc.Titre("Traces laissées par les guides");

            Banc.Verifie("NoAutoUpdate=1 : mises à jour coupées", true, TracesGuides.MajAutoCoupees(1, false));
            Banc.Verifie("NoAutoUpdate=0 : rien", false, TracesGuides.MajAutoCoupees(0, false));
            Banc.Verifie("NoAutoUpdate absent : rien", false, TracesGuides.MajAutoCoupees(null, false));
            Banc.Verifie("NoAutoUpdate sur un PC d'entreprise : choix de l'administrateur", false, TracesGuides.MajAutoCoupees(1, true));

            Banc.Verifie("blocages de sécurité ignorés", true, TracesGuides.MajSansFilet(1, false));
            Banc.Verifie("blocages de sécurité : absent", false, TracesGuides.MajSansFilet(null, false));
            Banc.Verifie("blocages de sécurité : PC d'entreprise", false, TracesGuides.MajSansFilet(1, true));

            Banc.Verifie("EnableLUA=0 : UAC coupé", true, TracesGuides.UacCoupe(0));
            Banc.Verifie("EnableLUA=1 : rien", false, TracesGuides.UacCoupe(1));
            Banc.Verifie("EnableLUA illisible : on n'accuse pas", false, TracesGuides.UacCoupe(null));

            Banc.Verifie("DEP : AlwaysOff", true, TracesGuides.DepCoupee("resumeobject            {x}\r\nnx                      AlwaysOff\r\n"));
            Banc.Verifie("DEP : OptIn, le réglage de Windows", false, TracesGuides.DepCoupee("nx                      OptIn\r\n"));
            Banc.Verifie("DEP : OptOut protège encore plus", false, TracesGuides.DepCoupee("nx                      OptOut\r\n"));
            Banc.Verifie("DEP : sortie vide, on n'accuse pas", false, TracesGuides.DepCoupee(null));

            Banc.Verifie("service coupé : Start=4", true, TracesGuides.ServiceCoupe(4));
            Banc.Verifie("service à la demande : rien", false, TracesGuides.ServiceCoupe(3));
            Banc.Verifie("service absent : rien", false, TracesGuides.ServiceCoupe(null));

            Banc.Verifie("Defender : DisableAntiSpyware", true, TracesGuides.DefenderCoupe(1, null));
            Banc.Verifie("Defender : temps réel coupé", true, TracesGuides.DefenderCoupe(null, 1));
            Banc.Verifie("Defender : rien", false, TracesGuides.DefenderCoupe(0, null));

            Banc.Verifie("figé sur la version installée", true, (TracesGuides.VersionFigee(1, "24H2", "24H2", "Professional", false) ?? "").Contains("24H2"));
            Banc.Verifie("figé sur une version plus ancienne", true, TracesGuides.VersionFigee(1, "23H2", "24H2", "Professional", false) != null);
            Banc.Verifie("cible plus récente : elle ne bloque rien", true, TracesGuides.VersionFigee(1, "25H2", "24H2", "Professional", false) == null);
            Banc.Verifie("2004 est plus ancien que 20H2", true, TracesGuides.VersionFigee(1, "20H2", "2004", "Professional", false) == null);
            Banc.Verifie("politique inactive", true, TracesGuides.VersionFigee(0, "24H2", "24H2", "Professional", false) == null);
            Banc.Verifie("version cible vide", true, TracesGuides.VersionFigee(1, " ", "24H2", "Professional", false) == null);
            Banc.Verifie("version installée illisible", true, TracesGuides.VersionFigee(1, "24H2", null, "Professional", false) == null);
            Banc.Verifie("édition Famille : politique non prévue", true, TracesGuides.VersionFigee(1, "24H2", "24H2", "Core", false) == null);
            Banc.Verifie("version figée par l'entreprise", true, TracesGuides.VersionFigee(1, "24H2", "24H2", "Enterprise", true) == null);

            var disques = new List<TracesGuides.Disque>
            {
                new TracesGuides.Disque { Nom = "SSD interne", Bus = 17, CacheEcriture = 0 },
                new TracesGuides.Disque { Nom = "Clé USB", Bus = 7, CacheEcriture = 0 },
                new TracesGuides.Disque { Nom = "SSD normal", Bus = 11, CacheEcriture = null },
                new TracesGuides.Disque { Nom = "SSD forcé", Bus = 11, CacheEcriture = 1 },
            };
            string cache = TracesGuides.CacheCoupe(disques) ?? "";
            Banc.Verifie("cache coupé sur le disque interne", true, cache.Contains("SSD interne"));
            Banc.Verifie("USB : retrait rapide, c'est normal", false, cache.Contains("Clé USB"));
            Banc.Verifie("valeur absente ou à 1 : rien", false, cache.Contains("SSD normal") || cache.Contains("SSD forcé"));
            disques.RemoveAt(0);
            Banc.Verifie("aucun disque interne touché : aucun constat", true, TracesGuides.CacheCoupe(disques) == null);
            Banc.Verifie("aucun disque lu : aucun constat", true, TracesGuides.CacheCoupe(null) == null);

            Banc.Titre("Type de disque affiché");
            Banc.Egal("NVMe", "SSD NVMe (le plus rapide)", TracesGuides.TypeDisque(4, 17));
            Banc.Egal("SATA", "SSD SATA", TracesGuides.TypeDisque(4, 11));
            Banc.Egal("un SSD externe n'est pas un SSD SATA", "SSD externe USB", TracesGuides.TypeDisque(4, 7));
            Banc.Egal("RAID ou bus inconnu : on ne devine pas", "SSD", TracesGuides.TypeDisque(4, 8));
            Banc.Egal("disque dur interne", "disque MÉCANIQUE (HDD)", TracesGuides.TypeDisque(3, 11));
            Banc.Egal("disque dur externe", "disque MÉCANIQUE externe USB (HDD)", TracesGuides.TypeDisque(3, 7));
            Banc.Egal("USB sans type", "disque externe/USB", TracesGuides.TypeDisque(0, 7));
            Banc.Egal("rien de connu", "type inconnu", TracesGuides.TypeDisque(0, 0));

            Banc.Titre("Frein des lectures de souris en arrière-plan");
            Banc.Verifie("frein coupé", true, TracesGuides.SourisFondSansFrein(0, null, 26200));
            Banc.Verifie("frein desserré sous la valeur de Windows (8 ms)", true, TracesGuides.SourisFondSansFrein(1, 3, 26200));
            Banc.Verifie("valeurs absentes : réglage de Windows", false, TracesGuides.SourisFondSansFrein(null, null, 26200));
            Banc.Verifie("frein plus fort (réglage ONYX) : rien", false, TracesGuides.SourisFondSansFrein(null, 20, 26200));
            Banc.Verifie("Windows 10 : le frein n'existe pas", false, TracesGuides.SourisFondSansFrein(0, 3, 19045));

            string cat = CatalogueTests.Source("Tweaks.cs");
            string fond = CatalogueTests.BlocDe(cat, "raw_mouse_fond");
            Banc.Verifie("souris en arrière-plan : réglage présent, à 20 ms", true, fond.Contains("\"RawMouseThrottleDuration\", 20"));
            Banc.Verifie("souris en arrière-plan : non mesuré, donc dit et hors préréglages", true,
                fond.Contains("Aucune mesure en jeu publiée") && AvisReglages.EstHorsAuto("raw_mouse_fond"));
            Banc.Verifie("souris en arrière-plan : la fiche dit que le jeu n'y gagne rien directement", true, fond.Contains("ne change pas la souris dans le jeu"));

            // Microsoft, SystemParametersInfo : pendant ce délai, une application ne peut PAS se mettre au premier plan.
            string focus = CatalogueTests.BlocDe(cat, "foreground_lock");
            Banc.Verifie("premier plan : plus de promesse d'alt-tab plus franc", false, focus.Contains("plus francs") || focus.Contains("Focus immédiat"));
            Banc.Verifie("premier plan : le risque en jeu est dit", true, focus.Contains("passer devant ton jeu"));

            string bilan = CatalogueTests.Source("CheckupForm.cs");
            Banc.Verifie("Réglages néfastes : premier plan et souris contrôlés", true,
                bilan.Contains("PremierPlanOuvert(),") && bilan.Contains("SourisFondSansFrein(),"));
            Banc.Verifie("Réglages néfastes : DEP, puce TPM et journal contrôlés", true,
                bilan.Contains("DepCoupee(),") && bilan.Contains("PuceTpmCoupee(),") && bilan.Contains("JournalCoupe(),"));
            Banc.Verifie("Réglages néfastes : les trois contrôles sont dans la liste", true,
                bilan.Contains("MajAutoPolitique(),") && bilan.Contains("MajSansFilet(),") && bilan.Contains("UacCoupe(),"));
        }
    }
}
