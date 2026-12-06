using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eurydice.Gameplay.Environment
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class StageSurfaceLighting : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float strength = 0.8f;
        private static readonly int SurfaceLight = Shader.PropertyToID("_EurydiceStageSurfaceLight");
        private static readonly int LowMist = Shader.PropertyToID("_EurydiceLowMist");
        private static StageSurfaceLighting owner;
        [SerializeField] private Texture2D pavingMask;
        [SerializeField] private Vector4 pavingWorldToUV;
        private static readonly int PavingMask = Shader.PropertyToID("_EurydicePavingMask");
        private static readonly int PavingUV = Shader.PropertyToID("_EurydicePavingUV");

        private void OnEnable()
        {
            SceneManager.activeSceneChanged += OnSceneChanged;
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.activeSceneChangedInEditMode += OnSceneChanged;
#endif
            Refresh();
        }

        private void OnDisable()
        {
            SceneManager.activeSceneChanged -= OnSceneChanged;
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.activeSceneChangedInEditMode -= OnSceneChanged;
#endif
            Release();
        }

        private void OnValidate() => Refresh();
        private void OnSceneChanged(Scene previous, Scene current) => Refresh();

        private void Refresh()
        {
            if (isActiveAndEnabled && gameObject.scene == SceneManager.GetActiveScene())
            {
                owner = this;
                Shader.SetGlobalFloat(SurfaceLight, strength);
                Color haze = RenderSettings.fogColor;
                if (QualitySettings.activeColorSpace == ColorSpace.Linear) haze = haze.linear;
                float density = RenderSettings.fog && RenderSettings.fogMode == FogMode.ExponentialSquared
                    ? RenderSettings.fogDensity : 0f;
                Shader.SetGlobalVector(LowMist, new Vector4(haze.r, haze.g, haze.b, density));
                Shader.SetGlobalTexture(PavingMask, pavingMask);
                Shader.SetGlobalVector(PavingUV, pavingMask ? pavingWorldToUV : Vector4.zero);
            }
            else Release();
        }

        private void Release()
        {
            if (owner != this) return;
            Shader.SetGlobalFloat(SurfaceLight, 0f);
            Shader.SetGlobalVector(LowMist, Vector4.zero);
            Shader.SetGlobalVector(PavingUV, Vector4.zero);
            Shader.SetGlobalTexture(PavingMask, null);
            owner = null;
        }
    }
}

