#if BTTEST
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BTOptimizer
{
    /// <summary>
    /// Harnais : l'interface web branchée au vrai moteur, page par page (BT_UITEST=1 BT_WEB_UI=1 BT_UISHOT=dossier).
    /// Il n'appuie que sur le menu : aucun réglage n'est écrit.
    /// </summary>
    internal static class BancInterfaceWeb
    {
        [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint options);

        /// <summary>Posé avant la page : garde ce qu'elle signale (erreurs de script, refus de la CSP).</summary>
        internal const string Temoin = "window.__fautes = []; addEventListener('error', e => __fautes.push(e.message)); addEventListener('unhandledrejection', e => __fautes.push(String(e.reason)));"
                + "addEventListener('securitypolicyviolation', e => __fautes.push(e.violatedDirective + ' ' + e.blockedURI)); const ce = console.error; console.error = (...a) => { __fautes.push(a.map(String).join(' ')); ce(...a); };";

        internal static void Capture(string dossier, ref int erreurs)
        {
            Directory.CreateDirectory(dossier);
            using (var f = new DashboardForm())
            {
                f.StartPosition = FormStartPosition.Manual;
                f.ClientSize = new Size(1360, 860);
                f.Location = new Point(-5000, -5000);
                var sw = Stopwatch.StartNew();
                f.Show();
                if (!Attend(() => f.WebPret, 20000)) throw new InvalidOperationException("la page web n'a jamais répondu.");
                Console.WriteLine("  Interface web prête en " + sw.ElapsedMilliseconds + " ms.");

                List<string> menu = JsonSerializer.Deserialize<List<string>>(Evalue(f, "(window.__menu = [...document.querySelectorAll('aside button')].filter(b => b.innerText.trim() && !/Ctrl|Pro/.test(b.innerText))).map(b => b.innerText.trim())"));
                Console.WriteLine("  " + menu.Count + " entrées de menu.");
                if (menu.Count < 16) { erreurs++; Console.WriteLine("  [ERREUR] menu incomplet."); }
                for (int i = 0; i < menu.Count; i++)
                {
                    Page(f, dossier, i, menu[i], "", ref erreurs);
                    if (menu[i] != "Mes jeux" || Evalue(f, "document.querySelector('[data-jeu]')?.click() ?? !!document.querySelector('[data-jeu]')") == "false") continue;
                    Attend(() => Evalue(f, "document.querySelectorAll('main .anime-respire.block').length") == "0", 25000);
                    Pompe(1500); Image(f, dossier, i.ToString("00") + "-fiche");
                }

                // Fenêtre au plus petit : le menu se replie devant une page d'ONYX, rien ne doit déborder.
                f.Size = f.MinimumSize.IsEmpty ? new Size(1040, 680) : f.MinimumSize;
                foreach (string nom in new[] { menu[0], "Optimiser Windows", "Santé & entretien", "Mes jeux", "Examens", "Matériel en direct" })
                {
                    int i = menu.IndexOf(nom);
                    if (i < 0) { erreurs++; Console.WriteLine("  [ERREUR] absent du menu : " + nom); }
                    else Page(f, dossier, i, nom, "-petit", ref erreurs);
                }

                Evalue(f, "dispatchEvent(new KeyboardEvent('keydown', { key: 'k', ctrlKey: true, bubbles: true }))");
                Pompe(700);
                Image(f, dossier, "recherche");

                string fautes = Evalue(f, "window.__fautes");
                if (fautes != "[]") { erreurs++; Console.WriteLine("  [ERREUR] erreurs de la page : " + fautes); }
            }
        }

        private static void Page(DashboardForm f, string dossier, int i, string nom, string suffixe, ref int erreurs)
        {
            Evalue(f, "__menu[" + i + "].click()");
            Pompe(500);
            // « anime-respire » sur un bloc : place tenue pendant la lecture du PC.
            bool lu = Attend(() => Evalue(f, "document.querySelectorAll('main .anime-respire.block').length") == "0", 25000);
            Pompe(900);
            string etat = Evalue(f, "(() => { const m = document.querySelector('main'); return { h1: document.querySelector('h1')?.innerText ?? '', alerte: document.querySelector('[role=alert]')?.innerText ?? '', "
                + "deborde: m ? m.scrollWidth - m.clientWidth : -1 }; })()");
            // Hors de l'écran, Windows ne peint la page qu'à la capture : c'est elle qui demande les photos. On la refait une fois arrivées.
            if ((nom == "Actus" || nom == "Bons plans") && Environment.GetEnvironmentVariable("BT_ART_NETWORK") == "1") { Image(f, dossier, i.ToString("00") + suffixe); Pompe(6000); }
            Image(f, dossier, i.ToString("00") + suffixe);
            Console.WriteLine("  " + i.ToString("00") + suffixe + " " + nom.Replace("\n", " ") + " : " + etat);
            using (JsonDocument d = JsonDocument.Parse(etat))
                if (!lu || d.RootElement.GetProperty("alerte").GetString() != "" || d.RootElement.GetProperty("deborde").GetInt32() > 0)
                { erreurs++; Console.WriteLine("  [ERREUR] " + nom + (lu ? "" : " : jamais lue")); }
        }

        private static string Evalue(DashboardForm f, string js)
        {
            Task<string> t = f.EvalueWeb(js);
            if (!Attend(() => t.IsCompleted, 10000)) throw new InvalidOperationException("la page ne répond plus.");
            return t.Result;
        }

        private static bool Attend(Func<bool> pret, int ms)
        {
            var sw = Stopwatch.StartNew();
            while (!pret()) { if (sw.ElapsedMilliseconds > ms) return false; Application.DoEvents(); System.Threading.Thread.Sleep(10); }
            return true;
        }

        private static void Pompe(int ms) { var sw = Stopwatch.StartNew(); Attend(() => sw.ElapsedMilliseconds > ms, ms + 50); }

        private static void Image(Form f, string dossier, string nom)
        {
            using (var b = new Bitmap(f.Width, f.Height))
            {
                using (Graphics g = Graphics.FromImage(b))
                {
                    IntPtr hdc = g.GetHdc();
                    try { PrintWindow(f.Handle, hdc, 2); } finally { g.ReleaseHdc(hdc); }   // 2 : contenu composé par la carte graphique compris
                }
                b.Save(Path.Combine(dossier, nom + ".png"), ImageFormat.Png);
            }
        }
    }
}
#endif
