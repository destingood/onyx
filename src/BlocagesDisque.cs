using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace BTOptimizer
{
    /// <summary>
    /// Disque qui cesse de répondre : Windows attend, réinitialise l'unité et écrit l'événement 129 au nom
    /// du pilote de stockage. Le PC ou le jeu peut se figer pendant l'attente, alors que le SMART reste bon.
    /// Simple avertissement dans le journal : il faut le demander exprès.
    /// Sens de l'événement : learn.microsoft.com/archive/blogs/ntdebugging/understanding-storage-timeouts-and-event-129-errors
    /// </summary>
    internal static class BlocagesDisque
    {
        /// <summary>En dessous, on se tait : un blocage isolé peut suivre une sortie de veille. Seuil choisi, non sourcé.</summary>
        private const int Minimum = 3;

        /// <summary>Blocages par numéro de port. Le 129 d'autres composants (service de temps…) n'a pas de RaidPort.</summary>
        public static Dictionary<int, int> Compte(string xml)
        {
            var d = new Dictionary<int, int>();
            if (string.IsNullOrEmpty(xml)) return d;
            foreach (Match m in Regex.Matches(xml, "<Event[ >].*?</Event>", RegexOptions.Singleline))
            {
                if (!Regex.IsMatch(m.Value, "<EventID[^>]*>129</EventID>")) continue;
                Match port = Regex.Match(m.Value, @"\\Device\\RaidPort(\d{1,4})\b");
                if (!port.Success) continue;
                int n = int.Parse(port.Groups[1].Value, CultureInfo.InvariantCulture), deja;
                d.TryGetValue(n, out deja);
                d[n] = deja + 1;
            }
            return d;
        }

        /// <summary>Modèle lisible depuis l'identifiant SCSI. Un NVMe y est rangé en colonnes fixes :
        /// 8 caractères de bus, 16 de modèle (coupé s'il est plus long), 4 de version.</summary>
        public static string Modele(string identifiant)
        {
            if (string.IsNullOrWhiteSpace(identifiant)) return null;
            string s = identifiant;
            if (s.StartsWith("NVMe    ", StringComparison.Ordinal) && s.Length > 8)
                s = s.Substring(8, Math.Min(16, s.Length - 8));
            s = Regex.Replace(s, @"\s+", " ").Trim();
            return s.Length == 0 ? null : s;
        }

        /// <summary>Phrase du diagnostic, ou null. <paramref name="noms"/> : disque branché aujourd'hui sur chaque port.</summary>
        public static string Constat(IDictionary<int, int> parPort, IDictionary<int, string> noms, int jours, bool veilleCoupee)
        {
            if (parPort == null) return null;
            int total = 0;
            var ports = new List<KeyValuePair<int, int>>(parPort);
            foreach (KeyValuePair<int, int> p in ports) total += p.Value;
            if (total < Minimum) return null;
            ports.Sort((a, b) => b.Value != a.Value ? b.Value.CompareTo(a.Value) : a.Key.CompareTo(b.Key));
            var detail = new List<string>();
            foreach (KeyValuePair<int, int> p in ports)
            {
                string nom;
                if (noms == null || !noms.TryGetValue(p.Key, out nom) || string.IsNullOrEmpty(nom)) nom = "RaidPort" + p.Key;
                detail.Add(nom + " : " + p.Value);
            }
            return "Un disque a cessé de répondre et Windows a dû le réinitialiser, " + total + " fois en " + jours + " jours ("
                 + string.Join(" ; ", detail) + "). Le PC ou le jeu peut se figer à chaque fois. Sauvegarde d'abord ce que ce disque "
                 + "contient, puis mets à jour son firmware et le BIOS. "
                 + (veilleCoupee ? "" : "Tu peux aussi essayer le réglage « SSD NVMe toujours éveillé ». ")
                 + "Si ça continue, change d'emplacement ou de disque : c'est ce qui a réglé un cas documenté. "
                 + "Ce relevé ne prouve pas que le disque est en fin de vie.";
        }
    }
}
