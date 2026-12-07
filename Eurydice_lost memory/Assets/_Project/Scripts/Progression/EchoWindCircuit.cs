using Eurydice.Gameplay.Player;
using Eurydice.Gameplay.UI;
using UnityEngine;

namespace Eurydice.Gameplay.Progression
{
    // Three beacons form a one-way circuit. The third current leads back to the first terrace.
    public sealed class EchoWindCircuit : MonoBehaviour
    {
        public Transform[] terraces;
        public Renderer[] crystals;
        public Material windMaterial;
        private ChapterProgress progress;
        private EurydicePlayerController player;
        private readonly LineRenderer[] rings = new LineRenderer[7];
        private readonly AudioClip[] notes = new AudioClip[3];
        private MaterialPropertyBlock tint;
        private AudioSource voice;
        private AudioSource distantVoice;
        private float nextEcho;
        private float lastArrival = -10f;
        private Camera view;
        private static readonly string[] Responses = {
            "바위틈에서 첫 줄이 떨린다. 건너편 폐허가 답한다.",
            "두 번째 음이 깨어난다. 협곡 위에서 마지막 줄이 울린다.",
            "세 음이 이어졌다. 열린 바람길로 첫 탑에 돌아가자.",
            "떠날 때 들리지 않던 화음이 협곡에 남았다."
        };
        private const string FirstClearKey = "Eurydice.EchoCanyon.FirstClearSeconds";
        internal static void ResetFirstClear() => PlayerPrefs.DeleteKey(FirstClearKey);
        public static int FirstClearSeconds => PlayerPrefs.GetInt(FirstClearKey, 0);
        private float elapsed;
        private int arrivals;
        private bool crossed;
        public bool Finished => arrivals == 4;
        private int Source => Mathf.Clamp(arrivals - 1, 0, 2);
        private int Destination => arrivals % 3;

        private void Awake()
        {
            tint = new MaterialPropertyBlock();
            progress = ChapterProgress.ForScene(gameObject.scene);
            progress.RequireEchoCircuit(this);
            progress.ChapterCompleted += RememberFirstClear;
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            distantVoice = new GameObject("Distant harp").AddComponent<AudioSource>();
            distantVoice.transform.SetParent(transform, false);
            distantVoice.playOnAwake = false;
            distantVoice.spatialBlend = .8f;
            distantVoice.rolloffMode = AudioRolloffMode.Linear;
            distantVoice.maxDistance = 150f;
            for (int i = 0; i < notes.Length; i++) notes[i] = Chime(new float[] { 330f, 415.3f, 493.9f }[i]);
            for (int i = 0; i < rings.Length; i++)
            {
                var host = new GameObject("Wind gate");
                host.transform.SetParent(transform, false);
                var ring = rings[i] = host.AddComponent<LineRenderer>();
                ring.sharedMaterial = windMaterial;
                ring.loop = true;
                ring.widthMultiplier = .11f;
                ring.positionCount = 40;
                ring.enabled = false;
            }
            Refresh();
        }
        private void Start()
        {
            player = FindFirstObjectByType<EurydicePlayerController>();
            if (player != null) player.EchoCurrent = this;
            view = Camera.main;
        }
        private static AudioClip Chime(float hz)
        {
            const int rate = 22050;
            var data = new float[rate * 2];
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / rate;
                data[i] = Mathf.Min(t * 65f, 1f) * Mathf.Exp(-3.1f * t) *
                    (.34f * Mathf.Sin(t * hz * 2f * Mathf.PI) + .09f * Mathf.Sin(t * hz * 4.02f * Mathf.PI));
            }
            var clip = AudioClip.Create("Echo harp", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
        private void RememberFirstClear()
        {
            if (FirstClearSeconds > 0) return;
            PlayerPrefs.SetInt(FirstClearKey, Mathf.Max(1, Mathf.RoundToInt(elapsed)));
            PlayerPrefs.Save();
        }
        private void OnDestroy()
        {
            if (progress) progress.ChapterCompleted -= RememberFirstClear;
            foreach (var note in notes) if (note != null) Destroy(note);
        }
        private Vector3 PathPoint(float t)
        {
            var point = Vector3.Lerp(terraces[Source].position, terraces[Destination].position, t);
            point.y += 1.4f + 9f * Mathf.Sin(Mathf.PI * t);
            // The return current climbs over the stone canopy below the high terrace.
            if (arrivals == 3) point.y += 10f * (1f - Mathf.Exp(-22f * t)) * (1f - t);
            return point;
        }
        private void Refresh()
        {
            for (int i = 0; i < crystals.Length; i++)
            {
                Color color = i < arrivals ? new Color(.18f,.98f,.85f) :
                    i == Destination ? new Color(1f,.72f,.28f) : new Color(.25f,.36f,.44f);
                tint.SetColor("_BaseColor", color);
                tint.SetColor("_EmissionColor", color * 1.4f);
                crystals[i].SetPropertyBlock(tint);
            }
            for (int i = 0; i < rings.Length; i++)
            {
                var ring = rings[i];
                ring.enabled = arrivals > 0 && !Finished;
                if (!ring.enabled) continue;
                float t = (i + .5f) / rings.Length;
                Vector3 center = PathPoint(t);
                Vector3 side = Vector3.Cross(Vector3.up, terraces[Destination].position - terraces[Source].position).normalized;
                for(int j = 0; j < ring.positionCount; j++)
                {
                    float a = 2f * Mathf.PI * j / ring.positionCount;
                    ring.SetPosition(j, center + 2.4f * (side * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)));
                }
            }
        }
        private void Update()
        {
            if (!player || GameOverlay.IsPaused || PortalTravel.IsTransitioning) return;
            if (!progress.IsComplete) elapsed += Time.deltaTime;
            if (Finished) return;
            if (Time.time >= nextEcho)
            {
                distantVoice.transform.position = terraces[Destination].position + Vector3.up * 3f;
                distantVoice.PlayOneShot(notes[Destination], .6f);
                nextEcho = Time.time + 7f;
            }
            voice.volume = distantVoice.volume = GamePreferences.EffectsVolume;
            Vector3 delta = player.transform.position - terraces[Destination].position;
            if (player.IsGrounded && Mathf.Abs(delta.y) < 2.3f &&
                Vector3.ProjectOnPlane(delta, Vector3.up).magnitude < 6f && (arrivals == 0 || crossed))
            {
                voice.PlayOneShot(notes[Destination]);
                arrivals++;
                lastArrival = Time.time;
                nextEcho = Time.time + 1f;
                crossed = false;
                Refresh();
                if (Finished)
                {
                    StartCoroutine(FinalChord());
                    progress.EchoProgressChanged();
                }
            }
        }
        public Vector3 CurrentVelocity(Vector3 position, Vector3 velocity)
        {
            if (arrivals == 0 || Finished) return velocity;
            Vector3 a = terraces[Source].position, b = terraces[Destination].position;
            Vector3 axis = Vector3.ProjectOnPlane(b - a, Vector3.up);
            float t = Vector3.Dot(position - a, axis) / axis.sqrMagnitude;
            if (t < -.10f || t > 1.02f) return velocity;
            float u = Mathf.Clamp01(t);
            Vector3 path = PathPoint(u);
            Vector3 offset = path - position;
            Vector3 side = Vector3.ProjectOnPlane(offset, Vector3.up);
            if (side.magnitude > 8f || Mathf.Abs(offset.y) > 14f) return velocity;
            if (u > .35f && u < .8f) crossed = true;
            bool lifting = arrivals == 3 && u < .18f && position.y < a.y + 11f;
            Vector3 drift = axis.normalized * (lifting ? 2.5f : u > .91f ? 5f : 11f);
            return drift + side * 1.5f + Vector3.ProjectOnPlane(velocity, Vector3.up) * .18f +
                Vector3.up * (lifting ? 9f : Mathf.Clamp((PathPoint(Mathf.Min(1f,u + .07f)).y - position.y) * 2.6f, -7f, 9f));
        }
        private System.Collections.IEnumerator FinalChord()
        {
            yield return new WaitForSeconds(.25f);
            voice.PlayOneShot(notes[1]);
            yield return new WaitForSeconds(.25f);
            voice.PlayOneShot(notes[2]);
        }
        public string Guidance()
        {
            if (!player || (Finished && Time.time - lastArrival > 5f)) return string.Empty;
            string caption = arrivals == 0 ? "첫 공명탑의 금빛 수정으로 오르세요" :
                Finished ? "공명이 돌아왔습니다" :
                (arrivals == 3 ? "귀환 바람길" : "다음 공명탑") + "  ·  점프 키를 길게 눌러 고리를 따라 활공하세요";
            if (!Finished)
            {
                float distance = Vector3.Distance(player.transform.position, terraces[Destination].position);
                if (crossed && distance < 8f) caption = "착지대에 닿으면 점프 키를 놓으세요";
                caption += "   " + Mathf.RoundToInt(distance) + " m";
            }
            if (!Finished && view != null)
            {
                Vector3 point = view.WorldToViewportPoint(terraces[Destination].position + Vector3.up * 6f);
                if (point.z <= 0f || point.x < 0f || point.x > 1f)
                    caption += view.transform.InverseTransformPoint(terraces[Destination].position).x < 0f ? "   ◀" : "   ▶";
            }
            if (arrivals > 0 && Time.time - lastArrival < 4f) caption = Responses[arrivals - 1];
            return caption;
        }
    }
}
