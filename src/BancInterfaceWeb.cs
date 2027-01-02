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
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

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

                if (Environment.GetEnvironmentVariable("BT_NIX_UI") == "1") { Evalue(f, ReleveMenu); Nix(f, dossier, ref erreurs); Copilote(f, dossier, ref erreurs); Fautes(f, ref erreurs); return; }
                if (Environment.GetEnvironmentVariable("BT_VISEE_UI") == "1") { Evalue(f, ReleveMenu); Visee(f, dossier, ref erreurs); Fautes(f, ref erreurs); return; }
                List<string> menu = JsonSerializer.Deserialize<List<string>>(Evalue(f, "(window.__menu = [...document.querySelectorAll('aside button')].filter(b => b.innerText.trim() && !/Ctrl|Pro/.test(b.innerText))).map(b => b.innerText.trim())"));
                Console.WriteLine("  " + menu.Count + " entrées de menu.");
                if (menu.Count < 16) { erreurs++; Console.WriteLine("  [ERREUR] menu incomplet."); }
                for (int i = 0; i < menu.Count; i++)
                {
                    Page(f, dossier, i, menu[i], "", ref erreurs);
                    if (i == Rang(menu, "En jeu")) Visee(f, dossier, ref erreurs);   // ouverte depuis « En jeu », elle remplace tout l'écran, menu compris
                    if (menu[i] != "Mes jeux" || Evalue(f, "document.querySelector('[data-jeu]')?.click() ?? !!document.querySelector('[data-jeu]')") == "false") continue;
                    Attend(() => Evalue(f, "document.querySelectorAll('main .anime-respire.block').length") == "0", 25000);
                    Pompe(1500); Image(f, dossier, i.ToString("00") + "-fiche");
                }

                // Les trois pages refaites, aux deux tailles de bureau courantes : quatre disques sur une ligne, rien de recouvert en bas.
                foreach (Size taille in new[] { new Size(1280, 720), new Size(1440, 900) })
                {
                    f.ClientSize = taille;
                    foreach (string nom in new[] { "Nettoyage & disques", "Bons plans", "Actus" })
                    {
                        string suffixe = "-" + taille.Width;
                        Page(f, dossier, Rang(menu, nom), nom, suffixe, ref erreurs);
                        if (nom == "Nettoyage & disques") Console.WriteLine("     colonnes de disques : " + Evalue(f, "getComputedStyle(document.querySelector('main .grid')).gridTemplateColumns.split(' ').length"));
                        Console.WriteLine("     images : " + Evalue(f, "(() => { const i = [...document.querySelectorAll('main img')]; return i.filter(x => x.naturalWidth > 0).length + ' chargées sur ' + i.length + ', ' + document.querySelectorAll('main article').length + ' cartes'; })()"));
                        Evalue(f, "document.querySelector('main').scrollTo({ top: 999999, behavior: 'instant' })");
                        Pompe(600);
                        Image(f, dossier, Rang(menu, nom).ToString("00") + suffixe + "-bas");
                        string caches = Evalue(f, Recouverts);
                        if (caches != "[]") { erreurs++; Console.WriteLine("  [ERREUR] " + nom + suffixe + " : recouverts " + caches); }
                    }
                }

                Nix(f, dossier, ref erreurs);
                Copilote(f, dossier, ref erreurs);

                // Chaque onglet de Bons plans et d'Actus : aucun n'écrit de réglage, tous doivent rendre une page sans erreur.
                foreach (string nom in new[] { "Bons plans", "Actus" })
                {
                    Evalue(f, "__menu[" + Rang(menu, nom) + "].click()");
                    Pompe(700);
                    int n = int.Parse(Evalue(f, "document.querySelectorAll('main [role=tab]').length"));
                    if (n < 3) { erreurs++; Console.WriteLine("  [ERREUR] " + nom + " : onglets absents."); }
                    for (int i = 0; i < n; i++)
                    {
                        Evalue(f, "document.querySelectorAll('main [role=tab]')[" + i + "].click()");
                        Pompe(500);
                        bool lu = Attend(() => Evalue(f, "document.querySelectorAll('main .anime-respire.block').length") == "0", 30000);
                        Pompe(700);
                        string etat = Evalue(f, "[document.querySelector('main [role=tab][aria-selected=true]').innerText.replace(/\\n/g, ' '), document.querySelectorAll('main article').length, document.querySelector('[role=alert]')?.innerText ?? '']");
                        Console.WriteLine("  " + nom + " > " + etat);
                        if (!lu || !etat.EndsWith(",\"\"]")) { erreurs++; Console.WriteLine("  [ERREUR] onglet " + i); }
                        Image(f, dossier, "onglet-" + nom.Replace(" ", "") + "-" + i);
                    }
                    Evalue(f, "document.querySelectorAll('main [role=tab]')[" + (nom == "Actus" ? 1 : 0) + "].click()");
                    Pompe(300);
                }

                // Page suivante puis recherche : la réponse d'ONYX doit remplacer la grille.
                Evalue(f, "__menu[" + Rang(menu, "Bons plans") + "].click()");
                Attend(() => Evalue(f, "[...document.querySelectorAll('main nav button')].at(-1)?.disabled ?? true") == "false", 20000);
                Evalue(f, "[...document.querySelectorAll('main nav button')].at(-1)?.click()");
                bool page2 = Attend(() => Evalue(f, "document.querySelector('main nav')?.innerText.includes('Page 2') ?? false") == "true", 15000);
                Console.WriteLine("  Pied de grille : " + Evalue(f, "document.querySelector('main nav')?.innerText ?? 'absent'"));
                Evalue(f, "(() => { const c = document.querySelector('main input'); Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set.call(c, 'witcher'); c.dispatchEvent(new Event('input', { bubbles: true })); })()");
                Pompe(1500);
                string titres = "JSON.stringify([...document.querySelectorAll('main article h3')].map(x => x.innerText))";
                bool cherche = Attend(() => Evalue(f, "(() => { const t = [...document.querySelectorAll('main article h3')].map(x => x.innerText); return t.length > 1 && /witcher/i.test(t[0]) && /witcher/i.test(t[1]); })()") == "true", 20000);
                Console.WriteLine("  Recherche « witcher » : champ " + Evalue(f, "document.querySelector('main input').value") + ", titres " + Evalue(f, titres));
                Console.WriteLine("  Bons plans : page 2 " + page2 + ", recherche " + cherche);
                if (!page2 || !cherche) { erreurs++; Console.WriteLine("  [ERREUR] page suivante ou recherche sans réponse."); }
                Pompe(2500);
                Image(f, dossier, "bons-plans-recherche");

                // Fenêtre au plus petit : le menu se replie devant une page d'ONYX, rien ne doit déborder.
                f.Size = f.MinimumSize.IsEmpty ? new Size(1040, 680) : f.MinimumSize;
                foreach (string nom in new[] { menu[0], "Optimiser Windows", "Santé & entretien", "Mes jeux", "Examens", "Matériel en direct" })
                {
                    int i = Rang(menu, nom);
                    if (i < 0) { erreurs++; Console.WriteLine("  [ERREUR] absent du menu : " + nom); }
                    else Page(f, dossier, i, nom, "-petit", ref erreurs);
                }

                Evalue(f, "dispatchEvent(new KeyboardEvent('keydown', { key: 'k', ctrlKey: true, bubbles: true }))");
                Pompe(700);
                Image(f, dossier, "recherche");

                Fautes(f, ref erreurs);
            }
        }

        /// <summary>NIX : ses cinq onglets, puis la page Mises à jour ouverte depuis « Récents », aux deux tailles courantes.</summary>
        private static void Nix(DashboardForm f, string dossier, ref int erreurs)
        {
            const string Bouton = "document.querySelector('[data-mascotte] > button')";
            const string Onglets = "[...document.querySelectorAll('[role=dialog] [role=tab]')]";
            foreach (Size taille in new[] { new Size(1280, 720), new Size(1440, 900) })
            {
                f.ClientSize = taille;
                Evalue(f, "__menu[0].click()"); Pompe(900);
                if (Evalue(f, "!!" + Bouton) != "true") { erreurs++; Console.WriteLine("  [ERREUR] NIX absent."); return; }
                Evalue(f, Bouton + ".click()"); Pompe(900);
                int n = int.Parse(Evalue(f, Onglets + ".length"));
                if (n != 5) { erreurs++; Console.WriteLine("  [ERREUR] NIX : " + n + " onglet(s) au lieu de 5."); return; }
                for (int i = 0; i < n; i++)
                {
                    Evalue(f, Onglets + "[" + i + "].click()"); Pompe(500);
                    string etat = Evalue(f, "(() => { const d = document.querySelector('[role=dialog]'), r = d.getBoundingClientRect(), b = d.querySelector('[role=tablist]'); return [r.top >= 0 && r.right <= innerWidth && r.bottom <= innerHeight, b.scrollWidth <= b.clientWidth]; })()");
                    if (etat != "[true,true]") { erreurs++; Console.WriteLine("  [ERREUR] NIX, onglet " + i + " : tiroir ou onglets qui débordent " + etat); }
                    Image(f, dossier, "nix-" + i + "-" + taille.Width);
                }
                Evalue(f, Onglets + "[2].click()"); Pompe(400);
                Evalue(f, "[...document.querySelectorAll('[role=dialog] button')].at(-1).click()"); Pompe(1500);
                string maj = Evalue(f, "[document.querySelector('h1').innerText, document.querySelectorAll('main details').length > 0, document.querySelector('[role=alert]')?.innerText ?? '']");
                Console.WriteLine("  Mises à jour " + taille.Width + " : " + maj);
                if (!maj.Contains("true,\"\"]")) { erreurs++; Console.WriteLine("  [ERREUR] page Mises à jour sans historique, ou en erreur."); }
                Image(f, dossier, "maj-" + taille.Width);
            }
        }

        /// <summary>Le Copilote face au vrai moteur : une lecture du PC, puis une action qui doit attendre un accord. Rien n'est accepté, rien n'est écrit.</summary>
        private static void Copilote(DashboardForm f, string dossier, ref int erreurs)
        {
            f.ClientSize = new Size(1440, 900);
            f.ShowPage(InterfaceWeb.PageCopilote);
            if (!Attend(() => Evalue(f, "!!document.querySelector('main textarea')") == "true", 10000)) { erreurs++; Console.WriteLine("  [ERREUR] Copilote : pas de zone de saisie."); return; }
            Pompe(800);
            Demande(f, "Combien de place sur mes disques ?");
            bool disques = Attend(() => Evalue(f, "document.querySelectorAll('main [role=meter]').length") != "0", 20000);
            Pompe(600);
            Image(f, dossier, "copilote-disques");
            bool avant = GameBoost.IsActive;
            Demande(f, "Active le mode jeu");
            bool accord = Attend(() => Evalue(f, "[...document.querySelectorAll('main section button')].some(b => b.innerText === 'Refuser')") == "true", 20000);
            Pompe(1000);
            Image(f, dossier, "copilote-accord");
            bool intact = GameBoost.IsActive == avant;
            Evalue(f, "[...document.querySelectorAll('main section button')].find(b => b.innerText === 'Refuser')?.click()");
            bool refuse = Attend(() => Evalue(f, "[...document.querySelectorAll('main section button')].some(b => b.innerText === 'Refuser')") == "false", 8000);
            Console.WriteLine("  Copilote : disques lus " + disques + ", accord demandé " + accord + ", rien changé sans accord " + intact + ", refus pris " + refuse);
            if (!disques || !accord || !intact || !refuse || GameBoost.IsActive != avant) { erreurs++; Console.WriteLine("  [ERREUR] Copilote : " + Evalue(f, "document.querySelector('main').innerText.slice(-400)")); }

            // Le message que Windows envoie quand le joueur tape son raccourci, sans inscrire ni presser de touche ici.
            SendMessage(f.Handle, 0x0312, (IntPtr)0xB77, IntPtr.Zero);
            bool palette = Attend(() => Evalue(f, "document.activeElement?.matches('dialog[open] input') ?? false") == "true", 8000);
            Console.WriteLine("  Raccourci Windows de NIX : palette ouverte, prête à écrire " + palette);
            if (!palette) { erreurs++; Console.WriteLine("  [ERREUR] raccourci de NIX : " + Evalue(f, "document.activeElement?.outerHTML.slice(0, 200) ?? ''")); }
            Image(f, dossier, "copilote-raccourci");
        }

        private static void Demande(DashboardForm f, string question)
        {
            Evalue(f, "(() => { const c = document.querySelector('main textarea'); Object.getOwnPropertyDescriptor(HTMLTextAreaElement.prototype, 'value').set.call(c, " + JsonSerializer.Serialize(question) + "); c.dispatchEvent(new Event('input', { bubbles: true })); })()");
            Pompe(200);
            Evalue(f, "document.querySelector('main textarea').form.requestSubmit()");
        }

        private const string ReleveMenu = "(window.__menu = [...document.querySelectorAll('aside button')].filter(b => b.innerText.trim() && !/Ctrl|Pro/.test(b.innerText))).length";

        private static void Fautes(DashboardForm f, ref int erreurs)
        {
            string fautes = Evalue(f, "window.__fautes");
            if (fautes != "[]") { erreurs++; Console.WriteLine("  [ERREUR] erreurs de la page : " + fautes); }
        }

        /// <summary>L'entraînement à la visée : chaque onglet, l'arène 3D, puis le retour au menu. BT_VISEE_SOURIS=1 joue une vraie partie en plein écran (quelques secondes, souris prise).</summary>
        private static void Visee(DashboardForm f, string dossier, ref int erreurs)
        {
            string nom = JsonSerializer.Serialize(Langue.T("En jeu").ToLowerInvariant());
            // Le menu principal est dans un « aside », celui de la visée non.
            Evalue(f, "window.__onglets = () => [...document.querySelectorAll('nav button')].filter(b => !b.closest('aside')); 0");
            Evalue(f, "__menu.find(b => b.innerText.trim().toLowerCase() === " + nom + ")?.click()");
            if (!Attend(() => Evalue(f, "!!document.querySelector('main [data-visee]')") == "true", 10000)) { erreurs++; Console.WriteLine("  [ERREUR] visée : introuvable dans « En jeu »."); return; }
            Evalue(f, "document.querySelector('main [data-visee]').click()");
            if (!Attend(() => int.Parse(Evalue(f, "window.__onglets().length")) >= 9, 10000)) { erreurs++; Console.WriteLine("  [ERREUR] visée : jamais ouverte."); return; }
            for (int i = 0; i < 9; i++)
            {
                Evalue(f, "window.__onglets()[" + i + "].click()");
                Pompe(1300);
                string etat = Evalue(f, "(() => { const m = document.querySelector('main') ?? document.body; return [window.__onglets()[" + i + "].innerText.trim(), document.querySelector('[role=alert]')?.innerText ?? '', "
                    + "[...m.querySelectorAll('*'), m].filter(e => e.scrollWidth > e.clientWidth + 1 && /auto|scroll/.test(getComputedStyle(e).overflowX)).length]; })()");
                Console.WriteLine("  visée > " + etat);
                if (!etat.EndsWith(",\"\",0]")) { erreurs++; Console.WriteLine("  [ERREUR] visée, onglet " + i); }
                Image(f, dossier, "visee-" + i);
            }
            if (Environment.GetEnvironmentVariable("BT_VISEE_SOURIS") == "1") PartieDeVisee(f, dossier, ref erreurs);
            Evalue(f, "[...document.querySelectorAll('button')].filter(b => b.innerText.trim() === " + JsonSerializer.Serialize(Langue.T("Quitter")) + ").at(-1).click()");
            if (!Attend(() => int.Parse(Evalue(f, ReleveMenu)) >= 16, 8000)) { erreurs++; Console.WriteLine("  [ERREUR] visée : le menu n'est pas revenu."); }
            if (!Attend(() => Evalue(f, "!!document.querySelector('main [data-visee]')") == "true", 8000)) { erreurs++; Console.WriteLine("  [ERREUR] visée : « Quitter » ne ramène pas à « En jeu »."); }
        }

        private static void PartieDeVisee(DashboardForm f, string dossier, ref int erreurs)
        {
            if (f.WindowState == FormWindowState.Minimized) Console.WriteLine("  visée : fenêtre réduite pendant le contrôle, remise.");
            f.WindowState = FormWindowState.Normal; f.Location = new Point(60, 40); f.Activate(); Pompe(400);
            Rectangle avant = f.Bounds;
            Evalue(f, "window.__onglets()[0].click()");
            Pompe(900);
            // Un clic simulé ne donne pas le droit de prendre la souris : le protocole de test le demande au nom du joueur.
            Task<string> t = f.GesteWeb("[...document.querySelectorAll('aside[aria-label] button')].filter(b => b.offsetWidth > 200).at(-1).click()");
            Attend(() => t.IsCompleted, 5000);
            bool prise = Attend(() => Evalue(f, "!!document.pointerLockElement") == "true", 4000);
            Pompe(4300);
            bool plein = f.Bounds == Screen.FromControl(f).Bounds;
            Console.WriteLine("  visée, partie : souris prise " + prise + ", plein écran " + plein + ", affichage " + Evalue(f, "document.querySelector('[role=application]')?.innerText.replace(/\\n+/g, ' ') ?? 'aucun'"));
            Image(f, dossier, "visee-partie");
            Evalue(f, "document.exitPointerLock()"); Pompe(700);
            Image(f, dossier, "visee-pause");
            Evalue(f, "document.exitFullscreen().catch(() => {})"); Pompe(900);
            bool rendue = f.Bounds == avant;
            Console.WriteLine("  visée, retour : fenêtre à sa place " + rendue + " (" + avant + " puis " + f.Bounds + ")");
            Evalue(f, "[...document.querySelectorAll('[role=dialog] button')].at(-1)?.click()"); Pompe(900);
            f.Location = new Point(-5000, -5000);
            if (!prise || !plein || !rendue) { erreurs++; Console.WriteLine("  [ERREUR] visée : souris, plein écran ou retour."); }
        }

        /// <summary>Boutons de la page qu'un autre élément (bulle, barre de mise à jour) couvre en leur centre.</summary>
        private const string Recouverts = "(() => { const m = document.querySelector('main'), c = m.getBoundingClientRect(); return [...m.querySelectorAll('button, select, input')].filter(b => { const r = b.getBoundingClientRect(), "
                + "x = r.x + r.width / 2, y = r.y + r.height / 2; if (!r.width || y < c.top || y > c.bottom) return false; const e = document.elementFromPoint(x, y); return e && !b.contains(e) && !e.contains(b); }).map(b => b.innerText || b.ariaLabel); })()";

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

        /// <summary>Rang d'une entrée du menu, que la page soit affichée en français ou en anglais.</summary>
        private static int Rang(System.Collections.Generic.IList<string> menu, string nom)
        {
            for (int i = 0; i < menu.Count; i++)
                if (string.Equals(menu[i], nom, StringComparison.OrdinalIgnoreCase) || string.Equals(menu[i], Langue.T(nom), StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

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
