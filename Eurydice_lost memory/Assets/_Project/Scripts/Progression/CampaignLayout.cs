using System;
using UnityEngine;

namespace Eurydice.Gameplay.Progression
{
    internal static class CampaignLayout
    {
        private const string LargeFolder = "Assets/Scenes/Large/";
        private const string LargeLobbyPath = LargeFolder + "LobbyLevelLarge.unity";
        private const string PreferenceKey = "Eurydice.Campaign.LargeLayout";

        internal static bool PreferredLarge
        {
            get => PlayerPrefs.GetInt(PreferenceKey, 0) != 0;
            set
            {
                PlayerPrefs.SetInt(PreferenceKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        internal static string LobbyPath(bool large) => large ? LargeLobbyPath : ChapterSequence.LobbyPath;

        internal static bool IsLobby(string path) => path == ChapterSequence.LobbyPath || path == LargeLobbyPath;

        internal static string PortalDestination(string sourcePath, string destinationPath)
        {
            // The current scene also determines the route when Play starts directly in the editor.
            if (!sourcePath.StartsWith(LargeFolder, StringComparison.Ordinal)) return destinationPath;
            if (destinationPath == ChapterSequence.LobbyPath) return LargeLobbyPath;

            for (int chapter = 1; chapter <= ChapterSequence.ChapterCount; chapter++)
            {
                if (destinationPath == $"Assets/Scenes/Ch{chapter}Level.unity")
                    return $"{LargeFolder}Ch{chapter}LevelLarge.unity";
            }
            return destinationPath;
        }
    }
}
