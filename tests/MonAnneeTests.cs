using System;
using System.Collections.Generic;
using System.Linq;

namespace BTOptimizer.Tests
{
    internal static class MonAnneeTests
    {
        private static JournalJeu.Partie Partie(DateTime debut, int minutes, string jeu, double fps = 0)
        {
            return new JournalJeu.Partie { Jeu = jeu, Debut = debut, Secondes = minutes * 60, FpsMoyen = fps };
        }

        public static void Tout()
        {
            Banc.Titre("Mon année");
            var fin = new DateTime(2026, 12, 31, 20, 0, 0);
            var parties = new List<JournalJeu.Partie>
            {
                Partie(new DateTime(2025, 12, 31, 20, 0, 0), 600, "Vieux jeu", 900),
                Partie(new DateTime(2026, 3, 7, 21, 0, 0), 120, "Fortnite", 240),     // samedi
                Partie(new DateTime(2026, 3, 14, 21, 0, 0), 90, "Fortnite", 180),     // samedi
                Partie(new DateTime(2026, 11, 4, 18, 0, 0), 60, "Valorant", 400)      // mercredi
            };
            var seances = new List<Visee.Resultat>
            {
                new Visee.Resultat { Quand = new DateTime(2025, 6, 1), Exercice = Visee.Exercice.Cibles, Score = 20 },
                new Visee.Resultat { Quand = new DateTime(2026, 6, 1), Exercice = Visee.Exercice.Cibles, Score = 30 },
                new Visee.Resultat { Quand = new DateTime(2026, 6, 2), Exercice = Visee.Exercice.Cibles, Score = 25 }
            };
            MonAnnee.Resultat r = MonAnnee.Calcule(parties, seances, 2026);
            Banc.Egal("l'année d'avant ne compte pas", "3 16200", r.Parties + " " + r.Secondes);
            Banc.Egal("jeu de l'année", "Fortnite 12600", r.Jeu + " " + r.JeuSecondes);
            Banc.Egal("nombre de jeux", 2, r.Jeux);
            Banc.Egal("meilleure moyenne de FPS et son jeu", "400 Valorant", r.Fps.ToString("0") + " " + r.FpsJeu);
            Banc.Egal("jour préféré, au temps joué", "Saturday", r.Jour.ToString());
            Banc.Egal("mois le plus joué", 3, r.Mois);
            Banc.Egal("partie la plus longue", 7200, r.PlusLongue);
            Banc.Egal("jours différents", 3, r.JoursJoues);
            Banc.Egal("visée : séances et records de l'année", "2 1", r.Seances + " " + r.Records);

            Banc.Egal("fin décembre : l'année en cours", 2026, MonAnnee.Annee(parties, fin));
            Banc.Egal("en janvier : l'année qui vient de finir", 2026, MonAnnee.Annee(parties, new DateTime(2027, 1, 12)));
            Banc.Egal("en janvier sans partie l'année d'avant : l'année en cours", 2030, MonAnnee.Annee(parties, new DateTime(2030, 1, 12)));
            Banc.Egal("depuis février : l'année en cours", 2027, MonAnnee.Annee(parties, new DateTime(2027, 2, 1)));

            List<MonAnnee.Ecran> ecrans = MonAnnee.Ecrans(r, 7, "Challenger", 12);
            Banc.Egal("huit écrans quand tout est connu", 8, ecrans.Count);
            Banc.Verifie("chaque écran a un titre, une valeur, un détail", true,
                ecrans.All(x => !string.IsNullOrEmpty(x.Titre) && !string.IsNullOrEmpty(x.Valeur) && !string.IsNullOrEmpty(x.Detail)));
            Banc.Verifie("sans FPS mesurés ni visée : ces écrans disparaissent, aucun chiffre inventé", true,
                MonAnnee.Ecrans(MonAnnee.Calcule(parties.Take(1), null, 2025), 1, "Recrue", 0).All(x => x.Titre != "TON ENTRAÎNEMENT"));
            Banc.Egal("un seul badge : pas de pluriel bancal", "Recrue", MonAnnee.Ecrans(MonAnnee.Calcule(parties.Take(1), null, 2025), 1, "Recrue", 1).First(x => x.Embleme).Detail);
            Banc.Egal("année vide : aucun écran", 0, MonAnnee.Ecrans(MonAnnee.Calcule(null, null, 2026), 1, "Recrue", 0).Count);
            Banc.Verifie("texte à partager : année, temps et jeu", true, new[] { "2026", "4 h 30", "Fortnite" }.All(MonAnnee.Texte(r).Contains));
        }
    }
}
