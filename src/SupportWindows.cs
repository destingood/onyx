using System;

namespace BTOptimizer
{
    /// <summary>
    /// « Ce Windows ne reçoit plus de mises à jour de sécurité », selon le build, l'édition et la date.
    /// Fonction pure. Version ou édition inconnue = null : on n'alerte pas sur une supposition.
    /// Sources : learn.microsoft.com/windows/release-health (Windows 10 et 11), learn.microsoft.com/lifecycle
    /// (Entreprise et Éducation), microsoft.com/windows/extended-security-updates (programme prolongé).
    /// </summary>
    internal static class SupportWindows
    {
        /// <summary>Première mise à jour du programme prolongé (11/11/2025) : 19045.6575.</summary>
        private const int PremiereProlongee = 6575;

        public static string Constat(int build, int ubr, string edition, DateTime jour)
        {
            string ed = edition ?? "";
            bool famille = ed.StartsWith("Core", StringComparison.OrdinalIgnoreCase);
            bool pro = ed.StartsWith("Professional", StringComparison.OrdinalIgnoreCase);
            bool entreprise = ed.StartsWith("Enterprise", StringComparison.OrdinalIgnoreCase)
                || ed.StartsWith("IoTEnterprise", StringComparison.OrdinalIgnoreCase)
                || ed.StartsWith("Education", StringComparison.OrdinalIgnoreCase);
            if (!famille && !pro && !entreprise) return null;
            bool iot = ed.StartsWith("IoT", StringComparison.OrdinalIgnoreCase);
            bool ltsc = ed.IndexOf("EnterpriseS", StringComparison.OrdinalIgnoreCase) >= 0;

            DateTime? fin = ltsc ? FinLtsc(build, iot) : build >= 22000 ? FinWindows11(build, entreprise) : FinWindows10(build, ubr, famille);
            if (fin == null || jour.Date <= fin.Value) return null;

            string texte = PorteeWindows.NomVersion(build) + (ltsc ? " LTSC" : "")
                + " ne reçoit plus de mises à jour de sécurité depuis le " + fin.Value.ToString("dd/MM/yyyy") + ". ";
            if (ltsc) texte += "Prévois une version plus récente de Windows.";
            else if (build >= 22000) texte += "Installe la version suivante depuis Windows Update.";
            else if (build < 19045) texte += "Installe d'abord Windows 10 22H2 depuis Windows Update, puis Windows 11 si ton PC l'accepte.";
            else if (famille || pro)
                texte += "Passe à Windows 11 si ton PC l'accepte ; sinon, inscris-toi au programme de mises à jour prolongées "
                       + "dans Windows Update (jusqu'au 12/10/2027).";
            else texte += "Passe à Windows 11, ou au programme de mises à jour prolongées de ton organisation.";
            return texte + " Ça protège ton PC et tes comptes, ça ne change pas tes FPS.";
        }

        private static DateTime? FinWindows11(int build, bool entreprise)
        {
            // Dernier jour de mises à jour : Famille et Pro, puis Entreprise et Éducation.
            switch (build)
            {
                case 22000: return entreprise ? new DateTime(2024, 10, 8) : new DateTime(2023, 10, 10);
                case 22621: return entreprise ? new DateTime(2025, 10, 14) : new DateTime(2024, 10, 8);
                case 22631: return entreprise ? new DateTime(2026, 11, 10) : new DateTime(2025, 11, 11);
                case 26100: return entreprise ? new DateTime(2027, 10, 12) : new DateTime(2026, 10, 13);
                case 26200: return entreprise ? new DateTime(2028, 10, 10) : new DateTime(2027, 10, 12);
                case 26300: return entreprise ? new DateTime(2029, 10, 9) : new DateTime(2028, 10, 10);
                case 28000: return entreprise ? new DateTime(2029, 3, 13) : new DateTime(2028, 3, 14);
                default: return null;
            }
        }

        private static DateTime? FinWindows10(int build, int ubr, bool famille)
        {
            if (build < 10240) return null;
            DateTime fin = new DateTime(2025, 10, 14);
            // Le programme prolongé demande la 22H2. Trois ans pour une organisation ; un PC Pro peut en faire partie.
            if (build != 19045 || ubr < PremiereProlongee) return fin;
            return famille ? new DateTime(2027, 10, 12) : new DateTime(2028, 10, 14);
        }

        private static DateTime? FinLtsc(int build, bool iot)
        {
            switch (build)
            {
                case 17763: return new DateTime(2029, 1, 9);
                case 19044: return iot ? new DateTime(2032, 1, 13) : new DateTime(2027, 1, 12);
                case 26100: return iot ? new DateTime(2034, 10, 10) : new DateTime(2029, 10, 9);
                default: return null;
            }
        }
    }
}
