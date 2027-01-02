using System;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BTOptimizer
{
    /// <summary>Mise à jour dans l'interface web : relie la page à MajEtatMachine.</summary>
    internal partial class DashboardForm
    {
        private void BrancheMajWeb()
        {
            MajEtatMachine.EnJeu = PartieEnCours;
            MajEtatMachine.Publie = photo => EvenementWeb("maj-etat", photo);
            MajEtatMachine.FinDePartie = version =>
            {
                try { Journal.Add("Mise à jour : la partie est finie, la version " + version + " est prête à installer."); } catch { }   // simple trace
                if (!NotifReglages.Active(NotifCategories.MiseAJour)) return;
                WinToast.Show("ONYX " + version + " est prête", "Ta partie est finie : ouvre ONYX et clique sur « Installer ». Rien ne s'installe sans toi.");
            };
        }

        private void MontreMajWeb()
        {
            if (!_webPret) _webRetour = "maj";
            if (!Visible) { try { RestoreFromTray(); } catch { } }   // déjà visible entre-temps : rien à faire
            RetireePageNative();
            EvenementWeb("vue", "maj");
            Task.Run(() => { try { VerifieMiseAJour(true, true); } catch (Exception ex) { JournalTechnique.Echec("Mise à jour", ex); } });
        }

        private void GesteMaj(string nom)
        {
            switch (nom)
            {
                case "annuler": EnFondMaj(MajEtatMachine.Annule); break;
                case "pause": MajEtatMachine.Pause(); break;
                case "revenir": EnFondMaj(MajEtatMachine.Revenir); break;
                case "notes-vues": MajEtatMachine.NotesVues(); break;
                case "verifier": EnFondMaj(() => VerifieMiseAJour(true, true)); break;
                case "telecharger": EnFondMaj(MajEtatMachine.Telecharge); break;
                case "installer": EnFondMaj(InstalleMaj); break;
                case "ignorer":
                    string v = _majWeb ?? UpdateFlag.EnAttente();
                    if (v != null) UpdateFlag.Ignore(v);
                    _majWeb = null;
                    MajAuto.Oublie(); MajEtatMachine.Oublie();
                    break;
            }
        }

        private static void EnFondMaj(Action geste) { Task.Run(() => { try { geste(); } catch (Exception ex) { JournalTechnique.Echec("Mise à jour", ex); } }); }

        private void InstalleMaj()
        {
            Updater.Release rel;
            string fichier = MajEtatMachine.PourInstaller(out rel);
            if (fichier == null) return;   // un jeu tourne : la photo envoyée le dit
            // L'installateur demande l'administrateur. ONYX l'est déjà, sauf lancé par « dotnet » : Windows pose alors la question.
            if (!SelfCheck.Administrateur()) MajEtatMachine.AttendAccord(true);
            // Retour en arrière : la version quittée ne doit pas être reproposée, ni réinstallée toute seule.
            Version quittee = MajEtatMachine.EnRetour ? Updater.CurrentVersion() : null;
            if (quittee != null) { UpdateFlag.Ignore(quittee.Major + "." + quittee.Minor.ToString("00")); MajAuto.Oublie(); }
            string refus = null;
            Invoke((Action)(() => refus = LanceInstallation(fichier, rel)));
            if (refus == null) return;
            if (quittee != null) UpdateFlag.OublieIgnoree();
            MajEtatMachine.InstallationRefusee(refus);
        }

        private void OptionMaj(string nom, bool oui)
        {
            switch (nom)
            {
                case "fond": Updater.EnFond = oui; if (oui) EnFondMaj(MajEtatMachine.AvanceFond); break;
                case "jeu": Updater.ReportEnJeu = oui; break;
                case "auto": EcritMajAuto(oui); break;
                case "beta": Updater.CanalBeta = oui; EnFondMaj(() => VerifieMiseAJour(true, true)); break;
            }
        }
    }
}
