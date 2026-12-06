using System;
using System.Collections.Generic;
using Eurydice.Gameplay.Audio;
using Eurydice.Gameplay.Progression;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Eurydice.Gameplay
{
    [RequireComponent(typeof(GameAudioManager))]
    [DefaultExecutionOrder(-60)]
    public sealed class CampaignPresentation : MonoBehaviour
    {
        [Serializable]
        private struct Chapter
        {
            public string title;
            public Texture2D view;
            public AudioClip music;
        }

        [SerializeField, Range(0, ChapterSequence.ChapterCount)] private int chapterIndex;
        [SerializeField] private Chapter[] chapters;
        [Header("Interaction sounds")]
        [SerializeField] private AudioClip menuTouch, pageTurn, ignite, reveal, collect, crossing, locked, complete;
        [Header("World particles")]
        [SerializeField] private ParticleSystem wickSparks, threshold, constellation;

        private static readonly Dictionary<Scene, CampaignPresentation> Active = new();
        [SerializeField] private ParticleSystem thresholdMark;
        private ParticleSystem entranceMark;
        private UnderworldLights lightFigures;
        private GameAudioManager audioManager;
        private ChapterProgress progress;
        public Texture2D View(int index) => chapters[index].view;
        public string Title(int index) => chapters[index].title;
        public int CurrentChapter => chapterIndex;
        public static CampaignPresentation For(Scene scene) => Active.TryGetValue(scene, out var value) ? value : null;

        private void OnEnable()
        {
            Active[gameObject.scene] = this;
            if (gameObject.scene.name.EndsWith("Large", StringComparison.Ordinal) && !lightFigures)
            {
                var host = new GameObject("Underworld light figures");
                host.transform.SetParent(transform, false);
                lightFigures = host.AddComponent<UnderworldLights>();
                lightFigures.Initialize(chapterIndex);
            }
            if (lightFigures) lightFigures.gameObject.SetActive(true);
            audioManager = GetComponent<GameAudioManager>();
        }

        private void Start()
        {
            audioManager.PlayBgm(chapters[chapterIndex].music, 1.25f);
            if (chapterIndex == 0) return;
            progress = ChapterProgress.ForScene(gameObject.scene);
            progress.ChapterCompleted += FinishChapter;
        }

        private void OnDisable()
        {
            Active.Remove(gameObject.scene);
            if (lightFigures) lightFigures.gameObject.SetActive(false);
            if (progress != null) progress.ChapterCompleted -= FinishChapter;
        }

        public void MenuTouch() => audioManager.PlaySfx(menuTouch);
        public void TurnPage() => audioManager.PlaySfx(pageTurn);
        public void LightWick(Vector3 position)
        {
            audioManager.PlayAt(ignite, position);
            Burst(wickSparks, position);
            if (thresholdMark && !entranceMark)
            {
                foreach (var portal in FindObjectsByType<PortalTravel>(FindObjectsSortMode.None))
                {
                    if (portal.gameObject.scene != gameObject.scene || portal.ChapterDestination != 1) continue;
                    entranceMark = Instantiate(thresholdMark, portal.transform.position + Vector3.up, Quaternion.identity, transform);
                    Instantiate(thresholdMark, position + Vector3.up * .45f, Quaternion.identity, transform);
                    break;
                }
            }
            if (lightFigures) lightFigures.Respond(position, true, false);
        }

        public void RevealStone(Vector3 position)
        {
            audioManager.PlayAt(reveal, position);
            if (lightFigures) lightFigures.Respond(position, false, false);
        }
        public void GatherStone(Vector3 position)
        {
            if (progress == null || !progress.IsComplete) audioManager.PlayAt(collect, position);
            if (lightFigures) lightFigures.Respond(position, false, true);
        }

        public void LockedPortal(Vector3 position) => audioManager.PlayAt(locked, position);
        public void Depart(Vector3 position, float seconds)
        {
            Burst(threshold, position);
            audioManager.FadeOutMusic(seconds);
        }

        public void Arrive(Vector3 position)
        {
            audioManager.PlaySfx(crossing);
            Burst(threshold, position);
        }

        private void FinishChapter()
        {
            audioManager.PlaySfx(complete);
            foreach (var player in FindObjectsByType<PlayerInput>(FindObjectsSortMode.None))
                if (player.gameObject.scene == gameObject.scene)
                {
                    Burst(constellation, player.transform.position + Vector3.up * .12f);
                    break;
                }
        }

        private void Burst(ParticleSystem prefab, Vector3 position)
        {
            if (prefab != null) Instantiate(prefab, position, Quaternion.identity, transform);
        }
    }
}
