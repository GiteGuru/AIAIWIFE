#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;

namespace AIAIWIFE.Desktop
{
    internal static class UniWindowControllerNative
    {
        private const string Library = "LibUniWinC";
        private const int AlphaMode = 1;

        public static bool AttachTransparentWindow(IntPtr window)
        {
            // The desktop player is deliberately started inactive, so attach its known HWND explicitly.
            if (!AttachWindowHandle(window) || !IsActive())
                return false;
            SetTransparentType(AlphaMode);
            SetTransparent(true);
            SetBorderless(true);
            SetClickThrough(true);
            return true;
        }

        [DllImport(Library)]
        private static extern bool AttachWindowHandle(IntPtr window);

        [DllImport(Library)]
        private static extern bool IsActive();

        [DllImport(Library)]
        private static extern void SetTransparentType(int type);

        [DllImport(Library)]
        private static extern void SetTransparent([MarshalAs(UnmanagedType.U1)] bool enabled);

        [DllImport(Library)]
        private static extern void SetBorderless([MarshalAs(UnmanagedType.U1)] bool enabled);

        [DllImport(Library)]
        public static extern void SetClickThrough([MarshalAs(UnmanagedType.U1)] bool enabled);

        [DllImport(Library)]
        public static extern void Update();

        [DllImport(Library)]
        public static extern bool DetachWindow();
    }
}
#endif
