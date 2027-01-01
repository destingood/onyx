using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace BTOptimizer
{
    /// <summary>
    /// Actus dans l'interface web : les mêmes flux et les mêmes favoris que la page classique, qui reste cachée et charge les titres.
    /// La langue choisie ici ne lit que les sites de cette langue ; les jeux suivis sont toujours lus.
    /// </summary>
    internal sealed partial class PageActus
    {
        private const string FichierLangue = "bt-actus-langue.txt";
        internal bool PourLeWeb { get; private set; }
        private string _langueWeb;
        private bool _signalEnAttente;
        private int _envoiWeb;

        private string LangueWeb
        {
            get
            {
                if (_langueWeb == null)
                {
                    string lu = null;
                    try { string f = AppPaths.File(FichierLangue); if (File.Exists(f)) lu = File.ReadAllText(f).Trim(); }
                    catch (IOException) { }   // fichier pris un instant : langue d'ONYX
                    _langueWeb = Array.IndexOf(Actus.Langues, lu) >= 0 ? lu : Langue.Traduite ? "en" : "fr";
                }
                return _langueWeb;
            }
        }

        private Actus.SourceActu[] SourcesLues() { return PourLeWeb ? Actus.SourcesDe(LangueWeb) : Actus.Sources; }

        internal void OuvreWeb()
        {
            bool premiere = !PourLeWeb;
            PourLeWeb = true;
            if (premiere || ChargementActus.ARelire(_luLe, DateTime.UtcNow) || SignatureSuivis() != _suivisCharges) Recharge();
        }

        private void Signale()
        {
            if (!PourLeWeb || _signalEnAttente || !IsHandleCreated) return;
            _signalEnAttente = true;
            BeginInvoke((Action)(() => { _signalEnAttente = false; if (!IsDisposed) EnvoieWeb(e => Host.PousseWeb("actus", e)); }));
        }

        /// <summary>État préparé hors du fil d'interface (les noms de jeux sont cherchés dans chaque titre) ; seul le dernier demandé part, sauf « toujours ».</summary>
        internal void EnvoieWeb(Action<object> envoie, bool toujours = false)
        {
            int no = ++_envoiWeb;
            string langue = LangueWeb;
            List<Actu> toutes = _toutes.Where(a => Actus.LangueDe(a.Source) == null || langue == "toutes" || Actus.LangueDe(a.Source) == langue).ToList();
            List<Actu> favoris = ListeFavoris();
            var liens = new HashSet<string>(favoris.Select(f => f.Lien ?? ""));
            List<string> suivis = Magasin.Suivis.Where(j => j != null && !string.IsNullOrWhiteSpace(j.Nom)).Select(j => j.Nom).ToList();
            bool occupe = _occupe, erreur = _erreur && !_occupe && toutes.Count == 0;
            DateTime lu = _luLe;
            Task.Run(() =>
            {
                object etat = null;
                try
                {
                    DateTime maintenant = DateTime.UtcNow;
                    List<string> installes = Host.NomsInstallesWeb();
                    var cles = new HashSet<string>(installes.Select(BibliothequeJeux.Cle));
                    List<string> noms = suivis.Concat(installes).Distinct().ToList();
                    Func<Actu, object> carte = a =>
                    {
                        string jeu = a.AppId > 0 ? a.Source : Actus.JeuCite(a.Titre, noms);
                        return InterfaceWeb.CarteActu(a, liens.Contains(a.Lien ?? ""), jeu, jeu != null && cles.Contains(BibliothequeJeux.Cle(jeu)), maintenant);
                    };
                    Actu une = Actus.Une(toutes, noms, maintenant);
                    etat = InterfaceWeb.Objet("langue", langue, "langueOnyx", Langue.Traduite ? "en" : "fr", "occupe", occupe, "erreur", erreur,
                        "maj", lu == DateTime.MinValue || occupe ? null : Langue.T("Mis à jour " + Actus.Age(lu, maintenant)), "une", une == null ? null : InterfaceWeb.IdImage(une.Lien),
                        "suivis", suivis.Count, "sites", Actus.SourcesDe(langue).Select(s => s.Nom).ToArray(),
                        "cartes", toutes.Take(Actus.MaxAffiche).Select(carte).ToArray(), "favoris", favoris.Select(carte).ToArray());
                }
                catch (Exception ex) { JournalTechnique.Echec("Interface web : actus", ex); }
                if (toujours || etat != null && no == System.Threading.Volatile.Read(ref _envoiWeb)) envoie(etat);
            });
        }

        private Actu ActuDe(string id)
        {
            return _toutes.Find(a => InterfaceWeb.IdImage(a.Lien) == id) ?? ListeFavoris().Find(a => InterfaceWeb.IdImage(a.Lien) == id);
        }

        internal Image ImageWeb(string id, Action pret)
        {
            Actu a = ActuDe(id);
            if (a == null) return null;
            Image i = a.Image == null ? null : GameArt.GetUrl(a.Image, pret, true);
            return i != null || a.AppId <= 0 || a.Image != null && !GameArt.EchecUrl(a.Image, true) ? i : GameArt.Get(a.AppId, pret);
        }

        internal void GesteWeb(string[] g)
        {
            switch (g[0])
            {
                case "actualiser": if (!_occupe) Recharge(); break;
                case "langue":
                    _langueWeb = g[1];
                    EcritureSure.Texte(AppPaths.File(FichierLangue), g[1]);
                    Recharge();
                    break;
                case "ouvrir": Actu a = ActuDe(g[1]); if (a != null) PageBonsPlans.Ouvre(a.Lien); break;
                case "favori": BasculeFavori(ActuDe(g[1])); break;
            }
            Signale();
        }
    }
}
