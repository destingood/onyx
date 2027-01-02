using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace BTOptimizer
{
    /// <summary>
    /// Notes de version rangées en trois familles (nouveautés, performances, correctifs). PUR. Le journal embarqué et les
    /// notes d'une release GitHub s'écrivent de la même façon : « - **Titre** : texte ». Un sous-titre « ### Correctifs »
    /// range les points qui le suivent ; sans sous-titre, le titre du point décide. « traduit » reçoit les lignes comme la
    /// fenêtre « Quoi de neuf » les affiche (« • Titre : texte »), sous lesquelles en.txt les connaît.
    /// </summary>
    internal static class NotesVersion
    {
        public sealed class Point { public string Famille, Titre, Texte; }
        public sealed class Edition { public string Numero, Titre; public List<Point> Points; }

        public static List<Edition> Lit(string journal, int max, Func<string, string> traduit = null)
        {
            var r = new List<Edition>();
            if (string.IsNullOrEmpty(journal)) return r;
            foreach (string bloc in Regex.Split(journal.Replace("\r", ""), @"^## ", RegexOptions.Multiline).Skip(1))
            {
                if (r.Count == max) break;
                int fin = bloc.IndexOf('\n');
                string tete = (fin < 0 ? bloc : bloc.Substring(0, fin)).Trim();
                int restes = 0;   // points sans traduction
                List<Point> points = Points(fin < 0 ? "" : bloc.Substring(fin), traduit == null ? null : s => { string t = traduit(s); if (t == s) restes++; return t; });
                if (restes > 0) break;   // les versions d'avant ne sont pas traduites non plus : mieux vaut s'arrêter que mélanger deux langues
                Match m = Regex.Match(traduit == null ? tete : traduit(tete), @"^v?(\d+\.\d+)\S*\s*(?:[—–-]\s*(.*))?$");
                if (!m.Success) continue;
                r.Add(new Edition { Numero = m.Groups[1].Value, Titre = Propre(m.Groups[2].Value), Points = points });
            }
            return r;
        }

        public static List<Point> Points(string md, Func<string, string> traduit = null)
        {
            var r = new List<Point>();
            string famille = null, en = null;
            Action ferme = () => { if (en != null) { Point p = Traduit(en, famille, traduit); if (p != null) r.Add(p); en = null; } };
            foreach (string brute in Regex.Replace(md ?? "", "<!--.*?-->", "", RegexOptions.Singleline).Replace("\r", "").Split('\n'))
            {
                string l = brute.Trim();
                if (l.StartsWith("#"))
                {
                    ferme();
                    string t = l.TrimStart('#').Trim();
                    if (t.StartsWith("Installation", StringComparison.OrdinalIgnoreCase)) break;   // consignes de téléchargement manuel
                    famille = DeTitre(t);
                }
                else if (Regex.IsMatch(brute, @"^[-*] ")) { ferme(); en = l.Substring(2).Trim(); }
                else if (l.Length == 0) ferme();
                else if (en != null && brute.StartsWith(" ")) en += Regex.IsMatch(l, @"^[-*] ") ? " " + l.Substring(2).Trim() : " " + l;
            }
            ferme();
            return r;
        }

        private static Point Traduit(string ligne, string famille, Func<string, string> traduit)
        {
            Point p = Lit1(ligne, famille);
            if (p == null || traduit == null) return p;
            string fr = "• " + Propre(ligne), autre = traduit(fr);
            return autre == fr || !autre.StartsWith("• ") ? p : Lit1(autre.Substring(2), p.Famille);   // la famille se devine sur le français
        }

        private static Point Lit1(string ligne, string famille)
        {
            string titre, texte;
            Match m = Regex.Match(ligne, @"^\*\*(.+?)\*\*(.*)$");
            if (m.Success) { titre = m.Groups[1].Value; texte = Regex.Replace(m.Groups[2].Value, @"^[\s:.,–—-]+", ""); }
            else
            {
                m = Regex.Match(ligne, @"^(.{4,110}?)(?:\s?:\s|[.!?]\s|[.!?]?$)(.*)$");
                titre = m.Success ? m.Groups[1].Value : ligne; texte = m.Success ? m.Groups[2].Value : "";
            }
            titre = Propre(titre).TrimEnd('.', ':', ' ');
            return titre.Length == 0 ? null : new Point { Titre = titre, Texte = Propre(texte), Famille = famille ?? Devine(titre) };
        }

        private static string Propre(string s)
        {
            s = Regex.Replace(s ?? "", @"\[([^\]]*)\]\([^)]*\)", "$1");
            return s.Replace("**", "").Replace("__", "").Replace("`", "").Trim();
        }

        private static string DeTitre(string t)
        {
            if (Regex.IsMatch(t, "correct|corrig|fix", RegexOptions.IgnoreCase)) return "correctif";
            if (Regex.IsMatch(t, "perf|fps|vitesse", RegexOptions.IgnoreCase)) return "perf";
            return Regex.IsMatch(t, "nouv", RegexOptions.IgnoreCase) ? "nouveau" : null;
        }

        private static string Devine(string titre)
        {
            if (Regex.IsMatch(titre, @"\b(correct|corrig|répar|ne plante|ne se bloque|n'est plus|ne .{1,30} plus)", RegexOptions.IgnoreCase)) return "correctif";
            if (Regex.IsMatch(titre, @"\b(plus rapide|plus vite|plus fluide|plus léger|démarre en|sans saccade|latence|FPS)", RegexOptions.IgnoreCase)) return "perf";
            return "nouveau";
        }

        // ------------------------------------------------------------------ résumé
        private const double MotsParMinute = 230;

        private static int Mots(string s) { return string.IsNullOrWhiteSpace(s) ? 0 : s.Split((char[])null, StringSplitOptions.RemoveEmptyEntries).Length; }

        /// <summary>Temps de lecture, à 230 mots par minute (lecture silencieuse courante).</summary>
        public static int Secondes(IEnumerable<Point> points) { return (int)Math.Ceiling(points.Sum(p => Mots(p.Titre) + Mots(p.Texte)) * 60 / MotsParMinute); }

        /// <summary>Les premiers points qui se lisent en 15 secondes. Un point trop long garde son titre seul.</summary>
        public static List<Point> Resume(List<Point> points)
        {
            var r = new List<Point>();
            foreach (Point p in points)
            {
                if (r.Count == 4) break;
                var court = new Point { Titre = p.Titre, Famille = p.Famille, Texte = "" };
                if (Secondes(r.Append(p)) <= 15) r.Add(p);
                else if (Secondes(r.Append(court)) <= 15) r.Add(court);
            }
            return r;
        }

        public static List<Dictionary<string, object>> Objets(List<Point> points)
        {
            return points == null ? null : points.Select(p => InterfaceWeb.Objet("category", p.Famille, "title", p.Titre, "text", p.Texte)).ToList();
        }
    }
}
