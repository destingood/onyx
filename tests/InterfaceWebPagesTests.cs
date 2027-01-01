using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace BTOptimizer.Tests
{
    /// <summary>Pages Optimiser, Entretien, Examens et Mes jeux de l'interface web : des faits relus, rien d'inventé.</summary>
    internal static class InterfaceWebPagesTests
    {
        private static readonly DateTime Jour = new DateTime(2027, 1, 1, 12, 0, 0);

        public static void Tout()
        {
            Autorisations();
            Reglages();
            EntretienDuPc();
            Examens();
            Jeux();
            Branchement();
        }

        private static bool Passe(string cmd, string nom) { return InterfaceWeb.Autorise(new InterfaceWeb.Demande { Id = 1, Cmd = cmd, Nom = nom }); }
        private static JsonElement Lu(object o) { return JsonDocument.Parse(InterfaceWeb.Reponse(1, o)).RootElement.GetProperty("data"); }

        private static void Autorisations()
        {
            Banc.Titre("Interface web : demandes des nouvelles pages");
            foreach (string c in new[] { "optimisations", "reglage", "entretien", "entretenir", "examens", "jeux", "jeu", "jouer", "favori", "options-jeu" })
                Banc.Verifie("commande « " + c + " » lue", true, InterfaceWeb.Lit("{\"id\":1,\"cmd\":\"" + c + "\",\"nom\":\"x\"}") != null);
            Banc.Verifie("réglage bien nommé", true, Passe("reglage", "mouse_accel"));
            Banc.Verifie("réglage vide refusé", false, Passe("reglage", null));
            Banc.Verifie("réglage au nom étrange refusé", false, Passe("reglage", "a;b"));
            Banc.Verifie("routines connues", true, Passe("entretenir", "0,5"));
            Banc.Verifie("routine inconnue refusée", false, Passe("entretenir", "0,99"));
            Banc.Verifie("aucune routine refusé", false, Passe("entretenir", ""));
            Banc.Verifie("jeu sans nom refusé", false, Passe("jeu", ""));
            Banc.Verifie("jeu nommé accepté", true, Passe("jouer", "counter strike 2"));
            Banc.Egal("jaquette d'un jeu", "counter strike 2", InterfaceWeb.Jaquette("https://onyx.invalid/jaquette/counter%20strike%202.jpg"));
            Banc.Verifie("jaquette d'une autre adresse refusée", true, InterfaceWeb.Jaquette("https://exemple.fr/jaquette/a.jpg") == null);
            Banc.Verifie("un fichier de la page n'est pas une jaquette", true, InterfaceWeb.Jaquette("https://onyx.invalid/assets/a.jpg") == null);
        }

        private static Tweak R(string id, string cat, Risque risque = Risque.Aucun, string hors = null)
        {
            return new Tweak { Id = id, Name = id, Desc = "d", Category = cat, Risque = risque, HorsPortee = hors };
        }

        private static void Reglages()
        {
            Banc.Titre("Interface web : page Optimiser Windows");
            var tous = new[] { R("a", Cat.Souris), R("b", Cat.Souris), R("c", Cat.Reseau, Risque.Fonction), R("hors", Cat.Reseau, Risque.Aucun, "absent de ce Windows"), R("danger", Cat.Systeme, Risque.Securite), R("p", Cat.Gpu) };
            var etats = new Dictionary<string, bool?> { { "a", true }, { "b", false }, { "c", null }, { "p", false } };
            JsonElement j = Lu(InterfaceWeb.Optimisations(tous, new HashSet<string> { "a", "b" }, t => etats[t.Id], id => id == "p"));
            Dictionary<string, JsonElement> l = j.GetProperty("reglages").EnumerateArray().ToDictionary(x => x.GetProperty("id").GetString());
            Banc.Egal("seuls les réglages utiles et sans danger", "a,b,c,p", string.Join(",", l.Keys.OrderBy(x => x)));
            Banc.Egal("réglages sans effet ici, comptés à part", 1, j.GetProperty("horsPortee").GetInt32());
            Banc.Egal("réglages qui réduisent une protection, comptés à part", 1, j.GetProperty("proteges").GetInt32());
            Banc.Egal("groupe des choisis", "conseille", l["a"].GetProperty("groupe").GetString());
            Banc.Egal("groupe des autres", "autre", l["c"].GetProperty("groupe").GetString());
            Banc.Egal("groupe réservé", "pro", l["p"].GetProperty("groupe").GetString());
            Banc.Verifie("état illisible : inconnu", true, l["c"].GetProperty("on").ValueKind == JsonValueKind.Null);
            Banc.Verifie("la contrepartie est dite", true, l["c"].GetProperty("contrepartie").GetString().Length > 0);
            Banc.Egal("un onglet par objectif", VueReglages.Objectifs.Length, j.GetProperty("onglets").GetArrayLength());
            Banc.Verifie("un réglage déjà posé reste libre, même réservé", true,
                Lu(InterfaceWeb.Optimisations(new[] { R("p", Cat.Gpu) }, new HashSet<string>(), t => true, id => true)).GetProperty("reglages")[0].GetProperty("groupe").GetString() == "autre");

            Banc.Verifie("réglage inconnu refusé", true, InterfaceWeb.RefusReglage(null, true) != null);
            Banc.Verifie("réglage hors portée refusé", true, InterfaceWeb.RefusReglage(tous[3], true) != null);
            Banc.Verifie("protection réduite refusée ici", true, InterfaceWeb.RefusReglage(tous[4], true) != null);
            Banc.Verifie("rétablir n'est jamais bloqué", true, InterfaceWeb.RefusReglage(tous[3], false) == null && InterfaceWeb.RefusReglage(tous[4], false) == null);
        }

        private static void EntretienDuPc()
        {
            Banc.Titre("Entretien : routines et dates");
            Dictionary<int, DateTime> m = Entretien.Lit(new[] { "0=2026-12-31T10:00:00", "x=1", "2=pas une date", "5=2026-12-01T00:00:00" });
            Banc.Egal("dates lues, lignes abîmées ignorées", "0,5", string.Join(",", m.Keys.OrderBy(x => x)));
            Banc.Egal("aller-retour du fichier", 2, Entretien.Lit(Entretien.Ecrit(m)).Count);
            Banc.Verifie("jamais fait : à faire", true, Entretien.Expire(null, Jour));
            Banc.Verifie("hier : à jour", false, Entretien.Expire(Jour.AddDays(-1), Jour));
            Banc.Verifie("quinze jours : à refaire", true, Entretien.Expire(Jour.AddDays(-15), Jour));
            Banc.Egal("numéros lus, doublons retirés", "0,5", string.Join(",", Entretien.Ids("5,0,5")));
            Banc.Verifie("numéro inconnu : tout est refusé", true, Entretien.Ids("0,42") == null);
            Banc.Verifie("vider les shaders n'est jamais dans « tout »", false, Entretien.Routines.First(r => r.Id == 2).DansTout);

            JsonElement j = Lu(InterfaceWeb.PageEntretien(m, 3, Jour.AddDays(-2), true, Jour));
            Banc.Egal("routines montrées", Entretien.Routines.Length, j.GetProperty("routines").GetArrayLength());
            Banc.Egal("une seule à jour", 1, j.GetProperty("aJour").GetInt32());
            Banc.Egal("points de restauration", 3, j.GetProperty("points").GetInt32());
            Banc.Verifie("nombre de points illisible : inconnu", true, Lu(InterfaceWeb.PageEntretien(m, null, null, false, Jour)).GetProperty("points").ValueKind == JsonValueKind.Null);
        }

        private static void Examens()
        {
            Banc.Titre("Interface web : page Examens");
            JsonElement vide = Lu(InterfaceWeb.PageExamens(new InterfaceWeb.FaitsExamens { Maintenant = Jour }));
            Banc.Verifie("sans bilan, pas de note", true, vide.GetProperty("note").ValueKind == JsonValueKind.Null);
            Banc.Verifie("rien de mesuré : aucun état annoncé sain", true, vide.GetProperty("etats").EnumerateArray().All(e => e.GetProperty("sain").ValueKind == JsonValueKind.Null));
            Banc.Verifie("chaque examen s'ouvre", true, vide.GetProperty("carnet").EnumerateArray().All(e => Passe("outil", e.GetProperty("outil").GetString())));
            Banc.Verifie("chaque diagnostic s'ouvre", true, vide.GetProperty("diagnostics").EnumerateArray().All(e => Passe(e.GetProperty("cmd").GetString(), e.GetProperty("nom").GetString())));

            JsonElement p = Lu(InterfaceWeb.PageExamens(new InterfaceWeb.FaitsExamens
            {
                Maintenant = Jour, Bilan = new BilanAuto.Releve { Quand = Jour, Note = 80, Graves = 1 }, MemoirePct = 40, GpuTemp = 92, DisquePlein = 5
            }));
            Dictionary<string, JsonElement> e2 = p.GetProperty("etats").EnumerateArray().ToDictionary(x => x.GetProperty("id").GetString());
            Banc.Verifie("point grave : Windows à revoir", false, e2["windows"].GetProperty("sain").GetBoolean());
            Banc.Verifie("mémoire libre : saine", true, e2["memoire"].GetProperty("sain").GetBoolean());
            Banc.Verifie("carte graphique à 92 °C : à revoir", false, e2["gpu"].GetProperty("sain").GetBoolean());
            Banc.Verifie("disque presque plein : à revoir", false, e2["disques"].GetProperty("sain").GetBoolean());
        }

        private static void Jeux()
        {
            Banc.Titre("Interface web : page Mes jeux");
            var jeux = new List<InterfaceWeb.Jeu>
            {
                new InterfaceWeb.Jeu { Cle = "b", Nom = "B" }, new InterfaceWeb.Jeu { Cle = "a", Nom = "A" }, new InterfaceWeb.Jeu { Cle = "c", Nom = "C", Favori = true, Profil = true },
            };
            JsonElement l = Lu(InterfaceWeb.PageJeux(jeux)).GetProperty("jeux");
            Banc.Egal("favoris d'abord, puis par nom", "c,a,b", string.Join(",", l.EnumerateArray().Select(x => x.GetProperty("cle").GetString())));

            var f = new InterfaceWeb.Jeu { Cle = "a", Nom = "A" };
            JsonElement v = Lu(InterfaceWeb.FicheJeu(f, new List<JournalJeu.Partie>(), null, null, null));
            Banc.Verifie("sans partie, pas de FPS inventés", true, v.GetProperty("fps").ValueKind == JsonValueKind.Null);
            Banc.Egal("points vérifiables seulement", 2, v.GetProperty("surPoints").GetInt32());
            Banc.Egal("aucun point acquis", 0, v.GetProperty("points").GetInt32());

            f.Profil = true;
            var parties = new List<JournalJeu.Partie>
            {
                new JournalJeu.Partie { Jeu = "A", Debut = Jour.AddHours(-3), Secondes = 3600, FpsMoyen = 100, FpsBas = 60 },
                new JournalJeu.Partie { Jeu = "A", Debut = Jour.AddHours(-1), Secondes = 3600, FpsMoyen = 200, FpsBas = 90 },
                new JournalJeu.Partie { Jeu = "A", Debut = Jour.AddHours(-9), Secondes = 600 },
            };
            v = Lu(InterfaceWeb.FicheJeu(f, parties, 50, true, new[] { 3, 3 }));
            Banc.Egal("moyenne des parties mesurées", 150, v.GetProperty("fps").GetInt32());
            Banc.Egal("courbe dans l'ordre du temps", "100,200", string.Join(",", v.GetProperty("courbe").EnumerateArray().Select(x => x.GetInt32())));
            Banc.Egal("tous les points acquis", "5/5", v.GetProperty("points").GetInt32() + "/" + v.GetProperty("surPoints").GetInt32());
        }

        private static void Branchement()
        {
            Banc.Titre("Interface web : branchement des nouvelles pages");
            string m = CatalogueTests.Source("InterfaceWebPagesMachine.cs"), r = CatalogueTests.Source("InterfaceWebMachine.cs");
            foreach (string c in new[] { "optimisations", "reglage", "entretien", "entretenir", "examens", "jeux", "jeu", "jouer", "favori", "options-jeu" })
                Banc.Verifie("commande « " + c + " » branchée", true, r.Contains("case \"" + c + "\":"));
            Banc.Verifie("un réglage seul passe par le moteur commun", true, m.Contains("Engine.Run("));
            Banc.Verifie("aucune écriture directe", false, m.Contains("Registry.") || m.Contains("Sys.Set"));
            Banc.Verifie("la fenêtre Entretien partage les mêmes dates", true, CatalogueTests.Source("MaintenanceForm.cs").Contains("EntretienMachine.Lance("));
        }
    }
}
