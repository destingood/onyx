using System;
using System.Linq;
using System.Text;

namespace BTOptimizer
{
    /// <summary>
    /// PARRAINAGE (logique PURE) : le message qu'un utilisateur copie pour ses amis. ONYX n'envoie rien.
    ///
    /// Sans remise réglée (config/monetisation.json), le message donne seulement l'adresse gratuite. Avec une remise,
    /// il ajoute les liens d'achat : <c>discount_code</c> remplit le code chez le vendeur, <c>reference_id</c> joint le
    /// repère du parrain à la commande (https://polar.sh/docs/features/checkout/links.md).
    /// </summary>
    internal static class Parrainage
    {
        // Ni 0/O, ni 1/I/L : le repère peut être recopié à la main.
        private const string Lettres = "23456789ABCDEFGHJKMNPQRSTUVWXYZ", Debut = "AMI-";
        public const int Longueur = 8;

        /// <summary>Remise annoncée seulement si elle existe vraiment : vente ouverte, code et libellé renseignés.</summary>
        public static bool Ouvert(OffrePro.Vente v)
        {
            return OffrePro.EnVente(v) && !string.IsNullOrWhiteSpace(v.ReferralLabel) && v.ReferralLabel.Trim().Length <= 20
                && v.ReferralCode != null && v.ReferralCode.Length >= 3 && v.ReferralCode.Length <= 32 && v.ReferralCode.All(char.IsAsciiLetterOrDigit);
        }

        public static string Message(OffrePro.Vente v, string code)
        {
            var sb = new StringBuilder();
            sb.Append("J'utilise ONYX pour régler Windows pour le jeu. Il note l'état d'avant et sait tout remettre.\r\n");
            sb.Append("Gratuit : https://").Append(CartePostale.Adresse);
            if (!Ouvert(v)) return sb.ToString();
            sb.Append("\r\nONYX Pro avec ").Append(v.ReferralLabel.Trim()).Append(" de remise (code ").Append(v.ReferralCode).Append(") :");
            sb.Append("\r\n1 an : ").Append(Lien(v.YearlyUrl, v.ReferralCode, code));
            sb.Append("\r\nÀ vie : ").Append(Lien(v.LifetimeUrl, v.ReferralCode, code));
            return sb.ToString();
        }

        private static string Lien(string url, string remise, string code)
        {
            return url + (url.Contains('?') ? "&" : "?") + "discount_code=" + remise + (CodeValide(code) ? "&reference_id=" + code : "");
        }

        /// <summary>Repère tiré au hasard : il ne dit rien du PC ni de la personne.</summary>
        public static string NouveauCode(byte[] alea)
        {
            return Debut + new string(alea.Take(Longueur).Select(b => Lettres[b % Lettres.Length]).ToArray());
        }

        public static bool CodeValide(string c)
        {
            return c != null && c.Length == Debut.Length + Longueur && c.StartsWith(Debut, StringComparison.Ordinal)
                && c.Skip(Debut.Length).All(x => Lettres.IndexOf(x) >= 0);
        }
    }
}
