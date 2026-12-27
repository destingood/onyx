using System;
using System.Collections.Generic;

namespace BTOptimizer.Tests
{
    internal static class DemarrageWindowsTests
    {
        private static void Egal(string nom, object attendu, object obtenu) { Banc.Verifie(nom + "   (attendu " + attendu + ", obtenu " + obtenu + ")", true, Equals(Convert.ToString(attendu), Convert.ToString(obtenu))); }

        private static string Demarrage(string jour, int total, int bureau, int apres)
        {
            return "<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'><System><EventID>100</EventID><TimeCreated SystemTime='" + jour
                + "T08:15:25.2482426Z'/></System><EventData><Data Name='BootTsVersion'>2</Data><Data Name='BootTime'>" + total + "</Data><Data Name='MainPathBootTime'>"
                + bureau + "</Data><Data Name='BootPostBootTime'>" + apres + "</Data></EventData></Event>\r\n";
        }

        private static string Lent(string nom, string chemin, int retard)
        {
            return "<Event xmlns='x'><System><EventID>101</EventID><TimeCreated SystemTime='2026-12-20T08:00:00Z'/></System><EventData><Data Name='Name'>" + nom
                + "</Data><Data Name='FriendlyName'>A &amp; B</Data><Data Name='TotalTime'>9000</Data><Data Name='DegradationTime'>" + retard + "</Data><Data Name='Path'>" + chemin + "</Data></EventData></Event>";
        }

        public static void Tout()
        {
            Banc.Titre("Démarrage de Windows");
            // Événement réel publié sur learn.microsoft.com (question 2803730).
            List<DemarrageWindows.Mesure> l = DemarrageWindows.Mesures(Demarrage("2018-02-20", 81158, 64858, 16300));
            Egal("événement réel lu", "1 81158 64858 16300", l.Count + " " + l[0].TotalMs + " " + l[0].BureauMs + " " + l[0].ApresMs);
            Egal("résumé d'un seul démarrage : pas d'habitude inventée",
                "Dernier démarrage mesuré par Windows : 81 s, dont 16 s après l'arrivée du bureau, le temps que les programmes se lancent.", DemarrageWindows.Resume(l));
            string cinq = Demarrage("2026-12-21", 30000, 20000, 10000) + Demarrage("2026-12-25", 60000, 30000, 30000) + Demarrage("2026-12-22", 34000, 20000, 14000)
                + Demarrage("2026-12-23", 32000, 20000, 12000);
            Egal("le plus récent d'abord, comparé à la médiane des autres", true, DemarrageWindows.Resume(DemarrageWindows.Mesures(cinq)).EndsWith("D'habitude : 32 s.")
                && DemarrageWindows.Resume(DemarrageWindows.Mesures(cinq)).Contains(": 60 s,"));
            Egal("journal vide : rien à dire", null, DemarrageWindows.Resume(DemarrageWindows.Mesures("")));
            Egal("journal abîmé : aucune mesure", 0, DemarrageWindows.Mesures("<Event><EventID>100</EventID><Data Name='BootTime'>abc</Data></Event><Event>").Count);

            List<DemarrageWindows.Lent> lents = DemarrageWindows.Lents(Lent("Discord.exe", @"C:\Users\x\Discord.exe", 1500) + Lent("discord.exe", @"C:\Users\x\Discord.exe", 2300)
                + Lent("Truc.exe", @"C:\Truc.exe", 0));
            Egal("un programme une seule fois, avec son pire retard ; sans retard, écarté", "1 Discord.exe A & B 2300", lents.Count + " " + lents[0].Fichier + " " + lents[0].Nom + " " + lents[0].RetardMs);
            Egal("conseil : le retard mesuré passe d'abord", true, DemarrageWindows.Conseil("Discord", "\"C:\\Users\\x\\Discord.exe\" --processStart", lents).StartsWith("A retardé un démarrage de 2"));
            Egal("conseil : pas de retard pour un nom qui ne fait que se ressembler", false, DemarrageWindows.Conseil("X", @"C:\NonDiscord.exe", lents).Contains("retardé"));
            Egal("conseil : lanceur", "Peut attendre : ouvre-le quand tu joues.", DemarrageWindows.Conseil("Steam", "steam.exe -silent", null));
            Egal("conseil : sécurité", "À garder : sécurité ou son.", DemarrageWindows.Conseil("SecurityHealth", @"%windir%\system32\SecurityHealthSystray.exe", null));
            Egal("conseil : souris", "À garder si tes macros ou profils passent par lui.", DemarrageWindows.Conseil("LGHUB", @"C:\Program Files\LGHUB\lghub.exe", null));
            Egal("programme inconnu : ONYX se tait", "", DemarrageWindows.Conseil("Zorglub", @"C:\z.exe", lents));
            Egal("Razer Cortex ne gère pas la souris : pas de conseil sur les macros", "", DemarrageWindows.Conseil("RazerCortex", @"C:\Program Files (x86)\Razer\Razer Cortex\RazerCortex.exe", null));
            Banc.Verifie("le Copilote coupe la même liste", true, CatalogueTests.Source("ChatActions.cs").Contains("DemarrageWindows.PeutEtreCoupe("));
        }
    }
}
