using System;
using System.Runtime.InteropServices;

namespace BTOptimizer
{
    /// <summary>
    /// Mouvements bruts de la souris (WM_INPUT), avant l'accélération de Windows. Une fenêtre d'ONYX n'écoute que
    /// lorsqu'elle est au premier plan : aucun contact avec un jeu.
    /// </summary>
    internal static class SourisBrute
    {
        public const int Message = 0x00FF;   // WM_INPUT
        private const uint RID_INPUT = 0x10000003;
        private const int RIDEV_REMOVE = 0x00000001;

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWINPUTDEVICE { public ushort UsagePage; public ushort Usage; public int Flags; public IntPtr Target; }

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWINPUTHEADER { public int Type; public int Size; public IntPtr Device; public IntPtr WParam; }

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWMOUSE { public ushort Flags; public uint Boutons; public uint BoutonsBruts; public int X; public int Y; public uint Extra; }

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWINPUT { public RAWINPUTHEADER Entete; public RAWMOUSE Souris; }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] d, uint n, uint taille);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetRawInputData(IntPtr brut, uint commande, out RAWINPUT donnees, ref uint taille, uint tailleEntete);

        public static bool Ecoute(IntPtr fenetre, bool oui)
        {
            var d = new RAWINPUTDEVICE[1];
            d[0].UsagePage = 0x01; d[0].Usage = 0x02;   // souris
            d[0].Flags = oui ? 0 : RIDEV_REMOVE;        // 0 : seulement quand cette fenêtre est au premier plan
            d[0].Target = oui ? fenetre : IntPtr.Zero;
            return RegisterRawInputDevices(d, 1, (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE)));
        }

        /// <summary>Déplacement et clic gauche d'un message WM_INPUT ; faux s'il ne vient pas d'une vraie souris.</summary>
        public static bool Lit(IntPtr brut, out int dx, out int dy, out bool clicGauche)
        {
            RAWINPUT r;
            uint taille = (uint)Marshal.SizeOf(typeof(RAWINPUT));
            uint lu = GetRawInputData(brut, RID_INPUT, out r, ref taille, (uint)Marshal.SizeOf(typeof(RAWINPUTHEADER)));
            dx = r.Souris.X; dy = r.Souris.Y; clicGauche = (r.Souris.Boutons & 1) != 0;
            // Flags & 1 : position absolue (tablette, bureau à distance), sans rapport avec un déplacement.
            return lu != uint.MaxValue && lu > 0 && r.Entete.Type == 0 && (r.Souris.Flags & 1) == 0;
        }
    }
}
