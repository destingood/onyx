using System;
using System.Collections.Generic;
using System.Linq;

namespace BTOptimizer.Tests
{
    /// <summary>Profil par jeu : lancement/sortie, cible des cœurs, plan d'alimentation, état sur disque.</summary>
    internal static class ProfilJeuTests
    {
        public static void Tout()
        {
            Banc.Titre("Profil par jeu — décision et état");

            Banc.Verifie("jeu lancé : appliquer", true, ProfilJeu.Decide(null, "cs2") == ProfilJeu.Geste.Appliquer);
            Banc.Verifie("même jeu : rien (pas de ré-application toutes les 2 s)", true, ProfilJeu.Decide("cs2", "cs2") == ProfilJeu.Geste.Rien);
            Banc.Verifie("même jeu, casse différente : rien", true, ProfilJeu.Decide("CS2", "cs2") == ProfilJeu.Geste.Rien);
            Banc.Verifie("jeu fermé : retirer", true, ProfilJeu.Decide("cs2", null) == ProfilJeu.Geste.Retirer);
            Banc.Verifie("autre jeu : retirer d'abord", true, ProfilJeu.Decide("cs2", "valorant") == ProfilJeu.Geste.Retirer);
            Banc.Verifie("aucun jeu : rien", true, ProfilJeu.Decide(null, null) == ProfilJeu.Geste.Rien);

            long m;
            var preferes = new List<int> { 0, 1, 2, 3 };
            Banc.Verifie("Auto + topologie connue : CPU Sets", true, ProfilJeu.Cible("Auto", 0, preferes, out m) == ProfilJeu.Mode.CpuSets);
            Banc.Verifie("Auto + ancien masque, topologie inconnue : rien (masque ignoré)", true,
                ProfilJeu.Cible("Auto", 0xFFFE, new List<int>(), out m) == ProfilJeu.Mode.Aucun);
            Banc.Verifie("Manuel : affinité stricte", true, ProfilJeu.Cible("Manuel", 0xF0, preferes, out m) == ProfilJeu.Mode.Affinite && m == 0xF0);
            Banc.Verifie("« Manual » (valeur écrite par GameProfileForm) : affinité stricte", true,
                ProfilJeu.Cible("Manual", 0xF0, preferes, out m) == ProfilJeu.Mode.Affinite && m == 0xF0);
            Banc.Verifie("Manuel sans cœur : rien", true, ProfilJeu.Cible("Manuel", 0, preferes, out m) == ProfilJeu.Mode.Aucun);
            Banc.Verifie("mode inconnu : rien", true, ProfilJeu.Cible("Désactivé", 0xF0, preferes, out m) == ProfilJeu.Mode.Aucun);

            Banc.Verifie("plan Performances (majuscules) : pas de bascule", false, ProfilJeu.DoitBasculer(ProfilJeu.PlanPerformances.ToUpperInvariant()));
            Banc.Verifie("plan illisible : pas de bascule", false, ProfilJeu.DoitBasculer(null));
            Banc.Verifie("plan Équilibré : bascule", true, ProfilJeu.DoitBasculer("381b4222-f694-41f0-9685-ff5bb260df2e"));

            Banc.Verifie("« Performances optimales » (eb61) : pas de bascule", false, ProfilJeu.DoitBasculer("e9a42b02-d5df-448d-aa00-03f14749eb61"));
            Banc.Verifie("« Performances optimales » (copie eb62) : pas de bascule", false, ProfilJeu.DoitBasculer("E9A42B02-D5DF-448D-AA00-03F14749EB62"));

            Banc.Verifie("powercfg en français : GUID lu", true, ProfilJeu.GuidPlan(
                "GUID du mode de gestion de l'alimentation : 381b4222-f694-41f0-9685-ff5bb260df2e  (Utilisation normale)")
                == "381b4222-f694-41f0-9685-ff5bb260df2e");
            Banc.Verifie("powercfg en anglais : GUID lu", true, ProfilJeu.GuidPlan(
                "Power Scheme GUID: 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c  (High performance)") == ProfilJeu.PlanPerformances);
            Banc.Verifie("powercfg illisible : null", true, ProfilJeu.GuidPlan("Paramètres non valides") == null && ProfilJeu.GuidPlan(null) == null);

            var fichier = new ProfilJeu.Etat { Jeu = "cs2", PlanOrigine = "381b4222-f694-41f0-9685-ff5bb260df2e" };
            Banc.Verifie("reprise : pas de fichier → rien", true, ProfilJeu.Reprise(null, "cs2") == ProfilJeu.Reprendre.Rien);
            Banc.Verifie("reprise : ONYX relancé, même jeu en cours → adopter l'état (plan d'origine gardé)", true,
                ProfilJeu.Reprise(fichier, "CS2") == ProfilJeu.Reprendre.Adopter);
            Banc.Verifie("reprise : jeu fermé entre-temps → rétablir", true, ProfilJeu.Reprise(fichier, null) == ProfilJeu.Reprendre.Retablir);
            Banc.Verifie("reprise : autre jeu en cours → rétablir", true, ProfilJeu.Reprise(fichier, "valorant") == ProfilJeu.Reprendre.Retablir);

            var exes = new List<KeyValuePair<string, string[]>>
            {
                new KeyValuePair<string, string[]>("Apex", new[] { @"r5apex.exe" }),
                new KeyValuePair<string, string[]>("cs2", new[] { "cs2.exe" }),
                new KeyValuePair<string, string[]>("Valorant", null),
            };
            var noms = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "explorer", "CS2" };
            Banc.Verifie("jeu détecté sur un seul relevé des processus (casse ignorée)", true, ProfilJeu.JeuDetecte(exes, noms) == "cs2");
            noms.Add("r5apex");
            Banc.Verifie("deux jeux : le premier profil l'emporte (ordre d'avant)", true, ProfilJeu.JeuDetecte(exes, noms) == "Apex");
            Banc.Verifie("aucun jeu : null", true, ProfilJeu.JeuDetecte(exes, new HashSet<string>(StringComparer.OrdinalIgnoreCase)) == null);

            var e = new ProfilJeu.Etat { Jeu = "cs2", PlanOrigine = "381b4222-f694-41f0-9685-ff5bb260df2e" };
            ProfilJeu.Etat r = ProfilJeu.LitEtat(ProfilJeu.EcritEtat(e));
            Banc.Verifie("état relu", true, r != null && r.Jeu == "cs2" && r.PlanOrigine == e.PlanOrigine);
            ProfilJeu.Etat sansPlan = ProfilJeu.LitEtat(ProfilJeu.EcritEtat(new ProfilJeu.Etat { Jeu = "cs2" }));
            Banc.Verifie("état sans plan relu : plan null", true, sansPlan != null && sansPlan.PlanOrigine == null);
            Banc.Verifie("état vide : rien", true, ProfilJeu.LitEtat("") == null);
            Banc.Verifie("état sans jeu : rien", true, ProfilJeu.LitEtat("plan=abc\n") == null);

            // Logiciels de fond déplacés hors du CCD du jeu : jamais fermés, jamais le jeu lui-même.
            ProfilJeu.Etat avecFond = ProfilJeu.LitEtat(ProfilJeu.EcritEtat(new ProfilJeu.Etat { Jeu = "Overwatch 2", Fond = true }));
            Banc.Verifie("état : logiciels de fond déplacés relu", true, avecFond != null && avecFond.Fond);
            Banc.Verifie("état ancien (sans ligne fond) : rien de déplacé", true, !ProfilJeu.LitEtat("jeu=cs2\n").Fond);
            var vivants = new[] { "Overwatch", "Battle.net", "chrome", "chrome", "Discord", "explorer", "nvcontainer", "amd3dvcacheUser", "lghub_agent", "audiodg" };
            List<string> fond = ProfilJeu.AReleguer(vivants, new[] { @"C:\Jeux\Overwatch\Overwatch.exe" });
            Banc.Verifie("fond : navigateur, vocal, lanceur et utilitaires", true,
                fond.Contains("chrome") && fond.Contains("Discord") && fond.Contains("Battle.net") && fond.Contains("lghub_agent"));
            Banc.Verifie("fond : un nom une seule fois", true, fond.Count(n => n == "chrome") == 1);
            Banc.Verifie("fond : ni le jeu, ni Windows, ni NVIDIA, ni le pilote AMD", true,
                !fond.Contains("Overwatch") && !fond.Contains("explorer") && !fond.Contains("nvcontainer") && !fond.Contains("amd3dvcacheUser") && !fond.Contains("audiodg"));
            List<string> lanceurJeu = ProfilJeu.AReleguer(new[] { "Battle.net", "Discord" }, new[] { "Battle.net.exe", "Overwatch.exe" });
            Banc.Verifie("fond : un exécutable du profil reste avec le jeu", true, !lanceurJeu.Contains("Battle.net") && lanceurJeu.Contains("Discord"));
            Banc.Verifie("fond : casse ignorée", true, ProfilJeu.AReleguer(new[] { "DISCORD" }, null).Count == 1);
            Banc.Verifie("fond : rien de vivant, rien à faire", true, ProfilJeu.AReleguer(null, null).Count == 0);

            PlanX3D();
            ProfilPourTous();
            Formulaire();
        }

        /// <summary>X3D à deux CCD : si l'anticheat refuse le placement, seul le pilote AMD peut encore
        /// réserver le CCD V-Cache, et il lui faut le plan Équilibré.</summary>
        private static void PlanX3D()
        {
            const string eq = "381b4222-f694-41f0-9685-ff5bb260df2e", ultime = "e9a42b02-d5df-448d-aa00-03f14749eb62";
            Banc.Verifie("X3D, placement refusé, plan Équilibré : on n'y touche pas", true, ProfilJeu.PlanVoulu(true, false, eq) == null);
            Banc.Verifie("X3D, placement refusé, plan Performances : passer en Équilibré", true,
                ProfilJeu.PlanVoulu(true, false, ProfilJeu.PlanPerformances) == eq);
            Banc.Verifie("X3D, placement refusé, plan Performances ultimes : passer en Équilibré", true, ProfilJeu.PlanVoulu(true, false, ultime) == eq);
            Banc.Verifie("X3D, jeu placé par ONYX : plan Performances", true, ProfilJeu.PlanVoulu(true, true, eq) == ProfilJeu.PlanPerformances);
            Banc.Verifie("autre processeur, placement refusé : plan Performances comme avant", true,
                ProfilJeu.PlanVoulu(false, false, eq) == ProfilJeu.PlanPerformances);
            Banc.Verifie("autre processeur, déjà en Performances : rien", true, ProfilJeu.PlanVoulu(false, true, ProfilJeu.PlanPerformances) == null);
            Banc.Verifie("plan illisible : rien, dans tous les cas", true,
                ProfilJeu.PlanVoulu(true, false, null) == null && ProfilJeu.PlanVoulu(false, true, null) == null);
            Banc.Verifie("placement : tous les processus du jeu doivent l'avoir accepté", true,
                ProfilJeu.Place(1, 1) && ProfilJeu.Place(2, 2) && !ProfilJeu.Place(0, 1) && !ProfilJeu.Place(1, 2) && !ProfilJeu.Place(0, 0));
        }

        private static void ProfilPourTous()
        {
            var profils = new Dictionary<string, Tuple<string, long>>(StringComparer.OrdinalIgnoreCase)
            {
                { "Counter-Strike 2", Tuple.Create("Auto", 0L) },
                { "Rust", Tuple.Create("Disabled", 0L) },
            };
            Func<string, string[]> exes = j => j == "Counter-Strike 2" ? new[] { "cs2.exe" } : j == "Rust" ? new[] { "RustClient.exe" } : null;
            var index = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "fortniteclient-win64-shipping", "Fortnite" }, { "gta6", "Grand Theft Auto VI" }, { "gta6_bench", "Grand Theft Auto VI" },
                { "rustclient", "Rust®" }, { "cs2", "Counter-Strike 2" },
            };
            Func<bool, string[], bool, string, string> jeu = (tous, noms, plein, enCours) => ProfilJeu.JeuAProfiler(profils, exes, tous, index, noms, plein, enCours);

            Banc.Verifie("profil du fichier : détecté, option coupée", true, jeu(false, new[] { "explorer", "cs2" }, false, null) == "Counter-Strike 2");
            Banc.Verifie("Fortnite sans profil, option coupée : rien", true, jeu(false, new[] { "FortniteClient-Win64-Shipping" }, true, null) == null);
            Banc.Verifie("Fortnite sans profil, option active : profilé", true, jeu(true, new[] { "FortniteClient-Win64-Shipping" }, false, null) == "Fortnite");
            Banc.Verifie("jeu installé hors liste, en plein écran : profilé", true, jeu(true, new[] { "GTA6" }, true, null) == "Grand Theft Auto VI");
            Banc.Verifie("jeu installé hors liste, pas en plein écran : on attend", true, jeu(true, new[] { "GTA6" }, false, null) == null);
            Banc.Verifie("jeu déjà profilé : gardé hors plein écran (Alt+Tab)", true, jeu(true, new[] { "GTA6" }, false, "Grand Theft Auto VI") == "Grand Theft Auto VI");
            Banc.Verifie("deux jeux ouverts : celui en cours est gardé", true,
                jeu(true, new[] { "FortniteClient-Win64-Shipping", "GTA6" }, true, "Grand Theft Auto VI") == "Grand Theft Auto VI");
            Banc.Verifie("jeu mis sur « Désactivé » : jamais profilé, même option active", true, jeu(true, new[] { "RustClient" }, true, null) == null);
            Banc.Verifie("aucun jeu : rien", true, jeu(true, new[] { "explorer", "chrome" }, true, null) == null);
            Banc.Verifie("relevé vide : rien", true, ProfilJeu.JeuAProfiler(profils, exes, true, null, null, true, null) == null);
            Banc.Verifie("exécutables d'un jeu lus dans l'index", true,
                ProfilJeu.ExesIndex(index, "Grand Theft Auto VI").OrderBy(x => x).SequenceEqual(new[] { "gta6", "gta6_bench" }));
            Banc.Verifie("jeu absent de l'index : aucun exécutable", true, ProfilJeu.ExesIndex(index, "Inconnu").Length == 0 && ProfilJeu.ExesIndex(null, "x").Length == 0);
        }

        /// <summary>Fenêtre des profils : l'option « pour tous » change le sens de « pas de profil ».</summary>
        private static void Formulaire()
        {
            Banc.Verifie("sans profil, option coupée : Désactivé", true, ProfilJeu.ModeAffiche(null, false) == "Disabled");
            Banc.Verifie("sans profil, option active : Automatique", true, ProfilJeu.ModeAffiche(null, true) == "Auto");
            Banc.Verifie("profil manuel : affiché tel quel", true, ProfilJeu.ModeAffiche("Manual", true) == "Manual");
            Banc.Verifie("Désactivé, option coupée : profil retiré", true, ProfilJeu.ModeAEcrire("Disabled", "Auto", false) == null);
            Banc.Verifie("Désactivé, option active : refus noté", true, ProfilJeu.ModeAEcrire("Disabled", null, true) == "Disabled");
            Banc.Verifie("jeu seulement consulté, option active : rien d'écrit", true, ProfilJeu.ModeAEcrire("Auto", null, true) == null);
            Banc.Verifie("Automatique choisi, option coupée : écrit", true, ProfilJeu.ModeAEcrire("Auto", null, false) == "Auto");
            Banc.Verifie("Désactivé repassé en Automatique : écrit", true, ProfilJeu.ModeAEcrire("Auto", "Disabled", true) == "Auto");
            Banc.Verifie("Manuel : écrit", true, ProfilJeu.ModeAEcrire("Manual", null, true) == "Manual");
        }
    }
}
