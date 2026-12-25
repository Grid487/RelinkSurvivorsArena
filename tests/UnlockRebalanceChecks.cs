namespace ChaosSurvivors;

/// <summary>
/// Standalone regression checks for Item 2 (Wings of the Sky: 12 total evolutions across runs)
/// and Item 5 (rebalanced unlock thresholds, victory-only anti-cheese tracking, Hyper parity,
/// save backwards compatibility, and F5 Max/Reset invariants).
/// Entry point: <see cref="Run"/> (wire into <c>tests/Program.cs</c>).
/// </summary>
internal static class UnlockRebalanceChecks
{
    public static void Run()
    {
        static void Check(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException($"UnlockRebalanceChecks failed: {message}");
        }

        // 1. Wings of the Sky exact contract: 12 total evolutions across runs (NOT single-run best).
        var wings = UnlockCatalog.Find("atk_proto_bahamut");
        Check(wings is not null, "Missing atk_proto_bahamut unlock.");
        Check(UnlockCatalog.ProtoBahamutUnlockEvolutions == 12,
            $"Expected ProtoBahamutUnlockEvolutions == 12, got {UnlockCatalog.ProtoBahamutUnlockEvolutions}.");
        Check(wings!.ConditionText == "Evolve 12 attack spells in total, across runs.",
            $"Unexpected Wings of the Sky text: {wings.ConditionText}");
        var singleRunHigh = new UnlockProgressStats(0, 0, 0, 0, TotalEvolutions: 4, 0, 0, 0, 0, 0, 0, BestSingleRunEvolutions: 99, 0, CurrentRunEvolutions: 6);
        var (wCur, wTarget) = wings.Measure(singleRunHigh);
        Check(wCur == 4 && wTarget == 12,
            $"Wings of the Sky must measure TotalEvolutions (expected 4/12, got {wCur}/{wTarget}).");
        var summary7 = UnlockCatalog.BuildSummary(
            new UnlockProgressStats(0, 0, 0, 0, TotalEvolutions: 7, 0, 0, 0, 0, 0, 0, 0, 0),
            new HashSet<string>(StringComparer.Ordinal),
            new HashSet<string>(StringComparer.Ordinal),
            enforced: true);
        var wingsEntry = summary7.Entries.Single(e => e.Id == "atk_proto_bahamut");
        Check(wingsEntry.ProgressText == "7 / 12" && wingsEntry.State == UnlockState.Locked && !wingsEntry.Unlocked,
            $"Expected locked Wings progress '7 / 12', got '{wingsEntry.ProgressText}' ({wingsEntry.State}).");

        // 2. Lifetime accumulation across runs (3 + 4 + 4 = 11 locked, +1 = 12 claimable, claim grants Proto Bahamut).
        string accDir = Path.Combine(AppContext.BaseDirectory, $"gbfr-unlock-rebal-{Guid.NewGuid():N}");
        var logs = new List<string>();
        try
        {
            var store = new MetaProfileStore(accDir, logs.Add);
            Check(store.TrySaveUnlockProgress(0, 0, evolutionsAdded: 3, 0, 0, 0, 0, singleRunEvolutions: 3, 0),
                $"Save 1 failed: {string.Join("; ", logs)}");
            Check(store.TrySaveUnlockProgress(0, 0, evolutionsAdded: 4, 0, 0, 0, 0, singleRunEvolutions: 4, 0),
                $"Save 2 failed: {string.Join("; ", logs)}");
            Check(store.TrySaveUnlockProgress(0, 0, evolutionsAdded: 4, 0, 0, 0, 0, singleRunEvolutions: 4, 0),
                $"Save 3 failed: {string.Join("; ", logs)}");
            var reloaded11 = new MetaProfileStore(accDir, logs.Add);
            Check(reloaded11.UnlockStats.TotalEvolutions == 11,
                $"Expected 11 total evolutions across runs, got {reloaded11.UnlockStats.TotalEvolutions}.");
            Check(!UnlockCatalog.EvaluateNewlyUnlocked(reloaded11.UnlockStats, reloaded11.UnlockedIds, reloaded11.ClaimableIds)
                .Any(u => u.Id == "atk_proto_bahamut"),
                "Wings of the Sky unlocked early at 11 total evolutions.");
            Check(reloaded11.TrySaveUnlockProgress(0, 0, evolutionsAdded: 1, 0, 0, 0, 0, singleRunEvolutions: 1, 0),
                $"Save 4 failed: {string.Join("; ", logs)}");
            var newly12 = UnlockCatalog.EvaluateNewlyUnlocked(reloaded11.UnlockStats, reloaded11.UnlockedIds, reloaded11.ClaimableIds);
            Check(newly12.Any(u => u.Id == "atk_proto_bahamut"),
                "Wings of the Sky did not trigger at 12 total evolutions.");
            Check(reloaded11.TrySaveUnlockProgress(0, 0, 0, 0, 0, 0, 0, 0, 0, newClaimableIds: ["atk_proto_bahamut"]),
                $"Claimable save failed: {string.Join("; ", logs)}");
            Check(!UnlockCatalog.IsUpgradeUnlocked(UpgradeId.ProtoBahamut, reloaded11.UnlockedIds, enforce: true) &&
                  reloaded11.TryClaimUnlock("atk_proto_bahamut") &&
                  UnlockCatalog.IsUpgradeUnlocked(UpgradeId.ProtoBahamut, reloaded11.UnlockedIds, enforce: true),
                "Claiming Wings of the Sky must grant Proto Bahamut.");
        }
        finally { if (Directory.Exists(accDir)) Directory.Delete(accDir, true); }

        // 3. Backwards-compatible migration: pre-rebalance claimed unlocks stay claimed even when below new thresholds,
        // and missing optional totalVictories field deserializes cleanly as 0.
        string migDir = Path.Combine(AppContext.BaseDirectory, $"gbfr-unlock-mig-{Guid.NewGuid():N}");
        Directory.CreateDirectory(migDir);
        try
        {
            File.WriteAllText(Path.Combine(migDir, "survivors.profile.json"), $$"""
            {
              "schemaVersion": 1,
              "currency": 35499,
              "might": 10,
              "magnetism": 10,
              "fortune": 10,
              "completedRuns": ["{{Guid.NewGuid()}}", "{{Guid.NewGuid()}}"],
              "totalKills": 1500,
              "totalBossesDefeated": 5,
              "totalChestsOpened": 10,
              "totalEvolutions": 4,
              "bestSingleRunEvolutions": 4,
              "bestSurvivalSeconds": 1200,
              "unlockedIds": ["atk_proto_bahamut", "enc_rolan", "rune_adamant_bulwark"]
            }
            """);
            var mig = new MetaProfileStore(migDir, _ => { });
            Check(mig.TotalVictories == 0, $"Missing totalVictories should load as 0, got {mig.TotalVictories}.");
            Check(mig.UnlockedIds.Contains("atk_proto_bahamut") &&
                  mig.UnlockedIds.Contains("enc_rolan") &&
                  mig.UnlockedIds.Contains("rune_adamant_bulwark"),
                "Pre-existing claimed unlocks must remain claimed after rebalance.");
            var migSum = UnlockCatalog.BuildSummary(mig.UnlockStats, mig.UnlockedIds, mig.ClaimableIds, enforced: true);
            Check(migSum.Entries.Single(e => e.Id == "atk_proto_bahamut") is { State: UnlockState.Claimed, ProgressText: "12 / 12" },
                "Grandfathered Wings of the Sky should stay claimed and show 12 / 12.");
        }
        finally { if (Directory.Exists(migDir)) Directory.Delete(migDir, true); }

        // 4. Victory-only anti-cheese: CompletedRuns (abandons/defeats) must NOT unlock Rolan or Adamant Bulwark.
        var abandonedMany = new UnlockProgressStats(
            CompletedRuns: 10, TotalKills: 0, TotalBossesDefeated: 0, TotalChestsOpened: 0,
            TotalEvolutions: 0, TotalRunesPurchased: 0, TotalLegacyRanks: 0, TotalMimicKills: 0,
            BestSurvivalSeconds: 30, BestLevel: 1, BestSingleRunKills: 0, BestSingleRunEvolutions: 0,
            BestRunGold: 0, TotalVictories: 0);
        var noWins = UnlockCatalog.EvaluateNewlyUnlocked(abandonedMany, new HashSet<string>(), new HashSet<string>());
        Check(noWins.All(u => u.Id != "enc_rolan" && u.Id != "rune_adamant_bulwark" && u.Id != "pas_spell_echo"),
            "Abandoning/losing runs must not unlock victory-gated milestones.");
        var twoWins = abandonedMany with { TotalVictories = 2 };
        var atTwo = UnlockCatalog.EvaluateNewlyUnlocked(twoWins, new HashSet<string>(), new HashSet<string>());
        Check(atTwo.Any(u => u.Id == "enc_rolan") && atTwo.Any(u => u.Id == "pas_spell_echo") &&
              atTwo.All(u => u.Id != "rune_adamant_bulwark"),
            "2 victories should trigger Rolan and Spell Echo (not Adamant Bulwark).");
        var threeWins = abandonedMany with { TotalVictories = 3 };
        Check(UnlockCatalog.EvaluateNewlyUnlocked(threeWins, new HashSet<string>(), new HashSet<string>())
            .Any(u => u.Id == "rune_adamant_bulwark"),
            "3 victories should trigger Adamant Bulwark.");

        // 5. TrySaveRunMeta / TrySaveUnlockProgress victories round-trip, and F5 Max / Reset handle every target.
        string f5Dir = Path.Combine(AppContext.BaseDirectory, $"gbfr-unlock-f5-{Guid.NewGuid():N}");
        try
        {
            var store = new MetaProfileStore(f5Dir, _ => { });
            Check(store.TrySaveRunMeta(default, 0, 500, bossesDefeatedAdded: 1, victoriesAdded: 1),
                "TrySaveRunMeta with victoriesAdded failed.");
            Check(store.TotalVictories == 1 && store.UnlockStats.TotalVictories == 1,
                "TotalVictories did not persist from TrySaveRunMeta.");
            Check(store.TryMaxAllProgress(), "TryMaxAllProgress failed.");
            var maxed = new MetaProfileStore(f5Dir, _ => { });
            var maxSummary = UnlockCatalog.BuildSummary(maxed.UnlockStats, maxed.UnlockedIds, maxed.ClaimableIds, enforced: true);
            Check(maxSummary.UnlockedCount == 24 && maxSummary.ClaimableCount == 0,
                $"Expected 24/24 claimed after TryMaxAllProgress, got {maxSummary.UnlockedCount} claimed / {maxSummary.ClaimableCount} pending.");
            foreach (var def in UnlockCatalog.All)
            {
                var (cur, target) = def.Measure(maxed.UnlockStats);
                Check(cur >= target, $"TryMaxAllProgress stat below target for {def.Id}: {cur} < {target}.");
            }
            Check(maxed.TryResetAllProgress(), "TryResetAllProgress failed.");
            var reset = new MetaProfileStore(f5Dir, _ => { });
            Check(reset.TotalVictories == 0 && reset.UnlockStats.TotalEvolutions == 0 &&
                  reset.UnlockedIds.Count == 0 && reset.ClaimableIds.Count == 0,
                "TryResetAllProgress did not clear victories/evolutions/unlocks.");
        }
        finally { if (Directory.Exists(f5Dir)) Directory.Delete(f5Dir, true); }

        // 6. Hyper reachability invariant: no milestone requires > 900s survival without a victory path.
        var hyperFull = new UnlockProgressStats(
            CompletedRuns: 10, TotalKills: 50_000, TotalBossesDefeated: 50, TotalChestsOpened: 500,
            TotalEvolutions: 30, TotalRunesPurchased: 30, TotalLegacyRanks: 112, TotalMimicKills: 5,
            BestSurvivalSeconds: HyperMode.RunDurationSeconds, BestLevel: 55, BestSingleRunKills: 3_000,
            BestSingleRunEvolutions: 6, BestRunGold: 30_000, TotalVictories: 10);
        var hyperEmpty = new HashSet<string>(StringComparer.Ordinal);
        var hyperEarned = UnlockCatalog.EvaluateNewlyUnlocked(hyperFull, hyperEmpty, hyperEmpty);
        Check(hyperEarned.Count == UnlockCatalog.All.Length,
            $"Expected all {UnlockCatalog.All.Length} unlocks reachable in 15:00 Hyper runs, got {hyperEarned.Count}.");

        // 7. Catalog integrity and formatting checks.
        Check(UnlockCatalog.All.Length == 24, $"Expected 24 unlocks, got {UnlockCatalog.All.Length}.");
        Check(UnlockCatalog.All.Select(u => u.Id).Distinct(StringComparer.Ordinal).Count() == 24,
            "Duplicate unlock ID detected.");
        var zeroSum = UnlockCatalog.BuildSummary(default, hyperEmpty, hyperEmpty, enforced: true);
        foreach (var e in zeroSum.Entries)
        {
            bool isTime = e.ConditionText.Contains(":00", StringComparison.Ordinal);
            bool formattedTime = e.ProgressText.Contains(':', StringComparison.Ordinal);
            Check(isTime == formattedTime, $"Format mismatch for {e.Id}: cond='{e.ConditionText}' prog='{e.ProgressText}'.");
            Check(e.TargetProgress > 0 && e.CurrentProgress == 0, $"Bad zero summary for {e.Id}: {e.ProgressText}.");
        }
    }
}
