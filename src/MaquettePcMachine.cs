using System;
using System.Collections.Generic;
using System.Management;

namespace BTOptimizer
{
    /// <summary>Lit le matériel pour la maquette du PC. Lent (WMI) : toujours en arrière-plan. Rien n'est écrit.</summary>
    internal static class MaquettePcMachine
    {
        private const string Stockage = @"root\Microsoft\Windows\Storage";

        public static MaquettePc.Materiel Lit()
        {
            var m = new MaquettePc.Materiel();
            try { m.Portable = Hardware.Portable.Value; } catch { }   // châssis illisible : dessiné comme un PC fixe
            Chaque("root\\cimv2", "SELECT Manufacturer,Model FROM Win32_ComputerSystem", o => m.Modele = m.Modele ?? MaquettePc.Propre(S(o, "Manufacturer"), S(o, "Model")));
            Chaque("root\\cimv2", "SELECT Name FROM Win32_Processor", o => m.Processeur = m.Processeur ?? MaquettePc.Propre("", S(o, "Name")));
            Chaque("root\\cimv2", "SELECT Manufacturer,Product FROM Win32_BaseBoard", o => m.CarteMere = m.CarteMere ?? MaquettePc.Propre(S(o, "Manufacturer"), S(o, "Product")));
            Chaque("root\\cimv2", "SELECT Capacity,Speed,ConfiguredClockSpeed FROM Win32_PhysicalMemory", o =>
            {
                long vitesse = L(o, "ConfiguredClockSpeed"); if (vitesse == 0) vitesse = L(o, "Speed");
                long go = L(o, "Capacity") / (1024L * 1024 * 1024);
                m.Barrettes.Add(vitesse > 0 ? go + " Go à " + vitesse + " MT/s" : go + " Go");
            });
            var cartes = new List<string>();
            Chaque("root\\cimv2", "SELECT Name FROM Win32_VideoController", o =>
            {
                string nom = S(o, "Name"), bas = nom.ToLowerInvariant();
                if (nom.Length > 0 && !bas.Contains("microsoft") && !bas.Contains("basic") && !bas.Contains("parsec") && !bas.Contains("virtual")) cartes.Add(nom);
            });
            m.CarteGraphique = cartes.Find(c => !ModeXbox.EstIntegree(c));
            m.Dediee = m.CarteGraphique != null;
            if (!m.Dediee && cartes.Count > 0) m.CarteGraphique = cartes[0];
            LitDisques(m.Disques);
            return m;
        }

        /// <summary>Disques internes, avec leur état. Température et usure demandent l'administrateur : absentes sinon.</summary>
        public static void LitDisques(List<MaquettePc.Disque> disques)
        {
            var parNumero = new Dictionary<string, MaquettePc.Disque>();
            Chaque(Stockage, "SELECT DeviceId,FriendlyName,MediaType,BusType,Size,HealthStatus FROM MSFT_PhysicalDisk", o =>
            {
                long bus = L(o, "BusType"), type = L(o, "MediaType");
                if (bus == 7 || bus == 12 || bus == 13 || bus == 14 || bus == 15 || bus == 16) return;   // USB, cartes mémoire, disques virtuels
                var d = new MaquettePc.Disque { Nom = S(o, "FriendlyName").Trim(), TailleGo = L(o, "Size") / 1000000000 };
                d.Genre = bus == 17 ? MaquettePc.Genre.Nvme : type == 3 ? MaquettePc.Genre.DisqueDur : MaquettePc.Genre.Ssd;
                d.TypeInconnu = bus != 17 && type != 3 && type != 4;
                try { object s = o["HealthStatus"]; int v = s == null ? -1 : Convert.ToInt32(s); d.Sante = v >= 0 && v <= 2 ? v : -1; } catch { }
                disques.Add(d); parNumero[S(o, "DeviceId")] = d;
            });
            Chaque(Stockage, "SELECT DeviceId,Temperature,Wear FROM MSFT_StorageReliabilityCounter", o =>
            {
                MaquettePc.Disque d; if (!parNumero.TryGetValue(S(o, "DeviceId"), out d)) return;
                long t = L(o, "Temperature"); if (t > 0 && t < 120) d.TempC = (int)t;
                try { if (o["Wear"] != null) { int u = Convert.ToInt32(o["Wear"]); if (u >= 0 && u <= 100) d.Usure = u; } } catch { }
            });
        }

        public static MaquettePc.Releve Traduit(HwSample s)
        {
            GpuInfo g = s.Gpu ?? new GpuInfo();
            return new MaquettePc.Releve
            {
                CpuCharge = s.CpuLoad, CpuTemp = s.CpuTempC, CpuMhz = s.CpuMhz,
                GpuCharge = g.Ok ? g.Util : -1, GpuTemp = g.Ok && g.TempC > 0 ? g.TempC : double.NaN, GpuWatts = g.Ok ? g.PowerW : 0,
                VentiloTr = g.FanRpm, VentiloPct = g.FanPct, VramUtiliseeMo = g.VramUsedMB, VramTotaleMo = g.VramTotalMB,
                RamPct = s.RamTotalMB > 0 ? s.RamLoad : double.NaN, RamUtiliseeMo = s.RamUsedMB, RamTotaleMo = s.RamTotalMB
            };
        }

        // Une requête refusée ou absente laisse sa pièce « non lue » : la fenêtre l'affiche telle quelle.
        internal static void Chaque(string espace, string requete, Action<ManagementBaseObject> lit)
        {
            try
            {
                using (var r = new ManagementObjectSearcher(espace, requete))
                    foreach (ManagementBaseObject o in r.Get()) using (o) lit(o);
            }
            catch { }
        }

        internal static string S(ManagementBaseObject o, string nom) { try { return Convert.ToString(o[nom]) ?? ""; } catch { return ""; } }
        internal static long L(ManagementBaseObject o, string nom) { try { return o[nom] == null ? 0 : Convert.ToInt64(o[nom]); } catch { return 0; } }
    }
}
