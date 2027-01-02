using System;
using System.IO;
using System.Security.Cryptography;

namespace BTOptimizer.Tests
{
    /// <summary>
    /// Clé et signature des installateurs, pour la machine de Lucas et pour la CI. Même code que celui qui vérifie dans ONYX.
    /// La clé privée ne s'écrit jamais dans le dépôt et ne s'affiche jamais.
    /// </summary>
    internal static class SigneMaj
    {
        private const string Variable = "ONYX_MAJ_CLE";

        public static int Cree(string fichier)
        {
            if (string.IsNullOrWhiteSpace(fichier)) { Console.Error.WriteLine("Donne un fichier hors du dépôt."); return 1; }
            string cible = Path.GetFullPath(fichier), depot = Path.GetFullPath(SiteTests.Chemin(""));
            if (DansDepot(cible, depot)) { Console.Error.WriteLine("Refusé : la clé privée ne doit jamais être dans le dépôt."); return 1; }
            if (File.Exists(cible)) { Console.Error.WriteLine("Refusé : ce fichier existe déjà. Remplacer une clé bloque les versions déjà installées."); return 1; }
            using (ECDsa cle = ECDsa.Create(ECCurve.NamedCurves.nistP256))
            {
                File.WriteAllText(cible, cle.ExportPkcs8PrivateKeyPem());
                Console.WriteLine("Clé privée écrite dans " + cible + ". À recopier dans le secret GitHub " + Variable + ", puis à garder hors ligne.");
                Console.WriteLine("Clé publique, à mettre dans SignatureMaj.ClePublique :");
                Console.WriteLine(Convert.ToBase64String(cle.ExportSubjectPublicKeyInfo()));
            }
            return 0;
        }

        public static int Signe(string installateur, string version)
        {
            string pem = Environment.GetEnvironmentVariable(Variable);
            if (string.IsNullOrWhiteSpace(pem)) { Console.Error.WriteLine("Variable " + Variable + " absente."); return 1; }
            if (!File.Exists(installateur) || string.IsNullOrWhiteSpace(version)) { Console.Error.WriteLine("Usage : signe-maj installateur version"); return 1; }
            string sha256;
            using (FileStream f = File.OpenRead(installateur)) sha256 = Convert.ToHexString(SHA256.HashData(f)).ToLowerInvariant();
            using (ECDsa cle = ECDsa.Create())
            {
                cle.ImportFromPem(pem);
                string signature = SignatureMaj.Signe(cle, version, sha256), publique = Convert.ToBase64String(cle.ExportSubjectPublicKeyInfo());
                if (!SignatureMaj.Valide(version, sha256, signature, publique)) { Console.Error.WriteLine("Version illisible : " + version); return 1; }
                // Signer avec une autre clé que celle d'ONYX publierait une version que personne ne pourrait installer.
                if (SignatureMaj.Exigee && publique != SignatureMaj.ClePublique) { Console.Error.WriteLine("Cette clé n'est pas celle de SignatureMaj.ClePublique."); return 1; }
                File.WriteAllText(installateur + ".sig", signature);
            }
            Console.WriteLine("Signé : " + installateur + ".sig");
            return 0;
        }

        internal static bool DansDepot(string fichier, string depot)
        {
            return fichier.StartsWith(depot.TrimEnd('\\', '/') + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }
    }
}
