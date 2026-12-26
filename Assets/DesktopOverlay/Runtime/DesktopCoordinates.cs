using UnityEngine;

namespace AIAIWIFE.Desktop
{
    public static class DesktopCoordinates
    {
        public static Vector2 DesktopToUnityPixels(RectInt clientArea, Vector2Int desktopPixel, Vector2Int renderSize)
        {
            Vector2Int clientPixel = desktopPixel - clientArea.position;
            return new Vector2(
                (clientPixel.x + 0.5f) * renderSize.x / clientArea.width,
                (clientArea.height - clientPixel.y - 0.5f) * renderSize.y / clientArea.height);
        }

        public static bool TryGetRay(Camera camera, RectInt clientArea, Vector2Int desktopPixel,
            Vector2Int renderSize, out Ray ray)
        {
            ray = default;
            if (camera == null || clientArea.width <= 0 || clientArea.height <= 0
                || renderSize.x <= 0 || renderSize.y <= 0)
                return false;

            ray = camera.ScreenPointToRay(DesktopToUnityPixels(clientArea, desktopPixel, renderSize));
            return true;
        }
    }
}
