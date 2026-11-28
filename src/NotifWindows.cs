namespace BTOptimizer
{
    /// <summary>
    /// Notifications coupées par Windows : ONYX envoie ses toasts sans erreur, mais Windows les jette.
    /// L'état vient de l'API officielle ToastNotifier.Setting (énumération NotificationSetting :
    /// Enabled, DisabledForApplication, DisabledForUser, DisabledByGroupPolicy, DisabledByManifest).
    /// Avertissement une seule fois par état : rien de plus tant que l'état ne change pas.
    /// Partie logique, sans machine : testée par le banc.
    /// </summary>
    internal static class NotifWindows
    {
        public const string Ok = "ok", App = "app", Utilisateur = "utilisateur", Strategie = "strategie", Manifeste = "manifeste";

        /// <summary>Nom de la valeur NotificationSetting → état d'ONYX ; null si inconnu (rien à dire).</summary>
        public static string DepuisNom(string nom)
        {
            switch (nom)
            {
                case "Enabled": return Ok;
                case "DisabledForApplication": return App;
                case "DisabledForUser": return Utilisateur;
                case "DisabledByGroupPolicy": return Strategie;
                case "DisabledByManifest": return Manifeste;
                default: return null;
            }
        }

        /// <summary>L'utilisateur peut-il rétablir lui-même les notifications depuis les Paramètres ?</summary>
        public static bool Retablissable(string etat)
        {
            return etat == App || etat == Utilisateur;
        }

        /// <summary>Avertir maintenant ? Seulement si les notifications sont coupées et que cet état n'a pas déjà été signalé.</summary>
        public static bool DoitAvertir(string etat, string dejaSignale)
        {
            return etat != null && etat != Ok && etat != (dejaSignale ?? "");
        }

        /// <summary>Ce qu'il faut retenir après la vérification : l'état signalé, ou rien quand tout remarche.</summary>
        public static string ARetenir(string etat, string dejaSignale)
        {
            if (etat == null) return dejaSignale ?? "";
            return etat == Ok ? "" : etat;
        }

        /// <summary>Phrase pour l'utilisateur ; "" si rien n'est coupé.</summary>
        public static string Message(string etat)
        {
            const string perte = " Les alertes du Gardien, des mises à jour, des jeux suivis et du nettoyage ne s'affichent plus (elles restent visibles dans ONYX).";
            switch (etat)
            {
                case App: return "Windows a coupé les notifications d'ONYX." + perte + " Pour les rétablir : Paramètres > Système > Notifications > ONYX.";
                case Utilisateur: return "Toutes les notifications de Windows sont coupées." + perte + " Pour les rétablir : Paramètres > Système > Notifications, interrupteur du haut.";
                case Strategie: return "Une stratégie de l'organisation bloque les notifications sur ce PC." + perte + " Seul l'administrateur du PC peut les rétablir.";
                case Manifeste: return "Windows refuse les notifications de cette installation d'ONYX." + perte + " Réinstaller ONYX peut suffire.";
                default: return "";
            }
        }
    }
}
