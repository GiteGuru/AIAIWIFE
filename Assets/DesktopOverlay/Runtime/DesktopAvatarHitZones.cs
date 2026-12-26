using UnityEngine;

namespace AIAIWIFE.Desktop
{
    [DisallowMultipleComponent]
    public sealed class DesktopAvatarHitZones : MonoBehaviour
    {
        [SerializeField] private Collider[] hitZones;

        public bool TryGetHit(Ray ray, float distance, out Vector3 point)
        {
            point = default;
            bool found = false;
            // Animator updates the bone transforms before this frame's pointer query.
            Physics.SyncTransforms();
            foreach (Collider zone in hitZones)
            {
                if (zone != null && zone.enabled && zone.gameObject.activeInHierarchy
                    && zone.Raycast(ray, out RaycastHit hit, distance))
                {
                    point = hit.point;
                    distance = hit.distance;
                    found = true;
                }
            }
            return found;
        }
    }
}
