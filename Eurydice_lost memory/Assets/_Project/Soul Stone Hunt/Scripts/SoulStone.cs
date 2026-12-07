using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eurydice.Gameplay.Progression
{
    [RequireComponent(typeof(MemoryFragment))]
    public sealed class SoulStone : MonoBehaviour
    {
        [SerializeField] private Transform crystal;
        [SerializeField] private GameObject glimmer;
        [SerializeField] private ParticleSystem awakening;
        [SerializeField] private ParticleSystem pickupEffect;
        [SerializeField, Min(1f)] private float clueDistance = 6.5f;
        [SerializeField, Min(.5f)] private float revealDistance = 3.5f;
        private Transform searcher;
        private bool greeted;
        private Vector3 restScale;
        private MemoryFragment fragment;
        private Vector3 restPosition;
        private Quaternion restRotation;
        private float phase;
        public bool Collected => fragment != null && fragment.IsCollected;

        private void Awake()
        {
            fragment = GetComponent<MemoryFragment>();
            ObjectiveBeacon.Attach(transform, crystal.position, true);
            restPosition = crystal.localPosition;
            restRotation = crystal.localRotation;
            restScale = crystal.localScale;
            phase = Mathf.Repeat(transform.position.x * .7f + transform.position.z, 6.28f);
        }

        internal void Reveal(ChapterProgress progress, Transform player)
        {
            searcher = player;
            GetComponent<MemoryFragment>().SetProgress(progress);
            gameObject.SetActive(true);
        }

        private void OnEnable() => UpdateVisibility();

        private void UpdateVisibility()
        {
            float distance = searcher != null ? Vector3.Distance(searcher.position, transform.position) : 0f;
            float cueRange = Mathf.Max(clueDistance, revealDistance + 1f);
            bool cue = distance < cueRange + (glimmer.activeSelf ? .3f : 0f);
            if (glimmer.activeSelf != cue) glimmer.SetActive(cue);
            float amount = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(revealDistance + 1f - distance));
            bool visible = amount > .001f;
            if (crystal.gameObject.activeSelf != visible) crystal.gameObject.SetActive(visible);
            if (visible) crystal.localScale = restScale * amount;
            if (distance <= revealDistance && !greeted)
            {
                greeted = true;
                awakening.Play(true);
                CampaignPresentation.For(gameObject.scene)?.RevealStone(crystal.position);
            }
        }

        private void Update()
        {
            UpdateVisibility();
            if (!crystal.gameObject.activeSelf) return;
            float wave = Time.time * 1.8f + phase;
            crystal.localPosition = restPosition + Vector3.up * (.07f * Mathf.Sin(wave));
            crystal.localRotation = restRotation * Quaternion.Euler(0f, Time.time * 30f, 0f);
        }

        public void PlayPickupEffect()
        {
            CampaignPresentation.For(gameObject.scene)?.GatherStone(crystal.position);
            if (!pickupEffect) return;
            var burst = Instantiate(pickupEffect, crystal.position, Quaternion.identity);
            if (burst.gameObject.scene != gameObject.scene)
                SceneManager.MoveGameObjectToScene(burst.gameObject, gameObject.scene);
        }
    }
}
