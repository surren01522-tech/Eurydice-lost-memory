using Eurydice.Gameplay.Player;
using UnityEngine;
using Eurydice.Gameplay.UI;

namespace Eurydice.Gameplay.Interaction
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EurydiceInputReader))]
    public sealed class PlayerInteractor : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float radius = 2f;
        [SerializeField] private LayerMask interactionLayers = ~0;
        [SerializeField, Min(0f)] private float interactionAnimationDuration = 0.65f;

        private readonly Collider[] _hits = new Collider[16];
        private EurydiceInputReader _input;
        private EurydicePlayerController _controller;

        private void Awake()
        {
            _input = GetComponent<EurydiceInputReader>();
            _controller = GetComponent<EurydicePlayerController>();
        }

        private void Update()
        {
            if (GameOverlay.IsPaused || !_input.InteractPressedThisFrame)
            {
                return;
            }

            IInteractable closest = FindClosestInteractable();
            if (closest == null)
            {
                return;
            }

            closest.Interact();
            float duration = closest.InteractionAnimationDuration > 0f
                ? closest.InteractionAnimationDuration
                : interactionAnimationDuration;
            _controller?.PlayInteraction(closest.InteractionAnimationState, duration);
        }

        public IInteractable FindClosestInteractable()
        {
            int count = Physics.OverlapSphereNonAlloc(transform.position, radius, _hits, interactionLayers, QueryTriggerInteraction.Collide);
            IInteractable closest = null;
            float closestDistance = float.PositiveInfinity;

            for (int i = 0; i < count; i++)
            {
                IInteractable candidate = _hits[i].GetComponentInParent<IInteractable>();
                if (candidate == null || !candidate.CanInteract)
                {
                    continue;
                }

                // Unity only supports Collider.ClosestPoint on convex mesh colliders.
                Collider hit = _hits[i];
                Vector3 point = hit is MeshCollider mesh && !mesh.convex
                    ? hit.bounds.ClosestPoint(transform.position)
                    : hit.ClosestPoint(transform.position);
                float distance = (point - transform.position).sqrMagnitude;
                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closest = candidate;
                }
            }

            return closest;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}
