namespace Eurydice.Gameplay.Progression
{
    internal static class CampaignLayout
    {
        private const string OriginalLobby = "Assets/Scenes/LobbyLevel.unity";

        internal static bool IsLobby(string path) => path == ChapterSequence.LobbyPath || path == OriginalLobby;

        internal static string PortalDestination(string destinationPath)
        {
            if (destinationPath == OriginalLobby) return ChapterSequence.LobbyPath;
            for (int chapter = 1; chapter <= ChapterSequence.ChapterCount; chapter++)
            {
                if (destinationPath == $"Assets/Scenes/Ch{chapter}Level.unity")
                    return $"Assets/Scenes/Large/Ch{chapter}LevelLarge.unity";
            }
            return destinationPath;
        }
    }
}
