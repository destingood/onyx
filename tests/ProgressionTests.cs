using System;
using System.Collections.Generic;
using System.Linq;

namespace BTOptimizer.Tests
{
    internal static class ProgressionTests
    {
        private static readonly DateTime Lundi = new DateTime(2026, 12, 28);   // un lundi
        private static readonly DateTime Jeudi = Lundi.AddDays(3).AddHours(20);

        private static JournalJeu.Partie Partie(DateTime debut, int minutes, string jeu = "Fortnite")
        {
            return new JournalJeu.Partie { Jeu = jeu, Debut = debut, Secondes = minutes * 60 };
        }
        private static Visee.Resultat Seance(DateTime quand, int score, Visee.Exercice e = Visee.Exercice.Cibles)
        {
            return new Visee.Resultat { Quand = quand, Exercice = e, Score = score, Precision = 90, MsParCible = 500 };
        }
        private static Progression.Donnees Vide() { return new Progression.Donnees(); }

        public static void Tout()
        {
            Niveaux();
            Gains();
            Series();
            Defis();
            Fichier();
            Regles();
        }

        private static void Niveaux()
        {
            Banc.Titre("Progression : niveaux");
            Banc.Egal("seuils : 100, puis 50 de plus à chaque niveau", "0 100 250 450", string.Join(" ", new[] { 1, 2, 3, 4 }.Select(Progression.Seuil)));
            Banc.Egal("niveau juste avant, au seuil, juste après", "1 2 2 3", string.Join(" ", new[] { 99, 100, 249, 250 }.Select(Progression.Niveau)));
            Banc.Egal("XP négative : niveau 1", 1, Progression.Niveau(-50));
            Banc.Egal("avancement dans le niveau", "50 150", Progression.DansNiveau(150) + " " + Progression.TailleNiveau(150));
            Banc.Verifie("un rang à chaque niveau, jamais vide", true, Enumerable.Range(1, 60).All(n => !string.IsNullOrEmpty(Progression.Rang(n))));
            Banc.Egal("premier et dernier rang", "Recrue Onyx", Progression.Rang(1) + " " + Progression.Rang(60));
            Banc.Egal("prochain rang annoncé", 5, Progression.ProchainRang(1));
            Banc.Egal("plus de rang après le dernier", 0, Progression.ProchainRang(60));
        }

        private static void Gains()
        {
            Banc.Titre("Progression : gains");
            var e = new Progression.Etat();
            var d = Vide();
            Banc.Egal("rien à compter", 0, HorsDefis(Progression.Avance(e, d, Jeudi)));

            d.Parties.Add(Partie(Lundi.AddHours(10), 5));
            Banc.Egal("une partie de 5 minutes ne rapporte rien", 0, HorsDefis(Progression.Avance(e, d, Jeudi)));

            d.Parties.Add(Partie(Lundi.AddHours(12), 40));
            Banc.Egal("une partie d'au moins 10 minutes", Progression.XpPartie, HorsDefis(Progression.Avance(e, d, Jeudi)));
            Banc.Egal("jamais comptée deux fois", 0, HorsDefis(Progression.Avance(e, d, Jeudi)));

            // Le but n'est pas de faire jouer plus longtemps : au-delà de trois parties par jour, plus rien.
            for (int i = 0; i < 6; i++) d.Parties.Add(Partie(Lundi.AddHours(13 + i), 30));
            Banc.Egal("trois parties par jour au plus", 2 * Progression.XpPartie, HorsDefis(Progression.Avance(e, d, Jeudi)));

            e = new Progression.Etat(); d = Vide();
            d.Seances.Add(Seance(Lundi.AddHours(9), 40));
            Banc.Egal("première séance : pas encore un record", Progression.XpSeance, HorsDefis(Progression.Avance(e, d, Jeudi)));
            d.Seances.Add(Seance(Lundi.AddHours(9).AddMinutes(5), 45));
            Banc.Egal("record battu", Progression.XpSeance + Progression.XpRecord, HorsDefis(Progression.Avance(e, d, Jeudi)));
            d.Seances.Add(Seance(Lundi.AddHours(9).AddMinutes(5), 30));
            Banc.Egal("deux séances dans la même minute : la seconde compte aussi", Progression.XpSeance, HorsDefis(Progression.Avance(e, d, Jeudi)));
            d.Seances.Add(Seance(Lundi.AddHours(10), 300, Visee.Exercice.Reflexe));
            d.Seances.Add(Seance(Lundi.AddHours(11), 250, Visee.Exercice.Reflexe));
            Banc.Egal("réflexes : le plus petit délai est le record", 2 * Progression.XpSeance + Progression.XpRecord, HorsDefis(Progression.Avance(e, d, Jeudi)));
            d.Seances.Add(Seance(Lundi.AddHours(12), 0));
            Banc.Egal("séance sans résultat : rien", 0, HorsDefis(Progression.Avance(e, d, Jeudi)));

            e = new Progression.Etat(); d = Vide();
            d.Gestes.Add(new Progression.Geste { Quand = Lundi.AddHours(9), Quoi = Progression.Bilan });
            d.Gestes.Add(new Progression.Geste { Quand = Lundi.AddHours(10), Quoi = Progression.Bilan });
            Banc.Egal("un bilan par jour", Progression.XpBilan, HorsDefis(Progression.Avance(e, d, Jeudi)));

            e = new Progression.Etat(); d = Vide();
            d.Badges["explorateur"] = 1; d.Badges["grandludo"] = 3;
            Progression.Resultat r = Progression.Avance(e, d, Jeudi);
            Banc.Egal("badges : 50 par palier", 200, r.Xp);
            Banc.Egal("badges : une seule fois", 0, Progression.Avance(e, d, Jeudi).Xp);
            Banc.Egal("montée de niveau signalée", "1 2", r.NiveauAvant + " " + r.NiveauApres);
        }

        private static int HorsDefis(Progression.Resultat r) { return r.Gains.Where(g => !g.Defi).Sum(g => g.Xp); }

        private static void Series()
        {
            Banc.Titre("Progression : série de semaines");
            int s = Progression.Semaine(Jeudi);
            Banc.Egal("lundi et dimanche : même semaine", s, Progression.Semaine(Lundi.AddDays(6).AddHours(23)));
            Banc.Egal("le lundi suivant : semaine d'après", s + 1, Progression.Semaine(Lundi.AddDays(7)));
            Banc.Egal("aucune semaine", 0, Progression.Serie(new int[0], Jeudi));
            Banc.Egal("trois semaines de suite", 3, Progression.Serie(new[] { s, s - 1, s - 2 }, Jeudi));
            Banc.Egal("semaine en cours pas encore active : la série tient", 2, Progression.Serie(new[] { s - 1, s - 2 }, Jeudi));
            Banc.Egal("une semaine manquée ne casse rien", 3, Progression.Serie(new[] { s, s - 2, s - 3 }, Jeudi));
            Banc.Egal("deux semaines manquées : on repart", 1, Progression.Serie(new[] { s, s - 3, s - 4 }, Jeudi));
        }

        private static void Defis()
        {
            Banc.Titre("Progression : défis de la semaine");
            int s = Progression.Semaine(Jeudi);
            List<Progression.Defi> trois = Progression.DefisDe(s);
            Banc.Egal("trois défis, un par famille", "Jeu PC Visee", string.Join(" ", trois.Select(x => x.Famille.ToString()).OrderBy(x => x, StringComparer.Ordinal)));
            Banc.Egal("toujours les mêmes pour une semaine donnée", string.Join(",", trois.Select(x => x.Id)), string.Join(",", Progression.DefisDe(s).Select(x => x.Id)));
            var vus = new HashSet<string>(Enumerable.Range(s, 12).SelectMany(n => Progression.DefisDe(n)).Select(x => x.Id));
            Banc.Egal("tous reviennent en douze semaines", Progression.Catalogue.Length, vus.Count);
            Banc.Verifie("numéro de semaine absurde accepté", true, Progression.DefisDe(-7).Count == 3);

            // Une semaine où chaque défi est rempli, quel que soit le tirage.
            var d = Vide();
            for (int j = 0; j < 4; j++) d.Parties.Add(Partie(Lundi.AddDays(j).AddHours(12), 30, j % 2 == 0 ? "Fortnite" : "Valorant"));
            var ex = new[] { Visee.Exercice.Cibles, Visee.Exercice.Micro, Visee.Exercice.Suivi };
            for (int i = 0; i < 6; i++) d.Seances.Add(Seance(Lundi.AddDays(i / 2).AddHours(9 + i), 30 + i, ex[i % 3]));
            foreach (string quoi in new[] { Progression.Bilan, Progression.Match, Progression.Entretien })
                d.Gestes.Add(new Progression.Geste { Quand = Lundi.AddDays(1).AddHours(9), Quoi = quoi });
            foreach (Progression.Defi x in Progression.Catalogue)
                Banc.Verifie("défi faisable : " + x.Titre, true, Progression.Fait(x, d, s) >= x.But);
            Banc.Egal("semaine suivante : tout repart de zéro", 0, Progression.Catalogue.Sum(x => Progression.Fait(x, d, s + 1)));

            var e = new Progression.Etat();
            Progression.Resultat r = Progression.Avance(e, d, Jeudi);
            Banc.Egal("trois défis payés, plus la prime", 4, r.Gains.Count(g => g.Defi));
            Banc.Egal("payés une seule fois", 0, Progression.Avance(e, d, Jeudi).Xp);

            // ONYX fermé dimanche soir juste après la partie : le défi rempli n'est pas perdu.
            e = new Progression.Etat();
            Banc.Egal("semaine d'avant payée au retour", 4, Progression.Avance(e, d, Lundi.AddDays(8)).Gains.Count(g => g.Defi));

            Banc.Egal("temps restant : jours", "encore 4 jours", Progression.Reste(Jeudi.Date));
            Banc.Egal("temps restant : dernier jour", "dernier jour", Progression.Reste(Lundi.AddDays(6).AddHours(15)));
            Banc.Egal("temps restant : deux jours", "encore 2 jours", Progression.Reste(Lundi.AddDays(5).AddHours(15)));
        }

        private static void Fichier()
        {
            Banc.Titre("Progression : fichier");
            var d = Vide();
            d.Parties.Add(Partie(Lundi.AddHours(12), 40)); d.Badges["explorateur"] = 1;
            d.Seances.Add(Seance(Lundi.AddHours(9), 40));
            d.Gestes.Add(new Progression.Geste { Quand = Lundi.AddHours(9), Quoi = Progression.Bilan });
            var e = new Progression.Etat(); Progression.Avance(e, d, Jeudi);
            Progression.Etat relu = Progression.Lit(Progression.Ecrit(e).Split('\n'));
            Banc.Egal("aller-retour : même XP", e.Xp, relu.Xp);
            Banc.Egal("aller-retour : rien n'est recompté", 0, Progression.Avance(relu, d, Jeudi).Xp);
            Banc.Egal("aller-retour : même série", Progression.Serie(e.Semaines, Jeudi), Progression.Serie(relu.Semaines, Jeudi));
            Banc.Verifie("absent : premier lancement", true, Progression.Lit(null).Neuf);
            Banc.Verifie("relu : plus neuf", false, relu.Neuf);
            Banc.Egal("lignes abîmées ignorées", 120, Progression.Lit(new[] { "xp|120", "xp|abc", "partie|hier", "?", "", "semaine|x" }).Xp);
            List<Progression.Geste> g = Progression.LitGestes(new[] { Progression.EcritGeste(Lundi.AddHours(9), Progression.Match), "x|y", "2026-12-28 09:00:00|inconnu" });
            Banc.Egal("gestes : relus, inconnus ignorés", "1 match", g.Count + " " + g[0].Quoi);
        }

        private static void Regles()
        {
            Banc.Titre("Progression : promesses");
            string src = CatalogueTests.Source("Progression.cs") + CatalogueTests.Source("ProgressionMachine.cs");
            Banc.Verifie("aucune XP pour des réglages cochés", true, src.Contains("b.Page != 1"));
            Banc.Verifie("jamais réservé à ONYX Pro", false, src.Contains("OffrePro"));
            Banc.Verifie("aucun texte de défi ne parle de payer ou d'appliquer un réglage", false,
                Progression.Catalogue.Any(x => (x.Titre + x.Detail).Contains("Pro ") || (x.Titre + x.Detail).Contains("réglage")));
        }
    }
}
