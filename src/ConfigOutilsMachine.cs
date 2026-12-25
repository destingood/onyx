using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace BTOptimizer
{
    /// <summary>Lit et applique sur ce PC la configuration des outils libres (<see cref="ConfigOutils"/>).</summary>
    internal static class ConfigOutilsMachine
    {
        public enum Etat { SansObjet, AFaire, Fait, ManqueGit, PasPret }

        private const string Yazi = "sxyazi.yazi", Glaze = "glzr-io.glazewm", Presentmon = "Intel.PresentMon", VarYazi = "YAZI_FILE_ONE";

        /// <summary>Un droit Windows ou un fichier de l'utilisateur ne change que sur un clic, jamais tout seul après l'installation.</summary>
        private static readonly string[] SurDemande = { "Intel.PresentMon", "glzr-io.glazewm" };

        // Ce qu'ONYX a posé lui-même : « Retirer » n'efface que cela, jamais un réglage de l'utilisateur.
        private static string Registre { get { return AppPaths.File("bt-config-outils.txt"); } }

        private static bool PoseParOnyx(string id)
        {
            try { return File.Exists(Registre) && File.ReadAllLines(Registre).Contains(id, StringComparer.OrdinalIgnoreCase); }
            catch { return false; }   // illisible : on ne revendique rien, donc on ne retirera rien
        }

        private static void Note(string id, bool pose)
        {
            var l = File.Exists(Registre) ? File.ReadAllLines(Registre).Where(x => !string.Equals(x, id, StringComparison.OrdinalIgnoreCase)).ToList() : new List<string>();
            if (pose) l.Add(id);
            File.WriteAllLines(Registre, l);
        }

        /// <summary>État relu sur le PC. Aucun droit administrateur requis. À ne pas appeler du fil graphique.</summary>
        public static Etat Lire(string id)
        {
            try
            {
                switch (id)
                {
                    case Yazi:
                        string v = Sys.GetUser("Environment", VarYazi) as string ?? Sys.GetMachine(CleEnvMachine, VarYazi) as string;
                        if (!string.IsNullOrEmpty(v) && File.Exists(Environment.ExpandEnvironmentVariables(v))) return Etat.Fait;
                        return FileExe() == null ? Etat.ManqueGit : Etat.AFaire;
                    case Glaze:
                        string yaml = LitGlaze();
                        if (yaml == null) return Etat.PasPret;
                        if (ConfigOutils.GlazeSuitLesJeux(yaml)) return Etat.Fait;
                        return ConfigOutils.AjouteJeuxGlaze(yaml, VeilleJeu.ExesPrioritaires()) == null ? Etat.SansObjet : Etat.AFaire;
                    case Presentmon:
                        return MembreDuGroupe() ? Etat.Fait : Etat.AFaire;
                }
            }
            catch { }   // état illisible : on n'affirme rien
            return Etat.SansObjet;
        }

        /// <summary>Ce qu'ONYX change pour cet outil, en clair.</summary>
        public static string Action(string id)
        {
            switch (id)
            {
                case Yazi: return "Indiquer à Yazi où se trouve file.exe, fourni par Git for Windows (variable " + VarYazi + "). Sans lui, Yazi ne reconnaît pas les types de fichiers.";
                case Glaze: return "Ajouter à la configuration de GlazeWM une règle qui laisse les jeux connus d'ONYX tranquilles. Une copie du fichier actuel est gardée à côté.";
                case Presentmon: return "Ajouter ton compte au groupe Windows des utilisateurs du journal de performances, pour ouvrir PresentMon sans passer par ONYX. "
                    + "Ce droit vaut pour ton compte entier : tous tes programmes pourront lire ces mesures.";
            }
            return null;
        }

        public static string Effet(string id)
        {
            return id == Yazi ? "Ferme et rouvre ton terminal pour en profiter."
                : id == Glaze ? "Si GlazeWM est ouvert : Alt+Maj+R pour relire sa configuration."
                : id == Presentmon ? "Ferme ta session Windows et rouvre-la pour en profiter." : "";
        }

        /// <summary>Utile à certains seulement : proposé par le bouton, jamais signalé comme un manque.</summary>
        public static bool Facultatif(string id) { return id == Presentmon; }

        public static bool PeutRetirer(string id) { return PoseParOnyx(id) && Lire(id) == Etat.Fait; }

        /// <summary>Applique puis relit : vrai seulement si le réglage est réellement en place.</summary>
        public static bool Configure(string id, Action<string, int> log)
        {
            string nom = Nom(id);
            try
            {
                if (Lire(id) != Etat.AFaire) return Lire(id) == Etat.Fait;
                switch (id)
                {
                    case Yazi: Sys.SetUserEnv(VarYazi, FileExe()); PrevientWindows(); break;
                    case Glaze:
                        string avant = LitGlaze();
                        File.Copy(CheminGlaze(), CheminGlaze() + ".avant-onyx-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                        File.WriteAllText(CheminGlaze(), ConfigOutils.AjouteJeuxGlaze(avant, VeilleJeu.ExesPrioritaires()), new UTF8Encoding(false));
                        break;
                    case Presentmon: ChangeGroupe(true); break;
                }
                bool ok = Lire(id) == Etat.Fait;
                if (ok) Note(id, true);
                log(nom + (ok ? " : configuré et relu. ✔ " + Effet(id) : " : réglage écrit mais non retrouvé à la relecture."), ok ? 1 : 2);
                return ok;
            }
            catch (Exception ex) { log(nom + " : configuration impossible — " + ex.Message, 2); return false; }
        }

        /// <summary>Retire uniquement ce qu'ONYX a posé.</summary>
        public static bool Retire(string id, Action<string, int> log)
        {
            string nom = Nom(id);
            try
            {
                if (!PoseParOnyx(id)) return false;
                switch (id)
                {
                    case Yazi:
                        // Changée depuis par l'utilisateur : elle est à lui, on la laisse.
                        if (!string.Equals(Sys.GetUser("Environment", VarYazi) as string, FileExe(), StringComparison.OrdinalIgnoreCase)) { Note(id, false); return true; }
                        Sys.DelUser("Environment", VarYazi);
                        Environment.SetEnvironmentVariable(VarYazi, null);
                        PrevientWindows();
                        break;
                    case Glaze:
                        string neuf = ConfigOutils.RetireJeuxGlaze(LitGlaze());
                        if (neuf != null) File.WriteAllText(CheminGlaze(), neuf, new UTF8Encoding(false));
                        break;
                    case Presentmon: if (MembreDuGroupe()) ChangeGroupe(false); break;
                }
                bool ok = Lire(id) != Etat.Fait;
                if (ok) Note(id, false);
                log(nom + (ok ? " : réglage d'ONYX retiré. ✔" : " : le réglage est toujours là."), ok ? 1 : 2);
                return ok;
            }
            catch (Exception ex) { log(nom + " : retrait impossible — " + ex.Message, 2); return false; }
        }

        /// <summary>Page de réglage servie par l'outil sur ce PC (adresse fixe de sa fiche, jamais une adresse lue ailleurs).</summary>
        public static bool OuvrePage(ConfigOutils.Fiche f)
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(f.Page) { UseShellExecute = true }); return true; }
            catch { return false; }
        }

        /// <summary>Appelé après chaque installation réussie, d'où qu'elle vienne : règle ce qui peut l'être, puis dit ce qui reste.</summary>
        public static void ApresInstallation(string id, Action<string, int> log)
        {
            ConfigOutils.Fiche f = ConfigOutils.De(id);
            if (f == null) return;
            Etat e = Lire(id);
            if (e == Etat.AFaire && !SurDemande.Contains(id)) { Configure(id, log); e = Lire(id); }
            if (e == Etat.ManqueGit) log(Nom(id) + " : il lui manque Git for Windows. Bouton « Configurer… » dans Bibliothèques & applis.", 2);
            foreach (string etape in f.Etapes) log(Nom(id) + " : " + etape, 0);
        }

        /// <summary>À la désinstallation : ce qu'ONYX avait posé pour l'outil part avec lui.</summary>
        public static void ApresDesinstallation(string id, Action<string, int> log) { if (PoseParOnyx(id)) Retire(id, log); }

        private static string Nom(string id)
        {
            foreach (OutilLibre o in OutilsLibres.Tous) if (o.Id == id) return o.NomAffiche;
            return id;
        }

        // ---- Yazi ----

        /// <summary>Git for Windows : hors catalogue, installé seulement quand Yazi en a besoin.</summary>
        public static LibScan.LibItem Git
        {
            get { return new LibScan.LibItem { Name = "Git for Windows", WingetId = "Git.Git", Installed = () => FileExe() != null }; }
        }

        private const string CleEnvMachine = @"SYSTEM\CurrentControlSet\Control\Session Manager\Environment";

        private static string FileExe()
        {
            const string git = @"SOFTWARE\GitForWindows", fin = @"usr\bin\file.exe";
            foreach (string racine in new[] { Sys.GetMachine(git, "InstallPath") as string, Sys.GetUser(git, "InstallPath") as string,
                                              Path.Combine(Maison(), @"scoop\apps\git\current") })
                if (!string.IsNullOrEmpty(racine) && File.Exists(Path.Combine(racine, fin))) return Path.Combine(racine, fin);
            return null;
        }

        /// <summary>Dossier de l'utilisateur connecté, même si ONYX tourne sous un autre compte administrateur.</summary>
        private static string Maison()
        {
            if (!Sys.SameUser)
            {
                string p = Sys.GetMachine(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\" + Sys.TargetSid, "ProfileImagePath") as string;
                if (!string.IsNullOrEmpty(p)) return p;
            }
            return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, string l, uint flags, uint delai, out IntPtr resultat);

        // Sans cette annonce, un terminal ouvert depuis le menu Démarrer garde les anciennes variables jusqu'à la prochaine session.
        private static void PrevientWindows() { IntPtr r; SendMessageTimeout((IntPtr)0xFFFF, 0x001A, IntPtr.Zero, "Environment", 0x0002, 2000, out r); }

        // ---- GlazeWM ----

        private static string CheminGlaze() { return Path.Combine(Maison(), @".glzr\glazewm\config.yaml"); }
        private static string LitGlaze() { return File.Exists(CheminGlaze()) ? File.ReadAllText(CheminGlaze()) : null; }

        // ---- PresentMon : groupe désigné par son SID, son nom change avec la langue de Windows ----

        private static string NomGroupe()
        {
            string n = new SecurityIdentifier("S-1-5-32-559").Translate(typeof(NTAccount)).Value;
            return n.Substring(n.LastIndexOf('\\') + 1);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Membre { public IntPtr Sid; }

        [DllImport("netapi32.dll", CharSet = CharSet.Unicode)]
        private static extern int NetLocalGroupGetMembers(string serveur, string groupe, int niveau, out IntPtr tampon, int max, out int lus, out int total, IntPtr reprise);
        [DllImport("netapi32.dll", CharSet = CharSet.Unicode)]
        private static extern int NetLocalGroupAddMembers(string serveur, string groupe, int niveau, ref Membre m, int nombre);
        [DllImport("netapi32.dll", CharSet = CharSet.Unicode)]
        private static extern int NetLocalGroupDelMembers(string serveur, string groupe, int niveau, ref Membre m, int nombre);
        [DllImport("netapi32.dll")]
        private static extern int NetApiBufferFree(IntPtr tampon);

        private static bool MembreDuGroupe()
        {
            IntPtr t; int lus, total;
            int rc = NetLocalGroupGetMembers(null, NomGroupe(), 0, out t, -1, out lus, out total, IntPtr.Zero);
            if (rc != 0) throw new System.ComponentModel.Win32Exception(rc);
            try
            {
                for (int i = 0; i < lus; i++)
                    if (new SecurityIdentifier(Marshal.ReadIntPtr(t, i * IntPtr.Size)).Value == Sys.TargetSid) return true;
                return false;
            }
            finally { NetApiBufferFree(t); }
        }

        private static void ChangeGroupe(bool ajoute)
        {
            var sid = new SecurityIdentifier(Sys.TargetSid);
            byte[] octets = new byte[sid.BinaryLength];
            sid.GetBinaryForm(octets, 0);
            GCHandle h = GCHandle.Alloc(octets, GCHandleType.Pinned);
            try
            {
                var m = new Membre { Sid = h.AddrOfPinnedObject() };
                int rc = ajoute ? NetLocalGroupAddMembers(null, NomGroupe(), 0, ref m, 1) : NetLocalGroupDelMembers(null, NomGroupe(), 0, ref m, 1);
                if (rc != 0) throw new System.ComponentModel.Win32Exception(rc);
            }
            finally { h.Free(); }
        }
    }
}
