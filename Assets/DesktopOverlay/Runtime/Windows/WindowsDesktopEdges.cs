using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace AIAIWIFE.Desktop
{
    public readonly struct DesktopWindowEdge
    {
        public readonly IntPtr Window;
        public readonly int Left;
        public readonly int Right;
        public readonly int Y;

        internal DesktopWindowEdge(IntPtr window, RectInt bounds)
        {
            Window = window;
            Left = bounds.xMin;
            Right = bounds.xMax;
            Y = bounds.yMin;
        }
    }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    internal static class WindowsDesktopEdges
    {
        private const int EdgeTolerance = 24;
        private const int ExtendedFrameBounds = 9;
        private const int Cloaked = 14;
        private static readonly EnumWindowCallback Visit = VisitWindow;

        public static DesktopWindowEdge? FindTopEdge(IntPtr overlay, Vector2Int feet, RectInt workArea)
        {
            if (!workArea.Contains(feet))
                return null;

            var search = new EdgeSearch { Overlay = overlay, Shell = GetShellWindow(), Feet = feet, Work = workArea };
            GCHandle context = GCHandle.Alloc(search);
            try
            {
                using var dpi = WindowsDesktopGeometry.PhysicalPixelContext();
                EnumWindows(Visit, GCHandle.ToIntPtr(context));
                return search.Edge;
            }
            finally { context.Free(); }
        }

        [AOT.MonoPInvokeCallback(typeof(EnumWindowCallback))]
        private static bool VisitWindow(IntPtr window, IntPtr context)
        {
            var search = (EdgeSearch)GCHandle.FromIntPtr(context).Target;
            if (window == search.Overlay || window == search.Shell || !IsWindowVisible(window) || IsIconic(window)
                || (DwmGetWindowAttribute(window, Cloaked, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
                || DwmGetWindowAttribute(window, ExtendedFrameBounds, out Frame frame, Marshal.SizeOf<Frame>()) != 0)
                return true;

            var bounds = new RectInt(frame.Left, frame.Top, frame.Right - frame.Left, frame.Bottom - frame.Top);
            if (search.Feet.x < bounds.xMin || search.Feet.x >= bounds.xMax || bounds.height <= 0)
                return true;

            bool nearTop = bounds.yMin >= search.Work.yMin && bounds.yMin < search.Work.yMax
                && Mathf.Abs(bounds.yMin - search.Feet.y) <= EdgeTolerance;
            if (nearTop && !search.FramesAbove.Exists(frameAbove =>
                bounds.yMin >= frameAbove.yMin && bounds.yMin < frameAbove.yMax))
                search.Edge = new DesktopWindowEdge(window, bounds);

            if (bounds.Contains(search.Feet) || search.Edge.HasValue)
                return false;

            // A window above the pointer can obscure the tops of windows behind it.
            search.FramesAbove.Add(bounds);
            return true;
        }

        private sealed class EdgeSearch
        {
            public IntPtr Overlay, Shell;
            public Vector2Int Feet;
            public RectInt Work;
            public readonly List<RectInt> FramesAbove = new();
            public DesktopWindowEdge? Edge;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Frame { public int Left, Top, Right, Bottom; }
        private delegate bool EnumWindowCallback(IntPtr window, IntPtr context);

        [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowCallback callback, IntPtr context);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out Frame value, int size);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);
    }
#endif
}
