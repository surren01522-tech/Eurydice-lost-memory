using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace Eurydice.Gameplay.Progression
{
    [DisallowMultipleComponent]
    public sealed class ChapterProgress : MonoBehaviour
    {
        [SerializeField, Min(0)] private int requiredMemoryFragments;
        [SerializeField, Min(0)] private int requiredBraziers;
        [SerializeField] private UnityEvent onChapterCompleted;

        public int CollectedMemoryFragments { get; private set; }
        public int RequiredMemoryFragments => requiredMemoryFragments;
        public int RequiredBraziers => requiredBraziers;
        public int LitBraziers { get; private set; }
        public bool IsComplete { get; private set; }
        public bool IsLightingTally { get; private set; }

        public event Action ProgressChanged;
        public event Action ChapterCompleted;

        internal void ConfigureHuntGoals(int stones, int lights)
        {
            requiredMemoryFragments = stones;
            requiredBraziers = lights;
        }

        internal static ChapterProgress ForScene(Scene scene)
        {
            foreach (var tracker in FindObjectsByType<ChapterProgress>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (tracker.gameObject.scene == scene) return tracker;
            }

            var host = new GameObject("Scene Lighting Counter");
            SceneManager.MoveGameObjectToScene(host, scene);
            var tally = host.AddComponent<ChapterProgress>();
            tally.IsLightingTally = true;
            return tally;
        }

        internal void RegisterLight()
        {
            if (!IsLightingTally) return;
            requiredBraziers++;
            ProgressChanged?.Invoke();
        }

        internal void UnregisterLight(bool counted)
        {
            if (!IsLightingTally) return;
            requiredBraziers--;
            if (counted) LitBraziers--;
            ProgressChanged?.Invoke();
        }

        public void CollectMemoryFragment()
        {
            CollectedMemoryFragments++;
            EvaluateProgress();
        }

        public void LightBrazier()
        {
            LitBraziers++;
            EvaluateProgress();
        }

        private void EvaluateProgress()
        {
            ProgressChanged?.Invoke();
            if (IsLightingTally || IsComplete || CollectedMemoryFragments < requiredMemoryFragments || LitBraziers < requiredBraziers)
            {
                return;
            }

            IsComplete = true;
            ChapterCompleted?.Invoke();
            onChapterCompleted?.Invoke();
        }
    }
}
