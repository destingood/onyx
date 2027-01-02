using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BTOptimizer
{
    /// <summary>
    /// Entraînement à la visée : caméra, cibles, résultats. PUR (l'affichage et la souris sont dans ViseeForm.cs).
    /// Tout se compte en degrés, comme dans un jeu : la vue tourne de la même façon qu'avec la sensibilité convertie.
    /// </summary>
    internal static class Visee
    {
        // Les noms sont écrits dans bt-visee.txt : en ajouter, jamais en renommer.
        public enum Exercice { Cibles, Suivi, Micro, Precision, Enchainement, Eclair, Nerveux, Reflexe, Mobiles, Perso, Arene }

        /// <summary>Ce qui distingue un exercice d'un autre. Angles en degrés.</summary>
        public sealed class Regle
        {
            public Exercice Exercice;
            public string Nom, Consigne;
            public int Nombre = 1;                    // cibles présentes en même temps
            public double RayonMin, RayonMax;
            public double DemiLargeur, DemiHauteur;   // zone d'apparition, autour du centre
            public double Ecart;                      // distance minimale à la cible précédente
            public double VieMs;                      // 0 = la cible reste ; sinon elle rétrécit puis disparaît
            public double Vitesse;                    // degrés par seconde ; 0 = cible fixe
            public int Secondes = 60;
        }

        public static readonly Regle[] Regles =
        {
            new Regle { Exercice = Exercice.Cibles, Nom = "Cibles", Consigne = "Clique sur chaque cible au plus vite.",
                RayonMin = 1.1, RayonMax = 1.8, DemiLargeur = 30, DemiHauteur = 14, Ecart = EcartMini },
            new Regle { Exercice = Exercice.Micro, Nom = "Petits gestes", Consigne = "Cibles proches les unes des autres : corrige sans dépasser.",
                RayonMin = 0.5, RayonMax = 0.7, DemiLargeur = 6, DemiHauteur = 4, Ecart = 1.5 },
            new Regle { Exercice = Exercice.Precision, Nom = "Longue distance", Consigne = "Cibles minuscules : prends le temps de viser, chaque tir raté coûte.",
                RayonMin = 0.35, RayonMax = 0.5, DemiLargeur = 22, DemiHauteur = 9, Ecart = EcartMini },
            new Regle { Exercice = Exercice.Enchainement, Nom = "Trois cibles", Consigne = "Trois cibles à la fois : choisis le chemin le plus court.",
                Nombre = 3, RayonMin = 1.0, RayonMax = 1.4, DemiLargeur = 26, DemiHauteur = 12, Ecart = 4 },
            new Regle { Exercice = Exercice.Eclair, Nom = "Cible éclair", Consigne = "La cible rétrécit et disparaît : tire avant.",
                RayonMin = 1.6, RayonMax = 2.0, DemiLargeur = 24, DemiHauteur = 11, Ecart = EcartMini, VieMs = 1400 },
            new Regle { Exercice = Exercice.Mobiles, Nom = "Cibles mobiles", Consigne = "Les cibles se déplacent : anticipe, puis clique.",
                Nombre = 2, RayonMin = 1.3, RayonMax = 1.8, DemiLargeur = 26, DemiHauteur = 11, Ecart = EcartMini, Vitesse = 12 },
            new Regle { Exercice = Exercice.Suivi, Nom = "Suivi", Consigne = "Garde le viseur sur la cible, sans cliquer." },
            new Regle { Exercice = Exercice.Nerveux, Nom = "Suivi nerveux", Consigne = "La cible change de sens sans prévenir. Garde le viseur dessus." },
            new Regle { Exercice = Exercice.Reflexe, Nom = "Réflexes", Consigne = "Clique dès que le rond devient doré. Dix essais." },
            ReglePerso(new Perso()),
        };

        /// <summary>L'exercice que le joueur compose. Taille et Zone : 0 petite, 1 moyenne, 2 grande. Vie : 0 reste, 1 deux secondes, 2 une seconde.</summary>
        public sealed class Perso
        {
            public int Nombre = 3, Taille = 1, Zone = 1, Vie, Secondes = 60;
            public bool Mobiles;
        }

        public static readonly int[] Durees = { 30, 60, 120 };

        public static Regle ReglePerso(Perso p)
        {
            double rayon = p.Taille == 0 ? 0.6 : p.Taille == 1 ? 1.3 : 2.1;
            return new Regle
            {
                Exercice = Exercice.Perso, Nom = "Mon exercice", Consigne = "Compose ton exercice, puis appuie sur Commencer.",
                Nombre = p.Nombre, RayonMin = rayon * 0.85, RayonMax = rayon * 1.15,
                DemiLargeur = p.Zone == 0 ? 8 : p.Zone == 1 ? 18 : 30, DemiHauteur = p.Zone == 0 ? 5 : p.Zone == 1 ? 9 : 14,
                Ecart = Math.Max(3, rayon * 2.5), VieMs = p.Vie == 0 ? 0 : p.Vie == 1 ? 2000 : 1000,
                Vitesse = p.Mobiles ? 12 : 0, Secondes = p.Secondes
            };
        }

        public static string EcritPerso(Perso p)
        {
            return string.Join("|", new[] { p.Nombre, p.Taille, p.Zone, p.Vie, p.Mobiles ? 1 : 0, p.Secondes }.Select(v => v.ToString(CultureInfo.InvariantCulture)));
        }

        /// <summary>Relit l'exercice du joueur ; une ligne abîmée ou hors bornes redonne celui de départ.</summary>
        public static Perso LitPerso(string ligne)
        {
            var v = new List<int>();
            foreach (string s in (ligne ?? "").Trim().Split('|'))
            {
                int n;
                if (!int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out n)) return new Perso();
                v.Add(n);
            }
            if (v.Count != 6 || v[0] < 1 || v[0] > 5 || v[1] > 2 || v[2] > 2 || v[3] > 2 || v[4] > 1 || Array.IndexOf(Durees, v[5]) < 0) return new Perso();
            return new Perso { Nombre = v[0], Taille = v[1], Zone = v[2], Vie = v[3], Mobiles = v[4] == 1, Secondes = v[5] };
        }

        /// <summary>L'exercice personnel n'a pas de record : ses règles changent, deux scores ne se comparent pas.</summary>
        public static bool CompteRecord(Exercice e) { return e != Exercice.Perso && e != Exercice.Arene; }   // l'arène tient ses records elle-même, mode par mode

        public const int EssaisReflexe = 10;

        public static Regle RegleDe(Exercice e) { return Array.Find(Regles, r => r.Exercice == e) ?? Regles[0]; }

        public static bool EstSuivi(Exercice e) { return e == Exercice.Suivi || e == Exercice.Nerveux; }

        public const double ChampHorizontal = 103;   // champ de vision des jeux de tir compétitifs (Valorant)
        public const double EcartMini = 6;           // une cible trop proche de la précédente ne fait rien travailler
        private const double DegresParDefaut = 0.03; // environ 38 cm par tour à 800 DPI
        private const double CmParPouce = 2.54;

        public sealed class Camera
        {
            public double Lacet, Tangage;   // degrés ; positif = droite, haut

            public void Tourne(int dx, int dy, double degresParPas)
            {
                Lacet = Angle(Lacet + dx * degresParPas);
                Tangage = Math.Max(-89, Math.Min(89, Tangage - dy * degresParPas));
            }
        }

        public sealed class Cible { public double Lacet, Tangage, Rayon, RayonNeuf, NeeMs, VitesseL, VitesseT; }   // vitesses en degrés par seconde

        /// <summary>Degrés tournés par pas de souris pour cette distance par tour.</summary>
        public static double DegresParPas(double cmParTour, double dpi)
        {
            return cmParTour > 0 && dpi > 0 ? 360 * CmParPouce / (cmParTour * dpi) : DegresParDefaut;
        }

        /// <summary>Ramène un angle entre -180 et 180.</summary>
        private static double Angle(double a) { return a - 360 * Math.Floor((a + 180) / 360); }

        private static double Rad(double d) { return d * Math.PI / 180; }

        /// <summary>Angle réel entre deux directions, en degrés.</summary>
        public static double Ecart(double lacetA, double tangageA, double lacetB, double tangageB)
        {
            double c = Math.Sin(Rad(tangageA)) * Math.Sin(Rad(tangageB))
                     + Math.Cos(Rad(tangageA)) * Math.Cos(Rad(tangageB)) * Math.Cos(Rad(lacetA - lacetB));
            return Math.Acos(Math.Max(-1, Math.Min(1, c))) * 180 / Math.PI;
        }

        public static bool Touche(Camera c, Cible t) { return Ecart(c.Lacet, c.Tangage, t.Lacet, t.Tangage) <= t.Rayon; }

        /// <summary>Position à l'écran, en perspective comme dans un jeu. Faux si la cible est derrière.</summary>
        public static bool Projette(Camera c, Cible t, int largeur, int hauteur, out double x, out double y, out double rayon)
        {
            double l = Rad(t.Lacet - c.Lacet), p = Rad(t.Tangage), cp = Rad(c.Tangage);
            double droite = Math.Cos(p) * Math.Sin(l), avant = Math.Cos(p) * Math.Cos(l), haut = Math.Sin(p);
            double profondeur = avant * Math.Cos(cp) + haut * Math.Sin(cp);
            double vertical = haut * Math.Cos(cp) - avant * Math.Sin(cp);
            x = y = rayon = 0;
            if (profondeur < 0.05) return false;
            double echelle = largeur / 2.0 / Math.Tan(Rad(ChampHorizontal / 2));
            x = largeur / 2.0 + droite / profondeur * echelle;
            y = hauteur / 2.0 - vertical / profondeur * echelle;
            rayon = Math.Tan(Rad(t.Rayon)) / profondeur * echelle;
            return true;
        }

        /// <summary>Nouvelle cible, à l'écart de la dernière touchée et de celles encore à l'écran.</summary>
        public static Cible Nouvelle(Random h, Regle r, IEnumerable<Cible> autres, double ms = 0)
        {
            List<Cible> l = (autres ?? new Cible[0]).Where(c => c != null).ToList();
            Cible n = null;
            for (int essai = 0; essai < 200; essai++)   // borné : une zone trop pleine ne doit jamais figer la fenêtre
            {
                n = new Cible
                {
                    Lacet = (h.NextDouble() * 2 - 1) * r.DemiLargeur, Tangage = (h.NextDouble() * 2 - 1) * r.DemiHauteur,
                    Rayon = r.RayonMin + h.NextDouble() * (r.RayonMax - r.RayonMin), NeeMs = ms
                };
                if (l.All(c => Ecart(n.Lacet, n.Tangage, c.Lacet, c.Tangage) >= r.Ecart)) break;
            }
            n.RayonNeuf = n.Rayon;
            if (r.Vitesse > 0)
            {
                // Surtout à l'horizontale, comme un adversaire qui court, et jamais deux fois à la même allure.
                double allure = r.Vitesse * (0.7 + h.NextDouble() * 0.6), pente = Rad((h.NextDouble() * 2 - 1) * 30);
                n.VitesseL = (h.NextDouble() < 0.5 ? -1 : 1) * allure * Math.Cos(pente);
                n.VitesseT = allure * Math.Sin(pente);
            }
            return n;
        }

        /// <summary>Déplace une cible mobile ; au bord de la zone, elle repart dans l'autre sens.</summary>
        public static void Bouge(Cible c, Regle r, double secondes)
        {
            if (r.Vitesse <= 0) return;
            c.Lacet += c.VitesseL * secondes; c.Tangage += c.VitesseT * secondes;
            if (Math.Abs(c.Lacet) > r.DemiLargeur) { c.Lacet = r.DemiLargeur * Math.Sign(c.Lacet); c.VitesseL = -c.VitesseL; }
            if (Math.Abs(c.Tangage) > r.DemiHauteur) { c.Tangage = r.DemiHauteur * Math.Sign(c.Tangage); c.VitesseT = -c.VitesseT; }
        }

        /// <summary>Fait rétrécir une cible éclair. Faux quand elle a disparu.</summary>
        public static bool Vit(Cible c, Regle r, double ms)
        {
            if (r.VieMs <= 0) return true;
            double reste = 1 - (ms - c.NeeMs) / r.VieMs;
            c.Rayon = c.RayonNeuf * Math.Max(0, reste);
            return reste > 0;
        }

        /// <summary>Attente avant le signal des réflexes : imprévisible, sinon on mesurerait le rythme et non le réflexe.</summary>
        public static double Attente(Random h) { return 1000 + h.NextDouble() * 2000; }

        /// <summary>Cible du suivi nerveux : elle change de sens et d'allure à des moments imprévisibles.</summary>
        public sealed class Fuyard
        {
            public readonly Cible Cible = new Cible { Rayon = 2.2 };
            private double _vl, _vt, _reste;

            public void Avance(double secondes, Random h)
            {
                _reste -= secondes;
                if (_reste <= 0)
                {
                    _reste = 0.35 + h.NextDouble() * 0.8;
                    double sens = h.NextDouble() < 0.7 ? -Math.Sign(_vl) : Math.Sign(_vl);
                    if (sens == 0) sens = h.NextDouble() < 0.5 ? -1 : 1;
                    _vl = sens * (12 + h.NextDouble() * 18);
                    _vt = (h.NextDouble() * 2 - 1) * 7;
                }
                Cible.Lacet += _vl * secondes; Cible.Tangage += _vt * secondes;
                // Au bord, elle repart vers le centre : elle ne sort jamais de la zone de jeu.
                if (Math.Abs(Cible.Lacet) > 26) { Cible.Lacet = 26 * Math.Sign(Cible.Lacet); _vl = -_vl; }
                if (Math.Abs(Cible.Tangage) > 9) { Cible.Tangage = 9 * Math.Sign(Cible.Tangage); _vt = -_vt; }
            }
        }

        /// <summary>Trajectoire de l'exercice de suivi : trois ondes de périodes différentes, douce et peu prévisible.</summary>
        public static Cible Mobile(double secondes, double phase)
        {
            return new Cible
            {
                Lacet = 17 * Math.Sin(secondes * 0.9 + phase) + 8 * Math.Sin(secondes * 2.3 + phase * 2),
                Tangage = 7 * Math.Sin(secondes * 1.3 + phase * 3),
                Rayon = 2.2
            };
        }

        public sealed class Seance
        {
            public Exercice Exercice;
            public int Tirs, Touches;
            public int Perdues;       // cibles disparues avant d'être touchées
            private double _dernierTouche, _msSur, _msTotal;
            private readonly List<double> _reflexes = new List<double>();

            public void Tir(bool touche, double ms)
            {
                Tirs++;
                if (touche) { Touches++; _dernierTouche = ms; }
            }

            public void Suit(bool dessus, double ms) { _msTotal += ms; if (dessus) _msSur += ms; }

            /// <summary>Un essai de réflexe : délai après le signal ; négatif = clic avant le signal.</summary>
            public void Reflexe(double ms)
            {
                Tirs++;
                if (ms >= 0) { Touches++; _reflexes.Add(ms); }
            }

            public int Precision
            {
                get
                {
                    if (EstSuivi(Exercice)) return _msTotal <= 0 ? 0 : (int)Math.Round(100 * _msSur / _msTotal);
                    return Tirs + Perdues == 0 ? 0 : (int)Math.Round(100.0 * Touches / (Tirs + Perdues));
                }
            }

            /// <summary>Réflexes : le délai médian, qu'un seul essai raté ne fausse pas. Sinon le temps moyen par cible.</summary>
            public int MsParCible
            {
                get
                {
                    if (Exercice == Exercice.Reflexe)
                    {
                        if (_reflexes.Count == 0) return 0;
                        List<double> t = _reflexes.OrderBy(x => x).ToList();
                        return (int)Math.Round((t[(t.Count - 1) / 2] + t[t.Count / 2]) / 2);
                    }
                    return Touches == 0 ? 0 : (int)Math.Round(_dernierTouche / Touches);
                }
            }

            /// <summary>
            /// Cibles : touches × précision, pour que tirer au hasard ne paie pas. Suivi : part du temps sur la cible.
            /// Réflexes : le délai, où le plus petit gagne (voir PlusPetitGagne).
            /// </summary>
            public int Score
            {
                get
                {
                    if (EstSuivi(Exercice)) return Precision;
                    if (Exercice == Exercice.Reflexe) return MsParCible;
                    int n = Tirs + Perdues;
                    return n == 0 ? 0 : (int)Math.Round((double)Touches * Touches / n);
                }
            }
        }

        public static bool PlusPetitGagne(Exercice e) { return e == Exercice.Reflexe; }

        public sealed class Resultat { public DateTime Quand; public Exercice Exercice; public int Score, Precision, MsParCible; }

        public static string Ecrit(DateTime quand, Seance s)
        {
            return string.Join("|", quand.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), s.Exercice, s.Score, s.Precision, s.MsParCible);
        }

        private const int AreneMini = 15;   // secondes : en dessous, c'est un essai, pas un entraînement

        /// <summary>Ligne du journal pour une partie de l'arène (« score|précision|ms par cible|secondes », envoyé par la page) ; null si elle ne compte pas.</summary>
        public static string LigneArene(string partie, DateTime quand)
        {
            string[] p = (partie ?? "").Split('|');
            int score, precision, ms, secondes;
            if (p.Length != 4 || !Entier(p[0], out score) || !Entier(p[1], out precision) || !Entier(p[2], out ms) || !Entier(p[3], out secondes)) return null;
            if (score == 0 || precision > 100 || secondes < AreneMini || secondes > 7200) return null;
            return string.Join("|", quand.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), Exercice.Arene, score, precision, ms);
        }

        private static bool Entier(string s, out int n) { return int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out n); }

        public static List<Resultat> Lit(IEnumerable<string> lignes)
        {
            var l = new List<Resultat>();
            foreach (string ligne in lignes ?? new string[0])
            {
                string[] p = (ligne ?? "").Split('|');
                DateTime d; Exercice e; int s, pr, ms;
                if (p.Length == 5 && DateTime.TryParseExact(p[0], "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)
                    && Enum.TryParse(p[1], out e) && int.TryParse(p[2], out s) && int.TryParse(p[3], out pr) && int.TryParse(p[4], out ms))
                    l.Add(new Resultat { Quand = d, Exercice = e, Score = s, Precision = pr, MsParCible = ms });
            }
            return l;
        }

        /// <summary>Record de l'exercice ; 0 si aucune séance.</summary>
        public static int Meilleur(IEnumerable<Resultat> l, Exercice e)
        {
            List<int> s = l.Where(r => r.Exercice == e && r.Score > 0).Select(r => r.Score).ToList();
            return s.Count == 0 ? 0 : PlusPetitGagne(e) ? s.Min() : s.Max();
        }

        public static bool EstRecord(IEnumerable<Resultat> l, Exercice e, int score)
        {
            int m = Meilleur(l, e);
            return score > 0 && (m == 0 || (PlusPetitGagne(e) ? score < m : score > m));
        }

        /// <summary>Les derniers scores de l'exercice, du plus ancien au plus récent. Une séance sans aucun résultat ne compte pas.</summary>
        public static List<int> Derniers(IEnumerable<Resultat> l, Exercice e, int n)
        {
            List<int> s = l.Where(r => r.Exercice == e && r.Score > 0).OrderBy(r => r.Quand).Select(r => r.Score).ToList();
            return s.Skip(Math.Max(0, s.Count - n)).ToList();
        }

        /// <summary>
        /// Progression en % : médiane des 5 dernières séances contre celle des 5 d'avant, positive quand on s'améliore.
        /// Null avant dix séances : avec moins, l'écart ne dirait que la forme du jour.
        /// </summary>
        public static int? Progression(IEnumerable<Resultat> l, Exercice e)
        {
            List<int> s = Derniers(l, e, 10);
            if (s.Count < 10) return null;
            double avant = s.Take(5).OrderBy(x => x).ElementAt(2), apres = s.Skip(5).OrderBy(x => x).ElementAt(2);
            if (avant <= 0) return null;
            return (int)Math.Round(100 * (apres - avant) / avant) * (PlusPetitGagne(e) ? -1 : 1);
        }

        public static string TexteScore(Exercice e, int score)
        {
            return score <= 0 ? "—" : score + (EstSuivi(e) ? " %" : e == Exercice.Reflexe ? " ms" : "");
        }
    }
}
