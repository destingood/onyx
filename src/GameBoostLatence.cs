using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace BTOptimizer
{
    /// <summary>
    /// Mode Jeu, la part qui agit PENDANT la partie (machine ; décisions dans LatenceJeu.cs) :
    ///   • QoS du jeu : jamais d'EcoQoS, demandes de timer toujours honorées ;
    ///   • équilibrage dynamique : un processus de fond qui s'emballe passe un cran en dessous ;
    ///   • profil NVIDIA du jeu : mode faible latence (et limiteur quand la cohérence FPS en donne un).
    /// Les deux premiers passent par le journal du Mode Jeu (bt-gamemode-eco.txt) : rendus à la
    /// sortie, ou au lancement suivant après un plantage. Le profil NVIDIA est durable par nature
    /// (le pilote le relit à chaque lancement du jeu) ; il a son propre journal et se retire en
    /// coupant l'option.
    /// </summary>
    internal static partial class GameBoost
    {
        // ---- Options (fichier « -off » : les deux sont actives par défaut) ----------------------

        private static string EquilibrageOffPath { get { return AppPaths.File("bt-gamemode-equilibrage-off.txt"); } }

        public static bool EquilibrageDynamique
        {
            get { try { return !File.Exists(EquilibrageOffPath); } catch { return true; } }
            set { try { if (value) { if (File.Exists(EquilibrageOffPath)) File.Delete(EquilibrageOffPath); } else File.WriteAllText(EquilibrageOffPath, "1"); } catch { } }
        }

        // ---- QoS du jeu -------------------------------------------------------------------------

        /// <summary>Interdit EcoQoS et le bridage du timer à chaque processus du jeu. État d'origine
        /// noté au journal AVANT l'écriture ; la priorité n'est pas notée (le jeu en reste maître).
        /// À appeler sous _verrou.</summary>
        private static void QosDuJeu(string jeu, Action<string, int> log)
        {
            if (string.IsNullOrEmpty(jeu)) return;
            int n = 0;
            Process[] ps;
            try { ps = Process.GetProcessesByName(jeu); } catch { return; }
            foreach (Process p in ps)
            {
                try
                {
                    uint ctl, etat, nCtl, nEtat;
                    if (!Native.LitEco(p.Id, out ctl, out etat)) continue;
                    if (!QosJeu.Cible(ctl, etat, out nCtl, out nEtat)) continue;
                    var e = new Efficacite.Entree
                    {
                        Pid = p.Id, DebutTicks = p.StartTime.ToUniversalTime().Ticks, Nom = p.ProcessName,
                        Priorite = QosJeu.PrioriteIntouchee, Controle = ctl, Etat = etat
                    };
                    _eco.Add(e);
                    if (!EcrireEco()) { _eco.Remove(e); continue; }
                    if (Native.EcritEco(p.Id, nCtl, nEtat)) n++;
                    else { _eco.Remove(e); EcrireEco(); }
                }
                catch { }
                finally { try { p.Dispose(); } catch { } }
            }
            if (n > 0 && log != null)
                log("Mode Jeu : " + jeu + " protégé du bridage de Windows (jamais en EcoQoS, timer toujours honoré).", 0);
        }

        // ---- Équilibrage dynamique ------------------------------------------------------------

        private static Timer _eqTimer;
        private static int _eqEnCours;
        private static HashSet<int> _eqProteges;
        private static string _eqJeu;
        private static readonly Dictionary<int, Equilibrage.Suivi> _eqSuivi = new Dictionary<int, Equilibrage.Suivi>();
        private static readonly Stopwatch _eqMur = new Stopwatch();
        private static Action<string, int> _eqLog;

        /// <summary>Démarre la surveillance. À appeler sous _verrou, Mode Jeu en cours d'activation.</summary>
        private static void DemarreEquilibrage(string jeu, HashSet<int> proteges, Action<string, int> log)
        {
            if (!EquilibrageDynamique || _eqTimer != null) return;
            _eqJeu = jeu;
            _eqProteges = proteges ?? new HashSet<int>();
            _eqLog = log;
            _eqSuivi.Clear();
            _eqMur.Restart();
            _eqDernierMur = 0;
            _eqTimer = new Timer(delegate { Releve(); }, null, Equilibrage.PeriodeMs, Equilibrage.PeriodeMs);
        }

        /// <summary>Arrête la surveillance. Sous _verrou : un relevé en cours attend ce verrou, puis
        /// voit _eqTimer à null et ne touche à rien — inutile (et bloquant) de l'attendre ici. Les
        /// processus baissés restent au journal : Retablit les rend avec tout le reste.</summary>
        private static void ArreteEquilibrage()
        {
            Timer t = _eqTimer;
            _eqTimer = null;
            if (t == null) return;
            try { t.Dispose(); } catch { }
            _eqSuivi.Clear();
        }

        private static void Releve()
        {
            if (Interlocked.Exchange(ref _eqEnCours, 1) == 1) return;   // relevé précédent pas fini
            try
            {
                // Relevé des temps processeur HORS verrou : c'est la partie lente.
                long mur = _eqMur.Elapsed.Ticks;
                var vus = new Dictionary<int, KeyValuePair<long, Process>>();
                foreach (Process p in Process.GetProcesses())
                {
                    try { vus[p.Id] = new KeyValuePair<long, Process>(p.TotalProcessorTime.Ticks, p); }
                    catch { try { p.Dispose(); } catch { } }   // refusé (protégé, système) : ignoré
                }
                try
                {
                    lock (_verrou)
                    {
                        if (!IsActive || _eqTimer == null) return;
                        long dMur = mur - _eqDernierMur;
                        _eqDernierMur = mur;
                        int cpus = Environment.ProcessorCount;
                        foreach (KeyValuePair<int, KeyValuePair<long, Process>> kv in vus)
                        {
                            int pid = kv.Key;
                            Process p = kv.Value.Value;
                            Equilibrage.Suivi s;
                            if (!_eqSuivi.TryGetValue(pid, out s))
                            {
                                s = new Equilibrage.Suivi { CpuTicks = kv.Value.Key };
                                _eqSuivi[pid] = s;
                                continue;   // premier relevé : pas encore d'intervalle
                            }
                            double pct = Equilibrage.Pourcent(kv.Value.Key - s.CpuTicks, dMur, cpus);
                            s.CpuTicks = kv.Value.Key;
                            if (!s.Baisse && !Candidat(pid, p)) continue;
                            int prio;
                            try { prio = (int)p.PriorityClass; } catch { continue; }
                            switch (Equilibrage.Decide(s, pct, prio))
                            {
                                case Equilibrage.Action.Baisser: if (Baisse(p, prio)) s.Baisse = true; break;
                                case Equilibrage.Action.Rendre: Rend(p); s.Baisse = false; break;
                            }
                        }
                        // Processus disparus : on oublie leur suivi (leur ligne de journal sera ignorée,
                        // l'heure de début ne correspondra plus à rien).
                        var morts = new List<int>();
                        foreach (int pid in _eqSuivi.Keys) if (!vus.ContainsKey(pid)) morts.Add(pid);
                        foreach (int pid in morts) _eqSuivi.Remove(pid);
                    }
                }
                finally { foreach (KeyValuePair<long, Process> v in vus.Values) { try { v.Value.Dispose(); } catch { } } }
            }
            catch (Exception ex) { JournalTechnique.Echec("GameBoost.Releve", ex); }
            finally { Interlocked.Exchange(ref _eqEnCours, 0); }
        }

        private static long _eqDernierMur;

        /// <summary>Le jeu, ses ancêtres, ONYX, la fenêtre de l'utilisateur, le cœur de Windows,
        /// les anticheats, la voix et la capture ne sont jamais candidats.</summary>
        private static bool Candidat(int pid, Process p)
        {
            if (pid <= 4 || _eqProteges.Contains(pid)) return false;
            string nom;
            try { nom = p.ProcessName; } catch { return false; }
            if (string.Equals(nom, _eqJeu, StringComparison.OrdinalIgnoreCase)) return false;
            if (ApplisDeFond.EstVital(nom) || Equilibrage.JamaisBaisse(nom)) return false;
            if (InventaireServices.EstAnticheat(nom, "", "")) return false;
            foreach (Efficacite.Entree e in _eco) if (e.Pid == pid) return false;   // déjà géré par le Mode Jeu
            return true;
        }

        private static bool Baisse(Process p, int prio)
        {
            try
            {
                uint ctl, etat;
                if (!Native.LitEco(p.Id, out ctl, out etat)) return false;
                var e = new Efficacite.Entree
                {
                    Pid = p.Id, DebutTicks = p.StartTime.ToUniversalTime().Ticks, Nom = p.ProcessName,
                    Priorite = prio, Controle = ctl, Etat = etat
                };
                _eco.Add(e);
                if (!EcrireEco()) { _eco.Remove(e); return false; }
                try { p.PriorityClass = ProcessPriorityClass.BelowNormal; }
                catch { _eco.Remove(e); EcrireEco(); return false; }
                if (_eqLog != null) _eqLog("Équilibrage : " + p.ProcessName + " s'emballe pendant la partie, passé en dessous de la normale.", 0);
                return true;
            }
            catch { return false; }
        }

        /// <summary>Rend sa priorité à un processus calmé — seulement s'il est encore là où on l'a
        /// mis : s'il a changé de priorité lui-même entre-temps, c'est son choix.</summary>
        private static void Rend(Process p)
        {
            try
            {
                long debut = p.StartTime.ToUniversalTime().Ticks;
                Efficacite.Entree e = null;
                foreach (Efficacite.Entree x in _eco) if (Efficacite.MemeProcessus(x, p.Id, debut)) { e = x; break; }
                if (e == null) return;
                if (p.PriorityClass == ProcessPriorityClass.BelowNormal)
                    p.PriorityClass = (ProcessPriorityClass)e.Priorite;
                _eco.Remove(e);
                EcrireEco();
            }
            catch { }
        }
    }

    /// <summary>Profil NVIDIA du jeu : écriture une fois par jeu, journal, retrait.</summary>
    internal static class NvProfilMachine
    {
        private static readonly object _verrou = new object();
        private static string JournalPath { get { return AppPaths.File("bt-nvprofil.txt"); } }
        private static string OffPath { get { return AppPaths.File("bt-nvprofil-off.txt"); } }

        /// <summary>Option du Mode Jeu, active par défaut. La couper retire ce qu'ONYX a écrit.</summary>
        public static bool Actif
        {
            get { try { return !File.Exists(OffPath); } catch { return true; } }
            set { try { if (value) { if (File.Exists(OffPath)) File.Delete(OffPath); } else File.WriteAllText(OffPath, "1"); } catch { } }
        }

        private static List<NvProfil.Ligne> Journal()
        {
            try { return File.Exists(JournalPath) ? NvProfil.Lit(File.ReadAllText(JournalPath)) : new List<NvProfil.Ligne>(); }
            catch { return new List<NvProfil.Ligne>(); }
        }

        private static bool Ecrit(List<NvProfil.Ligne> l)
        {
            try
            {
                if (l.Count == 0) { if (File.Exists(JournalPath)) File.Delete(JournalPath); return true; }
                string tmp = JournalPath + ".tmp";
                File.WriteAllText(tmp, NvProfil.Ecrit(l));
                File.Move(tmp, JournalPath, true);
                return true;
            }
            catch { return false; }
        }

        /// <summary>Écrit le profil de <paramref name="exe"/> s'il ne l'a pas déjà été. plafond &lt; 0 :
        /// le calculer (Overwatch seulement, seul jeu dont ONYX relit le plafond).</summary>
        public static void Applique(string exe, int plafond, Action<string, int> log)
        {
            if (string.IsNullOrEmpty(exe)) return;
            if (!exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) exe += ".exe";
            lock (_verrou)
            {
                List<NvProfil.Ligne> journal = Journal();
                if (NvProfil.DejaEcrit(journal, exe)) return;
                if (plafond < 0)
                {
                    plafond = 0;
                    if (string.Equals(exe, "Overwatch.exe", StringComparison.OrdinalIgnoreCase))
                        try { plafond = CoherenceFps.PlafondPilote(Diagnostics.ContexteOverwatch()); } catch { }
                }
                NvDrs.Ecriture r = NvDrs.EcritJeu(exe, plafond, delegate(List<NvProfil.Ligne> faites)
                {
                    var tout = new List<NvProfil.Ligne>(journal);
                    tout.AddRange(faites);
                    return Ecrit(tout);
                });
                if (log == null) return;
                if (r.Motif != null)
                {
                    // Pas de carte NVIDIA : silence, ce n'est pas une erreur.
                    if (!r.Motif.StartsWith("NVAPI indisponible", StringComparison.Ordinal))
                        log("Profil NVIDIA de " + exe + " : " + r.Motif, 2);
                    return;
                }
                if (r.Faites.Count == 0) return;
                var quoi = new List<string>();
                foreach (NvProfil.Ligne x in r.Faites)
                    quoi.Add(x.Id == NvProfil.LimiteurId ? "limiteur à " + x.Nouveau + " FPS" : NvProfil.Libelle(x.Id) + " activé");
                log("Profil NVIDIA de " + exe + " : " + string.Join(", ", quoi)
                    + " (pris en compte au prochain lancement du jeu ; retiré en coupant l'option).", 1);
            }
        }

        /// <summary>Retire tout ce qu'ONYX a écrit. Rend le nombre de jeux rétablis.</summary>
        public static int Retablit(Action<string, int> log)
        {
            lock (_verrou)
            {
                List<NvProfil.Ligne> journal = Journal();
                var parJeu = new Dictionary<string, List<NvProfil.Ligne>>(StringComparer.OrdinalIgnoreCase);
                foreach (NvProfil.Ligne x in journal)
                {
                    List<NvProfil.Ligne> l;
                    if (!parJeu.TryGetValue(x.Exe, out l)) parJeu[x.Exe] = l = new List<NvProfil.Ligne>();
                    l.Add(x);
                }
                int ok = 0;
                foreach (KeyValuePair<string, List<NvProfil.Ligne>> kv in parJeu)
                {
                    string motif = NvDrs.RetablitJeu(kv.Key, kv.Value);
                    if (motif == null) { ok++; journal.RemoveAll(x => string.Equals(x.Exe, kv.Key, StringComparison.OrdinalIgnoreCase)); }
                    else if (log != null) log("Profil NVIDIA de " + kv.Key + " : " + motif, 2);
                }
                Ecrit(journal);
                if (ok > 0 && log != null) log("Profil NVIDIA : réglages d'origine rendus pour " + ok + " jeu(x).", 1);
                return ok;
            }
        }
    }
}
