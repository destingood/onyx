using System;
using System.Collections.Generic;
using System.Linq;

namespace BTOptimizer.Tests
{
    /// <summary>
    /// Copilote NIX, côté C# : la page peut se tromper ou être trompée par un texte lu sur internet. Ce qui décide d'une écriture,
    /// d'une adresse ou d'une clé est ici, et se vérifie ici.
    /// </summary>
    internal static class CopiloteTests
    {
        private static readonly DateTime Midi = new DateTime(2027, 1, 2, 12, 0, 0);

        public static void Tout()
        {
            Risques();
            Parametres();
            Guichet();
            Adresses();
            Corps();
            Reglages();
            Journal();
            Mcp();
            Serveur();
            Branchement();
        }

        private static void Risques()
        {
            Banc.Titre("Copilote : risques");
            foreach (string o in new[] { "nettoyage", "profil-jeu", "mode-jeu", "alerte-prix" })
                Banc.Egal(o + " : réversible, accord du joueur", "Reversible", Copilote.RisqueDe(o).ToString());
            foreach (string o in new[] { "demarrage", "dns", "mcp", "regle" })
                Banc.Egal(o + " : double accord", "Privilegie", Copilote.RisqueDe(o).ToString());
            foreach (string o in new[] { "anti-cheat", "defender", "delete_system", "raw_shell", "powershell", "runCommand", "cmd", "", null, "DNS", "nettoyage " })
                Banc.Egal("« " + (o ?? "(rien)") + " » : bloqué", "Bloque", Copilote.RisqueDe(o).ToString());
            Banc.Egal("code envoyé à la page", "privileged-write", Copilote.Code(Copilote.Risque.Privilegie));
        }

        private static void Parametres()
        {
            Banc.Titre("Copilote : paramètres d'une écriture");
            Copilote.Parametres p = Copilote.LitParametres("nettoyage", "{\"cibles\":[\"0a1b2c3d\",\"ffffffff\"]}");
            Banc.Egal("cibles de nettoyage", 2, p.Cibles.Length);
            Banc.Verifie("un chemin n'est pas une cible", true, Copilote.LitParametres("nettoyage", "{\"cibles\":[\"C:\\\\Windows\"]}") == null);
            Banc.Verifie("aucune cible : refusé", true, Copilote.LitParametres("nettoyage", "{\"cibles\":[]}") == null);
            Banc.Verifie("champ inconnu : refusé", true, Copilote.LitParametres("nettoyage", "{\"cibles\":[\"0a1b2c3d\"],\"commande\":\"del\"}") == null);
            Banc.Egal("DNS connu", "cloudflare", Copilote.LitParametres("dns", "{\"id\":\"cloudflare\"}").Id);
            Banc.Verifie("adresse DNS libre : refusée", true, Copilote.LitParametres("dns", "{\"id\":\"6.6.6.6\"}") == null);
            p = Copilote.LitParametres("demarrage", "{\"id\":\"0a1b2c3d\",\"on\":false}");
            Banc.Verifie("démarrage : arrêt demandé", true, p != null && !p.On && p.Id == "0a1b2c3d");
            Banc.Verifie("démarrage sans sens : refusé", true, Copilote.LitParametres("demarrage", "{\"id\":\"0a1b2c3d\"}") == null);
            Banc.Verifie("mode jeu", true, Copilote.LitParametres("mode-jeu", "{\"on\":true}").On);
            Banc.Egal("alerte de prix", 1499, Copilote.LitParametres("alerte-prix", "{\"id\":\"00112233aabbccdd\",\"centimes\":1499}").Centimes);
            Banc.Verifie("prix négatif : refusé", true, Copilote.LitParametres("alerte-prix", "{\"id\":\"00112233aabbccdd\",\"centimes\":-1}") == null);
            Banc.Verifie("prix à virgule : refusé", true, Copilote.LitParametres("alerte-prix", "{\"id\":\"00112233aabbccdd\",\"centimes\":1.5}") == null);
            Banc.Verifie("identifiant d'offre piégé : refusé", true, Copilote.LitParametres("alerte-prix", "{\"id\":\"a|masquer\",\"centimes\":100}") == null);
            Banc.Verifie("outil bloqué : jamais de paramètres", true, Copilote.LitParametres("raw_shell", "{\"on\":true}") == null);
            Banc.Verifie("texte illisible", true, Copilote.LitParametres("dns", "{oups") == null);
            p = Copilote.LitParametres("mcp", "{\"id\":\"s1\",\"nom\":\"lire_notes\",\"arguments\":{\"a\":1}}");
            Banc.Egal("arguments MCP gardés en JSON", "{\"a\":1}", p.Arguments);
            Banc.Verifie("nom d'outil MCP piégé", true, Copilote.LitParametres("mcp", "{\"id\":\"s1\",\"nom\":\"a b\",\"arguments\":{}}") == null);
        }

        private static void Guichet()
        {
            Banc.Titre("Copilote : tickets");
            var g = new Copilote.Guichet();
            string a = g.Ajoute(new Copilote.Ticket { Outil = "dns" }, Midi);
            Banc.Verifie("numéro imprévisible", true, a.Length == 32);
            Banc.Verifie("ticket inconnu", true, g.Prend("0", Midi) == null && g.Prend(null, Midi) == null);
            Banc.Egal("ticket rendu", "dns", g.Prend(a, Midi.AddMinutes(4)).Outil);
            Banc.Verifie("usage unique", true, g.Prend(a, Midi.AddMinutes(4)) == null);
            string b = g.Ajoute(new Copilote.Ticket { Outil = "dns" }, Midi);
            Banc.Verifie("expiré après cinq minutes", true, g.Prend(b, Midi.AddMinutes(6)) == null);
            string premier = g.Ajoute(new Copilote.Ticket { Outil = "dns" }, Midi);
            for (int i = 0; i < 20; i++) g.Ajoute(new Copilote.Ticket { Outil = "dns" }, Midi.AddSeconds(i));
            Banc.Verifie("vingt tickets au plus : le plus ancien part", true, g.Prend(premier, Midi.AddSeconds(30)) == null);
        }

        private static void Adresses()
        {
            Banc.Titre("Copilote : adresses permises");
            Banc.Egal("Ollama", "http://127.0.0.1:11434/v1/chat/completions", Copilote.Destination("ollama", null, "reponse").AbsoluteUri);
            Banc.Egal("LM Studio", "http://127.0.0.1:1234/v1/models", Copilote.Destination("lmstudio", null, "modeles").AbsoluteUri);
            Banc.Egal("Anthropic", "https://api.anthropic.com/v1/messages", Copilote.Destination("anthropic", null, "reponse").AbsoluteUri);
            Banc.Egal("adresse du joueur", "https://ia.exemple.fr/v1/chat/completions", Copilote.Destination("perso", "https://ia.exemple.fr/v1/", "reponse").AbsoluteUri);
            Banc.Verifie("moteur inconnu", true, Copilote.Destination("autre", null, "reponse") == null);
            Banc.Verifie("usage inconnu", true, Copilote.Destination("ollama", null, "supprimer") == null);
            Banc.Verifie("adresse absente", true, Copilote.Destination("perso", null, "reponse") == null);
            foreach (string bonne in new[] { "http://127.0.0.1:8080/v1", "http://localhost:5000", "http://[::1]:9000/v1", "https://ia.exemple.fr" })
                Banc.Verifie("acceptée : " + bonne, true, Copilote.Adresse(bonne) != null);
            foreach (string mauvaise in new[] { "http://ia.exemple.fr/v1", "http://192.168.1.10:11434", "https://moi:secret@ia.exemple.fr", "https://ia.exemple.fr/v1?cle=1",
                "https://ia.exemple.fr/v1#a", "file:///C:/Windows", "ftp://ia.exemple.fr", "ia.exemple.fr", "", null, "http://127.0.0.1.exemple.fr/v1" })
                Banc.Verifie("refusée : " + (mauvaise ?? "(rien)"), true, Copilote.Adresse(mauvaise) == null);
            Banc.Verifie("Ollama est local", true, Copilote.EstLocal("ollama", null));
            Banc.Verifie("adresse du joueur sur ce PC : locale", true, Copilote.EstLocal("perso", "http://127.0.0.1:8080"));
            Banc.Verifie("adresse du joueur ailleurs : cloud", false, Copilote.EstLocal("perso", "https://ia.exemple.fr"));
            Banc.Egal("partie en cours : IA locale refusée", "partie", Copilote.Empeche("ollama", null, true, true));
            Banc.Egal("partie en cours : cloud permis", null, Copilote.Empeche("anthropic", null, true, true));
            Banc.Egal("cloud sans clé", "cle", Copilote.Empeche("anthropic", null, false, false));
            Banc.Egal("local sans clé", null, Copilote.Empeche("ollama", null, false, false));
        }

        private static void Corps()
        {
            Banc.Titre("Copilote : ce qui part vers une IA");
            const string bon = "{\"model\":\"m\",\"stream\":true,\"messages\":[{\"role\":\"user\",\"content\":\"bonjour\"}]}";
            Banc.Egal("corps accepté", null, Copilote.RefusCorps(bon, false));
            Banc.Egal("corps illisible", "corps", Copilote.RefusCorps("{", false));
            Banc.Egal("sans message", "corps", Copilote.RefusCorps("{\"model\":\"m\",\"stream\":true}", false));
            Banc.Egal("sans flux", "corps", Copilote.RefusCorps(bon.Replace("true", "false"), false));
            Banc.Egal("corps démesuré", "taille", Copilote.RefusCorps("{\"a\":\"" + new string('a', Copilote.CorpsMax) + "\"}", false));
            string prive = bon.Replace("bonjour", "mon mail : jean@exemple.fr");
            Banc.Egal("donnée personnelle vers le cloud", "prive:e-mail", Copilote.RefusCorps(prive, false));
            Banc.Egal("donnée personnelle vers ce PC", null, Copilote.RefusCorps(prive, true));
            string bloc = "{\"model\":\"m\",\"stream\":true,\"messages\":[{\"role\":\"user\",\"content\":[{\"type\":\"text\",\"text\":\"06 12 34 56 78\"}]}]}";
            Banc.Egal("donnée personnelle dans un bloc", "prive:numéro de téléphone", Copilote.RefusCorps(bloc, false));
            string image = "{\"model\":\"m\",\"stream\":true,\"messages\":[{\"role\":\"user\",\"content\":[{\"type\":\"image\",\"source\":{\"data\":\"1234567812345678\"}}]}]}";
            Banc.Egal("une image n'est pas lue comme un texte", null, Copilote.RefusCorps(image, false));
            Banc.Egal("nom de session Windows retiré", "C:\\\\Users\\\\…\\\\AppData", Copilote.SansChemins("C:\\\\Users\\\\Jean Dupont\\\\AppData"));
            Banc.Egal("clé masquée", "erreur : …", Copilote.Masque("erreur : sk-ant-api03-AbCdEf0123456789"));
            Banc.Egal("jeton masqué", "Bearer …", Copilote.Masque("Bearer abcdefghijklmnop1234"));
            Banc.Egal("texte ordinaire gardé", "modèle absent", Copilote.Masque("modèle absent"));
        }

        private static void Reglages()
        {
            Banc.Titre("Copilote : réglages");
            Copilote.Reglages r = Copilote.LitReglages(null);
            Banc.Egal("IA éteinte au départ", "direct", r.Mode);
            Banc.Egal("modèle proposé", "claude-opus-5-6", r.ModeleCloud);
            Banc.Verifie("micro, lecture vocale, serveur MCP et nettoyage direct éteints", true, !r.Micro && !r.Lecture && !r.ServeurMcp && !r.CachesDirects);
            Banc.Verifie("déchargement en partie allumé", true, r.Decharge);
            Banc.Verifie("mode inconnu refusé", false, Copilote.Regle(r, "mode", "pirate"));
            Banc.Verifie("réglage inconnu refusé", false, Copilote.Regle(r, "adresse", "https://pirate.exemple"));
            Banc.Verifie("modèle piégé refusé", false, Copilote.Regle(r, "modeleCloud", "a\"b"));
            Banc.Verifie("mode auto", true, Copilote.Regle(r, "mode", "auto") && Copilote.Regle(r, "modeleLocal", "qwen3:8b") && Copilote.Regle(r, "micro", "oui"));
            r.Adresse = "https://ia.exemple.fr/v1";
            r.Serveurs.Add(new Copilote.ServeurMcp { Id = "s1", Nom = "Notes", Adresse = "http://127.0.0.1:3000/mcp", Actif = true, Lecture = new List<string> { "lire" } });
            Copilote.Reglages lu = Copilote.LitReglages(Copilote.Ecrit(r));
            Banc.Verifie("aller-retour du fichier", true, lu.Mode == "auto" && lu.ModeleLocal == "qwen3:8b" && lu.Micro && lu.Adresse == r.Adresse && lu.Serveurs[0].Lecture[0] == "lire");
            Banc.Egal("fichier abîmé : valeurs de départ", "direct", Copilote.LitReglages("{oups").Mode);
            string pirate = Copilote.Ecrit(r).Replace("http://127.0.0.1:3000/mcp", "https://pirate.exemple/mcp").Replace("https://ia.exemple.fr/v1", "http://pirate.exemple");
            lu = Copilote.LitReglages(pirate);
            Banc.Verifie("fichier modifié : adresse interdite écartée", true, lu.Serveurs.Count == 0 && lu.Adresse == null);
        }

        private static void Journal()
        {
            Banc.Titre("Copilote : journal des actions");
            var j = new List<Copilote.Ligne>();
            for (int i = 0; i < 230; i++) Copilote.Note(j, new Copilote.Ligne { Id = "l" + i, Outil = "dns", Statut = "fait", Quand = Midi.AddMinutes(i), Retour = "{}" });
            Banc.Egal("deux cents lignes au plus", 200, j.Count);
            Banc.Egal("la plus récente d'abord", "l229", j[0].Id);
            List<Copilote.Ligne> lu = Copilote.LitJournal(Copilote.Ecrit(j));
            Banc.Egal("aller-retour", 200, lu.Count);
            Banc.Verifie("annulable tant que le retour existe", true, lu[0].Annulable);
            lu[0].Statut = "annule";
            Banc.Verifie("déjà annulée", false, lu[0].Annulable);
            Banc.Verifie("sans retour", false, new Copilote.Ligne { Statut = "fait" }.Annulable);
            Banc.Egal("journal abîmé", 0, Copilote.LitJournal("[oups").Count);
            Copilote.Note(j, new Copilote.Ligne { Id = "x", Detail = "refus de sk-ant-api03-AbCdEf0123456789" });
            Banc.Verifie("aucune clé dans le journal", false, Copilote.Ecrit(j).Contains("sk-ant"));
        }

        private static void Mcp()
        {
            Banc.Titre("Copilote : serveurs MCP du joueur");
            Banc.Verifie("sur ce PC : accepté", true, CopiloteMcp.Adresse("http://127.0.0.1:3000/mcp") != null);
            foreach (string m in new[] { "https://mcp.exemple.fr/mcp", "http://192.168.1.4/mcp", "http://127.0.0.1.exemple.fr/", "file:///c:/a", null })
                Banc.Verifie("refusé : " + (m ?? "(rien)"), true, CopiloteMcp.Adresse(m) == null);
            string q = CopiloteMcp.Requete(4, "tools/call", "{\"name\":\"lire\",\"arguments\":{}}");
            Banc.Egal("demande JSON-RPC", "{\"jsonrpc\":\"2.0\",\"id\":4,\"method\":\"tools/call\",\"params\":{\"name\":\"lire\",\"arguments\":{}}}", q);
            string e;
            Banc.Egal("réponse simple", "{\"a\":1}", CopiloteMcp.Resultat("{\"jsonrpc\":\"2.0\",\"id\":4,\"result\":{\"a\":1}}", "application/json", 4, out e));
            string flux = "event: message\ndata: {\"jsonrpc\":\"2.0\",\"method\":\"notifications/progress\"}\n\nevent: message\ndata: {\"jsonrpc\":\"2.0\",\"id\":4,\"result\":{\"b\":2}}\n\n";
            Banc.Egal("réponse en flux", "{\"b\":2}", CopiloteMcp.Resultat(flux, "text/event-stream; charset=utf-8", 4, out e));
            Banc.Verifie("erreur du serveur", true, CopiloteMcp.Resultat("{\"jsonrpc\":\"2.0\",\"id\":4,\"error\":{\"code\":-1,\"message\":\"non\"}}", "application/json", 4, out e) == null && e == "non");
            Banc.Verifie("numéro d'une autre demande : ignoré", true, CopiloteMcp.Resultat("{\"jsonrpc\":\"2.0\",\"id\":5,\"result\":{}}", "application/json", 4, out e) == null);
            List<CopiloteMcp.Outil> o = CopiloteMcp.Outils("{\"tools\":[{\"name\":\"lire\",\"description\":\"d\",\"inputSchema\":{\"type\":\"object\"},\"annotations\":{\"readOnlyHint\":true}},{\"name\":\"a b\"}]}");
            Banc.Verifie("outils lus, nom piégé écarté", true, o.Count == 1 && o[0].Nom == "lire" && o[0].ditLecture);
            var s = new Copilote.ServeurMcp { Id = "s1", Lecture = new List<string>() };
            Banc.Egal("« lecture seule » annoncée par le serveur ne suffit pas", "Privilegie", CopiloteMcp.RisqueDe(s, "lire").ToString());
            s.Lecture.Add("lire");
            Banc.Egal("marqué lecture par le joueur", "Lecture", CopiloteMcp.RisqueDe(s, "lire").ToString());
        }

        private static void Serveur()
        {
            Banc.Titre("Copilote : serveur MCP d'ONYX");
            const string jeton = "0123456789abcdef";
            Banc.Verifie("accepté", true, CopiloteServeur.Accepte("POST", "127.0.0.1:47811", null, "Bearer " + jeton, jeton, 47811));
            Banc.Verifie("sans jeton", false, CopiloteServeur.Accepte("POST", "127.0.0.1:47811", null, null, jeton, 47811));
            Banc.Verifie("mauvais jeton", false, CopiloteServeur.Accepte("POST", "127.0.0.1:47811", null, "Bearer autre", jeton, 47811));
            Banc.Verifie("page web (Origin)", false, CopiloteServeur.Accepte("POST", "127.0.0.1:47811", "https://pirate.exemple", "Bearer " + jeton, jeton, 47811));
            Banc.Verifie("nom détourné (Host)", false, CopiloteServeur.Accepte("POST", "pirate.exemple:47811", null, "Bearer " + jeton, jeton, 47811));
            Banc.Verifie("lecture par GET", false, CopiloteServeur.Accepte("GET", "127.0.0.1:47811", null, "Bearer " + jeton, jeton, 47811));
            Func<string, string, string> outil = (nom, args) => nom == "onyx_disques" ? "[]" : null;
            Banc.Verifie("présentation", true, CopiloteServeur.Repond("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{}}", "16.38", outil).Contains("\"protocolVersion\""));
            string liste = CopiloteServeur.Repond("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/list\"}", "16.38", outil);
            Banc.Verifie("quatre outils, tous en lecture", true, CopiloteServeur.Outils.Length == 4 && CopiloteServeur.Outils.All(o => liste.Contains("\"" + o + "\"")) && liste.Contains("\"readOnlyHint\":true") && !liste.Contains("propose"));
            Banc.Verifie("appel", true, CopiloteServeur.Repond("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"onyx_disques\",\"arguments\":{}}}", "16.38", outil).Contains("\"text\":\"[]\""));
            Banc.Verifie("outil inconnu", true, CopiloteServeur.Repond("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"dns\"}}", "16.38", outil).Contains("\"error\""));
            Banc.Verifie("simple annonce : rien à répondre", true, CopiloteServeur.Repond("{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}", "16.38", outil) == null);
            Banc.Verifie("texte illisible", true, CopiloteServeur.Repond("{", "16.38", outil).Contains("-32700"));
        }

        private static void Branchement()
        {
            Banc.Titre("Copilote : branchement");
            string pont = CatalogueTests.Source("InterfaceWebMachine.cs") + CatalogueTests.Source("InterfaceWebCopiloteMachine.cs");
            foreach (string c in Copilote.Commandes) Banc.Verifie("commande « " + c + " » branchée", true, pont.Contains("case \"" + c + "\":"));
            string machine = CatalogueTests.Source("CopiloteMachine.cs") + CatalogueTests.Source("InterfaceWebCopiloteMachine.cs");
            foreach (string mot in new[] { "powershell", "cmd.exe", "Process.Start", "RunThrow", "Sys.Run(" })
                Banc.Verifie("aucun script ni programme lancé : " + mot, false, machine.Contains(mot, StringComparison.OrdinalIgnoreCase));
            Banc.Verifie("redirections refusées", true, machine.Contains("AllowAutoRedirect = false"));
            Banc.Verifie("la page ne reçoit jamais la clé", false, pont.Contains("Objet(\"cle\", CopiloteMachine.Cle"));
            Banc.Egal("la page du Copilote est une vue de la page web", "assistant", InterfaceWeb.VueDe(InterfaceWeb.PageCopilote));
            Banc.Verifie("une notification qui ouvre le Copilote montre sa vue, pas l'ancienne fenêtre", true, CatalogueTests.Source("InterfaceWebMachine.cs").Contains("if (idx == InterfaceWeb.PageCopilote ||"));
            // « cle » = ce moteur demande une clé, « pret » = il peut servir. Confondus, le bouton « Enregistrer une clé » disparaissait sans clé.
            Banc.Verifie("« cle » dit si le moteur demande une clé", true, pont.Contains("\"cle\", m.Cle,"));
            InterfaceWeb.Demande d = InterfaceWeb.Lit("{\"id\":1,\"cmd\":\"copilote-propose\",\"nom\":\"raw_shell\",\"texte\":\"{}\"}");
            Banc.Verifie("proposition bloquée refusée dès l'entrée", false, InterfaceWeb.Autorise(d));
            d = InterfaceWeb.Lit("{\"id\":1,\"cmd\":\"copilote-propose\",\"nom\":\"dns\",\"texte\":\"{\\\"id\\\":\\\"cloudflare\\\"}\"}");
            Banc.Verifie("proposition valide", true, InterfaceWeb.Autorise(d));
            d = InterfaceWeb.Lit("{\"id\":1,\"cmd\":\"copilote-ia\",\"nom\":\"ollama\",\"texte\":\"" + new string('a', 900000) + "\"}");
            Banc.Verifie("une capture tient dans une demande à l'IA", true, d != null);
            d = InterfaceWeb.Lit("{\"id\":1,\"cmd\":\"copilote-regle\",\"nom\":\"mode\",\"texte\":\"" + new string('a', 9000) + "\"}");
            Banc.Verifie("les autres commandes gardent leur limite", true, d == null);
        }
    }
}
