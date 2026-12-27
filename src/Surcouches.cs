using System;
using System.Collections.Generic;
using System.Linq;

namespace BTOptimizer
{
    /// <summary>
    /// Surcouches affichées par-dessus les jeux (Steam, Xbox, Discord, NVIDIA). Partie PURE : la ligne du fichier de Steam.
    ///
    /// Steam garde son interrupteur « Activer l'overlay Steam en jeu » dans userdata\&lt;compte&gt;\config\localconfig.vdf,
    /// bloc UserLocalConfigStore › system, clé EnableGameOverlay (relevé : gist.github.com/mgora/bd2ece3ba2c041e8061c912475194bfd,
    /// confirmé par github.com/ValveSoftware/steam-for-linux/issues/13948). Absente, l'overlay est actif.
    ///
    /// Discord et NVIDIA n'ont pas de réglage documenté accessible de l'extérieur : ONYX dit où les couper, sans rien écrire.
    /// </summary>
    internal static partial class Surcouches
    {
        private const string Cle = "EnableGameOverlay";
        public const string Absent = "absent";

        /// <summary>« 0 », « 1 », « absent », ou null si le fichier n'a pas la forme attendue.</summary>
        public static string Valeur(string vdf)
        {
            int debut, ligne;
            string[] l = Decoupe(vdf, out debut, out ligne);
            if (l == null) return null;
            if (ligne < 0) return Absent;
            string v = Jetons(l[ligne]).ElementAtOrDefault(1);
            return v == "0" || v == "1" ? v : null;
        }

        /// <summary>Texte avec cette valeur (« absent » retire la ligne) ; null si l'on ne sait pas l'écrire sans risque.</summary>
        public static string Pose(string vdf, string valeur)
        {
            if (Valeur(vdf) == null || (valeur != "0" && valeur != "1" && valeur != Absent)) return null;
            int debut, ligne;
            List<string> l = Decoupe(vdf, out debut, out ligne).ToList();
            string fin = l[debut].EndsWith("\r") ? "\r" : "";
            string neuve = "\t\t\"" + Cle + "\"\t\t\"" + valeur + "\"" + fin;
            if (valeur == Absent) { if (ligne >= 0) l.RemoveAt(ligne); }
            else if (ligne >= 0) l[ligne] = neuve;
            else l.Insert(debut + 1, neuve);
            return string.Join("\n", l);
        }

        /// <summary>Lignes du fichier ; accolade ouvrante du bloc « system » de premier niveau, et ligne de la clé (-1 si absente).</summary>
        private static string[] Decoupe(string vdf, out int debut, out int ligne)
        {
            debut = ligne = -1;
            if (string.IsNullOrEmpty(vdf)) return null;
            string[] l = vdf.Split('\n');
            int prof = 0;
            bool dans = false;
            string titre = null;
            for (int i = 0; i < l.Length; i++)
            {
                string t = l[i].Trim();
                if (t == "{")
                {
                    prof++;
                    if (prof == 1 && titre != "UserLocalConfigStore") return null;
                    if (prof == 2 && titre == "system" && debut < 0) { debut = i; dans = true; }
                }
                else if (t == "}") { if (prof == 2) dans = false; prof--; }
                else
                {
                    string[] j = Jetons(t);
                    titre = j.Length == 1 ? j[0] : null;
                    if (dans && prof == 2 && j.Length == 2 && j[0] == Cle) ligne = i;
                }
                if (prof < 0) return null;
            }
            return prof == 0 && debut >= 0 ? l : null;   // accolades non refermées : fichier coupé, on n'y touche pas
        }

        private static string[] Jetons(string ligne)
        {
            string[] p = ligne.Trim().Split('"');
            return p.Length == 3 ? new[] { p[1] } : p.Length == 5 ? new[] { p[1], p[3] } : new string[0];
        }

        /// <summary>Vrai si l'état noté appartient à un autre compte : en couper un second perdrait son état d'origine.</summary>
        public static bool AutreCompte(string etat, string compte)
        {
            string c, v;
            return etat != null && !(LitEtat(etat, out c, out v) && c == compte);
        }

        public static string EcritEtat(string compte, string valeur) { return compte + "|" + valeur; }

        /// <summary>Compte (chiffres seulement : il forme un chemin) et valeur d'avant.</summary>
        public static bool LitEtat(string texte, out string compte, out string valeur)
        {
            compte = valeur = null;
            string[] p = (texte ?? "").Trim().Split('|');
            if (p.Length != 2 || p[0].Length == 0 || p[0].Any(c => c < '0' || c > '9') || (p[1] != "0" && p[1] != "1" && p[1] != Absent)) return false;
            compte = p[0]; valeur = p[1];
            return true;
        }
    }
}
