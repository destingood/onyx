using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace BTOptimizer
{
    /// <summary>
    /// Ordre d'arrivée des Actus (PUR : cache et réseau sont donnés par l'appelant). Les requêtes vers
    /// un même hôte sont espacées d'une seconde : dix jeux suivis = dix secondes. Personne n'attend plus :
    /// les titres gardés s'affichent d'abord, puis la liste complète une seule fois (elle ne saute pas).
    /// À la toute première ouverture, chaque flux reçu s'affiche aussitôt.
    /// </summary>
    internal static class ChargementActus
    {
        /// <summary>Un flux à lire ; AppId &gt; 0 pour celui d'un jeu suivi.</summary>
        public sealed class Flux { public string Nom, Url; public int AppId; }
        public sealed class Reponse { public string Texte; public bool Echec; }
        public sealed class Resultat { public List<Actu> Titres; public bool Echec; }

        public static async Task<Resultat> Charge(List<Flux> flux, Func<string, string> cache, Func<string, Task<Reponse>> reseau, Action<List<Actu>> partiel)
        {
            var lus = flux.Select(f => Lire(f, cache(f.Url))).ToArray();
            bool dejaVu = lus.Any(l => l.Count > 0);
            if (dejaVu) partiel(Fusion(flux, lus));

            var verrou = new object();
            int echecs = 0;
            await Task.WhenAll(flux.Select(async (f, i) =>
            {
                Reponse r;
                try { r = await reseau(f.Url).ConfigureAwait(false); } catch { r = new Reponse { Echec = true }; }
                List<Actu> titres = Lire(f, r.Texte);
                lock (verrou)
                {
                    if (r.Echec) echecs++;
                    if (titres.Count == 0) return;   // flux muet ou en panne : on garde ses titres connus
                    lus[i] = titres;
                    if (!dejaVu) partiel(Fusion(flux, lus));
                }
            })).ConfigureAwait(false);
            return new Resultat { Titres = Fusion(flux, lus), Echec = echecs == flux.Count };
        }

        private static List<Actu> Lire(Flux f, string texte)
        {
            List<Actu> l = Actus.LitRss(texte, f.Nom);
            if (f.AppId > 0) foreach (Actu a in l) a.AppId = f.AppId;   // repli d'image : la jaquette du jeu
            return l;
        }

        // Les flux des jeux suivis ont leur propre quota : les sites, plus récents, ne les évincent pas.
        private static List<Actu> Fusion(List<Flux> flux, List<Actu>[] lus)
        {
            return Actus.FusionneAvecJeux(lus.Where((l, i) => flux[i].AppId <= 0), lus.Where((l, i) => flux[i].AppId > 0), Actus.MaxAffiche, 10);
        }

        /// <summary>Titres à relire en revenant sur la page : jamais lus, ou lus il y a un quart d'heure (la durée du cache).</summary>
        public static bool ARelire(DateTime luLe, DateTime maintenant)
        {
            return luLe > maintenant || maintenant - luLe >= TimeSpan.FromMinutes(15);
        }

        /// <summary>Vrai si les deux listes affichent la même chose : inutile de reconstruire la grille.</summary>
        public static bool MemesTitres(List<Actu> a, List<Actu> b)
        {
            if (a == null || b == null || a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
                if (a[i].Lien != b[i].Lien || a[i].Titre != b[i].Titre || a[i].Image != b[i].Image || a[i].Date != b[i].Date) return false;
            return true;
        }
    }
}
