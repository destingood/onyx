using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

namespace BTOptimizer
{
    /// <summary>Bons plans et Actus : le lien entre la page web et les pages classiques, qui restent cachées et gardent la recherche, les flux et les fichiers.</summary>
    internal sealed partial class DashboardForm
    {
        /// <summary>Page classique créée sans être montrée. Sa fenêtre doit exister : ses réponses reviennent par BeginInvoke.</summary>
        private T PageCachee<T>(int idx) where T : FpsPage
        {
            if (_pages[idx] == null) _pages[idx] = CreatePage(idx);
            IntPtr fenetre = _pages[idx].Handle;
            return fenetre == IntPtr.Zero ? null : (T)_pages[idx];
        }

        private PageBonsPlans PageOffres() { return PageCachee<PageBonsPlans>(InterfaceWeb.PageBonsPlans); }
        private PageActus PageTitres() { return PageCachee<PageActus>(InterfaceWeb.PageActus); }

        internal void PousseWeb(string nom, object etat) { if (_webActif) EvenementWeb(nom, etat); }

        /// <summary>Noms des jeux trouvés sur ce PC. Le premier appel les cherche : jamais sur le fil d'interface.</summary>
        internal List<string> NomsInstallesWeb() { return JeuxWeb(false).Values.Select(g => g.Name).ToList(); }

        // Le type d'un disque ne change pas pendant que l'application tourne ; la lecture WMI coûte, elle n'est faite qu'une fois.
        private static readonly Lazy<Dictionary<char, Diagnostics.DriveKind>> _typesDisques = new Lazy<Dictionary<char, Diagnostics.DriveKind>>(Diagnostics.DriveTypes);

        private static InterfaceWeb.Disque DisqueWeb(DriveInfo d)
        {
            Diagnostics.DriveKind k;
            char lettre = char.ToUpperInvariant(d.Name[0]);
            return new InterfaceWeb.Disque
            {
                Nom = d.Name.TrimEnd('\\'), Libre = d.AvailableFreeSpace, Total = d.TotalSize,
                Type = _typesDisques.Value.TryGetValue(lettre, out k) ? InterfaceWeb.TypeCourt(k.MediaType, k.BusType) : null,
                Systeme = char.ToUpperInvariant(Environment.SystemDirectory[0]) == lettre,
            };
        }

        private void OffresWeb(int id)
        {
            PageBonsPlans p = PageOffres();
            p.OuvreWeb();
            Envoie(InterfaceWeb.Reponse(id, p.EtatWeb()));
        }

        private void ActusWeb(int id)
        {
            PageActus p = PageTitres();
            p.OuvreWeb();
            p.EnvoieWeb(e => { if (e == null) RefuseWeb(id, "Lecture impossible. Le détail est dans le journal."); else Repond(id, e); }, true);
        }

        /// <summary>Image d'une carte ; faux si l'adresse n'en demande pas une.</summary>
        private bool SertImageCarte(CoreWebView2WebResourceRequestedEventArgs e)
        {
            string offre = InterfaceWeb.ImageDe(e.Request.Uri, "offre"), actu = offre == null ? InterfaceWeb.ImageDe(e.Request.Uri, "actu") : null;
            if (offre != null) SertDessin(e, e.GetDeferral(), pret => PageOffres().ImageWeb(offre, pret));
            else if (actu != null) SertDessin(e, e.GetDeferral(), pret => PageTitres().ImageWeb(actu, pret));
            string media = offre == null && actu == null ? InterfaceWeb.MediaDrop(e.Request.Uri) : null;
            if (media != null) SertMediaDrop(e, e.GetDeferral(), media);
            return offre != null || actu != null || media != null;
        }

        /// <summary>Image ou vidéo de l'habillage publié. 404 au moindre doute : la page dessine alors son propre décor.</summary>
        private async void SertMediaDrop(CoreWebView2WebResourceRequestedEventArgs e, CoreWebView2Deferral attente, string champ)
        {
            try
            {
                string type = null;
                byte[] b = await Task.Run(() => MajEtatMachine.Media(champ, out type));
                if (_webEnv == null) return;
                e.Response = b == null ? _webEnv.CreateWebResourceResponse(null, 404, "Not Found", "")
                    : _webEnv.CreateWebResourceResponse(new MemoryStream(b), 200, "OK", "Content-Type: " + type + "\r\nX-Content-Type-Options: nosniff\r\nCache-Control: max-age=600");
            }
            catch (Exception ex) { JournalTechnique.Echec("Habillage de version", ex); }
            finally { attente.Complete(); }
        }

        /// <summary>
        /// Répond par une image d'ONYX dès qu'elle est lue, 404 si rien n'arrive : la page a son propre repli. Le dessin est demandé
        /// plusieurs fois, chaque étape (index, puis image, puis repli) rappelant quand elle est prête.
        /// </summary>
        private async void SertDessin(CoreWebView2WebResourceRequestedEventArgs e, CoreWebView2Deferral attente, Func<Action, Image> dessin, int essais = 4)
        {
            try
            {
                byte[] octets = null;
                for (int essai = 0; essai < essais; essai++)
                {
                    var pret = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    Image i = dessin(() => pret.TrySetResult(true));
                    if (i != null)
                    {
                        // Encodée sur ce fil, le seul à dessiner ces images : GDI+ refuse deux usages à la fois.
                        using (var m = new MemoryStream()) { i.Save(m, System.Drawing.Imaging.ImageFormat.Jpeg); octets = m.ToArray(); }
                        break;
                    }
                    if (await Task.WhenAny(pret.Task, Task.Delay(6000)) != pret.Task) break;
                }
                if (_webEnv == null) return;
                e.Response = octets == null
                    ? _webEnv.CreateWebResourceResponse(null, 404, "Not Found", "")
                    : _webEnv.CreateWebResourceResponse(new MemoryStream(octets), 200, "OK", "Content-Type: image/jpeg\r\nX-Content-Type-Options: nosniff\r\nCache-Control: max-age=600");
            }
            catch (Exception ex) { JournalTechnique.Echec("Interface web : image", ex); }   // la page garde son repli
            finally { try { attente.Complete(); } catch (Exception) { } }   // page fermée entre-temps : plus personne n'attend
        }
    }
}
