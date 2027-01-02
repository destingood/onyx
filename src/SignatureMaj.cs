using System;
using System.Security.Cryptography;
using System.Text;

namespace BTOptimizer
{
    /// <summary>
    /// Signature des installateurs. PUR. L'empreinte SHA-256 prouve que le fichier reçu est celui de la page de
    /// téléchargement ; la signature prouve que c'est bien l'auteur d'ONYX qui l'y a mis, même si le compte GitHub est volé.
    ///
    /// La clé privée n'est jamais dans le dépôt : elle vit dans un secret de la CI (voir docs/RELEASING.md). Tant que
    /// ClePublique est vide, seule l'empreinte est exigée ; dès qu'elle est remplie, une signature absente ou fausse
    /// bloque l'installation. ECDSA P-256 : .NET le fournit sur tout Windows, sans dépendance (Ed25519, non).
    /// </summary>
    internal static class SignatureMaj
    {
        /// <summary>Clé publique (SubjectPublicKeyInfo, base64). Publique par nature : sa place est dans le code.</summary>
        public const string ClePublique = "";

        public static bool Exigee { get { return ClePublique.Length > 0; } }

        /// <summary>Le numéro de version est signé avec l'empreinte : un ancien installateur, authentique mais faillible,
        /// ne peut pas être représenté comme une nouvelle version.</summary>
        private static byte[] Message(string version, string sha256)
        {
            Version v = Lit(version);
            return Encoding.UTF8.GetBytes("onyx-maj|" + (v == null ? "?" : v.Major + "." + v.Minor) + "|" + (sha256 ?? "").Trim().ToLowerInvariant());
        }

        private static Version Lit(string version)
        {
            var m = System.Text.RegularExpressions.Regex.Match(version ?? "", @"(\d{1,6})\.(\d{1,6})");
            return m.Success ? new Version(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value)) : null;
        }

        public static string Signe(ECDsa cle, string version, string sha256)
        {
            return Convert.ToBase64String(cle.SignData(Message(version, sha256), HashAlgorithmName.SHA256));
        }

        public static bool Valide(string version, string sha256, string signature, string clePublique)
        {
            if (string.IsNullOrWhiteSpace(signature) || string.IsNullOrWhiteSpace(clePublique) || Lit(version) == null) return false;
            if (MajLogique.Sha256DuDigest(sha256) == null) return false;
            try
            {
                using (ECDsa cle = ECDsa.Create())
                {
                    int lus;
                    cle.ImportSubjectPublicKeyInfo(Convert.FromBase64String(clePublique.Trim()), out lus);
                    return cle.VerifyData(Message(version, sha256), Convert.FromBase64String(signature.Trim()), HashAlgorithmName.SHA256);
                }
            }
            catch (FormatException) { return false; }          // pas du base64
            catch (CryptographicException) { return false; }   // clé ou signature illisible
        }
    }
}
