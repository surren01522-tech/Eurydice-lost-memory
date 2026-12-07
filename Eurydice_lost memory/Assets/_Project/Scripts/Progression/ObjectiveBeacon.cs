using UnityEngine;
using UnityEngine.Rendering;

namespace Eurydice.Gameplay.Progression
{
    internal static class ObjectiveBeacon
    {
        private static readonly int Stone = Shader.PropertyToID("_Stone");
        private static Mesh quad;
        private static Material material;

        public static GameObject Attach(Transform owner, Vector3 origin, bool isStone)
        {
            if (!owner.gameObject.scene.name.EndsWith("Large", System.StringComparison.Ordinal)) return null;
            if (!material) material = Resources.Load<Material>("Objective Beacon");
            if (!material) return null;
            if (!quad)
            {
                quad = new Mesh { name = "Objective marker quad" };
                quad.vertices = new[] {
                    Vector3.zero, Vector3.right, Vector3.up, new Vector3(1,1,0),
                    Vector3.forward, new Vector3(1,0,1), new Vector3(0,1,1), Vector3.one
                };
                quad.triangles = new[] { 0, 2, 1, 1, 2, 3, 4, 6, 5, 5, 6, 7 };
                quad.bounds = new Bounds(Vector3.up * 20f, new Vector3(6f, 41f, 6f));
                quad.UploadMeshData(true);
            }
            var host = new GameObject(isStone ? "Soul stone beacon" : "Candle beacon");
            host.transform.position = origin;
            host.transform.SetParent(owner, true);
            host.AddComponent<MeshFilter>().sharedMesh = quad;
            var renderer = host.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.allowOcclusionWhenDynamic = false;
            var properties = new MaterialPropertyBlock();
            properties.SetFloat(Stone, isStone ? 1f : 0f);
            renderer.SetPropertyBlock(properties);
            return host;
        }
    }
}
