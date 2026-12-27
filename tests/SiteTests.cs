using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace BTOptimizer.Tests
{
    /// <summary>Site public : il ne doit jamais annoncer un prix, une fonction ou un lien que l'application contredit.</summary>
    internal static class SiteTests
    {
        internal static void Tout()
        {
            Banc.Titre("Site : tarifs et liens identiques à l'application");
            string page = Lit("marketing/site/index.html"), copie = Lit("marketing/landing.html"), llms = Lit("marketing/site/llms.txt");
            Banc.Verifie("les deux copies de la page sont identiques", true, page.Length > 0 && page == copie);

            Banc.Verifie("prix d'un an", true, page.Contains(OffrePro.PrixAn.Replace(" ", "&nbsp;")) && llms.Contains(OffrePro.PrixAn));
            Banc.Verifie("prix à vie", true, page.Contains(OffrePro.PrixVie.Replace(" ", "&nbsp;")) && llms.Contains(OffrePro.PrixVie));
            string prix = string.Join(",", Regex.Matches(page, "\"price\":\"(\\d+)\"").Select(m => m.Groups[1].Value));
            Banc.Verifie("prix des données structurées", true, prix == "0," + Chiffres(OffrePro.PrixAn) + "," + Chiffres(OffrePro.PrixVie));

            foreach (FonctionPro f in Enum.GetValues(typeof(FonctionPro)))
                Banc.Verifie("fonction Pro annoncée : " + f, true, page.Contains(OffrePro.Nom(f)) && llms.Contains(OffrePro.Nom(f)));

            using (JsonDocument cfg = JsonDocument.Parse(Lit("config/monetisation.json")))
            {
                JsonElement pro = cfg.RootElement.GetProperty("pro");
                Banc.Verifie("lien d'achat d'un an : celui de l'application", true, Achat(page, "an") == (pro.GetProperty("yearlyUrl").GetString() ?? ""));
                Banc.Verifie("lien d'achat à vie : celui de l'application", true, Achat(page, "vie") == (pro.GetProperty("lifetimeUrl").GetString() ?? ""));
            }

            foreach (string mort in new[] { "gumroad", "176 ", "plus d'édition Pro", "compatible anticheat", "color-scheme: light" })
                Banc.Verifie("périmé, absent : " + mort, false, (page + llms).IndexOf(mort, StringComparison.OrdinalIgnoreCase) >= 0);
            Banc.Verifie("téléchargement : dépôt public des versions", true, page.Contains("https://github.com/destingood/onyx-releases/releases/latest"));
            int reglages = Regex.Matches(CatalogueTests.Source(), "\\bId = \"").Count;
            Banc.Verifie("« 230+ réglages » reste vrai", true, page.Contains("230+") && reglages >= 230);
            foreach (Match m in Regex.Matches(page, "(?:src|href)=\"([\\w-]+\\.(?:png|webp|svg|txt))\""))
                Banc.Verifie("fichier présent : " + m.Groups[1].Value, true, File.Exists(Chemin("marketing/site/" + m.Groups[1].Value)) && File.Exists(Chemin("marketing/" + m.Groups[1].Value)));
            Pages(page, llms);
            Produit(page);
            Joueurs(page);
            Videos(page);
            Redaction(SitePages.Tout());
            Langues(SitePages.Tout(), page);
            Fonctions(page);
        }

        /// <summary>Une page par grande fonction : démonstration signalée comme telle, limites dites, part Pro annoncée.</summary>
        private static void Fonctions(string accueil)
        {
            Banc.Titre("Site : pages de fonctions, visée, viseur et nouveaux jeux");
            SortedDictionary<string, string> sortie = SitePages.Tout();
            string ordre = Lit("marketing/pages/ordre.txt").Replace("\r\n", "\n");
            string[] pages = Regex.Match(ordre, "# Fonctions\n((?:[^#\n]+\n)+)").Groups[1].Value.Split('\n').Where(x => x != "").ToArray();
            Banc.Verifie("au moins douze pages de fonctions", true, pages.Length >= 12);
            var outils = new HashSet<string>(RangementOutils.Categories.SelectMany(c => c.Outils).Select(o => o.Id));
            foreach (string nom in pages)
            {
                string p = Fichier(sortie, nom + "/index.html");
                string demo = Regex.Match(p, "<figure class=\"demo\" data-demo data-pas=\"3\">.*?</figure>", RegexOptions.Singleline).Value;
                Banc.Verifie(nom + " : démonstration signalée, avec des données d'exemple", true, demo.Contains("données d'exemple") && demo.Contains("class=\"fen\" aria-hidden=\"true\""));
                Banc.Egal(nom + " : trois étapes", "3", Regex.Matches(Regex.Match(demo, "<ol class=\"demo-pas\">.*?</ol>", RegexOptions.Singleline).Value, "<li>").Count.ToString());
                Banc.Verifie(nom + " : limites dites", true, p.Contains("<h2 id=\"limites\">"));
                int q = Regex.Matches(p, "<details class=\"question\">").Count;
                Banc.Verifie(nom + " : au moins quatre questions", true, q >= 4);
                Banc.Egal(nom + " : questions lisibles par les moteurs", q.ToString(), Regex.Matches(p, "\"@type\":\"Question\"").Count.ToString());
                string[] cites = Regex.Matches(p, "data-outil=\"([\\w-]+)\"").Select(m => m.Groups[1].Value).ToArray();
                Banc.Verifie(nom + " : rattachée à un outil réel", true, nom == "copilote" || (cites.Length > 0 && cites.All(outils.Contains)));
            }
            foreach (string pro in new[] { "mode-jeu", "overclocking-carte-graphique" })
                Banc.Verifie(pro + " : part Pro annoncée", true, Fichier(sortie, pro + "/index.html").Contains("Avec la Pro : "));

            // Le créateur de viseur propose ce que l'application sait vraiment afficher.
            string viseur = Fichier(sortie, "viseur-a-l-ecran/index.html"), src = CatalogueTests.Source("CrosshairForm.cs");
            foreach (string[] b in new[] { new[] { "size", "taille" }, new[] { "thick", "epaisseur" }, new[] { "gap", "ecart" }, new[] { "dot", "point" }, new[] { "opacity", "opacite" } })
            {
                Match m = Regex.Match(src, "_" + b[0] + "\\s*= MakeSlider\\((\\d+), (\\d+)");
                Banc.Verifie("viseur : bornes de « " + b[1] + " »", true, m.Success && viseur.Contains("id=\"v-" + b[1] + "\" min=\"" + m.Groups[1].Value + "\" max=\"" + m.Groups[2].Value + "\""));
            }
            foreach (Match m in Regex.Matches(Regex.Match(src, "_shape\\.Items\\.AddRange\\(new object\\[\\] \\{(.+?)\\}").Groups[1].Value, "\"([^\"]+)\""))
                Banc.Verifie("viseur : forme « " + m.Groups[1].Value + " »", true, viseur.Contains(">" + m.Groups[1].Value + "</button>"));
            string filtre = Fichier(sortie, "filtre-couleur-jeu/index.html");
            foreach (Match m in Regex.Matches(Regex.Match(CatalogueTests.Source("ColorFilter.cs"), "PresetNames\\s*=\\s*(?:new string\\[\\]\\s*)?\\{(.+?)\\}", RegexOptions.Singleline).Groups[1].Value, "\"([^\"]+)\""))
                Banc.Verifie("filtre : préréglage « " + m.Groups[1].Value + " »", true, filtre.Contains(">" + m.Groups[1].Value.Replace("&", "&amp;") + "</button>"));

            string visee = Fichier(sortie, "entrainement-visee/index.html");
            Banc.Verifie("visée : masquée sans JavaScript, avec une explication", true, Regex.IsMatch(visee, "id=\"visee\"[^>]* hidden") && visee.Contains("<noscript>"));
            Banc.Verifie("visée : jouable au clavier et arrêtable", true, visee.Contains("id=\"visee-lance\"") && visee.Contains("id=\"visee-arret\""));
            Banc.Verifie("visée : dit que rien n'est envoyé", true, visee.Contains("ne quitte pas ton navigateur"));

            foreach (string[] j in new[] { new[] { "warzone", "https://support.activision.com/" }, new[] { "apex-legends", "https://help.ea.com/" }, new[] { "rocket-league", "https://www.epicgames.com/help/" } })
            {
                string p = Fichier(sortie, "optimiser-" + j[0] + "/index.html");
                Banc.Verifie(j[0] + " : source de l'éditeur", true, p.Contains("href=\"" + j[1]));
                Banc.Verifie(j[0] + " : ce qu'ONYX ne fait pas", true, p.Contains("<h2 id=\"limites\">Ce qu'ONYX ne fait pas</h2>"));
                Banc.Verifie(j[0] + " : dans la page des jeux", true, Fichier(sortie, "jeux/index.html").Contains("../optimiser-" + j[0] + "/"));
            }
            Banc.Verifie("Reflex n'est pas promis pour Rocket League", true, Regex.IsMatch(Fichier(sortie, "optimiser-rocket-league/index.html"), "Reflex[^.]*(?:ne figure pas|absent)"));

            string aide = Fichier(sortie, "aide/index.html");
            Banc.Verifie("aide : recherche masquée sans JavaScript", true, Regex.IsMatch(aide, "id=\"cherche-aide\"[^>]* hidden"));
            Banc.Verifie("aide : au moins quinze questions", true, Regex.Matches(aide, "<details class=\"question\"").Count >= 15);
            Banc.Verifie("accueil : parcours du bilan au suivi", true, accueil.Contains("id=\"parcours\"") && Regex.Matches(accueil, "class=\"etape-parcours\"").Count == 4);
        }

        /// <summary>Ce que le site dit du logiciel vient du code : outils, préréglages de jeux, partage gratuit et Pro.</summary>
        private static void Produit(string accueil)
        {
            Banc.Titre("Site : fonctions, jeux et tarifs identiques au code");
            SortedDictionary<string, string> sortie = SitePages.Tout();
            string fonctions = Fichier(sortie, "fonctionnalites/index.html"), jeux = Fichier(sortie, "jeux/index.html"), tarifs = Fichier(sortie, "tarifs/index.html");

            RangementOutils.Categorie[] cats = RangementOutils.Categories.Where(c => c.Nom != "ONYX").ToArray();
            string nb = cats.Sum(c => c.Outils.Length).ToString();
            Banc.Egal("accueil : nombre d'outils", nb, Seul(accueil, "data-compte=\"outils\">(\\d+)<"));
            Banc.Egal("accueil : nombre d'avis", AvisReglages.Tous.Length.ToString(), Seul(accueil, "data-compte=\"avis\">(\\d+)<"));
            Banc.Egal("page Fonctions : nombre d'outils", nb, Seul(fonctions, "data-compte=\"outils\">(\\d+)<"));
            string actions = CatalogueTests.Source("OutilsActions.cs");
            foreach (RangementOutils.Categorie c in cats)
                foreach (RangementOutils.Outil o in c.Outils)
                {
                    string bloc = Regex.Match(fonctions, "<li id=\"outil-" + o.Id + "\".*?</li>", RegexOptions.Singleline).Value;
                    Banc.Verifie("outil décrit : " + o.Id, true, bloc.Contains(SitePages.Html(o.Nom)) && bloc.Contains(SitePages.Html(o.Aide)));
                    Match f = Regex.Match(actions, "d\\[\"" + o.Id + "\"\\] = Ouvre\\(\\(\\) => new (\\w+)\\(");
                    if (f.Success && Regex.IsMatch(CatalogueTests.Source(f.Groups[1].Value + ".cs"), "OffreProMachine\\.(?:Demande|Permis)\\("))
                        Banc.Verifie("part réservée à la Pro signalée : " + o.Id, true, bloc.Contains("class=\"pro\""));
                }

            foreach (string j in new[] { "fortnite", "black-ops-6", "cyberpunk-2077" })
                Banc.Verifie("quatre modes affichés : " + j, true, Regex.IsMatch(jeux, "<h2 id=\"" + j + "\">") && Regex.IsMatch(jeux, "<table[^>]* id=\"modes-" + j + "\""));
            foreach (string j in new[] { "fortnite", "black-ops-6", "cyberpunk-2077" })
            {
                string table = Regex.Match(jeux, "<table[^>]* id=\"modes-" + j + "\".*?</table>", RegexOptions.Singleline).Value;
                Banc.Egal("accueil : valeurs écrites, " + j, Regex.Matches(table, "<th scope=\"row\">").Count.ToString(), Seul(accueil, "data-compte=\"" + j + "\">(\\d+)<"));
            }
            // Relevé dans l'application elle-même, pas dans le générateur.
            string lisible = System.Net.WebUtility.HtmlDecode(jeux);
            Banc.Verifie("Fortnite, Compétition : ombres au plus bas", true, Regex.IsMatch(lisible, "<th scope=\"row\">Ombres</th><td[^>]*>Bas</td><td[^>]*>Bas</td><td[^>]*>Élevé</td><td[^>]*>Épique</td>"));
            Banc.Verifie("Black Ops 6 : ombres dans les quatre modes", true, Regex.IsMatch(lisible, "<th scope=\"row\">Qualité des ombres</th><td[^>]*>Très bas</td><td[^>]*>Bas</td><td[^>]*>Moyen</td><td[^>]*>Élevé</td>"));
            Banc.Verifie("Cyberpunk, Qualité : ray tracing laissé tel quel", true, Regex.IsMatch(lisible, "<th scope=\"row\">Ray tracing</th><td[^>]*>Désactivé</td><td[^>]*>Désactivé</td><td[^>]*>Désactivé</td><td[^>]*>Inchangé</td>"));

            foreach (FonctionPro f in Enum.GetValues(typeof(FonctionPro)))
                Banc.Verifie("tarifs : fonction Pro détaillée : " + f, true, tarifs.Contains(OffrePro.Nom(f)));
            Banc.Verifie("achat à un seul endroit", false, tarifs.Contains("data-achat"));
            bool fermee = Achat(accueil, "an") == "" && Achat(accueil, "vie") == "";
            Banc.Verifie("vente fermée : dit sur la page Tarifs", true, fermee == tarifs.Contains("La vente n'est pas encore ouverte"));

            // La démonstration de l'accueil montre un vrai réglage ; les réponses du Copilote, ses vraies phrases.
            string dvr = CatalogueTests.BlocDe(CatalogueTests.Source(), "gamedvr_off");
            Banc.Verifie("démonstration : réglage réel", true, accueil.Contains("id=\"essai\"") && accueil.Contains("GameDVR_Enabled") && dvr.Contains("\"GameDVR_Enabled\", 0,") && dvr.Contains("\"GameDVR_Enabled\", 1,"));
            string copilote = CatalogueTests.Source("ChatActions.cs");
            foreach (string dit in new[] { "il peut monter à", "Perte de paquets", "Voilà ce qui travaille en ce moment" })
                Banc.Verifie("Copilote : phrase réelle : " + dit, true, accueil.Contains(dit) && copilote.Contains(dit));

            foreach (KeyValuePair<string, string> f in sortie.Where(x => x.Key.EndsWith(".html")).Concat(new[] { new KeyValuePair<string, string>("accueil", accueil) }))
                Banc.Verifie("ni fausse urgence, ni prix barré, ni promesse absolue : " + f.Key, false,
                    Regex.IsMatch(f.Value, "<(?:del|s|strike)>|offre limitée|plus que \\d+ |compte à rebours|100(?:&nbsp;| )?% sûr", RegexOptions.IgnoreCase));
        }

        /// <summary>Outils du navigateur, pages par jeu, comparatif et téléchargement : chaque chiffre est recalculé ici ou relu dans le code.</summary>
        private static void Joueurs(string accueil)
        {
            Banc.Titre("Site : outils gratuits, pages par jeu, téléchargement");
            SortedDictionary<string, string> sortie = SitePages.Tout();
            Func<string, string> page = s => System.Net.WebUtility.HtmlDecode(Fichier(sortie, s + "/index.html")).Replace('\u00a0', ' ');
            string js = Fichier(sortie, "site.js");
            System.Globalization.CultureInfo inv = System.Globalization.CultureInfo.InvariantCulture;

            // Convertisseur : le tableau écrit dans la page doit sortir de la même formule que l'outil.
            string conv = page("convertisseur-sensibilite");
            var facteurs = new Dictionary<string, double>();
            foreach (Match m in Regex.Matches(Regex.Match(conv, "<select id=\"de\".*?</select>", RegexOptions.Singleline).Value, "<option value=\"([\\d.]+)\"[^>]*>([^<]+)</option>"))
                facteurs[m.Groups[2].Value] = double.Parse(m.Groups[1].Value, inv);
            // Le script s'arrêterait net sur une liste d'étapes sans cases, et tout ce qui suit avec lui.
            string choix = Seul(js, "var etapes = tous\\('([^']+)'\\)");
            Banc.Egal("guide : seules les étapes à cocher sont lues", ".etapes:not(.simples) > li", choix);
            Banc.Egal("convertisseur : jeux", "6", facteurs.Count.ToString());
            double cs, val;
            facteurs.TryGetValue("Counter-Strike 2", out cs); facteurs.TryGetValue("VALORANT", out val);
            double cm = 360 / (cs * 2.5) / 800 * 2.54;
            Banc.Verifie("convertisseur : 2,5 à 800 DPI dans Counter-Strike 2 = 20,8 cm", true, Math.Abs(cm - 20.78) < 0.01 && conv.Contains("20,8 cm"));
            foreach (KeyValuePair<string, double> f in facteurs)
            {
                string attendu = (cs * 2.5 / f.Value).ToString("0.###", System.Globalization.CultureInfo.GetCultureInfo("fr-FR"));
                Banc.Verifie("convertisseur : ligne juste : " + f.Key + " " + attendu, true, Regex.IsMatch(conv, "<th scope=\"row\">" + Regex.Escape(f.Key) + "</th><td class=\"nb\">" + Regex.Escape(attendu) + "(?: %)?</td>"));
            }
            Banc.Verifie("convertisseur : origine des valeurs dite", true, conv.Contains("relevées par des joueurs"));

            Banc.Verifie("test de l'écran : mesuré image par image", true, page("test-hz-ecran").Contains("id=\"mesure-ecran\"") && js.Contains("requestAnimationFrame"));
            Banc.Verifie("test de la souris : points regroupés comptés, limite dite", true, page("test-souris-hz").Contains("id=\"mesure-souris\"") && js.Contains("getCoalescedEvents") && page("test-souris-hz").Contains("estimation"));
            foreach (string s in new[] { "test-hz-ecran", "test-souris-hz", "convertisseur-sensibilite", "processeur-ou-carte-graphique" })
                Banc.Verifie("outil masqué sans JavaScript : " + s, true, Regex.IsMatch(page(s), "<div class=\"outil[^\"]*\" id=\"[\\w-]+\"[^>]* hidden>"));

            // Mêmes seuils que l'application : sinon le site et ONYX donneraient deux verdicts.
            string limite = page("processeur-ou-carte-graphique"), code = CatalogueTests.Source("Bottleneck.cs");
            string carte = Seul(limite, "data-carte=\"(\\d+)\""), basse = Seul(limite, "data-basse=\"(\\d+)\""), proc = Seul(limite, "data-processeur=\"(\\d+)\"");
            Banc.Verifie("processeur ou carte : seuils de l'application", true, code.Contains("gpuAvg >= " + carte + ")") && code.Contains("cpuAvg >= " + proc + " && gpuAvg < " + basse + ")"));

            string tel = page("telecharger");
            VersionSite v = SitePages.Versions()[0];
            Banc.Verifie("Télécharger : version et date publiées", true, tel.Contains("Version " + v.Court) && tel.Contains("datetime=\"" + v.Date.ToString("yyyy-MM-dd") + "\""));
            Banc.Verifie("Télécharger : même fichier que l'accueil", true, tel.Contains("releases/latest/download/ONYX-Installation.exe") && accueil.Contains("releases/latest/download/ONYX-Installation.exe"));
            Banc.Verifie("Télécharger : avertissement de Windows expliqué", true, tel.Contains("Exécuter quand même") && tel.Contains("learn.microsoft.com") && tel.Contains("Get-FileHash"));

            // Publicité comparative : date, source et auteur visibles, points forts de l'autre dits.
            string duel = page("alternative-fpsdoctor");
            Banc.Verifie("comparatif : daté, sourcé, auteur dit", true, duel.Contains("27 décembre 2026") && duel.Contains("https://fpsdoctor.com/tarifs") && duel.Contains("écrit par l'éditeur d'ONYX"));
            Banc.Verifie("comparatif : dit quand prendre l'autre", true, duel.Contains("Prends FPSDoctor si"));

            foreach (string[] j in new[] { new[] { "optimiser-fortnite", "epicgames.com" }, new[] { "optimiser-valorant", "riotgames.com" }, new[] { "optimiser-counter-strike-2", "help.steampowered.com" } })
                Banc.Verifie("page de jeu : source de l'éditeur, limites dites : " + j[0], true, page(j[0]).Contains(j[1]) && page(j[0]).Contains("Ce qu'ONYX ne fait pas"));

            foreach (KeyValuePair<string, string> f in sortie.Where(x => x.Key.EndsWith("/index.html")))
                Banc.Egal("pied de page en sept groupes : " + f.Key, "7", Regex.Matches(f.Value.Substring(Math.Max(0, f.Value.IndexOf("<footer>", StringComparison.Ordinal))), "class=\"groupe\"").Count.ToString());
            foreach (string s in new[] { "test-hz-ecran", "test-souris-hz", "convertisseur-sensibilite" })
                Banc.Verifie("accueil : test mis en avant : " + s, true, Regex.Match(accueil, "<section id=\"tests\">.*?</section>", RegexOptions.Singleline).Value.Contains("href=\"" + s + "/\""));
        }

        /// <summary>Comparatifs : datés, sourcés chez l'éditeur concerné, et qui disent quand prendre l'autre. Blog : daté, sourcé, listé.</summary>
        private static void Redaction(SortedDictionary<string, string> sortie)
        {
            Banc.Titre("Site : comparatifs et blog");
            string comparatif = Fichier(sortie, "comparatif-optimiseurs-windows/index.html");
            foreach (string[] c in new[] { new[] { "alternative-fpsdoctor", "FPSDoctor", "fpsdoctor.com" }, new[] { "alternative-razer-cortex", "Razer Cortex", "razer.com" },
                new[] { "alternative-process-lasso", "Process Lasso", "bitsum.com" }, new[] { "alternative-hone", "Hone", "hone.gg" }, new[] { "alternative-winutil", "WinUtil", "winutil.christitus.com" } })
            {
                string p = Fichier(sortie, c[0] + "/index.html");
                Banc.Verifie(c[0] + " : l'auteur se présente", true, p.Contains("écrit par l'éditeur d'ONYX") && p.Contains("sans tester le logiciel en jeu"));
                Banc.Verifie(c[0] + " : tableau daté", true, Regex.IsMatch(p, "<caption>Relevé le \\d+ \\w+ 20\\d\\d</caption>"));
                Banc.Verifie(c[0] + " : source chez l'éditeur", true, Regex.IsMatch(p, "<a href=\"https://(?:www\\.)?" + Regex.Escape(c[2]) + "/"));
                Banc.Verifie(c[0] + " : dit quand prendre l'autre", true, Regex.IsMatch(p, "<h2 id=\"[^\"]+\">Prends " + c[1]));
                Banc.Verifie(c[0] + " : dans le comparatif général", true, comparatif.Contains("../" + c[0] + "/") && comparatif.Contains("<th scope=\"row\">" + c[1] + "</th>"));
            }
            string blog = Fichier(sortie, "blog/index.html");
            string[] articles = Regex.Matches(blog, "<article class=\"billet\"><p class=\"date\"><time datetime=\"[\\d-]+\">[^<]+</time></p><h2><a href=\"\\.\\./([\\w-]+)/\"").Select(m => m.Groups[1].Value).ToArray();
            Banc.Verifie("blog : au moins cinq articles", true, articles.Length >= 5);
            foreach (string s in articles)
            {
                string p = Fichier(sortie, s + "/index.html");
                Banc.Verifie("blog : article daté et sourcé : " + s, true, p.Contains("\"datePublished\":\"") && Regex.IsMatch(p, "<p class=\"source\">Sources? : <a href=\"https://"));
            }
        }

        /// <summary>Version anglaise : les mêmes pages, reliées une à une, et plus un mot de français.</summary>
        private static void Langues(SortedDictionary<string, string> sortie, string accueil)
        {
            Banc.Titre("Site : français et anglais");
            string a = SitePages.Adresse();
            string[] fr = sortie.Keys.Where(k => k.EndsWith("/index.html") && !k.StartsWith("en/")).ToArray();
            Banc.Egal("autant de pages en anglais qu'en français, accueil compris", (fr.Length + 1).ToString(), sortie.Keys.Count(k => k.StartsWith("en/") && k.EndsWith("index.html")).ToString());
            Banc.Egal("textes du site sans traduction", "", string.Join(" | ", SiteAnglais.Manques().Take(5)));
            var pages = new SortedDictionary<string, string>(StringComparer.Ordinal) { { "index.html", accueil } };
            foreach (string k in fr) pages[k] = sortie[k];
            foreach (KeyValuePair<string, string> f in pages)
            {
                string slug = f.Key.Substring(0, f.Key.Length - "index.html".Length), jumelle = Seul(f.Value, "<link rel=\"alternate\" hreflang=\"en\" href=\"([^\"]+)\">");
                string en = jumelle.StartsWith(a + "en/") ? Fichier(sortie, jumelle.Substring(a.Length) + "index.html") : "";
                Banc.Verifie("page anglaise reliée dans les deux sens : " + f.Key, true, en.Contains("<html lang=\"en\">") && Seul(en, "<link rel=\"alternate\" hreflang=\"fr\" href=\"([^\"]+)\">") == a + slug
                    && en.Contains("hreflang=\"x-default\"") && en.Contains("hreflang=\"en\" href=\"" + jumelle + "\""));
                Banc.Verifie("choix de la langue visible : " + f.Key, true, Regex.IsMatch(f.Value, "<a class=\"langue\"[^>]* hreflang=\"en\" lang=\"en\"") && Regex.IsMatch(en, "<a class=\"langue\"[^>]* hreflang=\"fr\" lang=\"fr\""));
                string nu = Regex.Replace(Regex.Replace(en, "<a class=\"langue\".*?</a>|<script(?! type).*?</script>|<style>.*?</style>|<link [^>]*>", "", RegexOptions.Singleline), "(?:href|id|src|data-[\\w-]+|for|class|value)=\"[^\"]*\"", "");
                Match reste = Regex.Match(nu, "[^<>\"]{0,30}(?<![\\w'’-])(?:est|sont|avec|sans|pour|dans|les|des|une|tu|ton|ta|tes|réglages?|écran|jeux|jouer)(?![\\w'’-])[^<>\"]{0,30}");
                Banc.Verifie("aucun français dans la version anglaise de " + f.Key + " : " + reste.Value, false, reste.Success);
            }
        }

        /// <summary>Vidéos : fichiers du site, lisibles sans son, et jamais présentées comme un gain mesuré.</summary>
        private static void Videos(string accueil)
        {
            Banc.Titre("Site : vidéos");
            string dossier = Chemin("marketing/site/video");
            foreach (string f in new[] { "ecran-60.mp4", "ecran-240.mp4", "prise-en-main.mp4" })
            {
                string chemin = Path.Combine(dossier, f);
                byte[] o = File.Exists(chemin) ? File.ReadAllBytes(chemin) : new byte[0];
                string brut = System.Text.Encoding.Latin1.GetString(o);
                Banc.Verifie("vidéo présente, moins de 7 Mo : " + f, true, o.Length > 100000 && o.Length < 7 * 1024 * 1024);
                // Index à la fin du fichier : le navigateur devrait tout télécharger avant la première image.
                Banc.Verifie("vidéo lisible dès le début du téléchargement : " + f, true, brut.IndexOf("moov", StringComparison.Ordinal) > 0 && brut.IndexOf("moov", StringComparison.Ordinal) < brut.IndexOf("mdat", StringComparison.Ordinal));
            }

            string duel = Regex.Match(accueil, "<div class=\"ecran duel\".*?</figure>", RegexOptions.Singleline).Value;
            MatchCollection films = Regex.Matches(duel, "<video [^>]*>");
            Banc.Egal("accueil : deux films superposés", "2", films.Count.ToString());
            Banc.Verifie("accueil : films muets, dans la page, chargés seulement au besoin", true, films.Count > 0 && films.All(m => m.Value.Contains(" muted") && m.Value.Contains(" playsinline") && m.Value.Contains("preload=\"none\"") && m.Value.Contains("src=\"video/")));
            Banc.Verifie("accueil : interrupteur et pause au clavier", true, duel.Contains("role=\"switch\"") && duel.Contains("id=\"duel-pause\""));
            Banc.Verifie("accueil : vidéo bloquée, la page le dit au lieu de laisser un bouton mort", true, duel.Contains("id=\"duel-panne\"") && accueil.Contains("addEventListener('error', panne)"));
            Banc.Verifie("accueil : une image reste affichée 1000 / Hz", true, accueil.Contains("16,7&nbsp;ms") && accueil.Contains("4,2&nbsp;ms"));
            Banc.Verifie("accueil : séquence dite calculée et ralentie, limite dite", true, duel.Contains("Séquence calculée") && duel.Contains("ralentie quatre fois") && duel.Contains("rien ne change"));
            Banc.Verifie("accueil : mouvement réduit et économie de données respectés", true, accueil.Contains("saveData") && accueil.Contains("prefers-reduced-motion"));

            SortedDictionary<string, string> sortie = SitePages.Tout();
            string tel = Fichier(sortie, "telecharger/index.html");
            string tuto = Regex.Match(tel, "<video [^>]*>").Value;
            Banc.Verifie("Télécharger : tutoriel avec commandes et image d'attente", true, tuto.Contains(" controls") && tuto.Contains("preload=\"none\"") && tuto.Contains("poster=\"../video/prise-en-main.jpg\"") && tuto.Contains("src=\"../video/prise-en-main.mp4\""));
            Banc.Verifie("Télécharger : schémas de Windows signalés", true, tel.Contains("schémas"));
            foreach (string f in new[] { "ecran.jpg", "prise-en-main.jpg" })
                Banc.Verifie("image d'attente présente : " + f, true, File.Exists(Path.Combine(dossier, f)));
            // Sans cette ligne, la vidéo marche en local et reste noire une fois en ligne.
            Banc.Verifie("en-têtes : vidéos du site autorisées", true, Fichier(sortie, "_headers").Contains("media-src 'self'"));
        }

        /// <summary>Pages de fond : fichiers = sortie du générateur, et tout ce qu'un moteur ou une IA lit doit être juste.</summary>
        private static void Pages(string accueil, string llms)
        {
            Banc.Titre("Site : pages, référencement et liens");
            string a = SitePages.Adresse();
            Banc.Verifie("adresse du site : https et barre finale", true, Regex.IsMatch(a, "^https://[a-z0-9.-]+/$"));
            SortedDictionary<string, string> sortie = SitePages.Tout();
            foreach (KeyValuePair<string, string> f in sortie)
                Banc.Verifie("à jour (sinon : dotnet run --project tests/ONYX.Tests.csproj -c Release -- site) : " + f.Key, true,
                    SitePages.Unix(Lit("marketing/site/" + f.Key)) == f.Value);

            var html = new SortedDictionary<string, string>(StringComparer.Ordinal) { { "index.html", accueil } };
            foreach (KeyValuePair<string, string> f in sortie) if (f.Key.EndsWith("/index.html")) html[f.Key] = f.Value;
            Banc.Verifie("vingt-quatre pages avec l'accueil", true, html.Count >= 24);

            // L'accueil signale la dernière version et propose de reprendre là où le visiteur s'était arrêté, sans rien envoyer.
            Banc.Egal("accueil : version annoncée", SitePages.Versions()[0].Court, Seul(accueil, "<body data-version=\"([^\"]+)\">"));
            Banc.Verifie("accueil : reprise du guide", true, accueil.Contains("id=\"reprendre\"") && accueil.Contains("localStorage"));
            Banc.Verifie("outils : rien ne part du navigateur", false, Regex.IsMatch(Fichier(sortie, "site.js"), "fetch\\(|XMLHttpRequest|sendBeacon|https?:"));
            foreach (string f in new[] { "favicon.svg", "icone.png", "partage.png" })
                Banc.Verifie("image du site : " + f, true, File.Exists(Chemin("marketing/site/" + f)));
            foreach (KeyValuePair<string, string> f in html)
                foreach (string mort in new[] { "gumroad", "compatible anticheat", "color-scheme: light", "\u2014 EXPÉRIMENTAL" })
                    Banc.Verifie("mot à éviter dans " + f.Key + " : " + mort, false, f.Value.IndexOf(mort, StringComparison.OrdinalIgnoreCase) >= 0);

            string plan = Fichier(sortie, "sitemap.xml"), robots = Fichier(sortie, "robots.txt"), flux = Fichier(sortie, "flux.xml");
            var titres = new HashSet<string>(); var descriptions = new HashSet<string>(); var adresses = new List<string>();
            foreach (KeyValuePair<string, string> f in html)
            {
                string p = f.Value, nom = f.Key, url = a + nom.Substring(0, nom.Length - "index.html".Length);
                adresses.Add(url);
                string titre = Seul(p, "<title>([^<]+)</title>"), desc = Seul(p, "<meta name=\"description\" content=\"([^\"]+)\">");
                Banc.Verifie("titre unique, 30 à 65 caractères : " + nom + " (" + titre.Length + ")", true, titre.Length >= 30 && titre.Length <= 65 && titres.Add(titre));
                Banc.Verifie("description unique, 100 à 165 caractères : " + nom + " (" + desc.Length + ")", true, desc.Length >= 100 && desc.Length <= 165 && descriptions.Add(desc));
                Banc.Verifie("un seul grand titre : " + nom, true, Regex.Matches(p, "<h1[ >]").Count == 1);
                Banc.Verifie("adresse canonique : " + nom, true, url == Seul(p, "<link rel=\"canonical\" href=\"([^\"]+)\">"));
                Banc.Verifie("adresse de partage : " + nom, true, url == Seul(p, "<meta property=\"og:url\" content=\"([^\"]+)\">"));
                Banc.Verifie("image de partage : " + nom, true, a + "partage.png" == Seul(p, "<meta property=\"og:image\" content=\"([^\"]+)\">"));
                Banc.Verifie("langue et flux : " + nom, true, p.Contains(nom.StartsWith("en/") ? "<html lang=\"en\">" : "<html lang=\"fr\">") && p.Contains("type=\"application/rss+xml\""));
                Banc.Verifie("données structurées lisibles : " + nom, true, DonneesLisibles(p));
                Banc.Verifie("aucun fichier ni envoi vers un autre site : " + nom, false, Regex.IsMatch(p, "<(?:script|img|iframe)[^>]+src=\"https?:|<link rel=\"stylesheet\" href=\"https?:|fetch\\(|XMLHttpRequest|sendBeacon"));
                Banc.Verifie("aucun gain promis : " + nom, false, Regex.IsMatch(p, "\\+ ?\\d+ ?(?:FPS|images par seconde|&nbsp;FPS)", RegexOptions.IgnoreCase));
                // Prix de FPSDoctor : relevés sur sa page Tarifs, tolérés seulement dans les deux comparatifs.
                bool compare = nom.StartsWith("alternative-fpsdoctor") || nom.StartsWith("comparatif-optimiseurs-windows");
                foreach (Match m in Regex.Matches(p, "(\\d+(?:,\\d+)?)(?:&nbsp;| )€"))
                    Banc.Verifie("prix en euros connu dans " + nom + " : " + m.Value, true, compare && new[] { "39", "12,90", "120", "150" }.Contains(m.Groups[1].Value) || m.Groups[1].Value == "0" || m.Groups[1].Value == Chiffres(OffrePro.PrixAn) || m.Groups[1].Value == Chiffres(OffrePro.PrixVie));
                foreach (string mort in LiensMorts(nom, p, html)) Banc.Verifie("lien interne valide dans " + nom + " : " + mort, true, false);
                Banc.Verifie("page listée pour les IA : " + nom, true, llms.Contains(url));
                bool en = nom.StartsWith("en/");
                string relatif = nom.Substring(en ? 3 : 0, nom.Length - "index.html".Length - (en ? 3 : 0));
                if (relatif != "") Banc.Verifie("page liée depuis l'accueil : " + nom, true, (en ? Fichier(sortie, "en/index.html") : accueil).Contains("href=\"" + relatif));
                foreach (Match m in Regex.Matches(p, "€(\\d+(?:[.,]\\d+)?)"))
                    Banc.Verifie("prix anglais connu dans " + nom + " : " + m.Value, true, new[] { "0", Chiffres(OffrePro.PrixAn), Chiffres(OffrePro.PrixVie) }.Contains(m.Groups[1].Value)
                        || Regex.IsMatch(nom, "fpsdoctor-alternative|best-windows") && new[] { "39", "12.90", "120", "150" }.Contains(m.Groups[1].Value));
            }

            XNamespace s = "http://www.sitemaps.org/schemas/sitemap/0.9";
            string[] locs = plan == "" ? new string[0] : XDocument.Parse(plan).Descendants(s + "loc").Select(x => x.Value).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            Banc.Verifie("plan du site : exactement les pages", true, locs.SequenceEqual(adresses.OrderBy(x => x, StringComparer.Ordinal)));
            Banc.Verifie("robots : ouvert à tous, plan du site donné", true, robots.Contains("User-agent: *\nAllow: /\n") && robots.Contains("Sitemap: " + a + "sitemap.xml") && !robots.Contains("Disallow: /\n"));
            Banc.Verifie("page introuvable : hors des moteurs", true, Fichier(sortie, "404.html").Contains("<meta name=\"robots\" content=\"noindex\">"));

            // Le journal contient déjà la version en préparation : l'annoncer enverrait vers un téléchargement qui n'existe pas.
            Version publiee = SitePages.VersionPubliee();
            string[] versions = flux == "" ? new string[0] : XDocument.Parse(flux).Descendants("item").Select(x => x.Element("title").Value).ToArray();
            Banc.Verifie("flux : la version publiée en premier", true, versions.Length >= 8 && versions[0].StartsWith("ONYX " + publiee.Major + "." + publiee.Minor.ToString("00") + " "));
            Banc.Verifie("version en préparation absente du site", true, SitePages.Versions().All(v => v.Numero <= publiee) && SitePages.Versions().Count >= 8);

            string avis = Fichier(sortie, "reglages-windows-gaming/index.html"), json = Fichier(sortie, "avis-reglages.json");
            foreach (AvisReglage r in AvisReglages.Tous)
                Banc.Verifie("avis publié en entier : " + r.Id, true, avis.Contains("id=\"" + r.Id + "\"") && avis.Contains(SitePages.Html(r.Pour)) && avis.Contains(SitePages.Html(r.Contre)) && avis.Contains("href=\"" + SitePages.Html(r.Url) + "\""));
            using (JsonDocument d = JsonDocument.Parse(json == "" ? "{\"reglages\":[]}" : json))
                Banc.Verifie("avis en données : tous", true, AvisReglages.Tous.Length == d.RootElement.GetProperty("reglages").GetArrayLength());
            Banc.Verifie("nom d'un réglage : sans mention technique", true, SitePages.Nom("vbs_off") == "Désactiver VBS / Intégrité de la mémoire (HVCI)");
        }

        private static string Fichier(SortedDictionary<string, string> s, string nom) { string v; return s.TryGetValue(nom, out v) ? v : ""; }

        /// <summary>Valeur présente une seule fois ; vide sinon.</summary>
        private static string Seul(string p, string motif)
        {
            MatchCollection m = Regex.Matches(p, motif);
            return m.Count == 1 ? m[0].Groups[1].Value : "";
        }

        private static bool DonneesLisibles(string p)
        {
            MatchCollection l = Regex.Matches(p, "<script type=\"application/ld\\+json\">(.*?)</script>", RegexOptions.Singleline);
            try { foreach (Match m in l) JsonDocument.Parse(m.Groups[1].Value).Dispose(); }
            catch (JsonException) { return false; }
            return l.Count > 0;
        }

        /// <summary>Liens relatifs sans fichier, ou ancres absentes de la page visée.</summary>
        private static IEnumerable<string> LiensMorts(string nom, string p, SortedDictionary<string, string> html)
        {
            foreach (Match m in Regex.Matches(p, "(?:href|src)=\"([^\"]*)\""))
            {
                string h = m.Groups[1].Value;
                if (h == "" || Regex.IsMatch(h, "^(?:https?:|data:|mailto:)")) continue;
                int d = h.IndexOf('#');
                string ancre = d < 0 ? "" : h.Substring(d + 1), cible = d < 0 ? h : h.Substring(0, d);
                string f = cible == "" ? nom : new Uri(new Uri("https://x/" + nom), cible).AbsolutePath.Substring(1);
                if (f == "" || f.EndsWith("/")) f += "index.html";
                string contenu;
                if (html.TryGetValue(f, out contenu)) { if (ancre != "" && !contenu.Contains("id=\"" + ancre + "\"")) yield return h; }
                else if (!File.Exists(Chemin("marketing/site/" + f))) yield return h;
            }
        }

        private static string Chiffres(string s) { return new string(s.Where(char.IsDigit).ToArray()); }

        /// <summary>Adresse du bouton d'achat ; vide tant que la vente est fermée.</summary>
        private static string Achat(string page, string offre)
        {
            Match m = Regex.Match(page, "data-achat=\"" + offre + "\" data-lien=\"([^\"]*)\"");
            return m.Success ? m.Groups[1].Value : "bouton introuvable";
        }

        internal static string Lit(string relatif)
        {
            string f = Chemin(relatif);
            return File.Exists(f) ? File.ReadAllText(f) : "";
        }

        internal static string Chemin(string relatif)
        {
            for (DirectoryInfo d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "BTOptimizer.csproj"))) return Path.Combine(d.FullName, relatif);
            return relatif;
        }
    }
}
