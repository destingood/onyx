using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace BTOptimizer.Tests
{
    internal static class MouvementTests
    {
        public static void Tout()
        {
            Banc.Titre("Mouvement de l'interface");
            Banc.Verifie("animé quand tout l'autorise", true, Mouvement.Actif(true, true, true, false));
            Banc.Verifie("coupé dans ONYX", false, Mouvement.Actif(false, true, true, false));
            Banc.Verifie("« Effets d'animation » coupés dans Windows", false, Mouvement.Actif(true, true, false, false));
            Banc.Verifie("effets visuels coupés dans Windows", false, Mouvement.Actif(true, false, true, false));
            Banc.Verifie("jamais pendant une partie", false, Mouvement.Actif(true, true, true, true));

            // Une réponse à un geste reste sous 200 ms ; ce qui disparaît va plus vite que ce qui arrive.
            Banc.Verifie("réponse à un geste sous 200 ms", true, Mouvement.Survol <= 200 && Mouvement.Apparait <= 200 && Mouvement.Disparait <= 200);
            Banc.Verifie("sortie plus rapide que l'entrée", true, Mouvement.Disparait < Mouvement.Apparait);
            Banc.Verifie("aucun mouvement au-delà de 600 ms", true, Mouvement.Valeur <= 600 && Mouvement.Camera <= 600 && Mouvement.Entree <= 600);
            Banc.Verifie("mise en scène : courte, et jamais pour répondre à un geste", true, Mouvement.Compteur <= 1000 && Mouvement.Fete <= 1500);

            foreach (Func<float, float> c in new Func<float, float>[] { Ease.Linear, Ease.OutCubic, Ease.InOutCubic })
            {
                Banc.Egal("courbe : part de 0, finit à 1", "0 1", c(0f) + " " + c(1f));
                bool monte = true; for (int i = 1; i <= 50; i++) monte &= c(i / 50f) >= c((i - 1) / 50f);
                Banc.Verifie("courbe : jamais de retour en arrière", true, monte);
            }

            // Écran à 500 Hz : une image sur quatre suffit ; écran à 60 Hz : toutes.
            Banc.Egal("cadence : images dessinées en une seconde", "60 120 125", Images(60) + " " + Images(120) + " " + Images(500));

            string src = CatalogueTests.Source("Anim.cs");
            Banc.Verifie("lit « Effets d'animation » de Windows", true, src.Contains("0x1042"));
            string dossier = Path.GetDirectoryName(SiteTests.Chemin("src/Anim.cs"));
            Banc.Egal("aucune durée en dur : elles sont toutes dans Mouvement", "", string.Join(", ",
                Directory.GetFiles(dossier, "*.cs").Where(f => Regex.IsMatch(File.ReadAllText(f), @"\bTween\(\s*\d")).Select(Path.GetFileName)));

            // Entre deux valeurs : départ et arrivée exacts, sinon un menu s'arrête un pixel trop court.
            Banc.Egal("passage de 66 à 224", "66 145 224", Mouvement.Entre(66, 224, 0f) + " " + Mouvement.Entre(66, 224, .5f) + " " + Mouvement.Entre(66, 224, 1f));
            Banc.Egal("passage de 224 à 66", "224 66", Mouvement.Entre(224, 66, 0f) + " " + Mouvement.Entre(224, 66, 1f));
            Banc.Egal("une valeur hors bornes ne dépasse pas la cible", "66 224", Mouvement.Entre(66, 224, -.2f) + " " + Mouvement.Entre(66, 224, 1.3f));

            // Un minuteur à part ignore la cadence de l'écran et le plafond d'images : 40 images par seconde mesurées.
            Banc.Verifie("menu latéral : sur l'horloge commune", true, !CatalogueTests.Source("DashboardForm.cs").Contains("RailFrameMs"));
            // Un composant qui change d'état d'un coup jure avec ses voisins : tous glissent, avec la même brique.
            foreach (string f in new[] { "FpsUi.cs", "OnyxDesign.cs", "DashboardForm.cs", "TweakListe.cs", "Theme.cs", "HealthForm.cs" })
                Banc.Verifie("passe par Glissade : " + f, true, CatalogueTests.Source(f).Contains("new Glissade("));
        }

        private static int Images(int hz)
        {
            int n = 0; double derniere = -1000;
            for (int i = 0; i < hz; i++)
            {
                double t = i * 1000.0 / hz;
                if (!Mouvement.ImageDue(t - derniere)) continue;
                derniere = t; n++;
            }
            return n;
        }
    }
}
