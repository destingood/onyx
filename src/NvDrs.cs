using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace BTOptimizer
{
    /// <summary>
    /// Réglages du panneau NVIDIA (base de profils « DRS ») : LECTURE de V-Sync, limiteur d'images
    /// et G-SYNC (profil du jeu, sinon global), et ÉCRITURE limitée au profil d'un jeu (EcritJeu,
    /// voir NvProfil) : jamais le profil global, toujours notée au journal avant d'être sauvée.
    ///
    /// Identifiants et structures : dépôt NVIDIA/nvapi (nvapi_interface.h, NvApiDriverSettings.h,
    /// nvapi.h). NVDRS_SETTING_V1 = 12 320 octets ; la valeur DWORD courante est à l'octet 8 220.
    /// NVDRS_APPLICATION change de taille selon la version : on essaie V4 → V1, le pilote refuse
    /// une version qu'il ne connaît pas (code −9) sans rien lire de travers.
    /// </summary>
    internal static class NvDrs
    {
        [DllImport("nvapi64.dll", EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr QueryInterface(uint id);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int FnInit();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int FnSession(out IntPtr h);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int FnHandle(IntPtr h);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int FnBase(IntPtr h, out IntPtr profil);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int FnFindApp(IntPtr h, IntPtr nom, out IntPtr profil, IntPtr app);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int FnGet(IntPtr h, IntPtr profil, uint id, IntPtr setting);

        private const uint IdInitialize = 0x0150E828, IdCreate = 0x0694D52E, IdDestroy = 0xDAD9CFF8,
                           IdLoad = 0x375DBD6B, IdBase = 0xDA8466A0, IdGlobalCourant = 0x617BFF9F, IdFindApp = 0xEEE566B2, IdGet = 0x73BF8338;

        public const uint VSyncId = 0x00A879CF, LimiteurId = 0x10835002, GSyncGlobalId = 0x1194F158;

        private const int TailleSetting = 12320, OffsetValeur = 8220, Unicode = 4096;

        /// <summary>null partout = illisible (pas de carte NVIDIA, pilote absent, refus).</summary>
        public sealed class Lecture
        {
            public uint? VSync, Limiteur, GSync;
            public bool ProfilJeu;     // au moins une valeur vient du profil du jeu
            public string Motif;
            public string Trace = "";  // « id:code=valeur » de chaque lecture (CLI -coherence)
            public int CodeJeu;       // code NVAPI de la recherche du profil du jeu (0 = trouvé)
            public int DernierCode;   // dernier code d'erreur NVAPI de GetSetting, hors « non stocké » (diagnostic)
        }

        private static T Fn<T>(uint id) where T : class
        {
            try
            {
                IntPtr p = QueryInterface(id);
                return p == IntPtr.Zero ? null : Marshal.GetDelegateForFunctionPointer(p, typeof(T)) as T;
            }
            catch { return null; }
        }

        /// <summary>exe : « Overwatch.exe » ; null = profil global seulement.</summary>
        public static Lecture Lit(string exe)
        {
            var l = new Lecture();
            IntPtr session = IntPtr.Zero, nom = IntPtr.Zero, app = IntPtr.Zero, setting = IntPtr.Zero;
            FnHandle destroy = null;
            try
            {
                var init = Fn<FnInit>(IdInitialize);
                var create = Fn<FnSession>(IdCreate);
                destroy = Fn<FnHandle>(IdDestroy);
                var load = Fn<FnHandle>(IdLoad);
                var baseP = Fn<FnBase>(IdBase);
                var get = Fn<FnGet>(IdGet);
                if (init == null || create == null || destroy == null || load == null || baseP == null || get == null)
                { l.Motif = "NVAPI indisponible (pas de carte NVIDIA ou pilote absent)."; return l; }
                if (init() != 0) { l.Motif = "NVAPI refuse l'initialisation."; return l; }
                if (create(out session) != 0) { l.Motif = "Session DRS refusée."; session = IntPtr.Zero; return l; }
                if (load(session) != 0) { l.Motif = "Profils du pilote illisibles."; return l; }
                IntPtr global;
                // Le panneau NVIDIA règle le profil global COURANT ; le profil de base n'est qu'un repli.
                var courant = Fn<FnBase>(IdGlobalCourant);
                if (courant == null || courant(session, out global) != 0 || global == IntPtr.Zero)
                    if (baseP(session, out global) != 0) { l.Motif = "Profil global illisible."; return l; }

                IntPtr profilJeu = IntPtr.Zero;
                var find = Fn<FnFindApp>(IdFindApp);
                if (!string.IsNullOrEmpty(exe) && find != null)
                {
                    nom = Marshal.AllocHGlobal(Unicode);
                    app = Marshal.AllocHGlobal(Unicode * 5 + 16);
                    Zero(nom, Unicode);
                    char[] cs = exe.ToCharArray();
                    Marshal.Copy(cs, 0, nom, Math.Min(cs.Length, Unicode / 2 - 1));
                    // V4, V3, V2, V1 : version = taille | (n << 16).
                    int[] tailles = { 20492, 16396, 16392, 12296 };
                    for (int v = 4; v >= 1 && profilJeu == IntPtr.Zero; v--)
                    {
                        Zero(app, Unicode * 5 + 16);
                        Marshal.WriteInt32(app, tailles[4 - v] | (v << 16));
                        IntPtr p;
                        int code = find(session, nom, out p, app);
                        l.CodeJeu = code;
                        if (code == 0) profilJeu = p;
                        else if (code != -9) break;   // −9 : version inconnue → essayer la suivante
                    }
                }

                _dernier = 0;
                _trace = new System.Text.StringBuilder();
                setting = Marshal.AllocHGlobal(TailleSetting);
                bool deJeu;
                l.VSync = Valeur(get, session, profilJeu, global, VSyncId, 0x60925292u, setting, out deJeu); l.ProfilJeu |= deJeu;
                l.Limiteur = Valeur(get, session, profilJeu, global, LimiteurId, 0u, setting, out deJeu); l.ProfilJeu |= deJeu;
                l.GSync = Valeur(get, session, profilJeu, global, GSyncGlobalId, 1u, setting, out deJeu); l.ProfilJeu |= deJeu;
                l.DernierCode = _dernier;
                l.Trace = _trace.ToString().Trim();
                _trace = null;
                return l;
            }
            catch (Exception ex) { l.Motif = "Lecture NVAPI impossible (" + ex.Message + ")."; return l; }
            finally
            {
                _trace = null;
                if (session != IntPtr.Zero && destroy != null) try { destroy(session); } catch { }
                if (nom != IntPtr.Zero) Marshal.FreeHGlobal(nom);
                if (app != IntPtr.Zero) Marshal.FreeHGlobal(app);
                if (setting != IntPtr.Zero) Marshal.FreeHGlobal(setting);
            }
        }

        /// <summary>Profil du jeu, puis global ; un réglage jamais touché n'est pas stocké
        /// (code −160, NVAPI_SETTING_NOT_FOUND) : il vaut alors la valeur d'usine du pilote.
        /// Recoupé le 24/11/2026 avec G-Assist sur RTX 4080 SUPER : −160 partout = « V-Sync contrôlé
        /// par l'application, G-SYNC plein écran seulement, aucun limiteur ».</summary>
        private static uint? Valeur(FnGet get, IntPtr session, IntPtr jeu, IntPtr global, uint id, uint defaut, IntPtr buf, out bool deJeu)
        {
            deJeu = false;
            int code;
            if (jeu != IntPtr.Zero)
            {
                uint? v = Un(get, session, jeu, id, buf, out code);
                if (v != null) { deJeu = true; return v; }
            }
            uint? g = Un(get, session, global, id, buf, out code);
            if (g != null) return g;
            return code == -160 ? defaut : (uint?)null;
        }

        private static uint? Un(FnGet get, IntPtr session, IntPtr profil, uint id, IntPtr buf, out int code)
        {
            Zero(buf, TailleSetting);
            Marshal.WriteInt32(buf, TailleSetting | (1 << 16));
            code = get(session, profil, id, buf);
            if (_trace != null) _trace.Append(id.ToString("X")).Append(':').Append(code).Append(code == 0 ? "=" + Marshal.ReadInt32(buf, OffsetValeur) : "").Append(' ');
            if (code != 0) { if (code != -160) _dernier = code; return null; }
            return unchecked((uint)Marshal.ReadInt32(buf, OffsetValeur));
        }

        // =====================================================================================
        //  ÉCRITURE — profil du jeu seulement, jamais le profil global.
        //  Tout passe par la session DRS : SetSetting ne touche que la copie en mémoire, rien
        //  n'arrive au pilote avant SaveSettings. On note donc au journal ENTRE les deux : si le
        //  disque refuse, on ferme la session sans sauver et le pilote n'a rien vu.
        // =====================================================================================

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int FnSet(IntPtr h, IntPtr profil, IntPtr setting);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int FnCreateProfile(IntPtr h, IntPtr info, out IntPtr profil);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int FnCreateApp(IntPtr h, IntPtr profil, IntPtr app);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int FnDelSetting(IntPtr h, IntPtr profil, uint id);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int FnFindProfile(IntPtr h, IntPtr nom, out IntPtr profil);

        // nvapi_interface.h (dépôt NVIDIA/nvapi), relus le 04/12/2026.
        private const uint IdSave = 0xFCBC7E14, IdCreateProfile = 0xCC176068, IdCreateApp = 0x4347A9DE,
                           IdSet = 0x577DD202, IdDelSetting = 0xE4A26362, IdFindProfile = 0x7E4A9A0B, IdDelProfile = 0x17093206;

        private const int TailleProfil = 4116;                       // NVDRS_PROFILE_V1
        private static readonly int[] TaillesApp = { 20492, 16396, 16392, 12296 };   // NVDRS_APPLICATION V4 → V1
        private const int OffsetSettingId = 4100, OffsetSettingType = 4104, OffsetAppNom = 8;
        private const int ErrNonStocke = -160;

        /// <summary>Résultat d'une écriture. Motif non nul = rien n'a été sauvé.</summary>
        public sealed class Ecriture
        {
            public string Motif;
            public int Code;
            public List<NvProfil.Ligne> Faites = new List<NvProfil.Ligne>();
        }

        /// <summary>
        /// Écrit le plan de NvProfil dans le profil du jeu (créé « ONYX - jeu.exe » s'il n'existe pas).
        /// <paramref name="noter"/> reçoit les lignes AVANT la sauvegarde ; false = on abandonne.
        /// </summary>
        public static Ecriture EcritJeu(string exe, int plafond, Func<List<NvProfil.Ligne>, bool> noter)
        {
            var r = new Ecriture();
            if (string.IsNullOrEmpty(exe)) { r.Motif = "Nom d'exécutable vide."; return r; }
            Session s = null;
            IntPtr buf = IntPtr.Zero;
            try
            {
                s = Session.Ouvre(out r.Motif);
                if (s == null) return r;
                var get = Fn<FnGet>(IdGet); var set = Fn<FnSet>(IdSet); var save = Fn<FnHandle>(IdSave);
                if (get == null || set == null || save == null) { r.Motif = "Écriture NVAPI indisponible sur ce pilote."; return r; }

                bool cree = false;
                IntPtr profil = s.ProfilDe(exe);
                if (profil == IntPtr.Zero)
                {
                    profil = s.CreeProfil(exe, out r.Code);
                    if (profil == IntPtr.Zero) { r.Motif = "Création du profil refusée (code NVAPI " + r.Code + ")."; return r; }
                    cree = true;
                }

                buf = Marshal.AllocHGlobal(TailleSetting);
                int code;
                uint? preJeu = Un(get, s.H, profil, NvProfil.PrerenderId, buf, out code);
                uint? limJeu = Un(get, s.H, profil, NvProfil.LimiteurId, buf, out code);
                uint? preEff = preJeu ?? Un(get, s.H, s.Global, NvProfil.PrerenderId, buf, out code);
                uint? limEff = limJeu ?? Un(get, s.H, s.Global, NvProfil.LimiteurId, buf, out code);

                foreach (KeyValuePair<uint, uint> w in NvProfil.Plan(preEff, limEff, plafond))
                {
                    PrepareDword(buf, w.Key, w.Value);
                    code = set(s.H, profil, buf);
                    if (code != 0) { r.Code = code; r.Motif = "Réglage " + NvProfil.Libelle(w.Key) + " refusé (code NVAPI " + code + ")."; r.Faites.Clear(); return r; }
                    r.Faites.Add(new NvProfil.Ligne
                    {
                        Exe = exe, Id = w.Key, Nouveau = w.Value, ProfilCree = cree,
                        Ancien = w.Key == NvProfil.PrerenderId ? preJeu : limJeu
                    });
                }
                // Déjà en place : rien à sauver. Un profil créé pour rien disparaît avec la session.
                if (r.Faites.Count == 0) return r;
                if (noter != null && !noter(r.Faites)) { r.Motif = "Journal non écrit : rien n'a été envoyé au pilote."; r.Faites.Clear(); return r; }
                code = save(s.H);
                if (code != 0)
                {
                    r.Code = code;
                    r.Motif = code == -137 ? "Le pilote exige les droits administrateur pour enregistrer un profil."
                                           : "Enregistrement refusé par le pilote (code NVAPI " + code + ").";
                    r.Faites.Clear();
                }
                return r;
            }
            catch (Exception ex) { r.Motif = "Écriture NVAPI impossible (" + ex.Message + ")."; r.Faites.Clear(); return r; }
            finally
            {
                if (buf != IntPtr.Zero) Marshal.FreeHGlobal(buf);
                if (s != null) s.Dispose();
            }
        }

        /// <summary>Rend au profil du jeu les valeurs notées : valeur d'origine, ou suppression du
        /// réglage s'il n'était pas stocké ; supprime le profil s'il a été créé par ONYX. Rend null
        /// si c'est fait (ou s'il n'y a plus rien à rendre), sinon le motif.</summary>
        public static string RetablitJeu(string exe, IList<NvProfil.Ligne> lignes)
        {
            if (lignes == null || lignes.Count == 0) return null;
            Session s = null;
            IntPtr buf = IntPtr.Zero;
            try
            {
                string motif;
                s = Session.Ouvre(out motif);
                if (s == null) return motif;
                var set = Fn<FnSet>(IdSet); var del = Fn<FnDelSetting>(IdDelSetting); var save = Fn<FnHandle>(IdSave);
                if (set == null || del == null || save == null) return "Écriture NVAPI indisponible sur ce pilote.";

                bool cree = false;
                foreach (NvProfil.Ligne x in lignes) cree |= x.ProfilCree;
                IntPtr profil = cree ? s.ProfilNomme(NvProfil.NomProfil(exe)) : s.ProfilDe(exe);
                if (profil == IntPtr.Zero) return null;               // profil supprimé depuis : plus rien à nous

                int code;
                var dp = Fn<FnHandle2>(IdDelProfile);
                if (cree && dp != null)
                {
                    code = dp(s.H, profil);
                    if (code != 0) return "Suppression du profil « " + NvProfil.NomProfil(exe) + " » refusée (code NVAPI " + code + ").";
                }
                else
                {
                    buf = Marshal.AllocHGlobal(TailleSetting);
                    foreach (NvProfil.Ligne x in lignes)
                    {
                        if (x.Ancien == null) { code = del(s.H, profil, x.Id); if (code == ErrNonStocke) code = 0; }
                        else { PrepareDword(buf, x.Id, x.Ancien.Value); code = set(s.H, profil, buf); }
                        if (code != 0) return "Rétablissement du " + NvProfil.Libelle(x.Id) + " refusé (code NVAPI " + code + ").";
                    }
                }
                code = save(s.H);
                if (code != 0)
                    return code == -137 ? "Le pilote exige les droits administrateur pour enregistrer un profil."
                                        : "Enregistrement refusé par le pilote (code NVAPI " + code + ").";
                return null;
            }
            catch (Exception ex) { return "Rétablissement NVAPI impossible (" + ex.Message + ")."; }
            finally
            {
                if (buf != IntPtr.Zero) Marshal.FreeHGlobal(buf);
                if (s != null) s.Dispose();
            }
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int FnHandle2(IntPtr h, IntPtr profil);

        private static void PrepareDword(IntPtr buf, uint id, uint valeur)
        {
            Zero(buf, TailleSetting);
            Marshal.WriteInt32(buf, TailleSetting | (1 << 16));
            Marshal.WriteInt32(buf, OffsetSettingId, unchecked((int)id));
            Marshal.WriteInt32(buf, OffsetSettingType, 0);        // NVDRS_DWORD_TYPE
            Marshal.WriteInt32(buf, OffsetValeur, unchecked((int)valeur));
        }

        /// <summary>Session DRS chargée, avec le profil global courant.</summary>
        private sealed class Session : IDisposable
        {
            public IntPtr H, Global;
            private FnHandle _destroy;

            public static Session Ouvre(out string motif)
            {
                motif = null;
                var init = Fn<FnInit>(IdInitialize); var create = Fn<FnSession>(IdCreate);
                var destroy = Fn<FnHandle>(IdDestroy); var load = Fn<FnHandle>(IdLoad); var baseP = Fn<FnBase>(IdBase);
                if (init == null || create == null || destroy == null || load == null || baseP == null)
                { motif = "NVAPI indisponible (pas de carte NVIDIA ou pilote absent)."; return null; }
                if (init() != 0) { motif = "NVAPI refuse l'initialisation."; return null; }
                IntPtr h;
                if (create(out h) != 0 || h == IntPtr.Zero) { motif = "Session DRS refusée."; return null; }
                var s = new Session { H = h, _destroy = destroy };
                if (load(h) != 0) { motif = "Profils du pilote illisibles."; s.Dispose(); return null; }
                var courant = Fn<FnBase>(IdGlobalCourant);
                IntPtr g;
                if (courant == null || courant(h, out g) != 0 || g == IntPtr.Zero)
                    if (baseP(h, out g) != 0) g = IntPtr.Zero;
                s.Global = g;
                return s;
            }

            /// <summary>Profil auquel le pilote rattache cet exécutable ; Zero s'il n'y en a pas.</summary>
            public IntPtr ProfilDe(string exe)
            {
                var find = Fn<FnFindApp>(IdFindApp);
                if (find == null) return IntPtr.Zero;
                IntPtr nom = Chaine(exe), app = Marshal.AllocHGlobal(Unicode * 5 + 16);
                try
                {
                    for (int v = 4; v >= 1; v--)
                    {
                        Zero(app, Unicode * 5 + 16);
                        Marshal.WriteInt32(app, TaillesApp[4 - v] | (v << 16));
                        IntPtr p;
                        int code = find(H, nom, out p, app);
                        if (code == 0) return p;
                        if (code != -9) return IntPtr.Zero;
                    }
                    return IntPtr.Zero;
                }
                finally { Marshal.FreeHGlobal(nom); Marshal.FreeHGlobal(app); }
            }

            public IntPtr ProfilNomme(string nomProfil)
            {
                var find = Fn<FnFindProfile>(IdFindProfile);
                if (find == null) return IntPtr.Zero;
                IntPtr nom = Chaine(nomProfil);
                try { IntPtr p; return find(H, nom, out p) == 0 ? p : IntPtr.Zero; }
                finally { Marshal.FreeHGlobal(nom); }
            }

            /// <summary>Crée « ONYX - jeu.exe » et y rattache l'exécutable. Un profil du même nom
            /// laissé par un essai précédent est repris.</summary>
            public IntPtr CreeProfil(string exe, out int code)
            {
                code = -1;
                var cp = Fn<FnCreateProfile>(IdCreateProfile); var ca = Fn<FnCreateApp>(IdCreateApp);
                if (cp == null || ca == null) return IntPtr.Zero;
                IntPtr profil = ProfilNomme(NvProfil.NomProfil(exe));
                if (profil == IntPtr.Zero)
                {
                    IntPtr info = Marshal.AllocHGlobal(TailleProfil);
                    try
                    {
                        Zero(info, TailleProfil);
                        Marshal.WriteInt32(info, TailleProfil | (1 << 16));
                        char[] cs = NvProfil.NomProfil(exe).ToCharArray();
                        Marshal.Copy(cs, 0, info + 4, Math.Min(cs.Length, Unicode / 2 - 1));
                        code = cp(H, info, out profil);
                        if (code != 0) return IntPtr.Zero;
                    }
                    finally { Marshal.FreeHGlobal(info); }
                }
                IntPtr app = Marshal.AllocHGlobal(Unicode * 5 + 16);
                try
                {
                    char[] cs = exe.ToCharArray();
                    for (int v = 4; v >= 1; v--)
                    {
                        Zero(app, Unicode * 5 + 16);
                        Marshal.WriteInt32(app, TaillesApp[4 - v] | (v << 16));
                        Marshal.Copy(cs, 0, app + OffsetAppNom, Math.Min(cs.Length, Unicode / 2 - 1));
                        code = ca(H, profil, app);
                        if (code == 0) return profil;
                        if (code != -9) return IntPtr.Zero;
                    }
                    return IntPtr.Zero;
                }
                finally { Marshal.FreeHGlobal(app); }
            }

            private static IntPtr Chaine(string s)
            {
                IntPtr p = Marshal.AllocHGlobal(Unicode);
                Zero(p, Unicode);
                char[] cs = (s ?? "").ToCharArray();
                Marshal.Copy(cs, 0, p, Math.Min(cs.Length, Unicode / 2 - 1));
                return p;
            }

            public void Dispose()
            {
                if (H != IntPtr.Zero && _destroy != null) { try { _destroy(H); } catch { } }
                H = IntPtr.Zero;
            }
        }

        [ThreadStatic] private static int _dernier;
        [ThreadStatic] private static System.Text.StringBuilder _trace;

        private static void Zero(IntPtr p, int n)
        {
            for (int i = 0; i + 8 <= n; i += 8) Marshal.WriteInt64(p, i, 0);
            for (int i = n - n % 8; i < n; i++) Marshal.WriteByte(p, i, 0);
        }
    }
}
