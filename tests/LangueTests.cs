using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace BTOptimizer.Tests
{
    /// <summary>Langue de l'interface : traduction à l'affichage, textes composés compris, et couverture du code.</summary>
    internal static class LangueTests
    {
        internal static void Tout()
        {
            Banc.Titre("Langue : textes simples et composés");
            var d = new Langue.Dictionnaire(new[]
            {
                "Rétablir\tRestore", "réglages appliqués\tsettings applied", "{0} réglages appliqués sur {1}\t{0} of {1} settings applied",
                "Gain : {0}\tGain: {0}", "aucun\tnone", "Mes jeux\tMy Games", "Terminé.\tDone.", "Rien n'a été modifié.\tNothing was changed.",
                "Ligne un⏎Ligne deux\tLine one⏎Line two", "{0} — {1}\t{0} — {1}", "Bonjour {0}, {1} jeux trouvés\t{1} games found, {0}", "Go\tGB", "{0} Go\t{0} GB", "Fortnite"
            });
            Banc.Egal("texte exact", "Restore", d.Traduit("Rétablir"));
            Banc.Egal("blancs gardés", "  Restore ", d.Traduit("  Rétablir "));
            Banc.Egal("espace insécable reconnue", "Gain: 12", d.Traduit("Gain\u00a0: 12"));
            Banc.Egal("texte composé", "3 of 12 settings applied", d.Traduit("3 réglages appliqués sur 12"));
            Banc.Egal("ordre des mots changé", "7 games found, Léo", d.Traduit("Bonjour Léo, 7 jeux trouvés"));
            Banc.Egal("valeur traduite à son tour", "Gain: none", d.Traduit("Gain : aucun"));
            Banc.Egal("majuscules", "MY GAMES", d.Traduit("MES JEUX"));
            Banc.Egal("lignes", "Restore\r\nMy Games", d.Traduit("Rétablir\r\nMes jeux"));
            Banc.Egal("retour à la ligne dans le texte", "Line one\nLine two", d.Traduit("Ligne un\nLigne deux"));
            Banc.Egal("retour Windows reconnu", "Line one\r\nLine two", d.Traduit("Ligne un\r\nLigne deux"));
            Banc.Egal("phrases à la suite", "Done. Nothing was changed.", d.Traduit("Terminé. Rien n'a été modifié."));
            Banc.Egal("morceaux séparés par un point médian", "My Games · 12 GB", d.Traduit("Mes jeux · 12 Go"));
            Banc.Egal("mnémonique et symbole gardés", "✓  Restore", d.Traduit("✓  Rétablir"));
            Banc.Egal("inconnu : le français reste", "Phrase jamais vue", d.Traduit("Phrase jamais vue"));
            Banc.Egal("déjà en anglais : inchangé", "Restore", d.Traduit("Restore"));
            Banc.Egal("vide", "", d.Traduit(""));
            Banc.Verifie("nul", true, d.Traduit(null) == null);
            Banc.Verifie("connu : sait dire ce qui manque", true, d.Connu("Fortnite") && d.Connu("Rétablir") && !d.Connu("Phrase jamais vue"));

            // Une entrée sert aussi en partie : l'écran retire un symbole, ou montre une seule ligne d'une fiche.
            var parts = new Langue.Dictionnaire(new[]
            {
                "🖱 Souris & clavier\t🖱 Mouse & keyboard", "· Redémarrage\t· Restart",
                "Registre : {0}⏎Redémarrage : {1}  ·  Contrepartie : {2}⏎Commande : {3}\tRegistry: {0}⏎Restart: {1}  ·  Trade-off: {2}⏎Command: {3}",
                "Ligne une⏎Ligne deux\tEverything in one line", "oui\tyes"
            });
            Banc.Egal("symbole retiré à l'écran", "Mouse & keyboard", parts.Traduit("Souris & clavier"));
            Banc.Egal("mention ajoutée à la suite", "Mouse & keyboard · Restart", parts.Traduit("Souris & clavier · Redémarrage"));
            Banc.Egal("une ligne d'une fiche", "Restart: yes  ·  Trade-off: 3", parts.Traduit("Redémarrage : oui  ·  Contrepartie : 3"));
            Banc.Egal("dernière ligne, numéro de valeur recalé", "Command: x.exe", parts.Traduit("Commande : x.exe"));
            Banc.Egal("lignes en nombre différent : pas de morceau", "Ligne une", parts.Traduit("Ligne une"));

            // Du plus grand morceau au plus petit : une ligne connue en entier n'est pas coupée à son tiret.
            var ordre = new Langue.Dictionnaire(new[]
            {
                "Lance le jeu — sans risque.\tStarts the game, no risk.", "Compte\tAccount", "{0}Mo{1}\t{0}MB{1}", "{0} dans {1}\t{0} in {1}",
                "Nom du réglage\tSetting name", "(redémarrage requis)\t(restart required)"
            });
            Banc.Egal("ligne avec un tiret, suivie d'une autre ligne", "Starts the game, no risk.\n\nAccount", ordre.Traduit("Lance le jeu — sans risque.\n\nCompte"));
            Banc.Egal("ligne avec un tiret, précédée d'une mention", "Account · Starts the game, no risk.", ordre.Traduit("Compte · Lance le jeu — sans risque."));
            Banc.Egal("unité jamais remplacée au milieu d'un mot", "Active le Mode Jeu", ordre.Traduit("Active le Mode Jeu"));
            Banc.Egal("unité collée au nombre", "12MB", ordre.Traduit("12Mo"));
            Banc.Egal("mention après deux espaces", "Setting name  (restart required)", ordre.Traduit("Nom du réglage  (redémarrage requis)"));
            Banc.Egal("jamais un seul mot traduit dans une phrase inconnue", "Compare dans ton jeu, avant et après la partie", ordre.Traduit("Compare dans ton jeu, avant et après la partie"));

            var fins = new Langue.Dictionnaire(new[]
            {
                "Écran bleu : les codes\tBlue screen: the codes", "Écran {0}\tMonitor {0}", "(redémarrage requis)\t(restart required)", "{0} dans {1}\t{0} in {1}",
                "Une phrase. Une autre.\tOne sentence, then another.", "Et une note.\tAnd a note.", "Pour\tPros", "Aucun gain trouvé dans les sources lues.\tNo gain found.",
                "{0} changerait :\t{0} would change:", "Compétition\tCompetition", "bibliothèque manquante\tmissing library", "bibliothèques manquantes\tmissing libraries",
                "{0} (vcruntime) — jeux qui refusent\t{0} (vcruntime): games that refuse", "démarrage chargé\theavy startup"
            });
            Banc.Egal("nom suivi d'une mention", "Blue screen: the codes  (restart required)", fins.Traduit("Écran bleu : les codes  (redémarrage requis)"));
            Banc.Egal("description suivie d'une note", "One sentence, then another. And a note.", fins.Traduit("Une phrase. Une autre. Et une note."));
            Banc.Egal("petit modèle jamais préféré à la phrase connue", "Pros: No gain found.", fins.Traduit("Pour : Aucun gain trouvé dans les sources lues."));
            Banc.Egal("valeur entre guillemets", "\"Competition\" would change:", fins.Traduit("« Compétition » changerait :"));
            Banc.Egal("nombre et mots", "3 missing libraries", fins.Traduit("3 bibliothèques manquantes"));
            Banc.Egal("nombre et mots dans un modèle", "1 missing library (vcruntime): games that refuse", fins.Traduit("1 bibliothèque manquante (vcruntime) — jeux qui refusent"));
            Banc.Egal("liste à virgules, toute connue", "missing libraries, heavy startup", fins.Traduit("bibliothèques manquantes, démarrage chargé"));
            Banc.Egal("liste à virgules, en partie inconnue", "bibliothèques manquantes, lune", fins.Traduit("bibliothèques manquantes, lune"));

            Banc.Titre("Langue : phrases composées, avec le dictionnaire livré");
            var vrai = new Langue.Dictionnaire(TextesAppli.Fichier().Replace("\r", "").Split('\n'));
            Banc.Egal("état puis modèle", "Compliant. Recommended optimizations: 32/36 applied", vrai.Traduit("Conforme. Optimisations recommandées : 32/36 appliquées"));
            Banc.Egal("état puis panne", "Priority. GPU driver: 4 error(s) in 14 days — the #1 lead for game crashes", vrai.Traduit("Prioritaire. Pilote GPU : 4 erreur(s) en 14 j — piste n°1 des crashs de jeux"));
            Banc.Egal("valeur pas encore mesurée", "CPU — 1 core: —", vrai.Traduit("CPU — 1 cœur : —"));
            Banc.Egal("l'unité « s » reste en minuscule", "60 s", vrai.Traduit("60 s"));
            Banc.Egal("composant et son nom", "CPU  /  Processor", vrai.Traduit("CPU  /  Processeur"));
            Banc.Verifie("nombre en tête d'une phrase connue", true, vrai.Traduit("10 programmes se lancent à CHAQUE allumage : le PC démarre plus lentement et garde des poids en fond. Le panneau « Programmes au démarrage » permet d'en couper — gratuit, réversible, sans rien désinstaller.").IndexOf("démarre", StringComparison.Ordinal) < 0);
            Banc.Verifie("bilan d'enquête", true, vrai.Traduit("J'ai enquêté sur ton PC (« ça rame en jeu ») — 3 causes trouvées, de la plus lourde à la plus légère. Chaque carte porte sa correction gratuite quand j'en ai une :").IndexOf("légère", StringComparison.Ordinal) < 0);

            Banc.Titre("Langue : choix");
            Banc.Egal("choix enregistré", "en", Langue.Choisie("en", "fr-FR"));
            Banc.Egal("choix enregistré, blancs", "fr", Langue.Choisie(" fr\r\n", "en-US"));
            Banc.Egal("premier lancement, Windows en français", "fr", Langue.Choisie(null, "fr-CA"));
            Banc.Egal("premier lancement, Windows en allemand", "en", Langue.Choisie("", "de-DE"));
            Banc.Egal("fichier abîmé", "en", Langue.Choisie("xx", "en-GB"));
            Banc.Verifie("sans anglais chargé, rien ne change", true, Langue.T("Rétablir") == "Rétablir");

            Banc.Titre("Langue : question en anglais au Copilote");
            Banc.Egal("mots traduits", "comment réduire latence", Langue.Question("How to reduce input lag?"));
            Banc.Egal("les noms restent", "optimiser fortnite", Langue.Question("optimize Fortnite"));

            Banc.Titre("Langue : recherches, filtres et dates, une fois l'anglais chargé");
            try
            {
                Langue.Charge("Mes jeux\tMy Games\nProfil ONYX (*.txt)\tONYX profile (*.txt)\n");
                Banc.Egal("la recherche voit les deux langues", "Mes jeux My Games", Langue.Deux("Mes jeux"));
                Banc.Egal("filtre : seul le libellé change", "ONYX profile (*.txt)|*.txt", Langue.Filtre("Profil ONYX (*.txt)|*.txt"));
                Banc.Egal("question ramenée au français", "comment réduire latence", Langue.Recherche("How to reduce input lag?"));
                Banc.Egal("nombres anglais", "1.5", 1.5.ToString(Langue.Culture));
                int[] jeu = { 730 };
                Banc.Verifie("Steam répond en anglais", true, Actus.UrlFluxSteam(730).EndsWith("l=english") && FicheSteam.Url(jeu).Contains("english")
                    && OffresSources.UrlFichesSteam(jeu).Contains("english") && OffresSources.UrlRechercheSteam("", 0, 0, false, false, 0).Contains("&l=english"));
                Banc.Verifie("prix toujours en euros", true, OffresSources.UrlRechercheSteam("", 0, 0, false, false, 0).Contains("cc=fr"));
                Banc.Verifie("sites d'actus en anglais", true, Actus.Sources.Length == 4 && Actus.Sources.All(s => s.Url.StartsWith("https://") && !s.Nom.Contains("(EN)") && !s.Url.Contains("jeuxvideo")));
                var succes = new SuccesSteam.Noeud();
                succes.Enfants.Add(new SuccesSteam.Noeud { Nom = "french", Texte = "Les Amants" });
                succes.Enfants.Add(new SuccesSteam.Noeud { Nom = "english", Texte = "The Lovers" });
                Banc.Egal("nom d'un succès en anglais", "The Lovers", SuccesSteam.Traduit(succes));
            }
            finally { Langue.Charge(null); }
            Banc.Egal("en français, rien ne bouge", "Mes jeux · how · 1,5", Langue.Deux("Mes jeux") + " · " + Langue.Recherche("how") + " · " + 1.5.ToString(Langue.Culture));

            Extracteur();
            Couverture();
        }

        private static void Extracteur()
        {
            Banc.Titre("Langue : textes lus dans le code");
            Func<string, string> lit = c => string.Join(" | ", TextesAppli.Lit(c));
            Banc.Egal("texte simple", "Mes jeux", lit("b.Text = \"Mes jeux\";"));
            Banc.Egal("concaténation", "{0} jeux trouvés sur {1}", lit("x = n + \" jeux trouvés\" + \" sur \" + total.ToString(\"0.0\");"));
            Banc.Egal("choix dans la phrase", "Pilote {0} aujourd'hui | à jour | en retard", lit("var t = \"Pilote \" + (ok ? \"à jour\" : \"en retard\") + \" aujourd'hui\";"));
            Banc.Egal("texte écrit dans une tâche de fond", "Lecture finie", lit("Task.Run(() => { x.Text = \"Lecture finie\"; });"));
            Banc.Egal("commande lancée : muette", "", lit("Sys.Run(\"Outil machin\", a);"));
            Banc.Egal("choix dans l'ordre", "Lecture des jeux… | Prêt à jouer", lit("x = a ? \"Lecture des jeux…\" : \"Prêt à jouer\";"));
            Banc.Egal("interpolation", "Il reste {0} Go sur {1}", lit("x = $\"Il reste {libre:0.0} Go sur {(a ? 1 : 2)}\";"));
            Banc.Egal("modèle de string.Format", "Gain de {0} images", lit("string.Format(\"Gain de {0:0.0} images\", g);"));
            Banc.Egal("retour à la ligne", "Ligne un⏎Ligne deux", lit("x = \"Ligne un\\r\\nLigne deux\";"));
            Banc.Egal("texte tel quel", "Ouvre le \"dossier\" du jeu", lit("x = @\"Ouvre le \"\"dossier\"\" du jeu\";"));
            Banc.Egal("commentaires ignorés", "", lit("// \"Mes jeux à moi\"\n/* \"Tes jeux à toi\" */"));
            Banc.Egal("registre, adresses et commandes ignorés", "", lit("a(@\"SOFTWARE\\Microsoft\\Windows\", \"https://exemple.fr/une page\", \"powercfg /setactive x\", \"SystemResponsiveness\");"));
        }

        private static void Couverture()
        {
            Banc.Titre("Langue : tout le code a sa traduction");
            string[] manques = TextesAppli.Manques();
            foreach (string m in manques.Take(8)) Banc.Verifie("sans traduction : " + m.Substring(0, Math.Min(90, m.Length)), true, false);
            Banc.Egal("textes de l'interface sans anglais (liste : « -- app-textes fichier »)", "0", manques.Length.ToString());

            Banc.Titre("Langue : traductions sans dégât");
            int n = 0;
            foreach (string l in Langue.Lignes(TextesAppli.Fichier()))
            {
                string[] p = l.Split('\t');
                if (p.Length != 2) continue;
                n++;
                Func<string, string> trous = s => string.Join(",", Regex.Matches(s, "\\{\\d+\\}").Select(x => x.Value).OrderBy(x => x, StringComparer.Ordinal));
                if (trous(p[0]) != trous(p[1])) Banc.Verifie("mêmes valeurs : " + p[0], true, false);
                if (Regex.IsMatch(p[1], "\\+\\s?\\d+\\s?%?\\s?FPS") && !Regex.IsMatch(p[0], "\\+\\s?\\d+\\s?%?\\s?(?:de )?FPS")) Banc.Verifie("aucun gain inventé : " + p[1], true, false);
            }
            Banc.Verifie("dictionnaire fourni", true, n > 5000);
        }
    }
}
