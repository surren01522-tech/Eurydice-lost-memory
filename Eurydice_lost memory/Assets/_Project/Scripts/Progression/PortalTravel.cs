using System;
using System.Collections.Generic;
using Eurydice.Gameplay.Environment;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Eurydice.Gameplay.Progression
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class PortalTravel : MonoBehaviour
    {
        [SerializeField] private string destinationScene;
        [Tooltip("로비에서 연결되는 챕터 번호. 일반 이동 및 귀환 포탈은 0입니다.")]
        [SerializeField, Range(0, ChapterSequence.ChapterCount)] private int campaignDestination;
        [SerializeField] private string destinationLabel;
        [SerializeField] private string destinationArrival;
        [SerializeField, Min(0f)] private float fadeSeconds = 0.25f;

        private static bool transitionInProgress;
        public static bool IsTransitioning => transitionInProgress;
        private static readonly List<PortalTravel> Active = new();
        private BoxCollider entrance;
        private float nextLockedCue;

        public string DestinationLabel => destinationLabel;
        public string DestinationScene => destinationScene;
        public int ChapterDestination => campaignDestination;
        public bool IsChapterEntrance => campaignDestination > 0;
        public bool CanEnter => !IsChapterEntrance || ChapterSequence.CanEnter(campaignDestination);
        public string LockedHint => $"{campaignDestination - 1}챕터를 완료하면 열립니다";

        private void OnEnable()
        {
            entrance = GetComponent<BoxCollider>();
            Active.Add(this);
            if (campaignDestination > 0) ChapterSequence.Changed += RefreshSurface;
        }

        private void OnDisable()
        {
            Active.Remove(this);
            ChapterSequence.Changed -= RefreshSurface;
        }

        private void RefreshSurface() => GetComponentInChildren<StylizedPortalSurface>()?.Apply();

        public static PortalTravel Nearby(Transform player, float range)
        {
            PortalTravel result = null;
            float nearest = range * range;
            foreach (var portal in Active)
            {
                if (portal.gameObject.scene != player.gameObject.scene || !portal.entrance.enabled) continue;
                float distance = (portal.entrance.ClosestPoint(player.position) - player.position).sqrMagnitude;
                if (distance > nearest) continue;
                nearest = distance;
                result = portal;
            }
            return result;
        }

        private void Reset() => GetComponent<BoxCollider>().isTrigger = true;

        private void OnTriggerEnter(Collider other)
        {
            var player = other.GetComponentInParent<PlayerInput>();
            if (player == null || transitionInProgress || !player.inputIsActive)
                return;

            var presentation = CampaignPresentation.For(gameObject.scene);
            if (!CanEnter)
            {
                if (Time.unscaledTime >= nextLockedCue)
                {
                    presentation?.LockedPortal(player.transform.position);
                    nextLockedCue = Time.unscaledTime + 1.2f;
                }
                return;
            }
            string scenePath = CampaignLayout.PortalDestination(destinationScene);
            if (!Application.CanStreamedLevelBeLoaded(scenePath))
            {
                Debug.LogError($"Portal scene is missing from the build scene list: {scenePath}", this);
                return;
            }

            presentation?.Depart(player.transform.position, fadeSeconds);
            TravelAsync(player, scenePath, destinationArrival, fadeSeconds);
        }

        private static async void TravelAsync(PlayerInput player, string scenePath, string arrivalId, float seconds)
        {
            transitionInProgress = true;
            GameObject overlay = null;
            try
            {
                player.DeactivateInput();
                overlay = new GameObject("Portal Transition", typeof(Canvas), typeof(CanvasGroup));
                DontDestroyOnLoad(overlay);
                Canvas canvas = overlay.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = short.MaxValue;
                CanvasGroup group = overlay.GetComponent<CanvasGroup>();

                var backdrop = new GameObject("Black Backdrop", typeof(RectTransform), typeof(Image));
                backdrop.transform.SetParent(overlay.transform, false);
                RectTransform rect = (RectTransform)backdrop.transform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
                backdrop.GetComponent<Image>().color = Color.black;

                await FadeAsync(group, 0f, 1f, seconds);
                await SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Single);

                Scene scene = SceneManager.GetActiveScene();
                player = null;
                foreach (var candidate in FindObjectsByType<PlayerInput>(FindObjectsSortMode.None))
                {
                    if (candidate.gameObject.scene != scene)
                        continue;
                    player = candidate;
                    break;
                }

                if (player != null)
                {
                    player.DeactivateInput();
                    PlacePlayer(player, scene, arrivalId);
                    CampaignPresentation.For(scene)?.Arrive(player.transform.position);
                }

                await FadeAsync(group, 1f, 0f, seconds);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
            finally
            {
                if (overlay != null)
                    Destroy(overlay);
                if (player != null)
                    player.ActivateInput();
                transitionInProgress = false;
            }
        }

        private static void PlacePlayer(PlayerInput player, Scene scene, string arrivalId)
        {
            if (string.IsNullOrEmpty(arrivalId)) return;
            foreach (var point in FindObjectsByType<PortalArrival>(FindObjectsSortMode.None))
            {
                if (point.gameObject.scene != scene || point.ArrivalId != arrivalId)
                    continue;

                var controller = player.GetComponent<CharacterController>();
                bool restoreController = controller != null && controller.enabled;
                if (restoreController)
                    controller.enabled = false;
                player.transform.SetPositionAndRotation(point.transform.position, point.transform.rotation);
                if (restoreController)
                    controller.enabled = true;
                return;
            }

            Debug.LogWarning($"No portal arrival '{arrivalId}' in {scene.name}; using the scene's spawn.");
        }

        private static async Awaitable FadeAsync(CanvasGroup group, float from, float to, float seconds)
        {
            group.alpha = from;
            for (float elapsed = 0f; elapsed < seconds;)
            {
                await Awaitable.NextFrameAsync();
                if (group == null)
                    return;
                elapsed += Time.unscaledDeltaTime;
                group.alpha = Mathf.Lerp(from, to, elapsed / seconds);
            }
            group.alpha = to;
        }
    }
}
