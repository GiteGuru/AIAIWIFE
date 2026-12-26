#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace AIAIWIFE.Desktop
{
    internal static class WindowsDesktopGeometry
    {
        private static readonly IntPtr PerMonitorAwareV2 = new(-4);
        private const uint NearestMonitor = 2;

        public static DpiScope PhysicalPixelContext() => new(SetThreadDpiAwarenessContext(PerMonitorAwareV2));

        public static IntPtr FindMonitor(IntPtr window) => MonitorFromWindow(window, NearestMonitor);

        public static bool TryReadMonitor(IntPtr monitor, out RectInt area, out RectInt workArea)
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            bool read = GetMonitorInfo(monitor, ref info);
            area = info.Monitor.ToRectInt();
            workArea = info.Work.ToRectInt();
            return read;
        }

        public static bool TryReadClientArea(IntPtr window, out RectInt area)
        {
            area = default;
            using var dpi = PhysicalPixelContext();
            if (!GetClientRect(window, out NativeRect client))
                return false;

            // Map both corners so the conversion also works with a DPI-virtualized Unity client.
            var topLeft = new Point { X = client.Left, Y = client.Top };
            var bottomRight = new Point { X = client.Right, Y = client.Bottom };
            if (!ClientToScreen(window, ref topLeft) || !ClientToScreen(window, ref bottomRight))
                return false;
            area = new RectInt(topLeft.X, topLeft.Y, bottomRight.X - topLeft.X, bottomRight.Y - topLeft.Y);
            return area.width > 0 && area.height > 0;
        }

        internal readonly struct DpiScope : IDisposable
        {
            private readonly IntPtr previous;

            public DpiScope(IntPtr previous) => this.previous = previous;

            public void Dispose()
            {
                if (previous != IntPtr.Zero)
                    SetThreadDpiAwarenessContext(previous);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct Point
        {
            public int X, Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left, Top, Right, Bottom;

            public RectInt ToRectInt() => new(Left, Top, Right - Left, Bottom - Top);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo
        {
            public int Size;
            public NativeRect Monitor;
            public NativeRect Work;
            public uint Flags;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr window, out NativeRect rectangle);

        [DllImport("user32.dll")]
        private static extern bool ClientToScreen(IntPtr window, ref Point point);
    }
}
#endif
