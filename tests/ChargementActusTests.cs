using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace BTOptimizer.Tests
{
    /// <summary>Actus : les titres connus s'affichent tout de suite, le reste arrive au fil des flux.</summary>
    internal static class ChargementActusTests
    {
        private static string Rss(string titre)
        {
            return "<rss version=\"2.0\"><channel><item><title>" + titre + "</title><link>https://exemple.fr/" + titre
                + "</link><pubDate>Sat, 26 Dec 2026 10:00:00 GMT</pubDate></item></channel></rss>";
        }

        private static string Titres(List<Actu> l) { return string.Join("+", l.Select(a => a.Titre).OrderBy(t => t, StringComparer.Ordinal)); }

        public static void Tout()
        {
            Banc.Titre("Actus : affichage au fil de l'eau");
            var flux = new List<ChargementActus.Flux>
            {
                new ChargementActus.Flux { Nom = "SiteA", Url = "a" },
                new ChargementActus.Flux { Nom = "SiteB", Url = "b" },
                new ChargementActus.Flux { Nom = "Jeu", Url = "j", AppId = 730 },
            };

            // Déjà ouvert une fois : tout le cache s'affiche avant la moindre réponse, puis une seule mise à jour.
            var portes = flux.ToDictionary(f => f.Url, f => new TaskCompletionSource<ChargementActus.Reponse>());
            var vus = new List<string>();
            var fin = ChargementActus.Charge(flux, u => u == "b" ? null : Rss("vieux-" + u), u => portes[u].Task, l => vus.Add(Titres(l)));
            Banc.Egal("les anciens titres tout de suite", "vieux-a+vieux-j", string.Join("|", vus));
            portes["a"].SetResult(new ChargementActus.Reponse { Texte = Rss("neuf-a") });
            portes["b"].SetResult(new ChargementActus.Reponse { Texte = Rss("neuf-b") });
            portes["j"].SetResult(new ChargementActus.Reponse { Texte = Rss("neuf-j") });
            var r = fin.GetAwaiter().GetResult();
            Banc.Egal("la liste ne saute pas à chaque flux", "1", (vus.Count).ToString());
            Banc.Egal("à la fin, les nouveaux titres", "neuf-a+neuf-b+neuf-j", Titres(r.Titres));
            Banc.Verifie("pas d'erreur", false, r.Echec);
            Banc.Egal("le titre d'un jeu suivi garde son jeu", "730", (r.Titres.First(a => a.Titre == "neuf-j").AppId).ToString());

            // Première ouverture : rien en cache, chaque flux arrivé s'affiche sans attendre les autres.
            portes = flux.ToDictionary(f => f.Url, f => new TaskCompletionSource<ChargementActus.Reponse>(TaskCreationOptions.RunContinuationsAsynchronously));
            var premier = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            fin = ChargementActus.Charge(flux, u => null, u => portes[u].Task, l => premier.TrySetResult(Titres(l)));
            portes["b"].SetResult(new ChargementActus.Reponse { Texte = Rss("neuf-b") });
            Banc.Verifie("le premier flux arrivé s'affiche", true, premier.Task.Wait(5000) && premier.Task.Result == "neuf-b");
            portes["a"].SetResult(new ChargementActus.Reponse { Echec = true });
            portes["j"].SetResult(new ChargementActus.Reponse { Echec = true });
            r = fin.GetAwaiter().GetResult();
            Banc.Verifie("un seul flux suffit : pas d'erreur", true, !r.Echec && Titres(r.Titres) == "neuf-b");

            r = ChargementActus.Charge(flux, u => null, u => Task.FromResult(new ChargementActus.Reponse { Echec = true }), l => { }).GetAwaiter().GetResult();
            Banc.Verifie("tout échoue : erreur annoncée", true, r.Echec && r.Titres.Count == 0);
            r = ChargementActus.Charge(flux, u => null, u => { throw new InvalidOperationException(); }, l => { }).GetAwaiter().GetResult();
            Banc.Verifie("une exception vaut un échec", true, r.Echec);

            Banc.Titre("Actus : titres relus au retour sur la page");
            var midi = new DateTime(2026, 12, 31, 12, 0, 0, DateTimeKind.Utc);
            Banc.Verifie("jamais lus", true, ChargementActus.ARelire(DateTime.MinValue, midi));
            Banc.Verifie("lus il y a 5 min : gardés", false, ChargementActus.ARelire(midi.AddMinutes(-5), midi));
            Banc.Verifie("lus il y a 15 min : relus", true, ChargementActus.ARelire(midi.AddMinutes(-15), midi));
            Banc.Verifie("horloge reculée : relus", true, ChargementActus.ARelire(midi.AddHours(1), midi));

            Banc.Titre("Actus : même liste, pas de reconstruction");
            var x = Actus.LitRss(Rss("t"), "S"); var y = Actus.LitRss(Rss("t"), "S"); var z = Actus.LitRss(Rss("autre"), "S");
            Banc.Verifie("mêmes titres relus", true, ChargementActus.MemesTitres(x, y));
            Banc.Verifie("titre différent", false, ChargementActus.MemesTitres(x, z));
            Banc.Verifie("aucune liste avant", false, ChargementActus.MemesTitres(null, y));
        }
    }
}
