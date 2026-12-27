using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace BTOptimizer
{
    internal enum FonctionPro { PresetEsport, PresetBenchmark, Preuve, ProfilsJeu, ModeJeuAuto, Competition, Overclock, Reapplication }

    /// <summary>
    /// Offre Pro, partie PURE : qui a droit à quoi, et comment lire les réponses du vendeur (Polar).
    ///
    /// Trois règles :
    ///  · « Rétablir » n'est jamais réservé : aucune fonction de retour en arrière n'est dans la liste ;
    ///  · tant que la vente n'est pas configurée, tout reste ouvert : personne ne pourrait acheter ;
    ///  · un acheteur ne perd la Pro que sur une date de fin ou un refus EXPLICITE du vendeur. Une panne, un
    ///    portail Wi-Fi ou la fermeture du vendeur ne la retirent pas.
    /// </summary>
    internal static class OffrePro
    {
        public const string PrixAn = "29 €", PrixVie = "59 €";
        public const int JoursEntreVerifications = 14;

        /// <summary>Informations publiques du vendeur (config/monetisation.json) : aucun secret.</summary>
        public sealed class Vente
        {
            public string OrganizationId { get; set; }
            public string YearlyUrl { get; set; }
            public string LifetimeUrl { get; set; }
            public string PortalUrl { get; set; }
            /// <summary>Parrainage : code de réduction créé chez le vendeur, et sa remise telle qu'affichée (« 10 % »). Vides = pas de remise.</summary>
            public string ReferralCode { get; set; }
            public string ReferralLabel { get; set; }
        }

        public sealed class Licence
        {
            public string Cle { get; set; }
            public string Activation { get; set; }
            public DateTime VerifieUtc { get; set; }
            public DateTime? ExpireUtc { get; set; }
            public bool Refusee { get; set; }
        }

        public enum Statut { VenteFermee, Gratuit, Active, Expiree, Refusee }
        public enum Verdict { Injoignable, Accepte, Refuse }
        public sealed class Reponse
        {
            public Verdict Verdict;
            public string Activation, Message;
            public DateTime? ExpireUtc;
        }

        // ------------------------------------------------------------------ droits

        public static bool EnVente(Vente v)
        {
            Guid g;
            return v != null && Guid.TryParseExact(v.OrganizationId, "D", out g) && LienVendeur(v.YearlyUrl) && LienVendeur(v.LifetimeUrl);
        }

        /// <summary>Un lien d'achat ne mène que chez le vendeur : une faute de frappe ne doit pas envoyer un acheteur ailleurs.</summary>
        public static bool LienVendeur(string url)
        {
            if (!Monetisation.PublicHttps(url)) return false;
            string h = new Uri(url).Host;
            return h.Equals("polar.sh", StringComparison.OrdinalIgnoreCase) || h.EndsWith(".polar.sh", StringComparison.OrdinalIgnoreCase);
        }

        public static Statut Juge(Vente v, Licence l, DateTime maintenantUtc)
        {
            if (!EnVente(v)) return Statut.VenteFermee;
            if (l == null || string.IsNullOrEmpty(l.Cle) || string.IsNullOrEmpty(l.Activation)) return Statut.Gratuit;
            // Horloge reculée : le temps ne peut pas être antérieur à la dernière vérification.
            DateTime m = maintenantUtc > l.VerifieUtc ? maintenantUtc : l.VerifieUtc;
            if (l.ExpireUtc.HasValue && m >= l.ExpireUtc.Value) return Statut.Expiree;
            return l.Refusee ? Statut.Refusee : Statut.Active;
        }

        public static bool Permis(Statut s) { return s == Statut.Active || s == Statut.VenteFermee; }

        /// <summary>Une clé est revérifiée au plus tous les 14 jours (remboursement, renouvellement). Sans clé : jamais de connexion.</summary>
        public static bool ARevoir(Vente v, Licence l, DateTime maintenantUtc)
        {
            return EnVente(v) && l != null && !string.IsNullOrEmpty(l.Cle) && !string.IsNullOrEmpty(l.Activation)
                && (maintenantUtc - l.VerifieUtc).TotalDays >= JoursEntreVerifications;
        }

        /// <summary>Réglages du catalogue qui SONT une fonction Pro. Tous les autres restent gratuits à l'unité.</summary>
        private static readonly HashSet<string> _reglages = new HashSet<string>(StringComparer.Ordinal) { "profils_jeux_auto" };
        public static bool ReglagePro(string id) { return id != null && _reglages.Contains(id); }

        /// <summary>
        /// Sélection automatique (Auto, vue Simple, premier lancement) : en gratuit, elle s'arrête aux réglages
        /// recommandés au lieu de se fermer. Le nouveau venu garde un bouton qui marche, l'eSport reste Pro.
        /// </summary>
        public static HashSet<string> Ouverts(HashSet<string> ids, ICollection<string> recommandes, bool permis)
        {
            return permis ? ids : new HashSet<string>(ids.Where(id => recommandes.Contains(id) && !ReglagePro(id)));
        }

        /// <summary>Vrai si un profil de jeu est ajouté ou changé. Retirer ou désactiver un profil reste libre.</summary>
        public static bool AjouteProfil(IDictionary<string, Tuple<string, long>> avant, IDictionary<string, Tuple<string, long>> apres)
        {
            Tuple<string, long> a;
            return apres.Any(p => p.Value.Item1 != "Disabled" && !(avant.TryGetValue(p.Key, out a) && a.Equals(p.Value)));
        }

        /// <summary>Fonction Pro visée par « -apply &lt;mode&gt; », ou null si le mode est libre. Un mode inconnu relit le profil enregistré.</summary>
        public static FonctionPro? ModeCli(string mode)
        {
            if (mode == "reco" || mode.StartsWith("ids", StringComparison.Ordinal)) return null;
            return mode == "esport" ? FonctionPro.PresetEsport : mode == "all" ? FonctionPro.PresetBenchmark : FonctionPro.Reapplication;
        }

        public static string Nom(FonctionPro f)
        {
            switch (f)
            {
                case FonctionPro.PresetEsport: return "Le préréglage eSport";
                case FonctionPro.PresetBenchmark: return "Le préréglage Benchmark";
                case FonctionPro.Preuve: return "L'optimisation prouvée, lot par lot";
                case FonctionPro.ProfilsJeu: return "Le profil automatique par jeu";
                case FonctionPro.ModeJeuAuto: return "Le mode jeu automatique";
                case FonctionPro.Competition: return "Le mode Compétition";
                case FonctionPro.Overclock: return "L'overclocking";
                default: return "La remise en place des réglages annulés par Windows";
            }
        }

        public static string Phrase(Statut s, Licence l)
        {
            switch (s)
            {
                case Statut.VenteFermee: return "La vente n'est pas encore ouverte : toutes les fonctions sont accessibles.";
                case Statut.Active:
                    return l != null && l.ExpireUtc.HasValue ? "ONYX Pro actif jusqu'au " + Jour(l.ExpireUtc.Value) + "." : "ONYX Pro actif sur ce PC.";
                case Statut.Expiree:
                    return "Ta clé a pris fin" + (l != null && l.ExpireUtc.HasValue ? " le " + Jour(l.ExpireUtc.Value) : "")
                        + ". Les réglages déjà posés restent en place, et « Rétablir » fonctionne toujours.";
                case Statut.Refusee:
                    return "Le vendeur a désactivé cette clé (remboursement ou fin de l'offre). « Rétablir » fonctionne toujours.";
                default: return "Version gratuite.";
            }
        }

        private static string Jour(DateTime utc) { return utc.ToLocalTime().ToString("dd/MM/yyyy", CultureInfo.InvariantCulture); }

        // ------------------------------------------------------------------ clé saisie

        public static string Normalise(string cle)
        {
            return cle == null ? "" : new string(cle.Where(c => !char.IsWhiteSpace(c) && !char.IsControl(c)).ToArray()).Trim('"', '\'', '«', '»');
        }

        /// <summary>Forme possible d'une clé : évite d'envoyer au vendeur un texte collé par erreur.</summary>
        public static bool Plausible(string cle)
        {
            return cle != null && cle.Length >= 8 && cle.Length <= 200
                && cle.All(c => (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-' || c == '_')
                && cle.Any(char.IsAsciiDigit);
        }

        public static string Masque(string cle)
        {
            return string.IsNullOrEmpty(cle) || cle.Length < 4 ? "" : "••••-" + cle.Substring(cle.Length - 4);
        }

        // ------------------------------------------------------------------ échanges avec Polar
        // https://polar.sh/docs/api-reference/customer-portal/license-keys/activate (et /validate, /deactivate)

        /// <summary>Le libellé aide l'acheteur à reconnaître ses PC dans son espace client : une date, jamais le nom du PC.</summary>
        public static string CorpsActivation(Vente v, string cle, DateTime jour)
        {
            return Objet("key", cle, "organization_id", v.OrganizationId, "label", "PC du " + jour.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture));
        }

        /// <summary>Même corps pour vérifier et pour retirer ce PC.</summary>
        public static string CorpsLicence(Vente v, Licence l)
        {
            return Objet("key", l.Cle, "organization_id", v.OrganizationId, "activation_id", l.Activation);
        }

        private static string Objet(params string[] paires)
        {
            using (var ms = new MemoryStream())
            {
                using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
                {
                    w.WriteStartObject();
                    for (int i = 0; i < paires.Length; i += 2) w.WriteString(paires[i], paires[i + 1]);
                    w.WriteEndObject();
                }
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        private const string MessageInjoignable = "Le vendeur ne répond pas. Vérifie ta connexion, puis réessaie dans quelques minutes.";

        public static Reponse LitActivation(Vente v, string cle, int code, string corps)
        {
            if (code == 200)
                return Analyse(corps, racine =>
                {
                    JsonElement k;
                    string id = Chaine(racine, "id");
                    if (string.IsNullOrEmpty(id) || !racine.TryGetProperty("license_key", out k)) return null;
                    Reponse r = LitCle(v, cle, k);
                    if (r != null) r.Activation = id;
                    return r;
                });
            string erreur = Erreur(corps);
            if (code == 404 && erreur == "ResourceNotFound") return Refus("Cette clé n'existe pas. Recopie-la depuis l'e-mail d'achat.");
            if (code == 403 && erreur == "NotPermitted")
                return Refus("Clé refusée : elle a pris fin, a été désactivée, ou sert déjà sur le nombre de PC prévu. Retire un ancien PC, puis réessaie.");
            if (code == 422) return Refus("Cette clé n'a pas la bonne forme. Recopie-la depuis l'e-mail d'achat.");
            return new Reponse { Message = MessageInjoignable };
        }

        public static Reponse LitValidation(Vente v, Licence l, int code, string corps)
        {
            if (code == 200) return Analyse(corps, racine => LitCle(v, l.Cle, racine));
            // Seul ce couple vaut refus : un 404 quelconque peut venir d'un proxy ou d'une API disparue.
            return code == 404 && Erreur(corps) == "ResourceNotFound" ? Refus("Le vendeur ne reconnaît plus cette clé.") : new Reponse { Message = MessageInjoignable };
        }

        private static Reponse Refus(string m) { return new Reponse { Verdict = Verdict.Refuse, Message = m }; }

        private static Reponse LitCle(Vente v, string cle, JsonElement k)
        {
            if (Chaine(k, "key") != cle || Chaine(k, "status") != "granted"
                || !string.Equals(Chaine(k, "organization_id"), v.OrganizationId, StringComparison.OrdinalIgnoreCase)) return null;
            DateTime? fin = null;
            string texte = Chaine(k, "expires_at");
            if (texte != null)
            {
                DateTimeOffset d;
                if (!DateTimeOffset.TryParse(texte, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out d)) return null;
                fin = d.UtcDateTime;
            }
            return new Reponse { Verdict = Verdict.Accepte, ExpireUtc = fin };
        }

        private static Reponse Analyse(string corps, Func<JsonElement, Reponse> lit)
        {
            Reponse r = null;
            try
            {
                using (JsonDocument d = JsonDocument.Parse(corps ?? ""))
                    if (d.RootElement.ValueKind == JsonValueKind.Object) r = lit(d.RootElement);
            }
            catch (Exception ex) when (ex is JsonException || ex is InvalidOperationException) { }   // page d'un portail Wi-Fi : traitée comme une panne
            return r ?? new Reponse { Message = "Réponse illisible du vendeur. Réessaie dans quelques minutes." };
        }

        private static string Erreur(string corps)
        {
            string e = null;
            Analyse(corps, r => { e = Chaine(r, "error"); return null; });
            return e;
        }

        private static string Chaine(JsonElement o, string nom)
        {
            JsonElement x;
            return o.ValueKind == JsonValueKind.Object && o.TryGetProperty(nom, out x) && x.ValueKind == JsonValueKind.String ? x.GetString() : null;
        }

        /// <summary>Licence après une vérification. Injoignable : inchangée.</summary>
        public static Licence Apres(Licence l, Reponse r, DateTime maintenantUtc)
        {
            if (r.Verdict == Verdict.Injoignable) return l;
            bool ok = r.Verdict == Verdict.Accepte;
            return new Licence { Cle = l.Cle, Activation = l.Activation, VerifieUtc = maintenantUtc, ExpireUtc = ok ? r.ExpireUtc : l.ExpireUtc, Refusee = !ok };
        }

        // ------------------------------------------------------------------ enregistrement

        public static string Texte(Licence l) { return JsonSerializer.Serialize(l); }

        public static Licence Lit(string texte)
        {
            if (string.IsNullOrWhiteSpace(texte)) return null;
            try { return JsonSerializer.Deserialize<Licence>(texte); }
            catch (JsonException) { return null; }
        }
    }
}
