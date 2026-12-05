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
        [SerializeField, Min(0.1f)] private float minDistance = 3f;
        [SerializeField, Min(0.1f)] private float maxDistance = 32f;
        [SerializeField, Min(0f)] private float distancePerNotch = 0.45f;
        [SerializeField, Min(0.01f)] private float smoothTime = 0.12f;

        private CinemachineCamera virtualCamera;
        private CinemachineThirdPersonFollow follow;
        private Vector3 wideShoulder;
        private float wideArm;
        private bool capturedRig;
        private float goal;
        private float velocity;

        private void OnEnable()
        {
            virtualCamera = GetComponent<CinemachineCamera>();
            follow = GetComponent<CinemachineThirdPersonFollow>();
            if (!capturedRig)
            {
                wideShoulder = follow.ShoulderOffset;
                wideArm = follow.VerticalArmLength;
                capturedRig = true;
            }
            goal = Mathf.Clamp(follow.CameraDistance, minDistance, Mathf.Max(minDistance, maxDistance));
            ApplyFraming(goal);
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
            ApplyFraming(follow.CameraDistance);
        }

        private void ApplyFraming(float distance)
        {
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(minDistance, 14f, distance));
            // At portrait distance the pivot sits at chest height and tracks the centre line.
            follow.ShoulderOffset = Vector3.Lerp(new Vector3(0f, -0.32f, 0f), wideShoulder, blend);
            follow.VerticalArmLength = Mathf.Lerp(0.06f, wideArm, blend);
        }
    }
}
