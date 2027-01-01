using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Xml;

namespace BTOptimizer
{
    /// <summary>Un titre d'actualité. Date en UTC ; DateTime.MinValue = inconnue. Image : vignette https
    /// donnée par le flux (null sinon) ; AppId : jeu Steam suivi d'où vient le titre (0 pour un site).</summary>
    internal sealed class Actu { public string Titre, Lien, Source, Image; public DateTime Date; public int AppId; }

    /// <summary>
    /// Actus (logique PURE) : lecture des flux RSS 2.0, fusion, filtre et âge affiché.
    /// Seuls le titre, le lien, la date et la vignette déclarée sont repris — jamais le contenu des articles
    /// (description, content:encoded). La DTD est ignorée et aucune ressource externe n'est résolue.
    /// </summary>
    internal static class Actus
    {
        public sealed class SourceActu { public string Nom, Url; }

        /// <summary>Sites lus : dans la langue de l'interface.</summary>
        public static SourceActu[] Sources { get { return Langue.Traduite ? SourcesEn : SourcesFr; } }

        private static readonly SourceActu[] SourcesEn =
        {
            new SourceActu { Nom = "PC Gamer", Url = "https://www.pcgamer.com/rss/" },
            new SourceActu { Nom = "Rock Paper Shotgun", Url = "https://www.rockpapershotgun.com/feed" },
            new SourceActu { Nom = "Eurogamer", Url = "https://www.eurogamer.net/feed" },
            new SourceActu { Nom = "PCGamesN", Url = "https://www.pcgamesn.com/mainrss.xml" },
        };

        private static readonly SourceActu[] SourcesFr =
        {
            new SourceActu { Nom = "jeuxvideo.com", Url = "https://www.jeuxvideo.com/rss/rss.xml" },
            new SourceActu { Nom = "Gamekult", Url = "https://www.gamekult.com/feed.xml" },
            new SourceActu { Nom = "ActuGaming", Url = "https://www.actugaming.net/feed/" },
            new SourceActu { Nom = "PC Gamer (EN)", Url = "https://www.pcgamer.com/rss/" },
        };

        /// <summary>Langues proposées dans l'interface web. « toutes » : les deux listes, sans lire deux fois le même flux.</summary>
        public static readonly string[] Langues = { "fr", "en", "toutes" };

        public static SourceActu[] SourcesDe(string langue)
        {
            SourceActu[] fr = Array.FindAll(SourcesFr, s => !Array.Exists(SourcesEn, e => e.Url == s.Url));
            return langue == "fr" ? fr : langue == "en" ? SourcesEn : fr.Concat(SourcesEn).ToArray();
        }

        /// <summary>« fr » ou « en » pour un site connu ; null pour le flux d'un jeu suivi, dont Steam ne garantit pas la langue.</summary>
        public static string LangueDe(string source)
        {
            Predicate<SourceActu> meme = s => string.Equals(s.Nom, source, StringComparison.OrdinalIgnoreCase);
            if (Array.Exists(SourcesEn, meme) || source == "PC Gamer (EN)") return "en";
            return Array.Exists(SourcesFr, meme) ? "fr" : null;
        }

        // ------------------------------------------------------------------ thème, jeu cité, la une
        // Un mot entier du titre, sans accents. Du plus précis au plus large : le premier qui répond l'emporte.
        private static readonly KeyValuePair<string, Regex>[] Themes =
        {
            Mots("pilotes", "pilotes?|drivers?|game ready|adrenalin"),
            Mots("promos", "gratuit(e|s|es|ement)?|free games?|(for|is|are|now) free|free on|promos?|promotions?|soldes|bons? plans?|deals?|discounts?|(steam|summer|winter|spring|autumn) sale|on sale|humble bundle"),
            Mots("patch", "mises? a jour|patch(s|es)?( notes?)?|correctifs?|hotfix(es)?|updates?|performances?|fps|framerate|stutter(s|ing)?|saccades?|optimisations?|dlss|fsr"),
            Mots("materiel", "cartes? graphiques?|graphics cards?|gpus?|cpus?|processeurs?|processors?|ryzen|radeon|geforce|rtx|intel arc|ecrans?|monitors?|moniteurs?|claviers?|keyboards?|souris gam(ing|er)|gaming mouse|gaming mice|casques?|headsets?|ssds?|ddr[45]|laptops?|pc portables?|steam deck|steam machine|handhelds?|manettes?|controllers?"),
            Mots("sorties", "dates?\\sde\\ssortie|sort(ie|ies|ira)?(\\sle)?|release dates?|launch(es|ed)?|out now|released?|early access|acces\\santicipe|arrive\\sle|disponible\\sle"),
        };

        private static KeyValuePair<string, Regex> Mots(string theme, string mots)
        {
            return new KeyValuePair<string, Regex>(theme, new Regex(@"(?<![a-z0-9])(" + mots + @")(?![a-z0-9])", RegexOptions.CultureInvariant));
        }

        /// <summary>Minuscules, sans accents, un espace entre les mots et autour : « Épée & Bouclier » → « epee bouclier » entouré d'espaces.</summary>
        private static string EnMots(string s)
        {
            var sb = new System.Text.StringBuilder(" ");
            foreach (char c in (s ?? "").Normalize(System.Text.NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark || c == '\'' || c == '’') continue;
                if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c)); else if (sb[sb.Length - 1] != ' ') sb.Append(' ');
            }
            if (sb[sb.Length - 1] != ' ') sb.Append(' ');
            return sb.ToString();
        }

        /// <summary>Thème reconnu au titre, le seul texte lu ; null si rien ne le dit.</summary>
        public static string Theme(string titre)
        {
            string t = EnMots(titre);
            foreach (KeyValuePair<string, Regex> k in Themes) if (k.Value.IsMatch(t)) return k.Key;
            return null;
        }

        /// <summary>Le jeu de la liste nommé en entier dans le titre, le nom le plus long d'abord. Un nom de moins de 4 lettres se confondrait avec un mot.</summary>
        public static string JeuCite(string titre, IEnumerable<string> noms)
        {
            string t = EnMots(titre);
            return noms.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => new { Nom = n, Mots = EnMots(n) })
                .Where(x => x.Mots.Trim().Length >= 4 && t.Contains(x.Mots)).OrderByDescending(x => x.Mots.Length).Select(x => x.Nom).FirstOrDefault();
        }

        /// <summary>Titre mis en avant : récent et illustré, d'abord un de tes jeux, puis ce qui touche aux performances.</summary>
        public static Actu Une(List<Actu> actus, IEnumerable<string> mesJeux, DateTime maintenantUtc, bool perfsDabord = true)
        {
            List<string> noms = mesJeux.ToList();
            List<Actu> illustres = actus.Where(a => a.Image != null || a.AppId > 0).ToList();
            List<Actu> recents = illustres.Where(a => maintenantUtc - a.Date < TimeSpan.FromHours(48)).ToList();
            if (recents.Count == 0) recents = illustres.Count > 0 ? illustres : actus;
            return recents.OrderByDescending(a => (a.AppId > 0 || JeuCite(a.Titre, noms) != null ? 2 : 0) + (perfsDabord && (Theme(a.Titre) == "patch" || Theme(a.Titre) == "pilotes") ? 1 : 0))
                .ThenByDescending(a => a.Date).FirstOrDefault();
        }

        public const int MaxAffiche = 120;
        private const int MaxTitre = 200;
        private static readonly Regex Espaces = new Regex(@"\s+", RegexOptions.CultureInvariant);
        private static readonly Regex FuseauCompact = new Regex(@"([+-])(\d{2})(\d{2})$", RegexOptions.CultureInvariant);

        public static string UrlFluxSteam(int appId)
        {
            return "https://store.steampowered.com/feeds/news/app/" + appId.ToString(CultureInfo.InvariantCulture) + "/?l=" + Langue.Steam;
        }

        public static List<Actu> LitRss(string xml, string source)
        {
            var res = new List<Actu>();
            if (string.IsNullOrWhiteSpace(xml)) return res;
            var doc = new XmlDocument { XmlResolver = null };
            try
            {
                var reglages = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
                using (var sr = new StringReader(xml))
                using (var r = XmlReader.Create(sr, reglages))
                    doc.Load(r);
            }
            catch (XmlException) { return res; }
            catch (InvalidOperationException) { return res; }

            var racine = doc.DocumentElement;
            if (racine == null || racine.LocalName != "rss") return res;
            foreach (XmlNode canal in racine.ChildNodes)
            {
                if (canal.NodeType != XmlNodeType.Element || canal.LocalName != "channel") continue;
                foreach (XmlNode item in canal.ChildNodes)
                {
                    if (item.NodeType != XmlNodeType.Element || item.LocalName != "item") continue;
                    string titre = Titre(Enfant(item, "title"));
                    string lien = (Enfant(item, "link") ?? "").Trim();
                    if (titre.Length == 0 || !Offres.LienSur(lien)) continue;
                    res.Add(new Actu { Titre = titre, Lien = lien, Source = source, Date = DateRss(Enfant(item, "pubDate")), Image = Vignette(item) });
                }
            }
            return res;
        }

        /// <summary>Sans doublon de lien (première occurrence, dans l'ordre des flux), du plus récent au plus ancien.</summary>
        public static List<Actu> Fusionne(IEnumerable<List<Actu>> flux, int max)
        {
            var tous = new List<Actu>();
            var liens = new HashSet<string>();
            if (flux != null)
                foreach (var l in flux)
                {
                    if (l == null) continue;
                    foreach (var a in l)
                        if (a != null && a.Lien != null && liens.Add(a.Lien)) tous.Add(a);
                }
            return tous.OrderByDescending(a => a.Date).Take(Math.Max(0, max)).ToList();
        }

        /// <summary>
        /// Sites plafonnés à max titres, plus jusqu'à parJeu titres par jeu suivi : les flux des jeux,
        /// souvent plus anciens, ne sont pas évincés par les sites. Le tout du plus récent au plus ancien.
        /// </summary>
        public static List<Actu> FusionneAvecJeux(IEnumerable<List<Actu>> sites, IEnumerable<List<Actu>> jeux, int max, int parJeu)
        {
            var tous = Fusionne(sites, max);
            var liens = new HashSet<string>(tous.Select(a => a.Lien));
            if (jeux != null)
                foreach (var l in jeux)
                {
                    if (l == null) continue;
                    var propres = l.Where(a => a != null && a.Lien != null && !liens.Contains(a.Lien))
                        .OrderByDescending(a => a.Date).Take(Math.Max(0, parJeu)).ToList();
                    foreach (var a in propres) if (liens.Add(a.Lien)) tous.Add(a);
                }
            return tous.OrderByDescending(a => a.Date).ToList();
        }

        public static List<Actu> Filtre(List<Actu> actus, string texte, string source)
        {
            var res = new List<Actu>();
            if (actus == null) return res;
            string t = Offres.NomNormalise(texte);
            foreach (var a in actus)
            {
                if (t.Length > 0 && !Offres.NomNormalise(a.Titre).Contains(t)) continue;
                if (!string.IsNullOrEmpty(source) && !string.Equals(a.Source, source, StringComparison.OrdinalIgnoreCase)) continue;
                res.Add(a);
            }
            return res;
        }

        /// <summary>« il y a 12 min », « il y a 3 h », « hier », « 12/11 » ; date inconnue ou future → vide.</summary>
        public static string Age(DateTime dateUtc, DateTime maintenantUtc)
        {
            if (dateUtc == DateTime.MinValue || dateUtc > maintenantUtc) return "";
            TimeSpan d = maintenantUtc - dateUtc;
            if (d.TotalHours < 1) return "il y a " + Math.Max(1, (int)d.TotalMinutes).ToString(CultureInfo.InvariantCulture) + " min";
            if (d.TotalHours < 24) return "il y a " + ((int)d.TotalHours).ToString(CultureInfo.InvariantCulture) + " h";
            if (d.TotalHours < 48) return "hier";
            return dateUtc.ToString("dd/MM", CultureInfo.InvariantCulture);
        }

        public static Favori EnFavori(Actu a)
        {
            return new Favori { Cle = a.Lien, Source = a.Source, Url = a.Lien, Titre = a.Titre, Date = a.Date };
        }

        // ---------------------------------------------------------------- aides

        private static string Enfant(XmlNode item, string nom)
        {
            foreach (XmlNode c in item.ChildNodes)
                if (c.NodeType == XmlNodeType.Element && c.LocalName == nom && string.IsNullOrEmpty(c.NamespaceURI)) return c.InnerText;
            return null;
        }

        private const string NsMedia = "http://search.yahoo.com/mrss/";

        /// <summary>Vignette déclarée par l'item : enclosure image, sinon media:content image, sinon media:thumbnail.
        /// https seulement ; la description n'est jamais lue.</summary>
        private static string Vignette(XmlNode item)
        {
            string media = null, miniature = null;
            foreach (XmlNode c in item.ChildNodes)
            {
                var e = c as XmlElement;
                if (e == null) continue;
                string url = e.GetAttribute("url").Trim(), type = e.GetAttribute("type");
                if (!ImageSure(url)) continue;
                if (e.LocalName == "enclosure" && string.IsNullOrEmpty(e.NamespaceURI) && type.StartsWith("image/", StringComparison.OrdinalIgnoreCase)) return url;
                if (e.NamespaceURI != NsMedia) continue;
                if (media == null && e.LocalName == "content" && (e.GetAttribute("medium") == "image" || type.StartsWith("image/", StringComparison.OrdinalIgnoreCase))) media = url;
                else if (miniature == null && e.LocalName == "thumbnail") miniature = url;
            }
            return media ?? miniature;
        }

        private static bool ImageSure(string url)
        {
            return url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && Offres.LienSur(url);
        }

        private static string Titre(string brut)
        {
            if (string.IsNullOrEmpty(brut)) return "";
            string t = Espaces.Replace(WebUtility.HtmlDecode(brut), " ").Trim();
            return t.Length > MaxTitre ? t.Substring(0, MaxTitre - 1).TrimEnd() + "…" : t;
        }

        /// <summary>Date RFC 822 (« Sat, 21 Nov 2026 10:30:00 +0000 ») convertie en UTC ; illisible → MinValue.</summary>
        private static DateTime DateRss(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return DateTime.MinValue;
            s = s.Trim();
            if (s.EndsWith(" GMT") || s.EndsWith(" UTC")) s = s.Substring(0, s.Length - 4) + " +00:00";
            else if (s.EndsWith(" UT") || s.EndsWith(" Z")) s = s.Substring(0, s.LastIndexOf(' ')) + " +00:00";
            else s = FuseauCompact.Replace(s, "$1$2:$3");
            DateTimeOffset d;
            if (DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out d)) return d.UtcDateTime;
            // Jour de semaine faux (« Fri, 21 Nov ») : on retente sans lui.
            int v = s.IndexOf(',');
            if (v > 0 && DateTimeOffset.TryParse(s.Substring(v + 1).Trim(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out d)) return d.UtcDateTime;
            return DateTime.MinValue;
        }
    }
}
