using System;
using System.Collections.Generic;
using System.Management;
using System.Net.NetworkInformation;

namespace BTOptimizer
{
    /// <summary>Lit ce que la page « Matériel en direct » montre. Hors du fil d'interface ; rien n'est écrit.</summary>
    internal static class MonPcMachine
    {
        private static readonly object Verrou = new object();
        private static MaquettePc.Materiel _materiel;
        private static MonPc.Systeme _systeme;
        private static NetworkInterface _carte;
        private static long _recu = -1, _envoye, _quand;

        /// <summary>Le matériel, relu à chaque ouverture de la page : un disque ou une carte réseau peuvent avoir changé.</summary>
        public static object Scene()
        {
            MaquettePc.Materiel m = MaquettePcMachine.Lit();
            MonPc.Systeme s = LitSysteme();
            lock (Verrou) { _materiel = m; _systeme = s; }
            return MonPc.Scene(m, s, LitGoulot());
        }

        public static object Fiches(HwSample h)
        {
            MaquettePc.Materiel m; MonPc.Systeme s;
            lock (Verrou) { m = _materiel; s = _systeme; }
            if (m == null) return null;   // la scène n'est pas encore lue : la page redemande au relevé suivant
            var d = new MonPc.Direct { Disque = h.DisqueActivite, AllumeDepuis = TimeSpan.FromMilliseconds(Environment.TickCount64) };
            Debit(d);
            return MonPc.Fiches(m, s, MaquettePcMachine.Traduit(h), d);
        }

        private static MonPc.Goulot LitGoulot()
        {
            double cpu, gpu; DateTime quand;
            return Bottleneck.LastMeasure(out cpu, out gpu, out quand) && cpu >= 0 && gpu >= 0 ? new MonPc.Goulot { Cpu = cpu, Gpu = gpu, Quand = quand } : null;
        }

        private static MonPc.Systeme LitSysteme()
        {
            var s = new MonPc.Systeme { Windows = PorteeWindows.NomVersion(Sys.Cible.Build) };
            MaquettePcMachine.Chaque("root\\cimv2", "SELECT NumberOfCores,NumberOfLogicalProcessors,SocketDesignation FROM Win32_Processor", o =>
            {
                s.Coeurs += (int)MaquettePcMachine.L(o, "NumberOfCores"); s.Threads += (int)MaquettePcMachine.L(o, "NumberOfLogicalProcessors");
                s.Support = s.Support ?? MonPc.Support(MaquettePcMachine.S(o, "SocketDesignation"));
            });
            MaquettePcMachine.Chaque("root\\cimv2", "SELECT SMBIOSBIOSVersion,ReleaseDate FROM Win32_BIOS", o =>
            {
                string v = MaquettePcMachine.S(o, "SMBIOSBIOSVersion").Trim(), date = null;
                try { date = ManagementDateTimeConverter.ToDateTime(MaquettePcMachine.S(o, "ReleaseDate")).ToString("d", Langue.Culture); } catch (ArgumentException) { }   // date absente du BIOS
                if (v.Length > 0) s.Bios = date == null ? v : v + " (" + date + ")";
            });
            NetworkInterface c = Carte();
            lock (Verrou) { _carte = c; _recu = -1; }
            if (c != null)
            {
                s.CarteReseau = c.Description; s.SansFil = c.NetworkInterfaceType == NetworkInterfaceType.Wireless80211;
                s.LienMbps = c.Speed > 0 ? c.Speed / 1000000 : 0;
            }
            return s;
        }

        /// <summary>La carte Ethernet ou Wi-Fi qui mène à la box ; un VPN ou une carte virtuelle n'est pas une pièce du PC.</summary>
        private static NetworkInterface Carte()
        {
            try
            {
                NetworkInterface choix = null;
                foreach (NetworkInterface c in NetworkInterface.GetAllNetworkInterfaces())
                {
                    NetworkInterfaceType t = c.NetworkInterfaceType;
                    if (c.OperationalStatus != OperationalStatus.Up || c.GetIPProperties().GatewayAddresses.Count == 0) continue;
                    if (t != NetworkInterfaceType.Ethernet && t != NetworkInterfaceType.GigabitEthernet && t != NetworkInterfaceType.Wireless80211) continue;
                    string nom = (c.Description ?? "").ToLowerInvariant();
                    if (nom.Contains("virtual") || nom.Contains("vpn") || nom.Contains("tap-") || nom.Contains("wintun") || nom.Contains("wireguard")) continue;
                    if (choix == null || choix.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 && t != NetworkInterfaceType.Wireless80211) choix = c;
                }
                return choix;
            }
            catch (NetworkInformationException) { return null; }   // l'onglet Réseau reste « non lu »
        }

        private static void Debit(MonPc.Direct d)
        {
            lock (Verrou)
            {
                if (_carte == null) return;
                try
                {
                    IPInterfaceStatistics st = _carte.GetIPStatistics();
                    long a = Environment.TickCount64; double sec = (a - _quand) / 1000.0;
                    if (_recu >= 0) { d.RecuMbits = CompteurJeu.Debit(_recu, st.BytesReceived, sec) / 1e6; d.EnvoyeMbits = CompteurJeu.Debit(_envoye, st.BytesSent, sec) / 1e6; }
                    _recu = st.BytesReceived; _envoye = st.BytesSent; _quand = a;
                }
                catch (NetworkInformationException) { _recu = -1; }   // carte retirée ou débranchée
            }
        }
    }
}
