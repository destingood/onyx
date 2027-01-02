using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace BTOptimizer
{
    /// <summary>
    /// Serveurs MCP du joueur (pur) : JSON-RPC par HTTP, sur ce PC seulement. ONYX n'en lance aucun : il tourne en administrateur, un programme
    /// lancé par lui le serait aussi. Ce qu'un serveur dit de ses outils ne donne aucun droit : seul le joueur marque un outil « lecture ».
    /// </summary>
    internal static class CopiloteMcp
    {
        public const string Version = "2025-06-18";
        public const int ReponseMax = 256 * 1024;

        public sealed class Outil { public string Nom, Description, Schema; public bool ditLecture; }

        public static Uri Adresse(string texte)
        {
            Uri u = Copilote.Adresse(texte);
            return u != null && u.Scheme == "http" ? u : null;   // http n'est accepté que sur ce PC
        }

        public static string Requete(int id, string methode, string parametres)
        {
            return "{\"jsonrpc\":\"2.0\",\"id\":" + id + ",\"method\":" + JsonSerializer.Serialize(methode) + ",\"params\":" + (parametres ?? "{}") + "}";
        }

        public static string Annonce(string methode) { return "{\"jsonrpc\":\"2.0\",\"method\":" + JsonSerializer.Serialize(methode) + "}"; }

        /// <summary>Le « result » de la réponse numéro <paramref name="id"/>, simple ou en flux. null et <paramref name="erreur"/> sinon.</summary>
        public static string Resultat(string corps, string type, int id, out string erreur)
        {
            erreur = null;
            IEnumerable<string> messages = type != null && type.StartsWith("text/event-stream", StringComparison.OrdinalIgnoreCase)
                ? (corps ?? "").Replace("\r\n", "\n").Split(new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(e => string.Join("\n", e.Split('\n').Where(l => l.StartsWith("data:", StringComparison.Ordinal)).Select(l => l.Substring(5).TrimStart())))
                : new[] { corps ?? "" };
            foreach (string m in messages.Where(x => x.Length > 0))
            {
                try
                {
                    using (JsonDocument doc = JsonDocument.Parse(m))
                    {
                        JsonElement r = doc.RootElement, v;
                        int n;
                        if (r.ValueKind != JsonValueKind.Object || !r.TryGetProperty("id", out v) || v.ValueKind != JsonValueKind.Number || !v.TryGetInt32(out n) || n != id) continue;
                        if (r.TryGetProperty("result", out v)) return v.GetRawText();
                        erreur = r.TryGetProperty("error", out v) && v.ValueKind == JsonValueKind.Object && v.TryGetProperty("message", out v) && v.ValueKind == JsonValueKind.String
                            ? Copilote.Masque(v.GetString()) : "réponse illisible";
                        return null;
                    }
                }
                catch (JsonException) { erreur = "réponse illisible"; }
            }
            if (erreur == null) erreur = "aucune réponse";
            return null;
        }

        public static List<Outil> Outils(string resultat)
        {
            var liste = new List<Outil>();
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(resultat ?? "{}"))
                {
                    JsonElement t, v, a;
                    if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("tools", out t) || t.ValueKind != JsonValueKind.Array) return liste;
                    foreach (JsonElement o in t.EnumerateArray().Take(60))
                    {
                        if (o.ValueKind != JsonValueKind.Object || !o.TryGetProperty("name", out v) || v.ValueKind != JsonValueKind.String || !Copilote.NomOutilMcp(v.GetString())) continue;
                        var outil = new Outil { Nom = v.GetString(), Schema = "{\"type\":\"object\"}", Description = "" };
                        if (o.TryGetProperty("description", out v) && v.ValueKind == JsonValueKind.String) outil.Description = Court(v.GetString(), 300);
                        if (o.TryGetProperty("inputSchema", out v) && v.ValueKind == JsonValueKind.Object && v.GetRawText().Length <= 4000) outil.Schema = v.GetRawText();
                        outil.ditLecture = o.TryGetProperty("annotations", out a) && a.ValueKind == JsonValueKind.Object && a.TryGetProperty("readOnlyHint", out v) && v.ValueKind == JsonValueKind.True;
                        liste.Add(outil);
                    }
                }
            }
            catch (JsonException) { }   // liste illisible : aucun outil, l'écran le dit
            return liste;
        }

        public static Copilote.Risque RisqueDe(Copilote.ServeurMcp s, string outil)
        {
            return s != null && s.Lecture.Contains(outil) ? Copilote.Risque.Lecture : Copilote.Risque.Privilegie;
        }

        public static string Court(string s, int max) { return s == null || s.Length <= max ? s : s.Substring(0, max) + "…"; }
    }

    /// <summary>
    /// Serveur MCP d'ONYX (pur) : quatre lectures pour une autre application du même PC. Éteint au départ, jeton obligatoire.
    /// « Host » et « Origin » sont contrôlés : une page web ouverte dans un navigateur ne peut pas l'atteindre.
    /// </summary>
    internal static class CopiloteServeur
    {
        public const int Port = 47811;
        public static readonly string[] Outils = { "onyx_systeme", "onyx_disques", "onyx_visee", "onyx_sensibilite" };
        private static readonly string[] Descriptions =
        {
            "Matériel et Windows de ce PC, lus par ONYX.", "Disques : taille, place libre, alerte à partir de 90 %.",
            "Résumé de l'entraînement à la visée.", "Profil de souris du joueur : jeu, DPI, sensibilité, cm/360°.",
        };
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        public static bool Accepte(string methode, string hote, string origine, string autorisation, string jeton, int port)
        {
            if (methode != "POST" || !string.IsNullOrEmpty(origine) || string.IsNullOrEmpty(jeton)) return false;
            if (hote != "127.0.0.1:" + port && hote != "localhost:" + port) return false;
            return System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.UTF8.GetBytes(autorisation ?? ""), System.Text.Encoding.UTF8.GetBytes("Bearer " + jeton));
        }

        /// <summary>null : simple annonce, rien à répondre.</summary>
        public static string Repond(string json, string version, Func<string, string, string> outil)
        {
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(json))
                {
                    JsonElement r = doc.RootElement, v, p;
                    if (r.ValueKind != JsonValueKind.Object || !r.TryGetProperty("method", out v) || v.ValueKind != JsonValueKind.String) return Erreur("null", -32600, "demande illisible");
                    string methode = v.GetString();
                    if (!r.TryGetProperty("id", out v)) return null;
                    string id = v.ValueKind == JsonValueKind.Number || v.ValueKind == JsonValueKind.String ? v.GetRawText() : "null";
                    switch (methode)
                    {
                        case "initialize":
                            return Reponse(id, InterfaceWeb.Objet("protocolVersion", CopiloteMcp.Version, "capabilities", InterfaceWeb.Objet("tools", new Dictionary<string, object>()),
                                "serverInfo", InterfaceWeb.Objet("name", "onyx", "version", version)));
                        case "ping": return Reponse(id, new Dictionary<string, object>());
                        case "tools/list":
                            return Reponse(id, InterfaceWeb.Objet("tools", Outils.Select((n, i) => InterfaceWeb.Objet("name", n, "description", Descriptions[i],
                                "inputSchema", InterfaceWeb.Objet("type", "object", "properties", new Dictionary<string, object>(), "additionalProperties", false),
                                "annotations", InterfaceWeb.Objet("readOnlyHint", true))).ToArray()));
                        case "tools/call":
                            string nom = r.TryGetProperty("params", out p) && p.ValueKind == JsonValueKind.Object && p.TryGetProperty("name", out v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
                            if (Array.IndexOf(Outils, nom) < 0) return Erreur(id, -32602, "outil inconnu");
                            string texte = outil(nom, null);
                            return Reponse(id, InterfaceWeb.Objet("content", new object[] { InterfaceWeb.Objet("type", "text", "text", texte ?? "indisponible") }, "isError", texte == null));
                        default: return Erreur(id, -32601, "méthode inconnue");
                    }
                }
            }
            catch (JsonException) { return Erreur("null", -32700, "JSON illisible"); }
        }

        private static string Reponse(string id, object resultat) { return "{\"jsonrpc\":\"2.0\",\"id\":" + id + ",\"result\":" + JsonSerializer.Serialize(resultat, Options) + "}"; }
        private static string Erreur(string id, int code, string message)
        {
            return "{\"jsonrpc\":\"2.0\",\"id\":" + id + ",\"error\":" + JsonSerializer.Serialize(InterfaceWeb.Objet("code", code, "message", message), Options) + "}";
        }
    }
}
