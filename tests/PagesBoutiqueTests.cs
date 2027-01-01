using System;
using System.Collections.Generic;
using System.Linq;

namespace BTOptimizer.Tests
{
    /// <summary>Bons plans, Actus et Disques dans l'interface web : gestes permis, marchands, langue et thème d'un titre, la une.</summary>
    internal static class PagesBoutiqueTests
    {
        private static InterfaceWeb.Demande D(string cmd, string nom) { return new InterfaceWeb.Demande { Id = 1, Cmd = cmd, Nom = nom }; }
        private static object V(object carte, string cle) { object v; return ((Dictionary<string, object>)carte).TryGetValue(cle, out v) ? v : null; }

        public static void Tout()
        {
            Banc.Titre("Marchands : officiel, agréé, revendeur");
            Banc.Verifie("les boutiques des éditeurs sont officielles", true, new[] { "steam", "gog", "epic", "nintendo", "ubisoft", "itch" }.All(c => Marchands.Type(c) == Marchands.Officielle));
            Banc.Verifie("les vendeurs autorisés sont agréés", true, new[] { "fanatical", "gmg", "gamesplanet", "gamersgate", "indiegala", "gamebillet", "wingamestore", "dreamgame" }.All(c => Marchands.Type(c) == Marchands.Agreee));
            Banc.Verifie("toute boutique proposée est classée", true, OffresSources.Boutiques.All(b => Marchands.Type(b.Cle) != null));
            Banc.Verifie("source inconnue : rien d'affirmé", true, Marchands.Type("gamerpower") == null && Marchands.Type(null) == null);
            Banc.Verifie("aucun revendeur de clés parmi les boutiques", true, OffresSources.Revendeurs.All(r => Marchands.Type(r.Nom) == null));

            Banc.Titre("Bons plans : gestes permis et cartes");
            string id = InterfaceWeb.IdImage("steam:730");
            Banc.Verifie("identifiant stable, 16 caractères", true, id.Length == 16 && id == InterfaceWeb.IdImage("steam:730") && id != InterfaceWeb.IdImage("steam:731"));
            Banc.Egal("image d'une offre", id, InterfaceWeb.ImageDe(InterfaceWeb.Origine + "offre/" + id + ".jpg", "offre"));
            Banc.Verifie("image : autre adresse refusée", true, InterfaceWeb.ImageDe("https://x.fr/offre/" + id + ".jpg", "offre") == null
                && InterfaceWeb.ImageDe(InterfaceWeb.Origine + "offre/..%2Fx.jpg", "offre") == null && InterfaceWeb.ImageDe(InterfaceWeb.Origine + "offre/abc.jpg", "offre") == null
                && InterfaceWeb.ImageDe(InterfaceWeb.Origine + "actu/" + id + ".jpg", "offre") == null);
            foreach (string g in new[] { "onglet|5", "tranche|0", "cherche|", "cherche|half life | 2", "categorie|0", "tri|1", "mode|1", "boutique|steam", "boutiques|aucune", "page|suiv", "reessayer", "verifier",
                "installes", "souhaits", "souhaits-gog", "favori|" + id, "suivi|" + id, "objectif|" + id + "|1999", "objectif|" + id + "|0", "masquer|" + id + "|pas", "demasquer-tout", "ouvrir|" + id, "comparer|" + id, "revendeur|" + id, "revendeurs|0", "soutenir", "partenaire", "source|0" })
                Banc.Verifie("geste permis : " + g, true, InterfaceWeb.Autorise(D("bon-plan", g)));
            foreach (string g in new[] { null, "", "onglet|6", "onglet|-1", "onglet", "tranche|99", "boutique|inconnue", "ouvrir|https://x.fr", "ouvrir|" + id + "|x", "objectif|" + id + "|-5", "objectif|" + id + "|9999999",
                "masquer|" + id + "|tout", "page|9", "effacer", "source|99", "cherche|" + new string('a', 200) })
                Banc.Verifie("geste refusé : " + (g == null ? "null" : g.Substring(0, Math.Min(30, g.Length))), false, InterfaceWeb.Autorise(D("bon-plan", g)));
            Banc.Egal("une barre dans la recherche reste dans le texte", "half life | 2", InterfaceWeb.Geste("bon-plan", "cherche|half life | 2")[1]);
            Banc.Verifie("les pages se demandent", true, InterfaceWeb.Lit("{\"id\":1,\"cmd\":\"bons-plans\"}") != null && InterfaceWeb.Lit("{\"id\":1,\"cmd\":\"actus\"}") != null);

            var t = new DateTime(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);
            var o = new Offre { Source = "steam", Id = "730", SteamAppId = 730, Nom = "Jeu", PrixCts = 999, PrixOrigineCts = 1999, Remise = 50, Url = "https://store.steampowered.com/app/730/", Fin = t.AddDays(3) };
            var c = InterfaceWeb.CarteOffre(o, true, new JeuSuivi { AppId = 730, ObjectifCts = 1000 }, t, false, false);
            Banc.Verifie("carte : prix, remise, marchand", true, (string)V(c, "prix") == Offres.Prix(999) && (string)V(c, "barre") == Offres.Prix(1999) && (int)V(c, "remise") == 50 && (string)V(c, "marchand") == "officielle");
            Banc.Verifie("carte : suivi, favori, objectif atteint", true, (bool)V(c, "suivi") && (bool)V(c, "favori") && (bool)V(c, "atteint") && (string)V(c, "objectif") == Offres.Prix(1000));
            Banc.Egal("carte : fin proche en jours", "Fin dans 3 j", (string)V(c, "detail"));
            Banc.Verifie("carte : l'adresse ne part jamais dans la page", true, !((Dictionary<string, object>)c).Values.OfType<string>().Any(x => x.StartsWith("http")));
            o.Fin = t.AddHours(5); c = InterfaceWeb.CarteOffre(o, false, null, t, false, false);
            Banc.Verifie("carte : dernières heures", true, (string)V(c, "detail") == "Encore 5 h" && (bool)V(c, "urgent") && !(bool)V(c, "suivi") && V(c, "objectif") == null);
            c = InterfaceWeb.CarteOffre(new Offre { Source = "gamerpower", Id = "1", Nom = "G", PrixCts = -1 }, false, null, t, false, true);
            Banc.Verifie("carte : prix inconnu, jamais zéro", true, (string)V(c, "prix") == "Prix à consulter" && !(bool)V(c, "gratuit") && !(bool)V(c, "lien") && !(bool)V(c, "image") && V(c, "marchand") == null);

            Banc.Titre("Actus : langue, thème, jeu cité, la une");
            Banc.Verifie("français : aucun site anglais", true, Actus.SourcesDe("fr").Length == 3 && Actus.SourcesDe("fr").All(s => Actus.LangueDe(s.Nom) == "fr"));
            Banc.Verifie("anglais : quatre sites", true, Actus.SourcesDe("en").Length == 4 && Actus.SourcesDe("en").All(s => Actus.LangueDe(s.Nom) == "en"));
            Banc.Verifie("toutes : sans doublon", true, Actus.SourcesDe("toutes").Length == 7 && Actus.SourcesDe("toutes").Select(s => s.Url).Distinct().Count() == 7);
            Banc.Verifie("flux d'un jeu suivi : langue inconnue, dite inconnue", true, Actus.LangueDe("Counter-Strike 2") == null);
            Banc.Egal("thème : pilotes", "pilotes", Actus.Theme("NVIDIA publie le pilote GeForce 621.24"));
            Banc.Egal("thème : mise à jour", "patch", Actus.Theme("Helldivers 2 : la mise à jour corrige les saccades"));
            Banc.Egal("thème : matériel", "materiel", Actus.Theme("The best gaming monitor you can buy"));
            Banc.Egal("thème : bons plans", "promos", Actus.Theme("Ce jeu est gratuit sur l'Epic Games Store"));
            Banc.Egal("thème : sorties", "sorties", Actus.Theme("Silksong release date confirmed"));
            Banc.Verifie("thème : rien de reconnu, rien d'inventé", true, Actus.Theme("Une interview du studio") == null && Actus.Theme("Updated thoughts") == null && Actus.Theme(null) == null);
            var noms = new[] { "Portal", "Portal 2", "Rust", "ARK" };
            Banc.Egal("jeu cité : le nom le plus long", "Portal 2", Actus.JeuCite("Portal 2 fête ses 15 ans", noms));
            Banc.Verifie("jeu cité : mots entiers seulement", true, Actus.JeuCite("A rusty sword", noms) == null && Actus.JeuCite("The ark is back", noms) == null);
            var l = new List<Actu>
            {
                new Actu { Titre = "Une interview", Lien = "https://a.fr/1", Image = "https://a.fr/1.jpg", Date = t.AddHours(-1) },
                new Actu { Titre = "Rust : la mise à jour de janvier", Lien = "https://a.fr/2", Image = "https://a.fr/2.jpg", Date = t.AddHours(-20) },
                new Actu { Titre = "Rust gratuit", Lien = "https://a.fr/3", Date = t.AddHours(-2) },
                new Actu { Titre = "Rust fête ses 10 ans", Lien = "https://a.fr/4", Image = "https://a.fr/4.jpg", Date = t.AddDays(-9) },
            };
            Banc.Egal("la une : un de tes jeux, récent, avec image", "https://a.fr/2", Actus.Une(l, noms, t).Lien);
            Banc.Egal("la une : sinon le plus récent illustré", "https://a.fr/1", Actus.Une(l, new string[0], t, false).Lien);
            Banc.Verifie("la une : liste vide", true, Actus.Une(new List<Actu>(), noms, t) == null);
            string ida = InterfaceWeb.IdImage("https://a.fr/2");
            foreach (string g in new[] { "langue|fr", "langue|toutes", "actualiser", "ouvrir|" + ida, "favori|" + ida }) Banc.Verifie("geste d'actus permis : " + g, true, InterfaceWeb.Autorise(D("actu", g)));
            foreach (string g in new[] { "langue|de", "ouvrir|https://a.fr", "onglet|1", null }) Banc.Verifie("geste d'actus refusé : " + g, false, InterfaceWeb.Autorise(D("actu", g)));
            var ca = InterfaceWeb.CarteActu(l[1], false, "Rust", true, t);
            Banc.Verifie("carte d'actu", true, (string)V(ca, "id") == ida && (string)V(ca, "theme") == "patch" && (string)V(ca, "jeu") == "Rust" && (bool)V(ca, "installe") && (string)V(ca, "age") == "il y a 20 h" && V(ca, "langue") == null);

            Banc.Titre("Disques : type court et niveau");
            Banc.Verifie("type court", true, InterfaceWeb.TypeCourt(4, 17) == "SSD NVMe" && InterfaceWeb.TypeCourt(4, 11) == "SSD SATA" && InterfaceWeb.TypeCourt(3, 11) == "HDD" && InterfaceWeb.TypeCourt(4, 7) == "SSD USB" && InterfaceWeb.TypeCourt(0, 0) == null);
            var f = new InterfaceWeb.Faits { Disques = { new InterfaceWeb.Disque { Nom = "C:", Libre = 50L << 30, Total = 1000L << 30, Type = "SSD NVMe", Systeme = true }, new InterfaceWeb.Disque { Nom = "D:", Libre = 200L << 30, Total = 1000L << 30 }, new InterfaceWeb.Disque { Nom = "E:", Libre = 600L << 30, Total = 1000L << 30 } } };
            var vue = (Dictionary<string, object>)InterfaceWeb.Contenu("stockage", f);
            var section = ((System.Collections.IEnumerable)vue["sections"]).Cast<object>().First(x => (string)V(x, "kind") == "disques");
            var d = ((System.Collections.IEnumerable)V(section, "items")).Cast<object>().ToList();
            Banc.Verifie("niveau : 95 % rouge, 80 % ambre, 40 % vert", true, (string)V(d[0], "ton") == "erreur" && (string)V(d[1], "ton") == "alerte" && (string)V(d[2], "ton") == "ok");
            Banc.Verifie("occupation et type", true, (int)V(d[0], "occupe") == 95 && (string)V(d[0], "type") == "SSD NVMe" && V(d[1], "type") == null && (double)V(d[2], "valeur") == 600);
        }
    }
}
