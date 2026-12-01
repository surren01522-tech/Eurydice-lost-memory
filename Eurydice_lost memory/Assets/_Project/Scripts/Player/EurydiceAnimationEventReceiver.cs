using UnityEngine;
using Eurydice.Gameplay.UI;

namespace Eurydice.Gameplay.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public sealed class EurydiceAnimationEventReceiver : MonoBehaviour
    {
        [Header("Footstep Audio")]
        [SerializeField] private AudioClip landingAudioClip;
        [SerializeField] private AudioClip[] footstepAudioClips = System.Array.Empty<AudioClip>();
        [SerializeField, Range(0f, 1f)] private float footstepAudioVolume = 0.5f;

        private CharacterController _characterController;

        private void Awake()
        {
            _characterController = GetComponent<CharacterController>();
        }

        // Crafting Mecanim clips use a separate event name for each foot.
        private void FootL(AnimationEvent step) => OnFootstep(step);
        private void FootR(AnimationEvent step) => OnFootstep(step);

        // Animation Event receiver used by the existing Starter Assets clips.
        private void OnFootstep(AnimationEvent animationEvent)
        {
            if (animationEvent.animatorClipInfo.weight <= 0.5f || footstepAudioClips.Length == 0)
            {
                return;
            }

            AudioClip clip = footstepAudioClips[Random.Range(0, footstepAudioClips.Length)];
            if (clip != null)
            {
                AudioSource.PlayClipAtPoint(clip, AudioPosition(), footstepAudioVolume * GamePreferences.EffectsVolume);
            }
        }

        private void OnLand(AnimationEvent animationEvent)
        {
            if (animationEvent.animatorClipInfo.weight > 0.5f && landingAudioClip != null)
            {
                AudioSource.PlayClipAtPoint(landingAudioClip, AudioPosition(), footstepAudioVolume * GamePreferences.EffectsVolume);
            }
        }

        private Vector3 AudioPosition()
        {
            return transform.TransformPoint(_characterController.center);
        }
    }
}
