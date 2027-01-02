using System;
using System.Linq;

namespace BTOptimizer.Tests
{
    /// <summary>Entraînement à la visée : projection, touches, statistiques.</summary>
    internal static class ViseeTests
    {
        private static void Egal(string quoi, object attendu, object obtenu)
        {
            System.Func<object, string> t = x => System.Convert.ToString(x, System.Globalization.CultureInfo.InvariantCulture);
            Banc.Egal(quoi, t(attendu), t(obtenu));
        }

        public static void Tout()
        {
            Banc.Titre("Entraînement à la visée");

            var c = new Visee.Camera();
            double x, y, r;
            Banc.Verifie("cible droit devant : visible", true, Visee.Projette(c, new Visee.Cible { Lacet = 0, Tangage = 0, Rayon = 2 }, 1000, 600, out x, out y, out r));
            Egal("cible droit devant : au centre", "500 300", Math.Round(x) + " " + Math.Round(y));
            Visee.Projette(c, new Visee.Cible { Lacet = 10, Tangage = 5, Rayon = 2 }, 1000, 600, out x, out y, out r);
            Banc.Verifie("cible à droite et en haut", true, x > 500 && y < 300 && r > 0);
            Banc.Verifie("cible derrière : invisible", false, Visee.Projette(c, new Visee.Cible { Lacet = 180, Rayon = 2 }, 1000, 600, out x, out y, out r));
            // Bord horizontal de l'image = moitié du champ de vision.
            Visee.Projette(c, new Visee.Cible { Lacet = Visee.ChampHorizontal / 2, Rayon = 1 }, 1000, 600, out x, out y, out r);
            Egal("le champ de vision remplit l'image", 1000.0, Math.Round(x, 3));

            // La souris tourne la vue exactement comme le réglage converti : un tour = cm/360.
            double parPas = Visee.DegresParPas(20.782, 800);
            Egal("même sensibilité que CS2 à 2,5", 0.055, Math.Round(parPas, 4));
            Egal("distance inconnue : valeur moyenne, jamais zéro", true, Visee.DegresParPas(0, 0) > 0);
            c.Tourne(100, 0, 0.1);
            Egal("souris à droite : la vue tourne à droite", 10.0, Math.Round(c.Lacet, 6));
            c.Tourne(0, -5000, 0.1);
            Egal("la vue ne passe pas par-dessus la tête", 89.0, c.Tangage);
            c = new Visee.Camera { Lacet = 170 };
            c.Tourne(200, 0, 0.1);
            Egal("le tour complet reboucle", -170.0, Math.Round(c.Lacet, 6));

            c = new Visee.Camera { Lacet = 10, Tangage = 5 };
            Banc.Verifie("viseur dans la cible : touché", true, Visee.Touche(c, new Visee.Cible { Lacet = 11, Tangage = 5, Rayon = 1.5 }));
            Banc.Verifie("viseur à côté : manqué", false, Visee.Touche(c, new Visee.Cible { Lacet = 12, Tangage = 5, Rayon = 1.5 }));
            Banc.Verifie("touche à travers la jonction ±180°", true,
                Visee.Touche(new Visee.Camera { Lacet = 179.5 }, new Visee.Cible { Lacet = -179.5, Rayon = 1.5 }));

            foreach (Visee.Regle regle in Visee.Regles)
            {
                if (regle.RayonMax <= 0) continue;   // suivi et réflexes : pas de tirage
                var h = new Random(1);
                Visee.Cible prec = null;
                bool loin = true, borne = true;
                for (int i = 0; i < 500; i++)
                {
                    Visee.Cible n = Visee.Nouvelle(h, regle, new[] { prec });
                    if (prec != null) loin &= Visee.Ecart(n.Lacet, n.Tangage, prec.Lacet, prec.Tangage) >= regle.Ecart;
                    borne &= Math.Abs(n.Lacet) <= regle.DemiLargeur && Math.Abs(n.Tangage) <= regle.DemiHauteur && n.Rayon >= regle.RayonMin && n.Rayon <= regle.RayonMax;
                    prec = n;
                }
                Banc.Verifie(regle.Nom + " : jamais sur la précédente", true, loin);
                Banc.Verifie(regle.Nom + " : dans la zone et à la taille prévues", true, borne);
            }
            Egal("une règle par exercice ; l'arène a les siennes dans la page", Enum.GetValues(typeof(Visee.Exercice)).Length - 1, Visee.Regles.Select(r1 => r1.Exercice).Distinct().Count());
            Arene();
            SensibilitesDeLaPage();
            Egal("zone trop pleine : une cible quand même, sans boucle infinie", true,
                Visee.Nouvelle(new Random(1), new Visee.Regle { Ecart = 50, DemiLargeur = 1, DemiHauteur = 1 }, new[] { new Visee.Cible() }) != null);

            Visee.Regle mobiles = Visee.RegleDe(Visee.Exercice.Mobiles);
            Visee.Cible mo = Visee.Nouvelle(new Random(3), mobiles, null);
            bool dansZone = true, deplacee = false, bonneAllure = true;
            for (int i = 0; i < 4000; i++)
            {
                double l0 = mo.Lacet;
                Visee.Bouge(mo, mobiles, 0.015);
                deplacee |= mo.Lacet != l0;
                bonneAllure &= Math.Abs(mo.Lacet - l0) <= mobiles.Vitesse * 1.3 * 0.015 + 1e-9;
                dansZone &= Math.Abs(mo.Lacet) <= mobiles.DemiLargeur && Math.Abs(mo.Tangage) <= mobiles.DemiHauteur;
            }
            Banc.Verifie("cibles mobiles : elles bougent, sans quitter la zone ni sauter", true, deplacee && dansZone && bonneAllure);
            Visee.Cible gel = new Visee.Cible { Lacet = 3 };
            Visee.Bouge(gel, Visee.RegleDe(Visee.Exercice.Cibles), 1);
            Egal("cible fixe : elle ne bouge pas", 3.0, gel.Lacet);
            Visee.Bouge(mo, mobiles, 30);
            Banc.Verifie("fenêtre figée un moment : la cible reste dans la zone", true, Math.Abs(mo.Lacet) <= mobiles.DemiLargeur && Math.Abs(mo.Tangage) <= mobiles.DemiHauteur);

            var perso = new Visee.Perso { Nombre = 5, Taille = 0, Zone = 2, Vie = 2, Mobiles = true, Secondes = 120 };
            Visee.Regle rp = Visee.ReglePerso(perso);
            Egal("exercice perso : les réglages passent dans la règle", "5 1000 120 True", rp.Nombre + " " + rp.VieMs + " " + rp.Secondes + " " + (rp.Vitesse > 0));
            Egal("exercice perso : enregistré puis relu", Visee.EcritPerso(perso), Visee.EcritPerso(Visee.LitPerso(Visee.EcritPerso(perso))));
            Egal("exercice perso : ligne abîmée ou hors bornes, réglages de départ", 3, new[] { null, "abc", "99|7|1|1|1|0" }
                .Count(x1 => Visee.EcritPerso(Visee.LitPerso(x1)) == Visee.EcritPerso(new Visee.Perso())));
            Banc.Verifie("exercice perso : hors des records, ses règles changent", true, !Visee.CompteRecord(Visee.Exercice.Perso) && Visee.CompteRecord(Visee.Exercice.Cibles));
            bool toutes = true;
            for (int n1 = 1; n1 <= 5; n1++) for (int t1 = 0; t1 < 3; t1++) for (int z1 = 0; z1 < 3; z1++)
            {
                Visee.Regle r2 = Visee.ReglePerso(new Visee.Perso { Nombre = n1, Taille = t1, Zone = z1 });
                var l2 = new System.Collections.Generic.List<Visee.Cible>();
                for (int i = 0; i < n1; i++) l2.Add(Visee.Nouvelle(new Random(i + 7 * n1), r2, l2));
                toutes &= l2.All(c1 => Math.Abs(c1.Lacet) <= r2.DemiLargeur && c1.Rayon > 0);
            }
            Banc.Verifie("exercice perso : chaque combinaison donne des cibles valables", true, toutes);

            Visee.Regle eclair = Visee.RegleDe(Visee.Exercice.Eclair);
            Visee.Cible ec = Visee.Nouvelle(new Random(2), eclair, null, 1000);
            double neuf = ec.Rayon;
            Egal("cible éclair : entière à l'apparition", true, Visee.Vit(ec, eclair, 1000) && ec.Rayon == neuf);
            Egal("cible éclair : moitié à mi-vie", Math.Round(neuf / 2, 6), Visee.Vit(ec, eclair, 1000 + eclair.VieMs / 2) ? Math.Round(ec.Rayon, 6) : -1);
            Egal("cible éclair : disparaît", false, Visee.Vit(ec, eclair, 1000 + eclair.VieMs));

            var fuyard = new Visee.Fuyard(); var hf = new Random(3);
            bool dedans = true, bouge = false; int virages = 0; double avantL = 0, avantV = 0;
            for (int i = 0; i < 6000; i++)
            {
                fuyard.Avance(0.01, hf);
                double v = fuyard.Cible.Lacet - avantL; avantL = fuyard.Cible.Lacet;
                if (v * avantV < 0) virages++;
                avantV = v; bouge |= v != 0;
                dedans &= Math.Abs(fuyard.Cible.Lacet) <= 26 && Math.Abs(fuyard.Cible.Tangage) <= 9;
            }
            Egal("suivi nerveux : reste à l'écran et bouge", true, dedans && bouge);
            Egal("suivi nerveux : change souvent de sens en une minute", true, virages > 30);

            var s = new Visee.Seance { Exercice = Visee.Exercice.Cibles };
            Egal("rien tiré : précision nulle, pas de division par zéro", 0, s.Precision);
            Egal("rien touché : temps moyen nul", 0, s.MsParCible);
            s.Tir(true, 400); s.Tir(false, 700); s.Tir(true, 1000);
            Egal("précision", 67, s.Precision);
            Egal("temps moyen entre deux cibles touchées", 500, s.MsParCible);
            Egal("touchées", 2, s.Touches);
            var t = new Visee.Seance { Exercice = Visee.Exercice.Suivi };
            t.Suit(true, 300); t.Suit(false, 100);
            Egal("suivi : part du temps sur la cible", 75, t.Precision);
            Egal("score du suivi : la part du temps", 75, t.Score);
            Egal("score des cibles : les touches, pondérées par la précision", 1, s.Score);

            var pe = new Visee.Seance { Exercice = Visee.Exercice.Eclair };
            pe.Tir(true, 500); pe.Perdues = 1;
            Egal("cible perdue : elle coûte comme un tir raté", 50, pe.Precision);

            var re = new Visee.Seance { Exercice = Visee.Exercice.Reflexe };
            foreach (double ms in new double[] { 200, 210, -1, 220, 900 }) re.Reflexe(ms);
            Egal("réflexes : délai médian, un raté ne le fausse pas", 215, re.Score);
            Egal("réflexes : le clic avant le signal est compté à part", "5 4", re.Tirs + " " + re.Touches);

            var serie = new System.Collections.Generic.List<Visee.Resultat>();
            for (int i = 0; i < 9; i++) serie.Add(new Visee.Resultat { Quand = new DateTime(2026, 12, 1).AddDays(i), Exercice = Visee.Exercice.Reflexe, Score = i < 5 ? 250 : 200 });
            Egal("progression : muette avant dix séances", null, Visee.Progression(serie, Visee.Exercice.Reflexe));
            serie.Add(new Visee.Resultat { Quand = new DateTime(2026, 12, 20), Exercice = Visee.Exercice.Reflexe, Score = 200 });
            Egal("progression des réflexes : plus court = mieux", 20, Visee.Progression(serie, Visee.Exercice.Reflexe));
            Egal("record des réflexes : le plus court", 200, Visee.Meilleur(serie, Visee.Exercice.Reflexe));
            Egal("record battu seulement par plus court", "True False", Visee.EstRecord(serie, Visee.Exercice.Reflexe, 190) + " " + Visee.EstRecord(serie, Visee.Exercice.Reflexe, 210));
            Egal("première séance : c'est un record", true, Visee.EstRecord(new Visee.Resultat[0], Visee.Exercice.Cibles, 3));
            Egal("score nul : jamais un record", false, Visee.EstRecord(new Visee.Resultat[0], Visee.Exercice.Cibles, 0));
            Egal("derniers scores : les plus récents, dans l'ordre", "200,200", string.Join(",", Visee.Derniers(serie, Visee.Exercice.Reflexe, 2)));
            Egal("score affiché avec son unité", "215 ms / 75 % / 12 / —", string.Join(" / ", Visee.TexteScore(Visee.Exercice.Reflexe, 215),
                Visee.TexteScore(Visee.Exercice.Nerveux, 75), Visee.TexteScore(Visee.Exercice.Micro, 12), Visee.TexteScore(Visee.Exercice.Micro, 0)));

            var j = new System.Collections.Generic.List<string>();
            j.Add(Visee.Ecrit(new DateTime(2026, 12, 27, 20, 0, 0), s));
            j.Add(Visee.Ecrit(new DateTime(2026, 12, 27, 20, 5, 0), t));
            j.Add("ligne|abîmée"); j.Add("");
            var lues = Visee.Lit(j);
            Egal("historique : les lignes abîmées sont ignorées", 2, lues.Count);
            Egal("meilleur score par exercice", 75, Visee.Meilleur(lues, Visee.Exercice.Suivi));
            Egal("aucune séance : pas de record", 0, Visee.Meilleur(Visee.Lit(null), Visee.Exercice.Cibles));

            string f = CatalogueTests.Source("ViseeForm.cs") + CatalogueTests.Source("SourisBrute.cs");
            // Windows ne livre le minuteur que file vide : une souris à 1000 Hz et plus figerait les cibles tant qu'elle bouge.
            int entree = f.IndexOf("protected override void WndProc");
            Banc.Verifie("les cibles avancent aussi pendant que la souris bouge", true, f.Substring(entree, f.IndexOf("base.WndProc", entree) - entree).Contains("Avance()"));
            Banc.Verifie("l'exercice n'ouvre, ne lit et ne vise aucun autre programme", false,
                f.Contains("OpenProcess") || f.Contains("ReadProcessMemory") || f.Contains("SendInput") || f.Contains("RIDEV_INPUTSINK"));
            Banc.Verifie("le pointeur est toujours rendu", true, f.Contains("OnDeactivate") && f.Contains("Cursor.Clip = Rectangle.Empty"));
        }

        /// <summary>Une partie de l'arène arrive de la page : bornée, et jamais un record de la visée classique.</summary>
        private static void Arene()
        {
            var quand = new DateTime(2027, 1, 2, 18, 30, 0);
            Egal("arène : la partie devient une ligne du journal", "2027-01-02 18:30|Arene|16380|82|640", Visee.LigneArene("16380|82|640|60", quand));
            Visee.Resultat lu = Visee.Lit(new[] { Visee.LigneArene("16380|82|640|60", quand) }).Single();
            Egal("arène : relue telle quelle", "Arene 16380 82 640", lu.Exercice + " " + lu.Score + " " + lu.Precision + " " + lu.MsParCible);
            Banc.Verifie("arène : hors des records, chaque mode a son échelle", true, !Visee.CompteRecord(Visee.Exercice.Arene));
            foreach (string faux in new[] { null, "", "12|80|500", "a|80|500|60", "-5|80|500|60", "100|101|500|60", "100|80|-1|60", "100|80|500|99999", "9999999999|80|500|60", "100|80|500|60|1" })
                Banc.Verifie("arène : « " + faux + " » refusé", true, Visee.LigneArene(faux, quand) == null);
            Banc.Verifie("arène : une partie de moins de 15 s ou sans point n'est pas un entraînement", true,
                Visee.LigneArene("100|80|500|14", quand) == null && Visee.LigneArene("0|0|0|60", quand) == null);
        }

        /// <summary>La page convertit avec ses propres constantes : elles doivent être celles d'ONYX.</summary>
        private static void SensibilitesDeLaPage()
        {
            string ts = System.IO.File.ReadAllText(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(CatalogueTests.Chemin("Visee.cs")), "..", "interface", "src", "aim", "balistique.ts"));
            var page = System.Text.RegularExpressions.Regex.Matches(ts, "nom: \"([^\"]+)\", yaw: ([0-9.]+), decimales: ([0-9]+)").Cast<System.Text.RegularExpressions.Match>()
                .Select(m => m.Groups[1].Value + "|" + double.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture).ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "|" + m.Groups[3].Value).OrderBy(x => x, StringComparer.Ordinal);
            var onyx = Sensibilite.Jeux.Select(j => j.Nom + "|" + j.Degres.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "|" + j.Decimales).OrderBy(x => x, StringComparer.Ordinal);
            Egal("arène : mêmes degrés par pas que le convertisseur d'ONYX", string.Join("\n", onyx), string.Join("\n", page));
        }
    }
}
