namespace BTOptimizer.Tests
{
    /// <summary>Vérifie <see cref="NotifWindows"/> : un avertissement par état, jamais quand tout marche.</summary>
    internal static class NotifWindowsTests
    {
        public static void Tout()
        {
            Banc.Titre("Notifications coupées par Windows");
            Banc.Egal("Enabled", NotifWindows.Ok, NotifWindows.DepuisNom("Enabled"));
            Banc.Egal("coupées pour l'appli", NotifWindows.App, NotifWindows.DepuisNom("DisabledForApplication"));
            Banc.Egal("coupées pour tout", NotifWindows.Utilisateur, NotifWindows.DepuisNom("DisabledForUser"));
            Banc.Egal("stratégie", NotifWindows.Strategie, NotifWindows.DepuisNom("DisabledByGroupPolicy"));
            Banc.Verifie("valeur inconnue : rien", true, NotifWindows.DepuisNom("Autre") == null);
            Banc.Verifie("activées : pas d'avertissement", false, NotifWindows.DoitAvertir(NotifWindows.Ok, ""));
            Banc.Verifie("illisible : pas d'avertissement", false, NotifWindows.DoitAvertir(null, ""));
            Banc.Verifie("coupées, jamais signalé : avertir", true, NotifWindows.DoitAvertir(NotifWindows.App, ""));
            Banc.Verifie("coupées, déjà signalé : se taire", false, NotifWindows.DoitAvertir(NotifWindows.App, NotifWindows.App));
            Banc.Verifie("autre coupure : avertir de nouveau", true, NotifWindows.DoitAvertir(NotifWindows.Utilisateur, NotifWindows.App));
            Banc.Egal("rétablies : on oublie", "", NotifWindows.ARetenir(NotifWindows.Ok, NotifWindows.App));
            Banc.Egal("illisible : on garde", NotifWindows.App, NotifWindows.ARetenir(null, NotifWindows.App));
            Banc.Egal("coupées : on retient", NotifWindows.App, NotifWindows.ARetenir(NotifWindows.App, ""));
            Banc.Verifie("message seulement si coupées", true, NotifWindows.Message(NotifWindows.Ok) == "" && NotifWindows.Message(NotifWindows.App).Contains("Paramètres > Système > Notifications > ONYX"));
            Banc.Verifie("stratégie : pas de bouton Paramètres", false, NotifWindows.Retablissable(NotifWindows.Strategie));
            Banc.Verifie("appli : bouton Paramètres", true, NotifWindows.Retablissable(NotifWindows.App));
        }
    }
}
