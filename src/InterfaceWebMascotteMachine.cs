using System;
using System.Linq;

namespace BTOptimizer
{
    /// <summary>Place réellement rendue par un nettoyage, dite à la mascotte. Chaque nettoyage compte ce qu'il a supprimé ;
    /// rien n'est estimé ici.</summary>
    internal static class Nettoyes
    {
        public static Action<long> Signale;
        public static void Libere(long octets)
        {
            Action<long> s = Signale;
            if (octets > 0 && s != null) s(octets);
        }
    }

    /// <summary>Ce que NIX a le droit de savoir : une partie en cours, les jeux offerts et les alertes du dernier contrôle des
    /// Bons plans. Aucune requête n'est lancée pour elle.</summary>
    internal partial class DashboardForm
    {
        private void BrancheMascotteWeb() { Nettoyes.Signale = octets => EvenementWeb("libere", octets); }

        private static object ContenuNouvelles()
        {
            return InterfaceWeb.Objet("partie", PartieEnCours(), "alertes", SuiviVeille.AlertesNonVues,
                "gratuits", SuiviVeille.DerniersGratuits.Where(o => o.PrixCts == 0 && (o.Fin == null || o.Fin > DateTime.UtcNow)).Take(5)
                    .Select(o => InterfaceWeb.Objet("id", o.Source + ":" + o.Id, "nom", o.Nom)).ToArray());
        }
    }
}
