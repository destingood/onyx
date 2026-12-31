using System;
using System.Collections.Generic;
using System.IO;

namespace BTOptimizer
{
    /// <summary>Lit les journaux du PC, compte la progression et la garde (bt-progression.txt). Rien n'est envoyé. Fil de fond seulement.</summary>
    internal static class ProgressionMachine
    {
        private const string Fichier = "bt-progression.txt", FichierGestes = "bt-gestes.txt";
        private static readonly object _verrou = new object();

        /// <summary>Ce que l'accueil affiche.</summary>
        public sealed class Vue
        {
            public int Xp, XpVu, Serie, Badges;
            public int Niveau { get { return Progression.Niveau(Xp); } }
            public List<Progression.Defi> Defis = new List<Progression.Defi>();
            public List<int> Faits = new List<int>();
        }

        /// <summary>Levé quand de l'XP vient d'être gagnée (fil de fond). Second argument : premier calcul, sur l'historique déjà là.</summary>
        public static event Action<Progression.Resultat, bool> Gagne;

        /// <summary>Un geste du joueur dans ONYX : bilan, contrôle avant un match, entretien.</summary>
        public static void Note(string quoi)
        {
            System.Threading.Tasks.Task.Run(() =>
            {
                try { lock (_verrou) File.AppendAllText(AppPaths.File(FichierGestes), Progression.EcritGeste(DateTime.Now, quoi) + Environment.NewLine); }
                catch (Exception ex) { JournalTechnique.Echec("Progression.Note", ex); }
                Compte();
            });
        }

        /// <summary>Compte ce qui est nouveau, enregistre et rend l'état à afficher. Null si les fichiers sont illisibles.</summary>
        public static Vue Compte()
        {
            try
            {
                Progression.Resultat r; bool premier; Vue v;
                DateTime maintenant = DateTime.Now;
                lock (_verrou)
                {
                    Progression.Donnees d = Donnees();
                    Progression.Etat e = Demo() ? new Progression.Etat { XpVu = 700 } : Progression.Lit(Lignes(Fichier));
                    premier = e.Neuf;
                    string avant = Progression.Ecrit(e);
                    r = Progression.Avance(e, d, maintenant);
                    string apres = Progression.Ecrit(e);
                    if (avant != apres && !Demo()) EcritureSure.Texte(AppPaths.File(Fichier), apres);
                    int semaine = Progression.Semaine(maintenant);
                    v = new Vue { Xp = e.Xp, XpVu = Math.Min(e.XpVu, e.Xp), Serie = Progression.Serie(e.Semaines, maintenant), Badges = Gagnes() };
                    foreach (Progression.Defi x in Progression.DefisDe(semaine)) { v.Defis.Add(x); v.Faits.Add(Progression.Fait(x, d, semaine)); }
                }
                if (r.Xp > 0 && !Demo()) { var h = Gagne; if (h != null) h(r, premier); }
                return v;
            }
            catch (Exception ex) { JournalTechnique.Echec("Progression.Compte", ex); return null; }
        }

        /// <summary>L'accueil a montré cette XP : la prochaine fois, seule la différence sera animée.</summary>
        public static void Vu(int xp)
        {
            if (Demo()) return;
            System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    lock (_verrou)
                    {
                        Progression.Etat e = Progression.Lit(Lignes(Fichier));
                        if (e.Neuf || e.XpVu == xp) return;
                        e.XpVu = xp; EcritureSure.Texte(AppPaths.File(Fichier), Progression.Ecrit(e));
                    }
                }
                catch (Exception ex) { JournalTechnique.Echec("Progression.Vu", ex); }
            });
        }

        public static List<JournalJeu.Partie> Parties() { return Demo() ? PartiesDemo() : JournalJeu.Parties; }

        public static List<Visee.Resultat> Seances() { return Demo() ? SeancesDemo() : Visee.Lit(Lignes("bt-visee.txt")); }

        private static Progression.Donnees Donnees()
        {
            var d = new Progression.Donnees { Parties = Parties(), Seances = Seances(), Gestes = Progression.LitGestes(Lignes(FichierGestes)) };
            // Les badges de réglages ne rapportent rien : ce serait payer le joueur pour en cocher plus qu'il ne faut.
            foreach (BadgeCatalog.Badge b in BadgeCatalog.All)
                if (b.Page != 1 && BadgeStore.IsEarned(b.Id)) d.Badges[b.Id] = b.Tier;
            return d;
        }

        private static int Gagnes()
        {
            int n = 0;
            foreach (BadgeCatalog.Badge b in BadgeCatalog.All) if (BadgeStore.IsEarned(b.Id)) n++;
            return n;
        }

        private static string[] Lignes(string nom)
        {
            string p = AppPaths.File(nom);
            return File.Exists(p) ? File.ReadAllLines(p) : new string[0];
        }

        // Captures d'écran (BTTEST) : une année inventée, les journaux du PC restent intacts.
        internal static bool Demo()
        {
#if BTTEST
            return Environment.GetEnvironmentVariable("BT_ACCUEIL_DEMO") == "1";
#else
            return false;
#endif
        }

        private static List<JournalJeu.Partie> PartiesDemo()
        {
            var l = new List<JournalJeu.Partie>();
#if BTTEST
            string[] jeux = { "Fortnite", "Fortnite", "Valorant", "Fortnite", "Cyberpunk 2077" };
            for (int i = 24; i >= 0; i--)
                l.Add(new JournalJeu.Partie { Jeu = jeux[i % 5], Debut = DateTime.Now.AddDays(-i * 2).AddHours(-3), Secondes = 4320 + i * 60, FpsMoyen = i == 0 ? 198 : 238, FpsBas = 121 });
#endif
            return l;
        }

        private static List<Visee.Resultat> SeancesDemo()
        {
            var l = new List<Visee.Resultat>();
#if BTTEST
            for (int i = 11; i >= 0; i--)
                l.Add(new Visee.Resultat { Quand = DateTime.Now.AddDays(-i).AddHours(-1), Exercice = i % 2 == 0 ? Visee.Exercice.Cibles : Visee.Exercice.Suivi, Score = 60 - i, Precision = 88, MsParCible = 480 });
#endif
            return l;
        }
    }
}
