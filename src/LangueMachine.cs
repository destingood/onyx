using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace BTOptimizer
{
    /// <summary>Langue choisie sur ce PC, et traduction des fenêtres. En français, rien n'est branché.</summary>
    internal static class LangueMachine
    {
        private sealed class Etat { internal string Fr, Affiche; }
        private static readonly ConditionalWeakTable<object, Etat> Etats = new ConditionalWeakTable<object, Etat>();
        private static readonly Dictionary<Type, bool> Peints = new Dictionary<Type, bool>();

        private static string Fichier { get { return AppPaths.File("bt-langue.txt"); } }
        internal static string Actuelle { get; private set; } = "fr";

        /// <summary>À appeler avant la première fenêtre. « force » sert au harnais.</summary>
        internal static void Demarre(string force = null)
        {
            try
            {
                string choix = null;
                try { if (File.Exists(Fichier)) choix = File.ReadAllText(Fichier); } catch { }   // illisible : la langue de Windows décide
                Actuelle = Langue.Choisie(force ?? choix, CultureInfo.CurrentUICulture.Name);
                Langue.Charge(Actuelle == "en" ? Embarque() : null);
                if (Actuelle != "en") return;
                CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = Langue.Culture;
            }
            catch { Actuelle = "fr"; Langue.Charge(null); }   // sans dictionnaire, l'interface reste en français
        }

        private static string Embarque()
        {
            using (Stream s = typeof(LangueMachine).Assembly.GetManifestResourceStream("langue.en"))
            using (var r = new StreamReader(s)) return r.ReadToEnd();
        }

        internal static void Choisit(string langue) { EcritureSure.Texte(Fichier, langue); }

        internal static readonly string[] Codes = { "fr", "en" };
        internal static string Nom(string code) { return code == "en" ? "English" : "Français"; }

        /// <summary>Menu « Français / English ». « change » n'est appelé que si la langue est vraiment différente.</summary>
        internal static ContextMenuStrip MenuLangues(Action<string> change)
        {
            var m = new ContextMenuStrip { Font = FpsUi.Body };
            foreach (string code in Codes)
            {
                string c = code;
                m.Items.Add(new ToolStripMenuItem(Nom(c), null, (s, e) => { if (c != Actuelle) change(c); }) { Checked = c == Actuelle });
            }
            return m;
        }

        /// <summary>Traduit une fenêtre, et tout ce qui y sera ajouté ou réécrit ensuite.</summary>
        internal static void Habille(Control c)
        {
            if (!Langue.Traduite || c == null) return;
            Etat e;
            if (!Etats.TryGetValue(c, out e))
            {
                Etats.Add(c, new Etat());
                c.ControlAdded += (s, a) => Habille(a.Control);
                var liste = c as ListControl;
                if (liste != null) { liste.FormattingEnabled = true; liste.Format += (s, a) => { if (a.DesiredType == typeof(string) && a.Value != null) a.Value = Langue.T(Convert.ToString(a.Value)); }; }
                else if (Traduisible(c)) { c.TextChanged += (s, a) => Pose((Control)s); Pose(c); }
                if (!string.IsNullOrEmpty(c.AccessibleName)) c.AccessibleName = Langue.T(c.AccessibleName);
                if (!string.IsNullOrEmpty(c.AccessibleDescription)) c.AccessibleDescription = Langue.T(c.AccessibleDescription);
                if (c.ContextMenuStrip != null) Menu(c.ContextMenuStrip.Items);
            }
            foreach (Control f in c.Controls) Habille(f);
        }

        private static bool Traduisible(Control c)
        {
            var t = c as TextBoxBase;
            if (t != null) return t.ReadOnly && !(c is System.Windows.Forms.RichTextBox);   // RichTextBox : reposer le texte effacerait ses couleurs
            if (c is UpDownBase || c is ComboBox) return false;
            // Un contrôle qui se peint lui-même passe par TextRenderer : son texte y est déjà traduit.
            Type type = c.GetType(); bool peint;
            if (!Peints.TryGetValue(type, out peint))
            {
                var m = type.GetMethod("OnPaint", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null, new[] { typeof(PaintEventArgs) }, null);
                Peints[type] = peint = !(c is Form) && m != null && m.DeclaringType.Assembly == typeof(LangueMachine).Assembly;
            }
            return !peint;
        }

        private static void Pose(Control c)
        {
            Etat e = Etats.GetOrCreateValue(c);
            string vu = c.Text;
            if (e.Affiche != null && vu == e.Affiche) return;
            e.Fr = vu; e.Affiche = Langue.T(vu);
            if (e.Affiche != vu) c.Text = e.Affiche;
        }

        internal static void Menu(ToolStripItemCollection items)
        {
            if (!Langue.Traduite) return;
            foreach (ToolStripItem i in items)
            {
                Etat e = Etats.GetOrCreateValue(i);
                if (e.Affiche == null || i.Text != e.Affiche) { e.Fr = i.Text; e.Affiche = Langue.T(i.Text); if (e.Affiche != i.Text) i.Text = e.Affiche; }
                if (!string.IsNullOrEmpty(i.ToolTipText)) i.ToolTipText = Langue.T(i.ToolTipText);
                var d = i as ToolStripDropDownItem;
                if (d == null || !d.HasDropDownItems) continue;
                Menu(d.DropDownItems);
                d.DropDownOpening -= Ouvre; d.DropDownOpening += Ouvre;   // un sous-menu peut être rempli au dernier moment
            }
        }

        private static void Ouvre(object s, EventArgs a) { Menu(((ToolStripDropDownItem)s).DropDownItems); }

        /// <summary>Texte français d'un contrôle ou d'un élément de menu, pour les comparaisons du code.</summary>
        internal static string Origine(object c)
        {
            var t = c as Control; string vu = t != null ? t.Text : ((ToolStripItem)c).Text;
            Etat e;
            return Etats.TryGetValue(c, out e) && e.Fr != null && e.Affiche == vu ? e.Fr : vu;
        }
    }
}
