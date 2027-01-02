using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace BTOptimizer
{
    /// <summary>
    /// Page « En jeu » : ce qu'elle peut régler (viseur, compteur, filtre, profil) et le viseur gardé par chaque profil. PUR.
    /// La page envoie un texte court ; tout ce qui sort des bornes de nos fenêtres est refusé, rien n'est corrigé en douce.
    /// </summary>
    internal static class EnJeu
    {
        public sealed class Profil { public string Id, Nom; public int Modele; }
        /// <summary>Un filtre de ColorFilter : contraste, gamma R V B, gain R V B. La page dessine l'aperçu avec ces nombres.</summary>
        public sealed class Filtre { public string Nom; public double[] Courbe; }

        /// <summary>Le modèle n'est qu'un point de départ : dès que le joueur retouche le viseur, c'est le sien qui est gardé.</summary>
        public static readonly Profil[] Profils =
        {
            new Profil { Id = Defaut, Nom = "Par défaut", Modele = 0 },
            new Profil { Id = "cs2", Nom = "Counter-Strike 2", Modele = 2 },
            new Profil { Id = "valorant", Nom = "Valorant", Modele = 2 },
            new Profil { Id = "warzone", Nom = "Warzone", Modele = 3 },
            new Profil { Id = "apex", Nom = "Apex Legends", Modele = 0 },
            new Profil { Id = "fortnite", Nom = "Fortnite", Modele = 4 },
        };
        public const string Defaut = "defaut";
        public const int NbFiltres = 6;   // ColorFilter : 1 à 6, 0 = aucun

        public sealed class Etat
        {
            public string Profil = Defaut;
            /// <summary>Filtre remis par l'interrupteur : le fichier du filtre oublie lequel quand on l'éteint.</summary>
            public int Filtre = 1;
            public Dictionary<string, string> Viseurs = new Dictionary<string, string>(StringComparer.Ordinal);
        }

        public static Profil Trouve(string id) { return Array.Find(Profils, p => p.Id == id); }

        public static Etat Lit(string texte)
        {
            var e = new Etat();
            foreach (string ligne in (texte ?? "").Split('\n'))
            {
                int i = ligne.IndexOf('=');
                if (i <= 0) continue;
                string cle = ligne.Substring(0, i).Trim(), v = ligne.Substring(i + 1).Trim();
                int n;
                if (cle == "profil" && Trouve(v) != null) e.Profil = v;
                else if (cle == "filtre" && Entier(v, 1, NbFiltres, out n)) e.Filtre = n;
                else if (cle.StartsWith("viseur.", StringComparison.Ordinal) && Trouve(cle.Substring(7)) != null && CodeViseur.Lit(v) != null) e.Viseurs[cle.Substring(7)] = v;
            }
            return e;
        }

        public static string Ecrit(Etat e)
        {
            var s = new StringBuilder("profil=" + e.Profil + "\nfiltre=" + e.Filtre.ToString(CultureInfo.InvariantCulture) + "\n");
            foreach (Profil p in Profils) { string v; if (e.Viseurs.TryGetValue(p.Id, out v)) s.Append("viseur.").Append(p.Id).Append('=').Append(v).Append('\n'); }
            return s.ToString();
        }

        /// <summary>Passe à un profil et rend le viseur à poser. Celui d'avant est gardé dans le profil quitté : rien n'est perdu.</summary>
        public static string Passe(Etat e, string viseurActuel, string vers)
        {
            e.Viseurs[e.Profil] = viseurActuel;
            string code;
            if (!e.Viseurs.TryGetValue(vers, out code)) e.Viseurs[vers] = code = CodeViseur.Ecrit(CodeViseur.Modeles[Trouve(vers).Modele]);
            e.Profil = vers;
            return code;
        }

        /// <summary>« position;taille;couleur;style;mesures » posé sur les options actuelles ; null si une valeur est inconnue.</summary>
        public static CompteurJeu.Options Compteur(string texte, CompteurJeu.Options avant)
        {
            string[] p = (texte ?? "").Split(';');
            int position, taille, couleur, style;
            if (p.Length != 5 || !Entier(p[0], 0, CompteurJeu.NbPositions - 1, out position) || !Entier(p[1], 0, CompteurJeu.Tailles.Length - 1, out taille)
                || !Entier(p[2], 0, CompteurJeu.Couleurs.Length - 1, out couleur) || !Entier(p[3], 0, CompteurJeu.Styles.Length - 1, out style)) return null;
            string[] lignes = p[4].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            if (lignes.Any(l => Array.IndexOf(CompteurJeu.Toutes, l) < 0)) return null;
            return new CompteurJeu.Options
            {
                Actif = avant.Actif, DureeMinuteur = avant.DureeMinuteur, SonMinuteur = avant.SonMinuteur,
                Position = position, Taille = taille, Couleur = couleur, Style = style, Lignes = new HashSet<string>(lignes, StringComparer.Ordinal),
            };
        }

        /// <summary>« filtre;intensité;contraste renforcé ».</summary>
        public static bool LitFiltre(string texte, out int index, out int intensite, out bool vif)
        {
            string[] p = (texte ?? "").Split(';');
            int v = 0; index = intensite = 0;
            bool ok = p.Length == 3 && Entier(p[0], 1, NbFiltres, out index) && Entier(p[1], 0, 100, out intensite) && Entier(p[2], 0, 1, out v);
            vif = v == 1;
            return ok;
        }

        /// <summary>« viseur|… », « compteur|… », « filtre|… » ou « profil|… » ; null si la demande est refusée.</summary>
        public static string[] Regle(string nom)
        {
            int i = (nom ?? "").IndexOf('|'), a, b; bool c;
            if (i <= 0) return null;
            string quoi = nom.Substring(0, i), valeur = nom.Substring(i + 1);
            bool ok = quoi == "viseur" ? CodeViseur.Lit(valeur) != null
                : quoi == "compteur" ? Compteur(valeur, new CompteurJeu.Options()) != null
                : quoi == "filtre" ? LitFiltre(valeur, out a, out b, out c)
                : quoi == "profil" && Trouve(valeur) != null;
            return ok ? new[] { quoi, valeur } : null;
        }

        private static bool Entier(string s, int min, int max, out int v)
        {
            return int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out v) && v >= min && v <= max;
        }
    }

    internal static partial class InterfaceWeb
    {
        /// <summary>Tout ce que la page « En jeu » montre : les réglages relus, et les listes de nos propres fenêtres.</summary>
        public static object EnJeuPage(EnJeu.Etat e, string viseur, CompteurJeu.Options c, EnJeu.Filtre[] filtres, int filtre, int intensite, bool vif)
        {
            return Objet(
                "viseur", viseur,
                "modeles", CodeViseur.Modeles.Select(m => Objet("nom", T(m.Nom), "code", CodeViseur.Ecrit(m))).ToArray(),
                "profil", e.Profil,
                "profils", EnJeu.Profils.Select(p => Objet("id", p.Id, "nom", T(p.Nom))).ToArray(),
                "compteur", Objet("position", c.Position, "taille", c.Taille, "couleur", c.Couleur, "style", c.Style, "lignes", CompteurJeu.Toutes.Where(c.A).ToArray()),
                "positions", CompteurJeu.Positions.Select(T).ToArray(), "tailles", CompteurJeu.Tailles.Select(T).ToArray(),
                "couleurs", CompteurJeu.Couleurs.Select(T).ToArray(), "styles", CompteurJeu.Styles.Select(T).ToArray(),
                "mesures", CompteurJeu.Toutes.Select(id => Objet("id", id, "nom", T(CompteurJeu.Libelle(id)))).ToArray(),
                "filtre", Objet("index", filtre, "intensite", intensite, "vif", vif),
                "filtres", filtres.Select((f, i) => Objet("id", i, "nom", T(f.Nom), "courbe", f.Courbe)).Skip(1).ToArray(),
                "jeux", Sensibilite.Jeux.Select(j => Objet("nom", j.Nom, "degres", j.Degres, "decimales", j.Decimales)).ToArray());
        }
    }
}
