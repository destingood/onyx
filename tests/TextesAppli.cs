using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace BTOptimizer.Tests
{
    /// <summary>
    /// Relève dans src/ les textes montrés à l'écran, sous la forme attendue par Langue : un texte composé
    /// (« Gain : » + x + « ms ») donne un modèle à trous. Sert à signaler tout texte encore sans anglais.
    /// </summary>
    internal static class TextesAppli
    {
        internal const string Chemin = "src/langues/en.txt";
        // Le harnais et la ligne de commande ne s'affichent pas dans l'interface.
        private static readonly string[] Exclus = { "Program.cs", "BancMouvement.cs", "BancMaj.cs", "BancInterfaceWeb.cs", "Cli.cs", "Langue.cs", "LangueMachine.cs", "Affichage.cs" };
        // Mots cherchés, clés, commandes : jamais montrés.
        private static readonly HashSet<string> Muets = new HashSet<string>(StringComparer.Ordinal)
        {
            "DllImport", "Regex", "IsMatch", "Match", "Matches", "Split", "OpenSubKey", "CreateSubKey", "GetValue", "SetValue", "DeleteValue", "SetMachine", "SetUser", "GetMachine", "GetUser", "RunThrow", "RunCapture", "Run",
            "Contains", "Champ", "StartsWith", "EndsWith", "IndexOf", "LastIndexOf", "Equals", "Has", "WriteLine", "Write", "Combine", "File", "ToString", "GetCultureInfo", "ManagementObjectSearcher", "GetFiles", "GetProcessesByName", "ProcessStartInfo",
            "GetProperty", "TryGetProperty", "Font", "FontFamily", "Guid", "Uri", "Trim", "TrimEnd", "TrimStart", "ConfigureService", "SetScheduledTask", "EntryPoint", "Trace", "ParseExact", "TryParseExact", "Mutex", "GetEnvironmentVariable"
        };

        internal static string Fichier() { string f = SiteTests.Chemin(Chemin); return File.Exists(f) ? File.ReadAllText(f) : ""; }

        internal static SortedDictionary<string, string> Textes()
        {
            var r = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (string f in Directory.GetFiles(SiteTests.Chemin("src"), "*.cs").OrderBy(x => x, StringComparer.Ordinal))
            {
                string nom = Path.GetFileName(f);
                if (Exclus.Contains(nom)) continue;
                foreach (string t in Lit(File.ReadAllText(f))) if (!r.ContainsKey(t)) r[t] = nom;
            }
            // « Quoi de neuf » affiche les deux dernières sections du journal embarqué.
            string[] sections = File.ReadAllText(SiteTests.Chemin("CHANGELOG.md")).Replace("\r", "").Split("\n## ").Skip(1).Take(2).ToArray();
            foreach (string t in MajLogique.NotesLisibles("## " + string.Join("\n## ", sections), 99999).Split('\n'))
                if (t.Trim().Length > 0 && !r.ContainsKey(t.Trim())) r[t.Trim()] = "CHANGELOG.md";
            return r;
        }

        internal static string[] Manques()
        {
            var connus = new HashSet<string>(Langue.Lignes(Fichier()).Select(l => l.Split('\t')[0]), StringComparer.Ordinal);
            return Textes().Keys.Where(k => !connus.Contains(k)).ToArray();
        }

        internal static int Liste(string fichier)
        {
            SortedDictionary<string, string> t = Textes();
            string[] m = Manques();
            File.WriteAllLines(fichier, m.Select(k => k + "\t" + t[k]), new UTF8Encoding(false));
            Console.WriteLine(t.Count + " textes, " + m.Length + " sans traduction, " + m.Sum(k => k.Length) + " caractères");
            return m.Length == 0 ? 0 : 1;
        }

        // ---------------------------------------------------------------- lecture du C#

        private sealed class Noeud { internal char Genre; internal string T; internal List<Noeud> Fils; internal string Avant; }   // Genre : s texte, i nom ou nombre, p signe, g groupe

        internal static List<string> Lit(string code)
        {
            var r = new List<string>();
            int i = 0;
            Parcours(Groupe(code, ref i, '\0'), r, false);
            return r.Distinct().ToList();
        }

        private static List<Noeud> Groupe(string c, ref int i, char fin)
        {
            var l = new List<Noeud>();
            while (i < c.Length)
            {
                char x = c[i];
                if (x == fin) { i++; return l; }
                if (char.IsWhiteSpace(x)) { i++; continue; }
                if (x == '/' && i + 1 < c.Length && c[i + 1] == '/') { while (i < c.Length && c[i] != '\n') i++; continue; }
                if (x == '/' && i + 1 < c.Length && c[i + 1] == '*') { i = c.IndexOf("*/", i + 2, StringComparison.Ordinal); i = i < 0 ? c.Length : i + 2; continue; }
                if (x == '#' && (i == 0 || c.LastIndexOf('\n', i) >= 0 && c.Substring(c.LastIndexOf('\n', i), i - c.LastIndexOf('\n', i)).Trim() == "")) { while (i < c.Length && c[i] != '\n') i++; continue; }
                if (x == '\'') { i++; while (i < c.Length && c[i] != '\'') i += c[i] == '\\' ? 2 : 1; i++; l.Add(new Noeud { Genre = 'i', T = "'" }); continue; }
                Match debut = Regex.Match(c.Substring(i, Math.Min(3, c.Length - i)), "^(\\$@|@\\$|\\$|@|)\"");
                if (debut.Success) { i += debut.Length; l.Add(Chaine(c, ref i, debut.Groups[1].Value)); continue; }
                if (x == '(' || x == '[' || x == '{')
                {
                    i++;
                    l.Add(new Noeud { Genre = 'g', T = x.ToString(), Avant = l.Count > 0 && l[l.Count - 1].Genre == 'i' ? l[l.Count - 1].T : "", Fils = Groupe(c, ref i, x == '(' ? ')' : x == '[' ? ']' : '}') });
                    continue;
                }
                if (char.IsLetterOrDigit(x) || x == '_') { int d = i; while (i < c.Length && (char.IsLetterOrDigit(c[i]) || c[i] == '_')) i++; l.Add(new Noeud { Genre = 'i', T = c.Substring(d, i - d) }); continue; }
                l.Add(new Noeud { Genre = 'p', T = x.ToString() }); i++;
            }
            return l;
        }

        /// <summary>Contenu d'une chaîne ; les « {x} » d'une chaîne interpolée deviennent \u0001 et leur code passe dans Fils.</summary>
        private static Noeud Chaine(string c, ref int i, string prefixe)
        {
            bool tel = prefixe.Contains("@"), inter = prefixe.Contains("$");
            var s = new StringBuilder(); var fils = new List<Noeud>();
            for (; i < c.Length; i++)
            {
                char x = c[i];
                if (x == '"') { if (tel && i + 1 < c.Length && c[i + 1] == '"') { s.Append('"'); i++; continue; } i++; break; }
                if (x == '\\' && !tel)
                {
                    char y = c[++i];
                    if (y == 'u' || y == 'x') { string h = Regex.Match(c.Substring(i + 1, 4), "^[0-9a-fA-F]+").Value; s.Append((char)Convert.ToInt32(h, 16)); i += h.Length; }
                    else if (y == 'U') { s.Append(char.ConvertFromUtf32(Convert.ToInt32(c.Substring(i + 1, 8), 16))); i += 8; }
                    else if (y != 'r') s.Append(y == 'n' ? '\n' : y == 't' ? '\t' : y);
                    continue;
                }
                if (inter && x == '{')
                {
                    if (c[i + 1] == '{') { s.Append('{'); i++; continue; }
                    i++;
                    fils.Add(new Noeud { Genre = 'g', T = "(", Avant = "", Fils = Groupe(c, ref i, '}') }); i--;
                    s.Append('\u0001'); continue;
                }
                if (inter && x == '}') { s.Append('}'); i++; continue; }
                s.Append(x);
            }
            return new Noeud { Genre = 's', T = s.ToString().Replace("\r", ""), Fils = fils };
        }

        private static readonly HashSet<string> Coupures = new HashSet<string> { ",", ";", "=", "?", ":", "<", ">", "&", "|", "!" };

        private static void Parcours(List<Noeud> l, List<string> r, bool muet)
        {
            var seg = new List<Noeud>(); string avant = "";
            foreach (Noeud n in l.Concat(new[] { new Noeud { Genre = 'p', T = ";" } }))
            {
                bool coupe = n.Genre == 'p' && Coupures.Contains(n.T) || n.Genre == 'i' && (n.T == "return" || n.T == "case" || n.T == "in" || n.T == "is") || n.Genre == 'g' && n.T == "{";
                if (!coupe) { seg.Add(n); continue; }
                bool egal = avant == "=" && n.T == "=" || avant == "!" && n.T == "=";
                Segment(seg, r, muet || avant == "case", avant == "?" || avant == ":");
                seg.Clear();
                if (n.Genre == 'g') Parcours(n.Fils, r, muet);
                avant = egal ? "==" : n.T;
            }
        }

        private static void Segment(List<Noeud> seg, List<string> r, bool muet, bool choix)
        {
            if (seg.Count == 0) return;
            var oper = new List<List<Noeud>> { new List<Noeud>() };
            foreach (Noeud n in seg) if (n.Genre == 'p' && n.T == "+") oper.Add(new List<Noeud>()); else oper[oper.Count - 1].Add(n);
            var modele = new StringBuilder(); bool texte = false;
            var dedans = new List<Action>();
            foreach (List<Noeud> o in oper)
            {
                if (o.Count == 1 && o[0].Genre == 's')
                {
                    texte = true; modele.Append(Regex.Replace(o[0].T, "\\{\\d+(?:,-?\\d+)?(?::[^}]*)?\\}", "\u0001"));
                    foreach (Noeud f in o[0].Fils) dedans.Add(() => Parcours(f.Fils, r, muet));
                    continue;
                }
                if (o.Count == 0) continue;
                bool colle = modele.Length > 0 && char.IsLetter(modele[modele.Length - 1]);
                Match pluriel = colle ? Regex.Match(Plat(o), "^\\( ?.*\\? \"(\\p{L}{0,4})\" : \"(\\p{L}{0,4})\" ?\\)$") : Match.Empty;
                if (pluriel.Success) modele.Append('\u0002').Append(pluriel.Groups[1].Value).Append('\u0003').Append(pluriel.Groups[2].Value).Append('\u0004');
                else if (colle && o.Count == 1 && o[0].Genre == 'i' && Regex.IsMatch(o[0].T, "^(s|S|pl|plur|pluriel|es)$")) modele.Append("\u0002s\u0003\u0004");
                else modele.Append('\u0001');
                if (!pluriel.Success)
                    foreach (Noeud n in o)
                        if (n.Genre == 'g') { bool m = muet || Muets.Contains(n.Avant) && !TacheDeFond(seg, n); dedans.Add(() => Parcours(n.Fils, r, m)); }
                        else if (n.Genre == 's' && o.Count > 1) dedans.Add(() => { if (!muet) Garde(n.T, r, choix); });
            }
            if (texte && !muet) Garde(modele.ToString(), r, choix || oper.Count > 1);
            foreach (Action a in dedans) a();
        }

        /// <summary>« Task.Run(…) » contient des textes affichés ; « Sys.Run(…) » une commande.</summary>
        private static bool TacheDeFond(List<Noeud> seg, Noeud g)
        {
            int i = seg.IndexOf(g);
            return i >= 3 && seg[i - 1].T == "Run" && seg[i - 2].T == "." && seg[i - 3].T == "Task";
        }

        private static string Plat(List<Noeud> l)
        {
            return string.Join(" ", l.Select(n => n.Genre == 's' ? "\"" + n.T + "\"" : n.Genre == 'g' ? (n.T == "(" ? "( " + Plat(n.Fils) + " )" : "[]") : n.T));
        }

        private static void Garde(string s, List<string> r, bool choix)
        {
            // Pluriels accordés ensemble : une version au singulier, une au pluriel.
            foreach (string v in s.IndexOf('\u0002') < 0 ? new[] { s } : new[] { Regex.Replace(s, "\u0002(.*?)\u0003(.*?)\u0004", "$1"), Regex.Replace(s, "\u0002(.*?)\u0003(.*?)\u0004", "$2") })
                foreach (string t in v.Split(v.Contains("|*.") ? '|' : '\t'))
                {
                    int n = 0;
                    string cle = Regex.Replace(t.Replace('\u00a0', ' ').Replace('\u202f', ' ').Replace('’', '\''), "\u0001", m => "{" + n++ + "}").Trim(' ', '\n').Replace("\n", "⏎");
                    if (Utile(cle, choix)) r.Add(cle);
                }
        }

        private static bool Utile(string c, bool choix)
        {
            string nu = Regex.Replace(c, "\\{\\d+\\}", " ").Trim();
            if (!Regex.IsMatch(nu, "\\p{L}{2}") || Regex.IsMatch(nu, "^#+ ")) return false;   // « # … » : en-tête d'un fichier écrit par ONYX, jamais affiché
            bool accent = Regex.IsMatch(nu, "[àâçéèêëîïôûùœÀÂÇÉÈÊÎÔÛŒ«»…]");
            bool phrase = accent || Regex.IsMatch(nu, "(?:^|[ '(])(?:le|la|les|un|une|des|du|de|et|ou|est|sont|en|au|aux|sur|sous|par|pour|dans|avec|sans|pas|plus|moins|ton|ta|tes|tu|ce|cette|qui|que|à)(?:[ ',.)]|$)", RegexOptions.IgnoreCase);
            if (Regex.IsMatch(nu, "^(?:https?|ms-[\\w-]+|steam|shell):") || Regex.IsMatch(nu, "^\\S*(?:\\\\|://|\\w/\\w)\\S*$") || Regex.IsMatch(nu, "^(?:HK|SOFTWARE|SYSTEM|Software|Control Panel|Microsoft)\\S*\\\\")) return false;
            if (nu.IndexOf(' ') < 0 && nu.IndexOf('⏎') < 0)
                return accent && !Regex.IsMatch(nu, "[_\\\\/;=]") || Regex.IsMatch(nu, "^[A-Z][a-z]+(?:[-'][A-Za-z]+)*[.!?:…]*$") || (choix || c != nu) && Regex.IsMatch(nu, "^[a-z]{2,}(?:'[a-z]+)?[.!?:,]*$");
            if (phrase) return !Regex.IsMatch(nu, "^(?:SELECT|\\$\\w+ ?=|Get-|Set-|<\\w|function )");
            // Ni accent ni petit mot français : soit un nom à l'écran, soit une commande.
            return !Regex.IsMatch(nu, "[\\\\=;{}<>$_|@]|^[/-]| [/-]{1,2}\\w|\\w\\.\\w{2,4}(?: |$)|^(?:SELECT|Get-|Set-|powercfg|reg|sc|net|netsh|schtasks|bcdedit|dism|sfc|wmic|cmd|winget|powershell|root)\\b|^[a-z0-9.-]+ [a-z0-9.-]+$|^(?:[a-z]+ ?)+$");
        }
    }
}
