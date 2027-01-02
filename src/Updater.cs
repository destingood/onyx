using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text.Json;

namespace BTOptimizer
{
    /// <summary>
    /// MISE À JOUR INTÉGRÉE : plus besoin de retélécharger et réinstaller l'app à la main. ONYX
    /// interroge les Releases GitHub du projet, compare la version, et propose la mise à jour —
    /// téléchargement du programme d'installation officiel, puis lancement. L'installateur écrase
    /// l'ancienne version en gardant les données (elles vivent à côté, voir AppPaths).
    ///
    /// Règles tenues :
    ///  • RIEN n'est téléchargé ni installé sans un clic explicite — sauf si l'utilisateur a coché
    ///    lui-même « Installer les mises à jour automatiquement » (coupé par défaut, voir MajAuto) ;
    ///  • le fichier ne peut venir QUE de github.com (une réponse détournée ne peut pas faire
    ///    exécuter n'importe quoi) ;
    ///  • si aucune version n'est publiée, l'app le dit franchement au lieu d'inventer.
    /// </summary>
    internal static class Updater
    {
        /// <summary>Dépôts essayés dans l'ordre : d'abord le dépôt PUBLIC de distribution (le code peut
        /// rester privé — seules les versions publiées y sont), puis le dépôt principal.</summary>
        private static readonly string[] DefaultRepos = { "destingood/onyx-releases", "destingood/onyx" };

        /// <summary>Dépôt forcé par l'utilisateur (bt-update-repo.txt), ou null.</summary>
        public static string RepoOverride
        {
            get
            {
                try
                {
                    string f = AppPaths.File("bt-update-repo.txt");
                    if (File.Exists(f))
                    {
                        string s = File.ReadAllText(f).Trim();
                        if (s.Length > 3 && s.Contains("/")) return s;
                    }
                }
                catch { }
                return null;
            }
        }

        public static string Repo { get { return RepoOverride ?? DefaultRepos[0]; } }

        /// <summary>MANIFESTE PERSONNEL : une URL HTTPS vers un petit JSON hébergé où tu veux
        /// (GitHub Pages, ton site, un stockage objet…). C'est LA solution quand le dépôt de code
        /// doit rester privé : le code reste secret, seule la version publiée est publique.
        /// Format attendu : { "version": "15.60", "notes": "…", "url": "https://…/ONYX-Setup.exe", "size": 123 }</summary>
        public static string ManifestUrl
        {
            get
            {
                try
                {
                    string f = AppPaths.File("bt-update-url.txt");
                    if (File.Exists(f))
                    {
                        string s = File.ReadAllText(f).Trim();
                        if (s.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return s;
                    }
                }
                catch { }
                return null;
            }
        }

        /// <summary>Jeton GitHub LOCAL et facultatif (bt-update-token.txt) : permet de lire un dépôt
        /// PRIVÉ depuis TES machines. Il n'est JAMAIS embarqué dans l'application ni distribué —
        /// un jeton livré aux utilisateurs serait extractible du binaire en quelques secondes.</summary>
        public static string LocalToken
        {
            get
            {
                try
                {
                    string f = AppPaths.File("bt-update-token.txt");
                    if (File.Exists(f))
                    {
                        string s = File.ReadAllText(f).Trim();
                        if (s.Length >= 20) return s;
                    }
                }
                catch { }
                return null;
            }
        }

        public sealed class Release
        {
            public Version Ver;
            public string Tag;
            public string Notes;
            public string AssetUrl;
            public string AssetName;
            public long Size;
            /// <summary>Empreinte SHA256 annoncée (hex minuscules), ou null si la source n'en donne pas.</summary>
            public string Sha256;
            /// <summary>Mise à jour importante : elle ne peut pas être ignorée (voir MajLogique.EstObligatoire).</summary>
            public bool Obligatoire;
            /// <summary>Date de publication (ISO 8601), ou null.</summary>
            public string Date;
            /// <summary>Signature de l'installateur (base64) ou adresse du fichier « .sig » joint ; null si rien n'est publié.</summary>
            public string Signature, UrlSignature;
            /// <summary>Taille de l'installateur complet et nombre de fichiers remplacés, si le manifeste les donne.</summary>
            public long? Complet;
            public int? Fichiers;
            /// <summary>release-pack.json (habillage de la version), ou son adresse.</summary>
            public string Pack, UrlPack;
            /// <summary>Version précédente annoncée par le manifeste, pour revenir en arrière.</summary>
            public Release Avant;
        }

        /// <summary>« v15.58 », « 15.58.0.0 », « ONYX 15.58 » → Version. null si illisible. PUR.</summary>
        public static Version ParseTag(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return null;
            var m = System.Text.RegularExpressions.Regex.Match(tag, "(\\d+)\\.(\\d+)(?:\\.(\\d+))?(?:\\.(\\d+))?");
            if (!m.Success) return null;
            try
            {
                int a = int.Parse(m.Groups[1].Value), b = int.Parse(m.Groups[2].Value);
                int c = m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : 0;
                int d = m.Groups[4].Success ? int.Parse(m.Groups[4].Value) : 0;
                return new Version(a, b, c, d);
            }
            catch { return null; }
        }

        /// <summary>Compare en ignorant la révision (on publie en Majeur.Mineur). PUR.</summary>
        public static bool IsNewer(Version current, Version remote)
        {
            if (remote == null) return false;
            if (current == null) return true;
            if (remote.Major != current.Major) return remote.Major > current.Major;
            return remote.Minor > current.Minor;
        }

        /// <summary>Le lien de téléchargement est-il acceptable ? GitHub, ou l'hôte du manifeste que
        /// TU as toi-même configuré (on ne fait confiance qu'à ce qui a été choisi explicitement). PUR.</summary>
        public static bool IsTrustedUrl(string url, string manifestUrl = null)
        {
            if (string.IsNullOrEmpty(url)) return false;
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u)) return false;
            if (u.Scheme != Uri.UriSchemeHttps) return false;
            string h = u.Host.ToLowerInvariant();
            if (h == "github.com" || h.EndsWith(".github.com") || h == "objects.githubusercontent.com"
                || h == "github.io" || h.EndsWith(".github.io")) return true;
            if (!string.IsNullOrEmpty(manifestUrl))
            {
                Uri m;
                if (Uri.TryCreate(manifestUrl, UriKind.Absolute, out m) && m.Scheme == Uri.UriSchemeHttps
                    && string.Equals(m.Host, u.Host, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        /// <summary>Lit un MANIFESTE personnel (JSON simple, hébergé où tu veux). PUR → testable.</summary>
        public static Release ParseManifest(string json)
        {
            try
            {
                if (string.IsNullOrEmpty(json)) return null;
                using (var d = JsonDocument.Parse(json))
                {
                    var r = d.RootElement;
                    if (r.ValueKind != JsonValueKind.Object) return null;
                    JsonElement v;
                    if (!r.TryGetProperty("version", out v) || v.ValueKind != JsonValueKind.String) return null;
                    var rel = new Release { Tag = v.GetString() };
                    rel.Ver = ParseTag(rel.Tag);
                    if (rel.Ver == null) return null;
                    JsonElement n;
                    if (r.TryGetProperty("notes", out n) && n.ValueKind == JsonValueKind.String) rel.Notes = n.GetString();
                    JsonElement u2;
                    if (r.TryGetProperty("url", out u2) && u2.ValueKind == JsonValueKind.String)
                    {
                        rel.AssetUrl = u2.GetString();
                        try { rel.AssetName = Path.GetFileName(new Uri(rel.AssetUrl).LocalPath); } catch { rel.AssetName = "ONYX-Setup.exe"; }
                    }
                    JsonElement sz;
                    if (r.TryGetProperty("size", out sz) && sz.ValueKind == JsonValueKind.Number) rel.Size = sz.GetInt64();
                    JsonElement h;
                    if (r.TryGetProperty("sha256", out h) && h.ValueKind == JsonValueKind.String) rel.Sha256 = MajLogique.Sha256DuDigest(h.GetString());
                    JsonElement sg, dt;
                    if (r.TryGetProperty("signature", out sg) && sg.ValueKind == JsonValueKind.String) rel.Signature = sg.GetString();
                    if (r.TryGetProperty("date", out dt) && dt.ValueKind == JsonValueKind.String) rel.Date = dt.GetString();
                    JsonElement fb, nf, pk, av;
                    long complet; int fichiers;
                    if (r.TryGetProperty("fullBytes", out fb) && fb.ValueKind == JsonValueKind.Number && fb.TryGetInt64(out complet) && complet > 0) rel.Complet = complet;
                    if (r.TryGetProperty("files", out nf) && nf.ValueKind == JsonValueKind.Number && nf.TryGetInt32(out fichiers) && fichiers > 0) rel.Fichiers = fichiers;
                    if (r.TryGetProperty("pack", out pk) && pk.ValueKind == JsonValueKind.Object && pk.GetRawText().Length <= TaillePack) rel.Pack = pk.GetRawText();
                    if (r.TryGetProperty("previous", out av) && av.ValueKind == JsonValueKind.Object) rel.Avant = ParseManifest(av.GetRawText());
                    JsonElement ob;
                    rel.Obligatoire = (r.TryGetProperty("mandatory", out ob) && ob.ValueKind == JsonValueKind.True)
                                   || MajLogique.EstObligatoire(rel.Notes);
                    return rel;
                }
            }
            catch { return null; }
        }

        /// <summary>Lit la réponse JSON d'une Release GitHub. PUR → testable hors ligne.</summary>
        public static Release ParseRelease(string json)
        {
            try
            {
                if (string.IsNullOrEmpty(json)) return null;
                using (var d = JsonDocument.Parse(json))
                {
                    var r = d.RootElement;
                    if (r.ValueKind != JsonValueKind.Object) return null;
                    JsonElement tagEl;
                    if (!r.TryGetProperty("tag_name", out tagEl) || tagEl.ValueKind != JsonValueKind.String) return null;
                    var rel = new Release { Tag = tagEl.GetString() };
                    rel.Ver = ParseTag(rel.Tag);
                    JsonElement body;
                    if (r.TryGetProperty("body", out body) && body.ValueKind == JsonValueKind.String) rel.Notes = body.GetString();
                    rel.Obligatoire = MajLogique.EstObligatoire(rel.Notes);
                    JsonElement pub;
                    if (r.TryGetProperty("published_at", out pub) && pub.ValueKind == JsonValueKind.String) rel.Date = pub.GetString();
                    var signatures = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);   // nom du fichier signé → adresse
                    int rang = 0;   // rang du fichier retenu, voir MajLogique.RangInstallateur
                    JsonElement assets;
                    if (r.TryGetProperty("assets", out assets) && assets.ValueKind == JsonValueKind.Array)
                        foreach (var a in assets.EnumerateArray())
                        {
                            JsonElement nm, url, sz, dg;
                            if (!a.TryGetProperty("name", out nm) || nm.ValueKind != JsonValueKind.String) continue;
                            if (!a.TryGetProperty("browser_download_url", out url) || url.ValueKind != JsonValueKind.String) continue;
                            string name = nm.GetString();
                            if (name.EndsWith(".sig", StringComparison.OrdinalIgnoreCase)) signatures[name.Substring(0, name.Length - 4)] = url.GetString();
                            if (name == "release-pack.json") rel.UrlPack = url.GetString();
                            // L'installateur complet passe devant tout autre programme de la release :
                            // l'installateur léger, lui, ne fait que télécharger le complet.
                            int rg = MajLogique.RangInstallateur(name);
                            if (rg == 0 || rg < rang || (rg == rang && rg == 1)) continue;
                            rang = rg;
                            rel.AssetName = name;
                            rel.AssetUrl = url.GetString();
                            rel.Size = a.TryGetProperty("size", out sz) && sz.ValueKind == JsonValueKind.Number ? sz.GetInt64() : 0;
                            // GitHub publie l'empreinte de chaque fichier (« sha256:… ») : elle prouve
                            // que le fichier reçu est bien celui qui a été publié, octet pour octet.
                            rel.Sha256 = a.TryGetProperty("digest", out dg) && dg.ValueKind == JsonValueKind.String
                                ? MajLogique.Sha256DuDigest(dg.GetString()) : null;
                        }
                    string adresse;
                    if (rel.AssetName != null && signatures.TryGetValue(rel.AssetName, out adresse)) rel.UrlSignature = adresse;
                    return rel;
                }
            }
            catch { return null; }
        }

        private static string BetaPath { get { return AppPaths.File("bt-update-beta.txt"); } }

        /// <summary>Canal bêta : proposer aussi les préversions publiées sur GitHub. Coupé par défaut.</summary>
        public static bool CanalBeta
        {
            get { try { return File.Exists(BetaPath) && File.ReadAllText(BetaPath).Trim() == "1"; } catch { return false; } }
            set { try { if (value) File.WriteAllText(BetaPath, "1"); else if (File.Exists(BetaPath)) File.Delete(BetaPath); } catch { } }
        }

        private static string AutoPath { get { return AppPaths.File("bt-update-auto.txt"); } }

        /// <summary>Installation automatique des mises à jour (voir MajAuto). Coupée par défaut :
        /// sans cette option, rien n'est téléchargé ni installé sans un clic.</summary>
        public static bool Auto
        {
            get { try { return File.Exists(AutoPath) && File.ReadAllText(AutoPath).Trim() == "1"; } catch { return false; } }
            set { try { if (value) File.WriteAllText(AutoPath, "1"); else if (File.Exists(AutoPath)) File.Delete(AutoPath); } catch { } }
        }

        private static string FondPath { get { return AppPaths.File("bt-update-fond.txt"); } }

        /// <summary>Télécharger une nouvelle version en arrière-plan ; l'installation attend toujours un clic. Coupé par défaut.</summary>
        public static bool EnFond
        {
            get { try { return File.Exists(FondPath) && File.ReadAllText(FondPath).Trim() == "1"; } catch { return false; } }
            set { try { if (value) File.WriteAllText(FondPath, "1"); else if (File.Exists(FondPath)) File.Delete(FondPath); } catch { } }   // relu par la page, qui montre l'état réel
        }

        private static string JeuPath { get { return AppPaths.File("bt-update-jeu.txt"); } }

        /// <summary>Attendre la fin de la partie avant tout téléchargement en arrière-plan. Actif par défaut ; l'installation,
        /// elle, n'a jamais lieu pendant une partie, option ou pas.</summary>
        public static bool ReportEnJeu
        {
            get { try { return !File.Exists(JeuPath) || File.ReadAllText(JeuPath).Trim() != "0"; } catch { return true; } }
            set { try { if (!value) File.WriteAllText(JeuPath, "0"); else if (File.Exists(JeuPath)) File.Delete(JeuPath); } catch { } }   // idem
        }

        /// <summary>Lit la LISTE des releases GitHub et garde la plus récente, préversions comprises
        /// (jamais un brouillon). PUR.</summary>
        public static Release ParseReleaseBeta(string json)
        {
            try
            {
                if (string.IsNullOrEmpty(json)) return null;
                using (var d = JsonDocument.Parse(json))
                {
                    if (d.RootElement.ValueKind != JsonValueKind.Array) return null;
                    var rels = new List<Release>();
                    var pre = new List<bool>();
                    var bro = new List<bool>();
                    foreach (JsonElement e in d.RootElement.EnumerateArray())
                    {
                        if (e.ValueKind != JsonValueKind.Object) continue;
                        Release r = ParseRelease(e.GetRawText());
                        if (r == null) continue;
                        JsonElement p, b;
                        rels.Add(r);
                        pre.Add(e.TryGetProperty("prerelease", out p) && p.ValueKind == JsonValueKind.True);
                        bro.Add(e.TryGetProperty("draft", out b) && b.ValueKind == JsonValueKind.True);
                    }
                    var vs = new Version[rels.Count];
                    for (int i = 0; i < vs.Length; i++) vs[i] = rels[i].AssetUrl != null ? rels[i].Ver : null;   // sans installateur : rien à proposer
                    int k = MajLogique.ChoisitRelease(vs, pre.ToArray(), bro.ToArray(), true);
                    return k < 0 ? null : rels[k];
                }
            }
            catch { return null; }
        }

        /// <summary>Dans la liste des releases GitHub, la version à laquelle revenir : la plus récente des anciennes, avec installateur et empreinte. PUR.</summary>
        public static Release ParseReleaseAvant(string json, Version courante)
        {
            try
            {
                using (var d = JsonDocument.Parse(json))
                {
                    var rels = new List<Release>();
                    var ecartees = new List<bool>();
                    foreach (JsonElement e in d.RootElement.EnumerateArray())
                    {
                        JsonElement p, b;
                        rels.Add(ParseRelease(e.GetRawText()));
                        ecartees.Add((e.TryGetProperty("prerelease", out p) && p.ValueKind == JsonValueKind.True) || (e.TryGetProperty("draft", out b) && b.ValueKind == JsonValueKind.True));
                    }
                    int k = MajLogique.ChoisitAvant(rels.ConvertAll(r => r != null && r.AssetUrl != null && r.Sha256 != null ? r.Ver : null).ToArray(), ecartees.ToArray(), courante);
                    return k < 0 ? null : rels[k];
                }
            }
            catch { return null; }   // liste illisible : aucun retour proposé
        }

        /// <summary>Version publiée juste avant celle-ci, ou null. Une panne ne se montre pas : le bouton « Revenir » manque, c'est tout.</summary>
        public static Release ChercheAvant()
        {
            if (!string.IsNullOrEmpty(ManifestUrl)) return null;   // le manifeste la donne lui-même (« previous »)
            foreach (string repo in RepoOverride != null ? new[] { RepoOverride } : DefaultRepos)
            {
                byte[] b = Lit("https://api.github.com/repos/" + repo + "/releases?per_page=20", 4 * 1048576);
                Release r = b == null ? null : ParseReleaseAvant(System.Text.Encoding.UTF8.GetString(b), CurrentVersion());
                if (r != null) return r;
            }
            return null;
        }

        // ------------------------------------------------------------------ habillage de la version (release-pack.json)
        internal const int TaillePack = 8192;
        private const int TailleImage = 614400, TailleVideo = 819200;   // mêmes plafonds que validate-release-pack.mjs

        /// <summary>Petit fichier lu en mémoire ; null s'il manque, s'il est trop long ou si l'adresse n'est pas de confiance.</summary>
        private static byte[] Lit(string url, int max)
        {
            if (!IsTrustedUrl(url, ManifestUrl)) return null;
            try
            {
                using (var h = Http())
                {
                    h.MaxResponseContentBufferSize = max;   // au-delà, HttpClient refuse : rien n'est gardé
                    using (var resp = h.GetAsync(url).Result)
                    {
                        byte[] b = resp.IsSuccessStatusCode ? resp.Content.ReadAsByteArrayAsync().Result : null;
                        return b == null || b.Length == 0 || b.Length > max ? null : b;
                    }
                }
            }
            catch { return null; }   // l'habillage est un décor : sans lui, la page a le sien
        }

        /// <summary>Contenu de release-pack.json, tel que publié. La page le contrôle avant de s'en servir.</summary>
        public static string LitPack(Release rel)
        {
            if (rel == null || rel.Pack != null) return rel == null ? null : rel.Pack;
            byte[] b = string.IsNullOrEmpty(rel.UrlPack) ? null : Lit(rel.UrlPack, TaillePack);
            return b == null ? null : System.Text.Encoding.UTF8.GetString(b).TrimStart('\uFEFF');
        }

        /// <summary>Image ou vidéo citée par l'habillage ; null si le champ manque ou si le fichier n'est pas permis.</summary>
        public static byte[] LitMedia(string pack, string champ, out string type)
        {
            type = null;
            try
            {
                using (var d = JsonDocument.Parse(pack))
                {
                    string url = d.RootElement.GetProperty("media").GetProperty(champ).GetString();
                    type = InterfaceWeb.TypeMedia(url);
                    return type == null ? null : Lit(url, type == "video/webm" ? TailleVideo : TailleImage);
                }
            }
            catch { return null; }   // pas de média : la page dessine son propre décor
        }

        /// <summary>Harnais : remplace le réseau. Jamais renseigné dans l'application livrée.</summary>
        internal static Func<HttpMessageHandler> TransportPourTest;

        private static HttpClient Http()
        {
            HttpClient h = TransportPourTest != null ? new HttpClient(TransportPourTest()) : new HttpClient();
            h.Timeout = TimeSpan.FromSeconds(20);
            h.DefaultRequestHeaders.Add("User-Agent", "ONYX-Updater");
            h.DefaultRequestHeaders.Add("Accept", "application/vnd.github+json");
            // Jeton LOCAL uniquement (jamais embarqué dans l'app distribuée) : lecture d'un dépôt privé.
            try
            {
                string t = LocalToken;
                if (!string.IsNullOrEmpty(t)) h.DefaultRequestHeaders.Add("Authorization", "Bearer " + t);
            }
            catch { }
            return h;
        }

        public static Version CurrentVersion()
        {
            try { return typeof(Updater).Assembly.GetName().Version; }
            catch { return null; }
        }

        /// <summary>Cherche une nouvelle version. Ordre : 1) ton MANIFESTE personnel s'il est
        /// configuré (marche même avec un dépôt de code privé) ; 2) le dépôt public de distribution ;
        /// 3) le dépôt principal. 'status' explique toujours ce qui s'est passé.</summary>
        public static Release Check(out string status) { MajEtat.Code code; return Check(out status, out code); }

        public static Release Check(out string status, out MajEtat.Code code)
        {
            status = "";
            code = MajEtat.Code.Aucun;

            // 1) Manifeste personnel : la voie recommandée quand le code reste privé.
            string manifest = ManifestUrl;
            if (!string.IsNullOrEmpty(manifest))
            {
                try
                {
                    using (var h = Http())
                    using (var resp = h.GetAsync(manifest).Result)
                    {
                        if (resp.IsSuccessStatusCode)
                        {
                            var rel = ParseManifest(resp.Content.ReadAsStringAsync().Result);
                            if (rel != null) return rel;
                            code = MajEtat.Code.Absente;
                            status = "Ton manifeste de mise à jour est illisible (JSON attendu : version, notes, url, size).";
                            return null;
                        }
                        code = MajEtat.CodeHttp((int)resp.StatusCode);
                        status = "Ton manifeste de mise à jour a répondu « " + (int)resp.StatusCode + " » (" + manifest + ").";
                        return null;
                    }
                }
                catch (Exception ex)
                {
                    code = CodeDe(ex);
                    status = "Manifeste de mise à jour injoignable (" + ex.GetType().Name + ").";
                    return null;
                }
            }

            // 2-3) Releases GitHub : dépôt forcé, sinon distribution publique puis dépôt principal.
            // Canal bêta : la liste complète, pour voir aussi les préversions (« latest » les ignore).
            string[] repos = RepoOverride != null ? new[] { RepoOverride } : DefaultRepos;
            bool sawPrivate = false, sawRate = false, panne = false, beta = CanalBeta;
            foreach (var repo in repos)
            {
                try
                {
                    using (var h = Http())
                    using (var resp = h.GetAsync("https://api.github.com/repos/" + repo + (beta ? "/releases?per_page=20" : "/releases/latest")).Result)
                    {
                        int http = (int)resp.StatusCode;
                        if (http == 404) { sawPrivate = true; continue; }        // privé, inexistant, ou sans release
                        if (http == 401) { sawPrivate = true; continue; }        // jeton invalide/expiré
                        if (http == 403 || http == 429) { sawRate = true; continue; }
                        if (http == 407) { code = MajEtat.Code.Proxy; status = MajEtat.Message(code); return null; }
                        if (!resp.IsSuccessStatusCode) { panne = true; continue; }
                        string json = resp.Content.ReadAsStringAsync().Result;
                        var rel = beta ? ParseReleaseBeta(json) : ParseRelease(json);
                        if (rel != null && rel.Ver != null) return rel;
                        if (beta) sawPrivate = true;   // liste vide : aucune release publiée
                    }
                }
                catch (Exception ex)
                {
                    code = CodeDe(ex);
                    status = "Impossible de joindre le serveur des mises à jour (" + ex.GetType().Name + "). "
                           + "Vérifie ta connexion — ONYX continue de fonctionner normalement.";
                    return null;
                }
            }

            code = sawRate ? MajEtat.Code.Limite : panne ? MajEtat.Code.Serveur : MajEtat.Code.Absente;
            if (sawRate) status = "GitHub limite temporairement les requêtes (trop de vérifications). Réessaie dans une heure.";
            else if (sawPrivate)
                status = "Aucune version publiée n'est visible : le dépôt est privé, ou aucune Release n'existe encore.\n"
                       + "Deux façons de faire marcher la mise à jour SANS ouvrir ton code :\n"
                       + "  • publier les versions dans un dépôt public séparé (par défaut : « "
                       + DefaultRepos[0] + " ») — le code reste privé, seule l'installation est publique ;\n"
                       + "  • ou héberger un petit manifeste JSON où tu veux et mettre son adresse dans "
                       + "« bt-update-url.txt » (version, notes, url, size).";
            else status = "Aucune information de mise à jour n'a pu être obtenue.";
            return null;
        }

        /// <summary>Cause d'une panne : proxy, disque plein, sinon la connexion.</summary>
        private static MajEtat.Code CodeDe(Exception ex)
        {
            var groupe = ex as AggregateException;
            for (Exception e = groupe != null ? groupe.GetBaseException() : ex; e != null; e = e.InnerException)
            {
                var h = e as HttpRequestException;
                if (h != null && (h.HttpRequestError == HttpRequestError.ProxyTunnelError || h.StatusCode == System.Net.HttpStatusCode.ProxyAuthenticationRequired)) return MajEtat.Code.Proxy;
                if (e is IOException && ((e.HResult & 0xFFFF) == 112 || (e.HResult & 0xFFFF) == 39)) return MajEtat.Code.Espace;   // ERROR_DISK_FULL, ERROR_HANDLE_DISK_FULL
            }
            return MajEtat.Code.Reseau;
        }

        /// <summary>La version et l'empreinte annoncées sont-elles signées par la clé d'ONYX ? Contrôlé avant de télécharger :
        /// la signature couvre l'empreinte, et l'empreinte est recalculée sur le fichier reçu.</summary>
        private static MajEtat.Code ControleSignature(Release rel, System.Threading.CancellationToken annulation)
        {
            if (!SignatureMaj.Exigee) return MajEtat.Code.Aucun;
            string signature = rel.Signature;
            if (string.IsNullOrEmpty(signature))
            {
                if (!IsTrustedUrl(rel.UrlSignature, ManifestUrl)) return MajEtat.Code.Signature;
                try
                {
                    using (var h = Http())
                    using (var resp = h.GetAsync(rel.UrlSignature, annulation).Result)
                    {
                        if (!resp.IsSuccessStatusCode) return MajEtat.CodeHttp((int)resp.StatusCode);
                        signature = resp.Content.ReadAsStringAsync(annulation).Result;
                    }
                }
                catch (Exception ex) { return CodeDe(ex); }
            }
            return SignatureMaj.Valide(rel.Tag, rel.Sha256, signature, SignatureMaj.ClePublique) ? MajEtat.Code.Aucun : MajEtat.Code.Signature;
        }

        /// <summary>Texte affiché à l'utilisateur. PUR → testable.</summary>
        public static string Describe(Version current, Release rel, string status)
        {
            if (rel == null) return "🔄 " + (string.IsNullOrEmpty(status) ? "Rien à signaler." : status);
            string cur = current == null ? "?" : current.Major + "." + current.Minor.ToString("00");
            string neu = rel.Ver.Major + "." + rel.Ver.Minor.ToString("00");
            if (!IsNewer(current, rel.Ver))
                return "✅ ONYX est à jour (version " + cur + "). La dernière version publiée est la " + neu + ".";
            var sb = new System.Text.StringBuilder();
            sb.Append("🔄 Une nouvelle version est disponible : ").Append(neu).Append("  (tu as la ").Append(cur).Append(")\n");
            if (!string.IsNullOrEmpty(rel.Notes))
            {
                string n = rel.Notes.Replace("\r", "");
                if (n.Length > 900) n = n.Substring(0, 900) + "…";
                sb.Append('\n').Append(n).Append('\n');
            }
            if (rel.AssetUrl == null)
                sb.Append("\n⚠️ Cette version n'a pas de programme d'installation attaché : télécharge-la depuis GitHub.");
            else if (!IsTrustedUrl(rel.AssetUrl, ManifestUrl))
                sb.Append("\n⚠️ Le lien de téléchargement ne vient pas de GitHub : je REFUSE de le lancer.");
            else
                sb.Append("\nLe bouton télécharge l'installateur officiel (").Append(SteamGames.Human(rel.Size))
                  .Append("), puis le lance. Tes réglages, ta mémoire et ton journal sont CONSERVÉS.");
            return sb.ToString();
        }

        /// <summary>Télécharge l'installateur dans le dossier temporaire. Chemin, ou null.</summary>
        public static string Download(Release rel, Action<string, int> log)
        {
            int dernier = -1;
            string erreur;
            return Download(rel, (fait, total) =>
            {
                if (log == null || total <= 0) return;
                int pct = (int)(fait * 100 / total);
                if (pct != dernier && pct % 5 == 0) { dernier = pct; log("Téléchargement… " + pct + " %", 0); }
            }, System.Threading.CancellationToken.None, out erreur);
        }

        /// <summary>
        /// Télécharge l'installateur dans %TEMP%\ONYX-maj. Le fichier est écrit sous « .part » et ne
        /// prend son vrai nom qu'une fois la taille ET l'empreinte SHA256 vérifiées : un fichier
        /// tronqué ou altéré n'est jamais lancé, et ne reste pas sur le disque.
        /// Renvoie le chemin, ou null avec la raison dans 'erreur' (vide si annulé).
        /// </summary>
        public static string Download(Release rel, Action<long, long> progression,
                                      System.Threading.CancellationToken annulation, out string erreur)
        {
            MajEtat.Code code;
            string f = Download(rel, progression, annulation, null, out erreur, out code);
            if (f == null && code == MajEtat.Code.Annule) EffaceDebut(rel);   // ici, personne ne reprendra
            return f;
        }

        private static string Destination(Release rel)
        {
            string nom = Path.GetFileName(rel.AssetName ?? "");
            return Path.Combine(Path.GetTempPath(), MajLogique.DossierMaj, string.IsNullOrEmpty(nom) ? "ONYX-Setup.exe" : nom);
        }

        /// <summary>Octets déjà reçus de CE fichier (pause, connexion coupée) ; 0 s'il faut tout reprendre.</summary>
        public static long DejaRecu(Release rel)
        {
            try
            {
                string part = Destination(rel) + ".part", marque = part + ".sha256";
                return File.Exists(part) && File.Exists(marque) ? MajLogique.Reprise(new FileInfo(part).Length, File.ReadAllText(marque).Trim(), rel.Sha256, rel.Size) : 0;
            }
            catch { return 0; }   // illisible : on retélécharge tout
        }

        public static void EffaceDebut(Release rel)
        {
            if (rel == null) return;
            SupprimeSansErreur(Destination(rel) + ".part");
            SupprimeSansErreur(Destination(rel) + ".part.sha256");
        }

        /// <summary>Place libre là où la mise à jour est téléchargée ; null si elle est illisible.</summary>
        public static long? PlaceLibre()
        {
            try { return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(Path.GetTempPath()))).AvailableFreeSpace; }
            catch { return null; }   // inconnue : rien d'affiché
        }

        /// <summary>Idem ; « controle » est appelée quand le fichier est reçu et que son contrôle commence, « code » dit la cause d'un échec.</summary>
        public static string Download(Release rel, Action<long, long> progression, System.Threading.CancellationToken annulation,
                                      Action controle, out string erreur, out MajEtat.Code code)
        {
            code = MajEtat.Code.Lien;
            erreur = MajEtat.Message(code);
            if (rel == null || !IsTrustedUrl(rel.AssetUrl, ManifestUrl)) return null;
            // Sans empreinte, rien ne dit si le fichier reçu est le bon : il serait lancé en administrateur sur parole.
            if (string.IsNullOrEmpty(rel.Sha256))
            {
                code = MajEtat.Code.Empreinte;
                erreur = "Cette version est publiée sans empreinte SHA-256 : son contenu ne peut pas être vérifié, rien n'a été téléchargé.";
                return null;
            }
            code = ControleSignature(rel, annulation);
            if (code != MajEtat.Code.Aucun) { erreur = annulation.IsCancellationRequested ? "" : MajEtat.Message(code); return null; }
            string part = null;
            try
            {
                string dest = Destination(rel);
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                // Déjà téléchargé et intact (mise à jour reportée, ou préparée par l'installation
                // automatique) : on ne retélécharge pas.
                if (File.Exists(dest))
                {
                    long present = new FileInfo(dest).Length;
                    if ((rel.Size <= 0 || present == rel.Size) && MajLogique.EmpreinteOk(dest, rel.Sha256))
                    {
                        if (progression != null) progression(present, present);
                        erreur = "";
                        return dest;
                    }
                }
                // La place est contrôlée AVANT : un disque plein en cours de route laisse un fichier
                // tronqué, ou pire une installation à moitié posée.
                long libre = PlaceLibre() ?? -1;
                if (!MajLogique.EspaceSuffisant(libre, rel.Size))
                {
                    code = MajEtat.Code.Espace;
                    erreur = MajLogique.TexteEspace(libre, rel.Size);
                    return null;
                }
                part = dest + ".part";
                long total = rel.Size, debut = DejaRecu(rel);
                if (debut == 0) File.WriteAllText(part + ".sha256", rel.Sha256);   // dit de quel fichier ce début est le début
                using (var h = Http())
                using (var demande = new HttpRequestMessage(HttpMethod.Get, rel.AssetUrl))
                {
                    h.Timeout = System.Threading.Timeout.InfiniteTimeSpan;   // 58 Mo sur une connexion lente : pas de coupure à 20 s
                    if (debut > 0) demande.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(debut, null);
                    using (var resp = h.SendAsync(demande, HttpCompletionOption.ResponseHeadersRead, annulation).Result)
                    {
                        // Le serveur ne sait pas reprendre, ou répond un autre morceau : on repart du premier octet.
                        var plage = resp.Content.Headers.ContentRange;
                        bool suite = debut > 0 && resp.StatusCode == System.Net.HttpStatusCode.PartialContent && plage != null && plage.From == debut;
                        if (debut > 0 && !suite && resp.StatusCode != System.Net.HttpStatusCode.OK && (int)resp.StatusCode < 500) EffaceDebut(rel);
                        if (!suite && resp.StatusCode == System.Net.HttpStatusCode.PartialContent) { code = MajEtat.Code.Incomplet; erreur = MajEtat.Message(code); return null; }
                        if (!resp.IsSuccessStatusCode)
                        {
                            code = MajEtat.CodeHttp((int)resp.StatusCode);
                            erreur = "Le serveur a répondu « " + (int)resp.StatusCode + " » : rien n'a été téléchargé.";
                            return null;
                        }
                        if (total <= 0 && resp.Content.Headers.ContentLength.HasValue) total = resp.Content.Headers.ContentLength.Value;
                        using (var src = resp.Content.ReadAsStreamAsync(annulation).Result)
                        using (var dst = new FileStream(part, suite ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None))
                        {
                            byte[] buf = new byte[131072];
                            long fait = suite ? debut : 0; int n;
                            var montre = System.Diagnostics.Stopwatch.StartNew();
                            while ((n = src.ReadAsync(buf, 0, buf.Length, annulation).Result) > 0)
                            {
                                dst.Write(buf, 0, n);
                                fait += n;
                                if (progression != null && montre.ElapsedMilliseconds >= 100)
                                {
                                    montre.Restart();
                                    progression(fait, total);
                                }
                            }
                            if (progression != null) progression(fait, total);
                        }
                    }
                }
                if (controle != null) controle();
                var fi = new FileInfo(part);
                if (!fi.Exists || fi.Length < 1024 || (rel.Size > 0 && fi.Length != rel.Size))
                {
                    code = MajEtat.Code.Incomplet;
                    erreur = MajEtat.Message(code);
                    EffaceDebut(rel);
                    return null;
                }
                if (!MajLogique.EmpreinteOk(part, rel.Sha256))
                {
                    code = MajEtat.Code.Empreinte;
                    erreur = "Le fichier reçu ne correspond pas à celui qui a été publié (empreinte SHA256 différente) : "
                           + "il a été supprimé, rien n'a été installé.";
                    EffaceDebut(rel);
                    return null;
                }
                SupprimeSansErreur(dest);
                File.Move(part, dest);
                SupprimeSansErreur(part + ".sha256");
                erreur = "";
                return dest;
            }
            catch (Exception ex)
            {
                bool annule = annulation.IsCancellationRequested;
                code = annule ? MajEtat.Code.Annule : CodeDe(ex);
                // Pause ou connexion coupée : les octets reçus servent à la reprise, et l'empreinte du fichier entier tranchera.
                if (part != null && !annule && code != MajEtat.Code.Reseau) EffaceDebut(rel);
                erreur = annule ? "" : code != MajEtat.Code.Reseau ? MajEtat.Message(code) : "Le téléchargement a échoué (" + (ex.InnerException ?? ex).GetType().Name
                                      + ") : vérifie ta connexion. Rien n'a été installé.";
                return null;
            }
        }

        /// <summary>
        /// Lance l'installateur téléchargé. Le fichier est rouvert SANS partage en écriture, son
        /// empreinte est recalculée, et il reste tenu jusqu'au démarrage : entre le contrôle et le
        /// lancement, aucun programme ne peut le remplacer (ONYX tourne en administrateur, le
        /// dossier temporaire est ouvert en écriture à tout ce qui tourne sur la session).
        /// « avantLancement » n'est appelée que si le fichier est le bon, juste avant de le démarrer
        /// (ONYX y lâche son verrou d'instance unique : un fichier refusé ne le lui fait pas perdre).
        /// null si c'est parti, sinon la raison.
        /// </summary>
        public static string LanceControle(string fichier, string sha256, string args, Action avantLancement = null)
        {
            try
            {
                if (string.IsNullOrEmpty(sha256)) return "le fichier n'a pas d'empreinte publiée, il n'a pas été lancé";
                using (var fs = new FileStream(fichier, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (!string.Equals(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(fs)), sha256.Trim(), StringComparison.OrdinalIgnoreCase))
                        return "le fichier a changé depuis son contrôle, il n'a pas été lancé";
                    if (avantLancement != null) avantLancement();
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(fichier, args ?? "") { UseShellExecute = true });
                }
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }

        private static void SupprimeSansErreur(string chemin)
        {
            try { if (!string.IsNullOrEmpty(chemin) && File.Exists(chemin)) File.Delete(chemin); } catch { }
        }

        // Vérification discrète, toutes les 6 heures au plus (voir MajLogique.Intervalle).
        private static string StampPath { get { return AppPaths.File("bt-update-check.txt"); } }

        /// <summary>
        /// La vérification du jour a-t-elle déjà eu lieu ? LECTURE SEULE.
        ///
        /// Elle marquait le jour comme fait AVANT que la vérification n'ait lieu. Or ONYX démarre
        /// 30 secondes après l'ouverture de session : le Wi-Fi n'est pas toujours connecté, et
        /// l'appel à GitHub échoue. Le jour était pourtant consommé — aucune nouvelle tentative
        /// avant le lendemain, et la mise à jour restait invisible.
        ///
        /// C'est le même piège que pour la présence Discord : le démarrage automatique a déplacé
        /// le moment où le code s'exécute, et ce qui marchait au lancement manuel ne marche plus.
        ///
        /// Le marquage est donc séparé — voir MarqueVerifie, appelé seulement en cas de succès.
        /// </summary>
        public static bool VerificationDue()
        {
            try { return MajLogique.EstDue(File.Exists(StampPath) ? File.ReadAllText(StampPath) : null, DateTime.Now); }
            catch { return false; }
        }

        /// <summary>« 2027-01-02 14:05 » de la dernière vérification réussie, ou null.</summary>
        public static string DerniereVerification()
        {
            try { return File.Exists(StampPath) ? File.ReadAllText(StampPath).Trim() : null; }
            catch { return null; }   // illisible : « jamais », la page n'invente pas de date
        }

        /// <summary>À appeler UNIQUEMENT quand la vérification a réellement abouti.</summary>
        public static void MarqueVerifie()
        {
            try { File.WriteAllText(StampPath, MajLogique.Horodatage(DateTime.Now)); }
            catch { }
        }
    }
}
