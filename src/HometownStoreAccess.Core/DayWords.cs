namespace HometownStoreAccess.Core
{
    /// <summary>
    /// The time-of-day word the game's screen shows while the shop is open, with its picture
    /// (UIPanelManager.FixedUpdate): Morning for the first 15% of the day, Daylight until 90%, then
    /// Evening, shortly before closing time.
    /// </summary>
    public static class DayWords
    {
        /// <summary>
        /// The game's text key for the word ("Phase Morning", "Phase Daylight" or "Phase Evening") at
        /// <paramref name="tick"/> of a day that lasts <paramref name="maxTick"/> ticks.
        /// </summary>
        public static string OpenDayKey(int tick, int maxTick)
        {
            // As the game works it out, in floats.
            float r = maxTick > 0 ? (float)tick / (float)maxTick : 0.5f;
            return r <= 0.15f ? "Phase Morning" : r < 0.9f ? "Phase Daylight" : "Phase Evening";
        }
    }
}
