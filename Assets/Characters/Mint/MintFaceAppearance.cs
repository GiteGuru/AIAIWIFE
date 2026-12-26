using UnityEngine;

namespace AIAIWIFE.Characters
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class MintFaceAppearance : MonoBehaviour
    {
        private static readonly int BlushProperty = Shader.PropertyToID("_MintBlush");
        private static readonly int JealousProperty = Shader.PropertyToID("_MintJealous");

        [SerializeField] private SkinnedMeshRenderer faceRenderer;
        [SerializeField, Range(0f, 1f)] private float blush;

        private MaterialPropertyBlock properties;
        private Mesh currentMesh;
        private int jealousIndex = -1;

        public float Blush
        {
            get => blush;
            set
            {
                blush = Mathf.Clamp01(value);
                ApplyAppearance();
            }
        }

        private void OnEnable() => ApplyAppearance();
        private void LateUpdate() => ApplyAppearance();
        private void OnDidApplyAnimationProperties() => ApplyAppearance();

        public void ApplyAppearance()
        {
            if (faceRenderer == null)
                return;

            Mesh mesh = faceRenderer.sharedMesh;
            if (mesh != currentMesh)
            {
                currentMesh = mesh;
                jealousIndex = -1;
                if (mesh != null)
                {
                    for (int index = 0; index < mesh.blendShapeCount; index++)
                    {
                        string name = mesh.GetBlendShapeName(index);
                        if (name == "Jealous" || name.EndsWith(".Jealous", System.StringComparison.Ordinal))
                        {
                            jealousIndex = index;
                            break;
                        }
                    }
                }
            }

            float jealous = jealousIndex < 0
                ? 0f
                : Mathf.Clamp01(faceRenderer.GetBlendShapeWeight(jealousIndex) / 100f);

            properties ??= new MaterialPropertyBlock();
            faceRenderer.GetPropertyBlock(properties);
            properties.SetFloat(BlushProperty, Mathf.Clamp01(blush));
            properties.SetFloat(JealousProperty, jealous);
            faceRenderer.SetPropertyBlock(properties);
        }
    }
}
