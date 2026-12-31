using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace BTOptimizer
{
    /// <summary>
    /// Page « Matériel en direct » de l'interface web : la maquette à dessiner, une fiche par onglet et les conseils d'achat.
    /// Pur : MonPcMachine lit le PC, la page ne fait qu'afficher. Une valeur non lue reste vide, jamais remplacée.
    /// </summary>
    internal static class MonPc
    {
        /// <summary>Ce qui ne change pas pendant que la page est ouverte.</summary>
        public sealed class Systeme
        {
            public int Coeurs, Threads;
            public string Support, Windows, CarteReseau, Bios;
            public bool SansFil;
            /// <summary>Vitesse négociée avec la box ; 0 : inconnue.</summary>
            public long LienMbps;
        }

        /// <summary>Relevés que MaquettePc ne connaît pas.</summary>
        public sealed class Direct
        {
            public double Disque = double.NaN, RecuMbits = double.NaN, EnvoyeMbits = double.NaN;
            public TimeSpan? AllumeDepuis;
        }

        /// <summary>Dernière mesure en jeu de Bottleneck.</summary>
        public sealed class Goulot { public double Cpu, Gpu; public DateTime Quand; }

        public sealed class Conseil { public string Id, Titre, Detail, Bouton, Cmd, Nom; }

        // ------------------------------------------------------------------ onglets
        private static readonly string[][] Onglets =
        {
            new[] { "processeur", "Processeur" }, new[] { "graphique", "Carte graphique" }, new[] { "memoire", "Mémoire" },
            new[] { "stockage", "Stockage" }, new[] { "cartemere", "Carte mère" }, new[] { "reseau", "Réseau" }, new[] { "systeme", "Système" },
        };

        private static string OngletDe(MaquettePc.Genre g)
        {
            switch (g)
            {
                case MaquettePc.Genre.Processeur: return "processeur";
                case MaquettePc.Genre.CarteGraphique: return "graphique";
                case MaquettePc.Genre.Memoire: return "memoire";
                case MaquettePc.Genre.CarteMere: return "cartemere";
                case MaquettePc.Genre.Nvme:
                case MaquettePc.Genre.Ssd:
                case MaquettePc.Genre.DisqueDur: return "stockage";
                default: return "systeme";
            }
        }

        /// <summary>Support du processeur. Beaucoup de BIOS laissent un texte d'usine (« CPU 1 », « U3E1 ») : il n'est pas montré.</summary>
        public static string Support(string lu)
        {
            Match m = Regex.Match(lu ?? "", @"\b(AM[2-9]\+?|FM[12]\+?|s?TRX?\d{1,2}|SP\d|F[PTL]\d{1,2}|LGA ?\d{3,4}|BGA ?\d{3,4})(?![\w])", RegexOptions.IgnoreCase);
            return m.Success ? m.Value.Replace(" ", "") : null;
        }

        // ------------------------------------------------------------------ dessin
        public static readonly string[] Refroidissements = { "ventirad", "watercooling" };

        // Matières, dans l'ordre que connaît le dessin de la page (interface/src/lib/maquette.ts).
        private const int Peint = 0, Circuit = 1, Ailettes = 2, Ecran = 3, Lumiere = 4, Metal = 5;

        private static MaquettePc.Boite B(int piece, double x1, double x2, double y1, double y2, double z1, double z2, double clarte, int matiere, int ventilos = 0)
        {
            return new MaquettePc.Boite { Piece = piece, Min = new MaquettePc.V3(x1, y1, z1), Max = new MaquettePc.V3(x2, y2, z2), Clarte = clarte, Ventilos = ventilos, Matiere = matiere };
        }

        private static int Indice(MaquettePc.Scene s, MaquettePc.Genre g) { return s.Pieces.FindIndex(p => p.Genre == g); }

        /// <summary>
        /// Refroidisseur choisi par le joueur : Windows ne le voit pas, ONYX ne le devine pas. Vide pour un portable.
        /// Un ventilateur se dessine sur les deux grandes faces de sa boîte.
        /// </summary>
        public static List<MaquettePc.Boite> Refroidisseur(MaquettePc.Scene s, string genre)
        {
            var l = new List<MaquettePc.Boite>();
            int cpu = Indice(s, MaquettePc.Genre.Processeur);
            if (s.Portable || cpu < 0) return l;
            if (genre == "watercooling")
            {
                l.Add(B(cpu, 12.6, 19, 31.1, 37.5, 2.55, 5.4, .1, Peint));
                l.Add(B(cpu, 13.2, 18.4, 31.7, 36.9, 5.45, 5.6, .8, Lumiere));
                foreach (double x in new[] { 13.6, 16.9 })
                {
                    l.Add(B(cpu, x, x + 1.1, 37.55, 40.9, 4.2, 5.3, .05, Peint));
                    l.Add(B(cpu, x, x + 1.1, 39.8, 40.9, 5.35, 8, .05, Peint));
                }
                l.Add(B(cpu, 6.5, 41, 40.95, 43.2, 5.5, 17.5, .15, Ailettes));
                l.Add(B(cpu, 6.5, 41, 43.25, 45.6, 5.5, 17.5, .1, Peint, 3));
                return l;
            }
            l.Add(B(cpu, 13.1, 18.5, 31.6, 37, 2.55, 3.1, .9, Metal));
            for (int i = 0; i < 4; i++) l.Add(B(cpu, 13.4 + i * 1.3, 13.9 + i * 1.3, 32, 36.6, 3.15, 3.95, .9, Metal));
            l.Add(B(cpu, 12.6, 18.2, 28.4, 40.4, 4, 15.6, .75, Ailettes));
            l.Add(B(cpu, 12.6, 18.2, 28.4, 40.4, 15.65, 16, .15, Peint));
            l.Add(B(cpu, 18.3, 20.8, 28.4, 40.4, 4, 16, .1, Peint, 1));
            return l;
        }

        /// <summary>Montants, ventilateurs du boîtier et éclairage : indicatifs, ils désignent l'onglet Système.</summary>
        public static List<MaquettePc.Boite> Decor(MaquettePc.Scene s)
        {
            var l = new List<MaquettePc.Boite>();
            if (s.Portable) return l;
            int b = Indice(s, MaquettePc.Genre.Boitier), ram = Indice(s, MaquettePc.Genre.Memoire);
            // Bandeau lumineux au bord des barrettes.
            foreach (MaquettePc.Boite x in s.Pose.Where(x => x.Piece == ram).ToList())
                l.Add(B(ram, x.Min.X, x.Max.X, x.Min.Y, x.Max.Y, x.Max.Z + .02, x.Max.Z + .35, .9, Lumiere));
            // Montants avant : le boîtier se lit sans cacher l'intérieur.
            l.Add(B(b, 44.05, 44.75, -.8, 46, 19.3, 20, .3, Metal));
            l.Add(B(b, 44.05, 44.75, -.8, 46, -.6, .1, .3, Metal));
            l.Add(B(b, 44.05, 44.75, -.8, -.1, .15, 19.25, .3, Metal));
            l.Add(B(b, -.6, 44.75, 46.05, 46.75, 19.3, 20, .3, Metal));
            l.Add(B(b, -.6, 44.75, 46.05, 46.75, -.6, .1, .3, Metal));
            l.Add(B(b, 44.05, 44.75, 46.05, 46.75, .15, 19.25, .3, Metal));
            l.Add(B(b, -.6, .1, 46.05, 46.75, .15, 19.25, .3, Metal));
            // Extraction à l'arrière, admission à l'avant au-dessus des disques.
            l.Add(B(b, .1, 2.4, 30.6, 42.6, 5.5, 17.5, .1, Peint, 1));
            double bas = s.Pose.Where(x => x.Max.X > 41.4 && x.Max.X < 44 && x.Min.Y >= 0).Select(x => x.Max.Y).DefaultIfEmpty(.4).Max() + .6;
            int n = Math.Min(3, (int)((40.5 - bas) / 12.4));
            for (int i = 0; i < n; i++) l.Add(B(b, 41.5, 43.9, 40.5 - (i + 1) * 12.4, 40.5 - i * 12.4 - .4, 5, 17, .1, Peint, 1));
            l.Add(B(b, 1, 40, 45.7, 45.95, .3, .8, 1, Lumiere));
            return l;
        }

        /// <summary>Écran posé à côté, derrière le boîtier. Indicatif lui aussi.</summary>
        private static List<MaquettePc.Boite> EcranPose(int piece)
        {
            return new List<MaquettePc.Boite>
            {
                B(piece, -44, 14, 12, 45, -16, -14, .1, Peint), B(piece, -43.2, 13.2, 12.8, 44.2, -13.95, -13.8, .5, Ecran),
                B(piece, -17, -13, -.5, 11.95, -17, -15, .3, Metal), B(piece, -27, -3, -1.3, -.55, -23, -9, .3, Metal),
            };
        }

        private static int Matiere(MaquettePc.Genre g, MaquettePc.Boite b)
        {
            if (b.Matiere >= 0) return b.Matiere;
            switch (g)
            {
                case MaquettePc.Genre.CarteMere: return b.Max.X - b.Min.X > 25 ? Circuit : Ailettes;
                case MaquettePc.Genre.CarteGraphique:
                case MaquettePc.Genre.Processeur: return b.Clarte < .3 ? Circuit : b.Clarte > .7 ? Metal : Peint;
                case MaquettePc.Genre.Nvme: return Circuit;
                case MaquettePc.Genre.Ssd:
                case MaquettePc.Genre.DisqueDur: return Metal;
                default: return Peint;
            }
        }

        private static object[] EnListe(IEnumerable<MaquettePc.Boite> boites, List<MaquettePc.Piece> pieces)
        {
            return boites.Select(b => (object)new object[]
            {
                b.Piece, R(b.Min.X), R(b.Min.Y), R(b.Min.Z), R(b.Max.X), R(b.Max.Y), R(b.Max.Z), b.Clarte, b.Ventilos, Matiere(pieces[b.Piece].Genre, b),
                b.Matiere == Lumiere || b.Matiere == Ecran ? 1 : 0,
            }).ToArray();
        }

        private static double R(double v) { return Math.Round(v, 2); }
        private static string T(string fr) { return fr == null ? null : Langue.T(fr); }

        public static object Scene(MaquettePc.Materiel m, Systeme sys, Goulot goulot)
        {
            MaquettePc.Scene s = MaquettePc.Construit(m);
            var pieces = new List<MaquettePc.Piece>(s.Pieces);
            List<MaquettePc.Boite> boites = s.Pose.Concat(Decor(s)).ToList();
            var froid = new Dictionary<string, object>();
            foreach (string r in Refroidissements) froid[r] = EnListe(Refroidisseur(s, r), pieces);
            if (s.Portable)
            {
                // L'écran du portable est la grande boîte dressée du châssis : sa dalle se pose devant.
                int c = Indice(s, MaquettePc.Genre.Boitier);
                boites.Add(B(c, .8, 35.2, 1.6, 20.2, .02, .12, .5, Ecran));
            }
            else
            {
                pieces.Add(new MaquettePc.Piece { Cle = "ecran", Titre = "Écran", Nom = "Dessin indicatif", Genre = MaquettePc.Genre.Boitier });
                boites.AddRange(EcranPose(pieces.Count - 1));
            }
            return InterfaceWeb.Objet("portable", s.Portable,
                "onglets", Onglets.Select(o => InterfaceWeb.Objet("id", o[0], "nom", T(o[1]))).ToArray(),
                "pieces", pieces.Select(p => InterfaceWeb.Objet("cle", p.Cle, "onglet", OngletDe(p.Genre), "titre", T(p.Titre))).ToArray(),
                "boites", EnListe(boites, pieces), "refroidissements", froid,
                "conseils", Conseils(m, m.Barrettes.Count == 0 ? 0 : RamInstalleeMo(m), goulot).Select(c => InterfaceWeb.Objet("id", c.Id, "titre", T(c.Titre), "detail", T(c.Detail),
                    "bouton", c.Bouton == null ? null : InterfaceWeb.Objet("label", T(c.Bouton), "command", InterfaceWeb.Objet("type", "host", "cmd", c.Cmd, "nom", c.Nom)))).ToArray());
        }

        // ------------------------------------------------------------------ fiches
        public static object Fiches(MaquettePc.Materiel m, Systeme sys, MaquettePc.Releve r, Direct d)
        {
            MaquettePc.Scene s = MaquettePc.Construit(m);
            var etats = new Dictionary<string, object>();
            foreach (MaquettePc.Piece p in s.Pieces) etats[p.Cle] = Niveau(MaquettePc.Etat(p, m, r));

            var etiquettes = new List<object>();
            Action<string, string, string> etiquette = (cle, titre, valeur) =>
            {
                MaquettePc.Piece p = s.Pieces.Find(x => x.Cle == cle);
                if (p != null && !string.IsNullOrEmpty(valeur)) etiquettes.Add(InterfaceWeb.Objet("piece", cle, "onglet", OngletDe(p.Genre), "titre", T(titre), "valeur", valeur, "niveau", etats[cle]));
            };
            etiquette("memoire", "Mémoire", r.RamTotaleMo > 0 ? Go(r.RamUtiliseeMo) + " Go" : null);
            etiquette("processeur", "Processeur", DegresOu(r.CpuTemp, r.CpuCharge));
            etiquette("graphique", "Carte graphique", DegresOu(r.GpuTemp, r.GpuCharge));

            return InterfaceWeb.Objet("fiches", new[] { Processeur(m, sys, r), Graphique(m, r), Memoire(m, r), Stockage(m, d), CarteMere(m, sys), Reseau(sys, d), LeSysteme(m, sys, d) },
                "etats", etats, "etiquettes", etiquettes);
        }

        /// <summary>0 : normal, 1 : à surveiller, 2 : trop haut ; null quand rien ne permet de le dire.</summary>
        private static object Niveau(double etat) { return double.IsNaN(etat) ? null : (object)(etat >= 1 ? 2 : etat >= .5 ? 1 : 0); }

        private static object Fiche(string id, string nom, double valeur, string format, string unite, string second, string courbe, double max, List<string[]> lignes)
        {
            bool lu = valeur >= 0 && !double.IsInfinity(valeur);   // NaN compris : non lu
            return InterfaceWeb.Objet("id", id, "titre", T(Array.Find(Onglets, o => o[0] == id)[1]), "nom", nom,
                "grand", lu ? valeur.ToString(format, Culture) : null, "unite", unite, "second", second, "courbe", T(courbe), "point", lu ? (object)Math.Round(valeur, 2) : null,
                "max", max > 0 ? (object)max : null, "lignes", lignes.Where(l => !string.IsNullOrEmpty(l[1])).Select(l => new[] { T(l[0]), T(l[1]) }).ToArray());
        }

        private const string Utilisation = "Utilisation, dernière minute";

        private static object Processeur(MaquettePc.Materiel m, Systeme sys, MaquettePc.Releve r)
        {
            return Fiche("processeur", m.Processeur, r.CpuCharge, "0", "%", Degres(r.CpuTemp), Utilisation, 100, new List<string[]>
            {
                new[] { "Cœurs", sys.Coeurs > 0 ? sys.Coeurs + " cœurs, " + sys.Threads + " threads" : null },
                new[] { "Fréquence", r.CpuMhz > 0 ? (r.CpuMhz / 1000).ToString("0.00", Culture) + " GHz" : null },
                new[] { "Support", sys.Support },
                new[] { "Partie graphique", m.Dediee ? null : m.CarteGraphique },
            });
        }

        private static object Graphique(MaquettePc.Materiel m, MaquettePc.Releve r)
        {
            return Fiche("graphique", m.CarteGraphique, r.GpuCharge, "0", "%", Degres(r.GpuTemp), Utilisation, 100, new List<string[]>
            {
                new[] { "Mémoire vidéo", r.VramTotaleMo > 0 ? Go(r.VramUtiliseeMo) + " / " + Go(r.VramTotaleMo) + " Go" : null },
                new[] { "Puissance", r.GpuWatts > 0 ? r.GpuWatts.ToString("0", Culture) + " W" : null },
                new[] { "Ventilateur", r.GpuCharge < 0 ? null : r.VentiloTr > 0 ? r.VentiloTr.ToString("0", Culture) + " tr/min" : r.VentiloTr == 0 ? "arrêté" : r.VentiloPct >= 0 ? Pct(r.VentiloPct) : null },
            });
        }

        private static object Memoire(MaquettePc.Materiel m, MaquettePc.Releve r)
        {
            var l = new List<string[]> { new[] { "Utilisée", r.RamTotaleMo > 0 ? Go(r.RamUtiliseeMo) + " / " + Go(r.RamTotaleMo) + " Go" : null } };
            for (int i = 0; i < m.Barrettes.Count; i++) l.Add(new[] { "Barrette " + (i + 1), m.Barrettes[i] });
            string nom = m.Barrettes.Count == 0 ? null : m.Barrettes.TrueForAll(b => b == m.Barrettes[0]) ? m.Barrettes.Count + " × " + m.Barrettes[0] : T(m.Barrettes.Count + " barrettes différentes");
            return Fiche("memoire", nom, r.RamPct, "0", "%", r.RamTotaleMo > 0 ? Go(r.RamUtiliseeMo) + " Go" : null, Utilisation, 100, l);
        }

        private static object Stockage(MaquettePc.Materiel m, Direct d)
        {
            var l = new List<string[]>();
            foreach (MaquettePc.Disque x in m.Disques)
            {
                string sante = x.Sante == 0 ? "sain" : x.Sante == 1 ? "à surveiller" : x.Sante == 2 ? "défaillant" : null;
                string t = string.Join(", ", new[] { x.TailleGo > 0 ? x.TailleGo.ToString("0", Culture) + " Go" : null, T(sante), x.TempC > 0 ? Degres(x.TempC) : null }.Where(v => v != null));
                l.Add(new[] { string.IsNullOrWhiteSpace(x.Nom) ? "Disque" : x.Nom, t.Length == 0 ? "état non lu" : t });
            }
            string nom = m.Disques.Count == 0 ? null : m.Disques.Count == 1 ? m.Disques[0].Nom : T(m.Disques.Count + " disques internes");
            int chaud = m.Disques.Select(x => x.TempC).DefaultIfEmpty(-1).Max();
            return Fiche("stockage", nom, d.Disque, "0", "%", chaud > 0 ? Degres(chaud) : null, "Activité, dernière minute", 100, l);
        }

        private static object CarteMere(MaquettePc.Materiel m, Systeme sys)
        {
            return Fiche("cartemere", m.CarteMere, double.NaN, "0", null, null, null, 0, new List<string[]>
            {
                new[] { "Support", sys.Support },
                new[] { "BIOS", sys.Bios },
                new[] { "Barrettes posées", m.Barrettes.Count > 0 ? m.Barrettes.Count.ToString(Culture) : null },
                new[] { "Température", "non lue : il faudrait un pilote qu'ONYX n'installe pas" },
            });
        }

        private static object Reseau(Systeme sys, Direct d)
        {
            return Fiche("reseau", sys.CarteReseau, d.RecuMbits, "0.0", "Mbit/s", null, "Réception, dernière minute", 0, new List<string[]>
            {
                new[] { "Envoi", d.EnvoyeMbits >= 0 ? d.EnvoyeMbits.ToString("0.0", Culture) + " Mbit/s" : null },
                new[] { "Liaison", sys.CarteReseau == null ? null : sys.SansFil ? "Wi-Fi" : "câble Ethernet" },
                new[] { "Vitesse du lien", sys.LienMbps >= 1000 ? (sys.LienMbps / 1000.0).ToString("0.#", Culture) + " Gbit/s" : sys.LienMbps > 0 ? sys.LienMbps + " Mbit/s" : null },
            });
        }

        private static object LeSysteme(MaquettePc.Materiel m, Systeme sys, Direct d)
        {
            TimeSpan? a = d.AllumeDepuis;
            string depuis = a == null ? null : a.Value.TotalDays >= 1 ? (int)a.Value.TotalDays + " j " + a.Value.Hours + " h" : (int)a.Value.TotalHours + " h " + a.Value.Minutes.ToString("00");
            return Fiche("systeme", m.Modele ?? sys.Windows, double.NaN, "0", null, null, null, 0, new List<string[]>
            {
                new[] { "Windows", sys.Windows },
                new[] { "Allumé depuis", depuis },
                new[] { "Alimentation", m.Portable ? null : "dessin indicatif : Windows ne la voit pas" },
                new[] { "Boîtier et ventilateurs", m.Portable ? null : "dessin indicatif : Windows ne les voit pas" },
            });
        }

        private static CultureInfo Culture { get { return Langue.Culture; } }
        private static string Degres(double t) { return t > 0 ? t.ToString("0", Culture) + " °C" : null; }
        private static string DegresOu(double t, double charge) { return Degres(t) ?? (charge >= 0 ? Pct(charge) : null); }
        private static string Pct(double v) { return v.ToString("0", Culture) + " %"; }
        private static string Go(long mo) { return (mo / 1024.0).ToString("0.0", Culture); }

        // ------------------------------------------------------------------ conseils d'achat
        private static long RamInstalleeMo(MaquettePc.Materiel m)
        {
            return m.Barrettes.Sum(b => { long go; return long.TryParse(b.Split(' ')[0], out go) ? go * 1024 : 0; });
        }

        /// <summary>
        /// Quoi changer d'abord, d'après ce qui est lu ou mesuré. Aucun gain chiffré n'est promis, et sans mesure en jeu
        /// ONYX ne désigne ni le processeur ni la carte graphique : il propose de mesurer.
        /// </summary>
        public static List<Conseil> Conseils(MaquettePc.Materiel m, long ramMo, Goulot g)
        {
            var l = new List<Conseil>();
            Action<string, string, string, string, string, string> dit = (id, titre, detail, bouton, cmd, nom) =>
                l.Add(new Conseil { Id = id, Titre = titre, Detail = detail, Bouton = bouton, Cmd = cmd, Nom = nom });

            MaquettePc.Disque malade = m.Disques.Find(d => d.Sante == 2);
            if (malade != null)
                dit("disque", "Remplace d'abord le disque " + malade.Nom, "Windows le déclare défaillant. Copie tes fichiers ailleurs avant tout autre achat.", "Voir l'état des disques", "outil", "disques");

            // 12 Go : sous ce seuil, un jeu récent et Windows ne tiennent plus ensemble en mémoire.
            if (ramMo > 0 && ramMo < 12 * 1024)
                dit("memoire", "Passe à 16 Go de mémoire ou plus", "Ce PC en a " + Go(ramMo) + " Go. Beaucoup de jeux récents en demandent 16 : en dessous, Windows écrit sur le disque et le jeu saccade.",
                    "Voir ce qui l'occupe", "outil", "ralentit");
            else if (m.Barrettes.Count == 1)
                dit("canal", "Ajoute une deuxième barrette identique", "Ta mémoire tient sur une seule barrette. Avec deux, le processeur la lit sur deux canaux à la fois. Vérifie qu'un emplacement est libre.",
                    "Voir ma mémoire", "outil", "composants");

            if (m.Disques.Count > 0 && m.Disques.TrueForAll(d => d.Genre == MaquettePc.Genre.DisqueDur && !d.TypeInconnu))
                dit("ssd", "Installe Windows et tes jeux sur un SSD", "Ce PC n'a que des disques durs. Un SSD raccourcit le démarrage et les chargements ; il ne change pas les images par seconde.",
                    "Mesurer mes disques", "outil", "vitesse-disques");

            // Mêmes seuils que le verdict de Bottleneck.
            if (g == null)
                dit("mesurer", "Mesure un jeu avant d'acheter", "Sans mesure en jeu, rien ne dit si c'est le processeur ou la carte graphique qui limite. Lance ton jeu, puis demande à l'assistant « CPU ou GPU qui me limite ? ».",
                    "Ouvrir l'assistant", "page", "assistant");
            else if (g.Gpu >= 93)
                dit("graphique", "La carte graphique limite ce PC", Mesure(g) + " C'est la pièce à changer en premier si tu veux plus d'images. Baisser un réglage lourd du jeu la soulage aussi, sans rien acheter.",
                    "Régler la carte", "outil", "gpu");
            else if (g.Cpu >= 70 && g.Gpu < 85)
                dit("processeur", "Le processeur limite ce PC", Mesure(g) + " Ferme d'abord ce qui tourne en fond. Si rien ne change, c'est lui qu'il faut remplacer, pas la carte graphique.",
                    "Voir ce qui l'occupe", "outil", "ralentit");
            else if (l.Count == 0)
                dit("rien", "Aucun achat à conseiller", Mesure(g) + " Ni l'un ni l'autre n'était au maximum : le jeu est sans doute limité par la synchronisation verticale ou un plafond d'images.", null, null, null);
            return l;
        }

        private static string Mesure(Goulot g)
        {
            return "Mesuré en jeu le " + g.Quand.ToString("d", Culture) + " : processeur " + Pct(g.Cpu) + ", carte graphique " + Pct(g.Gpu) + ".";
        }
    }
}
