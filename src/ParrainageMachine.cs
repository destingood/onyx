using System;
using System.IO;
using System.Security.Cryptography;

namespace BTOptimizer
{
    /// <summary>Repère de parrain gardé sur le PC. Créé à l’affichage du message, et seulement si une remise existe.</summary>
    internal static class ParrainageMachine
    {
        public const string Fichier = "bt-parrainage.txt";

        public static bool Ouvert { get { return Parrainage.Ouvert(OffreProMachine.Vente); } }

        public static string Message()
        {
            return Parrainage.Message(OffreProMachine.Vente, Ouvert ? Code() : null);
        }

        private static string Code()
        {
            string p = AppPaths.File(Fichier);
            try
            {
                string lu = File.Exists(p) ? File.ReadAllText(p).Trim() : null;
                if (Parrainage.CodeValide(lu)) return lu;
                string neuf = Parrainage.NouveauCode(RandomNumberGenerator.GetBytes(Parrainage.Longueur));
                EcritureSure.Texte(p, neuf);
                return neuf;
            }
            catch (Exception ex) { JournalTechnique.Echec("Parrainage", ex); return null; }   // le lien marche sans repère
        }
    }
}
