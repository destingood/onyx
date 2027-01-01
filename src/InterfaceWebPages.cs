using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace BTOptimizer
{
    /// <summary>Contenu des pages Optimiser Windows, Entretien, Examens et Mes jeux. PUR : la machine donne des faits,
    /// un fait absent reste « inconnu » et n'est jamais annoncé bon.</summary>
    internal static partial class InterfaceWeb
    {
        // ------------------------------------------------------------------ réglages un par un
        private static readonly Regex IdReglage = new Regex("^[A-Za-z0-9_-]{1,80}$", RegexOptions.CultureInvariant);
        private static bool NomDeReglage(string nom) { return nom != null && IdReglage.IsMatch(nom); }

        /// <summary>Pourquoi cette page refuse de poser un réglage ; null si elle accepte. Rétablir passe toujours.</summary>
        public static string RefusReglage(Tweak t, bool on)
        {
            if (t == null) return "Réglage inconnu.";
            if (!on) return null;
            if (t.HorsPortee != null) return t.HorsPortee;
            if (t.Risque == Risque.Securite) return "Ce réglage réduit une protection de Windows : il se pose depuis « Tous les réglages », où sa contrepartie est expliquée.";
            return null;
        }

        /// <param name="choisis">Réglages retenus pour ce PC (matériel et version de Windows).</param>
        /// <param name="verrouille">Réservé à ONYX Pro. Un réglage déjà posé n'est jamais verrouillé : on doit pouvoir le retirer.</param>
        public static object Optimisations(IEnumerable<Tweak> tous, ICollection<string> choisis, Func<Tweak, bool?> etat, Func<string, bool> verrouille)
        {
            var reglages = new List<object>();
            int hors = 0, proteges = 0;
            foreach (Tweak t in tous)
            {
                if (t.HorsPortee != null) { hors++; continue; }
                if (t.Risque == Risque.Securite) { proteges++; continue; }
                VueReglages.Objectif o = Array.Find(VueReglages.Objectifs, x => x.Categories.Contains(t.Category));
                if (o == null) continue;
                bool? on = etat(t);
                AvisReglage avis = AvisReglages.De(t.Id);
                reglages.Add(Objet("id", t.Id, "onglet", o.Id, "nom", T(t.Name), "texte", T(t.Desc), "on", on,
                    "groupe", on != true && verrouille(t.Id) ? "pro" : choisis.Contains(t.Id) ? "conseille" : "autre",
                    "gain", T(FicheReglage.Gain(t.Preuve)), "mesure", t.Preuve == NiveauPreuve.Mesure,
                    "contrepartie", t.Risque == Risque.Aucun ? "" : T(FicheReglage.Contrepartie(t.Risque)), "redemarrage", t.Reboot,
                    "pour", avis == null ? null : T(avis.Pour), "contre", avis == null ? null : T(avis.Contre), "source", avis == null ? null : avis.Source));
            }
            return Objet("onglets", VueReglages.Objectifs.Select(o => Objet("id", o.Id, "nom", T(o.Nom), "phrase", T(o.Phrase))).ToArray(),
                "reglages", reglages, "horsPortee", hors, "proteges", proteges);
        }

        // ------------------------------------------------------------------ entretien
        public static object PageEntretien(Dictionary<int, DateTime> dates, int? points, DateTime? dernierPoint, bool suivi, DateTime maintenant)
        {
            var l = Entretien.Routines.Select(r =>
            {
                DateTime d; DateTime? quand = dates.TryGetValue(r.Id, out d) ? d : (DateTime?)null;
                return Objet("id", r.Id, "nom", T(r.Nom), "aide", T(r.Aide), "quand", T(quand == null ? "jamais fait" : IlYA(quand.Value, maintenant)),
                    "expire", Entretien.Expire(quand, maintenant), "dansTout", r.DansTout);
            }).ToArray();
            return Objet("routines", l, "aJour", l.Count(r => !(bool)r["expire"]), "jours", Entretien.Jours, "points", points,
                "dernierPoint", dernierPoint == null ? null : T(IlYA(dernierPoint.Value, maintenant)), "suivi", suivi);
        }

        public static string IlYA(DateTime quand, DateTime maintenant)
        {
            int j = Math.Max(0, (int)(maintenant.Date - quand.Date).TotalDays);
            return j == 0 ? "aujourd'hui" : j == 1 ? "hier" : "il y a " + j + " jours";
        }

        // ------------------------------------------------------------------ examens
        public sealed class FaitsExamens
        {
            public DateTime Maintenant;
            public BilanAuto.Releve Bilan;
            public int? Actifs, Total;
            /// <summary>Relevés de l'instant ; null = non lu.</summary>
            public double? MemoirePct, GpuTemp;
            /// <summary>Place libre du disque le plus rempli, en %.</summary>
            public double? DisquePlein;
            public double? GoulotCpu, GoulotGpu; public DateTime? GoulotLe;
            public double? Latence; public DateTime? LatenceLe;
        }

        private const double MemoireHaute = 90, GpuChaud = 87, DisqueMinimum = 10;

        public static object PageExamens(FaitsExamens f)
        {
            string bilan = f.Bilan == null ? null : IlYA(f.Bilan.Quand, f.Maintenant);
            return Objet(
                "note", f.Bilan == null ? null : (object)f.Bilan.Note, "quand", bilan == null ? null : T(bilan), "actifs", f.Actifs, "total", f.Total,
                "etats", new object[]
                {
                    Etat("windows", "Windows", f.Bilan == null ? (bool?)null : f.Bilan.Graves == 0,
                        f.Bilan == null ? "pas encore de bilan" : f.Bilan.Graves == 0 ? "aucun point grave" : f.Bilan.Graves == 1 ? "1 point grave" : f.Bilan.Graves + " points graves"),
                    Etat("gpu", "Carte graphique", f.GpuTemp == null ? (bool?)null : f.GpuTemp < GpuChaud, f.GpuTemp == null ? "température non lue" : Math.Round(f.GpuTemp.Value) + " °C maintenant"),
                    Etat("memoire", "Mémoire", f.MemoirePct == null ? (bool?)null : f.MemoirePct < MemoireHaute, f.MemoirePct == null ? "non lue" : Math.Round(f.MemoirePct.Value) + " % utilisés maintenant"),
                    Etat("disques", "Disques", f.DisquePlein == null ? (bool?)null : f.DisquePlein >= DisqueMinimum, f.DisquePlein == null ? "non lus" : Math.Round(f.DisquePlein.Value) + " % libres au minimum"),
                },
                "diagnostics", new object[]
                {
                    Diagnostic("bilan", "Bilan", "Une note sur 100 et ce qui la fait baisser.", "outil", "sante"),
                    Diagnostic("complet", "Complet", "Tous les points vérifiés, avec la correction à côté.", "page", "controle"),
                    Diagnostic("puissance", "Puissance", "Processeur et carte graphique, comparables d'une fois à l'autre.", "outil", "bench"),
                    Diagnostic("endurance", "Endurance", "Processeur à pleine charge, températures surveillées.", "outil", "stress"),
                },
                "carnet", new object[]
                {
                    Examen("debit", "Test de débit", "Téléchargement, envoi et ping de ta connexion.", null, null),
                    Examen("latence-direct", "Latence en direct", "Ce qui retarde Windows pendant que tu joues.",
                        f.Latence == null ? null : f.Latence.Value.ToString("0.0", Langue.Culture) + " ms", f.LatenceLe == null ? null : IlYA(f.LatenceLe.Value, f.Maintenant)),
                    Examen("disques", "Santé des disques", "Usure, température et erreurs relevées par chaque disque.", null, null),
                    Examen("pilote-gpu", "Stabilité du pilote graphique", "Les arrêts du pilote notés par Windows.", null, null),
                    Examen("bios", "Réglages du BIOS", "Ce qui se règle hors de Windows : mémoire, Resizable BAR, ventilation.", null, null),
                    Examen("fps-direct", "Équilibre processeur et carte graphique", "Lequel des deux limite le jeu, mesuré pendant une partie.",
                        f.GoulotCpu == null || f.GoulotGpu == null ? null : "CPU " + Math.Round(f.GoulotCpu.Value) + " % · GPU " + Math.Round(f.GoulotGpu.Value) + " %",
                        f.GoulotLe == null ? null : IlYA(f.GoulotLe.Value, f.Maintenant)),
                });
        }

        private static object Etat(string id, string nom, bool? sain, string preuve) { return Objet("id", id, "nom", T(nom), "sain", sain, "preuve", T(preuve)); }
        private static object Diagnostic(string id, string nom, string aide, string cmd, string cible) { return Objet("id", id, "titre", T(nom), "aide", T(aide), "cmd", cmd, "nom", cible); }
        private static object Examen(string outil, string nom, string aide, string resultat, string quand)
        {
            return Objet("outil", outil, "nom", T(nom), "aide", T(aide), "resultat", resultat, "quand", quand == null ? null : T(quand));
        }

        // ------------------------------------------------------------------ jeux
        public sealed class Jeu { public string Cle, Nom, Boutique; public bool Favori, Profil; public int Secondes; public DateTime? Derniere; }

        private const string PrefixeJaquette = "jaquette/";

        /// <summary>Clé du jeu dont la page demande la jaquette ; null pour toute autre adresse.</summary>
        public static string Jaquette(string uri)
        {
            string r = Ressource(uri), debut = "interface/" + PrefixeJaquette;
            if (r == null || !r.StartsWith(debut, StringComparison.Ordinal) || !r.EndsWith(".jpg", StringComparison.Ordinal)) return null;
            string cle = r.Substring(debut.Length, r.Length - debut.Length - 4);
            return cle.Length == 0 || cle.Contains("/") ? null : cle;
        }

        private static Dictionary<string, object> JeuEnCarte(Jeu j)
        {
            return Objet("cle", j.Cle, "nom", j.Nom, "boutique", j.Boutique, "favori", j.Favori, "profil", j.Profil, "temps", j.Secondes > 0 ? T(JournalJeu.Duree(j.Secondes)) : null);
        }

        public static object PageJeux(IEnumerable<Jeu> jeux)
        {
            return Objet("jeux", jeux.OrderByDescending(j => j.Favori).ThenByDescending(j => j.Derniere ?? DateTime.MinValue)
                .ThenBy(j => j.Nom, StringComparer.CurrentCultureIgnoreCase).Select(JeuEnCarte).ToArray());
        }

        /// <param name="libre">Place libre du disque du jeu, en %. null = dossier inconnu.</param>
        /// <param name="ssd">null = type de disque non lu.</param>
        /// <param name="priorite">Réglages « Priorité au jeu » : en place, retenus pour ce PC.</param>
        public static object FicheJeu(Jeu j, List<JournalJeu.Partie> parties, double? libre, bool? ssd, int[] priorite)
        {
            List<JournalJeu.Partie> mesurees = parties.Where(p => p.FpsMoyen > 0).OrderBy(p => p.Debut).ToList();
            var points = new List<object>
            {
                PointJeu("profil", "Profil du jeu posé", j.Profil, "priorite"),
                PointJeu("partie", "Au moins une partie mesurée", mesurees.Count > 0, "fps-direct"),
            };
            int acquis = (j.Profil ? 1 : 0) + (mesurees.Count > 0 ? 1 : 0);
            if (ssd != null) { points.Add(PointJeu("ssd", "Installé sur un SSD", ssd.Value, "vitesse-disques")); if (ssd.Value) acquis++; }
            if (libre != null) { bool ok = libre >= DisqueMinimum; points.Add(PointJeu("place", "Au moins 10 % de place libre sur son disque", ok, "stockage")); if (ok) acquis++; }
            if (priorite != null && priorite[1] > 0) { bool ok = priorite[0] >= priorite[1]; points.Add(PointJeu("priorite", "Réglages « Priorité au jeu » en place", ok, null)); if (ok) acquis++; }

            List<JournalJeu.Partie> bas = mesurees.Where(p => p.FpsBas > 0).ToList();
            Dictionary<string, object> r = JeuEnCarte(j);
            r["points"] = acquis; r["surPoints"] = points.Count; r["sante"] = points;
            r["fps"] = mesurees.Count == 0 ? null : (object)(int)Math.Round(mesurees.Average(p => p.FpsMoyen));
            r["fpsBas"] = bas.Count == 0 ? null : (object)(int)Math.Round(bas.Average(p => p.FpsBas));
            r["courbe"] = mesurees.Skip(Math.Max(0, mesurees.Count - 20)).Select(p => (int)Math.Round(p.FpsMoyen)).ToArray();
            r["parties"] = JournalJeu.Dernieres(parties, 5).Select(p => Objet("texte", T(JournalJeu.LignePartie(p)), "duree", T(JournalJeu.Duree(p.Secondes)))).ToArray();
            return r;
        }

        private static object PointJeu(string id, string texte, bool ok, string outil) { return Objet("id", id, "texte", T(texte), "ok", ok, "outil", outil); }
    }
}
