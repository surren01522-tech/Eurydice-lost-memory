using System.Collections;
using System.Collections.Generic;
using Eurydice.Gameplay.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Playables;

namespace Eurydice.Gameplay.Interaction
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class OneShotCutsceneTrigger : MonoBehaviour
    {
        [Header("Sequence Identity")]
        [Min(1)] [SerializeField] private int sequenceNumber = 1;
        [SerializeField] private bool rememberAfterRestart = true;
        [SerializeField] private bool removeAfterWatching = true;

        [Header("Activation")]
        [SerializeField] private Key activationKey = Key.F2;
        [SerializeField] private string prompt = "F2  연출 보기";

        [Header("Short Camera Cut")]
        [SerializeField] private Camera sequenceCamera;
        [SerializeField] private PlayableDirector sequenceDirector;
        [Min(0.1f)] [SerializeField] private float duration = 3f;
        [SerializeField] private bool lockPlayerInput = true;

        [Header("Sequence Events")]
        [SerializeField] private UnityEvent onSequenceStarted;
        [SerializeField] private UnityEvent onSequenceFinished;

        private const string SavePrefix = "Eurydice.Sequence.Watched.";
        private PlayerInput playerInput;
        private bool playerInside;
        private bool playing;
        private static readonly List<OneShotCutsceneTrigger> Active = new();
        public static OneShotCutsceneTrigger Playing { get; private set; }
        public string HudPrompt
        {
            get
            {
                if (string.IsNullOrWhiteSpace(prompt)) return null;
                string caption = prompt == "F2  연출 보기" ? $"{activationKey}   기억 들여다보기" : prompt;
                return $"{caption}  ·  {sequenceNumber:00}";
            }
        }

        private void OnEnable() => Active.Add(this);

        public static OneShotCutsceneTrigger Nearest(PlayerInput player)
        {
            OneShotCutsceneTrigger result = null;
            float nearest = float.PositiveInfinity;
            foreach (var trigger in Active)
            {
                if (!trigger.playerInside || trigger.playerInput != player) continue;
                float distance = (trigger.transform.position - player.transform.position).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                result = trigger;
            }
            return result;
        }

        private const string GenerationKey = "Eurydice.Sequence.Generation";
        private static int WatchGeneration => PlayerPrefs.GetInt(GenerationKey, 1);
        internal static void ResetWatched() => PlayerPrefs.SetInt(GenerationKey, WatchGeneration + 1);

        private string SaveKey => SavePrefix + sequenceNumber;

        private void Reset()
        {
            Collider trigger = GetComponent<Collider>();
            trigger.isTrigger = true;
        }

        private void Awake()
        {
            GetComponent<Collider>().isTrigger = true;

            if (sequenceCamera != null)
            {
                sequenceCamera.enabled = false;

                AudioListener extraListener = sequenceCamera.GetComponent<AudioListener>();
                if (extraListener != null)
                {
                    extraListener.enabled = false;
                }
            }

            if (rememberAfterRestart && PlayerPrefs.GetInt(SaveKey, 0) == WatchGeneration)
            {
                gameObject.SetActive(false);
            }
        }

        private void Update()
        {
            if (!playerInside || Playing != null || GameOverlay.IsPaused || playerInput == null ||
                !playerInput.inputIsActive || Keyboard.current == null)
            {
                return;
            }

            if (Keyboard.current[activationKey].wasPressedThisFrame && Nearest(playerInput) == this)
            {
                StartCoroutine(PlaySequence());
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            PlayerInput input = other.GetComponentInParent<PlayerInput>();
            if (input == null)
            {
                return;
            }

            playerInput = input;
            playerInside = true;
        }

        private void OnTriggerExit(Collider other)
        {
            if (playerInput != null && other.GetComponentInParent<PlayerInput>() == playerInput)
            {
                playerInside = false;
            }
        }

        private IEnumerator PlaySequence()
        {
            playing = true;
            Playing = this;

            if (lockPlayerInput && playerInput != null)
            {
                playerInput.DeactivateInput();
            }

            bool hasTimeline = sequenceDirector != null && sequenceDirector.playableAsset != null;
            if (hasTimeline)
            {
                sequenceDirector.time = 0;
                sequenceDirector.Play();
            }
            else if (sequenceCamera != null)
            {
                sequenceCamera.enabled = true;
            }

            onSequenceStarted?.Invoke();
            if (hasTimeline)
            {
                while (sequenceDirector != null && sequenceDirector.state == PlayState.Playing)
                    yield return null;
            }
            else
            {
                yield return new WaitForSecondsRealtime(duration);
            }
            onSequenceFinished?.Invoke();

            if (sequenceCamera != null)
            {
                sequenceCamera.enabled = false;
            }

            if (lockPlayerInput && playerInput != null)
            {
                playerInput.ActivateInput();
            }

            if (rememberAfterRestart)
            {
                PlayerPrefs.SetInt(SaveKey, WatchGeneration);
                PlayerPrefs.Save();
            }

            playing = false;
            Playing = null;
            playerInside = false;

            if (removeAfterWatching)
            {
                gameObject.SetActive(false);
            }
        }

        private void OnDisable()
        {
            Active.Remove(this);
            playerInside = false;
            if (Playing == this) Playing = null;
            if (!playing)
            {
                return;
            }

            StopAllCoroutines();
            playing = false;
            if (sequenceDirector != null)
                sequenceDirector.Stop();

            if (sequenceCamera != null)
            {
                sequenceCamera.enabled = false;
            }

            if (lockPlayerInput && playerInput != null)
            {
                playerInput.ActivateInput();
            }
        }

        private void OnGUI()
        {
            if (GameOverlay.IsPresent || !playerInside || playing || string.IsNullOrWhiteSpace(prompt))
            {
                return;
            }

            const float width = 230f;
            const float height = 42f;
            Rect rect = new Rect((Screen.width - width) * 0.5f, Screen.height * 0.74f, width, height);
            GUI.Box(rect, $"{prompt}  ·  #{sequenceNumber:00}");
        }

        [ContextMenu("Forget This Sequence")]
        private void ForgetThisSequence()
        {
            PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.Save();
            gameObject.SetActive(true);
        }
    }
}
