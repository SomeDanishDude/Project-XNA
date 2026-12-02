namespace Project_XNA
{
    public static partial class GameConfig
    {
        /// <summary>Tunables for autosave, the save notice under the clock and the replace-world confirmation. Timers are seconds.</summary>
        public static class Saving
        {
            public const float AutosaveIntervalSeconds = 300f;    // play time between autosaves (paused time does not count)

            // --- NOTICE UNDER THE CLOCK ---
            public const float NoticeSeconds = 2.5f;              // "GAME SAVED"
            public const float ErrorNoticeSeconds = 8f;           // failures and the backup warning stay longer
            public const float NoticeFadeSeconds = 0.5f;
            public const int NoticeY = 36;                        // just below the clock's background box

            // --- CREATE WORLD SCREEN ---
            public const float ReplaceConfirmDelaySeconds = 0.4f; // a double-click must not confirm replacing the saved world
        }
    }
}
