#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace AIAIWIFE.Desktop
{
    internal sealed class WindowsDesktopPointer : IDisposable
    {
        internal enum EventType { Pressed, Released, Cancelled }

        internal readonly struct PointerEvent
        {
            public readonly EventType Type;
            public readonly Vector2Int Position;

            public PointerEvent(EventType type, Vector2Int position)
            {
                Type = type;
                Position = position;
            }
        }

        private const uint MouseActivate = 0x0021;
        private const uint CancelMode = 0x001F;
        private const uint NonClientDestroy = 0x0082;
        private const uint LeftDown = 0x0201;
        private const uint LeftUp = 0x0202;
        private const uint LeftDoubleClick = 0x0203;
        private const uint CaptureChanged = 0x0215;
        private const int NoActivate = 3;
        private const int LeftButton = 1;
        private const int RightButton = 2;
        private const int SwapButtons = 23;
        private static readonly UIntPtr SubclassId = new(1u);
        private static readonly SubclassProc Callback = HandleMessage;
        private readonly Queue<PointerEvent> events = new();
        private readonly IntPtr window;
        private GCHandle self;
        private bool attached;

        public WindowsDesktopPointer(IntPtr window)
        {
            this.window = window;
            self = GCHandle.Alloc(this);
            var reference = new UIntPtr(unchecked((ulong)GCHandle.ToIntPtr(self).ToInt64()));
            attached = SetWindowSubclass(window, Callback, SubclassId, reference);
            if (!attached)
            {
                self.Free();
                throw new InvalidOperationException("The overlay mouse handler could not attach to the player window.");
            }
        }

        public bool TryDequeue(out PointerEvent item) => events.TryDequeue(out item);

        public static bool TryGetPosition(out Vector2Int pixel)
        {
            bool found = GetPhysicalCursorPos(out WindowsDesktopGeometry.Point point);
            pixel = new Vector2Int(point.X, point.Y);
            return found;
        }

        public static bool PrimaryButtonIsDown()
        {
            int button = GetSystemMetrics(SwapButtons) != 0 ? RightButton : LeftButton;
            return (GetAsyncKeyState(button) & 0x8000) != 0;
        }

        public void Dispose()
        {
            if (attached)
            {
                RemoveWindowSubclass(window, Callback, SubclassId);
                attached = false;
            }
            if (self.IsAllocated)
                self.Free();
        }

        [AOT.MonoPInvokeCallback(typeof(SubclassProc))]
        private static IntPtr HandleMessage(IntPtr window, uint message, UIntPtr wParam, IntPtr lParam,
            UIntPtr id, UIntPtr reference)
        {
            var handle = GCHandle.FromIntPtr(new IntPtr(unchecked((long)reference.ToUInt64())));
            var receiver = (WindowsDesktopPointer)handle.Target;
            switch (message)
            {
                case MouseActivate:
                    return new IntPtr(NoActivate);
                case LeftDown:
                case LeftDoubleClick:
                    if (TryGetPosition(out var pressed))
                        receiver.events.Enqueue(new PointerEvent(EventType.Pressed, pressed));
                    return IntPtr.Zero;
                case LeftUp:
                    TryGetPosition(out var released);
                    receiver.events.Enqueue(new PointerEvent(EventType.Released, released));
                    return IntPtr.Zero;
                case CancelMode:
                case CaptureChanged:
                    TryGetPosition(out var cancelled);
                    receiver.events.Enqueue(new PointerEvent(EventType.Cancelled, cancelled));
                    break;
                case NonClientDestroy:
                    RemoveWindowSubclass(window, Callback, SubclassId);
                    receiver.attached = false;
                    break;
            }
            return DefSubclassProc(window, message, wParam, lParam);
        }

        private delegate IntPtr SubclassProc(IntPtr window, uint message, UIntPtr wParam, IntPtr lParam,
            UIntPtr id, UIntPtr reference);

        [DllImport("comctl32.dll")]
        private static extern bool SetWindowSubclass(IntPtr window, SubclassProc callback, UIntPtr id, UIntPtr reference);

        [DllImport("comctl32.dll")]
        private static extern bool RemoveWindowSubclass(IntPtr window, SubclassProc callback, UIntPtr id);

        [DllImport("comctl32.dll")]
        private static extern IntPtr DefSubclassProc(IntPtr window, uint message, UIntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool GetPhysicalCursorPos(out WindowsDesktopGeometry.Point point);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int key);
    }
}
#endif
