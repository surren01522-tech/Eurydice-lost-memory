using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using Eurydice.Gameplay.UI;

namespace Eurydice.Gameplay.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CinemachineCamera), typeof(CinemachineThirdPersonFollow))]
    public sealed class PlayerCameraZoom : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float minDistance = 2f;
        [SerializeField, Min(0.1f)] private float maxDistance = 7f;
        [SerializeField, Min(0f)] private float distancePerNotch = 0.45f;
        [SerializeField, Min(0.01f)] private float smoothTime = 0.12f;

        private CinemachineCamera virtualCamera;
        private CinemachineThirdPersonFollow follow;
        private float goal;
        private float velocity;

        private void OnEnable()
        {
            virtualCamera = GetComponent<CinemachineCamera>();
            follow = GetComponent<CinemachineThirdPersonFollow>();
            goal = follow.CameraDistance;
            velocity = 0f;
        }

        private void Update()
        {
            if (GameOverlay.IsPaused || !CinemachineCore.IsLive(virtualCamera))
                return;

            Mouse mouse = Mouse.current;
            float scroll = mouse == null ? 0f : mouse.scroll.ReadValue().y;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (InputSystem.settings.scrollDeltaBehavior == InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange)
                scroll /= 120f;
#endif
            if (Mathf.Abs(scroll) > 0.001f)
            {
                Transform target = virtualCamera.Target.TrackingTarget;
                PlayerInput player = target != null ? target.GetComponentInParent<PlayerInput>() : null;
                if (player == null || player.inputIsActive)
                    goal = Mathf.Clamp(goal - scroll * distancePerNotch, minDistance, Mathf.Max(minDistance, maxDistance));
            }

            follow.CameraDistance = Mathf.SmoothDamp(follow.CameraDistance, goal, ref velocity, smoothTime);
        }
    }
}
