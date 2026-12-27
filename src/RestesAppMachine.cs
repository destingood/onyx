using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace BTOptimizer
{
    internal static partial class RestesApp
    {
        private const int ListeMax = 20;

        private static string Fichier { get { return AppPaths.File("bt-desinstalles.txt"); } }

        /// <summary>Retient l'application dont le désinstalleur vient d'être lancé : une fois partie, Windows n'en dit plus rien.</summary>
        public static void Note(App a, Action<string, int> log)
        {
            try
            {
                var l = Notees();
                l.RemoveAll(x => string.Equals(x.Nom, a.Nom, StringComparison.OrdinalIgnoreCase));
                l.Insert(0, a);
                EcritureSure.Lignes(Fichier, l.Take(ListeMax).Select(Ligne));
            }
            catch (Exception ex) { if (log != null) log("Restes : application non retenue (" + ex.Message + ").", 2); }
        }

        private static List<App> Notees() { return File.Exists(Fichier) ? LitListe(File.ReadAllLines(Fichier)) : new List<App>(); }

        /// <summary>Applications retenues qui ne sont plus déclarées dans Windows.</summary>
        public static List<App> Parties()
        {
            List<App> la = Installees();
            return Notees().Where(n => !la.Any(a => string.Equals(a.Nom, n.Nom, StringComparison.OrdinalIgnoreCase))).ToList();
        }

        private static List<App> Installees()
        {
            return Storage.AppsDeclarees().Select(a => new App { Nom = a.Name, Editeur = a.Publisher, Dossier = a.InstallDir }).ToList();
        }

        private static Emplacements CePc()
        {
            Func<Environment.SpecialFolder, string> d = f => Environment.GetFolderPath(f);
            string local = d(Environment.SpecialFolder.LocalApplicationData), profil = d(Environment.SpecialFolder.UserProfile);
            string[] donnees = { d(Environment.SpecialFolder.ApplicationData), local, d(Environment.SpecialFolder.CommonApplicationData) };
            return new Emplacements
            {
                Donnees = donnees,
                Cles = new[] { @"HKCU\Software", @"HKLM\SOFTWARE", @"HKLM\SOFTWARE\WOW6432Node" },
                // Windows en premier : RestesApp refuse aussi tout ce qui se trouve dessous.
                Proteges = new[] { d(Environment.SpecialFolder.Windows), d(Environment.SpecialFolder.ProgramFiles), d(Environment.SpecialFolder.ProgramFilesX86),
                    d(Environment.SpecialFolder.CommonProgramFiles), d(Environment.SpecialFolder.CommonProgramFilesX86), profil, Path.Combine(profil, "Downloads"),
                    d(Environment.SpecialFolder.MyDocuments), d(Environment.SpecialFolder.DesktopDirectory), d(Environment.SpecialFolder.MyPictures),
                    d(Environment.SpecialFolder.MyVideos), d(Environment.SpecialFolder.MyMusic), Path.Combine(local, "Programs"), AppContext.BaseDirectory }
                    .Concat(donnees).Where(x => !string.IsNullOrEmpty(x)).ToArray()
            };
        }

        /// <summary>Restes présents sur ce PC. Lecture seule, bloquant.</summary>
        public static List<string> Cherche(App a)
        {
            return Candidats(a, Installees(), CePc()).Where(Existe).ToList();
        }

        private static bool Existe(string chemin)
        {
            if (EstCle(chemin)) { using (RegistryKey k = Ouvre(chemin)) return k != null; }
            var d = new DirectoryInfo(chemin);
            // Un lien vers un autre dossier : ce qu'il montre n'appartient pas forcément à l'application.
            return d.Exists && (d.Attributes & FileAttributes.ReparsePoint) == 0;
        }

        private static RegistryKey Ouvre(string cle)
        {
            RegistryKey ruche = cle.StartsWith(@"HKCU\", StringComparison.Ordinal) ? Registry.CurrentUser : Registry.LocalMachine;
            return ruche.OpenSubKey(cle.Substring(5));
        }

        /// <summary>
        /// Retire les restes choisis : clés sauvegardées en .reg puis retirées, dossiers à la Corbeille. Rend une ligne par échec.
        /// « sauvegarde » reçoit le dossier des .reg, null si aucune clé n'a été retirée.
        /// </summary>
        public static List<string> Retire(App a, IEnumerable<string> choisis, IntPtr fenetre, Action<string, int> log, out string sauvegarde)
        {
            sauvegarde = null;
            var echecs = new List<string>();
            // Relu juste avant : une réinstallation a pu avoir lieu depuis l'affichage de la liste.
            List<string> permis = Cherche(a);
            int n = 0;
            foreach (string c in choisis)
            {
                try
                {
                    if (!permis.Contains(c, StringComparer.OrdinalIgnoreCase)) { echecs.Add(c + " : n'est plus un reste de cette application."); continue; }
                    if (EstCle(c))
                    {
                        if (sauvegarde == null)
                        {
                            sauvegarde = AppPaths.File("bt-restes-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                            Directory.CreateDirectory(sauvegarde);
                        }
                        string reg = Path.Combine(sauvegarde, "cle-" + (++n) + ".reg");
                        Sys.RunThrow("reg.exe", "export \"" + c + "\" \"" + reg + "\" /y", "Sauvegarde de " + c);
                        if (!File.Exists(reg) || new FileInfo(reg).Length == 0) { echecs.Add(c + " : sauvegarde impossible, clé laissée en place."); continue; }
                        RegistryKey ruche = c.StartsWith(@"HKCU\", StringComparison.Ordinal) ? Registry.CurrentUser : Registry.LocalMachine;
                        ruche.DeleteSubKeyTree(c.Substring(5), false);
                    }
                    else Storage.RecycleDossier(c, fenetre);
                    if (Existe(c)) echecs.Add(c + " : toujours là (fichier ouvert ?).");
                    else if (log != null) log("Reste retiré : " + c, 1);
                }
                catch (Exception ex) { echecs.Add(c + " : " + ex.Message); }
            }
            return echecs;
        }
    }
}
