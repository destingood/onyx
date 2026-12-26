using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace BTOptimizer.Tests
{
    /// <summary>Vue Simple (objectifs en mots courants) et vue Expert (fiche technique, filtre, recherche).</summary>
    internal static class VueReglagesTests
    {
        private static Tweak T(string id, string cat, Risque r = Risque.Aucun, bool reboot = false)
        {
            return new Tweak { Id = id, Name = "Nom " + id, Desc = "", Category = cat, Risque = r, Reboot = reboot };
        }

        private static string Ids(IEnumerable<Tweak> l) { return string.Join(",", l.Select(t => t.Id)); }

        public static void Tout()
        {
            Banc.Titre("Vues Simple et Expert");

            // Choix de la vue.
            Banc.Egal("jamais choisi, ONYX jamais utilisé : Simple", "Simple", VueReglages.Lit(null, false).ToString());
            Banc.Egal("jamais choisi, déjà des réglages posés : Expert, l'écran connu reste", "Expert", VueReglages.Lit("", true).ToString());
            Banc.Egal("le choix enregistré l'emporte", "Simple", VueReglages.Lit(" simple\r\n", true).ToString());
            Banc.Egal("choix relu à l'identique", "Expert", VueReglages.Lit(VueReglages.Ecrit(Vue.Expert), false).ToString());
            Banc.Egal("fichier abîmé : comme si rien n'était choisi", "Simple", VueReglages.Lit("???", false).ToString());

            // Objectifs.
            Banc.Egal("chaque catégorie est dans un objectif, et un seul", string.Join("|", Cat.Order.OrderBy(c => c, StringComparer.Ordinal)),
                string.Join("|", VueReglages.Objectifs.SelectMany(o => o.Categories).OrderBy(c => c, StringComparer.Ordinal)));
            Banc.Egal("six objectifs, une page sans défiler", "6", VueReglages.Objectifs.Length.ToString());
            Banc.Egal("phrases courtes (90 au plus)", "", string.Join(", ", VueReglages.Objectifs.Where(o => o.Phrase.Length > 90 || o.Nom.Length > 28).Select(o => o.Id)));
            Banc.Egal("aucun gain promis", "", string.Join(", ", VueReglages.Objectifs.Where(o => Regex.IsMatch(o.Nom + o.Phrase, "FPS|%|plus rapide|gain", RegexOptions.IgnoreCase)).Select(o => o.Id)));

            var tous = new List<Tweak> { T("a", Cat.Souris), T("b", Cat.Gpu), T("c", Cat.Gpu, Risque.Securite), T("d", Cat.Alim), T("e", Cat.Reseau) };
            var choisis = new HashSet<string> { "a", "b", "c", "d" };
            VueReglages.Objectif jeu = VueReglages.Objectifs.First(o => o.Categories.Contains(Cat.Gpu));
            Banc.Egal("un objectif ne prend que les réglages choisis pour ce PC, sans toucher aux protections", "b,d", Ids(VueReglages.De(jeu, tous, choisis)));
            Banc.Egal("tous les objectifs réunis", "a,b,d", Ids(VueReglages.De(null, tous, choisis)));

            // Avancement.
            var etats = new Dictionary<string, bool?> { { "a", true }, { "b", false }, { "d", null } };
            Func<Tweak, bool?> lit = t => etats.TryGetValue(t.Id, out bool? v) ? v : null;
            List<Tweak> trois = VueReglages.De(null, tous, choisis);
            Banc.Egal("à appliquer : tout ce qui n'est pas confirmé en place", "b,d", Ids(VueReglages.AAppliquer(trois, lit)));
            Banc.Verifie("terminé : non, « b » est lu absent", false, VueReglages.Termine(trois, lit));
            etats["b"] = true;
            Banc.Verifie("terminé : un état illisible ne bloque pas", true, VueReglages.Termine(trois, lit));
            Banc.Egal("avancement", "2 sur 3 en place", VueReglages.Avancement(trois, lit));
            Banc.Egal("rien à faire sur ce PC", "Rien à régler ici sur ce PC", VueReglages.Avancement(new List<Tweak>(), lit));
            Banc.Verifie("liste vide : terminé", true, VueReglages.Termine(new List<Tweak>(), lit));

            // Aperçu avant d'appliquer.
            var lot = new List<Tweak> { T("a", Cat.Souris), T("b", Cat.Gpu, Risque.Fonction, true), T("c", Cat.Gpu, Risque.Securite), T("d", Cat.Alim, Risque.AnnulationNonGarantie) };
            string ap = VueReglages.Apercu(true, "eSport", lot, t => t.Id == "a");
            Banc.Verifie("aperçu : nombre et déjà en place", true, ap.StartsWith("Appliquer « eSport » ?", StringComparison.Ordinal) && ap.Contains("4 réglages, dont 1 déjà en place"));
            Banc.Verifie("aperçu : redémarrage annoncé", true, ap.Contains("1 attend un redémarrage"));
            Banc.Verifie("aperçu : ce que l'on peut remarquer est nommé", true, ap.Contains("Nom b"));
            Banc.Verifie("aperçu : une protection réduite est nommée", true, ap.Contains("protection") && ap.Contains("Nom c"));
            Banc.Verifie("aperçu : le rétablissement incertain est nommé", true, ap.Contains("Nom d"));
            Banc.Verifie("aperçu : dit comment revenir en arrière", true, ap.Contains("Tout rétablir"));
            string simple = VueReglages.Apercu(true, "x", new List<Tweak> { T("a", Cat.Souris) }, t => null);
            Banc.Verifie("aperçu : pas de ligne vide de sens", false, simple.Contains("0 ") || simple.Contains("protection") || simple.Contains("redémarrage"));
            var long_ = Enumerable.Range(0, 9).Select(i => T("f" + i, Cat.Gpu, Risque.Fonction)).ToList();
            Banc.Verifie("aperçu : cinq noms au plus, puis le reste compté", true, VueReglages.Apercu(true, "x", long_, null).Contains("et 4 autres"));
            Banc.Verifie("aperçu : rétablir", true, VueReglages.Apercu(false, "dernier lot", lot, null).StartsWith("Rétablir « dernier lot » ?", StringComparison.Ordinal));

            // Filtre par état (vue Expert).
            Banc.Verifie("filtre Tous", true, VueReglages.Garde(EtatVoulu.Tous, false, null));
            Banc.Verifie("filtre Actifs : lu en place", true, VueReglages.Garde(EtatVoulu.Actifs, false, true));
            Banc.Verifie("filtre Actifs : même compte que le sous-titre, sans ceux que ce Windows ignore", false, VueReglages.Garde(EtatVoulu.Actifs, true, true));
            Banc.Verifie("filtre Actifs : état inconnu écarté", false, VueReglages.Garde(EtatVoulu.Actifs, false, null));
            Banc.Verifie("filtre Inactifs : lu absent", true, VueReglages.Garde(EtatVoulu.Inactifs, false, false));
            Banc.Verifie("filtre Inactifs : pas ceux que ce Windows ignore", false, VueReglages.Garde(EtatVoulu.Inactifs, true, false));
            Banc.Verifie("filtre Sans effet ici", true, VueReglages.Garde(EtatVoulu.SansEffet, true, false));

            // Fiche technique.
            Tweak f = T("mouse_accel", Cat.Souris, Risque.Fonction, true);
            f.BackupKeys = new[] { @"HKCU\Control Panel\Mouse" };
            string fiche = FicheReglage.Technique(f);
            Banc.Verifie("fiche : identifiant, clé et commande", true, fiche.Contains("mouse_accel") && fiche.Contains(@"HKCU\Control Panel\Mouse")
                && fiche.Contains("BTOptimizer.exe -apply ids=mouse_accel"));
            Banc.Verifie("fiche : gain jamais supposé", true, fiche.Contains("Gain : non mesuré"));
            Banc.Verifie("fiche : redémarrage", true, fiche.Contains("Redémarrage : oui"));
            Banc.Verifie("fiche : sans clé, elle le dit", true, FicheReglage.Technique(T("z", Cat.Alim)).Contains("Registre : aucune clé"));

            // Recherche.
            Tweak q = T("tcp_x", Cat.Reseau); q.Name = "Désactiver l'algorithme"; q.BackupKeys = new[] { @"HKLM\SYSTEM\Tcpip\Parameters" };
            Banc.Verifie("recherche : sans accent", true, FicheReglage.Correspond(q, "desactiver ALGORITHME"));
            Banc.Verifie("recherche : par clé de registre", true, FicheReglage.Correspond(q, @"tcpip\parameters"));
            Banc.Verifie("recherche : par identifiant", true, FicheReglage.Correspond(q, "tcp_x"));
            Banc.Verifie("recherche : mot du joueur (ping → réseau)", true, FicheReglage.Correspond(q, "ping"));
            Banc.Verifie("recherche : mot du joueur, au pluriel (pings)", true, FicheReglage.Correspond(q, "pings"));
            Banc.Verifie("recherche : tous les mots comptent", false, FicheReglage.Correspond(q, "ping souris"));
            Banc.Verifie("recherche vide : tout", true, FicheReglage.Correspond(q, "  "));

            // Lexique.
            Banc.Egal("lexique : aucun terme en double", "", string.Join(", ", Lexique.Termes.GroupBy(t => t.Nom).Where(g => g.Count() > 1).Select(g => g.Key)));
            Banc.Egal("lexique : définitions courtes (25 à 130)", "", string.Join(", ", Lexique.Termes.Where(t => t.Definition.Length < 25 || t.Definition.Length > 130).Select(t => t.Nom + " " + t.Definition.Length)));
            Banc.Verifie("lexique : reconnaît un pluriel accentué", true, Lexique.Explique("Répartit les Interruptions du pilote.").Contains("Interruption"));
            Banc.Verifie("lexique : mot entier seulement", false, Lexique.Explique("La mention est vraie.").Length > 0);
            Banc.Egal("lexique : rien à expliquer, rien d'écrit", "", Lexique.Explique("Le bureau."));
            Banc.Verifie("lexique : quatre termes au plus", true, Lexique.Explique(string.Join(" ", Lexique.Termes.Select(t => t.Nom))).Split('\n').Length <= 5);

            // L'essentiel des outils.
            List<RangementOutils.Outil> outils = RangementOutils.Categories.SelectMany(c => c.Outils).ToList();
            Banc.Egal("essentiel : que des outils existants", "", string.Join(", ", RangementOutils.Essentiels.Where(id => outils.All(o => o.Id != id))));
            Banc.Verifie("essentiel : une page courte (8 à 14)", true, RangementOutils.Essentiels.Length >= 8 && RangementOutils.Essentiels.Length <= 14);
            Banc.Egal("essentiel : la vue montre ceux-là, une fois", string.Join(",", RangementOutils.Essentiels.OrderBy(x => x, StringComparer.Ordinal)),
                string.Join(",", RangementOutils.Range(RangementOutils.Essentiel, "").SelectMany(s => s.Outils).Select(o => o.Id).OrderBy(x => x, StringComparer.Ordinal)));
            Banc.Verifie("essentiel : une recherche porte quand même sur tout", true, RangementOutils.Range(RangementOutils.Essentiel, "dns").Count > 0);
            Banc.Verifie("essentiel : aucun outil qui réduit la sécurité ou pousse le matériel", false,
                RangementOutils.Essentiels.Any(id => id == "antivirus" || id == "overclock" || id == "gpu" || id == "services"));

            // « Installer les 1 bibliothèque(s) manquante(s) » : illisible pour tout le monde.
            Banc.Egal("accord au singulier", "1 bibliothèque manquante", Lexique.Compte(1, "bibliothèque manquante"));
            Banc.Egal("accord au pluriel", "3 bibliothèques manquantes", Lexique.Compte(3, "bibliothèque manquante"));
            foreach (string nom in new[] { "ChatActions", "HealthForm", "Investigator", "LibsForm", "MainForm", "Report" })
                Banc.Verifie(nom + " : bibliothèques accordées", false,
                    CatalogueTests.Source(nom + ".cs").Contains("bibliothèque(s)") || CatalogueTests.Source(nom + ".cs").Contains("manquante(s)"));

            // Branchements.
            string page = CatalogueTests.Source("PageOptimisations.cs");
            Banc.Verifie("chaque lot montre l'aperçu avant d'appliquer", true, page.Contains("VueReglages.Apercu("));
            Banc.Verifie("vue Simple : sélection prudente, celle du bouton « Tout optimiser »", true, page.Contains("Hardware.OneClickIds("));
        }
    }
}
