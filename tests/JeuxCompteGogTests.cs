using System.Collections.Generic;

namespace BTOptimizer.Tests
{
    /// <summary>Bibliothèque GOG d'un profil public : lecture des pages, fusion, copie locale, textes.</summary>
    internal static class JeuxCompteGogTests
    {
        private const string Page1 = @"{""page"":1,""pages"":2,""total"":3,""_embedded"":{""items"":[
  {""game"":{""id"":""1207658924"",""title"":""The Witcher® 3: Wild Hunt"",""achievementSupport"":true,""image"":""//images.gog.com/x"",""url"":""/game/the_witcher_3""},
   ""stats"":{""48628349957132247"":{""lastSession"":""2026-11-20T18:30:00+00:00"",""playtime"":7260}}},
  {""game"":{""id"":""1440164514"",""title"":""Disco Elysium"",""achievementSupport"":false},""stats"":[]},
  {""game"":{""id"":""1"",""title"":""""},""stats"":[]},
  {""stats"":[]}
]}}";
        private const string Page2 = @"{""page"":2,""pages"":2,""_embedded"":{""items"":[
  {""game"":{""id"":1207664643,""title"":""Cyberpunk 2077™""},""stats"":{""4862"":{""lastSession"":""2026-11-25T10:00:00+00:00"",""playtime"":45}}},
  {""game"":{""id"":""1440164514"",""title"":""Disco Elysium""},""stats"":[]}
]}}";

        public static void Tout()
        {
            Banc.Titre("Jeux du compte GOG (profil public)");
            Banc.Verifie("adresse : pseudo échappé, page", true,
                JeuxCompteGog.Url("a b", 2) == "https://www.gog.com/u/a%20b/games/stats?sort=recent_playtime&order=desc&page=2"
                && JeuxCompteGog.Url("", 1) == null);

            var p1 = JeuxCompteGog.Lire(Page1);
            Banc.Verifie("page 1 : 2 jeux lus, sans titre écarté, page 1 sur 2", true,
                p1 != null && p1.Numero == 1 && p1.Pages == 2 && p1.Jeux.Count == 2);
            Banc.Verifie("stats objet : minutes, dernière session, succès, ® retiré", true,
                p1 != null && p1.Jeux[0].Titre == "The Witcher 3: Wild Hunt" && p1.Jeux[0].Minutes == 7260
                && p1.Jeux[0].DernierUnix == 1795199400 && p1.Jeux[0].Succes && p1.Jeux[0].Id == "1207658924");
            Banc.Verifie("stats [] : aucune partie", true,
                p1 != null && p1.Jeux[1].Minutes == 0 && p1.Jeux[1].DernierUnix == 0 && !p1.Jeux[1].Succes);
            var p2 = JeuxCompteGog.Lire(Page2);
            Banc.Verifie("identifiant numérique accepté, ™ retiré", true,
                p2 != null && p2.Jeux[0].Id == "1207664643" && p2.Jeux[0].Titre == "Cyberpunk 2077");
            Banc.Verifie("réponses illisibles → null (profil privé « [] », HTML, vide)", true,
                JeuxCompteGog.Lire("[]") == null && JeuxCompteGog.Lire("<html></html>") == null
                && JeuxCompteGog.Lire("") == null && JeuxCompteGog.Lire(@"{""_embedded"":{}}") == null);

            var tous = JeuxCompteGog.Fusionne(new List<JeuxCompteGog.Page> { p1, p2, null });
            Banc.Verifie("fusion : doublon retiré, plus récent d'abord, jamais joué à la fin", true,
                tous.Count == 3 && tous[0].Titre == "Cyberpunk 2077" && tous[1].Titre == "The Witcher 3: Wild Hunt" && tous[2].Titre == "Disco Elysium");

            var relu = JeuxCompteGog.Deserialise(JeuxCompteGog.Serialise(tous));
            Banc.Verifie("copie locale relue à l'identique", true,
                relu.Count == 3 && relu[1].Titre == tous[1].Titre && relu[1].Minutes == 7260 && relu[1].DernierUnix == 1795199400
                && relu[1].Succes && relu[1].Id == "1207658924");
            Banc.Verifie("copie locale abîmée → liste vide", true,
                JeuxCompteGog.Deserialise("{pas du json").Count == 0 && JeuxCompteGog.Deserialise(null).Count == 0);

            Banc.Verifie("statut de la tuile", true,
                JeuxCompteGog.Statut(0) == "Sur ton compte GOG · pas installé" && JeuxCompteGog.Statut(45) == "Sur ton compte GOG · 45 min jouées"
                && JeuxCompteGog.Statut(7260) == "Sur ton compte GOG · 121 h jouées");
            Banc.Verifie("compte rendu de l'import", true,
                JeuxCompteGog.Compte(tous, 2, false) == "GOG : 3 jeux lus, 2 pas installés sur ce PC, 121 h jouées en tout. Ils sont dans le Catalogue."
                && JeuxCompteGog.Compte(new List<JeuxCompteGog.Possede>(), 0, true).EndsWith("seules les premières pages ont pu être lues."));
        }
    }
}
