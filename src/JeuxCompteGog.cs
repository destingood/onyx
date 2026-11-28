using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace BTOptimizer
{
    /// <summary>
    /// JEUX DU COMPTE GOG (logique PURE). Sans connexion, GOG sert la bibliothèque d'un profil dont
    /// les jeux sont publics : https://www.gog.com/u/&lt;pseudo&gt;/games/stats?page=N (JSON : page,
    /// pages, _embedded.items[] → game {id, title, achievementSupport}, stats). « stats » vaut [] sans
    /// partie, sinon { "&lt;compte&gt;": { playtime (minutes), lastSession } }. Profil privé : 403 ;
    /// pseudo inconnu : 404. Format relevé dans l'extension GOG de Playnite (GogAccountClient.cs,
    /// GogLibrary.cs) et dans l'API de FAForever (GogService.java), qui lit la même adresse sans connexion.
    /// Le nombre de succès débloqués n'y figure pas : seul « succès pris en charge » est gardé.
    /// </summary>
    internal static class JeuxCompteGog
    {
        public const int PagesMax = 20;
        public const int MaxJeux = 1000;

        public sealed class Possede
        {
            public string Id, Titre;
            public int Minutes;
            public long DernierUnix;
            public bool Succes;
        }

        public sealed class Page
        {
            public int Numero = 1, Pages = 1;
            public readonly List<Possede> Jeux = new List<Possede>();
        }

        public static string Url(string pseudo, int page)
        {
            if (string.IsNullOrEmpty(pseudo)) return null;
            return "https://www.gog.com/u/" + Uri.EscapeDataString(pseudo) + "/games/stats?sort=recent_playtime&order=desc&page="
                + Math.Max(1, page).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Une page de la bibliothèque ; null si la réponse n'en est pas une.</summary>
        public static Page Lire(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(json))
                {
                    JsonElement r = doc.RootElement, emb, items;
                    if (r.ValueKind != JsonValueKind.Object || !r.TryGetProperty("_embedded", out emb) || emb.ValueKind != JsonValueKind.Object
                        || !emb.TryGetProperty("items", out items) || items.ValueKind != JsonValueKind.Array) return null;
                    var p = new Page { Numero = Math.Max(1, Entier(r, "page", 1)), Pages = Math.Max(1, Entier(r, "pages", 1)) };
                    foreach (JsonElement it in items.EnumerateArray())
                    {
                        JsonElement g, t, id, st, ach;
                        if (it.ValueKind != JsonValueKind.Object || !it.TryGetProperty("game", out g) || g.ValueKind != JsonValueKind.Object) continue;
                        if (!g.TryGetProperty("title", out t) || t.ValueKind != JsonValueKind.String) continue;
                        string titre = Nettoie(t.GetString());
                        if (titre.Length == 0) continue;
                        var j = new Possede { Titre = titre };
                        if (g.TryGetProperty("id", out id)) j.Id = id.ValueKind == JsonValueKind.String ? id.GetString() : id.ValueKind == JsonValueKind.Number ? id.GetRawText() : null;
                        j.Succes = g.TryGetProperty("achievementSupport", out ach) && ach.ValueKind == JsonValueKind.True;
                        if (it.TryGetProperty("stats", out st) && st.ValueKind == JsonValueKind.Object)
                            foreach (JsonProperty compte in st.EnumerateObject())
                            {
                                if (compte.Value.ValueKind != JsonValueKind.Object) continue;
                                j.Minutes = Math.Max(0, Entier(compte.Value, "playtime", 0));
                                JsonElement ls; DateTimeOffset d;
                                if (compte.Value.TryGetProperty("lastSession", out ls) && ls.ValueKind == JsonValueKind.String
                                    && DateTimeOffset.TryParse(ls.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out d))
                                    j.DernierUnix = d.ToUnixTimeSeconds();
                                break;   // un seul compte : celui du profil
                            }
                        p.Jeux.Add(j);
                    }
                    return p;
                }
            }
            catch { return null; }
        }

        /// <summary>Titre sans ™ ® © ni blancs en trop.</summary>
        public static string Nettoie(string titre)
        {
            if (string.IsNullOrEmpty(titre)) return "";
            var sb = new StringBuilder(titre.Length);
            foreach (char c in titre) if (c != '™' && c != '®' && c != '©') sb.Append(c);
            return string.Join(" ", sb.ToString().Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
        }

        /// <summary>Pages fusionnées, sans doublon (même titre), du plus récemment joué au plus ancien.</summary>
        public static List<Possede> Fusionne(IEnumerable<Page> pages)
        {
            var res = new List<Possede>();
            var vus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (pages != null)
                foreach (Page p in pages)
                    if (p != null)
                        foreach (Possede j in p.Jeux)
                            if (res.Count < MaxJeux && vus.Add(j.Titre)) res.Add(j);
            res.Sort((a, b) => b.DernierUnix != a.DernierUnix ? b.DernierUnix.CompareTo(a.DernierUnix) : string.Compare(a.Titre, b.Titre, StringComparison.OrdinalIgnoreCase));
            return res;
        }

        /// <summary>Copie gardée sur ce PC (aucun appel réseau à l'ouverture de la page Jeux).</summary>
        public static string Serialise(List<Possede> jeux)
        {
            var liste = new List<Dictionary<string, object>>();
            if (jeux != null)
                foreach (Possede j in jeux)
                    liste.Add(new Dictionary<string, object> { { "id", j.Id ?? "" }, { "titre", j.Titre }, { "minutes", j.Minutes }, { "dernier", j.DernierUnix }, { "succes", j.Succes } });
            return JsonSerializer.Serialize(liste);
        }

        public static List<Possede> Deserialise(string json)
        {
            var res = new List<Possede>();
            if (string.IsNullOrWhiteSpace(json)) return res;
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(json))
                {
                    if (doc.RootElement.ValueKind != JsonValueKind.Array) return res;
                    foreach (JsonElement e in doc.RootElement.EnumerateArray())
                    {
                        JsonElement t, id, s, d;
                        if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty("titre", out t) || t.ValueKind != JsonValueKind.String) continue;
                        string titre = Nettoie(t.GetString());
                        if (titre.Length == 0 || res.Count >= MaxJeux) continue;
                        long dernier = 0;
                        if (e.TryGetProperty("dernier", out d) && d.ValueKind == JsonValueKind.Number) d.TryGetInt64(out dernier);
                        res.Add(new Possede
                        {
                            Titre = titre,
                            Id = e.TryGetProperty("id", out id) && id.ValueKind == JsonValueKind.String ? id.GetString() : null,
                            Minutes = Math.Max(0, Entier(e, "minutes", 0)),
                            DernierUnix = Math.Max(0, dernier),
                            Succes = e.TryGetProperty("succes", out s) && s.ValueKind == JsonValueKind.True,
                        });
                    }
                }
            }
            catch { }
            return res;
        }

        /// <summary>Ligne d'état d'une tuile : « Sur ton compte GOG · 12 h jouées ».</summary>
        public static string Statut(int minutes)
        {
            if (minutes <= 0) return "Sur ton compte GOG · pas installé";
            if (minutes < 60) return "Sur ton compte GOG · " + minutes.ToString(CultureInfo.InvariantCulture) + " min jouées";
            return "Sur ton compte GOG · " + (minutes / 60).ToString(CultureInfo.InvariantCulture) + " h jouées";
        }

        /// <summary>« GOG : 42 jeux lus, 31 pas installés sur ce PC, 120 h jouées en tout. »</summary>
        public static string Compte(List<Possede> jeux, int absents, bool tronque)
        {
            int n = jeux == null ? 0 : jeux.Count;
            long minutes = 0;
            if (jeux != null) foreach (Possede j in jeux) minutes += j.Minutes;
            string t = "GOG : " + n.ToString(CultureInfo.InvariantCulture) + (n > 1 ? " jeux lus, " : " jeu lu, ")
                + absents.ToString(CultureInfo.InvariantCulture) + " pas installé" + (absents > 1 ? "s" : "") + " sur ce PC";
            if (minutes >= 60) t += ", " + (minutes / 60).ToString(CultureInfo.InvariantCulture) + " h jouées en tout";
            t += ". Ils sont dans le Catalogue.";
            if (tronque) t += " Bibliothèque longue : seules les premières pages ont pu être lues.";
            return t;
        }

        private static int Entier(JsonElement e, string nom, int defaut)
        {
            JsonElement x; int v;
            return e.TryGetProperty(nom, out x) && x.ValueKind == JsonValueKind.Number && x.TryGetInt32(out v) ? v : defaut;
        }
    }
}
