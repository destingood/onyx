using System;
using System.Collections.Generic;

namespace BTOptimizer
{
    public class EngineResult
    {
        public int Ok;
        public int Ko;
        public bool RebootNeeded;
        public string BackupDir;
        public bool PrepFailed;
        public string PrepError;
        public List<Tweak> Failed = new List<Tweak>();   // réglages dont Apply/Revert a levé une erreur
        public List<Tweak> Ignores = new List<Tweak>();        // sans objet sur ce Windows : rien n'est promis
        public List<Tweak> Pro = new List<Tweak>();            // fonction d'ONYX Pro laissée de côté en version gratuite
        public List<Tweak> NonConfirmes = new List<Tweak>();   // écrits, mais la relecture ne les montre pas en place

        /// <summary>« , 2 sans objet sur ce Windows, 1 non confirmé » ; vide si tout est simple.</summary>
        public string Reserves
        {
            get
            {
                return (Ignores.Count > 0 ? ", " + Ignores.Count + " sans objet sur ce Windows" : "")
                     + (Pro.Count > 0 ? ", " + Pro.Count + " réservé(s) à ONYX Pro" : "")
                     + (NonConfirmes.Count > 0 ? ", " + NonConfirmes.Count + " non confirmé(s)" : "");
            }
        }

        /// <summary>Phrase de fin à montrer à l'utilisateur, tirée du résultat et non de la demande.</summary>
        public string Bilan(bool apply)
        {
            return Retour.Bilan(apply, Ok, Ko, Reserves, RebootNeeded, PrepFailed ? PrepError ?? "sauvegarde impossible" : null);
        }

        /// <summary>Noms des réglages en échec ou non confirmés ; vide si tout est en place.</summary>
        public string Details()
        {
            return Liste("En échec", Failed) + Liste("Écrits, mais non confirmés à la relecture", NonConfirmes);
        }

        private static string Liste(string titre, List<Tweak> l)
        {
            if (l.Count == 0) return "";
            var noms = l.ConvertAll(t => "• " + t.Name);
            if (noms.Count > 6) { int reste = noms.Count - 6; noms.RemoveRange(6, reste); noms.Add("• et " + reste + " autre(s)"); }
            return "\n\n" + titre + " :\n" + string.Join("\n", noms);
        }
    }

    /// <summary>
    /// Moteur appliquer/rétablir : sauvegarde d'abord, puis chaque optimisation
    /// isolément (une qui échoue n'interrompt pas les autres). Le rétablissement
    /// se fait dans l'ordre INVERSE de l'application (ex : défaire l'USB avant
    /// de quitter le plan d'alimentation qui le porte).
    /// Niveaux de log : 0 = info, 1 = OK, 2 = attention, 3 = erreur.
    /// </summary>
    internal static class Engine
    {
        public static EngineResult Run(List<Tweak> selection, bool apply,
                                       bool doBackup, bool doRestorePoint,
                                       Action<string, int> log)
        {
            var result = new EngineResult();
            string verb = apply ? "Appliqué" : "Rétabli";
            try
            {
                // Sauvegarde AVANT toute modification — y compris en RÉTABLISSEMENT : plusieurs
                // Revert() ré-imposent une valeur en dur (ex. type de service), ils écrasent donc
                // l'état courant tout autant qu'un Apply. Le filet de sécurité doit valoir dans les
                // deux sens (auparavant conditionné à apply : la réinitialisation globale n'avait
                // AUCUNE sauvegarde).
                if (doBackup)
                {
                    result.BackupDir = Sys.ExportBackup(selection, log);
                    log("Sauvegarde du registre créée : " + result.BackupDir, 1);
                }
                if (doRestorePoint)
                {
                    Sys.CreateRestorePoint(log);
                }
            }
            catch (Exception ex)
            {
                // Échec de la préparation : on n'applique rien, on l'explique.
                result.PrepFailed = true;
                result.PrepError = ex.Message;
                log("ÉCHEC de la préparation : " + ex.Message + " — opération interrompue.", 3);
                return result;
            }

            var ordered = new List<Tweak>(selection);
            if (!apply) ordered.Reverse();

            // Journal des réglages RÉELLEMENT passés : sans lui, impossible de dire plus tard si
            // Windows les a annulés dans notre dos (mise à jour de fonctionnalité, réinstallation
            // de pilote…). Seules les réussites sont consignées.
            var done = new List<string>();

            // Pour « Annuler le dernier lot » : ce qui était déjà en place avant n'est pas à défaire avec lui.
            var dejaEnPlace = new HashSet<string>();
            if (apply)
                foreach (TweakDrift.Entry e in TweakDrift.Load())
                    if (selection.Exists(t => t.Id == e.Id && t.Check == null)) dejaEnPlace.Add(e.Id);

            foreach (Tweak t in ordered)
            {
                // Jamais au rétablissement : un réglage posé avant une mise à niveau doit pouvoir se défaire.
                if (apply && t.HorsPortee != null)
                {
                    result.Ignores.Add(t);
                    log("Sans objet sur ce Windows : " + t.Name + " — " + t.HorsPortee, 0);
                    continue;
                }
                if (apply && OffreProMachine.Verrouille(t.Id))
                {
                    result.Pro.Add(t);
                    log("Réservé à ONYX Pro : " + t.Name + ". Laissé de côté.", 0);
                    continue;
                }
                if (apply && !string.IsNullOrEmpty(t.Id) && Relit(t) == true) dejaEnPlace.Add(t.Id);
                var services = new Sys.SuiviServices();
                Sys.Suivi = services;
                try
                {
                    // remarque : avertissement d'Applique (origine non enregistrée), ou « maintenu par … »
                    // de Retablit (rien remis : d'autres réglages appliqués tiennent ces valeurs).
                    string remarque = apply ? EtatOrigineMachine.Applique(t) : EtatOrigineMachine.Retablit(t);
                    Sys.Suivi = null;
                    if (apply)
                    {
                        Effet effet = PorteeWindows.Juge(services.Trouves, services.Absents.Count, Relit(t));
                        if (effet == Effet.SansObjet)
                        {
                            result.Ignores.Add(t);
                            log("Sans objet sur ce Windows : " + t.Name + " — service absent (" + string.Join(", ", services.Absents) + ")", 0);
                            continue;
                        }
                        if (effet == Effet.NonConfirme)
                        {
                            result.NonConfirmes.Add(t);
                            // Avec redémarrage, l'état se confirme après : on le consigne, le suivi de dérive tranchera.
                            if (t.Reboot && !string.IsNullOrEmpty(t.Id)) done.Add(t.Id);
                            if (t.Reboot) result.RebootNeeded = true;
                            log("Écrit, mais non confirmé à la relecture : " + t.Name
                                + (t.Reboot ? " — à revoir après le redémarrage." : " — Windows ou un autre logiciel garde sa valeur.")
                                + (remarque == null ? "" : " Attention, " + remarque), 2);
                            continue;
                        }
                    }
                    result.Ok++;
                    if (!string.IsNullOrEmpty(t.Id)) done.Add(t.Id);
                    if (t.Reboot) result.RebootNeeded = true;
                    if (remarque == null) log(verb + " : " + t.Name, 1);
                    else if (apply) log(verb + " : " + t.Name + " — attention, " + remarque, 2);
                    else log(t.Name + " : " + remarque + " (rien à remettre)", 1);
                }
                catch (Exception ex)
                {
                    result.Ko++;
                    result.Failed.Add(t);
                    log("ÉCHEC : " + t.Name + " -> " + ex.Message, 3);
                }
                finally { Sys.Suivi = null; }
            }

            // Un rétablissement volontaire sort du journal : c'est un choix de l'utilisateur,
            // pas une dérive à lui resignaler ensuite.
            try
            {
                if (apply)
                {
                    TweakDrift.Record(done);
                    var ecrits = new List<string>(done);
                    ecrits.AddRange(result.NonConfirmes.ConvertAll(t => t.Id));
                    RetourMachine.NoteLot(ecrits, dejaEnPlace, selection.Count);
                }
                else
                {
                    TweakDrift.Forget(done);
                    RetourMachine.OublieDuLot(done);
                }
            }
            catch { }   // le suivi de dérive ne doit jamais faire échouer une application

            // FILET DE SÉCURITÉ, quel que soit le preset appliqué : si l'un des réglages vient de
            // laisser DÉSACTIVÉ un service dont une page de Windows a besoin, on le remet en
            // manuel tout de suite. Ici plutôt qu'au seul lancement : l'utilisateur qui applique
            // « Recommandé » puis va dans les Paramètres ne doit pas tomber sur une page morte
            // en attendant le prochain démarrage d'ONYX.
            try { if (apply) ServiceGuard.Soigne(log); } catch { }

            log("Terminé : " + result.Ok + " réussite(s), " + result.Ko + " échec(s)" + result.Reserves + ".", 0);
            if (result.RebootNeeded)
                log("Un redémarrage est nécessaire pour certaines optimisations.", 2);
            return result;
        }

        /// <summary>État réel après écriture ; null si le réglage ne sait pas se relire.</summary>
        private static bool? Relit(Tweak t)
        {
            if (t.Check == null) return null;
            try { return t.Check(); } catch { return null; }
        }
    }
}
