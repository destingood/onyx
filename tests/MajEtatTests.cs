using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace BTOptimizer.Tests
{
    /// <summary>Contrat de mise à jour montré par l'interface web, signature des installateurs et notes de version.</summary>
    internal static class MajEtatTests
    {
        public static void Tout()
        {
            Etapes();
            Debit();
            Erreurs();
            Instantane();
            JournalDesEtapes();
            VersionDAvant();
            Reprise();
            Medias();
            Signature();
            OutilDeSignature();
            Notes();
            Cablage();
        }

        /// <summary>« -- cle-maj » puis « -- signe-maj », comme la CI, avec une clé jetable.</summary>
        private static void OutilDeSignature()
        {
            string dossier = Path.Combine(Path.GetTempPath(), "onyx-cle-" + Guid.NewGuid().ToString("N")), avant = Environment.GetEnvironmentVariable("ONYX_MAJ_CLE");
            TextWriter sortie = Console.Out, erreur = Console.Error;
            Directory.CreateDirectory(dossier);
            try
            {
                string cle = Path.Combine(dossier, "cle.pem"), exe = Path.Combine(dossier, "ONYX-Setup.exe");
                var dit = new StringWriter();
                Console.SetOut(dit); Console.SetError(TextWriter.Null);
                int cree = SigneMaj.Cree(cle), deuxFois = SigneMaj.Cree(cle), depot = SigneMaj.Cree(SiteTests.Chemin("cle-maj.pem"));
                File.WriteAllText(exe, "faux installateur");
                Environment.SetEnvironmentVariable("ONYX_MAJ_CLE", File.ReadAllText(cle));
                int signe = SignatureMaj.Exigee ? 0 : SigneMaj.Signe(exe, "v16.35");
                Environment.SetEnvironmentVariable("ONYX_MAJ_CLE", null);
                int sansCle = SigneMaj.Signe(exe, "v16.35");
                Console.SetOut(sortie); Console.SetError(erreur);

                Banc.Egal("clé créée, signature faite", "0/0", cree + "/" + signe);
                Banc.Egal("jamais de clé écrasée, ni écrite dans le dépôt, ni de signature sans clé", "1/1/1", deuxFois + "/" + depot + "/" + sansCle);
                Banc.Verifie("aucune clé dans le dépôt", false, File.Exists(SiteTests.Chemin("cle-maj.pem")));
                Banc.Verifie("la clé privée n'est pas affichée", false, dit.ToString().Contains("PRIVATE KEY"));
                if (SignatureMaj.Exigee) return;
                string publique = dit.ToString().Split('\n').Select(x => x.Trim()).First(x => x.StartsWith("MFkw", StringComparison.Ordinal));
                string sha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(exe)));
                Banc.Verifie("ONYX accepte le fichier signé par l'outil", true, SignatureMaj.Valide("16.35", sha, File.ReadAllText(exe + ".sig"), publique));
            }
            finally
            {
                Console.SetOut(sortie); Console.SetError(erreur);
                Environment.SetEnvironmentVariable("ONYX_MAJ_CLE", avant);
                Directory.Delete(dossier, true);
            }
        }

        private static void Etapes()
        {
            Banc.Egal("noms des états, dans l'ordre du contrat",
                "idle,checking,up-to-date,available,downloading,paused,verifying,ready,deferred-in-game,installing,error",
                string.Join(",", Enum.GetValues<MajEtat.Etape>().Select(MajEtat.Nom)));
            Banc.Egal("prête et un jeu tourne : reportée", "deferred-in-game", MajEtat.Nom(MajEtat.Suit(MajEtat.Etape.Prete, true)));
            Banc.Egal("le jeu se ferme : de nouveau prête", "ready", MajEtat.Nom(MajEtat.Suit(MajEtat.Etape.Reportee, false)));
            Banc.Egal("un jeu ne change pas un téléchargement demandé", "downloading", MajEtat.Nom(MajEtat.Suit(MajEtat.Etape.Telechargement, true)));
            Banc.Verifie("installation permise hors partie", true, MajEtat.Installable(MajEtat.Etape.Prete, false));
            Banc.Verifie("jamais d'installation pendant une partie", false,
                MajEtat.Installable(MajEtat.Etape.Prete, true) || MajEtat.Installable(MajEtat.Etape.Reportee, true));
            Banc.Verifie("rien à installer avant le contrôle du fichier", false,
                MajEtat.Installable(MajEtat.Etape.Controle, false) || MajEtat.Installable(MajEtat.Etape.Telechargement, false) || MajEtat.Installable(MajEtat.Etape.Disponible, false));
            Banc.Verifie("un téléchargement en pause ne s'installe pas et ne dépend pas du jeu", true,
                !MajEtat.Installable(MajEtat.Etape.Pause, false) && MajEtat.Suit(MajEtat.Etape.Pause, true) == MajEtat.Etape.Pause);
            Banc.Verifie("en fond : option cochée, hors partie", true, MajEtat.FondPermis(true, true, false));
            Banc.Verifie("en fond : pas pendant une partie si le report est coché", false, MajEtat.FondPermis(true, true, true));
            Banc.Verifie("en fond : rien sans l'option", false, MajEtat.FondPermis(false, false, false));
        }

        private static void Debit()
        {
            Banc.Egal("pourcentage", "64", MajEtat.Pourcent(64, 100).ToString());
            Banc.Egal("99,9 % n'est pas 100 %", "99", MajEtat.Pourcent(999, 1000).ToString());
            Banc.Egal("taille inconnue : 0", "0", MajEtat.Pourcent(5, 0).ToString());
            var d = new MajEtat.Debit();
            d.Note(0, 0);
            d.Note(1000000, 1);
            d.Note(2000000, 2);
            Banc.Egal("débit constant", "1000000", Math.Round(d.ParSeconde).ToString("0"));
            Banc.Egal("temps restant", "8", (d.Reste(2000000, 10000000) ?? -1).ToString());
            Banc.Verifie("sans mesure : temps restant inconnu", true, new MajEtat.Debit().Reste(0, 100) == null);
            d.Note(2000000, 2);
            Banc.Egal("deux relevés au même instant : pas de division par zéro", "1000000", Math.Round(d.ParSeconde).ToString("0"));
        }

        private static void Erreurs()
        {
            Banc.Verifie("réseau, serveur, fichier incomplet : on réessaie", true,
                new[] { MajEtat.Code.Reseau, MajEtat.Code.Serveur, MajEtat.Code.Incomplet }.All(MajEtat.Reessayable));
            Banc.Verifie("empreinte, signature, place, proxy : réessayer ne change rien", false,
                new[] { MajEtat.Code.Empreinte, MajEtat.Code.Signature, MajEtat.Code.Espace, MajEtat.Code.Proxy, MajEtat.Code.Annule }.Any(MajEtat.Reessayable));
            Banc.Egal("attente qui double", "2,4,8,16", string.Join(",", Enumerable.Range(0, 4).Select(i => MajEtat.Attente(i).TotalSeconds)));
            Banc.Egal("attente plafonnée", "60", MajEtat.Attente(20).TotalSeconds.ToString());
            Banc.Egal("proxy qui refuse", "proxy", MajEtat.NomCode(MajEtat.CodeHttp(407)));
            Banc.Egal("trop de demandes", "limite", MajEtat.NomCode(MajEtat.CodeHttp(429)));
            Banc.Egal("panne du serveur", "serveur", MajEtat.NomCode(MajEtat.CodeHttp(503)));
            Banc.Verifie("chaque code a un message", true, Enum.GetValues<MajEtat.Code>().Where(c => c != MajEtat.Code.Aucun && c != MajEtat.Code.Annule)
                .All(c => !string.IsNullOrWhiteSpace(MajEtat.Message(c))));
        }

        private static void Instantane()
        {
            var i = new MajEtat.Instantane { Etape = MajEtat.Etape.Telechargement, Courante = "16.35", Derniere = "16.36", Fait = 64, Total = 100, ParSeconde = 12, Reste = 3, Beta = true };
            Dictionary<string, object> o = MajEtat.Objet(i);
            string[] attendus = { "state", "currentVersion", "latestVersion", "channel", "percent", "bytesPerSecond", "transferredBytes", "totalBytes", "etaSeconds",
                "releaseDate", "releaseNotes", "mandatory", "lastCheckedAt", "errorCode", "message", "previousVersion", "signed",
                "sha256", "fullBytes", "changedFiles", "diskFreeBytes", "rollbackVersion", "rollback", "waitingForUac", "firstRun", "pack", "log", "options" };
            Banc.Egal("champs du contrat", string.Join(",", attendus), string.Join(",", o.Keys));
            Banc.Egal("canal", "beta", (string)o["channel"]);
            Banc.Egal("pourcentage calculé par C#", "64", o["percent"].ToString());
            Banc.Verifie("ce que le manifeste ne dit pas reste inconnu", true, new[] { "sha256", "fullBytes", "changedFiles", "diskFreeBytes", "rollbackVersion", "pack" }.All(c => o[c] == null));
            Banc.Verifie("une copie ne change pas avec l'original", true, Copie(i));
            string[] gestes = { "verifier", "telecharger", "annuler", "installer", "ignorer", "notes-vues", "pause", "revenir" };
            Banc.Verifie("gestes permis", true, gestes.All(MajEtat.GesteConnu) && !MajEtat.GesteConnu("lancer") && !MajEtat.GesteConnu(null));
            Banc.Verifie("options permises", true, new[] { "beta", "fond", "jeu", "auto" }.All(MajEtat.OptionConnue) && !MajEtat.OptionConnue("depot") && !MajEtat.OptionConnue(null));
        }

        /// <summary>Le journal montré est celui des étapes franchies, relu après un redémarrage.</summary>
        private static void JournalDesEtapes()
        {
            var j = new List<MajEtat.Passage>();
            var t = new DateTime(2027, 1, 2, 14, 5, 9, DateTimeKind.Utc);
            MajEtat.Inscrit(j, MajEtat.Etape.Recherche, null, MajEtat.Code.Aucun, t);
            Banc.Egal("une simple recherche n'encombre pas le journal", "0", j.Count.ToString());
            MajEtat.Inscrit(j, MajEtat.Etape.Telechargement, "16.37", MajEtat.Code.Aucun, t);
            MajEtat.Inscrit(j, MajEtat.Etape.Telechargement, "16.37", MajEtat.Code.Aucun, t.AddSeconds(1));
            MajEtat.Inscrit(j, MajEtat.Etape.Erreur, "16.37", MajEtat.Code.Empreinte, t.AddSeconds(2));
            Banc.Egal("une étape n'est écrite qu'une fois", "2", j.Count.ToString());
            Banc.Egal("ligne écrite", "2027-01-02T14:05:11Z|error|16.37|empreinte", MajEtat.Ligne(j[1]));
            Banc.Egal("ligne relue", MajEtat.Ligne(j[1]), MajEtat.Ligne(MajEtat.Passe(MajEtat.Ligne(j[1]))));
            Banc.Verifie("ligne abîmée : ignorée", true, MajEtat.Passe("") == null && MajEtat.Passe("hier|error|1|x") == null && MajEtat.Passe("2027-01-02T14:05:11Z|inconnu||") == null);
            for (int i = 0; i < 90; i++) MajEtat.Inscrit(j, i % 2 == 0 ? MajEtat.Etape.Pause : MajEtat.Etape.Telechargement, "16.37", MajEtat.Code.Aucun, t.AddMinutes(i + 1));
            Banc.Egal("journal borné", "40", j.Count.ToString());
        }

        /// <summary>Retour à la version précédente : la plus récente des anciennes, jamais un brouillon ni une préversion.</summary>
        private static void VersionDAvant()
        {
            Func<string, Version> v = s => s == null ? null : new Version(s);
            Func<string, string[], string[], string> choix = (courante, versions, ecartees) =>
            {
                int k = MajLogique.ChoisitAvant(versions.Select(v).ToArray(), versions.Select(x => ecartees.Contains(x)).ToArray(), v(courante));
                return k < 0 ? "aucune" : versions[k];
            };
            var rien = new string[0];
            Banc.Egal("version précédente", "16.35", choix("16.36", new[] { "16.36", "16.34", "16.35" }, rien));
            Banc.Egal("préversion ou brouillon écarté", "16.34", choix("16.36", new[] { "16.35", "16.34" }, new[] { "16.35" }));
            Banc.Egal("aucune plus ancienne", "aucune", choix("16.36", new[] { "16.36", "16.40" }, rien));
            Banc.Egal("release sans installateur écartée", "16.30", choix("16.36", new[] { null, "16.30" }, rien));
            Banc.Egal("version installée inconnue : aucun retour proposé", "aucune", choix(null, new[] { "16.30" }, rien));
        }

        /// <summary>Un téléchargement ne reprend que sur un début du même fichier.</summary>
        private static void Reprise()
        {
            string a = new string('a', 64), b = new string('b', 64);
            Banc.Egal("reprise au dernier octet reçu", "500", MajLogique.Reprise(500, a, a, 1000).ToString());
            Banc.Egal("début d'un autre fichier : on recommence", "0", MajLogique.Reprise(500, b, a, 1000).ToString());
            Banc.Egal("début sans marque : on recommence", "0", MajLogique.Reprise(500, null, a, 1000).ToString());
            Banc.Egal("plus long que le fichier attendu : on recommence", "0", MajLogique.Reprise(1500, a, a, 1000).ToString());
            Banc.Egal("taille inconnue : on recommence", "0", MajLogique.Reprise(500, a, a, 0).ToString());
        }

        /// <summary>Médias d'un habillage publié : champs connus seulement, et jamais une adresse choisie par la page.</summary>
        private static void Medias()
        {
            Banc.Egal("média demandé", "heroVideoUrl", InterfaceWeb.MediaDrop(InterfaceWeb.Origine + "drop/16.37/heroVideoUrl"));
            Banc.Verifie("autre champ, autre site ou chemin détourné : refusé", true, InterfaceWeb.MediaDrop(InterfaceWeb.Origine + "drop/16.37/version") == null
                && InterfaceWeb.MediaDrop("https://x.fr/drop/16.37/heroVideoUrl") == null && InterfaceWeb.MediaDrop(InterfaceWeb.Origine + "drop/..%2F/heroVideoUrl") == null
                && InterfaceWeb.MediaDrop(null) == null);
            string ts = File.ReadAllText(SiteTests.Chemin("interface/src/installer/releasePack/releasePackSchema.ts"));
            Banc.Verifie("mêmes champs que le schéma de la page", true, InterfaceWeb.MediasDrop.All(c => ts.Contains(c + ":")));
            Banc.Egal("type d'une vidéo", "video/webm", InterfaceWeb.TypeMedia("https://github.com/a/b.webm"));
            Banc.Verifie("type inconnu : refusé", true, InterfaceWeb.TypeMedia("https://github.com/a/b.svg") == null && InterfaceWeb.TypeMedia("pas une adresse") == null);
        }

        private static bool Copie(MajEtat.Instantane i) { MajEtat.Instantane c = i.Copie(); i.Fait = 99; bool ok = c.Fait == 64; i.Fait = 64; return ok; }

        private static void Signature()
        {
            string empreinte = new string('a', 64);
            using (ECDsa cle = ECDsa.Create(ECCurve.NamedCurves.nistP256))
            {
                string publique = Convert.ToBase64String(cle.ExportSubjectPublicKeyInfo());
                string signee = SignatureMaj.Signe(cle, "v16.36", empreinte);
                Banc.Verifie("signature valable", true, SignatureMaj.Valide("v16.36", empreinte, signee, publique));
                Banc.Verifie("même version, écrite autrement", true, SignatureMaj.Valide("16.36", empreinte.ToUpperInvariant(), signee + "\n", publique));
                Banc.Verifie("autre fichier : refusé", false, SignatureMaj.Valide("v16.36", new string('b', 64), signee, publique));
                Banc.Verifie("ancien installateur présenté comme une nouvelle version : refusé", false, SignatureMaj.Valide("v16.37", empreinte, signee, publique));
                Banc.Verifie("signature absente ou illisible : refusée", false,
                    SignatureMaj.Valide("v16.36", empreinte, null, publique) || SignatureMaj.Valide("v16.36", empreinte, "pas du base64 !", publique) || SignatureMaj.Valide("v16.36", empreinte, "AAAA", publique));
                using (ECDsa autre = ECDsa.Create(ECCurve.NamedCurves.nistP256))
                    Banc.Verifie("signée par une autre clé : refusée", false, SignatureMaj.Valide("v16.36", empreinte, SignatureMaj.Signe(autre, "v16.36", empreinte), publique));
                Banc.Verifie("sans clé publique, rien n'est « valable »", false, SignatureMaj.Valide("v16.36", empreinte, signee, ""));
            }
            string src = CatalogueTests.Source("SignatureMaj.cs");
            Banc.Verifie("aucune clé privée dans le source", false, src.Contains("PRIVATE KEY") || src.Contains("ImportECPrivateKey"));
        }

        private const string Journal =
            "# Journal\n\n## v16.36 — la suite\n\n- **Deux écrans** : le second suit\n  le premier.\n- **Page plus rapide** : elle s'ouvre en 40 ms.\n- Correction du son coupé.\n\n"
            + "### Correctifs\n- **Un titre** : lisible.\n\n## v16.35 — avant\n\n- **Ancien** : texte avec `code` et [lien](https://x.y).\n\n## Autre titre\n- perdu\n";

        private static void Notes()
        {
            List<NotesVersion.Edition> l = NotesVersion.Lit(Journal, 5);
            Banc.Egal("versions lues", "16.36,16.35", string.Join(",", l.Select(v => v.Numero)));
            Banc.Egal("titre de la version", "la suite", l[0].Titre);
            Banc.Egal("points", "Deux écrans|Page plus rapide|Correction du son coupé|Un titre", string.Join("|", l[0].Points.Select(p => p.Titre)));
            Banc.Egal("phrase coupée dans le fichier, recollée", "le second suit le premier.", l[0].Points[0].Texte);
            Banc.Egal("familles", "nouveau,perf,correctif,correctif", string.Join(",", l[0].Points.Select(p => p.Famille)));
            Banc.Egal("mise en forme retirée", "texte avec code et lien.", l[1].Points[0].Texte);
            Banc.Egal("nombre de versions limité", "1", NotesVersion.Lit(Journal, 1).Count.ToString());
            Banc.Verifie("notes d'une release GitHub, sans titre de version", true, NotesVersion.Points("- **A** : b\n- **C** : d").Count == 2);
            Banc.Verifie("notes vides", true, NotesVersion.Points(null).Count == 0 && NotesVersion.Lit("", 3).Count == 0);
            Banc.Verifie("résumé lisible en 15 secondes", true, NotesVersion.Secondes(NotesVersion.Resume(l[0].Points)) <= 15);
            List<NotesVersion.Edition> vrai = NotesVersion.Lit(System.IO.File.ReadAllText(SiteTests.Chemin("CHANGELOG.md")), 20);
            Banc.Verifie("vrai journal : 20 versions, chacune avec des points", true, vrai.Count == 20 && vrai.All(v => v.Points.Count > 0));
            Banc.Verifie("vrai journal : résumé de la dernière version en 15 secondes au plus", true, NotesVersion.Secondes(NotesVersion.Resume(vrai[0].Points)) <= 15);

            // En anglais : titre et points traduits, famille décidée sur le français, et aucune version à moitié française.
            Func<string, string> mots = s => s == "v16.36 — la suite" ? "v16.36 — what's next" : s == "• Deux écrans : le second suit le premier." ? "• Two screens: the second follows the first."
                : s == "• Page plus rapide : elle s'ouvre en 40 ms." ? "• Faster page: it opens in 40 ms." : s == "• Correction du son coupé." ? "• Muted sound fixed." : s == "• Un titre : lisible." ? "• A title: readable." : s;
            List<NotesVersion.Edition> en = NotesVersion.Lit(Journal, 5, mots);
            Banc.Egal("en anglais, l'historique s'arrête avant la première version non traduite", "16.36 what's next", string.Join(",", en.Select(v => v.Numero + " " + v.Titre)));
            Banc.Egal("en anglais, points", "Two screens>the second follows the first.|Faster page>it opens in 40 ms.|Muted sound fixed>|A title>readable.", string.Join("|", en[0].Points.Select(p => p.Titre + ">" + p.Texte)));
            Banc.Egal("en anglais, mêmes familles", "nouveau,perf,correctif,correctif", string.Join(",", en[0].Points.Select(p => p.Famille)));
            try
            {
                Langue.Charge(TextesAppli.Fichier());
                List<NotesVersion.Edition> reel = NotesVersion.Lit(System.IO.File.ReadAllText(SiteTests.Chemin("CHANGELOG.md")), 15, Langue.T);
                Banc.Verifie("vrai journal en anglais : au moins les deux dernières versions, autant de points qu'en français", true, reel.Count >= 2 && reel[0].Numero == vrai[0].Numero && reel.Zip(vrai, (x, y) => x.Numero == y.Numero && x.Points.Count == y.Points.Count).All(x => x));
            }
            finally { Langue.Charge(null); }
        }

        private static void Cablage()
        {
            string upd = CatalogueTests.Source("Updater.cs"), mac = CatalogueTests.Source("MajEtatMachine.cs"), tdb = CatalogueTests.Source("DashboardForm.cs"), chat = CatalogueTests.Source("ChatActions.cs");
            Banc.Verifie("téléchargement refusé sans empreinte publiée", true, upd.Contains("if (string.IsNullOrEmpty(rel.Sha256))"));
            Banc.Verifie("signature contrôlée avant de garder le fichier", true, upd.IndexOf("SignatureMaj.Exigee", StringComparison.Ordinal) > 0);
            Banc.Verifie("lancement refusé sans empreinte", true, upd.Contains("le fichier n'a pas d'empreinte publiée, il n'a pas été lancé"));
            Banc.Verifie("installation : la partie est relue juste avant", true, mac.Contains("MajEtat.Installable(") && mac.Contains("EnJeu()"));
            Banc.Verifie("le Copilote contrôle aussi le fichier avant de le lancer", true, chat.Contains("Updater.LanceControle(file, rel.Sha256"));
            Banc.Verifie("installation automatique : même téléchargement que la page", true, CatalogueTests.Source("MajAuto.cs").Contains("MajEtatMachine.TelechargeVersion("));
            Banc.Verifie("interface web : plus de seconde fenêtre de mise à jour", true, tdb.Contains("MontreMajWeb()") && CatalogueTests.Source("InterfaceWebMajMachine.cs").Contains("EvenementWeb(\"vue\", \"maj\")"));
        }
    }
}
