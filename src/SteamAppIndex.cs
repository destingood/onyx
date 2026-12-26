using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace BTOptimizer
{
    /// <summary>
    /// Résout « nom de jeu → AppID Steam » pour afficher la VRAIE jaquette des jeux installés
    /// HORS Steam (EA app, Battle.net, GOG, Epic, jeux hors launcher) : la quasi-totalité des
    /// jeux PC existent sur Steam même quand on les installe ailleurs. Une fois l'AppID connu,
    /// GameArt fait le reste (cache local → cache disque → CDN).
    ///
    /// Méthode : une RECHERCHE CIBLÉE par jeu (≈300 octets) plutôt qu'un index global de 10 Mo.
    /// L'API api.steampowered.com est indisponible/filtrée sur certaines machines (404) alors que
    /// steamcommunity.com répond — c'est donc celle-ci qu'on utilise.
    ///
    /// Chaque réponse est mémorisée sur disque (bt-gamecache\steam-titres.txt), y compris les
    /// jeux absents de Steam (appid 0), pour ne jamais réinterroger deux fois le même titre.
    /// </summary>
    internal static class SteamAppIndex
    {
        private const string SearchUrl = "https://steamcommunity.com/actions/SearchApps/";

        private static readonly Dictionary<string, int> _cache = new Dictionary<string, int>(StringComparer.Ordinal);
        private static readonly HashSet<string> _pending = new HashSet<string>(StringComparer.Ordinal);
        private static readonly EchecsRecents<string> _sansReponse = new EchecsRecents<string>(TimeSpan.FromMinutes(2));
        private static readonly object _lock = new object();
        private static bool _loaded;

        private static string CachePath
        {
            // Nouveau nom en 16.26 : l'ancien fichier (steam-names.txt) gardait des associations fausses.
            get { return Path.Combine(GameArt.Dossier, "steam-titres.txt"); }
        }

        /// <summary>
        /// AppID Steam pour ce nom, ou 0 (pas encore résolu, ou jeu absent de Steam).
        /// <paramref name="onReady"/> est rappelé si une correspondance finit par être trouvée.
        /// </summary>
        public static int Resolve(string name, Action onReady)
        {
            string key = Norm(name);
            if (key.Length < 3) return 0;

            lock (_lock)
            {
                if (!_loaded) { _loaded = true; LoadCache(); }
                int id;
                if (_cache.TryGetValue(key, out id)) return id;   // 0 = échec déjà mémorisé
                if (_pending.Contains(key) || _sansReponse.Contient(key, DateTime.UtcNow)) return 0;
                _pending.Add(key);
            }

            string query = name;
            Task.Run(() => SearchAsync(key, query, onReady));
            return 0;
        }

        /// <summary>
        /// Comme <see cref="Resolve"/>, mais attend la réponse : à appeler hors du fil d'interface.
        /// Renvoie -1 si Steam est injoignable (non mémorisé : on réessaiera), 0 si le jeu est absent de Steam (mémorisé).
        /// </summary>
        public static int ResolveMaintenant(string name)
        {
            string key = Norm(name);
            if (key.Length < 3) return 0;
            lock (_lock)
            {
                if (!_loaded) { _loaded = true; LoadCache(); }
                int id;
                if (_cache.TryGetValue(key, out id)) return id;
            }
            string json;
            try
            {
                using (var h = new HttpClient())
                {
                    h.Timeout = TimeSpan.FromSeconds(12);
                    json = h.GetStringAsync(SearchUrl + Uri.EscapeDataString(name)).GetAwaiter().GetResult();
                }
            }
            catch { return -1; }
            int found = PickBest(json, name);
            lock (_lock) { _cache[key] = found; SaveCache(); }
            return found;
        }

        private static async Task SearchAsync(string key, string name, Action onReady)
        {
            int found = -1;   // pas de réponse
            try
            {
                using (var h = new HttpClient())
                {
                    h.Timeout = TimeSpan.FromSeconds(12);
                    string json = await h.GetStringAsync(SearchUrl + Uri.EscapeDataString(name)).ConfigureAwait(false);
                    found = PickBest(json, name);
                }
            }
            catch { }   // hors ligne / filtré : on retombe sur l'icône du jeu

            lock (_lock)
            {
                // Sans réponse, rien n'est gardé : « 0 » veut dire « absent de Steam », pour toujours.
                if (found >= 0) { _cache[key] = found; SaveCache(); }
                else _sansReponse.Note(key, DateTime.UtcNow);
                _pending.Remove(key);
            }
            if (found > 0 && onReady != null) { try { onReady(); } catch { } }
        }

        /// <summary>L'AppID du jeu demandé parmi les réponses de Steam ; 0 si aucune ne désigne ce jeu.</summary>
        private static int PickBest(string json, string name)
        {
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(json))
                {
                    if (doc.RootElement.ValueKind != JsonValueKind.Array) return 0;
                    var trouves = new List<KeyValuePair<int, string>>();
                    foreach (JsonElement e in doc.RootElement.EnumerateArray())
                    {
                        JsonElement idEl, nEl;
                        if (!e.TryGetProperty("appid", out idEl) || !e.TryGetProperty("name", out nEl)) continue;

                        // « appid » arrive en chaîne dans cette API.
                        string raw = idEl.ValueKind == JsonValueKind.String ? idEl.GetString() : idEl.ToString();
                        int id;
                        if (int.TryParse(raw, out id) && id > 0) trouves.Add(new KeyValuePair<int, string>(id, nEl.GetString()));
                    }
                    return TitresSteam.Choisit(name, trouves);
                }
            }
            catch { return 0; }
        }

        // ------------------------------------------------------------ cache disque
        private static void LoadCache()
        {
            try
            {
                string p = CachePath;
                if (!File.Exists(p)) return;
                foreach (string line in File.ReadAllLines(p))
                {
                    int eq = line.LastIndexOf('=');
                    if (eq <= 0) continue;
                    int id;
                    if (int.TryParse(line.Substring(eq + 1).Trim(), out id))
                        _cache[line.Substring(0, eq)] = id;
                }
            }
            catch { }
        }

        private static void SaveCache()
        {
            try
            {
                string p = CachePath;
                Directory.CreateDirectory(Path.GetDirectoryName(p));
                var sb = new StringBuilder();
                foreach (KeyValuePair<string, int> kv in _cache) sb.Append(kv.Key).Append('=').Append(kv.Value).Append('\n');
                EcritureSure.Texte(p, sb.ToString());
            }
            catch { }
        }

        // Normalisation tolérante : minuscules + alphanumérique (gère ™ ® : - espaces).
        private static string Norm(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (char c in s.ToLowerInvariant())
                if (char.IsLetterOrDigit(c)) sb.Append(c);
            return sb.ToString();
        }
    }
}
