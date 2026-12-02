using System;
using System.IO;
using Eurydice.Gameplay.Interaction;
using Eurydice.Gameplay.Progression;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace Eurydice.Gameplay.UI
{
    [DefaultExecutionOrder(-40)]
    [RequireComponent(typeof(UIDocument))]
    public sealed class GameOverlay : MonoBehaviour
    {
        [Serializable]
        private struct Stage
        {
            public string sceneName;
            public string title;
        }

        [SerializeField] private Stage[] stages = Array.Empty<Stage>();
        [SerializeField] private AudioClip previewClip;
        private enum Page { Play, Pause, Settings, Controls, Quit }

        private static GameOverlay current;
        public static bool IsPresent => current != null;
        public static bool IsPaused => IsPresent && current.page != Page.Play;

        private PlayerInput player;
        private PlayerInteractor interactor;
        private ChapterProgress progress;
        private SoulStoneHunt hunt;
        private AudioSource previewSource;
        private UIDocument document;
        private VisualElement shell, hud, goals, prompt, notice, veil;
        private Label promptText, noticeTitle, heading, cardCaption;
        private Label cardFragments, cardBraziers, hudFragments, hudBraziers;
        private GameSettingsPanel settings;
        private Page page;
        private float previousScale, noticeStart, noticeEnd, goalsEnd, nextPromptCheck;
        private bool restoreInput, introPending;
        private CursorLockMode previousLock;
        private bool previousCursor;
        private string stageTitle;

        private void OnEnable()
        {
            current = this;
            document = GetComponent<UIDocument>();
            player = GetComponentInParent<PlayerInput>();
            if (player == null) player = FindFirstObjectByType<PlayerInput>();
            interactor = player != null ? player.GetComponent<PlayerInteractor>() : null;
            progress = ChapterProgress.ForScene(gameObject.scene);
            hunt = progress.GetComponent<SoulStoneHunt>();
            if (progress != null)
            {
                progress.ProgressChanged += OnProgress;
                progress.ChapterCompleted += OnCompleted;
            }
            stageTitle = hunt != null ? hunt.Title : StageTitle(gameObject.scene.name);
            introPending = true;
        }

        private void Bind(VisualElement root)
        {
            shell = root;
            hud = root.Q("hud");
            goals = root.Q("goals");
            prompt = root.Q("prompt");
            notice = root.Q("notice");
            veil = root.Q("veil");
            heading = root.Q<Label>("heading");
            promptText = root.Q<Label>("prompt-text");
            noticeTitle = root.Q<Label>("notice-title");
            cardCaption = root.Q<Label>("card-caption");
            cardFragments = root.Q<Label>("card-fragments");
            cardBraziers = root.Q<Label>("card-braziers");
            hudFragments = root.Q<Label>("hud-fragments");
            hudBraziers = root.Q<Label>("hud-braziers");
            if (hunt != null)
            {
                hudFragments.parent.Q<Label>(className: "goal-name").text = "영혼석";
                cardFragments.parent.Q<Label>(className: "goal-name").text = "영혼석";
            }
            root.Q<Label>("chapter-name").text = stageTitle;
            settings = new GameSettingsPanel(root, Preview);
            root.Q<Button>("resume").clicked += Back;
            root.Q<Button>("back").clicked += Back;
            root.Q<Button>("open-settings").clicked += () => ShowPage(Page.Settings);
            root.Q<Button>("open-controls").clicked += () => ShowPage(Page.Controls);
            root.Q<Button>("open-quit").clicked += () => ShowPage(Page.Quit);
            root.Q<Button>("stay").clicked += () => ShowPage(Page.Pause);
            root.Q<Button>("confirm-quit").clicked += Quit;
            RefreshProgress();
            ShowPage(page);
        }

        private void Update()
        {
            if (current != this) return;
            if (shell == null || shell.panel == null)
            {
                var root = document.rootVisualElement?.Q("shell");
                if (root == null || root.panel == null) return;
                if (root != shell) Bind(root);
            }

            bool cinematic = OneShotCutsceneTrigger.Playing != null || PortalTravel.IsTransitioning;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (page != Page.Play) Back();
                else if (!cinematic) Pause();
            }
            hud.EnableInClassList("hidden", page != Page.Play || cinematic);
            if (page != Page.Play || cinematic) return;

            if (introPending)
            {
                ShowNotice(stageTitle, 2.8f);
                introPending = false;
            }
            float now = Time.time;
            bool showGoals = HasVisibleGoals && (settings.AlwaysShow || now < goalsEnd);
            goals.EnableInClassList("hidden", !showGoals);
            if (showGoals)
                goals.style.opacity = settings.AlwaysShow ? 1f : Mathf.Clamp01((goalsEnd - now) / 0.4f);
            notice.EnableInClassList("hidden", now >= noticeEnd);
            if (now < noticeEnd)
                notice.style.opacity = Mathf.Clamp01(Mathf.Min((now - noticeStart) / 0.35f, (noticeEnd - now) / 0.6f));
            if (now >= nextPromptCheck)
            {
                nextPromptCheck = now + 0.12f;
                RefreshPrompt();
            }
        }

        private void RefreshPrompt()
        {
            string text = null;
            if (player != null && player.inputIsActive)
            {
                var closest = interactor != null ? interactor.FindClosestInteractable() : null;
                if (closest is GardenChair chair && interactor.Player != null && interactor.Player.CurrentChair == chair)
                    text = chair.SeatedPrompt;
                var sequence = OneShotCutsceneTrigger.Nearest(player);
                if (string.IsNullOrEmpty(text) && sequence != null) text = sequence.HudPrompt;
                if (string.IsNullOrEmpty(text))
                {
                    if (closest is GardenChair) text = "E   의자에 앉기";
                    else if (closest is Brazier brazier) text = brazier.IsLit ? "E   불 끄기" : "E   불 밝히기";
                }
                if (string.IsNullOrEmpty(text))
                {
                    var portal = PortalTravel.Nearby(player.transform, 2.5f);
                    if (portal != null)
                    {
                        string title = string.IsNullOrWhiteSpace(portal.DestinationLabel)
                            ? StageTitle(Path.GetFileNameWithoutExtension(portal.DestinationScene)) : portal.DestinationLabel;
                        text = portal.CanEnter ? $"포탈  ·  {title}" : $"{title}  ·  잠김  ·  {portal.LockedHint}";
                    }
                }
            }
            if (hunt != null && player != null && player.inputIsActive && string.IsNullOrEmpty(text) && !progress.IsComplete)
                text = hunt.NearestArea(player.transform.position)?.Hint()
                    ?? (progress.CampaignChapter > 0 ? "촛불이 있는 곳을 찾아보세요" : "등불이 있는 곳을 찾아보세요");
            prompt.EnableInClassList("hidden", string.IsNullOrEmpty(text));
            if (promptText.text != text) promptText.text = text ?? string.Empty;
        }

        private string StageTitle(string sceneName)
        {
            foreach (var stage in stages)
                if (stage.sceneName == sceneName && !string.IsNullOrWhiteSpace(stage.title)) return stage.title;
            return string.IsNullOrWhiteSpace(sceneName) ? "탐색" : sceneName;
        }

        private void OnProgress()
        {
            goalsEnd = Time.time + 3.5f;
            RefreshProgress();
        }

        private bool IsCampaignLobby => gameObject.scene.path == ChapterSequence.LobbyPath;
        private bool HasVisibleGoals => !IsCampaignLobby && progress != null && (!progress.IsLightingTally || progress.RequiredBraziers > 0);

        private void RefreshProgress()
        {
            if (shell == null) return;
            shell.Q("card-goals").EnableInClassList("hidden", !HasVisibleGoals);
            if (!HasVisibleGoals)
            {
                cardCaption.text = IsCampaignLobby
                    ? $"챕터 완료 {ChapterSequence.Completed} / {ChapterSequence.ChapterCount}  ·  빛나는 포탈로 들어가세요."
                    : string.Empty;
                return;
            }
            hudFragments.text = cardFragments.text = $"{progress.CollectedMemoryFragments} / {progress.RequiredMemoryFragments}";
            hudFragments.parent.EnableInClassList("hidden", progress.IsLightingTally);
            cardFragments.parent.EnableInClassList("hidden", progress.IsLightingTally);
            hudBraziers.text = cardBraziers.text = $"{progress.LitBraziers} / {progress.RequiredBraziers}";
            if (progress.CampaignChapter > 0)
                cardCaption.text = progress.IsComplete ? "포탈로 로비에 돌아가세요." : "구역마다 촛불 두 개를 밝히고 근처의 영혼석을 찾아보세요.";
            else if (hunt != null)
                cardCaption.text = progress.IsComplete ? "영혼석을 모두 찾았습니다." : "등불과 촛불을 밝히고 주변의 영혼석을 찾아보세요.";
            else if (progress.IsLightingTally)
                cardCaption.text = progress.LitBraziers == progress.RequiredBraziers ? "이곳의 불빛을 모두 밝혔습니다." : "주변의 등불과 촛불을 밝혀 보세요.";
            else
                cardCaption.text = progress.IsComplete ? "새로운 길이 열렸습니다." : "기억 조각을 모으고 불을 밝혀 보세요.";
        }

        private void OnCompleted()
        {
            introPending = false;
            RefreshProgress();
            string message = hunt != null ? "영혼석을 모두 찾았습니다" : "새로운 길이 열렸습니다";
            if (progress.CampaignChapter > 0 && ChapterSequence.Completed >= progress.CampaignChapter)
                message = progress.CampaignChapter == ChapterSequence.ChapterCount
                    ? "마지막 기억을 찾았습니다  ·  포탈로 로비에 돌아가세요"
                    : $"{progress.CampaignChapter}챕터 완료  ·  로비에서 {progress.CampaignChapter + 1}챕터로 갈 수 있어요";
            ShowNotice(message, 4.5f);
        }

        private void ShowNotice(string text, float seconds)
        {
            if (noticeTitle == null) return;
            noticeTitle.text = text;
            noticeStart = Time.time;
            noticeEnd = noticeStart + seconds;
        }

        private void Pause()
        {
            previousScale = Time.timeScale;
            previousLock = Cursor.lockState;
            previousCursor = Cursor.visible;
            restoreInput = player != null && player.inputIsActive;
            if (restoreInput) player.DeactivateInput();
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            ShowPage(Page.Pause);
        }

        private void Resume()
        {
            page = Page.Play;
            Time.timeScale = previousScale;
            if (restoreInput && player != null) player.ActivateInput();
            Cursor.lockState = restoreInput && interactor != null ? CursorLockMode.Locked : previousLock;
            Cursor.visible = Cursor.lockState == CursorLockMode.Locked ? false : previousCursor;
            restoreInput = false;
            PlayerPrefs.Save();
        }

        private void Back()
        {
            if (page == Page.Pause)
            {
                Resume();
                ShowPage(Page.Play);
            }
            else if (page != Page.Play) ShowPage(Page.Pause);
        }

        private void ShowPage(Page next)
        {
            page = next;
            veil.EnableInClassList("hidden", next == Page.Play);
            hud.EnableInClassList("hidden", next != Page.Play);
            shell.Q("pause").EnableInClassList("hidden", next != Page.Pause);
            shell.Q("settings").EnableInClassList("hidden", next != Page.Settings);
            shell.Q("controls").EnableInClassList("hidden", next != Page.Controls);
            shell.Q("quit").EnableInClassList("hidden", next != Page.Quit);
            if (next == Page.Play) return;
            string focus = "back";
            switch (next)
            {
                case Page.Pause: heading.text = "잠시 멈춤"; focus = "resume"; break;
                case Page.Settings: heading.text = "게임 설정"; settings.Open(); focus = "tab-audio"; break;
                case Page.Controls: heading.text = "조작법"; break;
                case Page.Quit: heading.text = "게임 종료"; focus = "stay"; break;
            }
            shell.Q<Button>(focus).Focus();
        }

        private void Preview(float volume)
        {
            if (previewClip == null) return;
            if (previewSource == null)
            {
                previewSource = gameObject.AddComponent<AudioSource>();
                previewSource.playOnAwake = false;
                previewSource.spatialBlend = 0f;
                previewSource.ignoreListenerPause = true;
                previewSource.clip = previewClip;
            }
            previewSource.volume = volume;
            previewSource.Play();
        }

        private void Quit()
        {
            Resume();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void OnDisable()
        {
            if (progress != null)
            {
                progress.ProgressChanged -= OnProgress;
                progress.ChapterCompleted -= OnCompleted;
            }
            if (page != Page.Play) Resume();
            if (current == this) current = null;
        }
    }
}
