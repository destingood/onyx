using System;
using System.Collections.Generic;

namespace BTOptimizer
{
    /// <summary>Un réglage vu par l'expert : ce qu'il écrit, ce qu'on sait de son gain, sa commande ; et la recherche. PUR.</summary>
    internal static class FicheReglage
    {
        public static string Commande(string id) { return "BTOptimizer.exe -apply ids=" + id; }

        public static string Technique(Tweak t)
        {
            string[] cles = t.BackupKeys ?? new string[0];
            return "Identifiant : " + t.Id
                + "\nRegistre : " + (cles.Length == 0 ? "aucune clé (service, tâche ou plan d'alimentation)" : string.Join("\n                 ", cles))
                + "\nGain : " + Gain(t.Preuve)
                + "\nRedémarrage : " + (t.Reboot ? "oui" : "non") + "  ·  Contrepartie : " + Contrepartie(t.Risque)
                + "\nCommande : " + Commande(t.Id);
        }

        internal static string Gain(NiveauPreuve p)
        {
            switch (p)
            {
                case NiveauPreuve.Mesure: return "mesuré";
                case NiveauPreuve.DependDuPc: return "dépend du PC, à mesurer chez toi";
                case NiveauPreuve.SansObjet: return "sans objet (confort ou vie privée)";
                default: return "non mesuré";
            }
        }

        internal static string Contrepartie(Risque r)
        {
            switch (r)
            {
                case Risque.Securite: return "réduit une protection";
                case Risque.Fonction: return "coupe une fonction de Windows";
                case Risque.AnnulationNonGarantie: return "retour à l'identique non garanti";
                default: return "aucune connue";
            }
        }

        // Le mot du joueur n'est presque jamais celui du réglage. Clé = ce qu'il tape, valeur = la catégorie visée.
        private static readonly Dictionary<string, string> MotsDuJoueur = new Dictionary<string, string>
        {
            { "ping", Cat.Reseau }, { "internet", Cat.Reseau }, { "wifi", Cat.Reseau },
            { "pointeur", Cat.Souris }, { "curseur", Cat.Souris }, { "touche", Cat.Souris },
            { "micro", Cat.Audio }, { "casque", Cat.Audio },
            { "pub", Cat.Privacy }, { "publicite", Cat.Privacy }, { "telemetrie", Cat.Privacy }, { "espion", Cat.Privacy },
            { "disque", Cat.Stockage }, { "ssd", Cat.Stockage },
        };

        /// <summary>Tous les mots tapés doivent se retrouver dans le nom, la description, la catégorie, l'identifiant ou les clés.</summary>
        public static bool Correspond(Tweak t, string requete)
        {
            string[] mots = RangementApplis.Plat(requete).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (mots.Length == 0) return true;
            string texte = RangementApplis.Plat(Langue.Deux(t.Name) + " " + Langue.Deux(t.Desc) + " " + Langue.Deux(t.Category) + " " + t.Id + " " + string.Join(" ", t.BackupKeys ?? new string[0]));
            return Array.TrueForAll(mots, m => texte.Contains(m) || Vise(m, t.Category) || (m.Length > 3 && m.EndsWith("s") && Vise(m.Substring(0, m.Length - 1), t.Category)));
        }

        private static bool Vise(string mot, string categorie) { return MotsDuJoueur.TryGetValue(mot, out string c) && c == categorie; }
    }
}
