using System;
using System.Drawing;
using System.IO;
using System.Linq;

namespace BTOptimizer
{
    /// <summary>Page « En jeu » : relit et règle le viseur, le compteur et le filtre de couleur d'ONYX, les mêmes que dans leurs fenêtres.</summary>
    internal partial class DashboardForm
    {
        private static readonly object _verrouEnJeu = new object();

        private static BTOptimizer.EnJeu.Etat EtatEnJeu()
        {
            try { string f = AppPaths.File("bt-en-jeu.txt"); return BTOptimizer.EnJeu.Lit(File.Exists(f) ? File.ReadAllText(f) : null); }
            catch (IOException) { return new BTOptimizer.EnJeu.Etat(); }   // illisible : valeurs de départ, le viseur réel reste relu à part
        }

        private static void GardeEnJeu(BTOptimizer.EnJeu.Etat e) { EcritureSure.Texte(AppPaths.File("bt-en-jeu.txt"), BTOptimizer.EnJeu.Ecrit(e)); }

        private static string CodeDuViseur(CrosshairSettings s)
        {
            return CodeViseur.Ecrit(new CodeViseur.Viseur
            {
                Forme = s.Shape, Couleur = CodeViseur.Affichable(s.Color.ToArgb()), Taille = s.Size, Epaisseur = s.Thickness,
                Ecart = s.Gap, Point = s.Dot, Opacite = s.Opacity, Lisere = s.Outline,
            });
        }

        private object ContenuEnJeu()
        {
            lock (_verrouEnJeu)
            {
                BTOptimizer.EnJeu.Etat e = EtatEnJeu();
                int i, v; bool vif;
                ColorFilter.Load(out i, out v, out vif);
                BTOptimizer.EnJeu.Filtre[] filtres = ColorFilter.PresetNames.Select((nom, n) => new BTOptimizer.EnJeu.Filtre { Nom = nom, Courbe = ColorFilter.Courbe(n) }).ToArray();
                return InterfaceWeb.EnJeuPage(e, CodeDuViseur(CrosshairSettings.Load()), StatsOverlaySettings.Load().O, filtres, i > 0 ? i : e.Filtre, v, vif);
            }
        }

        /// <summary>Demande déjà validée par InterfaceWeb.Autorise. Rend l'état relu : la page affiche ce qui est vraiment en place.</summary>
        private object RegleEnJeu(string nom)
        {
            string[] r = BTOptimizer.EnJeu.Regle(nom);
            lock (_verrouEnJeu)
            {
                BTOptimizer.EnJeu.Etat e = EtatEnJeu();
                switch (r[0])
                {
                    case "viseur": e.Viseurs[e.Profil] = r[1]; PoseViseur(r[1]); break;
                    case "profil": PoseViseur(BTOptimizer.EnJeu.Passe(e, CodeDuViseur(CrosshairSettings.Load()), r[1])); break;
                    case "compteur":
                        var s = StatsOverlaySettings.Load();
                        s.O = BTOptimizer.EnJeu.Compteur(r[1], s.O);
                        s.Save();
                        BeginInvoke((Action)(() => { if (StatsOverlayManager.IsVisible) StatsOverlayManager.Show(s); }));
                        break;
                    case "filtre":
                        int i, v; bool vif;
                        BTOptimizer.EnJeu.LitFiltre(r[1], out i, out v, out vif);
                        e.Filtre = i;
                        // Filtre éteint : on retient le choix sans toucher à l'écran.
                        if (!CouleursActives()) ColorFilter.Save(0, v, vif);
                        else if (ColorFilter.Apply(i, v, vif)) ColorFilter.Save(i, v, vif);
                        break;
                }
                GardeEnJeu(e);
            }
            return ContenuEnJeu();
        }

        /// <summary>Même nettoyage que l'optimiseur. Le chiffre annoncé est l'écart mesuré avant et après, jamais une estimation.</summary>
        private void LibereMemoire()
        {
            if (!PrendLot("Nettoyage de la mémoire…")) return;
            System.Threading.Tasks.Task.Run(() =>
            {
                string bilan;
                try
                {
                    long mo = Sys.CleanMemory(Log);
                    bilan = mo > 0 ? Langue.T("Mémoire libérée : " + mo + " Mo.") : Langue.T("Rien à libérer : la mémoire était déjà au plus bas.");
                }
                catch (Exception ex) { JournalTechnique.Echec("Interface web : mémoire", ex); bilan = Langue.T("Nettoyage de la mémoire impossible. Le détail est dans le journal."); }
                try { BeginInvoke((Action)(() => { RendLot(); EvenementWeb("notice", bilan); })); }
                catch (InvalidOperationException) { }   // fenêtre fermée entre-temps
            });
        }

        private void PoseViseur(string code)
        {
            CodeViseur.Viseur v = CodeViseur.Lit(code);
            CrosshairSettings s = CrosshairSettings.Load();
            s.Shape = v.Forme; s.Color = Color.FromArgb(unchecked((int)0xFF000000) | v.Couleur); s.Size = v.Taille; s.Thickness = v.Epaisseur;
            s.Gap = v.Ecart; s.Dot = v.Point; s.Opacity = v.Opacite; s.Outline = v.Lisere;
            s.Save();
            Crosshair.ReloadAutoSettings();
            BeginInvoke((Action)(() => Crosshair.Update(s)));   // sans attendre : le fil graphique n'a pas à rendre la main pour répondre
        }
    }
}
