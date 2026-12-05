using UnityEngine;
using Eurydice.Gameplay.Player;

namespace Eurydice.Gameplay
{
    // The perimeter handles walking and flight. Recover from a missed landing or a teleport below the level.
    public sealed class StageFallRecovery : MonoBehaviour
    {
        public float recoveryHeight;
        public Vector3 safeSpawn;
        private EurydicePlayerController player;
        private CharacterController controller;
        private Vector3 lastLanding;
        private float nextSample;

        private void OnEnable() => lastLanding = safeSpawn;

        private static readonly Vector3[] landingOffsets = { Vector3.left, Vector3.right, Vector3.forward, Vector3.back };

        private static bool IsStableLanding(Vector3 point)
        {
            foreach (var offset in landingOffsets)
                if (!Physics.Raycast(point + offset * .55f + Vector3.up * .45f, Vector3.down, out var hit,
                        .9f, ~0, QueryTriggerInteraction.Ignore) || hit.normal.y < .65f) return false;
            return true;
        }

        private void LateUpdate()
        {
            if (!player)
            {
                if (Time.unscaledTime < nextSample) return;
                nextSample = Time.unscaledTime + .25f;
                player = FindFirstObjectByType<EurydicePlayerController>();
                if (!player) return;
                controller = player.GetComponent<CharacterController>();
            }
            if (!controller || !controller.enabled) return;
            Vector3 position = player.transform.position;
            bool belowLedge = position.y < lastLanding.y - 5f &&
                !Physics.Raycast(position + Vector3.up, Vector3.down, 80f, ~0, QueryTriggerInteraction.Ignore);
            if (position.y < recoveryHeight || belowLedge)
            {
                controller.enabled = false;
                player.transform.position = lastLanding;
                controller.enabled = true;
                Physics.SyncTransforms();
                return;
            }
            if (Time.unscaledTime < nextSample || !controller.isGrounded) return;
            nextSample = Time.unscaledTime + .25f;
            if (Physics.Raycast(position + Vector3.up * .35f, Vector3.down, out var hit, 1f,
                    ~0, QueryTriggerInteraction.Ignore) && hit.normal.y > .8f && IsStableLanding(hit.point))
                lastLanding = position + Vector3.up * .12f;
        }
    }
}
