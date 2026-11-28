using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BTOptimizer
{
    /// <summary>Partie machine de <see cref="NotifWindows"/> : lit l'état, avertit une fois par état.</summary>
    internal static class NotifWindowsMachine
    {
        private static string Fichier { get { return AppPaths.File("bt-notifwindows.txt"); } }

        /// <summary>État des notifications d'ONYX selon Windows ; null si illisible.</summary>
        public static string Etat()
        {
            try
            {
                var notifier = Windows.UI.Notifications.ToastNotificationManager.CreateToastNotifier(WinToast.Aumid);
                return NotifWindows.DepuisNom(notifier.Setting.ToString());
            }
            catch { return null; }
        }

        public static void OuvreReglages()
        {
            try { Process.Start(new ProcessStartInfo("ms-settings:notifications") { UseShellExecute = true }); } catch { }
        }

        /// <summary>À l'ouverture d'ONYX : avertit si Windows jette ses notifications, une fois par état.</summary>
        public static void Verifie(Control fenetre)
        {
            if (Environment.GetEnvironmentVariable("BT_UISHOT") != null || Environment.GetEnvironmentVariable("BT_UITEST") == "1") return;
            bool utile = false;
            foreach (string id in NotifCategories.Toutes) if (NotifReglages.Active(id)) { utile = true; break; }
            if (!utile) return;   // l'utilisateur a coupé toutes les notifications d'ONYX : rien à lui signaler
            Task.Run(() =>
            {
                string etat = Etat(), deja = "";
                try { if (File.Exists(Fichier)) deja = File.ReadAllText(Fichier).Trim(); } catch { }
                string garder = NotifWindows.ARetenir(etat, deja);
                if (garder != deja) { try { File.WriteAllText(Fichier, garder); } catch { } }
                if (!NotifWindows.DoitAvertir(etat, deja)) return;
                try { fenetre.BeginInvoke((Action)(() => Avertit(fenetre, etat))); } catch { }
            });
        }

        private static void Avertit(IWin32Window fenetre, string etat)
        {
            string m = NotifWindows.Message(etat);
            if (NotifWindows.Retablissable(etat))
            {
                if (MessageBox.Show(fenetre, m + "\n\nOuvrir les réglages de notifications de Windows ?", "ONYX — notifications coupées",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                    OuvreReglages();
            }
            else MessageBox.Show(fenetre, m, "ONYX — notifications coupées", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
