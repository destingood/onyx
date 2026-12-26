using System;
using System.Collections.Generic;
using System.Text;
using BTOptimizer;

namespace BTOptimizer.Tests
{
    /// <summary>Une valeur de registre qu'aucun composant de Windows ne lit ne fait rien : ONYX doit le voir seul.</summary>
    internal static class ValeursLuesTests
    {
        public static void Tout()
        {
            Banc.Titre("Valeurs que ce Windows lit vraiment");
            byte[] noyau = ValeursLues.Prepare(Melange("ThreadDpcEnable", "DisablePageCombining"));
            Banc.Verifie("valeur présente", true, ValeursLues.Contient(noyau, "DisablePageCombining"));
            Banc.Verifie("casse ignorée, comme dans le registre", true, ValeursLues.Contient(noyau, "disablepagecombining"));
            Banc.Verifie("valeur absente", false, ValeursLues.Contient(noyau, "DistributeTimers"));
            Banc.Verifie("nom proche n'est pas le bon nom", false, ValeursLues.Contient(noyau, "DisablePagingCombining"));
            Banc.Verifie("morceau d'un nom plus long : dans le doute, compté", true, ValeursLues.Contient(noyau, "DisablePage"));

            Banc.Verifie("lue : dans la portée", true, Raison("distribuer_minuteurs", LectureFichier.AvecLaValeur) == null);
            string r = Raison("distribuer_minuteurs", LectureFichier.SansLaValeur);
            Banc.Verifie("pas lue : écartée, et la valeur est nommée", true, r != null && r.Contains("DistributeTimers"));
            Banc.Verifie("fichier illisible : dans le doute, laissée", true, Raison("distribuer_minuteurs", LectureFichier.Illisible) == null);
            Banc.Verifie("fichier introuvable : dans le doute, laissée", true, Raison("distribuer_minuteurs", LectureFichier.Absent) == null);
            Banc.Verifie("réglage non suivi : laissé", true, Raison("mouse_accel", LectureFichier.SansLaValeur) == null);
            Banc.Verifie("lue par un seul des fichiers possibles : laissée", true, ValeursLues.Raison("mouse_hover_taskbar",
                (f, v) => f.EndsWith("Taskbar.dll", StringComparison.OrdinalIgnoreCase) ? LectureFichier.AvecLaValeur : LectureFichier.SansLaValeur) == null);
            Banc.Verifie("un fichier possible est illisible : laissée", true, ValeursLues.Raison("mouse_hover_taskbar",
                (f, v) => f.EndsWith("Taskbar.dll", StringComparison.OrdinalIgnoreCase) ? LectureFichier.Illisible : LectureFichier.SansLaValeur) == null);

            var t = new Tweak { Id = "distribuer_minuteurs", Esport = true };
            PorteeWindows.Marque(new List<Tweak> { t }, new CibleWindows { Build = 26300, Edition = "Professional" }, id => "valeur ignorée");
            Banc.Verifie("sortie des préréglages", false, t.Esport);
            Banc.Egal("raison reprise", "valeur ignorée", t.HorsPortee);

            string src = CatalogueTests.Source();
            if (src == null) return;
            foreach (KeyValuePair<string, string> p in ValeursLues.Suivies)
                Banc.Verifie(p.Key + " : écrit bien « " + p.Value + " »", true, CatalogueTests.BlocDe(src, p.Key).Contains("\"" + p.Value + "\""));
            Banc.Verifie("le catalogue interroge les fichiers de ce Windows", true, src.Contains("PorteeWindows.Marque(list, Sys.Cible, ValeursLuesMachine.Raison)"));

            string pages = CatalogueTests.BlocDe(src, "disable_paging_combining");
            Banc.Verifie("combinaison de pages : plus écrite sous le mauvais nom", false, pages.Contains("Sys.SetMachine(MemMgmt, \"DisablePagingCombining\""));
            Banc.Verifie("combinaison de pages : l'ancien nom est nettoyé", true, pages.Contains("Sys.DelMachine(MemMgmt, \"DisablePagingCombining\")"));

            string wsd = CatalogueTests.BlocDe(src, "tcp_wsd_off");
            Banc.Verifie("heuristiques TCP : hors des préréglages", false, wsd.Contains("Esport = true") || wsd.Contains("Recommended = true"));
            Banc.Verifie("heuristiques TCP : hors sélection automatique", true, AvisReglages.EstHorsAuto("tcp_wsd_off"));
            Banc.Verifie("enquête de latence : ne conseille plus un réglage sans effet", true, !(CatalogueTests.Source("LeviersLatence.cs") ?? "").Contains("distribuer_minuteurs"));
        }

        private static string Raison(string id, LectureFichier etat) { return ValeursLues.Raison(id, (f, v) => etat); }

        private static byte[] Melange(params string[] noms)
        {
            var l = new List<byte> { 0x4D, 0x5A, 0x90, 0xFF, 0x00 };   // décalage impair, comme dans un vrai fichier
            foreach (string n in noms) { l.AddRange(Encoding.Unicode.GetBytes(n)); l.Add(0); l.Add(0); }
            return l.ToArray();
        }
    }
}
