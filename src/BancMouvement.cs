#if BTTEST
using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace BTOptimizer
{
    /// <summary>Harnais : animations réellement jouées (BT_UITEST=1), ou elles seules avec leurs images et leur coût (BT_MOUVEMENT_UI=1).</summary>
    internal static class BancMouvement
    {
        private static void Attend(int ms)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms) { Application.DoEvents(); System.Threading.Thread.Sleep(5); }
        }

        /// <summary>Passage par le milieu, arrivée exacte, retour en plein trajet, clics rapides, coupure immédiate.</summary>
        internal static void Verifie(ref int err)
        {
            Console.WriteLine("Mouvement des interrupteurs et du menu...");
            bool seul = Environment.GetEnvironmentVariable("BT_MOUVEMENT_UI") == "1";
            string dossier = Environment.GetEnvironmentVariable("BT_UISHOT");
            bool avant = Anim.Enabled, avantForce = Anim.ForceOff;
            int ko = 0;
            Action<string, bool> verifie = (quoi, ok) => { if (!ok) { ko++; Console.WriteLine("  KO " + quoi); } };
            var dash = new DashboardForm { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000), ShowInTaskbar = false };
            try
            {
                dash.Show(); Attend(200);
                Anim.ForceOff = false; Anim.Enabled = true;

                int images = 0, milieu = 0;
                Glissade g = null;
                g = new Glissade(() => { images++; if (g.Valeur > 0f && g.Valeur < 1f) milieu++; });
                g.Vers(1f, Mouvement.Valeur); Attend(Mouvement.Valeur + 250);
                int premiere = images;
                verifie("une glissade passe par des valeurs intermédiaires et finit à 1 (" + premiere + " images, " + g.Valeur + ")", milieu > 3 && g.Valeur == 1f && g.Arrivee);
                g.Vers(0f, Mouvement.Valeur); Attend(120);
                float ici = g.Valeur;
                g.Vers(1f, Mouvement.Valeur);
                verifie("un geste contraire repart de la position visible (" + ici + ")", ici > 0f && ici < 1f && g.Valeur == ici);
                Attend(Mouvement.Valeur + 250);
                verifie("arrivée exacte après un retour (" + g.Valeur + ")", g.Valeur == 1f);

                for (int i = 0; i < 40; i++) { dash.Goto(i % 12); Attend(10); }   // clics plus rapides que l'animation
                dash.Goto(7); Attend(500);
                verifie("le repère du menu finit sur la page ouverte", dash.RepereEnPlace(7));
                verifie("le menu se déplie jusqu'au bout", dash.RailPleinApres(true, Attend));
                verifie("le menu se replie jusqu'au bout", dash.RailPleinApres(false, Attend));
                if (seul && !string.IsNullOrEmpty(dossier)) Film(dash, dossier);

                Anim.Enabled = false;
                g.Vers(0f, Mouvement.Valeur);
                verifie("animations coupées : arrivée immédiate", g.Valeur == 0f);
                dash.Goto(1);
                verifie("animations coupées : repère immédiat", dash.RepereEnPlace(1));
                if (ko == 0) Console.WriteLine("  Mouvement OK (" + premiere + " images en " + Mouvement.Valeur + " ms).");
            }
            catch (Exception ex) { ko++; Console.WriteLine("  KO mouvement : " + ex.GetType().Name + " — " + ex.Message); }
            finally { Anim.ForceOff = avantForce; Anim.Enabled = avant; err += ko; dash.Dispose(); }
        }

        /// <summary>Menu et interrupteur en plein trajet, puis le coût d'une image de chacun.</summary>
        private static void Film(DashboardForm dash, string dossier)
        {
            Directory.CreateDirectory(dossier);
            Panel rail = dash.RailPourTest;
            dash.RailPleinApres(true, Attend);
            dash.Goto(0); Attend(400); dash.Goto(6);
            using (var planche = new Bitmap(7 * 240, rail.Height))
            using (var g = Graphics.FromImage(planche))
            {
                g.Clear(FpsUi.BgMain);
                for (int i = 0; i < 7; i++)
                {
                    using (var vue = new Bitmap(rail.Width, rail.Height))
                    { rail.DrawToBitmap(vue, new Rectangle(0, 0, rail.Width, rail.Height)); g.DrawImage(vue, i * 240, 0); }
                    Attend(20);
                }
                planche.Save(Path.Combine(dossier, "mouvement-menu.png"));
            }
            using (var planche = new Bitmap(9 * 60, 40))
            using (var g = Graphics.FromImage(planche))
            {
                g.Clear(FpsUi.Card);
                for (int i = 0; i < 9; i++) ToggleSwitch.Dessine(g, new Rectangle(7 + i * 60, 8, 46, 24), i / 8f, false, false);
                planche.Save(Path.Combine(dossier, "mouvement-interrupteur.png"));
            }
            Cout("menu déplié entier", rail);
            using (var t = new ToggleSwitch()) Cout("interrupteur", t);
            // Coût réel, messages de dessin compris : ce que paie le fil d'interface à chaque image du trajet.
            Application.DoEvents();
            var vrai = Stopwatch.StartNew();
            for (int i = 0; i < 60; i++) { dash.RepereA(i / 60f); Application.DoEvents(); }
            Console.WriteLine("  IMAGE;repère du menu en trajet;" + (vrai.Elapsed.TotalMilliseconds / 60).ToString("0.00", CultureInfo.InvariantCulture) + " ms");
            foreach (Control c in rail.Controls)
            {
                vrai.Restart();
                for (int i = 0; i < 20; i++) { c.Invalidate(true); Application.DoEvents(); }
                Console.WriteLine("  IMAGE;menu, " + c.GetType().Name + " " + c.Bounds + ";" + (vrai.Elapsed.TotalMilliseconds / 20).ToString("0.00", CultureInfo.InvariantCulture) + " ms");
            }
            vrai.Restart();
            for (int i = 0; i < 20; i++) { rail.Invalidate(new Rectangle(0, 200, rail.Width, 44), false); Application.DoEvents(); }
            Console.WriteLine("  IMAGE;menu, fond seul;" + (vrai.Elapsed.TotalMilliseconds / 20).ToString("0.00", CultureInfo.InvariantCulture) + " ms");
        }

        private static void Cout(string nom, Control c)
        {
            using (var vue = new Bitmap(c.Width, c.Height))
            {
                var zone = new Rectangle(0, 0, vue.Width, vue.Height);
                c.DrawToBitmap(vue, zone);
                var sw = Stopwatch.StartNew();
                for (int i = 0; i < 30; i++) c.DrawToBitmap(vue, zone);
                Console.WriteLine("  IMAGE;" + nom + ";" + (sw.Elapsed.TotalMilliseconds / 30).ToString("0.00", CultureInfo.InvariantCulture) + " ms");
            }
        }
    }
}
#endif
