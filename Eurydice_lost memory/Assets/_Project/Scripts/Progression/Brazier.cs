using Eurydice.Gameplay.Interaction;
using UnityEngine;
using UnityEngine.Events;

namespace Eurydice.Gameplay.Progression
{
    [DisallowMultipleComponent]
    public sealed class Brazier : MonoBehaviour, IInteractable
    {
        [SerializeField] private ChapterProgress progress;
        [SerializeField] private GameObject unlitVisual;
        [SerializeField] private GameObject litVisual;
        [SerializeField] private bool allowExtinguish;
        [SerializeField] private UnityEvent onLit;
        [SerializeField] private string interactionAnimationState = "LightBrazier";
        [SerializeField, Min(0f)] private float interactionAnimationDuration = 1.2f;

        public bool IsLit { get; private set; }
        private bool countedForProgress;
        public bool HasBeenLit => countedForProgress;

        public bool CanInteract => !IsLit || allowExtinguish;
        public string InteractionAnimationState => interactionAnimationState;
        public float InteractionAnimationDuration => interactionAnimationDuration;

        private void Awake()
        {
            if (progress == null) progress = ChapterProgress.ForScene(gameObject.scene);
            progress.RegisterLight();
            ApplyVisualState();
        }

        private void OnDestroy()
        {
            if (progress != null) progress.UnregisterLight(countedForProgress);
        }

        void IInteractable.Interact(PlayerInteractor actor)
        {
            if (!CanInteract) return;
            Interact();
            actor.PlayInteraction(InteractionAnimationState, InteractionAnimationDuration);
        }

        public void Interact()
        {
            if (!CanInteract)
            {
                return;
            }

            IsLit = !IsLit;
            ApplyVisualState();
            if (!IsLit)
                return;

            if (gameObject.scene.name.EndsWith("Large", System.StringComparison.Ordinal))
                LocalMoonHaze.Wick(litVisual);
            CampaignPresentation.For(gameObject.scene)?.LightWick(litVisual != null
                ? litVisual.transform.position : transform.position + Vector3.up * .7f);
            if (!countedForProgress && progress != null)
            {
                countedForProgress = true;
                progress.LightBrazier(this);
            }
            onLit?.Invoke();
        }

        private void ApplyVisualState()
        {
            if (unlitVisual != null) unlitVisual.SetActive(!IsLit);
            if (litVisual != null) litVisual.SetActive(IsLit);
        }
    }
}
