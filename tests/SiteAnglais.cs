using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace BTOptimizer.Tests
{
    /// <summary>
    /// Version anglaise du site : elle part des pages françaises finies et remplace chaque texte par sa traduction.
    /// Une seule source (le français) : une page modifiée signale aussitôt ses textes à retraduire.
    /// marketing/pages/en/textes.tsv : « français, tabulation, anglais ». Les balises en ligne y deviennent &lt;1&gt;…&lt;/1&gt;,
    /// les dates {date} : la traduction garde les mêmes repères.
    /// </summary>
    internal static class SiteAnglais
    {
        private const string Dossier = "marketing/pages/en/";
        private static readonly HashSet<string> EnLigne = new HashSet<string> { "a", "b", "strong", "em", "i", "code", "span", "br", "time", "kbd", "small", "sup", "sub", "abbr", "mark", "wbr" };
        private static readonly HashSet<string> Seules = new HashSet<string> { "br", "wbr" };
        private static readonly string[] Mois = { "janvier", "février", "mars", "avril", "mai", "juin", "juillet", "août", "septembre", "octobre", "novembre", "décembre" };
        private static readonly Regex Date = new Regex("\\b(\\d{1,2})(?:er)? (" + string.Join("|", Mois) + ") (\\d{4})\\b");
        private static readonly Regex Jeton = new Regex("<!--.*?-->|<script\\b.*?</script>|<style\\b.*?</style>|<[^>]+>|[^<]+", RegexOptions.Singleline);

        private static Dictionary<string, string> _textes, _slugs;
        private static readonly SortedDictionary<string, string> _manques = new SortedDictionary<string, string>(StringComparer.Ordinal);
        private static string _adresse, _page;

        /// <summary>Textes sans traduction, ou dont les repères ne correspondent pas.</summary>
        internal static ICollection<string> Manques() { SitePages.Tout(); return _manques.Keys; }

        internal static void Charge(string adresse)
        {
            _adresse = adresse; _manques.Clear();
            _slugs = SiteTests.Lit(Dossier + "slugs.txt").Split('\n').Select(l => l.Split('=')).Where(l => l.Length == 2).ToDictionary(l => l[0].Trim(), l => l[1].Trim());
            _textes = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string l in SiteTests.Lit(Dossier + "textes.tsv").Split('\n'))
            {
                int d = l.IndexOf('\t');
                if (d > 0) _textes[l.Substring(0, d)] = l.Substring(d + 1).TrimEnd('\r');
            }
        }

        internal static string Slug(string fr)
        {
            string en;
            if (!_slugs.TryGetValue(fr, out en)) throw new InvalidDataException("Adresse anglaise absente de slugs.txt : " + fr);
            return en;
        }

        // ---------------------------------------------------------------- page

        /// <summary>Page française finie → page anglaise. « slug » vide : l'accueil.</summary>
        internal static string Page(string html, string slug)
        {
            _page = slug;
            string r = Traduit(html);
            r = Regex.Replace(r, "<a class=\"langue\"[^>]*>.*?</a>", "<a class=\"langue\" href=\"" + (slug == "" ? "../" : "../../" + slug + "/") + "\" hreflang=\"fr\" lang=\"fr\">Français</a>", RegexOptions.Singleline);
            r = r.Replace("<html lang=\"fr\">", "<html lang=\"en\">").Replace("content=\"fr_FR\"", "content=\"en_US\"");
            return Regex.Replace(r, "(<script type=\"application/ld\\+json\">)(.*?)(</script>)", m => m.Groups[1].Value + Donnees(m.Groups[2].Value, r) + m.Groups[3].Value, RegexOptions.Singleline);
        }

        private static string Traduit(string html)
        {
            var jetons = Jeton.Matches(html).Select(m => m.Value).ToList();
            var bloc = new HashSet<int>(Enumerable.Range(0, jetons.Count).Where(i => EstBloc(jetons[i])));
            // Une balise en ligne dont l'autre moitié est séparée par un bloc (« <a><svg/>texte</a> ») coupe elle aussi le texte.
            var pile = new Stack<KeyValuePair<string, int>>();
            for (int i = 0; i < jetons.Count; i++)
            {
                if (bloc.Contains(i)) { foreach (var x in pile) bloc.Add(x.Value); pile.Clear(); continue; }
                string t = jetons[i];
                if (t[0] != '<' || Seules.Contains(NomDe(t))) continue;
                if (t[1] != '/') pile.Push(new KeyValuePair<string, int>(NomDe(t), i));
                else if (pile.Count > 0 && pile.Peek().Key == NomDe(t)) pile.Pop();
                else bloc.Add(i);
            }
            foreach (var x in pile) bloc.Add(x.Value);

            var s = new StringBuilder();
            var suite = new List<string>();
            for (int i = 0; i <= jetons.Count; i++)
            {
                if (i < jetons.Count && !bloc.Contains(i)) { suite.Add(jetons[i]); continue; }
                s.Append(Suite(suite)); suite.Clear();
                if (i < jetons.Count) s.Append(Bloc(jetons[i]));
            }
            return s.ToString();
        }

        private static string NomDe(string balise) { return Regex.Match(balise, "^</?([a-zA-Z0-9]+)").Groups[1].Value.ToLowerInvariant(); }

        private static bool EstBloc(string t)
        {
            return t[0] == '<' && (t.StartsWith("<!") || !EnLigne.Contains(NomDe(t)) || t.Contains("class=\"langue\""));
        }

        private static string Bloc(string t)
        {
            if (t.StartsWith("<!--")) return "";
            if (t.StartsWith("<!") || t.StartsWith("<style")) return t;
            if (t.StartsWith("<script")) { int d = t.IndexOf('>') + 1; return t.Contains("ld+json") ? t : Balise(t.Substring(0, d)) + Script(t.Substring(d)); }
            return Balise(t);
        }

        /// <summary>Attributs lus par quelqu'un, et adresses.</summary>
        private static string Balise(string t)
        {
            if (t[1] == '/' || t.Contains("hreflang=")) return t;
            bool meta = t.StartsWith("<meta");
            if (meta && !Regex.IsMatch(t, "\"(?:description|og:title|og:description|og:image:alt|og:url)\"")) return t;
            return Regex.Replace(t, " (alt|title|aria-label|placeholder|data-mots|content|label|href|src|poster)=\"([^\"]*)\"", m =>
            {
                string n = m.Groups[1].Value, v = m.Groups[2].Value;
                if (n == "href" || n == "src" || n == "poster" || t.Contains("og:url")) v = Lien(v);
                else if (n == "content" && !meta) return m.Value;
                else v = Code(Texte(Clair(v))).Replace("\"", "&quot;");
                return " " + n + "=\"" + v + "\"";
            });
        }

        private static string Lien(string h)
        {
            if (h.StartsWith(_adresse))
            {
                string reste = h.Substring(_adresse.Length);
                return reste == "#onyx" || Regex.IsMatch(reste, "\\.[a-z0-9]+$") ? h : _adresse + "en/" + Chemins(reste);
            }
            if (h == "" || h[0] == '#' || Regex.IsMatch(h, "^[a-z]+:")) return h;
            string haut = _page == "" ? "" : "../";
            string cible = h.StartsWith("../") ? h.Substring(3) : h;
            // site.js et flux.xml existent dans les deux langues ; les images, le style et les données sont communs.
            if (Regex.IsMatch(cible, "^[\\w/-]+\\.[a-z0-9]+$") && cible != "site.js" && cible != "flux.xml") return "../" + haut + cible;
            return haut + Chemins(cible);
        }

        /// <summary>« slug/#ancre » → « slug-anglais/#ancre ».</summary>
        private static string Chemins(string c) { return Regex.Replace(c, "^([a-z0-9-]+)/", m => Slug(m.Groups[1].Value) + "/"); }

        // ---------------------------------------------------------------- texte

        private static string Clair(string s) { return Regex.Replace(WebUtility.HtmlDecode(s).Replace('\u00a0', ' ').Replace('\u202f', ' '), "\\s+", " "); }
        private static string Code(string s) { return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;"); }

        /// <summary>Texte et balises en ligne, sans bloc au milieu.</summary>
        private static string Suite(List<string> l)
        {
            if (l.Count == 0) return "";
            // Rien d'écrit entre les balises du premier niveau : chacune est un texte à part.
            var parts = new List<int[]>(); int prof = 0, debut = 0; bool texte = false;
            for (int i = 0; i < l.Count; i++)
            {
                bool balise = l[i][0] == '<', vide = balise && Seules.Contains(NomDe(l[i]));
                if (balise && !vide && l[i][1] != '/') { if (prof++ == 0) debut = i; }
                else if (balise && !vide) { if (--prof == 0) parts.Add(new[] { debut, i }); }
                else if (prof == 0 && !balise && Regex.IsMatch(l[i], "[\\p{L}\\d]")) texte = true;
            }
            if (!texte && parts.Count > 0)
            {
                var s = new StringBuilder(); int p = 0;
                foreach (int[] x in parts)
                {
                    for (; p < x[0]; p++) s.Append(l[p]);
                    s.Append(Balise(l[x[0]])).Append(Suite(l.GetRange(x[0] + 1, x[1] - x[0] - 1))).Append(l[x[1]]); p = x[1] + 1;
                }
                for (; p < l.Count; p++) s.Append(l[p]);
                return s.ToString();
            }

            var cle = new StringBuilder(); var balises = new Dictionary<string, string>(); var pile = new Stack<int>(); int n = 0;
            foreach (string t in l)
            {
                if (t[0] != '<') { cle.Append(Clair(t).Replace("<", "‹").Replace(">", "›")); continue; }
                string r;
                if (Seules.Contains(NomDe(t))) r = "<" + ++n + "/>";
                else if (t[1] == '/') r = "</" + pile.Pop() + ">";
                else { pile.Push(++n); r = "<" + n + ">"; }
                balises[r] = Balise(t); cle.Append(r);
            }
            string brut = cle.ToString(), nu = brut.Trim(), avant = Regex.Match(l[0], "^\\s*").Value, apres = Regex.Match(l[l.Count - 1], "\\s*$").Value;
            if (l[0][0] == '<') avant = ""; if (l[l.Count - 1][0] == '<') apres = "";
            if (nu == "") return string.Concat(l);
            string en = Texte(nu);
            var voulus = Regex.Matches(nu, "</?\\d+/?>").Select(m => m.Value).OrderBy(x => x, StringComparer.Ordinal);
            if (!voulus.SequenceEqual(Regex.Matches(en, "</?\\d+/?>").Select(m => m.Value).OrderBy(x => x, StringComparer.Ordinal))) { Manque(nu); en = nu; }
            string rendu = Regex.Replace(en, "</?\\d+/?>|[^<]+", m => m.Value[0] == '<' ? balises[m.Value] : Code(m.Value).Replace("‹", "&lt;").Replace("›", "&gt;"));
            return avant + rendu + apres;
        }

        private static void Manque(string cle) { if (!_manques.ContainsKey(cle)) _manques[cle] = _page; }

        internal static string Texte(string fr)
        {
            string nu = fr.Trim();
            if (nu == "") return fr;
            if (!Regex.IsMatch(nu, "\\p{L}") || Regex.IsMatch(nu, "^[\\d\\s.,+×x–-]+ ?(?:Hz|kHz|MHz|GHz|ms|FPS|Go|Mo|W|°C|px|s|%|€)?$")) return Nombre(fr);
            var dates = new List<string>();
            string cle = Date.Replace(nu, m => { dates.Add(m.Groups[1].Value + " " + CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(Array.IndexOf(Mois, m.Groups[2].Value) + 1) + " " + m.Groups[3].Value); return "{date}"; });
            if (cle == "{date}") return dates[0];
            string en;
            if (!_textes.TryGetValue(cle, out en) || en == "" || Regex.Matches(en, "\\{date\\}").Count != dates.Count) { Manque(cle); return fr; }
            int i = 0;
            en = Regex.Replace(en, "\\{date\\}", m => dates[i++]);
            return Regex.Match(fr, "^\\s*").Value + en + Regex.Match(fr, "\\s*$").Value;
        }

        private static string Nombre(string s)
        {
            s = Regex.Replace(s, "(\\d) (\\d{3})(?!\\d)", "$1,$2");
            s = Regex.Replace(s, "(\\d),(\\d{1,2})(?!\\d)", "$1.$2");
            s = Regex.Replace(s, "([\\d.,]+)\\s?€", "€$1");
            return Regex.Replace(s, "(\\d)\\s%", "$1%").Replace(" Go", " GB").Replace(" Mo", " MB");
        }

        internal static string Flux(string xml)
        {
            _page = "nouveautes";
            xml = Regex.Replace(xml, "<(title|description)>(.*?)</\\1>", m => "<" + m.Groups[1].Value + ">" + Code(Traduit(WebUtility.HtmlDecode(m.Groups[2].Value))) + "</" + m.Groups[1].Value + ">", RegexOptions.Singleline);
            xml = Regex.Replace(xml, "<link>(.*?)</link>", m => "<link>" + Lien(m.Groups[1].Value) + "</link>");
            return xml.Replace(_adresse + "flux.xml", _adresse + "en/flux.xml").Replace("<language>fr", "<language>en");
        }

        // ---------------------------------------------------------------- scripts et données

        /// <summary>Chaînes d'un script : les phrases et les adresses de pages. Les commentaires français partent.</summary>
        internal static string Script(string js)
        {
            js = js.Replace(".replace('.', ',')", "");
            js = Regex.Replace(js, "(?<=^|[\\s;{}])//[^\\n]*|/\\*.*?\\*/|'(?:[^'\\\\\\n]|\\\\.)*'|\"(?:[^\"\\\\\\n]|\\\\.)*\"", m =>
            {
                string v = m.Value;
                if (v[0] == '/') return "";
                string c = v.Substring(1, v.Length - 2);
                if (Regex.IsMatch(c, "^(?:\\.\\./)?[a-z0-9-]+/(?:#[\\w-]*)?$") && _slugs.ContainsKey(Regex.Match(c, "([a-z0-9-]+)/").Groups[1].Value)) return v[0] + Lien(c) + v[0];
                string clair = c.Replace("\\'", "'").Replace("\\u00a0", " ").Replace('\u00a0', ' ');
                if (!Phrase(clair)) return v;
                string en = Texte(clair);
                return v[0] + en.Replace("\\n", "\n").Replace("\n", "\\n").Replace(v[0].ToString(), "\\" + v[0]) + v[0];
            }, RegexOptions.Singleline);
            return Regex.Replace(js, "\\n[ \\t]*(?=\\n)", "");
        }

        /// <summary>Un texte pour l'écran, et non un sélecteur, une couleur ou un nom d'événement.</summary>
        private static bool Phrase(string c)
        {
            if (_textes.ContainsKey(c.Trim())) return true;
            if (!Regex.IsMatch(c, "\\p{L}{2}") || Regex.IsMatch(c, "^\\s*[#.\\[<]|var\\(|rgba?\\(|\\bdata-|\\baria-(?!label=)|translate|\\bpx\\b|use strict|:not|^\\w+\\[|querySel|^image/|^(?:bold |\\d+ )?\\d*px|solid|monospace")) return false;
            return Regex.IsMatch(c, "[àâçéèêëîïôûùœÀÉÊ’«»]") || Regex.IsMatch(c, "^\\s*[A-Z][a-z]+(?: |$)") && !Regex.IsMatch(c, "^(?:Enter|Escape|Arrow|Tab|Space)") || Regex.IsMatch(c, "\\p{L}[.,;:?!]? \\p{L}|\\p{L}{3} $|^ \\p{L}{2}");
        }

        private static string Donnees(string json, string html)
        {
            JsonNode n = JsonNode.Parse(json);
            Regarde(n, html);
            return n.ToJsonString(new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        }

        private static void Regarde(JsonNode n, string html)
        {
            var l = n as JsonArray;
            if (l != null) { for (int i = 0; i < l.Count; i++) { string v; if (l[i] is JsonValue && ((JsonValue)l[i]).TryGetValue(out v)) l[i] = Donnee("", v); else Regarde(l[i], html); } return; }
            var o = n as JsonObject;
            if (o == null) return;
            // Questions et réponses : reprises de la page déjà traduite, qui seule fait foi.
            MatchCollection q = Regex.Matches(html, "<details class=\"question\"[^>]*>\\s*<summary>(.+?)</summary>(.+?)</details>", RegexOptions.Singleline);
            var entites = o["mainEntity"] as JsonArray;
            if ((string)o["@type"] == "FAQPage" && entites != null && entites.Count == q.Count)
                for (int i = 0; i < q.Count; i++) { entites[i]["name"] = SitePages.Nu(q[i].Groups[1].Value); entites[i]["acceptedAnswer"]["text"] = SitePages.Nu(q[i].Groups[2].Value); }
            foreach (string k in o.Select(x => x.Key).ToArray())
            {
                string v;
                if (k == "mainEntity" && entites != null && entites.Count == q.Count) continue;
                if (o[k] is JsonValue && ((JsonValue)o[k]).TryGetValue(out v)) o[k] = Donnee(k, v); else Regarde(o[k], html);
            }
        }

        private static string Donnee(string cle, string v)
        {
            if (cle == "inLanguage") return "en";
            if (v.StartsWith("http")) return Lien(v);
            return Regex.IsMatch(cle, "^@|Currency|Category|^date|Version|^price$|^position$") ? v : Texte(Clair(v));
        }

        /// <summary>« -- site-textes fichier » : ce qui reste à traduire, une ligne par texte, avec la page où il apparaît.</summary>
        internal static int Liste(string fichier)
        {
            SitePages.Tout();
            File.WriteAllLines(fichier, _manques.Select(m => m.Key + "\t" + m.Value), new UTF8Encoding(false));
            Console.WriteLine(_manques.Count + " textes sans traduction, " + _manques.Keys.Sum(k => k.Length) + " caractères");
            return _manques.Count == 0 ? 0 : 1;
        }
    }
}
