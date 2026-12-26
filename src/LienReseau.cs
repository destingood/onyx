using System;
using System.Collections.Generic;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace BTOptimizer
{
    /// <summary>
    /// TU JOUES EN WI-FI ALORS QU'UNE PRISE ETHERNET DORT DERRIÈRE LA MACHINE.
    ///
    /// C'est le levier de latence le plus efficace, et le plus souvent ignoré — parce qu'il ne se
    /// règle pas dans un menu, il se branche.
    ///
    /// Deux raisons, distinctes :
    ///
    ///  • LA GIGUE. Le Wi-Fi partage un canal avec les voisins et retransmet ce qui se perd. Le
    ///    débit moyen peut être excellent (2,4 Gbit/s annoncés) pendant que le temps d'aller-retour
    ///    varie de quelques millisecondes à quelques dizaines, au hasard. En jeu, ce n'est pas le
    ///    débit qui compte, c'est la RÉGULARITÉ : un pic isolé suffit à faire reculer un personnage.
    ///
    ///  • LES INTERRUPTIONS. Un pilote Wi-Fi traite bien plus d'événements qu'un pilote Ethernet, et
    ///    son travail différé (DPC) monopolise un cœur pendant qu'il s'exécute. C'est visible dans
    ///    la mesure DPC d'ONYX, où les pilotes réseau sans fil figurent régulièrement en tête.
    ///
    /// On ne signale RIEN si aucune carte Ethernet n'existe : reprocher à quelqu'un de ne pas
    /// brancher un câble sur un port absent serait absurde. Et « désactivée » se distingue de
    /// « débranchée » : ce ne sont pas les mêmes gestes.
    /// </summary>
    internal static class LienReseau
    {
        /// <summary>Ce que la machine expose comme cartes physiques (le virtuel est écarté).</summary>
        public sealed class Etat
        {
            public bool SansFilActif;       // une carte sans fil porte la connexion
            public bool FilairePresent;     // une carte Ethernet existe sur la machine
            public bool FilaireActif;       // …et elle est connectée
            public bool FilaireDesactive;   // …elle existe mais est désactivée (≠ câble débranché)
            public string NomFilaire = "";
            public string NomSansFil = "";
            public bool TraficSansFil;       // Windows envoie le trafic Internet par la carte sans fil
            public bool FilaireVersInternet; // le câble mène à une box (passerelle), pas à un simple NAS
            public long MbpsFilaire, MbpsSansFil; // vitesses négociées ; 0 = inconnue
        }

        /// <summary>
        /// Verdict PUR. null = rien à dire. Sinon le texte du constat.
        ///
        /// Aucun reproche quand le filaire sert vraiment, ni quand il n'existe pas : on ne signale que
        /// ce dont la solution est à portée de main.
        /// </summary>
        public static string Verdict(Etat e)
        {
            if (e == null) return null;
            if (!e.SansFilActif) return null;      // pas en Wi-Fi : rien à dire
            if (e.FilaireActif) return CableIgnore(e);
            if (!e.FilairePresent) return null;    // pas de port : le reproche serait absurde

            string quoi = string.IsNullOrEmpty(e.NomFilaire) ? "Une carte Ethernet" : "« " + e.NomFilaire + " »";
            return e.FilaireDesactive
                ? "Tu joues en Wi-Fi alors que " + quoi + " est DÉSACTIVÉE (pas seulement débranchée). "
                + "Le filaire supprime la gigue du sans-fil et allège la latence DPC — c'est le gain "
                + "de latence le plus net, et il ne coûte rien."
                : "Tu joues en Wi-Fi alors que " + quoi + " est présente mais sans câble. "
                + "Le filaire supprime la gigue du sans-fil et allège la latence DPC — c'est le gain "
                + "de latence le plus net, et il ne coûte rien.";
        }

        /// <summary>
        /// Câble branché, mais trafic par le Wi-Fi. Windows prend la carte dont la métrique est la plus basse, et la
        /// calcule sur la vitesse du lien : un câble à 100 Mbit/s (35) passe derrière un Wi-Fi à 500 Mbit/s ou plus (30).
        /// https://learn.microsoft.com/en-us/troubleshoot/windows-server/networking/automatic-metric-for-ipv4-routes
        /// </summary>
        private static string CableIgnore(Etat e)
        {
            if (!e.TraficSansFil || !e.FilaireVersInternet) return null;
            return "Ton câble est branché (« " + e.NomFilaire + " »" + Vitesse(e.MbpsFilaire) + "), mais Windows passe par le Wi-Fi (« "
                + e.NomSansFil + " »" + Vitesse(e.MbpsSansFil) + ") : tu joues avec la gigue du sans-fil. "
                + (e.MbpsFilaire > 0 && e.MbpsFilaire <= 100 ? "100 Mbit/s ou moins sur un câble, c'est souvent un câble abîmé ou un vieux port : essaie un autre câble. " : "")
                + "Le plus simple : coupe le Wi-Fi pour jouer.";
        }

        private static string Vitesse(long mbps) { return mbps > 0 ? ", " + mbps + " Mbit/s" : ""; }

        /// <summary>Niveau du constat : 1 (à améliorer) s'il y a quelque chose à dire, sinon 0.</summary>
        public static int Niveau(Etat e) { return Verdict(e) == null ? 0 : 1; }

        /// <summary>PUR : ce nom d'interface désigne-t-il une carte VIRTUELLE ? Hyper-V, WSL, VPN et
        /// boucles logicielles ne disent rien de la façon dont la machine est réellement reliée.</summary>
        public static bool EstVirtuelle(string nom)
        {
            if (string.IsNullOrEmpty(nom)) return true;
            string n = nom.ToLowerInvariant();
            return n.Contains("virtual") || n.Contains("vethernet") || n.Contains("hyper-v")
                || n.Contains("loopback") || n.Contains("tap-") || n.Contains("tunnel")
                || n.Contains("vpn") || n.Contains("wintun") || n.Contains("wireguard")
                || n.Contains("bluetooth") || n.Contains("wan miniport");
        }

        /// <summary>PUR : ce nom désigne-t-il une carte sans fil ?</summary>
        public static bool EstSansFil(string nom)
        {
            if (string.IsNullOrEmpty(nom)) return false;
            string n = nom.ToLowerInvariant();
            return n.Contains("wi-fi") || n.Contains("wifi") || n.Contains("wireless")
                || n.Contains("802.11") || n.Contains("wlan");
        }

        /// <summary>PUR : code 22 = appareil désactivé dans le Gestionnaire de périphériques.
        /// https://learn.microsoft.com/en-us/windows/win32/cimwin32prov/win32-networkadapter</summary>
        public static bool EstDesactivee(object codeErreur)
        {
            return codeErreur != null && Convert.ToInt64(codeErreur) == 22;
        }

        /// <summary>
        /// Lit les cartes physiques de la machine.
        ///
        /// NetConnectionStatus vaut 2 quand la carte porte une connexion. Une carte désactivée se reconnaît au code 22 du
        /// Gestionnaire de périphériques, pas à NetEnabled, qui est faux aussi quand il manque seulement le câble.
        /// </summary>
        public static Etat Lire()
        {
            var e = new Etat();
            try
            {
                using (var s = new ManagementObjectSearcher(
                    "SELECT Name, NetConnectionStatus, ConfigManagerErrorCode FROM Win32_NetworkAdapter WHERE PhysicalAdapter = TRUE"))
                    foreach (ManagementObject mo in s.Get())
                    {
                        string nom = Convert.ToString(mo["Name"]) ?? "";
                        if (EstVirtuelle(nom)) continue;

                        int etat = 0;
                        try { etat = Convert.ToInt32(mo["NetConnectionStatus"]); } catch { }
                        bool active = etat == 2;

                        if (EstSansFil(nom))
                        {
                            if (active) { e.SansFilActif = true; e.NomSansFil = nom; }
                        }
                        else
                        {
                            e.FilairePresent = true;
                            if (e.NomFilaire.Length == 0) e.NomFilaire = nom;
                            if (active) { e.FilaireActif = true; e.NomFilaire = nom; }
                            else if (EstDesactivee(mo["ConfigManagerErrorCode"])) e.FilaireDesactive = true;
                        }
                    }
            }
            catch { }
            if (e.SansFilActif && e.FilaireActif) LireRoute(e);
            return e;
        }

        /// <summary>Quelle carte porte le trafic Internet ? « Connecter » un socket UDP demande seulement à Windows de
        /// choisir la route : aucun paquet ne part, et 192.0.2.1 est une adresse réservée à la documentation.</summary>
        private static void LireRoute(Etat e)
        {
            try
            {
                IPAddress locale;
                using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    s.Connect(new IPEndPoint(IPAddress.Parse("192.0.2.1"), 9));
                    locale = ((IPEndPoint)s.LocalEndPoint).Address;
                }
                foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (n.OperationalStatus != OperationalStatus.Up || EstVirtuelle(n.Description)) continue;
                    IPInterfaceProperties ip = n.GetIPProperties();
                    bool route = false, passerelle = false;
                    foreach (UnicastIPAddressInformation a in ip.UnicastAddresses) route |= a.Address.Equals(locale);
                    foreach (GatewayIPAddressInformation g in ip.GatewayAddresses)
                        passerelle |= g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any);
                    if (n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
                    {
                        if (!route) continue;
                        e.TraficSansFil = true;
                        e.NomSansFil = n.Description;
                        e.MbpsSansFil = n.Speed / 1000000;
                    }
                    else if (n.NetworkInterfaceType == NetworkInterfaceType.Ethernet && passerelle)
                    {
                        e.FilaireVersInternet = true;
                        e.NomFilaire = n.Description;
                        e.MbpsFilaire = n.Speed / 1000000;
                    }
                }
            }
            catch { }   // hors ligne ou pile réseau muette : TraficSansFil reste faux, on ne reproche rien
        }
    }
}
