using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BTOptimizer
{
    /// <summary>
    /// Ce que l'interface web (dossier interface/) peut demander, et ce qu'ONYX lui montre. PUR : ni registre, ni disque,
    /// ni fenêtre. L'interface demande, C# décide : tout ce qui n'est pas nommé ici est refusé.
    /// Les textes s'écrivent en français et sont traduits à l'envoi.
    /// </summary>
    internal static partial class InterfaceWeb
    {
        /// <summary>« .invalid » n'existe jamais sur Internet : si rien ne répond ici, la demande ne part nulle part.</summary>
        public const string Origine = "https://onyx.invalid/";
        private const int TailleMax = 8192, TailleFichier = 512 * 1024;   // un fichier à enregistrer est plus long qu'un geste
        private const int TailleIa = Copilote.CorpsMax * 2;   // le corps voyage dans un message : chaque guillemet y est doublé

        // ------------------------------------------------------------------ messages
        public sealed class Demande { public int Id; public string Cmd, Nom, Texte; public bool On; public double X, Y, L, H; }

        private static readonly HashSet<string> Commandes = new HashSet<string>
        {
            "pret", "accueil", "plan", "partie", "vue", "mesure", "outil", "bascule", "action", "page", "web", "zone", "voile", "fenetre",
            "pc", "fiches", "optimisations", "reglage", "entretien", "entretenir", "examens", "jeux", "jeu", "jouer", "favori", "options-jeu",
            "bons-plans", "bon-plan", "actus", "actu", "en-jeu", "en-jeu-regle", "visee-seance", "visee-exporte",
            "maj-etat", "maj-geste", "maj-option", "maj-notes", "nouvelles",
        }.Concat(Copilote.Commandes).ToHashSet();

        /// <summary>Actions sans argument. Chacune a son « case » dans InterfaceWebMachine (vérifié par le banc).</summary>
        public static readonly string[] Actions =
        {
            "tout-optimiser", "auto", "recommande", "sur", "esport", "prouver", "competition", "dernier-lot", "tout-retablir",
            "rejouer", "offre", "compte", "annee", "langue", "maj", "mode-jeu", "memoire", "console",
        };

        /// <summary>Interrupteurs de jeu : ils n'existent pas dans « Outils avancés », qui ouvre leur fenêtre de réglage.</summary>
        public static readonly string[] BasculesJeu = { "jeu:viseur", "jeu:compteur", "jeu:couleurs" };

        /// <summary>Interrupteurs du premier lancement, sans place dans « Outils avancés ».</summary>
        public static readonly string[] BasculesMaj = { "maj:notif" };

        public static Demande Lit(string json)
        {
            if (string.IsNullOrEmpty(json) || json.Length > TailleIa) return null;
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(json))
                {
                    JsonElement r = doc.RootElement, v;
                    if (r.ValueKind != JsonValueKind.Object) return null;
                    var d = new Demande();
                    if (!r.TryGetProperty("id", out v) || !v.TryGetInt32(out d.Id) || d.Id <= 0) return null;
                    if (!r.TryGetProperty("cmd", out v) || v.ValueKind != JsonValueKind.String) return null;
                    d.Cmd = v.GetString();
                    if (!Commandes.Contains(d.Cmd) || json.Length > TailleDe(d.Cmd)) return null;
                    if (r.TryGetProperty("nom", out v)) { if (v.ValueKind != JsonValueKind.String) return null; d.Nom = v.GetString(); }
                    if (r.TryGetProperty("texte", out v)) { if (v.ValueKind != JsonValueKind.String) return null; d.Texte = v.GetString(); }
                    if (r.TryGetProperty("on", out v)) { if (v.ValueKind != JsonValueKind.True && v.ValueKind != JsonValueKind.False) return null; d.On = v.GetBoolean(); }
                    if (!Nombre(r, "x", ref d.X) || !Nombre(r, "y", ref d.Y) || !Nombre(r, "l", ref d.L) || !Nombre(r, "h", ref d.H)) return null;
                    return d;
                }
            }
            catch (JsonException) { return null; }
            catch (InvalidOperationException) { return null; }   // « id » n'est pas un nombre
        }

        private static int TailleDe(string cmd)
        {
            return cmd == "copilote-ia" ? TailleIa : cmd == "visee-exporte" || cmd == "copilote-exporte" ? TailleFichier : TailleMax;
        }

        private static bool Nombre(JsonElement r, string nom, ref double valeur)
        {
            JsonElement v;
            if (!r.TryGetProperty(nom, out v)) return true;
            return v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out valeur) && !double.IsNaN(valeur) && Math.Abs(valeur) < 1e6;
        }

        /// <summary>Seule la page embarquée a la parole.</summary>
        public static bool VientDOnyx(string source) { return source != null && source.StartsWith(Origine, StringComparison.Ordinal); }

        public static bool OutilConnu(string id) { return Outil(id, false) != null; }
        public static bool BasculeConnue(string id) { return Array.IndexOf(BasculesJeu, id) >= 0 || Array.IndexOf(BasculesMaj, id) >= 0 || Outil(id, true) != null; }

        private static RangementOutils.Outil Outil(string id, bool interrupteur)
        {
            return RangementOutils.Categories.SelectMany(c => c.Outils).FirstOrDefault(o => o.Id == id && o.Interrupteur == interrupteur);
        }

        private const string PrefixeObjectif = "objectif:";

        /// <summary>L'objectif d'une action « objectif:souris » ; null si ce n'en est pas une.</summary>
        public static VueReglages.Objectif Objectif(string action)
        {
            if (action == null || !action.StartsWith(PrefixeObjectif, StringComparison.Ordinal)) return null;
            return Array.Find(VueReglages.Objectifs, o => o.Id == action.Substring(PrefixeObjectif.Length));
        }

        public static bool ActionConnue(string id) { return Array.IndexOf(Actions, id) >= 0 || Objectif(id) != null; }

        public static bool Autorise(Demande d)
        {
            switch (d.Cmd)
            {
                case "outil": return OutilConnu(d.Nom);
                case "bascule": return BasculeConnue(d.Nom);
                case "action": return ActionConnue(d.Nom);
                case "page": return PageDe(d.Nom) > 0;
                case "vue": return Contenu(d.Nom, new Faits()) != null;
                case "fenetre": return d.Nom == "minimize" || d.Nom == "maximize" || d.Nom == "close";
                case "reglage": return NomDeReglage(d.Nom);
                case "maj-geste": return MajEtat.GesteConnu(d.Nom);
                case "maj-option": return MajEtat.OptionConnue(d.Nom);
                case "en-jeu-regle": return EnJeu.Regle(d.Nom) != null;
                case "visee-seance": return Visee.LigneArene(d.Nom, DateTime.Now) != null;
                case "visee-exporte": return NomDeFichier(d.Nom) && EstObjet(d.Texte);
                case "bon-plan": case "actu": return Geste(d.Cmd, d.Nom) != null;
                case "entretenir": return Entretien.Ids(d.Nom) != null;
                case "jeu": case "jouer": case "favori": case "options-jeu": return !string.IsNullOrWhiteSpace(d.Nom) && d.Nom.Length <= 200;
                default: return Array.IndexOf(Copilote.Commandes, d.Cmd) < 0 || Copilote.Autorise(d.Cmd, d.Nom, d.Texte);
            }
        }

        /// <summary>Nom proposé à la fenêtre d'enregistrement : un simple nom en .json, jamais un chemin ni un nom réservé de Windows.</summary>
        private static bool NomDeFichier(string nom)
        {
            return nom != null && Regex.IsMatch(nom, "\\A(?!(con|prn|aux|nul|com[0-9]|lpt[0-9])\\.)[a-z0-9][a-z0-9_-]{0,79}(\\.[a-z]{1,12})?\\.json\\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        private static bool EstObjet(string json)
        {
            if (string.IsNullOrEmpty(json)) return false;
            try { using (JsonDocument doc = JsonDocument.Parse(json)) return doc.RootElement.ValueKind == JsonValueKind.Object; }
            catch (JsonException) { return false; }
        }

        // Accents écrits tels quels : le texte part dans un message, jamais dans du HTML.
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        public static string Reponse(int id, object donnees) { return JsonSerializer.Serialize(Objet("id", id, "ok", true, "data", donnees), Options); }
        public static string Erreur(int id, string message) { return JsonSerializer.Serialize(Objet("id", id, "ok", false, "error", message), Options); }
        public static string Evenement(string nom, object donnees) { return JsonSerializer.Serialize(Objet("evt", nom, "data", donnees), Options); }

        public static Dictionary<string, object> Objet(params object[] clesEtValeurs)
        {
            var d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < clesEtValeurs.Length; i += 2) d[(string)clesEtValeurs[i]] = clesEtValeurs[i + 1];
            return d;
        }

        // ------------------------------------------------------------------ fichiers servis
        /// <summary>Nom de la ressource embarquée d'une adresse ; null si l'adresse n'est pas la nôtre.</summary>
        public static string Ressource(string uri)
        {
            Uri u;
            if (!VientDOnyx(uri) || !Uri.TryCreate(uri, UriKind.Absolute, out u)) return null;
            string p = Uri.UnescapeDataString(u.AbsolutePath).TrimStart('/');
            if (p.Contains("..") || p.Contains("\\") || p.Contains(":")) return null;
            return "interface/" + (p.Length == 0 ? "index.html" : p);
        }

        public static string TypeMime(string chemin)
        {
            int i = chemin.LastIndexOf('.');
            switch (i < 0 ? "" : chemin.Substring(i).ToLowerInvariant())
            {
                case ".html": return "text/html; charset=utf-8";
                case ".js": return "text/javascript; charset=utf-8";
                case ".css": return "text/css; charset=utf-8";
                case ".svg": return "image/svg+xml";
                case ".json": return "application/json";
                case ".woff2": return "font/woff2";
                case ".png": return "image/png";
                case ".jpg": return "image/jpeg";
                case ".webm": return "video/webm";
                case ".mp4": return "video/mp4";
                default: return "application/octet-stream";
            }
        }

        // ------------------------------------------------------------------ pages d'ONYX montrées dans l'interface
        // Même ordre que PageDemarrage.Noms. L'ancien accueil est remplacé, pas montré.
        private static readonly string[] Pages =
            { null, "reglages", "bibliotheque", "controle", "labo", "collection", "assistant", "releves", "disques", "bons-plans", "actus", "tous-outils" };

        public static int PageDe(string vue) { return vue == null ? -1 : Array.IndexOf(Pages, vue); }
        public static string VueDe(int page) { return page >= 0 && page < Pages.Length ? Pages[page] : null; }

        /// <summary>« Ouvrir ONYX sur le matériel » ou sur les jeux mène à la page web ; la page d'origine reste accessible à part.</summary>
        public static string VueOuverture(int page)
        {
            if (page == PageMateriel) return "materiel";
            if (page == PageDesJeux) return "jeux";
            return VueDe(page);
        }
        /// <summary>Le Copilote a sa vue dans la page ; son ancienne fenêtre ne sert qu'à l'interface classique.</summary>
        public const int PageCopilote = 6;
        public const int PageMateriel = 7, PageDesJeux = 2;

        /// <summary>Place de la page d'ONYX, en pixels de la fenêtre. Vide si elle tombe dehors : rien n'est alors montré.</summary>
        public static Rectangle Zone(double x, double y, double l, double h, Size fenetre, int haut)
        {
            var r = Rectangle.FromLTRB((int)Math.Round(x), (int)Math.Round(y) + haut, (int)Math.Round(x + l), (int)Math.Round(y + h) + haut);
            r.Intersect(new Rectangle(Point.Empty, fenetre));
            return r.Width < 50 || r.Height < 50 ? Rectangle.Empty : r;
        }

        // ------------------------------------------------------------------ contenu
        public sealed class Disque { public string Nom, Type; public long Libre, Total; public bool Systeme; }

        /// <summary>Ce que la machine a relevé. Tout champ resté vide veut dire « pas mesuré » et s'affiche ainsi.</summary>
        public sealed class Faits
        {
            public Dictionary<string, bool?> Interrupteurs = new Dictionary<string, bool?>();
            /// <summary>Par objectif : réglages en place, réglages choisis pour ce PC.</summary>
            public Dictionary<string, int[]> Objectifs = new Dictionary<string, int[]>();
            public int? Actifs, Total;
            public int DernierLot;
            public BilanAuto.Releve Bilan;
            public DateTime Maintenant = DateTime.MinValue;
            public List<Disque> Disques = new List<Disque>();
            public List<JournalJeu.Partie> Parties = new List<JournalJeu.Partie>();
            public int? Niveau, Serie;
            public OffrePro.Statut Pro = OffrePro.Statut.VenteFermee;
            public string Version = "", Maj;
        }

        private static string T(string fr) { return Langue.T(fr); }

        private static object Commande(string cmd, string nom) { return Objet("type", "host", "cmd", cmd, "nom", nom); }
        private static object Bouton(string texte, string cmd, string nom) { return Objet("label", T(texte), "command", Commande(cmd, nom)); }

        private static object Stat(string label, string valeur, string aide) { return Objet("label", T(label), "value", valeur ?? "—", "hint", T(aide)); }
        private static object Stats(params object[] items) { return Objet("kind", "stats", "items", items); }

        private static object Ligne(string id, string titre, string aide, string bouton, string cmd, string nom, string note = null, bool pro = false)
        {
            return Objet("id", id, "title", T(titre), "description", T(aide), "meta", note == null ? null : T(note), "pro", pro,
                "button", bouton == null ? null : Bouton(bouton, cmd, nom));
        }

        private static object Lignes(string titre, params object[] items) { return Objet("kind", "rows", "title", T(titre), "items", items); }
        private static object Vue(string titre, string aide, params object[] sections)
        {
            return Objet("title", T(titre), "subtitle", T(aide), "sections", sections.Where(s => s != null).ToArray());
        }

        private static object Outils(string titre, IEnumerable<string> ids)
        {
            var tous = RangementOutils.Categories.SelectMany(c => c.Outils).ToDictionary(o => o.Id);
            return Lignes(titre, ids.Select(id => OutilEnLigne(tous[id])).ToArray());
        }

        private static object OutilEnLigne(RangementOutils.Outil o) { return Ligne(o.Id, o.Nom, o.Aide, "Ouvrir", "outil", o.Id); }

        private static object[] Categorie(string nom, Faits f, bool detail)
        {
            RangementOutils.Categorie c = Array.Find(RangementOutils.Categories, x => x.Nom == nom);
            var r = new List<object>();
            RangementOutils.Outil[] bascules = c.Outils.Where(o => o.Interrupteur).ToArray();
            r.Add(Objet("kind", "rows", "title", T(c.Nom), "items", c.Outils.Where(o => !o.Interrupteur).Select(OutilEnLigne).ToArray()));
            if (bascules.Length > 0)
                r.Add(Objet("kind", "toggles", "title", detail ? T(c.Nom) : T("Interrupteurs"), "items", bascules.Select(o => Bascule(o.Id, o.Nom, o.Aide, f)).ToArray()));
            return r.ToArray();
        }

        /// <summary>Tout ce que la recherche rapide sait ouvrir. Un interrupteur mène à la page qui le montre.</summary>
        public static object[] OutilsCherchables()
        {
            return RangementOutils.Categories.SelectMany(c => c.Outils).Select(o =>
                Objet("id", o.Id, "nom", T(o.Nom), "aide", T(o.Aide), "mots", o.Nom + " " + o.Mots, "bascule", o.Interrupteur)).ToArray();
        }

        public static object Bascule(string id, string nom, string aide, Faits f)
        {
            bool? v; f.Interrupteurs.TryGetValue(id, out v);
            return Objet("id", id, "label", T(nom), "description", aide == null ? null : T(aide), "on", v);
        }

        /// <summary>Interrupteurs qu'une vue affiche : la machine ne relit que ceux-là.</summary>
        public static string[] BasculesDe(string vue)
        {
            switch (vue)
            {
                case "accueil": return BasculesJeu.Concat(new[] { "wifi" }).ToArray();
                case "en-jeu": return BasculesJeu;
                case "visee": return new[] { "jeu:viseur" };
                case "match": return new[] { "jeu:compteur", "wifi" };
                case "compte": return Interrupteurs("ONYX");
                case "outils": return RangementOutils.Categories.SelectMany(c => Interrupteurs(c.Nom)).ToArray();
                default: return new string[0];
            }
        }

        private static string[] Interrupteurs(string categorie)
        {
            return Array.Find(RangementOutils.Categories, c => c.Nom == categorie).Outils.Where(o => o.Interrupteur).Select(o => o.Id).ToArray();
        }

        public static object[] BasculesAccueil(Faits f)
        {
            return new[]
            {
                Bascule("jeu:viseur", "Viseur", null, f), Bascule("jeu:compteur", "Compteur FPS", null, f),
                Bascule("jeu:couleurs", "Filtre de couleur", null, f), Bascule("wifi", "Wi-Fi sans balayage", null, f),
            };
        }

        /// <summary>Contenu d'une vue ; null si elle n'existe pas ou si elle montre une page d'ONYX.</summary>
        public static object Contenu(string vue, Faits f)
        {
            bool verrou = !OffrePro.Permis(f.Pro);
            switch (vue)
            {
                case "en-jeu":
                    return Vue("En jeu", "Essaie ton viseur, ton compteur et tes couleurs avant la partie.",
                        Objet("kind", "toggles", "title", T("Pendant la partie"), "items", new[]
                        {
                            Bascule("jeu:viseur", "Viseur", "Posé au centre de l'écran, par-dessus le jeu.", f),
                            Bascule("jeu:compteur", "Compteur FPS", "Images par seconde et matériel, en jeu.", f),
                            Bascule("jeu:couleurs", "Filtre de couleur", "Agit sur tout l'écran, jeu compris.", f),
                        }));
                case "optimiser":
                    return Vue("Optimiser Windows", "Les réglages choisis pour ce PC, relus après chaque application.",
                        Stats(Stat("En place", f.Actifs == null ? null : f.Actifs.ToString(), f.Total == null ? "relevé en cours" : "sur " + f.Total + " réglages utiles à ce Windows"),
                            Stat("Dernier lot", f.DernierLot.ToString(), "réglages annulables d'un clic"),
                            Stat("Note du PC", f.Bilan == null ? null : f.Bilan.Note + "/100", Quand(f))),
                        Lignes("Par objectif", VueReglages.Objectifs.Select(o => ObjectifEnLigne(o, f)).ToArray()),
                        Lignes("Tout d'un coup",
                            Ligne("tout-optimiser", "Optimiser mon PC", "Tous les objectifs, seulement ce qui n'est pas déjà en place.", "Appliquer", "action", "tout-optimiser"),
                            Ligne("auto", "Auto, adapté à ton PC", "Les réglages choisis d'après ton matériel et ta version de Windows.", "Appliquer", "action", "auto"),
                            Ligne("recommande", "Recommandé", "Les réglages utiles à presque tous les PC de jeu.", "Appliquer", "action", "recommande"),
                            Ligne("sur", "Sûr", "Seulement ce qui s'annule à l'identique.", "Appliquer", "action", "sur"),
                            Ligne("esport", "eSport", "La latence d'abord, quitte à consommer plus.", "Appliquer", "action", "esport", null, verrou),
                            Ligne("prouver", "Mesurer avant et après", "Applique par lots, mesure, et annule ce qui fait perdre.", "Ouvrir", "action", "prouver", null, verrou),
                            Ligne("competition", "Mode Compétition", "Prépare le PC pour un tournoi, puis remet tout.", "Ouvrir", "action", "competition", null, verrou)),
                        Lignes("Revenir en arrière",
                            Ligne("dernier-lot", "Annuler le dernier lot", "Remet l'état d'avant la dernière application.", f.DernierLot > 0 ? "Annuler" : null, "action", "dernier-lot",
                                f.DernierLot > 0 ? null : "Rien à annuler"),
                            Ligne("tout-retablir", "Tout rétablir", "Remet ce PC comme avant ONYX, et rien d'autre.", "Rétablir", "action", "tout-retablir"),
                            Ligne("restauration", "Restauration", "Points de restauration et sauvegardes du registre.", "Ouvrir", "outil", "restauration")),
                        Lignes("Réglage par réglage",
                            Ligne("reglages", "Tous les réglages", "Chaque réglage, ce qu'il change et sa contrepartie.", "Ouvrir", "page", "reglages")),
                        Outils("Outils", new[] { "gpu", "overclock", "bios", "exporter", "importer", "problemes" }));

                case "materiel":
                    return Vue("Mon PC", "La fiche de ton matériel, en direct.",
                        Lignes("Aller plus loin",
                            Ligne("releves", "Courbes et mémoire automatique", "Processeur, carte graphique et mémoire sur deux minutes, moyennes, maximums, et libération automatique de la mémoire.", "Ouvrir", "page", "releves")),
                        Outils("Contrôler", new[] { "temperatures", "composants", "rapport", "maquette" }));

                case "jeux":
                    return Vue("Mes jeux", "Les jeux trouvés sur ce PC, leur profil et tes parties mesurées.",
                        Lignes("Aller plus loin",
                            Ligne("bibliotheque", "Bibliothèque complète", "Scan des disques, jeux du compte Steam, jeux ajoutés à la main, jaquettes personnelles.", "Ouvrir", "page", "bibliotheque"),
                            OutilDe("mes-jeux"), OutilDe("priorite"), OutilDe("dormants"), OutilDe("masques")));

                case "examens":
                    return Vue("Examens", "Des mesures et des constats, chacun avec sa date.",
                        Outils("Autres examens", new[] { "latence-pilote", "stabilite", "nefastes", "peripheriques", "journaux", "rapport" }));

                case "sante":
                    return Vue("Santé & entretien", "Ce qui va bien, et ce qu'il faut surveiller.",
                        Stats(Stat("Note du PC", f.Bilan == null ? null : f.Bilan.Note + "/100", Quand(f)),
                            Stat("Points graves", f.Bilan == null ? null : f.Bilan.Graves.ToString(), "au dernier bilan")),
                        Lignes("Contrôle", Ligne("controle", "Contrôle complet", "Tous les points vérifiés par ONYX, avec la correction à côté.", "Ouvrir", "page", "controle")),
                        Categorie("Santé du PC", f, false)[0]);

                case "stockage":
                    return Vue("Nettoyage & disques", "De la place, et des disques en bonne santé.",
                        f.Disques.Count == 0 ? null : Objet("kind", "disques", "items", f.Disques.Take(8).Select(DisqueEnCarte).ToArray()),
                        Lignes("Tout voir", Ligne("disques", "Centre de nettoyage", "Ce qui prend de la place, et ce qui peut partir sans risque.", "Ouvrir", "page", "disques")),
                        Categorie("Stockage", f, false)[0]);

                case "bons-plans": return Vue("Bons plans", "Repère les offres, compare les prix et garde tes jeux à l'œil.");
                case "actus": return Vue("Actus", "Les titres du jour, et les nouvelles de tes jeux.");

                case "visee":
                    return Vue("Entraînement visée", "Ta sensibilité, ton viseur, ta main.",
                        Outils("S'entraîner", new[] { "visee", "sensibilite", "souris", "manette" }),
                        Objet("kind", "toggles", "title", T("Viseur"), "items", new[] { Bascule("jeu:viseur", "Viseur à l'écran", "Dessiné par ONYX au-dessus de l'écran, sans toucher au jeu.", f) }),
                        Outils("Régler", new[] { "reticule", "ecran", "chaine" }));

                case "match":
                    return Vue("Prêt pour le match", "Le dernier contrôle avant de lancer la partie.",
                        Outils("Avant la partie", new[] { "match", "reseau-jeu", "ralentit", "temperatures" }),
                        Objet("kind", "toggles", "title", T("Pendant la partie"), "items", new[]
                        {
                            Bascule("jeu:compteur", "Compteur FPS", "Images par seconde et températures, dans un coin de l'écran.", f),
                            Bascule("wifi", "Wi-Fi sans balayage", "Évite le pic de ping quand la carte cherche d'autres réseaux.", f),
                        }),
                        Lignes("Aller plus loin", Ligne("competition", "Mode Compétition", "Prépare le PC pour un tournoi, puis remet tout.", "Ouvrir", "action", "competition", null, verrou),
                            OutilDe("mode-jeu"), OutilDe("priorite"), OutilDe("discord")));

                case "performances":
                    return Vue("Performances", "Des mesures, pas des promesses.",
                        Objet("kind", "telemetry", "title", T("En direct")),
                        f.Parties.Count == 0 ? null : Lignes("Tes dernières parties", f.Parties.Select((p, i) =>
                            Objet("id", "partie-" + i, "title", p.Jeu, "description", T(JournalJeu.LignePartie(p)), "meta", T(JournalJeu.Duree(p.Secondes)), "pro", false, "button", null)).ToArray()),
                        Lignes("Mesurer", Ligne("labo", "Laboratoire", "Toutes les mesures, avant et après un réglage.", "Ouvrir", "page", "labo")),
                        Categorie("FPS et latence", f, false)[0]);

                case "outils":
                    return Vue("Outils avancés", "Tout ce qu'ONYX sait faire, rangé par thème.",
                        RangementOutils.Categories.SelectMany(c => Categorie(c.Nom, f, true)).ToArray());

                case "compte":
                    return Vue("Mon compte", "Ta formule, ta progression et les réglages d'ONYX.",
                        Stats(Stat("Formule", Formule(f.Pro), OffrePro.Permis(f.Pro) ? "toutes les fonctions sont ouvertes" : "le diagnostic et le retour en arrière sont toujours gratuits"),
                            Stat("Niveau", f.Niveau == null ? null : f.Niveau.ToString(), f.Niveau == null ? "pas encore de partie" : Progression.Rang(f.Niveau.Value)),
                            Stat("Version", f.Version, f.Maj == null ? "aucune mise à jour en attente" : "version " + f.Maj + " disponible")),
                        Lignes("Mon compte",
                            Ligne("compte", "Compte et licence", "Clé ONYX Pro, parrainage et confidentialité.", "Ouvrir", "action", "compte"),
                            Ligne("majs", "Mises à jour", "Version, canal, téléchargement en fond et nouveautés.", "Ouvrir", "action", "maj"),
                            Ligne("annee", "Mon année", "Ton année de jeu, en images.", "Ouvrir", "action", "annee"),
                            Ligne("langue", "Langue", "Français ou anglais.", "Changer", "action", "langue")),
                        Categorie("ONYX", f, false)[1], Categorie("ONYX", f, false)[0]);

                case "maj":   // dessinée par la page, d'après MajEtat
                    return Vue("Mises à jour", "Ta version, la suivante et ce qui a changé.");

                default: return null;
            }
        }

        private static object OutilDe(string id) { return OutilEnLigne(Outil(id, false)); }

        private static object ObjectifEnLigne(VueReglages.Objectif o, Faits f)
        {
            int[] n; bool lu = f.Objectifs.TryGetValue(o.Id, out n);
            string note = !lu ? null : n[1] == 0 ? "Rien à régler ici sur ce PC" : n[0] + " sur " + n[1] + " en place";
            return Ligne(o.Id, o.Nom, o.Phrase, lu && n[0] < n[1] ? "Appliquer" : null, "action", PrefixeObjectif + o.Id, note);
        }

        public static string Formule(OffrePro.Statut s)
        {
            return s == OffrePro.Statut.VenteFermee ? T("Complète") : OffrePro.Permis(s) ? "ONYX Pro" : T("Gratuite");
        }

        public static string Quand(Faits f)
        {
            if (f.Bilan == null) return "pas encore de bilan";
            int j = Math.Max(0, (int)(f.Maintenant.Date - f.Bilan.Quand.Date).TotalDays);
            return j == 0 ? "vérifié aujourd'hui" : j == 1 ? "vérifié hier" : "vérifié il y a " + j + " jours";
        }

        private static string Taille(long octets)
        {
            double go = octets / 1073741824.0;
            return go >= 1000 ? (go / 1024).ToString("0.0", Langue.Culture) + T(" To") : go.ToString("0", Langue.Culture) + T(" Go");
        }

        /// <summary>Ce qui reste à faire, le plus utile d'abord. Des faits relus, jamais un gain promis.</summary>
        public static object[] Plan(Faits f, BilanAuto.Releve bilan, DateTime maintenant)
        {
            var l = new List<object>();
            if (bilan == null || (maintenant - bilan.Quand).TotalDays >= 7)
                l.Add(Etape("bilan", "Faire le point sur ton PC", "Une note sur 100 et ce qui la fait baisser.",
                    bilan == null ? "Jamais fait" : "Dernier bilan il y a " + (int)(maintenant - bilan.Quand).TotalDays + " jours", "Vérifier", "outil", "sante"));
            foreach (VueReglages.Objectif o in VueReglages.Objectifs)
            {
                int[] n;
                if (!f.Objectifs.TryGetValue(o.Id, out n) || n[0] >= n[1]) continue;
                int reste = n[1] - n[0];
                l.Add(Etape(o.Id, o.Nom, o.Phrase, reste + (reste > 1 ? " réglages à poser" : " réglage à poser"), "Appliquer", "action", PrefixeObjectif + o.Id));
            }
            return l.ToArray();
        }

        private static object Etape(string id, string titre, string texte, string reste, string bouton, string cmd, string nom)
        {
            return Objet("id", id, "title", T(titre), "description", T(texte), "gain", T(reste), "buttonLabel", T(bouton), "command", Commande(cmd, nom));
        }
    }
}
