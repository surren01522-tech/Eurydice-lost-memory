using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Eurydice.Gameplay
{
    internal static class LocalMoonHaze
    {
        internal static void Prepare(Scene scene, int chapter)
        {
            // The volume stops at the first opaque surface, including when the camera enters it.
            foreach (var camera in Camera.allCameras)
                if (camera.gameObject.scene == scene && camera.CompareTag("MainCamera"))
                    camera.GetUniversalAdditionalCameraData().requiresDepthTexture = true;
            string marker = chapter == 2 ? "01 Fallen Arch Keystone" : chapter == 3 ? "Echo masonry passage" : null;
            if (marker == null) return;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var node in root.GetComponentsInChildren<Transform>(true))
                    if (node.name == marker)
                    {
                        Vector3 middle = node.position + Vector3.up * 2.5f;
                        if (chapter == 3)
                        {
                            Vector3 piers = Vector3.zero;
                            int count = 0;
                            foreach (Transform child in node)
                                if (child.name == "Sheared Bridge Pier") { piers += child.position; count++; }
                            if (count < 2) continue;
                            middle = piers / count + Vector3.up * 2.5f;
                        }
                        Create(node, "Moon shaft", middle, Quaternion.Euler(15, 0, -24),
                            new Vector3(2.2f, 8, 2.6f), new Vector4(.28f,.47f,.79f,.28f));
                        return;
                    }
        }

        internal static void Wick(GameObject lit)
        {
            if (!lit || lit.transform.Find("Wick mist")) return;
            var light = lit.GetComponentInChildren<Light>();
            Vector3 wick = light ? light.transform.position : lit.transform.position;
            Create(lit.transform, "Wick mist", wick + Vector3.up * .31f, Quaternion.Euler(0,0,-9),
                new Vector3(1.12f,1.75f,1.12f), new Vector4(1.25f,.63f,.19f,.42f));
        }

        private static void Create(Transform anchor, string name, Vector3 centre, Quaternion rotation,
            Vector3 span, Vector4 scatter)
        {
            var material = Resources.Load<Material>("Local Moon Haze");
            if (!material) return;
            var host = new GameObject(name);
            SceneManager.MoveGameObjectToScene(host, anchor.gameObject.scene);
            host.transform.SetPositionAndRotation(centre, rotation);
            host.transform.localScale = span;
            host.transform.SetParent(anchor, true);
            host.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var renderer = host.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var properties = new MaterialPropertyBlock();
            properties.SetVector("_Scatter", scatter);
            renderer.SetPropertyBlock(properties);
        }
    }
}
