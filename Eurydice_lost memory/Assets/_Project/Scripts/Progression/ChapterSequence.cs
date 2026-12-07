
using System;
using UnityEngine;

namespace Eurydice.Gameplay.Progression
{
    public static class ChapterSequence
    {
        public const string LobbyPath = "Assets/Scenes/Large/LobbyLevelLarge.unity";
        public const int ChapterCount = 4;
        private const string SaveKey = "Eurydice.Campaign.CompletedChapters";

        public static int Completed => Mathf.Clamp(PlayerPrefs.GetInt(SaveKey, 0), 0, ChapterCount);
        public static event Action Changed;

        public static bool CanEnter(int chapter) =>
            chapter >= 1 && chapter <= ChapterCount && chapter <= Completed + 1;

        internal static void ResetCampaign()
        {
            PlayerPrefs.DeleteKey(SaveKey);
            EchoWindCircuit.ResetFirstClear();
            Eurydice.Gameplay.Interaction.OneShotCutsceneTrigger.ResetWatched();
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        internal static void Complete(int chapter)
        {
            if (!CanEnter(chapter) || chapter != Completed + 1) return;
            PlayerPrefs.SetInt(SaveKey, chapter);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
