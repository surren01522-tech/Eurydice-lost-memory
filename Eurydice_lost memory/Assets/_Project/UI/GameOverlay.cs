using System;
using System.IO;
using Eurydice.Gameplay.Interaction;
using Eurydice.Gameplay.Progression;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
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
        private enum Page { Play, Pause, Settings, Controls, Journal, Quit }

        private static GameOverlay current;
        [SerializeField] private bool titleScreen;
        private bool loadingLobby;
        private CampaignPresentation campaign;

        public static bool IsPresent => current != null;
        public static bool IsPaused => IsPresent && current.page != Page.Play;

        private PlayerInput player;
        private PlayerInteractor interactor;
        private ChapterProgress progress;
        private SoulStoneHunt hunt;
        private EchoWindCircuit echoCircuit;
        private Label echoHint;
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
            if (titleScreen)
            {
                page = Page.Pause;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                return;
            }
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
            campaign = CampaignPresentation.For(gameObject.scene);
            if (campaign != null)
            {
                stageTitle = campaign.Title(campaign.CurrentChapter);
                root.Q<Label>("quit-caption").text = "완료한 챕터는 저장됩니다. 탐색 중인 챕터는 다음에 처음부터 시작합니다.";
                root.Q("current-view").style.backgroundImage = new StyleBackground(campaign.View(campaign.CurrentChapter));
                root.Q("current-view").RemoveFromClassList("hidden");
                root.Q(className: "chapter-mark").AddToClassList("hidden");
                root.Q<Button>("open-journal").RemoveFromClassList("hidden");
                root.Q<Button>("open-journal").clicked += () => ShowPage(Page.Journal);
                root.Query<Button>().ForEach(button => button.clicked += campaign.MenuTouch);
                BuildJournal(root.Q("journal"));
            }
            shell = root;
            hud = root.Q("hud");
            echoCircuit = FindFirstObjectByType<EchoWindCircuit>();
            if (echoCircuit != null)
            {
                echoHint = new Label { pickingMode = PickingMode.Ignore };
                echoHint.AddToClassList("prompt");
                echoHint.style.position = Position.Absolute;
                echoHint.style.alignSelf = Align.Center;
                echoHint.style.bottom = Length.Percent(3f);
                hud.Add(echoHint);
            }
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
            if (titleScreen || IsCampaignLobby)
            {
                root.Q("layout-selector").RemoveFromClassList("hidden");
                root.Q<Button>("small-layout").clicked += () => SelectLayout(false);
                root.Q<Button>("large-layout").clicked += () => SelectLayout(true);
                ShowLayoutChoice(titleScreen ? CampaignLayout.PreferredLarge : gameObject.scene.path == CampaignLayout.LobbyPath(true));
            }
            if (titleScreen) root.Q<Button>("resume").clicked += () => LoadLobby(CampaignLayout.PreferredLarge);
            else root.Q<Button>("resume").clicked += Back;
            root.Q<Button>("back").clicked += Back;
            root.Q<Button>("open-settings").clicked += () => ShowPage(Page.Settings);
            root.Q<Button>("open-controls").clicked += () => ShowPage(Page.Controls);
            root.Q<Button>("open-quit").clicked += () => ShowPage(Page.Quit);
            root.Q<Button>("stay").clicked += () => ShowPage(Page.Pause);
            root.Q<Button>("confirm-quit").clicked += Quit;
            RefreshProgress();
            ShowPage(page);
        }

        private void BuildJournal(VisualElement row)
        {
            row.Clear();
            for (int chapter = 1; chapter <= ChapterSequence.ChapterCount; chapter++)
            {
                var card = new VisualElement();
                card.AddToClassList("journal-card");
                var view = new VisualElement();
                view.AddToClassList("journal-view");
                view.style.backgroundImage = new StyleBackground(campaign.View(chapter));
                card.Add(view);
                var number = new Label($"CHAPTER  {chapter:00}");
                number.AddToClassList("journal-number");
                card.Add(number);
                var name = new Label(campaign.Title(chapter));
                name.AddToClassList("journal-name");
                card.Add(name);
                var status = new Label { name = $"chapter-status-{chapter}" };
                status.AddToClassList("journal-status");
                card.Add(status);
                row.Add(card);
            }
        }

        private void RefreshJournal()
        {
            for (int chapter = 1; chapter <= ChapterSequence.ChapterCount; chapter++)
            {
                var label = shell.Q<Label>($"chapter-status-{chapter}");
                bool available = ChapterSequence.CanEnter(chapter);
                label.text = chapter <= ChapterSequence.Completed ? "기억 회복" : available ? "탐색 가능" : "잠김";
                if (chapter == 3 && EchoWindCircuit.FirstClearSeconds > 0)
                {
                    int seconds = EchoWindCircuit.FirstClearSeconds;
                    label.text += $"  ·  큰 협곡 첫 완주 {seconds / 60}:{seconds % 60:00}";
                }
                label.parent.EnableInClassList("sealed", !available);
            }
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

            if (loadingLobby) return;
            bool cinematic = OneShotCutsceneTrigger.Playing != null || PortalTravel.IsTransitioning;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (page != Page.Play) { if (!titleScreen || page != Page.Pause) Back(); }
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
                if (echoCircuit != null && echoHint != null)
                {
                    echoHint.text = echoCircuit.Guidance();
                    echoHint.EnableInClassList("hidden", string.IsNullOrEmpty(echoHint.text));
                }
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

        private bool IsCampaignLobby => CampaignLayout.IsLobby(gameObject.scene.path);
        private bool HasVisibleGoals => !IsCampaignLobby && progress != null && (!progress.IsLightingTally || progress.RequiredBraziers > 0);

        private void RefreshProgress()
        {
            if (shell == null) return;
            shell.Q("card-goals").EnableInClassList("hidden", !HasVisibleGoals);
            if (!HasVisibleGoals)
            {
                if (!titleScreen && !IsCampaignLobby) cardCaption.text = string.Empty;
                else if (ChapterSequence.Completed == ChapterSequence.ChapterCount)
                    cardCaption.text = "모든 기억을 되찾았습니다. 포탈을 지나 다시 둘러보세요.";
                else cardCaption.text = $"챕터 완료 {ChapterSequence.Completed} / {ChapterSequence.ChapterCount}  ·  빛나는 포탈로 들어가세요.";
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
            campaign?.TurnPage();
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

        private void ShowLayoutChoice(bool large)
        {
            shell.Q<Button>("small-layout").EnableInClassList("selected", !large);
            shell.Q<Button>("large-layout").EnableInClassList("selected", large);
        }

        private void SelectLayout(bool large)
        {
            if (loadingLobby) return;
            if (!titleScreen && gameObject.scene.path != CampaignLayout.LobbyPath(large))
            {
                LoadLobby(large);
                return;
            }
            CampaignLayout.PreferredLarge = large;
            ShowLayoutChoice(large);
        }

        private void LoadLobby(bool large)
        {
            if (loadingLobby) return;
            try
            {
                if (SceneManager.LoadSceneAsync(CampaignLayout.LobbyPath(large), LoadSceneMode.Single) == null)
                    throw new InvalidOperationException("Lobby scene load did not start.");
            }
            catch (Exception error)
            {
                cardCaption.text = "로비를 열 수 없습니다. 다시 시도해 주세요.";
                Debug.LogException(error, this);
                return;
            }
            loadingLobby = true;
            CampaignLayout.PreferredLarge = large;
            ShowLayoutChoice(large);
            shell.Q<Button>("resume").text = "로비로 이동 중…";
            veil.SetEnabled(false);
        }

        private void Back()
        {
            if (page == Page.Pause)
            {
                if (titleScreen) return;
                Resume();
                ShowPage(Page.Play);
            }
            else if (page != Page.Play) ShowPage(Page.Pause);
        }

        private void ShowPage(Page next)
        {
            page = next;
            if (titleScreen) document.rootVisualElement.Q("title-layout")?.EnableInClassList("front-door", next == Page.Pause);
            veil.EnableInClassList("hidden", next == Page.Play);
            hud.EnableInClassList("hidden", next != Page.Play);
            shell.Q("pause").EnableInClassList("hidden", next != Page.Pause);
            shell.Q("settings").EnableInClassList("hidden", next != Page.Settings);
            shell.Q("controls").EnableInClassList("hidden", next != Page.Controls);
            shell.Q("journal").EnableInClassList("hidden", next != Page.Journal);
            shell.Q("back").EnableInClassList("hidden", titleScreen && next == Page.Pause);
            shell.Q<Button>("resume").text = titleScreen
                ? (ChapterSequence.Completed > 0 ? "여정 이어가기" : "여정 시작") : "계속하기";
            shell.Q("quit").EnableInClassList("hidden", next != Page.Quit);
            if (next == Page.Play) return;
            string focus = "back";
            switch (next)
            {
                case Page.Journal: heading.text = "기억의 여정"; RefreshJournal(); break;
                case Page.Pause: heading.text = titleScreen ? "Eurydice" : "잠시 멈춤"; focus = "resume"; break;
                case Page.Settings: heading.text = "게임 설정"; settings.Open(); focus = "tab-audio"; break;
                case Page.Controls: heading.text = "조작법"; break;
                case Page.Quit: heading.text = "게임 종료"; focus = "stay"; break;
            }
            shell.Q<Button>(focus).Focus();
        }

        private void Preview(float volume)
        {
            if (campaign != null) { campaign.MenuTouch(); return; }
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
            if (titleScreen) PlayerPrefs.Save();
            else Resume();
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
            if (!titleScreen && page != Page.Play) Resume();
            if (current == this) current = null;
        }
    }
}
