using System;
using System.IO;

namespace BTOptimizer
{
    /// <summary>Vue choisie (Simple ou Expert), gardée d'un lancement à l'autre et partagée par les pages.</summary>
    internal static class VueMachine
    {
        private static Vue? _vue;

        private static string Chemin { get { return AppPaths.File("bt-vue.txt"); } }

        public static Vue Actuelle
        {
            get
            {
                if (_vue == null) _vue = Lit();
                return _vue.Value;
            }
        }

        private static Vue Lit()
        {
#if BTTEST
            // Le harnais contrôle les 233 cartes : vue Expert, sauf demande contraire. Rien n'est lu sur ce PC.
            return Environment.GetEnvironmentVariable("BT_VUE") == "simple" ? Vue.Simple : Vue.Expert;
#else
            string brut = null;
            bool deja = false;
            try { if (File.Exists(Chemin)) brut = File.ReadAllText(Chemin); } catch (Exception) { }   // illisible : comme jamais choisi
            try { deja = File.Exists(TweakDrift.JournalPath); } catch (Exception) { }
            return VueReglages.Lit(brut, deja);
#endif
        }

        public static void Choisit(Vue v)
        {
            _vue = v;
#if !BTTEST
            try { File.WriteAllText(Chemin, VueReglages.Ecrit(v)); } catch (Exception) { }   // dossier verrouillé : le choix vaut pour cette session
#endif
        }
    }
}
