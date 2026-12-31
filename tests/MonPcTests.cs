using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace BTOptimizer.Tests
{
    /// <summary>Ce que la page « Matériel en direct » reçoit : la scène, les fiches et les conseils d'achat.</summary>
    internal static class MonPcTests
    {
        private static MaquettePc.Materiel Pc(bool portable, params string[] barrettes)
        {
            var m = new MaquettePc.Materiel { Portable = portable, Processeur = "AMD Ryzen 9 9950X3D", CarteMere = "Carte B", CarteGraphique = "Carte C", Dediee = true };
            m.Barrettes.AddRange(barrettes);
            m.Disques.Add(new MaquettePc.Disque { Nom = "N0", Genre = MaquettePc.Genre.Nvme, TailleGo = 2000, Sante = 0, TempC = 45 });
            return m;
        }

        /// <summary>Écrit interface/src/data/pcDemo.json : la démonstration sort du même code que l'application.</summary>
        public static int EcritDemo(string fichier)
        {
            MaquettePc.Materiel m = Pc(false, "16 Go DDR5-6000", "16 Go DDR5-6000");
            m.Processeur = "AMD Ryzen 7 9800X3D"; m.CarteMere = "Carte mère B850"; m.CarteGraphique = "NVIDIA GeForce RTX 5070 Ti";
            m.Disques[0].Nom = "SSD NVMe 2 To";
            m.Disques.Add(new MaquettePc.Disque { Nom = "SSD SATA 1 To", Genre = MaquettePc.Genre.Ssd, TailleGo = 1000, Sante = 0, TempC = 34 });
            var sys = new MonPc.Systeme { Coeurs = 8, Threads = 16, Support = "AM5", Windows = "Windows 11 25H2", CarteReseau = "Ethernet 2,5 Gbit/s", LienMbps = 2500, Bios = "1.20" };
            var r = new MaquettePc.Releve { CpuCharge = 17, CpuTemp = 62, CpuMhz = 4700, GpuCharge = 34, GpuTemp = 48, GpuWatts = 96, VentiloTr = 900, VentiloPct = 30, VramUtiliseeMo = 4300, VramTotaleMo = 16384, RamUtiliseeMo = 14200, RamTotaleMo = 32600, RamPct = 44 };
            var d = new MonPc.Direct { Disque = 4, RecuMbits = 12.4, EnvoyeMbits = 1.1, AllumeDepuis = new TimeSpan(3, 12, 0) };
            var goulot = new MonPc.Goulot { Cpu = 58, Gpu = 97, Quand = new DateTime(2026, 12, 28) };
            File.WriteAllText(fichier, JsonSerializer.Serialize(new { scene = MonPc.Scene(m, sys, goulot), releve = MonPc.Fiches(m, sys, r, d) }, new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
            return 0;
        }

        private static JsonElement Json(object o) { return JsonDocument.Parse(InterfaceWeb.Reponse(1, o)).RootElement.GetProperty("data"); }

        private static JsonElement Fiche(JsonElement f, string id)
        {
            return f.GetProperty("fiches").EnumerateArray().First(x => x.GetProperty("id").GetString() == id);
        }

        private static string Ligne(JsonElement fiche, string nom)
        {
            foreach (JsonElement l in fiche.GetProperty("lignes").EnumerateArray()) if (l[0].GetString() == nom) return l[1].GetString();
            return null;
        }

        public static void Tout()
        {
            Banc.Titre("Mon PC : support du processeur");
            Banc.Egal("AMD", "AM5", MonPc.Support("AM5"));
            Banc.Egal("Intel, écrit par le BIOS", "LGA1700", MonPc.Support("LGA1700"));
            Banc.Egal("Intel, avec préfixe", "LGA1200", MonPc.Support("Socket LGA1200"));
            Banc.Verifie("case vide du fabricant : rien d'affiché", true, new[] { null, "", "CPU 1", "SOCKET 0", "U3E1", "To Be Filled By O.E.M." }.All(s => MonPc.Support(s) == null));

            Banc.Titre("Mon PC : dessin");
            var traverse = new List<string>();
            foreach (int n in new[] { 1, 2, 4, 8 })
                foreach (string froid in MonPc.Refroidissements)
                {
                    MaquettePc.Materiel m = Pc(false, Enumerable.Repeat("16 Go", n).ToArray());
                    foreach (MaquettePc.Genre g in new[] { MaquettePc.Genre.Nvme, MaquettePc.Genre.Ssd, MaquettePc.Genre.DisqueDur })
                        for (int i = 0; i < 3; i++) m.Disques.Add(new MaquettePc.Disque { Nom = "D", Genre = g });
                    MaquettePc.Scene s = MaquettePc.Construit(m);
                    List<MaquettePc.Boite> tout = s.Pose.Concat(MonPc.Refroidisseur(s, froid)).Concat(MonPc.Decor(s)).ToList();
                    for (int i = 0; i < tout.Count; i++)
                        for (int j = i + 1; j < tout.Count; j++)
                            if (MaquettePc.SeTraversent(tout[i], tout[j])) traverse.Add(froid + " " + n + " : " + tout[i].Piece + "/" + tout[j].Piece);
                }
            Banc.Egal("refroidisseur et boîtier ne traversent rien", "", string.Join(", ", traverse.Distinct()));
            Banc.Egal("portable : pas de refroidisseur à choisir", "0", MonPc.Refroidisseur(MaquettePc.Construit(Pc(true, "16 Go")), "ventirad").Count.ToString());

            var sys = new MonPc.Systeme { Coeurs = 16, Threads = 32, Support = "AM5", Windows = "Windows 11 25H2", CarteReseau = "Realtek", LienMbps = 2500 };
            JsonElement scene = Json(MonPc.Scene(Pc(false, "16 Go", "16 Go"), sys, null));
            Banc.Egal("sept onglets, dans l'ordre", "processeur,graphique,memoire,stockage,cartemere,reseau,systeme",
                string.Join(",", scene.GetProperty("onglets").EnumerateArray().Select(o => o.GetProperty("id").GetString())));
            var onglets = new HashSet<string>(scene.GetProperty("onglets").EnumerateArray().Select(o => o.GetProperty("id").GetString()));
            Banc.Verifie("chaque pièce dessinée mène à un onglet", true, scene.GetProperty("pieces").EnumerateArray().All(p => onglets.Contains(p.GetProperty("onglet").GetString())));
            int nb = scene.GetProperty("pieces").GetArrayLength();
            Banc.Verifie("chaque volume désigne une pièce connue", true, scene.GetProperty("boites").EnumerateArray().All(b => b[0].GetInt32() >= 0 && b[0].GetInt32() < nb && b.GetArrayLength() == 11));
            Banc.Verifie("les deux refroidissements sont fournis", true, MonPc.Refroidissements.All(r => scene.GetProperty("refroidissements").GetProperty(r).GetArrayLength() > 0));

            Banc.Titre("Mon PC : fiches en direct");
            var r1 = new MaquettePc.Releve { CpuCharge = 17, CpuTemp = 71, CpuMhz = 4300, GpuCharge = 3, GpuTemp = 33, RamUtiliseeMo = 18637, RamTotaleMo = 65536, RamPct = 28, VentiloTr = 0 };
            var d = new MonPc.Direct { Disque = 4, RecuMbits = 12.4, EnvoyeMbits = 1.2, AllumeDepuis = TimeSpan.FromMinutes(192) };
            JsonElement f = Json(MonPc.Fiches(Pc(false, "16 Go", "16 Go"), sys, r1, d));
            JsonElement cpu = Fiche(f, "processeur");
            Banc.Egal("processeur : charge en grand", "17 %", cpu.GetProperty("grand").GetString() + " " + cpu.GetProperty("unite").GetString());
            Banc.Egal("processeur : température à côté", "71 °C", cpu.GetProperty("second").GetString());
            Banc.Egal("processeur : cœurs", "16 cœurs, 32 threads", Ligne(cpu, "Cœurs"));
            Banc.Egal("processeur : fréquence", "4,30 GHz", Ligne(cpu, "Fréquence"));
            Banc.Egal("processeur : support", "AM5", Ligne(cpu, "Support"));
            Banc.Egal("mémoire : étiquette sur la pièce", "18,2 Go", f.GetProperty("etiquettes").EnumerateArray().First(e => e.GetProperty("onglet").GetString() == "memoire").GetProperty("valeur").GetString());
            Banc.Egal("stockage : une ligne par disque", "2000 Go, sain, 45 °C", Ligne(Fiche(f, "stockage"), "N0"));
            Banc.Egal("réseau : débit reçu", "12,4", Fiche(f, "reseau").GetProperty("grand").GetString());
            Banc.Egal("réseau : vitesse négociée", "2,5 Gbit/s", Ligne(Fiche(f, "reseau"), "Vitesse du lien"));
            Banc.Egal("système : allumé depuis", "3 h 12", Ligne(Fiche(f, "systeme"), "Allumé depuis"));
            Banc.Verifie("système : ONYX dit que Windows ne voit pas l'alimentation", true, (Ligne(Fiche(f, "systeme"), "Alimentation") ?? "").Contains("Windows ne la voit pas"));

            JsonElement vide = Json(MonPc.Fiches(new MaquettePc.Materiel(), new MonPc.Systeme(), new MaquettePc.Releve(), new MonPc.Direct()));
            JsonElement cv = Fiche(vide, "processeur");
            Banc.Verifie("rien de lu : aucun chiffre inventé", true, vide.GetProperty("fiches").EnumerateArray().Where(x => x.GetProperty("id").GetString() != "systeme").All(x => x.GetProperty("grand").ValueKind == JsonValueKind.Null));
            Banc.Verifie("rien de lu : pas de cœurs ni de support", true, Ligne(cv, "Cœurs") == null && Ligne(cv, "Support") == null);
            Banc.Egal("rien de lu : aucune étiquette", "0", vide.GetProperty("etiquettes").GetArrayLength().ToString());
            Banc.Egal("sept fiches même vides", "7", vide.GetProperty("fiches").GetArrayLength().ToString());
            Banc.Verifie("état inconnu : pas de couleur", true, vide.GetProperty("etats").EnumerateObject().All(e => e.Value.ValueKind == JsonValueKind.Null));

            Banc.Titre("Mon PC : conseil d'upgrade");
            var mesure = new DateTime(2026, 12, 20);
            Func<MaquettePc.Materiel, long, MonPc.Goulot, string> avis = (m, mo, g) => string.Join(",", MonPc.Conseils(m, mo, g).Select(c => c.Id));
            Banc.Egal("aucune mesure en jeu : il faut d'abord mesurer", "mesurer", avis(Pc(false, "16 Go", "16 Go"), 32000, null));
            Banc.Egal("le processeur limite", "processeur", avis(Pc(false, "16 Go", "16 Go"), 32000, new MonPc.Goulot { Cpu = 92, Gpu = 55, Quand = mesure }));
            Banc.Egal("la carte graphique limite", "graphique", avis(Pc(false, "16 Go", "16 Go"), 32000, new MonPc.Goulot { Cpu = 40, Gpu = 98, Quand = mesure }));
            Banc.Egal("rien ne sature : aucun achat conseillé", "rien", avis(Pc(false, "16 Go", "16 Go"), 32000, new MonPc.Goulot { Cpu = 40, Gpu = 60, Quand = mesure }));
            Banc.Egal("8 Go sur une barrette : la mémoire d'abord", "memoire,mesurer", avis(Pc(false, "8 Go"), 7900, null));
            Banc.Egal("16 Go sur une barrette : second canal", "canal,mesurer", avis(Pc(false, "16 Go"), 16000, null));
            MaquettePc.Materiel panne = Pc(false, "16 Go", "16 Go"); panne.Disques[0].Sante = 2;
            Banc.Egal("disque défaillant : passe avant tout", "disque,mesurer", avis(panne, 32000, null));
            MaquettePc.Materiel lent = Pc(false, "16 Go", "16 Go"); lent.Disques[0].Genre = MaquettePc.Genre.DisqueDur;
            Banc.Egal("aucun SSD : conseillé pour les chargements", "ssd,mesurer", avis(lent, 32000, null));
            Banc.Verifie("jamais de FPS promis", false, MonPc.Conseils(lent, 7900, new MonPc.Goulot { Cpu = 92, Gpu = 55, Quand = mesure }).Any(c => (c.Titre + c.Detail).Contains("+")));
        }
    }
}
