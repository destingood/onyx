using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BTOptimizer
{
    /// <summary>
    /// Copilote NIX, décisions côté C# (pur). La page route, présente et demande ; ce qui permet une écriture, une adresse ou un envoi est ici.
    /// Aucun outil ne prend de commande, de chemin ni de clé de registre : un outil absent de <see cref="Ecritures"/> est bloqué.
    /// </summary>
    internal static class Copilote
    {
        // ------------------------------------------------------------------ messages de la page
        /// <summary>Chacune a son « case » dans InterfaceWebCopiloteMachine (vérifié par le banc).</summary>
        public static readonly string[] Commandes =
        {
            "copilote-etat", "copilote-regle", "copilote-cle", "copilote-sans-cle", "copilote-test", "copilote-ia", "copilote-stop", "copilote-lit", "copilote-demande",
            "copilote-propose", "copilote-execute", "copilote-refuse", "copilote-annule", "copilote-journal", "copilote-journal-vide",
            "copilote-mcp", "copilote-mcp-outils", "copilote-dictee", "copilote-lien", "copilote-visee", "copilote-exporte",
        };
        public static readonly string[] Lectures = { "systeme", "disques", "nettoyage", "demarrage", "dns", "savoir" };
        public static readonly string[] GestesMcp = { "ajoute", "retire", "bascule", "lecture", "jeton" };

        /// <summary>Une capture réduite (512 Ko d'image, encodée) et sa conversation.</summary>
        public const int CorpsMax = 1500 * 1024;
        public const int TexteMax = 2000;

        public static bool Autorise(string cmd, string nom, string texte)
        {
            switch (cmd)
            {
                case "copilote-regle": return Regle(new Reglages(), nom, texte);
                case "copilote-cle": case "copilote-sans-cle": case "copilote-test": case "copilote-ia": return MoteurDe(nom) != null;
                case "copilote-lit": return Array.IndexOf(Lectures, nom) >= 0 && (texte == null || texte.Length <= TexteMax);
                case "copilote-demande": return !string.IsNullOrWhiteSpace(texte) && texte.Length <= TexteMax;
                case "copilote-propose": return LitParametres(nom, texte) != null;
                case "copilote-execute": case "copilote-refuse": case "copilote-annule": case "copilote-stop": return EstNumero(nom);
                case "copilote-mcp": return Array.IndexOf(GestesMcp, nom) >= 0 && (texte == null || texte.Length <= 300);
                case "copilote-mcp-outils": return EstCourt(nom);
                case "copilote-lien": return Lien(texte) != null;
                case "copilote-visee": return texte != null && texte.Length <= 4000 && EstObjet(texte);
                case "copilote-journal": return nom == null || nom == "bloque" && EstCourt(texte);
                case "copilote-exporte": return EstObjet(texte);
                default: return Array.IndexOf(Commandes, cmd) >= 0;
            }
        }

        /// <summary>Un lien d'une réponse : https seulement, sans identifiants. ONYX montre l'adresse et demande avant d'ouvrir.</summary>
        public static Uri Lien(string texte)
        {
            Uri u;
            return texte != null && texte.Length <= 500 && Uri.TryCreate(texte, UriKind.Absolute, out u) && u.Scheme == "https" && u.UserInfo.Length == 0 ? u : null;
        }

        private static bool EstNumero(string s) { return s != null && Regex.IsMatch(s, "\\A[0-9a-f]{32}\\z"); }
        private static bool EstCible(string s) { return s != null && Regex.IsMatch(s, "\\A[0-9a-f]{8}\\z"); }
        private static bool EstOffre(string s) { return s != null && Regex.IsMatch(s, "\\A[0-9a-f]{16}\\z"); }
        private static bool EstCourt(string s) { return s != null && Regex.IsMatch(s, "\\A[A-Za-z0-9_.-]{1,64}\\z"); }
        public static bool NomOutilMcp(string s) { return s != null && Regex.IsMatch(s, "\\A[A-Za-z0-9_./-]{1,80}\\z"); }

        private static bool EstObjet(string json)
        {
            if (string.IsNullOrEmpty(json)) return false;
            try { using (JsonDocument doc = JsonDocument.Parse(json)) return doc.RootElement.ValueKind == JsonValueKind.Object; }
            catch (JsonException) { return false; }
        }

        public static string Numero() { return Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant(); }

        /// <summary>Identifiant stable et muet d'un dossier ou d'un programme : la page ne voit ni chemin ni commande.</summary>
        public static string Empreinte(string texte)
        {
            return Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes((texte ?? "").ToLowerInvariant()))).Substring(0, 8).ToLowerInvariant();
        }

        // ------------------------------------------------------------------ risques et paramètres
        public enum Risque { Lecture, Reversible, Privilegie, Bloque }

        /// <summary>Tout ce que le Copilote sait changer. « regle » : une correction des règles d'ONYX, demandée par le joueur lui-même.</summary>
        private static readonly Dictionary<string, Risque> Ecritures = new Dictionary<string, Risque>(StringComparer.Ordinal)
        {
            { "nettoyage", Risque.Reversible }, { "profil-jeu", Risque.Reversible }, { "mode-jeu", Risque.Reversible }, { "alerte-prix", Risque.Reversible },
            { "demarrage", Risque.Privilegie }, { "dns", Risque.Privilegie }, { "mcp", Risque.Privilegie }, { "regle", Risque.Privilegie },
        };

        public static Risque RisqueDe(string outil)
        {
            Risque r;
            return outil != null && Ecritures.TryGetValue(outil, out r) ? r : Risque.Bloque;
        }

        public static string Code(Risque r)
        {
            return r == Risque.Lecture ? "read" : r == Risque.Reversible ? "reversible-write" : r == Risque.Privilegie ? "privileged-write" : "blocked";
        }

        public sealed class Dns { public string Id, Nom; public string[] Serveurs; }

        /// <summary>Résolveurs sans filtre, les mêmes que la fenêtre DNS. « auto » : ceux de la box.</summary>
        public static readonly Dns[] Resolveurs =
        {
            new Dns { Id = "auto", Nom = "Automatique (box)" },
            new Dns { Id = "cloudflare", Nom = "Cloudflare", Serveurs = new[] { "1.1.1.1", "1.0.0.1" } },
            new Dns { Id = "google", Nom = "Google", Serveurs = new[] { "8.8.8.8", "8.8.4.4" } },
            new Dns { Id = "quad9", Nom = "Quad9 sans filtre", Serveurs = new[] { "9.9.9.10", "149.112.112.10" } },
        };

        public sealed class Parametres
        {
            public string[] Cibles;
            public string Id, Nom, Arguments;
            public bool On;
            public int Centimes;
        }

        /// <summary>Paramètres stricts : un champ de trop, manquant ou du mauvais type, et rien n'est proposé. null = refusé.</summary>
        public static Parametres LitParametres(string outil, string json)
        {
            string[] champs;
            switch (outil)
            {
                case "nettoyage": champs = new[] { "cibles" }; break;
                case "profil-jeu": case "dns": champs = new[] { "id" }; break;
                case "mode-jeu": champs = new[] { "on" }; break;
                case "alerte-prix": champs = new[] { "id", "centimes" }; break;
                case "demarrage": champs = new[] { "id", "on" }; break;
                case "mcp": champs = new[] { "id", "nom", "arguments" }; break;
                default: return null;   // « regle » n'est jamais proposée par la page : elle naît d'une réponse du moteur à règles
            }
            if (string.IsNullOrEmpty(json) || json.Length > 8000) return null;
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(json))
                {
                    JsonElement r = doc.RootElement;
                    if (r.ValueKind != JsonValueKind.Object) return null;
                    List<string> noms = r.EnumerateObject().Select(x => x.Name).ToList();
                    if (noms.Count != champs.Length || champs.Any(c => !noms.Contains(c))) return null;
                    var p = new Parametres();
                    foreach (JsonProperty x in r.EnumerateObject()) if (!Champ(p, x)) return null;
                    bool bon = outil == "nettoyage" ? p.Cibles.Length > 0 && p.Cibles.Length <= 40 && p.Cibles.All(EstCible)
                        : outil == "dns" ? Array.Exists(Resolveurs, d => d.Id == p.Id)
                        : outil == "profil-jeu" ? EnJeu.Regle("profil|" + p.Id) != null
                        : outil == "demarrage" ? EstCible(p.Id)
                        : outil == "alerte-prix" ? EstOffre(p.Id) && p.Centimes > 0 && p.Centimes <= 100000
                        : outil != "mcp" || EstCourt(p.Id) && NomOutilMcp(p.Nom);
                    return bon ? p : null;
                }
            }
            catch (JsonException) { return null; }
            catch (InvalidOperationException) { return null; }   // liste de cibles qui contient autre chose que du texte
        }

        private static bool Champ(Parametres p, JsonProperty x)
        {
            JsonValueKind k = x.Value.ValueKind;
            switch (x.Name)
            {
                case "id": p.Id = k == JsonValueKind.String ? x.Value.GetString() : null; return !string.IsNullOrEmpty(p.Id);
                case "nom": p.Nom = k == JsonValueKind.String ? x.Value.GetString() : null; return !string.IsNullOrEmpty(p.Nom);
                case "on": p.On = k == JsonValueKind.True; return k == JsonValueKind.True || k == JsonValueKind.False;
                case "centimes": return k == JsonValueKind.Number && x.Value.TryGetInt32(out p.Centimes);
                case "arguments": p.Arguments = x.Value.GetRawText(); return k == JsonValueKind.Object;
                case "cibles":
                    if (k != JsonValueKind.Array) return false;
                    p.Cibles = x.Value.EnumerateArray().Select(c => c.GetString()).ToArray();
                    return true;
                default: return false;
            }
        }

        // ------------------------------------------------------------------ tickets
        /// <summary>Une écriture proposée, pas encore acceptée. Elle garde ce que C# a lu : la page n'envoie ensuite que son numéro.</summary>
        public sealed class Ticket
        {
            public string Outil, Titre, Avant, Apres, Detail, Origine;
            public Risque Risque;
            /// <summary>Faux : « sans retour », dit sur la carte avant l'accord.</summary>
            public bool Retour;
            public Parametres P;
            /// <summary>Ce que l'exécution reprendra tel quel (cible relue, action du moteur à règles).</summary>
            public object Etat;
            internal DateTime Expire;
        }

        public sealed class Guichet
        {
            private const int Max = 20;
            private readonly Dictionary<string, Ticket> _tickets = new Dictionary<string, Ticket>();

            public string Ajoute(Ticket t, DateTime maintenant)
            {
                lock (_tickets)
                {
                    foreach (string vieux in _tickets.Where(x => x.Value.Expire < maintenant).Select(x => x.Key).ToList()) _tickets.Remove(vieux);
                    while (_tickets.Count >= Max) _tickets.Remove(_tickets.OrderBy(x => x.Value.Expire).First().Key);
                    string id = Numero();
                    t.Expire = maintenant.AddMinutes(5);
                    _tickets[id] = t;
                    return id;
                }
            }

            /// <summary>Le ticket, une seule fois. null : inconnu, déjà servi ou trop vieux (l'état lu n'est plus sûr).</summary>
            public Ticket Prend(string id, DateTime maintenant)
            {
                Ticket t;
                lock (_tickets) { if (id == null || !_tickets.Remove(id, out t)) return null; }
                return t.Expire >= maintenant ? t : null;
            }
        }

        // ------------------------------------------------------------------ moteurs d'IA
        public sealed class Moteur { public string Id, Nom, Base; public bool Cle; }

        public static readonly Moteur[] Moteurs =
        {
            new Moteur { Id = "ollama", Nom = "Ollama", Base = "http://127.0.0.1:11434/v1" },
            new Moteur { Id = "lmstudio", Nom = "LM Studio", Base = "http://127.0.0.1:1234/v1" },
            new Moteur { Id = "anthropic", Nom = "Anthropic (Claude)", Base = "https://api.anthropic.com/v1", Cle = true },
            new Moteur { Id = "openai", Nom = "OpenAI", Base = "https://api.openai.com/v1", Cle = true },
            new Moteur { Id = "perso", Nom = "Adresse personnelle" },
        };

        public static Moteur MoteurDe(string id) { return Array.Find(Moteurs, m => m.Id == id); }

        private static bool SurCePc(Uri u) { return u.Host == "127.0.0.1" || u.Host == "localhost" || u.Host == "[::1]"; }

        /// <summary>Adresse du joueur : https, ou http sur ce PC seulement (une clé ne voyage pas en clair). null = refusée.</summary>
        public static Uri Adresse(string texte)
        {
            Uri u;
            if (string.IsNullOrWhiteSpace(texte) || texte.Length > 300 || !Uri.TryCreate(texte.Trim(), UriKind.Absolute, out u)) return null;
            if (u.Scheme != "https" && !(u.Scheme == "http" && SurCePc(u))) return null;
            return u.UserInfo.Length == 0 && u.Query.Length == 0 && u.Fragment.Length == 0 ? u : null;
        }

        /// <summary>La seule fabrique d'adresses : le reste du programme n'en compose aucune.</summary>
        public static Uri Destination(string moteur, string adresse, string usage)
        {
            Moteur m = MoteurDe(moteur);
            if (m == null) return null;
            string b = m.Base;
            if (b == null) { Uri a = Adresse(adresse); if (a == null) return null; b = a.AbsoluteUri.TrimEnd('/'); }
            switch (usage)
            {
                case "reponse": return new Uri(b + (moteur == "anthropic" ? "/messages" : "/chat/completions"));
                case "modeles": return new Uri(b + "/models");
                // Ollama seul sait rendre la mémoire vidéo sur demande par cette adresse.
                case "charges": return moteur == "ollama" ? new Uri("http://127.0.0.1:11434/api/ps") : null;
                case "decharge": return moteur == "ollama" ? new Uri("http://127.0.0.1:11434/api/generate") : null;
                default: return null;
            }
        }

        public static bool EstLocal(string moteur, string adresse)
        {
            Uri u = Destination(moteur, adresse, "modeles");
            return u != null && SurCePc(u);
        }

        /// <summary>Ce qui interdit l'envoi, ou null. En partie, une IA locale prendrait la mémoire vidéo du jeu : C# refuse, quoi que dise la page.</summary>
        public static string Empeche(string moteur, string adresse, bool cle, bool partie)
        {
            if (Destination(moteur, adresse, "reponse") == null) return "adresse";
            if (partie && EstLocal(moteur, adresse)) return "partie";
            return MoteurDe(moteur).Cle && !cle ? "cle" : null;
        }

        /// <summary>Ce qui interdit ce corps, ou null. Vers le cloud, une donnée personnelle dans un texte du joueur arrête l'envoi.</summary>
        public static string RefusCorps(string json, bool local)
        {
            if (string.IsNullOrEmpty(json)) return "corps";
            if (json.Length > CorpsMax) return "taille";
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(json))
                {
                    JsonElement r = doc.RootElement, m, v;
                    if (r.ValueKind != JsonValueKind.Object || !r.TryGetProperty("model", out v) || v.ValueKind != JsonValueKind.String) return "corps";
                    if (!r.TryGetProperty("stream", out v) || v.ValueKind != JsonValueKind.True) return "corps";
                    if (!r.TryGetProperty("messages", out m) || m.ValueKind != JsonValueKind.Array || m.GetArrayLength() == 0) return "corps";
                    if (local) return null;
                    foreach (string t in m.EnumerateArray().SelectMany(TextesDuJoueur))
                    {
                        List<string> prives = PrivacyGuard.Detect(t);
                        if (prives.Count > 0) return "prive:" + prives[0];
                    }
                    return null;
                }
            }
            catch (JsonException) { return "corps"; }
        }

        private static IEnumerable<string> TextesDuJoueur(JsonElement message)
        {
            JsonElement role, c, t;
            if (message.ValueKind != JsonValueKind.Object || !message.TryGetProperty("role", out role) || role.ValueKind != JsonValueKind.String || role.GetString() != "user") yield break;
            if (!message.TryGetProperty("content", out c)) yield break;
            if (c.ValueKind == JsonValueKind.String) yield return c.GetString();
            if (c.ValueKind != JsonValueKind.Array) yield break;
            foreach (JsonElement bloc in c.EnumerateArray())
                if (bloc.ValueKind == JsonValueKind.Object && bloc.TryGetProperty("text", out t) && t.ValueKind == JsonValueKind.String) yield return t.GetString();
        }

        /// <summary>Un chemin porte souvent le nom du joueur (C:\Users\Prénom Nom) : il ne part pas.</summary>
        public static string SansChemins(string texte)
        {
            return Regex.Replace(texte ?? "", "([\\\\/]+users[\\\\/]+)[^\\\\/\"]+", "$1…", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        /// <summary>Retire ce qui ressemble à une clé avant d'afficher ou de noter un message reçu d'un serveur.</summary>
        public static string Masque(string texte)
        {
            string s = Regex.Replace(texte ?? "", "\\b(sk|pk|rk|gsk|xai|key)[-_][A-Za-z0-9_-]{12,}", "…", RegexOptions.CultureInvariant);
            return Regex.Replace(s, "(Bearer\\s+)[A-Za-z0-9._~+/=-]{12,}", "$1…", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        // ------------------------------------------------------------------ réglages
        public sealed class ServeurMcp
        {
            public string Id, Nom, Adresse;
            public bool Actif;
            /// <summary>Outils que le joueur a lui-même marqués « lecture ». Tous les autres demandent un double accord.</summary>
            public List<string> Lecture = new List<string>();
        }

        public sealed class Reglages
        {
            /// <summary>direct (aucune IA) | auto | local | cloud.</summary>
            public string Mode = "direct";
            public string MoteurLocal = "ollama", MoteurCloud = "anthropic", ModeleLocal = "", ModeleCloud = "claude-opus-5-6", Effort = "medium", Adresse;
            public bool Decharge = true, CachesDirects, Micro, Lecture, ServeurMcp;
            public List<ServeurMcp> Serveurs = new List<ServeurMcp>();
        }

        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { IncludeFields = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        public static Reglages LitReglages(string json)
        {
            Reglages r = null;
            try { if (!string.IsNullOrEmpty(json)) r = JsonSerializer.Deserialize<Reglages>(json, Options); }
            catch (JsonException) { }   // abîmé : valeurs de départ, donc IA éteinte
            var n = new Reglages();
            if (r == null) return n;
            // Le fichier se modifie à la main : chaque valeur repasse par le contrôle de la page.
            Regle(n, "mode", r.Mode); Regle(n, "moteurLocal", r.MoteurLocal); Regle(n, "moteurCloud", r.MoteurCloud); Regle(n, "effort", r.Effort);
            Regle(n, "modeleLocal", r.ModeleLocal); Regle(n, "modeleCloud", r.ModeleCloud);
            n.Adresse = Adresse(r.Adresse) == null ? null : r.Adresse;
            n.Decharge = r.Decharge; n.CachesDirects = r.CachesDirects; n.Micro = r.Micro; n.Lecture = r.Lecture; n.ServeurMcp = r.ServeurMcp;
            if (r.Serveurs != null)
                n.Serveurs = r.Serveurs.Where(s => s != null && EstCourt(s.Id) && CopiloteMcp.Adresse(s.Adresse) != null).Take(8).ToList();
            foreach (ServeurMcp s in n.Serveurs) s.Lecture = (s.Lecture ?? new List<string>()).Where(NomOutilMcp).Take(100).ToList();
            return n;
        }

        public static string Ecrit(Reglages r) { return JsonSerializer.Serialize(r, Options); }

        /// <summary>Change un réglage si son nom et sa valeur sont permis. L'adresse et la clé n'en font pas partie : elles se saisissent dans une fenêtre Windows.</summary>
        public static bool Regle(Reglages r, string nom, string valeur)
        {
            bool oui = valeur == "oui", bascule = oui || valeur == "non";
            switch (nom)
            {
                case "mode": if (Array.IndexOf(new[] { "direct", "auto", "local", "cloud" }, valeur) < 0) return false; r.Mode = valeur; return true;
                case "effort": if (Array.IndexOf(new[] { "low", "medium", "high" }, valeur) < 0) return false; r.Effort = valeur; return true;
                case "moteurLocal": if (Array.IndexOf(new[] { "ollama", "lmstudio", "perso" }, valeur) < 0) return false; r.MoteurLocal = valeur; return true;
                case "moteurCloud": if (Array.IndexOf(new[] { "anthropic", "openai", "perso" }, valeur) < 0) return false; r.MoteurCloud = valeur; return true;
                case "modeleLocal": if (valeur != "" && !NomDeModele(valeur)) return false; r.ModeleLocal = valeur; return true;
                case "modeleCloud": if (!NomDeModele(valeur)) return false; r.ModeleCloud = valeur; return true;
                case "decharge": r.Decharge = oui; return bascule;
                case "cachesDirects": r.CachesDirects = oui; return bascule;
                case "micro": r.Micro = oui; return bascule;
                case "lecture": r.Lecture = oui; return bascule;
                case "serveurMcp": r.ServeurMcp = oui; return bascule;
                default: return false;
            }
        }

        private static bool NomDeModele(string s) { return s != null && Regex.IsMatch(s, "\\A[A-Za-z0-9][A-Za-z0-9_.:/@-]{0,119}\\z"); }

        // ------------------------------------------------------------------ journal
        public sealed class Ligne
        {
            /// <summary>Statut : fait | partiel | echec | refuse | bloque | annule.</summary>
            public string Id, Outil, Titre, Avant, Apres, Detail, Statut, Origine, Risque;
            public DateTime Quand;
            /// <summary>De quoi revenir en arrière ; null = sans retour.</summary>
            public string Retour;
            [System.Text.Json.Serialization.JsonIgnore] public bool Annulable { get { return Retour != null && (Statut == "fait" || Statut == "partiel"); } }
        }

        private const int LignesMax = 200;

        public static void Note(List<Ligne> journal, Ligne l)
        {
            l.Detail = Masque(l.Detail);
            journal.Insert(0, l);
            if (journal.Count > LignesMax) journal.RemoveRange(LignesMax, journal.Count - LignesMax);
        }

        public static List<Ligne> LitJournal(string json)
        {
            try { if (!string.IsNullOrEmpty(json)) return (JsonSerializer.Deserialize<List<Ligne>>(json, Options) ?? new List<Ligne>()).Where(l => l != null).ToList(); }
            catch (JsonException) { }   // abîmé : on repart d'un journal vide
            return new List<Ligne>();
        }

        public static string Ecrit(List<Ligne> journal) { return JsonSerializer.Serialize(journal, Options); }

        // ------------------------------------------------------------------ textes des cartes
        public static string Taille(long mo)
        {
            return mo >= 1024 ? (mo / 1024.0).ToString("0.0", Langue.Culture) + " Go" : mo.ToString(CultureInfo.InvariantCulture) + " Mo";
        }
    }
}
