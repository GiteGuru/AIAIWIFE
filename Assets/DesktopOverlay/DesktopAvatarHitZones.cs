using UnityEngine;

namespace AIAIWIFE.Desktop
{
    [DisallowMultipleComponent]
    public sealed class DesktopAvatarHitZones : MonoBehaviour
    {
        [SerializeField] private Collider[] hitZones;

        public bool Hit(Ray ray, float distance)
        {
            // Animator updates the bone transforms before this frame's pointer query.
            Physics.SyncTransforms();
            foreach (Collider zone in hitZones)
            {
                if (zone != null && zone.enabled && zone.gameObject.activeInHierarchy
                    && zone.Raycast(ray, out _, distance))
                    return true;
            }
            return false;
        }
    }
}
