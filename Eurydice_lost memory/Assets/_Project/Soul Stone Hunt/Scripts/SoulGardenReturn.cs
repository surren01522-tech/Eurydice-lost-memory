using Eurydice.Gameplay.Player;
using UnityEngine;

namespace Eurydice.Gameplay.Progression
{
    public sealed class SoulGardenReturn : MonoBehaviour
    {
        [SerializeField] private Transform arrival;

        private void OnTriggerEnter(Collider other)
        {
            var player = other.GetComponentInParent<EurydicePlayerController>();
            if (player == null || arrival == null) return;
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.SetPositionAndRotation(arrival.position, arrival.rotation);
            controller.enabled = true;
        }
    }
}
