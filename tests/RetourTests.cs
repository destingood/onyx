using System;
using System.Collections.Generic;
using System.IO;

namespace BTOptimizer.Tests
{
    /// <summary>Revenir en arrière : défaire ce qu'ONYX a posé (et rien d'autre), le dernier lot,
    /// et la désinstallation, qui ne doit laisser ni réglage oublié ni tâche orpheline.</summary>
    internal static class RetourTests
    {
        public static void Tout()
        {
            Banc.Titre("Retour en arrière et désinstallation");
            Pur();
            Migration();
            Ecrans();
            Installateur();
        }

        private static string J(IEnumerable<string> l) { return string.Join(",", l); }

        private static void Pur()
        {
            Banc.Egal("posés : union des deux journaux, sans doublon", "a,b,c",
                J(Retour.Poses(new[] { "a", "b" }, new[] { "b", "c", "", null })));
            Banc.Egal("posés : journaux absents", "", J(Retour.Poses(null, null)));

            Banc.Egal("lot : ce qui était déjà en place n'en fait pas partie", "b,c",
                J(Retour.NouveauLot(null, new[] { "a", "b", "c" }, new HashSet<string> { "a" }, 3, false)));
            Banc.Egal("lot : un interrupteur seul ne remplace pas le lot précédent", "x,y",
                J(Retour.NouveauLot(new[] { "x", "y" }, new[] { "b" }, new HashSet<string>(), 1, false)));
            Banc.Egal("lot : tout était déjà en place, le précédent reste", "x,y",
                J(Retour.NouveauLot(new[] { "x", "y" }, new[] { "a", "b" }, new HashSet<string> { "a", "b" }, 2, false)));
            Banc.Egal("lot : une optimisation mesurée cumule ses étapes", "x,b",
                J(Retour.NouveauLot(new[] { "x" }, new[] { "b" }, new HashSet<string>(), 1, true)));
            Banc.Egal("lot : ce qui est rétabli en sort", "a", J(Retour.SansRetablis(new[] { "a", "b" }, new[] { "b" })));

            Banc.Egal("trois tâches planifiées connues", "3", Retour.Taches.Length.ToString());
            Banc.Egal("bilan simple", "3 réglages appliqués.", Retour.Bilan(true, 3, 0, "", false, null));
            Banc.Egal("bilan au singulier", "1 réglage rétabli.", Retour.Bilan(false, 1, 0, "", false, null));
            Banc.Egal("bilan complet", "2 réglages appliqués, 1 en échec, 4 non confirmé(s). Redémarre le PC pour finir.",
                Retour.Bilan(true, 2, 1, ", 4 non confirmé(s)", true, null));
            Banc.Egal("bilan : sauvegarde impossible", "Rien n'a été modifié : disque plein", Retour.Bilan(true, 0, 0, "", false, "disque plein"));
        }

        private static void Migration()
        {
            string racine = Path.Combine(Path.GetTempPath(), "onyx-banc-" + Guid.NewGuid().ToString("N"));
            string de = Path.Combine(racine, "de"), vers = Path.Combine(racine, "vers");
            try
            {
                Directory.CreateDirectory(de);
                Directory.CreateDirectory(vers);
                foreach (string f in new[] { "bt-etat-origine.json", "bt-nvidia-sur.nip", "bt-appliques.txt" })
                    File.WriteAllText(Path.Combine(de, f), "origine");
                File.WriteAllText(Path.Combine(vers, "bt-appliques.txt"), "déjà là");
                AppPaths.Migre(de, vers);
                Banc.Verifie("migration : l'état d'origine suit (sans lui, « Rétablir » perd l'état exact)", true,
                    File.Exists(Path.Combine(vers, "bt-etat-origine.json")));
                Banc.Verifie("migration : le profil NVIDIA suit", true, File.Exists(Path.Combine(vers, "bt-nvidia-sur.nip")));
                Banc.Egal("migration : jamais d'écrasement", "déjà là", File.ReadAllText(Path.Combine(vers, "bt-appliques.txt")));
            }
            finally { try { Directory.Delete(racine, true); } catch { } }   // dossier temporaire du banc
        }

        private static void Ecrans()
        {
            Func<string, string> src = f => CatalogueTests.Source(f) ?? "";
            Banc.Verifie("Optimiser : « Tout rétablir » ne réécrit plus tout le catalogue", false, src("PageOptimisations.cs").Contains("Batch(t => true, false"));
            Banc.Verifie("Optimiser : un lot se termine par son bilan", true, src("PageOptimisations.cs").Contains(".Bilan(apply)"));
            Banc.Verifie("fiche d'un jeu : le nombre annoncé vient du résultat", false, src("GameDetailForm.cs").Contains("n + \" optimisation(s) appliquée(s)"));
            Banc.Verifie("import de profil : le nombre annoncé vient du résultat", false, src("DashboardForm.cs").Contains("list.Count + \" optimisation(s) du profil appliquée(s)"));
            Banc.Verifie("ligne de commande : « -revert onyx »", true, src("Cli.cs").Contains("\"onyx\""));
            Banc.Verifie("fenêtre classique : les échecs sont dits", true, src("MainForm.cs").Contains("res.Bilan("));
            string r = src("RetourMachine.cs");
            foreach (string appel in new[] { "NvProfilMachine.Retablit", "NvProfile.Retire", "QosGaming.Retirer", "InventaireServices.Restaure",
                "MobileNet.RevertMtu", "ReglagesFortnite.Retablit", "ReglagesCod.Retablit", "ReglagesCyberpunk.Retablit", "SetGuard(false", "SetOcGuard(false" })
                Banc.Verifie("retour complet : " + appel, true, r.Contains(appel));
        }

        private static void Installateur()
        {
            string iss = CatalogueTests.Source(Path.Combine("..", "installer", "BTOptimizer.iss")) ?? "";
            string des = CatalogueTests.Source(Path.Combine("..", "installer", "Desinstallation.iss")) ?? "";
            Banc.Verifie("installateur : le module de désinstallation est inclus", true, iss.Contains("#include \"Desinstallation.iss\""));
            Banc.Verifie("désinstallation : propose de tout remettre", true, des.Contains("-revert onyx"));
            foreach (string t in Retour.Taches)
                Banc.Verifie("désinstallation : retire la tâche " + t, true, des.Contains(t));
            // Les noms viennent des fichiers qui créent les tâches : un renommage ne doit pas laisser d'orpheline.
            string crea = (CatalogueTests.Source("AppAutostart.cs") ?? "") + (CatalogueTests.Source("Sys.cs") ?? "");
            foreach (string t in Retour.Taches)
                Banc.Verifie("la tâche " + t + " est bien celle qu'ONYX crée", true, crea.Contains("\"" + t + "\""));
            Banc.Verifie("désinstallation : l'état d'origine n'est effacé qu'après le retour", false, iss.Contains("Name: \"{app}\\bt-*"));
            Banc.Verifie("désinstallation : les documents déposés par l'utilisateur restent", false, iss.Contains("filesandordirs; Name: \"{localappdata}\\ONYX\""));
            Banc.Verifie("désinstallation : l'état gardé survit aux consignes des versions <= 16.20", true, des.Contains("Abrite(True)") && des.Contains("usPostUninstall then Abrite(False)"));
            Banc.Verifie("désinstallation : jamais de redémarrage imposé", false, des.Contains("UninstallNeedRestart") || des.Contains("shutdown"));
        }
    }
}
