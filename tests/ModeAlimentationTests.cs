namespace BTOptimizer.Tests
{
    /// <summary>Mode d'alimentation de Windows 11 : identifiants, équivalences, plans où il n'agit pas.</summary>
    internal static class ModeAlimentationTests
    {
        private const string DefautLu = "3af9b8d9-7c97-431d-ad78-34a8bfea439f";
        private const string Nul = "00000000-0000-0000-0000-000000000000";

        public static void Tout()
        {
            Banc.Titre("Mode d'alimentation Windows");
            // learn.microsoft.com : PowerSetUserConfiguredACPowerMode n'accepte que ces trois identifiants.
            Banc.Egal("performances", "ded574b5-45a0-4f42-8737-46345c09c238", ModeAlimentation.Performances);
            Banc.Egal("économie écrite telle quelle", "961cc777-2547-4f9d-8174-7d86181b8a7a",
                ModeAlimentation.AEcrire("961CC777-2547-4F9D-8174-7D86181B8A7A"));
            // Windows rend 3af9b8d9 (lu sur 26300) pour le mode équilibré, mais on l'écrit avec l'identifiant nul.
            Banc.Egal("équilibré lu 3af9b8d9 : écrit avec l'identifiant nul", Nul, ModeAlimentation.AEcrire(DefautLu));
            Banc.Egal("équilibré lu nul : écrit nul", Nul, ModeAlimentation.AEcrire(Nul));
            Banc.Egal("texte illisible : rien à écrire", "", ModeAlimentation.AEcrire("abc") ?? "");
            Banc.Egal("rien : rien à écrire", "", ModeAlimentation.AEcrire(null) ?? "");

            Banc.Verifie("les deux écritures d'équilibré se valent", true, ModeAlimentation.Meme(DefautLu, Nul));
            Banc.Verifie("casse ignorée", true, ModeAlimentation.Meme("DED574B5-45A0-4F42-8737-46345C09C238", ModeAlimentation.Performances));
            Banc.Verifie("équilibré n'est pas performances", false, ModeAlimentation.Meme(Nul, ModeAlimentation.Performances));
            Banc.Verifie("illisible n'égale rien, même illisible", false, ModeAlimentation.Meme(null, null));

            Banc.Verifie("plan Équilibré : le mode agit", false, ModeAlimentation.SansEffet("381b4222-f694-41f0-9685-ff5bb260df2e", false));
            Banc.Verifie("Performances élevées : sans effet", true, ModeAlimentation.SansEffet("8C5E7FDA-E8BF-4A96-9A85-A6E23A8C635C", false));
            Banc.Verifie("Économie d'énergie : sans effet", true, ModeAlimentation.SansEffet("a1841308-3541-4fab-bc81-f71556f20b4a", false));
            Banc.Verifie("copie de Performances ultimes : sans effet", true, ModeAlimentation.SansEffet("11111111-2222-3333-4444-555555555555", true));
            Banc.Verifie("plan inconnu : on n'écarte pas", false, ModeAlimentation.SansEffet("51629c64-ded1-4260-bbdd-e5185541945e", false));
            Banc.Verifie("plan illisible : on n'écarte pas", false, ModeAlimentation.SansEffet(null, false));

            string machine = CatalogueTests.Source("EtatOrigineMachine.cs") ?? "";
            Banc.Egal("mode noté, lu et rétabli par le journal d'origine", "2",
                System.Text.RegularExpressions.Regex.Matches(machine, "case \"mode\":").Count.ToString());
            string sys = CatalogueTests.Source("Sys.cs") ?? "";
            int ecrit = sys.IndexOf("public static void SetModeAlim(", System.StringComparison.Ordinal);
            string corps = ecrit < 0 ? "" : sys.Substring(ecrit, System.Math.Min(700, sys.Length - ecrit));
            int note = corps.IndexOf("EtatOrigineMachine.AvantModeAlim()", System.StringComparison.Ordinal);
            int appel = corps.IndexOf("Native.EcritModeAlim(", System.StringComparison.Ordinal);
            Banc.Verifie("SetModeAlim : l'état d'origine est noté avant l'écriture", true, note > 0 && appel > note);
        }
    }
}
