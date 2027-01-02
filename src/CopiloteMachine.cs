using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace BTOptimizer
{
    /// <summary>
    /// Copilote NIX : réglages, clé, journal et réseau. Aucune adresse n'est composée ici (<see cref="Copilote.Destination"/>), aucun programme
    /// n'est lancé, et la clé ne sort de ce fichier que dans l'en-tête de la demande à son fournisseur.
    /// </summary>
    internal static class CopiloteMachine
    {
        private static readonly object Verrou = new object();
        private static Copilote.Reglages _reglages;
        private static List<Copilote.Ligne> _journal;

        // ------------------------------------------------------------------ réglages et journal
        private static string Lit(string nom)
        {
            try { string f = AppPaths.File(nom); return File.Exists(f) ? File.ReadAllText(f) : null; }
            catch (IOException) { return null; }   // illisible : valeurs de départ, donc IA éteinte
            catch (UnauthorizedAccessException) { return null; }
        }

        public static Copilote.Reglages Reglages()
        {
            lock (Verrou) { if (_reglages == null) _reglages = Copilote.LitReglages(Lit("bt-copilote.json")); return _reglages; }
        }

        public static void Change(Action<Copilote.Reglages> geste)
        {
            lock (Verrou)
            {
                Copilote.Reglages r = Copilote.LitReglages(Copilote.Ecrit(Reglages()));
                geste(r);
                EcritureSure.Texte(AppPaths.File("bt-copilote.json"), Copilote.Ecrit(r));
                _reglages = r;
            }
        }

        public static List<Copilote.Ligne> Journal()
        {
            lock (Verrou) { return new List<Copilote.Ligne>(LitJournal()); }
        }

        private static List<Copilote.Ligne> LitJournal()
        {
            if (_journal == null) _journal = Copilote.LitJournal(Lit("bt-copilote-journal.json"));
            return _journal;
        }

        public static void Note(Copilote.Ligne l)
        {
            l.Id = l.Id ?? Copilote.Numero();
            l.Quand = DateTime.Now;
            lock (Verrou) { Copilote.Note(LitJournal(), l); GardeJournal(); }
        }

        public static void Statut(string id, string statut)
        {
            lock (Verrou)
            {
                Copilote.Ligne l = LitJournal().Find(x => x.Id == id);
                if (l == null) return;
                l.Statut = statut;
                GardeJournal();
            }
        }

        /// <summary>Vide le journal, sauf ce qui peut encore être annulé : l'effacer retirerait au joueur son retour en arrière.</summary>
        public static void VideJournal() { lock (Verrou) { LitJournal().RemoveAll(l => !l.Annulable); GardeJournal(); } }

        private static void GardeJournal() { EcritureSure.Texte(AppPaths.File("bt-copilote-journal.json"), Copilote.Ecrit(_journal)); }

        // ------------------------------------------------------------------ clés (coffre de Windows)
        private static string FichierCle(string nom) { return AppPaths.File("bt-copilote-cle-" + nom + ".dat"); }

        public static bool ACle(string nom) { try { return File.Exists(FichierCle(nom)); } catch (IOException) { return false; } }

        public static void GardeCle(string nom, string cle)
        {
            byte[] clair = Encoding.UTF8.GetBytes(cle);
            try { EcritureSure.Texte(FichierCle(nom), Convert.ToBase64String(ProtectedData.Protect(clair, null, DataProtectionScope.CurrentUser))); }
            finally { CryptographicOperations.ZeroMemory(clair); }
        }

        public static void OublieCle(string nom) { if (File.Exists(FichierCle(nom))) File.Delete(FichierCle(nom)); }

        private static string Cle(string nom)
        {
            try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(File.ReadAllText(FichierCle(nom))), null, DataProtectionScope.CurrentUser)); }
            catch (IOException) { return null; }
            catch (FormatException) { return null; }
            catch (CryptographicException) { return null; }   // autre session Windows : la clé est à ressaisir
        }

        /// <summary>Jeton du serveur MCP d'ONYX, créé au premier usage.</summary>
        public static string Jeton()
        {
            string j = ACle("mcp") ? Cle("mcp") : null;
            if (string.IsNullOrEmpty(j)) { j = Copilote.Numero() + Copilote.Numero(); GardeCle("mcp", j); }
            return j;
        }

        // ------------------------------------------------------------------ réseau
        // Jamais de redirection : elle emporterait la clé ailleurs. Jamais de serveur mandataire vers ce PC.
        private static readonly HttpClient Ici = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false, UseProxy = false, ConnectTimeout = TimeSpan.FromSeconds(2) }) { Timeout = Timeout.InfiniteTimeSpan };
        private static readonly HttpClient Ailleurs = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false, ConnectTimeout = TimeSpan.FromSeconds(10) }) { Timeout = Timeout.InfiniteTimeSpan };
        private static readonly Dictionary<string, CancellationTokenSource> EnCours = new Dictionary<string, CancellationTokenSource>();

        private static HttpRequestMessage Demande(HttpMethod m, string moteur, string adresse, string usage, string corps)
        {
            var q = new HttpRequestMessage(m, Copilote.Destination(moteur, adresse, usage));
            string cle = ACle(moteur) ? Cle(moteur) : null;
            if (moteur == "anthropic")
            {
                q.Headers.Add("anthropic-version", "2026-10-21");
                if (corps != null && corps.Contains("\"fallbacks\"")) q.Headers.Add("anthropic-beta", "server-side-fallback-2026-07-01");
                if (cle != null) q.Headers.TryAddWithoutValidation("x-api-key", cle);
            }
            else if (cle != null) q.Headers.TryAddWithoutValidation("Authorization", "Bearer " + cle);
            if (corps != null) q.Content = new StringContent(corps, Encoding.UTF8, "application/json");
            return q;
        }

        public static void Arrete(string id) { lock (EnCours) { CancellationTokenSource c; if (EnCours.TryGetValue(id, out c)) c.Cancel(); } }

        /// <summary>Envoie et relaie le flux, tel quel : la page sait lire chaque format. Une seule fin est annoncée, réussie ou non.</summary>
        public static async Task Envoie(string id, string moteur, string corps, Func<bool> partie, Action<object> emet)
        {
            string adresse = Reglages().Adresse;
            bool local = Copilote.EstLocal(moteur, adresse);
            string refus = Copilote.Empeche(moteur, adresse, ACle(moteur), partie()) ?? Copilote.RefusCorps(corps, local);
            if (refus != null) { emet(Fin(id, refus, 0, null)); return; }
            if (!local) corps = Copilote.SansChemins(corps);
            var arret = new CancellationTokenSource(TimeSpan.FromMinutes(4));
            lock (EnCours) EnCours[id] = arret;
            bool jeu = false;
            var fini = new CancellationTokenSource();
            if (local)
            {
                // Une partie commence pendant la réponse : l'IA locale s'arrête, le jeu reprend la mémoire vidéo.
                _ = Task.Run(async () =>
                {
                    while (!fini.IsCancellationRequested) { await Task.Delay(2000); if (!fini.IsCancellationRequested && partie()) { jeu = true; arret.Cancel(); return; } }
                });
            }
            try
            {
                using (HttpRequestMessage q = Demande(HttpMethod.Post, moteur, adresse, "reponse", corps))
                using (HttpResponseMessage r = await (local ? Ici : Ailleurs).SendAsync(q, HttpCompletionOption.ResponseHeadersRead, arret.Token))
                {
                    if (!r.IsSuccessStatusCode) { emet(Fin(id, "http", (int)r.StatusCode, await Explication(r, arret.Token), Attente(r))); return; }
                    await Relaie(id, r, arret, emet);
                }
                emet(Fin(id, null, 200, null));
            }
            catch (OperationCanceledException) { emet(Fin(id, jeu ? "partie" : "arret", 0, null)); }
            catch (HttpRequestException ex) { emet(Fin(id, "reseau", 0, Copilote.Masque(ex.Message))); }
            catch (IOException ex) { emet(Fin(id, "reseau", 0, Copilote.Masque(ex.Message))); }
            catch (InvalidDataException) { emet(Fin(id, "taille", 0, null)); }
            finally
            {
                fini.Cancel();
                lock (EnCours) EnCours.Remove(id);
                arret.Dispose();
                if (local) Surveille(moteur, Modele(corps), partie, jeu);
            }
        }

        private static async Task Relaie(string id, HttpResponseMessage r, CancellationTokenSource arret, Action<object> emet)
        {
            var lot = new List<string>();
            var chrono = Stopwatch.StartNew();
            long total = 0;
            using (var lecteur = new StreamReader(await r.Content.ReadAsStreamAsync(arret.Token), Encoding.UTF8))
            {
                while (true)
                {
                    // Un moteur muet plus de deux minutes est en panne ; le premier chargement d'un gros modèle local tient dedans.
                    string ligne;
                    try { ligne = await lecteur.ReadLineAsync(arret.Token).AsTask().WaitAsync(TimeSpan.FromMinutes(2), arret.Token); }
                    catch (TimeoutException) { throw new IOException("délai dépassé"); }
                    if (ligne == null) break;
                    total += ligne.Length;
                    if (total > 4 * 1024 * 1024) throw new InvalidDataException();
                    if (!ligne.StartsWith("data:", StringComparison.Ordinal)) continue;
                    lot.Add(ligne.Substring(5).TrimStart());
                    if (chrono.ElapsedMilliseconds < 40) continue;
                    emet(InterfaceWeb.Objet("id", id, "lignes", lot.ToArray()));
                    lot.Clear(); chrono.Restart();
                }
            }
            if (lot.Count > 0) emet(InterfaceWeb.Objet("id", id, "lignes", lot.ToArray()));
        }

        private static object Fin(string id, string erreur, int statut, string detail, int attente = 0)
        {
            return InterfaceWeb.Objet("id", id, "fin", true, "erreur", erreur, "statut", statut, "detail", detail, "attente", attente);
        }

        private static int Attente(HttpResponseMessage r)
        {
            return r.Headers.RetryAfter != null && r.Headers.RetryAfter.Delta.HasValue ? (int)Math.Min(60, r.Headers.RetryAfter.Delta.Value.TotalSeconds) : 0;
        }

        private static async Task<string> Court(HttpResponseMessage r, int max, CancellationToken c)
        {
            using (Stream s = await r.Content.ReadAsStreamAsync(c))
            {
                var tampon = new byte[max];
                int n = 0, lu;
                while (n < max && (lu = await s.ReadAsync(tampon.AsMemory(n), c)) > 0) n += lu;
                return Encoding.UTF8.GetString(tampon, 0, n);
            }
        }

        private static async Task<string> Explication(HttpResponseMessage r, CancellationToken c)
        {
            string s = await Court(r, 8192, c);
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(s))
                {
                    JsonElement e, m;
                    if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("error", out e))
                    {
                        if (e.ValueKind == JsonValueKind.String) s = e.GetString();
                        else if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty("message", out m) && m.ValueKind == JsonValueKind.String) s = m.GetString();
                    }
                }
            }
            catch (JsonException) { }   // page d'erreur qui n'est pas du JSON : ses premiers mots suffisent
            return CopiloteMcp.Court(Copilote.Masque(s), 300);
        }

        private static string Modele(string corps)
        {
            try { using (JsonDocument doc = JsonDocument.Parse(corps)) return doc.RootElement.GetProperty("model").GetString(); }
            catch (JsonException) { return null; }
        }

        private static int _surveille;

        /// <summary>Après une réponse locale, rend la mémoire vidéo dès qu'un jeu s'ouvre. S'arrête seul : passé dix minutes, Ollama l'a déjà rendue.</summary>
        private static void Surveille(string moteur, string modele, Func<bool> partie, bool tout_de_suite)
        {
            if (moteur != "ollama" || modele == null || !Reglages().Decharge) return;
            if (tout_de_suite) { _ = Decharge(modele); return; }
            if (Interlocked.Exchange(ref _surveille, 1) == 1) return;
            _ = Task.Run(async () =>
            {
                try { for (int i = 0; i < 60; i++) { await Task.Delay(10000); if (partie()) { await Decharge(modele); return; } } }
                finally { Interlocked.Exchange(ref _surveille, 0); }
            });
        }

        public static async Task<bool> Decharge(string modele)
        {
            try
            {
                using (var c = new CancellationTokenSource(TimeSpan.FromSeconds(10)))
                using (HttpRequestMessage q = Demande(HttpMethod.Post, "ollama", null, "decharge", "{\"model\":" + JsonSerializer.Serialize(modele) + ",\"keep_alive\":0}"))
                using (HttpResponseMessage r = await Ici.SendAsync(q, c.Token)) return r.IsSuccessStatusCode;
            }
            catch (HttpRequestException) { return false; }   // Ollama fermé : plus rien à rendre
            catch (OperationCanceledException) { return false; }
        }

        /// <summary>Un moteur répond-il ? Lit la liste de ses modèles : aucun texte n'est envoyé, rien n'est facturé.</summary>
        public static async Task<object> Essaie(string moteur)
        {
            string adresse = Reglages().Adresse;
            bool local = Copilote.EstLocal(moteur, adresse);
            string refus = Copilote.Empeche(moteur, adresse, ACle(moteur), false);
            if (refus != null) return InterfaceWeb.Objet("ok", false, "erreur", refus, "modeles", new string[0]);
            var chrono = Stopwatch.StartNew();
            try
            {
                using (var c = new CancellationTokenSource(TimeSpan.FromSeconds(local ? 3 : 15)))
                using (HttpRequestMessage q = Demande(HttpMethod.Get, moteur, adresse, "modeles", null))
                using (HttpResponseMessage r = await (local ? Ici : Ailleurs).SendAsync(q, HttpCompletionOption.ResponseHeadersRead, c.Token))
                {
                    long ms = chrono.ElapsedMilliseconds;
                    if (!r.IsSuccessStatusCode) return InterfaceWeb.Objet("ok", false, "erreur", "http", "statut", (int)r.StatusCode, "detail", await Explication(r, c.Token), "modeles", new string[0]);
                    return InterfaceWeb.Objet("ok", true, "ms", ms, "modeles", Modeles(await Court(r, 512 * 1024, c.Token)));
                }
            }
            catch (HttpRequestException) { return InterfaceWeb.Objet("ok", false, "erreur", "reseau", "modeles", new string[0]); }
            catch (OperationCanceledException) { return InterfaceWeb.Objet("ok", false, "erreur", "delai", "modeles", new string[0]); }
        }

        private static string[] Modeles(string json)
        {
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(json))
                {
                    JsonElement d, v;
                    if (!doc.RootElement.TryGetProperty("data", out d) || d.ValueKind != JsonValueKind.Array) return new string[0];
                    return d.EnumerateArray().Where(m => m.ValueKind == JsonValueKind.Object && m.TryGetProperty("id", out v) && v.ValueKind == JsonValueKind.String)
                        .Select(m => m.GetProperty("id").GetString()).Where(x => x.Length <= 120).Take(200).ToArray();
                }
            }
            catch (JsonException) { return new string[0]; }
            catch (InvalidOperationException) { return new string[0]; }
        }

        // ------------------------------------------------------------------ serveurs MCP du joueur
        /// <summary>Une demande complète : présentation, puis la méthode. Rend le « result » ou lève une erreur lisible.</summary>
        public static async Task<string> Mcp(Copilote.ServeurMcp s, string methode, string parametres)
        {
            Uri u = CopiloteMcp.Adresse(s.Adresse);
            if (u == null) throw new InvalidOperationException("Adresse refusée.");
            using (var c = new CancellationTokenSource(TimeSpan.FromSeconds(30)))
            {
                var session = new string[1];
                try
                {
                    await Mcp(u, session, CopiloteMcp.Requete(1, "initialize", "{\"protocolVersion\":\"" + CopiloteMcp.Version + "\",\"capabilities\":{},\"clientInfo\":{\"name\":\"ONYX\",\"version\":\"1\"}}"), 1, c.Token);
                    await Mcp(u, session, CopiloteMcp.Annonce("notifications/initialized"), 0, c.Token);
                    return await Mcp(u, session, CopiloteMcp.Requete(2, methode, parametres), 2, c.Token);
                }
                catch (HttpRequestException) { throw new InvalidOperationException("Ce serveur ne répond pas."); }
                catch (OperationCanceledException) { throw new InvalidOperationException("Ce serveur a mis trop de temps à répondre."); }
            }
        }

        private static async Task<string> Mcp(Uri u, string[] session, string corps, int id, CancellationToken c)
        {
            using (var q = new HttpRequestMessage(HttpMethod.Post, u))
            {
                q.Content = new StringContent(corps, Encoding.UTF8, "application/json");
                q.Headers.TryAddWithoutValidation("Accept", "application/json, text/event-stream");
                q.Headers.TryAddWithoutValidation("MCP-Protocol-Version", CopiloteMcp.Version);
                if (session[0] != null) q.Headers.TryAddWithoutValidation("Mcp-Session-Id", session[0]);
                using (HttpResponseMessage r = await Ici.SendAsync(q, HttpCompletionOption.ResponseHeadersRead, c))
                {
                    IEnumerable<string> v;
                    if (r.Headers.TryGetValues("Mcp-Session-Id", out v)) session[0] = v.FirstOrDefault();
                    if (!r.IsSuccessStatusCode) throw new InvalidOperationException("Ce serveur a refusé la demande (" + (int)r.StatusCode + ").");
                    if (id == 0) return null;
                    string type = r.Content.Headers.ContentType == null ? null : r.Content.Headers.ContentType.MediaType, erreur = null;
                    var recu = new MemoryStream();
                    var tampon = new byte[16384];
                    using (Stream flux = await r.Content.ReadAsStreamAsync(c))
                    {
                        // Un flux peut rester ouvert après la réponse : on s'arrête dès qu'elle est là.
                        while (true)
                        {
                            int n = await flux.ReadAsync(tampon, c);
                            recu.Write(tampon, 0, n);
                            if (recu.Length > CopiloteMcp.ReponseMax) throw new InvalidOperationException("Réponse trop longue.");
                            string resultat = CopiloteMcp.Resultat(Encoding.UTF8.GetString(recu.GetBuffer(), 0, (int)recu.Length), type, id, out erreur);
                            if (resultat != null) return resultat;
                            if (n == 0) throw new InvalidOperationException("Le serveur répond : " + CopiloteMcp.Court(erreur, 200));
                        }
                    }
                }
            }
        }

        // ------------------------------------------------------------------ serveur MCP d'ONYX
        private static HttpListener _serveur;

        /// <summary>Ouvre ou ferme le serveur selon le réglage. Rend null, ou ce qui l'empêche.</summary>
        public static string Serveur(bool ouvert, string version, Func<string, string, string> outil)
        {
            lock (Verrou)
            {
                if (_serveur != null) { _serveur.Close(); _serveur = null; }
                if (!ouvert) return null;
                var s = new HttpListener();
                s.Prefixes.Add("http://127.0.0.1:" + CopiloteServeur.Port + "/");
                try { s.Start(); }
                catch (HttpListenerException) { s.Close(); return "Le port " + CopiloteServeur.Port + " est déjà pris ou interdit : le serveur reste fermé."; }
                _serveur = s;
                string jeton = Jeton();
                _ = Task.Run(async () =>
                {
                    while (s.IsListening)
                    {
                        HttpListenerContext c;
                        try { c = await s.GetContextAsync(); }
                        catch (HttpListenerException) { return; }   // serveur fermé
                        catch (ObjectDisposedException) { return; }
                        try { Sert(c, jeton, version, outil); }
                        catch (Exception ex) { JournalTechnique.Echec("Serveur MCP", ex); try { c.Response.Abort(); } catch (ObjectDisposedException) { } }
                    }
                });
                return null;
            }
        }

        private static void Sert(HttpListenerContext c, string jeton, string version, Func<string, string, string> outil)
        {
            HttpListenerRequest q = c.Request;
            string reponse = null;
            int code = 403;
            if (q.ContentLength64 > 65536 || q.ContentLength64 < 0 && q.HttpMethod == "POST") code = 413;
            else if (CopiloteServeur.Accepte(q.HttpMethod, q.Headers["Host"], q.Headers["Origin"], q.Headers["Authorization"], jeton, CopiloteServeur.Port))
            {
                using (var l = new StreamReader(q.InputStream, Encoding.UTF8)) reponse = CopiloteServeur.Repond(l.ReadToEnd(), version, outil);
                code = reponse == null ? 202 : 200;
            }
            c.Response.StatusCode = code;
            if (reponse != null)
            {
                byte[] o = Encoding.UTF8.GetBytes(reponse);
                c.Response.ContentType = "application/json";
                c.Response.ContentLength64 = o.Length;
                c.Response.OutputStream.Write(o, 0, o.Length);
            }
            c.Response.Close();
        }

        // ------------------------------------------------------------------ dictée (tant que le bouton est tenu)
        private static Windows.Media.SpeechRecognition.SpeechRecognizer _oreille;

        /// <summary>Écoute jusqu'à <see cref="Tais"/> ou la fin de la phrase. Rien n'est enregistré sur le disque par ONYX.</summary>
        public static async Task Ecoute(Action<object> emet)
        {
            string erreur = null, texte = "";
            try
            {
                Tais();
                using (var r = new Windows.Media.SpeechRecognition.SpeechRecognizer(new Windows.Globalization.Language(Langue.Traduite ? "en-US" : "fr-FR")))
                {
                    _oreille = r;
                    r.Timeouts.InitialSilenceTimeout = TimeSpan.FromSeconds(8);
                    r.HypothesisGenerated += (o, e) => emet(InterfaceWeb.Objet("texte", e.Hypothesis.Text, "fin", false));
                    Windows.Media.SpeechRecognition.SpeechRecognitionCompilationResult pret = await r.CompileConstraintsAsync();
                    if (pret.Status != Windows.Media.SpeechRecognition.SpeechRecognitionResultStatus.Success) erreur = "langue";
                    else
                    {
                        Windows.Media.SpeechRecognition.SpeechRecognitionResult f = await r.RecognizeAsync();
                        texte = f.Text ?? "";
                        if (texte.Length == 0) erreur = "silence";
                    }
                }
            }
            // 0x80045509 : la reconnaissance vocale de Windows attend l'accord du joueur dans les Paramètres.
            catch (Exception ex) { erreur = (uint)ex.HResult == 0x80045509 ? "accord" : ex is UnauthorizedAccessException ? "micro" : "panne"; JournalTechnique.Echec("Dictée", ex); }
            finally { _oreille = null; }
            emet(InterfaceWeb.Objet("texte", texte, "fin", true, "erreur", erreur));
        }

        public static void Tais()
        {
            Windows.Media.SpeechRecognition.SpeechRecognizer r = _oreille;
            if (r == null) return;
            try { _ = r.StopRecognitionAsync(); }
            catch (ObjectDisposedException) { }   // déjà finie
            catch (InvalidOperationException) { }
        }
    }
}
