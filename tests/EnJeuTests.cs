using System.Linq;
using System.Text.Json;

namespace BTOptimizer.Tests
{
    /// <summary>Page « En jeu » : ce que la page a le droit de régler, et les profils qui gardent le viseur de chacun.</summary>
    internal static class EnJeuTests
    {
        public static void Tout()
        {
            Regles();
            Profils();
            Page();
            Branchement();
        }

        private static bool Passe(string nom) { return InterfaceWeb.Autorise(new InterfaceWeb.Demande { Id = 1, Cmd = "en-jeu-regle", Nom = nom }); }

        private static void Regles()
        {
            Banc.Titre("En jeu : réglages acceptés");
            foreach (string c in new[] { "en-jeu", "en-jeu-regle" })
                Banc.Verifie("commande « " + c + " » lue", true, InterfaceWeb.Lit("{\"id\":1,\"cmd\":\"" + c + "\",\"nom\":\"x\"}") != null);
            Banc.Verifie("viseur valide", true, Passe("viseur|ONYX-V1-1-00E676-12-2-4-3-90-1"));
            Banc.Verifie("viseur géant refusé", false, Passe("viseur|ONYX-V1-1-00E676-400-2-4-3-90-1"));
            Banc.Verifie("compteur valide", true, Passe("compteur|4;2;1;1;cpu,gpu,ram"));
            Banc.Verifie("compteur sans mesure accepté : les FPS restent", true, Passe("compteur|0;0;0;0;"));
            Banc.Verifie("position inconnue refusée", false, Passe("compteur|9;0;0;0;cpu"));
            Banc.Verifie("mesure inconnue refusée", false, Passe("compteur|1;0;0;0;cpu,secret"));
            Banc.Verifie("champ de trop refusé", false, Passe("compteur|1;0;0;0;cpu;1"));
            Banc.Verifie("filtre valide", true, Passe("filtre|2;60;1"));
            Banc.Verifie("filtre inconnu refusé", false, Passe("filtre|7;60;1"));
            Banc.Verifie("filtre neutre refusé : l'interrupteur s'en charge", false, Passe("filtre|0;60;1"));
            Banc.Verifie("intensité hors bornes refusée", false, Passe("filtre|2;101;1"));
            Banc.Verifie("profil connu", true, Passe("profil|valorant"));
            Banc.Verifie("profil inconnu refusé", false, Passe("profil|../x"));
            Banc.Verifie("geste inconnu refusé", false, Passe("son|1"));
            Banc.Verifie("geste vide refusé", false, Passe(null));

            var avant = new CompteurJeu.Options { Actif = true, DureeMinuteur = 15, SonMinuteur = false };
            CompteurJeu.Options o = EnJeu.Compteur("4;2;1;1;gpu", avant);
            Banc.Egal("position, taille, couleur et style posés", "4,2,1,1", o.Position + "," + o.Taille + "," + o.Couleur + "," + o.Style);
            Banc.Egal("mesures posées", "gpu", string.Join(",", o.Lignes));
            Banc.Verifie("état et minuteur gardés", true, o.Actif && o.DureeMinuteur == 15 && !o.SonMinuteur);
        }

        private static void Profils()
        {
            Banc.Titre("En jeu : profils");
            var e = new EnJeu.Etat();
            const string mien = "ONYX-V1-0-FFFFFF-7-1-2-0-100-0";
            string cs2 = EnJeu.Passe(e, mien, "cs2");
            Banc.Verifie("un profil neuf part d'un viseur prêt à l'emploi", true, cs2 != mien && CodeViseur.Lit(cs2) != null);
            Banc.Egal("profil retenu", "cs2", e.Profil);
            const string regle = "ONYX-V1-2-00FF00-3-2-1-4-80-1";
            EnJeu.Passe(e, regle, "apex");
            Banc.Egal("revenir au profil par défaut rend le viseur d'avant", mien, EnJeu.Passe(e, cs2, "defaut"));
            Banc.Egal("un profil retouché garde ses retouches", regle, EnJeu.Passe(e, mien, "cs2"));
            Banc.Egal("choisir le profil déjà actif ne change rien", regle, EnJeu.Passe(e, regle, "cs2"));
            e.Filtre = 4;
            EnJeu.Etat relu = EnJeu.Lit(EnJeu.Ecrit(e));
            Banc.Egal("relu à l'identique", EnJeu.Ecrit(e), EnJeu.Ecrit(relu));
            Banc.Egal("filtre retenu", 4, relu.Filtre);
            EnJeu.Etat abime = EnJeu.Lit("profil=rien\nfiltre=99\nviseur.cs2=abc\nviseur.rien=" + mien + "\n=\n");
            Banc.Egal("fichier abîmé : valeurs de départ", "defaut,1,0", abime.Profil + "," + abime.Filtre + "," + abime.Viseurs.Count);
            Banc.Egal("fichier absent : valeurs de départ", "defaut", EnJeu.Lit(null).Profil);
            Banc.Verifie("chaque profil a un identifiant unique et un modèle valide", true,
                EnJeu.Profils.Select(p => p.Id).Distinct().Count() == EnJeu.Profils.Length && EnJeu.Profils.All(p => p.Modele >= 0 && p.Modele < CodeViseur.Modeles.Length));
        }

        private static void Page()
        {
            Banc.Titre("En jeu : contenu de la page");
            var filtres = new[] { new EnJeu.Filtre { Nom = "Neutre", Courbe = new double[7] }, new EnJeu.Filtre { Nom = "Vif", Courbe = new[] { 1.16, 0.92, 0.92, 0.92, 1.04, 1.02, 1.0 } } };
            object page = InterfaceWeb.EnJeuPage(new EnJeu.Etat { Profil = "apex" }, "ONYX-V1-1-00E676-12-2-4-3-90-1", new CompteurJeu.Options(), filtres, 1, 50, false);
            JsonElement j = JsonDocument.Parse(InterfaceWeb.Reponse(1, page)).RootElement.GetProperty("data");
            Banc.Egal("profil actif", "apex", j.GetProperty("profil").GetString());
            Banc.Egal("tous les jeux du convertisseur", Sensibilite.Jeux.Length, j.GetProperty("jeux").GetArrayLength());
            Banc.Egal("toutes les mesures du compteur", CompteurJeu.Toutes.Length, j.GetProperty("mesures").GetArrayLength());
            Banc.Egal("tous les viseurs prêts", CodeViseur.Modeles.Length, j.GetProperty("modeles").GetArrayLength());
            Banc.Egal("le neutre n'est pas un filtre à choisir", 1, j.GetProperty("filtres").GetArrayLength());
            Banc.Egal("numéro du filtre", 1, j.GetProperty("filtres")[0].GetProperty("id").GetInt32());
            Banc.Egal("interrupteurs relus pour cette page", string.Join(",", InterfaceWeb.BasculesJeu), string.Join(",", InterfaceWeb.BasculesDe("en-jeu")));
            Banc.Verifie("la page existe", true, InterfaceWeb.Contenu("en-jeu", new InterfaceWeb.Faits()) != null);
        }

        private static void Branchement()
        {
            Banc.Titre("En jeu : branchement");
            string m = CatalogueTests.Source("InterfaceWebEnJeuMachine.cs"), r = CatalogueTests.Source("InterfaceWebMachine.cs"), f = CatalogueTests.Source("ColorFilter.cs");
            foreach (string c in new[] { "en-jeu", "en-jeu-regle" }) Banc.Verifie("commande « " + c + " » branchée", true, r.Contains("case \"" + c + "\":"));
            Banc.Verifie("le fichier s'écrit sans risque de coupure", true, m.Contains("EcritureSure."));
            Banc.Verifie("aucune écriture directe du registre", false, m.Contains("Registry.") || m.Contains("Sys.Set"));
            Banc.Verifie("la page reçoit la courbe réelle du filtre", true, f.Contains("public static double[] Courbe("));
        }
    }
}
