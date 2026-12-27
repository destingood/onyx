using System;
using System.Globalization;
using System.Linq;

namespace BTOptimizer
{
    /// <summary>
    /// Viseurs prêts à l'emploi et partage d'un viseur par un code court à coller. PUR. Rien ne passe par un serveur.
    ///
    /// Le code vient d'un inconnu : chaque nombre est borné comme les curseurs de la fenêtre. Une valeur hors bornes fait
    /// refuser le code, elle agrandirait la fenêtre posée par-dessus le jeu.
    /// </summary>
    internal static class CodeViseur
    {
        public sealed class Viseur
        {
            public string Nom;
            public int Forme, Couleur, Taille, Epaisseur, Ecart, Point, Opacite;   // Couleur : RVB, sans transparence
            public bool Lisere;
        }

        public static readonly Viseur[] Modeles =
        {
            new Viseur { Nom = "Polyvalent", Forme = 1, Couleur = 0x00E676, Taille = 12, Epaisseur = 2, Ecart = 4, Point = 3, Opacite = 90, Lisere = true },
            new Viseur { Nom = "Petit point", Forme = 2, Couleur = 0xFFFFFF, Taille = 1, Epaisseur = 1, Ecart = 0, Point = 4, Opacite = 100, Lisere = true },
            new Viseur { Nom = "Croix serrée", Forme = 0, Couleur = 0x00E5FF, Taille = 5, Epaisseur = 2, Ecart = 2, Point = 0, Opacite = 100, Lisere = true },
            new Viseur { Nom = "Croix ouverte", Forme = 0, Couleur = 0xFFE94A, Taille = 9, Epaisseur = 2, Ecart = 9, Point = 0, Opacite = 95, Lisere = true },
            new Viseur { Nom = "Fusil à pompe", Forme = 4, Couleur = 0xFFFFFF, Taille = 14, Epaisseur = 2, Ecart = 8, Point = 3, Opacite = 85, Lisere = true },
            new Viseur { Nom = "Très visible", Forme = 1, Couleur = 0xFF2BD6, Taille = 14, Epaisseur = 4, Ecart = 5, Point = 6, Opacite = 100, Lisere = true },
        };

        private const string Prefixe = "ONYX-V1";

        public static string Ecrit(Viseur v)
        {
            return string.Join("-", new[] { Prefixe, v.Forme.ToString(CultureInfo.InvariantCulture), (v.Couleur & 0xFFFFFF).ToString("X6", CultureInfo.InvariantCulture) }
                .Concat(new[] { v.Taille, v.Epaisseur, v.Ecart, v.Point, v.Opacite, v.Lisere ? 1 : 0 }.Select(n => n.ToString(CultureInfo.InvariantCulture))));
        }

        /// <summary>Viseur du code, ou null s'il est abîmé ou hors des bornes de l'interface.</summary>
        public static Viseur Lit(string code)
        {
            code = (code ?? "").Trim().ToUpperInvariant();
            if (code.Length > 60 || !code.StartsWith(Prefixe + "-", StringComparison.Ordinal)) return null;
            string[] p = code.Substring(Prefixe.Length + 1).Split('-');
            int rvb;
            if (p.Length != 8 || p[1].Length != 6 || !int.TryParse(p[1], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out rvb)) return null;
            var n = new int[8];
            for (int i = 0; i < 8; i++)
                if (i != 1 && !int.TryParse(p[i], NumberStyles.None, CultureInfo.InvariantCulture, out n[i])) return null;
            var v = new Viseur { Forme = n[0], Couleur = Affichable(rvb), Taille = n[2], Epaisseur = n[3], Ecart = n[4], Point = n[5], Opacite = n[6], Lisere = n[7] == 1 };
            return Valide(v) && n[7] <= 1 ? v : null;
        }

        public static bool Valide(Viseur v)
        {
            return Entre(v.Forme, 0, 4) && Entre(v.Taille, 1, 40) && Entre(v.Epaisseur, 1, 8) && Entre(v.Ecart, 0, 30) && Entre(v.Point, 0, 12) && Entre(v.Opacite, 10, 100);
        }

        /// <summary>Le magenta pur est la couleur que Windows rend transparente dans la fenêtre du viseur : il serait invisible.</summary>
        public static int Affichable(int rvb) { return (rvb & 0xFFFFFF) == 0xFF00FF ? 0xFE00FF : rvb & 0xFFFFFF; }

        private static bool Entre(int v, int min, int max) { return v >= min && v <= max; }
    }
}
