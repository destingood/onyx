using System;
using System.Collections.Generic;
using System.Globalization;

namespace BTOptimizer
{
    /// <summary>
    /// Maquette du PC en volume : des boîtes posées d'après le matériel détecté, une caméra, un ordre de peinture et un clic.
    /// Aucun moteur 3D ni modèle embarqué : tout se calcule ici, MaquettePcForm ne fait que peindre.
    /// Ce que Windows ne voit pas (boîtier, alimentation, refroidissement) est annoncé comme indicatif, jamais inventé.
    /// </summary>
    internal static class MaquettePc
    {
        internal enum Genre { Boitier, CarteMere, Processeur, Memoire, CarteGraphique, Nvme, Ssd, DisqueDur, Alimentation, Batterie }

        // ------------------------------------------------------------------ matériel et relevés

        internal sealed class Disque
        {
            public string Nom;
            public Genre Genre = Genre.Ssd;
            public bool TypeInconnu;
            public long TailleGo;
            /// <summary>État annoncé par Windows : 0 sain, 1 à surveiller, 2 défaillant, -1 non lu.</summary>
            public int Sante = -1;
            public int TempC = -1, Usure = -1;
        }

        internal sealed class Materiel
        {
            public bool Portable;
            public string Modele, Processeur, CarteMere, CarteGraphique;
            /// <summary>Vrai si la carte graphique est une vraie carte, pas la puce du processeur.</summary>
            public bool Dediee;
            public readonly List<string> Barrettes = new List<string>();
            public readonly List<Disque> Disques = new List<Disque>();
        }

        internal sealed class Releve
        {
            public double CpuCharge = -1, CpuTemp = double.NaN, CpuMhz = double.NaN;
            public double GpuCharge = -1, GpuTemp = double.NaN, GpuWatts, VentiloTr = double.NaN, VentiloPct = double.NaN;
            public long VramUtiliseeMo, VramTotaleMo, RamUtiliseeMo, RamTotaleMo;
            public double RamPct = double.NaN;
        }

        // ------------------------------------------------------------------ géométrie

        /// <summary>X vers la droite, Y vers le haut, Z vers celui qui regarde. Unité : à peu près le centimètre.</summary>
        internal struct V3
        {
            public double X, Y, Z;
            public V3(double x, double y, double z) { X = x; Y = y; Z = z; }
            public static V3 operator +(V3 a, V3 b) { return new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
            public static V3 operator -(V3 a, V3 b) { return new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
            public static V3 operator *(V3 a, double k) { return new V3(a.X * k, a.Y * k, a.Z * k); }
            public double Fois(V3 b) { return X * b.X + Y * b.Y + Z * b.Z; }
        }

        internal struct Boite
        {
            public int Piece;
            public V3 Min, Max;
            /// <summary>Nuance du volume, de 0 (sombre) à 1 (clair) : sépare un radiateur de son circuit.</summary>
            public double Clarte;
            /// <summary>Nombre de ventilateurs dessinés sur la face avant.</summary>
            public int Ventilos;
            private int _matiere;
            /// <summary>Matière donnée par MonPc à ses propres boîtes ; -1 : à déduire de la pièce.</summary>
            public int Matiere { get { return _matiere - 1; } set { _matiere = value + 1; } }

            public V3 Centre() { return (Min + Max) * .5; }

            public V3[] Coins()
            {
                var c = new V3[8];
                for (int i = 0; i < 8; i++) c[i] = new V3((i & 1) == 0 ? Min.X : Max.X, (i & 2) == 0 ? Min.Y : Max.Y, (i & 4) == 0 ? Min.Z : Max.Z);
                return c;
            }

            /// <summary>Les quatre coins d'une face, dans l'ordre du contour. Axe 0 à 2 (X, Y, Z), côté bas ou haut.</summary>
            public V3[] Face(int axe, bool haut)
            {
                V3 a = Min, b = Max;
                if (axe == 0) { double x = haut ? b.X : a.X; return new[] { new V3(x, a.Y, a.Z), new V3(x, b.Y, a.Z), new V3(x, b.Y, b.Z), new V3(x, a.Y, b.Z) }; }
                if (axe == 1) { double y = haut ? b.Y : a.Y; return new[] { new V3(a.X, y, a.Z), new V3(b.X, y, a.Z), new V3(b.X, y, b.Z), new V3(a.X, y, b.Z) }; }
                double z = haut ? b.Z : a.Z; return new[] { new V3(a.X, a.Y, z), new V3(b.X, a.Y, z), new V3(b.X, b.Y, z), new V3(a.X, b.Y, z) };
            }
        }

        internal sealed class Piece
        {
            public string Cle, Titre, Nom;
            public Genre Genre;
            public int Disque = -1;
            /// <summary>Chemin que prend la pièce quand la vue s'éclate.</summary>
            public V3 Ecart;
        }

        internal sealed class Scene
        {
            public bool Portable;
            public readonly List<Piece> Pieces = new List<Piece>();
            public readonly List<Boite> Pose = new List<Boite>();
            private double _eCadre = -1, _demiL, _demiH;

            /// <summary>Les boîtes à leur place ; eclate de 0 (monté) à 1 (pièces écartées).</summary>
            public List<Boite> Place(double eclate)
            {
                var l = new List<Boite>(Pose.Count);
                foreach (Boite b in Pose)
                {
                    Boite c = b; V3 d = Pieces[b.Piece].Ecart * eclate;
                    c.Min += d; c.Max += d; l.Add(c);
                }
                return l;
            }

            /// <summary>Encombrement à l'écran, le même sous tous les angles permis : la maquette ne grossit pas quand on la tourne.</summary>
            internal void Cadre(double eclate, out double demiL, out double demiH)
            {
                if (_eCadre != eclate)
                {
                    _demiL = _demiH = 1e-6;
                    List<Boite> l = Place(eclate);
                    for (double lacet = -LacetMax; lacet <= LacetMax; lacet += 11)
                        for (double tangage = TangageMin; tangage <= TangageMax; tangage += 10)
                        {
                            var cam = new Camera(lacet, tangage, l);
                            foreach (Boite b in l)
                                foreach (V3 p in b.Coins())
                                {
                                    double x, y; cam.Plan(p, out x, out y);
                                    _demiL = Math.Max(_demiL, Math.Abs(x)); _demiH = Math.Max(_demiH, Math.Abs(y));
                                }
                        }
                    _eCadre = eclate;
                }
                demiL = _demiL; demiH = _demiH;
            }
        }

        // Au-delà, on ne verrait plus que le dos du boîtier.
        internal const double LacetMax = 55, TangageMin = -20, TangageMax = 60;
        internal const double LacetTour = 24, TangageTour = 16, LacetPortable = 20, TangagePortable = 46;
        // Pièces écartées : vue de côté pour un PC fixe, plus basse pour un portable. De face, l'écart se fait vers l'œil et ne se voit pas.
        internal const double LacetTourEcarte = 44, TangageTourEcarte = 18, LacetPortableEcarte = 24, TangagePortableEcarte = 20;

        internal sealed class Camera
        {
            private readonly V3 _oeil, _droite, _haut, _avant;
            private readonly double _echelle = 1, _cx, _cy;
            internal V3 Oeil { get { return _oeil; } }

            internal Camera(double lacet, double tangage, List<Boite> boites)
            {
                V3 min = new V3(1e9, 1e9, 1e9), max = new V3(-1e9, -1e9, -1e9);
                foreach (Boite b in boites)
                {
                    min = new V3(Math.Min(min.X, b.Min.X), Math.Min(min.Y, b.Min.Y), Math.Min(min.Z, b.Min.Z));
                    max = new V3(Math.Max(max.X, b.Max.X), Math.Max(max.Y, b.Max.Y), Math.Max(max.Z, b.Max.Z));
                }
                V3 centre = (min + max) * .5, demi = (max - min) * .5;
                double rayon = Math.Sqrt(demi.Fois(demi));
                double a = lacet * Math.PI / 180, t = tangage * Math.PI / 180;
                V3 vers = new V3(Math.Sin(a) * Math.Cos(t), Math.Sin(t), Math.Cos(a) * Math.Cos(t));
                _oeil = centre + vers * (rayon * 3.4);
                _avant = vers * -1;
                _droite = new V3(Math.Cos(a), 0, -Math.Sin(a));
                _haut = new V3(-Math.Sin(a) * Math.Sin(t), Math.Cos(t), -Math.Cos(a) * Math.Sin(t));
            }

            public Camera(double lacet, double tangage, Scene scene, double largeur, double hauteur, double eclate)
                : this(lacet, tangage, scene.Place(eclate))
            {
                double demiL, demiH; scene.Cadre(eclate, out demiL, out demiH);
                _echelle = Math.Min(largeur / 2 / demiL, hauteur / 2 / demiH) * .97;
                _cx = largeur / 2; _cy = hauteur / 2;
            }

            internal void Plan(V3 p, out double x, out double y)
            {
                V3 d = p - _oeil; double z = d.Fois(_avant);
                x = d.Fois(_droite) / z; y = -d.Fois(_haut) / z;
            }

            public void Projette(V3 p, out double x, out double y)
            {
                Plan(p, out x, out y); x = _cx + x * _echelle; y = _cy + y * _echelle;
            }

            /// <summary>Vrai si cette face est tournée vers l'œil.</summary>
            public bool Voit(Boite b, int axe, bool haut)
            {
                double o = axe == 0 ? _oeil.X : axe == 1 ? _oeil.Y : _oeil.Z;
                double bas = axe == 0 ? b.Min.X : axe == 1 ? b.Min.Y : b.Min.Z, sommet = axe == 0 ? b.Max.X : axe == 1 ? b.Max.Y : b.Max.Z;
                return haut ? o > sommet : o < bas;
            }
        }

        internal static bool SeTraversent(Boite a, Boite b)
        {
            const double jeu = 1e-9;   // deux faces collées ne se traversent pas
            return a.Min.X < b.Max.X - jeu && b.Min.X < a.Max.X - jeu && a.Min.Y < b.Max.Y - jeu && b.Min.Y < a.Max.Y - jeu
                && a.Min.Z < b.Max.Z - jeu && b.Min.Z < a.Max.Z - jeu;
        }

        /// <summary>Vrai si « devant » peut masquer « derriere » vue de cette caméra : à peindre après.</summary>
        internal static bool Cache(Boite devant, Boite derriere, Camera cam)
        {
            // Un plan passe entre les deux boîtes : seule celle qui est du côté de l'œil peut masquer l'autre.
            return Peut(devant.Min.X, devant.Max.X, derriere.Min.X, derriere.Max.X, cam.Oeil.X)
                && Peut(devant.Min.Y, devant.Max.Y, derriere.Min.Y, derriere.Max.Y, cam.Oeil.Y)
                && Peut(devant.Min.Z, devant.Max.Z, derriere.Min.Z, derriere.Max.Z, cam.Oeil.Z)
                && Chevauchent(devant, derriere, cam);
        }

        private static bool Peut(double min, double max, double autreMin, double autreMax, double oeil)
        {
            const double jeu = 1e-9;
            if (min >= autreMax - jeu) return oeil > autreMax;   // l'autre est en dessous : il faut regarder d'au-dessus d'elle
            if (max <= autreMin + jeu) return oeil < autreMin;
            return true;
        }

        // Silhouettes à l'écran, comparées sur les directions de leurs arêtes : de simples rectangles englobants feraient
        // croire à des recouvrements qui n'existent pas, jusqu'à rendre l'ordre impossible.
        private static bool Chevauchent(Boite a, Boite b, Camera cam)
        {
            double[] ax, ay, bx, by; Ecran(a, cam, out ax, out ay); Ecran(b, cam, out bx, out by);
            if (!SeCroisent(ax, ay, bx, by, 1, 0) || !SeCroisent(ax, ay, bx, by, 0, 1)) return false;
            for (int i = 0; i < 8; i++)
                for (int bit = 1; bit < 8; bit <<= 1)
                {
                    int j = i | bit; if (j == i) continue;
                    if (!SeCroisent(ax, ay, bx, by, ay[j] - ay[i], ax[i] - ax[j])) return false;
                    if (!SeCroisent(ax, ay, bx, by, by[j] - by[i], bx[i] - bx[j])) return false;
                }
            return true;
        }

        private static void Ecran(Boite b, Camera cam, out double[] x, out double[] y)
        {
            x = new double[8]; y = new double[8]; V3[] c = b.Coins();
            for (int i = 0; i < 8; i++) cam.Plan(c[i], out x[i], out y[i]);
        }

        private static bool SeCroisent(double[] ax, double[] ay, double[] bx, double[] by, double nx, double ny)
        {
            double aMin = double.MaxValue, aMax = double.MinValue, bMin = double.MaxValue, bMax = double.MinValue;
            for (int i = 0; i < 8; i++)
            {
                double a = ax[i] * nx + ay[i] * ny, b = bx[i] * nx + by[i] * ny;
                if (a < aMin) aMin = a; if (a > aMax) aMax = a; if (b < bMin) bMin = b; if (b > bMax) bMax = b;
            }
            double jeu = 1e-9 * (aMax - aMin + bMax - bMin);
            return aMin < bMax - jeu && bMin < aMax - jeu;
        }

        /// <summary>Ordre de peinture, du fond vers l'avant.</summary>
        internal static List<int> Ordre(List<Boite> boites, Camera cam)
        {
            int n = boites.Count;
            var derriere = new List<int>[n];   // ce qui doit être peint avant i
            for (int i = 0; i < n; i++)
            {
                derriere[i] = new List<int>();
                for (int j = 0; j < n; j++) if (i != j && Cache(boites[i], boites[j], cam)) derriere[i].Add(j);
            }
            var ordre = new List<int>(n); var vu = new bool[n];
            Action<int> peint = null;
            peint = i => { if (vu[i]) return; vu[i] = true; foreach (int j in derriere[i]) peint(j); ordre.Add(i); };
            for (int i = 0; i < n; i++) peint(i);
            return ordre;
        }

        /// <summary>Pièce sous le point donné, ou -1.</summary>
        internal static int Touche(List<Boite> boites, Camera cam, double x, double y)
        {
            List<int> ordre = Ordre(boites, cam);
            for (int k = ordre.Count - 1; k >= 0; k--)
            {
                Boite b = boites[ordre[k]];
                for (int axe = 0; axe < 3; axe++)
                    foreach (bool haut in new[] { false, true })
                        if (cam.Voit(b, axe, haut) && Dedans(b.Face(axe, haut), cam, x, y)) return b.Piece;
            }
            return -1;
        }

        private static bool Dedans(V3[] face, Camera cam, double x, double y)
        {
            bool dedans = false; double px, py, qx, qy;
            cam.Projette(face[face.Length - 1], out qx, out qy);
            foreach (V3 p in face)
            {
                cam.Projette(p, out px, out py);
                if (py > y != qy > y && x < (qx - px) * (y - py) / (qy - py) + px) dedans = !dedans;
                qx = px; qy = py;
            }
            return dedans;
        }

        // ------------------------------------------------------------------ construction

        internal static Scene Construit(Materiel m)
        {
            var s = new Scene { Portable = m.Portable };
            Action<int, double, double, double, double, double, double, double> boite = (piece, x1, x2, y1, y2, z1, z2, clarte) =>
                s.Pose.Add(new Boite { Piece = piece, Min = new V3(x1, y1, z1), Max = new V3(x2, y2, z2), Clarte = clarte });
            Func<string, string, string, Genre, V3, int> piece1 = (cle, titre, nom, genre, ecart) =>
            {
                s.Pieces.Add(new Piece { Cle = cle, Titre = titre, Nom = nom, Genre = genre, Ecart = ecart });
                return s.Pieces.Count - 1;
            };
            if (m.Portable) Portable(m, piece1, boite, s); else Tour(m, piece1, boite, s);
            return s;
        }

        private static string Ou(string nom, string repli) { return string.IsNullOrWhiteSpace(nom) ? repli : nom.Trim(); }

        // L'ordre des pièces est celui de la liste à l'écran : ce qui compte en jeu d'abord, le décor à la fin.
        private static void Tour(Materiel m, Func<string, string, string, Genre, V3, int> piece,
                                 Action<int, double, double, double, double, double, double, double> boite, Scene s)
        {
            if (m.Dediee)
            {
                int gpu = piece("graphique", "Carte graphique", Ou(m.CarteGraphique, "Modèle non lu"), Genre.CarteGraphique, new V3(0, 0, 28));
                boite(gpu, 1, 31, 10, 22, 6, 6.6, .2);
                boite(gpu, 1, 31, 10, 22, 6.6, 10.6, .55);
                Boite avant = s.Pose[s.Pose.Count - 1]; avant.Ventilos = 2; s.Pose[s.Pose.Count - 1] = avant;
                boite(gpu, .1, .9, 9, 23, 5, 11, .8);
            }
            int cpu = piece("processeur", "Processeur", Ou(m.Processeur, "Modèle non lu"), Genre.Processeur, new V3(0, 0, 22));
            boite(cpu, 12, 19.6, 30.5, 38.1, 1, 1.7, .25);
            boite(cpu, 13.1, 18.5, 31.6, 37, 1.7, 2.5, 1);
            Memoire(m, piece, new V3(0, 0, 11), (id, i, n) => { double pas = Math.Min(1.9, 9.0 / n); boite(id, 22.5 + i * pas, 23.2 + i * pas, 28, 42, 1, 5, .7); });

            int nvme = 0, ssd = 0, hdd = 0;
            for (int i = 0; i < m.Disques.Count; i++)
            {
                Disque d = m.Disques[i];
                int id = piece("disque" + i, TitreDisque(d), Ou(d.Nom, "Modèle non lu"), d.Genre, new V3(0, 0, d.Genre == Genre.Nvme ? 11 : 16));
                s.Pieces[id].Disque = i;
                // Au-delà de trois par type, il n'y a plus la place : le disque reste dans la liste.
                if (d.Genre == Genre.Nvme)
                {
                    if (nvme < 3) { double x = nvme == 1 ? 17.5 : 7.5, y = nvme == 2 ? 27.4 : 24; boite(id, x, x + 8, y, y + 2.2, 1, 1.6, .85); }
                    nvme++;
                }
                else if (d.Genre == Genre.Ssd)
                {
                    if (ssd < 3) boite(id, 19, 29, .4 + ssd * 2.2, 1.5 + ssd * 2.2, 5, 13, .6);
                    ssd++;
                }
                else
                {
                    if (hdd < 3) boite(id, 32, 43, .4 + hdd * 3.6, 3.1 + hdd * 3.6, 3, 17, .5);
                    hdd++;
                }
            }

            int mere = piece("cartemere", "Carte mère", Ou(m.CarteMere, "Modèle non lu"), Genre.CarteMere, new V3(0, 0, 5));
            boite(mere, 1.5, 31.8, 13.5, 44, .4, 1, .15);
            boite(mere, 2, 6.2, 29, 43, 1, 4.4, .5);     // connecteurs arrière et leur radiateur
            boite(mere, 9, 20, 40, 43, 1, 3, .5);        // radiateur de l'alimentation du processeur
            boite(mere, 22, 29, 15, 20.5, 1, 1.9, .4);   // puce de la carte mère
            int alim = piece("alimentation", "Alimentation", "Non détectable", Genre.Alimentation, new V3(0, 0, 16));
            boite(alim, .6, 16.5, .3, 8.6, 3, 18, .35);
            int boitier = piece("boitier", "Boîtier", Ou(m.Modele, "PC fixe"), Genre.Boitier, new V3());
            boite(boitier, 0, 44, 0, 46, -.6, 0, .1);
            boite(boitier, 0, 44, -.8, 0, -.6, 20, .2);
            boite(boitier, -.6, 0, -.8, 46, -.6, 20, .15);
        }

        private static void Portable(Materiel m, Func<string, string, string, Genre, V3, int> piece,
                                     Action<int, double, double, double, double, double, double, double> boite, Scene s)
        {
            if (m.Dediee)
            {
                int gpu = piece("graphique", "Carte graphique", Ou(m.CarteGraphique, "Modèle non lu"), Genre.CarteGraphique, new V3(0, 11, 0));
                boite(gpu, 18, 24, .8, 1.2, 3.5, 9.5, .25);
                boite(gpu, 19.4, 22.6, 1.2, 1.7, 4.9, 8.1, 1);
            }
            int cpu = piece("processeur", "Processeur", Ou(m.Processeur, "Modèle non lu"), Genre.Processeur, new V3(0, 11, 0));
            boite(cpu, 11, 16.2, .8, 1.2, 4, 9.2, .25);
            boite(cpu, 12.2, 15, 1.2, 1.7, 5.2, 8, 1);
            Memoire(m, piece, new V3(0, 11, 0), (id, i, n) => { double pas = Math.Min(4.4, 9.6 / n); boite(id, 26, 33, .8, 1.4, 2.6 + i * pas, 2.6 + (i + .82) * pas, .7); });

            int nvme = 0, sata = 0;
            for (int i = 0; i < m.Disques.Count; i++)
            {
                Disque d = m.Disques[i];
                int id = piece("disque" + i, TitreDisque(d), Ou(d.Nom, "Modèle non lu"), d.Genre, new V3(0, d.Genre == Genre.Nvme ? 11 : 7, 0));
                s.Pieces[id].Disque = i;
                if (d.Genre == Genre.Nvme) { if (nvme < 3) boite(id, 3, 10, .8, 1.3, 2.8 + nvme * 3, 5 + nvme * 3, .85); nvme++; }
                else { if (sata < 1) boite(id, 25.5, 34, .2, 1.4, 14.6, 24, .5); sata++; }
            }

            int mere = piece("cartemere", "Carte mère", Ou(m.CarteMere, "Modèle non lu"), Genre.CarteMere, new V3(0, 4, 0));
            boite(mere, 2, 34, .3, .8, 1.6, 13.4, .15);
            int batterie = piece("batterie", "Batterie", "Capacité non lue ici", Genre.Batterie, new V3(0, 7, 0));
            boite(batterie, 2, 24.5, .2, 1.4, 14.6, 24, .4);
            int boitier = piece("boitier", "Châssis", Ou(m.Modele, "PC portable"), Genre.Boitier, new V3());
            boite(boitier, 0, 36, -.9, 0, 0, 25.5, .2);
            boite(boitier, 0, 36, -.9, 21, -.8, 0, .1);
        }

        private static void Memoire(Materiel m, Func<string, string, string, Genre, V3, int> piece, V3 ecart, Action<int, int, int> barrette)
        {
            int n = Math.Min(m.Barrettes.Count, 8);
            int id = piece("memoire", "Mémoire", n == 0 ? "Barrettes non lues" : NomMemoire(m.Barrettes), Genre.Memoire, ecart);
            for (int i = 0; i < n; i++) barrette(id, i, n);
        }

        private static string NomMemoire(List<string> b)
        {
            return b.TrueForAll(x => x == b[0]) ? b.Count + " × " + b[0] : b.Count + " barrettes différentes";
        }

        /// <summary>Marque et modèle sans les cases laissées vides par le fabricant, ni la marque répétée. null si rien d'utile.</summary>
        internal static string Propre(string marque, string modele)
        {
            Func<string, string> net = t =>
            {
                t = System.Text.RegularExpressions.Regex.Replace((t ?? "").Replace("(R)", "").Replace("(TM)", ""), @"\s+", " ").Trim();
                return System.Text.RegularExpressions.Regex.IsMatch(t, "O\\.E\\.M|^System (Product|manufacturer)|^Default string$|^Not Specified$|^None$",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase) ? "" : t;
            };
            string a = net(marque), b = net(modele);
            if (b.Length == 0) return a.Length == 0 ? null : a;
            return a.Length == 0 || b.StartsWith(a.Split(' ')[0], StringComparison.OrdinalIgnoreCase) ? b : a + " " + b;
        }

        private static string TitreDisque(Disque d)
        {
            if (d.TypeInconnu) return "Disque";
            return d.Genre == Genre.Nvme ? "SSD NVMe" : d.Genre == Genre.Ssd ? "SSD" : "Disque dur";
        }

        // ------------------------------------------------------------------ état

        /// <summary>0 : normal, 0,5 : à surveiller, 1 : trop chaud, NaN : température non lue.</summary>
        internal static double Chaleur(Genre g, double t)
        {
            if (double.IsNaN(t) || t <= 0 || t > 130) return double.NaN;
            switch (g)
            {
                case Genre.CarteGraphique: return Rampe(t, 55, 75, 83);   // seuils de la fenêtre « Températures »
                case Genre.Processeur: return Rampe(t, 60, 80, 90);       // idem
                case Genre.Nvme:
                case Genre.Ssd: return Rampe(t, 50, 60, 70);              // plage d'emploi courante des SSD : jusqu'à 70 °C
                case Genre.DisqueDur: return Rampe(t, 40, 50, 60);        // et des disques durs : jusqu'à 60 °C
                default: return double.NaN;
            }
        }

        private static double Rampe(double v, double calme, double alerte, double trop)
        {
            if (v <= calme) return 0;
            if (v >= trop) return 1;
            return v < alerte ? .5 * (v - calme) / (alerte - calme) : .5 + .5 * (v - alerte) / (trop - alerte);
        }

        /// <summary>État d'une pièce, de 0 à 1 ; NaN quand rien ne permet de le dire. Une charge élevée n'est pas un défaut : elle ne compte pas.</summary>
        internal static double Etat(Piece p, Materiel m, Releve r)
        {
            switch (p.Genre)
            {
                case Genre.Processeur: return Chaleur(p.Genre, r.CpuTemp);
                case Genre.CarteGraphique: return Chaleur(p.Genre, r.GpuTemp);
                case Genre.Memoire: return r.RamTotaleMo <= 0 || double.IsNaN(r.RamPct) ? double.NaN : Rampe(r.RamPct, 75, 90, 98);
                case Genre.Nvme:
                case Genre.Ssd:
                case Genre.DisqueDur:
                    Disque d = m.Disques[p.Disque];
                    double t = d.TypeInconnu ? double.NaN : Chaleur(d.Genre, d.TempC);
                    if (d.Sante == 2) return 1;
                    if (d.Sante == 1) return double.IsNaN(t) ? .5 : Math.Max(.5, t);
                    return d.Sante == 0 && double.IsNaN(t) ? 0 : t;
                default: return double.NaN;
            }
        }

        /// <summary>La valeur à lire d'un coup d'œil dans la liste.</summary>
        internal static string Resume(Piece p, Materiel m, Releve r)
        {
            switch (p.Genre)
            {
                case Genre.Processeur: return !double.IsNaN(r.CpuTemp) ? Degres(r.CpuTemp) : r.CpuCharge >= 0 ? Pct(r.CpuCharge) : "";
                case Genre.CarteGraphique: return r.GpuTemp > 0 ? Degres(r.GpuTemp) : r.GpuCharge >= 0 ? Pct(r.GpuCharge) : "";
                case Genre.Memoire: return double.IsNaN(r.RamPct) ? "" : Pct(r.RamPct);
                case Genre.Nvme:
                case Genre.Ssd:
                case Genre.DisqueDur:
                    Disque d = m.Disques[p.Disque];
                    return d.Sante == 2 ? "Défaillant" : d.Sante == 1 ? "À surveiller" : d.TempC > 0 ? Degres(d.TempC) : d.Sante == 0 ? "Sain" : "";
                default: return "";
            }
        }

        internal static List<string[]> Fiche(Piece p, Materiel m, Releve r)
        {
            var l = new List<string[]>();
            Action<string, string> ligne = (nom, valeur) => { if (!string.IsNullOrEmpty(valeur)) l.Add(new[] { nom, valeur }); };
            switch (p.Genre)
            {
                case Genre.Processeur:
                    ligne("Température", double.IsNaN(r.CpuTemp) ? "non lue : ce PC ne la donne pas à Windows" : Degres(r.CpuTemp));
                    ligne("Charge", r.CpuCharge < 0 ? "non lue" : Pct(r.CpuCharge));
                    ligne("Fréquence", double.IsNaN(r.CpuMhz) || r.CpuMhz <= 0 ? "" : (r.CpuMhz / 1000).ToString("0.00", Culture) + " GHz");
                    if (!m.Dediee) ligne("Partie graphique", m.CarteGraphique);
                    ligne("Refroidisseur", "non dessiné : Windows ne le voit pas");
                    break;
                case Genre.CarteGraphique:
                    ligne("Température", r.GpuTemp > 0 ? Degres(r.GpuTemp) : "non lue");
                    ligne("Charge", r.GpuCharge < 0 ? "non lue" : Pct(r.GpuCharge));
                    ligne("Mémoire vidéo", r.VramTotaleMo <= 0 ? "" : Go(r.VramUtiliseeMo) + " / " + Go(r.VramTotaleMo) + " Go");
                    ligne("Puissance", r.GpuWatts > 0 ? r.GpuWatts.ToString("0", Culture) + " W" : "");
                    ligne("Ventilateur", r.VentiloTr == 0 ? "arrêté" : r.VentiloTr > 0 ? r.VentiloTr.ToString("0", Culture) + " tr/min"
                        : r.VentiloPct >= 0 ? Pct(r.VentiloPct) : "non lu");
                    break;
                case Genre.Memoire:
                    ligne("Utilisée", r.RamTotaleMo <= 0 ? "non lue" : Go(r.RamUtiliseeMo) + " / " + Go(r.RamTotaleMo) + " Go");
                    for (int i = 0; i < m.Barrettes.Count; i++) ligne("Barrette " + (i + 1), m.Barrettes[i]);
                    break;
                case Genre.Nvme:
                case Genre.Ssd:
                case Genre.DisqueDur:
                    Disque d = m.Disques[p.Disque];
                    ligne("État", d.Sante == 0 ? "sain" : d.Sante == 1 ? "à surveiller : sauvegarde tes fichiers" : d.Sante == 2 ? "défaillant : sauvegarde tes fichiers maintenant" : "non lu");
                    ligne("Température", d.TempC > 0 ? Degres(d.TempC) : "non lue");
                    ligne("Capacité", d.TailleGo > 0 ? d.TailleGo.ToString("0", Culture) + " Go" : "");
                    ligne("Usure", d.Usure >= 0 ? Pct(d.Usure) : "");
                    if (d.TypeInconnu) ligne("Type", "non donné par Windows");
                    break;
                case Genre.CarteMere:
                    ligne("Modèle", p.Nom);
                    ligne("Température", "non lue : il faudrait un pilote qu'ONYX n'installe pas");
                    break;
                case Genre.Alimentation:
                    ligne("Dessin", "indicatif : Windows ne voit pas l'alimentation");
                    break;
                case Genre.Batterie:
                    ligne("Dessin", "indicatif : son usure n'est pas lue ici");
                    break;
                default:
                    ligne("Dessin", "indicatif : Windows ne connaît ni la forme du PC ni ses ventilateurs");
                    break;
            }
            return l;
        }

        private static CultureInfo Culture { get { return Langue.Culture; } }
        private static string Degres(double t) { return t.ToString("0", Culture) + " °C"; }
        private static string Pct(double v) { return v.ToString("0", Culture) + " %"; }
        private static string Go(long mo) { return (mo / 1024.0).ToString("0.0", Culture); }
    }
}
