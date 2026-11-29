using System;
using System.Collections.Generic;
using Eurydice.Gameplay.Audio;
using UnityEngine;
using UnityEngine.UIElements;

namespace Eurydice.Gameplay.UI
{
    internal sealed class GameSettingsPanel
    {
        private static readonly string[] Tabs = { "audio", "camera", "display", "interface" };
        private readonly VisualElement root;
        private readonly List<Vector2Int> sizes = new();
        private readonly Toggle fullscreen;
        private readonly Label resolution, displayStatus;
        private readonly Button previousSize, nextSize, apply;
        private GameAudioManager[] audioManagers;
        private int sizeIndex;
        internal bool AlwaysShow { get; private set; }

        internal GameSettingsPanel(VisualElement root, Action<float> preview)
        {
            this.root = root;
            audioManagers = UnityEngine.Object.FindObjectsByType<GameAudioManager>(FindObjectsSortMode.None);
            float music = audioManagers.Length > 0 ? audioManagers[0].MusicVolume : PlayerPrefs.GetFloat(GamePreferences.Music, 0.5f);
            float effects = audioManagers.Length > 0 ? audioManagers[0].SfxVolume : GamePreferences.EffectsVolume;
            BindSlider("music", music, value =>
            {
                PlayerPrefs.SetFloat(GamePreferences.Music, value);
                foreach (var manager in audioManagers)
                    if (manager != null) manager.SetMusicVolume(value);
            });
            SliderInt sfx = BindSlider("effects", effects, value =>
            {
                GamePreferences.SetEffects(value);
                foreach (var manager in audioManagers)
                    if (manager != null) manager.SetSfxVolume(value);
            });
            sfx.RegisterCallback<PointerUpEvent>(_ => preview(sfx.value / 100f), TrickleDown.TrickleDown);
            sfx.RegisterCallback<KeyUpEvent>(_ => preview(sfx.value / 100f));
            BindSlider("sensitivity", GamePreferences.LookMultiplier, GamePreferences.SetLook);
            BindToggle("invert", GamePreferences.InvertY, GamePreferences.SetInverted);

            bool large = PlayerPrefs.GetInt(GamePreferences.Large) != 0;
            root.EnableInClassList("large", large);
            BindToggle("large", large, value =>
            {
                root.EnableInClassList("large", value);
                PlayerPrefs.SetInt(GamePreferences.Large, value ? 1 : 0);
            });
            AlwaysShow = PlayerPrefs.GetInt(GamePreferences.Always) != 0;
            BindToggle("always", AlwaysShow, value =>
            {
                AlwaysShow = value;
                PlayerPrefs.SetInt(GamePreferences.Always, value ? 1 : 0);
            });

            fullscreen = root.Q<Toggle>("fullscreen");
            resolution = root.Q<Label>("resolution");
            displayStatus = root.Q<Label>("display-status");
            previousSize = root.Q<Button>("prev-res");
            nextSize = root.Q<Button>("next-res");
            apply = root.Q<Button>("apply");
            previousSize.clicked += () => SelectSize(sizeIndex - 1);
            nextSize.clicked += () => SelectSize(sizeIndex + 1);
            fullscreen.RegisterValueChangedCallback(_ => RefreshDisplay());
            apply.clicked += ApplyDisplay;
            foreach (string tab in Tabs)
                root.Q<Button>("tab-" + tab).clicked += () => SelectTab(tab);
        }

        internal void Open()
        {
            audioManagers = UnityEngine.Object.FindObjectsByType<GameAudioManager>(FindObjectsSortMode.None);
            sizes.Clear();
            Vector2Int current = SavedSize();
            AddSize(current);
            foreach (Resolution option in Screen.resolutions)
                AddSize(new Vector2Int(option.width, option.height));
            var desktop = Screen.currentResolution;
            foreach (var option in new[] { new Vector2Int(1280, 720), new Vector2Int(1600, 900), new Vector2Int(1920, 1080) })
                if (option.x <= desktop.width && option.y <= desktop.height) AddSize(option);
            sizes.Sort((a, b) => a.x == b.x ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
            fullscreen.SetValueWithoutNotify(SavedFullscreen());
            SelectSize(sizes.IndexOf(current));
            SelectTab("audio");
        }

        private static Vector2Int SavedSize() => new(
            PlayerPrefs.GetInt(GamePreferences.Width, Mathf.Max(1, Screen.width)),
            PlayerPrefs.GetInt(GamePreferences.Height, Mathf.Max(1, Screen.height)));

        private static bool SavedFullscreen() =>
            PlayerPrefs.GetInt(GamePreferences.Fullscreen, Screen.fullScreen ? 1 : 0) != 0;

        private void AddSize(Vector2Int size)
        {
            if (size.x > 0 && size.y > 0 && !sizes.Contains(size)) sizes.Add(size);
        }

        private void SelectSize(int index)
        {
            sizeIndex = Mathf.Clamp(index, 0, sizes.Count - 1);
            previousSize.SetEnabled(sizeIndex > 0);
            nextSize.SetEnabled(sizeIndex + 1 < sizes.Count);
            Vector2Int size = sizes[sizeIndex];
            resolution.text = $"{size.x} × {size.y}";
            RefreshDisplay();
        }

        private void RefreshDisplay()
        {
            apply.SetEnabled(sizes[sizeIndex] != SavedSize() || fullscreen.value != SavedFullscreen());
            displayStatus.text = Application.isEditor ? "화면 설정은 PC 빌드에서 적용됩니다." : string.Empty;
        }

        private void ApplyDisplay()
        {
            Vector2Int size = sizes[sizeIndex];
            PlayerPrefs.SetInt(GamePreferences.Width, size.x);
            PlayerPrefs.SetInt(GamePreferences.Height, size.y);
            PlayerPrefs.SetInt(GamePreferences.Fullscreen, fullscreen.value ? 1 : 0);
            GamePreferences.ApplyDisplay();
            PlayerPrefs.Save();
            RefreshDisplay();
            displayStatus.text = Application.isEditor ? "저장했습니다. PC 빌드에서 적용됩니다." : "화면 설정을 적용했습니다.";
        }

        private SliderInt BindSlider(string name, float initial, Action<float> set)
        {
            var slider = root.Q<SliderInt>(name);
            var valueLabel = root.Q<Label>(name + "-value");
            slider.SetValueWithoutNotify(Mathf.RoundToInt(initial * 100f));
            valueLabel.text = $"{slider.value}%";
            slider.RegisterValueChangedCallback(change =>
            {
                set(change.newValue / 100f);
                valueLabel.text = $"{change.newValue}%";
            });
            return slider;
        }

        private void BindToggle(string name, bool initial, Action<bool> set)
        {
            Toggle toggle = root.Q<Toggle>(name);
            toggle.SetValueWithoutNotify(initial);
            toggle.RegisterValueChangedCallback(change => set(change.newValue));
        }

        private void SelectTab(string selected)
        {
            foreach (string tab in Tabs)
            {
                root.Q("group-" + tab).EnableInClassList("hidden", tab != selected);
                root.Q("tab-" + tab).EnableInClassList("selected", tab == selected);
            }
        }
    }
}
