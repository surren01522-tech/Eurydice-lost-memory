using UnityEngine;
using System.Linq;
using Eurydice.Gameplay.Player;

namespace Eurydice.Gameplay.Progression
{
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(ChapterProgress))]
    public sealed class SoulStoneHunt : MonoBehaviour
    {
        [SerializeField] private string title = "영혼석의 정원";
        public string Title => title;
        private SoulStoneSearchArea[] areas;
        private ChapterProgress progress;

        private void Awake()
        {
            progress = GetComponent<ChapterProgress>();
            areas = GetComponentsInChildren<SoulStoneSearchArea>();
            var random = new System.Random();
            var player = FindObjectsByType<EurydicePlayerController>(FindObjectsSortMode.None)
                .FirstOrDefault(candidate => candidate.gameObject.scene == gameObject.scene);
            int stones = 0;
            int lights = 0;
            foreach (var area in areas)
            {
                area.Prepare(progress, player != null ? player.transform : null, random);
                stones += area.StoneGoal;
                lights += area.LightGoal;
            }
            progress.ConfigureHuntGoals(stones, lights);
        }

        private void OnEnable()
        {
            progress.ProgressChanged += UncoverStones;
            UncoverStones();
        }

        private void OnDisable() => progress.ProgressChanged -= UncoverStones;

        private void UncoverStones()
        {
            foreach (var area in areas) area.UncoverLitStones();
        }

        public SoulStoneSearchArea NearestArea(Vector3 position)
        {
            SoulStoneSearchArea nearest = null;
            float best = float.PositiveInfinity;
            foreach (var area in areas)
            {
                float distance = (area.transform.position - position).sqrMagnitude;
                if (distance <= area.HintRadius * area.HintRadius && distance < best)
                {
                    nearest = area;
                    best = distance;
                }
            }
            return nearest;
        }
    }
}
