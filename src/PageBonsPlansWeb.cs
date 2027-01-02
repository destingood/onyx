using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace BTOptimizer
{
    /// <summary>
    /// Bons plans dans l'interface web : même recherche, mêmes sources et mêmes fichiers que la page classique, qui reste cachée et
    /// fait le travail. Ici : l'état envoyé à la page (EtatWeb) et les gestes qu'elle demande (GesteWeb, déjà vérifiés par InterfaceWeb.Geste).
    /// </summary>
    internal sealed partial class PageBonsPlans
    {
        private const string FichierRevendeurs = "bt-bons-plans-revendeurs.txt";
        internal bool PourLeWeb { get; private set; }
        private bool _erreurWeb, _signalEnAttente, _sponsorMasque;
        private bool? _revendeurs;

        /// <summary>Revendeurs de clés montrés sur les cartes : oui tant que l'utilisateur ne les a pas retirés (c'était déjà le cas).</summary>
        private bool Revendeurs
        {
            get
            {
                if (_revendeurs == null)
                {
                    try { string f = AppPaths.File(FichierRevendeurs); _revendeurs = !System.IO.File.Exists(f) || System.IO.File.ReadAllText(f).Trim() != "0"; }
                    catch (System.IO.IOException) { _revendeurs = true; }   // fichier pris un instant : réglage par défaut
                }
                return _revendeurs.Value;
            }
            set { _revendeurs = value; EcritureSure.Texte(AppPaths.File(FichierRevendeurs), value ? "1" : "0"); }
        }

        /// <summary>Ouverte par la page web : même règle que OnShown, sans rien dessiner ici.</summary>
        internal void OuvreWeb()
        {
            if (!PourLeWeb) { PourLeWeb = true; VideCartes(); }
            if (SuiviVeille.AlertesNonVues > 0) { MontreSuivis(); return; }
            if (_charge) return;
            _charge = true;
            MajOnglets();
            Recharge();
        }

        /// <summary>Retour à l'interface classique : les cartes n'ont pas été créées, on les crée.</summary>
        private void RevientDuWeb()
        {
            if (!PourLeWeb) return;
            PourLeWeb = false;
            if (_charge && !_occupe) Affiche(_erreurWeb);
        }

        /// <summary>Prévient la page web, une fois par série de changements.</summary>
        private void Signale()
        {
            if (!PourLeWeb || _signalEnAttente) return;
            _signalEnAttente = true;
            Retour(-1, () => { _signalEnAttente = false; Host.PousseWeb("bons-plans", EtatWeb()); });
        }

        private Offre OffreDe(string id) { return _resultats.Find(o => InterfaceWeb.IdImage(o.Cle) == id); }

        /// <summary>L'offre affichée sous cet identifiant et l'alerte déjà posée dessus (0 : suivie sans prix visé, null : pas suivie).</summary>
        internal string NomOffre(string id, out int app, out int? objectif)
        {
            Offre o = OffreDe(id);
            app = o == null ? 0 : o.SteamAppId; objectif = null;
            if (app <= 0) return null;   // prix visé : il faut une fiche Steam
            int cherche = app;
            JeuSuivi j = Magasin.Suivis.Find(x => x.AppId == cherche);
            if (j != null) objectif = j.ObjectifCts;
            return o.Nom;
        }

        /// <summary>Remet l'alerte telle qu'elle était. Faux si le jeu n'est plus suivi.</summary>
        internal bool RemetAlerte(int app, int? objectif)
        {
            bool fait = objectif.HasValue ? Suivi.DefinitObjectif(Magasin.Suivis, app, objectif.Value) : Suivi.Retire(Magasin.Suivis, app);
            if (fait) Magasin.SauveSuivis();
            return fait;
        }

        internal Image ImageWeb(string id, Action pret)
        {
            Offre o = OffreDe(id);
            return o == null ? null : GameArt.ForDeal(o, pret);
        }

        private static string LienRevendeur(Offre o)
        {
            string url = o.PrixCts == 0 ? null : OffresSources.UrlRevendeur(Carte.InstantGaming, o.Nom);
            return url != null && MonetisationRuntime.IsAffiliate(url) ? url : null;
        }

        private static string Vu(Label l) { string s = LangueMachine.Origine(l); return string.IsNullOrEmpty(s) ? null : Langue.T(s); }
        private static string[] Traduits(IEnumerable<string> noms) { return noms.Select(n => Langue.T(n)).ToArray(); }

        internal object EtatWeb()
        {
            DateTime maintenant = DateTime.UtcNow;
            bool prix = _onglet != OngletGratuits && _onglet != OngletFavoris && _onglet != OngletPopulaires, promos = _onglet == OngletPromos;
            var suivis = new Dictionary<int, JeuSuivi>();
            foreach (JeuSuivi j in Magasin.Suivis) suivis[j.AppId] = j;
            List<Offre> page = _occupe ? new List<Offre>() : _resultats.Skip(_pageIdx * ParPage).Take(ParPage).ToList();
            bool affilies = Monetisation.HasAffiliation(MonetisationRuntime.Settings), revendeurPossible = page.Any(o => LienRevendeur(o) != null);
            List<Offre> gratuits = _gratuitsBruts ?? SuiviVeille.DerniersGratuits;
            int[] nombres = { 0, gratuits == null ? 0 : gratuits.Count, 0, Magasin.Suivis.Count, Magasin.FavorisJeux.Count, 0 };
            Monetisation.Campaign c = _sponsorMasque ? null : Monetisation.ActiveCampaign(MonetisationRuntime.Settings, DateTimeOffset.UtcNow);

            return InterfaceWeb.Objet(
                "onglet", _onglet, "onglets", NomsOnglets.Select((n, i) => InterfaceWeb.Objet("nom", Langue.T(n), "nombre", nombres[i])).ToArray(),
                "tranche", _tranche, "tranches", prix ? Traduits(Tranches.Select(t => t.Libelle)) : null,
                "recherche", Texte(),
                "categorie", Math.Max(0, _cat.SelectedIndex), "categories", prix ? Traduits(new[] { "Toutes" }.Concat(Offres.Categories.Select(k => k.Key))) : null,
                "plateforme", Math.Max(0, _plat.SelectedIndex), "plateformes", _onglet == OngletGratuits ? Traduits(new[] { "Toutes" }.Concat(Offres.Plateformes)) : null,
                "tri", Math.Max(0, _tri.SelectedIndex), "tris", promos || _onglet == OngletNouveautes ? Traduits(Tris.Select(t => t.Key)) : null,
                "mode", Math.Max(0, _offres.SelectedIndex), "modes", promos ? Traduits(ModesOffres) : null,
                "boutiques", promos ? OffresSources.Boutiques.Select(b => InterfaceWeb.Objet("cle", b.Cle, "nom", b.Nom, "us", b.CheapShark > 0 || b.Cle == "itch",
                    "type", Marchands.Type(b.Cle), "active", Magasin.Boutiques.Contains(b.Cle))).ToArray() : null,
                "masques", Magasin.Masques.OrderByDescending(m => m.Quand).Take(40).Select(m => InterfaceWeb.Objet("id", InterfaceWeb.IdImage(m.Cle), "nom", m.Nom,
                    "raison", Langue.T(m.Raison == OffresMasquees.Possede ? "déjà possédé" : "pas pour moi"))).ToArray(),
                "masquable", OngletMasquable, "revendeurs", revendeurPossible || !Revendeurs ? (object)Revendeurs : null,
                "occupe", _occupe, "verifie", !_verifier.Enabled, "erreur", _erreurWeb && !_occupe, "vide", !_occupe && page.Count == 0 ? Vu(_etat) : null,
                "info", Vu(_info), "resultats", _resultats.Count, "page", _pageIdx + 1,
                "precedente", _prec.Enabled, "suivante", _suiv.Enabled,
                "cartes", page.Select(o =>
                {
                    JeuSuivi s;
                    suivis.TryGetValue(o.SteamAppId, out s);
                    return InterfaceWeb.CarteOffre(o, EstFavori(o), o.SteamAppId > 0 ? s : null, maintenant, MonetisationRuntime.IsAffiliate(o.Url), Revendeurs && LienRevendeur(o) != null);
                }).ToArray(),
                "sponsor", c == null ? null : InterfaceWeb.Objet("annonceur", c.Advertiser, "titre", c.Title, "texte", c.Description),
                "soutien", Monetisation.Support(MonetisationRuntime.Settings) != null, "mention", affilies ? Langue.T(Monetisation.Notice) : null,
                "sources", InterfaceWeb.SourcesPrix.Select(s => s.Key).ToArray());
        }

        /// <summary>Un geste de la page, déjà vérifié. Lève une exception si l'offre n'est plus affichée.</summary>
        internal void GesteWeb(string[] g)
        {
            if (!PourLeWeb) OuvreWeb();   // geste venu d'une autre page (« Voir le bon plan »)
            Offre o = null;
            int i = 0;
            switch (g[0])
            {
                case "favori": case "suivi": case "objectif": case "masquer": case "ouvrir": case "comparer": case "revendeur":
                    o = OffreDe(g[1]);
                    if (o == null) { Signale(); return; }   // liste changée entre-temps : la page reçoit la bonne
                    break;
                case "onglet": case "tranche": case "categorie": case "plateforme": case "tri": case "mode": case "source": case "revendeurs":
                    i = int.Parse(g[1], CultureInfo.InvariantCulture);
                    break;
            }
            switch (g[0])
            {
                case "onglet": ChoisitOnglet(i); break;
                case "tranche": ChoisitTranche(i); break;
                case "categorie": _cat.SelectedIndex = i; break;   // chaque liste recharge d'elle-même
                case "plateforme": _plat.SelectedIndex = i; break;
                case "tri": _tri.SelectedIndex = i; break;
                case "mode": _offres.SelectedIndex = i; break;
                case "cherche":
                    _search.Text = g[1]; _attente.Stop(); Recharge();   // la page a déjà attendu la fin de la frappe
                    break;
                case "boutique":
                    if (!Magasin.Boutiques.Remove(g[1])) Magasin.Boutiques.Add(g[1]);
                    AppliqueBoutiques();
                    break;
                case "boutiques":
                    foreach (OffresSources.Boutique b in OffresSources.Boutiques)
                        if (g[1] == "toutes" || g[1] == "officielles" && Marchands.Type(b.Cle) == Marchands.Officielle) Magasin.Boutiques.Add(b.Cle); else Magasin.Boutiques.Remove(b.Cle);
                    AppliqueBoutiques();
                    break;
                case "page": if (g[1] == "suiv") Suivant(); else if (_pageIdx > 0) { _pageIdx--; Affiche(false); } break;
                case "reessayer": _gratuitsBruts = null; Recharge(); break;
                case "verifier": Verifie(); break;
                case "installes": SuitInstalles(); break;
                case "souhaits": ImporteSouhaits(); break;
                case "souhaits-gog": ImporteSouhaitsGog(); break;
                case "favori": BasculeFavori(o); break;
                case "suivi": BasculeSuivi(o); break;
                case "objectif":
                    if (!EstSuivi(o)) BasculeSuivi(o);
                    if (Suivi.DefinitObjectif(Magasin.Suivis, o.SteamAppId, int.Parse(g[2], CultureInfo.InvariantCulture))) Magasin.SauveSuivis();
                    break;
                case "masquer": if (OngletMasquable) Masque(o, g[2] == "deja" ? OffresMasquees.Possede : OffresMasquees.PasPourMoi); break;
                case "demasquer":
                    OffresMasquees.Masque m = Magasin.Masques.Find(x => InterfaceWeb.IdImage(x.Cle) == g[1]);
                    if (m != null) { OffresMasquees.Retire(Magasin.Masques, m.Cle); Magasin.SauveMasques(); if (OngletMasquable) Recharge(); }
                    break;
                case "demasquer-tout": Magasin.Masques.Clear(); Magasin.SauveMasques(); if (OngletMasquable) Recharge(); break;
                case "ouvrir": if (Offres.LienSur(o.Url)) MonetisationRuntime.OpenOffer(o.Url); break;
                case "comparer": ComparateurForm.Montre(o, Host); break;
                case "revendeur": string lien = LienRevendeur(o); if (lien != null) MonetisationRuntime.OpenOffer(lien); break;
                case "revendeurs": Revendeurs = i == 1; break;
                case "soutenir": Ouvre(Monetisation.Support(MonetisationRuntime.Settings)); break;
                case "partenaire":
                    Monetisation.Campaign c = Monetisation.ActiveCampaign(MonetisationRuntime.Settings, DateTimeOffset.UtcNow);
                    if (c != null) Ouvre(c.Url);
                    break;
                case "sponsor-masquer": _sponsorMasque = true; break;
                case "source": Ouvre(InterfaceWeb.SourcesPrix[i].Value); break;
            }
            Signale();
        }

        private void AppliqueBoutiques() { Magasin.SauveBoutiques(); MajStores(); Recharge(); }
    }
}
