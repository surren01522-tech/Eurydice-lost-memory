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
        [SerializeField] private ParticleSystem discoveryEffect;
        [SerializeField] private bool landingStone;
        private ParticleSystem trail;
        private Transform takeoff;
        private int chapter;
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
            chapter = tracker.CampaignChapter;
            if (discoveryEffect && spots.Length > 0)
            {
                var start = lantern.transform.position;
                // Keep a consistent destination and let either candle be found first.
                spots = spots.OrderByDescending(s => (s.transform.position - start).sqrMagnitude).ToArray();
                if (landingStone) PlaceOnLanding();
                if (chapter == 2) trail = CreateCue(spots[0].transform.position + Vector3.up * .9f);
                return;
            }
            for (int i = spots.Length - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (spots[i], spots[j]) = (spots[j], spots[i]);
            }
        }

        private void PlaceOnLanding()
        {
            var highlands = gameObject.scene.GetRootGameObjects().FirstOrDefault(root => root.name == gameObject.scene.name + " Relief" || root.name == "Highland Routes");
            if (!highlands) return;
            var landing = highlands.GetComponentsInChildren<MeshCollider>().Where(c => c.name == "Landing meadow")
                .OrderBy(c => (c.bounds.center - lantern.transform.position).sqrMagnitude).FirstOrDefault();
            if (!landing) return;
            var ray = new Ray(landing.bounds.center + Vector3.up * 20f, Vector3.down);
            if (!landing.Raycast(ray, out var hit, 50f)) return;
            spots[0].transform.position = hit.point + Vector3.up * .03f;
            takeoff = landing.transform.parent.Find("Terraced ascent");
        }

        private ParticleSystem CreateCue(Vector3 at)
        {
            var cue = Instantiate(discoveryEffect, at, Quaternion.identity, transform);
            cue.name = "Discovery clue";
            cue.Play(true);
            return cue;
        }

        private System.Collections.IEnumerator Guide(Vector3 start, SoulStone stone)
        {
            Vector3 end = stone.transform.position + Vector3.up * .9f;
            if (trail) Destroy(trail.gameObject);
            trail = CreateCue(start);
            Vector3 bend = Vector3.Cross(Vector3.up, end - start).normalized * 1.7f;
            Vector3 corner = (start + end) * .5f + bend;
            if (chapter == 2 && Physics.Linecast(start, end, out var wall, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                Vector3 side = Vector3.Cross(Vector3.up, end - start).normalized;
                Bounds bounds = wall.collider.bounds;
                float reach = Mathf.Abs(side.x) * bounds.extents.x + Mathf.Abs(side.z) * bounds.extents.z + .9f;
                Vector3 a = bounds.center + side * reach;
                Vector3 b = bounds.center - side * reach;
                corner = Vector3.Distance(start,a) + Vector3.Distance(a,end) < Vector3.Distance(start,b) + Vector3.Distance(b,end) ? a : b;
                corner.y = (start.y + end.y) * .5f;
            }
            float duration = Mathf.Clamp(Vector3.Distance(start, end) / 2.7f, 2f, 8f);
            for (float elapsed = 0; elapsed < duration && !stone.Collected; elapsed += Time.deltaTime)
            {
                float t = Mathf.SmoothStep(0, 1, elapsed / duration);
                trail.transform.position = chapter == 2
                    ? (t < .5f ? Vector3.Lerp(start, corner, t * 2f) : Vector3.Lerp(corner, end, t * 2f - 1f))
                    : Vector3.Lerp(start, end, t) + (bend + Vector3.up * 1.4f) * Mathf.Sin(t * Mathf.PI);
                yield return null;
            }
            trail.transform.position = end;
            while (!stone.Collected) yield return null;
            Destroy(trail.gameObject);
        }

        internal void UncoverLitStones()
        {
            if (lantern == null) return;
            if (discoveryEffect && Revealed == 0 && trail == null && (lantern.HasBeenLit || candles.Any(c => c.HasBeenLit)))
            {
                var next = lantern.HasBeenLit ? candles.FirstOrDefault(c => !c.HasBeenLit) : lantern;
                if (next) trail = CreateCue(next.transform.position + Vector3.up * 1.1f);
            }
            if (!lantern.HasBeenLit) return;
            int eligible = Mathf.Min(spots.Length, candles.Count(candle => candle.HasBeenLit));
            while (Revealed < eligible)
            {
                var stone = spots[Revealed++];
                stone.Reveal(progress, searcher);
                if (!discoveryEffect) continue;
                Vector3 start = searcher ? searcher.position : lantern.transform.position;
                if (takeoff && takeoff.TryGetComponent<MeshCollider>(out var ridge))
                    start = ridge.bounds.center + Vector3.up * ridge.bounds.extents.y;
                StartCoroutine(Guide(start + Vector3.up, stone));
            }
        }

        public string Hint()
        {
            if (discoveryEffect && Revealed > 0 && spots.Take(Revealed).Any(s => !s.Collected))
            {
                if (chapter == 1) return areaName + "  ·  꽃담 너머로 나비가 흩어졌다";
                if (chapter == 2) return areaName + "  ·  벽 너머의 빛으로 돌아가는 길을 찾아보자";
                if (chapter == 3 || landingStone) return areaName + "  ·  건너편에 빛이 내려앉았다";
                return areaName + "  ·  석조 길에 별빛이 이어진다";
            }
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
