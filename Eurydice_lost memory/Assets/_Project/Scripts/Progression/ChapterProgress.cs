using System;
using System.Collections.Generic;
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

        [Tooltip("이 챕터를 완료하면 로비에서 다음 포탈이 열립니다. 독립 씬은 0입니다.")]
        [SerializeField, Range(0, ChapterSequence.ChapterCount)] private int campaignChapter;
        private HashSet<Brazier> huntLights;
        private EchoWindCircuit echoCircuit;

        internal void RequireEchoCircuit(EchoWindCircuit circuit) => echoCircuit = circuit;
        internal void EchoProgressChanged() => EvaluateProgress();

        public int CampaignChapter => campaignChapter;
        public int CollectedMemoryFragments { get; private set; }
        public int RequiredMemoryFragments => requiredMemoryFragments;
        public int RequiredBraziers => requiredBraziers;
        public int LitBraziers { get; private set; }
        public bool IsComplete { get; private set; }
        public bool IsLightingTally { get; private set; }

        public event Action ProgressChanged;
        public event Action ChapterCompleted;

        internal void IncludeHuntLight(Brazier light)
        {
            huntLights ??= new HashSet<Brazier>();
            huntLights.Add(light);
        }

        internal void LightBrazier(Brazier source)
        {
            if (huntLights == null || huntLights.Contains(source)) LightBrazier();
        }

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
            if (IsLightingTally || IsComplete || (echoCircuit != null && !echoCircuit.Finished) || CollectedMemoryFragments < requiredMemoryFragments || LitBraziers < requiredBraziers)
            {
                return;
            }

            IsComplete = true;
            if (campaignChapter > 0) ChapterSequence.Complete(campaignChapter);
            ChapterCompleted?.Invoke();
            onChapterCompleted?.Invoke();
        }
    }
}
