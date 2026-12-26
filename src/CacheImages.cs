using System;
using System.Collections.Generic;
using System.Linq;

namespace BTOptimizer
{
    /// <summary>
    /// Cache mémoire à plafond (PUR) : au-delà, l'élément le moins récemment lu sort. Un élément sorti
    /// n'est pas libéré ici : une page peut être en train de le peindre, le ramasse-miettes s'en charge.
    /// Non protégé contre les accès simultanés : l'appelant tient son verrou.
    /// </summary>
    internal sealed class CacheBorne<TCle, TValeur>
    {
        private sealed class Element { public TCle Cle; public TValeur Valeur; public long Cout; }

        private readonly Dictionary<TCle, LinkedListNode<Element>> _index = new Dictionary<TCle, LinkedListNode<Element>>();
        private readonly LinkedList<Element> _ordre = new LinkedList<Element>();   // tête = lu le plus récemment
        private readonly long _plafond;

        public CacheBorne(long plafond) { _plafond = plafond; }

        public long Total { get; private set; }
        public int Nombre { get { return _index.Count; } }

        public bool Lit(TCle cle, out TValeur valeur)
        {
            LinkedListNode<Element> n;
            if (!_index.TryGetValue(cle, out n)) { valeur = default(TValeur); return false; }
            _ordre.Remove(n); _ordre.AddFirst(n);
            valeur = n.Value.Valeur;
            return true;
        }

        public void Ajoute(TCle cle, TValeur valeur, long cout)
        {
            LinkedListNode<Element> n;
            if (_index.TryGetValue(cle, out n)) Retire(n);
            _index[cle] = _ordre.AddFirst(new Element { Cle = cle, Valeur = valeur, Cout = cout });
            Total += cout;
            // Le dernier ajouté reste toujours, même plus gros que le plafond : sinon il se rechargerait sans fin.
            while (Total > _plafond && _ordre.Count > 1) Retire(_ordre.Last);
        }

        private void Retire(LinkedListNode<Element> n)
        {
            _ordre.Remove(n);
            _index.Remove(n.Value.Cle);
            Total -= n.Value.Cout;
        }
    }

    /// <summary>
    /// Échecs récents (PUR) : assez pour ne pas redemander une image à chaque peinture, sans la perdre
    /// jusqu'au redémarrage parce que le réseau était coupé une minute.
    /// </summary>
    internal sealed class EchecsRecents<TCle>
    {
        private readonly Dictionary<TCle, DateTime> _depuis = new Dictionary<TCle, DateTime>();
        private readonly TimeSpan _delai;

        public EchecsRecents(TimeSpan delai) { _delai = delai; }

        public void Note(TCle cle, DateTime maintenant) { _depuis[cle] = maintenant; }
        public void Oublie(TCle cle) { _depuis.Remove(cle); }

        public bool Contient(TCle cle, DateTime maintenant)
        {
            DateTime quand;
            return _depuis.TryGetValue(cle, out quand) && maintenant - quand < _delai;
        }
    }

    /// <summary>
    /// Purge du dossier bt-gamecache (PUR). Seules les vignettes venues d'une adresse (« u-*.img » : Actus,
    /// Bons plans) partent : elles changent chaque jour. Jaquettes, icônes et noms de jeux restent.
    /// </summary>
    internal static class PurgeImages
    {
        public sealed class Fichier { public string Nom; public long Octets; public DateTime Date; }

        /// <summary>Noms à supprimer, du plus ancien au plus récent, pour redescendre à la cible une fois le plafond dépassé.</summary>
        public static List<string> ASupprimer(IEnumerable<Fichier> dossier, long plafond, long cible)
        {
            var res = new List<string>();
            List<Fichier> vignettes = dossier.Where(f => f.Nom.StartsWith("u-", StringComparison.OrdinalIgnoreCase)
                && f.Nom.EndsWith(".img", StringComparison.OrdinalIgnoreCase)).OrderBy(f => f.Date).ToList();
            long total = vignettes.Sum(f => f.Octets);
            if (total <= plafond) return res;
            foreach (Fichier f in vignettes)
            {
                if (total <= cible) break;
                res.Add(f.Nom);
                total -= f.Octets;
            }
            return res;
        }
    }
}
