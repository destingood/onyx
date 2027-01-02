using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BTOptimizer.Tests
{
    /// <summary>
    /// Le pont entre l'interface web et le moteur. L'interface demande, C# décide : un message mal formé,
    /// inconnu ou venu d'ailleurs ne doit rien déclencher.
    /// </summary>
    internal static class InterfaceWebTests
    {
        public static void Tout()
        {
            Messages();
            Autorisations();
            Ressources();
            Vues();
            Ecran();
            TextesDeLaPage();
            Branchement();
        }

        private static void Messages()
        {
            Banc.Titre("Interface web : lecture des messages");
            InterfaceWeb.Demande d = InterfaceWeb.Lit("{\"id\":7,\"cmd\":\"bascule\",\"nom\":\"jeu:viseur\",\"on\":true}");
            Banc.Egal("numéro de la demande", 7, d.Id);
            Banc.Egal("nom de la demande", "jeu:viseur", d.Nom);
            Banc.Verifie("valeur de l'interrupteur", true, d.On);
            Banc.Verifie("texte illisible refusé", true, InterfaceWeb.Lit("{oups") == null);
            Banc.Verifie("tableau refusé", true, InterfaceWeb.Lit("[1]") == null);
            Banc.Verifie("commande inconnue refusée", true, InterfaceWeb.Lit("{\"id\":1,\"cmd\":\"executer\",\"nom\":\"cmd.exe\"}") == null);
            Banc.Verifie("numéro absent refusé", true, InterfaceWeb.Lit("{\"cmd\":\"accueil\"}") == null);
            Banc.Verifie("valeur au mauvais type refusée", true, InterfaceWeb.Lit("{\"id\":1,\"cmd\":\"outil\",\"nom\":12}") == null);
            Banc.Verifie("message démesuré refusé", true, InterfaceWeb.Lit("{\"id\":1,\"cmd\":\"outil\",\"nom\":\"" + new string('a', 9000) + "\"}") == null);
            string export = "{\"id\":1,\"cmd\":\"visee-exporte\",\"nom\":\"mon-mode.onyxmode.json\",\"texte\":\"{\\\"a\\\":\\\"" + new string('a', 9000) + "\\\"}\"}";
            InterfaceWeb.Demande ex = InterfaceWeb.Lit(export);
            Banc.Verifie("export d'un mode de visée : plus long qu'un geste, accepté", true, ex != null && InterfaceWeb.Autorise(ex));
            Banc.Verifie("export démesuré refusé", true, InterfaceWeb.Lit("{\"id\":1,\"cmd\":\"visee-exporte\",\"nom\":\"a.json\",\"texte\":\"" + new string('a', 600000) + "\"}") == null);
            foreach (string nom in new[] { null, "", "a.exe", "..\\a.json", "C:\\a.json", "dossier/a.json", "a.json.bat", "CON.json", new string('a', 120) + ".json" })
                Banc.Verifie("export sous « " + nom + " » refusé", false, InterfaceWeb.Autorise(new InterfaceWeb.Demande { Id = 1, Cmd = "visee-exporte", Nom = nom, Texte = "{}" }));
            foreach (string texte in new[] { null, "", "bonjour", "[1]", "{oups" })
                Banc.Verifie("export d'autre chose qu'un objet JSON refusé", false, InterfaceWeb.Autorise(new InterfaceWeb.Demande { Id = 1, Cmd = "visee-exporte", Nom = "a.json", Texte = texte }));
            Banc.Verifie("partie de l'arène : bornes vérifiées avant d'être notée", true,
                InterfaceWeb.Autorise(new InterfaceWeb.Demande { Id = 1, Cmd = "visee-seance", Nom = "100|80|500|60" }) && !InterfaceWeb.Autorise(new InterfaceWeb.Demande { Id = 1, Cmd = "visee-seance", Nom = "beaucoup" }));
            Banc.Verifie("nombre infini refusé", true, InterfaceWeb.Lit("{\"id\":1,\"cmd\":\"zone\",\"x\":1e999,\"y\":0,\"l\":1,\"h\":1}") == null);

            Banc.Verifie("message de la page d'ONYX accepté", true, InterfaceWeb.VientDOnyx("https://onyx.invalid/index.html?langue=fr"));
            Banc.Verifie("message d'une autre adresse refusé", false, InterfaceWeb.VientDOnyx("https://onyx.invalid.exemple.fr/"));
            Banc.Verifie("message d'une page locale refusé", false, InterfaceWeb.VientDOnyx("file:///C:/index.html"));

            using (JsonDocument r = JsonDocument.Parse(InterfaceWeb.Reponse(7, new Dictionary<string, object> { { "note", null } })))
            {
                Banc.Verifie("réponse réussie", true, r.RootElement.GetProperty("ok").GetBoolean());
                Banc.Verifie("une valeur inconnue reste nulle, pas zéro", true, r.RootElement.GetProperty("data").GetProperty("note").ValueKind == JsonValueKind.Null);
            }
            using (JsonDocument r = JsonDocument.Parse(InterfaceWeb.Erreur(7, "non")))
                Banc.Verifie("réponse en échec", false, r.RootElement.GetProperty("ok").GetBoolean());
        }

        private static void Autorisations()
        {
            Banc.Titre("Interface web : ce qu'elle peut demander");
            Banc.Verifie("outil connu", true, InterfaceWeb.OutilConnu("nettoyage"));
            Banc.Verifie("un interrupteur ne s'ouvre pas comme un outil", false, InterfaceWeb.OutilConnu("maj-auto"));
            Banc.Verifie("outil inventé refusé", false, InterfaceWeb.OutilConnu("format-c"));
            Banc.Verifie("interrupteur connu", true, InterfaceWeb.BasculeConnue("maj-auto"));
            Banc.Verifie("interrupteur de jeu connu", true, InterfaceWeb.BasculeConnue("jeu:viseur"));
            Banc.Verifie("notification de nouvelle version connue", true, InterfaceWeb.BasculeConnue("maj:notif"));
            Banc.Verifie("un outil ne se bascule pas", false, InterfaceWeb.BasculeConnue("nettoyage"));
            Banc.Verifie("action connue", true, InterfaceWeb.ActionConnue("tout-retablir"));
            Banc.Verifie("objectif connu", true, InterfaceWeb.ActionConnue("objectif:souris"));
            Banc.Verifie("objectif inventé refusé", false, InterfaceWeb.ActionConnue("objectif:rien"));
            Banc.Verifie("action inventée refusée", false, InterfaceWeb.ActionConnue("supprimer"));
        }

        private static void Ressources()
        {
            Banc.Titre("Interface web : fichiers servis");
            Banc.Egal("racine", "interface/index.html", InterfaceWeb.Ressource("https://onyx.invalid/?langue=en"));
            Banc.Egal("fichier", "interface/assets/a-1.js", InterfaceWeb.Ressource("https://onyx.invalid/assets/a-1.js"));
            Banc.Verifie("autre adresse refusée", true, InterfaceWeb.Ressource("https://exemple.fr/assets/a.js") == null);
            Banc.Verifie("remontée de dossier refusée", true, InterfaceWeb.Ressource("https://onyx.invalid/%2e%2e%5csecret") == null);
            Banc.Egal("type d'un script", "text/javascript; charset=utf-8", InterfaceWeb.TypeMime("interface/assets/a.js"));
            Banc.Egal("type d'une police", "font/woff2", InterfaceWeb.TypeMime("a.woff2"));
        }

        private static void Vues()
        {
            Banc.Titre("Interface web : pages");
            string nav = File.ReadAllText(Path.Combine(Racine(), "interface", "src", "data", "types.ts"));
            var vues = Regex.Match(nav, "export type ViewId =(.*?);", RegexOptions.Singleline).Groups[1].Value;
            List<string> ids = Regex.Matches(vues, "\"([a-z-]+)\"").Select(m => m.Groups[1].Value).ToList();
            Banc.Egal("seize pages au menu, neuf ouvertes depuis une autre", 25, ids.Count);
            Banc.Egal("chaque page a un contenu du moteur ou une page d'ONYX", "",
                string.Join(",", ids.Where(v => v != "accueil" && InterfaceWeb.PageDe(v) < 0 && InterfaceWeb.Contenu(v, new InterfaceWeb.Faits()) == null)));
            Banc.Egal("les douze pages d'ONYX restent accessibles, sauf l'ancien accueil", "0",
                string.Join(",", Enumerable.Range(0, 12).Where(i => InterfaceWeb.VueDe(i) == null)));
            Banc.Verifie("page inconnue refusée", true, InterfaceWeb.PageDe("rien") < 0);
            Banc.Verifie("« Matériel en direct » est dessinée par la page web", true, InterfaceWeb.PageDe("materiel") < 0 && InterfaceWeb.Contenu("materiel", new InterfaceWeb.Faits()) != null);
            Banc.Egal("ses courbes et la mémoire automatique restent accessibles", "7", InterfaceWeb.PageDe("releves").ToString());
            Banc.Egal("ONYX qui s'ouvre sur le matériel montre la nouvelle page", "materiel", InterfaceWeb.VueOuverture(7));
            Banc.Egal("les autres pages d'ouverture ne changent pas", "jeux", InterfaceWeb.VueOuverture(2));

            var vide = new InterfaceWeb.Faits();
            string texte = InterfaceWeb.Reponse(1, InterfaceWeb.Contenu("sante", vide));
            Banc.Verifie("sans bilan, la note n'est pas inventée", true, texte.Contains("\"value\":\"—\""));

            var tous = new HashSet<string>(RangementOutils.Categories.SelectMany(c => c.Outils).Select(o => o.Id));
            string outils = InterfaceWeb.Reponse(1, InterfaceWeb.Contenu("outils", vide));
            Banc.Egal("chaque outil est dans la page Outils", "", string.Join(",", tous.Where(id => !outils.Contains("\"id\":\"" + id + "\""))));

            var f = new InterfaceWeb.Faits { Interrupteurs = new Dictionary<string, bool?> { { "maj-auto", true }, { "beta", null } } };
            using (JsonDocument j = JsonDocument.Parse(InterfaceWeb.Reponse(1, InterfaceWeb.Contenu("compte", f))))
            {
                List<JsonElement> t = j.RootElement.GetProperty("data").GetProperty("sections").EnumerateArray()
                    .Where(s => s.GetProperty("kind").GetString() == "toggles").SelectMany(s => s.GetProperty("items").EnumerateArray()).ToList();
                Banc.Verifie("interrupteur relu en marche", true, t.First(x => x.GetProperty("id").GetString() == "maj-auto").GetProperty("on").GetBoolean());
                Banc.Verifie("état illisible : inconnu, pas « éteint »", true, t.First(x => x.GetProperty("id").GetString() == "beta").GetProperty("on").ValueKind == JsonValueKind.Null);
            }

            // Toute commande envoyée par un bouton doit passer le contrôle d'entrée.
            var mauvaises = new List<string>();
            foreach (string v in ids)
            {
                object c = InterfaceWeb.Contenu(v, vide);
                if (c == null) continue;
                foreach (Match m in Regex.Matches(InterfaceWeb.Reponse(1, c), "\"cmd\":\"([a-z]+)\",\"nom\":\"([^\"]+)\""))
                {
                    string cmd = m.Groups[1].Value, nom = m.Groups[2].Value;
                    if (!InterfaceWeb.Autorise(new InterfaceWeb.Demande { Id = 1, Cmd = cmd, Nom = nom })) mauvaises.Add(v + ":" + cmd + ":" + nom);
                }
            }
            Banc.Egal("aucun bouton ne demande quelque chose de refusé", "", string.Join(",", mauvaises));

            string plan = InterfaceWeb.Reponse(1, InterfaceWeb.Plan(new InterfaceWeb.Faits { Objectifs = new Dictionary<string, int[]> { { "souris", new[] { 2, 5 } }, { "son", new[] { 3, 3 } } } }, null, new DateTime(2026, 12, 31)));
            Banc.Verifie("plan : objectif inachevé proposé", true, plan.Contains("objectif:souris"));
            Banc.Verifie("plan : objectif terminé retiré", false, plan.Contains("objectif:son"));
            Banc.Verifie("plan : bilan demandé quand il n'y en a pas", true, plan.Contains("\"nom\":\"sante\""));
            Banc.Verifie("plan : aucun gain de FPS annoncé", false, plan.Contains("FPS"));
        }

        private static void Ecran()
        {
            Banc.Titre("Interface web : place de la page d'ONYX");
            var fenetre = new Size(1360, 820);
            Banc.Egal("zone reprise telle quelle", new Rectangle(248, 56, 1112, 764).ToString(), InterfaceWeb.Zone(248, 56, 1112, 764, fenetre, 4 - 4).ToString());
            Banc.Egal("zone décalée par la bande du haut", new Rectangle(248, 60, 1112, 760).ToString(), InterfaceWeb.Zone(248, 56, 1112, 764, fenetre, 4).ToString());
            Banc.Verifie("zone hors de la fenêtre refusée", true, InterfaceWeb.Zone(2000, 0, 100, 100, fenetre, 0).IsEmpty);
        }

        /// <summary>Chaque texte français de la page web a son anglais, et chaque ligne du dictionnaire sert.</summary>
        private static void TextesDeLaPage()
        {
            string dossier = Path.Combine(Path.GetDirectoryName(CatalogueTests.Chemin("InterfaceWeb.cs")), "..", "interface", "src");
            var en = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(dossier, "langues", "en.json")));
            var vus = new HashSet<string>();
            foreach (string f in Directory.GetFiles(dossier, "*.ts*", SearchOption.AllDirectories))
                foreach (Match m in Regex.Matches(File.ReadAllText(f), "\\bt\\(\\s*\"((?:[^\"\\\\]|\\\\.)*)\""))
                    vus.Add(m.Groups[1].Value);
            Banc.Titre("Interface web : anglais de la page");
            Banc.Verifie("textes de la page web trouvés", true, vus.Count > 50);
            Banc.Egal("textes de la page web sans anglais", "", string.Join(" | ", vus.Where(x => !en.ContainsKey(x))));
            Banc.Egal("anglais de la page web qui ne sert plus", "", string.Join(" | ", en.Keys.Where(x => !vus.Contains(x))));
        }

        private static void Branchement()
        {
            Banc.Titre("Interface web : branchement");
            string m = CatalogueTests.Source("InterfaceWebMachine.cs");
            foreach (string a in InterfaceWeb.Actions)
                Banc.Verifie("action « " + a + " » branchée", true, m.Contains("case \"" + a + "\":"));
            foreach (string b in InterfaceWeb.BasculesJeu.Concat(InterfaceWeb.BasculesMaj))
                Banc.Verifie("interrupteur « " + b + " » branché", true, m.Contains("[\"" + b + "\"]"));
            Banc.Verifie("les réglages passent par le moteur commun", true, m.Contains("Engine.Run("));
            Banc.Verifie("l'interface n'écrit jamais le registre", false, m.Contains("Registry.") || m.Contains("Sys.Set"));
            Banc.Verifie("aucun autre site que la page d'ONYX", true, m.Contains("NavigationStarting") && m.Contains("NewWindowRequested"));
            Banc.Verifie("rapports de plantage non envoyés", true, m.Contains("IsCustomCrashReportingEnabled = true"));
            // Vu en 16.30 : ONYX élevé dans Program Files, WebView2 non élevé ne pouvait pas y écrire et la page ne s'ouvrait jamais.
            Banc.Verifie("données de WebView2 hors du dossier d'ONYX", false, m.Contains("AppPaths.File(\"bt-interface\")"));
            Banc.Verifie("données de WebView2 chez l'utilisateur de la session", true, m.Contains("CreateAsync(null, DossierWebView2(), o)"));
            Banc.Verifie("sans WebView2, l'interface classique s'ouvre", true, m.Contains("RevientAuClassique("));
        }

        private static string Racine()
        {
            string d = AppContext.BaseDirectory;
            while (d != null && !File.Exists(Path.Combine(d, "BTOptimizer.csproj"))) d = Path.GetDirectoryName(d);
            return d;
        }
    }
}
