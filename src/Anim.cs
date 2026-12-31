using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace BTOptimizer
{
    /// <summary>
    /// Petit moteur d'animation TRANSITOIRE, partagé par toute l'UI. UNE seule horloge,
    /// calée sur l'écran, qui ne tourne QUE tant qu'une animation est en cours, puis s'arrête :
    /// zéro coût processeur au repos (cohérent avec un optimiseur). Chaque animation est
    /// une interpolation à durée fixe avec accélération (easing). Quand les animations
    /// sont coupées (réglage utilisateur, jeu en cours, « Effets d'animation »
    /// désactivés dans Windows, ou harnais de test), tout saute directement à l'état final —
    /// aucune logique ne dépend de la FIN d'une animation.
    /// </summary>
    internal static class Anim
    {
        /// <summary>Harnais de test : force l'absence totale d'animation (captures déterministes).</summary>
        /// <remarks>Initialisé explicitement : seul le harnais l'assigne (Program.cs, sous
        /// compilation conditionnelle), le compilateur le croyait donc jamais assigné (CS0649).</remarks>
        public static bool ForceOff = false;

        /// <summary>Recalculé par AnimSettings (choix utilisateur ET Windows ET pas en jeu).</summary>
        public static bool Enabled = true;

        /// <summary>Vrai si l'on doit réellement animer.</summary>
        public static bool On { get { return Enabled && !ForceOff; } }

        /// <summary>Jeton d'annulation : mettre Cancelled=true stoppe l'animation en cours
        /// (utilisé pour re-cibler une valeur, ex. survol entré puis ressorti avant la fin).</summary>
        /// <remarks>Initialisé explicitement : ce drapeau est destiné à être mis à true par
        /// l'APPELANT qui détient le Handle, jamais depuis cette classe (d'où CS0649).</remarks>
        internal sealed class Handle { public bool Cancelled = false; }

        private sealed class Item
        {
            public int Dur;
            public double Elapsed;
            public Func<float, float> Ease;
            public Action<float> Step;
            public Action Done;
            public Handle H;
        }

        private static readonly Timer _timer;
        private static readonly List<Item> _items = new List<Item>();
        private static readonly Stopwatch _horloge = Stopwatch.StartNew();
        private static double _last;

        // Le minuteur de WinForms réglé sur 16 ms donnait 40 images par seconde (mesuré, 27/12/2026) : il saute un battement
        // sur deux ou presque. Un fil attend donc chaque image de Windows (DwmFlush) pendant une animation, et dort le reste
        // du temps. Le minuteur reste en secours : écran éteint ou session distante, l'animation doit quand même finir.
        [DllImport("dwmapi.dll")] private static extern int DwmFlush();
        private static readonly ManualResetEventSlim _marche = new ManualResetEventSlim(false);
        private static SynchronizationContext _fil;
        private static Thread _cadence;
        private static int _posee;

        static Anim()
        {
            _timer = new Timer();
            _timer.Interval = 15;
            _timer.Tick += Tick;
        }

        /// <summary>Lance une interpolation (durée en ms). Renvoie un handle annulable, ou null
        /// si les animations sont coupées (dans ce cas l'état final est appliqué immédiatement).</summary>
        public static Handle Tween(int ms, Func<float, float> ease, Action<float> step, Action done)
        {
            if (!On || ms <= 0)
            {
                try { if (step != null) step(1f); } catch { }
                try { if (done != null) done(); } catch { }
                return null;
            }
            var it = new Item { Dur = ms, Ease = ease ?? BTOptimizer.Ease.OutCubic, Step = step, Done = done, H = new Handle() };
            _items.Add(it);
            if (!_timer.Enabled) { _last = _horloge.Elapsed.TotalMilliseconds; _timer.Start(); SuitEcran(); }
            return it.H;
        }

        private static void SuitEcran()
        {
            _fil = SynchronizationContext.Current;
            if (_fil == null) return;   // pas de boucle de messages : le minuteur suffit
            if (_cadence == null)
            {
                _cadence = new Thread(Cadence) { IsBackground = true, Name = "onyx-anim" };
                _cadence.Start();
            }
            _marche.Set();
        }

        private static void Cadence()
        {
            while (true)
            {
                _marche.Wait();
                int echec; try { echec = DwmFlush(); } catch { echec = -1; }
                if (echec != 0) { Thread.Sleep(15); continue; }   // le minuteur prend le relais
                // Une seule image en attente : une fenêtre lente à peindre ne s'en laisse pas empiler.
                if (Interlocked.CompareExchange(ref _posee, 1, 0) != 0) continue;
                try { _fil.Post(delegate { _posee = 0; Tick(null, null); }, null); }
                catch { _posee = 0; Thread.Sleep(15); }   // fenêtre en cours de fermeture
            }
        }

        public static Handle Tween(int ms, Action<float> step, Action done) { return Tween(ms, BTOptimizer.Ease.OutCubic, step, done); }
        public static Handle Tween(int ms, Action<float> step) { return Tween(ms, BTOptimizer.Ease.OutCubic, step, null); }

        private static void Tick(object sender, EventArgs e)
        {
            double now = _horloge.Elapsed.TotalMilliseconds;
            double dt = now - _last;
            if (_items.Count == 0 || !Mouvement.ImageDue(dt)) return;
            _last = now;
            if (dt > 250) dt = 250;   // après un gros à-coup système, ne saute pas la fin

            // Copie défensive : un callback peut lancer/annuler d'autres animations.
            Item[] snap = _items.ToArray();
            foreach (Item it in snap)
            {
                if (it.H.Cancelled) { _items.Remove(it); continue; }
                it.Elapsed += dt;
                float p = it.Dur <= 0 ? 1f : (float)(it.Elapsed / it.Dur);
                if (p > 1f) p = 1f;
                float v; try { v = it.Ease(p); } catch { v = p; }
                try { if (it.Step != null) it.Step(v); } catch { }
                if (p >= 1f)
                {
                    _items.Remove(it);
                    try { if (it.Done != null) it.Done(); } catch { }
                }
            }
            if (_items.Count == 0) { _timer.Stop(); _marche.Reset(); }
        }
    }

    /// <summary>
    /// Une valeur de 0 à 1 qui glisse vers sa cible, pour le survol, un interrupteur ou une jauge. Un geste contraire en
    /// plein mouvement repart de la position visible : ni saut, ni animations empilées. Animations coupées : arrivée immédiate.
    /// </summary>
    internal sealed class Glissade
    {
        private readonly Action _redessine;
        private Anim.Handle _h;
        private float _cible;

        public float Valeur { get; private set; }
        public bool Arrivee { get { return Valeur == _cible; } }

        public Glissade(Action redessine, float depart = 0f) { _redessine = redessine; Valeur = _cible = depart; }

        public void Vers(float cible, int ms)
        {
            if (cible == _cible) return;
            Pose(Valeur);
            _cible = cible;
            float de = Valeur;
            _h = Anim.Tween(ms, p => { Valeur = p >= 1f ? cible : de + (cible - de) * p; _redessine(); });
        }

        /// <summary>Place la valeur sans mouvement ni dessin.</summary>
        public void Pose(float valeur)
        {
            if (_h != null) _h.Cancelled = true;
            _h = null;
            Valeur = _cible = valeur;
        }
    }

    /// <summary>
    /// État global de l'interrupteur « Animations » (Réglages système). Activé par défaut ;
    /// se coupe automatiquement quand un jeu tourne ; respecte le réglage Windows
    /// « Effets d'animation » (Accessibilité). Choix persisté dans bt-anim.txt.
    /// </summary>
    internal static class AnimSettings
    {
        // UIEffectsEnabled ne suit pas « Effets d'animation » : c'est ce paramètre-ci que Windows change (SPI_GETCLIENTAREAANIMATION).
        private const uint LitAnimations = 0x1042;
        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
        private static extern bool SystemParametersInfo(uint action, uint param, out int valeur, uint options);

        private static bool _game;

        // Changé dans Windows pendant qu'ONYX est ouvert : pris en compte tout de suite.
        static AnimSettings()
        {
            try { Microsoft.Win32.SystemEvents.UserPreferenceChanged += (s, e) => Recompute(); }
            catch { }   // pas de bureau : l'état lu au démarrage reste valable
        }

        private static string StorePath
        {
            get { return AppPaths.File("bt-anim.txt"); }
        }

        /// <summary>Choix utilisateur (« 0 » = désactivé ; activé par défaut).</summary>
        public static bool UserEnabled
        {
            get { try { return !System.IO.File.Exists(StorePath) || System.IO.File.ReadAllText(StorePath).Trim() != "0"; } catch { return true; } }
            set { try { EcritureSure.Texte(StorePath, value ? "1" : "0"); } catch { } Recompute(); }
        }

        /// <summary>Signalé par la boucle système du QG (toutes les 2 s).</summary>
        public static void SetGameRunning(bool g) { if (_game == g) return; _game = g; Recompute(); }

        /// <summary>Anim.Enabled = choix utilisateur ET animations de Windows actives ET pas en jeu.</summary>
        public static void Recompute()
        {
            bool effets = true; int anime = 1;
            try { effets = SystemInformation.UIEffectsEnabled; } catch { }
            try { if (!SystemParametersInfo(LitAnimations, 0, out anime, 0)) anime = 1; } catch { anime = 1; }
            Anim.Enabled = Mouvement.Actif(UserEnabled, effets, anime != 0, _game);
        }
    }
}
