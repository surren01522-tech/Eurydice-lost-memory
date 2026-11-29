using UnityEngine;

namespace Eurydice.Gameplay.UI
{
    internal static class GamePreferences
    {
        private const string Prefix = "Eurydice.Options.";
        internal const string Music = Prefix + "Music";
        internal const string Effects = Prefix + "Effects";
        internal const string Look = Prefix + "Look";
        internal const string Invert = Prefix + "Invert";
        internal const string Large = Prefix + "LargeText";
        internal const string Always = Prefix + "AlwaysShowGoals";
        internal const string Width = Prefix + "Width";
        internal const string Height = Prefix + "Height";
        internal const string Fullscreen = Prefix + "Fullscreen";

        internal static float LookMultiplier { get; private set; } = 1f;
        internal static bool InvertY { get; private set; }
        internal static float EffectsVolume { get; private set; } = 0.8f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Load()
        {
            LookMultiplier = Mathf.Clamp(PlayerPrefs.GetFloat(Look, 1f), 0.25f, 2f);
            InvertY = PlayerPrefs.GetInt(Invert) != 0;
            EffectsVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(Effects, 0.8f));
            if (PlayerPrefs.HasKey(Width) && PlayerPrefs.HasKey(Height))
                ApplyDisplay();
        }

        internal static void SetLook(float multiplier)
        {
            LookMultiplier = Mathf.Clamp(multiplier, 0.25f, 2f);
            PlayerPrefs.SetFloat(Look, LookMultiplier);
        }

        internal static void SetInverted(bool value)
        {
            InvertY = value;
            PlayerPrefs.SetInt(Invert, value ? 1 : 0);
        }

        internal static void SetEffects(float value)
        {
            EffectsVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(Effects, EffectsVolume);
        }

        internal static void ApplyDisplay()
        {
            if (Application.isEditor) return;
            int width = PlayerPrefs.GetInt(Width);
            int height = PlayerPrefs.GetInt(Height);
            if (width <= 0 || height <= 0) return;
            var mode = PlayerPrefs.GetInt(Fullscreen) != 0 ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            Screen.SetResolution(width, height, mode);
        }
    }
}
