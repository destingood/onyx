using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BTOptimizer
{
    /// <summary>
    /// Revenir en arrière, partie qui touche au PC : défaire tout ce qu'ONYX a posé (réglages, pilote
    /// NVIDIA, réseau, services, réglages de jeux), et tenir la liste du dernier lot appliqué.
    /// Utilisé par la page Optimiser et par la désinstallation (« -revert onyx »).
    /// </summary>
    internal static class RetourMachine
    {
        internal sealed class Rapport
        {
            public EngineResult Reglages;                          // null : aucun réglage à défaire
            public readonly List<string> Faits = new List<string>();
            public readonly List<string> Echecs = new List<string>();

            public bool Vide { get { return Reglages == null && Faits.Count == 0 && Echecs.Count == 0; } }
            public bool Complet { get { return Echecs.Count == 0 && (Reglages == null || (!Reglages.PrepFailed && Reglages.Ko == 0)); } }

            public string Texte()
            {
                if (Vide) return "ONYX n'a rien posé sur ce PC : rien à rétablir.";
                return (Reglages == null ? "" : Reglages.Bilan(false) + Reglages.Details())
                     + (Faits.Count > 0 ? "\n\nRemis aussi : " + string.Join(", ", Faits) + "." : "")
                     + (Echecs.Count > 0 ? "\n\nPas pu être remis : " + string.Join(", ", Echecs) + "." : "");
            }
        }

        /// <summary>Réglages du catalogue qu'ONYX a posés sur ce PC, d'après ses deux journaux.</summary>
        public static List<Tweak> Poses(List<Tweak> all)
        {
            List<string> ids = Retour.Poses(EtatOrigineMachine.Ids(), TweakDrift.Load().Select(e => e.Id));
            return all.Where(t => ids.Contains(t.Id)).ToList();
        }

        /// <summary>
        /// Défait tout ce qu'ONYX a posé, et seulement cela. Chaque étape est isolée : une qui échoue
        /// est nommée dans le rapport et n'empêche pas les suivantes. Le lancement d'ONYX avec Windows
        /// n'est pas touché : c'est un choix d'usage, pas un réglage (la désinstallation le retire).
        /// </summary>
        public static Rapport Tout(List<Tweak> all, Action<string, int> log)
        {
            var rap = new Rapport();
            // Les tâches d'abord : sinon le gardien réappliquerait le profil à la prochaine ouverture de session.
            Etape(rap, "gardien de démarrage", Sys.GuardExists, () => Sys.SetGuard(false, "", log));
            Etape(rap, "overclocking GPU au démarrage", Sys.OcGuardExists, () => Sys.SetOcGuard(false, "", log));

            List<Tweak> poses = Poses(all);
            if (poses.Count > 0)
            {
                rap.Reglages = Engine.Run(poses, false, true, false, log);
                if (rap.Reglages.PrepFailed) return rap;   // pas de sauvegarde, pas de modification
            }

            int pl;
            Etape(rap, "fréquences et puissance du GPU", () => Sys.LoadGpuOcConfig(out pl) || File.Exists(AppPaths.File("bt-kboost.txt")),
                () =>
                {
                    KBoost.Desactiver(log);
                    if (!Sys.ResetGpuLocks(log)) return false;
                    Sys.OublieGpuOc();   // sinon la valeur enregistrée serait « à remettre » à chaque fois
                    return true;
                });
            Etape(rap, "profils NVIDIA des jeux", () => File.Exists(AppPaths.File("bt-nvprofil.txt")),
                () => { NvProfilMachine.Retablit(log); return !File.Exists(AppPaths.File("bt-nvprofil.txt")); });
            Etape(rap, "profil NVIDIA global", () => { NvProfile.Kind k; DateTime d; return NvProfile.Applique(out k, out d) && k != NvProfile.Kind.Defaut; },
                () => NvProfile.Retire(log));
            Etape(rap, "priorité réseau des jeux", () => QosGaming.Existantes().Count > 0,
                () => { QosGaming.Retirer(log); return QosGaming.Existantes().Count == 0; });
            Etape(rap, "taille des paquets réseau (MTU)", () => MobileNet.HasBackup, () => MobileNet.RevertMtu(log));
            Etape(rap, "services arrêtés à la main", () => InventaireServices.Journal().Count > 0,
                () => { int n = InventaireServices.Journal().Count; return InventaireServices.Restaure(new ActionsServices(), log) == n; });
            Etape(rap, "réglages de Fortnite", () => ReglagesFortnite.Etat().Count > 0,
                () => { log("Fortnite : " + ReglagesFortnite.Retablit(), 0); return ReglagesFortnite.Etat().Count == 0; });
            Etape(rap, "réglages de Call of Duty", () => ReglagesCod.Etat().Count > 0,
                () => { log("Call of Duty : " + ReglagesCod.Retablit(), 0); return ReglagesCod.Etat().Count == 0; });
            Etape(rap, "réglages de Cyberpunk 2077", () => ReglagesCyberpunk.Etat().Count > 0,
                () => { log("Cyberpunk 2077 : " + ReglagesCyberpunk.Retablit(), 0); return ReglagesCyberpunk.Etat().Count == 0; });
            Etape(rap, "overlay de Steam", () => Surcouches.SteamModifie, () =>
                {
                    string erreur = Surcouches.RetablitSteam(log);
                    if (erreur != null) log("Overlay de Steam : " + erreur, 2);
                    return erreur == null;
                });
            return rap;
        }

        private static void Etape(Rapport rap, string nom, Func<bool> aFaire, Func<bool> defait)
        {
            try
            {
                if (!aFaire()) return;
                if (defait()) rap.Faits.Add(nom); else rap.Echecs.Add(nom);
            }
            catch (Exception ex)
            {
                rap.Echecs.Add(nom);
                JournalTechnique.Echec("RetourMachine/" + nom, ex);
            }
        }

        // ------------------------------------------------------------------
        //  Dernier lot
        // ------------------------------------------------------------------

        private static string CheminLot { get { return AppPaths.File("bt-dernier-lot.txt"); } }

        /// <summary>Le gardien réapplique un profil sans que personne l'ait demandé : il ne remplace pas le lot.</summary>
        public static bool LotSuspendu;

        [ThreadStatic] private static bool _cumule;
        [ThreadStatic] private static bool _entame;

        /// <summary>« Optimiser et mesurer » applique par étapes : elles forment un seul lot.</summary>
        public static IDisposable Operation() { _cumule = true; _entame = false; return new Fin(); }

        private sealed class Fin : IDisposable { public void Dispose() { _cumule = false; _entame = false; } }

        public static List<string> Lot()
        {
            try
            {
                string[] lignes = null;
                EcritureSure.Insiste(() => { if (File.Exists(CheminLot)) lignes = File.ReadAllLines(CheminLot); });
                return lignes == null ? new List<string>() : Retour.Poses(lignes, null);
            }
            catch (Exception) { return new List<string>(); }   // illisible : pas de lot proposé, « Tout rétablir » reste
        }

        public static void NoteLot(IEnumerable<string> ecrits, ICollection<string> dejaEnPlace, int demandes)
        {
            if (LotSuspendu) return;
            List<string> avant = Lot();
            bool suite = _cumule && _entame;
            // Première étape d'une opération : le lot précédent ne doit pas s'y mélanger.
            List<string> lot = Retour.NouveauLot(_cumule && !suite ? null : avant, ecrits, dejaEnPlace, demandes, _cumule);
            if (lot.Count == 0) return;
            _entame = _cumule;
            Ecrit(lot);
        }

        public static void OublieDuLot(IEnumerable<string> retablis)
        {
            List<string> avant = Lot();
            if (avant.Count > 0) Ecrit(Retour.SansRetablis(avant, retablis));
        }

        private static void Ecrit(List<string> lot)
        {
            try { if (lot.Count == 0) EcritureSure.Efface(CheminLot); else EcritureSure.Lignes(CheminLot, lot); }
            catch (Exception ex) { JournalTechnique.Echec("RetourMachine.Ecrit", ex); }
        }
    }
}
