using System.Collections.Generic;

namespace BTOptimizer
{
    /// <summary>Lit les démarrages que Windows a chronométrés. Lecture seule ; ce journal demande l'administrateur.</summary>
    internal static class DemarrageWindowsMachine
    {
        private const string Journal = "Microsoft-Windows-Diagnostics-Performance/Operational";

        /// <summary>Faux si le journal est illisible (droits, journal désactivé). Bloquant : hors du fil graphique.</summary>
        public static bool Lit(out List<DemarrageWindows.Mesure> mesures, out List<DemarrageWindows.Lent> lents)
        {
            string d, l;
            bool ok = Requete(100, 11, out d);
            Requete(101, 100, out l);   // absent : pas de retard à montrer, la durée reste utile
            mesures = DemarrageWindows.Mesures(d);
            lents = DemarrageWindows.Lents(l);
            return ok;
        }

        private static bool Requete(int id, int max, out string xml)
        {
            var r = Sys.Run(Sys.Sys32("wevtutil.exe"), "qe \"" + Journal + "\" \"/q:*[System[(EventID=" + id + ")]]\" /c:" + max + " /rd:true /f:xml", 15000);
            xml = r.ExitCode == 0 ? r.Output : "";
            return r.ExitCode == 0;
        }
    }
}
