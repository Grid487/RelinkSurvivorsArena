using System.Numerics;
using System.Text.RegularExpressions;
using ChaosSurvivors;

/// <summary>
/// Regression tests for the opening-spawn multi-second freeze fix and all adversarial-review hardening invariants:
/// 1) DeferredAssetReleaser never invokes blocking ObjReadWithAppend::Release on unready handles during live play.
/// 2) DemandedVfxBankQueue serializes non-core VFX bank loads 1-at-a-time with cooldown, timeout failsafe, ShiftTimestamps, AlreadyReady, Failed, and RetryLater.
/// 3) VfxWarmupPolicy covers every attack, rune, 29-kit Hero Mastery (across both SkillMasteries.cs &amp; SkillMasteries.Engine.cs), and Rolan EX/spell-mod bank with zero duplicate channels.
/// 4) Source guards enforce non-blocking ReleaseAssetDirect, world-prop idle pruning, no quest-entry ExchangeCatalog.Load(), and ShiftFrozenTimers coverage.
/// 5) RunDirector &amp; TrainingSandbox warm ONLY owned items (Lapide alone at Wave 1) and warm newly acquired attacks, runes, masteries, and Rolan EX passives immediately.
/// </summary>
internal static class PreloadStutterChecks
{
    public static void Run()
    {
        DeferredReleaserNeverBlocksWhileUnready();
        DemandedVfxQueueSerializesAndRecovers();
        WarmupPolicyPacingAndBankCoverage();
        SourceRegressionGuards();
        OwnedTrackerEdgeCases();
        RunDirectorWarmsOnlyOwnedItems();
        TrainingSandboxWarmsOnAcquire();
    }

    private static void DeferredReleaserNeverBlocksWhileUnready()
    {
        var releaser = new DeferredAssetReleaser();
        var ready = new HashSet<nint>();
        var released = new List<nint>();

        Check(!releaser.ReleaseOrDefer(0x1001, ready.Contains, released.Add), "Unready handle should defer.");
        Check(!releaser.ReleaseOrDefer(0x1002, ready.Contains, released.Add), "Second unready handle should defer.");
        Check(!releaser.ReleaseOrDefer(0x1001, ready.Contains, released.Add), "Duplicate unready handle should defer.");
        Check(released.Count == 0 && releaser.PendingCount == 3,
            $"Expected 0 immediate releases and 3 pending (got {released.Count}/{releaser.PendingCount}).");

        Check(releaser.Pump(ready.Contains, released.Add, maxPerFrame: 2) == 0 && released.Count == 0,
            "Pump must not release unready handles.");

        ready.Add(0x2000);
        Check(releaser.ReleaseOrDefer(0x2000, ready.Contains, released.Add), "Ready handle should release immediately.");
        Check(released.SequenceEqual([0x2000]) && releaser.PendingCount == 3, "Ready handle should not remain pending.");

        ready.Add(0x1001);
        int drained = releaser.Pump(ready.Contains, released.Add, maxPerFrame: 1);
        Check(drained == 1 && releaser.PendingCount == 2, $"maxPerFrame=1 should drain 1 (drained={drained}).");
        drained = releaser.Pump(ready.Contains, released.Add, maxPerFrame: 2);
        Check(drained == 1 && releaser.PendingCount == 1, $"Second 0x1001 ref should drain cleanly (drained={drained}).");
        Check(released.Count(h => h == 0x1001) == 2, "Duplicate handle must emit exactly 2 Release() calls.");

        Check(releaser.ReleaseOrDefer(0x3000, ready.Contains, released.Add, allowBlocking: true),
            "allowBlocking must release immediately.");
        Check(released.Contains(0x3000), "allowBlocking release missing.");

        int flushed = releaser.FlushAll(released.Add);
        Check(flushed == 1 && releaser.PendingCount == 0 && released.Contains(0x1002),
            $"FlushAll must drain final unready handle (flushed={flushed}, pending={releaser.PendingCount}).");

        // FlushAll pops before invoking release so a throw mid-flush can never double-release an earlier handle.
        var throwReleaser = new DeferredAssetReleaser();
        throwReleaser.ReleaseOrDefer(0x4001, _ => false, _ => { });
        throwReleaser.ReleaseOrDefer(0x4002, _ => false, _ => { });
        var seen = new List<nint>();
        try
        {
            throwReleaser.FlushAll(h =>
            {
                seen.Add(h);
                if (seen.Count == 1) throw new InvalidOperationException("simulated native release fault");
            });
        }
        catch (InvalidOperationException) { }
        throwReleaser.FlushAll(seen.Add);
        Check(seen.Count == 2 && seen.Distinct().Count() == 2 && throwReleaser.PendingCount == 0,
            $"FlushAll must never double-release after a throw (seen=[{string.Join(",", seen)}]).");
    }

    private static void DemandedVfxQueueSerializesAndRecovers()
    {
        var q = new DemandedVfxBankQueue();
        var lapide = VfxWarmupPolicy.RequestForBankId(VfxWarmupPolicy.LapideBankId);
        var world = VfxWarmupPolicy.RequestForBankId(VfxWarmupPolicy.WorldSphereBankId);
        var already = new VfxBankRequest(0x10000u, VfxBankChannel.SkillSlot);
        var failed = new VfxBankRequest(0x11900u, VfxBankChannel.SkillSlot);
        var retryBank = new VfxBankRequest(0x10400u, VfxBankChannel.SkillSlot);
        var core = new VfxBankRequest(VfxWarmupPolicy.CoreBankId, VfxBankChannel.SkillSlot);

        Check(!q.Enqueue(new VfxBankRequest(0, VfxBankChannel.SkillSlot)), "Zero objectId must be ignored.");
        Check(!q.Enqueue(core), "Core resident bank 0x7c0000 must be ignored.");
        Check(q.Enqueue(lapide), "First enqueue must succeed.");
        Check(!q.Enqueue(lapide), "Duplicate enqueue must be deduplicated.");
        Check(q.Enqueue(world), "Second distinct bank must enqueue.");
        Check(q.Enqueue(already), "Third bank must enqueue.");
        Check(q.Enqueue(failed), "Fourth bank must enqueue.");
        Check(q.Enqueue(retryBank), "Fifth bank must enqueue.");
        Check(q.TotalDemanded == 5 && q.IsPendingOrLoading(lapide) && q.IsPendingOrLoading(world),
            "Queue tracking mismatch.");

        var ready = new HashSet<VfxBankRequest>();
        var started = new List<VfxBankRequest>();
        int retryAttempts = 0;
        long freq = 1_000;
        long t = 0;

        VfxBankStartOutcome Start(VfxBankRequest r)
        {
            if (r == already)
            {
                started.Add(r);
                ready.Add(r);
                return VfxBankStartOutcome.AlreadyReady;
            }
            if (r == failed) return VfxBankStartOutcome.Failed;
            if (r == retryBank && retryAttempts++ == 0)
                return VfxBankStartOutcome.RetryLater;
            started.Add(r);
            return VfxBankStartOutcome.Started;
        }

        // Frame 0: starts ONLY lapide (bank #1).
        Check(q.Pump(t, freq, ready.Contains, Start), "Expected lapide to start.");
        Check(started.SequenceEqual([lapide]) && q.HasInFlight && q.IsPendingOrLoading(lapide),
            "Only lapide may start while in-flight.");

        // Pause for 5 seconds and shift timestamps: in-flight must NOT time out while paused!
        t += 5_000;
        q.ShiftTimestamps(5_000);
        Check(!q.Pump(t, freq, ready.Contains, Start) && q.HasInFlight && started.Count == 1,
            "ShiftTimestamps must keep in-flight bank serialized across long pauses.");

        // Negative clock delta must not prematurely expire.
        Check(!q.Pump(t - 500, freq, ready.Contains, Start) && q.HasInFlight,
            "Negative timestamp delta must not prematurely time out.");

        // Lapide finishes loading -> clears in-flight and enters 4-frame cooldown.
        ready.Add(lapide);
        t += 100;
        Check(!q.Pump(t, freq, ready.Contains, Start) && !q.HasInFlight,
            "Completion frame must clear in-flight and enter cooldown.");
        for (int c = 0; c < VfxWarmupPolicy.DemandedVfxCooldownFrames; c++)
        {
            t += 16;
            Check(!q.Pump(t, freq, ready.Contains, Start), $"Cooldown frame {c} must hold.");
        }

        // Next frame starts world (bank #2).
        t += 16;
        Check(q.Pump(t, freq, ready.Contains, Start) && started.SequenceEqual([lapide, world]),
            "World bank should start after cooldown.");

        // timestampFrequency <= 0 treats in-flight as timed-out safely (no divide-by-zero).
        Check(!q.Pump(t, 0, ready.Contains, Start) && !q.HasInFlight,
            "Zero frequency must gracefully clear in-flight without division by zero.");
        for (int c = 0; c < VfxWarmupPolicy.DemandedVfxCooldownFrames; c++)
            Check(!q.Pump(t, freq, ready.Contains, Start), "Post-timeout cooldown must hold.");

        // AlreadyReady returns true, sets cooldown, and does NOT leave HasInFlight set.
        Check(q.Pump(t, freq, ready.Contains, Start) && !q.HasInFlight && started.Contains(already),
            "AlreadyReady must not stay in-flight.");
        for (int c = 0; c < VfxWarmupPolicy.DemandedVfxCooldownFrames; c++)
            Check(!q.Pump(t, freq, ready.Contains, Start), "Post-AlreadyReady cooldown must hold.");

        // Failed skips straight to retryBank in the same Pump; retryBank returns RetryLater -> re-queued with cooldown.
        Check(!q.Pump(t, freq, ready.Contains, Start) && q.IsPendingOrLoading(retryBank) && !q.IsPendingOrLoading(failed),
            "Failed must advance to retryBank and RetryLater must re-enqueue.");
        for (int c = 0; c < VfxWarmupPolicy.DemandedVfxCooldownFrames; c++)
            Check(!q.Pump(t, freq, ready.Contains, Start), "Post-RetryLater cooldown must hold.");

        // Second attempt on retryBank succeeds.
        Check(q.Pump(t, freq, ready.Contains, Start) && started.SequenceEqual([lapide, world, already, retryBank]),
            "RetryLater bank must succeed on retry.");

        q.Reset();
        Check(q.QueuedCount == 0 && !q.HasInFlight && q.TotalDemanded == 0, "Reset must clear queue state.");
    }

    private static void WarmupPolicyPacingAndBankCoverage()
    {
        for (int c = 0; c < VfxWarmupPolicy.OpeningEnemyCreateThreshold; c++)
            Check(VfxWarmupPolicy.MaxCreatesForContextCount(c, isTraining: false) == 1,
                $"Opening enemy #{c} must cap at 1 create/frame.");
        Check(VfxWarmupPolicy.MaxCreatesForContextCount(VfxWarmupPolicy.OpeningEnemyCreateThreshold, isTraining: false) == 2,
            "Steady-state must allow 2 creates/frame.");
        Check(VfxWarmupPolicy.MaxCreatesForContextCount(0, isTraining: true) == 2,
            "Training sandbox should use steady-state create cap.");

        // Verify staggered world-prop delays strictly increase and beat real Hyper arrivals derived from DifficultyCatalog / WagerSystem.
        WorldPropPreloadKind[] order =
        [
            WorldPropPreloadKind.XpCrystal,
            WorldPropPreloadKind.TreasureChest,
            WorldPropPreloadKind.Sierokarte,
            WorldPropPreloadKind.Historiath,
            WorldPropPreloadKind.WagerAltar,
            WorldPropPreloadKind.Rolan
        ];
        double prevDelay = 0.0;
        foreach (var kind in order)
        {
            double delay = VfxWarmupPolicy.BackgroundPreloadDelaySeconds(kind);
            Check(delay > prevDelay, $"World prop {kind} delay ({delay}s) must strictly exceed previous ({prevDelay}s).");
            prevDelay = delay;
        }
        var fastestHyper = DifficultyCatalog.Get(QuestDifficulty.Insanity, hyper: true);
        int earliestSiero = fastestHyper.SierokarteIntervalSeconds;
        int earliestHistoriath = fastestHyper.HistoriathFirstSeconds;
        int earliestRolan = fastestHyper.RolanCadenceStartElapsedSeconds;
        Check(VfxWarmupPolicy.BackgroundPreloadDelaySeconds(WorldPropPreloadKind.Sierokarte) < earliestSiero,
            $"Sierokarte preload must precede fastest Hyper arrival ({earliestSiero}s).");
        Check(VfxWarmupPolicy.BackgroundPreloadDelaySeconds(WorldPropPreloadKind.Historiath) < earliestHistoriath,
            $"Historiath preload must precede fastest Hyper arrival ({earliestHistoriath}s).");
        Check(VfxWarmupPolicy.BackgroundPreloadDelaySeconds(WorldPropPreloadKind.Rolan) < earliestRolan,
            $"Rolan preload must precede fastest Hyper arrival ({earliestRolan}s).");

        // Canonical single-channel routing (no duplicate 0x28000 / 0x28300 SkillSlot channels).
        Check(VfxWarmupPolicy.RequestForBankId(VfxWarmupPolicy.LapideBankId).Channel == VfxBankChannel.SpecialLapide &&
              VfxWarmupPolicy.RequestForBankId(VfxWarmupPolicy.PhantomFlurryBankId).Channel == VfxBankChannel.SpecialPhantom &&
              VfxWarmupPolicy.RequestForBankId(VfxWarmupPolicy.WorldSphereBankId).Channel == VfxBankChannel.SpecialWorld &&
              VfxWarmupPolicy.RequestForBankId(VfxWarmupPolicy.GatekeeperBankId).Channel == VfxBankChannel.SkillSlot,
            "RequestForBankId canonical channel mapping mismatch.");

        // Exhaustive Attack spell bank checks.
        Check(VfxWarmupPolicy.BanksForAttack(UpgradeId.Lapide).ToArray().SequenceEqual([new(VfxWarmupPolicy.LapideBankId, VfxBankChannel.SpecialLapide)]), "Lapide banks mismatch.");
        Check(VfxWarmupPolicy.BanksForAttack(UpgradeId.PhantomFlurry).ToArray().SequenceEqual([new(VfxWarmupPolicy.PhantomFlurryBankId, VfxBankChannel.SpecialPhantom)]), "PhantomFlurry banks mismatch.");
        foreach (var worldSpell in new[] { UpgradeId.WorldSphere, UpgradeId.EventHorizon, UpgradeId.PrismFracture, UpgradeId.Stormcaller })
            Check(VfxWarmupPolicy.BanksForAttack(worldSpell).ToArray().SequenceEqual([new(VfxWarmupPolicy.WorldSphereBankId, VfxBankChannel.SpecialWorld)]), $"{worldSpell} banks mismatch.");
        Check(VfxWarmupPolicy.BanksForAttack(UpgradeId.GatekeeperSpin).ToArray().SequenceEqual([new(VfxWarmupPolicy.GatekeeperBankId, VfxBankChannel.SkillSlot)]), "GatekeeperSpin banks mismatch.");
        Check(VfxWarmupPolicy.BanksForAttack(UpgradeId.ResonanceRing).ToArray().SequenceEqual([new(VfxWarmupPolicy.ResonanceRingBankId, VfxBankChannel.SkillSlot)]), "ResonanceRing banks mismatch.");
        Check(VfxWarmupPolicy.BanksForAttack(UpgradeId.ProtoBahamut).ToArray().SequenceEqual([
            new(VfxWarmupPolicy.ProtoBahamutBankId, VfxBankChannel.SkillSlot),
            new(VfxWarmupPolicy.ProtoBahamutEvoBankId, VfxBankChannel.SkillSlot),
            new(VfxWarmupPolicy.ProtoBahamutExplosionBankId, VfxBankChannel.SkillSlot)
        ]), "ProtoBahamut banks mismatch.");

        string repoRoot = FindRepoRoot();
        string actorsText = File.ReadAllText(Path.Combine(repoRoot, "Native", "NativeActors.cs"));
        string engineText = File.ReadAllText(Path.Combine(repoRoot, "Run", "SkillMasteries.Engine.cs"));
        string masteriesText = File.ReadAllText(Path.Combine(repoRoot, "Run", "SkillMasteries.cs"));
        string rolanText = File.ReadAllText(Path.Combine(repoRoot, "Run", "RolanState.cs"));

        var constMap = new Dictionary<string, uint>(StringComparer.Ordinal);
        foreach (Match m in Regex.Matches(actorsText, @"private const uint (\w+)\s*=\s*0x([0-9a-fA-F]+)u?;"))
            constMap[m.Groups[1].Value] = Convert.ToUInt32(m.Groups[2].Value, 16);

        uint ParseBankToken(string tok) => tok.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? Convert.ToUInt32(tok.TrimEnd('u', 'U')[2..], 16)
            : constMap[tok];

        int banksStart = actorsText.IndexOf("_skillVfxBanks =", StringComparison.Ordinal);
        int banksEnd = actorsText.IndexOf("];", banksStart, StringComparison.Ordinal);
        Check(banksStart > 0 && banksEnd > banksStart, "Could not locate _skillVfxBanks in NativeActors.cs.");
        var registeredSkillBanks = new HashSet<uint>();
        foreach (Match m in Regex.Matches(actorsText[banksStart..banksEnd], @"new\(\s*(0x[0-9a-fA-F]+u?|\w+)\s*,"))
            registeredSkillBanks.Add(ParseBankToken(m.Groups[1].Value));

        // Ensure duplicate special channels (0x28000 / 0x28300) were NOT duplicated in _skillVfxBanks.
        Check(!registeredSkillBanks.Contains(VfxWarmupPolicy.LapideBankId) &&
              !registeredSkillBanks.Contains(VfxWarmupPolicy.WorldSphereBankId),
            "0x28000 and 0x28300 must live exclusively in SpecialLapide/SpecialWorld, not duplicated in _skillVfxBanks.");

        // Cross-check ALL 13 Runes against NativeActors.TryMapRuneSkillVfx (exact bank ID match!).
        int runeMapStart = actorsText.IndexOf("TryMapRuneSkillVfx(", StringComparison.Ordinal);
        int runeMapEnd = actorsText.IndexOf("TryMapMasterySkillVfx(", runeMapStart, StringComparison.Ordinal);
        Check(runeMapStart > 0 && runeMapEnd > runeMapStart, "Could not locate TryMapRuneSkillVfx in NativeActors.cs.");
        var runeBankByMarker = new Dictionary<string, uint>(StringComparer.Ordinal);
        foreach (Match m in Regex.Matches(actorsText[runeMapStart..runeMapEnd],
            @"case MarkerKind\.(Rune\w+):\s*bankObjectId\s*=\s*(0x[0-9a-fA-F]+u?|\w+);"))
            runeBankByMarker[m.Groups[1].Value] = ParseBankToken(m.Groups[2].Value);

        foreach (var rune in RuneCatalog.All)
        {
            uint policyBank = VfxWarmupPolicy.BankObjectIdForRune(rune.Id);
            Check(policyBank != 0 && registeredSkillBanks.Contains(policyBank),
                $"Rune {rune.Id} bank 0x{policyBank:x} missing or unregistered.");
            string expectedMarker = "Rune" + rune.Id;
            Check(runeBankByMarker.TryGetValue(expectedMarker, out uint nativeBank) && nativeBank == policyBank,
                $"Rune {rune.Id} bank mismatch: VfxWarmupPolicy=0x{policyBank:x}, NativeActors=0x{nativeBank:x}.");
        }

        // Verify every Mastery kit bank & Rolan EX bank resolves to either a Special channel or _skillVfxBanks.
        bool IsSupportedBank(uint bank)
        {
            var req = VfxWarmupPolicy.RequestForBankId(bank);
            return req.Channel != VfxBankChannel.SkillSlot || registeredSkillBanks.Contains(bank);
        }
        foreach (HeroMasteryKit kit in Enum.GetValues<HeroMasteryKit>())
            foreach (uint bank in VfxWarmupPolicy.BankObjectIdsForMasteryKit(kit))
                Check(IsSupportedBank(bank), $"Mastery kit {kit} bank 0x{bank:x} is not supported in NativeActors.");
        foreach (uint rolanBank in new[] { VfxWarmupPolicy.RolanArmorExBankId, VfxWarmupPolicy.RolanMartialForceExBankId, VfxWarmupPolicy.RolanVitalityExBankId })
            Check(IsSupportedBank(rolanBank), $"Rolan bank 0x{rolanBank:x} is not supported in NativeActors.");

        // Parse legacy TryMapMasterySkillVfx switch in NativeActors.cs.
        int mapStart = actorsText.IndexOf("TryMapMasterySkillVfx(", StringComparison.Ordinal);
        int mapEnd = actorsText.IndexOf("internal readonly record struct MasteryVfxProfile", mapStart, StringComparison.Ordinal);
        Check(mapStart > 0 && mapEnd > mapStart, "Could not locate TryMapMasterySkillVfx in NativeActors.cs.");
        var legacyMasteryBanks = new Dictionary<MarkerKind, uint>();
        foreach (Match m in Regex.Matches(actorsText[mapStart..mapEnd],
            @"case MarkerKind\.(Mastery\w+):\s*bankObjectId\s*=\s*(0x[0-9a-fA-F]+u?|\w+);"))
        {
            if (Enum.TryParse<MarkerKind>(m.Groups[1].Value, out var mk))
                legacyMasteryBanks[mk] = ParseBankToken(m.Groups[2].Value);
        }

        uint ResolveMarkerBank(MarkerKind mk) =>
            MasteryPresentation.TryGet(mk, out var authored) ? authored.BankId
            : legacyMasteryBanks.TryGetValue(mk, out uint legacy) ? legacy
            : runeBankByMarker.GetValueOrDefault(mk.ToString());

        // Verify every MarkerKind.Mastery* emitted in SkillMasteries.Engine.cs (case HeroMasteryKit.X:) AND SkillMasteries.cs (Katalina cross-ally) is covered.
        var kitBlocks = Regex.Matches(engineText, @"case HeroMasteryKit\.(\w+):");
        for (int k = 0; k < kitBlocks.Count; k++)
        {
            var kit = Enum.Parse<HeroMasteryKit>(kitBlocks[k].Groups[1].Value);
            int start = kitBlocks[k].Index;
            int end = k + 1 < kitBlocks.Count ? kitBlocks[k + 1].Index : engineText.Length;
            // Stop at the enclosing switch closing brace if this is the last case of a switch.
            int nextSwitch = engineText.IndexOf("private ", start + 1, StringComparison.Ordinal);
            if (nextSwitch > start && nextSwitch < end) end = nextSwitch;
            var expectedBanks = new HashSet<uint>(VfxWarmupPolicy.BankObjectIdsForMasteryKit(kit).ToArray());
            foreach (Match mm in Regex.Matches(engineText[start..end], @"MarkerKind\.(Mastery\w+)"))
            {
                if (!Enum.TryParse<MarkerKind>(mm.Groups[1].Value, out var mk)) continue;
                uint bankId = ResolveMarkerBank(mk);
                if (bankId == 0 || bankId == VfxWarmupPolicy.CoreBankId) continue;
                Check(expectedBanks.Contains(bankId),
                    $"Mastery kit {kit} emits {mk} (bank 0x{bankId:x}) missing from BankObjectIdsForMasteryKit({kit}).");
            }
        }
        // Check SkillMasteries.cs cross-ally Mastery* VFX emissions (Katalina).
        var katalinaBanks = new HashSet<uint>(VfxWarmupPolicy.BankObjectIdsForMasteryKit(HeroMasteryKit.Katalina).ToArray());
        foreach (Match mm in Regex.Matches(masteriesText, @"(?:QueueBurst|QueueDotZone|QueueChain|QueueProjectile|QueueExpandingRing)\([^;\n]*MarkerKind\.(Mastery\w+)"))
        {
            if (!Enum.TryParse<MarkerKind>(mm.Groups[1].Value, out var mk)) continue;
            uint bankId = ResolveMarkerBank(mk);
            if (bankId == 0 || bankId == VfxWarmupPolicy.CoreBankId) continue;
            Check(katalinaBanks.Contains(bankId),
                $"SkillMasteries.cs emits {mk} (bank 0x{bankId:x}) missing from Katalina warmup banks.");
        }
        // Check RolanState.cs non-core markers are all covered by VfxWarmupPolicy.Rolan* constants.
        HashSet<uint> rolanCovered = [VfxWarmupPolicy.RolanArmorExBankId, VfxWarmupPolicy.RolanMartialForceExBankId, VfxWarmupPolicy.RolanVitalityExBankId];
        foreach (Match mm in Regex.Matches(rolanText, @"MarkerKind\.(Mastery\w+|Rune\w+)"))
        {
            if (!Enum.TryParse<MarkerKind>(mm.Groups[1].Value, out var mk)) continue;
            uint bankId = ResolveMarkerBank(mk);
            if (bankId == 0 || bankId == VfxWarmupPolicy.CoreBankId) continue;
            Check(rolanCovered.Contains(bankId),
                $"RolanState.cs emits {mk} (bank 0x{bankId:x}) which is not warmed by Rolan EX/spell-mod warmup.");
        }
    }

    private static void SourceRegressionGuards()
    {
        string repoRoot = FindRepoRoot();
        string actorsText = File.ReadAllText(Path.Combine(repoRoot, "Native", "NativeActors.cs"));
        string worldPropsText = File.ReadAllText(Path.Combine(repoRoot, "Native", "NativeWorldProps.cs"));
        string bridgeText = File.ReadAllText(Path.Combine(repoRoot, "Native", "NativeBridge.cs"));
        string vfxDebugText = File.ReadAllText(Path.Combine(repoRoot, "Native", "NativeVfxDebug.cs"));
        string questText = File.ReadAllText(Path.Combine(repoRoot, "Native", "NativeQuest.cs"));
        string directorText = File.ReadAllText(Path.Combine(repoRoot, "Run", "RunDirector.cs"));
        string overlayText = File.ReadAllText(Path.Combine(repoRoot, "Ui", "SurvivorOverlay.cs"));

        Check(!actorsText.Contains("SecondaryPreloadsAllowed", StringComparison.Ordinal) &&
              !worldPropsText.Contains("SecondaryPreloadsAllowed", StringComparison.Ordinal),
            "Old Wave-1 SecondaryPreloadsAllowed avalanche must not return.");
        Check(!actorsText.Contains("OpeningWaveReadyCount", StringComparison.Ordinal),
            "NativeActors.cs must not release early mob preloads at OpeningWaveReadyCount.");

        // Forbid raw direct ObjReadWithAppend::Release invocation outside ReleaseAssetDirect.
        const string rawReleasePattern = "((delegate* unmanaged<nint, void>)release)";
        Check(Regex.Matches(actorsText, Regex.Escape(rawReleasePattern)).Count == 1,
            "NativeActors.cs must invoke raw ObjRead release ONLY inside ReleaseAssetDirect.");
        Check(!worldPropsText.Contains(rawReleasePattern, StringComparison.Ordinal) &&
              !vfxDebugText.Contains(rawReleasePattern, StringComparison.Ordinal) &&
              !bridgeText.Contains(rawReleasePattern, StringComparison.Ordinal),
            "Raw ObjRead release found outside ReleaseAssetDirect.");

        // PumpEarlyMobPreload must never release early mob preloads mid-quest.
        int pumpEarlyIdx = actorsText.IndexOf("private void PumpEarlyMobPreload()", StringComparison.Ordinal);
        int pumpEarlyEnd = actorsText.IndexOf("private void ReleaseEarlyMobPreloadAssets", pumpEarlyIdx, StringComparison.Ordinal);
        Check(pumpEarlyIdx > 0 && pumpEarlyEnd > pumpEarlyIdx &&
              !actorsText[pumpEarlyIdx..pumpEarlyEnd].Contains("ReleaseEarlyMobPreloadAssets", StringComparison.Ordinal),
            "PumpEarlyMobPreload must NEVER release early mob assets mid-quest.");

        // PumpPendingEffects must not bulk-preload VFX banks.
        int pumpFxIdx = actorsText.IndexOf("private void PumpPendingEffects()", StringComparison.Ordinal);
        int pumpFxEnd = actorsText.IndexOf("private nint LoadCombatAnchor()", pumpFxIdx, StringComparison.Ordinal);
        Check(pumpFxIdx > 0 && pumpFxEnd > pumpFxIdx &&
              !actorsText[pumpFxIdx..pumpFxEnd].Contains("LoadObject", StringComparison.Ordinal) &&
              !actorsText[pumpFxIdx..pumpFxEnd].Contains("RequestSkillVfxBank", StringComparison.Ordinal),
            "PumpPendingEffects must not bulk-preload VFX banks.");

        // ShiftFrozenTimers must shift DemandedVfxBankQueue + world-prop & readiness anchors.
        int shiftIdx = actorsText.IndexOf("private void ShiftFrozenTimers(", StringComparison.Ordinal);
        int shiftEnd = actorsText.IndexOf("private long _lastEffectPumpAt;", shiftIdx, StringComparison.Ordinal);
        Check(shiftIdx > 0 && shiftEnd > shiftIdx, "ShiftFrozenTimers missing.");
        string shiftBody = actorsText[shiftIdx..shiftEnd];
        Check(shiftBody.Contains("_vfxBankQueue.ShiftTimestamps", StringComparison.Ordinal) &&
              shiftBody.Contains("_activeWorldPropStartedAt", StringComparison.Ordinal) &&
              shiftBody.Contains("_questReadyAt", StringComparison.Ordinal),
            "ShiftFrozenTimers must shift VFX queue, world-prop, and quest-ready timestamps.");

        // PruneInactiveEffects must prune and release idle world-prop assets when leaving quest/sandbox (C1).
        int pruneIdx = actorsText.IndexOf("private void PruneInactiveEffects()", StringComparison.Ordinal);
        Check(pruneIdx > 0 && actorsText[pruneIdx..(pruneIdx + 600)].Contains("PruneInactiveWorldProps()", StringComparison.Ordinal),
            "PruneInactiveEffects must call PruneInactiveWorldProps() to prevent world-prop asset leaks.");

        // LeaveTrainingSandbox must support stageExit flush (C2) and ObserveVfxDebugPhase must flush across stage transitions.
        Check(bridgeText.Contains("LeaveTrainingSandbox(stageExit: true)", StringComparison.Ordinal),
            "Stage exits from Training Sandbox must flush deferred releases.");
        Check(vfxDebugText.Contains("FlushDeferredAssetReleases()", StringComparison.Ordinal),
            "ObserveVfxDebugPhase must flush deferred releases across stage transitions.");
        Check(questText.Contains("ClearPendingEffects(allowBlocking: false)", StringComparison.Ordinal),
            "NativeQuest.TryClear must release pending effects non-blocking during victory transition.");

        // EnsureTransmarvelVoucher must NOT trigger synchronous ExchangeCatalog.Load (13.7 MB data.i parse) on quest entry (C3).
        int voucherIdx = directorText.IndexOf("private ExchangeCatalogItem EnsureTransmarvelVoucher(", StringComparison.Ordinal);
        int voucherEnd = directorText.IndexOf("private int ReadNativeVouchers(", voucherIdx, StringComparison.Ordinal);
        Check(voucherIdx > 0 && voucherEnd > voucherIdx &&
              !directorText[voucherIdx..voucherEnd].Contains("EnsureExchangeCatalog", StringComparison.Ordinal),
            "EnsureTransmarvelVoucher must NEVER call EnsureExchangeCatalog (synchronous 13.7 MB data.i parse on quest entry).");

        // SurvivorOverlay must trickle-upload packed UI atlas sheets while idle in town (H6).
        Check(overlayText.Contains("_ui?.Upload(_device, max: 1);", StringComparison.Ordinal),
            "SurvivorOverlay must trickle-upload UI sheets while idle in town so first quest frame has zero GPU upload hitch.");
    }

    private static void OwnedTrackerEdgeCases()
    {
        var game = new FakeBridge();
        var progression = new Progression(new RunRandom(7), default);
        var runes = new RuneLoadout { FreeSandboxShop = true };
        var masteries = new SkillMasteryLoadout { FreeSandboxShop = true };
        var rolan = new RolanState { FreeSandboxShop = true };
        var tracker = new OwnedVfxWarmupTracker();

        // PartyMembers empty initially: equipping Mastery on slot 1 waits until PartyMembers resolves hero ID!
        masteries.SetMasteryRankSandbox(1, SkillMasteryStyle.Insight, 1);
        tracker.Sync(game, game.Frame with { PartyMembers = [] }, progression, runes, masteries, rolan);
        Check(game.WarmedAttacks.SequenceEqual([UpgradeId.Lapide]) && game.WarmedMasteryKits.Count == 0,
            "Mastery warmup must defer cleanly when PartyMembers is not populated yet.");

        // Populate slot 0 (Skyfarer 0) and slot 1 (Fediel 0x12900) on a later tick -> Fediel warms once.
        masteries.SetMasteryRankSandbox(0, SkillMasteryStyle.Insight, 1);
        var populatedFrame = game.Frame with
        {
            PartyMembers =
            [
                new PartyMemberInfo(0, "ModdedBoss", Vector3.Zero, 1000, 10000, 10000, true, 0u),
                new PartyMemberInfo(1, "Fediel", Vector3.Zero, 1000, 10000, 10000, true, 0x12900u)
            ]
        };
        tracker.Sync(game, populatedFrame, progression, runes, masteries, rolan);
        tracker.Sync(game, populatedFrame, progression, runes, masteries, rolan);
        Check(game.WarmedMasteryKits.SequenceEqual([HeroMasteryKit.Skyfarer, HeroMasteryKit.Fediel]),
            $"Expected Skyfarer + Fediel warmed once each (got [{string.Join(", ", game.WarmedMasteryKits)}]).");

        // Rolan EX promotions warm Armor (0x10000), MartialForce (0x22200), and Vitality (0x10d0200) once each.
        rolan.ToggleAllPassivesExSandbox(progression);
        tracker.Sync(game, populatedFrame, progression, runes, masteries, rolan);
        tracker.Sync(game, populatedFrame, progression, runes, masteries, rolan);
        Check(game.WarmedVfxBanks.SequenceEqual([
            VfxWarmupPolicy.RolanArmorExBankId,
            VfxWarmupPolicy.RolanMartialForceExBankId,
            VfxWarmupPolicy.RolanVitalityExBankId
        ]), $"Rolan EX warmup banks mismatch (got [{string.Join(", ", game.WarmedVfxBanks.Select(b => $"0x{b:x}"))}]).");
    }

    private static void RunDirectorWarmsOnlyOwnedItems()
    {
        using var dir = new TestDirectory();
        var game = new FakeBridge { CanDamage = false, NaturalKills = false };
        var director = new RunDirector(dir.Path, new SurvivorSettings(1800, 300, 12, 42, UseNativeConfluxUi: false), _ => { });
        for (int i = 0; i < 12; i++)
        {
            game.Advance();
            director.Tick(game, 0.1, null, false);
        }
        Check(game.WarmedAttacks.SequenceEqual([UpgradeId.Lapide]),
            $"At Wave 1, ONLY Lapide should be warmed (got [{string.Join(", ", game.WarmedAttacks)}]).");
        Check(game.WarmedRunes.Count == 0 && game.WarmedMasteryKits.Count == 0 && game.WarmedVfxBanks.Count == 0,
            $"Zero unowned runes/masteries/rolan banks may warm at Wave 1.");
        director.Release(game);
    }

    private static void TrainingSandboxWarmsOnAcquire()
    {
        using var dir = new TestDirectory();
        var store = new MetaProfileStore(dir.Path, _ => { });
        var game = new FakeBridge
        {
            InQuest = false,
            IsTraining = true,
            HasTrainingDummy = true,
            PartyMembers = [new PartyMemberInfo(0, "Seofon", Vector3.Zero, 1000, 10000, 10000, true, 0x12200u)]
        };
        int nextReq = 1;
        var sandbox = new TrainingSandbox(store, () => nextReq++, _ => { });
        game.Advance();
        sandbox.Tick(game, game.Frame, 0.05, null, new TrainingCommand(TrainingCommandKind.Enable), overlayUiAvailable: true);
        Check(game.WarmedAttacks.SequenceEqual([UpgradeId.Lapide]),
            $"Sandbox entry should warm only Lapide initially (got [{string.Join(", ", game.WarmedAttacks)}]).");
        Check(game.WarmedRunes.Count == 0 && game.WarmedMasteryKits.Count == 0 && game.WarmedVfxBanks.Count == 0,
            "Sandbox entry must not warm unowned runes/masteries/rolan banks.");

        game.Advance();
        sandbox.Tick(game, game.Frame, 0.05, null, new TrainingCommand(TrainingCommandKind.SetSpellRank, (int)UpgradeId.WorldSphere, 1), true);
        game.Advance();
        sandbox.Tick(game, game.Frame, 0.05, null, null, true);
        Check(game.WarmedAttacks.Count(a => a == UpgradeId.WorldSphere) == 1,
            "WorldSphere must warm exactly once on acquire.");

        game.Advance();
        sandbox.Tick(game, game.Frame, 0.05, null, new TrainingCommand(TrainingCommandKind.SetRuneStars, 0, (int)RuneId.ExplosiveCounter, 1), true);
        Check(game.WarmedRunes.SequenceEqual([RuneId.ExplosiveCounter]),
            "ExplosiveCounter rune must warm once on acquire.");

        game.Advance();
        sandbox.Tick(game, game.Frame, 0.05, null, new TrainingCommand(TrainingCommandKind.SetMasteryRank, 0, (int)SkillMasteryStyle.Insight, 1), true);
        Check(game.WarmedMasteryKits.SequenceEqual([HeroMasteryKit.Seofon]),
            "Seofon mastery kit must warm once on acquire.");

        game.Advance();
        sandbox.Tick(game, game.Frame, 0.05, null, new TrainingCommand(TrainingCommandKind.ToggleAllPassivesEx), true);
        Check(game.WarmedVfxBanks.Contains(VfxWarmupPolicy.RolanArmorExBankId) &&
              game.WarmedVfxBanks.Contains(VfxWarmupPolicy.RolanMartialForceExBankId) &&
              game.WarmedVfxBanks.Contains(VfxWarmupPolicy.RolanVitalityExBankId),
            "Sandbox ToggleAllPassivesEx must warm all 3 Rolan EX VFX banks.");

        sandbox.Leave(game);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "gbfr.chaos.survivors.csproj")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate gbfr.chaos.survivors repository root.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
