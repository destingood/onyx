using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace BTOptimizer
{
    /// <summary>
    /// Bons plans, Actus et disques dans l'interface web (logique PURE) : gestes que la page peut demander, contenu d'une carte.
    /// La page ne reçoit ni n'envoie jamais d'adresse : chaque carte porte un identifiant, ONYX garde la correspondance.
    /// </summary>
    internal static partial class InterfaceWeb
    {
        public const int PageBonsPlans = 9, PageActus = 10;
        private const int TexteMax = 80, ObjectifMaxCts = 100000;

        /// <summary>Crédits des prix, affichés au pied de la page Bons plans.</summary>
        public static readonly KeyValuePair<string, string>[] SourcesPrix =
        {
            new KeyValuePair<string, string>("Steam", "https://store.steampowered.com"),
            new KeyValuePair<string, string>("GOG", "https://www.gog.com/fr"),
            new KeyValuePair<string, string>("Nintendo eShop", "https://www.nintendo.com/fr-fr/"),
            new KeyValuePair<string, string>("itch.io", "https://itch.io"),
            new KeyValuePair<string, string>("CheapShark", "https://www.cheapshark.com"),
            new KeyValuePair<string, string>("Epic Games Store", "https://store.epicgames.com/fr/"),
            new KeyValuePair<string, string>("GamerPower.com", "https://www.gamerpower.com"),
            new KeyValuePair<string, string>("Battle.net", "https://eu.shop.battle.net/fr-fr"),
        };

        // ------------------------------------------------------------------ images
        /// <summary>Identifiant d'une offre (clé) ou d'une actu (lien) dans la page : 16 chiffres hexadécimaux, sans rien en révéler.</summary>
        public static string IdImage(string cle)
        {
            return Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(cle ?? "")), 0, 8).ToLowerInvariant();
        }

        private static bool EstId(string s) { return s != null && s.Length == 16 && s.All(c => c >= '0' && c <= '9' || c >= 'a' && c <= 'f'); }

        /// <summary>Identifiant de l'image « offre/… » ou « actu/… » demandée ; null pour toute autre adresse.</summary>
        public static string ImageDe(string uri, string genre)
        {
            string r = Ressource(uri), debut = string.Concat("interface/", genre, "/");
            if (r == null || !r.StartsWith(debut, StringComparison.Ordinal) || !r.EndsWith(".jpg", StringComparison.Ordinal)) return null;
            string id = r.Substring(debut.Length, r.Length - debut.Length - 4);
            return EstId(id) ? id : null;
        }

        /// <summary>Médias qu'un habillage de version peut contenir (releasePackSchema.ts).</summary>
        public static readonly string[] MediasDrop = { "heroVideoUrl", "heroPosterUrl", "beforeImageUrl", "afterImageUrl" };

        /// <summary>Champ demandé par « drop/16.37/heroPosterUrl » ; null pour toute autre adresse. L'adresse réelle vient du fichier publié, jamais de la page.</summary>
        public static string MediaDrop(string uri)
        {
            string[] p = (Ressource(uri) ?? "").Split('/');
            return p.Length == 4 && p[1] == "drop" && Array.IndexOf(MediasDrop, p[3]) >= 0 ? p[3] : null;
        }

        /// <summary>Type d'un média d'après son adresse ; null s'il n'est pas permis.</summary>
        public static string TypeMedia(string url)
        {
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u)) return null;
            string c = u.AbsolutePath.ToLowerInvariant();
            return c.EndsWith(".webm", StringComparison.Ordinal) ? "video/webm" : c.EndsWith(".webp", StringComparison.Ordinal) ? "image/webp" : c.EndsWith(".avif", StringComparison.Ordinal) ? "image/avif"
                : c.EndsWith(".png", StringComparison.Ordinal) ? "image/png" : c.EndsWith(".jpg", StringComparison.Ordinal) || c.EndsWith(".jpeg", StringComparison.Ordinal) ? "image/jpeg" : null;
        }

        // ------------------------------------------------------------------ gestes
        /// <summary>« action », « action|valeur » ou « action|valeur|valeur » : découpé si la page a le droit de le demander, null sinon.</summary>
        public static string[] Geste(string cmd, string nom)
        {
            if (string.IsNullOrEmpty(nom) || nom.Length > 120) return null;
            string[] p = nom.StartsWith("cherche|", StringComparison.Ordinal) ? nom.Split(new[] { '|' }, 2) : nom.Split('|');
            bool permis = cmd == "bon-plan" ? BonPlanPermis(p) : cmd == "actu" && ActuPermise(p);
            return permis ? p : null;
        }

        private static bool BonPlanPermis(string[] p)
        {
            switch (p[0])
            {
                case "reessayer": case "verifier": case "installes": case "souhaits": case "souhaits-gog": case "demasquer-tout": case "soutenir": case "partenaire": case "sponsor-masquer":
                    return p.Length == 1;
                case "onglet": return Indice(p, 6);
                case "tranche": return Indice(p, Offres.Tranches.Length);
                case "categorie": return Indice(p, Offres.Categories.Length + 1);
                case "plateforme": return Indice(p, Offres.Plateformes.Length + 1);
                case "tri": return Indice(p, 5);
                case "mode": case "revendeurs": return Indice(p, 2);
                case "source": return Indice(p, SourcesPrix.Length);
                case "cherche": return p.Length == 2 && p[1].Length <= TexteMax;
                case "boutique": return p.Length == 2 && Array.Exists(OffresSources.Boutiques, b => b.Cle == p[1]);
                case "boutiques": return p.Length == 2 && (p[1] == "toutes" || p[1] == "aucune" || p[1] == "officielles");
                case "page": return p.Length == 2 && (p[1] == "prec" || p[1] == "suiv");
                case "favori": case "suivi": case "ouvrir": case "comparer": case "revendeur": case "demasquer": return p.Length == 2 && EstId(p[1]);
                case "masquer": return p.Length == 3 && EstId(p[1]) && (p[2] == "deja" || p[2] == "pas");
                case "objectif":
                    int cts;
                    return p.Length == 3 && EstId(p[1]) && int.TryParse(p[2], NumberStyles.None, CultureInfo.InvariantCulture, out cts) && cts <= ObjectifMaxCts;
                default: return false;
            }
        }

        private static bool ActuPermise(string[] p)
        {
            switch (p[0])
            {
                case "actualiser": return p.Length == 1;
                case "langue": return p.Length == 2 && Array.IndexOf(Actus.Langues, p[1]) >= 0;
                case "ouvrir": case "favori": return p.Length == 2 && EstId(p[1]);
                default: return false;
            }
        }

        private static bool Indice(string[] p, int nombre)
        {
            int i;
            return p.Length == 2 && int.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out i) && i < nombre;
        }

        // ------------------------------------------------------------------ cartes
        public static Dictionary<string, object> CarteOffre(Offre o, bool favori, JeuSuivi suivi, DateTime maintenantUtc, bool affilie, bool revendeur)
        {
            bool urgent;
            string detail = DetailOffre(o, maintenantUtc, out urgent);
            bool objectif = suivi != null && suivi.ObjectifCts > 0;
            return Objet("id", IdImage(o.Cle), "nom", string.IsNullOrWhiteSpace(o.Nom) ? T("Jeu") : o.Nom, "boutique", OffresSources.NomBoutique(o.Source), "source", o.Source,
                "marchand", Marchands.Type(o.Source),
                "prix", o.PrixCts < 0 ? T(o.AVenir ? "À venir" : "Prix à consulter") : T(Offres.PrixDe(o)) + (o.Devise == "USD" && o.PrixCts > 0 ? " US" : ""),
                "gratuit", o.PrixCts == 0, "barre", o.Remise > 0 && o.PrixOrigineCts > 0 ? Offres.PrixOrigineDe(o) : null, "remise", Math.Max(0, o.Remise),
                "detail", detail, "urgent", urgent, "image", o.Image != null || o.SteamAppId > 0, "lien", Offres.LienSur(o.Url), "affilie", affilie, "revendeur", revendeur,
                "favori", favori, "suivable", o.SteamAppId > 0, "suivi", suivi != null, "objectif", objectif ? Offres.Prix(suivi.ObjectifCts) : null, "objectifCts", objectif ? suivi.ObjectifCts : 0,
                "atteint", objectif && o.Devise != "USD" && o.PrixCts >= 0 && o.PrixCts <= suivi.ObjectifCts);
        }

        /// <summary>Joueurs, fin de l'offre, date de sortie ou plateformes : le premier connu. Null si rien ne l'est.</summary>
        private static string DetailOffre(Offre o, DateTime maintenantUtc, out bool urgent)
        {
            urgent = false;
            if (o.Joueurs > 0) return T(Populaires.TexteJoueurs(o.Joueurs));
            if (o.Fin.HasValue)
            {
                TimeSpan reste = o.Fin.Value - maintenantUtc;
                if (reste <= TimeSpan.Zero) return T("Offre terminée");
                urgent = reste < TimeSpan.FromHours(48);
                if (urgent) return T("Encore " + Math.Max(1, (int)Math.Ceiling(reste.TotalHours)) + " h");
                if (reste.TotalDays < 8) return T("Fin dans " + (int)reste.TotalDays + " j");
                return T("Jusqu'au " + o.Fin.Value.ToLocalTime().ToString("dd/MM", CultureInfo.InvariantCulture));
            }
            if (o.Sortie.HasValue)
            {
                string jour = o.Sortie.Value.ToLocalTime().ToString("dd/MM/yy", CultureInfo.InvariantCulture);
                return o.AVenir ? T("Sort le " + jour) : T("Sorti le " + jour);
            }
            return o.Plateformes == null || o.Plateformes.Length == 0 ? null : string.Join(", ", o.Plateformes.Take(2));
        }

        public static Dictionary<string, object> CarteActu(Actu a, bool favori, string jeu, bool installe, DateTime maintenantUtc)
        {
            string age = Actus.Age(a.Date, maintenantUtc);
            return Objet("id", IdImage(a.Lien), "titre", a.Titre, "source", a.Source, "age", age.Length == 0 ? null : T(age),
                "nouveau", a.Date <= maintenantUtc && maintenantUtc - a.Date < TimeSpan.FromHours(6),
                "langue", Actus.LangueDe(a.Source), "theme", Actus.Theme(a.Titre), "jeu", jeu, "installe", installe,
                "image", a.Image != null || a.AppId > 0, "favori", favori, "suivi", a.AppId > 0);
        }

        // ------------------------------------------------------------------ disques
        /// <summary>« SSD NVMe », « HDD »… ; null quand Windows ne dit pas ce que c'est.</summary>
        public static string TypeCourt(int media, int bus)
        {
            if (media == 3) return bus == 7 ? "HDD USB" : "HDD";
            if (media == 4) return bus == 17 ? "SSD NVMe" : bus == 11 ? "SSD SATA" : bus == 7 ? "SSD USB" : "SSD";
            return bus == 7 ? "USB" : null;
        }

        private static readonly string[] Tons = { "ok", "alerte", "erreur" };

        private static object DisqueEnCarte(Disque d)
        {
            int occupe = d.Total <= 0 ? 0 : (int)Math.Round(100.0 * (d.Total - d.Libre) / d.Total);
            double go = d.Libre / 1073741824.0;
            bool to = go >= 1000;
            return Objet("nom", d.Nom, "type", d.Type, "systeme", d.Systeme, "occupe", occupe, "ton", Tons[occupe >= 90 ? 2 : occupe >= 75 ? 1 : 0],
                "valeur", to ? Math.Round(go / 1024, 1) : Math.Round(go), "unite", to ? T(" To").Trim() : T(" Go").Trim(), "total", Taille(d.Total));
        }
    }
}
