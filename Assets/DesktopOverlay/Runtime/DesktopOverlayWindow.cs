using System;
using UnityEngine;

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System.Collections;
using System.Runtime.InteropServices;
#endif

namespace AIAIWIFE.Desktop
{
    [DisallowMultipleComponent]
    public sealed class DesktopOverlayWindow : MonoBehaviour
    {
        public const int WindowWidth = 624;
        public const int WindowHeight = 720;

        [SerializeField] private Camera overlayCamera;
        [SerializeField] private DesktopAvatarHitZones avatarHitZones;
        [SerializeField] private Animator avatarAnimator;

        public RectInt ClientArea { get; private set; }
        public RectInt MonitorArea { get; private set; }
        public RectInt WorkArea { get; private set; }
        public int FloorY => WorkArea.yMax;
        private DesktopAvatarDrag drag;
        public bool IsHolding => drag?.IsHolding == true;

        public event Action<Vector2Int> GrabStarted;
        public event Action<Vector2Int, bool> GrabEnded;
        public event Action<Vector3, DesktopWindowEdge?> AvatarDropped;

        public void SetAvatarSupport(Transform support) => drag?.SetSupport(support);

        public bool TryGetPointOnPlane(Vector2Int desktopPixel, Plane plane, out Vector3 position)
        {
            position = default;
            if (!TryGetRay(desktopPixel, out var ray) || !plane.Raycast(ray, out float distance))
                return false;
            position = ray.GetPoint(distance);
            return true;
        }

        private bool TryGetRay(Vector2Int desktopPixel, out Ray ray) =>
            DesktopCoordinates.TryGetRay(overlayCamera, ClientArea, desktopPixel,
                new Vector2Int(Screen.width, Screen.height), out ray);

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private const int ExtendedStyle = -20;
        private const long NoActivate = 0x08000000;
        private const long AppWindow = 0x00040000;
        private const long Topmost = 0x00000008;
        private const uint NoSize = 0x0001;
        private const uint NoMove = 0x0002;
        private const uint NoActivatePosition = 0x0010;
        private const uint FrameChanged = 0x0020;
        private const uint ShowWindow = 0x0040;
        private const int WorkAreaMargin = 24;
        private static readonly IntPtr TopmostWindow = new(-1);
        private static readonly int Blink = Animator.StringToHash("Face.Blink");
        private IntPtr playerWindow;
        private IntPtr selectedMonitor;
        private WindowsDesktopPointer pointer;
        private Vector2Int lastCursor;
        private float refreshMonitorAt;
        private bool diagnostics;
        private bool pluginAttached;
        private bool clickThrough = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
        private static void ConfigureEarlyWindow()
        {
            IntPtr window = FindPlayerWindow();
            if (window != IntPtr.Zero)
                ApplyNonActivatingStyle(window);
        }

        private IEnumerator Start()
        {
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;

            float deadline = Time.realtimeSinceStartup + 5f;
            while ((playerWindow = FindPlayerWindow()) == IntPtr.Zero && Time.realtimeSinceStartup < deadline)
                yield return null;

            if (playerWindow == IntPtr.Zero || overlayCamera == null || avatarHitZones == null)
            {
                Debug.LogError("Desktop Overlay could not initialize the Windows player window.");
                Application.Quit(1);
                yield break;
            }

            drag = new DesktopAvatarDrag(avatarHitZones.transform, avatarAnimator);
            ApplyNonActivatingStyle(playerWindow);
            pluginAttached = UniWindowControllerNative.AttachTransparentWindow(playerWindow);
            if (!pluginAttached)
            {
                Debug.LogError("UniWindowController could not attach to the overlay window.");
                Application.Quit(1);
                yield break;
            }
            ApplyNonActivatingStyle(playerWindow);
            SetWindowText(playerWindow, Application.productName);
            selectedMonitor = WindowsDesktopGeometry.FindMonitor(playerWindow);
            PlaceInWorkArea(playerWindow);
            diagnostics = Array.IndexOf(Environment.GetCommandLineArgs(), "-aiaiwife-input-diagnostics") >= 0;
            try
            {
                pointer = new WindowsDesktopPointer(playerWindow);
            }
            catch (InvalidOperationException exception)
            {
                // Leave the window passive if Windows will not attach its input handler.
                Debug.LogError(exception.Message);
            }
            if (pointer == null)
                yield break;
            Debug.Log($"Desktop Overlay initialized ({SystemInfo.graphicsDeviceType}, {Screen.width} × {Screen.height}).");
        }

        private void LateUpdate()
        {
            if (pointer == null)
                return;

            UniWindowControllerNative.Update();
            if (Time.unscaledTime >= refreshMonitorAt)
            {
                RefreshMonitor();
                if ((ApplyNonActivatingStyle(playerWindow) & Topmost) == 0)
                    SetWindowPos(playerWindow, TopmostWindow, 0, 0, 0, 0, NoSize | NoMove | NoActivatePosition);
                refreshMonitorAt = Time.unscaledTime + 0.25f;
            }

            if (!WindowsDesktopGeometry.TryReadClientArea(playerWindow, out var client)
                || !WindowsDesktopPointer.TryGetPosition(out var cursor))
            {
                ClientArea = default;
                EndGrab(lastCursor, true, "desktop unavailable");
                SetClickThrough(true);
                return;
            }

            ClientArea = client;
            lastCursor = cursor;
            while (pointer.TryDequeue(out var item))
            {
                if (item.Type == WindowsDesktopPointer.EventType.Pressed)
                {
                    if (!IsHolding && TryHitAvatar(item.Position, out var hit))
                        drag.Press(item.Position, hit, overlayCamera.transform.forward);
                }
                else
                {
                    bool cancelled = item.Type == WindowsDesktopPointer.EventType.Cancelled;
                    EndGrab(item.Position, cancelled, cancelled ? "cancel message" : "button-up message");
                }
            }

            // The overlay stays unfocused; Windows may deliver button-up to a different window.
            if (IsHolding)
            {
                if (WindowsDesktopPointer.PrimaryButtonIsDown())
                    MoveGrab(cursor);
                else
                    EndGrab(cursor, false, "physical button released");
            }

            SetClickThrough(!IsHolding && !TryHitAvatar(cursor, out _));
        }

        private void SetClickThrough(bool enabled)
        {
            if (clickThrough == enabled)
                return;
            UniWindowControllerNative.SetClickThrough(enabled);
            clickThrough = enabled;
            if (diagnostics)
                Debug.Log($"Desktop pointer pass-through: {enabled} at {lastCursor}.");
        }

        private bool TryHitAvatar(Vector2Int pixel, out Vector3 hit)
        {
            hit = default;
            return ClientArea.Contains(pixel) && TryGetRay(pixel, out var ray)
                && avatarHitZones.TryGetHit(ray, overlayCamera.farClipPlane, out hit);
        }

        private void MoveGrab(Vector2Int position)
        {
            if (!TryGetRay(position, out var ray) || !drag.Move(position, ray, overlayCamera))
                return;

            if (diagnostics)
                Debug.Log($"Desktop drag started at {position}.");
            GrabStarted?.Invoke(position);
        }

        private void EndGrab(Vector2Int position, bool cancelled, string reason)
        {
            if (!IsHolding)
                return;
            if (!cancelled)
                MoveGrab(position);

            bool wasDragging = drag.IsDragging;
            Vector3 avatarPosition = drag.Position;
            drag.End();
            if (diagnostics)
                Debug.Log($"Desktop grab ended at {position}: {reason}; dragged={wasDragging}; avatar={avatarPosition}.");

            if (wasDragging)
            {
                if (!cancelled)
                {
                    Vector3 feet = overlayCamera.WorldToViewportPoint(avatarPosition);
                    var desktopFeet = new Vector2Int(
                        ClientArea.xMin + Mathf.Min(ClientArea.width - 1, Mathf.FloorToInt(feet.x * ClientArea.width)),
                        ClientArea.yMin + Mathf.Min(ClientArea.height - 1, Mathf.FloorToInt((1f - feet.y) * ClientArea.height)));
                    AvatarDropped?.Invoke(avatarPosition, WindowsDesktopEdges.FindTopEdge(playerWindow, desktopFeet, WorkArea));
                }
                GrabEnded?.Invoke(position, cancelled);
            }
            else if (!cancelled && avatarAnimator != null)
            {
                int face = avatarAnimator.GetLayerIndex("Face");
                if (face >= 0 && avatarAnimator.HasState(face, Blink))
                    avatarAnimator.Play(Blink, face, 0f);
            }
        }

        private void OnDisable()
        {
            EndGrab(lastCursor, true, "overlay disabled");
            SetClickThrough(true);
        }

        private void OnDestroy()
        {
            pointer?.Dispose();
            EndGrab(lastCursor, true, "overlay closed");
            if (pluginAttached)
                UniWindowControllerNative.DetachWindow();
        }

        private static IntPtr FindPlayerWindow()
        {
            uint process = GetCurrentProcessId();
            IntPtr window = IntPtr.Zero;
            while ((window = FindWindowEx(IntPtr.Zero, window, "UnityWndClass", null)) != IntPtr.Zero)
            {
                GetWindowThreadProcessId(window, out uint owner);
                if (owner == process)
                    return window;
            }
            return IntPtr.Zero;
        }

        private static long ApplyNonActivatingStyle(IntPtr window)
        {
            long current = GetWindowLongPtr(window, ExtendedStyle).ToInt64();
            long requested = current | NoActivate | AppWindow;
            if (current != requested)
                SetWindowLongPtr(window, ExtendedStyle, new IntPtr(requested));
            return requested;
        }

        private void RefreshMonitor()
        {
            using var dpi = WindowsDesktopGeometry.PhysicalPixelContext();
            if (!WindowsDesktopGeometry.TryReadMonitor(selectedMonitor, out var monitor, out var work))
            {
                selectedMonitor = WindowsDesktopGeometry.FindMonitor(playerWindow);
                WindowsDesktopGeometry.TryReadMonitor(selectedMonitor, out monitor, out work);
            }
            MonitorArea = monitor;
            WorkArea = work;
        }

        private void PlaceInWorkArea(IntPtr window)
        {
            RefreshMonitor();
            using var dpi = WindowsDesktopGeometry.PhysicalPixelContext();
            uint flags = NoActivatePosition | FrameChanged | ShowWindow;
            if (WorkArea.width <= 0 || WorkArea.height <= 0)
            {
                SetWindowPos(window, TopmostWindow, 0, 0, 0, 0, flags | NoMove | NoSize);
                return;
            }

            float scale = Mathf.Min(1f, (WorkArea.width - WorkAreaMargin) / (float)WindowWidth,
                (WorkArea.height - WorkAreaMargin) / (float)WindowHeight);
            int width = Mathf.Max(1, Mathf.RoundToInt(WindowWidth * scale));
            int height = Mathf.Max(1, Mathf.RoundToInt(WindowHeight * scale));
            int x = Math.Max(WorkArea.xMin, WorkArea.xMax - width - WorkAreaMargin);
            int y = Math.Max(WorkArea.yMin, WorkArea.yMax - height - WorkAreaMargin);
            if (!SetWindowPos(window, TopmostWindow, x, y, width, height, flags))
                Debug.LogWarning($"Desktop Overlay could not position the player window ({Marshal.GetLastWin32Error()}).");
        }

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentProcessId();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string title);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool SetWindowText(IntPtr window, string title);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        private static extern IntPtr GetWindowLongPtr(IntPtr window, int index);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        private static extern IntPtr SetWindowLongPtr(IntPtr window, int index, IntPtr value);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

#endif
    }
}
