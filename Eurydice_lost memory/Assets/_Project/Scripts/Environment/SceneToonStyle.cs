using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Eurydice.Gameplay.Environment
{
    [DisallowMultipleComponent]
    public sealed class SceneToonStyle : MonoBehaviour
    {
        [SerializeField] private Shader toonShader;

        private readonly Dictionary<Material, Material> convertedMaterials = new();
        private readonly Dictionary<Renderer, Material[]> originalMaterials = new();

        private void OnEnable()
        {
            if (toonShader == null)
                return;

            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer)
                        ApplyTo(renderer);
                }
            }
        }

        public void ApplyTo(Renderer renderer)
        {
            if (!isActiveAndEnabled || renderer == null || toonShader == null ||
                renderer.gameObject.scene != gameObject.scene || originalMaterials.ContainsKey(renderer))
                return;

            Material[] original = renderer.sharedMaterials;
            Material[] replacements = null;
            for (int i = 0; i < original.Length; i++)
            {
                Material source = original[i];
                if (!IsSupported(source))
                    continue;

                replacements ??= (Material[])original.Clone();
                if (!convertedMaterials.TryGetValue(source, out Material replacement))
                {
                    replacement = CreateVariant(source);
                    convertedMaterials.Add(source, replacement);
                }
                replacements[i] = replacement;
            }

            if (replacements == null)
                return;

            originalMaterials.Add(renderer, original);
            renderer.sharedMaterials = replacements;
        }

        private void OnDisable()
        {
            foreach (var entry in originalMaterials)
            {
                if (entry.Key == null)
                    continue;

                Material[] current = entry.Key.sharedMaterials;
                bool restored = false;
                for (int i = 0; i < current.Length && i < entry.Value.Length; i++)
                {
                    Material source = entry.Value[i];
                    if (source == null || !convertedMaterials.TryGetValue(source, out Material replacement) ||
                        current[i] != replacement)
                        continue;

                    current[i] = source;
                    restored = true;
                }
                if (restored)
                    entry.Key.sharedMaterials = current;
            }
            originalMaterials.Clear();

            foreach (var material in convertedMaterials.Values)
                Destroy(material);
            convertedMaterials.Clear();
        }

        private static bool IsSupported(Material source)
        {
            if (source == null || source.shader == null || source.renderQueue > (int)RenderQueue.GeometryLast)
                return false;

            return source.shader.name is "Universal Render Pipeline/Lit" or "Universal Render Pipeline/Simple Lit";
        }

        private Material CreateVariant(Material source)
        {
            var variant = new Material(toonShader)
            {
                name = source.name + " (Scene Toon)",
                hideFlags = HideFlags.DontSave
            };
            variant.SetColor("_BaseColor", source.GetColor("_BaseColor"));
            Texture baseMap = source.GetTexture("_BaseMap");
            if (baseMap != null)
                variant.SetTexture("_BaseMap", baseMap);
            variant.SetTextureScale("_BaseMap", source.GetTextureScale("_BaseMap"));
            variant.SetTextureOffset("_BaseMap", source.GetTextureOffset("_BaseMap"));
            variant.SetFloat("_Cull", source.GetFloat("_Cull"));
            variant.SetFloat("_Cutoff", source.GetFloat("_Cutoff"));
            variant.renderQueue = source.renderQueue;
            variant.SetOverrideTag("RenderType", source.GetTag("RenderType", false, "Opaque"));

            if (source.IsKeywordEnabled("_ALPHATEST_ON"))
            {
                variant.SetFloat("_AlphaClip", 1f);
                variant.EnableKeyword("_ALPHATEST_ON");
            }
            if (source.IsKeywordEnabled("_EMISSION"))
            {
                variant.SetColor("_EmissionColor", source.GetColor("_EmissionColor"));
                Texture emissionMap = source.GetTexture("_EmissionMap");
                if (emissionMap != null)
                    variant.SetTexture("_EmissionMap", emissionMap);
                variant.EnableKeyword("_EMISSION");
            }

            return variant;
        }
    }
}
