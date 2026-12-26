using UnityEngine;

namespace AIAIWIFE.Desktop
{
    internal sealed class DesktopAvatarDrag
    {
        private const int DragThresholdPixels = 5;
        private static readonly int Pickup = Animator.StringToHash("Body.Drag pickup");
        private static readonly int Sway = Animator.StringToHash("Body.Drag sway");
        private static readonly int Idle = Animator.StringToHash("Body.Idle breathing");
        private readonly Transform root;
        private readonly Transform homeParent;
        private readonly Animator animator;
        private readonly int body;
        private Vector2Int pressPixel;
        private Vector3 localAnchor;
        private Plane dragPlane;
        private Transform support;
        private bool pickupPlaying;

        public bool IsHolding { get; private set; }
        public bool IsDragging { get; private set; }
        public Vector3 Position => root.position;

        public DesktopAvatarDrag(Transform root, Animator animator)
        {
            this.root = root;
            homeParent = root.parent;
            this.animator = animator;
            body = animator != null ? animator.GetLayerIndex("Body") : -1;
        }

        public void SetSupport(Transform value)
        {
            if (IsDragging)
                return;

            support = value;
            root.SetParent(support != null ? support : homeParent, true);
        }

        public void Press(Vector2Int pixel, Vector3 hit, Vector3 cameraForward)
        {
            pressPixel = pixel;
            localAnchor = root.InverseTransformPoint(hit);
            dragPlane = new Plane(cameraForward, hit);
            IsHolding = true;
        }

        public bool Move(Vector2Int pixel, Ray ray, Camera camera)
        {
            if (!IsHolding || !dragPlane.Raycast(ray, out float distance))
                return false;

            bool started = !IsDragging;
            if (started)
            {
                if (((Vector2)(pixel - pressPixel)).sqrMagnitude < DragThresholdPixels * DragThresholdPixels)
                    return false;

                IsDragging = true;
                if (support != null)
                {
                    root.SetParent(homeParent, true);
                    support = null;
                }
                pickupPlaying = PlayBody(Pickup);
                if (!pickupPlaying)
                    PlayBody(Sway);
            }
            else if (pickupPlaying)
            {
                AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(body);
                if (state.fullPathHash == Pickup && state.normalizedTime >= 1f)
                {
                    animator.CrossFadeInFixedTime(Sway, 0.1f, body);
                    pickupPlaying = false;
                }
            }

            Vector3 target = ray.GetPoint(distance) - root.TransformVector(localAnchor);
            Vector3 viewport = camera.WorldToViewportPoint(target);
            viewport.x = Mathf.Clamp01(viewport.x);
            viewport.y = Mathf.Clamp01(viewport.y);
            root.position = camera.ViewportToWorldPoint(viewport);
            return started;
        }

        public void End()
        {
            if (IsDragging && body >= 0 && animator.HasState(body, Idle))
                animator.CrossFadeInFixedTime(Idle, 0.12f, body);
            IsHolding = false;
            IsDragging = false;
            pickupPlaying = false;
        }

        private bool PlayBody(int state)
        {
            if (body < 0 || !animator.HasState(body, state))
                return false;
            animator.Play(state, body, 0f);
            return true;
        }
    }
}
