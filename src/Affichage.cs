using System;
using System.Drawing;
using System.Runtime.InteropServices;
using F = System.Windows.Forms;

// Ces classes portent exprès le nom de celles de WinForms : placées dans l'espace de noms d'ONYX, elles passent avant
// elles. Les centaines d'appels du code gardent donc leur texte français, et la traduction se fait ici, à l'affichage.
// Écrire « System.Windows.Forms.MessageBox » en toutes lettres contournerait la traduction (vérifié par LangueTests).
namespace BTOptimizer
{
    /// <summary>Toute fenêtre d'ONYX se traduit et tient dans l'écran avant de s'afficher, même celle qui n'applique pas le thème.</summary>
    internal class Form : F.Form
    {
        // Avant la création : après, Windows a déjà raboté la fenêtre et sa taille voulue est perdue.
        protected override void CreateHandle()
        {
            try { TientDansEcran(); } catch { }   // écran illisible : la fenêtre s'ouvre à sa taille d'origine
            base.CreateHandle();
            // WinForms repose la taille du constructeur et y ajoute la barre de défilement : on garde la taille calculée.
            if (!_tient.IsEmpty && Size != _tient) Size = _tient;
            _tient = Size.Empty;
        }

        private Size _tient;

        private void TientDansEcran()
        {
            // Sans bordure : superposition ou plein écran, qui règlent eux-mêmes leur taille.
            if (!TopLevel || FormBorderStyle == F.FormBorderStyle.None || WindowState != F.FormWindowState.Normal) return;
            bool etirable = FormBorderStyle == F.FormBorderStyle.Sizable || FormBorderStyle == F.FormBorderStyle.SizableToolWindow;
            TailleFenetre.Ajustement a = TailleFenetre.Ajuste(Bounds, MinimumSize, Zone(), etirable, F.SystemInformation.VerticalScrollBarWidth);
            if (!a.Change) return;
            if (a.Defile)
            {
                AutoScrollMinSize = ClientSize;   // le contenu garde la taille pour laquelle il a été placé ; active le défilement
                Theme.BarresSombres(this);
            }
            MinimumSize = a.Mini;
            _tient = a.Bornes.Size;
            if (StartPosition == F.FormStartPosition.Manual) Bounds = a.Bornes; else Size = a.Bornes.Size;
        }

        private Rectangle Zone()
        {
#if BTTEST
            // BT_ECRAN=1366x728 : photographie les fenêtres comme sur un petit écran.
            string[] e = (Environment.GetEnvironmentVariable("BT_ECRAN") ?? "").Split('x');
            int l, h;
            if (e.Length == 2 && int.TryParse(e[0], out l) && int.TryParse(e[1], out h)) return new Rectangle(0, 0, l, h);
#endif
            F.Screen s = StartPosition == F.FormStartPosition.Manual ? F.Screen.FromRectangle(Bounds)
                : Owner != null ? F.Screen.FromControl(Owner) : F.Screen.FromPoint(F.Cursor.Position);
            return s.WorkingArea;
        }

        protected override void OnHandleCreated(EventArgs e) { LangueMachine.Habille(this); base.OnHandleCreated(e); }
    }

    internal static class TextRenderer
    {
        internal static void DrawText(IDeviceContext dc, string s, Font f, Point p, Color c) { F.TextRenderer.DrawText(dc, Langue.T(s), f, p, c); }
        internal static void DrawText(IDeviceContext dc, string s, Font f, Point p, Color c, F.TextFormatFlags o) { F.TextRenderer.DrawText(dc, Langue.T(s), f, p, c, o); }
        internal static void DrawText(IDeviceContext dc, string s, Font f, Rectangle r, Color c) { F.TextRenderer.DrawText(dc, Langue.T(s), f, r, c); }
        internal static void DrawText(IDeviceContext dc, string s, Font f, Rectangle r, Color c, F.TextFormatFlags o) { F.TextRenderer.DrawText(dc, Langue.T(s), f, r, c, o); }
        internal static void DrawText(IDeviceContext dc, string s, Font f, Rectangle r, Color c, Color fond, F.TextFormatFlags o) { F.TextRenderer.DrawText(dc, Langue.T(s), f, r, c, fond, o); }
        internal static Size MeasureText(string s, Font f) { return F.TextRenderer.MeasureText(Langue.T(s), f); }
        internal static Size MeasureText(string s, Font f, Size t) { return F.TextRenderer.MeasureText(Langue.T(s), f, t); }
        internal static Size MeasureText(string s, Font f, Size t, F.TextFormatFlags o) { return F.TextRenderer.MeasureText(Langue.T(s), f, t, o); }
        internal static Size MeasureText(IDeviceContext dc, string s, Font f) { return F.TextRenderer.MeasureText(dc, Langue.T(s), f); }
        internal static Size MeasureText(IDeviceContext dc, string s, Font f, Size t) { return F.TextRenderer.MeasureText(dc, Langue.T(s), f, t); }
        internal static Size MeasureText(IDeviceContext dc, string s, Font f, Size t, F.TextFormatFlags o) { return F.TextRenderer.MeasureText(dc, Langue.T(s), f, t, o); }
    }

    internal static class MessageBox
    {
        internal static F.DialogResult Show(string t) { return F.MessageBox.Show(Langue.T(t)); }
        internal static F.DialogResult Show(string t, string titre) { return F.MessageBox.Show(Langue.T(t), Langue.T(titre)); }
        internal static F.DialogResult Show(string t, string titre, F.MessageBoxButtons b) { return F.MessageBox.Show(Langue.T(t), Langue.T(titre), b); }
        internal static F.DialogResult Show(string t, string titre, F.MessageBoxButtons b, F.MessageBoxIcon i) { return F.MessageBox.Show(Langue.T(t), Langue.T(titre), b, i); }
        internal static F.DialogResult Show(string t, string titre, F.MessageBoxButtons b, F.MessageBoxIcon i, F.MessageBoxDefaultButton d) { return F.MessageBox.Show(Langue.T(t), Langue.T(titre), b, i, d); }
        internal static F.DialogResult Show(F.IWin32Window w, string t) { return F.MessageBox.Show(w, Langue.T(t)); }
        internal static F.DialogResult Show(F.IWin32Window w, string t, string titre) { return F.MessageBox.Show(w, Langue.T(t), Langue.T(titre)); }
        internal static F.DialogResult Show(F.IWin32Window w, string t, string titre, F.MessageBoxButtons b) { return F.MessageBox.Show(w, Langue.T(t), Langue.T(titre), b); }
        internal static F.DialogResult Show(F.IWin32Window w, string t, string titre, F.MessageBoxButtons b, F.MessageBoxIcon i) { return F.MessageBox.Show(w, Langue.T(t), Langue.T(titre), b, i); }
        internal static F.DialogResult Show(F.IWin32Window w, string t, string titre, F.MessageBoxButtons b, F.MessageBoxIcon i, F.MessageBoxDefaultButton d) { return F.MessageBox.Show(w, Langue.T(t), Langue.T(titre), b, i, d); }
    }

    /// <summary>Un bilan copié part dans la langue que le joueur a lue. Une commande ou une clé n'a pas d'entrée : elle ne change pas.</summary>
    internal static class Clipboard
    {
        internal static void SetText(string s) { F.Clipboard.SetText(Langue.T(s)); }
        internal static void SetImage(Image i) { F.Clipboard.SetImage(i); }
        internal static void SetFileDropList(System.Collections.Specialized.StringCollection l) { F.Clipboard.SetFileDropList(l); }
        internal static string GetText() { return F.Clipboard.GetText(); }
        internal static bool ContainsText() { return F.Clipboard.ContainsText(); }
    }

    internal class ToolTip : F.ToolTip
    {
        public ToolTip() { }
        public ToolTip(System.ComponentModel.IContainer c) : base(c) { }
        public new void SetToolTip(F.Control c, string s) { base.SetToolTip(c, Langue.T(s)); }
        public new void Show(string s, F.IWin32Window w) { base.Show(Langue.T(s), w); }
        public new void Show(string s, F.IWin32Window w, int duree) { base.Show(Langue.T(s), w, duree); }
        public new void Show(string s, F.IWin32Window w, Point p) { base.Show(Langue.T(s), w, p); }
        public new void Show(string s, F.IWin32Window w, Point p, int duree) { base.Show(Langue.T(s), w, p, duree); }
        public new void Show(string s, F.IWin32Window w, int x, int y) { base.Show(Langue.T(s), w, x, y); }
        public new void Show(string s, F.IWin32Window w, int x, int y, int duree) { base.Show(Langue.T(s), w, x, y, duree); }
    }

    /// <summary>Une zone de saisie garde ce que l'utilisateur tape ; seule une zone en lecture seule est traduite.</summary>
    internal class TextBox : F.TextBox
    {
        public override string Text { get { return base.Text; } set { base.Text = ReadOnly ? Langue.T(value) : value; } }
        public override string PlaceholderText { get { return base.PlaceholderText; } set { base.PlaceholderText = Langue.T(value); } }
        public new void AppendText(string s) { base.AppendText(ReadOnly ? Langue.T(s) : s); }
    }

    internal class RichTextBox : F.RichTextBox
    {
        public override string Text { get { return base.Text; } set { base.Text = ReadOnly ? Langue.T(value) : value; } }
        public override string SelectedText { get { return base.SelectedText; } set { base.SelectedText = ReadOnly ? Langue.T(value) : value; } }
        public new void AppendText(string s) { base.AppendText(ReadOnly ? Langue.T(s) : s); }
    }

    /// <summary>Traduit à l'ouverture : les éléments sont souvent ajoutés ou renommés juste avant.</summary>
    internal class ContextMenuStrip : F.ContextMenuStrip
    {
        public ContextMenuStrip() { }
        public ContextMenuStrip(System.ComponentModel.IContainer c) : base(c) { }
        protected override void OnOpening(System.ComponentModel.CancelEventArgs e) { base.OnOpening(e); LangueMachine.Menu(Items); }
    }

    /// <summary>
    /// Les cellules sont dessinées par Windows : le texte est remplacé au moment où WinForms l'envoie à la liste. Le code,
    /// les tris et les comparaisons gardent donc le texte français.
    /// </summary>
    internal class ListView : F.ListView
    {
        private const int InsereLigne = 0x104D, PoseLigne = 0x104C, PoseTexte = 0x1074, TexteFourni = 1;
        private static readonly int Decalage = IntPtr.Size == 8 ? 24 : 20;

        protected override void WndProc(ref F.Message m)
        {
            if (!Langue.Traduite || m.Msg != InsereLigne && m.Msg != PoseLigne && m.Msg != PoseTexte || m.LParam == IntPtr.Zero) { base.WndProc(ref m); return; }
            IntPtr texte = Marshal.ReadIntPtr(m.LParam, Decalage);
            bool fourni = m.Msg == PoseTexte || (Marshal.ReadInt32(m.LParam) & TexteFourni) != 0;
            // -1 (LPSTR_TEXTCALLBACK) : Windows demandera le texte plus tard, ce n'est pas une adresse.
            string fr = !fourni || texte == IntPtr.Zero || texte == new IntPtr(-1) ? null : Marshal.PtrToStringUni(texte), en = Langue.T(fr);
            if (fr == null || en == fr) { base.WndProc(ref m); return; }
            IntPtr copie = Marshal.StringToHGlobalUni(en);
            try { Marshal.WriteIntPtr(m.LParam, Decalage, copie); base.WndProc(ref m); }
            finally { Marshal.WriteIntPtr(m.LParam, Decalage, texte); Marshal.FreeHGlobal(copie); }
        }
    }
}
