using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BTOptimizer.Tests
{
    /// <summary>Une version publiée : son numéro, son titre, sa date et ses puces déjà en HTML.</summary>
    internal sealed class VersionSite
    {
        public Version Numero;
        public string Titre, Corps;
        public DateTime Date;
        public string Court { get { return Numero.Major + "." + Numero.Minor.ToString("00"); } }
        public string Ancre { get { return "v" + Court.Replace('.', '-'); } }
    }

    /// <summary>
    /// Pages de marketing/site, fabriquées à partir de marketing/pages et des sources de l'application : avis, prix et
    /// journal ne sont écrits qu'une fois. Lancement : dotnet run --project tests/ONYX.Tests.csproj -c Release -- site [adresse]
    /// Le banc refuse une page qui n'est plus à jour. L'accueil (index.html) reste écrit à la main.
    /// </summary>
    internal static class SitePages
    {
        private const string Dossier = "marketing/pages/";
        private const int VersionsMontrees = 12;
        private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");
        // Les accents restent lisibles dans les données ; « < » reste échappé, sinon « </script> » fermerait le bloc.
        private static readonly JsonSerializerOptions Lisible = new JsonSerializerOptions
        { Encoder = JavaScriptEncoder.Create(System.Text.Unicode.UnicodeRanges.All) };

        private sealed class Page
        {
            public string Slug, Titre, Description, H1, Court, Menu, Type, Corps, Groupe;
            public string[] Suite;
            public DateTime Maj;
        }

        internal static string Unix(string s) { return s.Replace("\r\n", "\n"); }
        internal static string Html(string s) { return WebUtility.HtmlEncode(s ?? "").Replace("&#39;", "'"); }
        private static string Lit(string nom) { return Unix(SiteTests.Lit(Dossier + nom)); }
        internal static string Adresse() { return Lit("adresse.txt").Trim(); }

        // ---------------------------------------------------------------- sources de l'application

        /// <summary>Nom affiché d'un réglage, sans la mention « — EXPÉRIMENTAL » ou « — SÉCURITÉ » qui le termine.</summary>
        internal static string Nom(string id)
        {
            Match m = Regex.Match(CatalogueTests.Source("Tweaks.cs"), "Id = \"" + Regex.Escape(id) + "\".{0,400}?Name = \"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.Singleline);
            if (!m.Success) throw new InvalidDataException("Réglage sans nom dans Tweaks.cs : " + id);
            return Regex.Replace(m.Groups[1].Value.Replace("\\\"", "\""), " — [A-ZÉ]+$", "");
        }

        internal static Version VersionPubliee()
        {
            Match m = Regex.Match(CatalogueTests.Source("Program.cs"), "AssemblyVersion\\(\"(\\d+)\\.(\\d+)");
            return new Version(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value));
        }

        /// <summary>Versions datées, de la plus récente à la plus ancienne. Sans date dans dates.txt, une version n'est pas publiée.</summary>
        internal static List<VersionSite> Versions()
        {
            var dates = new Dictionary<string, DateTime>();
            foreach (string l in Lit("dates.txt").Split('\n'))
            {
                string[] p = l.Trim().Split(' ');
                if (p.Length == 2) dates[p[0]] = DateTime.ParseExact(p[1], "yyyy-MM-dd", CultureInfo.InvariantCulture);
            }
            Version publiee = VersionPubliee();
            var r = new List<VersionSite>();
            foreach (string bloc in Regex.Split(Unix(SiteTests.Lit("CHANGELOG.md")), "^## v", RegexOptions.Multiline).Skip(1))
            {
                Match t = Regex.Match(bloc, "^(\\d+)\\.(\\d+) — (.+)");
                if (!t.Success) continue;
                var v = new VersionSite { Numero = new Version(int.Parse(t.Groups[1].Value), int.Parse(t.Groups[2].Value)), Titre = t.Groups[3].Value.Trim() };
                if (v.Numero > publiee || !dates.TryGetValue(v.Court, out v.Date)) continue;
                v.Corps = Puces(bloc.Substring(bloc.IndexOf('\n') + 1));
                r.Add(v);
                if (r.Count == VersionsMontrees) break;
            }
            return r;
        }

        /// <summary>Puces du journal en HTML : lignes repliées recollées, gras et code gardés.</summary>
        private static string Puces(string md)
        {
            var l = new List<string>();
            foreach (string ligne in md.Split('\n'))
            {
                string x = ligne.Trim();
                if (x == "") continue;
                if (x.StartsWith("- ")) l.Add(x.Substring(2));
                else if (l.Count > 0) l[l.Count - 1] += " " + x;
                else l.Add(x);
            }
            return "<ul>\n" + string.Concat(l.Select(x => "<li>" + Enrichi(x) + "</li>\n")) + "</ul>";
        }

        private static string Enrichi(string s)
        {
            s = Regex.Replace(Html(s), "\\*\\*(.+?)\\*\\*", "<strong>$1</strong>");
            return Regex.Replace(s, "`(.+?)`", "<code>$1</code>");
        }

        private static string Verdict(AvisReglage a) { return AvisReglages.Etiquette(a.Id, false).Replace("Avis : ", ""); }
        private static string Cle(VerdictAvis v)
        {
            return v == VerdictAvis.Utile ? "utile" : v == VerdictAvis.SelonLePc ? "selon" : v == VerdictAvis.PeutNuire ? "nuire" : "sans";
        }
        private static IEnumerable<AvisReglage> Ranges() { return AvisReglages.Tous.OrderBy(a => a.Verdict).ThenBy(a => Nom(a.Id), StringComparer.Create(Fr, false)); }

        private static string PourContre(AvisReglage a)
        {
            return "<dl><div><dt>Pour</dt><dd>" + Html(a.Pour) + "</dd></div><div><dt>Contre</dt><dd>" + Html(a.Contre) + "</dd></div></dl>\n"
                + "<p class=\"source\">Source : <a href=\"" + Html(a.Url) + "\" rel=\"noopener\">" + Html(a.Source) + "</a></p>";
        }

        /// <summary>Avis repris dans un guide : même texte que dans ONYX, donc jamais deux versions d'un fait.</summary>
        private static string Encart(string id)
        {
            AvisReglage a = AvisReglages.De(id);
            if (a == null) throw new InvalidDataException("Avis inconnu : " + id);
            return "<aside class=\"encart " + Cle(a.Verdict) + "\"><p class=\"verdict\">" + Verdict(a) + "</p><h3>" + Html(Nom(id)) + "</h3>\n" + PourContre(a) + "</aside>";
        }

        private static string Verificateur()
        {
            var s = new StringBuilder("<div class=\"liste\" id=\"liste\">\n");
            foreach (AvisReglage a in Ranges())
                s.Append("<div class=\"ligne ").Append(Cle(a.Verdict)).Append("\" id=\"").Append(a.Id).Append("\" data-verdict=\"").Append(Cle(a.Verdict)).Append("\">\n<details><summary><span class=\"nom\">")
                    .Append(Html(Nom(a.Id))).Append("</span><span class=\"verdict\">").Append(Verdict(a)).Append("</span></summary>\n").Append(PourContre(a))
                    .Append("\n</details>\n<label class=\"coche\"><input type=\"checkbox\" value=\"").Append(a.Id).Append("\"><span>Activé chez moi</span></label>\n</div>\n");
            return s.Append("</div>").ToString();
        }

        private static string Compte(VerdictAvis v) { return AvisReglages.Tous.Count(a => a.Verdict == v).ToString(); }

        private static string Journal()
        {
            // Trois versions dépliées : au-delà, la page devenait interminable sur un téléphone.
            return string.Join("\n", Versions().Select((v, i) => "<article class=\"version\" id=\"" + v.Ancre + "\"><p class=\"date\"><time datetime=\"" + Iso(v.Date) + "\">" + Jour(v.Date)
                + "</time></p><div><h2>" + v.Court + " : " + Html(v.Titre) + "</h2>\n" + (i < 3 ? v.Corps : "<details><summary>Voir ce qui change</summary>\n" + v.Corps + "\n</details>") + "</div></article>"));
        }

        // ---------------------------------------------------------------- fonctions, jeux et vente

        /// <summary>Outils montrés au public : les réglages d'ONYX lui-même n'en sont pas.</summary>
        private static IEnumerable<RangementOutils.Categorie> Rangees() { return RangementOutils.Categories.Where(c => c.Nom != "ONYX"); }

        // Ce que chaque outil réserve à la Pro. SiteTests relit les fenêtres : une barrière ajoutée sans ligne ici fait échouer le banc.
        private static readonly Dictionary<string, string> PartPro = new Dictionary<string, string>
        {
            { "optimiseur", "les préréglages eSport et Benchmark" }, { "simple", "le préréglage eSport" }, { "auto", "le niveau Équilibré" },
            { "gpu", "appliquer un overclocking" }, { "overclock", "appliquer un overclocking" }, { "mes-jeux", "le boost complet" },
            { "priorite", "ajouter un profil" }, { "mode-jeu", "le déclenchement automatique" },
            { "inventaire-services", "le mode jeu automatique" }, { "composants", "la remise en place des réglages annulés" },
        };

        private static string Outils()
        {
            var s = new StringBuilder("<div id=\"catalogue\">\n");
            foreach (RangementOutils.Categorie c in Rangees())
            {
                string cle = Ancre(c.Nom);
                s.Append("<section class=\"famille\" data-famille=\"").Append(cle).Append("\"><div><h2 id=\"").Append(cle).Append("\">").Append(Html(c.Nom)).Append("</h2><p class=\"doux\">").Append(Html(c.Aide)).Append("</p></div>\n<ul class=\"outils\">\n");
                foreach (RangementOutils.Outil o in c.Outils)
                {
                    string part;
                    s.Append("<li id=\"outil-").Append(o.Id).Append("\" data-mots=\"").Append(Html(o.Mots)).Append("\"><h3>").Append(Html(o.Nom)).Append("</h3><p>").Append(Html(o.Aide)).Append("</p>");
                    if (PartPro.TryGetValue(o.Id, out part)) s.Append("<p class=\"pro\">Avec la Pro : ").Append(Html(part)).Append("</p>");
                    s.Append("</li>\n");
                }
                s.Append("</ul></section>\n");
            }
            return s.Append("</div>").ToString();
        }

        /// <summary>Le nom et l'aide d'un outil, tels que l'application les affiche, et sa part Pro s'il en a une.</summary>
        private static string DansOnyx(string id)
        {
            RangementOutils.Outil o = RangementOutils.Categories.SelectMany(c => c.Outils).FirstOrDefault(x => x.Id == id);
            if (o == null) throw new InvalidDataException("Outil inconnu : " + id);
            string part;
            return "<p class=\"dans-onyx\" data-outil=\"" + id + "\"><b>" + Html(o.Nom) + "</b><span>" + Html(o.Aide) + "</span>" + (PartPro.TryGetValue(id, out part) ? "<em>Avec la Pro : " + Html(part) + "</em>" : "") + "</p>";
        }

        private static string Filtres()
        {
            return string.Concat(Rangees().Select(c => "<button type=\"button\" class=\"puce\" data-trie=\"" + Ancre(c.Nom) + "\" aria-pressed=\"false\">" + Html(c.Nom) + "</button>\n"));
        }

        /// <summary>Valeurs qu'ONYX écrit dans un jeu, mode par mode, avec les mots de l'application.</summary>
        private static string Modes(string jeu)
        {
            Type t = jeu == "fortnite" ? typeof(ReglagesFortnite) : jeu == "black-ops-6" ? typeof(ReglagesCod) : jeu == "cyberpunk-2077" ? typeof(ReglagesCyberpunk) : null;
            if (t == null) throw new InvalidDataException("Jeu sans préréglage : " + jeu);
            var cibles = (string[][])t.GetField("Cibles", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            Type mode = t.GetNestedType("Mode"), changement = t.GetNestedType("Changement");
            string[] modes = Enum.GetValues(mode).Cast<object>().Select(m => (string)t.GetMethod("NomMode").Invoke(null, new[] { m })).ToArray();
            var s = new StringBuilder("<div class=\"rang\" data-modes hidden>\n");
            for (int i = 0; i < modes.Length; i++) s.Append("<button type=\"button\" class=\"puce\" data-mode=\"").Append(i).Append("\" aria-pressed=\"false\">").Append(modes[i]).Append("</button>\n");
            s.Append("</div>\n<details class=\"valeurs\"><summary>Voir les ").Append(cibles.Length).Append(" valeurs écrites</summary>\n<div class=\"defile\"><table class=\"tableau modes\" id=\"modes-").Append(jeu)
                .Append("\"><thead><tr><th scope=\"col\">Option du jeu</th>").Append(string.Concat(modes.Select(m => "<th scope=\"col\">" + m + "</th>"))).Append("</tr></thead><tbody>\n");
            foreach (string[] c in cibles)
            {
                string cle = c[c.Length - 5];
                s.Append("<tr><th scope=\"row\">").Append(Html((string)t.GetMethod("Libelle").Invoke(null, new object[] { cle }))).Append("</th>");
                foreach (string v in c.Skip(c.Length - 4)) s.Append("<td>").Append(Html(v == null ? "Inchangé" : Valeur(t, changement, cle, v))).Append("</td>");
                s.Append("</tr>\n");
            }
            return s.Append("</tbody></table></div></details>").ToString();
        }

        /// <summary>« Ombres : Bas → Bas » : la traduction d'une valeur est celle que l'application affiche.</summary>
        private static string Valeur(Type t, Type changement, string cle, string v)
        {
            object c = Activator.CreateInstance(changement);
            foreach (string champ in new[] { "Avant", "Apres" }) changement.GetField(champ).SetValue(c, v);
            changement.GetField("Cle").SetValue(c, cle);
            string mot = ((string)t.GetMethod("Ligne").Invoke(null, new[] { c })).Split(" → ")[1];
            return char.ToUpper(mot[0], Fr) + mot.Substring(1);
        }

        /// <summary>État de la vente, lu où l'application le lit : la page Tarifs ne peut pas dire autre chose.</summary>
        private static string Vente()
        {
            using (JsonDocument cfg = JsonDocument.Parse(SiteTests.Lit("config/monetisation.json")))
            {
                JsonElement pro = cfg.RootElement.GetProperty("pro");
                bool ouverte = !string.IsNullOrEmpty(pro.GetProperty("yearlyUrl").GetString()) || !string.IsNullOrEmpty(pro.GetProperty("lifetimeUrl").GetString());
                return ouverte ? "" : "<p class=\"etat\"><b>La vente n'est pas encore ouverte.</b> D'ici là, toutes les fonctions sont accessibles à tous.</p>";
            }
        }

        private static string Iso(DateTime d) { return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }
        private static string Jour(DateTime d) { return d.ToString(d.Day == 1 ? "'1er' MMMM yyyy" : "d MMMM yyyy", Fr); }

        // ---------------------------------------------------------------- pages

        private static List<Page> Pages()
        {
            var r = new List<Page>();
            string groupe = "";
            var billets = new List<Page>();
            foreach (string slug in Lit("ordre.txt").Split('\n').Select(x => x.Trim()).Where(x => x != ""))
            {
                // « # Jeux » : les pages qui suivent vont sous ce titre, dans le menu et en pied de page.
                if (slug[0] == '#') { groupe = slug.Substring(1).Trim(); continue; }
                string t = Lit(slug + ".html");
                int fin = t.IndexOf("\n---\n", StringComparison.Ordinal);
                var c = new Dictionary<string, string>();
                foreach (string l in t.Substring(0, fin).Split('\n')) { int d = l.IndexOf(':'); c[l.Substring(0, d).Trim()] = l.Substring(d + 1).Trim(); }
                var page = new Page
                {
                    Slug = slug, Groupe = groupe, Titre = c["titre"], Description = Remplit(c["description"]), H1 = c["h1"], Court = c["court"], Menu = c["menu"], Type = c["type"],
                    Suite = c["suite"].Split(',').Select(x => x.Trim()).ToArray(),
                    Maj = DateTime.ParseExact(c["maj"], "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    Corps = Remplit(t.Substring(fin + 5).Trim().Replace("{{billets}}", "[[billets]]"))
                };
                r.Add(page);
                if (groupe == "Blog" && slug != "blog") billets.Add(page);
            }
            // Le blog se remplit tout seul : les articles les plus récents d'abord, sinon l'ordre du menu.
            foreach (Page p in r) p.Corps = p.Corps.Replace("[[billets]]", string.Concat(billets.OrderByDescending(b => b.Maj).Select(b =>
                "<article class=\"billet\"><p class=\"date\"><time datetime=\"" + Iso(b.Maj) + "\">" + Jour(b.Maj) + "</time></p><h2><a href=\"../" + b.Slug + "/\">" + b.H1 + "</a></h2><p>" + b.Description + "</p></article>\n")));
            return r;
        }

        private static string Remplit(string s)
        {
            s = Regex.Replace(s, "\\{\\{avis:(\\w+)\\}\\}", m => Encart(m.Groups[1].Value));
            s = s.Replace("{{prix-an}}", OffrePro.PrixAn.Replace(" ", "&nbsp;")).Replace("{{prix-vie}}", OffrePro.PrixVie.Replace(" ", "&nbsp;"))
                .Replace("{{nb}}", AvisReglages.Tous.Length.ToString()).Replace("{{nb-utile}}", Compte(VerdictAvis.Utile)).Replace("{{nb-selon}}", Compte(VerdictAvis.SelonLePc))
                .Replace("{{nb-sans}}", Compte(VerdictAvis.SansEffetMontre)).Replace("{{nb-nuire}}", Compte(VerdictAvis.PeutNuire));
            if (s.Contains("{{version")) { VersionSite v = Versions()[0]; s = s.Replace("{{version}}", v.Court).Replace("{{version-iso}}", Iso(v.Date)).Replace("{{version-date}}", Jour(v.Date)).Replace("{{version-titre}}", Html(v.Titre)); }
            s = Regex.Replace(s, "\\{\\{outil:([\\w-]+)\\}\\}", m => DansOnyx(m.Groups[1].Value));
            if (s.Contains("{{scene}}")) s = s.Replace("{{scene}}", Lit("scene.svg").Trim());
            s = Regex.Replace(s, "\\{\\{modes:([\\w-]+)\\}\\}", m => Modes(m.Groups[1].Value));
            s = s.Replace("{{nb-outils}}", Rangees().Sum(c => c.Outils.Length).ToString()).Replace("{{outils}}", Outils()).Replace("{{filtres}}", Filtres()).Replace("{{vente}}", Vente());
            if (s.Contains("{{verificateur}}")) s = s.Replace("{{verificateur}}", Verificateur());
            if (s.Contains("{{versions}}")) s = s.Replace("{{versions}}", Journal());
            Match reste = Regex.Match(s, "\\{\\{[^}]*\\}\\}");
            if (reste.Success) throw new InvalidDataException("Repère inconnu : " + reste.Value);
            return s;
        }

        private static string Graphe(Page p, string a)
        {
            string url = a + p.Slug + "/";
            var marque = new Dictionary<string, object> { { "@type", "Organization" }, { "@id", a + "#onyx" }, { "name", "ONYX" }, { "url", a }, { "logo", a + "icone.png" } };
            var page = new Dictionary<string, object>
            {
                { "@type", p.Type }, { "@id", url + "#page" }, { "url", url }, { p.Type == "Article" ? "headline" : "name", p.H1 }, { "description", p.Description },
                { "inLanguage", "fr" }, { "dateModified", Iso(p.Maj) }, { "image", a + "partage.png" }, { "publisher", new Dictionary<string, object> { { "@id", a + "#onyx" } } }
            };
            if (p.Type == "Article") { page["author"] = page["publisher"]; page["datePublished"] = Iso(p.Maj); page["mainEntityOfPage"] = url; }
            var fil = new Dictionary<string, object>
            {
                { "@type", "BreadcrumbList" },
                { "itemListElement", new object[] {
                    new Dictionary<string, object> { { "@type", "ListItem" }, { "position", 1 }, { "name", "ONYX" }, { "item", a } },
                    new Dictionary<string, object> { { "@type", "ListItem" }, { "position", 2 }, { "name", p.Menu }, { "item", url } } } }
            };
            var graphe = new List<object> { marque, page, fil };
            object[] questions = Regex.Matches(p.Corps, "<details class=\"question\"[^>]*><summary>(.+?)</summary>(.+?)</details>", RegexOptions.Singleline)
                .Select(m => (object)new Dictionary<string, object> { { "@type", "Question" }, { "name", Nu(m.Groups[1].Value) },
                    { "acceptedAnswer", new Dictionary<string, object> { { "@type", "Answer" }, { "text", Nu(m.Groups[2].Value) } } } }).ToArray();
            if (questions.Length > 0) graphe.Add(new Dictionary<string, object> { { "@type", "FAQPage" }, { "@id", url + "#questions" }, { "inLanguage", "fr" }, { "mainEntity", questions } });
            return JsonSerializer.Serialize(new Dictionary<string, object> { { "@context", "https://schema.org" }, { "@graph", graphe } }, Lisible);
        }

        internal static string Nu(string html) { return Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]+>", " ")), "[ \\n\\t]+", " ").Replace(" .", ".").Replace(" ,", ",").Trim(); }

        /// <summary>Titres de partie : une ancre chacun, et le sommaire qui va avec.</summary>
        private static string Sommaire(ref string corps)
        {
            var liens = new StringBuilder();
            corps = Regex.Replace(corps, "<h2(?: id=\"([^\"]+)\")?>(.+?)</h2>", m =>
            {
                string id = m.Groups[1].Value != "" ? m.Groups[1].Value : Ancre(m.Groups[2].Value);
                liens.Append("<li><a href=\"#").Append(id).Append("\">").Append(m.Groups[2].Value).Append("</a></li>\n");
                return "<h2 id=\"" + id + "\">" + m.Groups[2].Value + "</h2>";
            });
            return liens.ToString();
        }

        private static string Ancre(string titre)
        {
            var s = new StringBuilder();
            foreach (char c in WebUtility.HtmlDecode(Regex.Replace(titre, "<[^>]+>", "")).ToLowerInvariant().Normalize(NormalizationForm.FormD))
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) s.Append(c < 128 && char.IsLetterOrDigit(c) ? c : '-');
            return Regex.Replace(s.ToString(), "-+", "-").Trim('-');
        }

        private static string Assemble(Page p, List<Page> toutes, string a)
        {
            string corps = p.Corps, url = a + p.Slug + "/", sommaire = p.Type == "Article" ? Sommaire(ref corps) : "";
            string suite = string.Concat(p.Suite.Select(x =>
            {
                Page q = toutes.Find(y => y.Slug == x);
                if (q == null) throw new InvalidDataException("Page suivante inconnue : " + x);
                return "<li><a href=\"../" + q.Slug + "/\"><b>" + q.Menu + "</b><span>" + q.Description + "</span></a></li>\n";
            }));
            Func<Page, string> lien = q => "<li><a href=\"../" + q.Slug + "/\"" + (q == p ? " aria-current=\"page\"" : "") + ">" + q.Menu + "</a></li>\n";
            string pied = string.Concat(toutes.GroupBy(q => q.Groupe).Select(g => "<div class=\"groupe\"><p>" + g.Key + "</p><ul>\n" + string.Concat(g.Select(lien)) + "</ul></div>\n"));
            string menu = string.Concat(toutes.GroupBy(q => q.Groupe).Select(g => "<li class=\"part\">" + g.Key + "</li>\n" + string.Concat(g.Select(lien))));
            return Lit("gabarit.html")
                .Replace("[[titre]]", p.Titre).Replace("[[description]]", p.Description).Replace("[[url]]", url).Replace("[[site]]", a)
                .Replace("[[anglais]]", a + "en/" + SiteAnglais.Slug(p.Slug) + "/").Replace("[[autre]]", "../en/" + SiteAnglais.Slug(p.Slug) + "/")
                .Replace("[[og]]", p.Type == "Article" ? "article" : "website").Replace("[[donnees]]", Graphe(p, a)).Replace("[[slug]]", p.Slug).Replace("[[version]]", Versions()[0].Court)
                .Replace("[[menu]]", p.Menu).Replace("[[h1]]", p.H1).Replace("[[court]]", Remplit(p.Court)).Replace("[[iso]]", Iso(p.Maj)).Replace("[[maj]]", Jour(p.Maj))
                .Replace("[[sommaire]]", sommaire == "" ? "" : "<nav class=\"sommaire\" aria-label=\"Sommaire\"><p>Dans cette page</p><ol>\n" + sommaire + "</ol></nav>")
                .Replace("[[forme]]", sommaire == "" ? "pleine" : "texte").Replace("[[suite]]", suite).Replace("[[pied]]", pied).Replace("[[liste]]", menu).Replace("[[corps]]", corps);
        }

        // ---------------------------------------------------------------- fichiers

        /// <summary>Tous les fichiers fabriqués : chemin dans marketing/site, contenu en fins de ligne Unix.</summary>
        private static SortedDictionary<string, string> _tout;
        internal static SortedDictionary<string, string> Tout()
        {
            if (_tout != null) return _tout;
            string a = Adresse();
            SiteAnglais.Charge(a);
            List<Page> pages = Pages();
            var r = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (Page p in pages) r[p.Slug + "/index.html"] = Assemble(p, pages, a);

            // Même style que l'accueil, sans le recopier : on reprend le sien, puis on ajoute celui des pages.
            string accueil = Unix(SiteTests.Lit("marketing/site/index.html"));
            r["site.css"] = Regex.Match(accueil, "<style>\n(.*?)</style>", RegexOptions.Singleline).Groups[1].Value + Lit("pages.css");
            r["site.js"] = Lit("site.js");
            r["en/index.html"] = SiteAnglais.Page(accueil, "");
            foreach (Page p in pages) r["en/" + SiteAnglais.Slug(p.Slug) + "/index.html"] = SiteAnglais.Page(r[p.Slug + "/index.html"], p.Slug);
            r["en/site.js"] = SiteAnglais.Script(r["site.js"]);
            r["404.html"] = Lit("404.html");
            r["_headers"] = Lit("_headers");
            r["robots.txt"] = "# Moteurs de recherche et assistants IA : tout est ouvert.\nUser-agent: *\nAllow: /\n\nSitemap: " + a + "sitemap.xml\n";

            DateTime maj = pages.Max(p => p.Maj);
            var plan = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">\n");
            plan.Append("<url><loc>").Append(a).Append("</loc><lastmod>").Append(Iso(maj)).Append("</lastmod></url>\n");
            plan.Append("<url><loc>").Append(a).Append("en/</loc><lastmod>").Append(Iso(maj)).Append("</lastmod></url>\n");
            foreach (Page p in pages) plan.Append("<url><loc>").Append(a).Append("en/").Append(SiteAnglais.Slug(p.Slug)).Append("/</loc><lastmod>").Append(Iso(p.Maj)).Append("</lastmod></url>\n");
            foreach (Page p in pages) plan.Append("<url><loc>").Append(a).Append(p.Slug).Append("/</loc><lastmod>").Append(Iso(p.Maj)).Append("</lastmod></url>\n");
            r["sitemap.xml"] = plan.Append("</urlset>\n").ToString();

            var flux = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<rss version=\"2.0\" xmlns:atom=\"http://www.w3.org/2005/Atom\"><channel>\n<title>ONYX : nouveautés</title>\n<link>");
            flux.Append(a).Append("nouveautes/</link>\n<atom:link href=\"").Append(a).Append("flux.xml\" rel=\"self\" type=\"application/rss+xml\"/>\n<description>Chaque nouvelle version d'ONYX, et ce qu'elle change pour toi.</description>\n<language>fr</language>\n");
            foreach (VersionSite v in Versions())
                flux.Append("<item><title>").Append(Html("ONYX " + v.Court + " : " + v.Titre)).Append("</title><link>").Append(a).Append("nouveautes/#").Append(v.Ancre)
                    .Append("</link><guid isPermaLink=\"false\">onyx-").Append(v.Court).Append("</guid><pubDate>").Append(v.Date.ToString("ddd, dd MMM yyyy", CultureInfo.InvariantCulture))
                    .Append(" 12:00:00 GMT</pubDate><description>").Append(Html(v.Corps)).Append("</description></item>\n");
            r["flux.xml"] = flux.Append("</channel></rss>\n").ToString();
            r["en/flux.xml"] = SiteAnglais.Flux(r["flux.xml"]);

            r["avis-reglages.json"] = JsonSerializer.Serialize(new
            {
                titre = "Réglages Windows pour le jeu : avis et sources",
                page = a + "reglages-windows-gaming/",
                miseAJour = Iso(pages.Find(p => p.Slug == "reglages-windows-gaming").Maj),
                reglages = Ranges().Select(x => new { id = x.Id, nom = Nom(x.Id), avis = Verdict(x), pour = x.Pour, contre = x.Contre, source = x.Source, adresse = x.Url }).ToArray()
            }, new JsonSerializerOptions(Lisible) { WriteIndented = true }).Replace("\r\n", "\n") + "\n";

            // llms.txt : les faits sont écrits à la main, la liste des pages est tenue ici.
            string llms = Unix(SiteTests.Lit("marketing/site/llms.txt"));
            int d = llms.IndexOf("\n## Pages\n", StringComparison.Ordinal);
            r["llms.txt"] = (d < 0 ? llms : llms.Substring(0, d + 1)).TrimEnd('\n') + "\n\n## Pages\n- [Accueil](" + a + "): présentation, tarifs, téléchargement\n"
                + string.Concat(pages.Select(p => "- [" + p.H1 + "](" + a + p.Slug + "/): " + p.Description + "\n"))
                + "- [Avis en données (JSON)](" + a + "avis-reglages.json): chaque réglage, son avis, le pour, le contre et la source\n"
                + "\n## English pages\n- [Home](" + a + "en/): " + SiteAnglais.Texte(Nu(Regex.Match(accueil, "<meta name=\"description\" content=\"([^\"]+)\"").Groups[1].Value)) + "\n"
                + string.Concat(pages.Select(p => "- [" + SiteAnglais.Texte(Nu(p.H1)) + "](" + a + "en/" + SiteAnglais.Slug(p.Slug) + "/): " + SiteAnglais.Texte(p.Description) + "\n"));
            return _tout = r;
        }

        /// <summary>Écrit les pages. Une adresse donnée remplace l'ancienne partout, accueil compris.</summary>
        internal static int Ecrit(string adresse)
        {
            _tout = null;
            if (adresse != null)
            {
                if (!Regex.IsMatch(adresse, "^https://[a-z0-9.-]+/$")) { Console.WriteLine("Adresse attendue : https://exemple.fr/"); return 1; }
                string avant = Adresse();
                foreach (string f in new[] { "marketing/site/index.html", "marketing/landing.html", Dossier + "adresse.txt" })
                    File.WriteAllText(SiteTests.Chemin(f), SiteTests.Lit(f).Replace(avant, adresse), new UTF8Encoding(false));
            }
            // L'accueil est écrit à la main, sauf la version qu'il annonce.
            foreach (string f in new[] { "marketing/site/index.html", "marketing/landing.html" })
                File.WriteAllText(SiteTests.Chemin(f), Regex.Replace(SiteTests.Lit(f), "data-version=\"[^\"]*\"", "data-version=\"" + Versions()[0].Court + "\""), new UTF8Encoding(false));
            string racine = SiteTests.Chemin("marketing/site/");
            foreach (KeyValuePair<string, string> f in Tout())
            {
                string chemin = Path.Combine(racine, f.Key);
                Directory.CreateDirectory(Path.GetDirectoryName(chemin));
                File.WriteAllText(chemin, f.Value, new UTF8Encoding(false));
                Console.WriteLine("  " + f.Key + "  " + f.Value.Length / 1024 + " Ko");
            }
            return 0;
        }
    }
}
