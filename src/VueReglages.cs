using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace BTOptimizer
{
    /// <summary>Façon d'afficher ONYX : par objectifs (débutant) ou réglage par réglage (expert).</summary>
    public enum Vue { Simple, Expert }

    /// <summary>Filtre par état de la vue Expert.</summary>
    public enum EtatVoulu { Tous, Actifs, Inactifs, SansEffet }

    /// <summary>
    /// Ce que montrent les deux vues de la page « Optimiser Windows ». PUR : ni registre ni disque.
    /// La vue change l'affichage, jamais le résultat : les deux passent par le même moteur et la même relecture.
    /// </summary>
    internal static class VueReglages
    {
        internal sealed class Objectif { public string Id, Nom, Phrase; public int Icone; public string[] Categories; }

        /// <summary>Chaque catégorie du catalogue est dans un objectif et un seul (vérifié par le banc) :
        /// une nouvelle catégorie oubliée ici serait invisible du débutant.</summary>
        public static readonly Objectif[] Objectifs =
        {
            new Objectif { Id = "souris", Nom = "Souris et clavier", Icone = 14, Categories = new[] { Cat.Souris },
                Phrase = "Le pointeur suit ta main, sans accélération ajoutée par Windows." },
            new Objectif { Id = "jeu", Nom = "Priorité au jeu", Icone = 2, Categories = new[] { Cat.Alim, Cat.Gpu, Cat.Systeme },
                Phrase = "Le processeur et la carte graphique servent le jeu avant le reste." },
            new Objectif { Id = "leger", Nom = "Windows plus léger", Icone = 7, Categories = new[] { Cat.Rapidite, Cat.Services, Cat.Stockage },
                Phrase = "Moins de programmes en arrière-plan, des menus sans attente." },
            new Objectif { Id = "reseau", Nom = "Connexion en jeu", Icone = 12, Categories = new[] { Cat.Reseau },
                Phrase = "La carte réseau transmet tout de suite, sans regrouper les envois." },
            new Objectif { Id = "son", Nom = "Son", Icone = 15, Categories = new[] { Cat.Audio },
                Phrase = "Le son passe sans attendre les autres tâches de Windows." },
            new Objectif { Id = "prive", Nom = "Vie privée", Icone = 16, Categories = new[] { Cat.Privacy },
                Phrase = "Moins de données envoyées à Microsoft, moins de publicités." },
        };

        /// <param name="brut">Contenu du fichier de préférence ; null ou inconnu = jamais choisi.</param>
        /// <param name="dejaUtilise">Des réglages ont déjà été posés avec ONYX : on ne retire pas à quelqu'un l'écran qu'il connaît.</param>
        public static Vue Lit(string brut, bool dejaUtilise)
        {
            string s = (brut ?? "").Trim();
            if (s.Equals("simple", StringComparison.OrdinalIgnoreCase)) return Vue.Simple;
            if (s.Equals("expert", StringComparison.OrdinalIgnoreCase)) return Vue.Expert;
            return dejaUtilise ? Vue.Expert : Vue.Simple;
        }

        public static string Ecrit(Vue v) { return v == Vue.Expert ? "expert" : "simple"; }

        /// <summary>Réglages d'un objectif (null = tous) parmi ceux choisis pour ce PC. Jamais une protection réduite :
        /// la vue Simple n'a pas la place d'en expliquer la contrepartie.</summary>
        public static List<Tweak> De(Objectif o, IEnumerable<Tweak> tous, ICollection<string> choisis)
        {
            return tous.Where(t => choisis.Contains(t.Id) && t.HorsPortee == null && t.Risque != Risque.Securite
                && (o == null ? Objectifs.Any(x => x.Categories.Contains(t.Category)) : o.Categories.Contains(t.Category))).ToList();
        }

        public static List<Tweak> AAppliquer(IEnumerable<Tweak> l, Func<Tweak, bool?> etat) { return l.Where(t => etat(t) != true).ToList(); }

        /// <summary>Plus rien à faire. Un état illisible ne compte pas contre : il ne deviendrait jamais « en place »
        /// et le bouton resterait allumé pour toujours.</summary>
        public static bool Termine(IEnumerable<Tweak> l, Func<Tweak, bool?> etat) { return l.All(t => etat(t) != false); }

        public static string Avancement(IReadOnlyCollection<Tweak> l, Func<Tweak, bool?> etat)
        {
            return l.Count == 0 ? "Rien à régler ici sur ce PC" : l.Count(t => etat(t) == true) + " sur " + l.Count + " en place";
        }

        public static bool Garde(EtatVoulu f, bool horsPortee, bool? etat)
        {
            switch (f)
            {
                case EtatVoulu.Actifs: return etat == true && !horsPortee;
                case EtatVoulu.Inactifs: return etat == false && !horsPortee;
                case EtatVoulu.SansEffet: return horsPortee;
                default: return true;
            }
        }

        /// <summary>Ce qui va se passer, dit AVANT d'accepter : combien, déjà en place, redémarrage, et par leur nom
        /// les réglages dont on peut remarquer l'effet.</summary>
        public static string Apercu(bool applique, string titre, IReadOnlyList<Tweak> lot, Func<Tweak, bool?> etat)
        {
            var b = new StringBuilder((applique ? "Appliquer" : "Rétablir") + " « " + titre + " » ?\n\n");
            int deja = etat == null ? 0 : lot.Count(t => etat(t) == applique);
            b.Append(lot.Count + (lot.Count > 1 ? " réglages" : " réglage"));
            if (deja > 0) b.Append(", dont " + deja + " déjà " + (applique ? "en place" : "à l'origine"));
            b.Append(".\n");
            int redem = lot.Count(t => t.Reboot);
            if (redem > 0) b.Append(redem + (redem > 1 ? " attendent" : " attend") + " un redémarrage pour agir.\n");
            if (applique)
            {
                Nomme(b, "Tu peux remarquer un changement :", lot.Where(t => t.Risque == Risque.Fonction));
                Nomme(b, "Attention, une protection de Windows est réduite :", lot.Where(t => t.Risque == Risque.Securite));
                Nomme(b, "Retour à l'identique non garanti :", lot.Where(t => t.Risque == Risque.AnnulationNonGarantie));
                b.Append("\nPour revenir en arrière : « Annuler le dernier lot » ou « Tout rétablir ».");
            }
            return b.ToString();
        }

        private static void Nomme(StringBuilder b, string intro, IEnumerable<Tweak> l)
        {
            const int max = 5;
            List<Tweak> r = l.ToList();
            if (r.Count == 0) return;
            b.Append("\n" + intro + "\n");
            foreach (Tweak t in r.Take(max)) b.Append("  •  " + t.Name + "\n");
            if (r.Count > max) b.Append("  et " + (r.Count - max) + (r.Count - max > 1 ? " autres\n" : " autre\n"));
        }
    }
}
