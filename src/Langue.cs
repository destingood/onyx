using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace BTOptimizer
{
    /// <summary>
    /// LANGUE DE L'INTERFACE, partie pure. Le code reste écrit en français ; la traduction se fait à l'affichage, par
    /// recherche du texte dans src/langues/en.txt (« français, tabulation, anglais »). Un texte composé dans le code
    /// (« Gain : » + valeur + « ms ») y est un modèle à trous : « Gain : {0} ms ». Un texte absent s'affiche en français :
    /// la traduction ne peut donc jamais empêcher une fonction de marcher.
    /// </summary>
    internal static class Langue
    {
        private static volatile Dictionnaire _dico;

        /// <summary>true quand l'interface est dans une autre langue que celle du code.</summary>
        internal static bool Traduite { get { return _dico != null; } }

        /// <summary>Nombres et dates affichés. en-GB et non en-US : ONYX écrit partout jour/mois.</summary>
        internal static CultureInfo Culture { get { return Traduite ? Anglais : Francais; } }
        private static readonly CultureInfo Francais = CultureInfo.GetCultureInfo("fr-FR"), Anglais = CultureInfo.GetCultureInfo("en-GB");

        /// <summary>Nom de la langue chez Steam, pour ses fiches, ses actus et ses succès.</summary>
        internal static string Steam { get { return Traduite ? "english" : "french"; } }

        internal static void Charge(string contenu) { _dico = contenu == null ? null : new Dictionnaire(Lignes(contenu)); }

        internal static IEnumerable<string> Lignes(string contenu)
        {
            return (contenu ?? "").Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0 && l[0] != '#');
        }

        /// <summary>Texte à montrer. Sans traduction chargée : le même objet, sans coût.</summary>
        internal static string T(string fr)
        {
            Dictionnaire d = _dico;
            return d == null ? fr : d.Traduit(fr);
        }

        /// <summary>Harnais seulement : reçoit chaque texte affiché et sa traduction, pour repérer ce qui reste en français.</summary>
        internal static Action<string, string> Trace;

        /// <summary>Texte français suivi de sa traduction : une recherche trouve dans les deux langues.</summary>
        internal static string Deux(string fr) { return Traduite ? fr + " " + T(fr) : fr; }

        /// <summary>Filtre d'une boîte de fichiers : seuls les libellés se traduisent, pas les « *.ext ».</summary>
        internal static string Filtre(string f) { return Traduite ? string.Join("|", f.Split('|').Select((x, i) => i % 2 == 0 ? T(x) : x)) : f; }

        /// <summary>« fr » ou « en » : le choix enregistré, sinon la langue de Windows.</summary>
        internal static string Choisie(string fichier, string cultureWindows)
        {
            string c = (fichier ?? "").Trim().ToLowerInvariant();
            if (c == "fr" || c == "en") return c;
            return (cultureWindows ?? "").StartsWith("fr", StringComparison.OrdinalIgnoreCase) ? "fr" : "en";
        }

        // ---------------------------------------------------------------- questions

        // Le Copilote cherche ses mots clés en français : une question en anglais est ramenée à ces mots-là, sans plus.
        private static readonly string[] Lexique =
        {
            "input lag=latence", "how do i=comment", "how to=comment", "how can i=comment", "how much=combien", "how many=combien", "what is=c'est quoi", "what's=c'est quoi", "graphics card=carte graphique",
            "video card=carte graphique", "power plan=plan d'alimentation", "game mode=mode jeu", "hard drive=disque dur", "refresh rate=fréquence écran", "frame rate=fps", "frame drops=chute de fps",
            "blue screen=écran bleu", "black screen=écran noir", "start up=démarrage", "won't start=ne démarre pas", "doesn't start=ne démarre pas", "won't launch=ne se lance pas", "doesn't launch=ne se lance pas",
            "not working=ne marche pas", "doesn't work=ne marche pas", "sleep mode=veille", "fan speed=vitesse ventilateur", "undo everything=tout rétablir", "restore everything=tout rétablir", "no sound=pas de son", "no internet=pas d'internet",
            "clean up=nettoyer", "speed up=accélérer", "lag spikes=saccades", "packet loss=perte de paquets", "crosshair=viseur", "aim=visée", "optimize=optimiser", "optimise=optimiser", "reduce=réduire", "lower=baisser",
            "improve=améliorer", "increase=augmenter", "boost=booster", "fix=réparer", "repair=réparer", "restore=rétablir", "undo=annuler", "revert=rétablir", "clean=nettoyer", "delete=supprimer", "remove=supprimer",
            "uninstall=désinstaller", "install=installer", "update=mettre à jour", "updates=mises à jour", "disable=désactiver", "enable=activer", "open=ouvre", "launch=lance", "start=lance", "stop=arrête", "show=montre", "find=trouve",
            "check=vérifie", "test=tester", "measure=mesurer", "compare=comparer", "choose=choisir", "latency=latence", "stutter=saccades", "stuttering=saccades", "stutters=saccades", "lag=lag", "slow=lent", "fast=rapide", "freeze=gel",
            "freezes=gèle", "freezing=gèle", "crash=crash", "crashes=plante", "crashing=plante", "hot=chaud", "overheating=surchauffe", "temperature=température", "temperatures=températures", "temps=températures", "noise=bruit", "noisy=bruyant",
            "fan=ventilateur", "fans=ventilateurs", "cpu=processeur", "processor=processeur", "gpu=carte graphique", "driver=pilote", "drivers=pilotes", "monitor=écran", "screen=écran", "display=écran", "mouse=souris", "keyboard=clavier",
            "controller=manette", "gamepad=manette", "headset=casque", "sound=son", "audio=son", "memory=mémoire", "ram=ram", "disk=disque", "storage=stockage", "space=espace", "network=réseau", "internet=internet", "wifi=wifi", "ping=ping",
            "game=jeu", "games=jeux", "gaming=jeu", "play=jouer", "settings=réglages", "setting=réglage", "tweaks=réglages", "resolution=définition", "startup=démarrage", "boot=démarrage", "restart=redémarrer", "shutdown=éteindre", "backup=sauvegarde",
            "battery=batterie", "laptop=portable", "power=alimentation", "health=santé", "report=bilan", "news=actus", "deals=bons plans", "free=gratuit", "price=prix", "weather=météo", "time=heure", "help=aide", "problem=problème", "issue=problème",
            "error=erreur", "why=pourquoi", "when=quand", "where=où", "which=quel", "best=meilleur", "better=mieux", "more=plus", "less=moins", "with=avec", "without=sans", "and=et", "or=ou", "not=pas", "is=est", "are=sont",
            "weather in=météo à", "time in=heure à", "yes=oui", "yeah=oui", "no=non", "nope=non", "thanks=merci", "thank you=merci", "how are you=ça va", "my=mon", "i=je", "do=", "does=", "did=", "the=", "a=", "an=", "to=", "of=de", "on=sur", "in=dans", "for=pour", "please=", "can=", "you=", "me=", "it=", "should="
        };
        private static readonly Dictionary<string, string> Mots = Lexique.Select(l => l.Split('=')).ToDictionary(l => l[0], l => l[1], StringComparer.OrdinalIgnoreCase);
        private static readonly Regex MotsRx = new Regex("\\b(?:" + string.Join("|", Mots.Keys.OrderByDescending(k => k.Length).Select(Regex.Escape)) + ")\\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>Question telle que le Copilote la comprend : inchangée en français.</summary>
        internal static string Recherche(string q) { return Traduite ? Question(q) : q; }

        internal static string Question(string anglais)
        {
            string s = MotsRx.Replace((anglais ?? "").Replace('’', '\''), m => Mots[m.Value]);
            return Regex.Replace(s, "[\\s?!]+", " ").Trim().ToLowerInvariant();
        }

        // ---------------------------------------------------------------- dictionnaire

        internal sealed class Dictionnaire
        {
            private sealed class Modele { internal string[] Fr; internal string En; internal int Poids; }

            private const int CacheMax = 20000;
            private static readonly Regex Trou = new Regex("\\{(\\d+)\\}");
            private static readonly Regex Mot = new Regex("\\p{L}+");
            private static readonly Regex Decor = new Regex("^([^\\p{L}\\p{N}\"«(\\[%]*)(.*?)([^\\p{L}\\p{N}.!?)\\]»\"%…:]*)$", RegexOptions.Singleline);
            private static readonly Regex Coupe = new Regex("(\\t|⏎| [·|→•—–] | {3,})");
            // Du plus grand morceau au plus petit : une phrase qui contient un tiret peut être connue en entier.
            private static readonly Regex[] Coupes = { new Regex("(\\t|⏎)"), new Regex("( · )"), new Regex("( {2,})"), new Regex("( [|→•—–] )") };
            private static readonly Regex Virgules = new Regex("(, )");
            private static readonly Regex Simple = new Regex("^(?:(\\d[\\d ,.]* )(\\p{L}.*)|« ([^«»]+) »)$", RegexOptions.Singleline);
            private static readonly Regex Phrases = new Regex("(?<=[.!?…»)])( +)(?=[\\p{Lu}«\"(0-9])");
            private static readonly Regex Etiquette = new Regex("^([^:⏎]{2,60}?) ?: (.+)$", RegexOptions.Singleline);

            private readonly Dictionary<string, string> _exact = new Dictionary<string, string>(StringComparer.Ordinal);
            private readonly Dictionary<string, string> _casse = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            private readonly Dictionary<string, List<Modele>> _parMot = new Dictionary<string, List<Modele>>(StringComparer.Ordinal);
            private readonly List<Modele> _partout = new List<Modele>();
            private readonly ConcurrentDictionary<string, string> _cache = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);

            internal Dictionnaire(IEnumerable<string> lignes)
            {
                var parts = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (string l in lignes)
                {
                    int t = l.IndexOf('\t');
                    string fr = t < 0 ? l : l.Substring(0, t), en = t < 0 ? l : l.Substring(t + 1);
                    if (fr.Length == 0 || en.Length == 0) continue;
                    Ajoute(fr, en);
                    Parts(fr, en, parts);
                }
                foreach (KeyValuePair<string, string> p in parts) if (!_exact.ContainsKey(p.Key)) Ajoute(p.Key, p.Value);
            }

            /// <summary>L'écran montre parfois une partie d'un texte : sans son symbole, ou une seule ligne d'une fiche.</summary>
            private static void Parts(string fr, string en, Dictionary<string, string> parts)
            {
                Match a = Decor.Match(fr), b = Decor.Match(en);
                if (a.Success && b.Success && a.Groups[1].Length > 0 && a.Groups[1].Value == b.Groups[1].Value && fr.IndexOf('⏎') < 0)
                    parts[fr.Substring(a.Groups[1].Length)] = en.Substring(b.Groups[1].Length);
                if (fr.IndexOf('⏎') < 0 && fr.IndexOf(" · ", StringComparison.Ordinal) < 0) return;
                string[] f = Coupe.Split(fr), e = Coupe.Split(en);
                if (f.Length != e.Length || f.Length < 3) return;
                for (int i = 0; i < f.Length; i += 2)
                {
                    string x = f[i].Trim(' '), y = e[i].Trim(' ');
                    if (x.Length == 0 || y.Length == 0) continue;
                    // Les valeurs {3} et {4} d'une fiche deviennent {0} et {1} de la ligne prise seule.
                    var rang = new Dictionary<string, string>();
                    x = Trou.Replace(x, m => { string n; if (!rang.TryGetValue(m.Value, out n)) rang[m.Value] = n = "{" + rang.Count + "}"; return n; });
                    bool ok = true;
                    y = Trou.Replace(y, m => { string n; if (rang.TryGetValue(m.Value, out n)) return n; ok = false; return ""; });
                    if (ok && !parts.ContainsKey(x)) parts[x] = y;
                }
            }

            private void Ajoute(string fr, string en)
            {
                if (!Trou.IsMatch(fr)) { _exact[fr] = en; if (!_casse.ContainsKey(fr)) _casse[fr] = en; return; }
                string[] p = Trou.Split(fr).Where((x, i) => i % 2 == 0).ToArray();
                // Un modèle sans aucun mot (« {0} : {1} ») prendrait n'importe quel texte.
                if (!p.Any(x => Regex.IsMatch(x, "\\p{L}{2}"))) return;
                var m = new Modele { Fr = p, En = en, Poids = p.Sum(x => x.Length) };
                string cle = MotCle(p);
                List<Modele> liste;
                if (cle == null) liste = _partout;
                else if (!_parMot.TryGetValue(cle, out liste)) _parMot[cle] = liste = new List<Modele>();
                liste.Add(m);
            }

            /// <summary>Le mot le plus long du modèle, entier : c'est lui qui sert à retrouver le modèle depuis un texte.</summary>
            private static string MotCle(string[] p)
            {
                string mieux = null;
                for (int i = 0; i < p.Length; i++)
                    foreach (Match m in Mot.Matches(p[i]))
                        if ((i == 0 || m.Index > 0) && (i == p.Length - 1 || m.Index + m.Length < p[i].Length) && (mieux == null || m.Length > mieux.Length)) mieux = m.Value;
                return mieux;
            }

            /// <summary>Le texte (déjà normalisé, trous {n} compris) a une entrée.</summary>
            internal bool Connu(string fr)
            {
                return _exact.ContainsKey(fr) || _parMot.Values.Concat(new[] { _partout }).SelectMany(x => x).Any(m => m.En == fr);
            }

            internal string Traduit(string s)
            {
                if (string.IsNullOrEmpty(s)) return s;
                string r;
                if (_cache.TryGetValue(s, out r)) return r;
                r = Cherche(s);
                if (Trace != null) Trace(s, r);
                if (_cache.Count > CacheMax) _cache.Clear();   // compteurs en direct : des milliers de valeurs différentes
                _cache[s] = r;
                return r;
            }

            private string Cherche(string s)
            {
                string cle = s.Replace("\r\n", "⏎").Replace('\n', '⏎').Replace('\u00a0', ' ').Replace('\u202f', ' ').Replace('’', '\'');
                string nu = cle.Trim(' ');
                string r = nu.Length == 0 ? null : Morceau(nu, 0);
                if (r == null || r == nu) return Nombre(s);
                int a = cle.Length - cle.TrimStart(' ').Length, b = cle.Length - cle.TrimEnd(' ').Length;
                r = new string(' ', a) + r + new string(' ', b);
                return r.Replace("⏎", s.IndexOf("\r\n", StringComparison.Ordinal) >= 0 ? "\r\n" : "\n");
            }

            /// <summary>Traduction d'un texte sans blanc autour, ou null si rien n'y est connu.</summary>
            private string Morceau(string s, int prof)
            {
                if (s.Length == 0 || prof > 12 || !Regex.IsMatch(s, "\\p{L}")) return null;
                string r;
                if (_exact.TryGetValue(s, out r)) return r;
                bool cri = s.ToUpperInvariant() == s && Regex.IsMatch(s, "\\p{L}{2}");
                if (Regex.IsMatch(s, "\\p{L}{2}") && _casse.TryGetValue(s, out r)) return cri ? r.ToUpperInvariant() : char.IsUpper(s[0]) ? char.ToUpperInvariant(r[0]) + r.Substring(1) : r;
                for (int i = 0; i < 3; i++) if ((r = Decoupe(Coupes[i], s, prof, true)) != null) return r;
                bool sur;
                string modele = ParModele(s, prof, out sur);
                if (modele != null && sur) return modele;
                // Mots courants autour d'un symbole ou d'un nombre : « 3 bibliothèques manquantes », « « Compétition » ».
                Match e = Etiquette.Match(s);   // « Processeur : — », valeur pas encore mesurée
                if (e.Success && !Regex.IsMatch(e.Groups[2].Value, "\\p{L}") && _exact.TryGetValue(e.Groups[1].Value, out r)) return r + ": " + Nombre(e.Groups[2].Value);
                Match simple = Simple.Match(s);
                if (simple.Success)
                {
                    r = Morceau(simple.Groups[2].Value + simple.Groups[3].Value, prof + 1);
                    if (r != null) return simple.Groups[3].Length > 0 ? "\"" + r + "\"" : Nombre(simple.Groups[1].Value) + r;
                }

                // Lignes, puis morceaux séparés, puis phrases : chaque part suit le même chemin.
                r = null;
                for (int i = 0; i < 3; i++) if ((r = Decoupe(Coupes[i], s, prof, false)) != null) return r;
                r = EnPhrases(s, prof, true) ?? Decoupe(Coupes[3], s, prof, false) ?? EnPhrases(s, prof, false);
                if (r != null) return r;
                Match d = Decor.Match(s);
                if (d.Success && d.Groups[2].Length > 0 && d.Groups[2].Length < s.Length)
                {
                    r = Morceau(d.Groups[2].Value, prof + 1);
                    if (r != null) return d.Groups[1].Value + r + d.Groups[3].Value;
                }
                if (modele != null) return modele;
                if (e.Success)
                {
                    string g = Morceau(e.Groups[1].Value + " :", prof + 1) ?? Morceau(e.Groups[1].Value, prof + 1), v = Morceau(e.Groups[2].Value, prof + 1);
                    if (g != null || v != null) return (g ?? e.Groups[1].Value).TrimEnd(' ', ':') + ": " + (v ?? Nombre(e.Groups[2].Value));
                }
                if (s.EndsWith(" :", StringComparison.Ordinal)) { r = Morceau(s.Substring(0, s.Length - 2), prof + 1); if (r != null) return r + ":"; }
                if (s.EndsWith(".", StringComparison.Ordinal) && !s.EndsWith("..", StringComparison.Ordinal)) { r = Morceau(s.Substring(0, s.Length - 1), prof + 1); if (r != null) return r + "."; }
                return null;
            }

            /// <summary>Phrases à la suite : la plus longue série connue d'abord (une description, puis une note ajoutée).</summary>
            private string EnPhrases(string s, int prof, bool tous)
            {
                string[] p = Phrases.Split(s);
                if (p.Length < 3) return tous ? null : Decoupe(Virgules, s, prof, true);
                var sortie = new StringBuilder(); bool change = false;
                for (int i = 0; i < p.Length; )
                {
                    int j = p.Length - 1 - (p.Length - 1 - i) % 2; string r = null;
                    for (; j > i; j -= 2) if (_exact.TryGetValue(string.Concat(p.Skip(i).Take(j - i + 1)), out r)) break;
                    if (r == null) { j = i; r = Morceau(p[i].Trim(' '), prof + 1); }
                    if (r != null) change = true;
                    else if (tous && Regex.IsMatch(p[i], "\\p{L}{2}")) return null;
                    sortie.Append(r ?? Nombre(p[i]));
                    if (j + 1 < p.Length) sortie.Append(p[j + 1]);
                    i = j + 2;
                }
                return change ? sortie.ToString() : null;
            }

            /// <summary>« tous » : seulement si chaque part écrite est connue.</summary>
            private string Decoupe(Regex coupe, string s, int prof, bool tous)
            {
                string[] p = coupe.Split(s);
                if (p.Length < 3) return null;
                bool change = false;
                for (int i = 0; i < p.Length; i += 2)
                {
                    string nu = p[i].Trim(' '), r = Morceau(nu, prof + 1);
                    if (r != null) change = true;
                    else if (tous && Regex.IsMatch(nu, "\\p{L}{2}")) return null;
                    else r = Nombre(nu);
                    p[i] = p[i].Length == nu.Length ? r : p[i].Replace(nu.Length == 0 ? " " : nu, nu.Length == 0 ? " " : r);
                }
                return change ? string.Concat(p) : null;
            }

            /// <summary>« sur » : les valeurs du modèle ne cachent pas une phrase restée en français.</summary>
            private string ParModele(string s, int prof, out bool sur)
            {
                sur = false;
                var vus = new HashSet<string>(StringComparer.Ordinal);
                var candidats = new List<Modele>();
                foreach (Match m in Mot.Matches(s))
                {
                    List<Modele> l;
                    if (vus.Add(m.Value) && _parMot.TryGetValue(m.Value, out l)) candidats.AddRange(l);
                }
                candidats.AddRange(_partout);
                string repli = null; int essais = 0;
                foreach (Modele m in candidats.Where(x => x.Poids <= s.Length).OrderByDescending(x => x.Poids))
                {
                    string[] v = Valeurs(m.Fr, s);
                    if (v == null) continue;
                    bool ok = true, change = !m.Fr.SequenceEqual(Trou.Split(m.En).Where((x, n) => n % 2 == 0));   // « {0} — {1} » seul ne traduit rien
                    for (int i = 0; i < v.Length; i++)
                    {
                        string nu = v[i].Trim(' '), r = Morceau(nu, prof + 1);
                        change |= r != null;
                        if (Phrases.IsMatch(nu) && !_exact.ContainsKey(nu)) ok = false;   // une valeur ne court pas sur deux phrases
                        // Petit modèle sans début connu : ses valeurs doivent être connues, ou être un nom propre.
                        if (r == null && m.Fr[0].Length == 0 && m.Poids * 2 < s.Length && Regex.IsMatch(nu, "^\\p{Ll}|\\p{L}.* .* ")) ok = false;
                        if (r == null && (nu.Count(c => c == ' ') > 3 || nu.IndexOf('⏎') >= 0)) ok = false;
                        v[i] = nu.Length == 0 ? v[i] : v[i].Replace(nu, r ?? Nombre(nu));
                    }
                    if (!change) continue;
                    string rendu = Trou.Replace(m.En, x => { int n = int.Parse(x.Groups[1].Value); return n < v.Length ? v[n] : ""; });
                    if (ok) { sur = true; return rendu; }
                    // Sans début connu, un petit modèle (« {0} dans {1} ») ne traduirait qu'un mot d'une phrase : mieux vaut la laisser entière.
                    if (repli == null && (m.Fr[0].Length > 0 || m.Poids * 2 >= s.Length)) repli = rendu;
                    if (++essais > 6) break;
                }
                return repli;
            }

            private static string[] Valeurs(string[] p, string s)
            {
                if (!s.StartsWith(p[0], StringComparison.Ordinal) || !s.EndsWith(p[p.Length - 1], StringComparison.Ordinal)) return null;
                int fin = s.Length - p[p.Length - 1].Length, pos = p[0].Length;
                var v = new string[p.Length - 1];
                for (int i = 1; i < p.Length - 1; i++)
                {
                    int j = pos > fin ? -1 : p[i].Length == 0 ? pos : s.IndexOf(p[i], pos, fin - pos, StringComparison.Ordinal);
                    while (j >= 0 && p[i].Length > 0 && (Colle(s, j) || Colle(s, j + p[i].Length))) j = s.IndexOf(p[i], j + 1, fin - j - 1, StringComparison.Ordinal);
                    if (j < 0) return null;
                    v[i - 1] = s.Substring(pos, j - pos);
                    pos = j + p[i].Length;
                }
                if (pos > fin || p[0].Length > 0 && Colle(s, p[0].Length) || p[p.Length - 1].Length > 0 && Colle(s, fin)) return null;
                v[v.Length - 1] = s.Substring(pos, fin - pos);
                return v;
            }

            /// <summary>La position tombe au milieu d'un mot : « Mo » n'est pas l'unité dans « Mode ».</summary>
            private static bool Colle(string s, int i) { return i > 0 && i < s.Length && char.IsLetter(s[i - 1]) && char.IsLetter(s[i]); }

            /// <summary>Écriture anglaise d'une valeur : « 12,5 » → « 12.5 », « 1 234 » → « 1,234 ».</summary>
            private static string Nombre(string s)
            {
                if (s.Length == 0 || !Regex.IsMatch(s, "^[^\\p{L}]*\\d[^\\p{L}]*(?:\\p{L}{1,4}(?:/\\p{L})?)?$")) return s;
                s = Regex.Replace(s, "(?<=\\d)[\\u00a0\\u202f ](?=\\d{3}(?!\\d))", ",");
                return Regex.Replace(s, "(?<=\\d),(?=\\d{1,2}(?!\\d))", ".");
            }
        }
    }
}
