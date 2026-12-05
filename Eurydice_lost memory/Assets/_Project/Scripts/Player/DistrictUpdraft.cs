using System.Collections.Generic;
using UnityEngine;

namespace Eurydice.Gameplay.Player
{
    // Authored air above a district connection. Releasing glide leaves the current immediately.
    public sealed class DistrictUpdraft : MonoBehaviour
    {
        public Vector3[] localSpine;
        [Min(1)] public float radius = 6f;
        private static readonly List<DistrictUpdraft> active = new();
        private void OnEnable() => active.Add(this);
        private void OnDisable() => active.Remove(this);

        public static float Lift(EurydicePlayerController player, float sink)
        {
            float result = sink;
            foreach (var current in active)
            {
                if (current.gameObject.scene != player.gameObject.scene || current.localSpine == null) continue;
                var p = current.transform.InverseTransformPoint(player.transform.position);
                for (int i = 1; i < current.localSpine.Length; i++)
                {
                    Vector3 a = current.localSpine[i - 1], b = current.localSpine[i];
                    var axis = new Vector2(b.x - a.x, b.z - a.z);
                    var offset = new Vector2(p.x - a.x, p.z - a.z);
                    float t = Mathf.Clamp01(Vector2.Dot(axis, offset) / Mathf.Max(.001f, axis.sqrMagnitude));
                    float weight = 1f - Mathf.SmoothStep(0f, 1f, (offset - axis * t).magnitude / current.radius);
                    float y = Mathf.Lerp(a.y, b.y, t);
                    if (p.y < y - 14f || p.y > y + 5f) continue;
                    // A tailwind slows descent without adding height to a normal jump.
                    float supportedSink = Mathf.Max(sink, -.9f);
                    result = Mathf.Max(result, Mathf.Lerp(sink, supportedSink, weight));
                }
            }
            return result;
        }
    }
}
