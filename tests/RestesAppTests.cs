using System;
using System.Collections.Generic;
using System.Linq;

namespace BTOptimizer.Tests
{
    /// <summary>Restes d'une application désinstallée : au moindre doute, rien n'est proposé.</summary>
    internal static class RestesAppTests
    {
        private static readonly RestesApp.Emplacements Pc = new RestesApp.Emplacements
        {
            Donnees = new[] { @"C:\Users\Joueur\AppData\Roaming", @"C:\Users\Joueur\AppData\Local", @"C:\ProgramData" },
            Cles = new[] { @"HKCU\Software", @"HKLM\SOFTWARE" },
            Proteges = new[] { @"C:\Windows", @"C:\Program Files", @"C:\Program Files (x86)", @"C:\Users\Joueur", @"C:\Users\Joueur\Documents",
                               @"C:\Users\Joueur\AppData\Roaming", @"C:\Users\Joueur\AppData\Local", @"C:\ProgramData" }
        };

        private static string Liste(string nom, string editeur, string dossier, params RestesApp.App[] autres)
        {
            return string.Join(";", RestesApp.Candidats(new RestesApp.App { Nom = nom, Editeur = editeur, Dossier = dossier }, autres, Pc));
        }

        private static void Egal(string quoi, object attendu, object obtenu)
        {
            System.Func<object, string> t = x => System.Convert.ToString(x, System.Globalization.CultureInfo.InvariantCulture);
            Banc.Egal(quoi, t(attendu), t(obtenu));
        }

        public static void Tout()
        {
            Banc.Titre("Restes d'une application désinstallée");
            Egal("version retirée du nom", "Foobar Player", RestesApp.NomCourt("Foobar Player 2.1.0 (x64)"));
            Egal("mention de langue et de version", "Foobar", RestesApp.NomCourt("Foobar version 3.2 (64-bit)"));
            Egal("numéro d'un épisode gardé : « Jeu 2 » n'est pas « Jeu »", "Half-Truc 2", RestesApp.NomCourt("Half-Truc 2"));
            Egal("chiffre qui fait partie du nom gardé", "Player42", RestesApp.NomCourt("Player42"));

            string r = Liste("Foobar Player 2.1", "Studio Machin", @"D:\Logiciels\Foobar Player");
            Banc.Verifie("dossier d'installation", true, r.StartsWith(@"D:\Logiciels\Foobar Player;"));
            Banc.Verifie("données de l'utilisateur", true, r.Contains(@";C:\Users\Joueur\AppData\Roaming\Foobar Player;"));
            Banc.Verifie("données rangées sous l'éditeur", true, r.Contains(@"C:\ProgramData\Studio Machin\Foobar Player"));
            Banc.Verifie("clé de registre", true, r.Contains(@"HKCU\Software\Studio Machin\Foobar Player"));
            Banc.Verifie("jamais le dossier entier de l'éditeur : il porte ses autres logiciels", false,
                r.Split(';').Any(x => x.EndsWith("Studio Machin")));

            Egal("éditeur de Windows ou de pilotes : rien", "", Liste("Microsoft Truc", "Microsoft Corporation", @"D:\Logiciels\Truc"));
            Egal("pilote NVIDIA : rien", "", Liste("NVIDIA Truc", "NVIDIA Corporation", ""));
            Egal("nom trop court : rien", "", Liste("Abc", "Moi", ""));
            Egal("nom trop général : rien", "", Liste("Launcher", "Moi", ""));
            Egal("nom qui sort du dossier : rien", "", Liste(@"..\..\Windows", "Moi", ""));
            Egal("autre version encore installée : rien", "",
                Liste("Foobar Player 2.1", "Moi", @"D:\Logiciels\Foobar Player", new RestesApp.App { Nom = "Foobar Player 3.0" }));

            Func<string, bool> refuse = d => !Liste("Foobar Player", "Moi", d).Split(';').Contains(d);
            foreach (string d in new[] { @"D:\", @"D:\Jeux", @"C:\Windows\System32\Foobar", @"C:\Program Files", @"C:\Users\Joueur", @"C:\Users\Joueur\Documents", @"C:\Users", @"\\serveur\partage\Foobar", @"D:\Logiciels\..\..\Windows\Foobar" })
                Banc.Verifie("dossier jamais proposé : " + d, true, refuse(d));
            Banc.Verifie("dossier qui contient une autre application : refusé", false,
                Liste("Foobar Player", "Moi", @"D:\Logiciels\Suite", new RestesApp.App { Nom = "Autre", Dossier = @"D:\Logiciels\Suite\Autre" }).Contains(@"D:\Logiciels\Suite;"));
            Banc.Verifie("dossier rangé dans une autre application : refusé", false,
                Liste("Foobar Player", "Moi", @"D:\Logiciels\Suite\Foo", new RestesApp.App { Nom = "Autre", Dossier = @"D:\Logiciels\Suite" }).Contains(@"D:\Logiciels\Suite\Foo"));

            var apps = RestesApp.LitListe(new[] { "Foobar|Moi|D:\\a\\b", "cassé", "", "Foobar|Moi|D:\\a\\b" });
            Egal("liste relue sans doublon ni ligne abîmée", 1, apps.Count);
            Egal("un séparateur dans le nom ne décale rien", "A B|C|", RestesApp.Ligne(new RestesApp.App { Nom = "A|B", Editeur = "C" }));

            string m = CatalogueTests.Source("RestesAppMachine.cs"), f = CatalogueTests.Source("RestesForm.cs");
            Banc.Verifie("dossiers : Corbeille, jamais effacés", false, m.Contains("Directory.Delete") || m.Contains("File.Delete"));
            Banc.Verifie("registre : sauvegarde avant de retirer", true, m.IndexOf("reg.exe") > 0 && m.IndexOf("reg.exe") < m.IndexOf("DeleteSubKeyTree"));
            Banc.Verifie("rien n'est coché d'avance, et une confirmation est demandée", true, f.Contains("MessageBoxButtons.OKCancel") && !f.Contains("Checked = true"));
        }
    }
}
