namespace ChaosSurvivors;

/// <summary>
/// Stage-scoped audio suppression rules for Survivors quests (notably preventing Bahamut Versa
/// phase/gameover stingers from killing the Survivors stage BGM).
/// </summary>
internal static class SurvivorsAudioPolicy
{
    public static bool ShouldSuppressBgmEvent(string eventName, bool em7600Active)
    {
        if (string.IsNullOrEmpty(eventName)) return false;
        if (string.Equals(eventName, "BGM_OugiPL_8st_Out", StringComparison.Ordinal) ||
            string.Equals(eventName, "BGM_OugiPL_8st_In", StringComparison.Ordinal) ||
            string.Equals(eventName, "BGM_MainMenu_In", StringComparison.Ordinal))
            return true;
        return em7600Active && string.Equals(eventName, "BGM_OugiPL_Out", StringComparison.Ordinal);
    }

    public static bool ShouldSuppressSeEvent(string eventName) =>
        string.Equals(eventName, "em7600_gameover_jingle_on", StringComparison.Ordinal) ||
        string.Equals(eventName, "em7600_gameover_jingle_off", StringComparison.Ordinal);
}
