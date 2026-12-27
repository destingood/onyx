using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BTOptimizer.Tests
{
    internal static class DpiReelTests
    {
        private static string N(double v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }

        public static void Tout()
        {
            Banc.Titre("DPI réel de la souris");
            // 10 cm = 3,937 pouces : 3150 pas = 800 DPI.
            Banc.Egal("10 cm et 3150 pas", "800.1", N(DpiReel.Calcule(3150, 0, 10)));
            Banc.Egal("vers la gauche : même résultat", "800.1", N(DpiReel.Calcule(-3150, 0, 10)));
            Banc.Egal("souris tenue de travers : la longueur du trajet compte", "800.1", N(DpiReel.Calcule(2520, 1890, 10)));
            Banc.Egal("distance absente ou trop courte pour une règle", "0 0", N(DpiReel.Calcule(3150, 0, 0)) + " " + N(DpiReel.Calcule(300, 0, 2)));
            Banc.Egal("souris immobile ou valeur impossible : pas de mesure", "0 0", N(DpiReel.Calcule(3, 0, 10)) + " " + N(DpiReel.Calcule(9000000, 0, 10)));

            Banc.Egal("aucune mesure", "0", N(DpiReel.Mediane(new double[0])));
            Banc.Egal("médiane : une mesure ratée ne la fausse pas", "802", N(DpiReel.Mediane(new double[] { 1500, 798, 802 })));
            Banc.Egal("médiane de deux mesures", "800", N(DpiReel.Mediane(new double[] { 790, 810 })));

            Func<double, double[], string> v = (annonce, l) => DpiReel.Verdict(annonce, l);
            Banc.Verifie("rien de mesuré : la marche à suivre", true, v(800, new double[0]).StartsWith("Pose la souris"));
            Banc.Verifie("une seule mesure : à refaire avant de conclure", true, v(800, new double[] { 800 }).Contains("Recommence"));
            Banc.Verifie("mesures dispersées : pas de conclusion", true, v(800, new double[] { 700, 800, 900 }).StartsWith("Tes mesures varient"));
            Banc.Verifie("à la précision de la règle : DPI confirmé", true, v(800, new double[] { 805, 812, 809 }).StartsWith("Ta souris est bien à 800 DPI"));
            Banc.Verifie("écart réel : la valeur mesurée est proposée", true, v(800, new double[] { 850, 852, 848 }).Contains("850 DPI au lieu de 800"));
            Banc.Verifie("du simple au double : un autre palier est actif", true, v(800, new double[] { 1600, 1610, 1590 }).Contains("palier"));
            Banc.Verifie("DPI annoncé inconnu : la mesure seule", true, v(0, new double[] { 1600, 1610, 1590 }).Contains("1600 DPI") && !v(0, new double[] { 1600, 1610, 1590 }).Contains("au lieu"));

            string f = CatalogueTests.Source("DpiReelForm.cs");
            Banc.Verifie("la souris n'est écoutée que le temps de la mesure", true, f.Contains("SourisBrute.Ecoute(Handle, false)") && f.Contains("OnFormClosed"));

            // Le harnais compile avec BTTEST : du code placé dans la branche normale lui échappe (27/12/2026, ONYX ne compilait plus).
            string p = CatalogueTests.Source("Program.cs").Replace("\r", "");
            int sinon = p.IndexOf("#else", p.IndexOf("static void Main("));
            string branche = p.Substring(sinon + 5, p.IndexOf("#endif", sinon) - sinon - 5);
            Banc.Egal("le démarrage normal est compilé par le harnais aussi", "1", branche.Split('\n').Count(l => l.Trim().Length > 0).ToString());
        }
    }
}
