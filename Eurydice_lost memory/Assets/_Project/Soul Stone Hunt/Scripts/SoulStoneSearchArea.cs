using System;
using System.Linq;
using UnityEngine;

namespace Eurydice.Gameplay.Progression
{
    [DisallowMultipleComponent]
    public sealed class SoulStoneSearchArea : MonoBehaviour
    {
        [SerializeField] private string areaName;
        [Tooltip("이 등불과 같은 구역의 촛불을 켜면 영혼석이 하나씩 깨어납니다. 나머지 Brazier 자식은 촛불로 셉니다.")]
        [SerializeField] private Brazier lantern;
        [Tooltip("기존 씬의 촛불을 연결할 때 사용합니다. 비워 두면 자식 촛불을 사용합니다.")]
        [SerializeField] private Brazier[] linkedCandles = Array.Empty<Brazier>();
        [SerializeField, Min(1f)] private float hintRadius = 10f;
        private Brazier[] candles;
        private SoulStone[] spots;
        private ChapterProgress progress;
        private Transform searcher;
        public float HintRadius => hintRadius;
        public int Revealed { get; private set; }
        public int StoneGoal => Mathf.Min(candles.Length, spots.Length);
        public int LightGoal => candles.Length + (lantern != null ? 1 : 0);

        internal void Prepare(ChapterProgress tracker, Transform player, System.Random random)
        {
            progress = tracker;
            searcher = player;
            var candidates = linkedCandles != null && linkedCandles.Length > 0 ? linkedCandles : GetComponentsInChildren<Brazier>();
            candles = candidates.Where(light => light != null && light != lantern).Distinct().ToArray();
            foreach (var candle in candles) tracker.IncludeHuntLight(candle);
            if (lantern != null) tracker.IncludeHuntLight(lantern);
            spots = GetComponentsInChildren<SoulStone>(true);
            if (lantern == null || lantern.gameObject.scene != gameObject.scene || spots.Length < candles.Length)
                Debug.LogWarning("영혼석 구역의 등불과 은신처 수를 확인하세요.", this);
            foreach (var stone in spots) stone.gameObject.SetActive(false);
            for (int i = spots.Length - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (spots[i], spots[j]) = (spots[j], spots[i]);
            }
        }

        internal void UncoverLitStones()
        {
            if (lantern == null || !lantern.HasBeenLit) return;
            int eligible = Mathf.Min(spots.Length, candles.Count(candle => candle.HasBeenLit));
            while (Revealed < eligible) spots[Revealed++].Reveal(progress, searcher);
        }

        public string Hint()
        {
            if (linkedCandles != null && linkedCandles.Length > 0 && Revealed == 0)
            {
                int lit = candles.Count(candle => candle.HasBeenLit) + (lantern != null && lantern.HasBeenLit ? 1 : 0);
                return $"{areaName}  ·  이 구역의 촛불 {lit} / {LightGoal}";
            }
            if (lantern == null || !lantern.HasBeenLit) return areaName + "  ·  등불을 밝혀 보세요";
            if (Revealed == 0) return areaName + "  ·  촛불 하나가 영혼석 하나를 깨웁니다";
            int remaining = 0;
            for (int i = 0; i < Revealed; i++) if (!spots[i].Collected) remaining++;
            if (remaining > 0) return $"{areaName}  ·  이 근처에 깨어난 영혼석 {remaining}개";
            return Revealed < StoneGoal ? areaName + "  ·  남은 촛불을 찾아보세요" : areaName + "  ·  탐색 완료";
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(.35f, .88f, .80f, .42f);
            Gizmos.DrawWireSphere(transform.position, hintRadius);
        }
    }
}
