using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BTOptimizer
{
    /// <summary>
    /// Offre Pro sur ce PC : licence enregistrée, connexion au vendeur, et question unique posée par chaque
    /// porte d'entrée (<see cref="Permis"/> sans écran, <see cref="Demande"/> avec la fenêtre d'achat).
    /// ONYX ne contacte le vendeur que si une clé a été saisie ici.
    /// </summary>
    internal static class OffreProMachine
    {
        private const string Api = "https://api.polar.sh/v1/customer-portal/license-keys/";
        private static readonly object _verrou = new object();
        private static OffrePro.Licence _licence;
        private static bool _lue;
        private static DateTime _prochainEssai;   // vendeur injoignable : un essai par jour, pas un par tour de minuteur
        private static string Chemin { get { return AppPaths.File("bt-licence-pro.txt"); } }
#if BTTEST
        internal static OffrePro.Licence Apercu;
#endif

        public static OffrePro.Vente Vente { get { return MonetisationRuntime.Settings.Pro; } }
        public static bool EnVente { get { return OffrePro.EnVente(Vente); } }

        public static OffrePro.Licence Licence
        {
            get
            {
#if BTTEST
                if (Apercu != null) return Apercu;
#endif
                lock (_verrou)
                {
                    if (_lue) return _licence;
                    _lue = true;
                    try
                    {
                        if (File.Exists(Chemin))
                            _licence = OffrePro.Lit(Encoding.UTF8.GetString(ProtectedData.Unprotect(
                                Convert.FromBase64String(File.ReadAllText(Chemin).Trim()), null, DataProtectionScope.LocalMachine)));
                    }
                    // Fichier copié d'un autre PC ou abîmé : version gratuite, la clé se ressaisit.
                    catch (Exception ex) { JournalTechnique.Echec("OffrePro.Licence", ex); }
                    return _licence;
                }
            }
        }

        /// <summary>Chiffrée pour ce PC, et pour tous ses comptes : le gardien de démarrage peut tourner sous un autre.</summary>
        private static void Enregistre(OffrePro.Licence l)
        {
            lock (_verrou)
            {
                if (l == null) { if (File.Exists(Chemin)) File.Delete(Chemin); }
                else EcritureSure.Texte(Chemin, Convert.ToBase64String(ProtectedData.Protect(
                    Encoding.UTF8.GetBytes(OffrePro.Texte(l)), null, DataProtectionScope.LocalMachine)));
                _licence = l; _lue = true;
            }
        }

        public static OffrePro.Statut Statut { get { return OffrePro.Juge(Vente, Licence, DateTime.UtcNow); } }

        public static bool Permis(FonctionPro f) { return OffrePro.Permis(Statut); }

        /// <summary>Vrai si ce réglage du catalogue est une fonction Pro non ouverte ici.</summary>
        public static bool Verrouille(string id) { return OffrePro.ReglagePro(id) && !OffrePro.Permis(Statut); }

        /// <summary>Même question, à l'écran : si la fonction est fermée, montre l'offre, puis redit si elle s'est ouverte.</summary>
        public static bool Demande(IWin32Window parent, FonctionPro f)
        {
            if (Permis(f)) return true;
            using (var fen = new OffreProForm(f)) fen.ShowDialog(parent);
            return Permis(f);
        }

        /// <summary>Sélection automatique ramenée à ce que cette version peut appliquer (voir OffrePro.Ouverts).</summary>
        public static HashSet<string> Ouverts(HashSet<string> ids, List<Tweak> tous)
        {
            return OffrePro.Ouverts(ids, tous.Where(t => t.Recommended).Select(t => t.Id).ToHashSet(), Permis(FonctionPro.PresetEsport));
        }

        /// <summary>« -apply &lt;mode&gt; » : seuls les lots Pro sont contrôlés. « -revert » n'appelle jamais ceci.</summary>
        public static bool PermisCli(string mode, Action<string, int> log)
        {
            FonctionPro? f = OffrePro.ModeCli(mode);
            if (f == null || Permis(f.Value)) return true;
            log(OffrePro.Nom(f.Value) + " : réservé à ONYX Pro. Rien n'a été modifié.", 2);
            return false;
        }

        // ------------------------------------------------------------------ vendeur

        /// <summary>Active une clé sur ce PC. Rend le message à montrer ; l'état se lit ensuite dans <see cref="Statut"/>.</summary>
        public static async Task<string> Active(string saisie)
        {
            if (!EnVente) return "La vente n'est pas encore ouverte.";
            string cle = OffrePro.Normalise(saisie);
            if (!OffrePro.Plausible(cle)) return "Ce texte ne ressemble pas à une clé ONYX. Copie-la depuis l'e-mail d'achat.";
            Tuple<int, string> http = await Envoie("activate", OffrePro.CorpsActivation(Vente, cle, DateTime.Now)).ConfigureAwait(false);
            OffrePro.Reponse r = OffrePro.LitActivation(Vente, cle, http.Item1, http.Item2);
            if (r.Verdict != OffrePro.Verdict.Accepte) return r.Message;
            var l = new OffrePro.Licence { Cle = cle, Activation = r.Activation, VerifieUtc = DateTime.UtcNow, ExpireUtc = r.ExpireUtc };
            try { Enregistre(l); }
            catch (Exception ex)
            {
                // Sans fichier, l'activation serait perdue à la fermeture : on rend la place plutôt que d'user un PC de l'acheteur.
                JournalTechnique.Echec("OffrePro.Active", ex);
                await Envoie("deactivate", OffrePro.CorpsLicence(Vente, l)).ConfigureAwait(false);
                return "Clé valide, mais impossible de l'enregistrer sur ce PC : " + ex.Message;
            }
            return "Merci ! " + OffrePro.Phrase(Statut, l);
        }

        /// <summary>Revérifie la clé, au plus tous les 14 jours. À appeler hors du fil graphique ; muet.</summary>
        public static async Task RevoitSiBesoin()
        {
            OffrePro.Licence l = Licence;
            if (!OffrePro.ARevoir(Vente, l, DateTime.UtcNow) || DateTime.UtcNow < _prochainEssai) return;
            _prochainEssai = DateTime.UtcNow.AddDays(1);
            Tuple<int, string> http = await Envoie("validate", OffrePro.CorpsLicence(Vente, l)).ConfigureAwait(false);
            OffrePro.Reponse r = OffrePro.LitValidation(Vente, l, http.Item1, http.Item2);
            if (r.Verdict == OffrePro.Verdict.Injoignable) return;
            try { Enregistre(OffrePro.Apres(l, r, DateTime.UtcNow)); }
            catch (Exception ex) { JournalTechnique.Echec("OffrePro.Revoit", ex); }
        }

        /// <summary>Retire la clé de ce PC et rend la place chez le vendeur. Rend null si c'est fait, sinon la raison.</summary>
        public static async Task<string> Retire()
        {
            OffrePro.Licence l = Licence;
            if (l == null) return null;
            if (EnVente && !string.IsNullOrEmpty(l.Activation))
            {
                Tuple<int, string> http = await Envoie("deactivate", OffrePro.CorpsLicence(Vente, l)).ConfigureAwait(false);
                // 204 : retiré. 404 : le vendeur ne connaît déjà plus ce PC. Sinon on garde la clé, la place serait perdue.
                if (http.Item1 != 204 && http.Item1 != 404) return "Le vendeur ne répond pas : la clé reste sur ce PC. Réessaie plus tard.";
            }
            try { Enregistre(null); return null; }
            catch (Exception ex) { JournalTechnique.Echec("OffrePro.Retire", ex); return "Impossible d'effacer la clé : " + ex.Message; }
        }

        /// <summary>Code HTTP (0 : pas de réponse) et corps. La clé part dans le corps, jamais dans l'adresse ni au journal.</summary>
        private static async Task<Tuple<int, string>> Envoie(string action, string corps)
        {
#if BTTEST
            await Task.CompletedTask;
            return Tuple.Create(0, "");   // le harnais ne contacte jamais le vendeur
#else
            try
            {
                using (var gestion = new HttpClientHandler { AllowAutoRedirect = false })
                using (var http = new HttpClient(gestion) { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 262144 })
                using (var contenu = new StringContent(corps, Encoding.UTF8, "application/json"))
                {
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("ONYX");
                    using (HttpResponseMessage r = await http.PostAsync(Api + action, contenu).ConfigureAwait(false))
                        return Tuple.Create((int)r.StatusCode, await r.Content.ReadAsStringAsync().ConfigureAwait(false));
                }
            }
            catch (Exception ex)
            {
                JournalTechnique.Echec("OffrePro." + action, ex);
                return Tuple.Create(0, "");
            }
#endif
        }
    }
}
