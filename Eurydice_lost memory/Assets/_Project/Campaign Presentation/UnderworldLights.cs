using System.Collections.Generic;
using Eurydice.Gameplay.Player;
using Eurydice.Gameplay.Progression;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Eurydice.Gameplay
{
    // One world-space particle batch and one short-range light per loaded campaign scene.
    internal sealed class UnderworldLights : MonoBehaviour
    {
        private readonly List<Vector3> anchors = new();
        private ParticleSystem lights;
        private Material material;
        private EurydicePlayerController traveller;
        private float nextFeather;
        private static readonly int WaveOrigin = Shader.PropertyToID("_EurydiceWaveOrigin");
        private static readonly int WaveTint = Shader.PropertyToID("_EurydiceWaveTint");
        private bool ownsWave;
        private Light response;
        private Light travellerLamp;
        private int chapter;
        private float nextDrift;
        private float lightTime;
        private float peak;
        private int sequence;
        private static readonly Color Honey = new(1f, .65f, .27f);
        private static readonly Color Opal = new(.42f, 1f, .84f);

        public void Initialize(int index)
        {
            chapter = index;
            var shader = Resources.Load<Shader>("Underworld Light Figures");
            material = new Material(shader);
            material.SetFloat("_Chapter", index);
            lights = gameObject.AddComponent<ParticleSystem>();
            lights.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = lights.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 256;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = lights.emission;
            emission.enabled = false;
            var shape = lights.shape;
            shape.enabled = false;
            var fade = lights.colorOverLifetime;
            fade.enabled = true;
            var envelope = new Gradient();
            envelope.SetKeys(new[] {new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1)},
                new[] {new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .12f), new GradientAlphaKey(.9f, .65f), new GradientAlphaKey(0, 1)});
            fade.color = envelope;
            var renderer = lights.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            lights.Play();
            response = gameObject.AddComponent<Light>();
            response.type = LightType.Point;
            response.shadows = LightShadows.None;
            response.enabled = false;
        }

        private void Start()
        {
            LocalMoonHaze.Prepare(gameObject.scene, chapter);
            foreach (var player in FindObjectsByType<EurydicePlayerController>(FindObjectsSortMode.None))
                if (player.gameObject.scene == gameObject.scene) { traveller = player; break; }
            if (traveller)
            {
                var lantern = new GameObject("Traveller lantern");
                lantern.transform.SetParent(traveller.transform, false);
                lantern.transform.localPosition = new Vector3(.22f, 1.12f, .38f);
                travellerLamp = lantern.AddComponent<Light>();
                travellerLamp.type = LightType.Point;
                travellerLamp.color = new Color(1f, .82f, .61f);
                travellerLamp.range = 4.3f;
                travellerLamp.intensity = 1.85f;
                travellerLamp.shadows = LightShadows.None;
            }
            foreach (var wick in FindObjectsByType<Brazier>(FindObjectsSortMode.None))
                if (wick.gameObject.scene == gameObject.scene) AddAnchor(wick.transform.position + Vector3.up);
            foreach (var flock in FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
                if (flock.gameObject.scene == gameObject.scene && flock.name == "Gliding lightbirds")
                    AddAnchor(flock.transform.position);
        }

        private void AddAnchor(Vector3 position)
        {
            foreach (var anchor in anchors) if ((anchor - position).sqrMagnitude < 25f) return;
            anchors.Add(position);
        }

        private void Update()
        {
            if (response.enabled)
            {
                float t = Mathf.Clamp01((Time.time - lightTime) / 2.2f);
                response.intensity = peak * (1 - t) * (1 - t);
                if (t >= 1) response.enabled = false;
            }
            if (!traveller) return;
            if (traveller.State == PlayerState.Glide && Time.time >= nextFeather)
            {
                nextFeather = Time.time + .085f;
                var cape = traveller.transform;
                var centre = cape.position + Vector3.up * 1.02f - cape.forward * .34f;
                for (int side = -1; side <= 1; side += 2)
                    Emit(centre + cape.right * (.73f * side), -cape.forward * .42f + Vector3.down * .20f,
                        Opal, .20f, .72f, side * 26f);
            }
            if (Time.time < nextDrift) return;
            nextDrift = Time.time + .52f;
            foreach (var at in anchors)
            {
                if ((at - traveller.transform.position).sqrMagnitude > 22f * 22f) continue;
                float phase = ++sequence * 2.39996f;
                var radial = new Vector3(Mathf.Cos(phase), 0, Mathf.Sin(phase));
                var tint = Color.Lerp(Honey, Opal, .5f + .45f * Mathf.Sin(phase));
                Emit(at + radial * (1.4f + Mathf.Sin(phase * .4f)) + Vector3.up * (.55f + .45f * Mathf.Cos(phase)),
                    new Vector3(-radial.z, .36f, radial.x) * .55f, tint, .18f + .12f * Mathf.Abs(radial.x), 3.4f, phase * 15f);
            }
        }

        public void Respond(Vector3 at, bool ignition, bool gathered)
        {
            if (!lights) return;
            var tint = ignition ? Honey : Opal;
            transform.position = at;
            if (SceneManager.GetActiveScene() == gameObject.scene)
            {
                Shader.SetGlobalVector(WaveOrigin, new Vector4(at.x, at.y, at.z, Time.time));
                Shader.SetGlobalColor(WaveTint, tint);
                ownsWave = true;
            }
            response.color = tint;
            lightTime = Time.time;
            peak = gathered ? 3.1f : 2.2f;
            response.range = gathered ? 6f : 4.6f;
            response.intensity = peak;
            response.enabled = true;
            int count = gathered ? 35 : 24;
            float seed = sequence++ * 2.39996f;
            for (int i = 0; i < count; i++)
            {
                float t = (i + .5f) / count;
                float angle = seed + t * Mathf.PI * (gathered ? 5f : 3f);
                var radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                float radius = gathered ? .35f + t * 2.5f : .18f + t * 1.8f;
                var origin = at + radial * radius + Vector3.up * (.1f + t * (chapter == 3 ? 1.9f : .92f));
                var velocity = radial * (gathered ? .72f : .28f) + Vector3.up * (.3f + t * .53f);
                Emit(origin, velocity, Color.Lerp(tint, Color.white, .26f * t), .24f + t * .31f, 2.1f + t * 1.35f, (t - .5f) * 45f);
            }
        }

        private void Emit(Vector3 at, Vector3 velocity, Color tint, float size, float life, float rotation)
        {
            var particle = new ParticleSystem.EmitParams { position = at, velocity = velocity, startColor = tint,
                startSize = size, startLifetime = life, rotation = rotation };
            lights.Emit(particle, 1);
        }

        private void OnEnable() { if (travellerLamp) travellerLamp.enabled = true; }

        private void OnDisable()
        {
            if (travellerLamp) travellerLamp.enabled = false;
            if (ownsWave && SceneManager.GetActiveScene() == gameObject.scene)
                Shader.SetGlobalColor(WaveTint, Color.clear);
            ownsWave = false;
        }

        private void OnDestroy()
        {
            if (travellerLamp) Destroy(travellerLamp.gameObject);
            if (material) Destroy(material);
        }
    }
}
