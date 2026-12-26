using System.Collections.Generic;

namespace BTOptimizer
{
    /// <summary>Partie pure de la veille des concentrateurs USB ; lecture et écriture dans UsbPower.cs.</summary>
    internal static class VeilleUsb
    {
        /// <summary>Chemin direct de la case d'un appareil. Pas d'énumération : sur un vrai PC, elle s'arrête en erreur
        /// (« Objet non valide ») avant d'avoir donné tous les appareils.</summary>
        public static string CheminWmi(string identifiant)
        {
            return "MSPower_DeviceEnable.InstanceName=\"" + (identifiant ?? "").Replace("\\", "\\\\") + "_0\"";
        }

        /// <summary>true = veille interdite partout ; false = au moins un concentrateur l'autorise encore ;
        /// null = aucune valeur lisible, on ne conclut rien.</summary>
        public static bool? TousCoupes(IEnumerable<bool?> autorisee)
        {
            bool lu = false, tous = true;
            foreach (bool? v in autorisee)
            {
                if (v == null) continue;
                lu = true;
                if (v.Value) tous = false;
            }
            return lu ? tous : (bool?)null;
        }
    }
}
