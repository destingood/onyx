using System;
using System.Collections.Generic;
using System.Management;
using Microsoft.Win32;

namespace BTOptimizer
{
    /// <summary>
    /// VEILLE USB, AU NIVEAU DU PÉRIPHÉRIQUE — l'étage que le plan d'alimentation ne couvre pas.
    ///
    /// Le réglage « suspension sélective USB » du plan d'alimentation est global et saute dès qu'on
    /// change de plan. À côté, chaque concentrateur USB porte SA propre case dans le Gestionnaire de
    /// périphériques : « Autoriser l'ordinateur à éteindre ce périphérique pour économiser
    /// l'énergie ». Tant qu'elle est cochée, Windows peut couper l'alimentation d'un hub resté
    /// inactif — et le réveil coûte quelques millisecondes au premier mouvement de souris, exactement
    /// au moment où l'on tenait une visée immobile.
    ///
    /// HONNÊTETÉ REQUISE : tous les concentrateurs n'ont pas cette case. On tente, on COMPTE, et on rapporte
    /// le vrai résultat — jamais un succès supposé.
    /// </summary>
    internal static class UsbPower
    {
        private const string EnumBase = @"SYSTEM\CurrentControlSet\Enum\";

        public sealed class Hub
        {
            public string Name;
            public string InstanceId;
        }

        /// <summary>Résultat d'une tentative : ce qui est passé, ce qui a résisté.</summary>
        public sealed class Result
        {
            public int Total;
            public int Ok;
            public int Refuse;
            public List<string> Refuses = new List<string>();
        }

        /// <summary>Un nom de périphérique désigne-t-il un concentrateur ? (FR et EN.)</summary>
        public static bool EstHub(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string n = name.ToLowerInvariant();
            return n.Contains("hub") || n.Contains("concentrateur");
        }

        /// <summary>Concentrateurs USB présents. Liste vide si WMI ne répond pas.</summary>
        public static List<Hub> Hubs()
        {
            var list = new List<Hub>();
            try
            {
                using (var s = new ManagementObjectSearcher(
                    "SELECT Name, PNPDeviceID FROM Win32_PnPEntity WHERE PNPClass = 'USB'"))
                    foreach (ManagementObject mo in s.Get())
                    {
                        string name = Convert.ToString(mo["Name"]) ?? "";
                        string id = Convert.ToString(mo["PNPDeviceID"]) ?? "";
                        if (id.Length == 0 || !EstHub(name)) continue;
                        list.Add(new Hub { Name = name, InstanceId = id });
                    }
            }
            catch { }
            return list;
        }

        // USBHUB3 est un pilote KMDF : la case du Gestionnaire de périphériques est IdleInWorkingState, tenue par
        // Wdf01000. Microsoft interdit de l'écrire à la main ; MSPower_DeviceEnable est la commande de cette case,
        // et elle agit tout de suite. EnhancedPowerManagementEnabled, écrite avant la 16.25, n'est lue que par
        // hidclass : sur un concentrateur, elle ne changeait rien.
        // https://learn.microsoft.com/en-us/windows-hardware/drivers/wdf/user-control-of-device-idle-and-wake-behavior
        private const string ParamWdf = @"\Device Parameters\WDF";
        private const string Case = "IdleInWorkingState";

        /// <summary>Coche ou décoche la case d'un appareil. false s'il n'en a pas, ou si Windows refuse.</summary>
        private static bool Ecrit(string instanceId, bool autorise)
        {
            try
            {
                using (ManagementObject mo = Ouvre(instanceId))
                {
                    mo["Enable"] = autorise;
                    mo.Put();
                }
                return LitCase(instanceId) == autorise;
            }
            catch { return false; }   // refus : compté comme tel par l'appelant, jamais comme un succès
        }

        private static ManagementObject Ouvre(string instanceId)
        {
            var mo = new ManagementObject(new ManagementScope(@"root\wmi"), new ManagementPath(VeilleUsb.CheminWmi(instanceId)), null);
            mo.Get();   // lève si l'appareil n'a pas cette case
            return mo;
        }

        private static bool? LitCase(string instanceId)
        {
            try
            {
                using (ManagementObject mo = Ouvre(instanceId)) return Convert.ToBoolean(mo["Enable"]);
            }
            catch { return null; }   // illisible = inconnu : VeilleUsb.TousCoupes l'ignore
        }

        private static void NoteOrigine(Hub h)
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(EnumBase + h.InstanceId + ParamWdf, false))
            {
                if (k == null) EtatOrigineMachine.NonCouvert("veille de " + h.Name);
                else EtatOrigineMachine.AvantValeur(k, Case);
            }
        }

        /// <summary>« Rétablir » : remet la case par la commande de Windows. false si la cible n'est pas cette case, ou si
        /// l'appareil n'est plus branché : l'appelant remet alors la valeur du registre.</summary>
        public static bool Remet(string cible, string nom, bool existait, string valeur)
        {
            int debut = (cible ?? "").IndexOf(EnumBase, StringComparison.OrdinalIgnoreCase);
            if (debut < 0 || nom != Case || !cible.EndsWith(ParamWdf, StringComparison.OrdinalIgnoreCase)) return false;
            debut += EnumBase.Length;
            // Valeur absente : la veille est autorisée, c'est le défaut des pilotes KMDF.
            return Ecrit(cible.Substring(debut, cible.Length - ParamWdf.Length - debut), !existait || valeur != "0");
        }

        /// <summary>Interdit (value 0) ou réautorise (value 1) la mise en veille de tous les hubs.</summary>
        public static Result Applique(int value, Action<string, int> log)
        {
            var r = new Result();
            foreach (Hub h in Hubs())
            {
                r.Total++;
                NoteOrigine(h);
                if (Ecrit(h.InstanceId, value != 0)) r.Ok++;
                else { r.Refuse++; if (r.Refuses.Count < 8) r.Refuses.Add(h.Name); }
            }
            if (log != null)
            {
                if (r.Total == 0) log("Veille USB par périphérique : aucun concentrateur détecté.", 2);
                else if (r.Refuse == 0) log("Veille USB coupée sur " + r.Ok + " concentrateur(s).", 1);
                else log("Veille USB : " + r.Ok + "/" + r.Total + " concentrateur(s) traités — "
                       + r.Refuse + " n'ont pas cette option ou l'ont refusée.", 2);
            }
            return r;
        }

        /// <summary>
        /// État réel. true = tous les hubs lisibles ont la veille coupée ; false = au moins un
        /// l'a encore ; null = rien de lisible (aucun hub, ou clés inaccessibles) — dans ce cas on
        /// ne conclut RIEN, donc jamais de fausse dérive.
        /// </summary>
        public static bool? Etat()
        {
            return VeilleUsb.TousCoupes(Hubs().ConvertAll(h => LitCase(h.InstanceId)));
        }
    }
}
