using System;

namespace BTOptimizer
{
    /// <summary>
    /// Mode d'alimentation de Windows 11 (Paramètres, Système, Alimentation). Il s'ajoute au plan : il ne
    /// change que quelques réglages du processeur, et seulement au-dessus d'Équilibré ou d'un plan qui en dérive.
    /// Sources : learn.microsoft.com, « Customize the Windows performance power slider » et
    /// PowerSetUserConfiguredACPowerMode. Logique pure : l'appel système est dans Native.
    /// </summary>
    internal static class ModeAlimentation
    {
        public const string Performances = "ded574b5-45a0-4f42-8737-46345c09c238";

        /// <summary>Le mode par défaut. C'est l'identifiant à écrire ; Windows peut rendre l'autre à la lecture.</summary>
        public const string Equilibre = "00000000-0000-0000-0000-000000000000";
        private const string EquilibreLu = "3af9b8d9-7c97-431d-ad78-34a8bfea439f";

        // Plans d'usine que Microsoft ne dérive pas d'Équilibré : Windows y masque le mode.
        private static readonly string[] PlansSansMode =
        {
            "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c",   // Performances élevées
            "a1841308-3541-4fab-bc81-f71556f20b4a",   // Économie d'énergie
        };

        /// <summary>L'identifiant à écrire pour remettre un mode lu ; null si le texte n'en est pas un.</summary>
        public static string AEcrire(string mode)
        {
            Guid g;
            if (!Guid.TryParse(mode, out g)) return null;
            string id = g.ToString();
            return id == EquilibreLu ? Equilibre : id;
        }

        /// <summary>Le même mode ? Un mode illisible n'est égal à rien.</summary>
        public static bool Meme(string a, string b)
        {
            string x = AEcrire(a);
            return x != null && x == AEcrire(b);
        }

        /// <summary>Le mode serait ignoré avec ce plan. Plan illisible ou inconnu : on ne l'affirme pas.</summary>
        public static bool SansEffet(string plan, bool performancesUltimes)
        {
            return performancesUltimes
                || (plan != null && Array.IndexOf(PlansSansMode, plan.ToLowerInvariant()) >= 0);
        }
    }
}
