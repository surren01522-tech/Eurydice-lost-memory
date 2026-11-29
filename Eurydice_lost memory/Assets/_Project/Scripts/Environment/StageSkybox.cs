using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
#endif

namespace Eurydice.Gameplay.Environment
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class StageSkybox : MonoBehaviour
    {
        private enum SkyboxNumber
        {
            [InspectorName("00 — Scene Default / Custom")] SceneDefaultOrCustom = 0,
            [InspectorName("01 — Midday")] Midday = 1,
            [InspectorName("02 — Evening")] Evening = 2,
            [InspectorName("03 — Midnight")] Midnight = 3,
            [InspectorName("04 — Sunset")] Sunset = 4,
            [InspectorName("05 — Daybreak")] Daybreak = 5
        }

        [Tooltip("활성 씬의 Scene 뷰에서 Tab을 누르면 다음 스카이박스로 전환됩니다.")]
        [SerializeField] private SkyboxNumber skyboxNumber;
        [Tooltip("Optional custom material for option 00.")]
        [SerializeField] private Material skyboxMaterial;

        [Header("Farland Skies Materials")]
        [SerializeField] private Material midday;
        [SerializeField] private Material evening;
        [SerializeField] private Material midnight;
        [SerializeField] private Material sunset;
        [SerializeField] private Material daybreak;

        private void OnEnable()
        {
            SceneManager.activeSceneChanged += OnActiveSceneChanged;
#if UNITY_EDITOR
            EditorSceneManager.activeSceneChangedInEditMode += OnActiveSceneChanged;
            RenderPipelineManager.beginCameraRendering += BeginPreview;
            RenderPipelineManager.endCameraRendering += EndPreview;
            SceneView.beforeSceneGui += OnSceneGUI;
            QueueRepaint();
#endif
            ApplyInPlayMode();
        }

        private void OnDisable()
        {
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
#if UNITY_EDITOR
            EditorSceneManager.activeSceneChangedInEditMode -= OnActiveSceneChanged;
            RenderPipelineManager.beginCameraRendering -= BeginPreview;
            RenderPipelineManager.endCameraRendering -= EndPreview;
            SceneView.beforeSceneGui -= OnSceneGUI;
            RestorePreview();
            QueueRepaint();
#endif
        }

        private void OnActiveSceneChanged(Scene previous, Scene current)
        {
            ApplyInPlayMode();
#if UNITY_EDITOR
            QueueRepaint();
#endif
        }

        private void ApplyInPlayMode()
        {
            if (!Application.IsPlaying(gameObject) || gameObject.scene != SceneManager.GetActiveScene())
                return;
            Material selected = SelectedMaterial;
            if (selected == null || RenderSettings.skybox == selected)
                return;

            RenderSettings.skybox = selected;
            DynamicGI.UpdateEnvironment();
        }

        private Material SelectedMaterial => skyboxNumber switch
        {
            SkyboxNumber.Midday => midday,
            SkyboxNumber.Evening => evening,
            SkyboxNumber.Midnight => midnight,
            SkyboxNumber.Sunset => sunset,
            SkyboxNumber.Daybreak => daybreak,
            _ => skyboxMaterial
        };

#if UNITY_EDITOR
        private static StageSkybox previewOwner;
        private Camera previewCamera;
        private Material previousSkybox;

        private bool CanPreview => !EditorApplication.isPlayingOrWillChangePlaymode
            && gameObject.scene == SceneManager.GetActiveScene()
            && StageUtility.GetCurrentStageHandle() == StageUtility.GetMainStageHandle();

        private void BeginPreview(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.SceneView && camera.cameraType != CameraType.Game) return;
            if (previewOwner != null || !CanPreview) return;
            Material selected = SelectedMaterial;
            if (selected == null || RenderSettings.skybox == selected) return;

            // Only override while drawing, so saving the scene preserves its authored default.
            previewOwner = this;
            previewCamera = camera;
            previousSkybox = RenderSettings.skybox;
            RenderSettings.skybox = selected;
        }

        private void EndPreview(ScriptableRenderContext context, Camera camera)
        {
            if (previewCamera == camera) RestorePreview();
        }

        private void RestorePreview()
        {
            if (previewOwner != this) return;
            RenderSettings.skybox = previousSkybox;
            previewOwner = null;
            previewCamera = null;
            previousSkybox = null;
        }

        private void OnSceneGUI(SceneView view)
        {
            Event e = Event.current;
            if (e.type != EventType.KeyDown || e.keyCode != KeyCode.Tab || e.modifiers != EventModifiers.None
                || !view.hasFocus || EditorGUIUtility.editingTextField || GUIUtility.hotControl != 0 || !CanPreview) return;

            Undo.RecordObject(this, "Change Stage Skybox");
            skyboxNumber = skyboxNumber == SkyboxNumber.Daybreak ? SkyboxNumber.SceneDefaultOrCustom : skyboxNumber + 1;
            PrefabUtility.RecordPrefabInstancePropertyModifications(this);
            e.Use();
            QueueRepaint();
        }

        private void OnValidate() => QueueRepaint();

        private static void QueueRepaint()
        {
            EditorApplication.delayCall -= RepaintViews;
            EditorApplication.delayCall += RepaintViews;
        }

        private static void RepaintViews()
        {
            EditorApplication.QueuePlayerLoopUpdate();
            SceneView.RepaintAll();
        }
#endif
    }
}
