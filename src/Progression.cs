using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace BTOptimizer
{
    /// <summary>
    /// Niveaux, défis de la semaine et série (PUR). Tout vient de ce que le joueur a fait : parties, entraînement, bilans.
    /// Jamais du nombre de réglages cochés : ONYX conseille d'en appliquer peu. Trois parties par jour au plus rapportent,
    /// et la série compte en semaines : rien ne pousse à jouer plus longtemps ni à revenir chaque jour.
    /// </summary>
    internal static class Progression
    {
        public const int XpPartie = 20, XpSeance = 10, XpRecord = 40, XpBilan = 30, XpMatch = 10, XpEntretien = 20, XpBadge = 50, XpPrime = 50;
        private const int PartiesParJour = 3, SeancesParJour = 5, SecondesMini = 10 * 60;

        // Écrits dans bt-gestes.txt : en ajouter, jamais en renommer.
        public const string Bilan = "bilan", Match = "match", Entretien = "entretien";
        private static readonly string[] Connus = { Bilan, Match, Entretien };

        public sealed class Geste { public DateTime Quand; public string Quoi; }

        public sealed class Donnees
        {
            public List<JournalJeu.Partie> Parties = new List<JournalJeu.Partie>();
            public List<Visee.Resultat> Seances = new List<Visee.Resultat>();
            public List<Geste> Gestes = new List<Geste>();
            public Dictionary<string, int> Badges = new Dictionary<string, int>();   // identifiant → palier (1 à 3)
        }

        public sealed class Etat
        {
            public bool Neuf = true;
            public int Xp, XpVu;                 // XpVu : ce que l'accueil a déjà montré, pour animer la différence
            public DateTime Partie;              // fin de la dernière partie comptée
            public int Seances, Gestes;          // lignes déjà comptées : ces deux fichiers ne font que s'allonger
            public HashSet<string> Badges = new HashSet<string>(), Defis = new HashSet<string>();
            public HashSet<int> Semaines = new HashSet<int>();
        }

        public sealed class Gain { public string Quoi; public int Xp; public bool Defi; }

        public sealed class Resultat
        {
            public List<Gain> Gains = new List<Gain>();
            public int NiveauAvant, NiveauApres;
            public int Xp { get { return Gains.Sum(g => g.Xp); } }
        }

        // ------------------------------------------------------------------ niveaux

        /// <summary>XP totale pour atteindre ce niveau : 100 pour le deuxième, puis 50 de plus à chaque fois.</summary>
        public static int Seuil(int niveau) { int k = Math.Max(1, niveau) - 1; return 100 * k + 25 * k * (k - 1); }

        public static int Niveau(int xp) { int n = 1; while (xp >= Seuil(n + 1)) n++; return n; }
        public static int DansNiveau(int xp) { return Math.Max(0, xp) - Seuil(Niveau(xp)); }
        public static int TailleNiveau(int xp) { int n = Niveau(xp); return Seuil(n + 1) - Seuil(n); }

        private static readonly int[] Paliers = { 1, 5, 10, 15, 20, 30 };
        private static readonly string[] Rangs = { "Recrue", "Challenger", "Élite", "Maître", "Légende", "Onyx" };

        /// <summary>Position du rang, de 0 (Recrue) à 5 (Onyx).</summary>
        public static int IndiceRang(int niveau) { int i = 0; while (i + 1 < Paliers.Length && niveau >= Paliers[i + 1]) i++; return i; }
        public static string Rang(int niveau) { return Rangs[IndiceRang(niveau)]; }

        /// <summary>Niveau du prochain rang ; 0 quand il n'y en a plus.</summary>
        public static int ProchainRang(int niveau) { int i = IndiceRang(niveau) + 1; return i < Paliers.Length ? Paliers[i] : 0; }

        // ------------------------------------------------------------------ semaines

        private static readonly DateTime Origine = new DateTime(2001, 1, 1);   // un lundi

        public static int Semaine(DateTime d) { return (int)Math.Floor((d.Date - Origine).TotalDays / 7); }

        /// <summary>Semaines actives d'affilée. Une semaine manquée ne casse rien ; deux de suite, si.</summary>
        public static int Serie(IEnumerable<int> actives, DateTime maintenant)
        {
            var l = new HashSet<int>(actives ?? new int[0]);
            int n = 0, manquees = 0;
            for (int s = Semaine(maintenant); manquees < 2; s--)
            {
                if (l.Contains(s)) { n++; manquees = 0; }
                else if (s != Semaine(maintenant)) manquees++;   // la semaine en cours n'est pas finie : elle n'est pas manquée
            }
            return n;
        }

        /// <summary>Temps restant avant les défis suivants.</summary>
        public static string Reste(DateTime maintenant)
        {
            int jours = 7 - ((int)maintenant.DayOfWeek + 6) % 7;
            return jours == 1 ? "dernier jour" : "encore " + jours + " jours";
        }

        // ------------------------------------------------------------------ défis

        public enum Famille { Jeu, Visee, PC }

        public sealed class Defi
        {
            public string Id, Titre, Detail;
            public Famille Famille;
            public int But, Xp;
            internal Func<Donnees, Func<DateTime, bool>, int> Compte;   // le filtre dit si une date est dans la semaine
        }

        public static readonly Defi[] Catalogue =
        {
            new Defi { Id = "jours", Famille = Famille.Jeu, Titre = "Joue 3 jours différents", Detail = "Des parties d'au moins 10 minutes.", But = 3, Xp = 60,
                Compte = (d, f) => Comptees(d, f).Select(p => p.Debut.Date).Distinct().Count() },
            new Defi { Id = "deuxjeux", Famille = Famille.Jeu, Titre = "Joue à 2 jeux différents", Detail = "Ressors un jeu oublié de ta bibliothèque.", But = 2, Xp = 60,
                Compte = (d, f) => Comptees(d, f).Select(p => p.Jeu).Distinct(StringComparer.OrdinalIgnoreCase).Count() },
            new Defi { Id = "parties", Famille = Famille.Jeu, Titre = "Termine 4 parties", Detail = "Des parties d'au moins 10 minutes.", But = 4, Xp = 60,
                Compte = (d, f) => Comptees(d, f).Count() },

            new Defi { Id = "seances", Famille = Famille.Visee, Titre = "Fais 5 séances de visée", Detail = "Une minute chacune, l'exercice que tu veux.", But = 5, Xp = 60,
                Compte = (d, f) => Reussies(d, f).Count() },
            new Defi { Id = "exercices", Famille = Famille.Visee, Titre = "Essaie 3 exercices de visée", Detail = "Cibles, suivi, réflexes : change d'habitude.", But = 3, Xp = 60,
                Compte = (d, f) => Reussies(d, f).Select(r => r.Exercice).Distinct().Count() },
            new Defi { Id = "record", Famille = Famille.Visee, Titre = "Bats un record de visée", Detail = "Fais mieux que ton meilleur score sur un exercice.", But = 1, Xp = 80,
                Compte = (d, f) => Records(d.Seances).Count(r => f(r.Quand)) },
            new Defi { Id = "deuxjours", Famille = Famille.Visee, Titre = "Entraîne-toi 2 jours différents", Detail = "Deux petites séances valent mieux qu'une longue.", But = 2, Xp = 60,
                Compte = (d, f) => Reussies(d, f).Select(r => r.Quand.Date).Distinct().Count() },

            new Defi { Id = "bilan", Famille = Famille.PC, Titre = "Fais le bilan de ton PC", Detail = "Une note sur 100 et ce qu'il faut surveiller.", But = 1, Xp = 40,
                Compte = (d, f) => Faits(d, f, Bilan) },
            new Defi { Id = "match", Famille = Famille.PC, Titre = "Vérifie ton PC avant un match", Detail = "Le contrôle « Prêt pour le match ? » prend quelques secondes.", But = 1, Xp = 40,
                Compte = (d, f) => Faits(d, f, Match) },
            new Defi { Id = "entretien", Famille = Famille.PC, Titre = "Fais l'entretien de ton PC", Detail = "Choisis une opération dans Check up.", But = 1, Xp = 40,
                Compte = (d, f) => Faits(d, f, Entretien) }
        };

        private static IEnumerable<JournalJeu.Partie> Comptees(Donnees d, Func<DateTime, bool> f) { return d.Parties.Where(p => p.Secondes >= SecondesMini && f(p.Debut)); }
        private static IEnumerable<Visee.Resultat> Reussies(Donnees d, Func<DateTime, bool> f) { return d.Seances.Where(r => r.Score > 0 && f(r.Quand)); }
        private static int Faits(Donnees d, Func<DateTime, bool> f, string quoi) { return d.Gestes.Count(g => g.Quoi == quoi && f(g.Quand)); }

        /// <summary>Séances qui ont battu un score précédent du même exercice. La première séance n'est pas un record.</summary>
        public static List<Visee.Resultat> Records(IEnumerable<Visee.Resultat> seances)
        {
            var meilleur = new Dictionary<Visee.Exercice, int>();
            var l = new List<Visee.Resultat>();
            foreach (Visee.Resultat r in seances ?? new Visee.Resultat[0])
            {
                if (r.Score <= 0 || !Visee.CompteRecord(r.Exercice)) continue;
                int m;
                if (!meilleur.TryGetValue(r.Exercice, out m)) { meilleur[r.Exercice] = r.Score; continue; }
                if (Visee.PlusPetitGagne(r.Exercice) ? r.Score >= m : r.Score <= m) continue;
                meilleur[r.Exercice] = r.Score; l.Add(r);
            }
            return l;
        }

        /// <summary>Les trois défis d'une semaine : un par famille, les mêmes pour tout le monde, sans connexion.</summary>
        public static List<Defi> DefisDe(int semaine)
        {
            var l = new List<Defi>();
            foreach (Famille f in new[] { Famille.Jeu, Famille.Visee, Famille.PC })
            {
                Defi[] choix = Catalogue.Where(d => d.Famille == f).ToArray();
                l.Add(choix[((semaine % choix.Length) + choix.Length) % choix.Length]);
            }
            return l;
        }

        /// <summary>Où en est un défi cette semaine-là, plafonné à son but.</summary>
        public static int Fait(Defi defi, Donnees d, int semaine) { return Math.Min(defi.But, defi.Compte(d, q => Semaine(q) == semaine)); }

        // ------------------------------------------------------------------ avancement

        /// <summary>Compte ce qui ne l'a pas encore été et met l'état à jour. Rappelée sans rien de neuf, elle ne donne rien.</summary>
        public static Resultat Avance(Etat e, Donnees d, DateTime maintenant)
        {
            var r = new Resultat { NiveauAvant = Niveau(e.Xp) };

            var parJour = new Dictionary<DateTime, int>();
            DateTime derniere = e.Partie;
            foreach (JournalJeu.Partie p in d.Parties.Where(x => x.Secondes >= SecondesMini).OrderBy(x => x.Debut.AddSeconds(x.Secondes)))
            {
                DateTime fin = p.Debut.AddSeconds(p.Secondes);
                int rang = Plus(parJour, p.Debut.Date);
                e.Semaines.Add(Semaine(p.Debut));
                if (fin <= e.Partie) continue;
                if (fin > derniere) derniere = fin;
                if (rang <= PartiesParJour) r.Gains.Add(new Gain { Quoi = "Partie terminée", Xp = XpPartie });
            }
            e.Partie = derniere;

            parJour.Clear();
            var records = new HashSet<Visee.Resultat>(Records(d.Seances));
            for (int i = 0; i < d.Seances.Count; i++)
            {
                Visee.Resultat s = d.Seances[i];
                if (s.Score <= 0) continue;
                int rang = Plus(parJour, s.Quand.Date);
                e.Semaines.Add(Semaine(s.Quand));
                if (i < e.Seances) continue;
                if (rang <= SeancesParJour) r.Gains.Add(new Gain { Quoi = "Séance de visée", Xp = XpSeance });
                if (records.Contains(s)) r.Gains.Add(new Gain { Quoi = "Record de visée battu", Xp = XpRecord });
            }
            e.Seances = d.Seances.Count;

            var faits = new HashSet<string>();
            for (int i = 0; i < d.Gestes.Count; i++)
            {
                Geste g = d.Gestes[i];
                e.Semaines.Add(Semaine(g.Quand));
                bool premier = faits.Add(g.Quoi + g.Quand.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
                if (i < e.Gestes || !premier) continue;   // chaque geste compte une fois par jour
                if (g.Quoi == Bilan) r.Gains.Add(new Gain { Quoi = "Bilan du PC", Xp = XpBilan });
                else if (g.Quoi == Match) r.Gains.Add(new Gain { Quoi = "PC vérifié avant un match", Xp = XpMatch });
                else r.Gains.Add(new Gain { Quoi = "Entretien du PC", Xp = XpEntretien });
            }
            e.Gestes = d.Gestes.Count;

            foreach (KeyValuePair<string, int> b in d.Badges)
                if (e.Badges.Add(b.Key)) r.Gains.Add(new Gain { Quoi = "Badge débloqué", Xp = XpBadge * Math.Max(1, Math.Min(3, b.Value)) });

            // La semaine d'avant aussi : ONYX a pu être fermé avant de compter la dernière partie du dimanche.
            int semaine = Semaine(maintenant);
            e.Defis.RemoveWhere(x => { int n; return !int.TryParse(x.Split(':')[0], out n) || n < semaine - 1; });
            foreach (int s in new[] { semaine - 1, semaine })
            {
                bool tous = true;
                foreach (Defi x in DefisDe(s))
                {
                    if (Fait(x, d, s) < x.But) { tous = false; continue; }
                    if (e.Defis.Add(s + ":" + x.Id)) r.Gains.Add(new Gain { Quoi = x.Titre, Xp = x.Xp, Defi = true });
                }
                if (tous && e.Defis.Add(s + ":prime")) r.Gains.Add(new Gain { Quoi = "Les 3 défis de la semaine", Xp = XpPrime, Defi = true });
            }

            e.Xp += r.Xp; e.Neuf = false;
            r.NiveauApres = Niveau(e.Xp);
            return r;
        }

        private static int Plus(Dictionary<DateTime, int> l, DateTime jour) { int n; l.TryGetValue(jour, out n); return l[jour] = n + 1; }

        // ------------------------------------------------------------------ fichiers

        private const string Date = "yyyy-MM-dd HH:mm:ss";

        public static string Ecrit(Etat e)
        {
            var sb = new StringBuilder();
            sb.Append("xp|").Append(e.Xp).Append("\nvu|").Append(e.XpVu).Append("\npartie|").Append(e.Partie.ToString(Date, CultureInfo.InvariantCulture))
              .Append("\nseances|").Append(e.Seances).Append("\ngestes|").Append(e.Gestes).Append('\n');
            foreach (string b in e.Badges) sb.Append("badge|").Append(b).Append('\n');
            foreach (string x in e.Defis) sb.Append("defi|").Append(x).Append('\n');
            foreach (int s in e.Semaines) sb.Append("semaine|").Append(s).Append('\n');
            return sb.ToString();
        }

        public static Etat Lit(IEnumerable<string> lignes)
        {
            var e = new Etat();
            foreach (string ligne in lignes ?? new string[0])
            {
                string[] p = (ligne ?? "").Trim().Split(new[] { '|' }, 2);
                if (p.Length != 2) continue;
                int n; bool nombre = int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out n);
                DateTime d;
                switch (p[0])
                {
                    case "xp": if (nombre) { e.Xp = Math.Max(0, n); e.Neuf = false; } break;
                    case "vu": if (nombre) e.XpVu = Math.Max(0, n); break;
                    case "partie": if (DateTime.TryParseExact(p[1], Date, CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) e.Partie = d; break;
                    case "seances": if (nombre) e.Seances = Math.Max(0, n); break;
                    case "gestes": if (nombre) e.Gestes = Math.Max(0, n); break;
                    case "badge": if (p[1].Length > 0) e.Badges.Add(p[1]); break;
                    case "defi": if (p[1].Length > 0) e.Defis.Add(p[1]); break;
                    case "semaine": if (nombre) e.Semaines.Add(n); break;
                }
            }
            return e;
        }

        public static string EcritGeste(DateTime quand, string quoi) { return quand.ToString(Date, CultureInfo.InvariantCulture) + "|" + quoi; }

        public static List<Geste> LitGestes(IEnumerable<string> lignes)
        {
            var l = new List<Geste>();
            foreach (string ligne in lignes ?? new string[0])
            {
                string[] p = (ligne ?? "").Trim().Split('|');
                DateTime d;
                if (p.Length == 2 && Array.IndexOf(Connus, p[1]) >= 0 && DateTime.TryParseExact(p[0], Date, CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
                    l.Add(new Geste { Quand = d, Quoi = p[1] });
            }
            return l;
        }
    }
}
