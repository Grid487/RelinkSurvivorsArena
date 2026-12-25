namespace ChaosSurvivors;

/// <summary>
/// Pure stage-gating rules for the Sir Barrold training sandbox, kept free of native state so RunChecks can test them.
/// Scanning the EntityTable for the practice dummy in every ordinary quest cost ~1.8M ReadProcessMemory syscalls/s on the main thread.
/// </summary>
internal static class TrainingGate
{
    internal const uint ArenaPhase = 0x701;
    // Verified against Relink 2.1.1 system/table/stagename.tbl:
    //   Folca:      0xc00 (nameHash 0xf86c8efa)
    //   Seedhollow: 0xd00..0xd03 (nameHash 0xb3ac56f2) and 0xd04 (Seedhollow plaza/sub-area, nameHash 0x5f224202)
    internal const uint FolcaPhase = 0xc00;
    internal const uint SeedhollowPhase = 0xd00;
    internal const uint SeedhollowPhaseLast = 0xd04;
    internal const uint TrainingPhase = 0xe90;
    internal const int TrainingQuestId = 0x601000;   // Sir Barrold Practice

    internal static bool IsFolcaPhase(uint phase) => phase == FolcaPhase;

    internal static bool IsSeedhollowPhase(uint phase) => phase >= SeedhollowPhase && phase <= SeedhollowPhaseLast;

    internal static bool IsTownPhase(uint phase) => IsFolcaPhase(phase) || IsSeedhollowPhase(phase);

    internal static string TownNameForPhase(uint phase) =>
        IsSeedhollowPhase(phase) ? "Seedhollow" : IsFolcaPhase(phase) ? "Folca" : string.Empty;

    internal static string? SelectTownBgmRestore(uint phase, uint capturedPhase, string? capturedEvent)
    {
        if (!IsTownPhase(phase))
            return null;
        bool sameTown = capturedPhase == phase ||
                        (IsSeedhollowPhase(phase) && IsSeedhollowPhase(capturedPhase));
        if (sameTown && !string.IsNullOrWhiteSpace(capturedEvent))
            return capturedEvent;
        return IsSeedhollowPhase(phase) ? "BGM_St_YellowTown1" : "BGM_St_RedTown1";
    }

    /// <summary>Only the practice stage, or an unknown stage with no active quest, can host the training dummy.</summary>
    internal static bool IsCandidate(bool isTarget, bool offline, bool faulted, bool unsupported,
        uint phase, bool hasQuestContext, int questId) =>
        !isTarget && offline && !faulted && !unsupported &&
        phase != 0 && !IsTownPhase(phase) && phase != ArenaPhase &&
        (phase == TrainingPhase || !hasQuestContext || questId == TrainingQuestId);
}
