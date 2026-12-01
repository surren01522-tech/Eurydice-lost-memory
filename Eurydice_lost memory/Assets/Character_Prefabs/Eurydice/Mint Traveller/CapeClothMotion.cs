using UnityEngine;

namespace Eurydice.Art
{
    [RequireComponent(typeof(Cloth))]
    [DisallowMultipleComponent]
    public sealed class CapeClothMotion : MonoBehaviour
    {
        [SerializeField, HideInInspector] private Vector2Int gridSize;
        // PhysX can reorder mesh vertices when cooking the cloth.
        [SerializeField, HideInInspector] private int[] particlesInGridOrder;

        private Cloth fabric;
        private Vector3[] neutral, offsets;
        private float strength;

        private void Awake()
        {
            fabric = GetComponent<Cloth>();
            var skin = GetComponent<SkinnedMeshRenderer>();
            skin.forceRenderingOff = true;
            neutral = skin.sharedMesh.vertices;
            offsets = new Vector3[neutral.Length];
        }

        internal void ResetMotion()
        {
            if (!fabric) return;
            if (fabric.enabled && gameObject.activeInHierarchy) fabric.ClearTransformMotion();
            System.Array.Clear(offsets, 0, offsets.Length);
            strength = 0f;
        }

        internal void Step(Vector3 wind, float flutter, bool seated, float dt)
        {
            if (!isActiveAndEnabled || !fabric || !fabric.enabled)
            {
                strength = 0f;
                return;
            }

            fabric.externalAcceleration = wind;
            var particles = fabric.vertices;
            if (particles.Length != offsets.Length || particlesInGridOrder.Length != offsets.Length)
            {
                strength = 0f;
                return;
            }

            strength = Mathf.MoveTowards(strength, flutter, (flutter > strength ? 4.5f : 1.6f) * dt);
            float response = 1f - Mathf.Exp(-9f * dt);
            // Cloth particles include the transform scale. The visible mesh expects unscaled offsets.
            Vector3 scale = transform.lossyScale;
            Vector3 inverseScale = new Vector3(InverseScale(scale.x), InverseScale(scale.y), InverseScale(scale.z));
            for (int i = 0; i < offsets.Length; ++i)
            {
                Vector3 target = Vector3.Scale(particles[particlesInGridOrder[i]], inverseScale) - neutral[i];
                // Preserve the hanging silhouette while letting the hem travel sideways and behind.
                target.y *= .43f;
                target.z *= .69f;
                Vector3 travel = Vector3.Lerp(offsets[i], target, response);
                if (seated)
                {
                    // Let the sides flutter while the hem hangs behind the seat.
                    travel.y = Mathf.Max(travel.y, -.009f);
                    travel.z = Mathf.Min(travel.z, .005f);
                }
                offsets[i] = travel;
            }
        }

        private static float InverseScale(float scale) => Mathf.Abs(scale) > .0001f ? 1f / scale : 0f;

        internal struct SurfacePoint
        {
            public int index;
            public float across, down, freedom;
        }

        // The neckline and shoulder caps stay attached while the space between them can billow.
        internal SurfacePoint BindPoint(Vector2 uv)
        {
            float side = uv.x * 2f - 1f;
            float anchor = .135f + .195f * side * side;
            float length = Mathf.Clamp01(1f - uv.y);
            if (length <= anchor || gridSize.x < 2 || gridSize.y < 2) return default;
            float x = Mathf.Clamp01(uv.x) * (gridSize.x - 1);
            float y = length * (gridSize.y - 1);
            int col = Mathf.Min((int)x, gridSize.x - 2);
            int row = Mathf.Min((int)y, gridSize.y - 2);
            return new SurfacePoint {
                index = row * gridSize.x + col, across = x-col, down = y-row,
                freedom = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(anchor, anchor + .18f, length))
            };
        }

        internal Vector3 DisplacementAt(SurfacePoint point)
        {
            if (point.freedom <= 0f || strength <= 0f) return Vector3.zero;
            int i = point.index;
            int j = i + gridSize.x;
            Vector3 a = Vector3.LerpUnclamped(offsets[i], offsets[i+1], point.across);
            Vector3 b = Vector3.LerpUnclamped(offsets[j], offsets[j+1], point.across);
            return Vector3.LerpUnclamped(a, b, point.down) * (strength * point.freedom);
        }
    }
}

