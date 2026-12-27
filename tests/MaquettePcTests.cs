using System;
using System.Collections.Generic;
using System.Linq;

namespace BTOptimizer.Tests
{
    internal static class MaquettePcTests
    {
        private static MaquettePc.Materiel Pc(bool portable, int barrettes, bool dediee, int nvme, int ssd, int hdd)
        {
            var m = new MaquettePc.Materiel { Portable = portable, Processeur = "Processeur A", CarteMere = "Carte B", CarteGraphique = "Carte C", Dediee = dediee };
            for (int i = 0; i < barrettes; i++) m.Barrettes.Add("16 Go");
            for (int i = 0; i < nvme; i++) m.Disques.Add(new MaquettePc.Disque { Nom = "N" + i, Genre = MaquettePc.Genre.Nvme });
            for (int i = 0; i < ssd; i++) m.Disques.Add(new MaquettePc.Disque { Nom = "S" + i, Genre = MaquettePc.Genre.Ssd });
            for (int i = 0; i < hdd; i++) m.Disques.Add(new MaquettePc.Disque { Nom = "H" + i, Genre = MaquettePc.Genre.DisqueDur });
            return m;
        }

        public static void Tout()
        {
            Banc.Titre("Maquette du PC");
            var cas = new List<MaquettePc.Materiel>();
            foreach (bool portable in new[] { false, true })
                foreach (int barrettes in new[] { 0, 1, 2, 4, 8 })
                    foreach (bool dediee in new[] { false, true })
                        cas.Add(Pc(portable, barrettes, dediee, barrettes, barrettes / 2, barrettes));

            var traverse = new List<string>(); var malRange = new List<string>(); var hors = new List<string>();
            foreach (MaquettePc.Materiel m in cas)
            {
                MaquettePc.Scene s = MaquettePc.Construit(m);
                string nom = (m.Portable ? "portable " : "tour ") + m.Barrettes.Count + (m.Dediee ? " dédiée" : "");
                foreach (double e in new[] { 0, .3, .6, 1 })
                {
                    List<MaquettePc.Boite> b = s.Place(e);
                    for (int i = 0; i < b.Count; i++)
                        for (int j = i + 1; j < b.Count; j++)
                            if (MaquettePc.SeTraversent(b[i], b[j])) traverse.Add(nom + " " + e + " : " + s.Pieces[b[i].Piece].Cle + "/" + s.Pieces[b[j].Piece].Cle);
                    foreach (double lacet in new double[] { -55, -20, 0, 24, 55 })
                        foreach (double tangage in new double[] { -20, 5, 18, 60 })
                        {
                            var cam = new MaquettePc.Camera(lacet, tangage, s, 800, 600, e);
                            List<int> ordre = MaquettePc.Ordre(b, cam);
                            if (ordre.Distinct().Count() != b.Count) malRange.Add(nom + " : pièce perdue");
                            var rang = new int[b.Count]; for (int i = 0; i < ordre.Count; i++) rang[ordre[i]] = i;
                            for (int i = 0; i < b.Count; i++)
                                for (int j = 0; j < b.Count; j++)
                                    if (i != j && MaquettePc.Cache(b[j], b[i], cam) && rang[j] < rang[i]) malRange.Add(nom + " " + lacet + "/" + tangage);
                            foreach (MaquettePc.Boite x in b)
                                foreach (MaquettePc.V3 p in x.Coins())
                                {
                                    double px, py; cam.Projette(p, out px, out py);
                                    if (px < 0 || py < 0 || px > 800 || py > 600) hors.Add(nom + " " + e + " " + lacet + "/" + tangage);
                                }
                        }
                }
            }
            Banc.Egal("aucune pièce n'en traverse une autre, même en vue éclatée", "", string.Join(", ", traverse.Distinct().Take(6)));
            Banc.Egal("ce qui est devant se dessine après ce qui est derrière", "", string.Join(", ", malRange.Distinct().Take(6)));
            Banc.Egal("la maquette tient dans le cadre sous tous les angles", "", string.Join(", ", hors.Distinct().Take(6)));

            MaquettePc.Scene tour = MaquettePc.Construit(Pc(false, 2, true, 1, 1, 1));
            Func<MaquettePc.Scene, string, int> boites = (s, cle) => s.Pose.Count(b => s.Pieces[b.Piece].Cle == cle);
            Banc.Verifie("deux barrettes : autant de mémoire que de barrettes", true,
                boites(MaquettePc.Construit(Pc(false, 4, true, 0, 0, 0)), "memoire") == 2 * boites(tour, "memoire"));
            Banc.Verifie("sans carte dédiée : pas de carte dessinée", false,
                MaquettePc.Construit(Pc(false, 2, false, 0, 0, 0)).Pieces.Any(p => p.Genre == MaquettePc.Genre.CarteGraphique));
            Banc.Egal("cinq disques NVMe : tous dans la liste, même ceux qui n'ont pas la place d'être dessinés", "5",
                MaquettePc.Construit(Pc(false, 2, true, 5, 0, 0)).Pieces.Count(p => p.Genre == MaquettePc.Genre.Nvme).ToString());
            Banc.Verifie("portable : une batterie, pas de bloc d'alimentation", true,
                MaquettePc.Construit(Pc(true, 2, true, 1, 0, 0)).Pieces.Any(p => p.Genre == MaquettePc.Genre.Batterie)
                && MaquettePc.Construit(Pc(true, 2, true, 1, 0, 0)).Pieces.All(p => p.Genre != MaquettePc.Genre.Alimentation));

            // Un clic au centre d'une pièce bien visible la désigne ; un clic à côté ne désigne rien.
            var vue = new MaquettePc.Camera(MaquettePc.LacetTour, MaquettePc.TangageTour, tour, 800, 600, 0);
            List<MaquettePc.Boite> pose = tour.Place(0);
            foreach (string cle in new[] { "graphique", "processeur", "memoire", "alimentation" })
            {
                bool vu = false;
                foreach (MaquettePc.Boite x in pose.Where(b => tour.Pieces[b.Piece].Cle == cle))
                {
                    double px, py; vue.Projette(x.Centre(), out px, out py);
                    int t = MaquettePc.Touche(pose, vue, px, py);
                    vu |= t >= 0 && tour.Pieces[t].Cle == cle;
                }
                Banc.Verifie("vue de départ : on peut cliquer sur " + cle, true, vu);
            }
            Banc.Egal("clic dans le vide", "-1", MaquettePc.Touche(pose, vue, 2, 2).ToString());

            Func<MaquettePc.Genre, double, string> c = (g, t) => { double v = MaquettePc.Chaleur(g, t); return double.IsNaN(v) ? "inconnue" : v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture); };
            Banc.Egal("température non lue : pas de couleur inventée", "inconnue inconnue", c(MaquettePc.Genre.Processeur, double.NaN) + " " + c(MaquettePc.Genre.CarteGraphique, 0));
            Banc.Egal("carte graphique : 55, 75 et 83 °C", "0.00 0.50 1.00", c(MaquettePc.Genre.CarteGraphique, 55) + " " + c(MaquettePc.Genre.CarteGraphique, 75) + " " + c(MaquettePc.Genre.CarteGraphique, 83));
            Banc.Egal("processeur : 60, 80 et 90 °C", "0.00 0.50 1.00", c(MaquettePc.Genre.Processeur, 60) + " " + c(MaquettePc.Genre.Processeur, 80) + " " + c(MaquettePc.Genre.Processeur, 90));
            Banc.Verifie("mêmes seuils que « Températures »", true, CatalogueTests.Source("ThermalForm.cs").Contains("s.Gpu.TempC >= 83 ? Bad : (s.Gpu.TempC >= 75")
                && CatalogueTests.Source("ThermalForm.cs").Contains("s.CpuTempC >= 80") && CatalogueTests.Source("ThermalForm.cs").Contains("s.CpuTempC >= 90"));

            // Une carte graphique à 100 % en jeu est normale : la charge s'écrit, elle ne rougit rien.
            var r = new MaquettePc.Releve { GpuCharge = 100, GpuTemp = 60, CpuCharge = 100, RamPct = 95, RamUtiliseeMo = 31000, RamTotaleMo = 32000 };
            MaquettePc.Materiel pc = Pc(false, 2, true, 1, 0, 0);
            MaquettePc.Scene sc = MaquettePc.Construit(pc);
            Func<string, MaquettePc.Piece> p1 = cle => sc.Pieces.First(p => p.Cle == cle);
            Banc.Verifie("charge à 100 % : la couleur ne suit que la température", true, MaquettePc.Etat(p1("graphique"), pc, r) < .5);
            Banc.Verifie("processeur sans température : état inconnu, même chargé", true, double.IsNaN(MaquettePc.Etat(p1("processeur"), pc, r)));
            Banc.Verifie("mémoire presque pleine : signalée", true, MaquettePc.Etat(p1("memoire"), pc, r) >= .5);
            Banc.Verifie("disque défaillant : au rouge même froid", true, MaquettePc.Etat(p1("disque0"), Panne(pc), r) == 1);
            Banc.Verifie("alimentation : ONYX dit que Windows ne la voit pas", true, MaquettePc.Fiche(p1("alimentation"), pc, r).Any(l => l[1].Contains("indicatif")));
            Banc.Verifie("processeur sans température : la fiche le dit", true, MaquettePc.Fiche(p1("processeur"), pc, r).Any(l => l[1].Contains("non lue")));
            Banc.Verifie("aucune fiche vide", true, sc.Pieces.All(p => MaquettePc.Fiche(p, pc, r).Count > 0));

            Banc.Egal("noms : sans marque répétée ni case vide du fabricant", "ASUS B650|Dell XPS 15|AMD Ryzen 7 9800X3D|",
                MaquettePc.Propre("ASUS", "B650") + "|" + MaquettePc.Propre("Dell Inc.", "Dell XPS 15") + "|" + MaquettePc.Propre("", "AMD Ryzen(TM) 7  9800X3D")
                + "|" + MaquettePc.Propre("To Be Filled By O.E.M.", "System Product Name"));
            pc.Barrettes[1] = "8 Go";
            Banc.Egal("barrettes dépareillées : pas annoncées comme identiques", "2 barrettes différentes", MaquettePc.Construit(pc).Pieces.First(p => p.Cle == "memoire").Nom);

            string f = CatalogueTests.Source("MaquettePcForm.cs") ?? "";
            Banc.Verifie("aucun relevé sur le fil graphique", true, f.Contains("Task.Run"));
            Banc.Verifie("aucun relevé quand la fenêtre est réduite", true, f.Contains("FormWindowState.Minimized"));
            Banc.Verifie("se tourne aussi au clavier", true, f.Contains("Keys.Left"));
        }

        private static MaquettePc.Materiel Panne(MaquettePc.Materiel pc) { pc.Disques[0].Sante = 2; pc.Disques[0].TempC = 30; return pc; }
    }
}
