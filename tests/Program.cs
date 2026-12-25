using System.Numerics;
using System.Text.Json.Nodes;
using ChaosSurvivors;

if (args is ["--attack-bindings", var plugin, var executable])
    return NativeAttackChecks.Verify(plugin, executable);
if (args is ["--first-launch", var folder, var interfaces])
    return FirstLaunchChecks.Verify(folder, interfaces);
if (args is ["--stress", var firstSeed, var seedCount])
    return StressChecks.Long(int.Parse(firstSeed), int.Parse(seedCount));

var checks = new (string Name, Action Run)[]
{
    ("NPC shop wall clock, earned budget, roll grace and sandbox exemption", ShopSessionChecks.Run),
    ("Rolan shield debits and once-only Second Wind across feedback backlog and reset", RolanDefenseAccountingChecks.Run),
    ("Durable and idempotent earned payout recovery after save refusal or restart", PendingPayoutChecks.Run),
    ("Balance pass invariants", BalancePassInvariants),
    ("30-minute replay with 7 escalating boss slots, wave level scaling, and actor budgets", FullRuns),
    ("6-minute run, overlapping timers, and bounded native clear refusal", SixMinutes),
    ("1-4 party member support and ApplyPartyPassives distribution", PartySupport),
    ("Strict 6 attack + 6 passive slot caps and spell evolutions", SlotCapsAndEvolutions),
    ("Native Conflux UI offer lifecycle and automatic ImGui fallback", NativeConfluxAndFallback),
    ("Boss-dropped and periodic timed treasure boxes", TreasureBoxes),
    ("Native pause, chained choices, stale input, reroll, and overlay failure", UpgradePause),
    ("F4 overlay loss releases only owned pause and ignores stale toggles", RecoveryChecks.Briefing),
    ("Sandbox overlay loss unwinds menus, pause and zoom", RecoveryChecks.Sandbox),
    ("Transient profile read failure preserves progress until retry", RecoveryChecks.ProfileLock),
    ("Newer profile schemas cannot be overwritten by a stale backup", RecoveryChecks.FutureProfile),
    ("Defeat, stage interruption, active abandonment, and clean retries", DefeatAndRetry),
    ("Waiting request timeout and scope-exit cancellation", RequestCancellation),
    ("Endgame 250-enemy horde density scaling without budget overflow", Endgame250Horde),
    ("Rune pressure preserves cooldowns until admitted", AttackAdmissionChecks.QueuePressure),
    ("Glacial Nova rejects stale generations and cached in-range positions", AttackAdmissionChecks.Proximity),
    ("No replay or fabricated hit on vanished targets or refused damage", AttackAdmissionChecks.RejectedImpact),
    ("Placement: delayed assets, transfer, refusal, cancellation, pause, expiry and teardown", AttackAdmissionChecks.PlacementLifetime),
    ("Training > CAST + Explosive Counter > delayed placement > Sir Barrold damage", AttackAdmissionChecks.TrainingDispatch),
    ("Ability and on-hit rune deliver damage with missing or deferred visuals", AttackAdmissionChecks.Delivery),
    ("F5 CAST isolates its spell, verifies targets and preserves cooldowns on rejection", AttackAdmissionChecks.CastNow),
    ("Burst damage, exact cooldown boundary, Lapide target VFX and popup fallback", SpellBurst),
    ("Combat numpad isolation and high-damage cap boundaries", CombatPresentationBoundaries),
    ("Delayed native VFX acknowledgment, independent centers and moving targets", DelayedVisuals),
    ("Luck-driven multi-item treasure jackpots, stats summary, and high-magnetism chest placement", LuckJackpotsAndStatsSummary),
    ("Distant mob recycling without spurious rewards and boss arrival banners", DistantMobRecyclingAndBossNames),
    ("Rim timed chests, maxed-build 1x chests, multi-chest merges, and vertical OOB mob recycling", TreasureAndRecyclingEdgeCases),
    ("p701 arrival-area recycling guard, 1x banner accuracy, and Folca Fortune/Vitality descriptions", ArrivalRecyclingAndBannerAccuracy),
    ("FrozenTimerClock dual-hook pause shifts, CanReroll eligibility, and Vitality copy accuracy", FrozenTimerClockAndProgressionAccuracy),
    ("Abyssal Chain cascading dark hops, escalating damage, and Eclipse Singularity finisher", AbyssalChainCascadingHopsAndEscalation),
    ("Duplicator Lv.3 cap, manual-only evolutions, and concurrent mob backoff recovery", DuplicatorCapManualEvolutionsAndBackoffRecovery),
    ("Horde corpse replenishment, defensive rebalance, and CDR-to-Skill/SBA (1:3) scaling", HordeCorpseReplenishmentAndCdrSbaScaling),
    ("Seofon & Tweyen duo boss, 1.65x party HP scaling, F4 briefing pause, and uncapped spell ceiling", BatchNineDuoPartyBriefingAndUncap),
    ("Excess crit rate (>100%) uncapped post-cap bonus damage across native math and spells", ExcessCritRateUncappedDamage),
    ("Skyfall + Skybound Surge (+200%/lv SBA dmg), boss stacking, Abyssal Chain range cast, Gold Bounty & enemy ATK ramp", BatchTenSbaStackingGoldBountyAndRamp),
    ("Upgrade card reveal animation timing and mouse input lockout", UpgradeCardRevealTimingAndMouseLockout),
    ("Health bar max-HP ratio, Vampire Survivors chest ceremony timeline & lifecycle, and +15% spell cooldowns", BatchElevenHealthBarChestCeremonyAndCooldowns),
    ("Passive summon gauge rate, Conflux all-summons-used refresh gating, and refresh banner", PassiveSummonGaugeAndConfluxRefresh),
    ("All 6 Folca meta-upgrades, atomic save/recovery, and legacy 3-upgrade profile compatibility", ProfileAndTown),
    ("Data-driven Legacy Shop catalog: entries, effect previews, unknown-id preservation and older-build round trip", LegacyShopCatalog),
    ("Stock quest timer mirrors the Survivors countdown and is restored before the native clear or on defeat", QuestClockSync),
    ("Physical quest treasure chest: proximity trigger -> 1.0s opening animation -> Treasure UI -> clean retire & fallback", PhysicalTreasureChestFlow),
    ("Detailed level-up upgrade card numeric stats and F4 Legacy Shop UI audio cues", DetailedUpgradeCardsAndShopAudio),
    ("Treasure chests have a chance to award a Green Potion card (+1 usable potion or Max gold fallback)", TreasureChestGreenPotionCard),
    ("Uncapped post-cap Crit Damage, 8x custom enemy HP scaling at 1 min left, and rebalanced Skyfall SBA scaling", UncappedCritDmgCustomHp5xAndSkyfallBalance),
    ("Physical 3D XP shards, per-level pre-evolution spell cooldowns, and reduced evolution CD cut", PhysicalXpShardsAndPerLevelCooldowns),
    ("Skill DMG & Summon DMG meta upgrades, passives, spells, evolutions, and post-cap math", SkillAndSummonMetaPassivesAndSpells),
    ("Sierokarte 2-min/30s traveling shop, real Rupies spending, 13 Runes, 5-star upgrades, and combat procs", SierokarteMerchantAndRunesSystem),
    ("Sierokarte cut-in timing, F4 briefing info cards & Runes, and embedded VFX debug catalog", SierokarteCutInBriefingHoverAndVfxCatalog),
    ("Out-of-match Chaos++ Survivors Hub codex (15 attacks, 13 passives, 13 runes, 29-kit Hero Masteries & MSP) and expedition overview", TownHubCodexAndExpeditionOverview),
    ("F6 VFX Scouting Notepad (game-dir save, editing, Spell/Rune stamping) and VFX tier filters", VfxNotepadAndTierFilters),
    ("Data-derived F6 VFX names: full catalog coverage, <=28 chars, confidence contract, and hand-label priority", VfxDataNames),
    ("Gatekeeper Spin, Storm-Mane Requiem exposure, and Martial Force", GatekeeperSpinAndMartialForce),
    ("World Sphere (em8300 bubbles), Spell Echo Multicast Chance, player-centered self-AoEs, and full spell audit", WorldSphereAndMulticastAndSpellAudit),
    ("Sir Barrold training sandbox (spells, passives, free runes, synthetic triggers, mobs, events, meta isolation)", TrainingSandboxAgainstSirBarrold),
    ("Lapide 2-phase split + Tempest Surge 0.4s cyclone DoT + Umbral Retribution + Adamant Bulwark + 13-Rune VFX audit", LapideTwoPhaseAndAllTwelveRunesVfxTimingAudit),
    ("Historiath Hero-Specific Skill Masteries (29 coexisting kits / 87 Masteries / 261 tiers, Gallanza #8114/#8116 & spin, 0.5x balance)", HistoriathSkillMasteriesSystem),
    ("VFX Mode A/B positioning guard, -20% Rune nerf, 0.5x Mastery balance + 18 Hero/Boss/Summon VFX, and shop visit limits", VfxPositioningMasteryParityAndShopVisitLimits),
    ("Coexisting Mastery statuses (ZERO native mspl* overrides, explicit generic native buffs + custom HUD status badges across all 29 kits)", NativeMasteryPlayerStatuses),
    ("Hero-matched Mastery VFX: Siegfried/Katalina/Rackam/Io markers, piercing projectiles, charge-up skips and follow-anchor spawns", HeroMatchedMasteryVfxAndProjectiles),
    ("Roster Mastery presentation: native bindings, staggered visuals, and Zeta's six-hit rain", RosterMasteryPresentation),
    ("Mastery rework: Auto-Perfect Timing, Io Leyline/Rolan pillars, multiplicative caps, and Rackam Salvo Burst", MasteryReworkAndMultiplicativeCapInvariants),
    ("Training dummy scan is gated to Sir Barrold practice and never runs in ordinary quests or towns", TrainingDummyScanGate),
    ("2x Boss HP, 30-mob roster variety, Em7600 BGM/SE filter, and Town Exchange Shop (Gold -> Rupies/MSP/Materials)", ExchangeAndRound8Fixes),
    ("Four new active abilities (Event Horizon, Prism Fracture, Stormcaller, Resonance Ring) and evolutions", FourNewActiveSpellsAndEvolutions),
    ("Excitement Phase 1 & 2 invariants (PRD, pity, fakeouts, Fever, FieldEvents, meta, VictorySummary)", ExcitementPhase1And2Invariants),
    ("Excitement Phase 3 invariants (Wagers, Anti-LDW, Cursed Wave, Foil Overcharge, Sierokarte Discount/Mystery, Trophies)", ExcitementPhase3Invariants),
    ("Wager ceremony wheel, Victory reveal timing, and RunDirector ceremony lifecycle", WagerCeremonyAndVictoryTimingInvariants),
    ("Sandalphon T2 6 rays, Crux expanding ring, Io T3 Logos Echo, Proto Bahamut union, and Wager altar prop lifecycle", RoundChangesAndProtoBahamutUnion),
    ("Transcendent Blue requirements, progress footnotes, permanent 4-evolution unlock, and sandbox forcing", TranscendentBlueRequirementsAndUnlock),
    ("Rolan endgame encounter: 1000-seed cadence, Phase 2 gate, slot locking, Keep/Equip, Fortune EX floor, shields, +120% vuln, 13 EX & 10 Spell Mods", RolanEndgameEncounterAndMechanicsInvariants),
    ("Opening wave burst spawns 4 early mobs immediately on first combat tick in standard 300-cap runs", OpeningWaveBurstAfterStaging),
    ("Vampire Survivors unlockables progression, gates, persistence, toasts, and Rolan briefing slot stats", UnlockablesAndRolanBriefingStats),
    ("Claimable unlock lifecycle: one source of truth, atomic claims, persistence, migration and disabled progression", ClaimableUnlockLifecycle),
    ("Seedhollow town phase registry (0xd00..0xd04) and stage music shuffle-bag duration rotation", SeedhollowAndStageMusicPlaylist),
    ("Rolan reveal: grade-to-cue map, one hit per roll, skip, double click, timeout and closing mid-reveal", RollRevealChecks.Run),
    ("Ceremony sounds: chest, victory and wager hits on the picture, once each, one after a skip", CeremonyChecks.Run),
    ("Shared game files: Survivors rows go in once, nothing else changes, damaged files are refused", QuestPackChecks.Run),
    ("F5 Training Sandbox Reset Progress and Max All Progress profile commands", TrainingSandboxMetaProgressCommands),
    ("QA pass regressions (legacy unlocks, post-reset isolation, BGM finish clear, Rune fallback gate, lock-safe toasts)", QaPassBugFixesAndInvariants),
    ("Stage music real-time clock across shops/pause/menus, failed-play retry, phase-safe town restore, and shield menu gate", StageMusicClockRetryAndShieldGate),
    ("Update checker manifest parsing, HTTPS-only silent startup checks, and idempotent disposal", UpdateCheckerVersionAndManifestChecks),
    ("Quest difficulty catalog, profile unlocks, merchant perks, scaling and town prompt flow", DifficultySystemScalingAndUnlockChecks),
    ("Hyper mode contracts, curve pacing, merchant slots, full 15:00 Survived run and next-run normal restore", HyperModeScheduleContractsAndFullRun),
    ("Boss cut-in state lifecycle, sounds, old-banner removal and training sandbox publishing", BossCutInStateLifecycleAndSandboxPublishing),
    ("Transcendent Blue Io Logos Echo timing, burst radius, no extra damage and effect-limit fallback", TranscendentBlueIoExplosionTimingAndLimitFallback),
    ("Music preview stays alive across idle town frames and stops cleanly on every exit path", MusicPreviewChecks.Run),
    ("Balance pass: Lv5 Rune CD cuts, shop/passive buffs, summon-attack scale-down and tooltip sync", BalancePassChecks.Run),
    ("Unlock rebalance: 12 cross-run evolutions, anti-cheese victory gates, migration and Hyper reachability", UnlockRebalanceChecks.Run),
    ("Exchange button icon/gold copy and UpdateChecker Nexus 932 fallback", ExchangeAndUpdaterChecks.Run),
    ("Native MenuPauseTop entry (v2.1.1), coexistence, input guards, summon cap and fake overlay removal", EscMenuChecks.Run),
    ("Opening-spawn freeze prevention: deferred non-blocking releases, demand-driven VFX queue, and Wave-1 pacing", PreloadStutterChecks.Run),
    ("Held movement carries through level-up, chest and shop menus without a stop", HeldMovementChecks.Run),
    ("Random play: any command, refusal, pause, defeat or exit never throws, hangs a pause or leaks a run", StressChecks.Run),
    ("Native source guards: hooks are stored before they go live, a fault clears its horde and loads nothing new", SourceGuardChecks.Run)
};

int failures = 0;
foreach (var (name, run) in checks)
{
    try
    {
        run();
        Console.WriteLine($"PASS {name}");
    }
    catch (Exception exception)
    {
        failures++;
        Console.Error.WriteLine($"FAIL {name}\n{exception}");
    }
}
Console.WriteLine($"{checks.Length - failures}/{checks.Length} checks passed.");
return failures == 0 ? 0 : 1;

static void BalancePassInvariants()
{
    var fresh = new Progression(new RunRandom(1), default);
    var maxed = new Progression(new RunRandom(1), new MetaProfile(0, Might: 10));
    Check(maxed.DamageCapScale / fresh.DamageCapScale <= 4f, "Legacy cap spread at Might Lv.0.");
    fresh.SetPassiveSandbox(UpgradeId.Might, 5);
    maxed.SetPassiveSandbox(UpgradeId.Might, 5);
    Check(maxed.DamageCapScale / fresh.DamageCapScale <= 2f, "Legacy cap spread at Might Lv.5.");

    UpgradeId[] multiCenter = [UpgradeId.Lapide, UpgradeId.SwordBarrage, UpgradeId.FlamePillar,
        UpgradeId.Skyfall, UpgradeId.PhantomFlurry, UpgradeId.PrimalCall, UpgradeId.WorldSphere,
        UpgradeId.EventHorizon, UpgradeId.PrismFracture, UpgradeId.Stormcaller];
    var plain = new Progression(new RunRandom(1), default);
    var extra = new Progression(new RunRandom(1), default);
    extra.SetPassiveSandbox(UpgradeId.Amount, 1);
    foreach (var id in multiCenter)
    {
        var before = SpellScheduler.PreviewMetrics(id, 5, true, plain);
        var after = SpellScheduler.PreviewMetrics(id, 5, true, extra);
        Check(before.TargetCount == 4 && after.TargetCount == 4 &&
              after.AttackMultiplier > before.AttackMultiplier &&
              SpellScheduler.CenterOverflowMultiplier(id, 5, true, extra.BonusAmount) > 1,
            $"Duplicator must raise {id} power after reaching four centers.");
    }

    foreach (float ceiling in new[] { 55f, 62f, 68f })
    {
        float previous = DefenseScaling.EffectiveDefensePercent(42f, ceiling);
        for (int raw = 43; raw <= ceiling; raw++)
        {
            float effective = DefenseScaling.EffectiveDefensePercent(raw, ceiling);
            Check(effective > previous && effective <= ceiling, $"Defense flattened at {raw}% under the {ceiling}% ceiling.");
            previous = effective;
        }
    }

    foreach (bool evolved in new[] { false, true })
    {
        var spellDps = Enumerable.Range(0, Progression.SpellCount)
            .Where(i => (UpgradeId)i != UpgradeId.ProtoBahamut)
            .Select(i =>
        {
            var id = (UpgradeId)i;
            var m = SpellScheduler.PreviewMetrics(id, 5, evolved, plain);
            double hits = id switch
            {
                UpgradeId.PhantomFlurry => evolved ? 11 : 7.5,
                UpgradeId.WorldSphere => evolved ? 13 : 9.5,
                UpgradeId.EventHorizon => evolved ? 6.8 : 5.0,
                UpgradeId.PrismFracture or UpgradeId.Stormcaller => evolved ? 1.2 : 1.0,
                UpgradeId.ResonanceRing => 3.0,
                UpgradeId.GatekeeperSpin => m.TargetCount,
                _ => 1
            };
            return Math.Min(20_500 * m.AttackMultiplier, m.DamageCap) * hits / m.CooldownSeconds;
        }).ToArray();
        Check(spellDps.Max() / spellDps.Min() <= 2.6,
            $"Lv.5 spell DPS spread (evolved={evolved}) is {spellDps.Max() / spellDps.Min():F2}x.");
        var pb = SpellScheduler.PreviewMetrics(UpgradeId.ProtoBahamut, 5, evolved, plain);
        double pbDps = Math.Min(20_500 * pb.AttackMultiplier, pb.DamageCap) * (evolved ? 12.5 : 12.0) / pb.CooldownSeconds;
        Check(pbDps > spellDps.Max(), $"Union spell Proto Bahamut (evolved={evolved}) must beat ordinary spells ({pbDps:F0} vs {spellDps.Max():F0}).");
    }

    // Compare damage potential when each Rune can trigger on cooldown.
    var runeDps = RuneCatalog.All.Where(def => def.Category != "Defense").Select(def =>
        RuneLoadout.ComputeRuneDamageCore(default, 20_500, def, 5, plain, rollUnit: () => 0.99f) *
        (def.Id == RuneId.TempestSurge ? 6.0 : 1.0) / RuneCatalog.CooldownAt(def, 5)).ToArray();
    Check(runeDps.Max() / runeDps.Min() <= 4.0, $"Offensive Rune DPS spread is {runeDps.Max() / runeDps.Min():F2}x.");
    Check(Encounters.PartyHealthMultiplier(4) >= 2.75f &&
          MathF.Abs(Encounters.BossHealthMultiplier - 2.3f) < 0.001f &&
          Encounters.EnemyAttackScale(400) >= 110.0 &&
          Encounters.EnemyAttackScale(400, isBoss: true) >= Encounters.EnemyAttackScale(400) * 1.45,
        "Endgame encounter scaling is outside its bounds.");

    var zero = new BalanceTelemetrySnapshot(Scope: 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0);
    var combat = new BalanceTelemetrySnapshot(Scope: 1, 600_000, 200_000, 150_000, 50_000, 1, 12, 12, 500, 2_000, 5, 42);
    Check(BalanceTelemetrySnapshot.FormatBalance(30, zero) ==
          "balance active=30.0s lv=1 gold=0 dmg=0.0M share=native:0% spell:0% rune:0% mastery:0% bosses=0 lastBossTtk=0.0s avgBossTtk=0.0s peakHit=0/0 (0.0%)",
        "Zero-damage balance interval was formatted incorrectly.");
    Check(BalanceTelemetrySnapshot.FormatBalance(60, combat, zero) ==
          "balance active=60.0s lv=5 gold=42 dmg=1.0M share=native:60% spell:20% rune:15% mastery:5% bosses=1 lastBossTtk=12.0s avgBossTtk=12.0s peakHit=500/2000 (25.0%)",
        "Active balance interval was formatted incorrectly.");
}

static void SpellBurst()
{
    var game = new FakeBridge { NaturalKills = false, Attack = 150 };
    var progression = new Progression(new RunRandom(17), new MetaProfile(0, 0));
    var scheduler = new SpellScheduler(8);
    var p = game.Frame.PlayerPosition + new System.Numerics.Vector3(1, 0, 0);
    game.Spawn(1, 0x0500, p, 250, 1f, out _);
    Check(game.Spawn(1, 0x0500, p, 250, 1f, out var actor) == SpawnStatus.Spawned, "Test boss did not spawn.");
    game.SetActorHitPoints(actor, 50_000);
    LiveEnemy[] live = [new(actor, p)];
    scheduler.Cast(game, game.Frame, progression, live, 1);
    Check(game.DamageCalls == 0 && game.SpellEffects.Count == 1 && game.EffectPositions.Single() == p, "Cast should place a visual at the enemy and not damage yet.");
    var slot = scheduler.AttackSlotSummaries(progression, 1).Single();
    // Lv.1 Lapide uses 1.18x base Lv.5 CD (64.125 * 1.18 = 75.6675s -> 757 ticks = 75.7s).
    Check(MathF.Abs(slot.CooldownRemaining - 75.7f) < 0.01f && MathF.Abs(slot.CooldownTotal - 75.7f) < 0.01f, "Starter Lv.1 cooldown is not 75.7 seconds.");
    var markers = new List<HudMarker>();
    scheduler.Cast(game, game.Frame, progression, live, 2);
    Check(game.DamageCalls == 0, "Lapide damaged before Phase 1 sword drop (+0.2s).");
    scheduler.Cast(game, game.Frame, progression, live, 3);
    Check(game.DamageAmounts.SequenceEqual(new[] { 3645 }) && !game.VisualTickets[0].ImpactRequested && game.SpellSounds.Count == 1,
        $"Lapide Phase 1 sword drop must deal 40% damage (3645) at +0.2s without #5520 explosion (got [{string.Join(",", game.DamageAmounts)}]).");
    scheduler.Cast(game, game.Frame, progression, live, 13);
    Check(game.DamageCalls == 1 && !game.VisualTickets[0].ImpactRequested && game.SpellSounds.Count == 1,
        "Lapide Phase 2 explosion happened before charge finished.");
    scheduler.Cast(game, game.Frame, progression, live, 14);
    Check(game.DamageAmounts.SequenceEqual(new[] { 3645, 5467 }) && game.VisualTickets[0].ImpactRequested && game.SpellSounds.Count == 1,
        $"Lapide must apply 60% remainder (5467, total 9112) and request #5520 explosion on Phase 2 (got [{string.Join(",", game.DamageAmounts)}]).");
    scheduler.AppendMarkers(game, markers, 14);
    Check(markers.Any(m => m.Damage == 5467), "Non-native number fallback must reflect dealt Phase 2 damage.");
    scheduler.Cast(game, game.Frame, progression, live, 757);
    Check(game.DamageCalls == 2 && scheduler.AttackSlotSummaries(progression, 757).Single().CooldownRemaining > 0, "Spell cast before cooldown expiration.");
    Check(scheduler.AttackSlotSummaries(progression, 758).Single().CooldownRemaining == 0, "Cooldown should reach ready at exact boundary.");
    game.NativeDamageNumbers = true;
    scheduler.Cast(game, game.Frame, progression, live, 758);
    Check(game.DamageCalls == 2, "Second cast damaged early.");
    scheduler.Cast(game, game.Frame, progression, live, 760);
    Check(game.DamageCalls == 3, "Second Lapide Phase 1 sword drop did not land at +0.2s.");
    scheduler.Cast(game, game.Frame, progression, live, 799);
    Check(game.DamageCalls == 4 && game.SpellEffects.Count == 2 && game.SpellEffects.All(e => e.Spell == MarkerKind.Lapide), "Second Lapide missing its visual or Phase 2 damage.");
    markers.Clear();
    scheduler.AppendMarkers(game, markers, 775);
    Check(markers.All(m => m.Damage == 0), "Native number must not be duplicated by overlay.");
    Check(progression.ComputePartyStats().DamageCapBonus == Progression.BaseArenaDamageCapBonus, "Unupgraded cap should include the arena bonus.");
}

static void CombatPresentationBoundaries()
{
    // The production overlay uses this exact virtual-key mapping.
    foreach (int ignored in new[] { 0x01, 0x0d, 0x31, 0x32, 0x33, 0x34, 0x25, 0x26, 0x27, 0x28, 0x52, 0x65, 0x66 })
        Check(CombatUpgradeKeys.Read(k => k == ignored) == 0, $"Unexpected combat key {ignored:x}.");
    for (int i = 0; i < 4; i++)
    {
        int key = 0x61 + i;
        Check(CombatUpgradeKeys.Read(k => k == key) == (1 << i), $"Numpad {i + 1} mapping wrong.");
    }
    var game = new FakeBridge { NaturalKills = false, Attack = int.MaxValue };
    var progression = new Progression(new RunRandom(17), new MetaProfile(0, Might: 10));
    Check(progression.ComputePartyStats().DamageCapBonus == 400f, "Meta cap progression must be 35 percentage points per rank plus the arena bonus.");
    Check(Math.Abs(progression.DamageCapScale - 5f) < 0.001f, "Meta spell cap must scale to 5x.");
    var scheduler = new SpellScheduler(8);
    var p = game.Frame.PlayerPosition + new System.Numerics.Vector3(2, 0, 0);
    game.Spawn(1, 0x0500, p, 250, 1f, out _);
    Check(game.Spawn(1, 0x0500, p, 250, 1f, out var actor) == SpawnStatus.Spawned, "Test boss did not spawn.");
    scheduler.Cast(game, game.Frame, progression, [new(actor, p + new System.Numerics.Vector3(100, 0, 0))], 1);
    Check(game.DamageCalls == 0 && scheduler.AttackSlotSummaries(progression, 1).Single().CooldownRemaining == 0, "No-target cast consumed cooldown.");
    scheduler.Cast(game, game.Frame, progression, [new(actor, p)], 2);
    scheduler.Cast(game, game.Frame, progression, [new(actor, p)], 4);
    scheduler.Cast(game, game.Frame, progression, [new(actor, p)], 15);
    Check(game.DamageAmounts.Single() == 9_112_500, $"High attack Phase 1 drop should saturate 40% of 22.78125M cap (got {game.DamageAmounts.Single()}).");
    var markers = new List<HudMarker>();
    scheduler.AppendMarkers(game, markers, 4);
    Check(markers.Single().Damage == 10_000, "Fallback display should report actual HP lost, not theoretical overkill.");
    scheduler.AppendMarkers(game, markers, 25);
    Check(markers.Count == 1, "Damage fallback marker did not expire.");
}

static void DelayedVisuals()
{
    var game = new FakeBridge { NaturalKills = false, Attack = 150, DelayVisualStart = true };
    var p = game.Frame.PlayerPosition + new System.Numerics.Vector3(3, 0, 0);
    var q = game.Frame.PlayerPosition + new System.Numerics.Vector3(-3, 0, 0);
    game.Spawn(1, 0x0500, p, 250, 1, out _);
    game.Spawn(2, 0x0500, q, 250, 1, out _);
    Check(game.Spawn(1, 0x0500, p, 250, 1, out var a) == SpawnStatus.Spawned, "First target missing");
    Check(game.Spawn(2, 0x0500, q, 250, 1, out var b) == SpawnStatus.Spawned, "Second target missing");
    LiveEnemy[] live = [new(a,p),new(b,q)];
    var prog = new Progression(new RunRandom(7), new MetaProfile(0,0));
    var scheduler = new SpellScheduler(8);
    scheduler.Cast(game,game.Frame,prog,live,1);
    Check(game.VisualTickets.Count == 2 && game.SpellSounds.Count == 1, "Expected two separate centers, one sound");
    Check(game.EffectPositions.All(x => x == p || x == q), "VFX not placed on selected enemies");
    game.VisualTickets[0].State = SpellVisualState.Started;
    scheduler.Cast(game,game.Frame,prog,live,5);
    scheduler.Cast(game,game.Frame,prog,live,6);
    Check(game.DamageCalls == 0, "Drop preceded acknowledged visual delay");
    scheduler.Cast(game,game.Frame,prog,live,7);
    Check(game.DamageCalls == 1 && !game.VisualTickets[0].ImpactRequested, "First Phase 1 drop did not trigger at StartTick + 2");
    game.VisualTickets[1].State = SpellVisualState.Started;
    scheduler.Cast(game,game.Frame,prog,live,8);
    scheduler.Cast(game,game.Frame,prog,live,10);
    Check(game.DamageCalls == 2 && !game.VisualTickets[1].ImpactRequested, "Second Phase 1 drop did not trigger at its own StartTick + 2");
    scheduler.Cast(game,game.Frame,prog,live,17);
    Check(game.DamageCalls == 2 && !game.VisualTickets[0].ImpactRequested, "Explosion preceded acknowledged visual delay");
    scheduler.Cast(game,game.Frame,prog,live,18);
    Check(game.DamageCalls == 3 && game.VisualTickets[0].ImpactRequested && !game.VisualTickets[1].ImpactRequested, "First impact did not use its own start time");
    scheduler.Cast(game,game.Frame,prog,live,21);
    Check(game.DamageCalls == 4 && game.VisualTickets[1].ImpactRequested, "Second impact did not use its own start time");
    // A pending native request may be canceled without losing gameplay.
    scheduler.Cast(game,game.Frame,prog,live,91);
    scheduler.Cast(game,game.Frame,prog,live,101);
    Check(game.VisualTickets.Skip(2).All(x => x.State == SpellVisualState.Unavailable), "Expired visual request remained live");
    scheduler.Cast(game,game.Frame,prog,[],114);
    Check(game.DamageCalls == 4, "Impact damaged actors after they left the encounter");
    Check(game.VisualTickets.Skip(2).All(x => x.ImpactRequested), "Empty-target impact was not retired");
    var moving = new FakeBridge { NaturalKills = false, Attack = 150 };
    moving.Spawn(1, 0x0500, p, 250, 1, out _);
    Check(moving.Spawn(1, 0x0500, p, 250, 1, out var mover) == SpawnStatus.Spawned, "Moving target missing");
    var dodge = new SpellScheduler(8);
    dodge.Cast(moving, moving.Frame, prog, [new LiveEnemy(mover, p)], 1);
    var escaped = p + new System.Numerics.Vector3(20, 0, 0);
    moving.MoveActor(mover, escaped);
    dodge.Cast(moving, moving.Frame, prog, [new LiveEnemy(mover, escaped)], 14);
    Check(moving.DamageCalls == 0 && moving.VisualTickets.Single().ImpactRequested, "Enemy outside the impact area was damaged");
}

static void FullRuns()
{
    using var firstPath = new TestDirectory();
    using var secondPath = new TestDirectory();
    var first = FullRun(firstPath.Path);
    var second = FullRun(secondPath.Path);
    Check(first.Game.Spawned.SequenceEqual(second.Game.Spawned), "Identical seed and inputs changed spawn decisions.");
    Check(first.Hud.Level == second.Hud.Level && first.Hud.Gold == second.Hud.Gold, "Identical seed changed progression.");
    Console.WriteLine($"  Active={first.Hud.ActiveSeconds:F1}s bosses={Encounters.BossSlotCount} spawned={first.Game.Spawned.Count} " +
        $"peak={first.Game.MaxAllocated} damage={first.Game.DamageCalls} vfx={first.Game.SpellEffects.Count} " +
        $"level={first.Hud.Level} gold={first.Hud.Gold}");
}

static (FakeBridge Game, HudState Hud) FullRun(string path)
{
    var game = new FakeBridge();
    var logs = new List<string>();
    var director = new RunDirector(path, new SurvivorSettings(RunDirector.DefaultDurationSeconds, 24, 1, 124064, UseNativeConfluxUi: false), logs.Add);
    HudState hud = Step(director, game, showUi: false);
    bool sawSpellEffect = false;
    while (hud.ActiveSeconds < RunDirector.DefaultDurationSeconds)
    {
        hud = Step(director, game, showUi: false);
        sawSpellEffect |= hud.Markers.Any(marker => marker.Kind >= MarkerKind.Lapide);
    }
    Check(hud.ActiveSeconds == RunDirector.DefaultDurationSeconds && hud.Status == "Survived", "Full run did not end at 30:00.");
    var slots = logs.Where(line => line.StartsWith("boss queued ", StringComparison.Ordinal)).ToArray();
    Check(slots.Length == Encounters.BossSlotCount, $"Full run did not schedule {Encounters.BossSlotCount} bosses (got {slots.Length}).");
    for (int slot = 1; slot <= slots.Length; slot++)
    {
        Check(slots[slot - 1].Contains($"slot={slot} ") && slots[slot - 1].EndsWith($"active={Encounters.BossIntervalSeconds * slot}s"),
            $"Boss slot {slot} was mis-timed: {slots[slot - 1]}");
    }

    var bosses = game.Spawned.Where(spawn => FakeBridge.IsBoss(spawn.Model)).ToArray();
    var mobs = game.Spawned.Where(spawn => !FakeBridge.IsBoss(spawn.Model)).ToArray();
    Check(bosses.Length >= Encounters.BossSlotCount && bosses.Length <= Encounters.BossSlotCount + 4,
        $"Expected {Encounters.BossSlotCount}-{Encounters.BossSlotCount + 4} spawned bosses across {Encounters.BossSlotCount} slots (allowing Seofon+Tweyen duo), got {bosses.Length}.");
    Check(bosses[0].Level == 250 && bosses[^1].Level == 400,
        $"Boss levels did not escalate from 250 to 400 (first={bosses[0].Level}, last={bosses[^1].Level}).");
    for (int i = 1; i < bosses.Length; i++)
        Check(bosses[i].Level >= bosses[i - 1].Level, "Boss levels decreased across slots.");
    Check(mobs[0].Level == 240 && mobs[^1].Level >= 358 && mobs[^1].Level <= 360,
        $"Mob levels did not escalate from 240 toward 360 (first={mobs[0].Level}, last={mobs[^1].Level}).");

    Check(game.Spawned.Count > 1000 && game.MaxAllocated <= 24 && game.MaxBosses <= 2, "The encounter allocation budget was exceeded.");
    float maxBossScale = 13.5f * Encounters.MaxCustomHpMultiplier * Encounters.BossHealthMultiplier;
    Check(game.Spawned[^1].Scale > game.Spawned[0].Scale &&
          game.Spawned.All(spawn => spawn.Scale <= (FakeBridge.IsBoss(spawn.Model) ? maxBossScale : 13.5f * Encounters.MaxCustomHpMultiplier)),
        $"Actor health scale did not escalate within its {maxBossScale:F1}x boss / {13.5f * Encounters.MaxCustomHpMultiplier:F1}x mob bound.");
    Check(game.DamageCalls > 0 && game.SpellEffects.Count > 0 && sawSpellEffect && game.PauseAcquires == 0 && hud.Level > 10,
        "Automatic upgrades, spell VFX, damage, or short-lived markers did not execute.");
    Check(game.PartyPassiveCalls > 0, "ApplyPartyPassives was not called during the run.");
    Check(game.UiSounds.Contains(UiCue.BossArrival) && !game.UiSounds.Contains(UiCue.Refused), "Boss arrival must play its own cue, never the refusal cue.");
    Check(hud.AttackSlots.Length <= Progression.MaxAttackSlots && hud.PassiveSlots.Length <= Progression.MaxPassiveSlots,
        "Slot summaries exceeded 6+6 limits.");
    Check(game.ClearCalls == 1 && game.Pending == 0 && hud.Gold > 0 && hud.BankedGold == hud.Gold,
        "Victory did not clear or settle the profile exactly once.");
    for (int i = 0; i < 20; i++)
        _ = Step(director, game);
    Check(game.Actors == 0 && game.ClearCalls == 1, "A successful clear repeated or actor retirement stalled.");
    return (game, hud);
}

static void SixMinutes()
{
    using var path = new TestDirectory();
    var game = new FakeBridge { ClearAccepted = false, HoldBosses = true, CanDamage = false };
    var logs = new List<string>();
    var director = new RunDirector(path.Path, new SurvivorSettings(360, 12, 1, 42, UseNativeConfluxUi: false), logs.Add);
    AdvanceUntil(director, game, hud => hud.ActiveSeconds >= 360, false, 4000);
    var hud = AdvanceUntil(director, game, _ => game.ClearCalls >= 3, false, 50);
    Check(hud.ActiveSeconds == 360 && hud.Status.Contains("clear unavailable") && game.ClearCalls == 3,
        "The native-clear breaker or timer did not stop at the requested boundary.");
    Check(game.Spawned.Count(spawn => FakeBridge.IsBoss(spawn.Model)) == 1 && game.Actors == 0,
        "The 04:00 boss did not spawn, or the timer-boundary boss was admitted.");
    for (int i = 0; i < 80; i++)
        _ = Step(director, game, showUi: false);
    Check(game.ClearCalls == 3, "Clear continued after three refusals.");

    var queueGame = new FakeBridge { HoldBosses = true, CanDamage = false };
    var queueLogs = new List<string>();
    var queueRun = new RunDirector(path.Path, new SurvivorSettings(560, 12, 1, 42, UseNativeConfluxUi: false), queueLogs.Add);
    var queued = AdvanceUntil(queueRun, queueGame, hud => hud.ActiveSeconds >= 490, false, 5200);
    Check(queued.Bosses == 1 && queueGame.Spawned.Count(spawn => FakeBridge.IsBoss(spawn.Model)) == 1 &&
        queueLogs.Any(line => line.Contains("boss queued slot=2 ")), "Second slot bypassed the occupied boss budget.");
    queueGame.KillBosses();
    _ = AdvanceUntil(queueRun, queueGame, _ => queueGame.Spawned.Count(spawn => FakeBridge.IsBoss(spawn.Model)) == 2,
        false, 40);
    Check(queueGame.MaxBosses == 1, "Queued boss bypassed held corpse budget.");
    queueRun.Release(queueGame);
}

static void PartySupport()
{
    using var path = new TestDirectory();
    var profile = new MetaProfileStore(path.Path, _ => { });
    Check(profile.TryGrant(Guid.NewGuid(), 1000), "Could not seed meta currency.");
    Check(profile.TryPurchase(MetaIds.Might) && profile.TryPurchase(MetaIds.Vitality),
        "Could not purchase Might and Vitality meta upgrades.");

    for (int partySize = 1; partySize <= 4; partySize++)
    {
        var game = new FakeBridge { PartyCount = partySize };
        var director = new RunDirector(path.Path, new SurvivorSettings(60, 12, 1, 77 + partySize, UseNativeConfluxUi: false), _ => { });
        var hud = AdvanceUntil(director, game, state => state.ActiveSeconds >= 5.0, false, 150);
        Check(hud.PartyCount == partySize, $"HUD did not report PartyCount={partySize} (got {hud.PartyCount}).");
        Check(game.PartyPassiveCalls >= 40, $"ApplyPartyPassives was called too few times ({game.PartyPassiveCalls}) for party={partySize}.");
        Check(game.LastPartyPassives.MightBonus > 0f && game.LastPartyPassives.DamageCapBonus > 0f &&
              game.LastPartyPassives.MaxHpBonus > 0f && game.LastPartyPassives.CritRateBonus > 0f &&
              game.LastPartyPassives.RecoveryPerSecond > 0f,
            "ApplyPartyPassives did not distribute non-zero meta/run passive stats.");
        director.Release(game);
    }
}

static void SlotCapsAndEvolutions()
{
    // Verify meta bonuses apply cleanly across all 6 upgrades.
    var progression = new Progression(new RunRandom(1337), new MetaProfile(0, Might: 2, Haste: 3, Area: 2, Magnetism: 3, Fortune: 6, Vitality: 2));
    Check(progression.Might > 1f && progression.Cooldown < 1f && progression.AreaScale > 1f &&
          progression.PickupRadius > 4f && progression.Luck > 1f && progression.Rerolls == 3,
        "Permanent meta ranks did not scale initial progression stats.");
    var initialStats = progression.ComputePartyStats();
    Check(initialStats.MightBonus > 0f && initialStats.CritRateBonus > 0f && initialStats.RecoveryPerSecond > 0f,
        "Party passive stats did not reflect meta upgrades.");

    // Exhaust every level-up offer and verify 6 attack + 6 passive slot cap enforcement at every single pick.
    progression.AddExperience(1_000_000);
    int picks = 0;
    int evolutionsFromOffers = 0;
    while (progression.Offer())
    {
        Check(progression.OwnedAttackCount <= Progression.MaxAttackSlots,
            $"Attack slots exceeded 6 ({progression.OwnedAttackCount}).");
        Check(progression.OwnedPassiveCount <= Progression.MaxPassiveSlots,
            $"Passive slots exceeded 6 ({progression.OwnedPassiveCount}).");
        int pick = Array.FindIndex(progression.Cards, c => c.Category != "Union");
        if (pick < 0) break;
        if (progression.Cards[pick].IsEvolution)
            evolutionsFromOffers++;
        Check(progression.Select(pick), "A generated offer could not be selected.");
        picks++;
    }

    Check(progression.OwnedAttackCount == Progression.MaxAttackSlots,
        $"Expected all 6 attack slots filled, got {progression.OwnedAttackCount}.");
    Check(progression.OwnedPassiveCount == Progression.MaxPassiveSlots,
        $"Expected strictly 6 passive slots filled (from 8 passives), got {progression.OwnedPassiveCount}.");
    Check(progression.AttackSlotSummaries().Length == Progression.MaxAttackSlots,
        "AttackSlotSummaries count mismatch.");
    Check(progression.PassiveSlotSummaries().Length == Progression.MaxPassiveSlots,
        "PassiveSlotSummaries count mismatch.");
    Check(progression.Cooldown >= 0.40f,
        "Exhausted progression violated 0.40 cooldown floor.");

    // Count how many catalysts are among the 6 owned passives for owned spells; every owned spell whose catalyst is owned must be evolved.
    UpgradeId[] catalysts = [UpgradeId.Might, UpgradeId.Haste, UpgradeId.Area, UpgradeId.Amount, UpgradeId.Vitality, UpgradeId.Armor, UpgradeId.Skybound, UpgradeId.ArcaneArts, UpgradeId.PrimalResonance, UpgradeId.SpellEcho, UpgradeId.MartialForce, UpgradeId.Magnetism, UpgradeId.Fortune, UpgradeId.Haste, UpgradeId.Area, UpgradeId.PrimalResonance];
    int eligibleByCatalyst = 0;
    int evolvedCount = 0;
    for (int i = 0; i < Progression.SpellCount; i++)
    {
        if (progression.Rank((UpgradeId)i) == 0) continue;
        bool hasCatalyst = progression.Rank(catalysts[i]) >= 1;
        if (hasCatalyst) eligibleByCatalyst++;
        if (progression.Evolved((UpgradeId)i))
        {
            Check(hasCatalyst, $"Spell {(UpgradeId)i} evolved without owning its catalyst {catalysts[i]}.");
            evolvedCount++;
        }
    }
    Check(eligibleByCatalyst >= 2 && evolvedCount == eligibleByCatalyst && evolutionsFromOffers == eligibleByCatalyst,
        $"Expected {eligibleByCatalyst} evolutions from offers, got evolved={evolvedCount}, fromOffers={evolutionsFromOffers}.");
    Check(progression.CollectTreasure() is null, "Extra treasure evolved a spell without an eligible catalyst.");

    // Verify chests NEVER auto-evolve spells; instead they open level-up choices so the player selects evolutions manually.
    var chestProg = new Progression(new RunRandom(7), new MetaProfile(0, 0));
    chestProg.AddExperience(500_000);
    while (chestProg.Offer())
    {
        int nonEvoIndex = Array.FindIndex(chestProg.Cards, card => !card.IsEvolution && card.Category != "Gold");
        if (nonEvoIndex < 0)
            break;
        Check(chestProg.Select(nonEvoIndex), "Failed to select non-evolution upgrade.");
    }
    Check(chestProg.CollectTreasure() is null, "CollectTreasure auto-evolved a spell instead of requiring level-up selection.");
    for (int s = 0; s < Progression.SpellCount; s++)
        Check(!chestProg.Evolved((UpgradeId)s), $"Spell {(UpgradeId)s} auto-evolved without player picking it.");
    int eligibleChestEvos = Enumerable.Range(0, Progression.SpellCount).Select(i => (UpgradeId)i).Count(id =>
        chestProg.Rank(id) == Progression.SpellMaxRank && chestProg.Rank(Progression.GetCatalyst(id)) > 0);
    int manualEvos = 0;
    while (chestProg.Offer())
    {
        int pick = Array.FindIndex(chestProg.Cards, c => c.IsEvolution);
        if (pick < 0) pick = Array.FindIndex(chestProg.Cards, c => c.Category != "Union");
        if (pick < 0) break;
        if (chestProg.Cards[pick].IsEvolution) manualEvos++;
        Check(chestProg.Select(pick), "Failed to manually select evolution offer.");
    }
    Check(eligibleChestEvos > 0 && manualEvos == eligibleChestEvos,
        $"Expected all {eligibleChestEvos} eligible evolutions to be manually selectable, got {manualEvos}.");
    Check(chestProg.OwnedPassiveCount == Progression.MaxPassiveSlots, "Chest progression exceeded 6 passive slots.");
}

static void NativeConfluxAndFallback()
{
    using var path = new TestDirectory();

    // 1. Native Conflux UI happy path: open -> poll command -> select -> close.
    var nativeGame = new FakeBridge { CanUseNativeConfluxUi = true, NativeConfluxAcceptOpen = true, CanDamage = false };
    var nativeDirector = new RunDirector(path.Path, new SurvivorSettings(120, 12, 1, 99, UseNativeConfluxUi: true), _ => { });
    var offer = AdvanceUntil(nativeDirector, nativeGame, hud => hud.Cards.Length == 3, showUi: true, maxSteps: 300);
    Check(offer.UsingNativeConfluxUi && nativeGame.NativeConfluxOpen && nativeGame.NativeConfluxOpens == 1,
        "Native Conflux UI did not open on level-up.");
    Check(nativeGame.Paused && nativeGame.NativeConfluxOfferId == offer.OfferId && nativeGame.LastNativeConfluxCards.Length == 3,
        "Native Conflux UI offer did not pause combat or forward 3 cards.");

    // Queue native selection of card index 1 and tick.
    nativeGame.QueueNativeConfluxCommand(new HudCommand(offer.OfferId, HudAction.Select, 1));
    var afterSelect = Step(nativeDirector, nativeGame, showUi: true);
    Check(nativeGame.NativeConfluxCloses >= 1, "Native Conflux UI did not close after selection.");
    Check(afterSelect.OfferId != offer.OfferId || afterSelect.Cards.Length == 0,
        "Native Conflux selection did not advance or finish the offer.");
    nativeDirector.Release(nativeGame);

    // 2. Automatic ImGui fallback when TryOpenNativeConfluxOffer returns false (with ImGui available).
    var fallbackGame = new FakeBridge { CanUseNativeConfluxUi = true, NativeConfluxAcceptOpen = false, CanDamage = false };
    var fallbackDirector = new RunDirector(path.Path, new SurvivorSettings(120, 12, 1, 99, UseNativeConfluxUi: true), _ => { });
    var fallbackOffer = AdvanceUntil(fallbackDirector, fallbackGame, hud => hud.Cards.Length == 3, showUi: true, maxSteps: 300);
    Check(fallbackGame.NativeConfluxOpens >= 1 && !fallbackGame.NativeConfluxOpen && !fallbackOffer.UsingNativeConfluxUi,
        "Failed native Conflux open did not fall back to ImGui.");
    Check(fallbackGame.Paused && fallbackOffer.Cards.Length == 3, "ImGui fallback did not keep offer active.");
    var afterImGui = Step(fallbackDirector, fallbackGame, new HudCommand(fallbackOffer.OfferId, HudAction.Select, 0), showUi: true);
    Check(afterImGui.OfferId != fallbackOffer.OfferId || afterImGui.Cards.Length == 0,
        "ImGui fallback could not confirm selection.");
    fallbackDirector.Release(fallbackGame);

    // 3. Auto-pick safety when BOTH native Conflux open fails AND ImGui overlay is unavailable.
    var headlessGame = new FakeBridge { CanUseNativeConfluxUi = true, NativeConfluxAcceptOpen = false, CanDamage = false };
    var headlessDirector = new RunDirector(path.Path, new SurvivorSettings(120, 12, 1, 99, UseNativeConfluxUi: true), _ => { });
    var headless = AdvanceUntil(headlessDirector, headlessGame, hud => hud.Level >= 2 && hud.Cards.Length == 0 && !headlessGame.Paused,
        showUi: false, maxSteps: 300);
    Check(headlessGame.NativeConfluxOpens >= 1 && !headlessGame.Paused && headless.Cards.Length == 0,
        "Double UI failure did not auto-pick and release pause.");
    headlessDirector.Release(headlessGame);
}

static void TreasureBoxes()
{
    using var path = new TestDirectory();
    var game = new FakeBridge { CanDamage = false };
    var logs = new List<string>();
    var director = new RunDirector(path.Path, new SurvivorSettings(300, 12, 1, 55, UseNativeConfluxUi: false), logs.Add);

    // 1. Periodic timed treasure drops at 90s even before the 180s boss.
    bool sawTimedMarker = false;
    HudState hud = Step(director, game, showUi: false);
    while (hud.ActiveSeconds < 92.0)
    {
        hud = Step(director, game, showUi: false);
        sawTimedMarker |= hud.Markers.Any(marker => marker.Kind == MarkerKind.Treasure);
    }
    Check(logs.Any(line => line.StartsWith("timed treasure dropped active=90s", StringComparison.Ordinal)),
        "90s periodic timed treasure box was not logged.");
    Check(sawTimedMarker, "Periodic timed treasure box did not publish a Treasure HUD marker.");

    // 2. Boss-dropped treasure at 240s boss kill (collected at player position because FakeBridge moves actors to Center+(1,0,1)).
    _ = AdvanceUntil(director, game, _ => game.Spawned.Any(s => FakeBridge.IsBoss(s.Model)), false, 2000);
    int chestSoundsBefore = game.UiSounds.Count(s => s is UiCue.RewardSmall or UiCue.RewardBig or UiCue.RewardGrand or UiCue.Evolution);
    long goldBefore = hud.Gold;
    // Advance a few ticks so the boss moves near player, then kill boss.
    for (int i = 0; i < 6; i++)
        _ = Step(director, game, showUi: false);
    game.KillBosses();
    var afterBoss = AdvanceUntil(director, game,
        _ => logs.Any(line => line.StartsWith("boss defeated slot=1", StringComparison.Ordinal)),
        false, 30);
    int chestSoundsAfter = game.UiSounds.Count(s => s is UiCue.RewardSmall or UiCue.RewardBig or UiCue.RewardGrand or UiCue.Evolution);
    Check(chestSoundsAfter > chestSoundsBefore && afterBoss.Gold > goldBefore,
        "Boss-dropped treasure box was not collected with gold and SFX.");
    director.Release(game);
}

static void UpgradePause()
{
    using var path = new TestDirectory();
    var game = new FakeBridge { CanDamage = false, NaturalKills = false, ReportLogicalCombatDuringPause = true };
    var director = new RunDirector(path.Path, new SurvivorSettings(80, 14, 1, 100, UseNativeConfluxUi: false), _ => { });
    for (int i = 0; i < 9; i++)
    {
        var staging = Step(director, game);
        Check(staging.ActiveSeconds == 0 && staging.Status.Contains("Get ready") && game.SpawnCalls.Count == 0,
            "The stage spawned or used combat time before 1 second.");
    }
    _ = AdvanceUntil(director, game, hud => hud.Enemies == 8, true, 300);
    _ = Step(director, game);
    _ = Step(director, game);
    _ = Step(director, game);
    game.KillAll();
    var first = AdvanceUntil(director, game, hud => hud.Cards.Length == 3, true, 40);
    Check(first.Level >= 2 && first.Rerolls == 1 && game.Paused && game.PauseAcquires == 1, "XP did not open a paused offer.");
    int passivesWhilePaused = game.PartyPassiveCalls;
    game.BlockCombat = true;
    for (int i = 0; i < 20; i++)
    {
        var blocked = Step(director, game);
        Check(blocked.ActiveSeconds == first.ActiveSeconds && blocked.OfferId == first.OfferId && game.Paused,
            "A temporary native interruption broke upgrade pause ownership.");
    }
    Check(game.PartyPassiveCalls == passivesWhilePaused, "ApplyPartyPassives ran while paused.");
    game.BlockCombat = false;
    Check(Step(director, game).ActiveSeconds == first.ActiveSeconds && game.Paused, "Combat resumed inside the choice.");

    var rerolled = Step(director, game, new HudCommand(first.OfferId, HudAction.Reroll, 0));
    Check(rerolled.Rerolls == 0 && rerolled.OfferId != first.OfferId &&
        !first.Cards.Select(card => card.Title).ToHashSet().SetEquals(rerolled.Cards.Select(card => card.Title)),
        "Reroll did not offer a genuinely different candidate.");
    var stale = Step(director, game, new HudCommand(first.OfferId, HudAction.Select, 0));
    Check(stale.OfferId == rerolled.OfferId, "A stale offer selected a card.");
    var afterPick = Step(director, game, new HudCommand(rerolled.OfferId, HudAction.Select, 0));
    Check(afterPick.Cards.Length == 0 && !game.Paused && game.PauseReleases == 1,
        "Selecting the upgrade did not resume combat and release pause.");

    // Trigger a second level-up (up to two early waves) and verify overlay failure auto-selects and releases pause.
    for (int wave = 0; wave < 2; wave++)
    {
        var last = AdvanceUntil(director, game, hud => hud.Enemies == 8 || game.Paused || hud.Cards.Length == 3, true, 300);
        if (game.Paused || last.Cards.Length == 3) break;
        for (int i = 0; i < 3; i++) _ = Step(director, game);
        game.KillAll();
    }
    var second = AdvanceUntil(director, game, hud => hud.Cards.Length == 3, true, 40);
    Check(game.Paused, "Second level-up did not pause combat.");
    var automatic = Step(director, game, showUi: false);
    Check(automatic.Cards.Length == 0 && !game.Paused && game.PauseReleases == 2 && automatic.ActiveSeconds == second.ActiveSeconds,
        "Overlay failure did not automatically select and unpause.");

    game.BlockCombat = true;
    for (int i = 0; i < 20; i++)
        Check(Step(director, game).ActiveSeconds == second.ActiveSeconds, "Native pause advanced run time.");
    game.BlockCombat = false;
    Check(Step(director, game).ActiveSeconds > second.ActiveSeconds, "Combat never resumed.");
    director.Release(game);

    var fallback = new FakeBridge { CanPause = false };
    var noPause = new RunDirector(path.Path, new SurvivorSettings(25, 8, 1, 12, UseNativeConfluxUi: false), _ => { });
    var offer = AdvanceUntil(noPause, fallback, hud => hud.Cards.Length > 0, true, 250);
    var stillRunning = Step(noPause, fallback);
    Check(stillRunning.ActiveSeconds > offer.ActiveSeconds && stillRunning.OfferId == offer.OfferId && !fallback.Paused,
        "The unavailable native pause made the upgrade inaccessible.");
    noPause.Release(fallback);
}

static void DefeatAndRetry()
{
    using var path = new TestDirectory();
    var game = new FakeBridge();
    var director = new RunDirector(path.Path, new SurvivorSettings(50, 8, 1, 42, UseNativeConfluxUi: false), _ => { });
    var played = AdvanceUntil(director, game, hud => hud.Gold >= 4, false, 200);
    game.PermanentDefeat = true;
    var defeated = Step(director, game);
    Check(defeated.Status == "Defeated" && defeated.BankedGold == played.Gold && game.ClearCalls == 0,
        "Defeat did not retain gold without raising a clear.");
    Check(Step(director, game).BankedGold == defeated.BankedGold, "Repeated defeat granted currency again.");
    game.InQuest = false;
    Check(!Step(director, game).Visible, "Defeat HUD stayed outside the scoped quest.");
    game.PermanentDefeat = false;
    game.InQuest = true;
    game.Ready = false;
    var loading = Step(director, game);
    Check(loading.Level == 1 && loading.ActiveSeconds == 0 && loading.Status.Contains("Loading"), "Retry inherited combat state.");
    int previousRequest = game.Spawned[^1].Id;
    game.Ready = true;
    var second = AdvanceUntil(director, game, hud => hud.Gold >= 4, false, 200);
    Check(game.Spawned[^1].Id > previousRequest, "Retry reused a native request ID.");
    game.Ready = false;
    var interrupted = Step(director, game);
    Check(interrupted.Status == "Run ended" && interrupted.BankedGold == second.Gold + defeated.BankedGold,
        "Stage interruption lost earned gold.");
    game.Ready = true;
    Check(Step(director, game).Status == "Run ended", "Stage interruption restarted within the same scope.");
    game.InQuest = false;
    _ = Step(director, game);
    game.InQuest = true;
    var choice = AdvanceUntil(director, game, hud => hud.Cards.Length > 0, true, 250);
    Check(game.Paused && choice.Gold > 0, "Could not create an active paused run to abandon.");
    game.InQuest = false;
    var abandoned = Step(director, game);
    Check(!abandoned.Visible && !game.Paused && abandoned.BankedGold == choice.Gold + interrupted.BankedGold,
        "Abandon did not release pause and retain gold.");
    Check(Step(director, game).BankedGold == abandoned.BankedGold, "Repeated scope exit granted currency again.");
}

static void RequestCancellation()
{
    using var path = new TestDirectory();
    var game = new FakeBridge { WaitForever = true };
    var logs = new List<string>();
    var director = new RunDirector(path.Path, new SurvivorSettings(120, 8, 1, 42, UseNativeConfluxUi: false), logs.Add);
    _ = AdvanceUntil(director, game, hud => hud.ActiveSeconds >= 36, false, 500);
    var requests = game.SpawnCalls.GroupBy(call => call.Id).ToArray();
    Check(requests.Length == 3 && requests.All(request => request.Count() > 1 && request.Select(call => call.Model).Distinct().Count() == 1) &&
        game.CancelCalls == 3 && logs.Any(line => line.Contains("backing off")), "Wait timeouts did not reuse IDs and back off.");
    _ = AdvanceUntil(director, game, _ => game.Pending == 1, false, 200);
    game.InQuest = false;
    _ = Step(director, game);
    Check(game.Pending == 0 && game.CancelCalls == 4 && game.Spawned.Count == 0, "Scope exit left a pending asset request.");
}

static void Endgame250Horde()
{
    var game = new FakeBridge { CanDamage = false, NaturalKills = false };
    var random = new RunRandom(250);
    int requestId = 0;
    var encounters = new Encounters(random, 250, 1, () => ++requestId, _ => { });
    int endgameTick = 1750 * RunDirector.TicksPerSecond;
    for (int i = 0; i < 400; i++)
    {
        game.Advance();
        encounters.Observe(game);
        encounters.Maintain(game, game.Frame.PlayerPosition, endgameTick + i);
    }
    Check(encounters.Alive >= 245 && encounters.Allocated <= 250 && game.MaxAllocated <= 250,
        $"Endgame horde did not reach ~250 live enemies cleanly (alive={encounters.Alive}, allocated={encounters.Allocated}, max={game.MaxAllocated}).");
    encounters.Cleanup(game);
}

static void LuckJackpotsAndStatsSummary()
{
    // High luck should produce 1x, 3x, and 5x multi-item jackpots across deterministic rolls without violating 6+6 caps.
    var prog = new Progression(new RunRandom(4242), new MetaProfile(0, Might: 5, Haste: 5, Area: 5, Magnetism: 10, Fortune: 10, Vitality: 5));
    var summary = prog.FormatStatsSummary();
    Check(summary.Contains("Might +17%") && summary.Contains("CDR -10%") && summary.Contains("Luck +40%") && summary.Contains("Pickup 7.0m"),
        $"Stats summary did not reflect meta bonuses: {summary}");

    bool sawTriple = false, sawMega = false, sawBonusGold = false;
    for (int i = 0; i < 200; i++)
    {
        var box = prog.CollectTreasureBox(30);
        Check(box.RollCount is 1 or 3 or 5, $"Unexpected jackpot roll count {box.RollCount}.");
        Check(prog.OwnedAttackCount <= Progression.MaxAttackSlots && prog.OwnedPassiveCount <= Progression.MaxPassiveSlots,
            "Treasure jackpot violated 6+6 slot caps.");
        if (box.RollCount == 3) sawTriple = true;
        if (box.RollCount == 5) sawMega = true;
        if (box.BonusGold > 0) sawBonusGold = true;
    }
    Check(sawTriple && sawMega && sawBonusGold, "Luck did not produce 3x/5x multi-item treasure jackpots and bonus gold.");

    // High-Magnetism player should still see the 90s timed treasure marker instead of instant-vacuuming it on spawn tick.
    using var path = new TestDirectory();
    var store = new MetaProfileStore(path.Path, _ => { });
    Check(store.TryGrant(Guid.NewGuid(), 100_000), "Could not seed high-magnetism gold.");
    for (int r = 0; r < 10; r++) Check(store.TryPurchase(MetaIds.Magnetism), "Could not max meta Magnetism.");
    var game = new FakeBridge { CanDamage = false, NaturalKills = false };
    var director = new RunDirector(path.Path, new SurvivorSettings(120, 8, 1, 77, UseNativeConfluxUi: false), _ => { });
    HudState hud = Step(director, game, showUi: false);
    bool sawTimedMarker = false;
    while (hud.ActiveSeconds < 91.5)
    {
        hud = Step(director, game, showUi: false);
        sawTimedMarker |= hud.Markers.Any(m => m.Kind == MarkerKind.Treasure);
    }
    Check(sawTimedMarker, "High-Magnetism timed treasure box was vacuumed immediately instead of spawning outside pickup radius.");
    director.Release(game);
}

static void DistantMobRecyclingAndBossNames()
{
    int[] allBosses = [
        0x0005, 0x0102, 0x0103, 0x0500, 0x0501, 0x0502, 0x0706, 0x1700, 0x1800, 0x2000, 0x2100, 0x3100,
        0x2200, 0x2300, 0x2400, 0x7200, 0x7300, 0x7600, 0x7700, 0x8000,
        0x8100, 0x8200, 0x8300
    ];
    foreach (int model in allBosses)
    {
        string name = Encounters.BossName(model);
        Check(!string.IsNullOrWhiteSpace(name) && !name.StartsWith("Em", StringComparison.Ordinal),
            $"Boss 0x{model:x4} lacked a real display name (got '{name}').");
    }
    Check(Encounters.BossName(0x0500) == "Quakadile" && Encounters.BossName(0x8300) == "The World",
        "Expected Quakadile and The World boss names.");
    Check(Encounters.BossName(0x0102) == "Gerasene", $"Expected Gerasene for 0x0102 (got '{Encounters.BossName(0x0102)}').");
    Check(Encounters.BossName(0x0103) == "Scarmiglione", $"Expected Scarmiglione for 0x0103 (got '{Encounters.BossName(0x0103)}').");
    Check(Encounters.BossName(0x0501) == "Blizzadile", $"Expected Blizzadile for 0x0501 (got '{Encounters.BossName(0x0501)}').");
    Check(Encounters.BossName(0x0502) == "Infernadile", $"Expected Infernadile for 0x0502 (got '{Encounters.BossName(0x0502)}').");

    // Strict mob/boss separation: zero real bosses in any normal, miniboss, or rare-slime pool.
    int[] mobPool = [.. Encounters.EarlyMobs, .. Encounters.MidMobs, .. Encounters.HighMobs, .. Encounters.EliteMobs];
    int[] allNonBossSpawns = [.. mobPool, .. Encounters.MiniBosses, .. Encounters.RareSlimes];
    int[] bossPool = [.. Encounters.EarlyBosses, .. Encounters.MidBosses, .. Encounters.HighBosses, .. Encounters.EndgameBosses];
    int[] knownBosses =
    [
        0x0005, 0x0015, 0x0102, 0x0103, 0x0112, 0x0500, 0x0501, 0x0502, 0x0510, 0x0511, 0x0512,
        0x0706, 0x0716, 0x1500, 0x1501, 0x1600, 0x1700, 0x1800, 0x1900, 0x2000, 0x2100,
        0x2200, 0x2300, 0x2400, 0x2510, 0x3100, 0x7001, 0x7100, 0x7200, 0x7300, 0x7400,
        0x7500, 0x7600, 0x7700, 0x8000, 0x8100, 0x8200, 0x8300, 0x8400, 0x8500
    ];
    int[] allowedMinibosses = [0x0701, 0x0705, 0x2600];
    int[] rareSlimeIds = [0x0601, 0x0602, 0x0603, 0x0604, 0x0605];
    var bossPoolSet = bossPool.ToHashSet();
    var knownBossSet = knownBosses.ToHashSet();
    var allowedMiniSet = allowedMinibosses.ToHashSet();
    var rareSlimeSet = rareSlimeIds.ToHashSet();
    int[] leakedIntoBossPool = allNonBossSpawns.Where(m => bossPoolSet.Contains(m)).ToArray();
    int[] leakedKnownBosses = allNonBossSpawns.Where(m => knownBossSet.Contains(m)).ToArray();
    int[] miniInTrash = mobPool.Where(m => allowedMiniSet.Contains(m)).ToArray();
    int[] slimeInTrash = mobPool.Where(m => rareSlimeSet.Contains(m)).ToArray();
    Check(leakedIntoBossPool.Length == 0,
        $"Non-boss spawn pools overlap boss pools: {string.Join(", ", leakedIntoBossPool.Select(m => $"0x{m:x4}"))}.");
    Check(leakedKnownBosses.Length == 0,
        $"Non-boss spawn pools contain known bosses: {string.Join(", ", leakedKnownBosses.Select(m => $"0x{m:x4}"))}.");
    Check(miniInTrash.Length == 0 && slimeInTrash.Length == 0,
        "Minibosses and rare Slimes must stay in their dedicated low-weight pools, not base trash pools.");
    Check(mobPool.Distinct().Count() == 23,
        $"Expected 23 distinct non-boss standard mobs, got {mobPool.Distinct().Count()}.");
    Check(Encounters.MiniBosses.SequenceEqual(allowedMinibosses) && Encounters.RareSlimes.SequenceEqual(rareSlimeIds),
        "Unexpected MiniBosses or RareSlimes roster.");

    // Verify low-weight rare Slime (3%) and miniboss (0% early / 8% late) sampling distribution.
    var distEnc = new Encounters(new RunRandom(12345), 300, 12, () => 1, _ => { });
    int earlySlime = 0, earlyMini = 0, lateSlime = 0, lateMini = 0;
    const int samples = 5000;
    for (int i = 0; i < samples; i++)
    {
        int em = distEnc.PickMob(0.05f);
        if (rareSlimeSet.Contains(em)) earlySlime++;
        if (allowedMiniSet.Contains(em)) earlyMini++;
        int lm = distEnc.PickMob(0.90f);
        if (rareSlimeSet.Contains(lm)) lateSlime++;
        if (allowedMiniSet.Contains(lm)) lateMini++;
    }
    Check(earlyMini == 0, $"Minibosses must not spawn in the first 5 minutes (got {earlyMini}).");
    Check(earlySlime is > 80 and < 230 && lateSlime is > 80 and < 230,
        $"Rare Slime rate drifted from ~3% (early={earlySlime}/{samples}, late={lateSlime}/{samples}).");
    Check(lateMini is > 280 and < 520,
        $"Late miniboss rate drifted from ~8% (late={lateMini}/{samples}).");

    // Distant old mob is recycled cleanly without awarding defeat; distant old boss is NEVER recycled.
    var game = new FakeBridge { CanDamage = false, NaturalKills = false };
    int reqId = 0;
    var enc = new Encounters(new RunRandom(9), 10, 1, () => ++reqId, _ => { });
    var player = game.Frame.PlayerPosition;
    // Spawn a mob at tick 10 and a boss at tick 1800.
    for (int t = 1; t <= 10; t++)
    {
        game.Advance();
        enc.Observe(game, player, t);
        enc.Maintain(game, player, t);
    }
    Check(enc.Alive >= 1, "Mob did not spawn for recycle test.");
    var farMob = enc.Live[0].Key;
    game.MoveActor(farMob, player + new System.Numerics.Vector3(45f, 0f, 0f));
    enc.Observe(game, player, 300); // 30s elapsed (>25s threshold), 45m away (>38m threshold)
    Check(enc.Recycled >= 1 && enc.Defeated == 0 && enc.Deaths.Length == 0,
        $"Distant mob was not recycled cleanly (recycled={enc.Recycled}, defeated={enc.Defeated}).");

    // Spawn a boss at 04:00 (tick 2400), move it 50m away after 30s, and verify bosses are NEVER recycled.
    int firstBossTick = Encounters.BossIntervalSeconds * RunDirector.TicksPerSecond;
    for (int t = firstBossTick; t <= firstBossTick + 10; t++)
    {
        game.Advance();
        enc.Observe(game, player, t);
        enc.Maintain(game, player, t);
    }
    Check(enc.Bosses == 1, "Boss did not spawn at 04:00 for recycle guard test.");
    int recycledBeforeBoss = enc.Recycled;
    foreach (var live in enc.Live)
        game.MoveActor(live.Key, player + new System.Numerics.Vector3(50f, 0f, 0f));
    enc.Observe(game, player, firstBossTick + 400);
    Check(enc.Bosses == 1, "Distant boss was erroneously recycled.");
    Check(enc.Recycled >= recycledBeforeBoss, "Recycle counter regressed.");

    // Trigger 04:00 boss spawn via RunDirector and verify boss cut-in state.
    using var path = new TestDirectory();
    var bossGame = new FakeBridge { CanDamage = false, HoldBosses = true };
    var director = new RunDirector(path.Path, new SurvivorSettings(300, 12, 1, 55, UseNativeConfluxUi: false), _ => { });
    var cutInHud = AdvanceUntil(director, bossGame, h => h.BossCutIn is not null, showUi: false, maxSteps: 2700);
    Check(cutInHud.BossCutIn is { Slot: 1, SlotCount: 7 } && cutInHud.BossCutIn.Level > 0 &&
          !string.IsNullOrWhiteSpace(cutInHud.BossCutIn.Name) &&
          !cutInHud.Banner.Contains("BOSS APPROACHING"),
        "Boss cut-in state was not published (or old boss banner still emitted).");
    Check(!string.IsNullOrWhiteSpace(cutInHud.StatsSummary), "HudState did not publish StatsSummary during combat.");
    director.Release(bossGame);
    enc.Cleanup(game);
}

static void TreasureAndRecyclingEdgeCases()
{
    // 1. Maxed build 1x treasure chest should award +25 bonus gold instead of a dead PendingChoices++.
    var maxed = new Progression(new RunRandom(123), new MetaProfile(0, 0));
    maxed.AddExperience(1_000_000);
    while (maxed.Offer()) Check(maxed.Select(0), "Failed to exhaust offers.");
    bool sawMaxedSingle = false;
    for (int i = 0; i < 60; i++)
    {
        var box = maxed.CollectTreasureBox(30);
        if (box.RollCount == 1)
        {
            sawMaxedSingle = true;
            Check(box.BonusGold == 25 && !box.OpenedChoice && maxed.PendingChoices == 0,
                $"Maxed 1x chest did not award fallback bonus gold (bonus={box.BonusGold}, opened={box.OpenedChoice}, pending={maxed.PendingChoices}).");
        }
    }
    Check(sawMaxedSingle, "Did not roll a 1x chest on maxed progression.");

    // 2. Same-tick multi-chest pickup preserves highest RollCount and merges evolutions/upgrades without overwriting.
    var field = new PickupField();
    var multiProg = new Progression(new RunRandom(7), new MetaProfile(0, 0, Fortune: 10));
    var pos = new System.Numerics.Vector3(0f, 0f, 10f);
    for (int i = 0; i < 12; i++) field.DropTreasure(pos, 20);
    var merged = field.Collect(pos, multiProg, 100, _ => { });
    Check(merged.CollectedTreasure && merged.Treasure is { RollCount: >= 3 } boxMerged &&
          boxMerged.InstantUpgrades.Length + boxMerged.Evolutions.Length >= 3,
        "Same-tick multi-chest collection lost jackpot roll count or merged rewards.");

    // 3. Player standing at the east rim (27, 0, 10) with maxed Magnetism never vacuums the 90s timed chest across many seeds.
    using var path = new TestDirectory();
    var store = new MetaProfileStore(path.Path, _ => { });
    Check(store.TryGrant(Guid.NewGuid(), 100_000), "Could not seed rim-chest gold.");
    for (int r = 0; r < 10; r++) Check(store.TryPurchase(MetaIds.Magnetism), "Could not max meta Magnetism.");
    foreach (int seed in new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 })
    {
        var rimGame = new FakeBridge { CanDamage = false, NaturalKills = false, PlayerPosition = new System.Numerics.Vector3(27f, 0f, 10f) };
        var rimLogs = new List<string>();
        var rimDirector = new RunDirector(path.Path, new SurvivorSettings(120, 8, 1, seed, UseNativeConfluxUi: false), rimLogs.Add);
        HudState hud = Step(rimDirector, rimGame, showUi: false);
        while (hud.ActiveSeconds < 91.0)
            hud = Step(rimDirector, rimGame, showUi: false);
        Check(rimLogs.Any(l => l.StartsWith("timed treasure dropped active=90s", StringComparison.Ordinal)),
            $"90s timed chest did not drop for seed={seed}.");
        Check(hud.Gold == 0 && !rimGame.UiSounds.Contains("ui_system_cmn_decide"),
            $"Rim timed chest was vacuumed on spawn tick for seed={seed} (gold={hud.Gold}).");
        rimDirector.Release(rimGame);
    }

    // 4. Mob fallen vertically off the floating island (Y = -20 directly beneath player) recycles after 25s without fake defeat.
    var fallGame = new FakeBridge { CanDamage = false, NaturalKills = false };
    int req = 0;
    var fallEnc = new Encounters(new RunRandom(19), 10, 1, () => ++req, _ => { });
    var player = fallGame.Frame.PlayerPosition;
    for (int t = 1; t <= 10; t++)
    {
        fallGame.Advance();
        fallEnc.Observe(fallGame, player, t);
        fallEnc.Maintain(fallGame, player, t);
    }
    Check(fallEnc.Alive >= 1, "Mob did not spawn for vertical OOB recycle test.");
    var fallenMob = fallEnc.Live[0].Key;
    fallGame.MoveActor(fallenMob, new System.Numerics.Vector3(player.X, -20f, player.Z));
    fallEnc.Observe(fallGame, player, 300);
    Check(fallEnc.Recycled >= 1 && fallEnc.Defeated == 0,
        $"Fallen mob directly under player was not recycled (recycled={fallEnc.Recycled}, defeated={fallEnc.Defeated}).");
    fallEnc.Cleanup(fallGame);
}

static void ArrivalRecyclingAndBannerAccuracy()
{
    // 1. p701 ARRIVAL (0.18, 0, -35.54) is 45.54m from ArenaCenter (0, 0, 10): a nearby mob must NOT be
    // recycled in front of the player, while an out-of-arena straggler >20m away or vertical fall-off still recycles.
    var arrival = new System.Numerics.Vector3(0.18f, 0f, -35.54f);
    var game = new FakeBridge { CanDamage = false, NaturalKills = false, PlayerPosition = arrival };
    int reqId = 0;
    var enc = new Encounters(new RunRandom(31), 2, 1, () => ++reqId, _ => { });
    for (int t = 1; t <= 10 && enc.Alive == 0; t++)
    {
        game.Advance();
        enc.Observe(game, arrival, t);
        enc.Maintain(game, arrival, t);
    }
    Check(enc.Alive == 1, "Mob did not spawn for p701 arrival-area test.");
    var arrivalMob = enc.Live[0].Key;
    game.MoveActor(arrivalMob, arrival + new System.Numerics.Vector3(0f, 0f, 3f)); // 3m from player, 42.54m from ArenaCenter
    enc.Observe(game, arrival, 300); // 30s elapsed (>25s recycle age)
    Check(enc.Recycled == 0 && enc.Alive == 1,
        $"Mob standing 3m from player on p701 arrival platform was falsely recycled (recycled={enc.Recycled}, alive={enc.Alive}).");

    // Out-of-arena straggler (>38m from ArenaCenter and >20m from player, even though <=38m from player) still recycles.
    var rimPlayer = new System.Numerics.Vector3(16f, 0f, 10f);
    game.MoveActor(arrivalMob, new System.Numerics.Vector3(40f, 0f, 10f)); // 40m from ArenaCenter, 24m from player
    enc.Observe(game, rimPlayer, 310);
    Check(enc.Recycled == 1 && enc.Defeated == 0,
        $"Out-of-arena straggler 24m from player was not recycled (recycled={enc.Recycled}, defeated={enc.Defeated}).");

    // Vertical fall-off directly beneath player at ARRIVAL still recycles immediately after 25s.
    game.Advance();
    enc.Observe(game, arrival, 311);
    for (int t = 312; t <= 330 && enc.Alive == 0; t++)
    {
        game.Advance();
        enc.Observe(game, arrival, t);
        enc.Maintain(game, arrival, t);
    }
    Check(enc.Alive == 1, "Second mob did not spawn for arrival vertical fall-off test.");
    game.MoveActor(enc.Live[0].Key, new System.Numerics.Vector3(arrival.X, -20f, arrival.Z));
    enc.Observe(game, arrival, 600);
    Check(enc.Recycled == 2 && enc.Defeated == 0,
        $"Vertically fallen mob beneath p701 arrival player was not recycled (recycled={enc.Recycled}).");
    enc.Cleanup(game);

    // 2. Reroll-cap banner accuracy: when Rerolls is already at MaxRerolls (6), CollectTreasureBox reports RerollsAdded == 0
    // and FormatTreasureBanner omits "& +1 Reroll".
    var cappedProg = new Progression(new RunRandom(101), new MetaProfile(0, 0));
    while (cappedProg.Rerolls < 6)
        _ = cappedProg.CollectTreasureBox(20);
    TreasureBoxResult? cappedSingle = null;
    for (int i = 0; i < 40; i++)
    {
        var box = cappedProg.CollectTreasureBox(25);
        if (box.RollCount == 1) { cappedSingle = box; break; }
    }
    Check(cappedSingle is { RerollsAdded: 0 }, "Expected a 1x chest with RerollsAdded == 0 when already at MaxRerolls.");
    var cappedBox = cappedSingle!.Value;
    var (cappedBanner, cappedKind) = RunDirector.FormatTreasureBanner(new CollectOutcome(25, false, false, true, null, cappedBox));
    Check(cappedKind == 2 && cappedBanner == "TREASURE CHEST  ·  +25 Gold" && !cappedBanner.Contains("Reroll", StringComparison.Ordinal),
        $"Capped-reroll 1x chest banner falsely claimed a reroll: '{cappedBanner}'.");

    // Below cap: single 1x chest claims +1 Reroll; merged 2x same-tick 1x chests claim +2 Rerolls.
    var singleOutcome = new CollectOutcome(25, false, false, true, null, new TreasureBoxResult(1, [], [], 0, true, RerollsAdded: 1));
    var (singleBanner, _) = RunDirector.FormatTreasureBanner(singleOutcome);
    Check(singleBanner == "TREASURE CHEST  ·  +25 Gold & +1 Reroll", $"Unexpected 1x chest banner: '{singleBanner}'.");
    var multiRerollOutcome = new CollectOutcome(50, false, false, true, null, new TreasureBoxResult(1, [], [], 0, true, RerollsAdded: 2));
    var (multiRerollBanner, _) = RunDirector.FormatTreasureBanner(multiRerollOutcome);
    Check(multiRerollBanner == "TREASURE CHEST  ·  +50 Gold & +2 Rerolls", $"Unexpected multi-chest reroll banner: '{multiRerollBanner}'.");

    // 3. Same-tick multi-chest pickup when only evolutions remain opens choices without auto-evolving, and banner helper still formats multi-evo lists cleanly.
    var evoProg = new Progression(new RunRandom(7), new MetaProfile(0, 0));
    evoProg.AddExperience(500_000);
    while (evoProg.Offer())
    {
        int pref = Array.FindIndex(evoProg.Cards, card => !card.IsEvolution && card.Category != "Gold" && card.Title is "Lapide" or "Astral Might");
        int nonEvo = pref >= 0 ? pref : Array.FindIndex(evoProg.Cards, card => !card.IsEvolution && card.Category != "Gold");
        if (nonEvo < 0) break;
        Check(evoProg.Select(nonEvo), "Failed to advance non-evolution build.");
    }
    int pendingBeforeChests = evoProg.PendingChoices;
    var evoField = new PickupField();
    var center = Encounters.ArenaCenter;
    evoField.DropTreasure(center, 20);
    evoField.DropTreasure(center, 20);
    var evoCollect = evoField.Collect(center, evoProg, 100, _ => { });
    Check(evoCollect.CollectedTreasure && evoCollect.Treasure is { Evolutions.Length: 0, OpenedChoice: true } &&
          evoProg.PendingChoices >= pendingBeforeChests + 2,
        "Chests auto-evolved a spell or failed to open level-up choices for pending evolutions.");
    var twoEvoOutcome = new CollectOutcome(40, false, false, true, "Glacial Volley",
        new TreasureBoxResult(1, ["Tempest of Seven", "Glacial Volley"], [], 0, false, 2));
    var (evoBanner, evoKind) = RunDirector.FormatTreasureBanner(twoEvoOutcome);
    Check(evoKind == 3 && evoBanner.StartsWith("EVOLUTIONS UNLOCKED", StringComparison.Ordinal) &&
          evoBanner.Contains("Tempest of Seven", StringComparison.Ordinal) &&
          evoBanner.Contains("Glacial Volley", StringComparison.Ordinal),
        $"Multi-evolution 1x banner dropped earlier evolution(s): '{evoBanner}'.");
    var fourEvoOutcome = new CollectOutcome(100, false, false, true, "Eclipse Singularity",
        new TreasureBoxResult(1, ["Tempest of Seven", "Glacial Volley", "Eye of the Storm", "Eclipse Singularity"], [], 0, false, 4));
    var (fourEvoBanner, _) = RunDirector.FormatTreasureBanner(fourEvoOutcome);
    Check(fourEvoBanner.Contains("+1 more", StringComparison.Ordinal), $"4-evolution 1x banner lacked '+1 more' suffix: '{fourEvoBanner}'.");

    // 4. Folca Fortune & Vitality meta card descriptions include luck and crit damage bonuses.
    using var townPath = new TestDirectory();
    var townGame = new FakeBridge { InQuest = false, InTown = true };
    var townDirector = new RunDirector(townPath.Path, new SurvivorSettings(60, 8, 1, 11, UseNativeConfluxUi: false), _ => { });
    var shop = Step(townDirector, townGame, new HudCommand(0, HudAction.OpenMeta, 0));
    var fortuneCard = shop.Cards.Single(c => c.Title == "Fortune");
    var vitalityCard = shop.Cards.Single(c => c.Title == "Vitality");
    Check(fortuneCard.Description.Contains("+4% luck", StringComparison.OrdinalIgnoreCase),
        $"Folca Fortune card omitted +4% luck bonus: '{fortuneCard.Description}'.");
    Check(vitalityCard.Description.Contains("+3% Crit Damage", StringComparison.OrdinalIgnoreCase),
        $"Folca Vitality card omitted +3% Crit Damage bonus: '{vitalityCard.Description}'.");
}

static void FrozenTimerClockAndProgressionAccuracy()
{
    // 1. FrozenTimerClock: Esc pause (OnPlacementUpdate skipped), dual-hook idempotence, resume boundary, Reset(), non-monotonic guard.
    var clock = new FrozenTimerClock();
    const long Tick = 16_000; // simulated 16ms frame
    long now = 1_000_000;
    Check(clock.Advance(now, frozen: false) == 0, "Initial unfrozen frame shifted unexpectedly.");
    now += Tick;
    Check(clock.Advance(now, frozen: false) == 0, "Unfrozen combat frame shifted unexpectedly.");

    // Simulate 30s native Esc/Options pause where only PumpStage (pre+post) runs and OnPlacementUpdate is skipped.
    long pauseStart = now;
    long totalShift = 0;
    for (int frame = 0; frame < 1800; frame++)
    {
        now += Tick;
        totalShift += clock.Advance(now, frozen: true);  // PumpStage pre-Publish
        now += 100;
        totalShift += clock.Advance(now, frozen: true);  // PumpStage post-Publish
    }
    // Resume frame: StageBlocked flips false in PumpStage pre-Publish, then post-Publish and OnPlacementUpdate run unfrozen.
    now += Tick;
    long resumeShift = clock.Advance(now, frozen: false);
    totalShift += resumeShift;
    long expectedEscDuration = now - pauseStart;
    Check(resumeShift == Tick && totalShift == expectedEscDuration,
        $"Esc-pause shift drifted (got {totalShift}, expected {expectedEscDuration}, resumeShift={resumeShift}).");
    now += 100;
    Check(clock.Advance(now, frozen: false) == 0, "Post-resume PumpStage shifted after unfreezing.");
    now += 200;
    Check(clock.Advance(now, frozen: false) == 0, "Post-resume OnPlacementUpdate shifted after unfreezing.");

    // Simulate upgrade pause where PumpStage pre, PumpStage post, AND OnPlacementUpdate all run (including identical timestamps).
    long upgStart = now;
    long upgShift = 0;
    for (int frame = 0; frame < 120; frame++)
    {
        now += Tick;
        upgShift += clock.Advance(now, frozen: true); // PumpStage pre
        upgShift += clock.Advance(now, frozen: true); // identical timestamp -> 0
        now += 50;
        upgShift += clock.Advance(now, frozen: true); // PumpStage post
        now += 150;
        upgShift += clock.Advance(now, frozen: true); // OnPlacementUpdate
    }
    now += Tick;
    upgShift += clock.Advance(now, frozen: false); // unfreeze boundary
    Check(upgShift == now - upgStart,
        $"Dual-hook upgrade pause double-shifted or dropped ticks (got {upgShift}, expected {now - upgStart}).");

    // Non-monotonic timestamp guard
    Check(clock.Advance(now - 500, frozen: true) == 0, "Non-monotonic timestamp produced a negative or nonzero shift.");

    // Context reset guard (e.g., LeaveContext / TryClear / quest entry): stale frozen flag and timestamp must not leak.
    clock.Reset();
    Check(clock.Advance(now + 10_000_000, frozen: false) == 0, "Reset clock leaked prior frozen state or timestamp.");

    // 2. Progression.CanReroll & in-match Vitality +6% Max HP card description.
    var prog = new Progression(new RunRandom(13), new MetaProfile(0, 0, Fortune: 9)); // 4 rerolls
    prog.AddExperience(1_000_000);
    bool sawVitalityCard = false;
    bool sawCanRerollTrue = false;
    bool sawCanRerollFalseWithRerollsLeft = false;
    while (prog.Offer())
    {
        if (prog.CanReroll) sawCanRerollTrue = true;
        foreach (var card in prog.Cards)
        {
            if (card.Title == "Vitality")
            {
                sawVitalityCard = true;
                string row(string label) => (card.Stats ?? []).FirstOrDefault(r => r.Label == label).Next ?? "";
                Check(row("Party Max HP") != "" && row("Crit Rate") != "" && row("Crit Damage") != "" && row("HP Regen") != "",
                    "In-match Vitality card omitted one of its four stats.");
                // The card once promised 0.4% per rank while the engine healed 0.2%.
                var probe = new Progression(new RunRandom(1), new MetaProfile(0));
                float before = probe.ComputePartyStats().RecoveryPerSecond;
                probe.MaxAllPassivesSandbox();
                float perRank = (probe.ComputePartyStats().RecoveryPerSecond - before) / Progression.MaxRank(UpgradeId.Vitality);
                Check(probe.BuildPassiveStatsPreview(UpgradeId.Vitality, 0, 1).First(r => r.Label == "HP Regen").Next ==
                      FormattableString.Invariant($"{perRank * 100f:0.00}% / s"), "Vitality's shown regeneration must match the engine.");
            }
        }
        if (prog.Rerolls > 0 && !prog.CanReroll)
        {
            sawCanRerollFalseWithRerollsLeft = true;
            Check(!prog.Offer(reroll: true), "Offer(reroll: true) succeeded when CanReroll was false.");
        }
        Check(prog.Select(0), "Failed to advance progression during CanReroll check.");
    }
    Check(sawVitalityCard, "Never saw in-match Vitality card during progression sweep.");
    Check(sawCanRerollTrue, "CanReroll was never true early in a run with rerolls.");
    Check(sawCanRerollFalseWithRerollsLeft, "CanReroll did not become false when <= 3 eligible upgrades remained.");

    // 3. Maxed-build 3x jackpot banner omits item list and displays gold cleanly.
    var maxedJackpot = new CollectOutcome(120, false, false, true, null, new TreasureBoxResult(3, [], [], 90, false, RerollsAdded: 0));
    var (jackpotText, jackpotKind) = RunDirector.FormatTreasureBanner(maxedJackpot);
    Check(jackpotKind == 2 && jackpotText == "TREASURE JACKPOT x3!  ·  +120 Gold",
        $"Unexpected maxed-build jackpot banner: '{jackpotText}'.");
}

static void AbyssalChainCascadingHopsAndEscalation()
{
    // 1. Verify modest, strictly decaying chain probabilities (keeps screen readable while rewarding rare multi-chains).
    float b1 = SpellScheduler.ChainHopChance(evolved: false, rank: 1, amount: 0, hopIndex: 1);
    float b2 = SpellScheduler.ChainHopChance(evolved: false, rank: 1, amount: 0, hopIndex: 2);
    float b3 = SpellScheduler.ChainHopChance(evolved: false, rank: 1, amount: 0, hopIndex: 3);
    float bCap = SpellScheduler.ChainHopChance(evolved: false, rank: 5, amount: 3, hopIndex: 5);
    Check(b1 is >= 0.25f and <= 0.35f && b2 < b1 * 0.55f && b3 < b2 * 0.55f && bCap == 0f,
        $"Base Abyssal Chain hop chances did not decay modestly (h1={b1:F2}, h2={b2:F2}, h3={b3:F2}, h5={bCap:F2}).");

    float e1 = SpellScheduler.ChainHopChance(evolved: true, rank: 5, amount: 3, hopIndex: 1);
    float e2 = SpellScheduler.ChainHopChance(evolved: true, rank: 5, amount: 3, hopIndex: 2);
    float e3 = SpellScheduler.ChainHopChance(evolved: true, rank: 5, amount: 3, hopIndex: 3);
    float eCap = SpellScheduler.ChainHopChance(evolved: true, rank: 5, amount: 3, hopIndex: 6);
    Check(e1 is >= 0.45f and <= 0.62f && e2 < e1 * 0.60f && e3 < e2 * 0.60f && eCap == 0f,
        $"Evolved Eclipse Singularity hop chances did not decay cleanly (h1={e1:F2}, h2={e2:F2}, h3={e3:F2}, h6={eCap:F2}).");

    // 2. Verify AoE explosion hits clustered enemies AND over multiple casts produces both single blasts and escalating chains.
    var bridge = new FakeBridge { Attack = 1, NaturalKills = false, HoldBosses = true };
    var positions = new System.Numerics.Vector3[]
    {
        new(4f, 0f, 10f), new(5.5f, 0f, 10f), // clustered within Hop 0 AoE (3.6m)
        new(11f, 0f, 10f), new(17f, 0f, 10f)  // downstream targets for chained explosions
    };
    var live = new LiveEnemy[positions.Length];
    for (int i = 0; i < positions.Length; i++)
    {
        Check(bridge.Spawn(i + 1, 0x1700, positions[i], 240, 10f, out _) == SpawnStatus.Waiting, "Chain test enemy first poll should be Waiting.");
        Check(bridge.Spawn(i + 1, 0x1700, positions[i], 240, 10f, out var key) == SpawnStatus.Spawned, "Chain test enemy did not spawn.");
        live[i] = new LiveEnemy(key, positions[i]);
    }
    var prog = new Progression(new RunRandom(7), default);
    prog.AddExperience(500_000);
    while (prog.Rank(UpgradeId.AbyssalChain) < 5 && prog.Offer())
    {
        int pick = Array.FindIndex(prog.Cards, c => c.Title is "Abyssal Chain" or "Duplicator");
        Check(prog.Select(pick >= 0 ? pick : 0), "Failed to advance progression for Abyssal Chain test.");
    }
    Check(prog.Rank(UpgradeId.AbyssalChain) >= 1, "Could not acquire Abyssal Chain in test.");

    var scheduler = new SpellScheduler(8);
    int singleBlastCasts = 0, chainedCasts = 0, maxHopsSeen = 0;
    bool sawEscalation = false;
    int tick = 1;
    for (int cast = 0; cast < 16; cast++)
    {
        int vfxBefore = bridge.SpellEffects.Count;
        int dmgBefore = bridge.DamageAmounts.Count;
        scheduler.Cast(bridge, bridge.Frame, prog, live, tick);
        for (int dt = 1; dt <= 35; dt++)
            scheduler.Cast(bridge, bridge.Frame, prog, live, tick + dt);
        int hops = bridge.SpellEffects.Skip(vfxBefore).Count(e => e.Spell == MarkerKind.AbyssalChain);
        int hitCount = bridge.DamageAmounts.Count - dmgBefore;
        if (hops == 1) singleBlastCasts++;
        else if (hops >= 2)
        {
            chainedCasts++;
            var castDamages = bridge.DamageAmounts.Skip(dmgBefore).ToList();
            if (castDamages.Count >= 2 && castDamages.Max() > castDamages.Min())
                sawEscalation = true;
        }
        maxHopsSeen = Math.Max(maxHopsSeen, hops);
        // Hop 0 alone must hit both enemies standing inside its AoE cluster.
        Check(hitCount >= 2, $"Abyssal Chain explosion must be AoE hitting clustered enemies (hits={hitCount}).");
        tick += 600; // advance past cooldown for next cast
    }
    Check(singleBlastCasts >= 1 && chainedCasts >= 1 && sawEscalation && maxHopsSeen <= 5,
        $"Expected modest probabilistic chains with escalation (single={singleBlastCasts}, chained={chainedCasts}, maxHops={maxHopsSeen}, escalation={sawEscalation}).");
}

static void DuplicatorCapManualEvolutionsAndBackoffRecovery()
{
    // 1. Duplicator (UpgradeId.Amount) is strictly capped at Lv.3 across both level-up offers and treasure jackpots.
    Check(Progression.MaxRank(UpgradeId.Amount) == 3 && Progression.MaxRank(UpgradeId.Might) == 5,
        "Duplicator MaxRank must be 3 while other passives remain 5.");
    bool testedDuplicator = false;
    for (int seed = 1; seed <= 12; seed++)
    {
        var prog = new Progression(new RunRandom(seed), new MetaProfile(0, 0, Fortune: 10));
        prog.AddExperience(500_000);
        while (prog.Offer())
        {
            int dupIdx = Array.FindIndex(prog.Cards, c => c.Title == "Duplicator");
            Check(prog.Select(dupIdx >= 0 ? dupIdx : 0), "Failed to advance progression in Duplicator cap check.");
            Check(prog.Rank(UpgradeId.Amount) <= 3, $"Duplicator exceeded Lv.3 via offers (rank={prog.Rank(UpgradeId.Amount)}).");
        }
        for (int c = 0; c < 40; c++)
        {
            var box = prog.CollectTreasureBox(30);
            Check(box.Evolutions.Length == 0, "Treasure box auto-evolved a spell.");
            Check(prog.Rank(UpgradeId.Amount) <= 3, $"Duplicator exceeded Lv.3 via treasure box (rank={prog.Rank(UpgradeId.Amount)}).");
        }
        if (prog.Rank(UpgradeId.Amount) == 3)
        {
            testedDuplicator = true;
            var dupSlot = prog.PassiveSlotSummaries().Single(s => s.Name == "Duplicator");
            Check(dupSlot.Rank == 3 && dupSlot.MaxRank == 3, $"Duplicator slot summary mismatch ({dupSlot.Rank}/{dupSlot.MaxRank}).");
            break;
        }
    }
    Check(testedDuplicator, "Could not acquire Duplicator to Lv.3 across seeds.");

    // 2. Concurrent mob backoff cancels all remaining pending mob requests so they cannot starve spawns in an infinite timeout loop.
    var game = new FakeBridge { WaitForever = true, CanDamage = false, NaturalKills = false };
    var logs = new List<string>();
    int reqId = 0;
    var enc = new Encounters(new RunRandom(55), enemyLimit: 120, bossLimit: 1, () => ++reqId, logs.Add);
    int startTick = 750 * RunDirector.TicksPerSecond;
    int backoffTick = -1;
    for (int dt = 0; dt < 200; dt++)
    {
        int t = startTick + dt;
        game.Advance();
        enc.Observe(game, game.Frame.PlayerPosition, t);
        enc.Maintain(game, game.Frame.PlayerPosition, t);
        if (logs.Any(l => l.Contains("backing off")))
        {
            backoffTick = t;
            break;
        }
    }
    Check(backoffTick > 0, "Expected concurrent mob timeout backoff to trigger.");
    Check(game.Pending == 0, $"Backoff left {game.Pending} stranded pending requests that would cause an infinite timeout loop.");

    // Unblock spawns and step past the 15s backoff window: mobs must resume spawning cleanly without timing out again.
    int timeoutsAtBackoff = logs.Count(l => l.Contains("spawn timed out"));
    game.WaitForever = false;
    for (int dt = 1; dt <= 200; dt++)
    {
        int t = backoffTick + dt;
        game.Advance();
        enc.Observe(game, game.Frame.PlayerPosition, t);
        enc.Maintain(game, game.Frame.PlayerPosition, t);
    }
    int timeoutsAfterRecovery = logs.Count(l => l.Contains("spawn timed out")) - timeoutsAtBackoff;
    Check(timeoutsAfterRecovery == 0 && enc.Alive >= 10,
        $"Horde failed to recover cleanly after backoff (extraTimeouts={timeoutsAfterRecovery}, alive={enc.Alive}).");
    enc.Cleanup(game);
}

static void HordeCorpseReplenishmentAndCdrSbaScaling()
{
    // 1. Spell CDR drives character ability CDR 1:1 and SBA gain speed 3:1 (-30% spell CD => -30% skill CD & +90% SBA gain).
    var metaProg = new Progression(new RunRandom(11), new MetaProfile(0, Might: 0, Haste: 5));
    var metaStats = metaProg.ComputePartyStats();
    Check(MathF.Abs(metaStats.AbilityCooldownReductionBonus - 10f) < 0.01f &&
          MathF.Abs(metaStats.SbaGainBonus - 30f) < 0.01f,
        $"Meta Haste 5 (-10% CDR) should grant 10% skill CDR and 30% SBA gain (got {metaStats.AbilityCooldownReductionBonus:F1}% / {metaStats.SbaGainBonus:F1}%).");
    Check(metaProg.FormatStatsSummary().Contains("SBA +30%", StringComparison.Ordinal),
        $"Stats summary missing SBA gain readout: {metaProg.FormatStatsSummary()}");

    // Advance Arcane Haste to rank 4 with Meta Haste 5 (-10% meta + -20% Arcane Haste = -30% spell CDR => +90% SBA gain).
    var runProg = new Progression(new RunRandom(19), new MetaProfile(0, Might: 0, Haste: 5));
    runProg.AddExperience(500_000);
    while (runProg.Rank(UpgradeId.Haste) < 4 && runProg.Offer())
    {
        // Overcharged (foil) cards grant +2 ranks and would skip Lv.4; take a different card instead.
        int hasteIdx = Array.FindIndex(runProg.Cards, c => c.Title == "Arcane Haste" && !c.IsOvercharged);
        if (hasteIdx < 0)
        {
            hasteIdx = Array.FindIndex(runProg.Cards, c => c.Title != "Arcane Haste" && !c.IsOvercharged);
            if (hasteIdx < 0) hasteIdx = Array.FindIndex(runProg.Cards, c => c.Title != "Arcane Haste");
            if (hasteIdx < 0) hasteIdx = 0;
        }
        Check(runProg.Select(hasteIdx), "Failed to pick upgrade while building Arcane Haste Lv.4.");
    }
    Check(runProg.Rank(UpgradeId.Haste) == 4, $"Could not reach Arcane Haste Lv.4 (rank={runProg.Rank(UpgradeId.Haste)}).");
    var haste30 = runProg.ComputePartyStats();
    Check(MathF.Abs(haste30.AbilityCooldownReductionBonus - 30f) < 0.01f &&
          MathF.Abs(haste30.SbaGainBonus - 90f) < 0.01f,
        $"-30% spell cooldown (-5%/rank Arcane Haste + -10% meta) must grant 30% skill CDR and +90% SBA gain (got {haste30.AbilityCooldownReductionBonus:F1}% / {haste30.SbaGainBonus:F1}%).");

    // Verify 0-meta Arcane Haste Lv.2 is exactly -10% CDR and +30% SBA gain (-5% per level).
    var pureHaste = new Progression(new RunRandom(19), new MetaProfile(0, 0));
    pureHaste.AddExperience(500_000);
    while (pureHaste.Rank(UpgradeId.Haste) < 2 && pureHaste.Offer())
    {
        // Overcharged (foil) cards grant +2 ranks and could skip Lv.2; take a different card instead.
        int hasteIdx = Array.FindIndex(pureHaste.Cards, c => c.Title == "Arcane Haste" && !c.IsOvercharged);
        if (hasteIdx < 0)
        {
            hasteIdx = Array.FindIndex(pureHaste.Cards, c => c.Title != "Arcane Haste" && !c.IsOvercharged);
            if (hasteIdx < 0) hasteIdx = Array.FindIndex(pureHaste.Cards, c => c.Title != "Arcane Haste");
            if (hasteIdx < 0) hasteIdx = 0;
        }
        Check(pureHaste.Select(hasteIdx), "Failed to pick upgrade while building Arcane Haste Lv.2.");
    }
    var pureStats = pureHaste.ComputePartyStats();
    Check(MathF.Abs(pureStats.AbilityCooldownReductionBonus - 10f) < 0.01f &&
          MathF.Abs(pureStats.SbaGainBonus - 30f) < 0.01f,
        $"Arcane Haste Lv.2 must be -10% CD and +30% SBA gain (got {pureStats.AbilityCooldownReductionBonus:F1}% / {pureStats.SbaGainBonus:F1}%).");

    // Verify Armor/Vitality defensive bounds stay moderated (Armor <= 25%, Regen <= 3%/s).
    var maxProg = new Progression(new RunRandom(7), new MetaProfile(0, 10, 10, 10, 10, 10, 10));
    maxProg.AddExperience(1_000_000);
    while (maxProg.Offer()) Check(maxProg.Select(0), "Failed to max progression.");
    var maxStats = maxProg.ComputePartyStats();
    Check(maxStats.ArmorBonus <= 25.01f && maxStats.RecoveryPerSecond <= 0.0301f,
        $"Defensive passives too strong (Armor={maxStats.ArmorBonus:F1}%, Regen={maxStats.RecoveryPerSecond * 100f:F2}%/s).");
    Check(MathF.Abs(maxStats.AbilityCooldownReductionBonus - (1f - maxProg.Cooldown) * 100f) < 0.01f &&
          MathF.Abs(maxStats.SbaGainBonus - maxStats.AbilityCooldownReductionBonus * 3f) < 0.01f,
        "Maxed build violated 1:3 CDR-to-SBA ratio.");

    // 2. Mid-game (18 min remaining, tick = 1020s) horde builds steadily (without snapping straight to cap)
    // and keeps replenishing cleanly even when many killed mobs are still retiring.
    var game = new FakeBridge { CanDamage = false, NaturalKills = false };
    int reqId = 0;
    var enc = new Encounters(new RunRandom(42), enemyLimit: 250, bossLimit: 1, () => ++reqId, _ => { });
    int midTick = 1020 * RunDirector.TicksPerSecond;
    for (int i = 0; i < 100; i++)
    {
        game.Advance();
        enc.Observe(game, game.Frame.PlayerPosition, midTick + i);
        enc.Maintain(game, game.Frame.PlayerPosition, midTick + i);
    }
    int liveBeforeKill = enc.Alive;
    Check(liveBeforeKill is >= 35 and < 80, $"Mid-game 10s horde density out of deliberate range (alive={liveBeforeKill}).");
    // Kill all living mobs so ~40+ retiring corpses occupy _actors simultaneously; next pulses must still spawn fresh mobs.
    game.KillAll();
    int spawnedBefore = game.Spawned.Count;
    for (int i = 100; i < 130; i++)
    {
        game.Advance();
        enc.Observe(game, game.Frame.PlayerPosition, midTick + i);
        enc.Maintain(game, game.Frame.PlayerPosition, midTick + i);
    }
    int spawnedDuringRetirement = game.Spawned.Count - spawnedBefore;
    Check(spawnedDuringRetirement >= 10,
        $"Retiring corpses starved mid-game horde replenishment (spawnedDuringRetirement={spawnedDuringRetirement}, alive={enc.Alive}).");
    enc.Cleanup(game);
}

static void BatchNineDuoPartyBriefingAndUncap()
{
    // 1. Additive 1.65x party HP multiplier per extra party member (1p=1.00x, 2p=1.65x, 3p=2.30x, 4p=2.95x).
    Check(MathF.Abs(Encounters.PartyHealthMultiplier(1) - 1.00f) < 0.001f &&
          MathF.Abs(Encounters.PartyHealthMultiplier(2) - 1.65f) < 0.001f &&
          MathF.Abs(Encounters.PartyHealthMultiplier(3) - 2.30f) < 0.001f &&
          MathF.Abs(Encounters.PartyHealthMultiplier(4) - 2.95f) < 0.001f,
        "PartyHealthMultiplier did not follow 1 + 0.65 * (party - 1).");

    var soloGame = new FakeBridge { CanDamage = false, NaturalKills = false };
    var partyGame = new FakeBridge { CanDamage = false, NaturalKills = false, PartyCount = 4 };
    int reqSolo = 0, reqParty = 0;
    var soloEnc = new Encounters(new RunRandom(77), 10, 1, () => ++reqSolo, _ => { });
    var partyEnc = new Encounters(new RunRandom(77), 10, 1, () => ++reqParty, _ => { });
    for (int t = 1; t <= 12; t++)
    {
        soloGame.Advance();
        partyGame.Advance();
        soloEnc.Observe(soloGame, soloGame.Frame.PlayerPosition, t);
        partyEnc.Observe(partyGame, partyGame.Frame.PlayerPosition, t);
        soloEnc.Maintain(soloGame, soloGame.Frame.PlayerPosition, t, partyCount: 1);
        partyEnc.Maintain(partyGame, partyGame.Frame.PlayerPosition, t, partyCount: 4);
    }
    Check(soloGame.Spawned.Count > 0 && partyGame.Spawned.Count > 0 &&
          MathF.Abs(partyGame.Spawned[0].Scale - soloGame.Spawned[0].Scale * 2.95f) < 0.01f,
        $"4-player enemy HP scale did not scale by 2.95x (solo={soloGame.Spawned[0].Scale:F2}, party4={partyGame.Spawned[0].Scale:F2}).");
    soloEnc.Cleanup(soloGame);
    partyEnc.Cleanup(partyGame);

    // 2. Seofon & Tweyen duo boss spawns BOTH 0x8000 and 0x8100 together and sets partner model cleanly without double-bannering.
    bool sawDuo = false;
    for (int seed = 1; seed <= 40 && !sawDuo; seed++)
    {
        var duoGame = new FakeBridge { CanDamage = false, NaturalKills = false, HoldBosses = true };
        int reqId = 0;
        var duoEnc = new Encounters(new RunRandom(seed), 16, 1, () => ++reqId, _ => { });
        for (int slot = 1; slot <= Encounters.BossSlotCount && !sawDuo; slot++)
        {
            int baseTick = slot * Encounters.BossIntervalSeconds * RunDirector.TicksPerSecond;
            bool primaryDuoSpawned = false;
            int partnerSpawnCount = 0;
            for (int dt = 0; dt < 12; dt++)
            {
                duoGame.Advance();
                duoEnc.Observe(duoGame, duoGame.Frame.PlayerPosition, baseTick + dt);
                duoEnc.Maintain(duoGame, duoGame.Frame.PlayerPosition, baseTick + dt, partyCount: 1);
                if (duoEnc.BossSpawnedThisTick && duoEnc.LastSpawnedBossModel == 0x8000)
                {
                    Check(duoEnc.LastSpawnedBossPartnerModel == 0x8100, "Seofon spawn did not declare Tweyen partner.");
                    primaryDuoSpawned = true;
                }
                else if (primaryDuoSpawned)
                {
                    Check(!duoEnc.BossSpawnedThisTick, "Duo partner spawn falsely re-triggered BossSpawnedThisTick cut-in.");
                }
                if (primaryDuoSpawned && duoEnc.Bosses == 2)
                {
                    var latestTwo = duoGame.Spawned.Where(s => FakeBridge.IsBoss(s.Model)).TakeLast(2).Select(s => s.Model).ToHashSet();
                    Check(latestTwo.Contains(0x8000) && latestTwo.Contains(0x8100), "Duo did not spawn both Seofon (0x8000) and Tweyen (0x8100).");
                    partnerSpawnCount++;
                    sawDuo = true;
                    break;
                }
            }
            Check(!primaryDuoSpawned || partnerSpawnCount > 0, $"Seed {seed} slot {slot} spawned Seofon without Tweyen.");
            duoGame.KillBosses();
            for (int settle = 0; settle < 12; settle++)
            {
                duoGame.Advance();
                duoEnc.Observe(duoGame, duoGame.Frame.PlayerPosition, baseTick + 20 + settle);
            }
        }
        duoEnc.Cleanup(duoGame);
    }
    Check(sawDuo, "Could not reproduce Seofon & Tweyen duo boss spawn across seeds.");

    // 3. In-quest F4 briefing pause toggles native pause, suspends active timer, populates stats, and resumes cleanly.
    using var path = new TestDirectory();
    var briefGame = new FakeBridge { CanDamage = false, NaturalKills = false, Attack = 24_500, PartyCount = 2 };
    var director = new RunDirector(path.Path, new SurvivorSettings(120, 8, 1, 42, UseNativeConfluxUi: false), _ => { });
    var running = AdvanceUntil(director, briefGame, h => h.ActiveSeconds >= 2.0, showUi: true, maxSteps: 100);
    Check(!running.BriefingOpen && !briefGame.Paused, "Briefing started open unexpectedly.");
    var opened = Step(director, briefGame, new HudCommand(running.OfferId, HudAction.ToggleBriefing, 0), showUi: true);
    Check(opened.BriefingOpen && briefGame.Paused && opened.Status == "Briefing" && opened.PartyCount == 2 && opened.BuildStats.Attack == 24_500,
        $"F4 briefing did not pause and populate stats (open={opened.BriefingOpen}, paused={briefGame.Paused}, status={opened.Status}).");
    double pausedTime = opened.ActiveSeconds;
    for (int i = 0; i < 10; i++)
        Check(Step(director, briefGame, showUi: true).ActiveSeconds == pausedTime, "Active timer advanced while F4 briefing was open.");
    var resumed = Step(director, briefGame, new HudCommand(opened.OfferId, HudAction.ToggleBriefing, 0), showUi: true);
    Check(!resumed.BriefingOpen && !briefGame.Paused, "Second F4 toggle did not close briefing and resume combat.");
    Check(Step(director, briefGame, showUi: true).ActiveSeconds > pausedTime, "Combat timer did not resume after closing briefing.");

    // 3b. F4 briefing can also be toggled during an active Level-Up Draft without losing cards, offer ID, or pause.
    briefGame.NaturalKills = true;
    var draftOffer = AdvanceUntil(director, briefGame, h => h.Cards.Length > 0, showUi: true, maxSteps: 600);
    int draftOfferId = draftOffer.OfferId;
    int draftCardCount = draftOffer.Cards.Length;
    Check(draftCardCount > 0 && briefGame.Paused && !draftOffer.BriefingOpen, "Expected active paused Level-Up Draft before F4 peek.");
    var draftBrief = Step(director, briefGame, new HudCommand(draftOfferId, HudAction.ToggleBriefing, 0), showUi: true);
    Check(draftBrief.BriefingOpen && draftBrief.Cards.Length == draftCardCount && draftBrief.OfferId == draftOfferId && briefGame.Paused,
        "F4 during Level-Up Draft must open Briefing while preserving cards, OfferId, and pause.");
    var ignoredSelect = Step(director, briefGame, new HudCommand(draftOfferId, HudAction.Select, 0), showUi: true);
    Check(ignoredSelect.BriefingOpen && ignoredSelect.Cards.Length == draftCardCount && ignoredSelect.OfferId == draftOfferId,
        "Select must be ignored while F4 Briefing is open over Level-Up Draft.");
    var backToDraft = Step(director, briefGame, new HudCommand(draftOfferId, HudAction.ToggleBriefing, 0), showUi: true);
    Check(!backToDraft.BriefingOpen && backToDraft.Cards.Length == draftCardCount && backToDraft.OfferId == draftOfferId && briefGame.Paused,
        "Closing F4 Briefing during Draft must return cleanly to the same paused Draft.");
    var afterPick = Step(director, briefGame, new HudCommand(draftOfferId, HudAction.Select, 0), showUi: true);
    Check(!afterPick.BriefingOpen && afterPick.Cards.Length == 0, "Selecting a Draft card after closing F4 Briefing failed.");
    director.Release(briefGame);

    // 4. SpellScheduler damage cap is uncapped above 99,999,999 when base damage & cap scale exceed 100M.
    var uncapGame = new FakeBridge { NaturalKills = false, Attack = 50_000_000 };
    var uncapProg = new Progression(new RunRandom(17), new MetaProfile(0, Might: 10));
    uncapProg.AddExperience(1_000_000);
    while (uncapProg.Offer())
    {
        int evoOrMight = Array.FindIndex(uncapProg.Cards, c => c.IsEvolution || c.Title is "Astral Might" or "Lapide");
        Check(uncapProg.Select(evoOrMight >= 0 ? evoOrMight : 0), "Failed to advance progression for uncap test.");
    }
    // Check the high-cap path for a fully upgraded Legacy Might build.
    Check(uncapProg.Might > 1.5f && uncapProg.DamageCapScale >= 4.0f, "Expected high Might/Cap progression.");
}

static void ExcessCritRateUncappedDamage()
{
    // 1. Pure CritOverflow boundary and invalid-input checks
    Check(CritOverflow.ExcessPercent(-10f) == 0f, "Negative crit rate produced excess.");
    Check(CritOverflow.ExcessPercent(0f) == 0f, "Zero crit rate produced excess.");
    Check(CritOverflow.ExcessPercent(99.9f) == 0f, "Sub-100% crit rate produced excess.");
    Check(CritOverflow.ExcessPercent(100f) == 0f, "Exact 100% crit rate produced excess.");
    Check(MathF.Abs(CritOverflow.ExcessPercent(135f) - 35f) < 0.001f, "135% crit rate must yield 35% excess.");
    Check(Math.Abs(CritOverflow.PostCapMultiplier(160f) - 1.60) < 0.0001, "160% crit rate must yield 1.60x post-cap multiplier.");
    Check(CritOverflow.ExcessPercent(float.NaN) == 0f && CritOverflow.ExcessPercent(float.PositiveInfinity) == 0f &&
          CritOverflow.ExcessPercent(float.NegativeInfinity) == 0f, "Non-finite crit rate was not clamped to 0.");
    Check(CritOverflow.ExcessPercent(5000f) == CritOverflow.MaxExcessPercent, "Extreme crit rate was not bounded by MaxExcessPercent.");

    // 2. Native post-cap multiplier helper (ExPlAttack::vt[21] detour math)
    Check(CritOverflow.ComputeNativePostCapMultiplier(1.0f, isCrit: 0, critRateFraction: 1.50f, postCapDamage: 1_000_000) == 1.0f,
        "Non-crit hit must not receive excess crit bonus.");
    Check(CritOverflow.ComputeNativePostCapMultiplier(1.0f, isCrit: 1, critRateFraction: 1.00f, postCapDamage: 1_000_000) == 1.0f,
        "Exact 100% crit hit must not receive excess crit bonus.");
    Check(MathF.Abs(CritOverflow.ComputeNativePostCapMultiplier(1.0f, isCrit: 1, critRateFraction: 1.45f, postCapDamage: 1_000_000) - 1.45f) < 0.0001f,
        "145% crit hit must yield 1.45x post-cap multiplier.");
    Check(MathF.Abs(CritOverflow.ComputeNativePostCapMultiplier(1.25f, isCrit: 1, critRateFraction: 1.40f, postCapDamage: 1_000_000) - 1.75f) < 0.0001f,
        "Excess crit must stack multiplicatively with existing post-cap multiplier.");
    Check(CritOverflow.ComputeNativePostCapMultiplier(1.0f, isCrit: 1, critRateFraction: 1.60f, postCapDamage: 1_000_000, hitFlagsHi: 0x00001000u) == 1.0f &&
          CritOverflow.ComputeNativePostCapMultiplier(1.0f, isCrit: 1, critRateFraction: 1.60f, postCapDamage: 1_000_000, hitFlagsHi: 0x10000000u) == 1.0f &&
          CritOverflow.ComputeNativePostCapMultiplier(1.0f, isCrit: 1, critRateFraction: 1.60f, postCapDamage: 1_000_000, hitFlagsHi: 0x10001000u) == 1.0f,
        "Fixed/direct-damage hits (HitParam+0xec bits 44/60) must not receive excess crit scaling.");
    float safeOverflowMult = CritOverflow.ComputeNativePostCapMultiplier(1.0f, isCrit: 1, critRateFraction: 3.0f, postCapDamage: 800_000_000);
    Check(800_000_000.0 * safeOverflowMult <= CritOverflow.MaxSafeNativeDamage &&
          (double)((float)800_000_000 * safeOverflowMult) <= CritOverflow.MaxSafeNativeDamage &&
          safeOverflowMult > 1.0f,
        $"Overflow guard failed to keep single-precision native damage within safe ceiling (mult={safeOverflowMult}).");
    Check(CritOverflow.ComputeNativePostCapMultiplier(1.25f, isCrit: 1, critRateFraction: 2.0f, postCapDamage: 1_200_000_000) == 1.25f,
        "Hits already above MaxSafeNativeDamage must preserve originalMult without shrinking it.");
    Check(CritOverflow.ComputeNativePostCapMultiplier(0f, isCrit: 1, critRateFraction: 2.0f, postCapDamage: 1000) == 0f &&
          CritOverflow.ComputeNativePostCapMultiplier(1.0f, isCrit: 1, critRateFraction: float.NaN, postCapDamage: 1000) == 1.0f,
        "Zero/NaN native inputs were not guarded.");

    // 3. SpellScheduler end-to-end: excess crit rate ignores the spell damage cap
    static int CastLapideHit(PlayerBuildStats build, MetaProfile meta)
    {
        var game = new FakeBridge { NaturalKills = false, Attack = build.Attack, Build = build };
        var prog = new Progression(new RunRandom(17), meta);
        var sched = new SpellScheduler(8);
        var p = game.Frame.PlayerPosition + new System.Numerics.Vector3(2, 0, 0);
        game.Spawn(1, 0x0500, p, 250, 5000f, out _);
        Check(game.Spawn(1, 0x0500, p, 250, 5000f, out var actor) == SpawnStatus.Spawned, "Test boss did not spawn.");
        game.SetActorHitPoints(actor, 100_000_000);
        LiveEnemy[] live = [new(actor, p)];
        sched.Cast(game, game.Frame, prog, live, 1);
        sched.Cast(game, game.Frame, prog, live, 3);
        sched.Cast(game, game.Frame, prog, live, 14);
        Check(game.DamageAmounts.Count == 2, $"Expected 2-phase Lapide (drop + burst), got {game.DamageAmounts.Count} hits.");
        return game.DamageAmounts[0] + game.DamageAmounts[1];
    }

    // Lapide Lv.1 base cap is 4,556,250. The arena bonus raises it to 6,834,375.
    // Uncapped Crit Damage applies post-cap (1.20 + CritDamage/100): at 100% crit + 50% CritDamage => 1.70x base cap.
    var atCapNoCrit = CastLapideHit(new PlayerBuildStats(50_000_000, CritRate: 0f, CritDamage: 50f, 0f, 0f, 0f, 0f, 0f), new MetaProfile(0, 0));
    Check(atCapNoCrit == 6_834_375, $"Expected 0% crit Lapide to hit exact arena cap 6,834,375, got {atCapNoCrit}.");

    var atCapCrit = CastLapideHit(new PlayerBuildStats(50_000_000, CritRate: 100f, CritDamage: 50f, 0f, 0f, 0f, 0f, 0f), new MetaProfile(0, 0));
    Check(atCapCrit == (int)Math.Round(6_834_375 * 1.70), $"Expected 100% crit + 50% CritDamage Lapide to bypass cap, got {atCapCrit}.");

    var excess50 = CastLapideHit(new PlayerBuildStats(50_000_000, CritRate: 150f, CritDamage: 50f, 0f, 0f, 0f, 0f, 0f), new MetaProfile(0, 0));
    Check(excess50 == (int)Math.Round(6_834_375 * 1.70 * 1.50), $"Expected 150% crit + 50% CritDamage Lapide to stack post-cap, got {excess50}.");

    // Fortune/Luck crit bonus (+5% per +100% luck; meta Fortune Lv.10 = +40% luck => +2% crit => 102% total) also overflows cap alongside base 1.20x crit dmg.
    var luckOverflow = CastLapideHit(new PlayerBuildStats(50_000_000, CritRate: 100f, CritDamage: 0f, 0f, 0f, 0f, 0f, 0f), new MetaProfile(0, 0, Fortune: 10));
    Check(luckOverflow == (int)Math.Round(6_834_375 * 1.20 * 1.02), $"Expected Luck crit overflow + base crit dmg, got {luckOverflow}.");

    // Excess crit + uncapped Crit Damage (50% => 1.70x) + Supplementary Damage (100% proc => 1.20x) all bypass cap multiplicatively.
    var excessPlusSupp = CastLapideHit(new PlayerBuildStats(50_000_000, CritRate: 250f, CritDamage: 50f, 0f, 0f, 0f, 0f, SupplementaryChance: 1f), new MetaProfile(0, 0));
    Check(excessPlusSupp == (int)Math.Round(6_834_375 * 1.70 * 2.50 * 1.20), $"Expected 250% crit + 50% crit dmg + 100% supp, got {excessPlusSupp}.");
}

static void BatchTenSbaStackingGoldBountyAndRamp()
{
    // 1. Skyfall + Skybound Surge (+200%/lv SBA dmg, max 5 = +1000%, evolves into Bahamut's Judgment)
    bool testedSbaPair = false;
    for (int seed = 1; seed <= 30 && !testedSbaPair; seed++)
    {
        var prog = new Progression(new RunRandom(seed), new MetaProfile(0, 0));
        prog.AddExperience(1_000_000);
        while (prog.Offer())
        {
            int pref = Array.FindIndex(prog.Cards, c => c.Title is "Bahamut's Judgment" or "Skybound Surge" or "Skyfall");
            Check(prog.Select(pref >= 0 ? pref : 0), "Failed to advance progression for SBA test.");
        }
        if (prog.Rank(UpgradeId.Skybound) == 5 && prog.Evolved(UpgradeId.Skyfall))
        {
            testedSbaPair = true;
            Check(MathF.Abs(prog.SbaDamageBonus - 1000f) < 0.01f && MathF.Abs(prog.ComputePartyStats().SbaDamageBonus - 1000f) < 0.01f,
                $"Skybound Surge Lv.5 must grant +1000% SBA Damage (got {prog.SbaDamageBonus:F1}%).");
            Check(prog.AttackSlotSummaries().Any(s => s.Name == "Bahamut's Judgment" && s.Evolved),
                "Evolved Skyfall did not publish Bahamut's Judgment slot summary.");
        }
    }
    Check(testedSbaPair, "Could not acquire Skybound Surge Lv.5 + Bahamut's Judgment across seeds.");

    // 2. Native post-cap multiplier boosts SBA hits (HitSbaAttackFlag = 0x40000) by +200%/lv and stacks with excess crit.
    float sbaOnly = CritOverflow.ComputeNativePostCapMultiplier(1.0f, isCrit: 0, critRateFraction: 0.5f, postCapDamage: 2_000_000,
        hitFlagsHi: 0, attackTypeFlags: CritOverflow.HitSbaAttackFlag, sbaDamageBonusPercent: 1000f);
    Check(MathF.Abs(sbaOnly - 11.0f) < 0.001f, $"Lv.5 Skybound Surge SBA hit must yield 11.0x post-cap (got {sbaOnly}).");
    float nonSba = CritOverflow.ComputeNativePostCapMultiplier(1.0f, isCrit: 0, critRateFraction: 0.5f, postCapDamage: 2_000_000,
        hitFlagsHi: 0, attackTypeFlags: 0x10000u, sbaDamageBonusPercent: 1000f);
    Check(nonSba == 1.0f, "Non-SBA skill hit must not receive SBA Damage bonus.");
    float sbaPlusCrit = CritOverflow.ComputeNativePostCapMultiplier(1.0f, isCrit: 1, critRateFraction: 1.5f, postCapDamage: 2_000_000,
        hitFlagsHi: 0, attackTypeFlags: CritOverflow.HitSbaAttackFlag, sbaDamageBonusPercent: 300f);
    Check(MathF.Abs(sbaPlusCrit - 6.0f) < 0.001f, $"150% crit + 300% SBA bonus must stack to 1.5 * 4.0 = 6.0x (got {sbaPlusCrit}).");

    // 3. Abyssal Chain casts immediately when ready even if enemies are 22m away and bounces onto a solo boss.
    var chainGame = new FakeBridge { NaturalKills = false, Attack = 100 };
    var farPos = chainGame.Frame.PlayerPosition + new System.Numerics.Vector3(22f, 0f, 0f);
    chainGame.Spawn(1, 0x0500, farPos, 250, 1f, out _);
    Check(chainGame.Spawn(1, 0x0500, farPos, 250, 1f, out var farEnemy) == SpawnStatus.Spawned, "Far enemy failed to spawn.");
    var chainProg = new Progression(new RunRandom(7), default);
    chainProg.AddExperience(500_000);
    while (chainProg.Rank(UpgradeId.AbyssalChain) == 0 && chainProg.Offer())
    {
        int pick = Array.FindIndex(chainProg.Cards, c => c.Title == "Abyssal Chain");
        Check(chainProg.Select(pick >= 0 ? pick : 0), "Failed to unlock Abyssal Chain.");
    }
    var chainSched = new SpellScheduler(8);
    chainSched.Cast(chainGame, chainGame.Frame, chainProg, [new LiveEnemy(farEnemy, farPos)], tick: 1);
    Check(chainGame.SpellEffects.Any(e => e.Spell == MarkerKind.AbyssalChain),
        "Abyssal Chain failed to cast when ready with a living enemy 22m away.");

    // 4. Bosses stack freely when bossLimit > 1 (unkilled boss at 04:00 does NOT block 08:00 boss).
    var stackGame = new FakeBridge { HoldBosses = true, CanDamage = false, NaturalKills = false };
    int req = 0;
    var stackEnc = new Encounters(new RunRandom(42), enemyLimit: 250, bossLimit: 12, () => ++req, _ => { });
    int stackFirstTick = Encounters.BossIntervalSeconds * RunDirector.TicksPerSecond;
    for (int t = stackFirstTick; t <= stackFirstTick + RunDirector.TicksPerSecond; t++)
    {
        stackGame.Advance();
        stackEnc.Observe(stackGame, stackGame.Frame.PlayerPosition, t);
        stackEnc.Maintain(stackGame, stackGame.Frame.PlayerPosition, t);
    }
    Check(stackEnc.Bosses >= 1, "First stacking boss did not spawn at 04:00.");
    int afterFirst = stackEnc.Bosses;
    int stackSecondTick = Encounters.BossIntervalSeconds * 2 * RunDirector.TicksPerSecond;
    for (int t = stackSecondTick; t <= stackSecondTick + RunDirector.TicksPerSecond; t++)
    {
        stackGame.Advance();
        stackEnc.Observe(stackGame, stackGame.Frame.PlayerPosition, t);
        stackEnc.Maintain(stackGame, stackGame.Frame.PlayerPosition, t);
    }
    Check(stackEnc.Bosses > afterFirst, $"Second boss failed to stack on top of live first boss (bosses={stackEnc.Bosses}).");
    stackEnc.Cleanup(stackGame);

    // 5. Maxed-out progression offers "Skyfarer's Bounty" Gold card on level-up and awards gold.
    var maxProg = new Progression(new RunRandom(19), new MetaProfile(0, 0));
    maxProg.AddExperience(1_000_000);
    bool sawGoldBounty = false;
    long goldFromBounty = 0;
    while (maxProg.Offer())
    {
        if (maxProg.Cards.Length == 1 && maxProg.Cards[0].Title == "Skyfarer's Bounty" && maxProg.Cards[0].Category == "Gold")
            sawGoldBounty = true;
        Check(maxProg.Select(0), "Failed to select upgrade/gold bounty.");
        goldFromBounty += maxProg.LastGoldAward;
    }
    Check(sawGoldBounty && goldFromBounty >= Progression.GoldBountyBaseGold,
        $"Maxed build did not offer Skyfarer's Bounty Gold card (saw={sawGoldBounty}, gold={goldFromBounty}).");

    // 6. Enemy ATK progression curve ramps steeply from early to endgame so geared builds still face lethal danger.
    double early = Encounters.EnemyAttackScale(240);
    double mid = Encounters.EnemyAttackScale(300);
    double late = Encounters.EnemyAttackScale(360);
    double bossEnd = Encounters.EnemyAttackScale(400, isBoss: true);
    Check(early is >= 4.5 and <= 6.0 && mid is >= 18.5 and <= 24.0 && late is >= 58.0 and <= 74.0 && bossEnd is >= 160.0 and <= 195.0,
        $"Enemy ATK ramp out of expected range (Lv240={early:F2}x, Lv300={mid:F2}x, Lv360={late:F2}x, Lv400 Boss={bossEnd:F2}x).");

    // 7. 300-enemy horde ramps to exact 300 target at 3 minutes remaining (active = 1620s = 27:00) and sustains 300 live enemies.
    var horde300Game = new FakeBridge { CanDamage = false, NaturalKills = false };
    int req300 = 0;
    var horde300Enc = new Encounters(new RunRandom(300), enemyLimit: 300, bossLimit: 12, () => ++req300, _ => { });
    Check(horde300Enc.TargetMobsAt(0) == 18 &&
          horde300Enc.TargetMobsAt(1500 * RunDirector.TicksPerSecond) < 300 &&
          horde300Enc.TargetMobsAt(1620 * RunDirector.TicksPerSecond) == 300 &&
          horde300Enc.TargetMobsAt(1800 * RunDirector.TicksPerSecond) == 300,
        $"300-enemy ramp did not hit 300 at 3:00 remaining (0s={horde300Enc.TargetMobsAt(0)}, 25m={horde300Enc.TargetMobsAt(15000)}, 27m={horde300Enc.TargetMobsAt(16200)}).");
    int peakTick = 1620 * RunDirector.TicksPerSecond;
    for (int i = 0; i < 450; i++)
    {
        horde300Game.Advance();
        horde300Enc.Observe(horde300Game, horde300Game.Frame.PlayerPosition, peakTick + i);
        horde300Enc.Maintain(horde300Game, horde300Game.Frame.PlayerPosition, peakTick + i);
    }
    Check(horde300Enc.Alive >= 295 && horde300Enc.Allocated <= 300 && horde300Game.MaxAllocated <= 300,
        $"300-enemy horde at 3:00 remaining did not reach ~300 live enemies cleanly (alive={horde300Enc.Alive}, alloc={horde300Enc.Allocated}).");
    horde300Enc.Cleanup(horde300Game);
}

static void ProfileAndTown()
{
    // 1. Atomic save, duplicate transaction rejection, lock contention, and backup recovery.
    using var path = new TestDirectory();
    var errors = new List<string>();
    var first = new MetaProfileStore(path.Path, errors.Add);
    var concurrent = new MetaProfileStore(path.Path, errors.Add);
    var id = Guid.NewGuid();
    Check(first.TryGrant(id, 100) && first.TryGrant(id, 1000) && first.Snapshot.Currency == 100, "Duplicate transaction changed balance.");
    Check(concurrent.TryGrant(Guid.NewGuid(), 50) && concurrent.Snapshot.Currency == 150, "Independent writer lost prior grant.");
    Check(first.TryPurchase(MetaIds.Might) && first.Snapshot == new MetaProfile(120, Might: 1),
        "Rank purchase lacked atomic balance update.");

    string main = System.IO.Path.Combine(path.Path, "survivors.profile.json");
    string backup = System.IO.Path.Combine(path.Path, "survivors.profile.backup.json");
    var nextId = Guid.NewGuid();
    using (var held = new FileStream(System.IO.Path.Combine(path.Path, "survivors.profile.lock"), FileMode.Open,
        FileAccess.ReadWrite, FileShare.None))
        Check(!first.TryGrant(nextId, 5), "An overlapping writer bypassed the profile lock.");
    Check(first.TryGrant(nextId, 5) && first.Snapshot.Currency == 125, "Reward retry failed after lock release.");

    string originalBackup = File.ReadAllText(backup);
    File.WriteAllText(main, "{malformed");
    var recovered = new MetaProfileStore(path.Path, errors.Add);
    Check(recovered.Snapshot == new MetaProfile(120, Might: 1), "Backup did not recover the last valid profile.");
    Check(recovered.TryGrant(Guid.NewGuid(), 7) && recovered.Snapshot.Currency == 127, "Could not commit after recovery.");
    Check(File.ReadAllText(backup) == originalBackup && recovered.TryGrant(id, 700) && recovered.Snapshot.Currency == 127,
        "Recovery replaced the valid backup or lost its transaction ledger.");

    var malformed = JsonNode.Parse(File.ReadAllText(main))!;
    malformed["completedRuns"]!.AsArray().Add(malformed["completedRuns"]![0]!.DeepClone());
    string malformedMain = malformed.ToJsonString();
    File.WriteAllText(main, malformedMain);
    File.WriteAllText(backup, "NaN");
    Check(!recovered.TryGrant(Guid.NewGuid(), 600) && File.ReadAllText(main) == malformedMain &&
        File.ReadAllText(backup) == "NaN" && errors.Count >= 3, "Both invalid profiles were overwritten.");

    // 2. Backward compatibility with legacy 3-upgrade (Might/Magnetism/Fortune only) v1 profile JSON.
    using var legacyPath = new TestDirectory();
    var legacyRunId = Guid.NewGuid();
    string legacyJson = $$"""
    {
      "schemaVersion": 1,
      "currency": 250,
      "might": 2,
      "magnetism": 1,
      "fortune": 3,
      "completedRuns": ["{{legacyRunId}}"]
    }
    """;
    File.WriteAllText(System.IO.Path.Combine(legacyPath.Path, "survivors.profile.json"), legacyJson);
    var legacyStore = new MetaProfileStore(legacyPath.Path, _ => { });
    Check(legacyStore.Snapshot == new MetaProfile(250, Might: 2, Haste: 0, Area: 0, Magnetism: 1, Fortune: 3, Vitality: 0),
        "Legacy 3-upgrade profile JSON did not load with zeroed defaults for new upgrades.");
    Check(legacyStore.TryGrant(legacyRunId, 999) && legacyStore.Snapshot.Currency == 250,
        "Legacy completedRuns ledger was not preserved.");
    Check(legacyStore.TryPurchase(MetaIds.Haste) && legacyStore.TryPurchase(MetaIds.Area) && legacyStore.TryPurchase(MetaIds.Vitality),
        "Could not purchase newly added upgrades on a migrated legacy profile.");
    Check(legacyStore.Snapshot == new MetaProfile(160, Might: 2, Haste: 1, Area: 1, Magnetism: 1, Fortune: 3, Vitality: 1),
        "Migrated legacy profile did not persist all 6 upgrade ranks.");

    // 3. Folca town-gated shop with all 6 meta-upgrades and stale-offer protection.
    using var townPath = new TestDirectory();
    var profile = new MetaProfileStore(townPath.Path, _ => { });
    Check(profile.TryGrant(Guid.NewGuid(), 300), "Test balance could not be seeded.");
    var game = new FakeBridge { InQuest = false, InTown = false };
    var director = new RunDirector(townPath.Path, new SurvivorSettings(50, 8, 1, 42, UseNativeConfluxUi: false), _ => { });
    Check(!Step(director, game, new HudCommand(0, HudAction.OpenMeta, 0)).Visible, "Outside Folca the meta shop opened.");
    game.InTown = true;
    var shop = Step(director, game, new HudCommand(0, HudAction.OpenMeta, 0));
    Check(shop.Visible && shop.Cards.Length == MetaCatalog.All.Length && shop.BankedGold == 300,
        $"Folca shop did not publish all {MetaCatalog.All.Length} upgrades and bank (cards={shop.Cards.Length}).");

    int firstOfferId = shop.OfferId;
    for (int i = 0; i < 6; i++)
    {
        shop = Step(director, game, new HudCommand(shop.OfferId, HudAction.Select, i));
        Check(shop.Cards[i].Rank == 1, $"Folca upgrade index {i} ({shop.Cards[i].Title}) did not increment rank.");
    }
    Check(shop.BankedGold == 300 - 6 * 30, $"Expected 120 banked gold after 6 rank-1 purchases, got {shop.BankedGold}.");
    var stale = Step(director, game, new HudCommand(firstOfferId, HudAction.Select, 0));
    Check(stale.BankedGold == 120 && stale.Cards[0].Rank == 1, "Stale shop confirmation charged a fresh purchase.");
    game.InTown = false;
    Check(!Step(director, game).Visible, "Shop stayed open after leaving Folca.");
}

static void QuestClockSync()
{
    // Victory: the run feeds the remaining time every frame while staging/fighting, then restores before clearing.
    using var path = new TestDirectory();
    var game = new FakeBridge { HoldBosses = true, CanDamage = false };
    var director = new RunDirector(path.Path, new SurvivorSettings(60, 8, 1, 42), _ => { });
    var first = AdvanceUntil(director, game, hud => hud.ActiveSeconds >= 10, false, 600);
    var synced = game.QuestClockSyncs.Where(v => v is not null).Select(v => v!.Value).ToList();
    Check(synced.Count > 50 && synced[0] == 60 && synced.Zip(synced.Skip(1)).All(p => p.Second <= p.First),
        $"Quest clock was not fed a non-increasing countdown from the full duration (count={synced.Count}, first={synced.FirstOrDefault()}).");
    Check(Math.Abs(synced[^1] - (first.DurationSeconds - first.ActiveSeconds)) < 1e-6,
        $"Quest clock ({synced[^1]}) disagrees with the HUD countdown ({first.DurationSeconds - first.ActiveSeconds}).");
    _ = AdvanceUntil(director, game, _ => game.ClearCalls >= 1, false, 2000);
    Check(game.ClearCalls >= 1 && game.QuestClockAtFirstClear is null,
        $"The authored quest limit was not restored before the first native clear (last sync {game.QuestClockAtFirstClear}).");
    for (int i = 0; i < 20; i++) _ = Step(director, game, showUi: false);
    Check(game.QuestClockSyncs[^1] is null && game.QuestClockSyncs.Min(v => v ?? double.MaxValue) >= 0,
        "The quest clock resumed after victory or went negative.");

    // Defeat and leaving the quest also hand the timer back.
    using var defeatPath = new TestDirectory();
    var lost = new FakeBridge { HoldBosses = true, CanDamage = false };
    var run = new RunDirector(defeatPath.Path, new SurvivorSettings(120, 8, 1, 7), _ => { });
    _ = AdvanceUntil(run, lost, hud => hud.ActiveSeconds >= 5, false, 400);
    lost.PermanentDefeat = true;
    var defeated = Step(run, lost, showUi: false);
    Check(defeated.Status == "Defeated" && lost.QuestClockSyncs[^1] is null, "Defeat did not restore the authored quest limit.");
    lost.PermanentDefeat = false;
    lost.InQuest = false;
    _ = Step(run, lost, showUi: false);
    Check(lost.QuestClockSyncs[^1] is null, "Leaving the quest re-armed the quest clock.");

    // Native countdown math: simulate 120 real minutes paused at 16:02 left (962s) + countdown to 0.1s.
    // Relink decrements [ctx+0x34] by dt every frame and triggers timeout failure when <= 1.192e-7f.
    const float authoredLimit = 3600f;
    const int hudLimit = 3600;
    float ctxRemaining = authoredLimit;
    int qsElapsed = 0;
    for (int f = 0; f < 60 * 60 * 120; f += 60) // 120 minutes paused at 962s left
    {
        ctxRemaining = QuestClockMath.ComputeSyncedNativeRemaining(962.0, authoredLimit);
        qsElapsed = QuestClockMath.ComputeHudElapsedSeconds(962.0, hudLimit);
        // Simulate Relink native tick (0x141fd5208..0x141fd5252):
        ctxRemaining = Math.Max(0f, ctxRemaining - (1f / 60f));
        int nativeElapsed = (int)(authoredLimit - ctxRemaining);
        if (nativeElapsed > qsElapsed) qsElapsed = nativeElapsed;
        Check(ctxRemaining > 1.1920929e-7f, "Native remaining timer [ctx+0x34] dropped to timeout threshold during long pause.");
    }
    Check(hudLimit - qsElapsed == 962,
        $"HUD Time Left after long pause drifted from 962s (got {hudLimit - qsElapsed}s).");
    // Even at 0.05s remaining right before victory, [ctx+0x34] stays >= 1.0f (never triggers timeout failure).
    float lastMoment = QuestClockMath.ComputeSyncedNativeRemaining(0.05, authoredLimit);
    Check(lastMoment >= 1.0f, $"Native remaining timer fell below safe 1.0s floor near victory ({lastMoment}).");
    Check(hudLimit - QuestClockMath.ComputeHudElapsedSeconds(0.05, hudLimit) == 1,
        "HUD Time Left should show 00:01 at 0.05s remaining.");
    // Restored native remaining on 30:00 (1800s) victory gives 1800s headroom and exact 1800s Clear Time.
    float restored = QuestClockMath.ComputeRestoredNativeRemaining(authoredLimit, 1800.0);
    Check(MathF.Abs(restored - 1800f) < 0.01f && MathF.Abs((authoredLimit - restored) - 1800f) < 0.01f,
        $"Restored victory timer unexpected (remaining={restored}, clearElapsed={authoredLimit - restored}).");
}

static void LegacyShopCatalog()
{
    // 1. Catalog integrity: unique stable ids, positive max ranks and quadratic prices.
    var catalog = MetaCatalog.All;
    Check(catalog.Select(d => d.Id).Distinct().Count() == catalog.Length && catalog.All(d => d.MaxRank >= 1 && d.Effects.Length > 0),
        "Legacy Shop catalog has duplicate ids, empty effects or invalid max ranks.");
    foreach (var def in catalog)
        Check(MetaCatalog.IndexOf(def.Id) >= 0 && MetaCatalog.Find(def.Id) == def && def.Price(0) == def.BasePrice && def.Price(2) == def.BasePrice * 9,
            $"Catalog lookup or pricing broke for '{def.Id}'.");
    Check(MetaCatalog.Find("missing-entry") is null && MetaCatalog.IndexOf("missing-entry") == -1, "Unknown ids resolved to an entry.");

    // 2. Catalog totals include the buffed Legacy Might cap for existing ranks.
    var meta = new MetaProfile(0, Might: 3, Haste: 4, Area: 5, Magnetism: 6, Fortune: 7, Vitality: 8);
    var t = MetaCatalog.Totals(meta);
    Check(t[(int)MetaStat.Attack] == 0.035f * 3 && t[(int)MetaStat.DamageCap] == 35f * 3 &&
          t[(int)MetaStat.CooldownReduction] == 0.02f * 4 && t[(int)MetaStat.Area] == 0.06f * 5 &&
          t[(int)MetaStat.PickupRadius] == 0.35f * 6 && t[(int)MetaStat.ExperienceGain] == 3f * 6 + 4f * 7 &&
          t[(int)MetaStat.GoldGain] == 3f * 7 && t[(int)MetaStat.Luck] == 0.04f * 7 && t[(int)MetaStat.StartingRerolls] == 2f &&
          t[(int)MetaStat.MaxHp] == 0.03f * 8 && t[(int)MetaStat.CritRate] == 2f * 8 && t[(int)MetaStat.CritDamage] == 3f * 8 &&
          t[(int)MetaStat.Regeneration] == 0.001f * 8,
        "Catalog stat totals drifted from the original Folca coefficients.");
    var prog = new Progression(new RunRandom(5), meta);
    Check(prog.Rerolls == 3 && MathF.Abs(prog.Might - 1.105f) < 1e-5f && MathF.Abs(prog.Cooldown - 0.92f) < 1e-5f &&
          MathF.Abs(prog.PickupRadius - (3.5f + 2.1f)) < 1e-5f && MathF.Abs(prog.DamageCapScale - 2.55f) < 1e-5f,
        $"Progression did not read catalog totals (rerolls={prog.Rerolls}, might={prog.Might}, cd={prog.Cooldown}).");
    Check(MetaCatalog.Totals(new MetaProfile(0, new Dictionary<string, int> { [MetaIds.Might] = 99 }))[(int)MetaStat.Attack] == 0.035f * 10,
        "Ranks above an entry's max rank were not clamped.");

    // 3. Shop entries mirror the catalog: index, rank, price, affordability and current/next effect previews.
    using var dir = new TestDirectory();
    var store = new MetaProfileStore(dir.Path, _ => { });
    Check(store.TryGrant(Guid.NewGuid(), 100), "Could not seed shop gold.");
    var game = new FakeBridge { InQuest = false, InTown = true };
    var director = new RunDirector(dir.Path, new SurvivorSettings(60, 8, 1, 3), _ => { });
    var shop = Step(director, game, new HudCommand(0, HudAction.OpenMeta, 0));
    var entries = shop.ShopEntries ?? [];
    Check(catalog.Length == 12 && entries.Length == catalog.Length && entries.Select(e => e.Index).SequenceEqual(Enumerable.Range(0, catalog.Length)) &&
          entries.All(e => e.Rank == 0 && e.Price == catalog[e.Index].BasePrice && e.Affordable == (e.Price <= 100) && e.Effects.Length > 0 && e.Effects[0].Current == "None") &&
          entries.Any(e => e.Affordable) && entries.Any(e => !e.Affordable),
        "Shop entries did not mirror the 12-item catalog at rank 0.");
    var might = entries[MetaCatalog.IndexOf(MetaIds.Might)];
    Check(might.Effects[0].Label == "Party ATK" && might.Effects[0].Next == "+3.5%" && might.Effects[1].Next == "+35%",
        $"Might preview lines are wrong: {string.Join(" | ", might.Effects)}.");
    shop = Step(director, game, new HudCommand(shop.OfferId, HudAction.Select, might.Index));
    might = shop.ShopEntries![might.Index];
    Check(might.Rank == 1 && might.Price == 120 && !might.Affordable && shop.ShopMessageKind == 1 &&
          might.Effects[0].Current == "+3.5%" && might.Effects[0].Next == "+7%" && shop.Status.Contains("Rank 1", StringComparison.Ordinal),
        $"Purchase did not update rank/price/affordability/preview (status '{shop.Status}').");
    shop = Step(director, game, new HudCommand(shop.OfferId, HudAction.Select, might.Index));
    Check(shop.ShopMessageKind == 2 && shop.Status.Contains("Not enough", StringComparison.Ordinal) && shop.ShopEntries![might.Index].Rank == 1,
        $"Unaffordable purchase was not refused with a clear message (status '{shop.Status}').");
    Check(Step(director, game, new HudCommand(shop.OfferId, HudAction.Select, catalog.Length)).ShopEntries![might.Index].Rank == 1,
        "An out-of-range shop index changed a rank.");

    // 4. Unknown ids (entries from a newer build) survive purchases; legacy fields stay in sync for older builds.
    using var future = new TestDirectory();
    var runId = Guid.NewGuid();
    File.WriteAllText(System.IO.Path.Combine(future.Path, "survivors.profile.json"), $$"""
    {
      "schemaVersion": 1, "currency": 500, "might": 1, "magnetism": 0, "fortune": 0,
      "ranks": { "might": 1, "future_upgrade": 4 },
      "completedRuns": ["{{runId}}"]
    }
    """);
    var futureStore = new MetaProfileStore(future.Path, _ => { });
    Check(futureStore.Snapshot.Rank("future_upgrade") == 4 && futureStore.Snapshot.Might == 1, "Unknown or ranks-map ids did not load.");
    Check(futureStore.TryPurchase(MetaIds.Might) && futureStore.TryPurchase(MetaIds.Vitality) && !futureStore.TryPurchase("future_upgrade"),
        "Catalog purchases on a ranks-map profile failed, or an unknown id was purchasable.");
    var written = JsonNode.Parse(File.ReadAllText(System.IO.Path.Combine(future.Path, "survivors.profile.json")))!;
    Check((int)written["ranks"]!["future_upgrade"]! == 4 && (int)written["ranks"]!["might"]! == 2 && (int)written["might"]! == 2 &&
          (int)written["vitality"]! == 1 && (int)written["ranks"]!["vitality"]! == 1,
        $"Saved profile lost an unknown id or desynced legacy fields: {written.ToJsonString()}");

    // An older build rewrites the file without the ranks map: legacy fields become authoritative again.
    written.AsObject().Remove("ranks");
    written["might"] = 5;
    File.WriteAllText(System.IO.Path.Combine(future.Path, "survivors.profile.json"), written.ToJsonString());
    var downgraded = new MetaProfileStore(future.Path, _ => { });
    Check(downgraded.Snapshot.Might == 5 && downgraded.Snapshot.Vitality == 1 && downgraded.Snapshot.Rank("future_upgrade") == 0,
        "Legacy fields were not read back after an older build dropped the ranks map.");
}

static void UpgradeCardRevealTimingAndMouseLockout()
{
    float total3 = UpgradeRevealTiming.TotalRevealDuration(3);
    float total1 = UpgradeRevealTiming.TotalRevealDuration(1);
    Check(total3 > 0.65f && total3 < 0.85f, $"Expected ~0.72s total reveal for 3 cards, got {total3:0.000}s.");
    Check(total1 > 0.40f && total1 < total3, $"Expected shorter reveal for 1 card ({total1:0.000}s < {total3:0.000}s).");

    // Mouse input must stay locked throughout the combat reveal and unlock once finished; Folca shop stays immediate.
    Check(!UpgradeRevealTiming.IsMouseReady(town: false, 0f, 3), "Mouse must be locked at t=0 during combat reveal.");
    Check(!UpgradeRevealTiming.IsMouseReady(town: false, total3 - 0.02f, 3), "Mouse unlocked before combat reveal completed.");
    Check(UpgradeRevealTiming.IsMouseReady(town: false, total3, 3), "Mouse did not unlock once combat reveal finished.");
    Check(UpgradeRevealTiming.IsMouseReady(town: true, 0f, 6), "Folca Legacy Shop mouse input should not be locked.");

    // Cards flip left-to-right in stagger order: back before midpoint, face after midpoint, resting cleanly at t=1.
    float p0 = UpgradeRevealTiming.CardProgress(false, 0.30f, 0);
    float p1 = UpgradeRevealTiming.CardProgress(false, 0.30f, 1);
    float p2 = UpgradeRevealTiming.CardProgress(false, 0.30f, 2);
    Check(p0 > p1 && p1 > p2 && p2 == 0f, $"Expected staggered card progress (p0={p0:0.00}, p1={p1:0.00}, p2={p2:0.00}).");

    UpgradeRevealTiming.EvaluateCardFlip(0.20f, out float sxBack, out bool faceBack, out float riseBack, out _);
    Check(!faceBack && sxBack is > 0.01f and < 1f && riseBack > 0f, "First half of flip should show narrowing card back.");

    UpgradeRevealTiming.EvaluateCardFlip(0.70f, out float sxFace, out bool faceOpen, out _, out float shimmerMid);
    Check(faceOpen && sxFace is > 0.5f and <= 1f && shimmerMid > 0.1f, "Second half of flip should show unfolding card face with shimmer.");

    UpgradeRevealTiming.EvaluateCardFlip(1.0f, out float sxDone, out bool faceDone, out float riseDone, out float shimmerDone);
    Check(faceDone && MathF.Abs(sxDone - 1f) < 0.001f && MathF.Abs(riseDone) < 0.001f && MathF.Abs(shimmerDone) < 0.001f,
        $"Completed card flip should rest cleanly (sx={sxDone}, rise={riseDone}, shimmer={shimmerDone}).");

    // Verify uncapped spell target hits (Lapide Lv.1 previously capped at 2 hits) and steeper XP leveling curve.
    var hordeGame = new FakeBridge { NaturalKills = false, Attack = 200 };
    var hordeProg = new Progression(new RunRandom(19), new MetaProfile(0, 0));
    var hordeSched = new SpellScheduler(64);
    var cluster = hordeGame.Frame.PlayerPosition + new System.Numerics.Vector3(2f, 0f, 0f);
    var packed = new LiveEnemy[40];
    for (int i = 0; i < packed.Length; i++)
    {
        hordeGame.Spawn(100 + i, 0x0000, cluster, 240, 100f, out _);
        Check(hordeGame.Spawn(100 + i, 0x0000, cluster, 240, 100f, out var k) == SpawnStatus.Spawned, "Cluster mob failed to spawn.");
        hordeGame.SetActorHitPoints(k, 100_000);
        packed[i] = new LiveEnemy(k, cluster);
    }
    hordeSched.Cast(hordeGame, hordeGame.Frame, hordeProg, packed, tick: 1);
    hordeSched.Cast(hordeGame, hordeGame.Frame, hordeProg, packed, tick: 3);
    Check(hordeGame.DamageCalls == 40, $"Expected uncapped Lapide Phase 1 to hit all 40 enemies in radius, got {hordeGame.DamageCalls}.");
    hordeSched.Cast(hordeGame, hordeGame.Frame, hordeProg, packed, tick: 14);
    Check(hordeGame.DamageCalls == 80, $"Expected uncapped Lapide Phase 2 to hit all 40 enemies in radius, got {hordeGame.DamageCalls}.");

    var xpProg = new Progression(new RunRandom(23), new MetaProfile(0, 0));
    xpProg.AddExperience(14_500);
    Check(xpProg.Level is >= 20 and <= 28, $"Expected 14,500 XP to land around Lv.20-28 (down from Lv.42), got Lv.{xpProg.Level}.");
}

static void BatchElevenHealthBarChestCeremonyAndCooldowns()
{
    // 1. HealthBarRatio always tracks amplified live ExHp+0x18 (even above 999,999) instead of stale base formula.
    Check(HealthBarRatio.ResolveMaxHp(45_000, 128_000UL) == 128_000, "Amplified ExHp+0x18 must override base formula max HP.");
    Check(HealthBarRatio.ResolveMaxHp(88_200, 63_000UL) == 63_000, "Double-buffed formula must not desync green bar from live ExHp+0x18.");
    Check(HealthBarRatio.ResolveMaxHp(50_000, 2_500_000UL) == 2_500_000, "High amplified HP above 999,999 must preserve exact ratio.");
    Check(HealthBarRatio.ResolveMaxHp(50_000, ulong.MaxValue) == int.MaxValue, "Overflowing ulong max HP must clamp cleanly to int.MaxValue.");
    Check(HealthBarRatio.ResolveMaxHp(42_000, 0UL) == 42_000, "Zero live ExHp must fall back to original formula.");
    Check(HealthBarRatio.ResolveMaxHp(45_000, 1UL) == 45_000, "Uninitialized BehaviorPlayerBase ctor ExHp+0x18 == 1 must fall back to original formula instead of locking HP/MaxHP to 1.");
    Check(HealthBarRatio.ResolveMaxHp(1, 1UL) == 1, "Legitimate 1 HP formula with live ExHp == 1 should still return 1.");

    // 1b. Party regen pulses discretely (never 60Hz write spam), honors post-damage grace, and preserves 100% of total HP/s.
    double regenCarry = 0, regenTimer = 0, regenGrace = 0;
    ulong regenLastHp = 100_000;
    ulong simHp = 100_000;
    const ulong simMaxHp = 100_000;
    // Full HP should never bank carry or heal.
    for (int f = 0; f < 120; f++)
    {
        ulong h = HealthBarRatio.StepRegenPulse(simHp, simMaxHp, 0.02f, 1.0 / 60.0, ref regenCarry, ref regenTimer, ref regenGrace, ref regenLastHp);
        Check(h == 0 && regenCarry == 0, "Full HP must not bank or emit regen.");
    }
    // Player takes a 50% hit -> grace window prevents regen for 0.55s so damage drop + trail complete cleanly.
    simHp = 50_000;
    int pulses = 0;
    ulong totalHealed = 0;
    for (int f = 0; f < 30; f++) // 0.50s after hit
    {
        ulong h = HealthBarRatio.StepRegenPulse(simHp, simMaxHp, 0.02f, 1.0 / 60.0, ref regenCarry, ref regenTimer, ref regenGrace, ref regenLastHp);
        Check(h == 0, $"Regen must not interrupt the post-damage HUD tween during grace (frame {f}).");
    }
    for (int f = 0; f < 300; f++) // next 5.0s -> total 5.5s at 2%/s = ~11,000 HP in ~6 discrete pulses
    {
        ulong h = HealthBarRatio.StepRegenPulse(simHp, simMaxHp, 0.02f, 1.0 / 60.0, ref regenCarry, ref regenTimer, ref regenGrace, ref regenLastHp);
        if (h > 0) { pulses++; totalHealed += h; simHp += h; }
    }
    Check(pulses is >= 5 and <= 8, $"Expected discrete regen pulses (~6 over 5s), got {pulses}.");
    Check(totalHealed >= 9_500 && totalHealed <= 11_500, $"Expected preserved HP/s total (~10-11k), got {totalHealed}.");

    // 1c. Simulate Relink's Tween::Update (0x140787750): evaluating t = (elapsed - delay) / duration BEFORE elapsed += dt.
    // Prove continuous 60Hz healing (e.g. Drain sigil) freezes at start=1.0 without preservation, and converges smoothly WITH preservation.
    float curUnfixed = 1.0f, startUnfixed = 1.0f, targetUnfixed = 0.40f, elapsedUnfixed = 0f, delayUnfixed = 0f;
    byte activeUnfixed = 1;
    float curFixed = 1.0f, startFixed = 1.0f, targetFixed = 0.40f, elapsedFixed = 0f, delayFixed = 0f;
    byte activeFixed = 1;
    for (int f = 0; f < 30; f++)
    {
        float liveRatio = 0.40f + f * 0.005f;
        // Vanilla UpdateHpBarHeal restarts tween every frame (elapsed = 0, start = curVisual).
        startUnfixed = curUnfixed; targetUnfixed = liveRatio; elapsedUnfixed = 0f; delayUnfixed = 0f; activeUnfixed = 1;
        // Preserved UpdateHpBarHeal keeps in-flight start/elapsed/duration and merges delay while updating target.
        if (HealthBarRatio.CanPreserveActiveTween(activeFixed, elapsedFixed, 0.25f, liveRatio))
        {
            targetFixed = HealthBarRatio.ClampRatio(liveRatio);
            delayFixed = HealthBarRatio.MergeTweenDelay(delayFixed, 0.25f);
        }
        else
        {
            startFixed = curFixed; targetFixed = liveRatio; elapsedFixed = 0f; delayFixed = 0f; activeFixed = 1;
        }
        // Step Tween::Update (0x140787750): compute t BEFORE elapsed += dt.
        const float dt = 1f / 60f;
        if (activeUnfixed != 0)
        {
            float t = Math.Clamp((elapsedUnfixed - delayUnfixed) / 0.25f, 0f, 1f);
            if (t >= 1f) { curUnfixed = targetUnfixed; activeUnfixed = 0; }
            else { curUnfixed = startUnfixed + (targetUnfixed - startUnfixed) * t; elapsedUnfixed += dt; }
        }
        if (activeFixed != 0)
        {
            float t = Math.Clamp((elapsedFixed - delayFixed) / 0.25f, 0f, 1f);
            if (t >= 1f) { curFixed = targetFixed; activeFixed = 0; }
            else { curFixed = startFixed + (targetFixed - startFixed) * t; elapsedFixed += dt; }
        }
    }
    Check(MathF.Abs(curUnfixed - 1.0f) < 1e-5f, $"Vanilla unpreserved 60Hz heal should freeze at 1.0, got {curUnfixed}.");
    Check(curFixed < 0.60f && curFixed > 0.45f, $"Preserved tween must converge smoothly to live ratio (~0.545), got {curFixed}.");
    Check(HealthBarRatio.MergeTweenDelay(0.25f, 0.0f) == 0.0f && HealthBarRatio.MergeTweenDelay(0.0f, 0.25f) == 0.0f,
        "MergeTweenDelay must never inject a 0.25s heal delay into an active zero-delay damage drop.");

    // 2. TreasureRevealTiming phases for 1x, 3x, and 5x Vampire Survivors chest ceremonies.
    float burst1 = TreasureRevealTiming.BurstStart(1);
    float burst3 = TreasureRevealTiming.BurstStart(3);
    float burst5 = TreasureRevealTiming.BurstStart(5);
    Check(burst1 < burst3 && burst3 < burst5, "Higher jackpot tiers should build longer anticipation tension.");
    Check(TreasureRevealTiming.ShakeIntensity(0.10f, 3) == 0f && TreasureRevealTiming.ShakeIntensity(0.60f, 3) > 0f &&
          TreasureRevealTiming.ShakeIntensity(burst3 + 0.05f, 3) == 0f, "Chest shake should occur only between drop and lid burst.");
    Check(TreasureRevealTiming.LidOpenFraction(burst3 - 0.05f, 3) == 0f && TreasureRevealTiming.LidOpenFraction(burst3 + 0.50f, 3) == 1f,
        "Lid should stay closed before burst and fully open shortly after.");

    float full5 = TreasureRevealTiming.FullRevealSeconds(5, 5);
    Check(TreasureRevealTiming.RevealedItemCount(TreasureRevealTiming.ItemsStart(5) + 0.01f, 5, 5) == 1 &&
          TreasureRevealTiming.RevealedItemCount(full5, 5, 5) == 5,
        "5x jackpot should reveal items sequentially from 1 to 5.");
    Check(!TreasureRevealTiming.CanSkip(0.10f, 5, 5) && TreasureRevealTiming.CanSkip(0.60f, 5, 5) &&
          !TreasureRevealTiming.CanSkip(full5 + 0.01f, 5, 5), "Skip window must be guarded at start and end at full reveal.");
    Check(!TreasureRevealTiming.IsClaimReady(full5, 5, 5) &&
          TreasureRevealTiming.IsClaimReady(full5 + TreasureRevealTiming.ClaimGuardSeconds + 0.01f, 5, 5),
        "Claim button must enforce post-reveal click guard.");
    Check(TreasureRevealTiming.DisplayedGold(0f, 5, 5, 250) == 0 &&
          TreasureRevealTiming.DisplayedGold(full5 + 0.1f, 5, 5, 250) == 250,
        "Animated gold rollup must ramp from 0 to full awarded gold.");

    // 3. RunDirector opens ActiveTreasure modal on chest pickup when overlay is available, pauses combat, rejects stale IDs, and dismisses cleanly.
    using var dirPath = new TestDirectory();
    var game = new FakeBridge { NaturalKills = false, CanDamage = false };
    var director = new RunDirector(dirPath.Path, new SurvivorSettings(300, 10, 1, 77, UseNativeConfluxUi: false), _ => { });
    HudState hud = AdvanceUntil(director, game, h => h.ActiveSeconds >= 90.0 && h.Markers.Any(m => m.Kind == MarkerKind.Treasure), showUi: true, maxSteps: 1200);
    // Walk to the timed treasure by stepping through pickup radius (FakeBridge uses PlayerPosition; trigger via pickup test).
    var testProg = new Progression(new RunRandom(77), default);
    var testPickups = new PickupField();
    testPickups.DropTreasure(game.Frame.PlayerPosition, 50);
    var outcome = testPickups.Collect(game.Frame.PlayerPosition, testProg, 900, _ => { });
    Check(outcome.CollectedTreasure && outcome.Treasure is { }, "PickupField did not collect treasure at player position.");

    // Verify full RunDirector ceremony pause + dismiss flow by walking onto the spawned timed treasure marker.
    bool sawCeremony = false;
    var walkGame = new FakeBridge { NaturalKills = true, CanDamage = true };
    var walkDir = new RunDirector(dirPath.Path, new SurvivorSettings(300, 10, 1, 88, UseNativeConfluxUi: false), _ => { });
    for (int step = 0; step < 2600; step++)
    {
        var cur = Step(walkDir, walkGame, showUi: true);
        if (cur.ActiveTreasure is { } cer)
        {
            sawCeremony = true;
            Check(walkGame.Paused, "Active treasure ceremony did not pause combat.");
            Check(cer.Items.Length >= 1 && cer.GoldAwarded > 0, $"Invalid treasure ceremony payload (items={cer.Items.Length}, gold={cer.GoldAwarded}).");
            // Stale ceremony ID must NOT dismiss it.
            var stillOpen = Step(walkDir, walkGame, new HudCommand(cer.CeremonyId + 99, HudAction.DismissTreasure, 0), showUi: true);
            Check(stillOpen.ActiveTreasure is not null, "Stale DismissTreasure command closed active chest ceremony.");
            // Valid dismiss closes the ceremony.
            var closed = Step(walkDir, walkGame, new HudCommand(cer.CeremonyId, HudAction.DismissTreasure, 0), showUi: true);
            Check(closed.ActiveTreasure is null, "Valid DismissTreasure did not close chest ceremony.");
            break;
        }
        if (cur.Cards.Length > 0)
            Step(walkDir, walkGame, new HudCommand(cur.OfferId, HudAction.Select, 0), showUi: true);
    }
    Check(sawCeremony, "Never triggered ActiveTreasure chest ceremony during combat run.");
}

static void PassiveSummonGaugeAndConfluxRefresh()
{
    // 1. Summon active state range matches CheckSummonEnd (2..6 active, 0/1/7 idle).
    Check(!SummonRefreshLogic.IsSummonActive(0) && !SummonRefreshLogic.IsSummonActive(1) && !SummonRefreshLogic.IsSummonActive(7),
        "Idle summon states falsely reported active.");
    for (int s = 2; s <= 6; s++)
        Check(SummonRefreshLogic.IsSummonActive(s), $"Active summon state {s} not detected.");

    // 2. Passive summon gauge fills at 1 stock per 60s (25 pts/s for 1500 threshold, 50% pace), clamps dt spikes,
    //    pauses when full or while a summon is active, and native combat charge deltas scale to 50% (leaving spend untouched).
    float delta100ms = SummonRefreshLogic.ComputePassiveGaugeDelta(0.1, 1500f, currentStock: 0, maxStock: 3, summonActive: false);
    Check(MathF.Abs(delta100ms - 2.5f) < 0.001f, $"Expected 2.5 pts per 0.1s at 1500 threshold (60s/stock), got {delta100ms}.");
    float clampedSpike = SummonRefreshLogic.ComputePassiveGaugeDelta(5.0, 1500f, currentStock: 1, maxStock: 3, summonActive: false);
    Check(MathF.Abs(clampedSpike - 2.5f) < 0.001f, $"Large dt spike was not clamped to 0.1s (got {clampedSpike}).");
    Check(SummonRefreshLogic.ComputePassiveGaugeDelta(0.1, 1500f, currentStock: 3, maxStock: 3, summonActive: false) == 0f,
        "Passive summon gauge added points when already at max stock.");
    Check(SummonRefreshLogic.ComputePassiveGaugeDelta(0.1, 1500f, currentStock: 1, maxStock: 3, summonActive: true) == 0f,
        "Passive summon gauge added points while a summon was active.");
    Check(MathF.Abs(SummonRefreshLogic.ScaleNativeChargeDelta(100f) - 50f) < 0.001f,
        "Native summon gauge positive charge delta was not scaled to 50%.");
    Check(SummonRefreshLogic.ScaleNativeChargeDelta(-1500f) == -1500f && SummonRefreshLogic.ScaleNativeChargeDelta(0f) == 0f,
        "Non-positive summon gauge deltas must pass through untouched.");

    // 3. Conflux-style refresh triggers ONLY when >=1 summon is equipped, ALL equipped slots are used,
    //    and no summon is currently active on the field.
    Check(!SummonRefreshLogic.ShouldRefreshAllSummons(equippedMask: 0b0000, usedMask: 0b1111, summonActive: false),
        "Refreshed when zero summons were equipped.");
    Check(!SummonRefreshLogic.ShouldRefreshAllSummons(equippedMask: 0b1111, usedMask: 0b0111, summonActive: false),
        "Refreshed while 1 of 4 equipped summons was still unused.");
    Check(!SummonRefreshLogic.ShouldRefreshAllSummons(equippedMask: 0b1111, usedMask: 0b1111, summonActive: true),
        "Refreshed mid-summon before the last summon finished.");
    Check(SummonRefreshLogic.ShouldRefreshAllSummons(equippedMask: 0b1111, usedMask: 0b1111, summonActive: false),
        "Did not refresh when all 4 equipped summons were used and idle.");
    Check(SummonRefreshLogic.ShouldRefreshAllSummons(equippedMask: 0b0011, usedMask: 0b0011, summonActive: false),
        "Did not refresh when a partial 2-summon loadout was fully used.");
    Check(!SummonRefreshLogic.ShouldRefreshAllSummons(equippedMask: 0b0011, usedMask: 0b0001, summonActive: false),
        "Refreshed a 2-summon loadout when slot 1 was still unused.");

    // 4. RunDirector surfaces golden banner when GameFrame.SummonsRefreshed fires during combat.
    using var dirPath = new TestDirectory();
    var game = new FakeBridge { CanDamage = false, NaturalKills = false };
    var director = new RunDirector(dirPath.Path, new SurvivorSettings(120, 8, 1, 99, UseNativeConfluxUi: false), _ => { });
    AdvanceUntil(director, game, h => h.ActiveSeconds >= 1.0, showUi: true, maxSteps: 100);
    game.SummonsRefreshed = true;
    var hud = director.Tick(game, 0.1, null, upgradeUiAvailable: true);
    game.SummonsRefreshed = false;
    Check(hud.Banner.Contains("SUMMONS REFRESHED", StringComparison.Ordinal) && hud.BannerKind == 2,
        $"Expected golden SUMMONS REFRESHED banner, got '{hud.Banner}' (kind={hud.BannerKind}).");
}

static void PhysicalTreasureChestFlow()
{
    // 1. Physical chest suppresses 2D treasure diamond, requires physical proximity (3.6m, ignoring far Magnetism),
    //    plays 1.0s (10-tick) opening animation ONCE without prematurely opening rewards, then yields reward & retires.
    var game = new FakeBridge { HasPhysicalTreasureChests = true };
    var prog = new Progression(new RunRandom(42), new MetaProfile(0, Magnetism: 5));
    var field = new PickupField();
    var chestPos = game.PlayerPosition + new System.Numerics.Vector3(6.0f, 0f, 0f); // inside Magnetism pickup radius, outside 3.6m physical trigger
    field.DropTreasure(chestPos, 50, game, tick: 10);
    Check(game.PhysicalChestsSpawned == 1, "Dropping treasure in physical mode must spawn a 3D chest.");

    var markers = new List<HudMarker>();
    field.AppendMarkers(game, markers, tick: 10);
    Check(!markers.Any(m => m.Kind == MarkerKind.Treasure), "Ready physical 3D chest must not be covered by a 2D diamond marker.");

    // At 6.0m away (even after appear grace), proximity must NOT trigger opening.
    var farOutcome = field.Collect(game.PlayerPosition, prog, tick: 20, _ => { }, game);
    Check(!farOutcome.StartedOpeningTreasure && !farOutcome.CollectedTreasure && game.PhysicalChestsOpened == 0,
        "Physical chest must not open from 6.0m Magnetism range before player walks near it.");

    // Move within 2.5m (<= 3.6m) during appear grace (tick 12 < 10 + 5): still waits for drop-in settle.
    var nearPos = chestPos - new System.Numerics.Vector3(2.0f, 0f, 0f);
    var earlyOutcome = field.Collect(nearPos, prog, tick: 12, _ => { }, game);
    Check(!earlyOutcome.StartedOpeningTreasure && game.PhysicalChestsOpened == 0,
        "Physical chest must wait out its brief 0.5s drop-in appear grace before opening.");

    // At tick 20 near the chest: starts opening animation ONCE, does NOT collect treasure yet.
    var openStart = field.Collect(nearPos, prog, tick: 20, _ => { }, game);
    Check(openStart.StartedOpeningTreasure && !openStart.CollectedTreasure && game.PhysicalChestsOpened == 1,
        "Walking near a ready physical chest must start its opening animation once without opening the UI early.");

    // During ticks 21..29 (opening animation in progress): no duplicate opens, no early reward.
    for (int t = 21; t < 30; t++)
    {
        var mid = field.Collect(nearPos, prog, tick: t, _ => { }, game);
        Check(!mid.StartedOpeningTreasure && !mid.CollectedTreasure && game.PhysicalChestsOpened == 1 && game.PhysicalChestsRetired == 0,
            $"Physical chest must remain opening through tick {t} before completing at tick 30.");
    }

    // At tick 30 (exact 1.0s / 10 ticks after open): completes treasure collection & retires the 3D chest.
    var finished = field.Collect(nearPos, prog, tick: 30, _ => { }, game);
    Check(finished.CollectedTreasure && finished.Treasure is not null && game.PhysicalChestsRetired == 1,
        "Physical chest must complete reward collection and retire cleanly after its 1.0s opening animation.");

    // 1b. Outer-arena / elevated / rim-clamped physical chest must sync to the live 3D floor position and trigger on XZ distance.
    var rimGame = new FakeBridge { HasPhysicalTreasureChests = true };
    var rimField = new PickupField();
    // Dropped at (68, 5.2, 0) -> 3D chest clamped onto p701 walkable floor at (56.5, 0, 0).
    rimField.DropTreasure(new System.Numerics.Vector3(68f, 5.2f, 0f), 60, rimGame, tick: 10);
    // Standing at the raw unclamped death site (68, 0, 0) is 11.5m from the actual 3D chest -> must NOT open.
    var wrongSpot = rimField.Collect(new System.Numerics.Vector3(68f, 0f, 0f), prog, tick: 20, _ => { }, rimGame);
    Check(!wrongSpot.StartedOpeningTreasure && rimGame.PhysicalChestsOpened == 0,
        "Physical chest must not trigger at the unclamped death site when the 3D chest sits on the walkable floor.");
    // Standing next to the actual 3D chest at (55.0, 4.5, 0) (airborne Y = 4.5m, XZ dist = 1.5m <= 4.0m) -> MUST open immediately!
    var rightSpot = rimField.Collect(new System.Numerics.Vector3(55.0f, 4.5f, 0f), prog, tick: 20, _ => { }, rimGame);
    Check(rightSpot.StartedOpeningTreasure && rimGame.PhysicalChestsOpened == 1,
        "Walking next to a rim-clamped or elevated-drop physical chest must open it using horizontal XZ distance to the live 3D chest.");

    // 2. Fallback safety: if physical chest reports Unavailable, loot still collects cleanly instead of stranding.
    var failGame = new FakeBridge { HasPhysicalTreasureChests = true, FailPhysicalChestSpawn = true };
    var failField = new PickupField();
    failField.DropTreasure(nearPos, 40, failGame, tick: 10);
    markers.Clear();
    failField.AppendMarkers(failGame, markers, tick: 10);
    Check(markers.Any(m => m.Kind == MarkerKind.Treasure), "Unavailable physical chest must fall back to 2D marker visibility.");
    var fallback = failField.Collect(nearPos, prog, tick: 20, _ => { }, failGame);
    Check(fallback.CollectedTreasure && fallback.Treasure is not null,
        "Unavailable physical chest must fall back to immediate reward collection so loot is never stranded.");

    // 3. End-to-end RunDirector flow with physical chests: walking up to timed chest opens physical animation, then Treasure UI!
    using var dirPath = new TestDirectory();
    var runGame = new FakeBridge { HasPhysicalTreasureChests = true, NaturalKills = false, CanDamage = false };
    var runDir = new RunDirector(dirPath.Path, new SurvivorSettings(300, 10, 1, 101, UseNativeConfluxUi: false), _ => { });
    AdvanceUntil(runDir, runGame, h => runGame.PhysicalChestsSpawned > 0, showUi: true, maxSteps: 1200);
    Check(runGame.PhysicalChestsOpened == 0, "Timed physical chest should sit closed until the player approaches.");
    // Walk player onto the spawned timed chest position (chest spawns at 9..18m from player; find it by stepping onto spawned chest).
    // Verify via direct boss drop right beside player:
    runGame.NaturalKills = true;
    runGame.CanDamage = true;
    bool openedAnimThenUi = false;
    bool sawOpeningBeforeUi = false;
    for (int step = 0; step < 2600; step++)
    {
        var cur = Step(runDir, runGame, showUi: true);
        if (runGame.PhysicalChestsOpened > 0 && cur.ActiveTreasure is null)
            sawOpeningBeforeUi = true;
        if (cur.ActiveTreasure is { } cer)
        {
            Check(sawOpeningBeforeUi, "Treasure UI opened without waiting for the physical chest opening animation.");
            Check(runGame.PhysicalChestsOpened >= 1 && runGame.PhysicalChestsRetired >= 1,
                "Expected physical chest open + retirement before Treasure UI.");
            openedAnimThenUi = true;
            Step(runDir, runGame, new HudCommand(cer.CeremonyId, HudAction.DismissTreasure, 0), showUi: true);
            break;
        }
        if (cur.Cards.Length > 0)
            Step(runDir, runGame, new HudCommand(cur.OfferId, HudAction.Select, 0), showUi: true);
    }
    Check(openedAnimThenUi, "RunDirector never completed physical chest opening animation -> Treasure UI transition.");
}

static void DetailedUpgradeCardsAndShopAudio()
{
    // 1. Every level-up card (New Attack, Attack Rank Up, Passive, Evolution, Gold Bounty) must carry exact numeric Stats rows.
    var prog = new Progression(new RunRandom(123), new MetaProfile(0, Might: 1, Haste: 1));
    bool sawNewAttack = false, sawRankUpAttack = false, sawPassive = false, sawEvo = false, sawBounty = false;
    for (int step = 0; step < 90; step++)
    {
        prog.AddExperience(prog.NextLevelExperience);
        if (!prog.Offer()) break;
        foreach (var card in prog.Cards)
        {
            Check(card.Stats is { Length: > 0 }, $"UpgradeCard '{card.Title}' ({card.Category}) missing numeric Stats breakdown.");
            if (card.Category == "New Attack")
            {
                sawNewAttack = true;
                Check(card.Stats!.Any(s => s.Label == "Power" && s.Next.Contains("x ATK")), $"New Attack '{card.Title}' missing Power ATK multiplier.");
                Check(card.Stats!.Any(s => s.Label == "Cooldown" && s.Next.EndsWith('s')), $"New Attack '{card.Title}' missing Cooldown.");
            }
            else if (card.Category == "Attack")
            {
                sawRankUpAttack = true;
                Check(card.Stats!.Any(s => s.Label == "Power" && s.Next.Contains("+") && s.Current != s.Next),
                    $"Attack rank-up '{card.Title}' must show exact Power delta (got {string.Join(", ", card.Stats!.Select(x => $"{x.Label}:{x.Current}->{x.Next}"))}).");
                Check(card.Stats!.Any(s => s.Label == "Damage Cap" && s.Current != s.Next),
                    $"Attack rank-up '{card.Title}' must show exact Damage Cap increase.");
            }
            else if (card.Category is "New Passive" or "Passive")
            {
                sawPassive = true;
                Check(card.Stats!.All(s => s.Current != s.Next),
                    $"Passive '{card.Title}' must show before -> after stat change.");
            }
            else if (card.IsEvolution)
            {
                sawEvo = true;
                var id = Enumerable.Range(0, Progression.SpellCount).Select(i => (UpgradeId)i)
                    .Single(id => Progression.GetEvolutionName(id) == card.Title);
                double before = SpellScheduler.CenterOverflowMultiplier(id, 5, false, prog.BonusAmount);
                double after = SpellScheduler.CenterOverflowMultiplier(id, 5, true, prog.BonusAmount);
                double gain = (1.55 * after / before - 1) * 100;
                Check(card.Stats!.Any(s => s.Label == "Power" && s.Next.Contains($"+{gain:0}%")),
                    $"Evolution '{card.Title}' must show the calculated Power jump.");
                Check(card.Stats!.Any(s => s.Label == "Cooldown" && s.Current != s.Next),
                    $"Evolution '{card.Title}' must show reduced Cooldown.");
            }
            else if (card.Category == "Gold")
            {
                sawBounty = true;
                Check(card.Stats!.Any(s => s.Label == "Gold Reward" && s.Next.StartsWith('+')),
                    "Gold Bounty card must show exact Gold Reward.");
            }
        }
        prog.Select(0);
    }
    Check(sawNewAttack && sawRankUpAttack && sawPassive && sawEvo && sawBounty,
        $"Expected to verify all card categories (newAtk={sawNewAttack}, rankAtk={sawRankUpAttack}, passive={sawPassive}, evo={sawEvo}, bounty={sawBounty}).");

    // 2. Out-of-stage F4 Legacy Shop emits authentic UI sounds for open, purchase, refusal, and close.
    using var dir = new TestDirectory();
    var store = new MetaProfileStore(dir.Path, _ => { });
    store.TryGrant(Guid.NewGuid(), 1000);
    var game = new FakeBridge { InQuest = false, InTown = true };
    var director = new RunDirector(dir.Path, new SurvivorSettings(300, 10, 1, 7), _ => { });

    var openHud = director.Tick(game, 0.1, new HudCommand(0, HudAction.OpenMeta, 0), upgradeUiAvailable: true);
    Check(game.UiSounds.Contains("ui_system_PauseTop_window_open"), "Opening F4 Legacy Shop must play window-open UI sound.");

    int soundsBeforeBuy = game.UiSounds.Count;
    var buyHud = director.Tick(game, 0.1, new HudCommand(openHud.OfferId, HudAction.Select, 0), upgradeUiAvailable: true);
    Check(game.UiSounds.Skip(soundsBeforeBuy).SequenceEqual([UiCue.Purchase]),
        "A Legacy Shop purchase must play the purchase sound once.");

    // Attempt expensive purchases until refused -> must play error UI sound.
    bool sawError = false;
    var curHud = buyHud;
    for (int i = 0; i < 8; i++)
    {
        int before = game.UiSounds.Count;
        curHud = director.Tick(game, 0.1, new HudCommand(curHud.OfferId, HudAction.Select, 0), upgradeUiAvailable: true);
        if (game.UiSounds.Skip(before).Contains("ui_system_cmn_error")) { sawError = true; break; }
    }
    Check(sawError, "Refused Legacy Shop purchase (insufficient gold / maxed) must play ui_system_cmn_error.");

    int beforeClose = game.UiSounds.Count;
    director.Tick(game, 0.1, new HudCommand(curHud.OfferId, HudAction.CloseMeta, 0), upgradeUiAvailable: true);
    Check(game.UiSounds.Skip(beforeClose).Contains("ui_system_PauseTop_window_close"),
        "Closing F4 Legacy Shop must play window-close UI sound.");
}

static void TreasureChestGreenPotionCard()
{
    // 1. Over 400 chests, Green Potion rolls occur with realistic probability (~35% base, higher with Luck).
    var baseProg = new Progression(new RunRandom(77), default);
    int baseHits = 0;
    for (int i = 0; i < 400; i++)
        baseHits += baseProg.CollectTreasureBox(30).GreenPotionsRolled;
    Check(baseHits is >= 95 and <= 190, $"Expected ~35% Green Potion roll rate over 400 chests, got {baseHits}/400.");

    // 2. When player has potion capacity, PickupField grants +1 Green Potion via IGameBridge and banner/ceremony reflect it.
    var game = new FakeBridge { GreenPotionsFull = false };
    var prog = new Progression(new RunRandom(555), default);
    var field = new PickupField();
    CollectOutcome? grantedOutcome = null;
    for (int i = 0; i < 40 && grantedOutcome is null; i++)
    {
        field.DropTreasure(game.PlayerPosition, 30, game, tick: i * 10);
        var o = field.Collect(game.PlayerPosition, prog, tick: i * 10 + 1, _ => { }, game);
        if (o.Treasure is { GreenPotionsAdded: > 0 })
            grantedOutcome = o;
    }
    Check(grantedOutcome is not null && game.GreenPotionsGranted >= 1,
        "Expected treasure chest pickup to grant at least one Green Potion via IGameBridge.");
    var (bannerText, _) = RunDirector.FormatTreasureBanner(grantedOutcome!.Value);
    Check(bannerText.Contains("+1 Green Potion", StringComparison.Ordinal),
        $"Expected Green Potion suffix in treasure banner, got '{bannerText}'.");

    // 3. When Green Potions are already full, chest converts overflow cleanly into +50 bonus gold & records GreenPotionsOverflow.
    var fullGame = new FakeBridge { GreenPotionsFull = true };
    var fullProg = new Progression(new RunRandom(555), default);
    var fullField = new PickupField();
    CollectOutcome? overflowOutcome = null;
    for (int i = 0; i < 40 && overflowOutcome is null; i++)
    {
        fullField.DropTreasure(fullGame.PlayerPosition, 30, fullGame, tick: i * 10);
        var o = fullField.Collect(fullGame.PlayerPosition, fullProg, tick: i * 10 + 1, _ => { }, fullGame);
        if (o.Treasure is { GreenPotionsOverflow: > 0 })
            overflowOutcome = o;
    }
    Check(overflowOutcome is not null && fullGame.GreenPotionsGranted == 0 && overflowOutcome.Value.Treasure!.Value.BonusGold >= 50,
        "Full Green Potion cap must convert chest potion roll into +50 bonus gold without incrementing potion count.");

    // 4. End-to-end RunDirector ceremony builds a Green Potion TreasurePrizeItem (IsHealing = true) when chest rolls one.
    using var dir = new TestDirectory();
    var runGame = new FakeBridge { NaturalKills = true, CanDamage = true, GreenPotionsFull = false };
    var runDir = new RunDirector(dir.Path, new SurvivorSettings(600, 12, 2, 19, UseNativeConfluxUi: false), _ => { });
    bool sawPotionCard = false;
    for (int step = 0; step < 5000 && !sawPotionCard; step++)
    {
        var cur = Step(runDir, runGame, showUi: true);
        if (cur.ActiveTreasure is { } cer)
        {
            if (cer.Items.Any(it => it.Title == "Green Potion" && it.IsHealing && it.Badge.Contains("Potion", StringComparison.Ordinal)))
                sawPotionCard = true;
            Step(runDir, runGame, new HudCommand(cer.CeremonyId, HudAction.DismissTreasure, 0), showUi: true);
        }
        else if (cur.Cards.Length > 0)
        {
            Step(runDir, runGame, new HudCommand(cur.OfferId, HudAction.Select, 0), showUi: true);
        }
    }
    Check(sawPotionCard && runGame.GreenPotionsGranted >= 1,
        "RunDirector never surfaced a Green Potion card in the Treasure Ceremony.");
}

static void UncappedCritDmgCustomHp5xAndSkyfallBalance()
{
    // 1. Native post-cap Crit Damage is uncapped (including >500% crit dmg) and applies only to crits.
    float nativeCrit800 = CritOverflow.ComputeNativePostCapMultiplier(
        1.0f, isCrit: 1, critRateFraction: 1.0f, postCapDamage: 1_000_000, critDamageFraction: 8.0f);
    Check(MathF.Abs(nativeCrit800 - 9.0f) < 0.001f, $"Expected +800% Crit Damage to yield 9.0x post-cap, got {nativeCrit800}.");
    float nativeNonCrit = CritOverflow.ComputeNativePostCapMultiplier(
        1.0f, isCrit: 0, critRateFraction: 1.0f, postCapDamage: 1_000_000, critDamageFraction: 8.0f);
    Check(nativeNonCrit == 1.0f, "Non-crit hit must not receive post-cap Crit Damage multiplier.");
    float stackedCritAndOverflow = CritOverflow.ComputeNativePostCapMultiplier(
        1.0f, isCrit: 1, critRateFraction: 1.5f, postCapDamage: 1_000_000, critDamageFraction: 2.0f);
    Check(MathF.Abs(stackedCritAndOverflow - 4.5f) < 0.001f,
        $"Expected +200% Crit Damage (3.0x) * 150% excess crit (1.5x) = 4.5x, got {stackedCritAndOverflow}.");

    // 2. Custom enemy HP scaling ramps from 1.0x at 0:00 up to exact 11.5x at 1 minute left (29:00 = 17400 ticks) and holds 11.5x through 30:00.
    Check(Encounters.CustomHpPeakTicks == (1800 - 60) * RunDirector.TicksPerSecond,
        $"CustomHpPeakTicks should be 17400 (29:00 elapsed = 1:00 left), got {Encounters.CustomHpPeakTicks}.");
    Check(MathF.Abs(Encounters.CustomHpScaleAt(0) - 1.0f) < 0.001f, "Custom HP scale at 0:00 must start at 1.0x.");
    float midScale = Encounters.CustomHpScaleAt(Encounters.CustomHpPeakTicks / 2);
    Check(midScale is >= 3.80f and <= 4.05f, $"Rebalanced custom HP scale halfway to 1 min left should be ~3.91x, got {midScale}.");
    float oneMinLeft = Encounters.CustomHpScaleAt(Encounters.CustomHpPeakTicks);
    Check(MathF.Abs(oneMinLeft - 11.5f) < 0.001f, $"Custom HP scale at 1 minute left must be exact 11.5x, got {oneMinLeft}.");
    float endScale = Encounters.CustomHpScaleAt(RunDirector.DefaultDurationSeconds * RunDirector.TicksPerSecond);
    Check(MathF.Abs(endScale - 11.5f) < 0.001f, $"Custom HP scale at 0:00 left must hold at 11.5x, got {endScale}.");

    // Verify spawned late-game 4-player enemy receives > 220x total healthScale (not clipped by old 250f cap).
    var hpGame = new FakeBridge { PartyCount = 4, NaturalKills = false, CanDamage = false };
    int reqId = 0;
    var enc = new Encounters(new RunRandom(7), enemyLimit: 250, bossLimit: 12, () => ++reqId, _ => { });
    int tickAt1MinLeft = Encounters.CustomHpPeakTicks;
    enc.Observe(hpGame, hpGame.Frame.PlayerPosition, tickAt1MinLeft);
    enc.Maintain(hpGame, hpGame.Frame.PlayerPosition, tickAt1MinLeft, partyCount: 4);
    enc.Observe(hpGame, hpGame.Frame.PlayerPosition, tickAt1MinLeft + 1);
    enc.Maintain(hpGame, hpGame.Frame.PlayerPosition, tickAt1MinLeft + 1, partyCount: 4);
    Check(hpGame.Spawned.Count > 0 && hpGame.Spawned.Max(s => s.Scale) is > 230f and < 250f,
        $"Expected late-game 4p enemy healthScale between 230x and 250x with the 11.5x custom HP ramp (max got {hpGame.Spawned.Select(s => s.Scale).DefaultIfEmpty(0f).Max():F2}x).");

    // 3. Skyfall / Bahamut's Judgment SBA synergy is rebalanced (+37.5% at Lv.5 Skybound Surge, comparable to Flame Pillar).
    var sbaProg = new Progression(new RunRandom(4), default);
    sbaProg.AddExperience(1_000_000);
    while (sbaProg.Rank(UpgradeId.Skybound) < 5 && sbaProg.Offer())
    {
        int pick = Array.FindIndex(sbaProg.Cards, c => c.Title == "Skybound Surge");
        if (pick < 0) pick = 0;
        sbaProg.Select(pick);
    }
    Check(sbaProg.Rank(UpgradeId.Skybound) == 5, "Failed to reach Lv.5 Skybound Surge for Skyfall balance check.");
    double synergy = SpellScheduler.SkyfallSbaSynergy(UpgradeId.Skyfall, sbaProg);
    Check(Math.Abs(synergy - 1.40) < 0.001, $"Expected Lv.5 Skybound Surge Skyfall synergy = 1.40x (+40%), got {synergy:F4}x.");
    var skyfallEvo = SpellScheduler.PreviewMetrics(UpgradeId.Skyfall, 5, evolved: true, sbaProg);
    var flameEvo = SpellScheduler.PreviewMetrics(UpgradeId.FlamePillar, 5, evolved: true, sbaProg);
    Check(skyfallEvo.DamageCap <= flameEvo.DamageCap * 1.25,
        $"Bahamut's Judgment cap ({skyfallEvo.DamageCap:N0}) should stay close to Flame Pillar's ({flameEvo.DamageCap:N0}).");
}

static void PhysicalXpShardsAndPerLevelCooldowns()
{
    // 1. Physical 3D XP shards spawn on enemy death, merge & update, suppress 2D XP markers when Ready, and retire on collect.
    var game = new FakeBridge { HasPhysicalXpShards = true };
    var prog = new Progression(new RunRandom(42), default);
    var field = new PickupField();
    var p1 = game.PlayerPosition + new System.Numerics.Vector3(8f, 0f, 0f);
    field.DropGem(p1, 10, game, tick: 1);
    Check(game.PhysicalXpShardsSpawned == 1, "Dropping XP in physical mode must spawn a 3D XP shard.");

    var markers = new List<HudMarker>();
    field.AppendMarkers(game, markers, tick: 1);
    Check(!markers.Any(m => m.Kind == MarkerKind.Experience), "Ready physical 3D XP shard must suppress the 2D XP diamond marker.");

    // Merging a nearby drop updates the existing physical shard instead of spawning clutter.
    field.DropGem(p1 + new System.Numerics.Vector3(1f, 0f, 0f), 15, game, tick: 2);
    Check(game.PhysicalXpShardsSpawned == 1 && game.PhysicalXpShardsUpdated == 1,
        "Nearby XP drop should merge into the existing 3D shard and update it.");

    // Collecting retires the 3D shard and awards the combined XP.
    var col = field.Collect(p1, prog, tick: 5, _ => { }, game);
    Check(col.PickedUpXp && game.PhysicalXpShardsRetired == 1, "Collecting physical XP shard must retire it cleanly.");

    // Fallback: if physical shard fails to become ready, 2D XP marker stays visible so XP is never invisible.
    var failGame = new FakeBridge { HasPhysicalXpShards = true, FailPhysicalXpShard = true };
    var failField = new PickupField();
    failField.DropGem(p1, 10, failGame, tick: 1);
    markers.Clear();
    failField.AppendMarkers(failGame, markers, tick: 1);
    Check(markers.Any(m => m.Kind == MarkerKind.Experience), "Unavailable physical XP shard must fall back to 2D marker.");

    // 2. Per-level spell cooldown scaling before evolution: Lv.1 moderate (+18%), strictly decreasing Lv.1->Lv.5,
    //    exact current Lv.5 CD, and modest ~12% CD reduction on evolution (down from 27-30%).
    var cdProg = new Progression(new RunRandom(9), default);
    float cd1 = SpellScheduler.BaseCooldownForRank(UpgradeId.Lapide, 1, evolved: false);
    float cd2 = SpellScheduler.BaseCooldownForRank(UpgradeId.Lapide, 2, evolved: false);
    float cd3 = SpellScheduler.BaseCooldownForRank(UpgradeId.Lapide, 3, evolved: false);
    float cd4 = SpellScheduler.BaseCooldownForRank(UpgradeId.Lapide, 4, evolved: false);
    float cd5 = SpellScheduler.BaseCooldownForRank(UpgradeId.Lapide, 5, evolved: false);
    float cdEvo = SpellScheduler.BaseCooldownForRank(UpgradeId.Lapide, 5, evolved: true);
    Check(cd1 > cd2 && cd2 > cd3 && cd3 > cd4 && cd4 > cd5 && cd5 > cdEvo,
        $"Spell CD must decrease each level and on evolution (got {cd1:F2}->{cd2:F2}->{cd3:F2}->{cd4:F2}->{cd5:F2}->{cdEvo:F2}).");
    Check(MathF.Abs(cd5 - 64.125f) < 0.001f, $"Lapide Lv.5 CD must match exact current 64.125s (got {cd5:F2}s).");
    Check(cd1 / cd5 is >= 1.15f and <= 1.22f, $"Lv.1 CD multiplier should be moderate ~1.18x (got {cd1 / cd5:F3}x).");
    float evoCut = 1f - cdEvo / cd5;
    Check(evoCut is >= 0.10f and <= 0.15f, $"Evolution CD cut should be reduced to ~12% (got {evoCut * 100f:F1}%).");
    var prev2 = SpellScheduler.PreviewMetrics(UpgradeId.Lapide, 2, false, cdProg);
    var prev5 = SpellScheduler.PreviewMetrics(UpgradeId.Lapide, 5, false, cdProg);
    Check(prev2.CooldownSeconds > prev5.CooldownSeconds, "PreviewMetrics did not expose per-level cooldown scaling.");
}

static void SkillAndSummonMetaPassivesAndSpells()
{
    // Martial Force is a run passive. The permanent catalog still has 12 entries.
    Check(MetaCatalog.All.Length == 12 && CodexCatalog.Passives.Any(p => p.Id == UpgradeId.MartialForce),
        "Expected the 12 permanent upgrades and a separate Martial Force run passive.");
    Check(MetaCatalog.Find(MetaIds.SkillPower) is { Title: "Arts Mastery" } &&
          MetaCatalog.Find(MetaIds.SummonPower) is { Title: "Primal Pact" } &&
          MetaCatalog.Find(MetaIds.Duplicator) is { Title: "Duplication" } &&
          MetaCatalog.Find(MetaIds.Armor) is { Title: "Aegis" } &&
          MetaCatalog.Find(MetaIds.Skybound) is { Title: "Skybound" } &&
          MetaCatalog.Find(MetaIds.Multicast) is { Title: "Echo Mastery" },
        "Missing expected Legacy Shop meta catalog entries.");

    var meta = new MetaProfile(0, new Dictionary<string, int>
    {
        [MetaIds.SkillPower] = 5,
        [MetaIds.SummonPower] = 4,
        [MetaIds.Duplicator] = 2,
        [MetaIds.Armor] = 4,
        [MetaIds.Skybound] = 3,
        [MetaIds.Multicast] = 5,
    });
    var prog = new Progression(new RunRandom(31), meta);
    var p0 = prog.ComputePartyStats();
    Check(MathF.Abs(p0.SkillDamageBonus - 30f) < 0.01f && MathF.Abs(p0.SkillCapBonus - 40f) < 0.01f &&
          MathF.Abs(p0.SummonDamageBonus - 520f) < 0.01f &&
          prog.BonusAmount == 2 &&
          MathF.Abs(p0.ArmorBonus - 6f) < 0.01f &&
          MathF.Abs(p0.MaxHpBonus - 0.08f) < 0.001f &&
          MathF.Abs(p0.SbaDamageBonus - 165f) < 0.01f &&
          MathF.Abs(p0.MulticastChanceBonus - 15f) < 0.01f,
        $"Meta bonuses mismatch (Skill={p0.SkillDamageBonus}, Summon={p0.SummonDamageBonus}, Amount={prog.BonusAmount}, DEF={p0.ArmorBonus}, SBA={p0.SbaDamageBonus}, Multicast={p0.MulticastChanceBonus}).");

    // Primal Resonance (+340%/rk -> +1700% at Lv.5) stacks with Primal Pact (+130%/rk -> +1300% at Lv.10); 3000% stays under the 4000% Summon cap.
    var resonance = new Progression(new RunRandom(32), meta);
    resonance.SetPassiveSandbox(UpgradeId.PrimalResonance, Progression.PassiveMaxRank);
    var resonanceParty = resonance.ComputePartyStats();
    float resonanceBonus = resonanceParty.SummonDamageBonus;
    Check(MathF.Abs(resonanceBonus - (Progression.PassiveMaxRank * Progression.SummonDamageBonusPerRank + 520f)) < 0.01f &&
          MathF.Abs(CritOverflow.ComputeSummonPostCapMultiplier(1f, resonanceBonus) - (1f + resonanceBonus / 100f)) < 0.001f &&
          Math.Abs(SpellScheduler.SpellSynergy(UpgradeId.PrimalCall, resonance) - (1.0 + resonanceBonus * SpellScheduler.SummonAttackSynergyRate)) < 0.0001,
        $"Primal Resonance/Primal Pact retune mismatch (Summon={resonanceBonus}, mult={CritOverflow.ComputeSummonPostCapMultiplier(1f, resonanceBonus)}, synergy={SpellScheduler.SpellSynergy(UpgradeId.PrimalCall, resonance)}).");
    var maxedSummon = new Progression(new RunRandom(33), new MetaProfile(0, new Dictionary<string, int> { [MetaIds.SummonPower] = 10 }));
    maxedSummon.SetPassiveSandbox(UpgradeId.PrimalResonance, Progression.PassiveMaxRank);
    Check(MathF.Abs(maxedSummon.SummonDamageBonus - 3000f) < 0.01f && maxedSummon.SummonDamageBonus < CritOverflow.MaxSummonBonusPercent,
        $"Maxed Primal Resonance + Primal Pact must total +3000% under the +4000% cap (got {maxedSummon.SummonDamageBonus}).");

    // 2. Native post-cap Skill DMG (0x10000, non-SBA) and Summon DMG (BehaviorSummonObjectBase ExAttack::vt[21]) math.
    float skillMult = CritOverflow.ComputeNativePostCapMultiplier(
        1.0f, isCrit: 0, critRateFraction: 0.5f, postCapDamage: 500_000,
        attackTypeFlags: CritOverflow.HitSkillAttackFlag, skillDamageBonusPercent: 125f);
    Check(MathF.Abs(skillMult - 2.25f) < 0.001f, $"Expected +125% Skill DMG -> 2.25x post-cap, got {skillMult}.");
    float sbaNotSkill = CritOverflow.ComputeNativePostCapMultiplier(
        1.0f, isCrit: 0, critRateFraction: 0.5f, postCapDamage: 500_000,
        attackTypeFlags: CritOverflow.HitSkillAttackFlag | CritOverflow.HitSbaAttackFlag,
        sbaDamageBonusPercent: 150f, skillDamageBonusPercent: 125f);
    Check(MathF.Abs(sbaNotSkill - 2.50f) < 0.001f, "SBA hit must not double-dip Skill DMG bonus.");
    float summonMult = CritOverflow.ComputeSummonPostCapMultiplier(1.0f, 180f);
    Check(MathF.Abs(summonMult - 2.80f) < 0.001f, $"Expected +180% Summon DMG -> 2.80x post-cap, got {summonMult}.");

    // 3. Both new attack spells & passives can be drafted and evolved into Aetherial Tempest and Astral Sovereign.
    bool sawAetherial = false, sawAstral = false;
    for (int seed = 1; seed <= 40 && (!sawAetherial || !sawAstral); seed++)
    {
        var p = new Progression(new RunRandom(seed), meta);
        p.AddExperience(1_500_000);
        while (p.Offer())
        {
            int pref = Array.FindIndex(p.Cards, c => c.Title is
                "Aetherial Tempest" or "Astral Sovereign" or
                "Phantom Flurry" or "Primal Call" or
                "Arcane Arts" or "Primal Resonance");
            p.Select(pref >= 0 ? pref : 0);
        }
        if (p.Evolved(UpgradeId.PhantomFlurry) && p.Rank(UpgradeId.ArcaneArts) >= 1) sawAetherial = true;
        if (p.Evolved(UpgradeId.PrimalCall) && p.Rank(UpgradeId.PrimalResonance) >= 1) sawAstral = true;
    }
    Check(sawAetherial && sawAstral,
        $"Failed to evolve new Skill/Summon spells (Aetherial={sawAetherial}, Astral={sawAstral}).");

    // 3b. Reworked Phantom Flurry (so4a00 #11->#12, 0.4s DoT over 2.8s) and Evolved Aetherial Tempest (so4a00 #100->#101, 0.4s DoT over 4.0s).
    {
        var flurryBridge = new FakeBridge { Attack = 1, NaturalKills = false, HoldBosses = true };
        var foePos = new System.Numerics.Vector3(5f, 0f, 10f);
        flurryBridge.Spawn(1, 0x1700, foePos, 240, 10f, out _);
        Check(flurryBridge.Spawn(1, 0x1700, foePos, 240, 10f, out var foeKey) == SpawnStatus.Spawned, "Flurry test enemy failed.");
        LiveEnemy[] flurryLive = [new(foeKey, foePos)];

        // Base Phantom Flurry -> 6 DoT ticks every 0.4s (t=5,9,13,17,21,25) + 1.5x #12 gust ending at +2.8s (t=29).
        var baseProg = new Progression(new RunRandom(3), default);
        baseProg.AddExperience(500_000);
        while (baseProg.Rank(UpgradeId.PhantomFlurry) == 0 && baseProg.Offer())
        {
            int idx = Array.FindIndex(baseProg.Cards, c => c.Title == "Phantom Flurry");
            if (idx < 0) idx = Array.FindIndex(baseProg.Cards, c => c.Title is "Astral Might" or "Arcane Haste" or "Tempest Reach" or "Magnetism" or "Fortune" or "Aegis Plate" or "Vitality" or "Arcane Arts" or "Skybound Surge" or "Primal Resonance");
            baseProg.Select(idx >= 0 ? idx : 0);
        }
        Check(baseProg.Rank(UpgradeId.PhantomFlurry) >= 1, "Could not draft base Phantom Flurry.");
        var baseSched = new SpellScheduler(4);
        baseSched.Cast(flurryBridge, flurryBridge.Frame, baseProg, flurryLive, tick: 1);
        int gustIdx = flurryBridge.SpellEffects.FindLastIndex(e => e.Spell == MarkerKind.PhantomFlurry);
        var gustVisual = flurryBridge.SpellEffects[gustIdx];
        var gustTicket = flurryBridge.VisualTickets[gustIdx];
        Check(gustVisual.Level < 3 && !gustTicket.ImpactRequested, "Base Phantom Flurry should start below tier 3 without premature ending.");
        int basePulseHit = 0;
        int baseDotTicks = 0;
        for (int t = 2; t <= 29; t++)
        {
            int before = flurryBridge.DamageAmounts.Count;
            baseSched.Cast(flurryBridge, flurryBridge.Frame, baseProg, flurryLive, tick: t);
            if (t is 5 or 9 or 13 or 17 or 21 or 25)
            {
                Check(flurryBridge.DamageAmounts.Count > before && !gustTicket.ImpactRequested,
                    $"Base Phantom Flurry 0.4s DoT tick did not land at t={t} (count={flurryBridge.DamageAmounts.Count}).");
                basePulseHit = flurryBridge.DamageAmounts[^1];
                baseDotTicks++;
            }
            if (t == 28)
                Check(!gustTicket.ImpactRequested, "Base Phantom Flurry triggered #12 ending prematurely at +2.7s.");
            if (t == 29)
            {
                int tickMax = flurryBridge.DamageAmounts.Skip(before).DefaultIfEmpty(0).Max();
                Check(gustTicket.ImpactRequested && flurryBridge.DamageAmounts.Count > before && tickMax > basePulseHit,
                    $"Base Phantom Flurry #12 collapse burst did not land cleanly at +2.8s (end={gustTicket.ImpactRequested}, tick={basePulseHit}, maxHit={tickMax}).");
            }
        }
        Check(baseDotTicks == 6, $"Expected 6 base Phantom Flurry 0.4s DoT ticks before collapse, got {baseDotTicks}.");

        // Evolved Aetherial Tempest -> 9 DoT ticks every 0.4s (t=5,9,...,37) + 2.0x #101 tornado collapse at +4.0s (t=41).
        var evoProg = new Progression(new RunRandom(1), default);
        for (int seed = 1; seed <= 40 && !evoProg.Evolved(UpgradeId.PhantomFlurry); seed++)
        {
            evoProg = new Progression(new RunRandom(seed), default);
            evoProg.AddExperience(1_000_000);
            while (evoProg.Offer() && !evoProg.Evolved(UpgradeId.PhantomFlurry))
            {
                int idx = Array.FindIndex(evoProg.Cards, c => c.Title is "Aetherial Tempest" or "Phantom Flurry" or "Arcane Arts");
                if (idx < 0) idx = Array.FindIndex(evoProg.Cards, c => c.Title is "Astral Might" or "Arcane Haste" or "Tempest Reach" or "Magnetism" or "Fortune" or "Aegis Plate" or "Vitality" or "Skybound Surge" or "Primal Resonance");
                evoProg.Select(idx >= 0 ? idx : 0);
            }
        }
        Check(evoProg.Evolved(UpgradeId.PhantomFlurry), "Could not evolve Aetherial Tempest for tornado test.");
        var evoBridge = new FakeBridge { Attack = 1, NaturalKills = false, HoldBosses = true };
        evoBridge.Spawn(1, 0x1700, foePos, 240, 10f, out _);
        Check(evoBridge.Spawn(1, 0x1700, foePos, 240, 10f, out var evoFoeKey) == SpawnStatus.Spawned, "Tempest test enemy failed.");
        LiveEnemy[] evoLive = [new(evoFoeKey, foePos)];
        var evoSched = new SpellScheduler(4);
        evoSched.Cast(evoBridge, evoBridge.Frame, evoProg, evoLive, tick: 1);
        int tornadoIdx = evoBridge.SpellEffects.FindLastIndex(e => e.Spell == MarkerKind.PhantomFlurry);
        Check(tornadoIdx >= 0, "Aetherial Tempest did not cast.");
        var tornadoVisual = evoBridge.SpellEffects[tornadoIdx];
        var tornadoTicket = evoBridge.VisualTickets[tornadoIdx];
        Check(tornadoVisual.Level == 3 && !tornadoTicket.ImpactRequested, "Aetherial Tempest must spawn tier 3 (#100 tornado).");
        int vortexPulseHit = 0;
        int evoDotTicks = 0;
        for (int t = 2; t <= 41; t++)
        {
            int before = evoBridge.DamageAmounts.Count;
            evoSched.Cast(evoBridge, evoBridge.Frame, evoProg, evoLive, tick: t);
            if (t is 5 or 9 or 13 or 17 or 21 or 25 or 29 or 33 or 37)
            {
                Check(evoBridge.DamageAmounts.Count > before && !tornadoTicket.ImpactRequested,
                    $"Aetherial Tempest 0.4s DoT tick did not land at t={t}.");
                vortexPulseHit = evoBridge.DamageAmounts[^1];
                evoDotTicks++;
            }
            if (t == 40)
                Check(!tornadoTicket.ImpactRequested, "Aetherial Tempest triggered #101 ending prematurely at +3.9s.");
            if (t == 41)
            {
                int tickMax = evoBridge.DamageAmounts.Skip(before).DefaultIfEmpty(0).Max();
                Check(tornadoTicket.ImpactRequested && evoBridge.DamageAmounts.Count > before && tickMax > vortexPulseHit,
                    $"Aetherial Tempest #101 collapse burst did not land cleanly at +4.0s (end={tornadoTicket.ImpactRequested}, tick={vortexPulseHit}, burst={tickMax}).");
            }
        }
        Check(evoDotTicks == 9, $"Expected 9 Aetherial Tempest 0.4s DoT ticks before collapse, got {evoDotTicks}.");
    }
}

static void SierokarteMerchantAndRunesSystem()
{
    // 1. 13 distinct Runes with verified native sigil sprites and progressive Rupie costs (noticeable on 66M wallet).
    Check(RuneCatalog.All.Length == 13, $"Expected 13 Runes, got {RuneCatalog.All.Length}.");
    Check(RuneCatalog.All.Select(r => r.Name).Distinct().Count() == 13, "Duplicate Rune names found.");
    long totalTo5Star = Enumerable.Range(1, RuneCatalog.MaxStars).Sum(RuneCatalog.PriceForStar);
    Check(totalTo5Star is >= 3_000_000 and <= 8_000_000, $"Expected 1★->5★ Rune cost ~3M-8M Rupies, got {totalTo5Star:N0}.");

    // 2. Per-member installation, 6-slot cap, real Rupie deduction, and multi-visit 1★->5★ star upgrades.
    var walletGame = new FakeBridge { NativeRupies = 66_000_000, HasNativeRupies = true, PartyCount = 4 };
    var loadout = new RuneLoadout();
    var rng = new RunRandom(77);
    int boughtOnSlot0 = 0;
    long startRupies = walletGame.NativeRupies;
    for (int visit = 0; visit < 20 && boughtOnSlot0 < 12; visit++)
    {
        loadout.RollVisitShelf(rng, 4);
        for (int o = 0; o < RuneCatalog.OffersPerVisit; o++)
        {
            if (loadout.TryPurchaseOffer(0, o, walletGame, out _, out _))
                boughtOnSlot0++;
        }
    }
    Check(loadout.EquippedCount(0) == RuneCatalog.MaxSlotsPerMember,
        $"Member 0 should hit exact 6-rune cap (got {loadout.EquippedCount(0)}).");
    Check(walletGame.NativeRupies < startRupies && walletGame.NativeRupies > 40_000_000,
        $"Multiple Sierokarte visits should dent 66M wallet without bankrupting it (remaining={walletGame.NativeRupies:N0}).");
    Check(Enum.GetValues<RuneId>().Any(id => loadout.GetStars(0, id) >= 2),
        "Re-encountering an owned Rune at Sierokarte did not upgrade its star quality.");

    // Member 1 has independent 6 slots even when Member 0 is full!
    loadout.RollVisitShelf(rng, 4);
    Check(loadout.TryPurchaseOffer(1, 0, walletGame, out _, out _) && loadout.EquippedCount(1) == 1,
        "Party member 1 must have independent Rune slots.");

    // Insufficient Rupies refusal.
    walletGame.NativeRupies = 100;
    loadout.RollVisitShelf(rng, 4);
    Check(!loadout.TryPurchaseOffer(2, 0, walletGame, out var brokeMsg, out _) && brokeMsg.Contains("Rupies", StringComparison.Ordinal),
        $"Low-Rupie purchase was not refused cleanly: '{brokeMsg}'.");

    // 3. Live combat Rune triggers (Explosive Counter on Damaged, Aegis Pulse heal + Glaciate, Primal Echo Summon Gauge).
    var combatGame = new FakeBridge
    {
        NaturalKills = false,
        Attack = 10,
        PartyCount = 2,
        NativeRupies = 66_000_000,
        PartyMembers =
        [
            new(0, "Gran", Encounters.ArenaCenter, 10, 50_000, 100_000, true),
            new(1, "Narmaya", Encounters.ArenaCenter + new System.Numerics.Vector3(2f, 0f, 0f), 10, 50_000, 100_000, true),
        ]
    };
    var enemyPos = Encounters.ArenaCenter + new System.Numerics.Vector3(2f, 0f, 0f);
    combatGame.Spawn(1, 0x0500, enemyPos, 250, 1f, out _);
    Check(combatGame.Spawn(1, 0x0500, enemyPos, 250, 1f, out var bossKey) == SpawnStatus.Spawned, "Rune test enemy failed.");
    LiveEnemy[] live = [new(bossKey, enemyPos)];
    var prog = new Progression(new RunRandom(12), default);
    var procLoadout = new RuneLoadout();
    // Install Primal Echo (100% on SBA hit) + Crimson Retribution (on Crit) on slot 1 and Glacial Nova (periodic <=7m) on slot 0.
    for (int attempt = 0; attempt < 80 && (procLoadout.GetStars(0, RuneId.GlacialNova) == 0 || procLoadout.GetStars(1, RuneId.PrimalEcho) == 0 || procLoadout.GetStars(1, RuneId.CrimsonRetribution) == 0); attempt++)
    {
        procLoadout.RollVisitShelf(new RunRandom(attempt + 1), 2);
        var state = procLoadout.BuildShopState(1, combatGame.Frame, 0, "", 0);
        for (int i = 0; i < state.Offers.Length; i++)
        {
            if (state.Offers[i].Id == RuneId.GlacialNova && procLoadout.GetStars(0, RuneId.GlacialNova) == 0)
                procLoadout.TryPurchaseOffer(0, i, combatGame, out _, out _);
            if (state.Offers[i].Id == RuneId.PrimalEcho && procLoadout.GetStars(1, RuneId.PrimalEcho) == 0)
                procLoadout.TryPurchaseOffer(1, i, combatGame, out _, out _);
            if (state.Offers[i].Id == RuneId.CrimsonRetribution && procLoadout.GetStars(1, RuneId.CrimsonRetribution) == 0)
                procLoadout.TryPurchaseOffer(1, i, combatGame, out _, out _);
        }
    }
    Check(procLoadout.GetStars(0, RuneId.GlacialNova) >= 1 && procLoadout.GetStars(1, RuneId.PrimalEcho) >= 1 && procLoadout.GetStars(1, RuneId.CrimsonRetribution) >= 1,
        "Could not install Glacial Nova + Primal Echo + Crimson Retribution for proc test.");
    // Elevated hit point (Y=+3.2m from HitParam+0x90) triggers immediate Primal Echo gauge + queues dedicated skill VFX whose damage lands on detonation!
    var elevatedHitPos = enemyPos + new System.Numerics.Vector3(0f, 3.2f, 0f);
    combatGame.QueueCombatEvent(new CombatEvent(1, CombatEventKind.SbaHit, enemyPos, elevatedHitPos, 100_000, IsCrit: false));
    procLoadout.ProcessCombat(combatGame, combatGame.Frame, prog, live, [], tick: 50, _ => { });
    Check(procLoadout.TotalProcs >= 2 && combatGame.DamageCalls == 0 && combatGame.SummonGaugeBonusAdded >= 0.09f &&
          combatGame.SpellEffects.Any(e => e.Spell == MarkerKind.RuneGlacialNova) &&
          combatGame.SpellEffects.Any(e => e.Spell == MarkerKind.RunePrimalEcho),
        $"Expected immediate Primal Echo gauge + queued RuneGlacialNova & RunePrimalEcho VFX with ZERO early damage (procs={procLoadout.TotalProcs}, dmg={combatGame.DamageCalls}).");
    // Tick 51: both Lancelot Ice Nova (+2t) and Sandalphon Supernova (+2t) still charging -> zero early damage.
    procLoadout.ProcessCombat(combatGame, combatGame.Frame, prog, live, [], tick: 51, _ => { });
    Check(combatGame.DamageCalls == 0, "Glacial Nova / Primal Echo damaged before their +0.2s detonation tick.");
    procLoadout.ProcessCombat(combatGame, combatGame.Frame, prog, live, [], tick: 52, _ => { });
    Check(combatGame.DamageCalls >= 2 && combatGame.StatusCalls.Any(s => s.StatusId == 1004),
        "Glacial Nova (+Glaciate) & Primal Echo supernova damage did not land on exact detonation tick 52.");
    // Verify BuildPartyViews surfaces live HUD cooldown remaining right after proc and clears once ready.
    var liveViews = procLoadout.BuildPartyViews(combatGame.Frame, currentTick: 51);
    Check(liveViews[0].Runes[0].CooldownRemaining > 5f && liveViews[0].Runes[0].CooldownTotal > 5f &&
          liveViews[1].Runes.First(r => r.Id == RuneId.PrimalEcho).CooldownRemaining > 5f,
        "BuildPartyViews did not surface live Rune cooldown remaining for bottom HUD display.");
    var readyViews = procLoadout.BuildPartyViews(combatGame.Frame, currentTick: 400);
    Check(readyViews[0].Runes[0].CooldownRemaining == 0f, "Rune cooldown did not expire to 0 once ready.");
    // Let Glacial Nova's cycle settle cleanly (400->410) before isolating SkillHit+IsCrit Crimson Retribution (no SkillHit shadowing).
    for (int t = 400; t <= 410; t++)
        procLoadout.ProcessCombat(combatGame, combatGame.Frame, prog, live, [], tick: t, _ => { });
    int procsBeforeCritSkill = procLoadout.TotalProcs;
    int crimsonBefore = procLoadout.GetProcCount(1, RuneId.CrimsonRetribution);
    int vfxBeforeCritSkill = combatGame.SpellEffects.Count;
    int critTriggerTick = -1;
    for (int t = 411; t < 460; t++)
    {
        combatGame.QueueCombatEvent(new CombatEvent(1, CombatEventKind.SkillHit, enemyPos, elevatedHitPos, 50_000, IsCrit: true));
        procLoadout.ProcessCombat(combatGame, combatGame.Frame, prog, live, [], tick: t, _ => { });
        if (procLoadout.GetProcCount(1, RuneId.CrimsonRetribution) > crimsonBefore) { critTriggerTick = t; break; }
    }
    Check(procLoadout.TotalProcs > procsBeforeCritSkill && critTriggerTick >= 411 &&
          combatGame.SpellEffects.Skip(vfxBeforeCritSkill).Any(e => e.Spell == MarkerKind.RuneCrimsonRetribution),
        "SkillHit with IsCrit=true failed to trigger Crimson Retribution with Id Counter Burst VFX (MarkerKind.RuneCrimsonRetribution).");
    int dmgAtTrigger = combatGame.DamageCalls;
    procLoadout.ProcessCombat(combatGame, combatGame.Frame, prog, live, [], tick: critTriggerTick + 1, _ => { });
    Check(combatGame.DamageCalls > dmgAtTrigger, "Crimson Retribution did not damage on exact Id Counter Burst detonation tick (+1t).");

    // 4. End-to-end RunDirector Sierokarte 2-minute spawn, 30s timer, proximity shop open, buy with Rupies, and close/retire.
    using var dir = new TestDirectory();
    var runGame = new FakeBridge { HasPhysicalSierokarte = true, CanDamage = false, NaturalKills = false, NativeRupies = 66_000_000 };
    var director = new RunDirector(dir.Path, new SurvivorSettings(600, 8, 1, 5, UseNativeConfluxUi: false), _ => { });
    HudState sieroHud = AdvanceUntil(director, runGame, h =>
    {
        if (h.Cards.Length > 0) Step(director, runGame, new HudCommand(h.OfferId, HudAction.Select, 0), showUi: true);
        return h.SierokartePresent && runGame.SierokarteSpawned >= 1;
    }, showUi: true, maxSteps: 4000);
    Check(sieroHud.SierokarteRemainingSeconds is > 25f and <= 30.1f && runGame.ActiveSierokartePosition is not null,
        $"Sierokarte did not spawn with 30s lifetime (rem={sieroHud.SierokarteRemainingSeconds}).");

    // Walk player right up to Sierokarte -> shop opens & pauses combat!
    runGame.PlayerPosition = runGame.ActiveSierokartePosition!.Value;
    var opened = AdvanceUntil(director, runGame, h => h.ActiveRuneShop is not null, showUi: true, maxSteps: 20);
    Check(runGame.Paused && opened.ActiveRuneShop!.Offers.Length == RuneCatalog.OffersPerVisit && opened.ActiveRuneShop.NativeRupies == 66_000_000,
        "Approaching Sierokarte did not open the paused Rune Shop with 4 offers and real Rupies.");

    long rupiesBeforeBuy = runGame.NativeRupies;
    var afterBuy = Step(director, runGame, new HudCommand(opened.ActiveRuneShop!.ShopId, HudAction.BuyRune, 0), showUi: true);
    Check(runGame.NativeRupies < rupiesBeforeBuy && afterBuy.ActiveRuneShop!.Party[0].EquippedCount == 1,
        "Buying a Rune at Sierokarte did not deduct real Rupies or equip it on slot 0.");

    var closed = Step(director, runGame, new HudCommand(afterBuy.ActiveRuneShop!.ShopId, HudAction.CloseRuneShop, 0), showUi: true);
    Check(closed.ActiveRuneShop is null && !runGame.Paused && runGame.SierokarteRetired >= 1,
        "Closing Sierokarte's shop did not unpause and retire the NPC cleanly.");
    Check(sieroHud.SierokarteCutInId >= 1, "Sierokarte arrival did not increment SierokarteCutInId.");
    director.Release(runGame);
}

static void SierokarteCutInBriefingHoverAndVfxCatalog()
{
    // 1. Sierokarte cut-in animation timeline: active on [0, TotalSeconds), smooth alpha rise/hold/fade, inactive past end.
    Check(SierokarteCutInTiming.IsActive(0f) && SierokarteCutInTiming.IsActive(1.2f) && !SierokarteCutInTiming.IsActive(SierokarteCutInTiming.TotalSeconds + 0.01f),
        "SierokarteCutInTiming active bounds failed.");
    SierokarteCutInTiming.Evaluate(0.05f, out float eStart, out _, out float aStart, out float fStart, out _);
    SierokarteCutInTiming.Evaluate(1.20f, out float eMid, out float xMid, out float aMid, out _, out _);
    SierokarteCutInTiming.Evaluate(3.45f, out _, out float xEnd, out float aEnd, out _, out _);
    Check(eStart > 0f && eStart < 1f && fStart > 0f && eMid == 1f && xMid == 0f && aMid == 1f && xEnd > 0f && aEnd < 1f && aEnd > 0f,
        $"SierokarteCutInTiming curves invalid (aStart={aStart:F2}, aMid={aMid:F2}, aEnd={aEnd:F2}).");

    // 2. F4 Briefing SlotSummary & RuneSlotView populate rich hover info-card metadata (Description, Stats, Footnote, Effects).
    var prog = new Progression(new RunRandom(17), new MetaProfile(0, Might: 2));
    prog.AddExperience(120_000);
    while (prog.Offer()) prog.Select(0);
    var attacks = prog.AttackSlotSummaries();
    var passives = prog.PassiveSlotSummaries();
    Check(attacks.Length > 0 && attacks.All(a => !string.IsNullOrWhiteSpace(a.Description) && a.Stats is { Length: >= 4 } && !string.IsNullOrWhiteSpace(a.Footnote)),
        "Attack SlotSummary missing hover info-card Description/Stats/Footnote.");
    Check(passives.Length > 0 && passives.All(p => !string.IsNullOrWhiteSpace(p.Description) && p.Stats is { Length: >= 1 }),
        "Passive SlotSummary missing hover info-card Description/Stats.");

    var runeGame = new FakeBridge { PartyCount = 2, NativeRupies = 66_000_000 };
    var loadout = new RuneLoadout();
    loadout.RollVisitShelf(new RunRandom(9), 2);
    Check(loadout.TryPurchaseOffer(0, 0, runeGame, out _, out _), "Failed to install Rune for briefing view check.");
    var views = loadout.BuildPartyViews(runeGame.Frame);
    Check(views.Length == 2 && views[0].Runes.Length == 1 &&
          !string.IsNullOrWhiteSpace(views[0].Runes[0].TriggerLabel) &&
          !string.IsNullOrWhiteSpace(views[0].Runes[0].CooldownText) &&
          views[0].Runes[0].Effects is { Length: >= 2 },
        "RuneSlotView missing hover info-card TriggerLabel/CooldownText/Effects.");

    // 3. Embedded VFX Debug Catalog loads all 4 categories with verified Core, Pl, Em, and So banks.
    Check(VfxCatalog.All.Length >= 100, $"Expected 100+ embedded VFX banks, got {VfxCatalog.All.Length}.");
    var core = VfxCatalog.ByCategory("Core");
    var chars = VfxCatalog.ByCategory("Characters");
    var bosses = VfxCatalog.ByCategory("Bosses");
    var summons = VfxCatalog.ByCategory("Summons");
    Check(core.Length == 1 && core[0].ObjectId == 0x7c0000u && core[0].EffectIds.Contains(0x8c),
        "Core VFX bank missing 0x7c0000 or Fire Burst 0x8c.");
    Check(chars.Any(c => c.BankCode == "pl2200" && c.ObjectId == 0x12200u && c.OwnerName == "Seofon"),
        "Characters VFX category missing Seofon (pl2200 / 0x12200).");
    var versa = bosses.FirstOrDefault(b => b.BankCode == "em7600");
    Check(versa is not null && versa.ObjectId == 0x27600u && versa.OwnerName == "Bahamut Versa" && versa.EffectIds.Length >= 50,
        "Bosses VFX category missing Bahamut Versa (em7600 / 0x27600).");
    var lapide = bosses.FirstOrDefault(b => b.BankCode == "em8000");
    Check(lapide is not null && lapide.EffectIds.Contains(5500) && lapide.EffectIds.Contains(5520),
        "Bosses VFX category missing Lapide em8000 EST 5500/5520.");
    Check(summons.Length >= 20 && summons.All(s => (s.ObjectId & 0xFFFF0000u) == 0x010d0000u),
        "Summons VFX category missing 0x10dXXXX object IDs.");
    // Every single bank across Core, Characters, Bosses, and Summons must have a verified human-readable name (zero EM####/SO####/PL#### placeholders).
    foreach (var b in VfxCatalog.All)
    {
        bool placeholder =
            b.OwnerName.StartsWith("EM", StringComparison.OrdinalIgnoreCase) && b.OwnerName.Length == 6 && b.OwnerName[2..].All(Uri.IsHexDigit) ||
            b.OwnerName.StartsWith("SO", StringComparison.OrdinalIgnoreCase) && b.OwnerName.Length == 6 && b.OwnerName[2..].All(Uri.IsHexDigit) ||
            b.OwnerName.StartsWith("PLFF", StringComparison.OrdinalIgnoreCase);
        Check(!string.IsNullOrWhiteSpace(b.OwnerName) && !placeholder,
            $"VFX catalog bank '{b.BankCode}' still has an unnamed placeholder owner: '{b.OwnerName}'.");
    }
    Check(bosses.Any(b => b.BankCode == "em7001" && b.OwnerName == "Proto Bahamut (Raid)"), "em7001 name mismatch.");
    Check(bosses.Any(b => b.BankCode == "em7100" && b.OwnerName == "Vulkan Bolla"), "em7100 name mismatch.");
    Check(bosses.Any(b => b.BankCode == "em7700" && b.OwnerName == "Lucilius"), "em7700 name mismatch.");
    Check(bosses.Any(b => b.BankCode == "em8200" && b.OwnerName == "Beelzebub"), "em8200 name mismatch.");
    Check(bosses.Any(b => b.BankCode == "em8300" && b.OwnerName == "The World"), "em8300 name mismatch.");
    Check(bosses.Any(b => b.BankCode == "em8400" && b.OwnerName == "Omnis Zegalith"), "em8400 name mismatch.");
    Check(summons.Any(s => s.BankCode == "so0000" && s.OwnerName == "Lucilius"), "so0000 summon name mismatch.");
    Check(summons.Any(s => s.BankCode == "so0200" && s.OwnerName == "Rolan"), "so0200 summon name mismatch.");
    Check(summons.Any(s => s.BankCode == "so6400" && s.OwnerName == "Wheel of Fate"), "so6400 summon name mismatch.");
    Check(summons.Any(s => s.BankCode == "so9200" && s.OwnerName == "Beelzebub"), "so9200 summon name mismatch.");
    string pickLine = VfxCatalog.FormatPickLine(lapide!, 5500, 6.5f, 0f);
    Check(pickLine.Contains("[VFX_PICK]", StringComparison.Ordinal) && pickLine.Contains("em8000", StringComparison.Ordinal) &&
          pickLine.Contains("5500", StringComparison.Ordinal) && pickLine.Contains("Lapide Sword Fall", StringComparison.Ordinal),
        $"Unexpected VFX pick log format: {pickLine}");
}

static void TownHubCodexAndExpeditionOverview()
{
    // 1. Every attack and evolution shows rank and Legacy scaling.
    Check(CodexCatalog.Attacks.Length == Progression.SpellCount,
        $"Expected {Progression.SpellCount} attack codex entries, got {CodexCatalog.Attacks.Length}.");
    var emptyMeta = new MetaProfile(0);
    var boostedMeta = new MetaProfile(5_000, new Dictionary<string, int>
    {
        [MetaIds.Might] = 10,
        [MetaIds.Haste] = 10,
        [MetaIds.Area] = 10,
        [MetaIds.SkillPower] = 10,
        [MetaIds.SummonPower] = 10,
    });
    foreach (var atk in CodexCatalog.Attacks)
    {
        Check(!string.IsNullOrWhiteSpace(atk.Name) && !string.IsNullOrWhiteSpace(atk.EvolvedName) &&
              !string.IsNullOrWhiteSpace(atk.CatalystName) && !string.IsNullOrWhiteSpace(atk.BaseDescription) &&
              !string.IsNullOrWhiteSpace(atk.EvolutionDescription),
            $"Attack codex entry '{atk.Id}' has missing text fields.");
        var lv1Base = CodexCatalog.InspectAttack(atk, 1, emptyMeta);
        var lv5Base = CodexCatalog.InspectAttack(atk, 5, emptyMeta);
        var evoBase = CodexCatalog.InspectAttack(atk, CodexCatalog.AttackInspectStageCount, emptyMeta);
        var evoBoosted = CodexCatalog.InspectAttack(atk, CodexCatalog.AttackInspectStageCount, boostedMeta);
        Check(!lv1Base.IsEvolved && !lv5Base.IsEvolved && evoBase.IsEvolved,
            $"Attack stage evolution flags incorrect for {atk.Name}.");
        Check(lv5Base.Live.AttackMultiplier > lv1Base.Live.AttackMultiplier &&
              evoBase.Live.AttackMultiplier > lv5Base.Live.AttackMultiplier,
            $"Attack power did not monotonically scale Lv.1 -> Lv.5 -> Evolved for {atk.Name}.");
        Check(lv5Base.Live.CooldownSeconds < lv1Base.Live.CooldownSeconds &&
              evoBase.Live.CooldownSeconds < lv5Base.Live.CooldownSeconds,
            $"Attack cooldown did not shorten Lv.1 -> Lv.5 -> Evolved for {atk.Name}.");
        Check(evoBoosted.HasMetaBonuses &&
              evoBoosted.Live.AttackMultiplier > evoBase.Live.AttackMultiplier &&
              evoBoosted.Live.CooldownSeconds < evoBase.Live.CooldownSeconds &&
              evoBoosted.Live.RadiusMeters > evoBase.Live.RadiusMeters,
            $"Legacy Meta bonuses were not reflected in Codex inspection for {atk.Name}.");
    }

    // 2. Every passive now acts as a catalyst for at least one spell evolution (all 13/13 linked; Haste & Area shared).
    Check(CodexCatalog.Passives.Length == Progression.PassiveCount, $"Expected {Progression.PassiveCount} passives, got {CodexCatalog.Passives.Length}.");
    var catalystsLinked = CodexCatalog.Passives.Where(p => p.EvolvesSpellId is not null).ToArray();
    Check(catalystsLinked.Length == Progression.PassiveCount,
        $"Expected all {Progression.PassiveCount} passives to evolve at least one spell, got {catalystsLinked.Length}.");
    foreach (var pas in CodexCatalog.Passives)
    {
        var snap = CodexCatalog.InspectPassive(pas, pas.MaxRank, boostedMeta);
        Check(snap.Rank == pas.MaxRank && snap.CurrentRows.Length >= 1,
            $"Passive codex inspection failed for {pas.Name}.");
    }

    // 3. All 13 Runes with 1★..5★ progression, _04_ex01 5★ sigil, and 4.8M total Rupies.
    Check(CodexCatalog.Runes.Length == RuneCatalog.All.Length && CodexCatalog.Runes.Length == 13,
        $"Expected 13 runes, got {CodexCatalog.Runes.Length}.");
    foreach (var rune in CodexCatalog.Runes)
    {
        Check(rune.TotalCostToMax == 4_800_000L, $"Unexpected total Rupie cost for {rune.Def.Name}: {rune.TotalCostToMax}.");
        var s1 = CodexCatalog.InspectRune(rune, 1);
        var s5 = CodexCatalog.InspectRune(rune, 5);
        Check(s1.SigilSprite.EndsWith("_00", StringComparison.Ordinal) &&
              s5.SigilSprite.EndsWith("_04_ex01", StringComparison.Ordinal),
            $"Unexpected sigil sprite progression for {rune.Def.Name}: {s1.SigilSprite} -> {s5.SigilSprite}.");
        Check(s5.CumulativePriceRupies == rune.TotalCostToMax && s5.ScalingRows.Length >= 3,
            $"5-star Rune inspection incomplete for {rune.Def.Name}.");
    }

    // 3b. All 29 Hero Mastery Kits (87 Masteries x 3 progressive Tiers, 18,000 MSP/Mastery, 54,000 MSP/Hero).
    Check(CodexCatalog.HeroMasteries.Length == SkillMasteryCatalog.HeroKitCount && CodexCatalog.HeroMasteries.Length == 29,
        $"Expected 29 Hero Mastery kits, got {CodexCatalog.HeroMasteries.Length}.");
    foreach (var hm in CodexCatalog.HeroMasteries)
    {
        Check(hm.Masteries.Length == 3 && hm.TotalCostPerMasteryMsp == 18_000L && hm.TotalCostPerHeroMsp == 54_000L,
            $"Unexpected Hero Mastery totals for {hm.Hero.Name}: count={hm.Masteries.Length}, perM={hm.TotalCostPerMasteryMsp}, perH={hm.TotalCostPerHeroMsp}.");
        for (int sIdx = 0; sIdx < 3; sIdx++)
        {
            var style = (SkillMasteryStyle)sIdx;
            var r1 = CodexCatalog.InspectHeroMastery(hm.Index, style, 1);
            var r3 = CodexCatalog.InspectHeroMastery(hm.Index, style, 3);
            Check(r1.Rank == 1 && r1.RankPriceMsp == 2_250L && r1.CumulativePriceMsp == 2_250L &&
                  r3.Rank == 3 && r3.RankPriceMsp == 10_500L && r3.CumulativePriceMsp == 18_000L &&
                  r3.Tiers.Length == 3 && r3.ScalingRows.Length == 3,
                $"Hero Mastery inspection incomplete for {hm.Hero.Name} {style}.");
        }
    }

    // 4. Town Hub HudState forwards live Rupies, live MSP, CompletedRuns, and builds Overview accurately.
    using var dir = new TestDirectory();
    var store = new MetaProfileStore(dir.Path, _ => { });
    store.TryGrant(Guid.NewGuid(), 1_500);
    store.TryGrant(Guid.NewGuid(), 2_500);
    var director = new RunDirector(dir.Path, new SurvivorSettings(1800, 300, 12, 1), _ => { });
    var game = new FakeBridge { InQuest = false, InTown = true, NativeRupies = 66_000_000, HasNativeRupies = true, NativeMsp = 240_000, HasNativeMsp = true };
    var hud = Step(director, game, new HudCommand(0, HudAction.OpenMeta, 0));
    Check(hud.Visible && hud.CompletedRuns == 2 && hud.HasNativeRupies && hud.NativeRupies == 66_000_000 &&
          hud.HasNativeMsp && hud.NativeMsp == 240_000 && hud.ShopEntries is { Length: 12 },
        $"Town Hub HudState missing expected profile/wallet fields (runs={hud.CompletedRuns}, rupies={hud.NativeRupies}, msp={hud.NativeMsp}, shop={hud.ShopEntries?.Length}).");
    hud = Step(director, game, new HudCommand(hud.OfferId, HudAction.Select, 0)); // buy Might rank 1
    var ov = CodexCatalog.BuildOverview(hud.ShopEntries, hud.BankedGold, hud.NativeRupies, hud.HasNativeRupies, hud.CompletedRuns, hud.NativeMsp, hud.HasNativeMsp);
    Check(ov.OwnedMetaRanks == 1 && ov.MaxMetaRanks == 112 && ov.CompletedRuns == 2 &&
          ov.NativeRupies == 66_000_000 && ov.HasNativeMsp && ov.NativeMsp == 240_000 &&
          ov.OffenseStats[0].Active && ov.OffenseStats[0].Value == "+3.5%",
        $"Town Hub Overview computed wrong totals (owned={ov.OwnedMetaRanks}, max={ov.MaxMetaRanks}, msp={ov.NativeMsp}, atk={ov.OffenseStats[0].Value}).");
}

static void VfxNotepadAndTierFilters()
{
    // 1. ResolveDefaultPath walks up to the game directory containing data.i / granblue_fantasy_relink.exe.
    using var dir = new TestDirectory();
    string fakeGameDir = Path.Combine(dir.Path, "FakeRelink");
    string fakeModDir = Path.Combine(fakeGameDir, "mods", "Reloaded", "Mods", "gbfr.chaos.survivors");
    Directory.CreateDirectory(fakeModDir);
    File.WriteAllBytes(Path.Combine(fakeGameDir, "data.i"), [0x01]);
    string resolved = VfxScoutingNotepad.ResolveDefaultPath(null, fakeModDir);
    Check(string.Equals(resolved, Path.Combine(fakeGameDir, VfxScoutingNotepad.DefaultFileName), StringComparison.OrdinalIgnoreCase),
        $"Expected notepad save path inside game root, got '{resolved}'.");

    // 2. Editing, cursor movement, word backspace, Spell/Rune stamping, and save/reload round-trip.
    var pad = new VfxScoutingNotepad(resolved);
    pad.EnsureLoaded();
    Check(VfxScoutingNotepad.TargetTags.Length == 1 + Progression.SpellCount + RuneCatalog.All.Length,
        $"Expected {1 + Progression.SpellCount + RuneCatalog.All.Length} target tags, got {VfxScoutingNotepad.TargetTags.Length}.");
    pad.InsertText("Hello world");
    pad.BackspaceWord();
    pad.InsertText("Relink");
    pad.InsertNewLine();
    pad.MoveCaretUp();
    pad.MoveCaretHome();
    pad.InsertText(">> ");
    Check(pad.Text.StartsWith(">> Hello Relink\n", StringComparison.Ordinal) && pad.Dirty,
        $"Unexpected notepad edit buffer: '{pad.Text}'.");

    var versa = VfxCatalog.ByCategory("Bosses").First(b => b.BankCode == "em7600");
    pad.TargetTagIndex = 7; // Spell: Skyfall / Bahamut's Judgment
    pad.StampVfx(versa, 5500, 6.5f, 0f);
    pad.InsertText("Great meteor pillar");
    Check(pad.Text.Contains("[Spell: Skyfall / Bahamut's Judgment] em7600 (Bahamut Versa) #5500 (0x157c) @ 6.5m -> Great meteor pillar", StringComparison.Ordinal),
        $"Stamped line missing expected tag/details: '{pad.Text}'.");
    Check(pad.SaveToDisk() && !pad.Dirty && File.Exists(resolved), "Notepad SaveToDisk failed.");

    var reloaded = new VfxScoutingNotepad(resolved);
    Check(reloaded.LoadFromDisk() && reloaded.Text == pad.Text && !reloaded.Dirty,
        "Notepad LoadFromDisk did not round-trip saved text.");

    // 2b. Full text selection & standard editor shortcuts (Ctrl+A, Ctrl+Shift+Left/Right, Shift+Home/End/Up/Down, Cut, Replace, DeleteWord, Undo/Redo).
    var selPad = new VfxScoutingNotepad(resolved);
    selPad.InsertText("Alpha beta gamma\nDelta epsilon");
    selPad.SelectAll();
    Check(selPad.HasSelection && selPad.SelectedText == "Alpha beta gamma\nDelta epsilon",
        $"Ctrl+A SelectAll failed: '{selPad.SelectedText}'.");
    selPad.MoveCaretRight(); // collapses to end
    Check(!selPad.HasSelection && selPad.Caret == selPad.Length, "Right arrow did not collapse selection to end.");
    selPad.MoveWordLeft(select: true); // Ctrl+Shift+Left -> "epsilon"
    Check(selPad.SelectedText == "epsilon", $"Ctrl+Shift+Left 1st step got '{selPad.SelectedText}'.");
    selPad.MoveWordLeft(select: true); // Ctrl+Shift+Left -> "Delta epsilon"
    Check(selPad.SelectedText == "Delta epsilon", $"Ctrl+Shift+Left 2nd step got '{selPad.SelectedText}'.");
    string cut = selPad.CutSelection();
    Check(cut == "Delta epsilon" && selPad.Text == "Alpha beta gamma\n" && !selPad.HasSelection,
        $"CutSelection failed (cut='{cut}', text='{selPad.Text}').");
    Check(selPad.Undo() && selPad.Text == "Alpha beta gamma\nDelta epsilon", "Undo did not restore cut selection.");
    Check(selPad.Redo() && selPad.Text == "Alpha beta gamma\n", "Redo did not reapply cut selection.");
    selPad.MoveDocHome();
    selPad.MoveWordRight(select: true); // Ctrl+Shift+Right -> "Alpha"
    Check(selPad.SelectedText == "Alpha", $"Ctrl+Shift+Right got '{selPad.SelectedText}'.");
    selPad.InsertText("Omega"); // typing/pasting replaces selection
    Check(selPad.Text == "Omega beta gamma\n", $"Replacing selection failed: '{selPad.Text}'.");
    selPad.MoveCaretHome();
    selPad.MoveCaretRight(); // inside "Omega"
    selPad.SelectWordAtCaret();
    Check(selPad.SelectedText == "Omega", $"SelectWordAtCaret got '{selPad.SelectedText}'.");
    selPad.Delete(); // deletes active selection
    Check(selPad.Text == " beta gamma\n", $"Delete on selection failed: '{selPad.Text}'.");
    selPad.DeleteWord(); // Ctrl+Delete skips leading space + "beta"
    Check(selPad.Text == " gamma\n", $"DeleteWord failed: '{selPad.Text}'.");

    // 3. VFX Tier Filters narrow large boss/character banks cleanly without breaking Core.
    int[] allIds = VfxCatalog.FilterEffectIds(versa, 0);
    int[] bigIds = VfxCatalog.FilterEffectIds(versa, 1);
    int[] atkIds = VfxCatalog.FilterEffectIds(versa, 2);
    int[] skillIds = VfxCatalog.FilterEffectIds(versa, 3);
    int[] sbaIds = VfxCatalog.FilterEffectIds(versa, 4);
    Check(allIds.Length == versa.EffectIds.Length && bigIds.Length > 0 && bigIds.Length <= allIds.Length &&
          bigIds.All(id => id is >= 5000 and < 9000) &&
          atkIds.All(id => id is >= 2000 and < 3000) &&
          skillIds.All(id => id is >= 5000 and < 6000) &&
          sbaIds.All(id => id is >= 7000 and < 9000),
        "VfxCatalog.FilterEffectIds produced out-of-range IDs.");
    var coreBank = VfxCatalog.ByCategory("Core")[0];
    Check(VfxCatalog.FilterEffectIds(coreBank, 1).Length == coreBank.EffectIds.Length,
        "Core bank should keep all shared IDs regardless of character/boss tier filter.");
}

static void VfxDataNames()
{
    // 1. The embedded Run/vfx_names.tsv must have exactly one row per catalog (bank, id), and every one
    //    of those ids must resolve by name (the catalog and the data pass share the same 15,206 pairs).
    int catalogCount = VfxCatalog.TotalEffectCount;
    Check(VfxCatalog.DataRowCount == catalogCount,
        $"VFX data names hold {VfxCatalog.DataRowCount} rows for {catalogCount} catalog effects; regenerate Run/vfx_names.tsv.");

    // 2. Every row obeys the Phase 6/7 contract: name <= 28 chars, single-line, confidence in the four
    //    documented values, "none" only ever means "unresolved", and every resolved row explains itself.
    var confidenceValues = new HashSet<string>(StringComparer.Ordinal) { "high", "medium", "low", "none" };
    int visited = 0;
    foreach (var bank in VfxCatalog.All)
    {
        foreach (int id in bank.EffectIds)
        {
            visited++;
            string? name = VfxCatalog.DataLabel(bank.BankCode, id);
            Check(!string.IsNullOrWhiteSpace(name),
                $"VFX data names missing {bank.BankCode} #{id} (0x{id:x}).");
            string text = name!;
            Check(text.Length <= 28,
                $"VFX data name too long for the F6 cell at {bank.BankCode} #{id}: {text.Length} chars ('{text}').");
            Check(!text.Contains('\t') && !text.Contains('\n') && !text.Contains('\r'),
                $"VFX data name has a tab/newline at {bank.BankCode} #{id}: '{text}'.");

            string? confidence = VfxCatalog.DataConfidence(bank.BankCode, id);
            Check(confidence is not null && confidenceValues.Contains(confidence),
                $"VFX data confidence invalid at {bank.BankCode} #{id}: '{confidence}'.");
            if (confidence == "none")
            {
                Check(text == "unresolved",
                    $"VFX data 'none' row is not 'unresolved' at {bank.BankCode} #{id}: '{text}'.");
            }
            else
            {
                Check(!string.IsNullOrWhiteSpace(VfxCatalog.DataDescription(bank.BankCode, id)),
                    $"VFX data description empty at {bank.BankCode} #{id} (confidence {confidence}).");
            }
        }
    }
    Check(visited == catalogCount,
        $"VFX catalog walk visited {visited} effect ids, expected {catalogCount}.");

    // 3. Hand labels keep priority: every id in s_knownLabels still describes as its hand label even
    //    though the data pass now offers a name for the same id.
    Check(VfxCatalog.KnownLabels.Count >= 76,
        $"Expected at least 76 hand-labelled VFX ids (42 non-Mastery + 34 Mastery), got {VfxCatalog.KnownLabels.Count}.");
    foreach (var (key, label) in VfxCatalog.KnownLabels)
    {
        var bank = VfxCatalog.All.FirstOrDefault(b => b.BankCode.Equals(key.Bank, StringComparison.OrdinalIgnoreCase));
        Check(bank is not null, $"Hand-labelled VFX bank '{key.Bank}' (#{key.Id}) is missing from the catalog.");
        string described = VfxCatalog.DescribeEffect(bank!, key.Id);
        Check(described == label,
            $"Hand label lost priority for {key.Bank} #{key.Id}: '{described}' instead of '{label}'.");
    }

    // 4. The pick log keeps every existing field and appends the data name/confidence.
    var lapide = VfxCatalog.ByCategory("Bosses").First(b => b.BankCode == "em8000");
    string pickLine = VfxCatalog.FormatPickLine(lapide, 5500, 6.5f, 0f);
    Check(pickLine.Contains("Data=\"slash streak\" Conf=high", StringComparison.Ordinal),
        $"VFX pick line is missing the data name/confidence: {pickLine}");

    // 5. Spot values from the generated TSV, including the bank-case normalisation the F6 grid relies on
    //    (catalog codes such as r1A0 must still find their lower-case TSV row).
    Check(VfxCatalog.DataLabel("em8000", 5500) == "slash streak" && VfxCatalog.DataConfidence("em8000", 5500) == "high",
        $"VFX data row for em8000 #5500 is '{VfxCatalog.DataLabel("em8000", 5500)}' ({VfxCatalog.DataConfidence("em8000", 5500)}), expected slash streak/high.");
    Check(VfxCatalog.DataLabel("EM7600", 5000) == VfxCatalog.DataLabel("em7600", 5000) &&
          string.Equals(VfxCatalog.DataLabel("em7600", 5000), "aura blob", StringComparison.Ordinal),
        $"VFX data lookup is not bank-case insensitive or lost em7600 #5000 ('{VfxCatalog.DataLabel("em7600", 5000)}').");
    var versa = VfxCatalog.ByCategory("Bosses").First(b => b.BankCode == "em7600");
    Check(VfxCatalog.DescribeEffect(versa, 5000) == VfxCatalog.DataLabel("em7600", 5000),
        $"DescribeEffect did not fall back to the data name for em7600 #5000 ('{VfxCatalog.DescribeEffect(versa, 5000)}').");
    Check(VfxCatalog.DescribeEffect(versa, 5500) == VfxCatalog.TierLabel("em7600", 5500),
        $"DescribeEffect did not fall back to the tier label for the unlisted em7600 #5500 ('{VfxCatalog.DescribeEffect(versa, 5500)}').");

    // 6. The notepad stamp uses the hand label when there is one, else the data name + confidence, and
    //    stays unchanged for an id with neither.
    using var stampDir = new TestDirectory();
    var stampPad = new VfxScoutingNotepad(Path.Combine(stampDir.Path, "stamp.txt"));
    stampPad.EnsureLoaded();
    stampPad.StampVfx(versa, 5000, 6.5f, 0f);
    Check(stampPad.Text.Contains("#5000 (0x1388) (data: aura blob, high) @ 6.5m -> ", StringComparison.Ordinal),
        $"VFX notepad stamp is missing the data name/confidence: '{stampPad.Text}'.");
    stampPad.StampVfx(versa, 5500, 6.5f, 0f);
    Check(stampPad.Text.Contains("#5500 (0x157c) @ 6.5m -> ", StringComparison.Ordinal),
        $"VFX notepad stamp changed for an id with no label or data row: '{stampPad.Text}'.");
    stampPad.StampVfx(lapide, 5500, 6.5f, 0f);
    Check(stampPad.Text.Contains("(Lapide Sword Fall) @ 6.5m -> ", StringComparison.Ordinal),
        $"VFX notepad stamp lost the hand label: '{stampPad.Text}'.");
}

static void GatekeeperSpinAndMartialForce()
{
    var prog = new Progression(new RunRandom(7), new MetaProfile(0));
    prog.ClearSpellsSandbox();
    Check(Progression.GetCatalyst(UpgradeId.GatekeeperSpin) == UpgradeId.MartialForce &&
          Progression.GetEvolutionName(UpgradeId.GatekeeperSpin) == "Storm-Mane Requiem", "Gatekeeper evolution wiring is incorrect.");
    var first = SpellScheduler.PreviewMetrics(UpgradeId.GatekeeperSpin, 1, false, prog);
    var last = SpellScheduler.PreviewMetrics(UpgradeId.GatekeeperSpin, 5, false, prog);
    var evolved = SpellScheduler.PreviewMetrics(UpgradeId.GatekeeperSpin, 5, true, prog);
    Check(first.TargetCount == 2 && last.TargetCount == 6 && evolved.TargetCount == 9 &&
          first.RadiusMeters == 4.5f && Math.Abs(last.RadiusMeters - 5.9f) < 0.01f &&
          evolved.AttackMultiplier > last.AttackMultiplier && evolved.DamageCap > last.DamageCap,
        "Gatekeeper per-rank/evolution scaling is incorrect.");
    prog.SetPassiveSandbox(UpgradeId.Amount, 3);
    Check(SpellScheduler.PreviewMetrics(UpgradeId.GatekeeperSpin, 5, true, prog).TargetCount == 12,
        "Duplicator should increase the number of Gatekeeper slashes.");
    prog.ClearPassivesSandbox();

    var game = new FakeBridge { Attack = 1000, NaturalKills = false };
    var start = game.Frame.PlayerPosition;
    LiveEnemy Spawn(int id, System.Numerics.Vector3 offset)
    {
        var pos = start + offset;
        game.Spawn(id, 0x0500, pos, 250, 100, out _);
        Check(game.Spawn(id, 0x0500, pos, 250, 100, out var key) == SpawnStatus.Spawned, "Gatekeeper test enemy refused.");
        game.SetActorHitPoints(key, 1_000_000);
        return new(key, pos);
    }

    var front = Spawn(1, new(3, 0, 0));
    var rear = Spawn(2, new(-3, 0, 0));
    var elevated = Spawn(3, new(0, 4, 0));
    var next = Spawn(4, new(10, 0, 0));
    LiveEnemy[] live = [front, front, rear, elevated, next];
    var scheduler = new SpellScheduler(8);
    prog.SetSpellSandbox(UpgradeId.GatekeeperSpin, 1, false);
    scheduler.Cast(game, game.Frame, prog, live, 1);
    Check(game.SpellEffects.Count == 1 && game.SpellEffects[0].Level == 1 && game.DamageCalls == 0,
        "Gatekeeper first slash should open with the native loop effect, before damage.");
    scheduler.Cast(game, game.Frame, prog, live, 2);
    Check(game.DamageCalls == 2 && game.GatekeeperStacks.Count == 0,
        "The base slash should hit front and rear once each, miss elevated/out-of-range targets, and add no exposure.");
    game.PlayerPosition = next.Position;
    for (int tick = 3; tick <= 8; tick++) scheduler.Cast(game, game.Frame, prog, live, tick);
    Check(game.DamageCalls == 3 && game.SpellEffects.Count == 2 && game.SpellEffects[1].Level == 2 &&
          game.EffectPositions[1] == next.Position && game.SpellSounds.Count == 2,
        "Gatekeeper finisher must follow the player at the next slash and stay paired with its own sound and hit.");

    game.PlayerPosition = start;
    game.DamageAmounts.Clear();
    game.SpellEffects.Clear();
    prog.SetSpellSandbox(UpgradeId.GatekeeperSpin, 5, true);
    prog.SetPassiveSandbox(UpgradeId.MartialForce, 5);
    scheduler = new SpellScheduler(8);
    for (int tick = 1; tick <= 38; tick++) scheduler.Cast(game, game.Frame, prog, [front], tick);
    Check(game.SpellEffects.Count == 9 && game.SpellEffects.Take(8).All(effect => effect.Level == 1) &&
          game.SpellEffects[8].Level == 2 && game.GatekeeperStacks[front.Key] == 9,
        "Evolution must replay the base effects and apply a stack on each of its nine slashes.");
    Check(game.DamageAmounts.Count == 9 &&
          game.DamageAmounts.Select((value, i) => (ulong)value == GatekeeperExposure.ScaleDamage((uint)game.DamageAmounts[0], i)).All(x => x),
        "Each evolved slash must benefit from only the stacks already on its target.");
    game.Damage(front.Key, 100, out var exposed, out _);
    game.Damage(rear.Key, 100, out var untreated, out _);
    Check(exposed == 172 && untreated == 100, "Subsequent damage must be amplified for the struck enemy only.");
    var mark = default(GatekeeperExposure);
    for (int time = 0; time < 13; time++) mark = mark.OnHit(time, 10);
    Check(mark.StacksAt(13) == 10 && mark.StacksAt(91) == 10 && mark.StacksAt(92) == 0 &&
          mark.OnHit(92, 10).StacksAt(92) == 1 && GatekeeperExposure.ScaleDamage(2_000_000_000, 10) == int.MaxValue,
        "Exposure must cap, refresh, expire, and avoid overflowing native damage.");

    var stats = prog.ComputePartyStats();
    Check(stats.NormalAttackDamageBonus == 650 && stats.MightBonus == 0 && stats.SkillDamageBonus == 0,
        "Martial Force should add +650% normal weapon damage at rank five.");
    Check(CritOverflow.IsNormalWeaponHit(0) && CritOverflow.IsNormalWeaponHit(CritOverflow.HitRangedAttackFlag) &&
          CritOverflow.IsNormalWeaponHit(CritOverflow.HitComboFinisherFlag) &&
          !CritOverflow.IsNormalWeaponHit(CritOverflow.HitChargedAttackFlag) &&
          !CritOverflow.IsNormalWeaponHit(CritOverflow.HitSkillAttackFlag) &&
          !CritOverflow.IsNormalWeaponHit(CritOverflow.HitLinkAttackFlag) &&
          !CritOverflow.IsNormalWeaponHit(CritOverflow.HitSbaAttackFlag) &&
          !CritOverflow.IsNormalWeaponHit(CritOverflow.HitThrowAttackFlag) &&
          CritOverflow.ComputeNativePostCapMultiplier(1f, 0, 0f, 1000, normalDamageBonusPercent: stats.NormalAttackDamageBonus) == 7.50f,
        "Martial Force must use the normal post-cap damage channel.");
}

static void WorldSphereAndMulticastAndSpellAudit()
{
    // 1. Base World Sphere (em8300 #5211 -> #5217): stationary sphere at target's initial position,
    //    deals 0.5s multi-tick AoE DoT + Frostbite (1005) over 4.0s (7 ticks at 1.0x + final collapse at 1.5x).
    Progression? baseProg = null;
    for (int seed = 1; seed <= 60; seed++)
    {
        var p = new Progression(new RunRandom(seed), new MetaProfile(0, 0));
        p.AddExperience(100_000);
        while (p.Rank(UpgradeId.WorldSphere) == 0 && p.Offer())
        {
            int idx = Array.FindIndex(p.Cards, c => c.Title == "World Sphere");
            p.Select(idx >= 0 ? idx : 0);
        }
        if (p.Rank(UpgradeId.WorldSphere) >= 1 && p.Rank(UpgradeId.SpellEcho) == 0 && p.BonusAmount == 0)
        {
            baseProg = p;
            break;
        }
    }
    Check(baseProg is not null && baseProg.Rank(UpgradeId.WorldSphere) >= 1, "Could not draft base World Sphere.");
    var baseBridge = new FakeBridge { NaturalKills = false, HoldBosses = true, Attack = 1 };
    var enemyAPos = baseBridge.Frame.PlayerPosition + new System.Numerics.Vector3(6f, 0f, 0f);
    var bystanderPos = enemyAPos + new System.Numerics.Vector3(0f, 1.8f, 3.5f); // Inside World Sphere AoE (even with Y offset)
    baseBridge.Spawn(1, 0x0500, enemyAPos, 250, 100f, out _);
    Check(baseBridge.Spawn(1, 0x0500, enemyAPos, 250, 100f, out var enemyA) == SpawnStatus.Spawned, "World Sphere enemyA did not spawn.");
    baseBridge.Spawn(2, 0x0500, bystanderPos, 250, 100f, out _);
    Check(baseBridge.Spawn(2, 0x0500, bystanderPos, 250, 100f, out var enemyBystander) == SpawnStatus.Spawned, "World Sphere bystander did not spawn.");
    LiveEnemy[] baseLive = [new(enemyA, enemyAPos), new(enemyBystander, bystanderPos)];
    var baseSched = new SpellScheduler(8);
    baseSched.Cast(baseBridge, baseBridge.Frame, baseProg!, baseLive, 1);
    int wsIdx = baseBridge.SpellEffects.FindLastIndex(e => e.Spell == MarkerKind.WorldSphere);
    Check(wsIdx >= 0 && baseBridge.SpellEffects[wsIdx].Level < 3, "Base World Sphere did not spawn Tier-1/2 visual.");
    var wsTicket = baseBridge.VisualTickets[wsIdx];
    Check(baseBridge.DamageCalls == 0 && !wsTicket.ImpactRequested && wsTicket.TrackedPosition is null,
        "World Sphere should be stationary and not deal damage before its first 0.5s tick.");

    int baseTickDmg = 0;
    int dotHits = 0;
    for (int t = 2; t <= 41; t++)
    {
        // Move enemyA far outside the stationary bubble at t=12 to verify World Sphere stays stationary and stops hitting it.
        if (t == 12)
        {
            baseBridge.MoveActor(enemyA, baseBridge.Frame.PlayerPosition + new System.Numerics.Vector3(40f, 0f, 0f));
            baseLive = [new(enemyA, baseBridge.Frame.PlayerPosition + new System.Numerics.Vector3(40f, 0f, 0f)), new(enemyBystander, bystanderPos)];
        }

        int before = baseBridge.DamageAmounts.Count;
        int beforeStatus = baseBridge.StatusCalls.Count;
        baseSched.Cast(baseBridge, baseBridge.Frame, baseProg!, baseLive, t);
        if (t == 6)
        {
            Check(baseBridge.DamageAmounts.Count - before >= 2 &&
                  baseBridge.StatusCalls.Skip(beforeStatus).Count(s => s.StatusId == 1005) >= 2,
                $"World Sphere 0.5s tick must hit ALL enemies in its AoE (hits={baseBridge.DamageAmounts.Count - before}).");
        }
        bool isDotTick = t is 6 or 11 or 16 or 21 or 26 or 31 or 36;
        if (isDotTick)
        {
            Check(baseBridge.DamageAmounts.Count > before && !wsTicket.ImpactRequested && baseBridge.StatusCalls.Any(s => s.StatusId == 1005),
                $"Base World Sphere 0.5s DoT tick at t={t} did not deal damage + Frostbite (1005).");
            Check(wsTicket.TrackedPosition is null, $"Stationary World Sphere unexpectedly set TrackedPosition at t={t}.");
            if (t >= 16)
                Check(baseBridge.DamageAmounts.Count - before == 1,
                    $"Stationary World Sphere should only hit bystander after enemyA moved 40m away (hits={baseBridge.DamageAmounts.Count - before}).");
            baseTickDmg = baseBridge.DamageAmounts[^1];
            dotHits++;
        }
        if (t == 40)
            Check(!wsTicket.ImpactRequested, "Base World Sphere triggered #5217 collapse prematurely at t=40.");
        if (t == 41)
            Check(wsTicket.ImpactRequested && baseBridge.DamageAmounts.Count > before && baseBridge.DamageAmounts[^1] > baseTickDmg &&
                  !baseBridge.StatusCalls.Any(s => s.StatusId == 1004),
                "Base World Sphere collapse at +4.0s did not trigger #5217 ImpactRequested + 1.5x burst without Glaciate.");
    }
    Check(dotHits == 7, $"Expected 7 base 0.5s DoT ticks before collapse, got {dotHits}.");

    // 2. Evolved Arcarum Sphere (em8300 #5210 -> #5216): 5.5s homing DoT (10 ticks every 0.5s + Frostbite),
    //    then collapse at +5.5s (t=56) with 2.0x burst + Glaciate (1004) + ImpactRequested=true.
    Progression? evoProg = null;
    for (int seed = 1; seed <= 80; seed++)
    {
        var p = new Progression(new RunRandom(seed), new MetaProfile(0, 0));
        p.AddExperience(500_000);
        while (p.Offer() && !p.Evolved(UpgradeId.WorldSphere))
        {
            int idx = Array.FindIndex(p.Cards, c => c.Title is "World Sphere" or "Arcarum Sphere" or "Spell Echo");
            if (idx < 0) idx = Array.FindIndex(p.Cards, c => c.Title is "Astral Might" or "Arcane Haste" or "Tempest Reach" or "Magnetism" or "Fortune" or "Aegis Plate" or "Vitality" or "Skybound Surge" or "Arcane Arts" or "Primal Resonance");
            p.Select(idx >= 0 ? idx : 0);
        }
        if (p.Evolved(UpgradeId.WorldSphere))
        {
            evoProg = p;
            break;
        }
    }
    Check(evoProg is not null && evoProg.Evolved(UpgradeId.WorldSphere) && evoProg.Rank(UpgradeId.SpellEcho) >= 1,
        "Could not evolve Arcarum Sphere with Spell Echo.");
    Check(MathF.Abs(evoProg!.MulticastChance - 0.10f * evoProg.Rank(UpgradeId.SpellEcho)) < 0.001f &&
          evoProg.ComputePartyStats().MulticastChanceBonus > 0f &&
          evoProg.FormatStatsSummary().Contains("Multicast +", StringComparison.Ordinal),
        "Spell Echo did not surface Multicast Chance across Progression/PartyPassiveStats/StatsSummary.");
    var evoBridge = new FakeBridge { NaturalKills = false, HoldBosses = true, Attack = 1 };
    var evoPos = evoBridge.Frame.PlayerPosition + new System.Numerics.Vector3(6f, 0f, 0f);
    evoBridge.Spawn(1, 0x0500, evoPos, 250, 200f, out _);
    Check(evoBridge.Spawn(1, 0x0500, evoPos, 250, 200f, out var evoBoss) == SpawnStatus.Spawned, "Evolved Arcarum Sphere boss did not spawn.");
    LiveEnemy[] evoLive = [new(evoBoss, evoPos)];
    var evoSched = new SpellScheduler(8);
    evoSched.Cast(evoBridge, evoBridge.Frame, evoProg, evoLive, 1);
    int evoIdx = evoBridge.SpellEffects.FindLastIndex(e => e.Spell == MarkerKind.WorldSphere);
    Check(evoIdx >= 0 && evoBridge.SpellEffects[evoIdx].Level == 3, "Evolved Arcarum Sphere did not spawn Tier-3 visual.");
    var evoTicket = evoBridge.VisualTickets[evoIdx];
    int evoPulseDmg = 0;
    int evoDotHits = 0;
    for (int t = 2; t <= 56; t++)
    {
        int before = evoBridge.DamageAmounts.Count;
        evoSched.Cast(evoBridge, evoBridge.Frame, evoProg, evoLive, t);
        bool isEvoDot = t is 6 or 11 or 16 or 21 or 26 or 31 or 36 or 41 or 46 or 51;
        if (isEvoDot)
        {
            Check(evoBridge.DamageAmounts.Count > before && !evoTicket.ImpactRequested && evoBridge.StatusCalls.Any(s => s.StatusId == 1005),
                $"Evolved Arcarum Sphere 0.5s DoT tick at t={t} did not deal damage + Frostbite (1005).");
            evoPulseDmg = evoBridge.DamageAmounts[^1];
            evoDotHits++;
        }
        if (t == 55)
            Check(!evoTicket.ImpactRequested, "Evolved Arcarum Sphere collapsed too early at t=55.");
        if (t == 56)
            Check(evoTicket.ImpactRequested && evoBridge.DamageAmounts.Count > before && evoBridge.DamageAmounts[^1] > evoPulseDmg &&
                  evoBridge.StatusCalls.Any(s => s.StatusId == 1005) && evoBridge.StatusCalls.Any(s => s.StatusId == 1004),
                "Evolved Arcarum Sphere collapse at +5.5s did not trigger #5216 ImpactRequested + 2.0x burst + Frostbite + Glaciate.");
    }
    Check(evoDotHits == 10, $"Expected 10 evolved 0.5s DoT ticks before collapse, got {evoDotHits}.");

    // 3. Spell Echo Multicast Chance actually fires staggered echo casts (+0.4s) across many casts without infinite recursion.
    Progression? mcProg = null;
    for (int seed = 1; seed <= 80; seed++)
    {
        var p = new Progression(new RunRandom(seed), new MetaProfile(0, 0));
        p.AddExperience(500_000);
        while (p.Offer() && p.Rank(UpgradeId.SpellEcho) < 5)
        {
            int idx = Array.FindIndex(p.Cards, c => c.Title == "Spell Echo");
            p.Select(idx >= 0 ? idx : 0);
        }
        if (p.Rank(UpgradeId.SpellEcho) == 5) { mcProg = p; break; }
    }
    Check(mcProg is not null && MathF.Abs(mcProg.MulticastChance - 0.50f) < 0.001f, "Could not reach Spell Echo Lv.5 (50% Multicast).");
    var mcBridge = new FakeBridge { NaturalKills = false, Attack = 5000 };
    var mcPos = mcBridge.Frame.PlayerPosition + new System.Numerics.Vector3(4f, 0f, 0f);
    mcBridge.Spawn(1, 0x0500, mcPos, 250, 500f, out _);
    Check(mcBridge.Spawn(1, 0x0500, mcPos, 250, 500f, out var mcBoss) == SpawnStatus.Spawned, "Multicast boss did not spawn.");
    // FakeBridge.Spawn ignores healthScale; keep a living target for all 3,600 ticks.
    mcBridge.SetActorHitPoints(mcBoss, 2_000_000_000);
    LiveEnemy[] mcLive = [new(mcBoss, mcPos)];
    var mcSched = new SpellScheduler(8);
    for (int t = 1; t <= 3600; t++)
        mcSched.Cast(mcBridge, mcBridge.Frame, mcProg!, mcLive, t);
    Check(mcBridge.TryRead(mcBoss, out var mcTarget) && mcTarget.HitPoints > 0, "The multicast fixture exhausted its target.");
    Check(mcSched.Multicasts >= 5 && mcSched.Multicasts < mcSched.Casts,
        $"Expected staggered Multicast echo procs at 60% chance, got multicasts={mcSched.Multicasts}, totalCasts={mcSched.Casts}.");

    // 4. Player-centered AoEs (Whirlwind & Earth Shatter) center VFX on PlayerPosition rather than random enemy positions.
    Progression? selfProg = null;
    for (int seed = 1; seed <= 60; seed++)
    {
        var p = new Progression(new RunRandom(seed), new MetaProfile(0, 0));
        p.AddExperience(200_000);
        while (p.Offer() && (p.Rank(UpgradeId.Whirlwind) == 0 || p.Rank(UpgradeId.EarthShatter) == 0))
        {
            int idx = Array.FindIndex(p.Cards, c => c.Title is "Whirlwind" or "Earth Shatter");
            p.Select(idx >= 0 ? idx : 0);
        }
        if (p.Rank(UpgradeId.Whirlwind) > 0 && p.Rank(UpgradeId.EarthShatter) > 0) { selfProg = p; break; }
    }
    Check(selfProg is not null, "Could not draft Whirlwind and Earth Shatter.");
    var selfBridge = new FakeBridge { NaturalKills = false, Attack = 5000 };
    var offsetEnemyPos = selfBridge.Frame.PlayerPosition + new System.Numerics.Vector3(3.5f, 0f, 1.5f);
    selfBridge.Spawn(1, 0x0500, offsetEnemyPos, 250, 50f, out _);
    Check(selfBridge.Spawn(1, 0x0500, offsetEnemyPos, 250, 50f, out var selfBoss) == SpawnStatus.Spawned, "Self-AoE boss did not spawn.");
    LiveEnemy[] selfLive = [new(selfBoss, offsetEnemyPos)];
    var selfSched = new SpellScheduler(8);
    selfSched.Cast(selfBridge, selfBridge.Frame, selfProg!, selfLive, 1);
    for (int k = 0; k < selfBridge.SpellEffects.Count; k++)
    {
        if (selfBridge.SpellEffects[k].Spell is MarkerKind.Whirlwind or MarkerKind.EarthShatter)
            Check(selfBridge.EffectPositions[k] == selfBridge.Frame.PlayerPosition,
                $"{selfBridge.SpellEffects[k].Spell} spawned at {selfBridge.EffectPositions[k]} instead of PlayerPosition {selfBridge.Frame.PlayerPosition}.");
    }

    // 5. Full Attack Spell Audit checks: Frost Burst rename, Glacial Volley shows Glaciate 3.0s, zero hallucinated text.
    Check(Progression.GetDisplayName(UpgradeId.SwordBarrage) == "Frost Burst", "Frost Burst rename missing.");
    var frostCodex = CodexCatalog.Attacks.First(a => a.Id == UpgradeId.SwordBarrage);
    var glacialSnap = CodexCatalog.InspectAttack(frostCodex, CodexCatalog.AttackInspectStageCount, new MetaProfile(0));
    Check(glacialSnap.DetailRows.Any(r => r.Next.Contains("Glaciate", StringComparison.Ordinal)) &&
          glacialSnap.DetailRows.Any(r => r.Label == "Strikes"),
        "Glacial Volley Codex inspection should display BOTH Strikes and Glaciate 3.0s.");
    string[] bannedHallucinations = ["frost blades", "dark primal avatar", "Furycane-style", "Bahamut pillars", "Invokes an Astral Sovereign"];
    foreach (var atk in CodexCatalog.Attacks)
    {
        string allText = $"{atk.Name} | {atk.BaseDescription} | {atk.EvolutionDescription} | {atk.MechanicsNote}";
        foreach (var bad in bannedHallucinations)
            Check(!allText.Contains(bad, StringComparison.OrdinalIgnoreCase),
                $"Audit failed: '{atk.Name}' still contains hallucinated text '{bad}'.");
    }
    Check(VfxCatalog.KnownLabel("em8300", 5211) is not null && VfxCatalog.KnownLabel("em8300", 5217) is not null &&
          VfxCatalog.KnownLabel("em8300", 5210) is not null && VfxCatalog.KnownLabel("em8300", 5216) is not null,
        "VfxCatalog missing known labels for em8300 5210/5211/5216/5217.");
}

static void TrainingSandboxAgainstSirBarrold()
{
    using var dir = new TestDirectory();
    var deckPos = new System.Numerics.Vector3(2f, 12.5f, 12f);
    var dummyPos = new System.Numerics.Vector3(4f, 12.5f, 16f);
    var game = new FakeBridge
    {
        InQuest = false,
        IsTraining = true,
        Ready = true,
        NaturalKills = false,
        Attack = 8000,
        PartyCount = 2,
        NativeRupies = 50_000_000,
        HasNativeRupies = true,
        HasPhysicalTreasureChests = true,
        HasPhysicalXpShards = true,
        HasPhysicalSierokarte = true,
        PlayerPosition = deckPos,
        TrainingDummyPosition = dummyPos,
        PartyMembers =
        [
            new(0, "Gran", deckPos, 8000, 100_000, 100_000, true),
            new(1, "Narmaya", deckPos + new System.Numerics.Vector3(1f, 0f, 0f), 9000, 95_000, 95_000, true),
        ]
    };
    var director = new RunDirector(dir.Path, new SurvivorSettings(1800, 300, 12, 77), _ => { });
    HudState TickTrain(TrainingCommand? tc = null, HudCommand? hc = null)
    {
        game.Advance();
        return director.Tick(game, 0.1, hc, upgradeUiAvailable: true, trainingCommand: tc);
    }

    // 1. Before pressing F7: non-blocking availability signal only.
    var idle = TickTrain();
    Check(!idle.Visible && idle.Sandbox is { Available: true, Active: false } && !game.TrainingSandboxActive,
        "Training mode before F7 must stay inactive while advertising availability.");

    // 2. Enable Sandbox -> Sir Barrold locked, live HUD visible.
    var enabled = TickTrain(new TrainingCommand(TrainingCommandKind.Enable));
    Check(enabled.Visible && enabled.Sandbox is { Active: true, DummyFound: true } && game.TrainingSandboxActive,
        "Enabling Training Sandbox did not activate native bridge or detect Sir Barrold.");

    // 3. Spells: disable auto-cast, evolve World Sphere, force 100% multicast, and CastImmediate onto Sir Barrold!
    TickTrain(new TrainingCommand(TrainingCommandKind.ToggleAutoCast));
    TickTrain(new TrainingCommand(TrainingCommandKind.ToggleForceMulticast));
    TickTrain(new TrainingCommand(TrainingCommandKind.ToggleSpellEvolved, (int)UpgradeId.WorldSphere));
    var afterCast = TickTrain(new TrainingCommand(TrainingCommandKind.CastSpellNow, (int)UpgradeId.WorldSphere));
    Check(afterCast.Sandbox!.SpellEvolved[(int)UpgradeId.WorldSphere] && afterCast.Sandbox.ForceMulticast && !afterCast.Sandbox.AutoCastEnabled,
        "Sandbox spell/toggle state did not persist.");
    for (int i = 0; i < 65; i++) TickTrain();
    Check(game.TrainingDummyDamageCount >= 10 && game.StatusCalls.Any(s => s.StatusId == 1005) && game.StatusCalls.Any(s => s.StatusId == 1004),
        $"Arcarum Sphere in Training Sandbox did not hit immortal Sir Barrold with DoT + Frostbite + Glaciate (hits={game.TrainingDummyDamageCount}).");

    // 4. Passives: MaxAllPassives syncs live to ApplyPartyPassives.
    TickTrain(new TrainingCommand(TrainingCommandKind.MaxAllPassives));
    TickTrain();
    Check(game.LastPartyPassives.MightBonus >= 0.99f && game.LastPartyPassives.MulticastChanceBonus >= 49.9f,
        $"MaxAllPassives did not push maxed stats to bridge (Might={game.LastPartyPassives.MightBonus}, Multicast={game.LastPartyPassives.MulticastChanceBonus}).");

    // 5. Runes: free 5★ install + synthetic SBA/Damaged/Low-HP triggers + live cooldown/proc counts + reset CDs.
    TickTrain(new TrainingCommand(TrainingCommandKind.SetRuneStars, 0, (int)RuneId.PrimalEcho, 5));
    TickTrain(new TrainingCommand(TrainingCommandKind.SetRuneStars, 0, (int)RuneId.BerserkersHeart, 5));
    TickTrain(new TrainingCommand(TrainingCommandKind.SimLowHp, 0, 40));
    Check(game.PartyMembers![0].HitPoints == 40_000, "SimLowHp did not drop slot 0 HP to 40%.");
    TickTrain(new TrainingCommand(TrainingCommandKind.SimCombatEvent, 0, (int)CombatEventKind.SbaHit, 1));
    var afterProc = TickTrain();
    var echoView = afterProc.PartyRunes![0].Runes.First(r => r.Id == RuneId.PrimalEcho);
    Check(echoView.ProcCount >= 1 && echoView.CooldownRemaining > 5f && afterProc.Sandbox!.TotalRuneProcs >= 1 && game.SummonGaugeBonusAdded >= 0.2f,
        $"Synthetic SBA trigger did not proc Primal Echo with live CD (procs={echoView.ProcCount}, cd={echoView.CooldownRemaining}).");
    var afterResetCd = TickTrain(new TrainingCommand(TrainingCommandKind.ResetAllRuneCooldowns));
    Check(afterResetCd.PartyRunes![0].Runes.First(r => r.Id == RuneId.PrimalEcho).CooldownRemaining == 0f,
        "ResetAllRuneCooldowns did not clear Rune cooldown.");

    // 6. Spawn real killable Goblins & Boss on deck, then clear them cleanly without retiring Sir Barrold.
    TickTrain(new TrainingCommand(TrainingCommandKind.SpawnGoblins, 3));
    TickTrain(new TrainingCommand(TrainingCommandKind.SpawnBoss, 0x0500));
    HudState withMobs = TickTrain();
    for (int i = 0; i < 4; i++) withMobs = TickTrain();
    Check(withMobs.Sandbox!.SpawnedMobCount >= 4 && withMobs.Bosses >= 1,
        $"Expected >=4 sandbox mobs + 1 boss, got mobs={withMobs.Sandbox!.SpawnedMobCount}, bosses={withMobs.Bosses}.");
    var cleared = TickTrain(new TrainingCommand(TrainingCommandKind.ClearSpawnedMobs));
    Check(cleared.Sandbox!.SpawnedMobCount == 0 && cleared.Sandbox.DummyFound,
        "ClearSpawnedMobs did not remove sandbox mobs while keeping Sir Barrold intact.");

    // 7. Gameplay events: Draft, 3D Chest, 3D XP Shards, 3D Sierokarte FREE Rune Shop, Camera Zoom.
    var draftHud = TickTrain(new TrainingCommand(TrainingCommandKind.OpenDraft));
    Check(draftHud.Cards.Length > 0 && game.Paused, "OpenDraft did not open paused Level-Up Draft.");
    var afterPick = TickTrain(hc: new HudCommand(draftHud.OfferId, HudAction.Select, 0));
    Check(afterPick.Cards.Length == 0 && !game.Paused, "Picking a sandbox draft card did not close draft and unpause.");

    TickTrain(new TrainingCommand(TrainingCommandKind.DropChest));
    var xpHud = TickTrain(new TrainingCommand(TrainingCommandKind.DropXpShards));
    Check(game.PhysicalChestsSpawned >= 1 && game.PhysicalXpShardsSpawned >= 8,
        $"Expected sandbox chest and 8 XP shards (chests={game.PhysicalChestsSpawned}, shards={game.PhysicalXpShardsSpawned}).");
    // Drain any level-up drafts triggered by Magnetism pulling the 8 XP shards.
    for (int i = 0; i < 10 && (xpHud.Cards.Length > 0 || xpHud.ActiveTreasure is not null); i++)
    {
        if (xpHud.ActiveTreasure is { } tc)
            xpHud = TickTrain(hc: new HudCommand(tc.CeremonyId, HudAction.DismissTreasure, 0));
        else if (xpHud.Cards.Length > 0)
            xpHud = TickTrain(hc: new HudCommand(xpHud.OfferId, HudAction.Select, 0));
    }

    var sieroHud = TickTrain(new TrainingCommand(TrainingCommandKind.SummonSierokarte));
    Check(sieroHud.SierokartePresent && sieroHud.SierokarteCutInId >= 1 && game.SierokarteSpawned >= 1 && game.ActiveSierokartePosition is not null,
        "SummonSierokarte did not spawn 3D Sierokarte + cut-in.");
    game.PlayerPosition = game.ActiveSierokartePosition!.Value;
    var runeShopHud = TickTrain();
    if (runeShopHud.ActiveRuneShop is null) runeShopHud = TickTrain();
    Check(runeShopHud.ActiveRuneShop is not null && runeShopHud.ActiveRuneShop.Offers.All(o => o.PriceRupies == 0),
        "Sandbox Sierokarte Rune Shop must list all Runes at 0 Rupies (free).");
    long rupiesBefore = game.NativeRupies;
    TickTrain(hc: new HudCommand(runeShopHud.ActiveRuneShop!.ShopId, HudAction.BuyRune, 0));
    TickTrain(hc: new HudCommand(runeShopHud.ActiveRuneShop!.ShopId, HudAction.CloseRuneShop, 0));
    Check(game.NativeRupies == rupiesBefore, "Buying a Sandbox Rune must NEVER spend real Rupies.");

    TickTrain(new TrainingCommand(TrainingCommandKind.ToggleCameraZoom));
    Check(game.TrainingCameraZoom, "ToggleCameraZoom did not enable training camera zoom.");

    // 8. Disable cleanly & verify zero MetaProfile contamination.
    var disabled = TickTrain(new TrainingCommand(TrainingCommandKind.Disable));
    Check(!disabled.Visible && !game.TrainingSandboxActive && !game.TrainingCameraZoom,
        "Disabling Training Sandbox did not restore clean state.");
    var profileCheck = new MetaProfileStore(dir.Path, _ => { });
    Check(profileCheck.Snapshot.Currency == 0 && profileCheck.CompletedRunCount == 0,
        "Training Sandbox must NEVER write Gold or CompletedRuns to MetaProfileStore.");
    director.Release(game);
}

static void LapideTwoPhaseAndAllTwelveRunesVfxTimingAudit()
{
    // Part A: Lapide overlapping sword centers NEVER double-hit a single boss in either Phase 1 (40%) or Phase 2 (60%).
    var lapGame = new FakeBridge
    {
        IsTraining = true,
        InQuest = false,
        Ready = true,
        NaturalKills = false,
        Attack = 150
    };
    lapGame.SetTrainingSandboxActive(true);
    var lapProg = new Progression(new RunRandom(3), default);
    lapProg.SetSpellSandbox(UpgradeId.Lapide, 5, evolved: false);
    lapProg.SetPassiveSandbox(UpgradeId.Amount, 2); // multiple sites
    var sched = new SpellScheduler(8);
    var dummyKey = lapGame.TrainingDummyKey;
    var p1 = lapGame.Frame.PlayerPosition + new System.Numerics.Vector3(2.0f, 0f, 0f);
    var pMid = lapGame.Frame.PlayerPosition + new System.Numerics.Vector3(4.5f, 0f, 0f); // within 4.75m radius of BOTH p1 and p2
    var p2 = lapGame.Frame.PlayerPosition + new System.Numerics.Vector3(7.0f, 0f, 0f); // >= 5.0m from p1 (> 0.5*radius overlap filter)
    lapGame.Spawn(1, 0x0500, p1, 250, 10f, out _);
    lapGame.Spawn(2, 0x0500, p2, 250, 10f, out _);
    Check(lapGame.Spawn(1, 0x0500, p1, 250, 10f, out var bossA) == SpawnStatus.Spawned, "Lapide overlap bossA failed.");
    Check(lapGame.Spawn(2, 0x0500, p2, 250, 10f, out var bossB) == SpawnStatus.Spawned, "Lapide overlap bossB failed.");
    lapGame.SetActorHitPoints(bossA, 100_000);
    lapGame.SetActorHitPoints(bossB, 100_000);
    lapGame.TrainingDummyPosition = pMid;
    LiveEnemy[] overlapLive = [new(dummyKey, pMid), new(bossA, p1), new(bossB, p2)];
    sched.Cast(lapGame, lapGame.Frame, lapProg, overlapLive, tick: 1);
    Check(lapGame.SpellEffects.Count(e => e.Spell == MarkerKind.Lapide) >= 2,
        "Multi-site Lapide did not spawn >=2 sword pillars for overlap dedup test.");
    for (int t = 2; t <= 14; t++)
        sched.Cast(lapGame, lapGame.Frame, lapProg, overlapLive, tick: t);
    // Count hits against TrainingDummyKey via TrainingDummyDamageCount: strictly 1 Phase 1 (40%) + 1 Phase 2 (60%)!
    Check(lapGame.TrainingDummyDamageCount == 2,
        $"Overlapping Lapide pillars double-hit a single target (dummy hits={lapGame.TrainingDummyDamageCount}, expected 2: 1 drop + 1 burst).");
    int p1Hit = lapGame.DamageAmounts[0];
    int p2Hit = lapGame.DamageAmounts[lapGame.DamageAmounts.Count / 2];
    Check(p1Hit > 0 && p2Hit > p1Hit && Math.Abs(p1Hit / (double)(p1Hit + p2Hit) - 0.40) < 0.01,
        $"Lapide 2-phase split drifted from 40% / 60% (drop={p1Hit}, burst={p2Hit}).");

    // Part B: Exhaustive QA / timing / unique character-boss skill VFX audit across ALL 13 Runes (both 1★ and 5★).
    Check(RuneCatalog.Get(RuneId.CrimsonRetribution).Name == "Umbral Retribution",
        $"Crimson Retribution must be renamed to Umbral Retribution (got '{RuneCatalog.Get(RuneId.CrimsonRetribution).Name}').");
    var expected = new (RuneId Id, MarkerKind Marker, int Tier, int Delay, bool ImmediateHeal, bool DelayedHeal, bool ImmediateGauge, bool Glaciate)[]
    {
        (RuneId.ExplosiveCounter, MarkerKind.RuneExplosiveCounter, 2, 1, false, false, false, false),
        (RuneId.CrimsonRetribution, MarkerKind.RuneCrimsonRetribution, 1, 1, false, false, false, false),
        (RuneId.TempestSurge, MarkerKind.RuneTempestSurge, 2, 4, false, false, false, false),
        (RuneId.AegisPulse, MarkerKind.RuneAegisPulse, 1, 2, true, false, false, true),
        (RuneId.SiphoningFang, MarkerKind.RuneSiphoningFang, 1, 11, false, true, false, false),
        (RuneId.ChainLightning, MarkerKind.RuneChainLightning, 1, 10, false, false, false, false),
        (RuneId.ExecutionersMark, MarkerKind.RuneExecutionersMark, 2, 2, false, false, false, false),
        (RuneId.PrimalEcho, MarkerKind.RunePrimalEcho, 3, 2, false, false, true, false),
        (RuneId.BerserkersHeart, MarkerKind.RuneBerserkersHeart, 3, 1, false, true, false, false),
        (RuneId.GlacialNova, MarkerKind.RuneGlacialNova, 2, 2, false, false, false, true),
        (RuneId.ReapersHarvest, MarkerKind.RuneReapersHarvest, 2, 2, false, false, false, false),
        (RuneId.AstralOverdrive, MarkerKind.RuneAstralOverdrive, 2, 12, false, true, false, false),
        (RuneId.AdamantBulwark, MarkerKind.RuneAdamantBulwark, 1, 1, false, false, false, false),
    };
    Check(expected.Length == RuneCatalog.All.Length && expected.Select(e => e.Marker).Distinct().Count() == 13,
        "Audit table must map all 13 Runes to 13 unique MarkerKind.Rune* skill VFX.");

    foreach (var spec in expected)
    {
        foreach (int stars in new[] { 1, 5 })
        {
            MarkerKind actualMarker = RuneCatalog.VfxMarkerFor(spec.Id);
            int actualTier = RuneCatalog.VfxTierFor(spec.Id, stars);
            Check(actualMarker == spec.Marker && actualTier == spec.Tier,
                $"{spec.Id} ({stars}★) marker/tier mismatch: got ({actualMarker}, T{actualTier}), expected ({spec.Marker}, T{spec.Tier}).");
        }

        if (spec.Id == RuneId.AdamantBulwark)
            continue; // Tested thoroughly in dedicated Part B2 below (pure defense + stacking DEF + guard proc)

        // Runtime VFX-to-effect timing test at 5★ (100% chance at 5★ for most, loop attempts for stochastic ones).
        var rg = new FakeBridge
        {
            NaturalKills = false,
            HoldBosses = true,
            Attack = 500,
            PartyCount = 1,
            PartyMembers = [new(0, "Gran", Encounters.ArenaCenter, 500, 40_000, 100_000, true)]
        };
        var pos = Encounters.ArenaCenter + new System.Numerics.Vector3(2f, 0f, 0f);
        rg.Spawn(1, 0x0500, pos, 250, 100f, out _);
        Check(rg.Spawn(1, 0x0500, pos, 250, 100f, out var foe) == SpawnStatus.Spawned, $"Audit foe failed for {spec.Id}.");
        if (spec.Id == RuneId.ExecutionersMark)
            rg.SetActorHitPoints(foe, 1_500); // <= 35% of 10,000 MaxHP
        else if (spec.Id == RuneId.TempestSurge)
            rg.SetActorHitPoints(foe, 500_000); // Survives all 6 cyclone ticks for full DoT cadence verification

        LiveEnemy[] rLive = [new(foe, pos)];
        var loadout = new RuneLoadout();
        loadout.SetRuneStarsSandbox(0, spec.Id, 5);
        var rProg = new Progression(new RunRandom(11), default);
        int triggerTick = -1;
        for (int t = 10; t <= 120; t++)
        {
            DefeatedEnemy[] deaths = [];
            if (spec.Id == RuneId.ReapersHarvest)
            {
                deaths = [new DefeatedEnemy(0x0000, 0, pos)];
            }
            else if (spec.Id != RuneId.GlacialNova)
            {
                var evKind = spec.Id switch
                {
                    RuneId.ExplosiveCounter or RuneId.AegisPulse => CombatEventKind.Damaged,
                    RuneId.CrimsonRetribution or RuneId.SiphoningFang => CombatEventKind.CritHit,
                    RuneId.TempestSurge => CombatEventKind.SkillHit,
                    RuneId.PrimalEcho => CombatEventKind.SbaHit,
                    _ => CombatEventKind.Hit
                };
                rg.QueueCombatEvent(new CombatEvent(0, evKind, rg.PlayerPosition, pos, 10_000, IsCrit: evKind == CombatEventKind.CritHit));
            }

            loadout.ProcessCombat(rg, rg.Frame, rProg, rLive, deaths, tick: t, _ => { });
            if (loadout.TotalProcs >= 1)
            {
                triggerTick = t;
                break;
            }
        }
        Check(triggerTick >= 10, $"Rune {spec.Id} failed to proc during audit loop.");
        Check(rg.DamageCalls == 0, $"{spec.Id} applied damage on activation tick instead of waiting for {spec.Marker} VFX detonation!");
        Check(rg.SpellEffects.Count == 1 && rg.SpellEffects[0].Spell == spec.Marker && rg.SpellEffects[0].Level == spec.Tier,
            $"{spec.Id} spawned wrong VFX at activation: got {(rg.SpellEffects.Count > 0 ? rg.SpellEffects[0] : default)}.");
        if (spec.ImmediateHeal)
            Check(rg.PartyHeals.Count == 1, $"{spec.Id} defensive heal did not apply immediately.");
        else
            Check(rg.PartyHeals.Count == 0, $"{spec.Id} healed prematurely before VFX detonation!");
        if (spec.ImmediateGauge)
            Check(rg.SummonGaugeBonusAdded > 0f, $"{spec.Id} Summon Gauge boost did not apply immediately.");

        if (spec.Id == RuneId.TempestSurge)
        {
            // Tempest Surge: 6 sustained cyclone DoT ticks every 0.4s (+4, +8, +12, +16, +20, +24 = 2.4s total)!
            int[] hitTicks = new int[6];
            int hitIdx = 0;
            for (int dt = 1; dt <= 28; dt++)
            {
                int before = rg.DamageCalls;
                loadout.ProcessCombat(rg, rg.Frame, rProg, rLive, [], tick: triggerTick + dt, _ => { });
                if (rg.DamageCalls > before)
                {
                    Check(hitIdx < 6, $"Tempest Surge dealt more than 6 cyclone ticks (extra at +{dt}).");
                    hitTicks[hitIdx++] = dt;
                }
            }
            Check(hitIdx == 6 && hitTicks.SequenceEqual([4, 8, 12, 16, 20, 24]),
                $"Tempest Surge cyclone ticks must land at exact 0.4s intervals [4,8,12,16,20,24], got [{string.Join(",", hitTicks.Take(hitIdx))}].");
            Check(MathF.Abs(RuneCatalog.AtkMultAt(RuneCatalog.Get(RuneId.TempestSurge), 1) - 8.0f) < 0.01f &&
                  MathF.Abs(RuneCatalog.AtkMultAt(RuneCatalog.Get(RuneId.TempestSurge), 5) - 21.6f) < 0.01f,
                "Tempest Surge post-nerf (-20%) per-tick multiplier should be 10.4x (1★) -> 28x (5★).");
            continue;
        }

        int delay = SpellScheduler.ImpactDelayTicks(spec.Marker, spec.Tier);
        Check(delay == spec.Delay, $"{spec.Id} FSM delay mismatch: got {delay}t, expected {spec.Delay}t.");
        for (int t = triggerTick + 1; t < triggerTick + delay; t++)
        {
            loadout.ProcessCombat(rg, rg.Frame, rProg, rLive, [], tick: t, _ => { });
            Check(rg.DamageCalls == 0, $"{spec.Id} damaged early at offset +{t - triggerTick} (expected +{delay}).");
            if (spec.DelayedHeal)
                Check(rg.PartyHeals.Count == 0, $"{spec.Id} healed early at offset +{t - triggerTick} (expected +{delay}).");
        }
        loadout.ProcessCombat(rg, rg.Frame, rProg, rLive, [], tick: triggerTick + delay, _ => { });
        Check(rg.DamageCalls == 1, $"{spec.Id} did not apply damage on exact {spec.Marker} T{spec.Tier} detonation tick (+{delay}).");
        if (spec.DelayedHeal)
            Check(rg.PartyHeals.Count == 1, $"{spec.Id} did not heal on exact detonation tick (+{delay}).");
        if (spec.Glaciate)
            Check(rg.StatusCalls.Any(s => s.StatusId == 1004), $"{spec.Id} did not apply Glaciate (1004) on frost detonation.");
    }

    // Part B2: #13 Pure Defense Rune (Adamant Bulwark) — base DEF, stacking DEF per hit taken up to cap, raised 80% DEF ceiling, and Bulwark Guard damage cut + CD + Phalanx VFX.
    var bwGame = new FakeBridge
    {
        NaturalKills = false,
        PartyCount = 1,
        PartyMembers = [new(0, "Gran", Encounters.ArenaCenter, 500, 100_000, 100_000, true)]
    };
    var bwProg = new Progression(new RunRandom(19), default);
    var bwLoadout = new RuneLoadout();
    bwLoadout.SetRuneStarsSandbox(0, RuneId.AdamantBulwark, 5); // +12% base DEF, +2.9%/hit up to +22% stack, 65% chance for -41% DMG cut (4s CD), 62% DEF ceiling
    var bwMods = new PartyMemberRuntimeMods[4];
    bwLoadout.PopulateMemberMods(bwMods);
    Check(MathF.Abs(bwMods[0].DefBonus - 12f) < 0.01f && bwMods[0].DefCapCeiling == 62f &&
          MathF.Abs(bwMods[0].BulwarkChancePercent - 65f) < 0.01f &&
          MathF.Abs(bwMods[0].BulwarkReductionFraction - 0.41f) < 0.001f &&
          bwMods[0].BulwarkCooldownTicks == 40,
        $"Adamant Bulwark 5★ baseline mods wrong (def={bwMods[0].DefBonus}, ceil={bwMods[0].DefCapCeiling}, chance={bwMods[0].BulwarkChancePercent}, cut={bwMods[0].BulwarkReductionFraction}, cdTicks={bwMods[0].BulwarkCooldownTicks}).");
    bwGame.SyncPartyMemberMods(bwMods);
    int mitigated = bwGame.SimulateIncomingDamage(0, 10_000, forceBulwarkProc: true);
    Check(mitigated == 5_900, $"5★ Adamant Bulwark guard proc must cut incoming damage by 41% (10,000 -> 5,900, got {mitigated}).");
    // Feed 10 hits taken -> stacks DEF to exact 22% cap (+12% base = +34% total DEF) and drains guard proc -> spawns pl0000 #5200 Phalanx VFX + puts HUD guard on 4.0s CD!
    for (int h = 0; h < 10; h++)
        bwGame.QueueCombatEvent(new CombatEvent(0, CombatEventKind.Damaged, Encounters.ArenaCenter, Encounters.ArenaCenter, 5_000));
    bwLoadout.ProcessCombat(bwGame, bwGame.Frame, bwProg, [], [], tick: 20, _ => { });
    Array.Clear(bwMods);
    bwLoadout.PopulateMemberMods(bwMods);
    var bwView21 = bwLoadout.BuildPartyViews(bwGame.Frame, currentTick: 21)[0].Runes[0];
    var bwView60 = bwLoadout.BuildPartyViews(bwGame.Frame, currentTick: 60)[0].Runes[0];
    Check(MathF.Abs(bwMods[0].DefBonus - 34f) < 0.01f &&
          bwView21.CooldownRemaining > 3.5f && bwView60.CooldownRemaining == 0f &&
          bwLoadout.GetProcCount(0, RuneId.AdamantBulwark) == 1 &&
          bwGame.SpellEffects.Any(e => e.Spell == MarkerKind.RuneAdamantBulwark) &&
          bwGame.DamageCalls == 0,
        $"Adamant Bulwark stacking/guard proc failed (def={bwMods[0].DefBonus}, cd21={bwView21.CooldownRemaining}, cd60={bwView60.CooldownRemaining}, procs={bwLoadout.GetProcCount(0, RuneId.AdamantBulwark)}, vfx={bwGame.SpellEffects.Count}).");

    // Part C: Chain Lightning staggered multi-target Io Lightning Bolt arc (distinct enemies, 1 sound on Hop 0, solo-target dedup, concurrent procs).
    var clGame = new FakeBridge { NaturalKills = false, HoldBosses = true, Attack = 400 };
    ActorKey[] arcKeys = new ActorKey[4];
    var arcLive = new LiveEnemy[4];
    for (int i = 0; i < 4; i++)
    {
        var p = Encounters.ArenaCenter + new System.Numerics.Vector3((i + 1) * 3f, 0f, 0f);
        clGame.Spawn(i + 1, 0x0500, p, 250, 10f, out _);
        Check(clGame.Spawn(i + 1, 0x0500, p, 250, 10f, out arcKeys[i]) == SpawnStatus.Spawned, "Chain arc test mob failed.");
        arcLive[i] = new LiveEnemy(arcKeys[i], p);
    }
    var clLoadout = new RuneLoadout();
    clLoadout.SetRuneStarsSandbox(0, RuneId.ChainLightning, 5); // up to 7 targets, capped cleanly by 4 distinct foes!
    var clProg = new Progression(new RunRandom(2), default);
    int clStart = -1;
    for (int t = 1; t <= 80; t++)
    {
        clGame.QueueCombatEvent(new CombatEvent(0, CombatEventKind.Hit, Encounters.ArenaCenter, arcLive[0].Position, 1000));
        clLoadout.ProcessCombat(clGame, clGame.Frame, clProg, arcLive, [], tick: t, _ => { });
        if (clLoadout.TotalProcs == 1) { clStart = t; break; }
    }
    Check(clStart > 0 && clGame.DamageCalls == 0 && clGame.SpellEffects.Count == 1 &&
          clGame.SpellEffects[0].Spell == MarkerKind.RuneChainLightning && clGame.SpellEffects[0].Level == 1 && clGame.SpellSounds.Count == 1,
        "Chain Lightning Hop 0 did not spawn single Io Lightning Bolt (RuneChainLightning) with sound and zero early damage.");
    for (int t = clStart + 1; t <= clStart + 20; t++)
        clLoadout.ProcessCombat(clGame, clGame.Frame, clProg, arcLive, [], tick: t, _ => { });
    Check(clGame.SpellEffects.Count == 4 && clGame.SpellEffects.All(e => e.Spell == MarkerKind.RuneChainLightning && e.Level == 1) &&
          clGame.SpellSounds.Count == 1 && clGame.DamageCalls == 4,
        $"Chain Lightning across 4 distinct foes expected 4 Io Lightning Bolt VFX + 1 audio + 4 hits (vfx={clGame.SpellEffects.Count}, sfx={clGame.SpellSounds.Count}, dmg={clGame.DamageCalls}).");

    // Concurrent Crit proc (Siphoning Fang + Crimson Retribution on same tick): BOTH spawn their distinct skill VFX (no global throttle drop).
    var dualGame = new FakeBridge { NaturalKills = false, HoldBosses = true, Attack = 400 };
    var dPos = Encounters.ArenaCenter + new System.Numerics.Vector3(2f, 0f, 0f);
    dualGame.Spawn(1, 0x0500, dPos, 250, 10f, out _);
    Check(dualGame.Spawn(1, 0x0500, dPos, 250, 10f, out var dFoe) == SpawnStatus.Spawned, "Dual Rune mob failed.");
    LiveEnemy[] dLive = [new(dFoe, dPos)];
    var dualLoadout = new RuneLoadout();
    dualLoadout.SetRuneStarsSandbox(0, RuneId.SiphoningFang, 5);
    dualLoadout.SetRuneStarsSandbox(0, RuneId.CrimsonRetribution, 5);
    bool bothSameTick = false;
    for (int t = 1; t <= 120 && !bothSameTick; t++)
    {
        int pBefore = dualLoadout.TotalProcs;
        dualGame.QueueCombatEvent(new CombatEvent(0, CombatEventKind.CritHit, Encounters.ArenaCenter, dPos, 10_000, IsCrit: true));
        dualLoadout.ProcessCombat(dualGame, dualGame.Frame, clProg, dLive, [], tick: t, _ => { });
        if (dualLoadout.TotalProcs - pBefore == 2)
        {
            bothSameTick = true;
            Check(dualGame.SpellEffects.TakeLast(2).Select(e => e.Spell).OrderBy(x => x).SequenceEqual(
                    new[] { MarkerKind.RuneCrimsonRetribution, MarkerKind.RuneSiphoningFang }),
                "Simultaneous Crit Runes did not spawn both Id Counter Burst (RuneCrimsonRetribution) and Fediel Malice (RuneSiphoningFang).");
        }
        else if (dualLoadout.TotalProcs > pBefore)
        {
            dualLoadout.ResetAllCooldowns();
        }
    }
    Check(bothSameTick, "Did not observe simultaneous Siphoning Fang + Crimson Retribution proc within 120 attempts.");

    // Delayed visual start + Reset cleanup: holds Rune damage until Visual.State == Started + DelayTicks (2t for Sandalphon Supernova), and Reset() purges queues.
    var delayGame = new FakeBridge { NaturalKills = false, HoldBosses = true, Attack = 300, DelayVisualStart = true };
    delayGame.Spawn(1, 0x0500, dPos, 250, 10f, out _);
    Check(delayGame.Spawn(1, 0x0500, dPos, 250, 10f, out var delFoe) == SpawnStatus.Spawned, "Delay Rune mob failed.");
    LiveEnemy[] delLive = [new(delFoe, dPos)];
    var delLoadout = new RuneLoadout();
    delLoadout.SetRuneStarsSandbox(0, RuneId.PrimalEcho, 5); // 100% on SBA
    delayGame.QueueCombatEvent(new CombatEvent(0, CombatEventKind.SbaHit, Encounters.ArenaCenter, dPos, 50_000));
    delLoadout.ProcessCombat(delayGame, delayGame.Frame, clProg, delLive, [], tick: 1, _ => { });
    Check(delayGame.VisualTickets.Count == 1 && delayGame.VisualTickets[0].State == SpellVisualState.Pending, "Delayed Rune ticket did not start Pending.");
    delLoadout.ProcessCombat(delayGame, delayGame.Frame, clProg, delLive, [], tick: 5, _ => { });
    delayGame.VisualTickets[0].State = SpellVisualState.Started;
    delLoadout.ProcessCombat(delayGame, delayGame.Frame, clProg, delLive, [], tick: 6, _ => { });
    delLoadout.ProcessCombat(delayGame, delayGame.Frame, clProg, delLive, [], tick: 7, _ => { });
    Check(delayGame.DamageCalls == 0, "Delayed Rune damaged before Started + Sandalphon Supernova delay (6 + 2 = 8).");
    delLoadout.ProcessCombat(delayGame, delayGame.Frame, clProg, delLive, [], tick: 8, _ => { });
    Check(delayGame.DamageCalls == 1, "Delayed Rune did not detonate on acknowledged tick 8.");
    delayGame.QueueCombatEvent(new CombatEvent(0, CombatEventKind.SbaHit, Encounters.ArenaCenter, dPos, 50_000));
    delLoadout.ResetAllCooldowns();
    delLoadout.ProcessCombat(delayGame, delayGame.Frame, clProg, delLive, [], tick: 9, _ => { });
    delLoadout.Reset();
    for (int t = 10; t <= 40; t++)
        delLoadout.ProcessCombat(delayGame, delayGame.Frame, clProg, delLive, [], tick: t, _ => { });
    Check(delayGame.DamageCalls == 1, "RuneLoadout.Reset() did not clear pending Rune queue.");

    // Part D: Post-nerf (-20%) Rune ATK multipliers, full Skill/Cap/Crit/Overflow/Supplementary scaling, and VfxCatalog labels.
    Check(MathF.Abs(RuneCatalog.AtkMultAt(RuneCatalog.Get(RuneId.PrimalEcho), 5) - 232f) < 0.01f &&
          MathF.Abs(RuneCatalog.AtkMultAt(RuneCatalog.Get(RuneId.AstralOverdrive), 5) - 100f) < 0.01f &&
          MathF.Abs(RuneCatalog.AtkMultAt(RuneCatalog.Get(RuneId.ExecutionersMark), 5) - 128f) < 0.01f &&
          MathF.Abs(RuneCatalog.AtkMultAt(RuneCatalog.Get(RuneId.BerserkersHeart), 5) - 124f) < 0.01f &&
          MathF.Abs(RuneCatalog.AtkMultAt(RuneCatalog.Get(RuneId.ReapersHarvest), 5) - 178.9f) < 0.05f &&
          MathF.Abs(RuneCatalog.AtkMultAt(RuneCatalog.Get(RuneId.ExplosiveCounter), 5) - 178.9f) < 0.05f &&
          MathF.Abs(RuneCatalog.AtkMultAt(RuneCatalog.Get(RuneId.GlacialNova), 5) - 89.6f) < 0.01f &&
          MathF.Abs(RuneCatalog.AtkMultAt(RuneCatalog.Get(RuneId.CrimsonRetribution), 5) - 76f) < 0.01f &&
          MathF.Abs(RuneCatalog.AtkMultAt(RuneCatalog.Get(RuneId.ChainLightning), 5) - 88f) < 0.01f &&
          MathF.Abs(RuneCatalog.AtkMultAt(RuneCatalog.Get(RuneId.SiphoningFang), 5) - 70.4f) < 0.01f &&
          MathF.Abs(RuneCatalog.AtkMultAt(RuneCatalog.Get(RuneId.AegisPulse), 5) - 65.6f) < 0.01f &&
          MathF.Abs(RuneCatalog.AtkMultAt(RuneCatalog.Get(RuneId.TempestSurge), 5) - 21.6f) < 0.01f,
        "Rebalanced 5★ Rune ATK multipliers do not match expected balance table.");
    var dmgProg = new Progression(new RunRandom(3), default);
    var echoDef = RuneCatalog.Get(RuneId.PrimalEcho);
    int baseHit = RuneLoadout.ComputeRuneDamageCore(default, 20_000, echoDef, 5, dmgProg, rollUnit: () => 0.99f);
    var fullBuild = new PlayerBuildStats(
        Attack: 20_000, CritRate: 150f, CritDamage: 50f, SkillDamageBonus: 80f, SkillCapBonus: 60f,
        NormalCapBonus: 40f, OvermasteryBonus: 20f, SupplementaryChance: 1.0f);
    int scaledHit = RuneLoadout.ComputeRuneDamageCore(fullBuild, 20_000, echoDef, 5, dmgProg, rollUnit: () => 0.0f);
    int cappedHit = RuneLoadout.ComputeRuneDamageCore(fullBuild, 200_000, echoDef, 5, dmgProg, rollUnit: () => 0.0f);
    // 5★ Primal Echo (-20%) at 20k ATK: baseHit = 20_000 * 232 = 4_640_000; fullBuild raw = 9_280_000 (under 25.92M cap) * 1.70 (crit) * 1.50 (overflow) * 1.20 (supp) = 28_396_800!
    // At 200k ATK: hits 5★ cap = 3.6M * 1.5 * (1 + 0.6 + 0.2) * 4.0 = 38_880_000, then * 1.70 * 1.50 * 1.20 = 118_972_800.
    Check(baseHit == 4_640_000 && scaledHit == 28_396_800 && cappedHit == 118_972_800,
        $"Post-nerf (-20%) Rune damage scaling mismatch (base={baseHit}, scaled={scaledHit}, capped={cappedHit}).");
    (string Bank, int Est)[] runeEsts =
    [
        ("pl0400", 5023), ("pl1900", 5540), ("em7200", 5801), ("pl0800", 5341),
        ("pl2900", 11), ("pl0400", 5010), ("pl2900", 221), ("pl2100", 5502),
        ("pl1900", 5555), ("pl0800", 5342), ("pl2900", 5441), ("pl0400", 512),
        ("pl0000", 5200),
    ];
    foreach (var (bank, est) in runeEsts)
        Check(!string.IsNullOrEmpty(VfxCatalog.KnownLabel(bank, est)), $"Missing VfxCatalog label for Rune EST {bank} #{est}.");
}

static void HistoriathSkillMasteriesSystem()
{
    static void CheckLatin1(string text, string label)
    {
        Check(!string.IsNullOrWhiteSpace(text), $"Empty text in {label}.");
        foreach (char c in text)
            Check(c <= 0xFF, $"Non-Latin-1 char U+{(int)c:X4} in {label}: '{text}'.");
    }

    // 1. Catalog integrity: 29 hero kits, 87 Masteries, 261 distinct progressive tiers, Latin-1 clean, exact 1.5x MSP ladder.
    Check(SkillMasteryCatalog.Heroes.Length == 29 && SkillMasteryCatalog.All.Length == 87,
        $"Expected 29 hero kits / 87 Masteries, got {SkillMasteryCatalog.Heroes.Length} / {SkillMasteryCatalog.All.Length}.");
    Check(SkillMasteryCatalog.PriceForRank(1) == 2_250L &&
          SkillMasteryCatalog.PriceForRank(2) == 5_250L &&
          SkillMasteryCatalog.PriceForRank(3) == 10_500L &&
          SkillMasteryCatalog.TotalCostPerMasteryMsp == 18_000L &&
          SkillMasteryCatalog.TotalCostPerHeroMsp == 54_000L,
        "Skill Mastery MSP price curve mismatch (expected 2,250 / 5,250 / 10,500 MSP).");

    var seenMasteryNames = new HashSet<string>(StringComparer.Ordinal);
    foreach (var hero in SkillMasteryCatalog.Heroes)
    {
        CheckLatin1(hero.Name, $"Hero[{hero.Kit}].Name");
        CheckLatin1(hero.RosterTitle, $"Hero[{hero.Kit}].RosterTitle");
        CheckLatin1(hero.Element, $"Hero[{hero.Kit}].Element");
        CheckLatin1(hero.SkyboundArt, $"Hero[{hero.Kit}].SkyboundArt");
        if (hero.Kit != HeroMasteryKit.Skyfarer)
            Check(SkillMasteryCatalog.ResolveKit(hero.PrimaryObjectId) == hero.Kit,
                $"PrimaryObjectId 0x{hero.PrimaryObjectId:X} did not resolve back to {hero.Kit}.");

        foreach (var def in SkillMasteryCatalog.GetForHero(hero.Kit))
        {
            Check(seenMasteryNames.Add($"{hero.Kit}:{def.Name}"), $"Duplicate Mastery name '{def.Name}' on {hero.Name}.");
            CheckLatin1(def.Name, $"{hero.Name}.{def.Style}.Name");
            CheckLatin1(def.TriggerLabel, $"{hero.Name}.{def.Style}.Trigger");
            CheckLatin1(def.ShortRule, $"{hero.Name}.{def.Style}.ShortRule");
            var tiers = SkillMasteryCatalog.BuildTiers(def);
            Check(tiers.Length == 3 &&
                  tiers[0].CostMsp == 2_250L && tiers[1].CostMsp == 5_250L && tiers[2].CostMsp == 10_500L,
                $"Invalid tier ladder on {hero.Name}.{def.Style}.");
            Check(tiers.Select(t => t.Title).Distinct(StringComparer.Ordinal).Count() == 3 &&
                  tiers.Select(t => t.Description).Distinct(StringComparer.Ordinal).Count() == 3,
                $"Duplicate tier title/description on {hero.Name}.{def.Name}.");
            foreach (var t in tiers)
            {
                CheckLatin1(t.Title, $"{hero.Name}.{def.Name}.T{t.Tier}.Title");
                CheckLatin1(t.Description, $"{hero.Name}.{def.Name}.T{t.Tier}.Desc");
            }
        }
    }

    // 1a. Verify ZERO collisions with native Relink Master Trait names across all 87 reworked Masteries.
    string[] bannedNativeNames =
    [
        "Forever Ares", "Paradigm Shift", "Fueling the Avatar", "Tag Team", "Wild Showman",
        "Enhanced Clincher", "Sovereign", "Star Sea", "Phantasmagoria", "Flamek Unleashed",
        "Deathmatch Finale", "Daredevil", "Ultimatum", "Finishing Touch", "Combat Healer",
        "Battle Hymn", "Arts Superior", "Embrasque Unleashed", "Godmight", "Dragonform",
        "Chromatic Wings", "Lucent Refuge", "Samudaya", "Piercing Gleam", "Dawnray",
        "Dragonsbane Pulse", "Dark Zeal", "Noble Order", "Diamond Cutter", "Flash Cut",
        "Loop Master", "Arvess Unleashed", "Grynoth Unleashed", "Ebony Glint"
    ];
    foreach (var def in SkillMasteryCatalog.All)
    {
        foreach (var banned in bannedNativeNames)
            Check(!string.Equals(def.Name, banned, StringComparison.OrdinalIgnoreCase),
                $"Mastery '{def.Name}' on {def.HeroKit} collides with native Relink trait name '{banned}'!");
    }

    // 1b. Hero ObjectId normalization & portrait resolution (Gran/Djeeta shared Captain with distinct portraits,
    // Id Dragonform 0x12000 -> Id, costume/story variants & ~0xF, modded playable bosses -> Skyfarer fallback).
    Check(SkillMasteryCatalog.ResolveKit(0x10000u) == HeroMasteryKit.Captain &&
          SkillMasteryCatalog.ResolvePortraitKey(0x10000u, HeroMasteryKit.Captain) == "pl0000",
        "Gran 0x10000 must map to Captain with pl0000 portrait.");
    Check(SkillMasteryCatalog.ResolveKit(0x10100u) == HeroMasteryKit.Captain &&
          SkillMasteryCatalog.ResolvePortraitKey(0x10100u, HeroMasteryKit.Captain) == "pl0100",
        "Djeeta 0x10100 must map to Captain with pl0100 portrait.");
    Check(SkillMasteryCatalog.ResolveKit(0x10101u) == HeroMasteryKit.Captain &&
          SkillMasteryCatalog.ResolvePortraitKey(0x10101u, HeroMasteryKit.Captain) == "pl0100",
        "Djeeta costume variant 0x10101 must normalize to Captain / pl0100.");
    Check(SkillMasteryCatalog.ResolveKit(0x12000u) == HeroMasteryKit.Id &&
          SkillMasteryCatalog.ResolveKit(0x1190au) == HeroMasteryKit.Id &&
          SkillMasteryCatalog.ResolvePortraitKey(0x12000u, HeroMasteryKit.Id) == "pl1900",
        "Id Dragonform 0x12000 and story Id 0x1190a must normalize to Id / pl1900.");
    Check(SkillMasteryCatalog.ResolveKit(0x12801u) == HeroMasteryKit.Fraux &&
          SkillMasteryCatalog.ResolveKit(0x12400u) == HeroMasteryKit.Gallanza &&
          SkillMasteryCatalog.ResolveKit(0x12500u) == HeroMasteryKit.Maglielle &&
          SkillMasteryCatalog.ResolveKit(0x12600u) == HeroMasteryKit.Beatrix &&
          SkillMasteryCatalog.ResolveKit(0x12700u) == HeroMasteryKit.Eustace &&
          SkillMasteryCatalog.ResolveKit(0x12900u) == HeroMasteryKit.Fediel,
        "Endless Ragnarok 2.0.6 newcomers (Gallanza..Fediel + Fraux costume) did not resolve cleanly.");
    Check(SkillMasteryCatalog.ResolveKit(0x27600u) == HeroMasteryKit.Skyfarer &&
          SkillMasteryCatalog.ResolveKit(0x22000u) == HeroMasteryKit.Skyfarer &&
          SkillMasteryCatalog.ResolveKit(0u) == HeroMasteryKit.Skyfarer,
        "Modded playable bosses and unknown ObjectIds must map to Skyfarer fallback.");

    // 1c. CritOverflow HitParam+0xf0 attack-category post-cap multipliers (Charged/Finisher/Ranged/Link + 1200% clamp).
    {
        float charged = CritOverflow.ComputeNativePostCapMultiplier(1f, 0, 0f, 1_000_000, 0, CritOverflow.HitChargedAttackFlag, chargedDamageBonusPercent: 80f);
        float finisher = CritOverflow.ComputeNativePostCapMultiplier(1f, 0, 0f, 1_000_000, 0, CritOverflow.HitComboFinisherFlag, finisherDamageBonusPercent: 90f);
        float ranged = CritOverflow.ComputeNativePostCapMultiplier(1f, 0, 0f, 1_000_000, 0, CritOverflow.HitRangedAttackFlag, rangedDamageBonusPercent: 60f);
        float link = CritOverflow.ComputeNativePostCapMultiplier(1f, 0, 0f, 1_000_000, 0, CritOverflow.HitLinkAttackFlag, linkDamageBonusPercent: 75f);
        float comboAdd = CritOverflow.ComputeNativePostCapMultiplier(1f, 0, 0f, 1_000_000, 0,
            CritOverflow.HitChargedAttackFlag | CritOverflow.HitRangedAttackFlag,
            normalDamageBonusPercent: 40f, chargedDamageBonusPercent: 50f, rangedDamageBonusPercent: 30f);
        float clamped = CritOverflow.ComputeNativePostCapMultiplier(1f, 0, 0f, 1_000_000, 0,
            CritOverflow.HitSkillAttackFlag | CritOverflow.HitChargedAttackFlag | CritOverflow.HitRangedAttackFlag,
            skillDamageBonusPercent: 900f, chargedDamageBonusPercent: 600f, rangedDamageBonusPercent: 600f);
        Check(MathF.Abs(charged - 1.80f) < 0.001f && MathF.Abs(finisher - 1.90f) < 0.001f &&
              MathF.Abs(ranged - 1.60f) < 0.001f && MathF.Abs(link - 1.75f) < 0.001f &&
              MathF.Abs(comboAdd - 2.20f) < 0.001f &&
              MathF.Abs(clamped - (1f + CritOverflow.MaxCombinedTypeBonusPercent / 100f)) < 0.01f,
            $"CritOverflow attack-category post-cap math mismatch (chg={charged}, fin={finisher}, rng={ranged}, lnk={link}, combo={comboAdd}, clamp={clamped}).");
    }

    // 2. Direct Hero-Board MSP purchasing (2,250 / 5,250 / 10,500 MSP; 2-purchase visit cap for 1-2p, resets on next visit, insufficient MSP rejected).
    var walletGame = new FakeBridge
    {
        NativeMsp = 22_000,
        HasNativeMsp = true,
        PartyCount = 2,
        PartyMembers =
        [
            new(0, "Narmaya", Encounters.ArenaCenter, 1000, 100_000, 100_000, true, 0x11400u),
            new(1, "Fediel", Encounters.ArenaCenter + new System.Numerics.Vector3(2f, 0f, 0f), 1000, 100_000, 100_000, true, 0x12900u),
        ]
    };
    var loadout = new SkillMasteryLoadout();
    loadout.BeginVisit(2);
    var shop0 = loadout.BuildShopState(1, walletGame.Frame, 0, "", 0);
    var shop1 = loadout.BuildShopState(1, walletGame.Frame, 1, "", 0);
    Check(shop0.Offers.Length == 3 && shop0.Offers[0].Name == "Dual Blossom" && shop0.Offers[0].PriceMsp == 2_250L &&
          shop0.VisitPurchasesUsed == 0 && shop0.VisitPurchaseLimit == 2 &&
          shop1.Offers.Length == 3 && shop1.Offers[0].Name == "Duskstep Claws" && shop1.UsingRealMsp,
        "Historiath shop must switch directly to the selected party member's 3 coexisting hero-specific Masteries priced at 2,250 MSP with 2/visit limit for 2p.");
    Check(loadout.TryPurchaseStyle(0, 0, walletGame.Frame, walletGame, out _, out _) &&
          loadout.TryPurchaseStyle(0, 0, walletGame.Frame, walletGame, out _, out _) &&
          loadout.GetRank(0, SkillMasteryStyle.Insight) == 2 && walletGame.NativeMsp == 14_500L,
        $"Expected T1->T2 in visit 1 spending 7,500 MSP (rank={loadout.GetRank(0, SkillMasteryStyle.Insight)}, msp={walletGame.NativeMsp}).");
    // 3rd purchase in same 2p visit must be blocked by Visit Limit Reached.
    var limitedShop = loadout.BuildShopState(1, walletGame.Frame, 0, "", 0);
    bool thirdBlocked = !loadout.TryPurchaseStyle(0, 0, walletGame.Frame, walletGame, out var limMsg, out _);
    Check(limitedShop.VisitPurchasesUsed == 2 && limitedShop.VisitPurchaseLimit == 2 &&
          limitedShop.Offers.All(o => !o.CanInstall && o.BlockReason == "Visit Limit Reached") &&
          thirdBlocked && limMsg.Contains("Visit limit", StringComparison.OrdinalIgnoreCase) && walletGame.NativeMsp == 14_500L,
        $"Historiath 2p visit cap did not block 3rd purchase cleanly (msg='{limMsg}', msp={walletGame.NativeMsp}).");
    // Next visit resets counter -> finish T3 (10,500 MSP, 18,000 total) and test slot 1 T1 (2,250 MSP) + insufficient MSP rejection.
    loadout.BeginVisit(2);
    Check(loadout.TryPurchaseStyle(0, 0, walletGame.Frame, walletGame, out _, out _) &&
          loadout.GetRank(0, SkillMasteryStyle.Insight) == 3 && walletGame.NativeMsp == 4_000L,
        $"Expected T3 on visit 2 spending 10,500 MSP (rank={loadout.GetRank(0, SkillMasteryStyle.Insight)}, msp={walletGame.NativeMsp}).");
    Check(loadout.TryPurchaseStyle(1, 0, walletGame.Frame, walletGame, out _, out _) && walletGame.NativeMsp == 1_750L,
        "Slot 1 should independently purchase Tier I for 2,250 MSP.");
    loadout.BeginVisit(2);
    Check(!loadout.TryPurchaseStyle(1, 0, walletGame.Frame, walletGame, out var noMspMsg, out _) &&
          noMspMsg.Contains("MSP", StringComparison.OrdinalIgnoreCase) && walletGame.NativeMsp == 1_750L,
        $"Insufficient MSP purchase must be cleanly rejected (msg='{noMspMsg}', msp={walletGame.NativeMsp}).");

    // 3. Comprehensive Runtime Audit across ALL 29 Hero Kits (every kit activates real combat hooks, stays finite & within clamps).
    var enemyPos = Encounters.ArenaCenter + new System.Numerics.Vector3(3f, 0f, 0f);
    var farPos = Encounters.ArenaCenter + new System.Numerics.Vector3(12f, 0f, 0f);
    var mods = new PartyMemberRuntimeMods[4];
    FakeBridge MakeHeroArena(uint heroObjectId, string heroName, out LiveEnemy[] live, out ActorKey foeKey, long hp = 100_000, long maxHp = 100_000)
    {
        var g = new FakeBridge
        {
            NaturalKills = false,
            HoldBosses = true,
            Attack = 1000,
            PartyCount = 1,
            PartyMembers = [new(0, heroName, Encounters.ArenaCenter, 1000, hp, maxHp, true, heroObjectId)]
        };
        g.Spawn(1, 0x0500, enemyPos, 250, 100f, out _);
        Check(g.Spawn(1, 0x0500, enemyPos, 250, 100f, out foeKey) == SpawnStatus.Spawned, $"Arena mob failed for {heroName}.");
        g.SetActorHitPoints(foeKey, 50_000_000);
        live = [new LiveEnemy(foeKey, enemyPos)];
        return g;
    }

    foreach (var hero in SkillMasteryCatalog.Heroes)
    {
        var g = MakeHeroArena(hero.PrimaryObjectId, hero.Name, out var live, out var foeKey, hp: 50_000, maxHp: 100_000);
        var m = new SkillMasteryLoadout();
        m.SetMasteryRankSandbox(0, SkillMasteryStyle.Insight, 3);
        m.SetMasteryRankSandbox(0, SkillMasteryStyle.Essence, 3);
        m.SetMasteryRankSandbox(0, SkillMasteryStyle.Crux, 3);

        // Exercise movement, stationary ticks, all attack categories, damage taken, deaths, and SummonActive.
        for (int t = 1; t <= 40; t++)
        {
            var memberPos = t <= 16 ? Encounters.ArenaCenter : Encounters.ArenaCenter + new System.Numerics.Vector3((t - 16) * 0.5f, 0f, 0f);
            g.PartyMembers = [new(0, hero.Name, memberPos, 1000, 50_000, 100_000, true, hero.PrimaryObjectId)];
            g.SummonActive = t >= 30;
            CombatEvent[] evs = (t % 7) switch
            {
                0 => [new(0, CombatEventKind.Hit, memberPos, enemyPos, 40_000, false, 0u)],
                1 => [new(0, CombatEventKind.CritHit, memberPos, farPos, 50_000, true, CritOverflow.HitRangedAttackFlag)],
                2 => [new(0, CombatEventKind.Hit, memberPos, enemyPos, 60_000, true, CritOverflow.HitChargedAttackFlag)],
                3 => [new(0, CombatEventKind.Hit, memberPos, enemyPos, 65_000, true, CritOverflow.HitComboFinisherFlag)],
                4 => [new(0, CombatEventKind.SkillHit, memberPos, enemyPos, 90_000, true, CritOverflow.HitSkillAttackFlag)],
                5 => [new(0, CombatEventKind.Hit, memberPos, enemyPos, 80_000, true, CritOverflow.HitLinkAttackFlag)],
                _ => t % 14 == 6
                    ? [new(0, CombatEventKind.SbaHit, memberPos, enemyPos, 150_000, true, CritOverflow.HitSbaAttackFlag)]
                    : [new(0, CombatEventKind.Damaged, memberPos, memberPos, 18_000, false, 0u)],
            };
            DefeatedEnemy[] deaths = t == 25 ? [new DefeatedEnemy(0x0500, -1, enemyPos)] : [];
            m.ProcessCombatEvents(g, g.Frame, live, deaths, evs, t);
            Array.Clear(mods);
            m.PopulateMemberMods(g.Frame, mods, t);
            var mod = mods[0];
            Check(float.IsFinite(mod.DefBonus) && mod.DefBonus >= 0f && mod.DefCapCeiling <= 85f &&
                  mod.SkillCdrBonus is >= 0f and <= 75.01f &&
                  mod.SkillPostCapBonusPercent is >= 0f and <= 550.01f &&
                  mod.ChargedPostCapBonusPercent is >= 0f and <= 350.01f &&
                  mod.FinisherPostCapBonusPercent is >= 0f and <= 350.01f &&
                  mod.IncomingDamageReductionFraction is >= 0f and <= 0.801f,
                $"Safety clamp violation on {hero.Name} at tick {t}.");
        }
        var views = m.BuildPartyViews(g.Frame, 40);
        Check(views[0].HeroKit == hero.Kit && views[0].Masteries.Length == 3 && m.TotalTriggers >= 3,
            $"Hero kit {hero.Name} did not activate triggers across combat simulation (triggers={m.TotalTriggers}).");
    }

    // 3b. Targeted behavioral invariants (halved post-cap balance + Gallanza M1 #8114 / M2 spin multi-hit / M3 Encore #8116):
    // (a) Primary attack precedence (Narmaya Dual Blossom T1: Charged enters Moonbloom, NOT Windpetal; Shift activates Twin Blossom).
    {
        var g = MakeHeroArena(0x11400u, "Narmaya", out var live, out _);
        var m = new SkillMasteryLoadout();
        m.SetMasteryRankSandbox(0, SkillMasteryStyle.Insight, 3);
        m.ProcessCombatEvents(g, g.Frame, live, [], [new(0, CombatEventKind.Hit, Encounters.ArenaCenter, enemyPos, 50_000, false, CritOverflow.HitChargedAttackFlag)], 10);
        Array.Clear(mods);
        m.PopulateMemberMods(g.Frame, mods, 11);
        Check(mods[0].ChargedPostCapBonusPercent >= 27f && mods[0].ChargedPostCapBonusPercent <= 30f && mods[0].NormalPostCapBonusPercent == 0f,
            $"Narmaya Charged hit misclassified or not halved (chg={mods[0].ChargedPostCapBonusPercent}, nrm={mods[0].NormalPostCapBonusPercent}).");
        // Shift to Windpetal -> Twin Blossom activates BOTH forms!
        m.ProcessCombatEvents(g, g.Frame, live, [], [new(0, CombatEventKind.Hit, Encounters.ArenaCenter, enemyPos, 50_000, false, CritOverflow.HitComboFinisherFlag)], 15);
        Array.Clear(mods);
        m.PopulateMemberMods(g.Frame, mods, 16);
        Check(mods[0].ChargedPostCapBonusPercent >= 27f && mods[0].FinisherPostCapBonusPercent >= 21f && mods[0].CritDamageBonus >= 14f,
            $"Narmaya Twin Blossom did not combine both forms cleanly (chg={mods[0].ChargedPostCapBonusPercent}, fin={mods[0].FinisherPostCapBonusPercent}, cdmg={mods[0].CritDamageBonus}).");
    }
    // (b) Maglielle Insight T1 activates Encore Waltz at 100 Tempo + Maglielle Essence T1 standalone fallback without Insight.
    {
        var g = MakeHeroArena(0x12500u, "Maglielle", out var live, out _);
        var m = new SkillMasteryLoadout();
        m.SetMasteryRankSandbox(0, SkillMasteryStyle.Insight, 1);
        for (int i = 0; i < 5; i++)
            m.ProcessCombatEvents(g, g.Frame, live, [], [new(0, CombatEventKind.Hit, Encounters.ArenaCenter, enemyPos, 40_000, false, CritOverflow.HitComboFinisherFlag)], 10 + i * 2);
        Array.Clear(mods);
        m.PopulateMemberMods(g.Frame, mods, 21);
        Check(mods[0].FinisherPostCapBonusPercent >= 27f && mods[0].CritDamageBonus >= 14f,
            $"Maglielle Insight T1 did not activate Encore Waltz at 100 Tempo (fin={mods[0].FinisherPostCapBonusPercent}, cdmg={mods[0].CritDamageBonus}).");

        var mEssOnly = new SkillMasteryLoadout();
        mEssOnly.SetMasteryRankSandbox(0, SkillMasteryStyle.Essence, 1);
        mEssOnly.ProcessCombatEvents(g, g.Frame, live, [], [new(0, CombatEventKind.SkillHit, Encounters.ArenaCenter, enemyPos, 40_000, false, CritOverflow.HitSkillAttackFlag)], 10);
        Array.Clear(mods);
        mEssOnly.PopulateMemberMods(g.Frame, mods, 11);
        Check(mods[0].SbaGainBonus >= 24f,
            $"Maglielle Essence T1 standalone SBA Gain fallback did not trigger without Insight (sbaGain={mods[0].SbaGainBonus}).");
    }
    // (c) Halved capstone replacement math: Percival Cinder Forge T3 at 8 stacks grants 110% (replaces 8*10%=80%, NOT 190%).
    {
        var g = MakeHeroArena(0x11000u, "Percival", out var live, out _);
        var m = new SkillMasteryLoadout();
        m.SetMasteryRankSandbox(0, SkillMasteryStyle.Essence, 3);
        for (int i = 0; i < 8; i++)
            m.ProcessCombatEvents(g, g.Frame, live, [], [new(0, CombatEventKind.Hit, Encounters.ArenaCenter, enemyPos, 40_000, false, CritOverflow.HitChargedAttackFlag)], 10 + i);
        Array.Clear(mods);
        m.PopulateMemberMods(g.Frame, mods, 19);
        Check(MathF.Abs(mods[0].SkillPostCapBonusPercent - 110f) < 0.5f,
            $"Percival Cinder Forge T3 capstone must replace per-stack bonus at halved 110% (got {mods[0].SkillPostCapBonusPercent}).");
    }
    // (c2) Gallanza full bespoke rework: M1 em2000 #8114 Spearquake, M2 rapid multi-hit spin (ZERO charged attacks!), M3 custom Encore 1-8 -> em2000 #8116 Cataclysm (ZERO native Wild Showman 114 write!).
    {
        var g = MakeHeroArena(0x12400u, "Gallanza", out var live, out _, hp: 70_000, maxHp: 100_000);
        g.SupportsNativePlayerStatuses = true;
        var m = new SkillMasteryLoadout();
        m.SetMasteryRankSandbox(0, SkillMasteryStyle.Insight, 3);
        m.SetMasteryRankSandbox(0, SkillMasteryStyle.Essence, 3);
        m.SetMasteryRankSandbox(0, SkillMasteryStyle.Crux, 3);

        int t = 1;
        // 12 rapid normal/spin hits (NO charged attacks!) -> hits 10 Bloodfury -> #8114 Spearquake + Rampage, AND hits 12 spin hits -> Torque 1/4 + heal + DMG Cut!
        for (int i = 0; i < 12; i++)
            m.ProcessCombatEvents(g, g.Frame, live, [], [new(0, CombatEventKind.Hit, Encounters.ArenaCenter, enemyPos, 45_000, false, 0u)], t++);
        for (int k = 0; k < 4; k++) m.ProcessCombatEvents(g, g.Frame, live, [], [], t++);
        m.SyncNativeStatuses(g, g.Frame, t);
        var galCustom1 = m.BuildCustomMasteryStatuses(g.Frame, t);
        Check(g.SpellEffects.Any(e => e.Spell == MarkerKind.MasteryGallanzaSpearSurge),
            "Gallanza M1 (Silverblood Rampage) did not fire em2000 #8114 (MasteryGallanzaSpearSurge) at 10 Bloodfury.");
        Check(galCustom1.Any(s => s.Name == "Rampage") && galCustom1.Any(s => s.Name == "Torque" && s.Stacks >= 1 && s.MaxStacks == 4),
            "Gallanza M1 Rampage & M2 Torque custom statuses did not activate from rapid multi-hit spin.");
        Check(g.UniquePartyStatusCalls.Count == 0,
            "Gallanza Masteries MUST NEVER write native Wild Showman (114) or any native mspl* ExStatus!");

        // Continue rapid spin hits (36 more hits) -> Torque reaches 4/4 and fires M2 Relentless Vortex seismic tremor without a single Charged Attack!
        for (int i = 0; i < 36; i++)
            m.ProcessCombatEvents(g, g.Frame, live, [], [new(0, CombatEventKind.Hit, Encounters.ArenaCenter, enemyPos, 45_000, false, 0u)], t++);
        // Combo Finisher at 4 Torque -> ignites 6s Overrev!
        m.ProcessCombatEvents(g, g.Frame, live, [], [new(0, CombatEventKind.Hit, Encounters.ArenaCenter, enemyPos, 60_000, true, CritOverflow.HitComboFinisherFlag)], t++);
        Array.Clear(mods);
        m.PopulateMemberMods(g.Frame, mods, t);
        var galCustom2 = m.BuildCustomMasteryStatuses(g.Frame, t);
        Check(galCustom2.Any(s => s.Name == "Overrev") && mods[0].CritRateBonus >= 29f && mods[0].SkillCapBonus >= 24f,
            $"Gallanza M2 Overrev did not ignite on Finisher at 4 Torque (crit={mods[0].CritRateBonus}, cap={mods[0].SkillCapBonus}).");

        // Verify M3 Curtain Call harder-stacking Encore 1..8 -> Skill hit at 8 Encore triggers em2000 #8116 Cataclysm + 5% Summon Gauge!
        var mCrux = new SkillMasteryLoadout();
        mCrux.SetMasteryRankSandbox(0, SkillMasteryStyle.Crux, 3);
        var gCrux = MakeHeroArena(0x12400u, "Gallanza", out var liveC, out _);
        gCrux.SupportsNativePlayerStatuses = true;
        int tc = 1;
        // 8 paced Skill hits spaced >= 1.2s (13 ticks) build Encore 1..7, then 8th Skill at Encore 7->8 (or 8 -> Cataclysm on next Skill).
        for (int i = 0; i < 8; i++)
        {
            mCrux.ProcessCombatEvents(gCrux, gCrux.Frame, liveC, [], [new(0, CombatEventKind.SkillHit, Encounters.ArenaCenter, enemyPos, 70_000, true, CritOverflow.HitSkillAttackFlag)], tc);
            tc += 14;
        }
        var preCatCustom = mCrux.BuildCustomMasteryStatuses(gCrux.Frame, tc);
        Array.Clear(mods);
        mCrux.PopulateMemberMods(gCrux.Frame, mods, tc);
        Check(preCatCustom.Any(s => s.Name == "Encore" && s.Stacks == 8 && s.MaxStacks == 8) &&
              MathF.Abs(mods[0].SkillPostCapBonusPercent - 105f) < 0.5f,
            $"Gallanza M3 Encore 8/8 must show custom Encore 8/8 and halved +105% Skill DMG capstone (got {mods[0].SkillPostCapBonusPercent}).");
        // Next Skill spends all 8 Encore -> spawns MasteryGallanzaCataclysm (#8116) with +3 tick impact delay + 5% Summon Gauge!
        int dmgBeforeCat = gCrux.DamageCalls;
        mCrux.ProcessCombatEvents(gCrux, gCrux.Frame, liveC, [], [new(0, CombatEventKind.SkillHit, Encounters.ArenaCenter, enemyPos, 80_000, true, CritOverflow.HitSkillAttackFlag)], tc);
        Check(gCrux.SpellEffects.Any(e => e.Spell == MarkerKind.MasteryGallanzaCataclysm) &&
              gCrux.SummonGaugeBonusAdded >= 0.049f && gCrux.DamageCalls == dmgBeforeCat,
            "Gallanza M3 Cataclysm (#8116) must spawn immediately with +5% Summon Gauge and wait +0.3s (3 ticks) before dealing damage.");
        mCrux.ProcessCombatEvents(gCrux, gCrux.Frame, liveC, [], [], tc + 2);
        Check(gCrux.DamageCalls == dmgBeforeCat, "Gallanza M3 Cataclysm (#8116) damaged prematurely at +2 ticks.");
        mCrux.ProcessCombatEvents(gCrux, gCrux.Frame, liveC, [], [], tc + 3);
        mCrux.SyncNativeStatuses(gCrux, gCrux.Frame, tc + 3);
        Check(gCrux.DamageCalls > dmgBeforeCat && gCrux.UniquePartyStatusCalls.Count == 0,
            "Gallanza M3 Cataclysm (#8116) must detonate on exact +3 tick with ZERO native Wild Showman (114) writes.");
    }
    // (d) Cross-slot party auras: Katalina Crux T3 Emerald Frost splashes on ally Skill hit & Cagliostro Crux T2/T3 party aura + Green Potion.
    {
        var g = new FakeBridge
        {
            NaturalKills = false,
            HoldBosses = true,
            Attack = 1000,
            PartyCount = 2,
            PartyMembers =
            [
                new(0, "Katalina", Encounters.ArenaCenter, 1000, 95_000, 100_000, true, 0x10200u),
                new(1, "Cagliostro", Encounters.ArenaCenter + new System.Numerics.Vector3(2f, 0f, 0f), 1000, 95_000, 100_000, true, 0x11800u),
            ]
        };
        g.Spawn(1, 0x0500, enemyPos, 250, 100f, out _);
        Check(g.Spawn(1, 0x0500, enemyPos, 250, 100f, out var k) == SpawnStatus.Spawned, "Party aura mob failed.");
        g.SetActorHitPoints(k, 50_000_000);
        LiveEnemy[] live = [new(k, enemyPos)];
        var m = new SkillMasteryLoadout();
        m.SetMasteryRankSandbox(0, SkillMasteryStyle.Crux, 3);
        m.SetMasteryRankSandbox(1, SkillMasteryStyle.Crux, 3);
        for (int i = 0; i < 5; i++)
            m.ProcessCombatEvents(g, g.Frame, live, [], [new(0, CombatEventKind.SkillHit, Encounters.ArenaCenter, enemyPos, 60_000, false, CritOverflow.HitSkillAttackFlag)], 10 + i);
        // Ally (slot 1 Cagliostro) lands Skill -> triggers Katalina's Emerald Frost splash & Cagliostro's Charged synthesizes 1 Green Potion!
        m.ProcessCombatEvents(g, g.Frame, live, [],
        [
            new(1, CombatEventKind.SkillHit, Encounters.ArenaCenter, enemyPos, 60_000, false, CritOverflow.HitSkillAttackFlag),
            new(1, CombatEventKind.Hit, Encounters.ArenaCenter, enemyPos, 60_000, false, CritOverflow.HitChargedAttackFlag),
        ], 20);
        m.ProcessCombatEvents(g, g.Frame, live, [], [], 22);
        Array.Clear(mods);
        m.PopulateMemberMods(g.Frame, mods, 22);
        Check(g.DamageCalls >= 1 && g.GreenPotionsGranted == 1 &&
              mods[0].CritRateBonus >= 24f && mods[1].IncomingDamageReductionFraction >= 0.17f && mods[0].SkillCdrBonus >= 29f,
            $"Cross-slot party aura check failed (dmg={g.DamageCalls}, pot={g.GreenPotionsGranted}, p0Crit={mods[0].CritRateBonus}, p1DR={mods[1].IncomingDamageReductionFraction}, p0Cdr={mods[0].SkillCdrBonus}).");
    }

    // 4. End-to-end RunDirector staggered Historiath spawn (3:00, zero collision with Sierokarte at 2:00!), proximity open,
    // real MSP deduction across T1 -> T2 -> T3 in ONE visit (no lockout), & clean retire.
    using var dir = new TestDirectory();
    var runGame = new FakeBridge
    {
        HasPhysicalSierokarte = true,
        HasPhysicalHistoriath = true,
        CanDamage = false,
        NaturalKills = false,
        NativeRupies = 66_000_000,
        NativeMsp = 50_000,
        HasNativeMsp = true,
        PartyCount = 1,
        PartyMembers = [new(0, "Seofon", Encounters.ArenaCenter, 1000, 100_000, 100_000, true, 0x12200u)]
    };
    var director = new RunDirector(dir.Path, new SurvivorSettings(600, 8, 1, 9, UseNativeConfluxUi: false), _ => { });
    HudState histHud = AdvanceUntil(director, runGame, h =>
    {
        if (h.Cards.Length > 0) Step(director, runGame, new HudCommand(h.OfferId, HudAction.Select, 0), showUi: true);
        if (h.SierokartePresent && h.HistoriathPresent)
            throw new InvalidOperationException("Sierokarte (2:00) and Historiath (3:00) overlapped!");
        return h.HistoriathPresent && runGame.HistoriathSpawned >= 1;
    }, showUi: true, maxSteps: 5000);
    Check(histHud.ActiveSeconds >= 179.5 && histHud.HistoriathRemainingSeconds is > 25f and <= 30.1f &&
          histHud.HistoriathCutInId >= 1 && runGame.ActiveHistoriathPosition is not null,
        $"Historiath did not spawn at 3:00 with 30s stay + cut-in (t={histHud.ActiveSeconds:F1}, rem={histHud.HistoriathRemainingSeconds:F1}).");
    runGame.PlayerPosition = runGame.ActiveHistoriathPosition!.Value;
    var opened = AdvanceUntil(director, runGame, h => h.ActiveMasteryShop is not null, showUi: true, maxSteps: 20);
    Check(runGame.Paused && opened.ActiveMasteryShop!.Offers.Length == 3 && opened.ActiveMasteryShop.UsingRealMsp &&
          opened.ActiveMasteryShop.Offers[0].Name == "Bladebound Echo",
        "Approaching Historiath did not open paused MSP Hero Mastery Atelier for Seofon.");
    long mspBefore = runGame.NativeMsp;
    long rupiesBefore = runGame.NativeRupies;
    var b1 = Step(director, runGame, new HudCommand(opened.ActiveMasteryShop!.ShopId, HudAction.BuyMastery, 0), showUi: true);
    var b2 = Step(director, runGame, new HudCommand(b1.ActiveMasteryShop!.ShopId, HudAction.BuyMastery, 0), showUi: true);
    var b3 = Step(director, runGame, new HudCommand(b2.ActiveMasteryShop!.ShopId, HudAction.BuyMastery, 0), showUi: true);
    Check(runGame.NativeMsp == mspBefore - 7_500L && runGame.NativeRupies == rupiesBefore &&
          b3.ActiveMasteryShop!.Party[0].TotalRank == 2 && b3.ActiveMasteryShop.Offers[0].CurrentRank == 2 &&
          b3.ActiveMasteryShop.VisitPurchasesUsed == 2 && b3.ActiveMasteryShop.VisitPurchaseLimit == 2 &&
          b3.ActiveMasteryShop.Offers[0].BlockReason == "Visit Limit Reached",
        $"Solo Historiath visit must deduct 7,500 MSP (2,250+5,250) and block 3rd buy at 2/2 limit (msp={runGame.NativeMsp}, rupies={runGame.NativeRupies}, rank={b3.ActiveMasteryShop!.Offers[0].CurrentRank}, used={b3.ActiveMasteryShop.VisitPurchasesUsed}/{b3.ActiveMasteryShop.VisitPurchaseLimit}).");
    var closed = Step(director, runGame, new HudCommand(b3.ActiveMasteryShop!.ShopId, HudAction.CloseMasteryShop, 0), showUi: true);
    Check(closed.ActiveMasteryShop is null && !runGame.Paused && runGame.HistoriathRetired >= 1,
        "Closing Historiath's Atelier did not unpause and retire the NPC cleanly.");
    director.Release(runGame);

    // 5. F5 Training Sandbox hero-aware 3 Masteries + FREE MSP shop + SetMasteryRank (Style 0..2) + Charged/Finisher/Link synthetic events.
    using var sDir = new TestDirectory();
    var sGame = new FakeBridge
    {
        InQuest = false,
        IsTraining = true,
        HasPhysicalHistoriath = true,
        NativeMsp = 50_000,
        HasNativeMsp = true,
        PartyCount = 1,
        PartyMembers = [new(0, "Katalina", new System.Numerics.Vector3(2f, 12.5f, 12f), 1000, 100_000, 100_000, true, 0x10200u)],
        PlayerPosition = new System.Numerics.Vector3(2f, 12.5f, 12f),
        TrainingDummyPosition = new System.Numerics.Vector3(4f, 12.5f, 16f),
    };
    var sDirector = new RunDirector(sDir.Path, new SurvivorSettings(1800, 300, 12, 11), _ => { });
    HudState TickS(TrainingCommand? tc = null, HudCommand? hc = null)
    {
        sGame.Advance();
        return sDirector.Tick(sGame, 0.1, hc, upgradeUiAvailable: true, trainingCommand: tc);
    }
    TickS(new TrainingCommand(TrainingCommandKind.Enable));
    var afterSet = TickS(new TrainingCommand(TrainingCommandKind.SetMasteryRank, 0, (int)SkillMasteryStyle.Insight, 3));
    Check(afterSet.PartyMasteries![0].HeroKit == HeroMasteryKit.Katalina &&
          afterSet.PartyMasteries[0].EquippedCount == 1 &&
          afterSet.PartyMasteries[0].Masteries[0].Rank == 3 &&
          afterSet.PartyMasteries[0].Masteries[0].Name == "Glacial Pactkeeper",
        "Sandbox SetMasteryRank did not awaken Katalina Glacial Pactkeeper Tier III.");
    // Trigger 4 synthetic Finisher events (0x20) via ParamC bitmask -> fills Pactfire Gauge to 100 and awakens Frostbound Vow!
    for (int i = 0; i < 4; i++)
        TickS(new TrainingCommand(TrainingCommandKind.SimCombatEvent, 0, (int)CombatEventKind.Hit, (int)CritOverflow.HitComboFinisherFlag));
    var afterFin = TickS();
    Check(afterFin.PartyMasteries![0].Masteries[0].TriggerCount >= 1 && sGame.LastMemberMods[0].SkillPostCapBonusPercent >= 27f &&
          afterFin.CustomMasteryStatuses is not null && afterFin.CustomMasteryStatuses.Any(s => s.Name == "Frostbound Vow"),
        $"Sandbox synthetic Finisher events did not awaken Katalina Frostbound Vow (triggers={afterFin.PartyMasteries[0].Masteries[0].TriggerCount}, skill={sGame.LastMemberMods[0].SkillPostCapBonusPercent}).");
    var sumH = TickS(new TrainingCommand(TrainingCommandKind.SummonHistoriath));
    Check(sumH.HistoriathPresent && sGame.HistoriathSpawned >= 1 && sGame.ActiveHistoriathPosition is not null,
        "Sandbox SummonHistoriath did not spawn 3D Historiath.");
    sGame.PlayerPosition = sGame.ActiveHistoriathPosition!.Value;
    var sShop = TickS();
    if (sShop.ActiveMasteryShop is null) sShop = TickS();
    Check(sShop.ActiveMasteryShop is { UsingRealMsp: false, VisitPurchaseLimit: 0 } && sShop.ActiveMasteryShop.Offers.All(o => o.PriceMsp == 0),
        "Sandbox Historiath Atelier must offer all Hero Masteries for 0 MSP (FREE) and unlimited purchases.");
    long sMspBefore = sGame.NativeMsp;
    // Buy 4 upgrades in a single Sandbox visit (exceeds solo 2/visit cap) -> must stay unlimited and spend 0 MSP.
    var sb1 = TickS(hc: new HudCommand(sShop.ActiveMasteryShop!.ShopId, HudAction.BuyMastery, 1));
    var sb2 = TickS(hc: new HudCommand(sb1.ActiveMasteryShop!.ShopId, HudAction.BuyMastery, 1));
    var sb3 = TickS(hc: new HudCommand(sb2.ActiveMasteryShop!.ShopId, HudAction.BuyMastery, 1));
    var sb4 = TickS(hc: new HudCommand(sb3.ActiveMasteryShop!.ShopId, HudAction.BuyMastery, 2));
    Check(sb4.ActiveMasteryShop!.Party[0].Masteries[1].Rank == 3 && sb4.ActiveMasteryShop.Party[0].Masteries[2].Rank == 1,
        "Sandbox Historiath Atelier enforced a visit purchase limit instead of staying unlimited.");
    TickS(hc: new HudCommand(sb4.ActiveMasteryShop!.ShopId, HudAction.CloseMasteryShop, 0));
    Check(sGame.NativeMsp == sMspBefore, "Sandbox Mastery purchase must NEVER spend real MSP.");
    var clearedM = TickS(new TrainingCommand(TrainingCommandKind.ClearMasteries, 0));
    Check(clearedM.PartyMasteries![0].EquippedCount == 0, "Sandbox ClearMasteries did not clear slot 0 Masteries.");
    sDirector.Release(sGame);
}

static void VfxPositioningMasteryParityAndShopVisitLimits()
{
    // Load the real compiled mod assembly (gbfr.chaos.survivors.dll) so we invoke the real PE-verified
    // NativeBridge.ResolveEstSpawnTransform, TryMapRuneSkillVfx, and TryMapMasterySkillVfx directly!
    string modDllPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "bin", "Release", "net9.0", "gbfr.chaos.survivors.dll"));
    Check(File.Exists(modDllPath), $"Built mod DLL not found at '{modDllPath}'. Build gbfr.chaos.survivors Release first.");
    var modAsm = System.Reflection.Assembly.LoadFrom(modDllPath);
    const System.Reflection.BindingFlags AnyStatic = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
    var nativeBridgeType = modAsm.GetType("ChaosSurvivors.NativeBridge", throwOnError: true)!;
    var modMarkerKindType = modAsm.GetType("ChaosSurvivors.MarkerKind", throwOnError: true)!;
    var resolveXformMi = nativeBridgeType.GetMethod("ResolveEstSpawnTransform", AnyStatic)
        ?? throw new InvalidOperationException("NativeBridge.ResolveEstSpawnTransform missing.");
    var tryMapRuneMi = nativeBridgeType.GetMethod("TryMapRuneSkillVfx", AnyStatic)
        ?? throw new InvalidOperationException("NativeBridge.TryMapRuneSkillVfx missing.");
    var tryMapMasteryMi = nativeBridgeType.GetMethod("TryMapMasterySkillVfx", AnyStatic)
        ?? throw new InvalidOperationException("NativeBridge.TryMapMasterySkillVfx missing.");

    (System.Numerics.Vector3 AnchorPos, int AttachCount, bool AttachNode, System.Numerics.Vector3 MatTranslation) InvokeResolveXform(bool attachToAnchor, System.Numerics.Vector3 pos) =>
        ((System.Numerics.Vector3, int, bool, System.Numerics.Vector3))resolveXformMi.Invoke(null, [attachToAnchor, pos])!;

    bool InvokeTryMapVfx(System.Reflection.MethodInfo mi, MarkerKind kind, out uint bankId, out int estId, out double life)
    {
        object?[] args = [Enum.Parse(modMarkerKindType, kind.ToString()), 0u, 0, 0.0];
        bool ok = (bool)mi.Invoke(null, args)!;
        bankId = (uint)args[1]!;
        estId = (int)args[2]!;
        life = (double)args[3]!;
        return ok;
    }

    // 1. PE-verified VFX Visibility & Positioning Guard (SpawnEstVfx 0x1420c6e90 -> SpawnEstVfx_inner 0x1420c7050 ->
    //    AttachTarget_IsValid 0x1432fd030 -> Effect::Init 0x143300e90 -> Emitter_UpdateAttachMat 0x142389050 -> Render):
    //    Passing param+0x98=0 leaves attachMode==3 with null handle, so AttachTarget_IsValid returns 0 and ALL VFX vanish!
    //    BOTH modes MUST attach to a real live Ete00c node (AttachCount==1, AttachNode==true):
    //    - Mode A (attachToAnchor=false): static/mixed ESTs & F6 debug -> Ete00c at origin (0,0,0), mat[12..14]=worldPos -> exact 1*worldPos for BOTH jointId==-2 and jointId>=-1!
    //    - Mode B (attachToAnchor=true): moving WorldSphere (#5211/#5210, 100% jointId==-1) -> Ete00c at trackedPos, mat[12..14]=(0,0,0) -> exact 1*trackedPos!
    var site = new System.Numerics.Vector3(14.5f, 2.25f, -18.75f);
    var tracked = new System.Numerics.Vector3(21.0f, 3.0f, -9.5f);
    var modeA = InvokeResolveXform(attachToAnchor: false, site);
    Check(modeA.AnchorPos == System.Numerics.Vector3.Zero && modeA.AttachCount == 1 && modeA.AttachNode && modeA.MatTranslation == site,
        $"Mode A (origin-anchored static/mixed VFX) transform violated PE rule: {modeA}.");
    var modeB = InvokeResolveXform(attachToAnchor: true, site);
    Check(modeB.AnchorPos == site && modeB.AttachCount == 1 && modeB.AttachNode && modeB.MatTranslation == System.Numerics.Vector3.Zero,
        $"Mode B (tracked attached anchor) transform violated PE rule: {modeB}.");
    static System.Numerics.Vector3 SimulateNativeRenderPos(
        (System.Numerics.Vector3 AnchorPos, int AttachCount, bool AttachNode, System.Numerics.Vector3 MatTranslation) xform,
        int recordJointId,
        System.Numerics.Vector3 liveAnchorPos)
    {
        // AttachTarget_IsValid (0x1432fd030) MUST be true (AttachCount > 0 && AttachNode), else zero particles render!
        Check(xform.AttachCount > 0 && xform.AttachNode, "EST spawn without live attachNode causes AttachTarget_IsValid==0 (100% invisible VFX)!");
        bool emitterUsesBone = recordJointId >= -1;
        return xform.MatTranslation + (emitterUsesBone ? liveAnchorPos : System.Numerics.Vector3.Zero);
    }
    Check(SimulateNativeRenderPos(modeA, recordJointId: -1, liveAnchorPos: modeA.AnchorPos) == site &&
          SimulateNativeRenderPos(modeA, recordJointId: 0, liveAnchorPos: modeA.AnchorPos) == site &&
          SimulateNativeRenderPos(modeA, recordJointId: -2, liveAnchorPos: modeA.AnchorPos) == site,
        "Mode A must place jointId >= -1, jointId == 0, AND jointId == -2 records visibly at exact 1 * worldPos.");
    Check(SimulateNativeRenderPos(modeB, recordJointId: -1, liveAnchorPos: modeB.AnchorPos) == site &&
          SimulateNativeRenderPos(modeB, recordJointId: -1, liveAnchorPos: tracked) == tracked,
        "Mode B must follow tracked node position visibly at exact 1 * trackedPos with zero initial double-translation.");

    // 2. All 23 Dedicated Mastery VFX: Hero + Boss + Summon + Core #52 diversity, zero overlap with Attack Spells & 13 Runes, labels & delays verified.
    MarkerKind[] allMasteryMarkers =
    [
        MarkerKind.MasterySakuraFlash, MarkerKind.MasteryCrescentRend,
        MarkerKind.MasteryAlchemyCollapse, MarkerKind.MasteryOuroborosSigil,
        MarkerKind.MasterySpiritTempest, MarkerKind.MasteryAstralEdge,
        MarkerKind.MasteryCrimsonFlare, MarkerKind.MasteryInfernoLances,
        MarkerKind.MasteryParadiseJudgment, MarkerKind.MasteryOrbitalVoid,
        MarkerKind.MasteryPlasmaSurge, MarkerKind.MasteryAetherBarrage,
        MarkerKind.MasteryChaosLegion, MarkerKind.MasteryAbyssalKarma,
        MarkerKind.MasteryGlacialHowl, MarkerKind.MasteryFrostFang,
        MarkerKind.MasteryGallanzaSpearSurge, MarkerKind.MasteryGallanzaCataclysm,
        MarkerKind.MasteryGallanzaSpinTremor, MarkerKind.MasteryCoreShockBlast,
        MarkerKind.MasteryEustaceThunderBurst, MarkerKind.MasteryEugenDemolition,
        MarkerKind.MasteryEugenCausticHaze,
        MarkerKind.MasterySiegfriedRockBurst, MarkerKind.MasterySiegfriedWyrmCleave, MarkerKind.MasterySiegfriedEbonQuake,
        MarkerKind.MasteryKatalinaFrostSlash, MarkerKind.MasteryKatalinaGlacialBurst,
        MarkerKind.MasteryRackamOverpressure, MarkerKind.MasteryRackamPiercingRound, MarkerKind.MasteryRackamPowderkeg,
        MarkerKind.MasteryIoStarlightPulse, MarkerKind.MasteryIoFlameBurst, MarkerKind.MasteryIoStormBolt,
        MarkerKind.MasteryIoPrismaticVortex, MarkerKind.MasteryIoCelestialNova,
    ];
    // Io's own Masteries reuse two of Io's real skill effects that the Io Runes also show (Explosion #5023, Lightning #5010).
    var heroOwnRuneShares = new HashSet<(uint Bank, int Est)> { (0x10400u, 5023), (0x10400u, 5010) };
    var attackSpellPairs = new HashSet<(uint Bank, int Est)>
    {
        (0x28000u, 5500), (0x28000u, 5520),
        (0x10d4a00u, 11), (0x10d4a00u, 12), (0x10d4a00u, 100), (0x10d4a00u, 101),
        (0x28300u, 5210), (0x28300u, 5211), (0x28300u, 5216), (0x28300u, 5217),
    };
    for (int cb = 0x8c; cb <= 0x9d; cb++) attackSpellPairs.Add((0x7c0000u, cb));
    var runePairs = new HashSet<(uint Bank, int Est)>();
    var runeBanks = new HashSet<uint>();
    foreach (var id in Enum.GetValues<RuneId>())
    {
        var rm = RuneCatalog.VfxMarkerFor(id);
        Check(InvokeTryMapVfx(tryMapRuneMi, rm, out uint rBank, out int rEst, out _), $"Missing TryMapRuneSkillVfx for {rm}.");
        runePairs.Add((rBank, rEst));
        runeBanks.Add(rBank);
    }
    var masteryPairs = new HashSet<(uint Bank, int Est)>();
    var masteryHeroBanks = new HashSet<uint>();
    var masteryBossBanks = new HashSet<uint>();
    var masterySummonBanks = new HashSet<uint>();
    foreach (var mk in allMasteryMarkers)
    {
        Check(InvokeTryMapVfx(tryMapMasteryMi, mk, out uint bankId, out int estId, out double life) && life >= 1.5,
            $"Missing or invalid TryMapMasterySkillVfx mapping for {mk}.");
        Check(masteryPairs.Add((bankId, estId)), $"Duplicate Mastery VFX mapping ({bankId:x} #{estId}) on {mk}.");
        Check(!attackSpellPairs.Contains((bankId, estId)), $"Mastery VFX {mk} overlapped Attack Spell EST (0x{bankId:x} #{estId}).");
        Check(!runePairs.Contains((bankId, estId)) || heroOwnRuneShares.Contains((bankId, estId)),
            $"Mastery VFX {mk} overlapped Rune EST (0x{bankId:x} #{estId}).");
        Check(!runeBanks.Contains(bankId) || bankId == 0x10400u,
            $"Mastery VFX {mk} used a Rune-only bank (0x{bankId:x}).");
        int delay = SpellScheduler.ImpactDelayTicks(mk, 2);
        Check(delay is 1 or 2 or 3, $"Unexpected ImpactDelayTicks for {mk}: {delay}.");
        if (mk == MarkerKind.MasteryGallanzaSpearSurge) Check(bankId == 0x22000u && estId == 8114 && delay == 2, "Gallanza #8114 mapping mismatch.");
        if (mk == MarkerKind.MasteryGallanzaCataclysm) Check(bankId == 0x22000u && estId == 8116 && delay == 3, "Gallanza #8116 mapping mismatch.");
        if (mk == MarkerKind.MasteryGallanzaSpinTremor) Check(bankId == 0x12400u && estId == 1100 && delay == 2, "Gallanza pl2400 #1100 mapping mismatch.");
        if (mk == MarkerKind.MasteryCoreShockBlast) Check(bankId == 0x7c0000u && estId == 52 && delay == 1, "Core #52 mapping mismatch.");
        if (mk == MarkerKind.MasteryEustaceThunderBurst) Check(bankId == 0x12700u && estId == 5632 && delay == 1, "Eustace pl2700 #5632 mapping mismatch.");
        if (mk == MarkerKind.MasteryEugenDemolition) Check(bankId == 0x10500u && estId == 3100 && delay == 2, "Eugen pl0500 #3100 mapping mismatch.");
        if (mk == MarkerKind.MasteryEugenCausticHaze) Check(bankId == 0x10500u && estId == 5710 && delay == 1, "Eugen pl0500 #5710 mapping mismatch.");
        var bankEntry = VfxCatalog.All.FirstOrDefault(b => b.ObjectId == bankId);
        Check(bankEntry is not null && !string.IsNullOrEmpty(VfxCatalog.KnownLabel(bankEntry.BankCode, estId)),
            $"Missing VfxCatalog bank or KnownLabel for Mastery VFX {mk} (0x{bankId:x} #{estId}).");
        if ((bankId & 0xFFFF0000u) == 0x00010000u) masteryHeroBanks.Add(bankId);
        else if ((bankId & 0xFFFF0000u) == 0x00020000u) masteryBossBanks.Add(bankId);
        else if ((bankId & 0xFFFF0000u) == 0x010d0000u) masterySummonBanks.Add(bankId);
    }
    Check(masteryHeroBanks.Count == 9 && masteryBossBanks.Count == 6 && masterySummonBanks.Count == 2,
        $"Expected 9 Hero + 6 Boss + 2 Summon Mastery VFX banks, got {masteryHeroBanks.Count}/{masteryBossBanks.Count}/{masterySummonBanks.Count}.");

    // 3. Halved (0.50x) Mastery Active Damage Balance (scales cleanly with Progression + Build, safely clamped) + live Mastery* VFX dispatch.
    Check(Math.Abs(SkillMasteryLoadout.MasteryDamageOutputScale - 0.45) < 0.001,
        $"Expected MasteryDamageOutputScale == 0.45, got {SkillMasteryLoadout.MasteryDamageOutputScale}.");
    var baseProg = new Progression(new RunRandom(7), default);
    var endProg = new Progression(new RunRandom(7), new MetaProfile(0, Might: 10, Fortune: 10));
    endProg.AddExperience(1_000_000);
    while (endProg.Rank(UpgradeId.Might) < 5 && endProg.Offer())
    {
        int pick = Array.FindIndex(endProg.Cards, c => c.Title == "Astral Might");
        endProg.Select(pick >= 0 ? pick : 0);
    }
    var endBuild = new PlayerBuildStats(
        Attack: 24_000, CritRate: 140f, CritDamage: 50f, SkillDamageBonus: 80f, SkillCapBonus: 60f,
        NormalCapBonus: 40f, OvermasteryBonus: 20f, SupplementaryChance: 1.0f);
    var baseFrame = new GameFrame(true, true, true, false, Encounters.ArenaCenter, 24_000, 1);
    var endFrame = baseFrame with { Build = endBuild };
    int burstT1Base = SkillMasteryLoadout.ComputeMasteryBurstDamage(baseFrame, baseProg, 24_000, 100_000, 0.50f, 1, () => 0.99f);
    int burstT3End = SkillMasteryLoadout.ComputeMasteryBurstDamage(endFrame, endProg, 24_000, 500_000, 0.70f, 3, () => 0.0f);
    int dotT3End = SkillMasteryLoadout.ComputeMasteryDotDamage(endFrame, endProg, 24_000, 500_000, 0.45f, 3, () => 0.0f);
    int atkCounterEnd = SkillMasteryLoadout.ComputeMasteryAtkDamage(endFrame, endProg, 24_000, 90f, 3, () => 0.0f);
    int rune5StarRef = RuneLoadout.ComputeRuneDamageCore(endBuild, 24_000, RuneCatalog.Get(RuneId.ExplosiveCounter), 5, endProg, () => 0.0f);
    Check(burstT3End > burstT1Base * 5 &&
          burstT3End >= rune5StarRef / 6 && burstT3End <= rune5StarRef * 2 && burstT3End <= (int)CritOverflow.MaxSafeNativeDamage &&
          dotT3End > 500_000 && atkCounterEnd >= rune5StarRef / 5 && atkCounterEnd <= (int)CritOverflow.MaxSafeNativeDamage,
        $"Halved (0.5x) Mastery proc damage out of balanced range (t1={burstT1Base:N0}, t3End={burstT3End:N0}, dot={dotT3End:N0}, atkCtr={atkCounterEnd:N0}, runeRef={rune5StarRef:N0}).");

    // Verify live combat across representative Hero/Boss/Summon-mapped kits fires ONLY MarkerKind.Mastery* VFX (zero Rune* fallback!) across all 3 bank categories.
    var seenMasteryMarkers = new HashSet<MarkerKind>();
    uint[] sampleHeroes = [0x11400u, 0x11800u, 0x12200u, 0x11600u, 0x12100u, 0x12700u, 0x12900u, 0x10200u]; // Narmaya, Cagliostro, Seofon, Zeta, Sandalphon, Eustace, Fediel, Katalina
    var enemyPos = Encounters.ArenaCenter + new System.Numerics.Vector3(3f, 0f, 0f);
    foreach (uint heroId in sampleHeroes)
    {
        var g = new FakeBridge
        {
            NaturalKills = false,
            HoldBosses = true,
            Attack = 24_000,
            Build = endBuild,
            PartyCount = 1,
            PartyMembers = [new(0, "Hero", Encounters.ArenaCenter, 24_000, 60_000, 100_000, true, heroId)]
        };
        g.Spawn(1, 0x0500, enemyPos, 250, 200f, out _);
        Check(g.Spawn(1, 0x0500, enemyPos, 250, 200f, out var k) == SpawnStatus.Spawned, "Mastery VFX parity foe failed.");
        g.SetActorHitPoints(k, 2_000_000_000);
        LiveEnemy[] live = [new(k, enemyPos)];
        var m = new SkillMasteryLoadout();
        m.SetMasteryRankSandbox(0, SkillMasteryStyle.Insight, 3);
        m.SetMasteryRankSandbox(0, SkillMasteryStyle.Essence, 3);
        m.SetMasteryRankSandbox(0, SkillMasteryStyle.Crux, 3);
        for (int t = 1; t <= 35; t++)
        {
            if (g.TryRead(k, out var sample) && sample.HitPoints < 200_000_000)
                g.SetActorHitPoints(k, 2_000_000_000);
            CombatEvent[] evs = (t % 6) switch
            {
                0 => [new(0, CombatEventKind.SkillHit, Encounters.ArenaCenter, enemyPos, 200_000, true, CritOverflow.HitSkillAttackFlag)],
                1 => [new(0, CombatEventKind.Hit, Encounters.ArenaCenter, enemyPos, 150_000, true, CritOverflow.HitChargedAttackFlag)],
                2 => [new(0, CombatEventKind.Hit, Encounters.ArenaCenter, enemyPos, 150_000, true, CritOverflow.HitComboFinisherFlag)],
                3 => [new(0, CombatEventKind.Hit, Encounters.ArenaCenter, enemyPos, 150_000, true, CritOverflow.HitLinkAttackFlag)],
                4 => [new(0, CombatEventKind.SbaHit, Encounters.ArenaCenter, enemyPos, 400_000, true, CritOverflow.HitSbaAttackFlag)],
                _ => [new(0, CombatEventKind.Damaged, Encounters.ArenaCenter, Encounters.ArenaCenter, 20_000, false, 0u)],
            };
            m.ProcessCombatEvents(g, g.Frame, endProg, live, [], evs, t);
        }
        foreach (var eff in g.SpellEffects)
        {
            Check(InvokeTryMapVfx(tryMapMasteryMi, eff.Spell, out _, out _, out _),
                $"Hero 0x{heroId:x} Mastery fired non-Mastery VFX {eff.Spell}!");
            seenMasteryMarkers.Add(eff.Spell);
        }
        Check(g.DamageAmounts.Any(d => d >= 1_000_000), $"Hero 0x{heroId:x} Mastery procs failed to deal endgame scaled damage.");
    }
    bool sawHeroBank = seenMasteryMarkers.Any(mk => InvokeTryMapVfx(tryMapMasteryMi, mk, out uint b, out _, out _) && (b & 0xFFFF0000u) == 0x00010000u);
    bool sawBossBank = seenMasteryMarkers.Any(mk => InvokeTryMapVfx(tryMapMasteryMi, mk, out uint b, out _, out _) && (b & 0xFFFF0000u) == 0x00020000u);
    bool sawSummonBank = seenMasteryMarkers.Any(mk => InvokeTryMapVfx(tryMapMasteryMi, mk, out uint b, out _, out _) && (b & 0xFFFF0000u) == 0x010d0000u);
    Check(seenMasteryMarkers.Count >= 8 && sawHeroBank && sawBossBank && sawSummonBank,
        $"Expected diverse live Mastery* VFX across Hero/Boss/Summon banks (distinct={seenMasteryMarkers.Count}, hero={sawHeroBank}, boss={sawBossBank}, summon={sawSummonBank}).");

    // 4. Per-Meetup Purchase Limits (BOTH Sierokarte AND Historiath): 2 for 1-2p, 3 for 3-4p, reset on next visit, unlimited in F5 Sandbox!
    Check(RuneCatalog.VisitPurchaseLimitForParty(1) == 2 && RuneCatalog.VisitPurchaseLimitForParty(2) == 2 &&
          RuneCatalog.VisitPurchaseLimitForParty(3) == 3 && RuneCatalog.VisitPurchaseLimitForParty(4) == 3 &&
          SkillMasteryCatalog.VisitPurchaseLimitForParty(1) == 2 && SkillMasteryCatalog.VisitPurchaseLimitForParty(2) == 2 &&
          SkillMasteryCatalog.VisitPurchaseLimitForParty(3) == 3 && SkillMasteryCatalog.VisitPurchaseLimitForParty(4) == 3,
        "Visit purchase limit formula must be 2 for 1-2p and 3 for 3-4p across both shops.");

    // 4a. Sierokarte 1-2p (cap 2), 3-4p (cap 3), reset on next visit, and Sandbox unlimited (buy all 4).
    var sieroGame2 = new FakeBridge { PartyCount = 2, NativeRupies = 66_000_000, HasNativeRupies = true };
    var sieroLoadout = new RuneLoadout();
    var sieroRng = new RunRandom(41);
    sieroLoadout.RollVisitShelf(sieroRng, 2);
    Check(sieroLoadout.TryPurchaseOffer(0, 0, sieroGame2, out _, out _) &&
          sieroLoadout.TryPurchaseOffer(1, 1, sieroGame2, out _, out _),
        "Sierokarte 2p visit should allow 2 shared purchases across party.");
    var sieroBlocked2 = sieroLoadout.BuildShopState(1, sieroGame2.Frame, 0, "", 0);
    bool sieroThirdBlocked = !sieroLoadout.TryPurchaseOffer(0, 2, sieroGame2, out var sieroMsg2, out _);
    Check(sieroBlocked2.VisitPurchasesUsed == 2 && sieroBlocked2.VisitPurchaseLimit == 2 &&
          sieroBlocked2.Offers.Skip(2).All(o => !o.CanInstall && o.BlockReason == "Visit Limit Reached") &&
          sieroThirdBlocked && sieroMsg2.Contains("Visit limit", StringComparison.OrdinalIgnoreCase),
        $"Sierokarte 2p visit did not block 3rd purchase with Visit Limit Reached (msg='{sieroMsg2}').");
    // Next visit with 4p -> resets counter & raises cap to 3!
    var sieroGame4 = new FakeBridge { PartyCount = 4, NativeRupies = 66_000_000, HasNativeRupies = true };
    sieroLoadout.RollVisitShelf(sieroRng, 4);
    Check(sieroLoadout.TryPurchaseOffer(0, 0, sieroGame4, out _, out _) &&
          sieroLoadout.TryPurchaseOffer(1, 1, sieroGame4, out _, out _) &&
          sieroLoadout.TryPurchaseOffer(2, 2, sieroGame4, out _, out _),
        "Sierokarte 4p next visit did not reset counter or allow 3 purchases.");
    var sieroBlocked4 = sieroLoadout.BuildShopState(2, sieroGame4.Frame, 3, "", 0);
    Check(sieroBlocked4.VisitPurchasesUsed == 3 && sieroBlocked4.VisitPurchaseLimit == 3 &&
          !sieroLoadout.TryPurchaseOffer(3, 3, sieroGame4, out _, out _) &&
          sieroBlocked4.Offers[3].BlockReason == "Visit Limit Reached",
        "Sierokarte 4p visit did not block 4th purchase with Visit Limit Reached.");
    // Sandbox Sierokarte -> VisitPurchaseLimit == 0, all 4 offers buyable in 1 visit!
    sieroLoadout.FreeSandboxShop = true;
    sieroLoadout.RollVisitShelf(sieroRng, 1);
    var sieroSandboxState = sieroLoadout.BuildShopState(3, sieroGame2.Frame, 0, "", 0);
    Check(sieroSandboxState.VisitPurchaseLimit == 0, "Sandbox Sierokarte must report VisitPurchaseLimit == 0 (unlimited).");
    for (int i = 0; i < RuneCatalog.OffersPerVisit; i++)
        Check(sieroLoadout.TryPurchaseOffer(1, i, sieroGame2, out _, out _), $"Sandbox Sierokarte blocked offer {i}.");

    // 4b. Historiath 3-4p (cap 3) shared across party, blocked at 3/3, resets cleanly on BeginVisit(4).
    var histGame4 = new FakeBridge
    {
        PartyCount = 4,
        NativeMsp = 100_000,
        HasNativeMsp = true,
        PartyMembers =
        [
            new(0, "Gran", Encounters.ArenaCenter, 1000, 100_000, 100_000, true, 0x10000u),
            new(1, "Narmaya", Encounters.ArenaCenter, 1000, 100_000, 100_000, true, 0x11400u),
            new(2, "Gallanza", Encounters.ArenaCenter, 1000, 100_000, 100_000, true, 0x12400u),
            new(3, "Fediel", Encounters.ArenaCenter, 1000, 100_000, 100_000, true, 0x12900u),
        ]
    };
    var histLoadout = new SkillMasteryLoadout();
    histLoadout.BeginVisit(4);
    Check(histLoadout.TryPurchaseStyle(0, 0, histGame4.Frame, histGame4, out _, out _) &&
          histLoadout.TryPurchaseStyle(1, 1, histGame4.Frame, histGame4, out _, out _) &&
          histLoadout.TryPurchaseStyle(3, 2, histGame4.Frame, histGame4, out _, out _),
        "Historiath 4p visit should allow 3 shared upgrades across party.");
    var histBlocked4 = histLoadout.BuildShopState(1, histGame4.Frame, 2, "", 0);
    Check(histBlocked4.VisitPurchasesUsed == 3 && histBlocked4.VisitPurchaseLimit == 3 &&
          histBlocked4.Offers.All(o => !o.CanInstall && o.BlockReason == "Visit Limit Reached") &&
          !histLoadout.TryPurchaseStyle(2, 0, histGame4.Frame, histGame4, out _, out _),
        "Historiath 4p visit did not block 4th upgrade with Visit Limit Reached.");
    histLoadout.BeginVisit(4);
    Check(histLoadout.TryPurchaseStyle(2, 0, histGame4.Frame, histGame4, out _, out _),
        "Historiath BeginVisit did not reset purchase counter for next meetup.");

    // 5. Strict Mastery Fidelity Audit: NO phantom/unadvertised attack blasts on defensive/buff/retaliation Masteries!
    //    5a. Siegfried Crux T3 ("Fueled by Pain"): attacking MUST deal 0 Mastery bursts/damage; ONLY taking damage during L'Ombre Stance at 6 Daybreak blasts 6m.
    {
        var sfPos = Encounters.ArenaCenter + new System.Numerics.Vector3(0f, 0f, 3.5f);
        var sfGame = new FakeBridge
        {
            NaturalKills = false, HoldBosses = true, Attack = 24_000, Build = endBuild, PartyCount = 1,
            PartyMembers = [new(0, "Siegfried", Encounters.ArenaCenter, 24_000, 100_000, 100_000, true, 0x11100u)]
        };
        sfGame.Spawn(1, 0x0500, sfPos, 250, 200f, out _);
        Check(sfGame.Spawn(1, 0x0500, sfPos, 250, 200f, out var sfFoe) == SpawnStatus.Spawned, "Siegfried Crux foe failed.");
        sfGame.SetActorHitPoints(sfFoe, 500_000_000);
        LiveEnemy[] sfLive = [new(sfFoe, sfPos)];
        var sfLoadout = new SkillMasteryLoadout();
        sfLoadout.SetMasteryRankSandbox(0, SkillMasteryStyle.Crux, 3);
        int t = 1;
        // Normal, Crit, Finisher, Skill, SBA attacks MUST produce ZERO bursts/damage.
        CombatEvent[] attacks =
        [
            new(0, CombatEventKind.Hit, Encounters.ArenaCenter, sfPos, 150_000, false, 0u),
            new(0, CombatEventKind.CritHit, Encounters.ArenaCenter, sfPos, 180_000, true, 0u),
            new(0, CombatEventKind.Hit, Encounters.ArenaCenter, sfPos, 200_000, true, CritOverflow.HitComboFinisherFlag),
            new(0, CombatEventKind.SkillHit, Encounters.ArenaCenter, sfPos, 250_000, true, CritOverflow.HitSkillAttackFlag),
            new(0, CombatEventKind.SbaHit, Encounters.ArenaCenter, sfPos, 400_000, true, CritOverflow.HitSbaAttackFlag),
        ];
        for (int i = 0; i < attacks.Length; i++)
        {
            sfLoadout.ProcessCombatEvents(sfGame, sfGame.Frame, baseProg, sfLive, [], [attacks[i]], t++);
            sfLoadout.ProcessCombatEvents(sfGame, sfGame.Frame, baseProg, sfLive, [], [], t++);
            sfLoadout.ProcessCombatEvents(sfGame, sfGame.Frame, baseProg, sfLive, [], [], t++);
        }
        Check(sfGame.DamageCalls == 0 && sfGame.SpellEffects.Count == 0,
            $"Siegfried Crux T3 MUST NOT blast when attacking (got dmgCalls={sfGame.DamageCalls}, vfx={sfGame.SpellEffects.Count}).");

        // Taking 6 hits builds 6 custom Bloodsworn stacks WITHOUT blasting (Ebon Stance not raised yet) and ZERO native mspl* writes!
        for (int i = 0; i < 6; i++)
        {
            sfLoadout.ProcessCombatEvents(sfGame, sfGame.Frame, baseProg, sfLive, [],
                [new(0, CombatEventKind.Damaged, Encounters.ArenaCenter, Encounters.ArenaCenter, 5_000, false, 0u)], t++);
            sfLoadout.SyncNativeStatuses(sfGame, sfGame.Frame, t);
            t += 2;
        }
        Check(sfGame.DamageCalls == 0, $"Siegfried Crux T3 blasted before Ebon Stance was raised (dmgCalls={sfGame.DamageCalls}).");
        var sfCustom = sfLoadout.BuildCustomMasteryStatuses(sfGame.Frame, t);
        Check(sfCustom.Any(s => s.Name == "Bloodsworn" && s.Stacks == 6 && s.MaxStacks == 6) && sfGame.UniquePartyStatusCalls.Count == 0,
            "Siegfried Crux T3 must display custom Bloodsworn 6/6 with ZERO native mspl* overrides.");

        // Check ZERO unadvertised StoutHeart/Drain on Siegfried Crux T3!
        Check(!sfGame.PartyStatusCalls.Any(c => c.Status is NativePlayerStatusKind.StoutHeart or NativePlayerStatusKind.Drain),
            "Siegfried Crux T3 MUST NOT emit unadvertised StoutHeart or Drain statuses.");

        // Casting a Skill at 6 Bloodsworn raises 4s Ebon Stance (still 0 blasts!), then taking a hit triggers the 6m blast!
        sfLoadout.ProcessCombatEvents(sfGame, sfGame.Frame, baseProg, sfLive, [],
            [new(0, CombatEventKind.SkillHit, Encounters.ArenaCenter, sfPos, 200_000, true, CritOverflow.HitSkillAttackFlag)], t++);
        for (int k = 0; k < 4; k++) sfLoadout.ProcessCombatEvents(sfGame, sfGame.Frame, baseProg, sfLive, [], [], t++);
        Check(sfGame.DamageCalls == 0, $"Siegfried Crux T3 blasted on Skill cast instead of on getting hit (dmgCalls={sfGame.DamageCalls}).");

        sfLoadout.ProcessCombatEvents(sfGame, sfGame.Frame, baseProg, sfLive, [],
            [new(0, CombatEventKind.Damaged, Encounters.ArenaCenter, Encounters.ArenaCenter, 5_000, false, 0u)], t++);
        for (int k = 0; k < 5; k++) sfLoadout.ProcessCombatEvents(sfGame, sfGame.Frame, baseProg, sfLive, [], [], t++);
        Check(sfGame.DamageCalls == 1 && sfGame.SpellEffects.Count == 1,
            $"Siegfried Crux T3 did not blast 6m when getting hit during Ebon Stance (dmgCalls={sfGame.DamageCalls}, vfx={sfGame.SpellEffects.Count}).");
    }

    //    5b. Seofon Crux T3 ("Twin Horizon"): Finishers & Skills deal 0 Mastery bursts, emit custom HUD Skyward (1..4) & Starcrest (1..4)
    //        with exact stack counts, reset both to 1 on Horizon Zenith, and emit ZERO native mspl* overrides or generic ATK/Cap/Skill DMG icons!
    {
        var seoPos = Encounters.ArenaCenter + new System.Numerics.Vector3(0f, 0f, 3.5f);
        var seoGame = new FakeBridge
        {
            NaturalKills = false, HoldBosses = true, Attack = 24_000, Build = endBuild, PartyCount = 1,
            SupportsNativePlayerStatuses = true,
            PartyMembers = [new(0, "Seofon", Encounters.ArenaCenter, 24_000, 100_000, 100_000, true, 0x12200u)]
        };
        seoGame.Spawn(1, 0x0500, seoPos, 250, 200f, out _);
        Check(seoGame.Spawn(1, 0x0500, seoPos, 250, 200f, out var seoFoe) == SpawnStatus.Spawned, "Seofon Crux foe failed.");
        seoGame.SetActorHitPoints(seoFoe, 500_000_000);
        LiveEnemy[] seoLive = [new(seoFoe, seoPos)];
        var seoLoadout = new SkillMasteryLoadout();
        seoLoadout.SetMasteryRankSandbox(0, SkillMasteryStyle.Crux, 3);
        int t = 1;
        for (int s = 1; s <= 4; s++)
        {
            seoLoadout.ProcessCombatEvents(seoGame, seoGame.Frame, baseProg, seoLive, [],
                [new(0, CombatEventKind.Hit, Encounters.ArenaCenter, seoPos, 150_000, true, CritOverflow.HitComboFinisherFlag)], t);
            seoLoadout.SyncNativeStatuses(seoGame, seoGame.Frame, t);
            var cs = seoLoadout.BuildCustomMasteryStatuses(seoGame.Frame, t);
            Check(cs.Any(x => x.Name == "Skyward" && x.Stacks == s && x.MaxStacks == 4),
                $"Seofon Crux Finisher #{s} must show custom Skyward at {s}/4 stacks.");
            t += 2;
        }
        for (int s = 1; s <= 3; s++)
        {
            seoLoadout.ProcessCombatEvents(seoGame, seoGame.Frame, baseProg, seoLive, [],
                [new(0, CombatEventKind.SkillHit, Encounters.ArenaCenter, seoPos, 150_000, true, CritOverflow.HitSkillAttackFlag)], t);
            seoLoadout.SyncNativeStatuses(seoGame, seoGame.Frame, t);
            var cs = seoLoadout.BuildCustomMasteryStatuses(seoGame.Frame, t);
            Check(cs.Any(x => x.Name == "Starcrest" && x.Stacks == s && x.MaxStacks == 4),
                $"Seofon Crux Skill #{s} must show custom Starcrest at {s}/4 stacks.");
            t += 2;
        }
        // Check ZERO native mspl* writes, ZERO generic AttackUp/DamageCapUp/SkillDmgUp, and ZERO phantom Mastery bursts!
        Check(seoGame.UniquePartyStatusCalls.Count == 0 &&
              !seoGame.PartyStatusCalls.Any(c => c.Status is NativePlayerStatusKind.AttackUp or NativePlayerStatusKind.DamageCapUp or NativePlayerStatusKind.SkillDmgUp or NativePlayerStatusKind.Veil or NativePlayerStatusKind.StoutHeart or NativePlayerStatusKind.SuppDmg),
            "Seofon Crux MUST NOT emit native mspl* overrides or generic AttackUp/DamageCapUp/SkillDmgUp/Veil/StoutHeart/SuppDmg.");
        Check(seoGame.DamageCalls == 0 && seoGame.SpellEffects.Count == 0,
            $"Seofon Crux T3 MUST NOT emit phantom attack blasts (dmgCalls={seoGame.DamageCalls}, vfx={seoGame.SpellEffects.Count}).");

        // 4th Skill aligns Skyward 4 + Starcrest 4 -> Horizon Zenith resets both custom stacks to 1/4!
        seoLoadout.ProcessCombatEvents(seoGame, seoGame.Frame, baseProg, seoLive, [],
            [new(0, CombatEventKind.SkillHit, Encounters.ArenaCenter, seoPos, 150_000, true, CritOverflow.HitSkillAttackFlag)], t);
        seoLoadout.SyncNativeStatuses(seoGame, seoGame.Frame, t);
        var csZenith = seoLoadout.BuildCustomMasteryStatuses(seoGame.Frame, t);
        Check(csZenith.Any(x => x.Name == "Horizon Zenith") &&
              csZenith.Any(x => x.Name == "Skyward" && x.Stacks == 1 && x.MaxStacks == 4) &&
              csZenith.Any(x => x.Name == "Starcrest" && x.Stacks == 1 && x.MaxStacks == 4),
            "Seofon Crux T3 Horizon Zenith must reset both custom Skyward and Starcrest to 1/4 stacks.");
    }

    //    5c. Defensive / non-attack-burst Masteries across the roster MUST NOT blast on ordinary attacks!
    (uint HeroId, SkillMasteryStyle Style, string Label)[] nonAttackBurstMasteries =
    [
        (0x10000u, SkillMasteryStyle.Crux, "Captain Crux"),
        (0x10300u, SkillMasteryStyle.Crux, "Rackam Crux"),
        (0x10700u, SkillMasteryStyle.Crux, "Ferry Crux"),
        (0x10900u, SkillMasteryStyle.Crux, "Vane Crux"),
        (0x11100u, SkillMasteryStyle.Crux, "Siegfried Crux"),
        (0x11700u, SkillMasteryStyle.Crux, "Vaseraga Crux"),
        (0x11800u, SkillMasteryStyle.Crux, "Cagliostro Crux"),
        (0x12200u, SkillMasteryStyle.Crux, "Seofon Crux"),
        (0x12500u, SkillMasteryStyle.Crux, "Maglielle Crux"),
        (0x12900u, SkillMasteryStyle.Crux, "Fediel Crux"),
        (0u,       SkillMasteryStyle.Crux, "Skyfarer Crux"),
    ];
    foreach (var (heroId, style, label) in nonAttackBurstMasteries)
    {
        var p = Encounters.ArenaCenter + new System.Numerics.Vector3(0f, 0f, 3.5f);
        var g = new FakeBridge
        {
            NaturalKills = false, HoldBosses = true, Attack = 24_000, Build = endBuild, PartyCount = 1,
            PartyMembers = [new(0, label, Encounters.ArenaCenter, 24_000, 100_000, 100_000, true, heroId)]
        };
        g.Spawn(1, 0x0500, p, 250, 200f, out _);
        Check(g.Spawn(1, 0x0500, p, 250, 200f, out var fk) == SpawnStatus.Spawned, $"Non-burst foe failed for {label}.");
        g.SetActorHitPoints(fk, 500_000_000);
        LiveEnemy[] lv = [new(fk, p)];
        var m = new SkillMasteryLoadout();
        m.SetMasteryRankSandbox(0, style, 3);
        int t = 1;
        for (int n = 0; n < 4; n++)
            m.ProcessCombatEvents(g, g.Frame, baseProg, lv, [], [new(0, CombatEventKind.Hit, Encounters.ArenaCenter, p, 120_000, true, 0u)], t++);
        m.ProcessCombatEvents(g, g.Frame, baseProg, lv, [], [new(0, CombatEventKind.Hit, Encounters.ArenaCenter, p, 120_000, true, CritOverflow.HitComboFinisherFlag)], t++);
        m.ProcessCombatEvents(g, g.Frame, baseProg, lv, [], [new(0, CombatEventKind.SkillHit, Encounters.ArenaCenter, p, 150_000, true, CritOverflow.HitSkillAttackFlag)], t++);
        for (int k = 0; k < 8; k++) m.ProcessCombatEvents(g, g.Frame, baseProg, lv, [], [], t++);
        Check(g.DamageCalls == 0, $"{label} T3 MUST NOT deal phantom Mastery attack damage (got {g.DamageCalls} hits).");
    }

    //    5d. Eugen ranged Skill Precision Detonator & ranged Finisher Sticky Grenade detonation fixes!
    {
        var farPos = Encounters.ArenaCenter + new System.Numerics.Vector3(0f, 0f, 12.0f);
        var eugGame = new FakeBridge
        {
            NaturalKills = false, HoldBosses = true, Attack = 24_000, Build = endBuild, PartyCount = 1,
            PartyMembers = [new(0, "Eugen", Encounters.ArenaCenter, 24_000, 100_000, 100_000, true, 0x10500u)]
        };
        eugGame.Spawn(1, 0x0500, farPos, 250, 200f, out _);
        Check(eugGame.Spawn(1, 0x0500, farPos, 250, 200f, out var eugFoe) == SpawnStatus.Spawned, "Eugen foe failed.");
        eugGame.SetActorHitPoints(eugFoe, 500_000_000);
        LiveEnemy[] eugLive = [new(eugFoe, farPos)];
        var eugLoadout = new SkillMasteryLoadout();
        eugLoadout.SetMasteryRankSandbox(0, SkillMasteryStyle.Insight, 2);
        eugLoadout.SetMasteryRankSandbox(0, SkillMasteryStyle.Essence, 2);
        int t = 1;
        // 3 ranged shots from 12m stack Sniper Elite (3/3) + Sticky Grenades (3/3)
        for (int i = 0; i < 3; i++)
        {
            eugLoadout.ProcessCombatEvents(eugGame, eugGame.Frame, baseProg, eugLive, [],
                [new(0, CombatEventKind.Hit, Encounters.ArenaCenter, farPos, 100_000, true, CritOverflow.HitRangedAttackFlag)], t);
            t += 10;
        }
        // Ranged Skill at 12m must detonate Precision Detonator (not get swallowed by ranged stacking!)
        eugLoadout.ProcessCombatEvents(eugGame, eugGame.Frame, baseProg, eugLive, [],
            [new(0, CombatEventKind.SkillHit, Encounters.ArenaCenter, farPos, 150_000, true, CritOverflow.HitSkillAttackFlag | CritOverflow.HitRangedAttackFlag)], t++);
        for (int k = 0; k < 5; k++) eugLoadout.ProcessCombatEvents(eugGame, eugGame.Frame, baseProg, eugLive, [], [], t++);
        int afterSkill = eugGame.DamageCalls;
        Check(afterSkill >= 1, "Eugen Insight T2 ranged Skill at >=9m failed to detonate Precision Detonator.");

        // Ranged Finisher at 12m must detonate Sticky Grenades (not get swallowed by ranged stacking!)
        eugLoadout.ProcessCombatEvents(eugGame, eugGame.Frame, baseProg, eugLive, [],
            [new(0, CombatEventKind.Hit, Encounters.ArenaCenter, farPos, 150_000, true, CritOverflow.HitComboFinisherFlag | CritOverflow.HitRangedAttackFlag)], t++);
        for (int k = 0; k < 5; k++) eugLoadout.ProcessCombatEvents(eugGame, eugGame.Frame, baseProg, eugLive, [], [], t++);
        Check(eugGame.DamageCalls > afterSkill, "Eugen Essence T2 ranged Finisher failed to detonate Sticky Grenades.");
    }

    //    5d2. Ghandagoza Insight T3 (Ultrafist) & Crux T1 (Raging Tempo) MUST execute isCharged when ev.Kind is Hit/CritHit + HitChargedAttackFlag!
    {
        var ghPos = Encounters.ArenaCenter + new System.Numerics.Vector3(0f, 0f, 3.5f);
        var ghGame = new FakeBridge
        {
            NaturalKills = false, HoldBosses = true, Attack = 24_000, Build = endBuild, PartyCount = 1,
            SupportsNativePlayerStatuses = true,
            PartyMembers = [new(0, "Ghandagoza", Encounters.ArenaCenter, 24_000, 100_000, 100_000, true, 0x11500u)]
        };
        ghGame.Spawn(1, 0x0500, ghPos, 250, 200f, out _);
        Check(ghGame.Spawn(1, 0x0500, ghPos, 250, 200f, out var ghFoe) == SpawnStatus.Spawned, "Ghandagoza foe failed.");
        ghGame.SetActorHitPoints(ghFoe, 500_000_000);
        LiveEnemy[] ghLive = [new(ghFoe, ghPos)];
        var ghLoadout = new SkillMasteryLoadout();
        ghLoadout.SetMasteryRankSandbox(0, SkillMasteryStyle.Insight, 3);
        ghLoadout.SetMasteryRankSandbox(0, SkillMasteryStyle.Crux, 1);
        int t = 1;
        // 7 normal hits raise Eternal Rage from floor 3 -> 10 (priming Ultrafist) and Crux hit counter to 4.
        for (int i = 0; i < 7; i++)
        {
            ghLoadout.ProcessCombatEvents(ghGame, ghGame.Frame, baseProg, ghLive, [],
                [new(0, CombatEventKind.CritHit, Encounters.ArenaCenter, ghPos, 120_000, true, 0u)], t++);
        }
        ghLoadout.SyncNativeStatuses(ghGame, ghGame.Frame, t);
        var ghCustom = ghLoadout.BuildCustomMasteryStatuses(ghGame.Frame, t);
        Check(ghCustom.Any(s => s.Name == "Titan Haymaker" && s.Stacks == 10 && s.MaxStacks == 10) && ghGame.UniquePartyStatusCalls.Count == 0,
            "Ghandagoza Insight T3 at 10 Furnace must display custom Titan Haymaker 10/10 with ZERO native mspl* writes.");

        // Charged Attack arrives as CombatEventKind.CritHit + HitChargedAttackFlag: must NOT be swallowed by isNormalOrCrit!
        ghLoadout.ProcessCombatEvents(ghGame, ghGame.Frame, baseProg, ghLive, [],
            [new(0, CombatEventKind.CritHit, Encounters.ArenaCenter, ghPos, 220_000, true, CritOverflow.HitChargedAttackFlag)], t++);
        for (int k = 0; k < 5; k++) ghLoadout.ProcessCombatEvents(ghGame, ghGame.Frame, baseProg, ghLive, [], [], t++);
        Span<PartyMemberRuntimeMods> ghMods = stackalloc PartyMemberRuntimeMods[4];
        ghLoadout.PopulateMemberMods(ghGame.Frame, ghMods, t);
        Check(ghGame.DamageCalls >= 1 && ghMods[0].SkillCdrBonus >= 39.9f,
            $"Ghandagoza Charged Attack must fire Titan Haymaker burst AND grant +40% Ki Flow CDR (dmgCalls={ghGame.DamageCalls}, cdr={ghMods[0].SkillCdrBonus}).");
    }

    //    5e. Advertised active-burst Masteries still spawn native Mastery* VFX, deal halved scaled Mastery damage, and emit diagnostic logs!
    (uint HeroId, SkillMasteryStyle Style, CombatEventKind Kind, uint Flags, string Name)[] advertisedActiveProcs =
    [
        (0x10500u, SkillMasteryStyle.Crux,    CombatEventKind.SkillHit, CritOverflow.HitSkillAttackFlag,   "Eugen Caustic Haze"),
        (0x10600u, SkillMasteryStyle.Insight, CombatEventKind.SkillHit, CritOverflow.HitSkillAttackFlag,   "Rosetta Briar Tier"),
        (0x11800u, SkillMasteryStyle.Essence, CombatEventKind.Hit,      CritOverflow.HitChargedAttackFlag, "Cagliostro Unstable Sigil"),
        (0x12200u, SkillMasteryStyle.Essence, CombatEventKind.SkillHit, CritOverflow.HitSkillAttackFlag,   "Seofon Falling Blade"),
        (0x12500u, SkillMasteryStyle.Insight, CombatEventKind.Hit,      CritOverflow.HitComboFinisherFlag, "Maglielle Encore Waltz"),
        (0x12900u, SkillMasteryStyle.Essence, CombatEventKind.SkillHit, CritOverflow.HitSkillAttackFlag,   "Fediel Ruin Mire"),
    ];
    foreach (var (heroId, style, kind, flags, name) in advertisedActiveProcs)
    {
        var pivotPos = Encounters.ArenaCenter + new System.Numerics.Vector3(0f, 0f, 10.8f);
        var hitSurfacePos = pivotPos + new System.Numerics.Vector3(0f, 0f, -2.4f);
        var g = new FakeBridge
        {
            NaturalKills = false, HoldBosses = true, Attack = 24_000, Build = endBuild, PartyCount = 1,
            PartyMembers = [new(0, name, Encounters.ArenaCenter, 24_000, 100_000, 100_000, true, heroId)]
        };
        g.Spawn(1, 0x0500, pivotPos, 250, 200f, out _);
        Check(g.Spawn(1, 0x0500, pivotPos, 250, 200f, out var fk) == SpawnStatus.Spawned, $"Active proc foe failed for {name}.");
        g.SetActorHitPoints(fk, 500_000_000);
        LiveEnemy[] lv = [new(fk, pivotPos)];
        var m = new SkillMasteryLoadout();
        m.SetMasteryRankSandbox(0, style, 1);
        var logs = new List<string>();
        m.ProcessCombatEvents(g, g.Frame, baseProg, lv, [], [new(0, kind, Encounters.ArenaCenter, hitSurfacePos, 150_000, true, flags)], 1, logs.Add);
        for (int dt = 2; dt <= 12; dt++) m.ProcessCombatEvents(g, g.Frame, baseProg, lv, [], [], dt, logs.Add);
        Check(g.SpellEffects.Count >= 1 && g.SpellEffects.All(e => InvokeTryMapVfx(tryMapMasteryMi, e.Spell, out _, out _, out _)),
            $"{name} Tier I failed to spawn a native Mastery* VFX (vfx={g.SpellEffects.Count}).");
        Check(g.DamageCalls >= 1 && g.DamageAmounts.Max() >= 100_000,
            $"{name} Tier I failed to deal halved scaled Mastery damage (hits={g.DamageCalls}, max={g.DamageAmounts.DefaultIfEmpty(0).Max()}).");
        Check(logs.Any(l => l.Contains("mastery proc:", StringComparison.Ordinal)) &&
              logs.Any(l => l.Contains("mastery damage:", StringComparison.Ordinal)),
            $"{name} did not emit diagnostic mastery proc & damage logs.");
    }

    //    5f. Hero-Specific VFX & Rework Verification (Gallanza M2 pl2400 #1100, Eustace M2 core #52 & M3 pl2700 #5632,
    //        Eugen M1 T2 core #52 + T3 native 3-projectile Charged Shot, M2 T3 pl0500 #3100, M3 T2 pl0500 #5710 + T3 10-hit 8m).
    {
        // NativeBridge Eugen Tri-Shot reflection unit checks
        var isEugenShotMi = nativeBridgeType.GetMethod("IsEugenChargedShot", AnyStatic)
            ?? throw new InvalidOperationException("NativeBridge.IsEugenChargedShot missing.");
        var computeTriShotMi = nativeBridgeType.GetMethod("ComputeEugenTriShotOffsets", AnyStatic)
            ?? throw new InvalidOperationException("NativeBridge.ComputeEugenTriShotOffsets missing.");
        Check((bool)isEugenShotMi.Invoke(null, ["aimshot_charge", 0x69, 1])! &&
              (bool)isEugenShotMi.Invoke(null, ["aimshot_charge_skillboard", 0x69, 1])! &&
              !(bool)isEugenShotMi.Invoke(null, ["aimshot", 0x69, 0])! &&
              !(bool)isEugenShotMi.Invoke(null, ["aimshot_charge", 0x69, 0])! &&
              !(bool)isEugenShotMi.Invoke(null, ["grenade", 0x6a, 1])!,
            "NativeBridge.IsEugenChargedShot matching rules failed.");
        var tri = ((System.Numerics.Vector3 LeftSpawn, System.Numerics.Vector3 LeftTarget, System.Numerics.Vector3 RightSpawn, System.Numerics.Vector3 RightTarget))
            computeTriShotMi.Invoke(null, [new System.Numerics.Vector3(0f, 1.5f, 0f), new System.Numerics.Vector3(0f, 1.5f, 15f), true])!;
        Check(MathF.Abs(tri.LeftSpawn.X + tri.RightSpawn.X) < 0.001f &&
              MathF.Abs(tri.LeftSpawn.X - tri.RightSpawn.X) > 0.80f &&
              MathF.Abs(tri.LeftTarget.X - tri.RightTarget.X) > 0.40f &&
              MathF.Abs(tri.LeftSpawn.Y - 1.5f) < 0.001f,
            $"NativeBridge.ComputeEugenTriShotOffsets produced unexpected flanking offsets: {tri}.");

        // Gallanza M2 -> MasteryGallanzaSpinTremor (pl2400 #1100)
        var galPos = Encounters.ArenaCenter + new System.Numerics.Vector3(0f, 0f, 3.0f);
        var galG = new FakeBridge { NaturalKills = false, HoldBosses = true, Attack = 24_000, Build = endBuild, PartyCount = 1,
            PartyMembers = [new(0, "Gallanza", Encounters.ArenaCenter, 24_000, 100_000, 100_000, true, 0x12400u)] };
        galG.Spawn(1, 0x0500, galPos, 250, 200f, out _);
        Check(galG.Spawn(1, 0x0500, galPos, 250, 200f, out var galFoe) == SpawnStatus.Spawned, "Gallanza M2 foe failed.");
        galG.SetActorHitPoints(galFoe, 500_000_000);
        LiveEnemy[] galLive = [new(galFoe, galPos)];
        var galM = new SkillMasteryLoadout();
        galM.SetMasteryRankSandbox(0, SkillMasteryStyle.Essence, 3);
        int gt = 1;
        for (int h = 0; h < 34; h++) // 24 hits -> 2 Torque, +10 hits -> Relentless Vortex blast
            galM.ProcessCombatEvents(galG, galG.Frame, baseProg, galLive, [], [new(0, CombatEventKind.Hit, Encounters.ArenaCenter, galPos, 80_000, true, 0u)], gt++);
        for (int k = 0; k < 4; k++) galM.ProcessCombatEvents(galG, galG.Frame, baseProg, galLive, [], [], gt++);
        Check(galG.SpellEffects.Any(e => e.Spell == MarkerKind.MasteryGallanzaSpinTremor),
            "Gallanza Mastery 2 did not emit MasteryGallanzaSpinTremor (pl2400 #1100).");

        // Eustace M2 -> MasteryCoreShockBlast (core #52); M3 -> MasteryEustaceThunderBurst (pl2700 #5632) & "thunder explosion" wording
        var eustM3Def = SkillMasteryCatalog.Get(HeroMasteryKit.Eustace, SkillMasteryStyle.Crux);
        Check(eustM3Def.Tier3Desc.Contains("thunder explosion", StringComparison.OrdinalIgnoreCase) &&
              !eustM3Def.Tier3Desc.Contains("echo thunderbolts", StringComparison.OrdinalIgnoreCase),
            $"Eustace M3 T3 wording mismatch: '{eustM3Def.Tier3Desc}'.");
        var eusPos = Encounters.ArenaCenter + new System.Numerics.Vector3(0f, 0f, 5.0f);
        var eusG = new FakeBridge { NaturalKills = false, HoldBosses = true, Attack = 24_000, Build = endBuild, PartyCount = 1,
            PartyMembers = [new(0, "Eustace", Encounters.ArenaCenter, 24_000, 100_000, 100_000, true, 0x12700u)] };
        eusG.Spawn(1, 0x0500, eusPos, 250, 200f, out _);
        Check(eusG.Spawn(1, 0x0500, eusPos, 250, 200f, out var eusFoe) == SpawnStatus.Spawned, "Eustace foe failed.");
        eusG.SetActorHitPoints(eusFoe, 500_000_000);
        LiveEnemy[] eusLive = [new(eusFoe, eusPos)];
        var eusM = new SkillMasteryLoadout();
        eusM.SetMasteryRankSandbox(0, SkillMasteryStyle.Essence, 3);
        eusM.SetMasteryRankSandbox(0, SkillMasteryStyle.Crux, 3);
        int et = 1;
        for (int i = 0; i < 4; i++)
            eusM.ProcessCombatEvents(eusG, eusG.Frame, baseProg, eusLive, [], [new(0, CombatEventKind.Hit, Encounters.ArenaCenter, eusPos, 100_000, true, CritOverflow.HitRangedAttackFlag)], et++);
        eusM.ProcessCombatEvents(eusG, eusG.Frame, baseProg, eusLive, [], [new(0, CombatEventKind.Hit, Encounters.ArenaCenter, eusPos, 120_000, true, CritOverflow.HitChargedAttackFlag)], et++);
        eusM.ProcessCombatEvents(eusG, eusG.Frame, baseProg, eusLive, [], [new(0, CombatEventKind.SkillHit, Encounters.ArenaCenter, eusPos, 150_000, true, CritOverflow.HitSkillAttackFlag)], et++);
        for (int k = 0; k < 6; k++) eusM.ProcessCombatEvents(eusG, eusG.Frame, baseProg, eusLive, [], [], et++);
        Check(eusG.SpellEffects.Any(e => e.Spell == MarkerKind.MasteryCoreShockBlast) &&
              eusG.SpellEffects.Any(e => e.Spell == MarkerKind.MasteryEustaceThunderBurst),
            "Eustace M2/M3 did not emit MasteryCoreShockBlast (core #52) and MasteryEustaceThunderBurst (pl2700 #5632).");

        // Eugen M1 T2 (core #52) + T3 (native Tri-Shot mod, no fake InfernoLances follow-up), M2 T3 (pl0500 #3100), M3 (pl0500 #5710 + 10th skill hit 8m)
        var eugM3Def = SkillMasteryCatalog.Get(HeroMasteryKit.Eugen, SkillMasteryStyle.Crux);
        Check(eugM3Def.Tier3Desc.Contains("10th Skill hit", StringComparison.OrdinalIgnoreCase) &&
              eugM3Def.Tier3Desc.Contains("8m", StringComparison.OrdinalIgnoreCase),
            $"Eugen M3 T3 wording mismatch: '{eugM3Def.Tier3Desc}'.");
        var eugFar = Encounters.ArenaCenter + new System.Numerics.Vector3(0f, 0f, 12.0f);
        var eugNear75 = eugFar + new System.Numerics.Vector3(7.4f, 0f, 0f);
        var eugG = new FakeBridge { NaturalKills = false, HoldBosses = true, Attack = 24_000, Build = endBuild, PartyCount = 1,
            PartyMembers = [new(0, "Eugen", Encounters.ArenaCenter, 24_000, 100_000, 100_000, true, 0x10500u)] };
        eugG.Spawn(1, 0x0500, eugFar, 250, 200f, out _);
        Check(eugG.Spawn(1, 0x0500, eugFar, 250, 200f, out var eugFoeA) == SpawnStatus.Spawned, "Eugen foe A failed.");
        eugG.Spawn(2, 0x0500, eugNear75, 250, 200f, out _);
        Check(eugG.Spawn(2, 0x0500, eugNear75, 250, 200f, out var eugFoeB) == SpawnStatus.Spawned, "Eugen foe B failed.");
        eugG.SetActorHitPoints(eugFoeA, 500_000_000);
        eugG.SetActorHitPoints(eugFoeB, 500_000_000);
        LiveEnemy[] eugLive = [new(eugFoeA, eugFar), new(eugFoeB, eugNear75)];
        var eugM = new SkillMasteryLoadout();
        eugM.SetMasteryRankSandbox(0, SkillMasteryStyle.Insight, 2);
        Span<PartyMemberRuntimeMods> eMods2 = stackalloc PartyMemberRuntimeMods[4];
        eugM.PopulateMemberMods(eugG.Frame, eMods2, 1);
        Check(!eMods2[0].EugenChargedTriShot, "Eugen M1 T2 must NOT enable EugenChargedTriShot.");
        eugM.SetMasteryRankSandbox(0, SkillMasteryStyle.Insight, 3);
        eugM.SetMasteryRankSandbox(0, SkillMasteryStyle.Essence, 3);
        eugM.SetMasteryRankSandbox(0, SkillMasteryStyle.Crux, 3);
        Span<PartyMemberRuntimeMods> eMods3 = stackalloc PartyMemberRuntimeMods[4];
        eugM.PopulateMemberMods(eugG.Frame, eMods3, 1);
        Check(eMods3[0].EugenChargedTriShot, "Eugen M1 T3 MUST enable EugenChargedTriShot.");
        int xt = 1;
        // 3 Charged hits from 12m: stacks Sightline 3 & 3 Sapper Charges, and must NOT emit fake MasteryInfernoLances burst!
        for (int i = 0; i < 3; i++)
        {
            eugM.ProcessCombatEvents(eugG, eugG.Frame, baseProg, eugLive, [], [new(0, CombatEventKind.Hit, Encounters.ArenaCenter, eugFar, 100_000, true, CritOverflow.HitChargedAttackFlag | CritOverflow.HitRangedAttackFlag)], xt);
            xt += 10;
        }
        Check(!eugG.SpellEffects.Any(e => e.Spell == MarkerKind.MasteryInfernoLances), "Eugen M1 T3 must natively triple-shoot instead of spawning fake InfernoLances bursts.");
        // Detonate 3 Sapper Charges with a Finisher -> MasteryEugenDemolition (pl0500 #3100)!
        eugM.ProcessCombatEvents(eugG, eugG.Frame, baseProg, eugLive, [], [new(0, CombatEventKind.Hit, Encounters.ArenaCenter, eugFar, 120_000, true, CritOverflow.HitComboFinisherFlag)], xt++);
        // 1st Skill hit at 3 Sightline -> MasteryCoreShockBlast (core #52) + MasteryEugenCausticHaze (pl0500 #5710), NO Toxin Detonation yet!
        eugM.ProcessCombatEvents(eugG, eugG.Frame, baseProg, eugLive, [], [new(0, CombatEventKind.SkillHit, Encounters.ArenaCenter, eugFar, 150_000, true, CritOverflow.HitSkillAttackFlag)], xt++);
        for (int k = 0; k < 4; k++) eugM.ProcessCombatEvents(eugG, eugG.Frame, baseProg, eugLive, [], [], xt++);
        Check(eugG.SpellEffects.Any(e => e.Spell == MarkerKind.MasteryEugenDemolition), "Eugen M2 T3 (3 charges) did not emit MasteryEugenDemolition (pl0500 #3100).");
        Check(eugG.SpellEffects.Any(e => e.Spell == MarkerKind.MasteryCoreShockBlast), "Eugen M1 T2/T3 Ordnance Strike did not emit MasteryCoreShockBlast (core #52).");
        Check(eugG.SpellEffects.Any(e => e.Spell == MarkerKind.MasteryEugenCausticHaze), "Eugen M3 Caustic Haze did not emit MasteryEugenCausticHaze (pl0500 #5710).");
        // Skill hits #2..#9 must NOT fire MasteryGlacialHowl (Toxin Detonation)!
        for (int s = 2; s <= 9; s++)
            eugM.ProcessCombatEvents(eugG, eugG.Frame, baseProg, eugLive, [], [new(0, CombatEventKind.SkillHit, Encounters.ArenaCenter, eugFar, 150_000, true, CritOverflow.HitSkillAttackFlag)], xt++);
        Check(!eugG.SpellEffects.Any(e => e.Spell == MarkerKind.MasteryGlacialHowl), "Eugen M3 T3 Toxin Detonation triggered before 10th Skill hit!");
        // Exact 10th Skill hit fires MasteryGlacialHowl with 8m radius -> hits eugFoeB at 7.4m!
        long foeBHpBefore = eugG.TryRead(eugFoeB, out var fb0) ? fb0.HitPoints : 0;
        eugM.ProcessCombatEvents(eugG, eugG.Frame, baseProg, eugLive, [], [new(0, CombatEventKind.SkillHit, Encounters.ArenaCenter, eugFar, 150_000, true, CritOverflow.HitSkillAttackFlag)], xt++);
        for (int k = 0; k < 4; k++) eugM.ProcessCombatEvents(eugG, eugG.Frame, baseProg, eugLive, [], [], xt++);
        long foeBHpAfter = eugG.TryRead(eugFoeB, out var fb1) ? fb1.HitPoints : 0;
        Check(eugG.SpellEffects.Any(e => e.Spell == MarkerKind.MasteryGlacialHowl) && foeBHpAfter < foeBHpBefore,
            $"Eugen M3 T3 10th Skill hit did not blast 8m to hit foe at 7.4m (hp {foeBHpBefore} -> {foeBHpAfter}).");
    }
}

static void NativeMasteryPlayerStatuses()
{
    var enemyPos = Encounters.ArenaCenter + new System.Numerics.Vector3(3f, 0f, 0f);
    var seenAllKinds = new HashSet<NativePlayerStatusKind>();
    var seenCustomNames = new HashSet<string>(StringComparer.Ordinal);

    // 1. All 29 Hero Kits: ZERO native hero-unique mspl* overrides (UniquePartyStatusCalls == 0, ZERO Phantasmagoria),
    //    explicit universal generic native buffs stay within bounds, AND every single kit projects live CustomMasteryStatuses!
    foreach (var hero in SkillMasteryCatalog.Heroes)
    {
        var heroEnemyPos = hero.Kit == HeroMasteryKit.Eugen
            ? Encounters.ArenaCenter + new System.Numerics.Vector3(12f, 0f, 0f)
            : enemyPos;
        var g = new FakeBridge
        {
            NaturalKills = false,
            HoldBosses = true,
            Attack = 20_000,
            PartyCount = 1,
            SupportsNativePlayerStatuses = true,
            PartyMembers = [new(0, hero.Name, Encounters.ArenaCenter, 20_000, 60_000, 100_000, true, hero.PrimaryObjectId)]
        };
        g.Spawn(1, 0x0500, heroEnemyPos, 250, 200f, out _);
        Check(g.Spawn(1, 0x0500, heroEnemyPos, 250, 200f, out var foeKey) == SpawnStatus.Spawned, $"Status test foe failed for {hero.Name}.");
        g.SetActorHitPoints(foeKey, 2_000_000_000);
        LiveEnemy[] live = [new(foeKey, heroEnemyPos)];

        var loadout = new SkillMasteryLoadout();
        loadout.SetMasteryRankSandbox(0, SkillMasteryStyle.Insight, 3);
        loadout.SetMasteryRankSandbox(0, SkillMasteryStyle.Essence, 3);
        loadout.SetMasteryRankSandbox(0, SkillMasteryStyle.Crux, 3);

        var heroCustomNames = new HashSet<string>(StringComparer.Ordinal);
        for (int t = 1; t <= 24; t++)
        {
            var pPos = hero.Kit == HeroMasteryKit.Io
                ? Encounters.ArenaCenter
                : Encounters.ArenaCenter + new System.Numerics.Vector3(0f, 0f, (t % 4) * 1.2f);
            g.PartyMembers = [new(0, hero.Name, pPos, 20_000, 60_000, 100_000, true, hero.PrimaryObjectId)];
            CombatEvent[] evs = (t % 6) switch
            {
                1 => [new(0, CombatEventKind.SkillHit, pPos, heroEnemyPos, 150_000, true, CritOverflow.HitSkillAttackFlag)],
                2 => [new(0, CombatEventKind.Hit, pPos, heroEnemyPos, 120_000, true, CritOverflow.HitChargedAttackFlag | CritOverflow.HitRangedAttackFlag)],
                3 => [new(0, CombatEventKind.Hit, pPos, heroEnemyPos, 120_000, true, CritOverflow.HitComboFinisherFlag)],
                4 => [new(0, CombatEventKind.Hit, pPos, heroEnemyPos, 120_000, true, CritOverflow.HitLinkAttackFlag)],
                5 => [new(0, CombatEventKind.SbaHit, pPos, heroEnemyPos, 300_000, true, CritOverflow.HitSbaAttackFlag)],
                _ => [new(0, CombatEventKind.Damaged, pPos, pPos, 10_000, false, 0u)],
            };
            loadout.ProcessCombatEvents(g, g.Frame, null, live, [], evs, t);
            loadout.SyncNativeStatuses(g, g.Frame, t);
            foreach (var cs in loadout.BuildCustomMasteryStatuses(g.Frame, t))
            {
                Check(!string.IsNullOrWhiteSpace(cs.Name) && !string.IsNullOrWhiteSpace(cs.SkillSprite) &&
                      cs.Stacks >= 0 && (cs.MaxStacks == 0 || cs.Stacks <= cs.MaxStacks) &&
                      cs.RemainingSeconds >= 0f,
                    $"Invalid CustomMasteryStatusView '{cs.Name}' on {hero.Name}.");
                heroCustomNames.Add(cs.Name);
                seenCustomNames.Add(cs.Name);
            }
        }

        // Strict coexistence guarantee: ZERO writes to native hero-unique mspl* ExStatus IDs or Cagliostro's native Phantasmagoria!
        Check(g.UniquePartyStatusCalls.Count == 0,
            $"{hero.Name} wrote {g.UniquePartyStatusCalls.Count} native hero-unique mspl* status(es) — MUST BE ZERO to avoid overriding native Relink Master Traits!");
        Check(!g.PartyStatusCalls.Any(c => c.Status == NativePlayerStatusKind.Phantasmagoria),
            $"{hero.Name} wrote native Phantasmagoria (33) — MUST BE ZERO to avoid colliding with Cagliostro's native skill!");
        Check(heroCustomNames.Count >= 1,
            $"{hero.Name} did not emit any live CustomMasteryStatusView badges under combat.");

        foreach (var call in g.PartyStatusCalls)
        {
            seenAllKinds.Add(call.Status);
            Check(call.Duration >= 3.0f && call.Duration <= 120f, $"Invalid duration {call.Duration} for {call.Status} on {hero.Name}.");
            if (call.Status == NativePlayerStatusKind.Barrier)
                Check(call.Value >= 1500f && call.Value <= 150_000f, $"Barrier HP out of range ({call.Value}) on {hero.Name}.");
            else if (call.Status is NativePlayerStatusKind.StoutHeart or NativePlayerStatusKind.Veil or NativePlayerStatusKind.MirrorImage)
                Check(call.Value == 0f, $"Non-value status {call.Status} passed unexpected value {call.Value}.");
            else
                Check(call.Value > 0f && call.Value <= 0.75f, $"Fraction value out of range ({call.Value}) for {call.Status} on {hero.Name}.");
        }

        // Clearing the slot clears ALL active generic Mastery statuses cleanly.
        loadout.ClearPartySlot(0, g);
        Check(g.ActivePartyStatuses.Count == 0 && g.ActiveUniquePartyStatuses.Count == 0,
            $"{hero.Name} ClearPartySlot left {g.ActivePartyStatuses.Count} generic + {g.ActiveUniquePartyStatuses.Count} unique native statuses.");
    }
    Check(seenCustomNames.Count >= 45, $"Expected rich unique custom Mastery statuses across 29 Hero Kits (got {seenCustomNames.Count}).");

    // 2. Verify high-HP Cagliostro Golden Aura (party >=80% HP, generic DefUp/CritRateUp + custom Golden Aura, ZERO native Phantasmagoria)
    //    + Katalina Crux party Azure Wall (DmgCut) & custom Azure Crest party aura + Vane Insight across 4 party slots!
    var partyGame = new FakeBridge
    {
        NaturalKills = false,
        HoldBosses = true,
        Attack = 20_000,
        PartyCount = 4,
        SupportsNativePlayerStatuses = true,
        PartyMembers =
        [
            new(0, "Katalina", Encounters.ArenaCenter, 20_000, 95_000, 100_000, true, 0x10200u),
            new(1, "Cagliostro", Encounters.ArenaCenter, 20_000, 95_000, 100_000, true, 0x11800u),
            new(2, "Vane", Encounters.ArenaCenter, 20_000, 95_000, 100_000, true, 0x10900u),
            new(3, "Narmaya", Encounters.ArenaCenter, 20_000, 95_000, 100_000, true, 0x11400u),
        ]
    };
    partyGame.Spawn(1, 0x0500, enemyPos, 250, 200f, out _);
    Check(partyGame.Spawn(1, 0x0500, enemyPos, 250, 200f, out var partyFoe) == SpawnStatus.Spawned, "Party status test foe failed.");
    partyGame.SetActorHitPoints(partyFoe, 2_000_000_000);
    LiveEnemy[] partyLive = [new(partyFoe, enemyPos)];

    var partyLoadout = new SkillMasteryLoadout();
    partyLoadout.SetMasteryRankSandbox(0, SkillMasteryStyle.Crux, 3); // Katalina Azure Wall (party DmgCut) + custom Azure Crest party aura
    partyLoadout.SetMasteryRankSandbox(1, SkillMasteryStyle.Crux, 3); // Cagliostro Golden Aura (party >=80% HP)
    partyLoadout.SetMasteryRankSandbox(2, SkillMasteryStyle.Insight, 3); // Vane DEF + Bastion Ward
    partyLoadout.ProcessCombatEvents(partyGame, partyGame.Frame, null, partyLive, [],
        [new(0, CombatEventKind.SkillHit, Encounters.ArenaCenter, enemyPos, 150_000, true, CritOverflow.HitSkillAttackFlag)], 1);
    partyLoadout.SyncNativeStatuses(partyGame, partyGame.Frame, 1);

    var partyCustom = partyLoadout.BuildCustomMasteryStatuses(partyGame.Frame, 1);
    Check(partyCustom.Any(s => s.Name == "Azure Crest" && s.IsPartyAura && s.Stacks == 1 && s.MaxStacks == 5) &&
          partyCustom.Any(s => s.Name == "Golden Aura" && s.IsPartyAura),
        "Party custom Mastery status strip must display Azure Crest (1/5, Party) and Golden Aura (Party).");
    Check(partyGame.UniquePartyStatusCalls.Count == 0,
        "Party Masteries MUST NEVER emit native mspl* unique ExStatus writes.");

    for (int slot = 0; slot < 4; slot++)
    {
        Check(partyGame.ActivePartyStatuses.ContainsKey((slot, NativePlayerStatusKind.DmgCut)), $"Party slot {slot} missing native DMG Cut.");
        Check(!partyGame.ActivePartyStatuses.ContainsKey((slot, NativePlayerStatusKind.Phantasmagoria)), $"Party slot {slot} MUST NOT write native Phantasmagoria (33).");
        Check(partyGame.ActivePartyStatuses.ContainsKey((slot, NativePlayerStatusKind.DefUp)), $"Party slot {slot} missing native DEF UP.");
        Check(partyGame.ActivePartyStatuses.ContainsKey((slot, NativePlayerStatusKind.CritRateUp)), $"Party slot {slot} missing native Crit Rate UP.");
        Check(!partyGame.ActivePartyStatuses.ContainsKey((slot, NativePlayerStatusKind.StoutHeart)) &&
              !partyGame.ActivePartyStatuses.ContainsKey((slot, NativePlayerStatusKind.Veil)),
            $"Party slot {slot} MUST NOT emit unadvertised StoutHeart or Veil.");
    }
    foreach (var call in partyGame.PartyStatusCalls)
        seenAllKinds.Add(call.Status);

    // Every advertised universal generic native status kind must be exercised across our 29 Hero Kits!
    NativePlayerStatusKind[] advertisedKinds =
    [
        NativePlayerStatusKind.AttackUp, NativePlayerStatusKind.DefUp, NativePlayerStatusKind.DmgCut,
        NativePlayerStatusKind.MirrorImage, NativePlayerStatusKind.CritRateUp,
        NativePlayerStatusKind.Barrier, NativePlayerStatusKind.AmplifyDmg, NativePlayerStatusKind.DamageCapUp,
        NativePlayerStatusKind.SkillDmgUp
    ];
    foreach (var kind in advertisedKinds)
        Check(seenAllKinds.Contains(kind), $"Advertised NativePlayerStatusKind.{kind} was never triggered across the 29 Hero Kits.");

    // 3. Precision zero-double-dipping check: offloadNativeStatuses=true subtracts ONLY the exact generic DefUp (+12% Golden Aura),
    //    CritRateUp (+25%), and DmgCut (18% Azure Wall) applied via native ExStatus while PRESERVING custom Azure Crest (+6% party DEF)
    //    and DefCapCeiling / halved CritDamageBonus (18%)!
    Span<PartyMemberRuntimeMods> modsNative = stackalloc PartyMemberRuntimeMods[4];
    Span<PartyMemberRuntimeMods> modsFallback = stackalloc PartyMemberRuntimeMods[4];
    partyLoadout.PopulateMemberMods(partyGame.Frame, modsNative, 1, offloadNativeStatuses: true);
    partyLoadout.PopulateMemberMods(partyGame.Frame, modsFallback, 1, offloadNativeStatuses: false);
    Check(modsFallback[0].IncomingDamageReductionFraction > 0.15f && MathF.Abs(modsFallback[0].DefBonus - 18f) < 0.01f && modsFallback[0].CritRateBonus >= 25f,
        "Fallback PopulateMemberMods must retain Mastery DMG Cut, full DEF (12+6=18), and Crit Rate.");
    Check(modsNative[0].IncomingDamageReductionFraction == 0f && MathF.Abs(modsNative[0].DefBonus - 6f) < 0.01f &&
          MathF.Abs(modsNative[1].DefBonus - 6f) < 0.01f && modsNative[0].CritRateBonus == 0f &&
          modsNative[2].DefCapCeiling >= 68f && MathF.Abs(modsNative[0].CritDamageBonus - 18f) < 0.01f,
        $"Native-status offload must subtract only generic ExStatus stats (18-12=6) while preserving Azure Crest DEF & halved 18% Crit DMG (slot0Def={modsNative[0].DefBonus}, slot1Def={modsNative[1].DefBonus}, cdmg={modsNative[0].CritDamageBonus}).");

    // 4. Expiration check: advancing past Katalina Crux timer cleanly calls ClearPartyStatus for dropped generic statuses.
    partyLoadout.ClearPartySlot(1, partyGame); // remove Cagliostro Golden Aura
    partyLoadout.ClearPartySlot(2, partyGame); // remove Vane passive
    partyLoadout.SyncNativeStatuses(partyGame, partyGame.Frame, 500); // far past Katalina Crux timers
    Check(partyGame.ActivePartyStatuses.Count == 0 && partyGame.ActiveUniquePartyStatuses.Count == 0 &&
          partyGame.PartyStatusClears.Count >= 6,
        $"Expired Mastery statuses did not clear cleanly (gen={partyGame.ActivePartyStatuses.Count}, uniq={partyGame.ActiveUniquePartyStatuses.Count}).");
}

static HudState Step(RunDirector director, FakeBridge game, HudCommand? command = null, bool showUi = true)
{
    game.Advance();
    return director.Tick(game, 0.1, command, showUi);
}

static HudState AdvanceUntil(RunDirector director, FakeBridge game, Func<HudState, bool> condition, bool showUi,
    int maxSteps)
{
    for (int i = 0; i < maxSteps; i++)
    {
        var hud = Step(director, game, showUi: showUi);
        if (condition(hud))
            return hud;
    }
    throw new InvalidOperationException($"Condition did not become true within {maxSteps} steps.");
}

static void HeroMatchedMasteryVfxAndProjectiles()
{
    // Real mod assembly: spawn profiles (charge-up skips, Mode B) and the follow-anchor list used by F6 and gameplay.
    string modDllPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "bin", "Release", "net9.0", "gbfr.chaos.survivors.dll"));
    Check(File.Exists(modDllPath), $"Built mod DLL not found at '{modDllPath}'.");
    var modAsm = System.Reflection.Assembly.LoadFrom(modDllPath);
    const System.Reflection.BindingFlags AnyStatic = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
    var nb = modAsm.GetType("ChaosSurvivors.NativeBridge", throwOnError: true)!;
    var mkType = modAsm.GetType("ChaosSurvivors.MarkerKind", throwOnError: true)!;
    var profileMi = nb.GetMethod("MasteryVfxSpawnProfile", AnyStatic) ?? throw new InvalidOperationException("MasteryVfxSpawnProfile missing.");
    var followMi = nb.GetMethod("IsFollowAnchorEffect", AnyStatic) ?? throw new InvalidOperationException("IsFollowAnchorEffect missing.");
    var mapMi = nb.GetMethod("TryMapMasterySkillVfx", AnyStatic) ?? throw new InvalidOperationException("TryMapMasterySkillVfx missing.");
    (bool Follow, int Skip) Profile(MarkerKind k)
    {
        object prof = profileMi.Invoke(null, [Enum.Parse(mkType, k.ToString())])!;
        var t = prof.GetType();
        return ((bool)t.GetProperty("FollowAnchor")!.GetValue(prof)!, (int)t.GetProperty("SkipFrames")!.GetValue(prof)!);
    }
    (uint Bank, int Est) Map(MarkerKind k)
    {
        object?[] args = [Enum.Parse(mkType, k.ToString()), 0u, 0, 0.0];
        Check((bool)mapMi.Invoke(null, args)!, $"No Mastery VFX mapping for {k}.");
        return ((uint)args[1]!, (int)args[2]!);
    }
    // The exact effects the user asked for.
    Check(Map(MarkerKind.MasterySiegfriedRockBurst) == (0x20005u, 18), "Siegfried M1 must use em0005 #18.");
    Check(Map(MarkerKind.MasterySiegfriedWyrmCleave) == (0x22200u, 2090), "Siegfried M2 T2 must use em2200 #2090.");
    Check(Map(MarkerKind.MasterySiegfriedEbonQuake) == (0x20005u, 3002), "Siegfried M3 T3 must use em0005 #3002.");
    Check(Map(MarkerKind.MasteryKatalinaFrostSlash) == (0x27300u, 2020), "Katalina M2 T1 must use em7300 #2020.");
    Check(Map(MarkerKind.MasteryKatalinaGlacialBurst) == (0x27300u, 1000), "Katalina M2 T2 must use em7300 #1000.");
    Check(Map(MarkerKind.MasteryRackamPowderkeg) == (0x10300u, 5520), "Rackam M3 T2 must use pl0300 #5520.");
    Check(Map(MarkerKind.MasteryRackamOverpressure) == (0x10500u, 1051), "Rackam M1 must use pl0500 #1051.");
    Check(Map(MarkerKind.MasteryRackamPiercingRound) == (0x10300u, 5510), "Rackam M2 T2 rounds must use Rackam's Collateral shell pl0300 #5510.");
    foreach (var io in new[] { MarkerKind.MasteryIoStarlightPulse, MarkerKind.MasteryIoFlameBurst, MarkerKind.MasteryIoStormBolt,
                               MarkerKind.MasteryIoPrismaticVortex, MarkerKind.MasteryIoCelestialNova })
        Check(Map(io).Bank == 0x10400u, $"Io Mastery {io} must use Io's own pl0400 bank.");
    (MarkerKind Marker, uint Bank, int Effect)[] newEffects =
    [
        (MarkerKind.MasteryRosettaBriar, 0x22200, 5030),
        (MarkerKind.MasteryRosettaLash, 0x10600, 9323),
        (MarkerKind.MasteryCharlottaBeam, 0x21805, 9110),
        (MarkerKind.MasteryCharlottaPulse, 0x21805, 2230),
        (MarkerKind.MasteryGhandagozaShockwave, 0x21800, 18),
        (MarkerKind.MasteryGhandagozaFlamePalm, 0x11500, 5003),
        (MarkerKind.MasteryNarmayaCrescent, 0x11400, 9051),
        (MarkerKind.MasteryLancelotIceBurst, 0x27300, 9100),
        (MarkerKind.MasteryVaneEruption, 0x22000, 9207),
        (MarkerKind.MasteryVaneCounter, 0x20500, 2094),
        (MarkerKind.MasteryPercivalWave, 0x27100, 56),
        (MarkerKind.MasteryPercivalVortex, 0x21801, 2019)
    ];
    foreach (var (marker, bank, effect) in newEffects)
        Check(Map(marker) == (bank, effect), $"Unexpected EST mapping for {marker}.");
    var frost = Profile(MarkerKind.MasteryKatalinaFrostSlash);
    var glacial = Profile(MarkerKind.MasteryKatalinaGlacialBurst);
    var storm = Profile(MarkerKind.MasteryIoStormBolt);
    Check(frost == (false, 34) && glacial == (false, 58) && storm == (false, 56),
        $"Charge-up skip defaults changed: frost {frost}, glacial {glacial}, storm {storm}.");
    Check(Profile(MarkerKind.MasterySiegfriedWyrmCleave).Follow && Profile(MarkerKind.MasteryRackamPiercingRound).Follow &&
          Profile(MarkerKind.MasteryRackamOverpressure).Follow && !Profile(MarkerKind.MasteryRackamPowderkeg).Follow &&
          Profile(MarkerKind.MasteryGallanzaSpearSurge) == (false, 0),
        "Projectiles and pl0500 #1051 must spawn in Mode B; bursts stay in Mode A with no skip.");
    Check((bool)followMi.Invoke(null, [0x10500u, 1051])! && !(bool)followMi.Invoke(null, [0x10500u, 3100])! && !(bool)followMi.Invoke(null, [0x10300u, 5520])!,
        "Only pl0500 #1051 is a follow-anchor effect in the F6 picker.");

    var endBuild = new PlayerBuildStats(Attack: 24_000, CritRate: 50f, CritDamage: 50f, SkillDamageBonus: 0f, SkillCapBonus: 0f,
        NormalCapBonus: 0f, OvermasteryBonus: 0f, SupplementaryChance: 0f);
    var prog = new Progression(new RunRandom(11), default);
    var me = Encounters.ArenaCenter;
    static System.Numerics.Vector3 V(float x, float y, float z) => new(x, y, z);

    // Builds a bridge with one hero and foes at the given offsets from the hero; returns their keys.
    (FakeBridge Game, ActorKey[] Foes, LiveEnemy[] Live) Arena(string name, uint hero, params System.Numerics.Vector3[] offsets)
    {
        var g = new FakeBridge { NaturalKills = false, HoldBosses = true, Attack = 24_000, Build = endBuild, PartyCount = 1,
            PartyMembers = [new(0, name, me, 24_000, 100_000, 100_000, true, hero)] };
        var keys = new ActorKey[offsets.Length];
        var live = new LiveEnemy[offsets.Length];
        for (int i = 0; i < offsets.Length; i++)
        {
            var at = me + offsets[i];
            g.Spawn(i + 1, 0x0500, at, 250, 200f, out _);
            Check(g.Spawn(i + 1, 0x0500, at, 250, 200f, out keys[i]) == SpawnStatus.Spawned, $"{name} foe {i} failed to spawn.");
            g.SetActorHitPoints(keys[i], 900_000_000);
            live[i] = new LiveEnemy(keys[i], at);
        }
        return (g, keys, live);
    }
    long Hp(FakeBridge g, ActorKey k) => g.TryRead(k, out var s) ? s.HitPoints : -1;

    // Siegfried M2 T2: a Combo Finisher on the foe 6m ahead looses Id's slash wave, which pierces the foe 12m out on the
    // same line but misses a foe 6m to the side and a foe 25m away (beyond 14 m/s x 1.2s).
    {
        var (g, foes, live) = Arena("Siegfried", 0x11100u,
            V(0f, 0f, 6f), V(0f, 0f, 12f), V(6f, 0f, 6f), V(0f, 0f, 25f));
        var m = new SkillMasteryLoadout();
        m.SetMasteryRankSandbox(0, SkillMasteryStyle.Essence, 2);
        long[] before = foes.Select(k => Hp(g, k)).ToArray();
        int t = 1;
        m.ProcessCombatEvents(g, g.Frame, prog, live, [], [new(0, CombatEventKind.Hit, me, me + new System.Numerics.Vector3(0f, 0f, 6f), 90_000, false, CritOverflow.HitComboFinisherFlag)], t++);
        for (int k = 0; k < 20; k++) m.ProcessCombatEvents(g, g.Frame, prog, live, [], [], t++);
        Check(g.SpellEffects.Count(e => e.Spell == MarkerKind.MasterySiegfriedWyrmCleave) == 1, "Wyrm Cleave did not launch exactly one Id slash wave.");
        Check(!g.SpellEffects.Any(e => e.Spell == MarkerKind.MasteryAlchemyCollapse), "Siegfried still spawns the old Cagliostro burst.");
        Check(Hp(g, foes[0]) < before[0] && Hp(g, foes[1]) < before[1], "Wyrm Cleave must pierce both foes on its line.");
        Check(Hp(g, foes[2]) == before[2] && Hp(g, foes[3]) == before[3], "Wyrm Cleave hit a foe off its lane or beyond its range.");
        var origin = g.EffectPositions[g.SpellEffects.FindIndex(e => e.Spell == MarkerKind.MasterySiegfriedWyrmCleave)];
        Check(MathF.Abs(origin.Z - (me.Z + 1.5f)) < 0.01f && MathF.Abs(origin.Y - (me.Y + 1f)) < 0.01f,
            $"Wyrm Cleave must start 1.5m ahead at 1m height like Id's shot, got {origin}.");
    }

    // Rackam M2 T2: 6 ranged hits build Salvo Heat, then a Skill hit fires 3 rounds that each pierce both in-line foes once.
    {
        var (g, foes, live) = Arena("Rackam", 0x10300u, V(0f, 0f, 8f), V(0f, 0f, 16f), V(5f, 0f, 10f));
        var m = new SkillMasteryLoadout();
        m.SetMasteryRankSandbox(0, SkillMasteryStyle.Essence, 2);
        var target = me + new System.Numerics.Vector3(0f, 0f, 8f);
        int t = 1;
        for (int h = 0; h < 6; h++)
            m.ProcessCombatEvents(g, g.Frame, prog, live, [], [new(0, CombatEventKind.Hit, me, target, 50_000, false, CritOverflow.HitRangedAttackFlag)], t++);
        long[] before = foes.Select(k => Hp(g, k)).ToArray();
        int damageBefore = g.DamageCalls;
        m.ProcessCombatEvents(g, g.Frame, prog, live, [], [new(0, CombatEventKind.SkillHit, me, target, 80_000, false, CritOverflow.HitSkillAttackFlag)], t++);
        for (int k = 0; k < 24; k++) m.ProcessCombatEvents(g, g.Frame, prog, live, [], [], t++);
        Check(g.SpellEffects.Count(e => e.Spell == MarkerKind.MasteryRackamPiercingRound) == 3, "Mortar Volley must fire exactly 3 piercing rounds.");
        Check(!g.SpellEffects.Any(e => e.Spell == MarkerKind.MasteryCrimsonFlare), "Mortar Volley still spawns static shells on the enemy.");
        Check(Hp(g, foes[0]) < before[0] && Hp(g, foes[1]) < before[1] && Hp(g, foes[2]) == before[2],
            "Mortar Volley rounds must pierce the in-line foes and miss the off-line foe.");
        Check(g.DamageCalls - damageBefore == 6, $"3 rounds x 2 in-line foes must deal 6 hits, got {g.DamageCalls - damageBefore}.");
        var firstRound = g.EffectPositions[g.SpellEffects.FindIndex(e => e.Spell == MarkerKind.MasteryRackamPiercingRound)];
        Check(MathF.Abs(firstRound.Z - (me.Z + 1f)) < 0.01f, $"Rounds must leave Rackam's muzzle, not the enemy (got {firstRound}).");
    }

    // Rackam M3 T2 (Powderkeg) and M1 T2 (Overpressure) use the new effects.
    {
        var (g, _, live) = Arena("Rackam", 0x10300u, V(0f, 0f, 4f));
        var m = new SkillMasteryLoadout();
        m.SetMasteryRankSandbox(0, SkillMasteryStyle.Crux, 2);
        m.SetMasteryRankSandbox(0, SkillMasteryStyle.Insight, 2);
        int t = 1;
        m.ProcessCombatEvents(g, g.Frame, prog, live, [], [new(0, CombatEventKind.Damaged, me, me, 5_000)], t++);
        var target = me + new System.Numerics.Vector3(0f, 0f, 4f);
        m.ProcessCombatEvents(g, g.Frame, prog, live, [], [new(0, CombatEventKind.SkillHit, me, target, 80_000, false, CritOverflow.HitSkillAttackFlag)], t++);
        m.ProcessCombatEvents(g, g.Frame, prog, live, [], [new(0, CombatEventKind.Hit, me, target, 80_000, false, CritOverflow.HitChargedAttackFlag)], t++);
        for (int k = 0; k < 6; k++) m.ProcessCombatEvents(g, g.Frame, prog, live, [], [], t++);
        Check(g.SpellEffects.Any(e => e.Spell == MarkerKind.MasteryRackamPowderkeg), "Powderkeg Counter must use pl0300 #5520.");
        Check(g.SpellEffects.Any(e => e.Spell == MarkerKind.MasteryRackamOverpressure), "Overpressure Round must use pl0500 #1051.");
    }

    // Katalina M2: echo cut every 3rd normal hit (em7300 #2020) and the Frost Sigil Finisher burst (em7300 #1000).
    {
        var (g, _, live) = Arena("Katalina", 0x10200u, V(0f, 0f, 3f));
        var m = new SkillMasteryLoadout();
        m.SetMasteryRankSandbox(0, SkillMasteryStyle.Essence, 2);
        var target = me + new System.Numerics.Vector3(0f, 0f, 3f);
        int t = 1;
        for (int h = 0; h < 3; h++)
            m.ProcessCombatEvents(g, g.Frame, prog, live, [], [new(0, CombatEventKind.Hit, me, target, 40_000)], t++);
        m.ProcessCombatEvents(g, g.Frame, prog, live, [], [new(0, CombatEventKind.SkillHit, me, target, 60_000, false, CritOverflow.HitSkillAttackFlag)], t++);
        m.ProcessCombatEvents(g, g.Frame, prog, live, [], [new(0, CombatEventKind.Hit, me, target, 60_000, false, CritOverflow.HitComboFinisherFlag)], t++);
        for (int k = 0; k < 6; k++) m.ProcessCombatEvents(g, g.Frame, prog, live, [], [], t++);
        Check(g.SpellEffects.Any(e => e.Spell == MarkerKind.MasteryKatalinaFrostSlash), "Katalina M2 T1 must use em7300 #2020.");
        Check(g.SpellEffects.Any(e => e.Spell == MarkerKind.MasteryKatalinaGlacialBurst), "Katalina M2 T2 must use em7300 #1000.");
        Check(!g.SpellEffects.Any(e => e.Spell is MarkerKind.MasteryFrostFang or MarkerKind.MasteryGlacialHowl), "Katalina M2 still uses the summon Managarmr effects.");
    }

    // Io M2: Frost -> Flame -> Storm -> Frost Skill cycle emits Io's Explosion, Lightning chain and Gravity vortex.
    {
        var (g, _, live) = Arena("Io", 0x10400u, V(0f, 0f, 5f), V(2f, 0f, 6f));
        var m = new SkillMasteryLoadout();
        m.SetMasteryRankSandbox(0, SkillMasteryStyle.Essence, 3);
        var target = me + new System.Numerics.Vector3(0f, 0f, 5f);
        int t = 1;
        for (int s = 0; s < 3; s++)
        {
            m.ProcessCombatEvents(g, g.Frame, prog, live, [], [new(0, CombatEventKind.SkillHit, me, target, 60_000, false, CritOverflow.HitSkillAttackFlag)], t);
            for (int k = 0; k < 20; k++) m.ProcessCombatEvents(g, g.Frame, prog, live, [], [], ++t);
        }
        Check(g.SpellEffects.Any(e => e.Spell == MarkerKind.MasteryIoFlameBurst), "Io Frost -> Flame must use Io's Explosion (pl0400 #5023).");
        Check(g.SpellEffects.Any(e => e.Spell == MarkerKind.MasteryIoStormBolt), "Io Flame -> Storm chain must use Io's Lightning (pl0400 #5010).");
        Check(g.SpellEffects.Any(e => e.Spell == MarkerKind.MasteryIoPrismaticVortex), "Io Storm -> Frost vortex must use Io's Gravity orb (pl0400 #5040).");
        Check(!g.SpellEffects.Any(e => e.Spell is MarkerKind.MasteryCrimsonFlare or MarkerKind.MasteryPlasmaSurge or MarkerKind.MasteryAetherBarrage),
            "Io M2 still uses Zeta / Pyet-A effects.");
    }

    // Io M3 T3: 4 Charged Attacks store Choir Orbs, then 7 Skill hits reach Celestial Nova (Flowery Seven empowered impact).
    {
        var (g, _, live) = Arena("Io", 0x10400u, V(0f, 0f, 5f));
        var m = new SkillMasteryLoadout();
        m.SetMasteryRankSandbox(0, SkillMasteryStyle.Crux, 3);
        var target = me + new System.Numerics.Vector3(0f, 0f, 5f);
        int t = 1;
        for (int c = 0; c < 4; c++)
            m.ProcessCombatEvents(g, g.Frame, prog, live, [], [new(0, CombatEventKind.Hit, me, target, 60_000, false, CritOverflow.HitChargedAttackFlag)], t++);
        for (int s = 0; s < 8; s++)
            m.ProcessCombatEvents(g, g.Frame, prog, live, [], [new(0, CombatEventKind.SkillHit, me, target, 60_000, false, CritOverflow.HitSkillAttackFlag)], t++);
        for (int k = 0; k < 6; k++) m.ProcessCombatEvents(g, g.Frame, prog, live, [], [], t++);
        Check(g.SpellEffects.Any(e => e.Spell == MarkerKind.MasteryIoCelestialNova), "Io Celestial Nova must use pl0400 #5076.");
        Check(!g.SpellEffects.Any(e => e.Spell == MarkerKind.MasteryParadiseJudgment), "Io M3 still uses Lucilius' pillar.");
    }

    // Flame Palm must show the wind-up and apply damage at the authored explosion.
    {
        var (g, _, live) = Arena("Ghandagoza", 0x11500, V(0f, 0f, 3f));
        var m = new SkillMasteryLoadout();
        m.SetMasteryRankSandbox(0, SkillMasteryStyle.Crux, 3);
        m.ProcessCombatEvents(g, g.Frame, prog, live, [], [new(0, CombatEventKind.SkillHit, me, live[0].Position, 80_000)], 1);
        for (int tick = 2; tick <= 9; tick++)
            m.ProcessCombatEvents(g, g.Frame, prog, live, [], [], tick);
        Check(g.SpellEffects.Single().Spell == MarkerKind.MasteryGhandagozaFlamePalm && g.DamageCalls == 0,
            "Flame Palm must play its wind-up before dealing damage.");
        m.ProcessCombatEvents(g, g.Frame, prog, live, [], [], 10);
        Check(g.DamageCalls == 1, "Flame Palm did not deal damage at the 0.9s explosion.");
    }

    // Blossom Counter adds two independent +50% stacks before the refreshed window expires.
    {
        var (g, _, live) = Arena("Narmaya", 0x11400, V(0f, 0f, 3f));
        var m = new SkillMasteryLoadout();
        m.SetMasteryRankSandbox(0, SkillMasteryStyle.Crux, 3);
        for (int tick = 1; tick <= 32; tick++)
        {
            CombatEvent[] events = tick switch
            {
                1 or 31 => [new(0, CombatEventKind.SkillHit, me, live[0].Position, 80_000)],
                2 or 32 => [new(0, CombatEventKind.Damaged, me, me, 8_000)],
                _ => []
            };
            m.ProcessCombatEvents(g, g.Frame, prog, live, [], events, tick);
        }
        Span<PartyMemberRuntimeMods> mods = stackalloc PartyMemberRuntimeMods[4];
        m.PopulateMemberMods(g.Frame, mods, 32);
        Check(g.SpellEffects.Count == 0 && g.DamageCalls == 0 &&
            mods[0].NormalPostCapBonusPercent == 100 && mods[0].SkillPostCapBonusPercent == 100 && mods[0].SbaPostCapBonusPercent == 100,
            "Blossom Counter should stack damage across attack types without attacking.");
        mods.Clear();
        m.PopulateMemberMods(g.Frame, mods, 92);
        Check(mods[0].NormalPostCapBonusPercent == 0, "Blossom Counter's damage should expire after six seconds.");
    }

    // Sanctum Wall affects a distant ally with no spell effect.
    {
        var (g, _, live) = Arena("Vane", 0x10900, V(0f, 0f, 3f));
        g.PartyCount = 2;
        g.PartyMembers = [g.PartyMembers![0], new(1, "Ally", me + V(40f, 0f, 0f), 24_000, 100_000, 100_000, true, 0x10000)];
        var m = new SkillMasteryLoadout();
        m.SetMasteryRankSandbox(0, SkillMasteryStyle.Essence, 3);
        for (int tick = 1; tick <= 3; tick++)
            m.ProcessCombatEvents(g, g.Frame, prog, live, [], [new(0, CombatEventKind.SkillHit, me, live[0].Position, 80_000)], tick);
        Span<PartyMemberRuntimeMods> mods = stackalloc PartyMemberRuntimeMods[4];
        m.PopulateMemberMods(g.Frame, mods, 3);
        Check(g.SpellEffects.Count == 0 && mods[1].SkillCdrBonus == 30 && MathF.Abs(mods[1].IncomingDamageReductionFraction - 0.30f) < 0.001f,
            "Sanctum Wall should give the full buff to a distant ally with no VFX.");
    }

    // Cryo Surge's crit proc uses the Rime Pulse effect and radius at tier III only.
    {
        var (g, _, live) = Arena("Lancelot", 0x10800, V(0f, 0f, 3f));
        var m = new SkillMasteryLoadout();
        m.SetMasteryRankSandbox(0, SkillMasteryStyle.Crux, 2);
        for (int tick = 1; tick <= 100; tick++)
            m.ProcessCombatEvents(g, g.Frame, prog, live, [], [new(0, CombatEventKind.CritHit, me, live[0].Position, 80_000, true)], tick);
        Check(g.SpellEffects.Count == 0, "Tier II crits should not emit Cryo Surge pulses.");
        m.SetMasteryRankSandbox(0, SkillMasteryStyle.Crux, 3);
        for (int tick = 101; tick <= 1100; tick++)
            m.ProcessCombatEvents(g, g.Frame, prog, live, [], [new(0, CombatEventKind.CritHit, me, live[0].Position, 80_000, true)], tick);
        Check(g.SpellEffects.Count is >= 20 and <= 65 &&
            g.SpellEffects.All(e => e.Spell == MarkerKind.MasteryFrostFang && e.Radius == 5f),
            "Tier III crits should have a 4% chance to emit the 5m frost pulse.");
    }

    // Catalog text follows the new mechanics.
    Check(SkillMasteryCatalog.Get(HeroMasteryKit.Siegfried, SkillMasteryStyle.Essence).Tier2Desc.Contains("17m", StringComparison.Ordinal) &&
          SkillMasteryCatalog.Get(HeroMasteryKit.Rackam, SkillMasteryStyle.Essence).Tier2Desc.Contains("piercing", StringComparison.Ordinal),
        "Wyrm Cleave / Mortar Volley descriptions do not describe the travelling, piercing shots.");
}

static void RosterMasteryPresentation()
{
    string dll = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "bin", "Release", "net9.0", "gbfr.chaos.survivors.dll"));
    var assembly = System.Reflection.Assembly.LoadFrom(dll);
    var native = assembly.GetType("ChaosSurvivors.NativeBridge", throwOnError: true)!;
    var markerEnum = assembly.GetType("ChaosSurvivors.MarkerKind", throwOnError: true)!;
    const System.Reflection.BindingFlags Flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
    var map = native.GetMethod("TryMapMasterySkillVfx", Flags)!;
    var profile = native.GetMethod("MasteryVfxSpawnProfile", Flags)!;
    int checkedProfiles = 0;
    foreach (var marker in Enum.GetValues<MarkerKind>())
    {
        if (!MasteryPresentation.TryGet(marker, out var authored)) continue;
        object nativeMarker = Enum.Parse(markerEnum, marker.ToString());
        object?[] arguments = [nativeMarker, 0u, 0, 0d];
        Check((bool)map.Invoke(null, arguments)! && (uint)arguments[1]! == authored.BankId &&
            (int)arguments[2]! == authored.EffectId && (double)arguments[3]! == authored.Lifetime, $"Native binding mismatch for {marker}.");
        var nativeProfile = profile.Invoke(null, [nativeMarker])!;
        Check((bool)nativeProfile.GetType().GetProperty("FollowAnchor")!.GetValue(nativeProfile)! == authored.FollowAnchor,
            $"Attachment mismatch for {marker}.");
        checkedProfiles++;
    }
    Check(checkedProfiles == 52, $"Expected 52 audited Mastery effect profiles, got {checkedProfiles}.");

    var player = Encounters.ArenaCenter;
    var site = player + new System.Numerics.Vector3(0f, 0f, 3f);
    (FakeBridge Game, LiveEnemy[] Live) Arena(uint hero)
    {
        var game = new FakeBridge
        {
            NaturalKills = false, HoldBosses = true, Attack = 24_000, PartyCount = 1,
            PartyMembers = [new(0, "Hero", player, 24_000, 100_000, 100_000, true, hero)]
        };
        game.Spawn(1, 0x0500, site, 250, 200f, out _);
        Check(game.Spawn(1, 0x0500, site, 250, 200f, out var target) == SpawnStatus.Spawned, "Mastery fixture target failed to spawn.");
        game.SetActorHitPoints(target, 900_000_000);
        return (game, [new(target, site)]);
    }

    var (seofon, seofonLive) = Arena(0x12200);
    var seofonMastery = new SkillMasteryLoadout();
    seofonMastery.SetMasteryRankSandbox(0, SkillMasteryStyle.Essence, 3);
    seofonMastery.ProcessCombatEvents(seofon, seofon.Frame, seofonLive, [],
        [new(0, CombatEventKind.SbaHit, player, site, 80_000)], 1);
    seofonMastery.ProcessCombatEvents(seofon, seofon.Frame, seofonLive, [],
        [new(0, CombatEventKind.SkillHit, player, site, 80_000)], 2);
    for (int tick = 2; tick <= 7; tick++)
    {
        if (tick > 2) seofonMastery.ProcessCombatEvents(seofon, seofon.Frame, seofonLive, [], [], tick);
        int effects = tick < 5 ? 1 : 2;
        int hits = tick < 4 ? 0 : tick < 7 ? 1 : 2;
        Check(seofon.SpellEffects.Count == effects && seofon.DamageCalls == hits, $"Twin Pillar Gale timing drifted at tick {tick}.");
    }
    Check(seofon.SpellEffects.All(e => e.Spell == MarkerKind.MasterySeofonPillar), "Twin Pillar Gale used the wrong effect.");

    var (fediel, fedielLive) = Arena(0x12900);
    var fedielMastery = new SkillMasteryLoadout();
    fedielMastery.SetMasteryRankSandbox(0, SkillMasteryStyle.Insight, 3);
    for (int tick = 1; tick <= 4; tick++)
        fedielMastery.ProcessCombatEvents(fediel, fediel.Frame, fedielLive, [],
            [new(0, CombatEventKind.Hit, player, site, 80_000)], tick);
    fedielMastery.ProcessCombatEvents(fediel, fediel.Frame, fedielLive, [],
        [new(0, CombatEventKind.Hit, player, site, 80_000, false, CritOverflow.HitComboFinisherFlag)], 5);
    for (int tick = 5; tick <= 10; tick++)
    {
        if (tick > 5) fedielMastery.ProcessCombatEvents(fediel, fediel.Frame, fedielLive, [], [], tick);
        Check(fediel.SpellEffects.Count == (tick - 5) / 2 + 1 && fediel.DamageCalls == (tick - 4) / 2,
            $"Tri-Void Orb timing drifted at tick {tick}.");
    }
    Check(fediel.SpellEffects.All(e => e.Spell == MarkerKind.MasteryFedielOrb), "Tri-Void Orbs used the wrong effect.");

    var (zeta, zetaLive) = Arena(0x11600);
    var zetaMastery = new SkillMasteryLoadout();
    zetaMastery.SetMasteryRankSandbox(0, SkillMasteryStyle.Insight, 2);
    for (int tick = 1; tick <= 3; tick++)
        zetaMastery.ProcessCombatEvents(zeta, zeta.Frame, zetaLive, [],
            [new(0, CombatEventKind.Hit, player, site, 80_000)], tick);
    const int triggerTick = 4;
    zetaMastery.ProcessCombatEvents(zeta, zeta.Frame, zetaLive, [],
        [new(0, CombatEventKind.Hit, player, site, 80_000, false, CritOverflow.HitComboFinisherFlag)], triggerTick);
    Check(zeta.DamageCalls == 0, "Spear Rain damaged the target before its first pulse.");
    int[] impacts = [1, 4, 6, 9, 11, 14];
    for (int offset = 1; offset <= 16; offset++)
    {
        zetaMastery.ProcessCombatEvents(zeta, zeta.Frame, zetaLive, [], [], triggerTick + offset);
        Check(zeta.DamageCalls == impacts.Count(at => at <= offset), $"Spear Rain pulse timing drifted at +{offset} ticks.");
    }
    int originalDamage = SkillMasteryLoadout.ComputeMasteryBurstDamage(zeta.Frame, null, 24_000, 80_000, 0.55f, 2);
    Check(zeta.DamageAmounts.Sum() == originalDamage && zeta.DamageAmounts.Max() - zeta.DamageAmounts.Min() <= 1,
        "Spear Rain did not divide the previous damage evenly across all six pulses.");
    Check(zeta.SpellEffects.Single().Spell == MarkerKind.MasteryZetaDive, "Spear Rain should spawn one native effect.");

    // Tweyen Multilock Tempest + Starfall Quiver T3 explosion
    var (tweyen, tweyenLive) = Arena(0x12300);
    var tweyenMastery = new SkillMasteryLoadout();
    tweyenMastery.SetMasteryRankSandbox(0, SkillMasteryStyle.Insight, 3);
    Span<PartyMemberRuntimeMods> twMods = stackalloc PartyMemberRuntimeMods[4];
    tweyenMastery.PopulateMemberMods(tweyen.Frame, twMods, 1);
    Check(twMods[0].TweyenMultilockExtraArrows == 2, $"Expected +2 Multilock arrows at T3, got {twMods[0].TweyenMultilockExtraArrows}.");
    tweyen.QueueTweyenMultilockCast(0);
    tweyenMastery.ProcessCombatEvents(tweyen, tweyen.Frame, tweyenLive, [],
        [new(0, CombatEventKind.Hit, player, site, 80_000, false, CritOverflow.HitRangedAttackFlag)], 1);
    tweyenMastery.ProcessCombatEvents(tweyen, tweyen.Frame, tweyenLive, [], [], 2);
    twMods.Clear();
    tweyenMastery.PopulateMemberMods(tweyen.Frame, twMods, 2);
    Check(tweyen.SpellEffects.Any(e => e.Spell == MarkerKind.MasteryTweyenCascade) &&
        tweyen.StatusCalls.Any(s => s.StatusId == 1005) &&
        twMods[0].SkillCdrBonus >= 24.9f,
        "Tweyen T3 Explosive Hail did not fire Starlight Cascade with Frostbite and +25% Skill CDR.");

    var (twEss, twEssLive) = Arena(0x12300);
    var twEssMastery = new SkillMasteryLoadout();
    twEssMastery.SetMasteryRankSandbox(0, SkillMasteryStyle.Essence, 3);
    for (int i = 1; i <= 9; i++)
        twEssMastery.ProcessCombatEvents(twEss, twEss.Frame, twEssLive, [],
            [new(0, CombatEventKind.SkillHit, player, site, 80_000, false, CritOverflow.HitSkillAttackFlag)], i);
    twEssMastery.ProcessCombatEvents(twEss, twEss.Frame, twEssLive, [], [], 10);
    Check(twEss.SpellEffects.Any(e => e.Spell == MarkerKind.MasteryTweyenIceExplosion),
        "Tweyen Starfall Quiver T3 should spawn MasteryTweyenIceExplosion.");

    // Sandalphon Insight (Finisher -> Pinion directly, +30% CDR on end)
    var (sandy, sandyLive) = Arena(0x12100);
    var sandyMastery = new SkillMasteryLoadout();
    sandyMastery.SetMasteryRankSandbox(0, SkillMasteryStyle.Insight, 3);
    Span<PartyMemberRuntimeMods> sdMods = stackalloc PartyMemberRuntimeMods[4];
    sandyMastery.ProcessCombatEvents(sandy, sandy.Frame, sandyLive, [],
        [new(0, CombatEventKind.Hit, player, site, 80_000, false, CritOverflow.HitComboFinisherFlag)], 1);
    sandyMastery.PopulateMemberMods(sandy.Frame, sdMods, 1);
    Check(sdMods[0].NormalPostCapBonusPercent >= 27.9f && sdMods[0].SkillCdrBonus >= 19.9f,
        "Sandalphon Insight should grant Pinion and +20% CDR on a single Combo Finisher.");
    sandyMastery.ProcessCombatEvents(sandy, sandy.Frame, sandyLive, [],
        [new(0, CombatEventKind.Hit, player, site, 80_000, false, CritOverflow.HitComboFinisherFlag)], 2);
    Check(sandy.SpellEffects.Any(e => e.Spell == MarkerKind.MasterySandalphonRay),
        "Sandalphon T2 Finisher during Pinion should drop MasterySandalphonRay.");
    sandyMastery.ProcessCombatEvents(sandy, sandy.Frame, sandyLive, [], [], 140);
    sdMods.Clear();
    sandyMastery.PopulateMemberMods(sandy.Frame, sdMods, 140);
    Check(sdMods[0].SkillCdrBonus >= 29.9f,
        $"Sandalphon T3 ending Pinion should grant +30% Skill CDR (got {sdMods[0].SkillCdrBonus}).");

    // Sandalphon Crux (Skill hits advance Chime Lv.1 -> Lv.2 and queue MasterySandalphonToll)
    var (sandyC, sandyCLive) = Arena(0x12100);
    var sandyCMastery = new SkillMasteryLoadout();
    sandyCMastery.SetMasteryRankSandbox(0, SkillMasteryStyle.Crux, 2);
    for (int t = 1; t <= 5; t++)
        sandyCMastery.ProcessCombatEvents(sandyC, sandyC.Frame, sandyCLive, [],
            [new(0, CombatEventKind.SkillHit, player, site, 80_000, false, CritOverflow.HitSkillAttackFlag)], t);
    sandyCMastery.ProcessCombatEvents(sandyC, sandyC.Frame, sandyCLive, [], [], 6);
    Check(sandyC.SpellEffects.Any(e => e.Spell == MarkerKind.MasterySandalphonToll),
        "Sandalphon Crux T2 Skill hits must advance Chime stacks and fire MasterySandalphonToll.");

    // Maglielle Insight T2 Refrain Chain drops 3 staggered magic swords even on a single target
    var (mag, magLive) = Arena(0x12500);
    var magMastery = new SkillMasteryLoadout();
    magMastery.SetMasteryRankSandbox(0, SkillMasteryStyle.Insight, 2);
    for (int i = 0; i < 5; i++)
        magMastery.ProcessCombatEvents(mag, mag.Frame, magLive, [],
            [new(0, CombatEventKind.Hit, player, site, 80_000, false, CritOverflow.HitComboFinisherFlag)], 1 + i);
    magMastery.ProcessCombatEvents(mag, mag.Frame, magLive, [],
        [new(0, CombatEventKind.Hit, player, site, 80_000, false, CritOverflow.HitComboFinisherFlag)], 10);
    for (int t = 11; t <= 16; t++)
        magMastery.ProcessCombatEvents(mag, mag.Frame, magLive, [], [], t);
    Check(mag.SpellEffects.Count(e => e.Spell == MarkerKind.MasteryMaglielleRefrain) == 3,
        $"Maglielle T2 Refrain Chain should drop 3 magic swords, got {mag.SpellEffects.Count(e => e.Spell == MarkerKind.MasteryMaglielleRefrain)}.");
}

static void MasteryReworkAndMultiplicativeCapInvariants()
{
    // 1. Mastery cap bonuses multiply base + Survivors caps: (100 + base) * (1 + bonus/100) - 100.
    Check(MathF.Abs(CritOverflow.ApplyMultiplicativeCap(0f, 25f) - 25f) < 0.001f,
        $"ApplyMultiplicativeCap(0, 25) must be 25, got {CritOverflow.ApplyMultiplicativeCap(0f, 25f)}.");
    Check(MathF.Abs(CritOverflow.ApplyMultiplicativeCap(100f, 25f) - 150f) < 0.001f,
        $"ApplyMultiplicativeCap(100, 25) must be 150, got {CritOverflow.ApplyMultiplicativeCap(100f, 25f)}.");
    Check(MathF.Abs(CritOverflow.ApplyMultiplicativeCap(200f, 20f) - 260f) < 0.001f,
        $"ApplyMultiplicativeCap(200, 20) must be 260, got {CritOverflow.ApplyMultiplicativeCap(200f, 20f)}.");
    Check(MathF.Abs(CritOverflow.ApplyMultiplicativeCap(50f, 0f) - 50f) < 0.001f,
        $"ApplyMultiplicativeCap(50, 0) must be 50, got {CritOverflow.ApplyMultiplicativeCap(50f, 0f)}.");
    Check(MathF.Abs(CritOverflow.ApplyMultiplicativeCap(float.NaN, 25f) - 25f) < 0.001f &&
          MathF.Abs(CritOverflow.ApplyMultiplicativeCap(-80f, 25f) - 25f) < 0.001f &&
          MathF.Abs(CritOverflow.ApplyMultiplicativeCap(100f, float.NaN) - 100f) < 0.001f &&
          MathF.Abs(CritOverflow.ApplyMultiplicativeCap(100f, -10f) - 100f) < 0.001f &&
          MathF.Abs(CritOverflow.ApplyMultiplicativeCap(200f, float.PositiveInfinity) - 200f) < 0.001f,
        "ApplyMultiplicativeCap must sanitize NaN/negative/infinite inputs safely.");
    Check(MathF.Abs(CritOverflow.ApplyMultiplicativeCap(100f, 100_000f) - 50_000f) < 0.01f &&
          MathF.Abs(CritOverflow.ApplyMultiplicativeCap(100_000f, 25f) - 50_000f) < 0.01f,
        "ApplyMultiplicativeCap must cap the resulting bonus at 50,000%.");

    var arenaPos = Encounters.ArenaCenter;
    var prog = new Progression(new RunRandom(11), default);
    var endBuild = new PlayerBuildStats(Attack: 24_000, CritRate: 50f, CritDamage: 50f, SkillDamageBonus: 0f, SkillCapBonus: 0f,
        NormalCapBonus: 0f, OvermasteryBonus: 0f, SupplementaryChance: 0f);

    (FakeBridge Game, ActorKey Foe, LiveEnemy[] Live) HeroArena(string name, uint heroId,
        System.Numerics.Vector3? memberAt = null, System.Numerics.Vector3? foeAt = null)
    {
        var at = memberAt ?? arenaPos;
        var target = foeAt ?? at + new System.Numerics.Vector3(3f, 0f, 0f);
        var game = new FakeBridge
        {
            NaturalKills = false, HoldBosses = true, Attack = 24_000, Build = endBuild, PartyCount = 1,
            PlayerPosition = at,
            PartyMembers = [new(0, name, at, 24_000, 100_000, 100_000, true, heroId)]
        };
        game.Spawn(1, 0x0500, target, 250, 200f, out _);
        Check(game.Spawn(1, 0x0500, target, 250, 200f, out var foe) == SpawnStatus.Spawned, $"{name} foe failed to spawn.");
        game.SetActorHitPoints(foe, 900_000_000);
        return (game, foe, [new LiveEnemy(foe, target)]);
    }

    // 2. AutoPerfectTiming: Insight rank 1 on Siegfried/Ghandagoza/Sandalphon only; Siegfried T3 status & Sandalphon T1 buff.
    Span<PartyMemberRuntimeMods> mods = stackalloc PartyMemberRuntimeMods[4];
    foreach (var (heroId, heroName) in new[] { (0x11100u, "Siegfried"), (0x11500u, "Ghandagoza"), (0x12100u, "Sandalphon") })
    {
        var (g, _, _) = HeroArena(heroName, heroId);
        var rank1 = new SkillMasteryLoadout();
        rank1.SetMasteryRankSandbox(0, SkillMasteryStyle.Insight, 1);
        mods.Clear();
        rank1.PopulateMemberMods(g.Frame, mods, 1);
        Check(mods[0].AutoPerfectTiming, $"{heroName} Insight Rank 1 must set AutoPerfectTiming.");
        foreach (var style in new[] { SkillMasteryStyle.Essence, SkillMasteryStyle.Crux })
        {
            var only = new SkillMasteryLoadout();
            only.SetMasteryRankSandbox(0, style, 1);
            mods.Clear();
            only.PopulateMemberMods(g.Frame, mods, 1);
            Check(!mods[0].AutoPerfectTiming, $"{heroName} {style} alone must not set AutoPerfectTiming.");
        }
    }

    var (siegG, _, siegLive) = HeroArena("Siegfried", 0x11100u);
    var siegFoePos = siegLive[0].Position;
    var sieg = new SkillMasteryLoadout();
    sieg.SetMasteryRankSandbox(0, SkillMasteryStyle.Insight, 3);
    for (int i = 0; i < 7; i++)
        sieg.ProcessCombatEvents(siegG, siegG.Frame, prog, siegLive, [],
            [new(0, CombatEventKind.Hit, arenaPos, siegFoePos, 80_000, true, CritOverflow.HitComboFinisherFlag)], i + 1);
    var siegStatuses = sieg.BuildCustomMasteryStatuses(siegG.Frame, 8);
    Check(siegStatuses.Any(s => s.Name == "Perfect Exec" && s.ShortLabel == "EXEC"),
        "Siegfried T3 Perfect Execution must project the Perfect Exec (EXEC) custom status.");

    var (sandG, _, sandLive) = HeroArena("Sandalphon", 0x12100u);
    var sandFoePos = sandLive[0].Position;
    var sand = new SkillMasteryLoadout();
    sand.SetMasteryRankSandbox(0, SkillMasteryStyle.Insight, 1);
    sand.ProcessCombatEvents(sandG, sandG.Frame, prog, sandLive, [],
        [new(0, CombatEventKind.Hit, arenaPos, sandFoePos, 80_000, true, CritOverflow.HitComboFinisherFlag)], 1);
    mods.Clear();
    sand.PopulateMemberMods(sandG.Frame, mods, 2);
    Check(mods[0].NormalPostCapBonusPercent >= 29.9f,
        $"Sandalphon T1 Flawless Cadence must grant +30% Normal/Skill DMG on a Finisher (got {mods[0].NormalPostCapBonusPercent}).");

    // 3. Io Astral Leyline: 1.0s stand-still anywhere, moving clears below T3, IoFastCharge at rank 2+ inside,
    //    and rank 3 at 4 Starlight drops 10 staggered Rolan pillars wrapping across nearby enemies within 12m.
    var farStand = new System.Numerics.Vector3(15f, 0f, -12f);
    var (ioG, _, ioLive) = HeroArena("Io", 0x10400u, farStand, farStand + new System.Numerics.Vector3(0f, 0f, 3f));
    void PlaceIo(FakeBridge g, System.Numerics.Vector3 pos)
    {
        g.PlayerPosition = pos;
        g.PartyMembers = [new(0, "Io", pos, 24_000, 100_000, 100_000, true, 0x10400u)];
    }
    var ioM1 = new SkillMasteryLoadout();
    ioM1.SetMasteryRankSandbox(0, SkillMasteryStyle.Insight, 1);
    for (int tick = 1; tick <= 11; tick++)
        ioM1.ProcessCombatEvents(ioG, ioG.Frame, prog, ioLive, [], [], tick);
    mods.Clear();
    ioM1.PopulateMemberMods(ioG.Frame, mods, 12);
    Check(mods[0].ChargedPostCapBonusPercent >= 21.9f && mods[0].SkillCapBonus >= 19.9f,
        $"Io standing still for 1.0s at a distant map coordinate must raise Astral Leyline (charged={mods[0].ChargedPostCapBonusPercent}, skillCap={mods[0].SkillCapBonus}).");
    Check(!mods[0].IoFastCharge, "Io Insight Rank 1 must not enable fast charging inside Leyline.");
    var movedStand = farStand + new System.Numerics.Vector3(0.25f, 0f, 0f);
    PlaceIo(ioG, movedStand);
    ioM1.ProcessCombatEvents(ioG, ioG.Frame, prog, ioLive, [], [], 12);
    mods.Clear();
    ioM1.PopulateMemberMods(ioG.Frame, mods, 12);
    Check(mods[0].ChargedPostCapBonusPercent == 0f && mods[0].SkillCapBonus == 0f,
        $"Moving >0.18m must reset StillTicks and clear Astral Leyline below T3 grace (charged={mods[0].ChargedPostCapBonusPercent}, skillCap={mods[0].SkillCapBonus}).");
    for (int tick = 13; tick <= 17; tick++)
        ioM1.ProcessCombatEvents(ioG, ioG.Frame, prog, ioLive, [], [], tick);
    mods.Clear();
    ioM1.PopulateMemberMods(ioG.Frame, mods, 18);
    Check(mods[0].ChargedPostCapBonusPercent == 0f,
        "Astral Leyline must require a fresh 1.0s stand-still after moving >0.18m.");
    for (int tick = 18; tick <= 22; tick++)
        ioM1.ProcessCombatEvents(ioG, ioG.Frame, prog, ioLive, [], [], tick);
    mods.Clear();
    ioM1.PopulateMemberMods(ioG.Frame, mods, 23);
    Check(mods[0].ChargedPostCapBonusPercent >= 21.9f,
        "Astral Leyline did not reactivate after a fresh 1.0s stand-still.");

    var (io2G, _, io2Live) = HeroArena("Io", 0x10400u, farStand, farStand + new System.Numerics.Vector3(0f, 0f, 3f));
    PlaceIo(io2G, farStand);
    var ioM2 = new SkillMasteryLoadout();
    ioM2.SetMasteryRankSandbox(0, SkillMasteryStyle.Insight, 2);
    ioM2.ProcessCombatEvents(io2G, io2G.Frame, prog, io2Live, [], [], 1);
    mods.Clear();
    ioM2.PopulateMemberMods(io2G.Frame, mods, 2);
    Check(!mods[0].IoFastCharge, "Io Rank 2 outside Leyline must not enable fast charging.");
    for (int tick = 2; tick <= 11; tick++)
        ioM2.ProcessCombatEvents(io2G, io2G.Frame, prog, io2Live, [], [], tick);
    mods.Clear();
    ioM2.PopulateMemberMods(io2G.Frame, mods, 12);
    Check(mods[0].IoFastCharge, "Io Rank 2 inside Astral Leyline must enable fast charging.");

    var pillarSite = farStand + new System.Numerics.Vector3(0f, 0f, 5f);
    System.Numerics.Vector3[] ioFoePositions =
    [
        pillarSite + new System.Numerics.Vector3(0.5f, 0f, 0f),
        pillarSite + new System.Numerics.Vector3(3f, 0f, 0f),
        pillarSite + new System.Numerics.Vector3(0f, 0f, 6f),
        pillarSite + new System.Numerics.Vector3(13f, 0f, 0f),
    ];
    var io3G = new FakeBridge
    {
        NaturalKills = false, HoldBosses = true, Attack = 24_000, Build = endBuild, PartyCount = 1,
        PlayerPosition = farStand,
        PartyMembers = [new(0, "Io", farStand, 24_000, 100_000, 100_000, true, 0x10400u)]
    };
    var io3Keys = new ActorKey[ioFoePositions.Length];
    for (int i = 0; i < ioFoePositions.Length; i++)
    {
        io3G.Spawn(i + 1, 0x0500, ioFoePositions[i], 250, 200f, out _);
        Check(io3G.Spawn(i + 1, 0x0500, ioFoePositions[i], 250, 200f, out io3Keys[i]) == SpawnStatus.Spawned, $"Io pillar foe {i} failed to spawn.");
        io3G.SetActorHitPoints(io3Keys[i], 900_000_000);
    }
    LiveEnemy[] io3Live = io3Keys.Select((k, i) => new LiveEnemy(k, ioFoePositions[i])).ToArray();
    var io3M = new SkillMasteryLoadout();
    io3M.SetMasteryRankSandbox(0, SkillMasteryStyle.Insight, 3);
    for (int tick = 1; tick <= 10; tick++)
        io3M.ProcessCombatEvents(io3G, io3G.Frame, prog, io3Live, [], [], tick);
    const int pillarTriggerTick = 14;
    for (int tick = 11; tick <= pillarTriggerTick; tick++)
        io3M.ProcessCombatEvents(io3G, io3G.Frame, prog, io3Live, [],
            [new(0, CombatEventKind.Hit, farStand, pillarSite, 80_000, true, CritOverflow.HitChargedAttackFlag)], tick);
    for (int tick = pillarTriggerTick + 1; tick <= pillarTriggerTick + 12; tick++)
        io3M.ProcessCombatEvents(io3G, io3G.Frame, prog, io3Live, [], [], tick);
    var pillarPositions = new List<System.Numerics.Vector3>();
    for (int i = 0; i < io3G.SpellEffects.Count; i++)
        if (io3G.SpellEffects[i].Spell == MarkerKind.MasteryIoRolanPillar)
            pillarPositions.Add(io3G.EffectPositions[i]);
    Check(pillarPositions.Count == 10, $"Io Astral Leyline T3 must spawn 10 Rolan light pillars, got {pillarPositions.Count}.");
    int[] nearbyCounts = new int[3];
    foreach (var p in pillarPositions)
    {
        float pdx = p.X - pillarSite.X, pdz = p.Z - pillarSite.Z;
        Check(pdx * pdx + pdz * pdz <= 144f + 0.01f, $"Rolan pillar spawned outside 12m of the target site ({p}).");
        int match = -1;
        for (int i = 0; i < 3; i++)
            if (System.Numerics.Vector3.DistanceSquared(p, ioFoePositions[i]) < 0.01f) { match = i; break; }
        Check(match >= 0, $"Rolan pillar targeted an enemy outside 12m or an unknown point ({p}).");
        nearbyCounts[match]++;
    }
    Check(nearbyCounts.All(c => c >= 3) && nearbyCounts.Sum() == 10,
        $"Rolan pillars must wrap across the 3 nearby enemies (counts={string.Join(",", nearbyCounts)}).");
    Check(MasteryPresentation.TryGet(MarkerKind.MasteryIoRolanPillar, out var rolan) &&
          rolan.BankId == 0x10d0200u && rolan.EffectId == 5100 && rolan.EmbeddedMedia &&
          rolan.SoundBank == "so0200_02_00_00" &&
          rolan.SoundEvent == "so0200_ab_pillar_vanish" &&
          rolan.StopEvent == "so0200_ab_pillar_vanish_stop",
        "Io Rolan light pillar presentation must map to so0200 #5100 with embedded Wwise audio.");

    // 4. Rackam Salvo Overclock T3 uses core #51 (0x33) rather than Eugen/Zeta Inferno Lances.
    Check(MasteryPresentation.TryGet(MarkerKind.MasteryRackamSalvoBurst, out var salvo) &&
          salvo.BankId == 0x7c0000u && salvo.EffectId == 0x33 && salvo.Element == MasteryElement.Fire,
        "Rackam Salvo Overclock T3 must use core #51 (0x33) Fire.");
    var (rackG, _, rackLive) = HeroArena("Rackam", 0x10300u);
    var rackPos = rackG.PartyMembers![0].Position;
    var rackTarget = rackLive[0].Position;
    var rack = new SkillMasteryLoadout();
    rack.SetMasteryRankSandbox(0, SkillMasteryStyle.Essence, 3);
    int rackTick = 1;
    for (int i = 0; i < 10; i++)
        rack.ProcessCombatEvents(rackG, rackG.Frame, prog, rackLive, [],
            [new(0, CombatEventKind.Hit, rackPos, rackTarget, 50_000, false, CritOverflow.HitRangedAttackFlag)], rackTick++);
    rack.ProcessCombatEvents(rackG, rackG.Frame, prog, rackLive, [],
        [new(0, CombatEventKind.Hit, rackPos, rackTarget, 70_000, false, CritOverflow.HitChargedAttackFlag)], rackTick++);
    rack.ProcessCombatEvents(rackG, rackG.Frame, prog, rackLive, [],
        [new(0, CombatEventKind.CritHit, rackPos, rackTarget, 80_000, true, CritOverflow.HitRangedAttackFlag)], rackTick++);
    for (int k = 0; k < 6; k++)
        rack.ProcessCombatEvents(rackG, rackG.Frame, prog, rackLive, [], [], rackTick++);
    Check(rackG.SpellEffects.Any(e => e.Spell == MarkerKind.MasteryRackamSalvoBurst),
        "Rackam Salvo Overclock T3 Ranged Crit in Redline must spawn MasteryRackamSalvoBurst (core #51).");
    Check(!rackG.SpellEffects.Any(e => e.Spell == MarkerKind.MasteryInfernoLances),
        "Rackam Salvo Overclock T3 must NOT spawn Eugen/Zeta MasteryInfernoLances.");

    // 5. Updated catalog copy stays aligned with the reworked mechanics.
    var sfDef = SkillMasteryCatalog.Get(HeroMasteryKit.Siegfried, SkillMasteryStyle.Insight);
    Check(sfDef.Name == "Flawless Execution" && sfDef.Tier1Title == "Flawless Rhythm" &&
          sfDef.Tier3Title == "Perfect Execution" &&
          sfDef.TriggerLabel == "Auto-Perfect Timing > Beat 1-7" &&
          sfDef.Tier1Desc.Contains("All-Just 5th", StringComparison.Ordinal) &&
          sfDef.Tier3Desc.Contains("settles to 4", StringComparison.Ordinal),
        "Siegfried Flawless Execution catalog copy drifted.");
    var ghDef = SkillMasteryCatalog.Get(HeroMasteryKit.Ghandagoza, SkillMasteryStyle.Insight);
    Check(ghDef.Name == "Perfect Furnace" && ghDef.Tier3Title == "Titan Haymaker" &&
          ghDef.Tier1Desc.Contains("+8% Charged DMG per stack", StringComparison.Ordinal) &&
          ghDef.Tier2Desc.Contains("+20% multiplicative Normal Cap", StringComparison.Ordinal) &&
          ghDef.Tier3Desc.Contains("+120% Charged DMG", StringComparison.Ordinal),
        "Ghandagoza Perfect Furnace catalog copy drifted.");
    var sdDef = SkillMasteryCatalog.Get(HeroMasteryKit.Sandalphon, SkillMasteryStyle.Insight);
    Check(sdDef.Name == "Flawless Cadence" &&
          sdDef.Tier1Desc.Contains("+30% Normal/Skill DMG", StringComparison.Ordinal) &&
          sdDef.Tier2Desc.Contains("+25% multiplicative Skill Cap", StringComparison.Ordinal) &&
          sdDef.Tier3Desc.Contains("7.5m radiant strike", StringComparison.Ordinal),
        "Sandalphon Flawless Cadence catalog copy drifted.");
    var ioDef = SkillMasteryCatalog.Get(HeroMasteryKit.Io, SkillMasteryStyle.Insight);
    Check(ioDef.Tier1Desc.Contains("Standing in place anywhere for 1.0s", StringComparison.Ordinal) &&
          ioDef.Tier2Desc.Contains("dramatically increases spell charging speed", StringComparison.Ordinal) &&
          ioDef.Tier3Desc.Contains("10 Rolan light pillar explosions", StringComparison.Ordinal),
        "Io Astral Leyline catalog copy drifted.");
    var rackDef = SkillMasteryCatalog.Get(HeroMasteryKit.Rackam, SkillMasteryStyle.Essence);
    Check(rackDef.Tier3Desc.Contains("Redline", StringComparison.Ordinal) &&
          rackDef.Tier3Desc.Contains("3.5m blasts", StringComparison.Ordinal),
        "Rackam Salvo Overclock T3 copy drifted.");
}

static void TrainingDummyScanGate()
{
    const uint ordinaryStage = 0x900;   // p900, the stage of quest 0x401315
    // Ordinary quest, town hubs and the Survivors arena never scan for the practice dummy.
    Check(!TrainingGate.IsCandidate(false, true, false, false, ordinaryStage, true, 0x401315), "A regular quest must not scan for the dummy.");
    Check(!TrainingGate.IsCandidate(false, true, false, false, ordinaryStage, true, 0), "A quest context with another id must not scan.");
    Check(!TrainingGate.IsCandidate(false, true, false, false, TrainingGate.FolcaPhase, false, 0), "Folca must not scan.");
    for (uint seedPh = TrainingGate.SeedhollowPhase; seedPh <= TrainingGate.SeedhollowPhaseLast; seedPh++)
        Check(!TrainingGate.IsCandidate(false, true, false, false, seedPh, false, 0), $"Seedhollow 0x{seedPh:x3} must not scan.");
    Check(!TrainingGate.IsCandidate(false, true, false, false, TrainingGate.ArenaPhase, true, 0x40a332), "The Survivors arena must not scan.");
    Check(!TrainingGate.IsCandidate(true, true, false, false, TrainingGate.TrainingPhase, true, 0x40a332), "The target quest must not scan.");
    Check(!TrainingGate.IsCandidate(false, false, false, false, TrainingGate.TrainingPhase, false, 0), "Online sessions must not scan.");
    Check(!TrainingGate.IsCandidate(false, true, true, false, TrainingGate.TrainingPhase, false, 0), "A faulted bridge must not scan.");
    Check(!TrainingGate.IsCandidate(false, true, false, false, 0, false, 0), "Phase 0 (loading) must not scan.");
    // Practice stage, practice quest and unknown stages with no quest do scan.
    Check(TrainingGate.IsCandidate(false, true, false, false, TrainingGate.TrainingPhase, true, 0x401315), "The practice stage must scan.");
    Check(TrainingGate.IsCandidate(false, true, false, false, ordinaryStage, true, TrainingGate.TrainingQuestId), "The practice quest id must scan.");
    Check(TrainingGate.IsCandidate(false, true, false, false, ordinaryStage, false, 0), "An unknown stage with no quest must scan.");
}

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

static void ExchangeAndRound8Fixes()
{
    // 1. 30-mob roster check (diverse, distinct across tiers, zero overlap with bosses).
    int reqId = 0;
    var enc = new Encounters(new RunRandom(77), 300, 12, () => ++reqId, _ => { });
    var mobBridge = new FakeBridge { NaturalKills = false };
    var seenMobs = new HashSet<int>();
    for (int t = 0; t <= 1620 * RunDirector.TicksPerSecond; t += 180 * RunDirector.TicksPerSecond)
    {
        for (int k = 0; k < 25; k++)
        {
            mobBridge.Advance();
            enc.Observe(mobBridge, mobBridge.Frame.PlayerPosition, t + k);
            enc.Maintain(mobBridge, mobBridge.Frame.PlayerPosition, t + k);
        }
    }
    foreach (var sp in mobBridge.SpawnCalls)
        if (!FakeBridge.IsBoss(sp.Model)) seenMobs.Add(sp.Model);
    Check(seenMobs.Count >= 22, $"Expected wide mob variety across tiers, saw {seenMobs.Count} distinct mobs.");

    // 2. Boss 2x HP scale check (non-boss vs boss spawn scale).
    var bossBridge = new FakeBridge { NaturalKills = false };
    var encBoss = new Encounters(new RunRandom(5), 100, 12, () => ++reqId, _ => { });
    for (int k = 0; k < 20; k++)
    {
        bossBridge.Advance();
        encBoss.Observe(bossBridge, bossBridge.Frame.PlayerPosition, Encounters.BossIntervalSeconds * RunDirector.TicksPerSecond + k);
        encBoss.Maintain(bossBridge, bossBridge.Frame.PlayerPosition, Encounters.BossIntervalSeconds * RunDirector.TicksPerSecond + k);
    }
    var firstMobSpawn = bossBridge.Spawned.First(s => !FakeBridge.IsBoss(s.Model));
    var firstBossSpawn = bossBridge.Spawned.First(s => FakeBridge.IsBoss(s.Model));
    Check(firstBossSpawn.Scale >= firstMobSpawn.Scale * Encounters.BossHealthMultiplier,
        $"Expected {Encounters.BossHealthMultiplier:F1}x boss HP multiplier over mob scale (mob={firstMobSpawn.Scale:F2}, boss={firstBossSpawn.Scale:F2}).");

    // 3. Em7600 BGM/SE suppression filter.
    Check(SurvivorsAudioPolicy.ShouldSuppressBgmEvent("BGM_OugiPL_8st_Out", em7600Active: false) &&
          SurvivorsAudioPolicy.ShouldSuppressBgmEvent("BGM_OugiPL_8st_In", em7600Active: true) &&
          SurvivorsAudioPolicy.ShouldSuppressBgmEvent("BGM_MainMenu_In", em7600Active: true) &&
          SurvivorsAudioPolicy.ShouldSuppressBgmEvent("BGM_OugiPL_Out", em7600Active: true) &&
          !SurvivorsAudioPolicy.ShouldSuppressBgmEvent("BGM_OugiPL_Out", em7600Active: false) &&
          !SurvivorsAudioPolicy.ShouldSuppressBgmEvent("BGM_Battle_In", em7600Active: true),
        "Em7600 BGM suppression filter failed.");
    Check(SurvivorsAudioPolicy.ShouldSuppressSeEvent("em7600_gameover_jingle_on") &&
          SurvivorsAudioPolicy.ShouldSuppressSeEvent("em7600_gameover_jingle_off") &&
          !SurvivorsAudioPolicy.ShouldSuppressSeEvent("ui_system_cmn_decide"),
        "Em7600 SE suppression filter failed.");

    // 4. ExchangeCatalog.Load against real data.i (when present), retuned currency rates, no-arbitrage floor, voucher floor, bulk bundles, and fallback consistency.
    Check(ExchangeCatalog.RupiesPerUnit == 500_000 && ExchangeCatalog.RupiesGoldCost == 500 &&
          ExchangeCatalog.MspPerUnit == 80_000 && ExchangeCatalog.MspGoldCost == 500 &&
          ExchangeCatalog.MaterialPriceMultiplier == 0.40 &&
          ExchangeCatalog.MaxMaterialVouchersPerGold == 0.55,
        "ExchangeCatalog currency bundle rates mismatch.");
    foreach (int r in Enumerable.Range(1, 5))
        foreach (uint sellR in new uint[] { 0, 200, 5_000, 10_000, 15_000, 50_000, 250_000 })
            foreach (uint useMsp in new uint[] { 0, 5_000, 15_000, 50_000 })
                foreach (uint sellV in new uint[] { 0, 1, 30, 50, 100, 200, 300 })
                {
                    int price = ExchangeCatalog.ComputeMaterialGoldPrice(1, 0, r, sellR, useMsp, sellV);
                    Check(price > 0 && price % 5 == 0, $"Invalid material gold price {price} for r={r}, sellR={sellR}, useMsp={useMsp}, sellV={sellV}.");
                    Check(sellR / (double)price <= ExchangeCatalog.MaxMaterialArbitrageRatio * ExchangeCatalog.RupiesPerGold + 1e-6,
                        $"Rupie arbitrage detected: r={r}, sellR={sellR}, price={price}.");
                    Check(useMsp / (double)price <= ExchangeCatalog.MaxMaterialArbitrageRatio * ExchangeCatalog.MspPerGold + 1e-6,
                        $"MSP arbitrage detected: r={r}, useMsp={useMsp}, price={price}.");
                    Check(sellV / (double)price <= ExchangeCatalog.MaxMaterialVouchersPerGold + 1e-6,
                        $"Voucher arbitrage detected: r={r}, sellV={sellV}, price={price}.");
                }
    Check(ExchangeCatalog.ComputeMaterialGoldPrice(1, 6, 1, 1_100, 0, 30) == 55 &&
          ExchangeCatalog.ComputeMaterialGoldPrice(1, 6, 2, 5_300, 0, 50) == 95 &&
          ExchangeCatalog.ComputeMaterialGoldPrice(3, 0, 2, 10_000, 0, 30) == 55 &&
          ExchangeCatalog.ComputeMaterialGoldPrice(3, 0, 4, 15_000, 0, 200) == 365 &&
          ExchangeCatalog.ComputeMaterialGoldPrice(1, 1, 5, 20_000, 0, 300) == 1_360 &&
          ExchangeCatalog.ComputeMaterialGoldPrice(1, 1, 5, 15_000, 0, 250, 16) == 1_260 &&
          ExchangeCatalog.ComputeMaterialGoldPrice(1, 10, 5, 18_000, 0, 250, 14) == 1_320,
        "Expected D2 Rec spot prices: Dragon Scale 55G, Dragon Wing 95G, Copper Spellbook 55G, Gold Spellbook 365G, Damascus 1,360G, Silver Centrum (x16) 1,260G, Ragnite (x14) 1,320G.");

    var fallbackItems = ExchangeCatalog.Load(null);
    Check(fallbackItems.Length >= 5 && fallbackItems[0].Kind == ExchangeKind.Rupies && fallbackItems[1].Kind == ExchangeKind.Msp,
        "ExchangeCatalog fallback failed.");
    string gameDir = @"g:\SteamLibrary\steamapps\common\Granblue Fantasy Relink";
    if (File.Exists(Path.Combine(gameDir, "data.i")))
    {
        var realItems = ExchangeCatalog.Load(gameDir);
        Check(realItems.Length >= 250, $"Expected >=250 Exchange items from data.i, got {realItems.Length}.");
        Check(realItems.All(x => !string.IsNullOrWhiteSpace(x.Name) && x.GoldCostPerUnit > 0 && x.SpriteName.StartsWith("cmn_icitm_", StringComparison.Ordinal)),
            "ExchangeCatalog loaded invalid item entry from data.i.");
        var liveVoucher = ExchangeCatalog.ResolveTransmarvelVoucher(realItems);
        Check(liveVoucher.Code == ExchangeCatalog.TransmarvelVoucherCode && liveVoucher.GoldCostPerUnit == 120,
            $"Expected live Transmarvel Voucher cost 120G, got {liveVoucher.GoldCostPerUnit}G.");
        // Fallback-price consistency against live catalog
        foreach (var fb in fallbackItems.Where(x => x.Kind == ExchangeKind.Material))
        {
            var live = realItems.FirstOrDefault(x => x.Code == fb.Code);
            Check(live is not null && live.GoldCostPerUnit == fb.GoldCostPerUnit,
                $"Fallback drift for {fb.Code}: fallback={fb.GoldCostPerUnit}, live={live?.GoldCostPerUnit}.");
        }
        // Audit live item.tbl snapshot when present (no-arbitrage over every exchangeable item)
        string itemTblPath = Path.Combine(gameDir, @"mods\_dev\gbfr.chaos.survivors\.cache\economy_qa\system\table\item.tbl");
        if (File.Exists(itemTblPath))
        {
            byte[] raw = File.ReadAllBytes(itemTblPath);
            int cnt = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(raw.AsSpan(0, 4));
            var byId = realItems.Where(x => x.Kind == ExchangeKind.Material).ToDictionary(x => x.ItemId);
            for (int i = 0; i < cnt; i++)
            {
                var row = raw.AsSpan(8 + i * 128, 128);
                uint id = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(row.Slice(0x20, 4));
                if (!byId.TryGetValue(id, out var entry)) continue;
                uint sellV = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(row.Slice(0x4c, 4));
                uint sellR = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(row.Slice(0x50, 4));
                uint useMsp = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(row.Slice(0x5c, 4));
                int yieldPerUnit = Math.Max(1, entry.YieldPerUnit);
                Check(sellR * (double)yieldPerUnit / entry.GoldCostPerUnit <= ExchangeCatalog.MaxMaterialArbitrageRatio * ExchangeCatalog.RupiesPerGold + 1e-6,
                    $"Live Rupie arbitrage on {entry.Name}: sellR={sellR} x{yieldPerUnit}, gold={entry.GoldCostPerUnit}.");
                Check(useMsp * (double)yieldPerUnit / entry.GoldCostPerUnit <= ExchangeCatalog.MaxMaterialArbitrageRatio * ExchangeCatalog.MspPerGold + 1e-6,
                    $"Live MSP arbitrage on {entry.Name}: useMsp={useMsp} x{yieldPerUnit}, gold={entry.GoldCostPerUnit}.");
                Check(sellV / (double)entry.GoldCostPerUnit <= ExchangeCatalog.MaxMaterialVouchersPerGold + 1e-6,
                    $"Live voucher arbitrage on {entry.Name}: sellV={sellV}, gold={entry.GoldCostPerUnit}.");
            }
        }
    }

    // 5. RunDirector Exchange Shop transactions (Rupies, MSP, Material, cap refusal, insufficient Gold refusal, rollback on failure).
    using var dir = new TestDirectory();
    var store = new MetaProfileStore(dir.Path, _ => { });
    store.TryGrant(Guid.NewGuid(), 10_000);
    var director = new RunDirector(dir.Path, new SurvivorSettings(1800, 300, 12, 1), _ => { });
    var exBridge = new FakeBridge
    {
        InQuest = false,
        InTown = true,
        GameDirectory = File.Exists(Path.Combine(gameDir, "data.i")) ? gameDir : null,
        NativeRupies = 1_000,
        NativeMsp = 500,
    };
    var hud = Step(director, exBridge, new HudCommand(0, HudAction.OpenMeta, 0));
    Check(hud.ExchangeShop is { Offers.Length: >= 5 }, "Town Hub did not populate ExchangeShop offers.");

    // Buy 2x Rupies bundle (+1,000,000 Rupies for 1,000 Gold)
    hud = Step(director, exBridge, new HudCommand(hud.OfferId, HudAction.ExchangeBuy, 0, ExchangeCatalog.RupieSyntheticId, 2));
    Check(hud.BankedGold == 9_000 && exBridge.NativeRupies == 1_001_000 && hud.ExchangeShop!.MessageKind == 1,
        $"Rupies exchange failed (gold={hud.BankedGold}, rupies={exBridge.NativeRupies}, msg={hud.ExchangeShop?.Message}).");

    // Buy 3x MSP bundle (+240,000 MSP for 1,500 Gold)
    hud = Step(director, exBridge, new HudCommand(hud.OfferId, HudAction.ExchangeBuy, 0, ExchangeCatalog.MspSyntheticId, 3));
    Check(hud.BankedGold == 7_500 && exBridge.NativeMsp == 240_500 && hud.ExchangeShop!.MessageKind == 1,
        $"MSP exchange failed (gold={hud.BankedGold}, msp={exBridge.NativeMsp}).");

    // Buy 5x Material
    var mat = hud.ExchangeShop!.Offers.First(o => o.Item.Kind == ExchangeKind.Material).Item;
    long goldBeforeMat = hud.BankedGold;
    int matYield = 5 * Math.Max(1, mat.YieldPerUnit);
    hud = Step(director, exBridge, new HudCommand(hud.OfferId, HudAction.ExchangeBuy, 0, mat.ItemId, 5));
    Check(hud.BankedGold == goldBeforeMat - (long)mat.GoldCostPerUnit * 5 && exBridge.ItemStock[mat.ItemId] == matYield && hud.ExchangeShop!.MessageKind == 1,
        $"Material exchange failed (gold={hud.BankedGold}, stock={exBridge.ItemStock.GetValueOrDefault(mat.ItemId)}).");

    // Bulk material bundle: Silver Centrum (14_0003) x16 when data.i is present
    if (File.Exists(Path.Combine(gameDir, "data.i")))
    {
        var bundle = hud.ExchangeShop!.Offers.FirstOrDefault(o => o.Item.Kind == ExchangeKind.Material && o.Item.Code == "14_0003")?.Item;
        Check(bundle is not null && bundle.YieldPerUnit == 16,
            $"Expected Silver Centrum (14_0003) bundle of 16 from data.i, got yield={bundle?.YieldPerUnit}.");
        if (bundle is not null)
        {
            long goldBeforeBundle = hud.BankedGold;
            int stockBeforeBundle = exBridge.ItemStock.GetValueOrDefault(bundle.ItemId);
            hud = Step(director, exBridge, new HudCommand(hud.OfferId, HudAction.ExchangeBuy, 0, bundle.ItemId, 2));
            Check(hud.BankedGold == goldBeforeBundle - 2L * bundle.GoldCostPerUnit &&
                  exBridge.ItemStock.GetValueOrDefault(bundle.ItemId) == stockBeforeBundle + 32 &&
                  hud.ExchangeShop!.MessageKind == 1,
                $"Silver Centrum bundle exchange failed (gold={hud.BankedGold}, stock={exBridge.ItemStock.GetValueOrDefault(bundle.ItemId)}, msg={hud.ExchangeShop?.Message}).");

            // Bundle cap refusal (room 39 = 2 bundles, request 3) must not deduct Gold
            exBridge.ItemStock[bundle.ItemId] = 960;
            long goldBeforeBundleCap = hud.BankedGold;
            hud = Step(director, exBridge, new HudCommand(hud.OfferId, HudAction.ExchangeBuy, 0, bundle.ItemId, 3));
            Check(hud.BankedGold == goldBeforeBundleCap && hud.ExchangeShop!.MessageKind == 2 &&
                  exBridge.ItemStock[bundle.ItemId] == 960,
                $"Silver Centrum bundle cap refusal deducted Gold or did not report error (gold={hud.BankedGold}, stock={exBridge.ItemStock[bundle.ItemId]}, msg={hud.ExchangeShop?.Message}).");
        }
    }

    // Cap refusal must not deduct Gold
    exBridge.ItemStock[mat.ItemId] = 998;
    long goldBeforeCap = hud.BankedGold;
    hud = Step(director, exBridge, new HudCommand(hud.OfferId, HudAction.ExchangeBuy, 0, mat.ItemId, 5));
    Check(hud.BankedGold == goldBeforeCap && hud.ExchangeShop!.MessageKind == 2,
        "Cap refusal deducted Gold or did not report error.");

    // Insufficient Gold refusal
    hud = Step(director, exBridge, new HudCommand(hud.OfferId, HudAction.ExchangeBuy, 0, ExchangeCatalog.MspSyntheticId, 500));
    Check(hud.BankedGold == goldBeforeCap && hud.ExchangeShop!.MessageKind == 2,
        "Insufficient Gold refusal failed.");

    // Rollback refund on simulated native grant failure
    exBridge.FailNativeGrants = true;
    hud = Step(director, exBridge, new HudCommand(hud.OfferId, HudAction.ExchangeBuy, 0, ExchangeCatalog.RupieSyntheticId, 1));
    Check(hud.BankedGold == goldBeforeCap && hud.ExchangeShop!.MessageKind == 2,
        $"Expected Gold refund on failed native grant (expected={goldBeforeCap}, got={hud.BankedGold}).");
}

static void FourNewActiveSpellsAndEvolutions()
{
    // 1. Catalog wiring, catalysts (Magnetism, Fortune, Haste, Area), and multi-catalyst lookup.
    Check(Progression.SpellCount == 16, $"Expected 16 active spells, got {Progression.SpellCount}.");
    Check(Progression.GetCatalyst(UpgradeId.EventHorizon) == UpgradeId.Magnetism &&
          Progression.GetEvolutionName(UpgradeId.EventHorizon) == "Singularity Collapse",
        "Event Horizon catalyst/evolution mismatch.");
    Check(Progression.GetCatalyst(UpgradeId.PrismFracture) == UpgradeId.Fortune &&
          Progression.GetEvolutionName(UpgradeId.PrismFracture) == "Kaleidoscope Ruin",
        "Prism Fracture catalyst/evolution mismatch.");
    Check(Progression.GetCatalyst(UpgradeId.Stormcaller) == UpgradeId.Haste &&
          Progression.GetEvolutionName(UpgradeId.Stormcaller) == "Tempest Judgment",
        "Stormcaller catalyst/evolution mismatch.");
    Check(Progression.GetCatalyst(UpgradeId.ResonanceRing) == UpgradeId.Area &&
          Progression.GetEvolutionName(UpgradeId.ResonanceRing) == "Overdrive Pulse",
        "Resonance Ring catalyst/evolution mismatch.");
    Check(Progression.GetSpellsEvolvedBy(UpgradeId.Haste).SequenceEqual([UpgradeId.SwordBarrage, UpgradeId.Stormcaller]) &&
          Progression.GetSpellsEvolvedBy(UpgradeId.Area).SequenceEqual([UpgradeId.Whirlwind, UpgradeId.ResonanceRing]),
        "Shared catalyst mappings incorrect for Haste/Area.");

    // 2. Magnetism synergy on Event Horizon, Luck synergy on Prism Fracture, Duplicator synergy on Resonance Ring.
    var plain = new Progression(new RunRandom(42), default);
    var magProg = new Progression(new RunRandom(42), default);
    magProg.SetPassiveSandbox(UpgradeId.Magnetism, 5);
    Check(SpellScheduler.PreviewMetrics(UpgradeId.EventHorizon, 5, true, magProg).AttackMultiplier >
          SpellScheduler.PreviewMetrics(UpgradeId.EventHorizon, 5, true, plain).AttackMultiplier * 1.39,
        "Magnetism Lv.5 must boost Event Horizon by +40%.");

    var luckProg = new Progression(new RunRandom(42), default);
    luckProg.SetPassiveSandbox(UpgradeId.Fortune, 5);
    Check(SpellScheduler.PreviewMetrics(UpgradeId.PrismFracture, 5, true, luckProg).AttackMultiplier >
          SpellScheduler.PreviewMetrics(UpgradeId.PrismFracture, 5, true, plain).AttackMultiplier,
        "Fortune Lv.5 must boost Prism Fracture via Luck synergy.");

    var dupProg = new Progression(new RunRandom(42), default);
    dupProg.SetPassiveSandbox(UpgradeId.Amount, 3);
    Check(SpellScheduler.PreviewMetrics(UpgradeId.ResonanceRing, 5, false, dupProg).AttackMultiplier >
          SpellScheduler.PreviewMetrics(UpgradeId.ResonanceRing, 5, false, plain).AttackMultiplier * 1.29,
        "Duplicator Lv.3 must boost Resonance Ring by +30%.");

    // 3. Event Horizon (3 pulses + 2.0x #4089 collapse base; 4 pulses + 2.8x + Glaciate evolved).
    var ehGame = new FakeBridge { NaturalKills = false, HoldBosses = true, Attack = 1 };
    var ehPos = ehGame.Frame.PlayerPosition + new System.Numerics.Vector3(3f, 0f, 0f);
    ehGame.Spawn(1, 0x0500, ehPos, 250, 1000f, out _);
    Check(ehGame.Spawn(1, 0x0500, ehPos, 250, 1000f, out var ehEnemy) == SpawnStatus.Spawned, "Event Horizon enemy did not spawn.");
    LiveEnemy[] ehLive = [new(ehEnemy, ehPos)];
    var ehSched = new SpellScheduler(8) { AutoCastEnabled = false };
    var ehProg = new Progression(new RunRandom(1), default);
    ehProg.SetSpellSandbox(UpgradeId.EventHorizon, 5, evolved: true);
    Check(ehSched.CastImmediate(ehGame, ehGame.Frame, ehProg, ehLive, UpgradeId.EventHorizon, tick: 1), "Event Horizon failed to cast.");
    for (int t = 2; t <= 20; t++) ehSched.Cast(ehGame, ehGame.Frame, ehProg, ehLive, t);
    Check(ehSched.Hits == 5, $"Evolved Singularity Collapse must deliver 4 pulses + 1 collapse = 5 hits, got {ehSched.Hits}.");
    int ehIdx = ehGame.SpellEffects.FindLastIndex(e => e.Spell == MarkerKind.EventHorizon);
    Check(ehIdx >= 0 && ehGame.VisualTickets[ehIdx].ImpactRequested && ehGame.StatusCalls.Any(s => s.Actor == ehEnemy && s.StatusId == 1004),
        "Singularity Collapse must request #4089 collapse VFX and apply Glaciate (1004).");

    // 4. Prism Fracture (2-phase shard split + #2702 follow-up).
    var pfGame = new FakeBridge { NaturalKills = false, HoldBosses = true, Attack = 1 };
    var pfPos = pfGame.Frame.PlayerPosition + new System.Numerics.Vector3(3f, 0f, 0f);
    pfGame.Spawn(1, 0x0500, pfPos, 250, 1000f, out _);
    Check(pfGame.Spawn(1, 0x0500, pfPos, 250, 1000f, out var pfEnemy) == SpawnStatus.Spawned, "Prism Fracture enemy did not spawn.");
    LiveEnemy[] pfLive = [new(pfEnemy, pfPos)];
    var pfSched = new SpellScheduler(8) { AutoCastEnabled = false };
    var pfProg = new Progression(new RunRandom(2), default);
    pfProg.SetSpellSandbox(UpgradeId.PrismFracture, 5, evolved: true);
    Check(pfSched.CastImmediate(pfGame, pfGame.Frame, pfProg, pfLive, UpgradeId.PrismFracture, tick: 1), "Prism Fracture failed to cast.");
    for (int t = 2; t <= 12; t++) pfSched.Cast(pfGame, pfGame.Frame, pfProg, pfLive, t);
    int pfIdx = pfGame.SpellEffects.FindLastIndex(e => e.Spell == MarkerKind.PrismFracture);
    Check(pfSched.Hits == 2 && pfIdx >= 0 && pfGame.VisualTickets[pfIdx].ImpactRequested,
        $"Kaleidoscope Ruin must deal 2-phase shard + aftershock hits and trigger #2702 (hits={pfSched.Hits}).");

    // 5. Stormcaller (base 1 hit vs evolved 2-phase bolt + thunderclap).
    var scGame = new FakeBridge { NaturalKills = false, HoldBosses = true, Attack = 1 };
    var scPos = scGame.Frame.PlayerPosition + new System.Numerics.Vector3(4f, 0f, 0f);
    scGame.Spawn(1, 0x0500, scPos, 250, 1000f, out _);
    Check(scGame.Spawn(1, 0x0500, scPos, 250, 1000f, out var scEnemy) == SpawnStatus.Spawned, "Stormcaller enemy did not spawn.");
    LiveEnemy[] scLive = [new(scEnemy, scPos)];
    var scSched = new SpellScheduler(8) { AutoCastEnabled = false };
    var scProg = new Progression(new RunRandom(3), default);
    scProg.SetSpellSandbox(UpgradeId.Stormcaller, 5, evolved: false);
    Check(scSched.CastImmediate(scGame, scGame.Frame, scProg, scLive, UpgradeId.Stormcaller, tick: 1), "Base Stormcaller failed to cast.");
    for (int t = 2; t <= 6; t++) scSched.Cast(scGame, scGame.Frame, scProg, scLive, t);
    Check(scSched.Hits == 1, $"Base Stormcaller must deal 1 hit, got {scSched.Hits}.");
    scProg.SetSpellSandbox(UpgradeId.Stormcaller, 5, evolved: true);
    Check(scSched.CastImmediate(scGame, scGame.Frame, scProg, scLive, UpgradeId.Stormcaller, tick: 10), "Evolved Stormcaller failed to cast.");
    for (int t = 11; t <= 30; t++) scSched.Cast(scGame, scGame.Frame, scProg, scLive, t);
    Check(scSched.Hits == 3, $"Evolved Tempest Judgment must add 2 hits (bolt + thunderclap => 3 total), got {scSched.Hits}.");

    // 6. Resonance Ring (player-following 3-pulse wave in evolved).
    var rrGame = new FakeBridge { NaturalKills = false, HoldBosses = true, Attack = 1 };
    var rrPos = rrGame.Frame.PlayerPosition + new System.Numerics.Vector3(5f, 0f, 0f);
    rrGame.Spawn(1, 0x0500, rrPos, 250, 1000f, out _);
    Check(rrGame.Spawn(1, 0x0500, rrPos, 250, 1000f, out var rrEnemy) == SpawnStatus.Spawned, "Resonance Ring enemy did not spawn.");
    LiveEnemy[] rrLive = [new(rrEnemy, rrPos)];
    var rrSched = new SpellScheduler(8) { AutoCastEnabled = false };
    var rrProg = new Progression(new RunRandom(4), default);
    rrProg.SetSpellSandbox(UpgradeId.ResonanceRing, 5, evolved: true);
    Check(rrSched.CastImmediate(rrGame, rrGame.Frame, rrProg, rrLive, UpgradeId.ResonanceRing, tick: 1), "Resonance Ring failed to cast.");
    for (int t = 2; t <= 12; t++) rrSched.Cast(rrGame, rrGame.Frame, rrProg, rrLive, t);
    Check(rrSched.Hits == 3, $"Evolved Overdrive Pulse must deal 3 rapid wave hits, got {rrSched.Hits}.");
}

static void ExcitementPhase1And2Invariants()
{
    // 1. PRD solver: the expected success rate of the PRD sequence matches the nominal chance within 1e-4.
    foreach (double nominal in new[] { 0.08, 0.16, 0.32, 0.02, 0.06, 0.10 })
    {
        double c = RewardOdds.SolvePrdC(nominal);
        Check(c > 0.0 && c <= nominal, $"PRD constant for nominal {nominal} was out of range (c={c}).");
        double expectedAttempts = 0.0;
        double survival = 1.0;
        int maxAttempts = (int)Math.Ceiling(1.0 / c) + 1;
        for (int n = 1; n <= maxAttempts && survival > 0.0; n++)
        {
            expectedAttempts += survival;
            survival *= 1.0 - Math.Min(1.0, c * n);
        }
        double rate = 1.0 / expectedAttempts;
        Check(Math.Abs(rate - nominal) < 1e-4, $"PRD expected rate for nominal {nominal} was {rate}.");
    }

    // 2. 2,000-chest Monte Carlo: hard pity caps hold, 5x appears at Luck 1, guaranteed rolls are >= 3x.
    var mcRng = new RunRandom(12345);
    var pity = default(ChestPityState);
    int maxDry3 = 0, maxDry5 = 0, count1 = 0, count3 = 0, count5 = 0;
    for (int i = 0; i < 2000; i++)
    {
        int tier = RewardOdds.RollChestTier(1f, ref pity, mcRng);
        Check(tier is 1 or 3 or 5, $"RollChestTier returned invalid tier {tier}.");
        maxDry3 = Math.Max(maxDry3, pity.Dry3);
        maxDry5 = Math.Max(maxDry5, pity.Dry5);
        if (tier == 1) count1++;
        else if (tier == 3) count3++;
        else count5++;
    }
    Check(maxDry3 <= RewardOdds.HardPity3, $"Dry3 exceeded hard pity ({maxDry3} > {RewardOdds.HardPity3}).");
    Check(maxDry5 <= RewardOdds.HardPity5, $"Dry5 exceeded hard pity ({maxDry5} > {RewardOdds.HardPity5}).");
    Check(count5 > 0 && count3 > 0 && count1 > 0, $"Monte Carlo tiers missing (1x={count1}, 3x={count3}, 5x={count5}).");
    Check(RewardOdds.CurrentChance(0.02, RewardOdds.HardPity5, RewardOdds.SoftPity5, RewardOdds.SoftStep5, RewardOdds.HardPity5) >= 1.0 &&
          RewardOdds.CurrentChance(0.08, RewardOdds.HardPity3, RewardOdds.SoftPity3, RewardOdds.SoftStep3, RewardOdds.HardPity3) >= 1.0,
        "Hard pity did not force a 100% chance.");
    var guaranteeRng = new RunRandom(54321);
    var guaranteePity = default(ChestPityState);
    int guaranteedTriple = 0;
    for (int i = 0; i < 100; i++)
    {
        int tier = RewardOdds.RollChestTier(1f, ref guaranteePity, guaranteeRng, guaranteeAtLeastTriple: true);
        Check(tier is 3 or 5, $"Guaranteed chest roll returned {tier}.");
        if (tier >= 3) guaranteedTriple++;
    }
    Check(guaranteedTriple == 100, $"Guaranteed chest rolls below 3x ({guaranteedTriple}/100).");

    // 3. Chest odds use an isolated _rewardRng and do not disturb the main _random upgrade draft stream.
    int isolatedRewardSeed = 0;
    for (int seedCandidate = 1; seedCandidate < 10_000 && isolatedRewardSeed == 0; seedCandidate++)
    {
        var probe = new Progression(new RunRandom(1234), default, default, seedCandidate);
        if (probe.CollectTreasureBox(30).RollCount == 1)
            isolatedRewardSeed = seedCandidate;
    }
    Check(isolatedRewardSeed != 0, "Could not find a reward seed whose first chest is 1x.");
    var draftA = new Progression(new RunRandom(5555), default, default, isolatedRewardSeed);
    var draftB = new Progression(new RunRandom(5555), default, default, isolatedRewardSeed);
    draftA.AddExperience(100_000);
    draftB.AddExperience(100_000);
    Check(draftA.PendingChoices > 5 && draftA.PendingChoices == draftB.PendingChoices,
        $"Level-up pending choices were not seeded equally ({draftA.PendingChoices} vs {draftB.PendingChoices}).");
    var oneChest = draftA.CollectTreasureBox(30);
    Check(oneChest.RollCount == 1 && draftA.ChestsOpened == 1 && draftB.ChestsOpened == 0,
        "Isolated 1x chest roll did not stay on progression A only.");
    Check(draftB.GetRewardOddsSnapshot().Dry3 == 0 && draftB.GetRewardOddsSnapshot().Dry5 == 0,
        "Chest pity leaked into the untouched progression.");
    for (int round = 0; round < 5; round++)
    {
        Check(draftA.Offer() && draftB.Offer(), $"Upgrade offer failed at round {round}.");
        Check(draftA.Cards.Length == draftB.Cards.Length && draftA.Cards.Length > 0, "Offer card counts diverged.");
        for (int i = 0; i < draftA.Cards.Length; i++)
            Check(draftA.Cards[i].Title == draftB.Cards[i].Title && draftA.Cards[i].Rank == draftB.Cards[i].Rank,
                $"Upgrade draft diverged after isolated chest rolls (round {round}, slot {i}: '{draftA.Cards[i].Title}' vs '{draftB.Cards[i].Title}').");
        Check(draftA.Select(0) && draftB.Select(0), "Select failed while comparing draft streams.");
    }

    // 4. Fakeout shells are upward-only and 1x chests never fake out.
    var fakeRng = new RunRandom(777);
    int fake3 = 0, fake5 = 0;
    for (int i = 0; i < 5000; i++)
    {
        RewardOdds.RollFakeout(1, fakeRng, out int shell1, out bool fake1);
        Check(!fake1 && shell1 == 1, $"1x chest faked out as shell {shell1}.");
        RewardOdds.RollFakeout(3, fakeRng, out int shell3, out bool fake3Flag);
        Check(shell3 is 1 or 3 && shell3 <= 3, $"3x fakeout shell was {shell3}.");
        Check(fake3Flag == (shell3 == 1), "3x fakeout flag disagreed with shell tier.");
        if (fake3Flag) fake3++;
        RewardOdds.RollFakeout(5, fakeRng, out int shell5, out bool fake5Flag);
        Check(shell5 is 3 or 5 && shell5 <= 5, $"5x fakeout shell was {shell5}.");
        Check(fake5Flag == (shell5 == 3), "5x fakeout flag disagreed with shell tier.");
        if (fake5Flag) fake5++;
    }
    Check(fake3 > 0 && fake5 > 0, $"Expected fakeouts to occur (3x={fake3}, 5x={fake5}).");

    // 5. 1x fast-path and fakeout crack timings stay ahead of the real shell burst.
    Check(TreasureRevealTiming.FullRevealSeconds(1, 1) <= 1.2f,
        $"1x fast-path reveal was {TreasureRevealTiming.FullRevealSeconds(1, 1)}s.");
    Check(TreasureRevealTiming.DropDuration(1) <= 0.22f &&
          TreasureRevealTiming.DropDuration(1) < TreasureRevealTiming.DropDuration(3),
        "1x chest drop duration did not use the shorter fast-path.");
    Check(TreasureRevealTiming.FakeoutCrackSecondsFor(1) == 0f, "1x chest must not schedule a fakeout crack.");
    Check(TreasureRevealTiming.FakeoutCrackSecondsFor(3) > 0f &&
          TreasureRevealTiming.FakeoutCrackSecondsFor(3) < TreasureRevealTiming.BurstStart(3),
        $"3x fakeout crack ({TreasureRevealTiming.FakeoutCrackSecondsFor(3)}) must precede burst ({TreasureRevealTiming.BurstStart(3)}).");
    Check(TreasureRevealTiming.FakeoutCrackSecondsFor(5) > 0f &&
          TreasureRevealTiming.FakeoutCrackSecondsFor(5) < TreasureRevealTiming.BurstStart(5),
        $"5x fakeout crack ({TreasureRevealTiming.FakeoutCrackSecondsFor(5)}) must precede burst ({TreasureRevealTiming.BurstStart(5)}).");
    Check(TreasureRevealTiming.CanSkip(TreasureRevealTiming.SkipMinSeconds(1), 1, 1) &&
          !TreasureRevealTiming.CanSkip(TreasureRevealTiming.FullRevealSeconds(1, 1), 1, 1),
        "1x skip window did not open and close as expected.");

    // 6. FeverState: charge, ignite, haste/gold multipliers, recovery lockout, idle decay and ForceIgnite.
    var fever = new FeverState();
    Check(fever.Meter == 0f && !fever.IsActive && fever.FeverCount == 0 && fever.RemainingSeconds == 0f,
        "Fresh FeverState was not empty.");
    Check(Math.Abs(fever.SpellCooldownMultiplier - 1f) < 1e-6f && Math.Abs(fever.MobGoldFactor - 1.0) < 1e-9,
        "Idle Fever multipliers were not neutral.");
    fever.AddCharge(99f);
    Check(!fever.IsActive && Math.Abs(fever.Meter - 99f) < 1e-4f && fever.FeverCount == 0,
        "Fever ignited before reaching a full meter.");
    fever.AddCharge(1f);
    Check(fever.IsActive && fever.FeverCount == 1 && fever.JustIgnited && fever.Meter == FeverState.MeterMax &&
          Math.Abs(fever.RemainingSeconds - FeverState.DefaultDurationSeconds) < 1e-4f,
        $"Fever did not ignite at full meter (active={fever.IsActive}, count={fever.FeverCount}, remaining={fever.RemainingSeconds}).");
    Check(Math.Abs(fever.SpellCooldownMultiplier - 1f / FeverState.SpellHasteFactor) < 1e-5f &&
          Math.Abs(fever.MobGoldFactor - FeverState.MobGoldMultiplier) < 1e-9,
        "Active Fever multipliers were wrong.");
    fever.AddCharge(50f);
    Check(fever.IsActive && fever.FeverCount == 1 &&
          Math.Abs(fever.RemainingSeconds - FeverState.DefaultDurationSeconds) < 1e-4f,
        "AddCharge while active changed the active Fever window.");
    fever.Step(0.1);
    Check(!fever.JustIgnited && Math.Abs(fever.RemainingSeconds - (FeverState.DefaultDurationSeconds - 0.1f)) < 1e-3f,
        $"Fever Step did not tick down cleanly (remaining={fever.RemainingSeconds}).");
    int expirySteps = 0;
    while (fever.IsActive && expirySteps++ < 300)
        fever.Step(0.1);
    Check(!fever.IsActive && fever.RemainingSeconds == 0f && fever.Meter == 0f &&
          fever.RecoverySeconds > FeverState.RecoveryCooldownSeconds - 0.15f &&
          fever.RecoverySeconds <= FeverState.RecoveryCooldownSeconds,
        $"Fever did not enter recovery after expiring (active={fever.IsActive}, recovery={fever.RecoverySeconds}).");
    Check(Math.Abs(fever.SpellCooldownMultiplier - 1f) < 1e-6f && Math.Abs(fever.MobGoldFactor - 1.0) < 1e-9,
        "Expired Fever kept its multipliers.");
    fever.AddCharge(50f);
    Check(fever.Meter == 0f && !fever.IsActive, "AddCharge bypassed the recovery lockout.");
    for (int i = 0; i < 61; i++)
        fever.Step(0.1);
    Check(fever.RecoverySeconds == 0f, "Fever recovery did not finish.");
    fever.AddCharge(40f);
    Check(Math.Abs(fever.Meter - 40f) < 1e-4f && !fever.IsActive, "Fever meter did not charge after recovery.");
    for (int i = 0; i < 25; i++)
        fever.Step(0.1);
    Check(Math.Abs(fever.Meter - 40f) < 1e-3f, $"Fever decayed during idle grace (meter={fever.Meter}).");
    for (int i = 0; i < 25; i++)
        fever.Step(0.1);
    Check(fever.Meter < 40f && fever.Meter > 33f, $"Idle Fever decay was out of range (meter={fever.Meter}).");
    var forced = new FeverState();
    forced.ForceIgnite(90f);
    Check(forced.IsActive && forced.FeverCount == 1 && forced.JustIgnited && Math.Abs(forced.RemainingSeconds - 90f) < 1e-4f,
        "ForceIgnite did not ignite for 90s.");
    forced.Step(0.1);
    Check(!forced.JustIgnited, "ForceIgnite JustIgnited survived a step.");
    forced.ForceIgnite(120f);
    Check(forced.IsActive && forced.FeverCount == 1 && !forced.JustIgnited && Math.Abs(forced.RemainingSeconds - 120f) < 1e-4f,
        $"ForceIgnite while active did not extend cleanly (count={forced.FeverCount}, remaining={forced.RemainingSeconds}).");
    forced.Reset();
    Check(!forced.IsActive && forced.Meter == 0f && forced.FeverCount == 0 && forced.RemainingSeconds == 0f && forced.RecoverySeconds == 0f,
        "FeverState.Reset did not clear state.");

    // 7. FieldEvents: Supply Vault kill milestones and the Golden Mimic spawn/escape/kill lifecycle.
    Check(FieldEvents.MimicModelId == 0x0600, $"Unexpected Golden Mimic model id 0x{FieldEvents.MimicModelId:X4}.");
    int fieldReqId = 0;
    var vaultEvents = new FieldEvents(new RunRandom(2468), () => ++fieldReqId, _ => { });
    Check(vaultEvents.NextVaultKills >= FieldEvents.VaultMinKills && vaultEvents.NextVaultKills <= FieldEvents.VaultMaxKills,
        $"Initial Supply Vault threshold was out of range ({vaultEvents.NextVaultKills}).");
    var vaultGame = new FakeBridge { NaturalKills = false };
    int vaultFirstTarget = vaultEvents.NextVaultKills;
    int vaultTick = 0;
    for (int tick = 1; tick <= 100 && vaultEvents.VaultsSpawned == 0; tick++)
    {
        vaultGame.Advance();
        vaultEvents.Step(vaultGame, vaultGame.Frame.PlayerPosition, tick, 1, 50);
        if (!vaultEvents.VaultTriggeredThisTick) continue;
        vaultTick = tick;
        Check(vaultEvents.VaultsSpawned == 1, $"Vault trigger count was {vaultEvents.VaultsSpawned}.");
        Check(vaultEvents.TotalMobKills >= vaultFirstTarget, "Vault triggered before reaching its kill threshold.");
        Check(vaultEvents.NextVaultKills > vaultFirstTarget, "Next Supply Vault threshold did not advance.");
        Check(vaultEvents.KillsTowardVault >= 0 && vaultEvents.KillsTowardVault < 50,
            $"Kills toward the next vault was out of range ({vaultEvents.KillsTowardVault}).");
    }
    Check(vaultTick > 0, "Supply Vault never triggered within 5,000 kills.");
    vaultGame.Advance();
    vaultEvents.Step(vaultGame, vaultGame.Frame.PlayerPosition, vaultTick + 1, 1, 0);
    Check(!vaultEvents.VaultTriggeredThisTick && vaultEvents.VaultsSpawned == 1, "Vault re-triggered on an idle tick.");

    int escapeReqId = 0;
    var escapeEvents = new FieldEvents(new RunRandom(13579), () => ++escapeReqId, _ => { });
    var escapeGame = new FakeBridge { NaturalKills = false, HoldBosses = true };
    int mimicSpawnTick = 0;
    for (int tick = 1; tick <= 9000 && mimicSpawnTick == 0; tick++)
    {
        escapeGame.Advance();
        escapeEvents.Step(escapeGame, escapeGame.Frame.PlayerPosition, tick, 1, 0);
        if (!escapeEvents.MimicAlertThisTick) continue;
        mimicSpawnTick = tick;
        Check(escapeEvents.MimicCutInId == 1, $"Mimic cut-in id was {escapeEvents.MimicCutInId}.");
        Check(escapeEvents.MimicPresent, "Mimic was not marked present on its alert tick.");
        Check(escapeEvents.MimicsSlain == 0 && escapeEvents.LastMimicGoldBase == 0, "Mimic alert reported a kill.");
        Check(escapeGame.SpawnCalls.Any(c => c.Model == FieldEvents.MimicModelId) &&
              escapeGame.Spawned.Any(s => s.Model == FieldEvents.MimicModelId),
            "Golden Mimic spawn did not use the verified Slime model 0x0600.");
        Check(escapeEvents.TryGetMimicLiveEnemy(out var mimicEnemy) && escapeGame.TryRead(mimicEnemy.Key, out _),
            "Live Mimic enemy was not readable through TryGetMimicLiveEnemy.");
        Check(Math.Abs(escapeEvents.MimicRemainingSeconds(tick) - 18f) < 1e-3f,
            $"Mimic escape timer was not 18s ({escapeEvents.MimicRemainingSeconds(tick)}).");
    }
    Check(mimicSpawnTick > 0, "Golden Mimic never spawned within 15 minutes.");
    Check(mimicSpawnTick >= FieldEvents.MimicMinDelayTicks, $"Mimic spawned too early (tick {mimicSpawnTick}).");
    int escapeTick = mimicSpawnTick + FieldEvents.MimicFleeTicks;
    for (int tick = mimicSpawnTick + 1; tick <= escapeTick; tick++)
    {
        escapeGame.Advance();
        escapeEvents.Step(escapeGame, escapeGame.Frame.PlayerPosition, tick, 1, 0);
        if (tick < escapeTick)
            Check(!escapeEvents.MimicEscapedThisTick && !escapeEvents.MimicKilledThisTick && escapeEvents.MimicPresent,
                $"Mimic ended early at tick {tick} (escape tick {escapeTick}).");
    }
    Check(escapeEvents.MimicEscapedThisTick && !escapeEvents.MimicKilledThisTick, "Mimic did not escape at spawn + MimicFleeTicks.");
    Check(!escapeEvents.MimicPresent && escapeEvents.MimicsSlain == 0 && escapeEvents.LastMimicGoldBase == 0,
        "Escaped Mimic was counted as slain or awarded gold.");
    Check(escapeGame.RetireCalls >= 1, "Escaped Mimic was not retired.");

    int killReqId = 0;
    var killEvents = new FieldEvents(new RunRandom(97531), () => ++killReqId, _ => { });
    var killGame = new FakeBridge { NaturalKills = false, HoldBosses = true };
    int killSpawnTick = 0;
    for (int tick = 1; tick <= 9000 && killSpawnTick == 0; tick++)
    {
        killGame.Advance();
        killEvents.Step(killGame, killGame.Frame.PlayerPosition, tick, 1, 0);
        if (killEvents.MimicAlertThisTick)
            killSpawnTick = tick;
    }
    Check(killSpawnTick > 0, "Golden Mimic never spawned for the kill test.");
    Check(killEvents.TryGetMimicLiveEnemy(out var killMimic), "Kill-test Mimic was not exposed as a live enemy.");
    killGame.SetActorHitPoints(killMimic.Key, 0);
    killGame.Advance();
    killEvents.Step(killGame, killGame.Frame.PlayerPosition, killSpawnTick + 1, 1, 0);
    Check(killEvents.MimicKilledThisTick && !killEvents.MimicEscapedThisTick, "Killing the Mimic did not report a kill tick.");
    Check(killEvents.MimicsSlain == 1 && !killEvents.MimicPresent,
        $"Mimic kill state was wrong (slain={killEvents.MimicsSlain}, present={killEvents.MimicPresent}).");
    Check(killEvents.LastMimicGoldBase is >= 140 and <= 220, $"Mimic base gold was out of range ({killEvents.LastMimicGoldBase}).");
    Check(killEvents.MimicRemainingSeconds(killSpawnTick + 1) == 0f, "Slain Mimic kept an escape timer.");
    Check(killGame.RetireCalls >= 1, "Slain Mimic was not retired.");

    // 8. MetaProfileStore.TrySaveRunMeta round-trips pity/mimic/best gold without touching currency or ranks,
    //    and legacy v1 JSON missing the new fields loads them as zero.
    using (var metaDir = new TestDirectory())
    {
        var store = new MetaProfileStore(metaDir.Path, _ => { });
        Check(store.TryGrant(Guid.NewGuid(), 500), "Could not seed profile currency.");
        Check(store.TryPurchase(MetaIds.Might), "Could not seed a profile rank.");
        var before = store.Snapshot;
        Check(before.Currency == 470 && before.Might == 1, $"Seeded profile snapshot was wrong ({before}).");
        Check(store.TrySaveRunMeta(new ChestPityState { Dry3 = 3, Dry5 = 7 }, 2, 12_345),
            "TrySaveRunMeta failed on a healthy profile.");
        Check(store.ChestPity.Dry3 == 3 && store.ChestPity.Dry5 == 7, "TrySaveRunMeta did not update chest pity in memory.");
        Check(store.TotalMimicKills == 2 && store.BestRunGold == 12_345, "TrySaveRunMeta did not update mimic/best gold in memory.");
        Check(store.Snapshot == before, "TrySaveRunMeta modified currency or ranks.");
        var reloaded = new MetaProfileStore(metaDir.Path, _ => { });
        Check(reloaded.Snapshot == before && reloaded.ChestPity.Dry3 == 3 && reloaded.ChestPity.Dry5 == 7 &&
              reloaded.TotalMimicKills == 2 && reloaded.BestRunGold == 12_345,
            "TrySaveRunMeta did not round-trip to disk.");
        Check(reloaded.TrySaveRunMeta(new ChestPityState { Dry3 = 99, Dry5 = 99 }, 1, 100),
            "Second TrySaveRunMeta failed.");
        Check(reloaded.ChestPity.Dry3 == RewardOdds.HardPity3 && reloaded.ChestPity.Dry5 == RewardOdds.HardPity5,
            $"TrySaveRunMeta did not clamp pity (dry3={reloaded.ChestPity.Dry3}, dry5={reloaded.ChestPity.Dry5}).");
        Check(reloaded.TotalMimicKills == 3 && reloaded.BestRunGold == 12_345 && reloaded.Snapshot == before,
            "TrySaveRunMeta lost mimic totals, lowered best gold, or touched currency/ranks.");
        var reloadedAgain = new MetaProfileStore(metaDir.Path, _ => { });
        Check(reloadedAgain.ChestPity.Dry3 == RewardOdds.HardPity3 && reloadedAgain.ChestPity.Dry5 == RewardOdds.HardPity5 &&
              reloadedAgain.TotalMimicKills == 3 && reloadedAgain.BestRunGold == 12_345 && reloadedAgain.Snapshot == before,
            "Clamped TrySaveRunMeta did not persist.");
    }
    using (var legacyDir = new TestDirectory())
    {
        string legacyJson = $$"""
        {
          "schemaVersion": 1,
          "currency": 250,
          "might": 2,
          "magnetism": 1,
          "fortune": 3,
          "completedRuns": ["{{Guid.NewGuid()}}"]
        }
        """;
        File.WriteAllText(System.IO.Path.Combine(legacyDir.Path, "survivors.profile.json"), legacyJson);
        var legacyStore = new MetaProfileStore(legacyDir.Path, _ => { });
        Check(legacyStore.ChestPity.Dry3 == 0 && legacyStore.ChestPity.Dry5 == 0 &&
              legacyStore.TotalMimicKills == 0 && legacyStore.BestRunGold == 0,
            "Legacy v1 JSON missing run-meta fields did not load them as zero.");
        var legacyBefore = legacyStore.Snapshot;
        Check(legacyBefore == new MetaProfile(250, Might: 2, Haste: 0, Area: 0, Magnetism: 1, Fortune: 3, Vitality: 0),
            "Legacy v1 JSON did not load its legacy currency/ranks.");
        Check(legacyStore.TrySaveRunMeta(new ChestPityState { Dry3 = 4, Dry5 = 9 }, 2, 777),
            "TrySaveRunMeta failed on a legacy v1 profile.");
        Check(legacyStore.Snapshot == legacyBefore && legacyStore.CompletedRunCount == 1,
            "TrySaveRunMeta changed legacy currency/ranks/completed runs.");
        var legacyReload = new MetaProfileStore(legacyDir.Path, _ => { });
        Check(legacyReload.ChestPity.Dry3 == 4 && legacyReload.ChestPity.Dry5 == 9 &&
              legacyReload.TotalMimicKills == 2 && legacyReload.BestRunGold == 777 &&
              legacyReload.Snapshot == legacyBefore && legacyReload.CompletedRunCount == 1,
            "Legacy v1 profile run-meta fields did not persist.");
    }

    // 9. RunDirector VictorySummary lifecycle with upgradeUiAvailable: true.
    HudState DriveToVictory(RunDirector director, FakeBridge game)
    {
        var hud = Step(director, game, showUi: true);
        for (int i = 0; i < 400 && !hud.Status.StartsWith("Survived", StringComparison.Ordinal); i++)
        {
            HudCommand? command = hud.Cards.Length > 0 ? new HudCommand(hud.OfferId, HudAction.Select, 0) : null;
            hud = Step(director, game, command, showUi: true);
        }
        return hud;
    }

    using (var victoryDir = new TestDirectory())
    {
        var seedStore = new MetaProfileStore(victoryDir.Path, _ => { });
        Check(seedStore.TrySaveRunMeta(new ChestPityState { Dry3 = 2, Dry5 = 5 }, 0, 100),
            "Could not seed the victory profile.");
        var victoryGame = new FakeBridge { NaturalKills = false, HoldBosses = true, CanDamage = false };
        var victoryDirector = new RunDirector(victoryDir.Path, new SurvivorSettings(2, 8, 1, 42, UseNativeConfluxUi: false), _ => { });
        var victoryHud = DriveToVictory(victoryDirector, victoryGame);
        Check(victoryHud.Status.StartsWith("Survived", StringComparison.Ordinal), $"Run did not reach victory (status={victoryHud.Status}).");
        var summary = victoryHud.VictorySummary ?? throw new InvalidOperationException("VictorySummary was not exposed with upgradeUiAvailable: true.");
        Check(summary.TotalGold == victoryHud.Gold && summary.Rank == RewardOdds.GradeRunRank(victoryHud.Gold),
            "VictorySummary gold/rank did not match the HUD.");
        Check(summary.PreviousBestGold == 100 && !summary.IsNewBestGold,
            $"VictorySummary best-gold fields were wrong (prev={summary.PreviousBestGold}, new={summary.IsNewBestGold}, gold={summary.TotalGold}).");
        Check(summary.ChestsOpened == 0 && summary.TripleChests == 0 && summary.MegaChests == 0 &&
              summary.MimicsSlain == 0 && summary.SupplyVaults == 0 && summary.BiggestChestGold == 0 &&
              summary.PeakHit == 0 && summary.FeversTriggered == 0,
            "VictorySummary counters should be zero in this controlled run.");
        var rewards = victoryHud.Rewards ?? throw new InvalidOperationException("RewardHudState was missing on victory.");
        Check(rewards.Dry3 == 2 && rewards.Dry5 == 5 && rewards.Hard3 == RewardOdds.HardPity3 && rewards.Hard5 == RewardOdds.HardPity5 &&
              Math.Abs(rewards.Nominal3Pct - 8f) < 1e-3f && Math.Abs(rewards.Nominal5Pct - 2f) < 1e-3f,
            "RewardHudState did not mirror profile pity and nominal odds.");
        Check(victoryGame.ClearCalls == 0, "Victory cleared the quest while the summary UI was still shown.");
        for (int i = 0; i < 95; i++)
        {
            victoryHud = Step(victoryDirector, victoryGame, showUi: true);
            Check(victoryHud.VictorySummary is not null, $"VictorySummary cleared before the 10s wall limit (step {i + 1}).");
            Check(victoryGame.ClearCalls == 0, $"Quest cleared before the 10s wall limit (step {i + 1}).");
        }
        victoryHud = Step(victoryDirector, victoryGame, new HudCommand(0, HudAction.DismissVictorySummary, 0), showUi: true);
        Check(victoryHud.VictorySummary is null, "DismissVictorySummary did not clear the summary immediately.");
        Check(victoryGame.ClearCalls == 1, $"DismissVictorySummary did not trigger the native clear (calls={victoryGame.ClearCalls}).");
        var savedStore = new MetaProfileStore(victoryDir.Path, _ => { });
        Check(savedStore.ChestPity.Dry3 == 2 && savedStore.ChestPity.Dry5 == 5 &&
              savedStore.BestRunGold == 100 && savedStore.TotalMimicKills == 0,
            "Victory Finish did not persist run-meta pity/best gold.");
        Check(victoryHud.BankedGold == 0 && savedStore.Snapshot.Currency == 0, "Zero-gold victory banked unexpected currency.");
    }

    using (var timeoutDir = new TestDirectory())
    {
        var timeoutGame = new FakeBridge { NaturalKills = false, HoldBosses = true, CanDamage = false };
        var timeoutDirector = new RunDirector(timeoutDir.Path, new SurvivorSettings(2, 8, 1, 42, UseNativeConfluxUi: false), _ => { });
        var timeoutHud = DriveToVictory(timeoutDirector, timeoutGame);
        Check(timeoutHud.VictorySummary is not null && timeoutGame.ClearCalls == 0,
            "Second victory did not expose the summary before the timeout.");
        int waitSteps = 0;
        while (timeoutHud.VictorySummary is not null && waitSteps < 130)
        {
            timeoutHud = Step(timeoutDirector, timeoutGame, showUi: true);
            waitSteps++;
        }
        Check(timeoutHud.VictorySummary is null, "VictorySummary did not auto-clear after the 10s wall-time limit.");
        Check(waitSteps is >= 100 and <= 115, $"VictorySummary auto-cleared at an unexpected wall time ({waitSteps * 0.1:0.0}s).");
        Check(timeoutGame.ClearCalls == 1, $"Timed-out victory did not clear the quest (calls={timeoutGame.ClearCalls}).");
        Check(timeoutHud.Status.StartsWith("Survived", StringComparison.Ordinal) && timeoutHud.Visible,
            $"Timed-out victory stalled the run state (status={timeoutHud.Status}).");
        for (int i = 0; i < 20; i++)
            timeoutHud = Step(timeoutDirector, timeoutGame, showUi: true);
        Check(timeoutGame.ClearCalls == 1 && timeoutHud.VictorySummary is null && timeoutHud.Visible,
            "Post-timeout victory ticks stalled or re-issued native clears.");
    }
}

static void ExcitementPhase3Invariants()
{
    // 1. WagerSystem: odds sum to 100, 1.09x EV, stake scaling/floor, Anti-LDW Monte Carlo, schedule, lifecycle.
    Check(WagerSystem.WinChancePct + WagerSystem.PushChancePct + WagerSystem.BustChancePct == 100,
        "Altar Wager odds must sum to 100%.");
    double derivedExpectation = (WagerSystem.WinChancePct * 2.0 + WagerSystem.PushChancePct) / 100.0;
    Check(Math.Abs(WagerSystem.ExpectedMultiplier - 1.09) < 1e-9 && Math.Abs(derivedExpectation - 1.09) < 1e-9,
        $"Altar Wager expected multiplier mismatch (const={WagerSystem.ExpectedMultiplier}, derived={derivedExpectation}).");

    Check(WagerSystem.ComputeStake(1_000, 0, 0) == 120 &&
          WagerSystem.ComputeStake(1_000, 2, 0) == 156 &&
          WagerSystem.ComputeStake(1_000, 0, 25) == 150 &&
          WagerSystem.ComputeStake(1_000, 2, 25) == 186,
        "ComputeStake Fortune/meta scaling was wrong.");
    Check(WagerSystem.ComputeStake(19, 0, 0) == 0 && WagerSystem.ComputeStake(0, 0, 0) == 0,
        "ComputeStake must return 0 below MinStake.");
    Check(WagerSystem.ComputeStake(20, 0, 0) == 20 && WagerSystem.ComputeStake(100, 0, 0) == 100 &&
          WagerSystem.ComputeStake(1_000_000, 0, 0) == 120,
        "ComputeStake must clamp to current run Gold, keep MinStake exactly, and cap at the desired stake.");

    var rollRng = new RunRandom(20261220);
    int wins = 0, pushes = 0, busts = 0;
    for (int i = 0; i < 2000; i++)
    {
        var outcome = WagerSystem.Roll(100, rollRng);
        Check(outcome.Stake == 100, "Wager outcome stake mismatch.");
        Check((outcome.CelebrationKind > 0) == (outcome.NetGold > 0),
            $"Anti-LDW violated: kind={outcome.Kind} net={outcome.NetGold} celebration={outcome.CelebrationKind}.");
        Check(outcome.IsCelebratory == (outcome.CelebrationKind > 0 && outcome.NetGold > 0),
            "IsCelebratory disagreed with celebration/net Gold.");
        switch (outcome.Kind)
        {
            case WagerResultKind.Win:
                wins++;
                Check(outcome.NetGold == 100 && outcome.Payout == 200 && !outcome.SpawnCursedWave,
                    "Win outcome math mismatch.");
                break;
            case WagerResultKind.Push:
                pushes++;
                Check(outcome.NetGold == 0 && outcome.Payout == 100 && outcome.CelebrationKind == 0 && !outcome.SpawnCursedWave,
                    "Push outcome must return stake and never celebrate.");
                break;
            case WagerResultKind.Bust:
                busts++;
                Check(outcome.NetGold == -100 && outcome.Payout == 0 && outcome.CelebrationKind == 0 && outcome.SpawnCursedWave,
                    "Bust outcome must lose stake, never celebrate, and spawn the Cursed Wave.");
                break;
            default:
                throw new InvalidOperationException("Wager Roll returned None.");
        }
    }
    Check(wins > 0 && pushes > 0 && busts > 0 && wins + pushes + busts == 2000,
        $"Wager Monte Carlo missing outcomes (win={wins}, push={pushes}, bust={busts}).");

    int[] schedule = WagerSystem.AltarScheduleSeconds;
    Check(schedule.SequenceEqual([390, 870, 1335]), $"Altar schedule changed ({string.Join(",", schedule)}).");
    foreach (int slotSec in schedule)
    {
        for (int k = 0; k <= 100; k++)
        {
            Check(slotSec != 240 * k && slotSec != 120 * k && slotSec != 180 + 120 * k,
                $"Altar slot {slotSec}s overlapped a boss/shop timer at k={k}.");
        }
    }

    var altarSpot = new System.Numerics.Vector3(3f, 0f, 4f);
    var wagerSystem = new WagerSystem(new RunRandom(4242));
    int pickCalls = 0;
    wagerSystem.Step(altarSpot, 390 * RunDirector.TicksPerSecond - 1, 1800, _ => { pickCalls++; return altarSpot; });
    Check(!wagerSystem.AltarPresent && pickCalls == 0, "Altar appeared before its 06:30 schedule.");
    wagerSystem.Step(altarSpot, 390 * RunDirector.TicksPerSecond, 1800, _ => { pickCalls++; return altarSpot; });
    Check(wagerSystem.AltarPresent && wagerSystem.AltarAppearedThisTick && wagerSystem.AltarId == 1 &&
          wagerSystem.AltarPosition == altarSpot && pickCalls == 1 &&
          Math.Abs(wagerSystem.AltarRemainingSeconds(390 * RunDirector.TicksPerSecond) - 25f) < 1e-4f,
        "Altar did not appear at 06:30 with a 25s timer.");
    wagerSystem.DismissActiveAltar();
    Check(!wagerSystem.AltarPresent && wagerSystem.AltarRemainingSeconds(390 * RunDirector.TicksPerSecond) == 0f,
        "DismissActiveAltar did not remove the altar.");

    var expireSystem = new WagerSystem(new RunRandom(4242));
    expireSystem.Step(altarSpot, 390 * RunDirector.TicksPerSecond, 1800, _ => altarSpot);
    int expiresAt = 390 * RunDirector.TicksPerSecond + WagerSystem.AltarDurationTicks;
    expireSystem.Step(altarSpot, expiresAt - 1, 1800, _ => altarSpot);
    Check(expireSystem.AltarPresent && !expireSystem.AltarExpiredThisTick, "Altar expired early.");
    expireSystem.Step(altarSpot, expiresAt, 1800, _ => altarSpot);
    Check(!expireSystem.AltarPresent && expireSystem.AltarExpiredThisTick, "Altar did not expire after 25s.");

    var shortWager = new WagerSystem(new RunRandom(4242));
    shortWager.Step(altarSpot, 390 * RunDirector.TicksPerSecond, 450, _ => altarSpot);
    Check(!shortWager.AltarPresent, "Altar slot at the duration-60s boundary should be skipped.");

    var resolveSystem = new WagerSystem(new RunRandom(777));
    resolveSystem.Step(altarSpot, 390 * RunDirector.TicksPerSecond, 1800, _ => altarSpot);
    long netSum = 0, bestWin = 0;
    for (int i = 0; i < 200; i++)
    {
        var outcome = resolveSystem.ResolveWager(50);
        netSum += outcome.NetGold;
        bestWin = Math.Max(bestWin, outcome.NetGold);
        Check(!resolveSystem.AltarPresent, "ResolveWager did not close the altar.");
    }
    Check(resolveSystem.Attempts == 200 &&
          resolveSystem.Wins + resolveSystem.Pushes + resolveSystem.Busts == 200 &&
          resolveSystem.NetGold == netSum && resolveSystem.BestWin == bestWin,
        $"ResolveWager bookkeeping mismatch (attempts={resolveSystem.Attempts}, net={resolveSystem.NetGold}/{netSum}, best={resolveSystem.BestWin}/{bestWin}).");
    resolveSystem.Reset();
    Check(resolveSystem.Attempts == 0 && resolveSystem.Wins == 0 && resolveSystem.Pushes == 0 &&
          resolveSystem.Busts == 0 && resolveSystem.NetGold == 0 && resolveSystem.BestWin == 0 && !resolveSystem.AltarPresent,
        "WagerSystem.Reset did not clear run stats.");

    // 2. Encounters.TriggerCursedWave raises TargetMobsAt while active, caps at EnemyLimit, and reverts on expiry.
    var eagerEnc = new Encounters(new RunRandom(1), 100, 7, () => 0, _ => { });
    var baselineEnc = new Encounters(new RunRandom(1), 100, 7, () => 0, _ => { });
    int earlyTick = 10;
    int baselineTarget = baselineEnc.TargetMobsAt(earlyTick);
    eagerEnc.TriggerCursedWave(WagerSystem.CursedWaveExtraMobs, earlyTick + 200);
    Check(eagerEnc.TargetMobsAt(earlyTick) == baselineTarget + WagerSystem.CursedWaveExtraMobs,
        "Cursed Wave did not add its extra mobs while active.");
    Check(eagerEnc.TargetMobsAt(earlyTick + 199) == baselineEnc.TargetMobsAt(earlyTick + 199) + WagerSystem.CursedWaveExtraMobs,
        "Cursed Wave stopped adding mobs before expiry.");
    Check(eagerEnc.TargetMobsAt(earlyTick + 200) == baselineEnc.TargetMobsAt(earlyTick + 200),
        "Cursed Wave did not revert to baseline on expiry.");
    var cappedEnc = new Encounters(new RunRandom(1), 100, 7, () => 0, _ => { });
    cappedEnc.TriggerCursedWave(999, earlyTick + 200);
    Check(cappedEnc.TargetMobsAt(earlyTick) == 100, "Cursed Wave target was not capped at EnemyLimit.");
    var smallEnc = new Encounters(new RunRandom(1), 24, 7, () => 0, _ => { });
    smallEnc.TriggerCursedWave(999, earlyTick + 200);
    Check(smallEnc.TargetMobsAt(earlyTick) == 24 - 7,
        "Cursed Wave exceeded the small-limit horde cap.");
    var clearedEnc = new Encounters(new RunRandom(1), 100, 7, () => 0, _ => { });
    clearedEnc.TriggerCursedWave(-5, earlyTick + 200);
    Check(clearedEnc.TargetMobsAt(earlyTick) == baselineTarget,
        "Negative Cursed Wave count must add nothing.");

    // 3. Progression Foil Overcharge: isolated RNG streams, hard pity, +2 clamped to MaxRank, never auto-evolves, +25% Gold Bounty.
    static void MaxAllEvolved(Progression p)
    {
        p.MaxAllPassivesSandbox();
        for (int i = 0; i < Progression.SpellCount; i++)
            p.SetSpellSandbox((UpgradeId)i, Progression.SpellMaxRank, evolved: true);
    }
    static void RestoreStarterRanks(Progression p)
    {
        p.ClearSpellsSandbox();
        p.ClearPassivesSandbox();
        p.SetSpellSandbox(UpgradeId.Lapide, 1, evolved: false);
    }

    for (int seed = 1; seed <= 12; seed++)
    {
        int rewardSeed = 0x51F7D23D + seed * 977;
        var isoA = new Progression(new RunRandom(5555 + seed), default, default, rewardSeed);
        var isoB = new Progression(new RunRandom(5555 + seed), default, default, rewardSeed);
        MaxAllEvolved(isoA);
        Check(isoA.ForceOfferSandbox() && isoA.Cards.Length == 1 && isoA.Cards[0].Category == "Gold",
            "Maxed Foil Overcharge probe did not produce the Gold Bounty card.");
        for (int i = 0; i < 64; i++)
            Check(isoA.ForceOfferSandbox(), "Maxed Foil Overcharge probe Offer failed.");
        RestoreStarterRanks(isoA);
        isoA.AddExperience(100_000);
        isoB.AddExperience(100_000);
        Check(isoA.Offer() && isoB.Offer(), "Draft offer failed in Foil Overcharge RNG isolation check.");
        Check(isoA.Cards.Length == isoB.Cards.Length && isoA.Cards.Length == 3,
            "Draft card count diverged after Foil Overcharge rolls.");
        for (int i = 0; i < 3; i++)
            Check(isoA.Cards[i].Title == isoB.Cards[i].Title,
                $"Main upgrade draft shifted by Foil Overcharge rolls (seed={seed}, slot={i}: '{isoA.Cards[i].Title}' vs '{isoB.Cards[i].Title}').");
    }

    {
        var chestA = new Progression(new RunRandom(1), default, default, 0x51F7D23D);
        var chestB = new Progression(new RunRandom(1), default, default, 0x51F7D23D);
        MaxAllEvolved(chestA);
        MaxAllEvolved(chestB);
        for (int i = 0; i < 128; i++)
            Check(chestA.ForceOfferSandbox(), "Chest-isolation Foil Overcharge probe Offer failed.");
        for (int roll = 0; roll < 8; roll++)
        {
            var a = chestA.CollectTreasureBox(30);
            var b = chestB.CollectTreasureBox(30);
            Check(a.RollCount == b.RollCount && a.VisualShellTier == b.VisualShellTier && a.IsFakeout == b.IsFakeout &&
                  a.BonusGold == b.BonusGold && a.GreenPotionsRolled == b.GreenPotionsRolled && a.OpenedChoice == b.OpenedChoice &&
                  a.InstantUpgrades.SequenceEqual(b.InstantUpgrades),
                $"Reward RNG chest rolls shifted by Foil Overcharge rolls (roll={roll}: {a.RollCount}/{b.RollCount}).");
        }
    }

    {
        var pityProg = new Progression(new RunRandom(9), default, default, 0x51F7D23D);
        MaxAllEvolved(pityProg);
        int hits = 0, maxMissStreak = 0, missStreak = 0, maxDry = 0;
        for (int i = 0; i < 2000; i++)
        {
            Check(pityProg.ForceOfferSandbox(), "Maxed Foil Overcharge pity Offer failed.");
            bool over = pityProg.Cards[0].IsOvercharged;
            maxDry = Math.Max(maxDry, pityProg.OverchargeDry);
            Check(pityProg.OverchargeDry <= Progression.OverchargeHardPity,
                $"Foil Overcharge dry counter exceeded hard pity ({pityProg.OverchargeDry}).");
            if (over)
            {
                hits++;
                Check(pityProg.OverchargeDry == 0, "Foil Overcharge hit did not reset the dry counter.");
                missStreak = 0;
            }
            else
            {
                missStreak++;
                maxMissStreak = Math.Max(maxMissStreak, missStreak);
            }
        }
        Check(hits > 0 && maxMissStreak <= Progression.OverchargeHardPity && maxDry == Progression.OverchargeHardPity,
            $"Foil Overcharge hard pity failed (hits={hits}, maxMissStreak={maxMissStreak}, maxDry={maxDry}).");
    }

    {
        var clampProg = new Progression(new RunRandom(11), default, default, 0x51F7D23D);
        MaxAllEvolved(clampProg);
        clampProg.SetSpellSandbox(UpgradeId.SwordBarrage, 3, evolved: false);
        clampProg.AddExperience(100_000);
        bool sawOvercharged = false;
        for (int i = 0; i < 64 && !sawOvercharged; i++)
        {
            Check(clampProg.Offer(), "Single-eligible Foil Offer failed.");
            Check(clampProg.Cards.Length == 1 && clampProg.Cards[0].Title == Progression.GetDisplayName(UpgradeId.SwordBarrage),
                "Foil Overcharge clamp probe offered the wrong card.");
            sawOvercharged = clampProg.Cards[0].IsOvercharged;
        }
        Check(sawOvercharged, "Foil Overcharge never hit within 64 offers on the single eligible card.");
        Check(clampProg.Cards[0].Rank == Progression.MaxRank(UpgradeId.SwordBarrage) && clampProg.Cards[0].IsOvercharged,
            $"Overcharged card previewed rank {clampProg.Cards[0].Rank} instead of MaxRank.");
        Check(clampProg.Select(0), "Could not select the overcharged card.");
        Check(clampProg.Rank(UpgradeId.SwordBarrage) == Progression.MaxRank(UpgradeId.SwordBarrage) &&
              !clampProg.Evolved(UpgradeId.SwordBarrage),
            $"Foil Overcharge +2 did not clamp to MaxRank without evolving (rank={clampProg.Rank(UpgradeId.SwordBarrage)}, evolved={clampProg.Evolved(UpgradeId.SwordBarrage)}).");
        clampProg.SetSpellSandbox(UpgradeId.SwordBarrage, 4, evolved: false);
        clampProg.AddExperience(100_000);
        for (int i = 0; i < 32; i++)
        {
            Check(clampProg.Offer(), "Rank-4 clamp Offer failed.");
            Check(clampProg.Cards.Length == 1 && clampProg.Cards[0].Rank == Progression.MaxRank(UpgradeId.SwordBarrage) &&
                  !clampProg.Cards[0].IsOvercharged,
                "Foil Overcharge must not apply to a card one rank from max.");
        }
        Check(clampProg.Select(0) && clampProg.Rank(UpgradeId.SwordBarrage) == Progression.MaxRank(UpgradeId.SwordBarrage) &&
              !clampProg.Evolved(UpgradeId.SwordBarrage),
            "Selecting a max-rank spell card must not auto-evolve it.");
    }

    {
        var normalBounty = new Progression(new RunRandom(13), default, default, 0x51F7D23D);
        MaxAllEvolved(normalBounty);
        Check(normalBounty.ForceOfferSandbox(), "Normal Gold Bounty offer failed.");
        for (int i = 0; i < 64 && normalBounty.Cards[0].IsOvercharged; i++)
            Check(normalBounty.ForceOfferSandbox(), "Normal Gold Bounty retry failed.");
        Check(normalBounty.Cards[0].Category == "Gold" && !normalBounty.Cards[0].IsOvercharged,
            "Could not obtain a normal Gold Bounty offer.");
        Check(normalBounty.Select(0), "Could not select normal Gold Bounty.");
        long normalAward = normalBounty.LastGoldAward;
        long expectedBase = (long)Progression.GoldBountyBaseGold * (100 + 15 * 5) / 100;
        Check(normalAward == expectedBase,
            $"Normal Gold Bounty award was {normalAward}, expected {expectedBase}.");

        var overBounty = new Progression(new RunRandom(13), default, default, 0x51F7D23D);
        MaxAllEvolved(overBounty);
        bool gotOver = false;
        for (int i = 0; i < 64 && !gotOver; i++)
        {
            Check(overBounty.ForceOfferSandbox(), "Overcharged Gold Bounty offer failed.");
            gotOver = overBounty.Cards[0].IsOvercharged;
        }
        Check(gotOver && overBounty.Select(0), "Could not obtain/select overcharged Gold Bounty.");
        Check(overBounty.LastGoldAward == normalAward * 125 / 100 &&
              overBounty.LastGoldAward == expectedBase * 125 / 100 &&
              overBounty.LastGoldAward > normalAward,
            $"Overcharged Gold Bounty was not +25% ({overBounty.LastGoldAward} vs {normalAward}).");
    }

    // 4. RuneLoadout: Discount25 exact 75% rounded price; Mystery50 flat 275,000 with disclosed pool, never maxed duplicates,
    //    refuses empty pool, respects visit limit; free/untagged in Sandbox.
    static (SierokarteShopState State, int OfferIndex) RollTaggedVisit(
        RuneLoadout loadout, FakeBridge wallet, int partyCount, RuneShelfTag tag)
    {
        for (int visit = 0; visit < 200; visit++)
        {
            loadout.RollVisitShelf(new RunRandom(1000 + visit), partyCount);
            var state = loadout.BuildShopState(1, wallet.Frame, 0, "", 0);
            for (int i = state.Offers.Length - 1; i >= 0; i--)
                if (state.Offers[i].ShelfTag == tag)
                    return (state, i);
        }
        return (null!, -1);
    }

    {
        var wallet = new FakeBridge { NativeRupies = 5_000_000, HasNativeRupies = true, PartyCount = 2 };
        var discountLoadout = new RuneLoadout();
        var (shop, idx) = RollTaggedVisit(discountLoadout, wallet, 2, RuneShelfTag.Discount25);
        Check(shop is not null && shop.Offers.Length == RuneCatalog.OffersPerVisit && idx >= 0,
            "Could not roll a Discount25 Rune shelf.");
        var offer = shop!.Offers[idx];
        long expectedDiscount = (long)Math.Round(RuneCatalog.PriceForStar(offer.NextStars) * 0.75);
        Check(offer.ShelfTag == RuneShelfTag.Discount25 && offer.PriceRupies == expectedDiscount,
            $"Discount25 price was {offer.PriceRupies}, expected {expectedDiscount}.");
        long beforeRupies = wallet.NativeRupies;
        Check(discountLoadout.TryPurchaseOffer(0, idx, wallet, out var discountMsg, out var discountKind) &&
              wallet.NativeRupies == beforeRupies - expectedDiscount &&
              discountMsg.Contains("[-25%]", StringComparison.Ordinal) && discountKind == 1,
            $"Discount25 purchase mismatch (msg='{discountMsg}', rupies={wallet.NativeRupies}).");
    }

    {
        var wallet = new FakeBridge { NativeRupies = 1_000_000, HasNativeRupies = true, PartyCount = 2 };
        var mysteryLoadout = new RuneLoadout();
        var (shop, idx) = RollTaggedVisit(mysteryLoadout, wallet, 2, RuneShelfTag.Mystery50);
        Check(shop is not null && shop.Offers.Length == RuneCatalog.OffersPerVisit && idx >= 0,
            "Could not roll a Mystery50 Rune shelf.");
        var offer = shop!.Offers[idx];
        Check(offer.ShelfTag == RuneShelfTag.Mystery50 && offer.Name == "Mystery Sealed Sigil" &&
              offer.Category == "Mystery" && offer.PriceRupies == RuneCatalog.MysterySigilFlatPrice &&
              RuneCatalog.MysterySigilFlatPrice == 275_000 &&
              offer.MysteryPoolText.Contains("% each", StringComparison.Ordinal) &&
              offer.MysteryPoolText.StartsWith("1 of 13 Runes", StringComparison.Ordinal),
            $"Mystery offer surface mismatch (name='{offer.Name}', cat='{offer.Category}', price={offer.PriceRupies}, pool='{offer.MysteryPoolText}').");
        long before = wallet.NativeRupies;
        Check(mysteryLoadout.TryPurchaseOffer(0, idx, wallet, out var msg, out var kind) &&
              wallet.NativeRupies == before - RuneCatalog.MysterySigilFlatPrice &&
              kind == 1 && msg.Contains("Unsealed", StringComparison.Ordinal) &&
              mysteryLoadout.EquippedCount(0) == 1,
            $"Mystery purchase failed or leaked price (msg='{msg}', rupies={wallet.NativeRupies}).");
        int totalStars = RuneCatalog.All.Sum(def => mysteryLoadout.GetStars(0, def.Id));
        Check(totalStars == 1, $"First Mystery purchase did not grant exactly +1★ (stars={totalStars}).");
    }

    {
        var wallet = new FakeBridge { NativeRupies = 1_000_000, HasNativeRupies = true, PartyCount = 2 };
        var cappedLoadout = new RuneLoadout();
        var upgradeId = RuneCatalog.All[0].Id;
        var maxedIds = new RuneId[5];
        for (int i = 0; i < 5; i++) maxedIds[i] = RuneCatalog.All[i + 1].Id;
        cappedLoadout.SetRuneStarsSandbox(1, upgradeId, 4);
        foreach (var maxId in maxedIds)
            cappedLoadout.SetRuneStarsSandbox(1, maxId, RuneCatalog.MaxStars);
        var (_, mysteryIdx) = RollTaggedVisit(cappedLoadout, wallet, 2, RuneShelfTag.Mystery50);
        Check(mysteryIdx >= 0, "Could not roll Mystery50 for never-maxed test.");
        var state1 = cappedLoadout.BuildShopState(2, wallet.Frame, 1, "", 0);
        var mysteryOffer = state1.Offers[mysteryIdx];
        Check(mysteryOffer.MysteryPoolText.StartsWith("1 of 1 Runes", StringComparison.Ordinal) &&
              mysteryOffer.CanInstall && mysteryOffer.PriceRupies == RuneCatalog.MysterySigilFlatPrice,
            $"Never-maxed Mystery pool text/state wrong ('{mysteryOffer.MysteryPoolText}', install={mysteryOffer.CanInstall}).");
        Check(cappedLoadout.TryPurchaseOffer(1, mysteryIdx, wallet, out _, out _) &&
              cappedLoadout.GetStars(1, upgradeId) == RuneCatalog.MaxStars &&
              cappedLoadout.EquippedCount(1) == RuneCatalog.MaxSlotsPerMember &&
              maxedIds.All(id => cappedLoadout.GetStars(1, id) == RuneCatalog.MaxStars),
            "Mystery did not upgrade the only non-maxed Rune or produced a maxed duplicate.");
    }

    {
        var wallet = new FakeBridge { NativeRupies = 1_000_000, HasNativeRupies = true, PartyCount = 2 };
        var emptyLoadout = new RuneLoadout();
        for (int i = 0; i < RuneCatalog.MaxSlotsPerMember; i++)
            emptyLoadout.SetRuneStarsSandbox(0, RuneCatalog.All[i].Id, RuneCatalog.MaxStars);
        var (_, mysteryIdx) = RollTaggedVisit(emptyLoadout, wallet, 2, RuneShelfTag.Mystery50);
        Check(mysteryIdx >= 0, "Could not roll Mystery50 for empty-pool test.");
        var state3 = emptyLoadout.BuildShopState(3, wallet.Frame, 0, "", 0);
        var offer = state3.Offers[mysteryIdx];
        long before = wallet.NativeRupies;
        bool emptyRefused = !emptyLoadout.TryPurchaseOffer(0, mysteryIdx, wallet, out var emptyMsg, out _);
        Check(!offer.CanInstall && offer.BlockReason == "No Runes Left" &&
              offer.MysteryPoolText == "Every Rune is at 5★" && emptyRefused &&
              emptyMsg.Contains("no Runes left", StringComparison.Ordinal) &&
              wallet.NativeRupies == before && emptyLoadout.VisitPurchasesUsed == 0,
            $"Mystery empty pool was not refused cleanly (reason='{offer.BlockReason}', pool='{offer.MysteryPoolText}', msg='{emptyMsg}').");
    }

    {
        var wallet = new FakeBridge { NativeRupies = 5_000_000, HasNativeRupies = true, PartyCount = 2 };
        var limitLoadout = new RuneLoadout();
        var (shop, mysteryIdx) = RollTaggedVisit(limitLoadout, wallet, 2, RuneShelfTag.Mystery50);
        Check(shop is not null && mysteryIdx >= 0 && shop.VisitPurchaseLimit == 2,
            "Mystery visit limit setup wrong.");
        Check(limitLoadout.TryPurchaseOffer(0, mysteryIdx, wallet, out _, out _),
            "Mystery purchase failed for visit-limit test.");
        int secondIdx = mysteryIdx == 0 ? 1 : 0;
        Check(limitLoadout.TryPurchaseOffer(0, secondIdx, wallet, out _, out _),
            "Second visit purchase failed for visit-limit test.");
        int thirdIdx = mysteryIdx == 0 ? 2 : 1;
        var limitedState = limitLoadout.BuildShopState(4, wallet.Frame, 0, "", 0);
        bool thirdBlocked = !limitLoadout.TryPurchaseOffer(0, thirdIdx, wallet, out var limitMsg, out _);
        Check(limitedState.VisitPurchasesUsed == 2 && limitedState.VisitPurchaseLimit == 2 &&
              thirdBlocked && limitMsg.Contains("Visit limit", StringComparison.OrdinalIgnoreCase) &&
              limitedState.Offers.Where(o => o.BlockReason != "Purchased")
                  .All(o => o.BlockReason == "Visit Limit Reached" && !o.CanInstall),
            $"Mystery visit limit not enforced (msg='{limitMsg}', used={limitedState.VisitPurchasesUsed}/{limitedState.VisitPurchaseLimit}).");
    }

    {
        var wallet = new FakeBridge { NativeRupies = 0, HasNativeRupies = false, PartyCount = 2 };
        var sandboxLoadout = new RuneLoadout { FreeSandboxShop = true };
        sandboxLoadout.RollVisitShelf(new RunRandom(77), 2);
        var sandboxState = sandboxLoadout.BuildShopState(5, wallet.Frame, 0, "", 0);
        Check(sandboxState.VisitPurchaseLimit == 0 &&
              sandboxState.Offers.All(o => o.ShelfTag == RuneShelfTag.Normal && o.PriceRupies == 0 && o.Affordable && o.CanInstall),
            "Sandbox shop leaked a tag/price/visit limit or blocked offers.");
        foreach (var o in sandboxState.Offers)
            Check(sandboxLoadout.TryPurchaseOffer(0, o.OfferIndex, wallet, out _, out _),
                $"Sandbox Rune offer {o.OfferIndex} was blocked.");
        Check(sandboxLoadout.EquippedCount(0) == RuneCatalog.OffersPerVisit && wallet.NativeRupies == 0,
            "Sandbox shop did not allow purchasing every offer for free.");
    }

    // 5. MetaProfileStore: run-meta round trip without touching currency/ranks/completed runs, negative rejection on load, legacy v1 zeros.
    using (var metaDir = new TestDirectory())
    {
        var store = new MetaProfileStore(metaDir.Path, _ => { });
        Check(store.TryGrant(Guid.NewGuid(), 500) && store.TryPurchase(MetaIds.Might), "Could not seed profile.");
        var before = store.Snapshot;
        int runsBefore = store.CompletedRunCount;
        Check(before.Currency == 470 && before.Might == 1 && runsBefore == 1, $"Seeded profile snapshot was wrong ({before}).");
        Check(store.TrySaveRunMeta(new ChestPityState { Dry3 = 2, Dry5 = 4 }, 1, 1234, bossesDefeatedAdded: 7, wagerWin: 450),
            "TrySaveRunMeta failed with Phase 3 fields.");
        Check(store.TotalBossesDefeated == 7 && store.BestWagerWin == 450 &&
              store.Snapshot == before && store.CompletedRunCount == runsBefore,
            "TrySaveRunMeta changed currency/ranks/completed runs or missed Phase 3 totals.");
        var reloaded = new MetaProfileStore(metaDir.Path, _ => { });
        Check(reloaded.TotalBossesDefeated == 7 && reloaded.BestWagerWin == 450 &&
              reloaded.Snapshot == before && reloaded.CompletedRunCount == runsBefore,
            "Phase 3 run-meta fields did not round-trip to disk.");
        Check(reloaded.TrySaveRunMeta(new ChestPityState { Dry3 = 2, Dry5 = 4 }, 1, 100, bossesDefeatedAdded: 3, wagerWin: 300),
            "Second Phase 3 TrySaveRunMeta failed.");
        Check(reloaded.TotalBossesDefeated == 10 && reloaded.BestWagerWin == 450 &&
              reloaded.Snapshot == before && reloaded.CompletedRunCount == runsBefore,
            "Phase 3 counters did not accumulate/max or touched profile progress.");
        var reloadedAgain = new MetaProfileStore(metaDir.Path, _ => { });
        Check(reloadedAgain.TotalBossesDefeated == 10 && reloadedAgain.BestWagerWin == 450 &&
              reloadedAgain.Snapshot == before && reloadedAgain.CompletedRunCount == runsBefore,
            "Accumulated Phase 3 totals did not persist.");
    }

    foreach (var (field, value) in new[] { ("totalBossesDefeated", -1), ("bestWagerWin", -1) })
    {
        using var negativeDir = new TestDirectory();
        var logs = new List<string>();
        string negativeJson = $$"""
        {
          "schemaVersion": 1,
          "currency": 500,
          "might": 2,
          "magnetism": 1,
          "fortune": 3,
          "completedRuns": [],
          "{{field}}": {{value}}
        }
        """;
        File.WriteAllText(System.IO.Path.Combine(negativeDir.Path, "survivors.profile.json"), negativeJson);
        var negativeStore = new MetaProfileStore(negativeDir.Path, logs.Add);
        Check(negativeStore.TotalBossesDefeated == 0 && negativeStore.BestWagerWin == 0 &&
              negativeStore.Snapshot.Currency == 0 && negativeStore.Snapshot.Ranks.Count == 0 &&
              logs.Any(l => l.Contains("profile error", StringComparison.Ordinal)),
            $"Negative {field} JSON was not rejected on load (bosses={negativeStore.TotalBossesDefeated}, wager={negativeStore.BestWagerWin}, currency={negativeStore.Snapshot.Currency}).");
    }

    using (var legacyDir = new TestDirectory())
    {
        string legacyJson = $$"""
        {
          "schemaVersion": 1,
          "currency": 250,
          "might": 2,
          "magnetism": 1,
          "fortune": 3,
          "completedRuns": ["{{Guid.NewGuid()}}"]
        }
        """;
        File.WriteAllText(System.IO.Path.Combine(legacyDir.Path, "survivors.profile.json"), legacyJson);
        var legacyStore = new MetaProfileStore(legacyDir.Path, _ => { });
        Check(legacyStore.TotalBossesDefeated == 0 && legacyStore.BestWagerWin == 0,
            "Legacy v1 JSON missing Phase 3 fields did not load them as zero.");
        Check(legacyStore.Snapshot == new MetaProfile(250, Might: 2, Haste: 0, Area: 0, Magnetism: 1, Fortune: 3, Vitality: 0) &&
              legacyStore.CompletedRunCount == 1,
            "Legacy v1 JSON did not load its legacy currency/ranks/completed run.");
    }

    // 6. RunDirector e2e Altar Wager lifecycle: marker at 06:30, open/decline at altar, stale OfferId ignored,
    //    second altar at 14:30 AcceptWager resolves without touching banked Gold, Town exposes Trophies.
    HudCommand? ResolveOverlay(HudState hud)
    {
        if (hud.ActiveWager is not null) return null;
        if (hud.ActiveTreasure is { } tc) return new HudCommand(tc.CeremonyId, HudAction.DismissTreasure, 0);
        if (hud.ActiveRuneShop is { } runeShop) return new HudCommand(runeShop.ShopId, HudAction.CloseRuneShop, 0);
        if (hud.ActiveMasteryShop is { } masteryShop) return new HudCommand(masteryShop.ShopId, HudAction.CloseMasteryShop, 0);
        if (hud.Cards.Length > 0) return new HudCommand(hud.OfferId, HudAction.Select, 0);
        return null;
    }

    using (var altarDir = new TestDirectory())
    {
        var altarGame = new FakeBridge { NaturalKills = true, HoldBosses = true, Attack = 150, PartyCount = 1 };
        var altarDirector = new RunDirector(altarDir.Path,
            new SurvivorSettings(940, 24, 2, 4242, UseNativeConfluxUi: false), _ => { });
        var hud = Step(altarDirector, altarGame, showUi: true);
        int guard = 0;
        while (guard++ < 5000)
        {
            if (hud.Rewards is { WagerAltarPresent: true }) break;
            hud = Step(altarDirector, altarGame, ResolveOverlay(hud), showUi: true);
        }
        Check(hud.Rewards is { WagerAltarPresent: true }, "Altar did not appear by 06:30.");
        Check(hud.Markers.Any(m => m.Kind == MarkerKind.WagerAltar), "WagerAltar marker was not emitted.");

        var center = Encounters.ArenaCenter;
        int scanGuard = 0;
        while (hud.ActiveWager is null && hud.Rewards is { WagerAltarPresent: true } && scanGuard < 200)
        {
            float angle = scanGuard++ * (MathF.PI * 2f / 144f);
            altarGame.PlayerPosition = new System.Numerics.Vector3(
                center.X + MathF.Cos(angle) * 15f, center.Y, center.Z + MathF.Sin(angle) * 15f);
            hud = Step(altarDirector, altarGame, ResolveOverlay(hud), showUi: true);
        }
        var firstWager = hud.ActiveWager;
        Check(firstWager is not null, "Moving to the altar did not open ActiveWager.");
        Check(firstWager!.Stake >= WagerSystem.MinStake &&
              firstWager.WinChancePct + firstWager.PushChancePct + firstWager.BustChancePct == 100 &&
              Math.Abs(firstWager.ExpectedMultiplier - 1.09) < 1e-9 &&
              firstWager.CursedWaveSeconds == 20 && firstWager.CursedWaveExtraMobs == 6 &&
              Math.Abs(firstWager.OpenGuardSeconds - 0.40f) < 1e-4f,
            "WagerModalState fields were wrong.");
        long goldAtOpen = hud.Gold;
        long bankedAtOpen = hud.BankedGold;
        var staleDecline = Step(altarDirector, altarGame,
            new HudCommand(firstWager.AltarId + 99, HudAction.DeclineWager, 0), showUi: true);
        Check(staleDecline.ActiveWager is not null && staleDecline.Gold == goldAtOpen && staleDecline.BankedGold == bankedAtOpen,
            "Stale DeclineWager OfferId was not ignored.");
        var staleAccept = Step(altarDirector, altarGame,
            new HudCommand(firstWager.AltarId + 99, HudAction.AcceptWager, 0), showUi: true);
        Check(staleAccept.ActiveWager is not null && staleAccept.Gold == goldAtOpen && staleAccept.BankedGold == bankedAtOpen,
            "Stale AcceptWager OfferId was not ignored.");
        var declined = Step(altarDirector, altarGame,
            new HudCommand(firstWager.AltarId, HudAction.DeclineWager, 0), showUi: true);
        Check(declined.ActiveWager is null && declined.Gold == goldAtOpen && declined.BankedGold == bankedAtOpen &&
              declined.BannerKind == 0 && declined.Banner.Contains("WAGER DECLINED", StringComparison.Ordinal) &&
              declined.Rewards is { WagerAltarPresent: false } &&
              !declined.Markers.Any(m => m.Kind == MarkerKind.WagerAltar),
            $"Declining the wager was not a clean zero-delta close (gold={declined.Gold}/{goldAtOpen}, banner='{declined.Banner}', kind={declined.BannerKind}).");

        altarGame.PlayerPosition = center;
        guard = 0;
        while (guard++ < 7000)
        {
            if (hud.Rewards is { WagerAltarPresent: true } && hud.ActiveWager is null) break;
            hud = Step(altarDirector, altarGame, ResolveOverlay(hud), showUi: true);
        }
        Check(hud.Rewards is { WagerAltarPresent: true }, "Second altar did not appear by 14:30.");
        scanGuard = 0;
        while (hud.ActiveWager is null && hud.Rewards is { WagerAltarPresent: true } && scanGuard < 200)
        {
            float angle = scanGuard++ * (MathF.PI * 2f / 144f);
            altarGame.PlayerPosition = new System.Numerics.Vector3(
                center.X + MathF.Cos(angle) * 15f, center.Y, center.Z + MathF.Sin(angle) * 15f);
            hud = Step(altarDirector, altarGame, ResolveOverlay(hud), showUi: true);
        }
        var secondWager = hud.ActiveWager;
        Check(secondWager is not null, "Moving to the second altar did not open ActiveWager.");
        long bankedBeforeAccept = hud.BankedGold;
        long goldBeforeAccept = hud.Gold;
        Check(new MetaProfileStore(altarDir.Path, _ => { }).Snapshot.Currency == bankedBeforeAccept,
            "Run banked Gold diverged from the profile before AcceptWager.");
        var accepted = Step(altarDirector, altarGame,
            new HudCommand(secondWager!.AltarId, HudAction.AcceptWager, 0), showUi: true);
        var rewardsAfterAccept = accepted.Rewards;
        bool resolvedBanner = accepted.Banner.StartsWith("ALTAR WIN", StringComparison.Ordinal) ||
            accepted.Banner.StartsWith("ALTAR PUSH", StringComparison.Ordinal) ||
            accepted.Banner.StartsWith("ALTAR BUST", StringComparison.Ordinal);
        Check(accepted.ActiveWager is null && accepted.BankedGold == bankedBeforeAccept &&
              new MetaProfileStore(altarDir.Path, _ => { }).Snapshot.Currency == bankedBeforeAccept &&
              accepted.Gold >= 0 && resolvedBanner &&
              rewardsAfterAccept is { WagerAltarPresent: false, WagerAttempts: 1 },
            $"AcceptWager did not resolve cleanly (banner='{accepted.Banner}', banked={accepted.BankedGold}/{bankedBeforeAccept}, gold={accepted.Gold}).");
        var rew = rewardsAfterAccept ?? throw new InvalidOperationException("Rewards missing after AcceptWager.");
        Check(accepted.Gold == goldBeforeAccept + rew.WagerNetGold,
            $"AcceptWager Gold delta diverged from WagerNetGold (gold {goldBeforeAccept}->{accepted.Gold}, net={rew.WagerNetGold}).");
        if (accepted.Banner.StartsWith("ALTAR WIN", StringComparison.Ordinal))
            Check(rew.WagerNetGold == secondWager.Stake, "Altar Win net Gold must equal the stake.");
        else if (accepted.Banner.StartsWith("ALTAR PUSH", StringComparison.Ordinal))
            Check(rew.WagerNetGold == 0, "Altar Push net Gold must be zero.");
        else
            Check(rew.WagerNetGold == -secondWager.Stake, "Altar Bust net Gold must equal -stake.");

        altarGame.InQuest = false;
        altarGame.InTown = true;
        altarGame.PlayerPosition = center;
        var townHud = Step(altarDirector, altarGame, showUi: true);
        Check(townHud.Trophies is not null, "Town HUD did not expose Trophies.");
        if (townHud.Trophies is { } tr)
        {
            var persisted = new MetaProfileStore(altarDir.Path, _ => { });
            Check(tr.CompletedRuns == persisted.CompletedRunCount &&
                  tr.TotalBossesDefeated == persisted.TotalBossesDefeated &&
                  tr.TotalMimicKills == persisted.TotalMimicKills &&
                  tr.BestRunGold == persisted.BestRunGold &&
                  tr.BestWagerWin == persisted.BestWagerWin &&
                  tr.Dry3 == persisted.ChestPity.Dry3 && tr.Dry5 == persisted.ChestPity.Dry5 &&
                  tr.Hard3 == RewardOdds.HardPity3 && tr.Hard5 == RewardOdds.HardPity5,
                "Town Trophies did not mirror the persisted profile.");
        }
    }
}

static void WagerCeremonyAndVictoryTimingInvariants()
{
    // 1. WagerRevealTiming: 12-sector [0..360) geometry, exact 42/25/33 sweeps, and honest landing proof.
    var sectors = WagerRevealTiming.Sectors;
    Check(sectors.Length == 12 && WagerRevealTiming.SectorCount == 12,
        $"Wager wheel must have 12 sectors (got {sectors.Length}).");
    float cursor = 0f;
    float winSweep = 0f, pushSweep = 0f, bustSweep = 0f;
    for (int i = 0; i < sectors.Length; i++)
    {
        var sector = sectors[i];
        Check(sector.Index == i, $"Sector {i} had index {sector.Index}.");
        Check(MathF.Abs(sector.StartDeg - cursor) < 1e-4f,
            $"Sector {i} start {sector.StartDeg} did not continue cursor {cursor} (gap/overlap).");
        Check(sector.SweepDeg > 0f &&
              sector.Outcome is WagerResultKind.Win or WagerResultKind.Push or WagerResultKind.Bust,
            $"Sector {i} had an invalid sweep or outcome ({sector.SweepDeg}, {sector.Outcome}).");
        switch (sector.Outcome)
        {
            case WagerResultKind.Win: winSweep += sector.SweepDeg; break;
            case WagerResultKind.Push: pushSweep += sector.SweepDeg; break;
            case WagerResultKind.Bust: bustSweep += sector.SweepDeg; break;
        }
        cursor += sector.SweepDeg;
    }
    Check(MathF.Abs(cursor - 360f) < 1e-4f, $"Wager sector coverage was {cursor} degrees, expected 360.");
    Check(MathF.Abs(winSweep - 151.2f) < 1e-3f &&
          MathF.Abs(pushSweep - 90.0f) < 1e-3f &&
          MathF.Abs(bustSweep - 118.8f) < 1e-3f,
        $"Wager sector sweeps were Win={winSweep}, Push={pushSweep}, Bust={bustSweep}; expected 151.2/90.0/118.8.");
    Check(MathF.Abs(winSweep / 360f * 100f - 42f) < 1e-3f &&
          MathF.Abs(pushSweep / 360f * 100f - 25f) < 1e-3f &&
          MathF.Abs(bustSweep / 360f * 100f - 33f) < 1e-3f,
        "Wager wheel visual percentages did not match 42/25/33.");

    foreach (var outcome in new[] { WagerResultKind.Win, WagerResultKind.Push, WagerResultKind.Bust })
    {
        for (int visualSeed = -50; visualSeed <= 49; visualSeed++)
        {
            float target = WagerRevealTiming.TargetLandingDegrees(outcome, visualSeed);
            float finalAngle = WagerRevealTiming.WheelAngleDegrees(WagerRevealTiming.FullRevealSeconds, target);
            var landed = WagerRevealTiming.SectorAtPointer(finalAngle);
            Check(landed.Outcome == outcome,
                $"Wager wheel landed in {landed.Outcome} (sector {landed.Index}) instead of committed {outcome} (seed={visualSeed}, target={target:F2}, angle={finalAngle:F2}).");
        }
    }
    float noneTarget = WagerRevealTiming.TargetLandingDegrees(WagerResultKind.None, 7);
    float noneAngle = WagerRevealTiming.WheelAngleDegrees(WagerRevealTiming.FullRevealSeconds, noneTarget);
    Check(WagerRevealTiming.SectorAtPointer(noneAngle).Outcome == WagerResultKind.Push,
        "TargetLandingDegrees(None) must fall back safely to Push.");

    Check(WagerRevealTiming.SpinSpeedNormalized(0f) == 0f &&
          WagerRevealTiming.SpinSpeedNormalized(WagerRevealTiming.SpinStartSeconds - 0.1f) == 0f &&
          WagerRevealTiming.SpinSpeedNormalized(WagerRevealTiming.SpinStartSeconds) == 0f,
        "Wager spin speed must be zero at/before SpinStartSeconds.");
    Check(WagerRevealTiming.SpinSpeedNormalized((WagerRevealTiming.SpinStartSeconds + WagerRevealTiming.LockInSeconds) * 0.5f) > 0f,
        "Wager spin speed must be positive mid-spin.");
    Check(WagerRevealTiming.SpinSpeedNormalized(WagerRevealTiming.LockInSeconds) == 0f &&
          WagerRevealTiming.SpinSpeedNormalized(WagerRevealTiming.FullRevealSeconds) == 0f &&
          WagerRevealTiming.SpinSpeedNormalized(float.NaN) == 0f,
        "Wager spin speed must be zero at/after LockInSeconds and on NaN.");

    Check(WagerRevealTiming.ImpactProgress(0f) == 0f &&
          WagerRevealTiming.ImpactProgress(WagerRevealTiming.RevealImpactSeconds - 0.01f) == 0f &&
          WagerRevealTiming.ImpactProgress(WagerRevealTiming.RevealImpactSeconds) == 0f,
        "Wager impact progress must be zero before RevealImpactSeconds.");
    Check(WagerRevealTiming.ImpactProgress(WagerRevealTiming.FullRevealSeconds) == 1f,
        "Wager impact progress must reach 1 at FullRevealSeconds.");

    Check(!WagerRevealTiming.CanSkip(WagerRevealTiming.SkipMinSeconds - 0.01f) &&
          WagerRevealTiming.CanSkip(WagerRevealTiming.SkipMinSeconds) &&
          WagerRevealTiming.CanSkip(WagerRevealTiming.FullRevealSeconds - 0.01f) &&
          !WagerRevealTiming.CanSkip(WagerRevealTiming.FullRevealSeconds) &&
          !WagerRevealTiming.CanSkip(float.NaN),
        "Wager CanSkip boundaries were wrong.");
    Check(!WagerRevealTiming.IsClaimReady(WagerRevealTiming.FullRevealSeconds) &&
          !WagerRevealTiming.IsClaimReady(WagerRevealTiming.FullRevealSeconds + WagerRevealTiming.ClaimGuardSeconds - 0.01f) &&
          WagerRevealTiming.IsClaimReady(WagerRevealTiming.FullRevealSeconds + WagerRevealTiming.ClaimGuardSeconds) &&
          !WagerRevealTiming.IsClaimReady(float.NaN),
        "Wager IsClaimReady boundaries were wrong.");

    Check(WagerRevealTiming.DisplayedNetGold(0f, 192) == 0 &&
          WagerRevealTiming.DisplayedNetGold(WagerRevealTiming.RevealImpactSeconds - 0.01f, 192) == 0 &&
          WagerRevealTiming.DisplayedNetGold(WagerRevealTiming.RevealImpactSeconds, 192) == 0,
        "Wager DisplayedNetGold must be zero before RevealImpactSeconds.");
    foreach (long net in new[] { 192L, 0L, -192L })
        Check(WagerRevealTiming.DisplayedNetGold(WagerRevealTiming.FullRevealSeconds, net) == net,
            $"Wager DisplayedNetGold at FullRevealSeconds was wrong for net={net}.");
    Check(WagerRevealTiming.DisplayedNetGold(float.NaN, 192) == 0,
        "Wager DisplayedNetGold must be zero on NaN elapsed.");

    // 2. WagerCeremony.IsCelebratory strict Anti-LDW.
    var winCeremony = new WagerCeremony(
        CeremonyId: 1, AltarId: 1, Outcome: WagerResultKind.Win, Stake: 192, Payout: 384, NetGold: 192,
        GoldBefore: 1_000, GoldAfter: 1_192, SpawnCursedWave: false, CursedWaveSeconds: 20, CursedWaveExtraMobs: 6,
        CelebrationKind: 1, VisualSeed: 7);
    Check(winCeremony.IsCelebratory, "Win with CelebrationKind 1 and NetGold 192 must be celebratory.");
    var pushNeutral = winCeremony with
    {
        Outcome = WagerResultKind.Push, Payout = 192, NetGold = 0, GoldAfter = 1_000,
        SpawnCursedWave = false, CelebrationKind = 0
    };
    Check(!pushNeutral.IsCelebratory, "Push with CelebrationKind 0 and NetGold 0 must not be celebratory.");
    Check(!(pushNeutral with { CelebrationKind = 1 }).IsCelebratory,
        "Push with defensive CelebrationKind 1 and NetGold 0 must not be celebratory.");
    var bustNeutral = winCeremony with
    {
        Outcome = WagerResultKind.Bust, Payout = 0, NetGold = -192, GoldAfter = 808,
        SpawnCursedWave = true, CelebrationKind = 0
    };
    Check(!bustNeutral.IsCelebratory, "Bust with CelebrationKind 0 and NetGold -192 must not be celebratory.");
    Check(!(bustNeutral with { CelebrationKind = 1 }).IsCelebratory,
        "Bust with defensive CelebrationKind 1 and NetGold -192 must not be celebratory.");

    // 3. VictoryRevealTiming bounds, sanitized inputs, and staggered ordering.
    foreach (float elapsed in new[] { float.NaN, -0.01f, -1f, -10f })
    {
        Check(VictoryRevealTiming.BackdropAlpha(elapsed) == 0f, $"Victory BackdropAlpha({elapsed}) was not 0.");
        Check(VictoryRevealTiming.CardProgress(elapsed) == 0f, $"Victory CardProgress({elapsed}) was not 0.");
        Check(VictoryRevealTiming.RibbonProgress(elapsed) == 0f, $"Victory RibbonProgress({elapsed}) was not 0.");
        Check(VictoryRevealTiming.RankStampProgress(elapsed) == 0f, $"Victory RankStampProgress({elapsed}) was not 0.");
        Check(VictoryRevealTiming.RankStarProgress(elapsed, 0) == 0f &&
              VictoryRevealTiming.RankStarProgress(elapsed, 2) == 0f,
            $"Victory RankStarProgress({elapsed}) was not 0.");
        Check(VictoryRevealTiming.NewBestProgress(elapsed) == 0f, $"Victory NewBestProgress({elapsed}) was not 0.");
        Check(VictoryRevealTiming.RowProgress(elapsed, 0) == 0f &&
              VictoryRevealTiming.RowProgress(elapsed, 3) == 0f,
            $"Victory RowProgress({elapsed}) was not 0.");
        Check(VictoryRevealTiming.ButtonProgress(elapsed) == 0f, $"Victory ButtonProgress({elapsed}) was not 0.");
        Check(VictoryRevealTiming.DisplayedGold(elapsed, 20_864) == 0, $"Victory DisplayedGold({elapsed}) was not 0.");
        Check(!VictoryRevealTiming.CanSkip(elapsed), $"Victory CanSkip({elapsed}) should be false.");
        Check(!VictoryRevealTiming.IsClaimReady(elapsed), $"Victory IsClaimReady({elapsed}) should be false.");
    }
    Check(VictoryRevealTiming.FullRevealSeconds == 1.65f &&
          VictoryRevealTiming.SkipMinSeconds == 0.25f &&
          VictoryRevealTiming.ClaimGuardSeconds == 0.18f,
        "VictoryRevealTiming timing constants changed.");
    Check(!VictoryRevealTiming.CanSkip(0.20f) &&
          VictoryRevealTiming.CanSkip(0.50f) &&
          !VictoryRevealTiming.CanSkip(1.70f),
        "Victory CanSkip boundaries were wrong.");
    Check(!VictoryRevealTiming.IsClaimReady(1.70f) && VictoryRevealTiming.IsClaimReady(1.90f),
        "Victory IsClaimReady boundaries were wrong.");
    Check(VictoryRevealTiming.DisplayedGold(0.10f, 20_864) == 0,
        "Victory DisplayedGold(0.10f) must be 0.");
    long missingGold = VictoryRevealTiming.DisplayedGold(0.84f, 20_864);
    Check(missingGold > 0 && missingGold < 20_864,
        $"Victory DisplayedGold(0.84f) must be strictly between 0 and 20,864 (got {missingGold}).");
    Check(VictoryRevealTiming.DisplayedGold(1.65f, 20_864) == 20_864,
        "Victory DisplayedGold(1.65f) must equal 20,864.");
    Check(VictoryRevealTiming.RowProgress(0.75f, 0) > VictoryRevealTiming.RowProgress(0.75f, 1) &&
          VictoryRevealTiming.RowProgress(0.75f, 1) > VictoryRevealTiming.RowProgress(0.75f, 2),
        "Victory rows must stagger downward.");
    Check(VictoryRevealTiming.RankStarProgress(0.65f, 0) > VictoryRevealTiming.RankStarProgress(0.65f, 1) &&
          VictoryRevealTiming.RankStarProgress(0.65f, 1) > VictoryRevealTiming.RankStarProgress(0.65f, 2),
        "Victory rank stars must stagger in sequence.");

    // 4. RunDirector ActiveWagerCeremony end-to-end lifecycle.
    static HudCommand? ResolveOverlay(HudState hud)
    {
        if (hud.ActiveWager is not null) return null;
        if (hud.ActiveWagerCeremony is not null) return null;
        if (hud.ActiveTreasure is { } tc) return new HudCommand(tc.CeremonyId, HudAction.DismissTreasure, 0);
        if (hud.ActiveRuneShop is { } runeShop) return new HudCommand(runeShop.ShopId, HudAction.CloseRuneShop, 0);
        if (hud.ActiveMasteryShop is { } masteryShop) return new HudCommand(masteryShop.ShopId, HudAction.CloseMasteryShop, 0);
        if (hud.Cards.Length > 0) return new HudCommand(hud.OfferId, HudAction.Select, 0);
        return null;
    }

    static HudState DriveToAltar(RunDirector director, FakeBridge game, HudState hud, int maxSteps)
    {
        int guard = 0;
        while (guard++ < maxSteps)
        {
            if (hud.Rewards is { WagerAltarPresent: true } && hud.ActiveWager is null) break;
            hud = Step(director, game, ResolveOverlay(hud), showUi: true);
        }
        Check(hud.Rewards is { WagerAltarPresent: true }, $"Altar did not appear within {maxSteps} steps.");
        var center = Encounters.ArenaCenter;
        int scanGuard = 0;
        while (hud.ActiveWager is null && hud.Rewards is { WagerAltarPresent: true } && scanGuard < 200)
        {
            float angle = scanGuard++ * (MathF.PI * 2f / 144f);
            game.PlayerPosition = new System.Numerics.Vector3(
                center.X + MathF.Cos(angle) * 15f, center.Y, center.Z + MathF.Sin(angle) * 15f);
            hud = Step(director, game, ResolveOverlay(hud), showUi: true);
        }
        Check(hud.ActiveWager is not null, "Moving to the altar did not open ActiveWager.");
        return hud;
    }

    using (var ceremonyDir = new TestDirectory())
    {
        var game = new FakeBridge { NaturalKills = true, HoldBosses = true, Attack = 150, PartyCount = 1 };
        var director = new RunDirector(ceremonyDir.Path,
            new SurvivorSettings(940, 24, 2, 4242, UseNativeConfluxUi: false), _ => { });
        var hud = Step(director, game, showUi: true);
        hud = DriveToAltar(director, game, hud, 6000);
        var wager = hud.ActiveWager!;

        int soundsBeforeAccept = game.UiSounds.Count;
        var accepted = Step(director, game, new HudCommand(wager.AltarId, HudAction.AcceptWager, 0), showUi: true);
        var acceptSounds = game.UiSounds.Skip(soundsBeforeAccept).ToArray();
        Check(accepted.ActiveWager is null, "AcceptWager did not close the wager modal.");
        Check(accepted.ActiveWagerCeremony is not null, "AcceptWager did not open ActiveWagerCeremony with showUi: true.");
        var cer = accepted.ActiveWagerCeremony!;
        Check(game.Paused, "Pause must stay held while the wager ceremony is active.");
        Check(cer.GoldBefore + cer.NetGold == cer.GoldAfter && cer.GoldAfter == accepted.Gold,
            $"Wager ceremony Gold mismatch (before={cer.GoldBefore}, net={cer.NetGold}, after={cer.GoldAfter}, hud={accepted.Gold}).");
        Check(cer.IsCelebratory == (cer.Outcome == WagerResultKind.Win && cer.NetGold > 0),
            $"Wager ceremony IsCelebratory disagreed with outcome/net Gold ({cer.Outcome}, {cer.NetGold}, {cer.IsCelebratory}).");
        Check(acceptSounds.SequenceEqual(new[] { "ui_system_cmn_decide" }),
            $"AcceptWager UI sound must be ONLY the neutral decide cue (got [{string.Join(",", acceptSounds)}]).");

        var staleDismiss = Step(director, game,
            new HudCommand(cer.CeremonyId + 77, HudAction.DismissWagerCeremony, 0), showUi: true);
        Check(staleDismiss.ActiveWagerCeremony is not null &&
              staleDismiss.ActiveWagerCeremony.CeremonyId == cer.CeremonyId && game.Paused,
            "Stale DismissWagerCeremony must leave the ceremony active and pause held.");

        int soundsBeforeDismiss = game.UiSounds.Count;
        var dismissed = Step(director, game,
            new HudCommand(cer.CeremonyId, HudAction.DismissWagerCeremony, 0), showUi: true);
        var dismissSounds = game.UiSounds.Skip(soundsBeforeDismiss).ToArray();
        Check(dismissed.ActiveWagerCeremony is null, "Valid DismissWagerCeremony did not clear ActiveWagerCeremony.");
        string expectedBanner = cer.Outcome switch
        {
            WagerResultKind.Win => "ALTAR WIN",
            WagerResultKind.Push => "ALTAR PUSH",
            WagerResultKind.Bust => "ALTAR BUST",
            _ => ""
        };
        Check(expectedBanner.Length > 0 && dismissed.Banner.StartsWith(expectedBanner, StringComparison.Ordinal),
            $"DismissWagerCeremony banner was '{dismissed.Banner}', expected '{expectedBanner}...'.");
        const string expectedDismissSound = UiCue.Close; // the wheel already announced the result
        Check(dismissSounds.SequenceEqual(new[] { expectedDismissSound }),
            $"DismissWagerCeremony UI sound was [{string.Join(",", dismissSounds)}], expected '{expectedDismissSound}'.");

        hud = Step(director, game, showUi: true);
        Check(!game.Paused, "Combat pause did not release after the wager ceremony was dismissed.");

        // Overlay-loss safety: AcceptWager with showUi true opens the ceremony, then a showUi false tick must clear it.
        game.PlayerPosition = Encounters.ArenaCenter;
        hud = DriveToAltar(director, game, hud, 9000);
        var secondWager = hud.ActiveWager!;
        var secondAccepted = Step(director, game,
            new HudCommand(secondWager.AltarId, HudAction.AcceptWager, 0), showUi: true);
        Check(secondAccepted.ActiveWagerCeremony is not null && game.Paused,
            "Second altar AcceptWager did not open ActiveWagerCeremony with pause held.");
        var overlayLost = Step(director, game, showUi: false);
        Check(overlayLost.ActiveWagerCeremony is null && !game.Paused,
            "Overlay loss must clear ActiveWagerCeremony and release pause immediately so headless runs never stall.");
    }
}

static void TranscendentBlueRequirementsAndUnlock()
{
    const int pbIndex = (int)UpgradeId.ProtoBahamut;
    UpgradeId[] otherFive =
    [
        UpgradeId.Lapide, UpgradeId.Whirlwind, UpgradeId.SwordBarrage, UpgradeId.AbyssalChain, UpgradeId.FlamePillar
    ];

    Progression MakeReady()
    {
        var p = new Progression(new RunRandom(42), default);
        foreach (var id in otherFive)
            p.SetSpellSandbox(id, Progression.SpellMaxRank, evolved: true);
        p.SetSpellSandbox(UpgradeId.ProtoBahamut, Progression.SpellMaxRank, evolved: false);
        for (int i = Progression.SpellCount; i < Progression.SpellCount + Progression.MaxPassiveSlots; i++)
            p.SetPassiveSandbox((UpgradeId)i, Progression.MaxRank((UpgradeId)i));
        p.SetPassiveSandbox(UpgradeId.PrimalResonance, Progression.PassiveMaxRank);
        p.BossesDefeated = Progression.TranscendBossesDefeated;
        return p;
    }

    // All requirements met: offered as Transcendent Blue on CardRung.Transcendent and ready footnote.
    {
        var p = MakeReady();
        Check(p.CanEvolve(pbIndex), "Transcendent Blue should be evolvable when all requirements are met.");
        string? footnote = p.AttackSlotSummaries().FirstOrDefault(s => s.Name == "Proto Bahamut")?.Footnote;
        Check(footnote == "Ready to evolve into Transcendent Blue", $"Ready footnote mismatch: '{footnote}'.");
        Check(p.ForceOfferSandbox(), "ForceOfferSandbox failed for ready Transcendent Blue.");
        Check(p.Cards.Length == 1 && p.Cards[0].Title == "Transcendent Blue" && p.Cards[0].IsEvolution && p.Cards[0].Rung == CardRung.Transcendent,
            $"Expected only Transcendent Blue evolution card, got [{string.Join(", ", p.Cards.Select(c => $"{c.Title}:{c.Rung}"))}].");
        Check(p.Select(0) && p.Evolved(UpgradeId.ProtoBahamut) && p.EvolvedAttackCount == otherFive.Length,
            "Transcendent Blue evolution failed or consumed the other evolved attacks.");
    }

    // Primal Resonance below max rank blocks alone.
    {
        var p = MakeReady();
        p.SetPassiveSandbox(UpgradeId.PrimalResonance, Progression.PassiveMaxRank - 1);
        Check(!p.CanEvolve(pbIndex), "Transcendent Blue must be blocked when Primal Resonance is below Lv.5.");
        p.ForceOfferSandbox();
        Check(!p.Cards.Any(c => c.Title == "Transcendent Blue"), "Transcendent Blue card offered while Primal Resonance below Lv.5.");
    }

    // Fewer than 2 other evolved attacks blocks alone.
    {
        var p = MakeReady();
        p.SetSpellSandbox(UpgradeId.Whirlwind, Progression.SpellMaxRank, evolved: false);
        p.SetSpellSandbox(UpgradeId.SwordBarrage, Progression.SpellMaxRank, evolved: false);
        p.SetSpellSandbox(UpgradeId.AbyssalChain, Progression.SpellMaxRank, evolved: false);
        p.SetSpellSandbox(UpgradeId.FlamePillar, Progression.SpellMaxRank, evolved: false);
        Check(!p.CanEvolve(pbIndex), "Transcendent Blue must be blocked with only 1 other evolved attack.");
        p.ForceOfferSandbox();
        Check(!p.Cards.Any(c => c.Title == "Transcendent Blue"), "Transcendent Blue card offered with fewer than 2 other evolved attacks.");
    }

    // Fewer than 4 bosses defeated blocks alone.
    {
        var p = MakeReady();
        p.BossesDefeated = Progression.TranscendBossesDefeated - 1;
        Check(!p.CanEvolve(pbIndex), "Transcendent Blue must be blocked below 4 bosses defeated.");
        p.ForceOfferSandbox();
        Check(!p.Cards.Any(c => c.Title == "Transcendent Blue"), "Transcendent Blue card offered below 4 bosses defeated.");
    }

    // Proto Bahamut below Lv.5 blocks alone.
    {
        var p = MakeReady();
        p.SetSpellSandbox(UpgradeId.ProtoBahamut, Progression.SpellMaxRank - 1, evolved: false);
        Check(!p.CanEvolve(pbIndex), "Transcendent Blue must be blocked while Proto Bahamut is below Lv.5.");
    }

    // Partial progress footnote and AttackSlotSummaries "ready to evolve" consistency for all slots.
    {
        var p = new Progression(new RunRandom(7), default);
        p.SetSpellSandbox(UpgradeId.ProtoBahamut, Progression.SpellMaxRank, evolved: false);
        p.SetPassiveSandbox(UpgradeId.PrimalResonance, 3);
        p.SetSpellSandbox(UpgradeId.Lapide, Progression.SpellMaxRank, evolved: true);
        p.BossesDefeated = 2;
        string? footnote = p.AttackSlotSummaries().First(s => s.Name == "Proto Bahamut").Footnote;
        Check(footnote == "Transcends: Resonance 3/5 · Evolved 1/2 · Bosses 2/4", $"Partial transcend footnote mismatch: '{footnote}'.");
        for (int i = 0; i < Progression.SpellCount; i++)
            Check(!p.CanEvolve(i), "CanEvolve unexpectedly true on partial-progress build.");

        // Non-PB spell ready-to-evolve slot hint matches CanEvolve.
        p.SetSpellSandbox(UpgradeId.Whirlwind, Progression.SpellMaxRank, evolved: false);
        for (int i = 0; i < Progression.SpellCount; i++)
        {
            var id = (UpgradeId)i;
            if (p.Rank(id) <= 0) continue;
            string? fn = p.AttackSlotSummaries().FirstOrDefault(s => s.Name == Progression.GetDisplayName(id) && !s.Evolved)?.Footnote;
            if (fn is null) continue;
            Check(fn.StartsWith("Ready to evolve", StringComparison.Ordinal) == p.CanEvolve(i),
                $"Slot hint '{fn}' disagrees with CanEvolve({id})={p.CanEvolve(i)}.");
        }
    }

    // Base Proto Bahamut union (fuse 2 evolved attacks) is unchanged and distinct evolution count survives fusion.
    {
        var p = new Progression(new RunRandom(9), default);
        p.SetSpellSandbox(UpgradeId.Lapide, Progression.SpellMaxRank, evolved: true);
        p.SetSpellSandbox(UpgradeId.Whirlwind, Progression.SpellMaxRank, evolved: true);
        Check(p.RunEvolutionCount == 2 && p.EvolvedAttackCount == 2, "Expected 2 distinct run evolutions before fusion.");
        int unionIdx = -1;
        for (int attempt = 0; attempt < 30 && unionIdx < 0; attempt++)
        {
            Check(p.ForceOfferSandbox(), "Base Proto Bahamut union offer missing with 2 evolved attacks and 0 bosses.");
            unionIdx = Array.FindIndex(p.Cards, c => c.Title == "Proto Bahamut" && c.Category == "Union");
        }
        Check(unionIdx >= 0 && p.Cards[unionIdx].Rung == CardRung.Union, "Base Proto Bahamut Union card missing or wrong rung.");
        Check(p.Select(unionIdx) && p.Rank(UpgradeId.ProtoBahamut) == 1 && p.EvolvedAttackCount == 0, "Base union fusion failed.");
        Check(p.RunEvolutionCount == 2, "RunEvolutionCount must still count evolutions that were fused into Proto Bahamut.");
        p.SetSpellSandbox(UpgradeId.SwordBarrage, Progression.SpellMaxRank, evolved: true);
        p.SetSpellSandbox(UpgradeId.AbyssalChain, Progression.SpellMaxRank, evolved: true);
        Check(p.RunEvolutionCount == 4, $"Expected 4 distinct run evolutions, got {p.RunEvolutionCount}.");
        p.SetSpellSandbox(UpgradeId.SwordBarrage, Progression.SpellMaxRank, evolved: false);
        p.SetSpellSandbox(UpgradeId.SwordBarrage, Progression.SpellMaxRank, evolved: true);
        Check(p.RunEvolutionCount == 4, "Re-evolving the same spell must not increase distinct evolution count.");
    }

    // Permanent unlock definition: target 12 total evolutions across runs, claimed survives profile reloads and stays unlocked.
    {
        var def = UnlockCatalog.Find("atk_proto_bahamut");
        Check(def is not null, "Missing atk_proto_bahamut unlock definition.");
        var udef = def!;
        var (twelveCur, twelveTarget) = udef.Measure(new UnlockProgressStats(0, 0, 0, 0, 12, 0, 0, 0, 0, 0, 0, 0, 0));
        Check(udef.ConditionText == "Evolve 12 attack spells in total, across runs." &&
              udef.Measure(default(UnlockProgressStats)).Item1 == 0 && twelveCur == 12 && twelveTarget == 12 &&
              udef.Measure(new UnlockProgressStats(0, 0, 0, 0, 11, 0, 0, 0, 0, 0, 0, 0, 0)).Item1 < 12,
            "atk_proto_bahamut unlock definition does not require 12 total evolutions across runs.");
        Check(!UnlockCatalog.IsUpgradeUnlocked(UpgradeId.ProtoBahamut, new HashSet<string>(StringComparer.Ordinal), enforce: true),
            "Proto Bahamut must be locked when progression is enforced and unlock not claimed.");

        using var dir = new TestDirectory();
        var store = new MetaProfileStore(dir.Path, _ => { });
        store.TrySaveUnlockProgress(0, 0, 12, 0, 0, 0, 0, 0, 0, newClaimableIds: ["atk_proto_bahamut"]);
        Check(!store.UnlockedIds.Contains("atk_proto_bahamut") && store.ClaimableIds.Contains("atk_proto_bahamut"),
            "Unlock progress should record 12-evolution milestone as claimable, not auto-claimed.");
        Check(store.TryClaimUnlock("atk_proto_bahamut") && store.UnlockedIds.Contains("atk_proto_bahamut"),
            "Claiming atk_proto_bahamut failed.");
        store.TrySaveUnlockProgress(0, 0, 0, 0, 0, 1, 0, 0, 0);
        Check(store.UnlockedIds.Contains("atk_proto_bahamut") &&
              UnlockCatalog.IsUpgradeUnlocked(UpgradeId.ProtoBahamut, store.UnlockedIds, enforce: true),
            "Claimed Proto Bahamut unlock was not retained.");
    }

    // Training sandbox forcing still bypasses transcend requirements (direct SetSpellSandbox and ToggleSpellEvolved).
    {
        using var dir = new TestDirectory();
        var deckPos = new System.Numerics.Vector3(2f, 12.5f, 12f);
        var game = new FakeBridge
        {
            InQuest = false,
            IsTraining = true,
            Ready = true,
            NaturalKills = false,
            Attack = 8000,
            PartyCount = 2,
            PlayerPosition = deckPos,
            TrainingDummyPosition = deckPos + new System.Numerics.Vector3(4f, 0f, 4f),
            PartyMembers =
            [
                new(0, "Gran", deckPos, 8000, 100_000, 100_000, true),
            ]
        };
        var director = new RunDirector(dir.Path, new SurvivorSettings(1800, 300, 12, 77), _ => { });
        game.Advance();
        director.Tick(game, 0.1, null, upgradeUiAvailable: true, trainingCommand: new TrainingCommand(TrainingCommandKind.Enable));
        HudState h = director.Tick(game, 0.1, null, upgradeUiAvailable: true,
            trainingCommand: new TrainingCommand(TrainingCommandKind.ToggleSpellEvolved, (int)UpgradeId.ProtoBahamut));
        Check(h.Sandbox is { Active: true } && h.Sandbox.SpellEvolved[(int)UpgradeId.ProtoBahamut],
            "Training Sandbox ToggleSpellEvolved must still force Proto Bahamut evolved without transcend requirements.");
    }
}

static void RoundChangesAndProtoBahamutUnion()
{
    var player = Encounters.ArenaCenter;
    var site = player + new System.Numerics.Vector3(3f, 0f, 0f);

    static (FakeBridge Game, LiveEnemy[] Live) MakeHeroArena(uint heroId, System.Numerics.Vector3 center, params System.Numerics.Vector3[] offsets)
    {
        var g = new FakeBridge { NaturalKills = false, HoldBosses = true, Attack = 1000, PartyCount = 1 };
        g.PlayerPosition = center;
        g.PartyMembers = [new PartyMemberInfo(0, "Hero", center, 1000, 10_000, 10_000, true, heroId)];
        var list = new LiveEnemy[offsets.Length];
        for (int i = 0; i < offsets.Length; i++)
        {
            var pos = center + offsets[i];
            g.Spawn(i + 1, 0x0500, pos, 1, 1f, out _);
            Check(g.Spawn(i + 1, 0x0500, pos, 1, 1f, out var key) == SpawnStatus.Spawned, $"Failed to spawn test enemy {i}.");
            list[i] = new(key, pos);
        }
        return (g, list);
    }

    // 1. Sandalphon Insight T2: 6 x 4.0m rays (1 centered, 5 scattered, overlap allowed).
    var (sGame, sLive) = MakeHeroArena(0x12100u, player, new System.Numerics.Vector3(3f, 0f, 0f));
    var sMastery = new SkillMasteryLoadout();
    sMastery.SetMasteryRankSandbox(0, SkillMasteryStyle.Insight, 2);
    sMastery.ProcessCombatEvents(sGame, sGame.Frame, sLive, [],
        [new(0, CombatEventKind.Hit, player, site, 80_000, false, CritOverflow.HitComboFinisherFlag)], 1);
    sMastery.ProcessCombatEvents(sGame, sGame.Frame, sLive, [],
        [new(0, CombatEventKind.Hit, player, site, 80_000, false, CritOverflow.HitComboFinisherFlag)], 2);
    for (int t = 3; t <= 6; t++)
        sMastery.ProcessCombatEvents(sGame, sGame.Frame, sLive, [], [], t);
    var rayIndices = Enumerable.Range(0, sGame.SpellEffects.Count)
        .Where(i => sGame.SpellEffects[i].Spell == MarkerKind.MasterySandalphonRay).ToArray();
    Check(rayIndices.Length == 6 && rayIndices.All(i => MathF.Abs(sGame.SpellEffects[i].Radius - 4.0f) < 0.01f),
        $"Sandalphon T2 must drop 6 x 4.0m rays, got {rayIndices.Length}.");
    Check(System.Numerics.Vector3.Distance(sGame.EffectPositions[rayIndices[0]], sLive[0].Position) < 0.5f,
        "Sandalphon T2 ray #0 must be centered on the target.");

    // 2. Sandalphon Crux: expanding ring (5m -> 30m over 3.5s, 5m band, once per enemy per wave).
    // Note: site snaps onto eNear at (+4,0,0), so eMid is 16m away and eFar (+38,0,0) is 34m away (outside 30m + 1m forgiveness).
    var (ringGame, ringLive) = MakeHeroArena(0x12100u, player,
        new System.Numerics.Vector3(4f, 0f, 0f),
        new System.Numerics.Vector3(20f, 0f, 0f),
        new System.Numerics.Vector3(38f, 0f, 0f));
    var ringMastery = new SkillMasteryLoadout();
    ringMastery.SetMasteryRankSandbox(0, SkillMasteryStyle.Crux, 2);
    for (int t = 1; t <= 5; t++)
        ringMastery.ProcessCombatEvents(ringGame, ringGame.Frame, ringLive, [],
            [new(0, CombatEventKind.SkillHit, player, player, 80_000, false, CritOverflow.HitSkillAttackFlag)], t);
    ringMastery.ProcessCombatEvents(ringGame, ringGame.Frame, ringLive, [], [], 6);
    int nearEarlyHits = ringGame.DamageCalls;
    Check(nearEarlyHits >= 1, $"Expanding ring must hit near enemy (4m) immediately, got {nearEarlyHits}.");
    for (int t = 7; t <= 42; t++)
        ringMastery.ProcessCombatEvents(ringGame, ringGame.Frame, ringLive, [], [], t);
    Check(ringGame.DamageCalls == nearEarlyHits + 1,
        $"Expanding ring must hit near (4m) + mid (20m) once each and miss far (34m), got {ringGame.DamageCalls} (early={nearEarlyHits}).");

    // 3. Io Insight T3: max-charge RMB triggers em8401 #9040 (12m, instant explosion) once per cast.
    var (ioGame, ioLive) = MakeHeroArena(0x10400u, player, new System.Numerics.Vector3(3f, 0f, 0f));
    var ioMastery = new SkillMasteryLoadout();
    ioMastery.SetMasteryRankSandbox(0, SkillMasteryStyle.Insight, 3);
    ioGame.QueueIoMaxChargeHit(0);
    ioMastery.ProcessCombatEvents(ioGame, ioGame.Frame, ioLive, [],
        [new(0, CombatEventKind.Hit, player, site, 120_000, false, CritOverflow.HitChargedAttackFlag),
         new(0, CombatEventKind.Hit, player, site, 120_000, false, CritOverflow.HitChargedAttackFlag)], 1);
    var logosHits = ioGame.SpellEffects.Where(e => e.Spell == MarkerKind.MasteryIoLogosEcho).ToArray();
    Check(logosHits.Length == 1 && MathF.Abs(logosHits[0].Radius - 12.0f) < 0.01f,
        $"Io T3 Logos Echo must fire once per cast at 12.0m, got {logosHits.Length}.");
    var ioInsightDef = SkillMasteryCatalog.GetHero(HeroMasteryKit.Io).Insight;
    Check(ioInsightDef.Tier3Desc.Contains("Logos Echo", StringComparison.Ordinal) && ioInsightDef.Tier3Desc.Contains("12m", StringComparison.Ordinal),
        "Io Insight T3 description must document the 12m Logos Echo explosion.");

    // 4. Proto Bahamut Union Evolution (requires 2 evolved attacks, fuses 2 -> 1, evolves into Transcendent Blue).
    var prog = new Progression(new RunRandom(7), default);
    prog.SetSpellSandbox(UpgradeId.Lapide, 5, evolved: true);
    prog.SetSpellSandbox(UpgradeId.SwordBarrage, 5, evolved: false);
    Check(prog.EvolvedAttackCount == 1, $"Expected 1 evolved attack, got {prog.EvolvedAttackCount}.");
    prog.SetSpellSandbox(UpgradeId.Whirlwind, 5, evolved: true);
    prog.SetSpellSandbox(UpgradeId.AbyssalChain, 5, evolved: false);
    prog.SetSpellSandbox(UpgradeId.FlamePillar, 5, evolved: false);
    prog.SetSpellSandbox(UpgradeId.EarthShatter, 5, evolved: false);
    Check(prog.OwnedAttackCount == Progression.MaxAttackSlots && prog.EvolvedAttackCount == 2,
        "Expected 6/6 slots with 2 evolved attacks.");
    for (int i = (int)UpgradeId.Might; i <= (int)UpgradeId.MartialForce; i++)
        prog.SetPassiveSandbox((UpgradeId)i, Progression.MaxRank((UpgradeId)i));
    Check(prog.ForceOfferSandbox(), "Proto Bahamut Union should be offered even with 6/6 attack slots full.");
    int pbIdx = Array.FindIndex(prog.Cards, c => c.Title == "Proto Bahamut" && c.Category == "Union");
    Check(pbIdx >= 0, $"Expected Proto Bahamut Union card, got [{string.Join(", ", prog.Cards.Select(c => $"{c.Title}:{c.Category}"))}].");
    Check(prog.Cards[pbIdx].Rung == CardRung.Union, $"Proto Bahamut Union unlock card must use CardRung.Union, got {prog.Cards[pbIdx].Rung}.");
    Check(prog.Select(pbIdx), "Selecting Proto Bahamut Union failed.");
    Check(prog.Rank(UpgradeId.ProtoBahamut) == 1 && prog.EvolvedAttackCount == 0 && prog.Rank(UpgradeId.Lapide) == 0 && prog.Rank(UpgradeId.Whirlwind) == 0,
        "Proto Bahamut Union must consume 2 evolved attacks and unlock at Lv.1.");

    // Union evolution card must use CardRung.Transcendent once all Transcendent Blue requirements are met.
    prog.SetSpellSandbox(UpgradeId.ProtoBahamut, Progression.SpellMaxRank, evolved: false);
    prog.SetPassiveSandbox(UpgradeId.PrimalResonance, Progression.PassiveMaxRank);
    prog.BossesDefeated = Progression.TranscendBossesDefeated;
    // Lock out the other eligible cards so the offer deterministically includes the Transcendent Blue evolution card.
    prog.SetSpellSandbox(UpgradeId.Lapide, Progression.SpellMaxRank, evolved: true);
    prog.SetSpellSandbox(UpgradeId.SwordBarrage, Progression.SpellMaxRank, evolved: true);
    prog.SetSpellSandbox(UpgradeId.AbyssalChain, Progression.SpellMaxRank, evolved: true);
    prog.SetSpellSandbox(UpgradeId.FlamePillar, Progression.SpellMaxRank, evolved: true);
    prog.SetSpellSandbox(UpgradeId.EarthShatter, Progression.SpellMaxRank, evolved: true);
    Check(prog.ForceOfferSandbox(), "Proto Bahamut evolution offer should be available at Lv.5 with all transcend requirements met.");
    int txIdx = Array.FindIndex(prog.Cards, c => c.Title == "Transcendent Blue");
    Check(txIdx >= 0 && prog.Cards[txIdx].IsEvolution && prog.Cards[txIdx].Rung == CardRung.Transcendent,
        $"Transcendent Blue evolution card must use CardRung.Transcendent, got [{string.Join(", ", prog.Cards.Select(c => $"{c.Title}:{c.Rung}"))}].");

    // Wave 1 Union attack trim (-30% dmg & cap vs 19.2x / 5.7M / 60.0s / 52.5s): 13.44x ATK, 3.99M base cap, 60.0s Lv.5 CD, 52.5s evolved CD.
    var pbFresh = new Progression(new RunRandom(11), default);
    var pbBase = SpellScheduler.PreviewMetrics(UpgradeId.ProtoBahamut, 1, evolved: false, pbFresh);
    var pbLv5 = SpellScheduler.PreviewMetrics(UpgradeId.ProtoBahamut, 5, evolved: false, pbFresh);
    var pbEvo = SpellScheduler.PreviewMetrics(UpgradeId.ProtoBahamut, 5, evolved: true, pbFresh);
    double pbSynergy = 1.0 + pbFresh.SummonDamageBonus * SpellScheduler.SummonAttackSynergyRate;
    double pbBaseAtkExpected = 13.44 * pbFresh.Might * pbSynergy;
    double pbBaseCapExpected = 3_990_000.0 * pbFresh.DamageCapScale * pbSynergy;
    double pbLv5AtkExpected = 13.44 * (1.0 + 4 * 0.25) * pbFresh.Might * pbSynergy;
    double pbLv5CapExpected = 3_990_000.0 * pbFresh.DamageCapScale * (1.0 + 4 * 0.75) * pbSynergy;
    double pbEvoAtkExpected = 13.44 * (1.0 + 4 * 0.25) * pbFresh.Might * 1.55 * pbSynergy;
    double pbEvoCapExpected = 3_990_000.0 * pbFresh.DamageCapScale * (1.0 + 4 * 0.75) * 1.6 * pbSynergy;
    Check(Math.Abs(pbBase.AttackMultiplier - pbBaseAtkExpected) < 0.01 &&
          Math.Abs(pbBase.DamageCap - pbBaseCapExpected) < 100.0 &&
          Math.Abs(pbLv5.AttackMultiplier - pbLv5AtkExpected) < 0.01 &&
          Math.Abs(pbLv5.DamageCap - pbLv5CapExpected) < 100.0 &&
          Math.Abs(pbEvo.AttackMultiplier - pbEvoAtkExpected) < 0.01 &&
          Math.Abs(pbEvo.DamageCap - pbEvoCapExpected) < 100.0 &&
          Math.Abs(pbLv5.CooldownSeconds - 60.0f) < 0.01f &&
          Math.Abs(pbEvo.CooldownSeconds - 52.5f) < 0.01f,
        $"Proto Bahamut preview mismatch: base {pbBase.AttackMultiplier:0.00}x/{pbBase.DamageCap:0} (want {pbBaseAtkExpected:0.00}x/{pbBaseCapExpected:0}), " +
        $"Lv5 {pbLv5.AttackMultiplier:0.00}x/{pbLv5.DamageCap:0} (want {pbLv5AtkExpected:0.00}x/{pbLv5CapExpected:0}), " +
        $"evo {pbEvo.AttackMultiplier:0.00}x/{pbEvo.DamageCap:0} (want {pbEvoAtkExpected:0.00}x/{pbEvoCapExpected:0}), " +
        $"cd={pbLv5.CooldownSeconds:0.0}/{pbEvo.CooldownSeconds:0.0}.");

    // Evolve Proto Bahamut -> Transcendent Blue and verify base/evo expanding ticks + burst.
    var pbGame = new FakeBridge { NaturalKills = false, HoldBosses = true, Attack = 1 };
    var pbPos = pbGame.Frame.PlayerPosition + new System.Numerics.Vector3(8f, 0f, 0f);
    pbGame.Spawn(1, 0x0500, pbPos, 250, 1000f, out _);
    Check(pbGame.Spawn(1, 0x0500, pbPos, 250, 1000f, out var pbEnemy) == SpawnStatus.Spawned, "Proto Bahamut enemy did not spawn.");
    LiveEnemy[] pbLive = [new(pbEnemy, pbPos)];
    var pbSched = new SpellScheduler(8) { AutoCastEnabled = false };
    var pbProg = new Progression(new RunRandom(9), default);
    pbProg.SetSpellSandbox(UpgradeId.ProtoBahamut, 5, evolved: false);
    Check(pbSched.CastImmediate(pbGame, pbGame.Frame, pbProg, pbLive, UpgradeId.ProtoBahamut, tick: 1), "Base Proto Bahamut failed to cast.");
    for (int t = 2; t <= 40; t++) pbSched.Cast(pbGame, pbGame.Frame, pbProg, pbLive, t);
    Check(pbSched.Hits == 10 && pbGame.SpellEffects.Any(e => e.Spell == MarkerKind.ProtoBahamut),
        $"Base Proto Bahamut must deliver 9 ticks + 1 burst = 10 hits (got {pbSched.Hits}).");
    pbProg.SetSpellSandbox(UpgradeId.ProtoBahamut, 5, evolved: true);
    Check(pbSched.CastImmediate(pbGame, pbGame.Frame, pbProg, pbLive, UpgradeId.ProtoBahamut, tick: 50), "Evo Proto Bahamut failed to cast.");
    for (int t = 51; t <= 90; t++) pbSched.Cast(pbGame, pbGame.Frame, pbProg, pbLive, t);
    Check(pbSched.Hits == 20 && pbGame.SpellEffects.Any(e => e.Spell == MarkerKind.ProtoBahamutEvo),
        $"Transcendent Blue must deliver 9 ticks + 1 burst = 10 additional hits (got {pbSched.Hits}).");

    // 5. Wager altar 3D prop spawn/retire lifecycle in RunDirector.
    static HudCommand? ResolveAny(HudState h)
    {
        if (h.ActiveWager is not null || h.ActiveWagerCeremony is not null) return null;
        if (h.ActiveTreasure is { } tc) return new HudCommand(tc.CeremonyId, HudAction.DismissTreasure, 0);
        if (h.ActiveRuneShop is { } rs) return new HudCommand(rs.ShopId, HudAction.CloseRuneShop, 0);
        if (h.ActiveMasteryShop is { } ms) return new HudCommand(ms.ShopId, HudAction.CloseMasteryShop, 0);
        if (h.Cards.Length > 0) return new HudCommand(h.OfferId, HudAction.Select, 0);
        return null;
    }

    using var dir = new TestDirectory();
    var director = new RunDirector(dir.Path, new SurvivorSettings(940, 24, 2, 4242, UseNativeConfluxUi: false), _ => { });
    var wGame = new FakeBridge { NaturalKills = true, HoldBosses = true, PartyCount = 1, Attack = 150 };
    var hud = Step(director, wGame, showUi: true);
    int guard = 0;
    while (guard++ < 6000 && !(hud.Rewards is { WagerAltarPresent: true } && hud.ActiveWager is null))
        hud = Step(director, wGame, ResolveAny(hud), showUi: true);
    Check(hud.Rewards is { WagerAltarPresent: true }, "Altar did not appear within 6000 steps.");
    Check(wGame.WagerAltarsSpawned == 1 && wGame.WagerAltarsRetired == 0,
        $"Expected 1 altar prop spawned and 0 retired, got {wGame.WagerAltarsSpawned}/{wGame.WagerAltarsRetired}.");
    int scanGuard = 0;
    while (hud.ActiveWager is null && hud.Rewards is { WagerAltarPresent: true } && scanGuard < 200)
    {
        float angle = scanGuard++ * (MathF.PI * 2f / 144f);
        wGame.PlayerPosition = new System.Numerics.Vector3(
            player.X + MathF.Cos(angle) * 15f, player.Y, player.Z + MathF.Sin(angle) * 15f);
        hud = Step(director, wGame, ResolveAny(hud), showUi: true);
    }
    var wOffer = hud.ActiveWager!;
    Step(director, wGame, new HudCommand(wOffer.AltarId, HudAction.DeclineWager, 0), showUi: true);
    Check(wGame.WagerAltarsRetired == 1,
        $"Expected altar prop retired on decline, got {wGame.WagerAltarsRetired}.");
}

static void RolanEndgameEncounterAndMechanicsInvariants()
{
    // 0. Dynamic Transmarvel Voucher resolution & catalog invariants.
    var resolvedVoucher = ExchangeCatalog.ResolveTransmarvelVoucher(null);
    Check(resolvedVoucher.ItemId == 0x58fc9b99u && resolvedVoucher.Code == "21_0001" &&
          resolvedVoucher.SpriteName == "cmn_icitm_21_0001" && resolvedVoucher.DefaultMaxStock == 99_999 &&
          resolvedVoucher.GoldCostPerUnit == ExchangeCatalog.TransmarvelVoucherGoldCost &&
          resolvedVoucher.GoldCostPerUnit == 120,
        $"Transmarvel Voucher fallback mismatch (id=0x{resolvedVoucher.ItemId:x}, code={resolvedVoucher.Code}, cost={resolvedVoucher.GoldCostPerUnit}).");
    Check(RolanCatalog.ExKeystones.Length == 13 && RolanCatalog.Substats.Length == 13 && RolanCatalog.SpellMods.Length == 10,
        $"Rolan catalog counts mismatch (EX={RolanCatalog.ExKeystones.Length}, Sub={RolanCatalog.Substats.Length}, Mod={RolanCatalog.SpellMods.Length}).");
    Check(RolanCatalog.TierWeights.Sum() == 100 &&
          RolanCatalog.VoucherCostMultiplier == 10 &&
          RolanCatalog.ExCostVouchers == 3 * RolanCatalog.VoucherCostMultiplier && RolanCatalog.ExCostVouchers == 30 &&
          RolanCatalog.SpellModCostVouchers == 2 * RolanCatalog.VoucherCostMultiplier && RolanCatalog.SpellModCostVouchers == 20 &&
          RolanCatalog.SubstatRollCostNoLocks == 1 * RolanCatalog.VoucherCostMultiplier &&
          RolanCatalog.SubstatRollCostOneLock == 2 * RolanCatalog.VoucherCostMultiplier &&
          RolanCatalog.SubstatRollCostTwoLocks == 4 * RolanCatalog.VoucherCostMultiplier &&
          RolanCatalog.SubstatRollCost(0) == RolanCatalog.SubstatRollCostNoLocks && RolanCatalog.SubstatRollCost(0) == 10 &&
          RolanCatalog.SubstatRollCost(1) == RolanCatalog.SubstatRollCostOneLock && RolanCatalog.SubstatRollCost(1) == 20 &&
          RolanCatalog.SubstatRollCost(2) == RolanCatalog.SubstatRollCostTwoLocks && RolanCatalog.SubstatRollCost(2) == 40 &&
          RolanCatalog.MaxExPromotionsPerVisit == 1 && RolanCatalog.MaxRollsPerVisit == 8,
        "Rolan tier weights or voucher cost/visit-cap constants mismatch.");

    // 1. 1,000-seed zero-collision schedule simulation (15:00 anchor guaranteed, Historiath yields 15:00 once, :30 slots, 0 collisions, 0% zero-Phase-2 runs).
    int collisions = 0;
    int zeroPhase2Runs = 0;
    int anchorHits = 0;
    int totalRolanVisits = 0;
    for (int seed = 1; seed <= 1000; seed++)
    {
        var rng = new RunRandom(seed * 7919);
        int sieroEnd = 0, histEnd = 0, rolanEnd = 0;
        int sieroMiss = 0, histMiss = 0, rolanMiss = 0;
        int phase2Visits = 0;
        for (int sec = 1; sec <= 1800; sec++)
        {
            if (sieroEnd > 0 && sec >= sieroEnd) sieroEnd = 0;
            if (histEnd > 0 && sec >= histEnd) histEnd = 0;
            if (rolanEnd > 0 && sec >= rolanEnd) rolanEnd = 0;

            if (sec % 120 == 0 && sec < 1790 && histEnd == 0 && rolanEnd == 0)
            {
                bool spawn = sieroMiss >= 2 || rng.Next(1000) < 550;
                if (spawn) { sieroMiss = 0; sieroEnd = sec + 30; } else sieroMiss++;
            }
            if (sec >= 180 && (sec - 180) % 120 == 0 && sec != 900 && sec < 1790 && sieroEnd == 0 && rolanEnd == 0)
            {
                bool spawn = histMiss >= 1 || rng.Next(1000) < 600;
                if (spawn) { histMiss = 0; histEnd = sec + 30; } else histMiss++;
            }
            bool isAnchor = sec == RolanCatalog.AnchorElapsedSeconds;
            bool isCadence = sec >= RolanCatalog.CadenceStartElapsedSeconds &&
                (sec - RolanCatalog.CadenceStartElapsedSeconds) % RolanCatalog.CadenceIntervalSeconds == 0;
            if ((isAnchor || isCadence) && sec < 1790 && sieroEnd == 0 && histEnd == 0)
            {
                bool spawn = isAnchor || rolanMiss >= RolanCatalog.PityMissLimit || rng.Next(1000) < 600;
                if (spawn)
                {
                    rolanMiss = 0;
                    rolanEnd = sec + RolanCatalog.StayDurationSeconds;
                    totalRolanVisits++;
                    if (isAnchor) anchorHits++;
                    if (RolanCatalog.IsPhase2Unlocked(sec * RunDirector.TicksPerSecond, 1800)) phase2Visits++;
                }
                else rolanMiss++;
            }

            int activeNpcs = (sieroEnd > 0 ? 1 : 0) + (histEnd > 0 ? 1 : 0) + (rolanEnd > 0 ? 1 : 0);
            if (activeNpcs > 1) collisions++;
        }
        if (phase2Visits == 0) zeroPhase2Runs++;
    }
    Check(anchorHits == 1000 && collisions == 0 && zeroPhase2Runs == 0 && totalRolanVisits >= 4000,
        $"1000-seed Rolan schedule check failed (anchors={anchorHits}, collisions={collisions}, zeroP2={zeroPhase2Runs}, visits={totalRolanVisits}).");

    // 2. Phase 2 <10:00 remaining gate (strict boundary at remaining == 600s vs 599.9s).
    Check(!RolanCatalog.IsPhase2Unlocked(12_000, 1800) && RolanCatalog.IsPhase2Unlocked(12_001, 1800) &&
          !RolanCatalog.IsPhase2Unlocked(9_000, 1800) && RolanCatalog.IsPhase2Unlocked(15_000, 1800),
        "Phase 2 must stay locked at >=10:00 remaining (12000 ticks) and unlock at <10:00 remaining (12001+ ticks).");

    // 3. Slot locking (0/1/2 locks, 3rd lock rejected), 10/20/40 voucher cost, Keep Old vs Equip New, visit caps (2 EX + 8 rolls).
    var craftBridge = new FakeBridge();
    craftBridge.ItemStock[resolvedVoucher.ItemId] = 500;
    craftBridge.ItemMaxStock[resolvedVoucher.ItemId] = 99_999;
    var craftProg = new Progression(new RunRandom(42), default);
    var rolan = new RolanState();
    craftProg.Rolan = rolan;
    craftProg.SetPassiveSandbox(UpgradeId.Might, 5);
    craftProg.SetPassiveSandbox(UpgradeId.Haste, 5);
    craftProg.SetPassiveSandbox(UpgradeId.Area, 5);
    craftProg.SetSpellSandbox(UpgradeId.Lapide, 5, evolved: true);

    rolan.BeginVisit(craftProg, isAnchorVisit: false, maxExPerVisit: 2);
    // EX promotions: 30 vouchers each; 3rd rejected under an explicit 2-per-visit budget (Standard default is 1)
    Check(rolan.TryPromoteEx(0, craftProg, craftBridge, resolvedVoucher.ItemId, out _, out _) && craftBridge.ItemStock[resolvedVoucher.ItemId] == 470,
        "1st EX promotion must cost 30 vouchers.");
    Check(rolan.TryPromoteEx(1, craftProg, craftBridge, resolvedVoucher.ItemId, out _, out _) && craftBridge.ItemStock[resolvedVoucher.ItemId] == 440,
        "2nd EX promotion must cost 30 vouchers.");
    Check(!rolan.TryPromoteEx(2, craftProg, craftBridge, resolvedVoucher.ItemId, out var exLimMsg, out _) &&
          exLimMsg.Contains("limit", StringComparison.OrdinalIgnoreCase) && craftBridge.ItemStock[resolvedVoucher.ItemId] == 440,
        $"3rd EX promotion in same visit must be rejected without spending vouchers (msg='{exLimMsg}').");

    // Phase 2 substat roll (0 locked = 10 vouchers), Equip New commits; Keep Old discards while still spending vouchers
    var rollRng = new RunRandom(777);
    Check(!rolan.TryRollSubstats(0, phase2Unlocked: false, craftProg, craftBridge, resolvedVoucher.ItemId, rollRng, out _, out _),
        "Substat roll must be rejected before Phase 2 unlocks.");
    Check(rolan.TryRollSubstats(0, phase2Unlocked: true, craftProg, craftBridge, resolvedVoucher.ItemId, rollRng, out _, out _) &&
          craftBridge.ItemStock[resolvedVoucher.ItemId] == 430 && rolan.HasPendingRoll,
        "0-lock substat roll must cost 10 vouchers and enter pending state.");
    // Before resolving, existing substats must still be empty!
    Check(rolan.GetSubstats(0).All(s => s.Value == 0f), "Pending substat roll must not overwrite existing slots before Equip New.");
    Check(rolan.TryResolveSubstatRoll(equipNew: true, out _, out _) && rolan.GetSubstats(0).All(s => s.Value > 0f),
        "Equip New must commit rolled substats.");
    var committed = rolan.GetSubstats(0);

    // Lock slot 0 -> cost 20 vouchers; Keep Old preserves committed slots while consuming 20 vouchers
    Check(rolan.TryToggleSubstatLock(0, 0, out _, out _), "Locking slot 0 failed.");
    Check(rolan.TryRollSubstats(0, phase2Unlocked: true, craftProg, craftBridge, resolvedVoucher.ItemId, rollRng, out _, out _) &&
          craftBridge.ItemStock[resolvedVoucher.ItemId] == 410,
        "1-lock substat roll must cost 20 vouchers.");
    var pendingShop = rolan.BuildShopState(1, craftProg, 410, true, resolvedVoucher.ItemId, resolvedVoucher.SpriteName, true, 0, "", 0);
    Check(pendingShop.PendingSubstatRoll is not null &&
          pendingShop.PendingSubstatRoll.CandidateSlots[0].Kind == committed[0].Kind &&
          pendingShop.PendingSubstatRoll.CandidateSlots[0].Tier == committed[0].Tier &&
          pendingShop.PendingSubstatRoll.CandidateSlots[0].Locked,
        "Locked slot 0 must be preserved verbatim across reroll.");
    Check(rolan.TryResolveSubstatRoll(equipNew: false, out _, out _), "Keep Old failed.");
    var afterKeep = rolan.GetSubstats(0);
    Check(afterKeep[0].Kind == committed[0].Kind && afterKeep[1].Kind == committed[1].Kind && afterKeep[2].Kind == committed[2].Kind,
        "Keep Old must leave all existing substats unchanged.");

    // Lock slot 1 -> 2 locked = 40 vouchers; locking slot 2 must fail!
    Check(rolan.TryToggleSubstatLock(0, 1, out _, out _), "Locking slot 1 failed.");
    Check(!rolan.TryToggleSubstatLock(0, 2, out _, out _), "Locking a 3rd substat slot must be rejected.");
    Check(rolan.TryRollSubstats(0, phase2Unlocked: true, craftProg, craftBridge, resolvedVoucher.ItemId, rollRng, out _, out _) &&
          craftBridge.ItemStock[resolvedVoucher.ItemId] == 370,
        "2-lock substat roll must cost 40 vouchers.");
    Check(rolan.TryResolveSubstatRoll(equipNew: true, out _, out _), "Equip New after 2-lock failed.");
    var after2Lock = rolan.GetSubstats(0);
    Check(after2Lock[0].Kind == committed[0].Kind && after2Lock[1].Kind == committed[1].Kind,
        "Both locked slots must survive 2-lock reroll.");

    // Spell Modifier roll (20 vouchers) + Keep Old vs Equip New + 8-roll shared visit cap
    Check(rolan.TryRollSpellMod((int)UpgradeId.Lapide, phase2Unlocked: true, craftProg, craftBridge, resolvedVoucher.ItemId, rollRng, out _, out _) &&
          craftBridge.ItemStock[resolvedVoucher.ItemId] == 350,
        "Spell modifier roll must cost 20 vouchers.");
    Check(rolan.GetSpellMod(UpgradeId.Lapide) is null, "Pending spell modifier must not overwrite before Equip New.");
    Check(rolan.TryResolveSpellModRoll(equipNew: true, out _, out _) && rolan.GetSpellMod(UpgradeId.Lapide) is not null,
        "Equip New must commit spell modifier.");
    var firstMod = rolan.GetSpellMod(UpgradeId.Lapide)!.Value;
    Check(rolan.TryRollSpellMod((int)UpgradeId.Lapide, phase2Unlocked: true, craftProg, craftBridge, resolvedVoucher.ItemId, rollRng, out _, out _) &&
          rolan.TryResolveSpellModRoll(equipNew: false, out _, out _) &&
          rolan.GetSpellMod(UpgradeId.Lapide)!.Value == firstMod,
        "Keep Old on spell modifier must preserve existing modifier.");
    // Burn remaining 3 rolls (total 8/8) then verify 9th is rejected
    for (int k = 0; k < 3; k++)
    {
        Check(rolan.TryRollSpellMod((int)UpgradeId.Lapide, true, craftProg, craftBridge, resolvedVoucher.ItemId, rollRng, out _, out _) &&
              rolan.TryResolveSpellModRoll(false, out _, out _), $"Roll {6 + k}/8 failed.");
    }
    Check(rolan.VisitRollsUsed == 8 &&
          !rolan.TryRollSpellMod((int)UpgradeId.Lapide, true, craftProg, craftBridge, resolvedVoucher.ItemId, rollRng, out _, out _) &&
          craftBridge.ItemStock[resolvedVoucher.ItemId] == 270,
        "9th roll in same visit must be blocked by 8-roll shared cap without spending.");

    // 3b. Insufficient vouchers at x10 prices: spend, state and shop block reasons all agree without partial charges.
    {
        var poorBridge = new FakeBridge();
        poorBridge.ItemStock[resolvedVoucher.ItemId] = 9;
        poorBridge.ItemMaxStock[resolvedVoucher.ItemId] = 99_999;
        var poorProg = new Progression(new RunRandom(4242), default);
        var poorRolan = new RolanState();
        poorProg.Rolan = poorRolan;
        poorProg.SetPassiveSandbox(UpgradeId.Might, 5);
        poorProg.SetSpellSandbox(UpgradeId.Lapide, 5, evolved: true);
        poorRolan.BeginVisit(poorProg, isAnchorVisit: false);
        var poorRng = new RunRandom(778);
        Check(!poorRolan.TryPromoteEx(0, poorProg, poorBridge, resolvedVoucher.ItemId, out var poorExMsg, out _) &&
              poorExMsg == "Need 30 Transmarvel Vouchers to raise Astral Might to EX." &&
              poorBridge.ItemStock[resolvedVoucher.ItemId] == 9 && !poorRolan.IsExIndex(0) && poorRolan.VisitExUsed == 0,
            $"Insufficient vouchers for EX must refuse without spending (stock={poorBridge.ItemStock[resolvedVoucher.ItemId]}, msg='{poorExMsg}').");
        Check(!poorRolan.TryRollSubstats(0, phase2Unlocked: true, poorProg, poorBridge, resolvedVoucher.ItemId, poorRng, out var poorSubMsg, out _) &&
              poorSubMsg == "Need 10 Transmarvel Vouchers to roll substats (0 locked)." &&
              poorBridge.ItemStock[resolvedVoucher.ItemId] == 9 && !poorRolan.HasPendingRoll && poorRolan.VisitRollsUsed == 0,
            $"Insufficient vouchers for substat roll must refuse without spending (msg='{poorSubMsg}').");
        Check(!poorRolan.TryRollSpellMod((int)UpgradeId.Lapide, phase2Unlocked: true, poorProg, poorBridge, resolvedVoucher.ItemId, poorRng, out var poorSpellMsg, out _) &&
              poorSpellMsg == "Need 20 Transmarvel Vouchers to roll an augment." &&
              poorBridge.ItemStock[resolvedVoucher.ItemId] == 9 && !poorRolan.HasPendingRoll && poorRolan.VisitRollsUsed == 0,
            $"Insufficient vouchers for spell mod roll must refuse without spending (msg='{poorSpellMsg}').");
        var lockedBridge = new FakeBridge();
        lockedBridge.ItemStock[resolvedVoucher.ItemId] = 19;
        lockedBridge.ItemMaxStock[resolvedVoucher.ItemId] = 99_999;
        var lockedProg = new Progression(new RunRandom(4343), default);
        var lockedRolan = new RolanState();
        lockedProg.Rolan = lockedRolan;
        lockedProg.SetPassiveSandbox(UpgradeId.Might, 5);
        lockedRolan.BeginVisit(lockedProg, isAnchorVisit: false);
        var lockedRng = new RunRandom(779);
        Check(lockedRolan.TryRollSubstats(0, phase2Unlocked: true, lockedProg, lockedBridge, resolvedVoucher.ItemId, lockedRng, out _, out _) &&
              lockedRolan.TryResolveSubstatRoll(equipNew: true, out _, out _) &&
              lockedBridge.ItemStock[resolvedVoucher.ItemId] == 9,
            "Setup 0-lock roll at 10 vouchers must leave 9 vouchers.");
        Check(lockedRolan.TryToggleSubstatLock(0, 0, out _, out _), "Locking slot 0 for refusal check failed.");
        string lockedOneMsg = "";
        Check(!lockedRolan.TryRollSubstats(0, phase2Unlocked: true, lockedProg, lockedBridge, resolvedVoucher.ItemId, lockedRng, out lockedOneMsg, out _) &&
              lockedOneMsg == "Need 20 Transmarvel Vouchers to roll substats (1 locked)." &&
              lockedBridge.ItemStock[resolvedVoucher.ItemId] == 9 && !lockedRolan.HasPendingRoll,
            $"Insufficient vouchers for 1-lock substat roll must refuse without spending (msg='{lockedOneMsg}').");
        Check(lockedRolan.TryToggleSubstatLock(0, 1, out _, out _), "Locking slot 1 for refusal check failed.");
        string lockedTwoMsg = "";
        Check(!lockedRolan.TryRollSubstats(0, phase2Unlocked: true, lockedProg, lockedBridge, resolvedVoucher.ItemId, lockedRng, out lockedTwoMsg, out _) &&
              lockedTwoMsg == "Need 40 Transmarvel Vouchers to roll substats (2 locked)." &&
              lockedBridge.ItemStock[resolvedVoucher.ItemId] == 9 && !lockedRolan.HasPendingRoll,
            $"Insufficient vouchers for 2-lock substat roll must refuse without spending (msg='{lockedTwoMsg}').");
        var lockedState = lockedRolan.BuildShopState(1, lockedProg, 9, true, resolvedVoucher.ItemId, resolvedVoucher.SpriteName, true, 600, "", 0);
        Check(lockedState.Passives[0].LockedCount == 2 && lockedState.Passives[0].RerollCostVouchers == 40 &&
              lockedState.Passives[0].SubstatBlockReason == "Needs 40 Vouchers" && !lockedState.Passives[0].CanRollSubstats,
            "2-lock shop state must charge 40 vouchers and block at 9 vouchers.");
        var poorState = poorRolan.BuildShopState(1, poorProg, 9, true, resolvedVoucher.ItemId, resolvedVoucher.SpriteName, true, 600, "", 0);
        var poorPassive = poorState.Passives[0];
        var poorSpell = poorState.EvolvedSpells.Single(s => s.UpgradeId == UpgradeId.Lapide);
        Check(poorState.ExCostVouchers == 30 && poorState.SpellModCostVouchers == 20 &&
              poorPassive.ExBlockReason == "Needs 30 Vouchers" && !poorPassive.CanPromoteEx &&
              poorPassive.RerollCostVouchers == 10 && poorPassive.SubstatBlockReason == "Needs 10 Vouchers" && !poorPassive.CanRollSubstats &&
              poorSpell.RollCostVouchers == 20 && poorSpell.BlockReason == "Needs 20 Vouchers" && !poorSpell.CanRoll,
            $"Insufficient-voucher shop state mismatch (ex='{poorPassive.ExBlockReason}', reroll={poorPassive.RerollCostVouchers}, sub='{poorPassive.SubstatBlockReason}', spell='{poorSpell.BlockReason}', spellCost={poorSpell.RollCostVouchers}).");
    }

    // 4. Fortune EX B-tier floor + chest multi-roll boost + Gold post-cap DMG (+40% cap)
    var fRng = new RunRandom(999);
    for (int i = 0; i < 1000; i++)
    {
        var sRoll = RolanCatalog.RollSubstat(fRng, minBTier: true);
        var mRoll = RolanCatalog.RollSpellModifier(fRng, minBTier: true);
        Check(sRoll.Tier >= RolanTier.B && mRoll.Tier >= RolanTier.B,
            $"Fortune EX B-tier floor violated (sub={sRoll.Tier}, mod={mRoll.Tier}).");
    }
    rolan.SetExSandbox(UpgradeId.Fortune, true);
    Check(MathF.Abs(rolan.FortuneExGoldPostCapBonusPercent(5_000) - 10f) < 0.01f &&
          MathF.Abs(rolan.FortuneExGoldPostCapBonusPercent(50_000) - 40f) < 0.01f &&
          RewardOdds.NominalTripleChance(1.0f, fortuneEx: true) > RewardOdds.NominalTripleChance(1.0f, fortuneEx: false),
        "Fortune EX gold post-cap scaling (+1%/500G, max +40%) and +15% chest multi-roll odds failed.");

    // 5. Managed ShieldHp 50% cap, 3.0s hold + 4%/s decay, Aegis reflect & Vitality Second Wind (90s ICD).
    var sRolan = new RolanState();
    sRolan.SetMemberMaxHp(0, 100_000);
    sRolan.GrantShieldFraction(0, 0.35f, tick: 10);
    sRolan.GrantShieldFraction(0, 0.35f, tick: 12);
    Check(sRolan.GetShieldHp(0) == 50_000 && MathF.Abs(sRolan.GetShieldFraction(0) - 0.50f) < 0.001f,
        $"Managed shield must hard-cap at 50% Max HP (got {sRolan.GetShieldHp(0)}).");
    // During 3.0s hold (ticks 13..41): zero decay
    var shieldBridge = new FakeBridge { PartyCount = 1, PartyMembers = [new(0, "Gran", Encounters.ArenaCenter, 1000, 100_000, 100_000, true)] };
    var shieldProg = new Progression(new RunRandom(12), default) { Rolan = sRolan };
    for (int t = 13; t <= 41; t++)
        sRolan.StepTick(shieldBridge, shieldBridge.Frame, shieldProg, [], [], [], 0, t, 0.1);
    Check(sRolan.GetShieldHp(0) == 50_000, $"Shield must hold steady for 3.0s before decaying (got {sRolan.GetShieldHp(0)}).");
    // After 3.0s hold: decays at 4% Max HP/s = 4,000 HP/s over 10 ticks (1.0s)
    for (int t = 42; t <= 51; t++)
        sRolan.StepTick(shieldBridge, shieldBridge.Frame, shieldProg, [], [], [], 0, t, 0.1);
    Check(sRolan.GetShieldHp(0) == 46_000, $"Shield must decay 4%/s (4,000 HP/s -> 46,000, got {sRolan.GetShieldHp(0)}).");
    // Shield absorption (never grants i-frames; excess spills into HP)
    int afterHit = sRolan.ApplyManagedIncomingHit(0, 60_000, currentHp: 80_000, tick: 52, out int absorbed, out bool sw1);
    Check(absorbed == 46_000 && afterHit == 14_000 && !sw1 && sRolan.GetShieldHp(0) == 0,
        $"Shield absorption mismatch (absorbed={absorbed}, rem={afterHit}, shield={sRolan.GetShieldHp(0)}).");
    // Vitality EX: 50% overheal -> shield, and Second Wind lethal save on 90s ICD
    sRolan.SetExSandbox(UpgradeId.Vitality, true);
    sRolan.GrantShieldOverheal(0, 20_000, tick: 60);
    Check(sRolan.GetShieldHp(0) == 10_000, $"Vitality EX must convert 50% of overheal into shield (got {sRolan.GetShieldHp(0)}).");
    // Lethal hit beyond shield triggers Second Wind once; second lethal hit within 90s is NOT saved!
    int lethal1 = sRolan.ApplyManagedIncomingHit(0, 120_000, currentHp: 50_000, tick: 61, out int abs1, out bool swTriggered);
    Check(abs1 == 10_000 && lethal1 == 0 && swTriggered && sRolan.SecondWindsTriggered == 1,
        $"Vitality EX Second Wind did not prevent lethal hit (abs={abs1}, dmg={lethal1}, sw={swTriggered}).");
    int lethal2 = sRolan.ApplyManagedIncomingHit(0, 80_000, currentHp: 35_000, tick: 100, out _, out bool swTooSoon);
    Check(!swTooSoon && lethal2 == 80_000, "Second Wind must obey 90s ICD and not trigger again at tick 100.");
    int lethal3 = sRolan.ApplyManagedIncomingHit(0, 80_000, currentHp: 35_000, tick: 965, out _, out bool swReady);
    Check(swReady && lethal3 == 0 && sRolan.SecondWindsTriggered == 2, "Second Wind must be ready again after 90s ICD.");

    // 6. Unified Enemy VulnerabilityBucket (+120% combined cap, 0.6s per-target per-spell ICD, int.MaxValue safe).
    var bucket = new EnemyVulnerabilityBucket();
    for (int i = 0; i < 10; i++) bucket.AddGatekeeperHit(now: 100, timeUnitsPerSecond: 10); // +80%
    Check(bucket.TotalVulnerabilityPercentAt(100) == 80, "10 Gatekeeper hits must equal +80%.");
    // Same spell hitting within 0.6s (6 ticks) must respect ICD
    Check(bucket.AddVulnerabilityHit(100, 10, 6, 6.0, 0.6, now: 100, timeUnitsPerSecond: 10), "1st Rending Mark stack failed.");
    Check(!bucket.AddVulnerabilityHit(100, 10, 6, 6.0, 0.6, now: 103, timeUnitsPerSecond: 10), "Rending Mark must obey 0.6s per-target per-spell ICD.");
    for (int k = 1; k <= 5; k++)
        Check(bucket.AddVulnerabilityHit(100, 10, 6, 6.0, 0.6, now: 100 + k * 6, timeUnitsPerSecond: 10), $"Rending Mark stack {k + 1} failed.");
    // +80% Gatekeeper + +60% Rending Mark = +140% raw -> hard clamped to +120%!
    Check(bucket.TotalVulnerabilityPercentAt(130) == 120 &&
          bucket.ScaleDamageAt(1_000_000, 130) == 2_200_000 &&
          bucket.ScaleDamageAt((ulong)int.MaxValue - 10, 130) == (ulong)int.MaxValue &&
          EnemyVulnerabilityBucket.ScaleDamageByPercent(ulong.MaxValue / 2, 120) == ulong.MaxValue / 2,
        "Unified VulnerabilityBucket must cap at +120% (2.20x) and stay int.MaxValue overflow-safe.");

    // 7. All 13 Passive EX Keystones & Capped-Channel Overflow Conversion.
    var exProg = new Progression(new RunRandom(55), default);
    var exRolan = new RolanState();
    exProg.Rolan = exRolan;
    exProg.MaxAllPassivesSandbox();
    exRolan.ToggleAllPassivesExSandbox(exProg);
    for (int i = 0; i < Progression.PassiveCount; i++)
        Check(exRolan.IsExIndex(i), $"ToggleAllPassivesExSandbox did not enable EX on passive index {i}.");
    // Overflow conversion test: stack CDR, Summon, and Armor substats past hard caps -> overflow lifts Might / MaxHp!
    var baseExStats = exProg.ComputePartyStats();
    exRolan.SetSubstatDirect(0, 0, new RolanSubstatRoll(RolanSubstatKind.CooldownReduction, RolanTier.SPlusPlus, 35f));
    exRolan.SetSubstatDirect(0, 1, new RolanSubstatRoll(RolanSubstatKind.SummonDmg, RolanTier.SPlusPlus, 2500f));
    exRolan.SetSubstatDirect(0, 2, new RolanSubstatRoll(RolanSubstatKind.Armor, RolanTier.SPlusPlus, 60f));
    var overStats = exProg.ComputePartyStats();
    Check(overStats.AbilityCooldownReductionBonus == 60f &&
          overStats.SummonDamageBonus == CritOverflow.MaxSummonBonusPercent &&
          overStats.ArmorBonus == 80f &&
          overStats.MightBonus > baseExStats.MightBonus &&
          overStats.MaxHpBonus > baseExStats.MaxHpBonus &&
          overStats.SbaGainBonus > 180f,
        "Capped-channel overflow (CDR>60%, Summon>4000%, Armor>80) must clamp cleanly and convert overflow to ATK/MaxHP/SBA Gain.");
    // Verify individual EX keystones: Might EX post-cap, Haste EX Chrono Pulse, Area EX rim bonus, Amount EX +22% overflow,
    // Magnetism EX Harvest Momentum + 35m vacuum, Skybound EX Astral Resurgence, ArcaneArts EX Conduit, PrimalResonance EX echo,
    // SpellEcho EX +25% echo & 3rd echo, MartialForce EX 8-hit Vanguard Cleave.
    Check(MathF.Abs(exRolan.MightExPostCapBonusPercent(400f) - 30f) < 0.01f &&
          MathF.Abs(exRolan.MightExPostCapBonusPercent(1000f) - 60f) < 0.01f,
        "Astral Might EX Sovereign Overdrive post-cap conversion mismatch.");
    Check(SpellScheduler.CenterOverflowMultiplier(UpgradeId.Lapide, 5, true, 4, duplicatorEx: true) >
          SpellScheduler.CenterOverflowMultiplier(UpgradeId.Lapide, 5, true, 4, duplicatorEx: false),
        "Duplicator EX Echo Convergence must raise CenterOverflowMultiplier from +12% to +22%.");
    exRolan.OnPickupsCollected(15, tick: 10);
    Check(exRolan.HarvestStacks == 3 && MathF.Abs(exRolan.HarvestMightBonusAt(15) - 0.06f) < 0.001f && exRolan.ShouldVacuumPickups(10),
        "Magnetism EX Graviton Harvest momentum/vacuum mismatch.");

    var combatBridge = new FakeBridge
    {
        NaturalKills = false,
        HoldBosses = true,
        Attack = 10_000,
        PartyCount = 1,
        PartyMembers = [new(0, "Gran", Encounters.ArenaCenter, 10_000, 100_000, 100_000, true)]
    };
    var foePos = Encounters.ArenaCenter + new System.Numerics.Vector3(4f, 0f, 0f);
    combatBridge.Spawn(1, 0x0500, foePos, 250, 100f, out _);
    Check(combatBridge.Spawn(1, 0x0500, foePos, 250, 100f, out var bossKey) == SpawnStatus.Spawned, "EX test boss failed.");
    combatBridge.SetActorHitPoints(bossKey, 50_000_000);
    LiveEnemy[] exLive = [new(bossKey, foePos, IsBoss: true)];
    var exSched = new SpellScheduler(8);
    exProg.SetSpellSandbox(UpgradeId.Skyfall, 5, evolved: true);
    exProg.SetSpellSandbox(UpgradeId.PrimalCall, 5, evolved: true);
    // Trigger Skybound EX (SBA), ArcaneArts EX (Skill), MartialForce EX (8 Normal hits), PrimalResonance EX (boss kill gauge refund)
    var evList = new List<CombatEvent>
    {
        new(0, CombatEventKind.SbaHit, Encounters.ArenaCenter, foePos, 50_000, true, CritOverflow.HitSbaAttackFlag),
        new(0, CombatEventKind.SkillHit, Encounters.ArenaCenter, foePos, 20_000, false, CritOverflow.HitSkillAttackFlag),
    };
    for (int n = 0; n < 8; n++)
        evList.Add(new(0, CombatEventKind.Hit, Encounters.ArenaCenter, foePos, 10_000, false, 0u));
    exRolan.StepTick(combatBridge, combatBridge.Frame, exProg, exLive, [new DefeatedEnemy(0x0500, 1, foePos)],
        evList.ToArray(), bossCount: 1, tick: 20, dtSeconds: 0.1, spells: exSched);
    Check(exRolan.AstralResurgenceActiveAt(50) && exRolan.TryConsumeConduitFreeCast() &&
          exRolan.VanguardCleavesTriggered == 1 && combatBridge.SummonGaugeBonusAdded >= 0.149f,
        "Skybound EX / ArcaneArts EX / MartialForce EX / PrimalResonance EX combat triggers failed.");

    // 8. Exercise ALL 10 Evolved-Spell Support Modifiers deterministically + CastProcCoeff normalization.
    float fastCoeff = RolanCatalog.CastProcCoeff(UpgradeId.Whirlwind);
    float slowCoeff = RolanCatalog.CastProcCoeff(UpgradeId.EarthShatter);
    Check(fastCoeff >= RolanCatalog.MinCastProcCoeff && slowCoeff <= RolanCatalog.MaxCastProcCoeff && slowCoeff > fastCoeff,
        $"CastProcCoeff must differentiate fast ({fastCoeff:F2}) vs slow ({slowCoeff:F2}) evolved spells.");
    var modRolan = new RolanState();
    var modProg = new Progression(new RunRandom(88), default) { Rolan = modRolan };
    modProg.SetSpellSandbox(UpgradeId.Lapide, 5, evolved: true);
    var modSched = new SpellScheduler(8);
    var sampleLowBoss = new ActorSample(foePos, 10_000, 100_000); // 10% HP <= 40%
    foreach (var def in RolanCatalog.SpellMods)
    {
        var roll = new RolanSpellModRoll(def.Kind, RolanTier.SPlusPlus, def.TierValues[^1], def.Kind == RolanSpellModKind.FrostbindTether ? 15f : 0f);
        modRolan.SetSpellModDirect(UpgradeId.Lapide, roll);
        modRolan.OnAutoCastFired(UpgradeId.Lapide, isEcho: false, combatBridge, combatBridge.Frame, modProg, modSched, tick: 200 + (int)def.Kind * 50, out _);
        double hitMult = modRolan.EvaluateAutoCastHitMultiplier(UpgradeId.Lapide, false, false, bossKey, sampleLowBoss, foePos, 5f,
            isBossOrMiniboss: true, combatBridge, tick: 200 + (int)def.Kind * 50, out _, out _);
        if (def.Kind == RolanSpellModKind.ExecutionersEdge)
            Check(hitMult >= 1.54, $"Executioner's Edge S++ must grant +55% mult on <=40% HP foe (got {hitMult:F2}).");
        else if (def.Kind == RolanSpellModKind.BossBreaker)
            Check(hitMult >= 1.44, $"Boss Breaker S++ must grant +45% mult on Boss (got {hitMult:F2}).");
        else if (def.Kind == RolanSpellModKind.OverclockSurge)
            Check(hitMult >= 1.11, $"Overclock Surge S++ must grant +12% after cast (got {hitMult:F2}).");
        else if (def.Kind == RolanSpellModKind.ChainDetonation)
        {
            modRolan.OnAutoCastKill(UpgradeId.Lapide, foePos, 1_000_000, 5_000_000, combatBridge, exLive, tick: 200 + (int)def.Kind * 50);
            Check(modRolan.ChainDetonationsTriggered == 1, "Chain Detonation must fire on spell kill.");
        }
        else if (def.Kind == RolanSpellModKind.AegisWeave)
            Check(modRolan.GetShieldHp(0) > 0, "Aegis Weave must grant managed ShieldHp on cast.");
        else if (def.Kind == RolanSpellModKind.SiphonPulse)
            Check(combatBridge.PartyHeals.Count > 0, "Siphon Pulse must heal party on cast.");
        else if (def.Kind == RolanSpellModKind.RendingMark)
            Check(combatBridge.VulnerabilityBuckets.TryGetValue(bossKey, out var vb) && vb.TotalVulnerabilityPercentAt(1) >= 10,
                "Rending Mark must add vulnerability stacks via AddEnemyVulnerability.");
    }

    // 9. RunDirector 15:00 anchor arrival & goodwill guard (0 maxed passives -> free +1 passive rank) + TrainingSandbox Rolan controls.
    {
        using var rDir = new TestDirectory();
        var rDirector = new RunDirector(rDir.Path, new SurvivorSettings(1800, 24, 2, 1337, UseNativeConfluxUi: false), _ => { });
        var rGame = new FakeBridge { NaturalKills = false, HoldBosses = true, PartyCount = 1, Attack = 150, CanDamage = false, HasPhysicalRolan = true };
        rGame.ItemStock[resolvedVoucher.ItemId] = 20;
        rGame.ItemMaxStock[resolvedVoucher.ItemId] = 99_999;
        static HudCommand? AutoDismiss(HudState h)
        {
            if (h.ActiveRolanShop is not null) return null;
            if (h.ActiveWager is { } wm) return new HudCommand(wm.AltarId, HudAction.DeclineWager, 0);
            if (h.ActiveWagerCeremony is { } wc) return new HudCommand(wc.CeremonyId, HudAction.DismissWagerCeremony, 0);
            if (h.ActiveTreasure is { } tc) return new HudCommand(tc.CeremonyId, HudAction.DismissTreasure, 0);
            if (h.ActiveRuneShop is { } rs) return new HudCommand(rs.ShopId, HudAction.CloseRuneShop, 0);
            if (h.ActiveMasteryShop is { } ms) return new HudCommand(ms.ShopId, HudAction.CloseMasteryShop, 0);
            if (h.Cards.Length > 0) return new HudCommand(h.OfferId, HudAction.Select, 0);
            return null;
        }
        var rHud = Step(rDirector, rGame, showUi: true);
        int gGuard = 0;
        while (gGuard++ < 10_000 && !rHud.RolanPresent)
            rHud = Step(rDirector, rGame, AutoDismiss(rHud), showUi: true);
        Check(rHud.RolanPresent && rHud.RolanCutInId == 1 && Math.Abs(rHud.ActiveSeconds - 900.0) <= 1.0 &&
              !rHud.HistoriathPresent && rGame.RolanSpawned == 1,
            $"Rolan guaranteed 15:00 anchor failed (present={rHud.RolanPresent}, t={rHud.ActiveSeconds}, hist={rHud.HistoriathPresent}, beacons={rGame.RolanSpawned}).");
        // Walk onto Rolan's beacon to open shop and verify GoodwillAvailable when 0 passives maxed
        rGame.PlayerPosition = rGame.ActiveRolanPosition!.Value;
        rHud = Step(rDirector, rGame, AutoDismiss(rHud), showUi: true);
        Check(rHud.ActiveRolanShop is { Phase2Unlocked: false, VouchersOwned: 20, GoodwillAvailable: true },
            $"15:00 anchor must open Phase 1 shop with GoodwillAvailable when 0 passives maxed (shop={rHud.ActiveRolanShop}).");
        var shopId = rHud.ActiveRolanShop!.ShopId;
        rHud = Step(rDirector, rGame, new HudCommand(shopId, HudAction.RolanGoodwillRank, 0), showUi: true);
        Check(rHud.ActiveRolanShop is { GoodwillAvailable: false } && rHud.PassiveSlots.Any(p => p.Name == "Astral Might" && p.Rank >= 1),
            "Claiming Rolan Goodwill must grant +1 free passive rank and consume the one-time offer.");
        rHud = Step(rDirector, rGame, new HudCommand(shopId, HudAction.RolanLeave, 0), showUi: true);
        Check(rHud.ActiveRolanShop is null && rGame.RolanRetired == 1, "RolanLeave must close modal and retire beacon.");
    }

    using var sbDir = new TestDirectory();
    var sbProfile = new MetaProfileStore(sbDir.Path, _ => { });
    var sb = new TrainingSandbox(sbProfile, () => 1, _ => { });
    var sbGame = new FakeBridge { InQuest = false, IsTraining = true, PartyCount = 1, Attack = 500 };
    sb.Tick(sbGame, sbGame.Frame, 0.1, null, new TrainingCommand(TrainingCommandKind.Enable), true);
    var p1Hud = sb.Tick(sbGame, sbGame.Frame, 0.1, null, new TrainingCommand(TrainingCommandKind.OpenRolanPhase1), true);
    Check(p1Hud.ActiveRolanShop is { Phase2Unlocked: false, ExCostVouchers: 0, UsingRealVouchers: false },
        "Sandbox OpenRolanPhase1 must open free Phase 1 Rolan modal.");
    var p2Hud = sb.Tick(sbGame, sbGame.Frame, 0.1, null, new TrainingCommand(TrainingCommandKind.OpenRolanPhase2), true);
    Check(p2Hud.ActiveRolanShop is { Phase2Unlocked: true, SpellModCostVouchers: 0 },
        "Sandbox OpenRolanPhase2 must open free Phase 2 Rolan modal.");
    sb.Tick(sbGame, sbGame.Frame, 0.1, new HudCommand(p2Hud.ActiveRolanShop!.ShopId, HudAction.RolanLeave, 0), null, true);
    var exAllHud = sb.Tick(sbGame, sbGame.Frame, 0.1, null, new TrainingCommand(TrainingCommandKind.ToggleAllPassivesEx), true);
    Check(exAllHud.PassiveSlots.Length == Progression.PassiveCount && exAllHud.PassiveSlots.All(p => p.IsEx),
        "Sandbox ToggleAllPassivesEx must max and EX-ascend all 13 passives.");
}

static void OpeningWaveBurstAfterStaging()
{
    using var dir = new TestDirectory();
    var game = new FakeBridge { CanDamage = false, NaturalKills = false };
    var director = new RunDirector(dir.Path, new SurvivorSettings(1800, 300, 12, 42, UseNativeConfluxUi: false), _ => { });
    for (int i = 0; i < 9; i++)
    {
        var staging = Step(director, game, showUi: false);
        Check(staging.ActiveSeconds == 0 && game.SpawnCalls.Count == 0,
            "Standard 300-cap run must hold spawns during the 1.0s staging period.");
    }
    _ = Step(director, game, showUi: false); // t=1.0s transitions Staging -> Combat
    var firstTick = Step(director, game, showUi: false); // tick 0 combat pulse
    Check(game.SpawnCalls.Count == 4 && firstTick.ActiveSeconds > 0,
        $"Expected opening combat tick to queue 4 early mobs immediately (got {game.SpawnCalls.Count}).");
    Check(game.SpawnCalls.All(call => Array.IndexOf(Encounters.EarlyMobs, call.Model) >= 0 || Array.IndexOf(Encounters.RareSlimes, call.Model) >= 0),
        "Opening burst spawned a model outside the early-mob / rare-slime pool.");
    director.Release(game);
}

static void UnlockablesAndRolanBriefingStats()
{
    // 1. Starter pool is unlocked while gated weapons/passives/runes/legacy/encounters require their challenge.
    var empty = new HashSet<string>(StringComparer.Ordinal);
    Check(UnlockCatalog.All.Length == 24, $"Expected 24 progression unlocks, got {UnlockCatalog.All.Length}.");
    Check(UnlockCatalog.IsUpgradeUnlocked(UpgradeId.Lapide, empty, enforce: true) &&
          UnlockCatalog.IsUpgradeUnlocked(UpgradeId.Might, empty, enforce: true) &&
          !UnlockCatalog.IsUpgradeUnlocked(UpgradeId.Skyfall, empty, enforce: true) &&
          !UnlockCatalog.IsUpgradeUnlocked(UpgradeId.ProtoBahamut, empty, enforce: true) &&
          !UnlockCatalog.IsUpgradeUnlocked(UpgradeId.Amount, empty, enforce: true),
        "Upgrade unlock gate starter/locked split mismatch.");
    Check(UnlockCatalog.IsRuneUnlocked(RuneId.ExplosiveCounter, empty, enforce: true) &&
          !UnlockCatalog.IsRuneUnlocked(RuneId.TempestSurge, empty, enforce: true) &&
          !UnlockCatalog.IsRuneUnlocked(RuneId.AdamantBulwark, empty, enforce: true),
        "Rune unlock gate starter/locked split mismatch.");
    Check(UnlockCatalog.IsMetaUnlocked(MetaIds.Might, empty, enforce: true) &&
          !UnlockCatalog.IsMetaUnlocked(MetaIds.SkillPower, empty, enforce: true) &&
          !UnlockCatalog.IsEncounterUnlocked(UnlockCatalog.EncounterRolan, empty, enforce: true) &&
          !UnlockCatalog.IsEncounterUnlocked(UnlockCatalog.EncounterHistoriath, empty, enforce: true),
        "Legacy/encounter unlock gate split mismatch.");

    // 2. Town Hub starts at 0/24 on an empty profile, credits completed runs as claimable (not granted),
    // claiming applies the reward, and both states persist across reloads with claimable/claimed toasts.
    using var dir = new TestDirectory();
    var director = new RunDirector(dir.Path, new SurvivorSettings(1800, 300, 12, 7, EnforceUnlocks: true), _ => { });
    var townBridge = new FakeBridge { InQuest = false, InTown = true };
    var freshHud = Step(director, townBridge, new HudCommand(0, HudAction.OpenMeta, 0));
    Check(freshHud.Unlocks is { UnlockedCount: 0, ClaimableCount: 0, TotalCount: 24, Enforced: true },
        $"Fresh profile should start with 0/24 unlocks (got {freshHud.Unlocks?.UnlockedCount}/{freshHud.Unlocks?.TotalCount}).");
    var store = new MetaProfileStore(dir.Path, _ => { });
    store.TryGrant(Guid.NewGuid(), 50_000);
    store.TrySaveRunMeta(default, 0, 0, victoriesAdded: 2);
    var townHud = Step(director, townBridge, new HudCommand(0, HudAction.OpenMeta, 0));
    int rolanIdx = Array.FindIndex(UnlockCatalog.All, u => u.Id == "enc_rolan");
    // Winning 2 runs satisfies both enc_rolan (Win 2) and pas_spell_echo (Survive 15:00 or win 1).
    Check(townHud.Unlocks is { UnlockedCount: 0, ClaimableCount: 2, TotalCount: 24, Enforced: true } &&
          townHud.Unlocks.Entries.Single(e => e.Id == "enc_rolan") is { State: UnlockState.Claimable, Unlocked: false } &&
          townHud.Unlocks.Entries.Single(e => e.Id == "pas_spell_echo") is { State: UnlockState.Claimable, Unlocked: false } &&
          townHud.UnlockToast is { Kind: UnlockToastKind.Claimable },
        $"Winning 2 runs should make Rolan and Spell Echo claimable, not claimed (claimed={townHud.Unlocks?.UnlockedCount}, claimable={townHud.Unlocks?.ClaimableCount}).");
    int skillPowerIdx = Array.FindIndex(MetaCatalog.All, m => m.Id == MetaIds.SkillPower);
    Check(townHud.ShopEntries![skillPowerIdx].Locked && !string.IsNullOrWhiteSpace(townHud.ShopEntries[skillPowerIdx].UnlockCondition),
        "Advanced Legacy upgrade must be locked before 30 starter ranks.");
    townHud = Step(director, townBridge, new HudCommand(townHud.OfferId, HudAction.Select, skillPowerIdx));
    Check(townHud.ShopEntries![skillPowerIdx].Rank == 0 && townHud.ShopMessageKind == 2,
        "Locked Legacy upgrade purchase must be refused.");
    var pendingStore = new MetaProfileStore(dir.Path, _ => { });
    Check(pendingStore.ClaimableIds.Contains("enc_rolan") && !pendingStore.UnlockedIds.Contains("enc_rolan") &&
          !UnlockCatalog.IsEncounterUnlocked(UnlockCatalog.EncounterRolan, pendingStore.UnlockedIds, enforce: true),
        "Claimable Rolan state did not persist across reload or opened its gate early.");
    for (int i = 0; i < 110; i++) townHud = Step(director, townBridge);
    townHud = Step(director, townBridge, new HudCommand(townHud.OfferId, HudAction.OpenMeta, 0));
    Check(townHud.Unlocks is { UnlockedCount: 0, ClaimableCount: 2 } && townHud.UnlockToast is null,
        "A pending claimable must not re-emit its toast on re-evaluation.");

    townHud = Step(director, townBridge, new HudCommand(townHud.OfferId, HudAction.ClaimUnlock, rolanIdx));
    int claimToastId = townHud.UnlockToast?.ToastId ?? 0;
    Check(townHud.Unlocks is { UnlockedCount: 1, ClaimableCount: 1 } &&
          townHud.Unlocks.Entries.Single(e => e.Id == "enc_rolan") is { State: UnlockState.Claimed, Unlocked: true } &&
          townHud.UnlockToast is UnlockToastView { Kind: UnlockToastKind.Claimed } claimedToast &&
          claimedToast.Title == UnlockCatalog.Find("enc_rolan")!.Title,
        "Claiming Rolan must grant it, update the summary and emit a claimed toast.");
    townHud = Step(director, townBridge, new HudCommand(townHud.OfferId, HudAction.ClaimUnlock, rolanIdx));
    Check(townHud.Unlocks is { UnlockedCount: 1, ClaimableCount: 1 } && townHud.UnlockToast?.ToastId == claimToastId,
        "A repeated claim click must not double-claim or duplicate its toast.");
    for (int i = 0; i < 55; i++) townHud = Step(director, townBridge);
    townHud = Step(director, townBridge, new HudCommand(townHud.OfferId, HudAction.ClaimUnlock, rolanIdx));
    Check(townHud.UnlockToast is null && townHud.Unlocks is { UnlockedCount: 1, ClaimableCount: 1 },
        "A stale claim click after the toast expires must not emit another toast.");

    for (int shopIdx = 0; shopIdx < 3; shopIdx++)
        for (int r = 0; r < 10; r++)
            townHud = Step(director, townBridge, new HudCommand(townHud.OfferId, HudAction.Select, shopIdx)); // buy 30 starter ranks (Might/Haste/Area)
    int legAdvancedIdx = Array.FindIndex(UnlockCatalog.All, u => u.Id == "leg_advanced_shop");
    Check(townHud.ShopEntries![skillPowerIdx].Locked && townHud.Unlocks is { UnlockedCount: 1, ClaimableCount: 2 } &&
          townHud.Unlocks.Entries.Single(e => e.Id == "leg_advanced_shop").State == UnlockState.Claimable &&
          townHud.UnlockToast is { Kind: UnlockToastKind.Claimable },
        "Buying 30 Legacy ranks must make Advanced Legacy claimable, still locked until claimed, and emit a claimable toast.");
    townHud = Step(director, townBridge, new HudCommand(townHud.OfferId, HudAction.ClaimUnlock, legAdvancedIdx));
    Check(!townHud.ShopEntries![skillPowerIdx].Locked && townHud.Unlocks is { UnlockedCount: 2, ClaimableCount: 1 },
        "Claiming Advanced Legacy must apply meta-shop access immediately.");
    var reloaded = new MetaProfileStore(dir.Path, _ => { });
    Check(reloaded.UnlockedIds.Contains("enc_rolan") && reloaded.UnlockedIds.Contains("leg_advanced_shop") &&
          reloaded.ClaimableIds.Count == 1 && reloaded.ClaimableIds.Contains("pas_spell_echo"),
        "Claimed unlocks did not persist across reload.");

    // 3. Progression & RuneLoadout respect unlock gates when enabled.
    var lockedProg = new Progression(new RunRandom(19), default)
    {
        IsUpgradeUnlocked = id => UnlockCatalog.IsUpgradeUnlocked(id, empty, enforce: true)
    };
    lockedProg.AddExperience(10_000);
    Check(lockedProg.Offer(), "Starter pool must still produce valid level-up offers.");
    Check(lockedProg.Cards.All(c => c.Title != "Skyfall" && c.Title != "Duplicator" && c.Title != "Proto Bahamut"),
        "Locked upgrade appeared in level-up draft.");

    // 4. Enriched Rolan briefing stats appear on both Attack and Passive SlotSummary views.
    var rolan = new RolanState { FreeSandboxShop = true };
    var p = new Progression(new RunRandom(23), default) { Rolan = rolan };
    p.SetSpellSandbox(UpgradeId.ProtoBahamut, 5, evolved: true);
    p.SetPassiveSandbox(UpgradeId.Might, 5);
    rolan.BeginVisit(p, isAnchorVisit: true);
    var rRng = new RunRandom(77);
    Check(rolan.TryPromoteEx(0, p, townBridge, 0, out _, out _), "Rolan EX promote failed.");
    Check(rolan.TryRollSubstats(0, phase2Unlocked: true, p, townBridge, 0, rRng, out _, out _), "Rolan substat roll failed.");
    Check(rolan.TryResolveSubstatRoll(equipNew: true, out _, out _), "Rolan substat equip failed.");
    Check(rolan.TryRollSpellMod((int)UpgradeId.ProtoBahamut, phase2Unlocked: true, p, townBridge, 0, rRng, out _, out _), "Rolan spell mod roll failed.");
    Check(rolan.TryResolveSpellModRoll(equipNew: true, out _, out _), "Rolan spell mod equip failed.");
    var atkSlot = p.AttackSlotSummaries().Single(s => s.Name == "Transcendent Blue");
    var pasSlot = p.PassiveSlotSummaries().Single(s => s.Name == "Astral Might");
    Check(atkSlot.SpellModTier is not null && !string.IsNullOrWhiteSpace(atkSlot.SpellModSummary) && !string.IsNullOrWhiteSpace(atkSlot.SpellModTrigger),
        "Attack SlotSummary missing Rolan augment tier/summary/trigger.");
    Check(pasSlot.IsEx && !string.IsNullOrWhiteSpace(pasSlot.ExKeystoneName) && !string.IsNullOrWhiteSpace(pasSlot.ExKeystoneDetail) &&
          pasSlot.Substats is { Length: 3 } && pasSlot.Substats.All(s => s.Value > 0),
        "Passive SlotSummary missing Rolan EX keystone or 3 rolled substats.");
    director.Release(townBridge);
}

static void SeedhollowAndStageMusicPlaylist()
{
    // 1. Seedhollow town phase registry matches Relink 2.1.1 stagename.tbl (0xc00 Folca, 0xd00..0xd04 Seedhollow; NOT 0xc01).
    Check(TrainingGate.FolcaPhase == 0xc00 && TrainingGate.IsFolcaPhase(0xc00) && TrainingGate.IsTownPhase(0xc00) &&
          TrainingGate.TownNameForPhase(0xc00) == "Folca", "Folca phase 0xc00 mismatch.");
    Check(TrainingGate.SeedhollowPhase == 0xd00 && TrainingGate.SeedhollowPhaseLast == 0xd04,
        "Seedhollow phase range must be 0xd00..0xd04 from stagename.tbl.");
    Check(!TrainingGate.IsSeedhollowPhase(0xc01) && !TrainingGate.IsTownPhase(0xc01),
        "Stale 0xc01 phase must not match Seedhollow.");
    for (uint ph = 0xd00; ph <= 0xd04; ph++)
    {
        Check(TrainingGate.IsSeedhollowPhase(ph) && TrainingGate.IsTownPhase(ph) &&
              TrainingGate.TownNameForPhase(ph) == "Seedhollow" &&
              !TrainingGate.IsCandidate(false, true, false, false, ph, false, 0),
            $"Seedhollow phase 0x{ph:x3} failed town/training gate checks.");
    }

    // 2. StageMusicCatalog: 22 verified tracks (Forgotten Sky default + 21 Skyfarer tracks) with exact positive durations.
    Check(StageMusicCatalog.All.Length == 22, $"Expected 22 curated tracks, got {StageMusicCatalog.All.Length}.");
    Check(StageMusicCatalog.Default.Id == "forgotten_sky" && StageMusicCatalog.Default.EventName == "BGM_Bt_ShinLB_A_Q" &&
          StageMusicCatalog.Default.EventId == 270 && StageMusicCatalog.Default.DurationSeconds > 100f,
        "Default Forgotten Sky track metadata mismatch.");
    Check(StageMusicCatalog.All.Select(t => t.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 22 &&
          StageMusicCatalog.All.Select(t => t.EventName).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 22 &&
          StageMusicCatalog.All.All(t => t.DurationSeconds is >= 60f and <= 900f),
        "StageMusicCatalog has duplicate IDs/events or out-of-range durations.");

    // 3. Single-track selection loops forever and never rotates.
    var rng = new RunRandom(42);
    var solo = new StageMusicPlaylist();
    var firstSolo = solo.BeginRun(["proto_bahamut"], rng);
    Check(firstSolo.Id == "proto_bahamut" && solo.Pool.Count == 1, "Single-track playlist failed to initialize.");
    for (int i = 0; i < 6000; i++)
        Check(!solo.Advance(0.1, rng, out _), "Single-track playlist must never switch tracks.");

    // 4. Multi-track shuffle bag: rotates precisely when current track duration is met, exhausts bag without repeats,
    //    and never repeats back-to-back across bag refill boundaries.
    string[] threeIds = ["forgotten_sky", "proto_bahamut", "seofon_tweyen"];
    var bag = new StageMusicPlaylist();
    var cur = bag.BeginRun(threeIds, new RunRandom(99));
    var bagRng = new RunRandom(99);
    var played = new List<string> { cur.Id };
    string prevId = cur.Id;
    for (int cycle = 0; cycle < 18; cycle++)
    {
        float dur = cur.DurationSeconds;
        int steps = (int)Math.Floor((dur - 0.15f) / 0.1f);
        for (int s = 0; s < steps; s++)
            Check(!bag.Advance(0.1, bagRng, out _), $"Rotated early at {bag.ElapsedSeconds:F2}s < {dur:F2}s.");
        bool rotated = false;
        for (int s = 0; s < 5 && !rotated; s++)
        {
            if (bag.Advance(0.1, bagRng, out var nextTrack) && nextTrack is { } next)
            {
                Check(next.Id != prevId, $"Back-to-back repeat detected: {next.Id}.");
                prevId = next.Id;
                cur = next;
                played.Add(cur.Id);
                rotated = true;
            }
        }
        Check(rotated, $"Track {cur.Id} did not rotate upon reaching duration {dur:F2}s.");
    }
    // Every block of 3 tracks in a 3-track shuffle bag must contain all 3 unique tracks.
    for (int b = 0; b + 3 <= played.Count; b += 3)
        Check(played.Skip(b).Take(3).Distinct().Count() == 3, $"Shuffle bag chunk {b} repeated within a single bag.");

    // 5. Persistence & RunDirector town/stage integration (including refusal to remove last track & town preview restore).
    using var dir = new TestDirectory();
    var bridge = new FakeBridge { InQuest = false, Ready = false, InTown = true };
    var director = new RunDirector(dir.Path, new SurvivorSettings(1800, 300, 12, 123, false, true, false), _ => { });
    var hud = Step(director, bridge, new HudCommand(0, HudAction.OpenMeta, 0));
    Check(hud.StageMusic is { SelectedIds: ["forgotten_sky"], AudioReady: true },
        "Fresh profile should default to Forgotten Sky only.");
    // Refuses removing sole remaining track
    hud = Step(director, bridge, new HudCommand(hud.OfferId, HudAction.ToggleStageMusic, 0));
    Check(hud.StageMusic!.SelectedIds.Length == 1 && hud.StageMusic.MessageKind == 2,
        "Removing the only selected track must be refused.");
    // Add Proto Bahamut and remove Forgotten Sky -> only Proto Bahamut remains
    int protoIdx = StageMusicCatalog.IndexOf("proto_bahamut");
    hud = Step(director, bridge, new HudCommand(hud.OfferId, HudAction.ToggleStageMusic, protoIdx));
    Check(hud.StageMusic!.SelectedIds.Length == 2, "Toggling second track on should yield 2 selected.");
    // Preview & close F4 restores town BGM
    hud = Step(director, bridge, new HudCommand(hud.OfferId, HudAction.PreviewStageMusic, protoIdx));
    Check(hud.StageMusic!.PreviewingId == "proto_bahamut" && bridge.PlayedStageBgms.Contains("BGM_Bt_BahamutProto_A"),
        "Town preview did not play selected track.");
    hud = Step(director, bridge, new HudCommand(hud.OfferId, HudAction.CloseMeta, 0));
    Check(bridge.TownBgmRestores == 1, "Closing F4 during preview must restore town BGM.");

    // Reload from disk and verify playlist persists
    var reloaded = new MetaProfileStore(dir.Path, _ => { });
    Check(reloaded.StageMusicIds.Length == 2 && reloaded.StageMusicIds.Contains("proto_bahamut"),
        "Selected stage music tracks did not persist across reload.");

    // Enter Survivors quest and verify initial override + duration-triggered rotation
    bridge.PlayedStageBgms.Clear();
    bridge.InTown = false;
    bridge.InQuest = true;
    bridge.Ready = true;
    for (int i = 0; i < 15; i++)
        director.Tick(bridge, 0.1, null, true);
    Check(!string.IsNullOrEmpty(bridge.LastStageBgmOverride), "Entering Survivors quest must arm stage BGM override.");
    string firstEvent = bridge.LastStageBgmOverride!;
    // Advance past the longest of the 2 tracks (177.01s) in 0.1s wall steps
    for (int i = 0; i < 1900 && bridge.LastStageBgmOverride == firstEvent; i++)
        director.Tick(bridge, 0.1, null, true);
    Check(bridge.LastStageBgmOverride != firstEvent && bridge.PlayedStageBgms.Contains(bridge.LastStageBgmOverride!),
        "Stage music did not rotate to the second selected track once duration elapsed.");
    director.Release(bridge);
    Check(bridge.LastStageBgmOverride is null, "Leaving Survivors scope must clear stage BGM override.");
}

static void TrainingSandboxMetaProgressCommands()
{
    using var dir = new TestDirectory();
    var store = new MetaProfileStore(dir.Path, _ => { });
    store.TryToggleStageMusic("proto_bahamut", out _, out _);
    Check(store.StageMusicIds.Contains("proto_bahamut"), "Pre-test music selection failed.");
    Check(store.TrySaveUnlockProgress(0, 0, 0, 0, 0, 0, 0, 0, 0, newClaimableIds: ["atk_skyfall"]) &&
          store.ClaimableIds.Contains("atk_skyfall"),
        "Pre-test claimable seeding failed.");

    var bridge = new FakeBridge { InQuest = false, Ready = false, IsTraining = true };
    var director = new RunDirector(dir.Path, new SurvivorSettings(1800, 300, 12, 42, EnforceUnlocks: true), _ => { });
    // Enable sandbox and run Max All Progress
    director.Tick(bridge, 0.1, null, true, new TrainingCommand(TrainingCommandKind.Enable));
    var maxHud = director.Tick(bridge, 0.1, null, true, new TrainingCommand(TrainingCommandKind.MaxMetaProgress));
    Check(maxHud.Sandbox is { Active: true } && maxHud.Sandbox.StatusNote.Contains("at max", StringComparison.Ordinal),
        $"Expected the max-progress note, got '{maxHud.Sandbox?.StatusNote}'.");

    var afterMax = new MetaProfileStore(dir.Path, _ => { });
    int totalMaxRanks = MetaCatalog.All.Sum(m => m.MaxRank);
    Check(afterMax.Snapshot.Currency >= 100_000 &&
          afterMax.Snapshot.Ranks.Values.Sum() == totalMaxRanks &&
          afterMax.UnlockedIds.Count == UnlockCatalog.All.Length &&
          afterMax.ClaimableIds.Count == 0 &&
          afterMax.CompletedRunCount >= 3 &&
          afterMax.StageMusicIds.Contains("proto_bahamut"),
        $"Max All Progress did not persist cleanly (gold={afterMax.Snapshot.Currency}, ranks={afterMax.Snapshot.Ranks.Values.Sum()}/{totalMaxRanks}, unlocks={afterMax.UnlockedIds.Count}/{UnlockCatalog.All.Length}, claimable={afterMax.ClaimableIds.Count}).");

    // Reset Progress wipes Gold, Shop ranks, runs, claimed and claimable unlocks back to 0 while keeping Stage Music intact.
    using var resetClaimDir = new TestDirectory();
    var resetClaimStore = new MetaProfileStore(resetClaimDir.Path, _ => { });
    Check(resetClaimStore.TrySaveUnlockProgress(0, 0, 0, 0, 0, 0, 0, 0, 0,
              newUnlockIds: ["atk_skyfall"], newClaimableIds: ["atk_phantom_flurry"]) &&
          resetClaimStore.UnlockedIds.Contains("atk_skyfall") &&
          resetClaimStore.ClaimableIds.Contains("atk_phantom_flurry"),
        "Seeding claimed plus claimable progress failed.");
    var resetClaimBridge = new FakeBridge { InQuest = false, Ready = false, IsTraining = true };
    var resetClaimDirector = new RunDirector(resetClaimDir.Path, new SurvivorSettings(1800, 300, 12, 42, EnforceUnlocks: true), _ => { });
    resetClaimDirector.Tick(resetClaimBridge, 0.1, null, true, new TrainingCommand(TrainingCommandKind.Enable));
    resetClaimDirector.Tick(resetClaimBridge, 0.1, null, true, new TrainingCommand(TrainingCommandKind.ResetMetaProgress));
    var resetClaimAfter = new MetaProfileStore(resetClaimDir.Path, _ => { });
    Check(resetClaimAfter.UnlockedIds.Count == 0 && resetClaimAfter.ClaimableIds.Count == 0,
        $"Reset Progress left claimed or claimable unlocks (claimed={resetClaimAfter.UnlockedIds.Count}, claimable={resetClaimAfter.ClaimableIds.Count}).");
    resetClaimDirector.Release(resetClaimBridge);

    var resetHud = director.Tick(bridge, 0.1, null, true, new TrainingCommand(TrainingCommandKind.ResetMetaProgress));
    Check(resetHud.Sandbox is { Active: true } && resetHud.Sandbox.StatusNote.Contains("erased", StringComparison.Ordinal),
        $"Expected the erased-progress note, got '{resetHud.Sandbox?.StatusNote}'.");

    var afterReset = new MetaProfileStore(dir.Path, _ => { });
    Check(afterReset.Snapshot.Currency == 0 &&
          afterReset.Snapshot.Ranks.Values.Sum() == 0 &&
          afterReset.UnlockedIds.Count == 0 &&
          afterReset.ClaimableIds.Count == 0 &&
          afterReset.CompletedRunCount == 0 &&
          afterReset.StageMusicIds.Contains("proto_bahamut"),
        $"Reset Progress did not wipe cleanly or lost Stage Music (gold={afterReset.Snapshot.Currency}, ranks={afterReset.Snapshot.Ranks.Values.Sum()}, unlocks={afterReset.UnlockedIds.Count}, claimable={afterReset.ClaimableIds.Count}, runs={afterReset.CompletedRunCount}).");
    director.Release(bridge);
}

static void QaPassBugFixesAndInvariants()
{
    // 1. Legacy pre-unlocks save preserves retroactive unlocks across non-unlock mutations (Stage Music toggle, Shop purchase, empty unlock save).
    using var legacyDir = new TestDirectory();
    string legacyJson = $$"""
    {
      "schemaVersion": 1,
      "currency": 500,
      "might": 2,
      "magnetism": 1,
      "fortune": 1,
      "completedRuns": ["{{Guid.NewGuid()}}"],
      "totalKills": 1500,
      "totalBossesDefeated": 5,
      "bestSurvivalSeconds": 900,
      "totalVictories": 2
    }
    """;
    File.WriteAllText(System.IO.Path.Combine(legacyDir.Path, "survivors.profile.json"), legacyJson);
    var legacyStore = new MetaProfileStore(legacyDir.Path, _ => { });
    int initialRetroCount = legacyStore.UnlockedIds.Count;
    Check(initialRetroCount >= 6, $"Expected >=6 retroactive unlocks on legacy profile, got {initialRetroCount}.");
    Check(legacyStore.ClaimableIds.Count == 0 && legacyStore.UnlockedIds.Contains("enc_rolan"),
        "Legacy UnlockedIds==null migration must yield claimed unlocks, not pending ones.");
    Check(legacyStore.TryToggleStageMusic("proto_bahamut", out _, out _), "Stage music toggle failed on legacy save.");
    Check(legacyStore.UnlockedIds.Count == initialRetroCount && legacyStore.ClaimableIds.Count == 0,
        $"Non-unlock mutation wiped legacy retroactive unlocks ({legacyStore.UnlockedIds.Count} vs {initialRetroCount}).");
    Check(legacyStore.TryPurchase(MetaIds.Might), "Shop purchase failed on legacy save.");
    Check(legacyStore.UnlockedIds.Count == initialRetroCount && legacyStore.ClaimableIds.Count == 0,
        $"Shop purchase wiped legacy retroactive unlocks ({legacyStore.UnlockedIds.Count} vs {initialRetroCount}).");
    // Persisting an empty unlock update (e.g. Finish(Abandoned)) must NOT wipe retroactive unlocks on disk.
    Check(legacyStore.TrySaveUnlockProgress(0, 0, 0, 0, 0, 0, 0, 0, 0, Array.Empty<string>(), bossesAdded: 1),
        "Empty unlock progress save failed.");
    var legacyReloaded = new MetaProfileStore(legacyDir.Path, _ => { });
    Check(legacyReloaded.UnlockedIds.Count >= initialRetroCount && legacyReloaded.TotalBossesDefeated == 6 &&
          legacyReloaded.ClaimableIds.Count == 0,
        $"Reload after save lost retroactive unlocks or abandoned boss count (unlocks={legacyReloaded.UnlockedIds.Count}, bosses={legacyReloaded.TotalBossesDefeated}).");

    // 2. UnlockCatalog.BuildSummary agrees strictly with gating set (never reports UNLOCKED when missing from unlocked set).
    var emptySet = new HashSet<string>(StringComparer.Ordinal);
    var highStats = default(UnlockProgressStats) with { CompletedRuns = 5, TotalKills = 5000, TotalBossesDefeated = 10, BestSurvivalSeconds = 1800, BestRunGold = 2000 };
    var strictSummary = UnlockCatalog.BuildSummary(highStats, emptySet, emptySet, enforced: true);
    Check(strictSummary.UnlockedCount == 0 && strictSummary.ClaimableCount == 0 &&
          strictSummary.Entries.All(e => !e.Unlocked && e.State == UnlockState.Locked),
        $"BuildSummary must match claimed/claimable sets strictly when enforced (got {strictSummary.UnlockedCount} unlocked, {strictSummary.ClaimableCount} claimable).");
    var disabledSummary = UnlockCatalog.BuildSummary(highStats, emptySet, new HashSet<string>(["atk_skyfall"]), enforced: false);
    Check(disabledSummary is { Enforced: false, UnlockedCount: 24, ClaimableCount: 0 } &&
          disabledSummary.Entries.All(e => e.State == UnlockState.Claimed && e.Unlocked),
        "Disabled progression must report every reward claimed with zero claimable.");

    // 3. Reset Progress after a prior run does NOT leak stale run telemetry into the next Town Shop purchase.
    using var resetDir = new TestDirectory();
    var bridge = new FakeBridge { InQuest = true, Ready = true };
    var director = new RunDirector(resetDir.Path, new SurvivorSettings(600, 12, 1, 77, EnforceUnlocks: true), _ => { });
    // Run for ~15s of combat to populate _activeTicks, _gold, _progression, etc.
    for (int i = 0; i < 180; i++)
        director.Tick(bridge, 0.1, null, true);
    // Leave run -> enter Training -> Reset Progress
    bridge.InQuest = false;
    bridge.Ready = false;
    bridge.IsTraining = true;
    director.Tick(bridge, 0.1, null, true);
    director.Tick(bridge, 0.1, null, true, new TrainingCommand(TrainingCommandKind.Enable));
    director.Tick(bridge, 0.1, null, true, new TrainingCommand(TrainingCommandKind.ResetMetaProgress));
    director.Tick(bridge, 0.1, null, true, new TrainingCommand(TrainingCommandKind.Disable));
    // Grant 100G directly and buy 1 Might rank in Town; stale run stats must NOT re-credit unlocks or best stats.
    var postResetStore = new MetaProfileStore(resetDir.Path, _ => { });
    Check(postResetStore.TryGrant(Guid.NewGuid(), 100), "Could not seed 100G after reset.");
    bridge.IsTraining = false;
    bridge.InTown = true;
    var townHud = Step(director, bridge, new HudCommand(0, HudAction.OpenMeta, 0));
    townHud = Step(director, bridge, new HudCommand(townHud.OfferId, HudAction.Select, 0));
    var verifiedAfterShop = new MetaProfileStore(resetDir.Path, _ => { });
    Check(verifiedAfterShop.UnlockStats.BestSurvivalSeconds == 0 &&
          verifiedAfterShop.UnlockStats.BestSingleRunKills == 0 &&
          verifiedAfterShop.UnlockStats.BestLevel == 0,
        $"Post-reset Town purchase leaked stale run stats (surv={verifiedAfterShop.UnlockStats.BestSurvivalSeconds}, kills={verifiedAfterShop.UnlockStats.BestSingleRunKills}, lv={verifiedAfterShop.UnlockStats.BestLevel}).");
    director.Release(bridge);

    // 4. Stage BGM override clears on Defeat & Victory, and rotation clock keeps advancing while Briefing/Pause is open.
    using var bgmDir = new TestDirectory();
    var bgmStore = new MetaProfileStore(bgmDir.Path, _ => { });
    bgmStore.TryToggleStageMusic("proto_bahamut", out _, out _); // 2 tracks: forgotten_sky (177.01s) + proto_bahamut (153.75s)
    var bgmBridge = new FakeBridge { InQuest = true, Ready = true };
    var bgmDirector = new RunDirector(bgmDir.Path, new SurvivorSettings(1800, 12, 1, 55, EnforceUnlocks: false), _ => { });
    for (int i = 0; i < 15; i++)
        bgmDirector.Tick(bgmBridge, 0.1, null, true);
    Check(!string.IsNullOrEmpty(bgmBridge.LastStageBgmOverride), "Expected initial stage BGM override.");
    string startTrack = bgmBridge.LastStageBgmOverride!;
    float startDuration = StageMusicCatalog.All.First(t => t.EventName == startTrack).DurationSeconds;
    bgmDirector.Tick(bgmBridge, 0.1, new HudCommand(0, HudAction.ToggleBriefing, 0), true);
    for (int i = 0; i < (int)((startDuration - 2.5f) * 10f); i++)
        bgmDirector.Tick(bgmBridge, 0.1, null, true);
    Check(bgmBridge.LastStageBgmOverride == startTrack,
        "Stage BGM rotated before current track duration elapsed.");
    for (int i = 0; i < 60; i++)
        bgmDirector.Tick(bgmBridge, 0.1, null, true);
    Check(bgmBridge.LastStageBgmOverride != startTrack,
        "Stage BGM must keep rotating on real elapsed time while paused in F4 Briefing.");
    // Trigger Defeat while still InQuest -> stage BGM override must clear immediately so defeat music is never redirected.
    bgmBridge.PermanentDefeat = true;
    bgmDirector.Tick(bgmBridge, 0.1, null, true);
    Check(bgmBridge.LastStageBgmOverride is null,
        "Defeat did not immediately clear stage BGM override.");
    bgmDirector.Release(bgmBridge);

    // 5. Sierokarte fallback shelf & TryPurchaseOffer respect IsRuneUnlocked even when all unlocked Runes are 5★.
    var loadout = new RuneLoadout
    {
        FreeSandboxShop = false,
        IsRuneUnlocked = id => UnlockCatalog.IsRuneUnlocked(id, new HashSet<string>(StringComparer.Ordinal), enforce: true)
    };
    foreach (var def in RuneCatalog.All)
    {
        if (loadout.IsRuneUnlocked(def.Id))
            loadout.SetRuneStarsSandbox(0, def.Id, RuneCatalog.MaxStars);
    }
    loadout.RollVisitShelf(new RunRandom(12), partyCount: 1);
    var fakeRupies = new FakeBridge { NativeRupies = 999_999_999 };
    var shopState = loadout.BuildShopState(1, fakeRupies.Frame, 0, "", 0);
    Check(shopState.Offers.All(o => loadout.IsRuneUnlocked(o.Id)),
        "Sierokarte fallback shelf leaked a locked Rune.");
    // Even if someone calls TryPurchaseOffer on a maxed/locked entry, it must never unlock a locked Rune.
    for (int i = 0; i < shopState.Offers.Length; i++)
        Check(!loadout.TryPurchaseOffer(0, i, fakeRupies, out _, out _), "Maxed fallback showcase offer should not purchase.");

    // 6. Failed profile write (locked file) must NOT emit unlock toasts.
    using var lockDir = new TestDirectory();
    var lockStore = new MetaProfileStore(lockDir.Path, _ => { });
    Check(lockStore.TryGrant(Guid.NewGuid(), 500), "Seed lock test gold failed.");
    var lockBridge = new FakeBridge { InQuest = false, Ready = false, InTown = true };
    var lockDirector = new RunDirector(lockDir.Path, new SurvivorSettings(1800, 12, 1, 9, EnforceUnlocks: true), _ => { });
    // First open settles enc_rolan; advance past the 5s toast window so no prior toast is active.
    _ = Step(lockDirector, lockBridge, new HudCommand(0, HudAction.OpenMeta, 0));
    for (int i = 0; i < 65; i++)
        _ = lockDirector.Tick(lockBridge, 0.1, null, true);
    var clearedHud = lockDirector.Tick(lockBridge, 0.1, null, true);
    Check(clearedHud.UnlockToast is null, "Prior unlock toast should have expired.");
    // Write a profile with newly earned milestones (3 completed runs -> enc_rolan / leg_mastery) while unlockedIds is still empty of them,
    // then hold the profile lock so OpenMeta -> Refresh reads it but EvaluateUnlocks -> TrySaveUnlockProgress fails.
    var rawPath = System.IO.Path.Combine(lockDir.Path, "survivors.profile.json");
    var rawNode = JsonNode.Parse(File.ReadAllText(rawPath))!;
    rawNode["totalKills"] = 2000;
    File.WriteAllText(rawPath, rawNode.ToJsonString());
    using (new FileStream(System.IO.Path.Combine(lockDir.Path, "survivors.profile.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
    {
        var lockedHud = Step(lockDirector, lockBridge, new HudCommand(0, HudAction.OpenMeta, 0));
        Check(lockedHud.UnlockToast is null, "Locked profile write must not emit unlock toast.");
    }
    lockDirector.Release(lockBridge);
}

static void ClaimableUnlockLifecycle()
{
    // 1. Locked -> Claimable -> Claimed with one state rule for summary, counts and gameplay gates.
    using var dir = new TestDirectory();
    var store = new MetaProfileStore(dir.Path, _ => { });
    Check(store.UnlockedIds.Count == 0 && store.ClaimableIds.Count == 0, "Fresh profile must start with no claimed or claimable unlocks.");
    Check(!store.TryClaimUnlock("atk_skyfall", out bool lockedAlready) && !lockedAlready,
        "A locked unlock must not be claimable.");
    var metStats = new UnlockProgressStats(0, 0, 0, 0, 0, 0, 0, 0, 0, 18, 0, 0, 0);
    var lockedSummary = UnlockCatalog.BuildSummary(metStats, store.UnlockedIds, store.ClaimableIds, enforced: true);
    Check(lockedSummary is { UnlockedCount: 0, ClaimableCount: 0 } &&
          lockedSummary.Entries.Single(e => e.Id == "atk_skyfall").State == UnlockState.Locked &&
          !UnlockCatalog.IsUpgradeUnlocked(UpgradeId.Skyfall, store.UnlockedIds, enforce: true),
        "A met condition without a recorded claimable must stay Locked and gated.");
    Check(store.TrySaveUnlockProgress(0, 0, 0, 0, 0, 18, 0, 0, 0, newClaimableIds: ["atk_skyfall"]),
        "Recording a claimable unlock failed.");
    store = new MetaProfileStore(dir.Path, _ => { });
    Check(store.ClaimableIds.Contains("atk_skyfall") && !store.UnlockedIds.Contains("atk_skyfall"),
        "Claimable state did not persist separately from claimed state.");
    var claimableSummary = UnlockCatalog.BuildSummary(store.UnlockStats, store.UnlockedIds, store.ClaimableIds, enforced: true);
    var skyfall = claimableSummary.Entries.Single(e => e.Id == "atk_skyfall");
    Check(claimableSummary is { UnlockedCount: 0, ClaimableCount: 1 } &&
          skyfall is { State: UnlockState.Claimable, Unlocked: false } &&
          skyfall.CurrentProgress == skyfall.TargetProgress &&
          UnlockCatalog.StateOf("atk_skyfall", store.UnlockedIds, store.ClaimableIds, enforced: true) == UnlockState.Claimable &&
          !UnlockCatalog.IsUpgradeUnlocked(UpgradeId.Skyfall, store.UnlockedIds, enforce: true),
        "Claimable summary state, badge count or gating disagree.");
    var reemitStats = store.UnlockStats with { TotalKills = 3_500 };
    var reemit = UnlockCatalog.EvaluateNewlyUnlocked(reemitStats, store.UnlockedIds, store.ClaimableIds);
    Check(reemit.Any(u => u.Id == "atk_phantom_flurry") && reemit.All(u => u.Id != "atk_skyfall"),
        "EvaluateNewlyUnlocked must skip pending claimables and still report newly met conditions.");
    bool claimedOnce = store.TryClaimUnlock("atk_skyfall", out bool firstAlready);
    bool claimedTwice = store.TryClaimUnlock("atk_skyfall", out bool secondAlready);
    Check(claimedOnce && !firstAlready && !claimedTwice && secondAlready,
        $"Claim must be one-shot and idempotent (first={claimedOnce}, twice={claimedTwice}, already={secondAlready}).");
    Check(store.UnlockedIds.Contains("atk_skyfall") && !store.ClaimableIds.Contains("atk_skyfall") &&
          UnlockCatalog.IsUpgradeUnlocked(UpgradeId.Skyfall, store.UnlockedIds, enforce: true),
        "Claimed unlock did not apply its upgrade gate or clear its pending flag.");
    var claimedSummary = UnlockCatalog.BuildSummary(store.UnlockStats, store.UnlockedIds, store.ClaimableIds, enforced: true);
    Check(claimedSummary is { UnlockedCount: 1, ClaimableCount: 0 } &&
          claimedSummary.Entries.Single(e => e.Id == "atk_skyfall") is { State: UnlockState.Claimed, Unlocked: true },
        "Claimed summary state or counts disagree.");
    Check(store.TrySaveUnlockProgress(0, 0, 0, 0, 0, 0, 0, 0, 0, newClaimableIds: ["atk_skyfall"]),
        "Post-claim telemetry save failed.");
    Check(store.UnlockedIds.Contains("atk_skyfall") && !store.ClaimableIds.Contains("atk_skyfall"),
        "An already claimed unlock could be re-recorded as claimable.");
    var reloaded = new MetaProfileStore(dir.Path, _ => { });
    Check(reloaded.UnlockedIds.Contains("atk_skyfall") && reloaded.ClaimableIds.Count == 0 &&
          UnlockCatalog.StateOf("atk_skyfall", reloaded.UnlockedIds, reloaded.ClaimableIds, enforced: true) == UnlockState.Claimed,
        "Claimed state did not persist across reload.");

    // 2. Claiming applies every category effect the unlock gates.
    using var effectDir = new TestDirectory();
    var effectStore = new MetaProfileStore(effectDir.Path, _ => { });
    (string Id, Func<IReadOnlySet<string>, bool> Gated)[] effects =
    [
        ("atk_primal_call", claimed => UnlockCatalog.IsUpgradeUnlocked(UpgradeId.PrimalCall, claimed, enforce: true)),
        ("rune_storm_frost", claimed => UnlockCatalog.IsRuneUnlocked(RuneId.TempestSurge, claimed, enforce: true)),
        ("enc_rolan", claimed => UnlockCatalog.IsEncounterUnlocked(UnlockCatalog.EncounterRolan, claimed, enforce: true)),
        ("leg_advanced_shop", claimed => UnlockCatalog.IsMetaUnlocked(MetaIds.SkillPower, claimed, enforce: true)),
    ];
    Check(effectStore.TrySaveUnlockProgress(0, 0, 0, 0, 0, 0, 0, 0, 0, newClaimableIds: effects.Select(e => e.Id)),
        "Seeding claimable effect unlocks failed.");
    foreach (var (id, gated) in effects)
    {
        Check(!gated(effectStore.UnlockedIds) && effectStore.ClaimableIds.Contains(id), $"{id} gated before being claimed.");
        Check(effectStore.TryClaimUnlock(id) && gated(effectStore.UnlockedIds) && !effectStore.ClaimableIds.Contains(id),
            $"{id} did not apply its gated effect when claimed.");
    }

    // 3. Atomic claim under the existing profile file lock: stale reloads and concurrent writers never double-claim.
    using var raceDir = new TestDirectory();
    var seeder = new MetaProfileStore(raceDir.Path, _ => { });
    Check(seeder.TrySaveUnlockProgress(0, 0, 0, 0, 0, 0, 0, 0, 0, newClaimableIds: ["atk_phantom_flurry"]),
        "Seeding a claimable race entry failed.");
    var staleA = new MetaProfileStore(raceDir.Path, _ => { });
    var staleB = new MetaProfileStore(raceDir.Path, _ => { });
    Check(staleA.TryClaimUnlock("atk_phantom_flurry") &&
          !staleB.TryClaimUnlock("atk_phantom_flurry", out bool staleAlready) && staleAlready,
        "A stale reload race claimed the same unlock twice.");
    using var concurrentDir = new TestDirectory();
    var concurrentSeed = new MetaProfileStore(concurrentDir.Path, _ => { });
    Check(concurrentSeed.TrySaveUnlockProgress(0, 0, 0, 0, 0, 0, 0, 0, 0, newClaimableIds: ["atk_primal_call"]),
        "Seeding a concurrent claimable failed.");
    int claimWins = 0;
    var claimTasks = Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
    {
        var contender = new MetaProfileStore(concurrentDir.Path, _ => { });
        if (contender.TryClaimUnlock("atk_primal_call"))
            Interlocked.Increment(ref claimWins);
    })).ToArray();
    Task.WaitAll(claimTasks);
    var raceReloaded = new MetaProfileStore(concurrentDir.Path, _ => { });
    Check(claimWins == 1 && raceReloaded.UnlockedIds.Count(id => id == "atk_primal_call") == 1 &&
          raceReloaded.ClaimableIds.Count == 0,
        $"Concurrent claims double-claimed or lost the claim (wins={claimWins}, unlocked={raceReloaded.UnlockedIds.Count}, pending={raceReloaded.ClaimableIds.Count}).");

    // 4. Legacy UnlockedIds==null migration keeps existing retroactive milestones claimed, never pending.
    using var legacyDir = new TestDirectory();
    File.WriteAllText(System.IO.Path.Combine(legacyDir.Path, "survivors.profile.json"), $$"""
    {
      "schemaVersion": 1,
      "currency": 500,
      "might": 2,
      "magnetism": 1,
      "fortune": 1,
      "completedRuns": ["{{Guid.NewGuid()}}"],
      "totalKills": 1500,
      "totalBossesDefeated": 5,
      "bestSurvivalSeconds": 900,
      "totalVictories": 2
    }
    """);
    var legacyStore = new MetaProfileStore(legacyDir.Path, _ => { });
    int legacyClaimed = legacyStore.UnlockedIds.Count;
    Check(legacyClaimed >= 6 && legacyStore.ClaimableIds.Count == 0 && legacyStore.UnlockedIds.Contains("enc_rolan"),
        "Legacy migration did not yield claimed unlocks.");
    Check(legacyStore.TryPurchase(MetaIds.Haste), "Legacy profile purchase failed.");
    var legacyReloaded = new MetaProfileStore(legacyDir.Path, _ => { });
    Check(legacyReloaded.UnlockedIds.Count >= legacyClaimed && legacyReloaded.ClaimableIds.Count == 0,
        "Legacy migration did not persist claimed-only state.");

    // 5. EnableProgressionUnlocks=false: everything available, no claimable, no badge, no UNLOCK needed.
    using var disabledDir = new TestDirectory();
    var disabledSeed = new MetaProfileStore(disabledDir.Path, _ => { });
    Check(disabledSeed.TryGrant(Guid.NewGuid(), 500), "Disabled-progression seed failed.");
    Check(disabledSeed.TrySaveRunMeta(default, 0, 0, victoriesAdded: 2), "Disabled-progression victory seed failed.");
    var disabledBridge = new FakeBridge { InQuest = false, InTown = true };
    var disabledDirector = new RunDirector(disabledDir.Path, new SurvivorSettings(1800, 300, 12, 8, EnforceUnlocks: false), _ => { });
    var disabledHud = Step(disabledDirector, disabledBridge, new HudCommand(0, HudAction.OpenMeta, 0));
    Check(disabledHud.Unlocks is { Enforced: false, UnlockedCount: 24, ClaimableCount: 0, TotalCount: 24 } &&
          disabledHud.Unlocks.Entries.All(e => e.State == UnlockState.Claimed && e.Unlocked) &&
          disabledHud.UnlockToast is null,
        "Disabled progression must offer every reward with zero claimable and no unlock toast.");
    var disabledReloaded = new MetaProfileStore(disabledDir.Path, _ => { });
    Check(disabledReloaded.ClaimableIds.Count == 0 && disabledReloaded.UnlockedIds.Contains("enc_rolan"),
        "Disabled progression must record newly met milestones as claimed, not pending.");
    disabledDirector.Release(disabledBridge);

    // 6. RunDirector claim flow: claimable persists across reload, no re-emit, repeated clicks do not duplicate toasts.
    using var runDir = new TestDirectory();
    var runSeed = new MetaProfileStore(runDir.Path, _ => { });
    Check(runSeed.TryGrant(Guid.NewGuid(), 500), "RunDirector claim seed failed.");
    Check(runSeed.TrySaveRunMeta(default, 0, 0, victoriesAdded: 2), "RunDirector victory seed failed.");
    var runBridge = new FakeBridge { InQuest = false, InTown = true };
    var runDirector = new RunDirector(runDir.Path, new SurvivorSettings(1800, 300, 12, 9, EnforceUnlocks: true), _ => { });
    var runHud = Step(runDirector, runBridge, new HudCommand(0, HudAction.OpenMeta, 0));
    int rolanIndex = Array.FindIndex(UnlockCatalog.All, u => u.Id == "enc_rolan");
    // Winning 2 runs satisfies both enc_rolan (Win 2) and pas_spell_echo (Survive 15:00 or win 1).
    Check(runHud.Unlocks is { UnlockedCount: 0, ClaimableCount: 2 } &&
          runHud.UnlockToast is UnlockToastView { Kind: UnlockToastKind.Claimable },
        "Winning 2 runs must make Rolan and Spell Echo claimable with a claimable toast.");
    var midReload = new MetaProfileStore(runDir.Path, _ => { });
    Check(midReload.ClaimableIds.Contains("enc_rolan") && !midReload.UnlockedIds.Contains("enc_rolan") &&
          !UnlockCatalog.IsEncounterUnlocked(UnlockCatalog.EncounterRolan, midReload.UnlockedIds, enforce: true),
        "Claimable Rolan state must persist across reload and stay gated.");
    for (int i = 0; i < 110; i++) runHud = Step(runDirector, runBridge);
    runHud = Step(runDirector, runBridge, new HudCommand(runHud.OfferId, HudAction.OpenMeta, 0));
    Check(runHud.Unlocks is { UnlockedCount: 0, ClaimableCount: 2 } && runHud.UnlockToast is null,
        "Re-opening the hub must not re-emit a pending claimable toast.");
    runHud = Step(runDirector, runBridge, new HudCommand(runHud.OfferId, HudAction.ClaimUnlock, rolanIndex));
    int claimedToastId = runHud.UnlockToast?.ToastId ?? 0;
    Check(runHud.Unlocks is { UnlockedCount: 1, ClaimableCount: 1 } &&
          runHud.UnlockToast is UnlockToastView { Kind: UnlockToastKind.Claimed },
        "Claiming Rolan must grant it, update counts and emit a claimed toast.");
    var afterClaimReload = new MetaProfileStore(runDir.Path, _ => { });
    Check(afterClaimReload.UnlockedIds.Contains("enc_rolan") &&
          afterClaimReload.ClaimableIds.Count == 1 && afterClaimReload.ClaimableIds.Contains("pas_spell_echo") &&
          UnlockCatalog.IsEncounterUnlocked(UnlockCatalog.EncounterRolan, afterClaimReload.UnlockedIds, enforce: true),
        "Claimed Rolan did not persist or apply its encounter gate.");
    runHud = Step(runDirector, runBridge, new HudCommand(runHud.OfferId, HudAction.ClaimUnlock, rolanIndex));
    Check(runHud.Unlocks is { UnlockedCount: 1, ClaimableCount: 1 } && runHud.UnlockToast?.ToastId == claimedToastId,
        "A repeated claim click must not double-claim or duplicate the claimed toast.");
    for (int i = 0; i < 55; i++) runHud = Step(runDirector, runBridge);
    runHud = Step(runDirector, runBridge, new HudCommand(runHud.OfferId, HudAction.ClaimUnlock, rolanIndex));
    Check(runHud.UnlockToast is null && runHud.Unlocks is { UnlockedCount: 1, ClaimableCount: 1 },
        "A stale claim click after expiry must not emit another toast.");
    runHud = Step(runDirector, runBridge, new HudCommand(runHud.OfferId, HudAction.ClaimUnlock, 0));
    Check(runHud.Unlocks is { UnlockedCount: 1, ClaimableCount: 1 } && runHud.UnlockToast is null,
        "Claiming a locked challenge must be refused.");
    runDirector.Release(runBridge);
}

static void UpdateCheckerVersionAndManifestChecks()
{
    const string expectedManifestUrl = "https://gist.githubusercontent.com/Grid487/b45186277b3578cab36b462e3fc78d07/raw/version.json";
    Check(UpdateChecker.DefaultManifestUrl == expectedManifestUrl,
        $"UpdateChecker default manifest URL mismatch: {UpdateChecker.DefaultManifestUrl}");

    // 1. Manifest parsing: JSON keys, case-insensitivity, plain text and rejects.
    var parseCases = new (string Payload, string Expected)[]
    {
        ("{\"version\":\"1.0.1\"}", "1.0.1"),
        ("{\"latestVersion\":\"v1.2.0\"}", "1.2.0"),
        ("{\"tag_name\":\"v2.0.0\"}", "2.0.0"),
        ("{\"Version\":\"v1.0.4\"}", "1.0.4"),
        ("{\"TAG_NAME\":\"V2.1.0\"}", "2.1.0"),
        ("{\"version\":\"v1.0.5\",\"tag_name\":\"2.0.0\"}", "1.0.5"),
        ("1.0.2\n", "1.0.2"),
        ("v1.0.3", "1.0.3"),
        ("  V1.0.6  ", "1.0.6")
    };
    foreach (var (payload, expected) in parseCases)
    {
        Check(UpdateChecker.TryParseManifestVersion(payload, out var parsed) && parsed == expected,
            $"Manifest parse mismatch for {payload.Replace("\n", "\\n")}: got '{parsed}', expected '{expected}'.");
    }

    var rejectCases = new[]
    {
        "", "   ", "not-a-version", "{bad json", "{}", "{\"version\":\"garbage\"}",
        "1", "v", "1.0-", "1.0.0-rc.", "1.0.0-rc..1", "1.0.0.0", "1.x.0"
    };
    foreach (var payload in rejectCases)
    {
        Check(!UpdateChecker.TryParseManifestVersion(payload, out var parsed) && string.IsNullOrEmpty(parsed),
            $"Manifest parser should reject '{payload}', got '{parsed}'.");
    }

    // The page is opened by Windows, so nothing but an https nexusmods.com address may get through.
    const string nexusPage = "https://www.nexusmods.com/granbluefantasyrelink/mods/901";
    Check(UpdateChecker.TryParseManifestPage($"{{\"version\":\"1.0.1\",\"url\":\"{nexusPage}\"}}", out var page) && page == nexusPage,
        $"Manifest page mismatch: '{page}'.");
    foreach (var bad in new[]
    {
        "http://www.nexusmods.com/x", "https://example.com/nexusmods.com", "https://nexusmods.com.example.com/x", "https://evilnexusmods.com/x",
        "https://www.nexusmods.com@example.com/x", "https://user@www.nexusmods.com/x", "https://www.nexusmods.com:8443/x",
        "file:///C:/Windows/System32/calc.exe", "calc.exe", "nxm://granbluefantasyrelink/mods/901", ""
    })
        Check(!UpdateChecker.IsNexusPage(bad) && !UpdateChecker.TryParseManifestPage($"{{\"url\":\"{bad}\"}}", out _), $"Update page '{bad}' must be refused.");
    foreach (var payload in new[] { "", "1.0.1", "{}", "{\"url\":5}", "[]", "{bad json" })
        Check(!UpdateChecker.TryParseManifestPage(payload, out _), $"Manifest '{payload}' names no page.");

    // 2. Version comparison across numeric parts, releases and prereleases.
    var newerCases = new (string Candidate, string Current)[]
    {
        ("1.0.1", "1.0.0"), ("1.1.0", "1.0.9"), ("2.0.0", "1.9.9"),
        ("1.0.0", "1.0.0-rc1"), ("1.0.0-rc2", "1.0.0-RC1"), ("v1.0.1", "1.0.0")
    };
    foreach (var (candidate, current) in newerCases)
        Check(UpdateChecker.IsNewerVersion(candidate, current), $"Expected {candidate} to be newer than {current}.");

    var notNewerCases = new (string Candidate, string Current)[]
    {
        ("1.0.0", "1.0.0"), ("0.9.9", "1.0.0"), ("1.0.0-rc1", "1.0.0"),
        ("garbage", "1.0.0"), ("1.0.1", "garbage"), ("", "1.0.0")
    };
    foreach (var (candidate, current) in notNewerCases)
        Check(!UpdateChecker.IsNewerVersion(candidate, current), $"Expected {candidate} NOT to be newer than {current}.");

    // 3. Disabled / non-HTTPS / malformed / null URLs stay silent without throwing or logging.
    var badLogs = new List<string>();
    using (var disabled = new UpdateChecker("1.0.0", expectedManifestUrl, enabled: false, badLogs.Add))
    {
        disabled.StartAsyncCheck("1.0.0", expectedManifestUrl, enabled: false, badLogs.Add);
        Check(disabled.AvailableUpdateVersion is null && disabled.CurrentVersion == "1.0.0",
            "Disabled update checker must not report an available update.");
    }
    foreach (var url in new string?[] { "http://example.com/version.json", "not a url", "", null })
    {
        using var checker = new UpdateChecker("1.0.0", url, enabled: true, badLogs.Add);
        Check(checker.AvailableUpdateVersion is null,
            $"Update checker with URL '{url ?? "<null>"}' must stay silent.");
    }
    Check(badLogs.Count == 0, $"Silent update checker paths logged {badLogs.Count} message(s): {string.Join(" | ", badLogs)}");

    // 4. Dispose is safe and idempotent, and startup checks after disposal are no-ops.
    var disposable = new UpdateChecker(" 1.2.3 ", null, enabled: false, badLogs.Add);
    Check(disposable.CurrentVersion == "1.2.3", $"CurrentVersion should trim input, got '{disposable.CurrentVersion}'.");
    disposable.Dispose();
    disposable.Dispose();
    disposable.StartAsyncCheck("1.2.3", expectedManifestUrl, enabled: true, badLogs.Add);
    Check(disposable.AvailableUpdateVersion is null, "Disposed update checker must not start a check.");
}

static void StageMusicClockRetryAndShieldGate()
{
    // 1. Playlist: 0.1s clamp removed, 5s per-frame bound applied, failed tryPlay holds candidate without skipping.
    var rng = new RunRandom(77);
    var pl = new StageMusicPlaylist();
    var cur = pl.BeginRun(["forgotten_sky", "proto_bahamut"], rng);
    var plRng = new RunRandom(78);
    Check(pl.Advance(100.0, plRng, _ => true, out _ ) == false &&
          Math.Abs(pl.ElapsedSeconds - 5.0) < 1e-9,
        $"Single Advance(100) must clamp step to 5s, got {pl.ElapsedSeconds}.");
    var offered = new List<string>();
    for (int i = 0; i < 200 && offered.Count < 3; i++)
    {
        pl.Advance(5.0, plRng, track =>
        {
            offered.Add(track.Id);
            return false;
        }, out var failedNext);
        Check(failedNext is null && pl.Current.Id == cur.Id, "Failed play must not change Current or emit nextTrack.");
    }
    Check(offered.Count >= 3 && offered.Distinct().Count() == 1 && offered[0] != cur.Id,
        $"Pending next track must be retried without re-popping bag, saw [{string.Join(", ", offered)}].");
    Check(pl.Advance(0.1, plRng, _ => true, out var committed) && committed is { } okNext &&
          okNext.Id == offered[0] && pl.Current.Id == okNext.Id && pl.ElapsedSeconds == 0,
        "Successful retry after failures must commit the exact pending track.");

    // 2. Town BGM restore selection: same-town capture (incl. Seedhollow sub-phases), cross-town fallback, non-town null.
    Check(TrainingGate.SelectTownBgmRestore(0xc00, 0xc00, "BGM_St_FolcaNight") == "BGM_St_FolcaNight",
        "Folca restore must reuse BGM captured in Folca.");
    Check(TrainingGate.SelectTownBgmRestore(0xd02, 0xd00, "BGM_St_YellowTownCustom") == "BGM_St_YellowTownCustom",
        "Seedhollow sub-phase change must keep the BGM captured elsewhere in Seedhollow.");
    Check(TrainingGate.SelectTownBgmRestore(0xd00, 0xc00, "BGM_St_FolcaCustom") == "BGM_St_YellowTown1",
        "Folca capture must not be restored in Seedhollow; expected per-town Seedhollow fallback.");
    Check(TrainingGate.SelectTownBgmRestore(0xc00, 0xd00, "BGM_St_YellowTownCustom") == "BGM_St_RedTown1",
        "Seedhollow capture must not be restored in Folca; expected per-town Folca fallback.");
    Check(TrainingGate.SelectTownBgmRestore(0xd01, 0, null) == "BGM_St_YellowTown1" &&
          TrainingGate.SelectTownBgmRestore(0xc00, 0, null) == "BGM_St_RedTown1",
        "Missing capture must use the per-town fallback.");
    Check(TrainingGate.SelectTownBgmRestore(0x701, 0x701, "BGM_St_Arena") is null &&
          TrainingGate.SelectTownBgmRestore(0xe90, 0xd00, "BGM_St_YellowTown1") is null,
        "Never restore town BGM in quest or training phases.");

    // 3. Preview flag cleared on every exit from town: entering training and Release (restores only while in town).
    using var prevDir = new TestDirectory();
    var prevStore = new MetaProfileStore(prevDir.Path, _ => { });
    prevStore.TryToggleStageMusic("proto_bahamut", out _, out _);
    int protoIdx = StageMusicCatalog.IndexOf("proto_bahamut");
    var prevBridge = new FakeBridge { InQuest = false, Ready = false, InTown = true };
    var prevDirector = new RunDirector(prevDir.Path, new SurvivorSettings(1800, 12, 1, 31, EnforceUnlocks: false), _ => { });
    var pHud = Step(prevDirector, prevBridge, new HudCommand(0, HudAction.OpenMeta, 0));
    pHud = Step(prevDirector, prevBridge, new HudCommand(pHud.OfferId, HudAction.PreviewStageMusic, protoIdx));
    Check(pHud.StageMusic is { PreviewingId: "proto_bahamut" }, "Town preview failed to start.");
    prevBridge.IsTraining = true;
    prevDirector.Tick(prevBridge, 0.1, null, true, new TrainingCommand(TrainingCommandKind.Enable));
    prevBridge.IsTraining = false;
    pHud = Step(prevDirector, prevBridge, new HudCommand(0, HudAction.OpenMeta, 0));
    Check(pHud.StageMusic is { PreviewingId: null }, "Entering training must clear _musicPreviewingId.");
    Check(prevBridge.TownBgmRestores == 0, "Entering training must not restore town BGM into training.");

    pHud = Step(prevDirector, prevBridge, new HudCommand(pHud.OfferId, HudAction.PreviewStageMusic, protoIdx));
    Check(pHud.StageMusic is { PreviewingId: "proto_bahamut" }, "Second town preview failed to start.");
    int restoresBefore = prevBridge.TownBgmRestores;
    prevDirector.Release(prevBridge);
    Check(prevBridge.TownBgmRestores == restoresBefore + 1, "Release while in town must restore town music when previewing.");
    pHud = Step(prevDirector, prevBridge, new HudCommand(0, HudAction.OpenMeta, 0));
    Check(pHud.StageMusic is { PreviewingId: null }, "Release must clear _musicPreviewingId.");

    // 4. Real-time rotation once per frame: Esc BlockCombat, Briefing pause, and pre-combat !Ready all rotate on time.
    foreach (var mode in new[] { "combat", "esc", "briefing", "loading" })
    {
        using var tDir = new TestDirectory();
        var store = new MetaProfileStore(tDir.Path, _ => { });
        store.TryToggleStageMusic("proto_bahamut", out _, out _);
        var b = new FakeBridge { InQuest = true, Ready = mode != "loading", BlockCombat = mode == "esc" };
        var d = new RunDirector(tDir.Path, new SurvivorSettings(1800, 12, 1, 321, EnforceUnlocks: false), _ => { });
        for (int i = 0; i < 5; i++)
            d.Tick(b, 0.1, null, true);
        string startEvent = b.LastStageBgmOverride ?? "";
        Check(!string.IsNullOrEmpty(startEvent), $"[{mode}] expected initial override.");
        float dur = StageMusicCatalog.All.First(t => t.EventName == startEvent).DurationSeconds;
        if (mode == "briefing")
            d.Tick(b, 0.1, new HudCommand(0, HudAction.ToggleBriefing, 0), true);
        int maxTicks = (int)Math.Ceiling(dur * 10f) + 60;
        int ticks = 0;
        while (ticks < maxTicks && b.LastStageBgmOverride == startEvent)
        {
            d.Tick(b, 0.1, null, true);
            ticks++;
        }
        int expectedTicks = (int)Math.Ceiling(dur * 10f);
        Check(Math.Abs(ticks - expectedTicks) <= 15,
            $"[{mode}] rotation took {ticks} ticks, expected ~{expectedTicks} (once per real frame, unclamped music clock).");
        d.Release(b);
    }

    // 5. Failed initial play and failed rotation: keep old state/override, retry ~1/s, do not skip track, log once.
    using var failDir = new TestDirectory();
    var failStore = new MetaProfileStore(failDir.Path, _ => { });
    failStore.TryToggleStageMusic("proto_bahamut", out _, out _);
    failStore.TryToggleStageMusic("seofon_tweyen", out _, out _);
    failStore.TryToggleStageMusic(StageMusicCatalog.DefaultId, out _, out _); // 2 non-default tracks -> real PlayStageBgm start
    var logs = new List<string>();
    var fb = new FakeBridge { InQuest = true, Ready = true, BlockCombat = true, FailStageBgmPlay = true };
    var fd = new RunDirector(failDir.Path, new SurvivorSettings(1800, 12, 1, 99, EnforceUnlocks: false), logs.Add);
    for (int i = 0; i < 35; i++)
        fd.Tick(fb, 0.1, null, true);
    Check(fb.PlayedStageBgms.Count == 0 && fb.LastStageBgmOverride is null,
        "Failed initial start must not mark started or set override.");
    Check(fb.StageBgmPlayAttempts.Count is >= 3 and <= 4 && fb.StageBgmPlayAttempts.Distinct().Count() == 1,
        $"Failed start must retry ~1/sec, got {fb.StageBgmPlayAttempts.Count} attempts.");
    Check(logs.Count(l => l.Contains("failed to play", StringComparison.Ordinal)) == 1,
        "Initial start failure must be logged exactly once per track.");

    fb.FailStageBgmPlay = false;
    for (int i = 0; i < 15; i++)
        fd.Tick(fb, 0.1, null, true);
    Check(fb.PlayedStageBgms.Count == 1 && fb.LastStageBgmOverride == fb.PlayedStageBgms[0],
        "Initial start retry must succeed once audio is available.");
    string startedEvent = fb.PlayedStageBgms[0];
    float startedDur = StageMusicCatalog.All.First(t => t.EventName == startedEvent).DurationSeconds;
    fb.StageBgmPlayAttempts.Clear();

    fb.FailStageBgmPlay = true;
    int failTicks = (int)Math.Ceiling(startedDur * 10f) + 120;
    for (int i = 0; i < failTicks; i++)
        fd.Tick(fb, 0.1, null, true);
    Check(fb.LastStageBgmOverride == startedEvent && fb.PlayedStageBgms.Count == 1,
        "Failed rotation must keep the old track override and commit nothing.");
    Check(fb.StageBgmPlayAttempts.Count >= 8 && fb.StageBgmPlayAttempts.Distinct().Count() == 1,
        $"Failed rotation must retry the same pending track ~1/s without skipping, got {fb.StageBgmPlayAttempts.Count} attempts across {fb.StageBgmPlayAttempts.Distinct().Count()} events.");
    string pendingEvent = fb.StageBgmPlayAttempts[0];
    Check(logs.Count(l => l.Contains("failed to play", StringComparison.Ordinal)) == 2,
        "Failed rotation must log once for the failing track.");

    fb.FailStageBgmPlay = false;
    for (int i = 0; i < 15 && fb.LastStageBgmOverride == startedEvent; i++)
        fd.Tick(fb, 0.1, null, true);
    Check(fb.LastStageBgmOverride == pendingEvent && fb.PlayedStageBgms[^1] == pendingEvent,
        "Recovered rotation must play the held pending track rather than skipping to another track.");
    fd.Release(fb);

    // 6. Item 5: NativeHudHidden mirrors NativeMenuOpen in quest and training HUD states.
    using var shDir = new TestDirectory();
    var shBridge = new FakeBridge { InQuest = true, Ready = true };
    var shDirector = new RunDirector(shDir.Path, new SurvivorSettings(1800, 12, 1, 7, EnforceUnlocks: false), _ => { });
    for (int i = 0; i < 20; i++)
        shDirector.Tick(shBridge, 0.1, null, true);
    shBridge.NativeMenuOpen = true;
    Check(shDirector.Tick(shBridge, 0.1, null, true).NativeHudHidden,
        "Quest HUD must report NativeHudHidden while native menu is open.");
    shBridge.NativeMenuOpen = false;
    Check(!shDirector.Tick(shBridge, 0.1, null, true).NativeHudHidden,
        "Quest HUD must clear NativeHudHidden once native menu closes.");
    shBridge.InQuest = false;
    shBridge.Ready = false;
    shBridge.IsTraining = true;
    shBridge.NativeMenuOpen = true;
    Check(shDirector.Tick(shBridge, 0.1, null, true, new TrainingCommand(TrainingCommandKind.Enable)).NativeHudHidden,
        "Inactive training HUD must report NativeHudHidden from frame.");
    shBridge.Ready = true;
    var shActive = shDirector.Tick(shBridge, 0.1, null, true);
    Check(shActive.NativeHudHidden, "Active training HUD must report NativeHudHidden from frame.");
    shBridge.NativeMenuOpen = false;
    Check(!shDirector.Tick(shBridge, 0.1, null, true).NativeHudHidden,
        "Active training HUD must clear NativeHudHidden when menu closes.");
    shDirector.Release(shBridge);
}

static void DifficultySystemScalingAndUnlockChecks()
{
    // 1. Difficulty catalog table, monotonic scaling, clamping, unlock gating and Rolan Phase 2 schedule.
    Check(DifficultyCatalog.Count == 4 && DifficultyCatalog.All.Length == 4,
        "DifficultyCatalog must expose exactly 4 tiers.");
    var expected = new (QuestDifficulty Id, string Name, string Tagline, string UnlockText,
        float Hp, float Damage, float CoolTime, int Tokens, float Rewards,
        int SieroInterval, int SieroPerItem, int SieroBonus,
        int HistFirst, int HistInterval, int HistBonus,
        int RolanAnchor, int RolanPhase2, int RolanCadenceStart, int RolanCadenceInterval,
        int RolanMaxEx, int RolanMaxRolls)[]
    {
        (QuestDifficulty.Standard, "Standard", "The baseline 30-minute survival trial.", "",
            1.00f, 1.00f, 1.00f, 0, 1.00f,
            120, 1, 0, 180, 120, 0, 900, 1200, 1050, 120, 1, 8),
        (QuestDifficulty.VeryHard, "Very Hard", "Hardened foes and faster merchant visits.", "Clear Standard to unlock",
            1.75f, 1.40f, 1.35f, 6, 1.50f,
            90, 2, 1, 135, 90, 1, 720, 960, 835, 90, 2, 12),
        (QuestDifficulty.Insanity, "Insanity", "Relentless aggression with double-stock shops.", "Clear Very Hard to unlock",
            3.00f, 1.85f, 1.75f, 14, 2.25f,
            70, 2, 2, 105, 70, 2, 540, 780, 635, 70, 2, 16),
        (QuestDifficulty.Ultimate, "Ultimate", "Cataclysmic onslaught. Maximum merchant access.", "Clear Insanity to unlock",
            5.00f, 2.50f, 2.25f, 26, 3.50f,
            55, 3, 3, 82, 55, 3, 360, 600, 440, 55, 2, 24),
    };
    for (int i = 0; i < expected.Length; i++)
    {
        var e = expected[i];
        var s = DifficultyCatalog.All[i];
        Check(s.Id == e.Id && s.Name == e.Name && s.Tagline == e.Tagline && s.UnlockRequirementText == e.UnlockText &&
              s.EnemyHpMultiplier == e.Hp && s.EnemyDamageMultiplier == e.Damage &&
              s.EnemyCoolTimeRate == e.CoolTime && s.ExtraMobAttackTokens == e.Tokens &&
              s.RewardsMultiplier == e.Rewards &&
              s.SierokarteIntervalSeconds == e.SieroInterval && s.SierokarteMaxPerItem == e.SieroPerItem &&
              s.SierokarteBonusVisits == e.SieroBonus &&
              s.HistoriathFirstSeconds == e.HistFirst && s.HistoriathIntervalSeconds == e.HistInterval &&
              s.HistoriathBonusVisits == e.HistBonus &&
              s.RolanAnchorElapsedSeconds == e.RolanAnchor && s.RolanPhase2UnlockElapsedSeconds == e.RolanPhase2 &&
              s.RolanCadenceStartElapsedSeconds == e.RolanCadenceStart &&
              s.RolanCadenceIntervalSeconds == e.RolanCadenceInterval &&
              s.RolanMaxExPerVisit == e.RolanMaxEx && s.RolanMaxRollsPerVisit == e.RolanMaxRolls,
            $"DifficultyCatalog row {i} does not match the Wave 2 balance table.");
    }
    var standardSpec = DifficultyCatalog.All[0];
    Check(standardSpec.EnemyHpMultiplier == 1.00f && standardSpec.EnemyDamageMultiplier == 1.00f &&
          standardSpec.EnemyCoolTimeRate == 1.00f && standardSpec.ExtraMobAttackTokens == 0 &&
          standardSpec.RewardsMultiplier == 1.00f &&
          standardSpec.SierokarteIntervalSeconds == 120 && standardSpec.SierokarteMaxPerItem == 1 &&
          standardSpec.SierokarteBonusVisits == 0 &&
          standardSpec.HistoriathFirstSeconds == 180 && standardSpec.HistoriathIntervalSeconds == 120 &&
          standardSpec.HistoriathBonusVisits == 0 &&
          standardSpec.RolanAnchorElapsedSeconds == 900 && standardSpec.RolanPhase2UnlockElapsedSeconds == 1200 &&
          standardSpec.RolanCadenceStartElapsedSeconds == 1050 && standardSpec.RolanCadenceIntervalSeconds == 120 &&
          standardSpec.RolanMaxExPerVisit == 1 && standardSpec.RolanMaxRollsPerVisit == 8,
        "Standard difficulty must preserve the exact 1.0.0 baseline constants.");
    for (int i = 1; i < DifficultyCatalog.Count; i++)
    {
        var prev = DifficultyCatalog.All[i - 1];
        var cur = DifficultyCatalog.All[i];
        Check(cur.EnemyHpMultiplier > prev.EnemyHpMultiplier &&
              cur.EnemyDamageMultiplier > prev.EnemyDamageMultiplier &&
              cur.EnemyCoolTimeRate > prev.EnemyCoolTimeRate &&
              cur.ExtraMobAttackTokens > prev.ExtraMobAttackTokens &&
              cur.RewardsMultiplier > prev.RewardsMultiplier,
            $"Difficulty tier {cur.Name} must scale HP/damage/cooltime/tokens/rewards strictly upward.");
        Check(cur.SierokarteIntervalSeconds < prev.SierokarteIntervalSeconds &&
              cur.SierokarteBonusVisits > prev.SierokarteBonusVisits &&
              cur.SierokarteMaxPerItem >= prev.SierokarteMaxPerItem &&
              cur.HistoriathFirstSeconds < prev.HistoriathFirstSeconds &&
              cur.HistoriathIntervalSeconds < prev.HistoriathIntervalSeconds &&
              cur.HistoriathBonusVisits > prev.HistoriathBonusVisits,
            $"Difficulty tier {cur.Name} must improve merchant cadence and visit caps monotonically.");
        Check(cur.RolanAnchorElapsedSeconds < prev.RolanAnchorElapsedSeconds &&
              cur.RolanPhase2UnlockElapsedSeconds < prev.RolanPhase2UnlockElapsedSeconds &&
              cur.RolanCadenceStartElapsedSeconds < prev.RolanCadenceStartElapsedSeconds &&
              cur.RolanCadenceIntervalSeconds < prev.RolanCadenceIntervalSeconds &&
              cur.RolanMaxExPerVisit >= prev.RolanMaxExPerVisit &&
              cur.RolanMaxRollsPerVisit > prev.RolanMaxRollsPerVisit,
            $"Difficulty tier {cur.Name} must accelerate Rolan and raise visit limits monotonically.");
    }
    Check(DifficultyCatalog.Get((QuestDifficulty)(-5)).Id == QuestDifficulty.Standard &&
          DifficultyCatalog.Get((QuestDifficulty)99).Id == QuestDifficulty.Ultimate &&
          DifficultyCatalog.Get(QuestDifficulty.Insanity).Id == QuestDifficulty.Insanity,
        "DifficultyCatalog.Get must clamp out-of-range enum values.");
    Check(DifficultyCatalog.IsUnlocked(QuestDifficulty.Ultimate, 0, enforceUnlocks: false) &&
          !DifficultyCatalog.IsUnlocked(QuestDifficulty.VeryHard, 0, enforceUnlocks: true) &&
          DifficultyCatalog.IsUnlocked(QuestDifficulty.Standard, 0, enforceUnlocks: true) &&
          DifficultyCatalog.IsUnlocked(QuestDifficulty.VeryHard, 1, enforceUnlocks: true) &&
          !DifficultyCatalog.IsUnlocked(QuestDifficulty.Insanity, 1, enforceUnlocks: true) &&
          DifficultyCatalog.IsUnlocked(QuestDifficulty.Ultimate, 3, enforceUnlocks: true) &&
          !DifficultyCatalog.IsUnlocked(QuestDifficulty.VeryHard, -5, enforceUnlocks: true) &&
          DifficultyCatalog.IsUnlocked(QuestDifficulty.Ultimate, 99, enforceUnlocks: true),
        "DifficultyCatalog.IsUnlocked did not enforce unlock gating and clamping.");
    foreach (int duration in new[] { 60, 300, 600, 900, 1200, 1800 })
    {
        int totalTicks = duration * RunDirector.TicksPerSecond;
        for (int tick = 0; tick <= totalTicks; tick++)
        {
            if (DifficultyCatalog.IsRolanPhase2Unlocked(standardSpec, tick, duration) !=
                RolanCatalog.IsPhase2Unlocked(tick, duration))
                throw new InvalidOperationException(
                    $"Standard Rolan Phase 2 diverged from RolanCatalog at tick={tick}, duration={duration}.");
        }
    }
    Check(!DifficultyCatalog.IsRolanPhase2Unlocked(standardSpec, 12_000, 1800) &&
          DifficultyCatalog.IsRolanPhase2Unlocked(standardSpec, 12_001, 1800) &&
          !DifficultyCatalog.IsRolanPhase2Unlocked(standardSpec, 9_000, 1800) &&
          DifficultyCatalog.IsRolanPhase2Unlocked(standardSpec, 15_000, 1800),
        "Standard Rolan Phase 2 must keep the exact 10:00 remaining boundary.");
    foreach (var spec in DifficultyCatalog.All.Where(s => s.Id != QuestDifficulty.Standard))
    {
        int unlockTick = spec.RolanPhase2UnlockElapsedSeconds * RunDirector.TicksPerSecond;
        Check(!DifficultyCatalog.IsRolanPhase2Unlocked(spec, unlockTick - 1, 1800) &&
              DifficultyCatalog.IsRolanPhase2Unlocked(spec, unlockTick, 1800),
            $"{spec.Name} Rolan Phase 2 must unlock at {spec.RolanPhase2UnlockElapsedSeconds}s elapsed.");
        Check(!DifficultyCatalog.IsRolanPhase2Unlocked(spec, unlockTick - 1, 2400) &&
              DifficultyCatalog.IsRolanPhase2Unlocked(spec, unlockTick, 2400),
            $"{spec.Name} Rolan Phase 2 on a 2400s run must still unlock at {spec.RolanPhase2UnlockElapsedSeconds}s elapsed.");
    }
    var ultimateSpec = DifficultyCatalog.Get(QuestDifficulty.Ultimate);
    Check(!DifficultyCatalog.IsRolanPhase2Unlocked(ultimateSpec, 3000, 900) &&
          DifficultyCatalog.IsRolanPhase2Unlocked(ultimateSpec, 3001, 900),
        "Ultimate 900s short run must scale the Rolan Phase 2 window proportionally (3000 locked / 3001 unlocked).");

    // 2. Profile difficulty unlock persistence, clamping, reset and max-all.
    using (var profileDir = new TestDirectory())
    {
        var store = new MetaProfileStore(profileDir.Path, _ => { });
        Check(store.HighestDifficultyUnlocked == 0 && store.HighestDifficultyCleared == -1,
            "Fresh profile must start at HighestDifficultyUnlocked=0 / HighestDifficultyCleared=-1.");
        Check(store.TryRecordDifficultyClear(QuestDifficulty.Standard) &&
              store.HighestDifficultyUnlocked == 1 && store.HighestDifficultyCleared == 0,
            "Clearing Standard must unlock Very Hard.");
        Check(store.TryRecordDifficultyClear(QuestDifficulty.Standard) &&
              store.HighestDifficultyUnlocked == 1 && store.HighestDifficultyCleared == 0,
            "Repeated Standard clear must not regress or over-unlock.");
        var reloaded = new MetaProfileStore(profileDir.Path, _ => { });
        Check(reloaded.HighestDifficultyUnlocked == 1 && reloaded.HighestDifficultyCleared == 0,
            "Difficulty unlock progress did not survive reload.");
        Check(store.TryRecordDifficultyClear(QuestDifficulty.VeryHard) &&
              store.HighestDifficultyUnlocked == 2 && store.HighestDifficultyCleared == 1,
            "Clearing Very Hard must unlock Insanity.");
        Check(store.TryRecordDifficultyClear(QuestDifficulty.Insanity) &&
              store.HighestDifficultyUnlocked == 3 && store.HighestDifficultyCleared == 2,
            "Clearing Insanity must unlock Ultimate.");
        Check(store.TryRecordDifficultyClear(QuestDifficulty.Ultimate) &&
              store.HighestDifficultyUnlocked == 3 && store.HighestDifficultyCleared == 3,
            "Clearing Ultimate must cap at 3/3.");
        Check(store.TryRecordDifficultyClear(QuestDifficulty.Standard) &&
              store.HighestDifficultyUnlocked == 3 && store.HighestDifficultyCleared == 3,
            "Lower-tier clear after Ultimate must not regress progress.");
        var reloadedMax = new MetaProfileStore(profileDir.Path, _ => { });
        Check(reloadedMax.HighestDifficultyUnlocked == 3 && reloadedMax.HighestDifficultyCleared == 3,
            "Max difficulty progress did not survive reload.");
        Check(store.TryResetAllProgress() &&
              store.HighestDifficultyUnlocked == 0 && store.HighestDifficultyCleared == -1,
            "TryResetAllProgress must reset difficulty progress to 0/-1.");
        var reloadedReset = new MetaProfileStore(profileDir.Path, _ => { });
        Check(reloadedReset.HighestDifficultyUnlocked == 0 && reloadedReset.HighestDifficultyCleared == -1,
            "Difficulty reset did not persist.");
        Check(store.TryMaxAllProgress() &&
              store.HighestDifficultyUnlocked == 3 && store.HighestDifficultyCleared == 3,
            "TryMaxAllProgress must unlock and clear all 4 tiers.");
        var reloadedAll = new MetaProfileStore(profileDir.Path, _ => { });
        Check(reloadedAll.HighestDifficultyUnlocked == 3 && reloadedAll.HighestDifficultyCleared == 3,
            "Max-all difficulty progress did not survive reload.");
    }
    using (var legacyDir = new TestDirectory())
    {
        File.WriteAllText(System.IO.Path.Combine(legacyDir.Path, "survivors.profile.json"), """
        {
          "schemaVersion": 1,
          "currency": 120,
          "might": 1,
          "magnetism": 0,
          "fortune": 0,
          "completedRuns": []
        }
        """);
        var legacy = new MetaProfileStore(legacyDir.Path, _ => { });
        Check(legacy.HighestDifficultyUnlocked == 0 && legacy.HighestDifficultyCleared == -1,
            "Legacy profile without difficulty fields must load as 0/-1.");
    }
    using (var clampDir = new TestDirectory())
    {
        File.WriteAllText(System.IO.Path.Combine(clampDir.Path, "survivors.profile.json"), """
        {
          "schemaVersion": 1,
          "currency": 120,
          "might": 1,
          "magnetism": 0,
          "fortune": 0,
          "completedRuns": [],
          "highestDifficultyUnlocked": 99,
          "highestDifficultyCleared": 99
        }
        """);
        var clampedHigh = new MetaProfileStore(clampDir.Path, _ => { });
        Check(clampedHigh.HighestDifficultyUnlocked == 3 && clampedHigh.HighestDifficultyCleared == 3,
            "Out-of-range high difficulty fields must clamp to 3/3.");
        File.WriteAllText(System.IO.Path.Combine(clampDir.Path, "survivors.profile.json"), """
        {
          "schemaVersion": 1,
          "currency": 120,
          "might": 1,
          "magnetism": 0,
          "fortune": 0,
          "completedRuns": [],
          "highestDifficultyUnlocked": -5,
          "highestDifficultyCleared": -5
        }
        """);
        var clampedLow = new MetaProfileStore(clampDir.Path, _ => { });
        Check(clampedLow.HighestDifficultyUnlocked == 0 && clampedLow.HighestDifficultyCleared == -1,
            "Out-of-range low difficulty fields must clamp to 0/-1.");
    }

    // 3. Sierokarte per-item stock and bonus visit caps across difficulties with unchanged star prices.
    Check(RuneCatalog.PriceForStar(1) == 350_000 && RuneCatalog.PriceForStar(2) == 550_000 &&
          RuneCatalog.PriceForStar(3) == 850_000 && RuneCatalog.PriceForStar(4) == 1_250_000 &&
          RuneCatalog.PriceForStar(5) == 1_800_000 && RuneCatalog.MysterySigilFlatPrice == 275_000 &&
          RuneCatalog.VisitPurchaseLimitForParty(1) == 2 && RuneCatalog.VisitPurchaseLimitForParty(3) == 3,
        "Rune star prices or party visit limits changed.");
    {
        var game = new FakeBridge { PartyCount = 1, NativeRupies = 66_000_000, HasNativeRupies = true };
        var loadout = new RuneLoadout();
        loadout.RollVisitShelf(new RunRandom(101), 1, 0, 1);
        Check(loadout.TryPurchaseOffer(0, 0, game, out _, out _) &&
              game.NativeRupies == 66_000_000 - RuneCatalog.PriceForStar(1),
            "Standard Sierokarte first purchase failed or charged the wrong price.");
        Check(!loadout.TryPurchaseOffer(0, 0, game, out var stdMsg, out _) &&
              stdMsg == "Already purchased on this visit." &&
              game.NativeRupies == 66_000_000 - RuneCatalog.PriceForStar(1),
            $"Standard Sierokarte must cap each offer at 1 purchase (msg='{stdMsg}').");
        var state = loadout.BuildShopState(1, game.Frame, 0, "", 0);
        Check(state.VisitPurchasesUsed == 1 && state.VisitPurchaseLimit == 2 &&
              state.Offers.Length == RuneCatalog.OffersPerVisit &&
              state.Offers[0].PurchaseCount == 1 && state.Offers[0].MaxPurchasesPerItem == 1 &&
              state.Offers[0].BlockReason == "Purchased" && !state.Offers[0].CanInstall,
            "Standard Sierokarte state did not report 1/1 per-item stock.");
    }
    {
        var game = new FakeBridge { PartyCount = 1, NativeRupies = 66_000_000, HasNativeRupies = true };
        var loadout = new RuneLoadout();
        var veryHard = DifficultyCatalog.Get(QuestDifficulty.VeryHard);
        loadout.RollVisitShelf(new RunRandom(101), 1, veryHard.SierokarteBonusVisits, veryHard.SierokarteMaxPerItem);
        Check(loadout.TryPurchaseOffer(0, 0, game, out _, out _) &&
              loadout.TryPurchaseOffer(0, 0, game, out _, out _) &&
              game.NativeRupies == 66_000_000 - RuneCatalog.PriceForStar(1) - RuneCatalog.PriceForStar(2),
            "Very Hard Sierokarte must allow buying the same offer twice at 1★ + 2★ prices.");
        var state = loadout.BuildShopState(1, game.Frame, 0, "", 0);
        Check(state.VisitPurchasesUsed == 2 && state.VisitPurchaseLimit == 3 &&
              state.Offers[0].PurchaseCount == 2 && state.Offers[0].MaxPurchasesPerItem == 2 &&
              state.Offers[0].BlockReason == "Purchased" && !state.Offers[0].CanInstall,
            "Very Hard Sierokarte state did not report 2/2 per-item stock and 3/3 visit cap.");
        Check(!loadout.TryPurchaseOffer(0, 0, game, out var vhMsg, out _) &&
              vhMsg == "Item stock depleted (2/2 this visit)." &&
              game.NativeRupies == 66_000_000 - RuneCatalog.PriceForStar(1) - RuneCatalog.PriceForStar(2),
            $"Very Hard Sierokarte 3rd purchase on the same offer must be blocked with the stock message (msg='{vhMsg}').");
        var game2 = new FakeBridge { PartyCount = 2, NativeRupies = 66_000_000, HasNativeRupies = true };
        var loadout2 = new RuneLoadout();
        loadout2.RollVisitShelf(new RunRandom(101), 2, veryHard.SierokarteBonusVisits, veryHard.SierokarteMaxPerItem);
        Check(loadout2.TryPurchaseOffer(0, 0, game2, out _, out _) &&
              loadout2.TryPurchaseOffer(1, 0, game2, out _, out _),
            "Very Hard 2p visit must allow buying the same offer on two party members.");
        var state2 = loadout2.BuildShopState(1, game2.Frame, 0, "", 0);
        Check(state2.VisitPurchasesUsed == 2 && state2.VisitPurchaseLimit == 3 &&
              state2.Offers[0].PurchaseCount == 2 &&
              loadout2.GetStars(0, state2.Offers[0].Id) == 1 && loadout2.GetStars(1, state2.Offers[0].Id) == 1 &&
              !loadout2.TryPurchaseOffer(0, 0, game2, out var vh2Msg, out _) &&
              vh2Msg == "Item stock depleted (2/2 this visit).",
            "Very Hard 2p offer stock must deplete after 2 shared purchases.");
    }
    {
        var game = new FakeBridge { PartyCount = 1, NativeRupies = 66_000_000, HasNativeRupies = true };
        var loadout = new RuneLoadout();
        var insanity = DifficultyCatalog.Get(QuestDifficulty.Insanity);
        loadout.RollVisitShelf(new RunRandom(101), 1, insanity.SierokarteBonusVisits, insanity.SierokarteMaxPerItem);
        var state = loadout.BuildShopState(1, game.Frame, 0, "", 0);
        Check(state.VisitPurchasesUsed == 0 && state.VisitPurchaseLimit == 4 &&
              state.Offers.All(o => o.PurchaseCount == 0 && o.MaxPurchasesPerItem == 2),
            "Insanity Sierokarte state must report 4 visit purchases and 2 per item.");
    }
    {
        var game = new FakeBridge { PartyCount = 1, NativeRupies = 66_000_000, HasNativeRupies = true };
        var loadout = new RuneLoadout();
        var ult = DifficultyCatalog.Get(QuestDifficulty.Ultimate);
        loadout.RollVisitShelf(new RunRandom(101), 1, ult.SierokarteBonusVisits, ult.SierokarteMaxPerItem);
        long spent = 0;
        for (int k = 1; k <= 3; k++)
        {
            Check(loadout.TryPurchaseOffer(0, 0, game, out _, out _), $"Ultimate Sierokarte purchase {k}/3 failed.");
            spent += RuneCatalog.PriceForStar(k);
        }
        var state = loadout.BuildShopState(1, game.Frame, 0, "", 0);
        Check(game.NativeRupies == 66_000_000 - spent &&
              loadout.GetStars(0, state.Offers[0].Id) == 3 &&
              state.VisitPurchasesUsed == 3 && state.VisitPurchaseLimit == 5 &&
              state.Offers[0].PurchaseCount == 3 && state.Offers[0].MaxPurchasesPerItem == 3 &&
              state.Offers[0].BlockReason == "Purchased" && !state.Offers[0].CanInstall,
            "Ultimate Sierokarte 3 purchases must upgrade the same rune to 3★ at unchanged 1★/2★/3★ prices.");
        Check(!loadout.TryPurchaseOffer(0, 0, game, out var ultMsg, out _) &&
              ultMsg == "Item stock depleted (3/3 this visit)." &&
              game.NativeRupies == 66_000_000 - spent,
            $"Ultimate Sierokarte 4th purchase on the same offer must be blocked with the stock message (msg='{ultMsg}').");
    }

    // 4. Historiath bonus visit caps with unchanged MSP prices.
    Check(SkillMasteryCatalog.PriceForRank(1) == 2_250 && SkillMasteryCatalog.PriceForRank(2) == 5_250 &&
          SkillMasteryCatalog.PriceForRank(3) == 10_500 &&
          SkillMasteryCatalog.VisitPurchaseLimitForParty(1) == 2 && SkillMasteryCatalog.VisitPurchaseLimitForParty(3) == 3,
        "Mastery rank prices or party visit limits changed.");
    foreach (var spec in DifficultyCatalog.All)
    {
        var probe = new SkillMasteryLoadout();
        probe.BeginVisit(1, spec.HistoriathBonusVisits);
        Check(probe.VisitPurchaseLimit == 2 + spec.HistoriathBonusVisits,
            $"{spec.Name} Historiath 1p visit limit must be {2 + spec.HistoriathBonusVisits}.");
        probe.BeginVisit(3, spec.HistoriathBonusVisits);
        Check(probe.VisitPurchaseLimit == 3 + spec.HistoriathBonusVisits,
            $"{spec.Name} Historiath 3p visit limit must be {3 + spec.HistoriathBonusVisits}.");
    }
    {
        var game = new FakeBridge { PartyCount = 1, NativeMsp = 150_000, HasNativeMsp = true };
        var loadout = new SkillMasteryLoadout();
        var ult = DifficultyCatalog.Get(QuestDifficulty.Ultimate);
        loadout.BeginVisit(1, ult.HistoriathBonusVisits);
        var purchases = new (int Slot, int Style, int NextRank)[]
        {
            (0, 0, 1), (0, 1, 1), (0, 2, 1), (1, 0, 1), (2, 0, 1)
        };
        int bought = 0;
        long expectedSpent = 0;
        foreach (var (slot, style, nextRank) in purchases)
        {
            long before = game.NativeMsp;
            Check(loadout.TryPurchaseStyle(slot, style, game.Frame, game, out var msg, out _),
                $"Ultimate Historiath purchase slot={slot} style={style} rank={nextRank} failed: {msg}");
            long charged = before - game.NativeMsp;
            long expectedCharge = SkillMasteryCatalog.PriceForRank(nextRank);
            bought++;
            expectedSpent += expectedCharge;
            Check(charged == expectedCharge && loadout.VisitPurchasesUsed == bought,
                $"Ultimate Historiath purchase {bought} charged {charged} (expected {expectedCharge}) or miscounted ({loadout.VisitPurchasesUsed}).");
        }
        Check(bought == 5 && loadout.VisitPurchaseLimit == 5 && game.NativeMsp == 150_000 - expectedSpent,
            "Ultimate Historiath must allow exactly 5 purchases at unchanged prices.");
        var state = loadout.BuildShopState(1, game.Frame, 2, "", 0);
        Check(state.VisitPurchasesUsed == 5 && state.VisitPurchaseLimit == 5 &&
              state.Offers.All(o => !o.CanInstall && o.BlockReason == "Visit Limit Reached"),
            "Ultimate Historiath state did not report the 5/5 visit limit.");
        long beforeBlocked = game.NativeMsp;
        Check(!loadout.TryPurchaseStyle(1, 0, game.Frame, game, out var limitMsg, out _) &&
              limitMsg.Contains("Visit limit", StringComparison.OrdinalIgnoreCase) &&
              game.NativeMsp == beforeBlocked,
            $"Ultimate Historiath 6th purchase must be blocked without spending MSP (msg='{limitMsg}').");
    }

    // 5. Rolan EX/roll visit limits scale per difficulty with x10 catalog Voucher costs.
    var resolvedVoucher = ExchangeCatalog.ResolveTransmarvelVoucher(null);
    Check(RolanCatalog.VoucherCostMultiplier == 10 &&
          RolanCatalog.ExCostVouchers == 30 && RolanCatalog.SpellModCostVouchers == 20 &&
          RolanCatalog.MaxExPromotionsPerVisit == 1 && RolanCatalog.MaxRollsPerVisit == 8 &&
          RolanCatalog.SubstatRollCost(0) == 10 && RolanCatalog.SubstatRollCost(1) == 20 &&
          RolanCatalog.SubstatRollCost(2) == 40,
        "Rolan Voucher costs or default visit limits changed.");
    foreach (var spec in DifficultyCatalog.All)
    {
        var bridge = new FakeBridge();
        bridge.ItemStock[resolvedVoucher.ItemId] = 2000;
        bridge.ItemMaxStock[resolvedVoucher.ItemId] = 99_999;
        var rolan = new RolanState();
        var prog = new Progression(new RunRandom(42), default) { Rolan = rolan };
        prog.MaxAllPassivesSandbox();
        prog.SetSpellSandbox(UpgradeId.Lapide, 5, evolved: true);
        rolan.BeginVisit(prog, isAnchorVisit: false, spec.RolanMaxExPerVisit, spec.RolanMaxRollsPerVisit);
        int stock = 2000;
        for (int i = 0; i < spec.RolanMaxExPerVisit; i++)
        {
            Check(rolan.TryPromoteEx(i, prog, bridge, resolvedVoucher.ItemId, out var exMsg, out _) &&
                  bridge.ItemStock[resolvedVoucher.ItemId] == stock - RolanCatalog.ExCostVouchers,
                $"{spec.Name} EX promotion {i + 1}/{spec.RolanMaxExPerVisit} failed or charged wrong Vouchers: {exMsg}");
            stock -= RolanCatalog.ExCostVouchers;
        }
        Check(!rolan.TryPromoteEx(spec.RolanMaxExPerVisit, prog, bridge, resolvedVoucher.ItemId, out var exLimitMsg, out _) &&
              exLimitMsg.Contains("limit", StringComparison.OrdinalIgnoreCase) &&
              bridge.ItemStock[resolvedVoucher.ItemId] == stock,
            $"{spec.Name} EX promotion beyond {spec.RolanMaxExPerVisit}/visit must be rejected without spending Vouchers (msg='{exLimitMsg}').");
        var rng = new RunRandom(777);
        for (int i = 0; i < spec.RolanMaxRollsPerVisit; i++)
        {
            Check(rolan.TryRollSpellMod((int)UpgradeId.Lapide, true, prog, bridge, resolvedVoucher.ItemId, rng, out var rollMsg, out _) &&
                  rolan.TryResolveSpellModRoll(false, out _, out _) &&
                  bridge.ItemStock[resolvedVoucher.ItemId] == stock - RolanCatalog.SpellModCostVouchers,
                $"{spec.Name} spell-mod roll {i + 1}/{spec.RolanMaxRollsPerVisit} failed or charged wrong Vouchers: {rollMsg}");
            stock -= RolanCatalog.SpellModCostVouchers;
        }
        Check(!rolan.TryRollSpellMod((int)UpgradeId.Lapide, true, prog, bridge, resolvedVoucher.ItemId, rng, out var rollLimitMsg, out _) &&
              rollLimitMsg.Contains("limit", StringComparison.OrdinalIgnoreCase) &&
              bridge.ItemStock[resolvedVoucher.ItemId] == stock &&
              rolan.VisitRollsUsed == spec.RolanMaxRollsPerVisit,
            $"{spec.Name} roll beyond {spec.RolanMaxRollsPerVisit}/visit must be rejected without spending Vouchers (msg='{rollLimitMsg}').");
        var state = rolan.BuildShopState(1, prog, stock, true, resolvedVoucher.ItemId, resolvedVoucher.SpriteName, true, 0, "", 0);
        Check(state.ExPromotionsUsed == spec.RolanMaxExPerVisit && state.ExPromotionLimit == spec.RolanMaxExPerVisit &&
              state.RollsUsed == spec.RolanMaxRollsPerVisit && state.RollLimit == spec.RolanMaxRollsPerVisit &&
              state.ExCostVouchers == RolanCatalog.ExCostVouchers &&
              state.SpellModCostVouchers == RolanCatalog.SpellModCostVouchers,
            $"{spec.Name} Rolan shop state reported wrong visit limits or Voucher costs.");
    }
    {
        var rolan = new RolanState();
        var prog = new Progression(new RunRandom(42), default) { Rolan = rolan };
        prog.MaxAllPassivesSandbox();
        prog.SetSpellSandbox(UpgradeId.Lapide, 5, evolved: true);
        rolan.Reset();
        rolan.BeginVisit(prog, isAnchorVisit: false);
        var state = rolan.BuildShopState(1, prog, 0, false, resolvedVoucher.ItemId, resolvedVoucher.SpriteName, false, 600, "", 0);
        Check(state.ExPromotionLimit == 1 && state.RollLimit == 8 &&
              state.ExCostVouchers == RolanCatalog.ExCostVouchers && state.ExCostVouchers == 30 &&
              state.SpellModCostVouchers == RolanCatalog.SpellModCostVouchers && state.SpellModCostVouchers == 20,
            "Default (Standard) Rolan visit must keep 1 EX / 8 rolls at 30 / 20 Vouchers.");
    }

    // 6. RunDirector town quest-counter difficulty prompt flow.
    using (var runDir = new TestDirectory())
    {
        var inner = new FakeBridge { InQuest = false, InTown = true };
        var bridge = new DifficultyTestBridge(inner);
        var logs = new List<string>();
        var director = new RunDirector(runDir.Path, new SurvivorSettings(1800, 24, 2, 1337, EnforceUnlocks: true), logs.Add);
        HudState StepTown(HudCommand? command = null, bool showUi = true)
        {
            bridge.Advance();
            return director.Tick(bridge, 0.1, command, showUi);
        }

        bridge.PromptQueue.Enqueue(true);
        var hud = StepTown();
        Check(hud.ActiveDifficultySelect is { PromptId: 1, SelectedDifficulty: QuestDifficulty.Standard, HighestUnlocked: 0, HighestCleared: -1, EnforceUnlocks: true, FromQuestCounter: true } &&
              hud.Visible && hud.Cards.Length == 0 && hud.ActiveDifficulty == QuestDifficulty.Standard,
            "Quest counter prompt did not open ActiveDifficultySelect with the fresh profile state.");
        hud = StepTown(new HudCommand(0, HudAction.ConfirmDifficulty, (int)QuestDifficulty.VeryHard));
        Check(inner.UiSounds.Count > 0 && inner.UiSounds[^1] == UiCue.Refused &&
              hud.ActiveDifficultySelect is { SelectedDifficulty: QuestDifficulty.Standard } &&
              bridge.CancelOrderedQuestCalls == 0,
            "Confirming locked Very Hard must be refused without closing the prompt or cancelling the quest.");
        hud = StepTown(new HudCommand(0, HudAction.ConfirmDifficulty, (int)QuestDifficulty.Standard));
        Check(hud.ActiveDifficultySelect is null && !hud.Visible && hud.ActiveDifficulty == QuestDifficulty.Standard &&
              inner.UiSounds[^1] == UiCue.Confirm && bridge.CancelOrderedQuestCalls == 0 &&
              logs.Any(l => l.Contains("difficulty selected: Standard", StringComparison.Ordinal)),
            "Confirming Standard must close the prompt, log selection and leave the quest ordered.");
        bridge.PromptQueue.Enqueue(true);
        hud = StepTown();
        Check(hud.ActiveDifficultySelect is { PromptId: 2, FromQuestCounter: true },
            "Second quest-counter prompt did not open with a fresh PromptId.");
        hud = StepTown(new HudCommand(0, HudAction.CancelDifficulty, 0));
        Check(hud.ActiveDifficultySelect is null && !hud.Visible && bridge.CancelOrderedQuestCalls == 1 &&
              inner.UiSounds[^1] == UiCue.Cancel,
            "Cancelling a quest-counter prompt must call CancelOrderedQuest() once and close.");
        hud = StepTown(new HudCommand(0, HudAction.OpenDifficultySelect, 0));
        Check(hud.ActiveDifficultySelect is { PromptId: 3, FromQuestCounter: false } && hud.Visible,
            "OpenDifficultySelect must open a manual prompt.");
        hud = StepTown(new HudCommand(0, HudAction.CancelDifficulty, 0));
        Check(hud.ActiveDifficultySelect is null && bridge.CancelOrderedQuestCalls == 1,
            "Cancelling a manual difficulty prompt must not cancel the ordered quest.");
        var unlockStore = new MetaProfileStore(runDir.Path, _ => { });
        Check(unlockStore.TryRecordDifficultyClear(QuestDifficulty.Standard),
            "Could not seed a Standard clear for the town flow.");
        bridge.PromptQueue.Enqueue(true);
        hud = StepTown();
        Check(hud.ActiveDifficultySelect is { PromptId: 4, HighestUnlocked: 1, HighestCleared: 0, FromQuestCounter: true },
            "Quest counter prompt did not refresh the unlocked difficulty from the profile.");
        hud = StepTown(new HudCommand(0, HudAction.ConfirmDifficulty, (int)QuestDifficulty.VeryHard));
        Check(hud.ActiveDifficultySelect is null && hud.ActiveDifficulty == QuestDifficulty.VeryHard &&
              inner.UiSounds[^1] == UiCue.Confirm,
            "Confirming Very Hard after unlocking must select it.");
        // The counter's own menu blocks F4 but must not hide or close the selector.
        bridge.CounterMenuOpen = true;
        bridge.PromptQueue.Enqueue(true);
        hud = StepTown();
        hud = StepTown();
        Check(hud is { Visible: true, ActiveDifficultySelect.FromQuestCounter: true },
            "The selector must open and stay open over the Quest Counter menu.");
        hud = StepTown(new HudCommand(0, HudAction.ConfirmDifficulty, (int)QuestDifficulty.VeryHard));
        Check(!hud.Visible && hud.ActiveDifficultySelect is null && hud.ActiveDifficulty == QuestDifficulty.VeryHard,
            "Confirming over the Quest Counter menu must work.");
        hud = StepTown(new HudCommand(0, HudAction.OpenMeta, 0));
        Check(!hud.Visible, "F4 must stay blocked while the Quest Counter menu is open.");
        bridge.PromptQueue.Enqueue(true);
        StepTown();
        bridge.Loading = true;
        hud = StepTown();
        Check(!hud.Visible && hud.ActiveDifficultySelect is null, "A stage load must close the selector.");
        bridge.CounterMenuOpen = bridge.Loading = false;
        bridge.PromptQueue.Enqueue(true);
        inner.InQuest = true;
        inner.InTown = false;
        for (int i = 0; i < 20; i++)
            hud = StepTown(showUi: false);
        Check(bridge.PromptQueue.Count == 0, "An unanswered prompt must be dropped once the quest starts.");
        Check(bridge.ModifierCalls.Contains((1.4f, 1.35f, 6)) &&
              hud.ActiveDifficulty == QuestDifficulty.VeryHard &&
              logs.Any(l => l.Contains("difficulty=VeryHard", StringComparison.Ordinal)),
            "Very Hard combat did not apply enemy modifiers or log the selected difficulty.");
        director.Release(bridge);
        Check(bridge.ModifierCalls.Count > 0 && bridge.ModifierCalls[^1] == (1f, 1f, 0),
            "Releasing the run scope must reset difficulty modifiers.");
    }

    // 7. Short-run victory on Very Hard records the clear, unlocks Insanity and exposes the scaled summary.
    using (var shortDir = new TestDirectory())
    {
        var seed = new MetaProfileStore(shortDir.Path, _ => { });
        Check(seed.TryRecordDifficultyClear(QuestDifficulty.Standard),
            "Could not seed a Standard clear for the short-run victory check.");
        var inner = new FakeBridge { InQuest = false, InTown = true, NaturalKills = false, HoldBosses = true, CanDamage = false };
        var bridge = new DifficultyTestBridge(inner);
        var logs = new List<string>();
        var director = new RunDirector(shortDir.Path, new SurvivorSettings(5, 24, 2, 1337, EnforceUnlocks: true), logs.Add);
        bridge.Advance();
        var hud = director.Tick(bridge, 0.1, new HudCommand(0, HudAction.OpenDifficultySelect, 0), true);
        Check(hud.ActiveDifficultySelect is { HighestUnlocked: 1, HighestCleared: 0, FromQuestCounter: false },
            "Short-run OpenDifficultySelect did not report the seeded unlock state.");
        bridge.Advance();
        hud = director.Tick(bridge, 0.1, new HudCommand(0, HudAction.ConfirmDifficulty, (int)QuestDifficulty.VeryHard), true);
        Check(hud.ActiveDifficultySelect is null && hud.ActiveDifficulty == QuestDifficulty.VeryHard,
            "Short-run confirm Very Hard failed.");
        inner.InQuest = true;
        inner.InTown = false;
        bool sawModifiers = false;
        HudState? victoryHud = null;
        for (int i = 0; i < 300; i++)
        {
            bridge.Advance();
            HudCommand? command = hud.Cards.Length > 0 ? new HudCommand(hud.OfferId, HudAction.Select, 0) : null;
            hud = director.Tick(bridge, 0.1, command, true);
            if (bridge.ModifierCalls.Contains((1.4f, 1.35f, 6))) sawModifiers = true;
            if (hud.VictorySummary is not null) { victoryHud = hud; break; }
        }
        Check(sawModifiers, "Very Hard short run never applied enemy damage/cooltime/token modifiers.");
        Check(victoryHud is not null && victoryHud.VictorySummary is { } summary &&
              summary.Difficulty == QuestDifficulty.VeryHard &&
              MathF.Abs(summary.RewardsMultiplier - 1.5f) < 1e-4f &&
              victoryHud.ActiveDifficulty == QuestDifficulty.VeryHard,
            "Victory summary did not report Very Hard difficulty and 1.5x rewards.");
        Check(bridge.ModifierCalls.Count > 0 && bridge.ModifierCalls[^1] == (1f, 1f, 0),
            "Victory finish must reset difficulty modifiers.");
        var saved = new MetaProfileStore(shortDir.Path, _ => { });
        Check(saved.HighestDifficultyUnlocked == 2 && saved.HighestDifficultyCleared == 1,
            $"Very Hard victory did not persist unlock (unlocked={saved.HighestDifficultyUnlocked}, cleared={saved.HighestDifficultyCleared}).");
        director.Release(bridge);
    }
}


static void HyperModeScheduleContractsAndFullRun()
{
    const System.Reflection.BindingFlags InstFlags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;

    // 1. Precomputed specs, constants, curve equality and merchant slot separation on all 4 Hyper difficulties.
    Check(HyperMode.Pace == 2 && HyperMode.RunDurationSeconds == 900 &&
          HyperMode.XpMultiplier == 2.0f && HyperMode.GoldMultiplier == 1.5f &&
          Math.Abs(HyperMode.ExpectedGoldFractionOfNormal - 0.75) < 1e-9 &&
          HyperMode.BossHpMultiplier == 1.00f && HyperMode.MobHpMultiplier == 1.00f &&
          HyperMode.EnemyDamageMultiplier == 1.15f &&
          HyperMode.EnemyCooldownRateMultiplier == 1.15f &&
          HyperMode.TimedChestIntervalSeconds == 45 && HyperMode.RareTreasureCooldownSeconds == 15 &&
          HyperMode.RareTreasureChanceMultiplier == 2 && HyperMode.RareTreasureMaxThresholdPer10000 == 150 &&
          HyperMode.FinaleSeconds == 45 && HyperMode.FinalVaultSecondsBeforeEnd == 30 &&
          HyperMode.BossQueueLifetimeSeconds == 75 && HyperMode.MerchantStaySeconds == 20,
        "HyperMode named constants drifted from the spec.");
    int[] expectedCycles = [75, 66, 60, 60];
    int[] expectedAnchors = [425, 374, 280, 160];
    int[] expectedPhase2 = [600, 480, 390, 300];
    int[] expectedEx = [1, 2, 2, 2];
    for (int i = 0; i < DifficultyCatalog.Count; i++)
    {
        var d = (QuestDifficulty)i;
        var n = DifficultyCatalog.Get(d);
        var h = DifficultyCatalog.Get(d, hyper: true);
        int c = expectedCycles[i];
        Check(ReferenceEquals(n, DifficultyCatalog.Get(d, hyper: false)) && !n.IsHyper && n.MerchantStaySeconds == 30 &&
              ReferenceEquals(h, DifficultyCatalog.Get(d, hyper: true)) && h.IsHyper && h.MerchantStaySeconds == 20,
            $"DifficultyCatalog caching / MerchantStaySeconds wrong for {d}.");
        Check(HyperMode.CycleSeconds(d) == c &&
              h.SierokarteIntervalSeconds == c && HyperMode.SierokarteOffsetSeconds(c) == 0 &&
              HyperMode.HistoriathOffsetSeconds(c) == c / 3 && HyperMode.RolanOffsetSeconds(c) == 2 * c / 3 &&
              h.HistoriathFirstSeconds == c + c / 3 && h.HistoriathIntervalSeconds == c &&
              h.RolanCadenceStartElapsedSeconds == c + 2 * c / 3 && h.RolanCadenceIntervalSeconds == c &&
              h.RolanAnchorElapsedSeconds == expectedAnchors[i] && h.RolanAnchorElapsedSeconds == HyperMode.RolanAnchorSeconds(d, n.RolanAnchorElapsedSeconds) &&
              h.RolanPhase2UnlockElapsedSeconds == expectedPhase2[i] &&
              h.SierokarteBonusVisits == n.SierokarteBonusVisits + 1 && h.HistoriathBonusVisits == n.HistoriathBonusVisits + 1 &&
              h.RolanMaxExPerVisit == expectedEx[i] && h.RolanMaxRollsPerVisit == n.RolanMaxRollsPerVisit &&
              Math.Abs(h.EnemyDamageMultiplier - n.EnemyDamageMultiplier * HyperMode.EnemyDamageMultiplier) < 1e-5f &&
              Math.Abs(h.EnemyCoolTimeRate - n.EnemyCoolTimeRate * 1.15f) < 1e-5f &&
              DifficultyCatalog.RolanPhase2UnlockTick(h, 900) == expectedPhase2[i] * 10L &&
              !DifficultyCatalog.IsRolanPhase2Unlocked(h, expectedPhase2[i] * 10 - 1, 900) &&
              DifficultyCatalog.IsRolanPhase2Unlocked(h, expectedPhase2[i] * 10, 900),
            $"Hyper merchant / Phase 2 spec values wrong on {d}.");
        Check(n.MerchantStaySeconds == 30 && n.SierokarteIntervalSeconds is 120 or 90 or 70 or 55 &&
              n.RolanMaxExPerVisit == expectedEx[i],
            $"Normal spec was modified by Hyper derivation on {d}.");

        // Candidate spawn seconds for each merchant in Hyper (strict superset of actual visits).
        var sieroSpawns = new List<int>();
        for (int s = c; s * 10 + 10 * RunDirector.TicksPerSecond < 900 * RunDirector.TicksPerSecond; s += c)
            sieroSpawns.Add(s);
        var histSpawns = new List<int>();
        for (int s = h.HistoriathFirstSeconds; s + 10 < 900; s += h.HistoriathIntervalSeconds)
            histSpawns.Add(s);
        var rolanSpawns = new List<int>();
        for (int s = 1; s + 10 < 900; s++)
            if (s == h.RolanAnchorElapsedSeconds || (s >= h.RolanCadenceStartElapsedSeconds && (s - h.RolanCadenceStartElapsedSeconds) % h.RolanCadenceIntervalSeconds == 0))
                rolanSpawns.Add(s);
        Check(rolanSpawns.Contains(h.RolanAnchorElapsedSeconds),
            $"Hyper Rolan guaranteed anchor {h.RolanAnchorElapsedSeconds} on {d} is not a scheduled visit.");
        var allSlots = new List<(int Merchant, int Start)>();
        foreach (int s in sieroSpawns) allSlots.Add((0, s));
        foreach (int s in histSpawns) allSlots.Add((1, s));
        foreach (int s in rolanSpawns) allSlots.Add((2, s));
        allSlots.Sort((a, b) => a.Start.CompareTo(b.Start));
        for (int a = 0; a < allSlots.Count; a++)
            for (int b = a + 1; b < allSlots.Count; b++)
                if (allSlots[b].Start >= allSlots[a].Start + h.MerchantStaySeconds) break;
                else
                    Check(false, $"Hyper merchant slot overlap on {d}: merchant {allSlots[a].Merchant} at {allSlots[a].Start}s overlaps merchant {allSlots[b].Merchant} at {allSlots[b].Start}s (stay {h.MerchantStaySeconds}s).");
    }

    // Curve equality f_hyper(t) == f_normal(2t) for mob target count, mob level and HP scale, plus normal pace-1 identity.
    int reqId = 0;
    var encNormal = new Encounters(new RunRandom(77), 300, 12, () => ++reqId, _ => { }, 1f, 1);
    var encHyper = new Encounters(new RunRandom(77), 300, 12, () => ++reqId, _ => { }, 1f, HyperMode.Pace);
    for (int t = 0; t <= 10800; t += 37)
    {
        Check(encHyper.TargetMobsAt(t) == encNormal.TargetMobsAt(t * HyperMode.Pace),
            $"Hyper TargetMobsAt curve mismatch at real tick {t}.");
        Check(Encounters.MobLevel(t * HyperMode.Pace) == Encounters.MobLevel(t * 2) &&
              Encounters.CustomHpScaleAt(t * HyperMode.Pace) == Encounters.CustomHpScaleAt(t * 2),
            $"Schedule-tick mob level / HP curve mismatch at real tick {t}.");
    }

    using var dir = new TestDirectory();
    var seedStore = new MetaProfileStore(dir.Path, _ => { });
    Check(seedStore.TryRecordDifficultyClear(QuestDifficulty.Standard), "Could not seed Standard clear for Hyper unlock checks.");
    Check(seedStore.TrySaveUnlockProgress(0, 0, 0, 0, 0, 0, 0, 0, 0L, new[] { UnlockCatalog.All.First(u => u.UnlocksEncounter == UnlockCatalog.EncounterRolan).Id }), "Could not seed Rolan encounter unlock for Hyper anchor check.");

    var inner = new FakeBridge { InQuest = false, InTown = true, NaturalKills = true, Attack = 50000 };
    var bridge = new DifficultyTestBridge(inner);
    var logs = new List<string>();
    // Very Hard requires unlock (seeded Standard clear grants Very Hard) and Hyper combines with it on the default 900 s duration.
    var director = new RunDirector(dir.Path, new SurvivorSettings(1800, 120, 12, 4242, UseNativeConfluxUi: false, EnforceUnlocks: true), logs.Add);
    HudState StepTown(HudCommand? command = null) => director.Tick(bridge, 0.1, command, upgradeUiAvailable: true);

    // 2. Confirm / Cancel semantics, default off, no Hyper unlock gate, locked difficulty still refused.
    bridge.Advance();
    var hud = StepTown(new HudCommand(0, HudAction.OpenDifficultySelect, 0));
    Check(hud.ActiveDifficultySelect is { HyperSelected: false } && !hud.HyperMode, "Hyper selector did not default off.");
    hud = StepTown(new HudCommand(0, HudAction.ConfirmDifficulty, (int)QuestDifficulty.Ultimate, Hyper: true));
    Check(hud.ActiveDifficultySelect is not null, "Hyper bypassed locked difficulty (Ultimate on a fresh profile).");
    hud = StepTown(new HudCommand(0, HudAction.CancelDifficulty, 0, Hyper: false));
    Check(hud.ActiveDifficultySelect is null, "CancelDifficulty with default Hyper=false failed to close selector.");
    hud = StepTown(new HudCommand(0, HudAction.OpenDifficultySelect, 0));
    Check(hud.ActiveDifficultySelect is { HyperSelected: false }, "Cancel must leave _selectedHyper unchanged.");
    hud = StepTown(new HudCommand(0, HudAction.ConfirmDifficulty, (int)QuestDifficulty.Standard, Hyper: true));
    Check(hud.ActiveDifficultySelect is null && hud.HyperMode && hud.ActiveDifficulty == QuestDifficulty.Standard &&
          logs.Any(l => l.Contains("difficulty selected: Standard hyper=True", StringComparison.Ordinal)),
        "Confirming Hyper Standard did not set selection or log hyper=True.");
    hud = StepTown(new HudCommand(0, HudAction.OpenDifficultySelect, 0));
    Check(hud.ActiveDifficultySelect is { HyperSelected: true }, "Selector did not reopen with prior Hyper selection.");
    hud = StepTown(new HudCommand(0, HudAction.CancelDifficulty, 0, Hyper: false));
    hud = StepTown(new HudCommand(0, HudAction.OpenDifficultySelect, 0));
    Check(hud.ActiveDifficultySelect is { HyperSelected: true }, "CancelDifficulty must leave _selectedHyper true.");
    hud = StepTown(new HudCommand(0, HudAction.CancelDifficulty, 0));

    // Use Standard for exact 2x XP / 1.5x gold multipliers and 425 s Rolan anchor.
    hud = StepTown(new HudCommand(0, HudAction.OpenDifficultySelect, 0));
    hud = StepTown(new HudCommand(0, HudAction.ConfirmDifficulty, (int)QuestDifficulty.Standard, Hyper: true));
    Check(hud.ActiveDifficulty == QuestDifficulty.Standard && hud.HyperMode, "Failed to select Standard Hyper.");

    // 3. Full 15:00 Hyper run.
    inner.InQuest = true;
    inner.InTown = false;
    bool sawStagingHud = false;
    bool sawBossCutIn = false;
    int lastCutInId = 0;
    var cutInIds = new List<int>();
    var bossQueueFirstSec = new Dictionary<int, int>();
    bool checkedMultipliers = false;
    HudState? victoryHud = null;
    for (int i = 0; i < 12000; i++)
    {
        bridge.Advance();
        HudCommand? command = hud.Cards.Length > 0 ? new HudCommand(hud.OfferId, HudAction.Select, 0) : null;
        if (hud.ActiveTreasure is { } tc) command = new HudCommand(tc.CeremonyId, HudAction.DismissTreasure, 0);
        hud = director.Tick(bridge, 0.1, command, upgradeUiAvailable: true);

        Check(!hud.Banner.Contains("BOSS APPROACHING", StringComparison.Ordinal),
            $"Old BOSS APPROACHING banner reappeared: {hud.Banner}");
        Check(hud.DurationSeconds == 900, $"Hyper HUD DurationSeconds={hud.DurationSeconds}, expected 900.");

        if (hud.VictorySummary is null)
        {
            Check(hud.BossIntervalSeconds == 120 && hud.MerchantStaySeconds == 20 && hud.HyperMode,
                $"Hyper HUD pacing fields wrong: BossInterval={hud.BossIntervalSeconds}, Stay={hud.MerchantStaySeconds}, Hyper={hud.HyperMode}.");
            if (hud.ActiveSeconds == 0) sawStagingHud = hud.BossIntervalSeconds == 120;
        }

        if (hud.BossCutIn is { } cut)
        {
            Check(cut.SlotCount == Encounters.BossSlotCount && cut.Slot is >= 1 && cut.Model != 0 && cut.Level > 0 &&
                  !string.IsNullOrWhiteSpace(cut.Name) &&
                  cut.Name == Encounters.BossName(cut.Model) &&
                  (cut.PartnerModel != 0 ? cut.PartnerName == Encounters.BossName(cut.PartnerModel) : cut.PartnerName is null),
                $"Invalid BossCutIn fields: {cut}");
            if (cut.Id != lastCutInId)
            {
                int arrivalsNow = inner.UiSounds.Count(s => s == UiCue.BossArrival);
                Check(cut.Id > lastCutInId && cut.Id == cutInIds.Count + 1 && arrivalsNow >= cutInIds.Count + 1,
                    $"BossCutIn Id did not increment by 1 or sound missing ({lastCutInId} -> {cut.Id}, sounds={arrivalsNow}).");
                lastCutInId = cut.Id;
                sawBossCutIn = true;
                cutInIds.Add(cut.Id);
            }
        }
        else if (sawBossCutIn && hud.VictorySummary is null)
        {
            Check(false, "BossCutIn was cleared before Finish.");
        }

        if (!checkedMultipliers && inner.Frame.CombatAllowed && hud.ActiveSeconds >= 1.0)
        {
            checkedMultipliers = true;
            float xpMult = (float)typeof(RunDirector).GetProperty("CurrentXpMultiplier", InstFlags)!.GetValue(director)!;
            float goldMult = (float)typeof(RunDirector).GetProperty("CurrentGoldMultiplier", InstFlags)!.GetValue(director)!;
            int xp40 = (int)typeof(RunDirector).GetMethod("ScaleRewardXp", InstFlags, null, [typeof(int)], null)!.Invoke(director, [40])!;
            int gold100 = (int)typeof(RunDirector).GetMethod("ScaleRewardGold", InstFlags, null, [typeof(int)], null)!.Invoke(director, [100])!;
            Check(Math.Abs(xpMult - 2.0f) < 1e-4f && Math.Abs(goldMult - 1.5f) < 1e-4f && xp40 == 80 && gold100 == 150,
                $"Hyper XP/gold multipliers wrong: xpMult={xpMult}, goldMult={goldMult}, xp40={xp40}, gold100={gold100}.");
        }

        if (hud.ActiveSeconds >= 897.0 && hud.VictorySummary is null)
            typeof(RunDirector).GetField("_gold", InstFlags)!.SetValue(director, 7000L);

        if (hud.VictorySummary is not null)
        {
            victoryHud = hud;
            break;
        }
    }

    Check(victoryHud is not null && victoryHud.Status == "Survived" && victoryHud.VictorySummary is { } vSummary &&
          vSummary.Hyper && vSummary.Difficulty == QuestDifficulty.Standard &&
          Math.Abs(victoryHud.ActiveSeconds - 900.0) < 1e-6 && victoryHud.DurationSeconds == 900 &&
          victoryHud.HyperMode && victoryHud.BossCutIn is null &&
          vSummary.TotalGold == 7000L && vSummary.Rank == "A",
        $"Full Hyper run did not end at 15:00 as Survived with Hyper summary / 0.75 gold grade (status={victoryHud?.Status}, active={victoryHud?.ActiveSeconds}, gold={victoryHud?.VictorySummary?.TotalGold}, rank={victoryHud?.VictorySummary?.Rank}).");
    Check(sawStagingHud && checkedMultipliers, "Did not verify Staging Hyper HUD or XP/gold multipliers.");
    string greeting = RunDirector.FormatRolanPrePhase2Greeting(600.0);
    Check(greeting == "Raise a passive at max level to EX. Substats and augments open in 10:00." &&
          !greeting.Contains("remains", StringComparison.Ordinal) && !greeting.Contains("open when", StringComparison.Ordinal) &&
          RunDirector.FormatRolanPrePhase2Greeting(65.2) == "Raise a passive at max level to EX. Substats and augments open in 1:06.",
        $"Rolan pre-Phase-2 greeting format wrong: {greeting}");
    Check(inner.QuestClockSyncs.Where(q => q.HasValue).All(q => q!.Value >= -0.01 && q!.Value <= 900.01) &&
          inner.QuestClockSyncs.Where(q => q.HasValue).Any(q => q!.Value > 890.0),
        "Hyper quest clock was not synced to the 900 s duration.");
    Check(logs.Any(l => l.Contains("run combat", StringComparison.Ordinal) && l.Contains("hyper=True", StringComparison.Ordinal)),
        "Combat start log missing hyper=True.");

    // 7 boss slots at 120 s real steps (120, 240, ..., 840 s).
    foreach (var line in logs)
    {
        var m = System.Text.RegularExpressions.Regex.Match(line, @"boss queued slot=(\d+)\b.*?active=(\d+)s");
        if (!m.Success) continue;
        int slot = int.Parse(m.Groups[1].Value);
        int sec = int.Parse(m.Groups[2].Value);
        if (!bossQueueFirstSec.ContainsKey(slot)) bossQueueFirstSec[slot] = sec;
    }
    for (int slot = 1; slot <= Encounters.BossSlotCount; slot++)
        Check(bossQueueFirstSec.TryGetValue(slot, out int sec) && sec == slot * 120,
            $"Hyper boss slot {slot} queued at {sec}s instead of {slot * 120}s.");
    Check(Encounters.BossSlotCount == 7, "Boss slot count changed from 7.");

    Check(sawBossCutIn && cutInIds.Count >= 2 && cutInIds[^1] >= 2 &&
          inner.UiSounds.Count(s => s == UiCue.BossArrival) >= cutInIds.Count,
        $"Expected multiple boss cut-ins with BossArrival sound in full run (got {cutInIds.Count}).");

    // Rolan guaranteed anchor at 425 s and merchant spawns separated by at least the 20 s stay.
    Check(logs.Any(l => l.Contains("rolan spawned active=425s anchor=True", StringComparison.Ordinal)),
        "Hyper Rolan guaranteed anchor visit at 425 s did not happen. Merchant logs: " +
        string.Join(" | ", logs.Where(l => l.Contains("rolan") || l.Contains("sierokarte") || l.Contains("historiath"))));
    var merchantSpawnTimes = new List<(string Npc, int Sec)>();
    foreach (var line in logs)
    {
        foreach (string npc in new[] { "sierokarte", "historiath", "rolan" })
        {
            string marker = $"{npc} spawned active=";
            int mi = line.IndexOf(marker, StringComparison.Ordinal);
            if (mi < 0) continue;
            string tail = line.Substring(mi + marker.Length);
            int end = tail.IndexOf('s');
            merchantSpawnTimes.Add((npc, int.Parse(tail.Substring(0, end))));
        }
    }
    for (int a = 0; a < merchantSpawnTimes.Count; a++)
        for (int b = a + 1; b < merchantSpawnTimes.Count; b++)
            if (merchantSpawnTimes[a].Npc != merchantSpawnTimes[b].Npc)
                Check(Math.Abs(merchantSpawnTimes[a].Sec - merchantSpawnTimes[b].Sec) >= 20,
                    $"Live Hyper merchant visits too close: {merchantSpawnTimes[a]} vs {merchantSpawnTimes[b]}.");

    // 4. Leave quest -> LeaveScope resets _runHyper; next run confirmed Hyper=false is 1800 s normal with 1x rewards.
    director.Release(bridge);
    inner.InQuest = false;
    inner.InTown = true;
    bridge.Advance();
    hud = director.Tick(bridge, 0.1, null, upgradeUiAvailable: true);
    Check(!((bool)typeof(RunDirector).GetField("_runHyper", InstFlags)!.GetValue(director)!) &&
          hud.BossCutIn is null && hud.DurationSeconds == 1800 && hud.HyperMode,
        "LeaveScope did not reset quest _runHyper / BossCutIn / duration (town HyperMode stays _selectedHyper).");

    using var normDir = new TestDirectory();
    var normGame = new FakeBridge { InQuest = true, InTown = false, NaturalKills = true, Attack = 50000 };
    var normDirector = new RunDirector(normDir.Path, new SurvivorSettings(1800, 120, 12, 99, UseNativeConfluxUi: false), _ => { });
    HudState normHud = Step(normDirector, normGame, new HudCommand(0, HudAction.ConfirmDifficulty, (int)QuestDifficulty.Standard, Hyper: true), showUi: false);
    Check(!normHud.HyperMode, "ConfirmDifficulty outside the open selector must not mutate run state.");
    normDirector.Release(normGame);
    var normInner = new FakeBridge { InQuest = false, InTown = true, NaturalKills = true, Attack = 50000 };
    var normBridge = new DifficultyTestBridge(normInner);
    var normDirector2 = new RunDirector(normDir.Path, new SurvivorSettings(1800, 120, 12, 99, UseNativeConfluxUi: false), _ => { });
    normBridge.Advance();
    normDirector2.Tick(normBridge, 0.1, new HudCommand(0, HudAction.OpenDifficultySelect, 0), true);
    normBridge.Advance();
    var selHud = normDirector2.Tick(normBridge, 0.1, new HudCommand(0, HudAction.ConfirmDifficulty, (int)QuestDifficulty.Standard, Hyper: false), true);
    Check(selHud.ActiveDifficultySelect is null && !selHud.HyperMode, "Confirming Hyper=false failed.");
    normInner.InQuest = true;
    normInner.InTown = false;
    bool sawNormalStaging = false;
    HudState? normalActiveHud = null;
    for (int i = 0; i < 600; i++)
    {
        normBridge.Advance();
        normalActiveHud = normDirector2.Tick(normBridge, 0.1, normalActiveHud is { Cards.Length: > 0 } ? new HudCommand(normalActiveHud.OfferId, HudAction.Select, 0) : null, true);
        if (normalActiveHud.ActiveSeconds == 0) sawNormalStaging |= normalActiveHud is { DurationSeconds: 1800, BossIntervalSeconds: 240, MerchantStaySeconds: 30, HyperMode: false };
        if (normalActiveHud.ActiveSeconds >= 1.0) break;
    }
    Check(sawNormalStaging && normalActiveHud is not null &&
          normalActiveHud is { DurationSeconds: 1800, BossIntervalSeconds: 240, MerchantStaySeconds: 30, HyperMode: false },
        "Next normal run did not restore 1800 s / 240 s boss slots / 30 s merchant stays.");
    float nXpMult = (float)typeof(RunDirector).GetProperty("CurrentXpMultiplier", InstFlags)!.GetValue(normDirector2)!;
    float nGoldMult = (float)typeof(RunDirector).GetProperty("CurrentGoldMultiplier", InstFlags)!.GetValue(normDirector2)!;
    int nXp37 = (int)typeof(RunDirector).GetMethod("ScaleRewardXp", InstFlags, null, [typeof(int)], null)!.Invoke(normDirector2, [37])!;
    Check(Math.Abs(nXpMult - 1f) < 1e-5f && Math.Abs(nGoldMult - 1f) < 1e-5f && nXp37 == 37,
        "Normal Standard XP/gold multipliers are not numerically 1x.");
    normDirector2.Release(normBridge);

    // 5. Hyper victory counts as a clear of the run difficulty (short Very Hard Hyper run on a Standard-cleared profile).
    using var vhDir = new TestDirectory();
    var vhSeed = new MetaProfileStore(vhDir.Path, _ => { });
    Check(vhSeed.TryRecordDifficultyClear(QuestDifficulty.Standard), "Seed Standard clear for VH Hyper failed.");
    var vhInner = new FakeBridge { InQuest = false, InTown = true, NaturalKills = true, Attack = 50000 };
    var vhBridge = new DifficultyTestBridge(vhInner);
    var vhDirector = new RunDirector(vhDir.Path, new SurvivorSettings(6, 60, 8, 77, UseNativeConfluxUi: false, EnforceUnlocks: true), _ => { });
    vhBridge.Advance();
    vhDirector.Tick(vhBridge, 0.1, new HudCommand(0, HudAction.OpenDifficultySelect, 0), true);
    vhBridge.Advance();
    var vhSel = vhDirector.Tick(vhBridge, 0.1, new HudCommand(0, HudAction.ConfirmDifficulty, (int)QuestDifficulty.VeryHard, Hyper: true), true);
    Check(vhSel.ActiveDifficulty == QuestDifficulty.VeryHard && vhSel.HyperMode, "VH Hyper select failed.");
    vhInner.InQuest = true;
    vhInner.InTown = false;
    HudState? vhVictory = null;
    for (int i = 0; i < 600; i++)
    {
        vhBridge.Advance();
        var h = vhDirector.Tick(vhBridge, 0.1, null, true);
        if (h.Cards.Length > 0)
            h = vhDirector.Tick(vhBridge, 0.1, new HudCommand(h.OfferId, HudAction.Select, 0), true);
        if (h.VictorySummary is not null) { vhVictory = h; break; }
    }
    Check(vhVictory is { Status: "Survived", DurationSeconds: 3, HyperMode: true, VictorySummary: { Hyper: true, Difficulty: QuestDifficulty.VeryHard } },
        $"Short Very Hard Hyper run did not Survive at half duration (got {vhVictory?.Status}, dur={vhVictory?.DurationSeconds}).");
    var vhSaved = new MetaProfileStore(vhDir.Path, _ => { });
    Check(vhSaved.HighestDifficultyCleared == 1 && vhSaved.HighestDifficultyUnlocked == 2,
        $"Hyper Very Hard victory did not record Very Hard clear (cleared={vhSaved.HighestDifficultyCleared}, unlocked={vhSaved.HighestDifficultyUnlocked}).");
    vhDirector.Release(vhBridge);
}

static void BossCutInStateLifecycleAndSandboxPublishing()
{
    using var dir = new TestDirectory();
    var game = new FakeBridge
    {
        InQuest = false, IsTraining = true, Ready = true, NaturalKills = false, HoldBosses = true, Attack = 8000,
        PlayerPosition = new Vector3(2f, 12.5f, 12f), TrainingDummyPosition = new Vector3(4f, 12.5f, 16f)
    };
    var director = new RunDirector(dir.Path, new SurvivorSettings(1800, 24, 12, 42), _ => { });
    HudState TickTrain(TrainingCommand? tc = null, HudCommand? hc = null)
    {
        game.Advance();
        try
        {
            return director.Tick(game, 0.1, hc, upgradeUiAvailable: true, trainingCommand: tc);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                $"TickTrain({tc?.Kind}) failed: paused={game.Paused}, combatAllowed={game.Frame.CombatAllowed}, " +
                $"blockCombat={game.BlockCombat}, permDef={game.PermanentDefeat}, tsActive={game.TrainingSandboxActive}", ex);
        }
    }

    var idle = TickTrain();
    Check(idle.BossCutIn is null, "Training sandbox idle HUD started with a BossCutIn.");
    var enabled = TickTrain(new TrainingCommand(TrainingCommandKind.Enable));
    Check(enabled.BossCutIn is null, "Freshly enabled sandbox had a BossCutIn.");
    for (int i = 0; i < 20 && game.Paused; i++)
        enabled = enabled.Cards.Length > 0
            ? TickTrain(hc: new HudCommand(enabled.OfferId, HudAction.Select, 0))
            : TickTrain();
    Check(!game.Paused && game.Frame.CombatAllowed && game.TrainingSandboxActive,
        $"Sandbox not ready for spawn: paused={game.Paused}, combatAllowed={game.Frame.CombatAllowed}, active={enabled.Sandbox?.Active}, tsActive={game.TrainingSandboxActive}, inQuest={game.InQuest}, isTraining={game.IsTraining}, ready={game.Ready}, blockCombat={game.BlockCombat}, permDef={game.PermanentDefeat}");
    int arrivalsBefore = game.UiSounds.Count(s => s == UiCue.BossArrival);
    var first = TickTrain(new TrainingCommand(TrainingCommandKind.SpawnBoss, 0x0500));
    Check(first.BossCutIn is { Id: 1, Model: 0x0500, PartnerModel: 0, PartnerName: null, Level: 200, SlotCount: 7 } &&
          first.BossCutIn.Name == Encounters.BossName(0x0500) &&
          game.UiSounds.Count(s => s == UiCue.BossArrival) == arrivalsBefore + 1 &&
          !first.Banner.Contains("BOSS APPROACHING", StringComparison.Ordinal),
        $"Sandbox SpawnBoss did not publish cut-in state + BossArrival sound (got {first.BossCutIn}).");
    for (int i = 0; i < 5; i++) first = TickTrain();
    Check(first.BossCutIn is { Id: 1, Model: 0x0500 }, "Sandbox BossCutIn did not persist for the session.");
    var second = TickTrain(new TrainingCommand(TrainingCommandKind.SpawnBoss, 0x1700));
    Check(second.BossCutIn is { Id: 2, Model: 0x1700 } && second.BossCutIn.Name == Encounters.BossName(0x1700),
        $"Second sandbox SpawnBoss did not increment cut-in Id (got {second.BossCutIn}).");
    director.Release(game);
}

static void TranscendentBlueIoExplosionTimingAndLimitFallback()
{
    // 1. Base form: no Logos Echo explosion.
    var baseGame = new FakeBridge { NaturalKills = false, HoldBosses = true, Attack = 1 };
    var basePos = baseGame.Frame.PlayerPosition + new Vector3(8f, 0f, 0f);
    baseGame.Spawn(1, 0x0500, basePos, 250, 1000f, out _);
    baseGame.Advance();
    Check(baseGame.Spawn(1, 0x0500, basePos, 250, 1000f, out var baseEnemy) == SpawnStatus.Spawned, "Base test enemy did not spawn.");
    LiveEnemy[] baseLive = [new(baseEnemy, basePos)];
    var baseSched = new SpellScheduler(8) { AutoCastEnabled = false };
    var baseProg = new Progression(new RunRandom(9), default);
    baseProg.SetSpellSandbox(UpgradeId.ProtoBahamut, 5, evolved: false);
    Check(baseSched.CastImmediate(baseGame, baseGame.Frame, baseProg, baseLive, UpgradeId.ProtoBahamut, tick: 1), "Base Proto Bahamut cast failed.");
    for (int t = 2; t <= 60; t++) baseSched.Cast(baseGame, baseGame.Frame, baseProg, baseLive, t);
    Check(baseGame.SpellEffects.All(e => e.Spell != MarkerKind.MasteryIoLogosEcho) &&
          baseGame.SpellEffects.Any(e => e.Spell == MarkerKind.ProtoBahamut) && baseSched.Hits == 10,
        "Base Proto Bahamut spawned Io Logos Echo or changed hit count.");

    // 2. Evolved form: exactly 1 Logos Echo at beam site, 1 tick before burst, burst radius, sound on, +0 damage.
    var evoGame = new FakeBridge { NaturalKills = false, HoldBosses = true, Attack = 1 };
    var evoPos = evoGame.Frame.PlayerPosition + new Vector3(8f, 0f, 0f);
    evoGame.Spawn(1, 0x0500, evoPos, 250, 1000f, out _);
    evoGame.Advance();
    Check(evoGame.Spawn(1, 0x0500, evoPos, 250, 1000f, out var evoEnemy) == SpawnStatus.Spawned, "Evolved test enemy did not spawn.");
    LiveEnemy[] evoLive = [new(evoEnemy, evoPos)];
    var evoSched = new SpellScheduler(8) { AutoCastEnabled = false };
    var evoProg = new Progression(new RunRandom(9), default);
    evoProg.SetSpellSandbox(UpgradeId.ProtoBahamut, 5, evolved: true);
    Check(evoSched.CastImmediate(evoGame, evoGame.Frame, evoProg, evoLive, UpgradeId.ProtoBahamut, tick: 50), "Evolved Proto Bahamut cast failed.");
    int beamIdx = evoGame.SpellEffects.FindIndex(e => e.Spell == MarkerKind.ProtoBahamutEvo);
    Check(beamIdx >= 0, "Evolved Proto Bahamut beam marker missing.");
    Vector3 beamPos = evoGame.EffectPositions[beamIdx];
    float beamRadius = evoGame.SpellEffects[beamIdx].Radius;
    int echoTick = -1, hitsAt82 = -1, hitsBefore83 = -1;
    for (int t = 51; t <= 95; t++)
    {
        int echoBefore = evoGame.SpellEffects.Count(e => e.Spell == MarkerKind.MasteryIoLogosEcho);
        evoSched.Cast(evoGame, evoGame.Frame, evoProg, evoLive, t);
        int echoAfter = evoGame.SpellEffects.Count(e => e.Spell == MarkerKind.MasteryIoLogosEcho);
        if (echoAfter != echoBefore)
        {
            Check(echoAfter - echoBefore == 1 && echoTick < 0, "More than one Logos Echo spawned for one cast.");
            echoTick = t;
        }
        if (t == 82) hitsAt82 = evoSched.Hits;
        if (t == 83) hitsBefore83 = hitsAt82;
    }
    int echoIndex = evoGame.SpellEffects.FindIndex(e => e.Spell == MarkerKind.MasteryIoLogosEcho);
    Check(echoIndex >= 0 && echoTick == 82,
        $"Logos Echo spawned at tick {echoTick} instead of one tick before the burst (82).");
    Check(evoGame.EffectPositions[echoIndex] == beamPos &&
          Math.Abs(evoGame.SpellEffects[echoIndex].Radius - beamRadius) < 1e-4f &&
          evoGame.SpellSounds.Any(s => s.Kind == MarkerKind.MasteryIoLogosEcho && s.Position == beamPos),
        "Logos Echo position, radius or sound did not match the beam site / burst.");
    Check(evoSched.Hits == 10 && hitsBefore83 == hitsAt82,
        $"Logos Echo added damage or burst did not land at tick 83 (total hits={evoSched.Hits}).");

    // 3. Effect limit reached: fails quietly, no echo visual, cast damage still resolves.
    var limGame = new FakeBridge { NaturalKills = false, HoldBosses = true, Attack = 1 };
    var limPos = limGame.Frame.PlayerPosition + new Vector3(8f, 0f, 0f);
    limGame.Spawn(1, 0x0500, limPos, 250, 1000f, out _);
    limGame.Advance();
    Check(limGame.Spawn(1, 0x0500, limPos, 250, 1000f, out var limEnemy) == SpawnStatus.Spawned, "Limit test enemy did not spawn.");
    LiveEnemy[] limLive = [new(limEnemy, limPos)];
    var limSched = new SpellScheduler(8) { AutoCastEnabled = false };
    var limProg = new Progression(new RunRandom(11), default);
    limProg.SetSpellSandbox(UpgradeId.ProtoBahamut, 5, evolved: true);
    limGame.EffectLimitReached = true;
    Check(limSched.CastImmediate(limGame, limGame.Frame, limProg, limLive, UpgradeId.ProtoBahamut, tick: 5), "Limit-cast failed to launch.");
    for (int t = 6; t <= 60; t++) limSched.Cast(limGame, limGame.Frame, limProg, limLive, t);
    Check(limGame.SpellEffects.Count == 0 && limGame.SpellSounds.Count == 0 && limSched.Hits == 10,
        $"Effect-limit Transcendent Blue did not fail quietly (effects={limGame.SpellEffects.Count}, hits={limSched.Hits}).");

    // 4. Native presentation contract: em8401 #9040 bank mapping, 38 skip frames at 12x, and bank preload target id.
    string modDllPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "bin", "Release", "net9.0", "gbfr.chaos.survivors.dll"));
    Check(File.Exists(modDllPath), "Built mod DLL missing for Logos Echo native mapping check.");
    var modAsm = System.Reflection.Assembly.LoadFrom(modDllPath);
    const System.Reflection.BindingFlags AnyStatic = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
    var nb = modAsm.GetType("ChaosSurvivors.NativeBridge", throwOnError: true)!;
    var mkType = modAsm.GetType("ChaosSurvivors.MarkerKind", throwOnError: true)!;
    object markerEnum = Enum.Parse(mkType, nameof(MarkerKind.MasteryIoLogosEcho));
    var mapMi = nb.GetMethod("TryMapMasterySkillVfx", AnyStatic)!;
    object?[] mapArgs = [markerEnum, 0u, 0, 0.0];
    bool mapped = (bool)mapMi.Invoke(null, mapArgs)!;
    Check(mapped && (uint)mapArgs[1]! == 0x28401u && (int)mapArgs[2]! == 9040, "MasteryIoLogosEcho native mapping is not em8401 #9040.");
    var profile = nb.GetMethod("MasteryVfxSpawnProfile", AnyStatic)!.Invoke(null, [markerEnum])!;
    int skip = (int)profile.GetType().GetProperty("SkipFrames")!.GetValue(profile)!;
    float rate = (float)nb.GetField("ChargeSkipPlaybackRate", AnyStatic)!.GetValue(null)!;
    uint preloadBank = (uint)nb.GetField("ProtoBahamutExplosionBankObjectId", AnyStatic)!.GetValue(null)!;
    Check(skip == 38 && Math.Abs(rate - 12f) < 1e-4f && preloadBank == 0x28401u,
        $"Logos Echo skip/bank constants wrong (skip={skip}, rate={rate}, preload=0x{preloadBank:x}).");
}

internal sealed class TestDirectory : IDisposable
{
    private static readonly string Output = System.IO.Path.GetFullPath(AppContext.BaseDirectory);
    private const string Prefix = "chaos-survivors-checks-";
    public string Path { get; } = Directory.CreateDirectory(
        System.IO.Path.Combine(Output, $"{Prefix}{Guid.NewGuid():N}")).FullName;

    public void Dispose()
    {
        string testPath = System.IO.Path.GetFullPath(Path);
        if (System.IO.Path.GetDirectoryName(testPath) == System.IO.Path.TrimEndingDirectorySeparator(Output) &&
            System.IO.Path.GetFileName(testPath).StartsWith(Prefix, StringComparison.Ordinal))
            Directory.Delete(testPath, recursive: true);
    }
}

internal sealed class DifficultyTestBridge : IGameBridge
{
    public FakeBridge Inner { get; }
    public Queue<bool> PromptQueue { get; } = new();
    public int CancelOrderedQuestCalls { get; private set; }
    public List<(float Damage, float CoolTimeRate, int ExtraMobAttackTokens)> ModifierCalls { get; } = new();

    public DifficultyTestBridge(FakeBridge inner) => Inner = inner;

    public void Advance() => Inner.Advance();

    public void SetDifficultyModifiers(float enemyDamageMultiplier, float enemyCoolTimeRate, int extraMobAttackTokens) =>
        ModifierCalls.Add((enemyDamageMultiplier, enemyCoolTimeRate, extraMobAttackTokens));

    public bool TryConsumeQuestCounterPrompt() => PromptQueue.Count > 0 && PromptQueue.Dequeue();

    public bool CancelOrderedQuest()
    {
        CancelOrderedQuestCalls++;
        return true;
    }

    /// <summary>The game's Quest Counter menu: town menus are blocked, picking a difficulty is not.</summary>
    public bool CounterMenuOpen { get; set; }
    public bool Loading { get; set; }
    public GameFrame Frame => CounterMenuOpen || Loading
        ? Inner.Frame with { CanOpenMeta = false, CanPickDifficulty = !Loading } : Inner.Frame;
    public bool CanPause => Inner.CanPause;
    public bool CanDamage => Inner.CanDamage;
    public bool CanUseNativeConfluxUi => Inner.CanUseNativeConfluxUi;
    public bool HasPhysicalTreasureChests => Inner.HasPhysicalTreasureChests;
    public bool HasPhysicalXpShards => Inner.HasPhysicalXpShards;
    public bool HasPhysicalSierokarte => Inner.HasPhysicalSierokarte;
    public bool HasPhysicalHistoriath => Inner.HasPhysicalHistoriath;
    public bool HasPhysicalRolan => Inner.HasPhysicalRolan;
    public bool SupportsNativePlayerStatuses => Inner.SupportsNativePlayerStatuses;
    public string? GameDirectory => Inner.GameDirectory;
    public bool StageBgmReady => Inner.StageBgmReady;

    public SpawnStatus Spawn(int requestId, int modelId, Vector3 position, int level, float healthScale, out ActorKey actor) =>
        Inner.Spawn(requestId, modelId, position, level, healthScale, out actor);
    public void CancelSpawn(int requestId) => Inner.CancelSpawn(requestId);
    public bool TryRead(ActorKey actor, out ActorSample sample) => Inner.TryRead(actor, out sample);
    public void Retire(ActorKey actor) => Inner.Retire(actor);
    public bool SetUpgradePause(bool paused) => Inner.SetUpgradePause(paused);
    public bool Damage(ActorKey actor, int amount, out int dealt, out bool nativeNumber) =>
        Inner.Damage(actor, amount, out dealt, out nativeNumber);
    public void AddGatekeeperExposure(ActorKey actor) => Inner.AddGatekeeperExposure(actor);
    public void AddEnemyVulnerability(ActorKey actor, int sourceId, int percentPerStack, int maxStacks, float durationSeconds, float icdSeconds) =>
        Inner.AddEnemyVulnerability(actor, sourceId, percentPerStack, maxStacks, durationSeconds, icdSeconds);
    public void ApplyStatus(ActorKey actor, int statusId, float seconds) => Inner.ApplyStatus(actor, statusId, seconds);
    public void ApplyPartyStatus(int partySlot, NativePlayerStatusKind status, float durationSeconds, float value = 0f) =>
        Inner.ApplyPartyStatus(partySlot, status, durationSeconds, value);
    public void ClearPartyStatus(int partySlot, NativePlayerStatusKind status) => Inner.ClearPartyStatus(partySlot, status);
    public void ApplyPartyUniqueStatus(int partySlot, int statusId, float durationSeconds, int stacks, int maxStacks, bool isStackable, float value = 0f) =>
        Inner.ApplyPartyUniqueStatus(partySlot, statusId, durationSeconds, stacks, maxStacks, isStackable, value);
    public void ClearPartyUniqueStatus(int partySlot, int statusId) => Inner.ClearPartyUniqueStatus(partySlot, statusId);
    public SpellVisualTicket SpawnSpellEffect(MarkerKind spell, Vector3 position, float radius, float attackRate, int level, bool playSound = true) =>
        Inner.SpawnSpellEffect(spell, position, radius, attackRate, level, playSound);
    public SpellVisualTicket SpawnSpellEffectFacing(MarkerKind spell, Vector3 position, float yawRadians, float radius, int level, bool playSound = true) =>
        ((IGameBridge)Inner).SpawnSpellEffectFacing(spell, position, yawRadians, radius, level, playSound);
    public SpellVisualTicket SpawnSpellProjectile(MarkerKind spell, Vector3 origin, Vector3 direction, float speed, float travelSeconds, bool playSound = true) =>
        ((IGameBridge)Inner).SpawnSpellProjectile(spell, origin, direction, speed, travelSeconds, playSound);
    public int SpawnTreasureChest(Vector3 position) => Inner.SpawnTreasureChest(position);
    public bool TryGetTreasureChestPosition(int chestId, out Vector3 position) =>
        Inner.TryGetTreasureChestPosition(chestId, out position);
    public TreasureChestVisualState GetTreasureChestState(int chestId) => Inner.GetTreasureChestState(chestId);
    public bool OpenTreasureChest(int chestId) => Inner.OpenTreasureChest(chestId);
    public void RetireTreasureChest(int chestId) => Inner.RetireTreasureChest(chestId);
    public int SpawnXpShard(Vector3 position, int experience) => Inner.SpawnXpShard(position, experience);
    public void UpdateXpShard(int shardId, Vector3 position, int experience) => Inner.UpdateXpShard(shardId, position, experience);
    public bool IsXpShardReady(int shardId) => Inner.IsXpShardReady(shardId);
    public void RetireXpShard(int shardId) => Inner.RetireXpShard(shardId);
    public int SpawnSierokarte(Vector3 position) => Inner.SpawnSierokarte(position);
    public bool TryGetSierokartePosition(int merchantId, out Vector3 position) =>
        Inner.TryGetSierokartePosition(merchantId, out position);
    public bool IsSierokarteReady(int merchantId) => Inner.IsSierokarteReady(merchantId);
    public void RetireSierokarte(int merchantId) => Inner.RetireSierokarte(merchantId);
    public int SpawnHistoriath(Vector3 position) => Inner.SpawnHistoriath(position);
    public bool TryGetHistoriathPosition(int merchantId, out Vector3 position) =>
        Inner.TryGetHistoriathPosition(merchantId, out position);
    public bool IsHistoriathReady(int merchantId) => Inner.IsHistoriathReady(merchantId);
    public void RetireHistoriath(int merchantId) => Inner.RetireHistoriath(merchantId);
    public int SpawnRolan(Vector3 position) => Inner.SpawnRolan(position);
    public bool TryGetRolanPosition(int beaconId, out Vector3 position) => Inner.TryGetRolanPosition(beaconId, out position);
    public bool IsRolanReady(int beaconId) => Inner.IsRolanReady(beaconId);
    public void RetireRolan(int beaconId) => Inner.RetireRolan(beaconId);
    public int SpawnWagerAltar(Vector3 position) => Inner.SpawnWagerAltar(position);
    public void RetireWagerAltar(int altarId) => Inner.RetireWagerAltar(altarId);
    public bool TryGrantGreenPotion(int count = 1) => Inner.TryGrantGreenPotion(count);
    public long GetNativeRupies() => Inner.GetNativeRupies();
    public bool TrySpendNativeRupies(long cost) => Inner.TrySpendNativeRupies(cost);
    public bool TryGrantNativeRupies(int amount, out long newBalance) => Inner.TryGrantNativeRupies(amount, out newBalance);
    public long GetNativeMsp() => Inner.GetNativeMsp();
    public bool TrySpendNativeMsp(long cost) => Inner.TrySpendNativeMsp(cost);
    public bool TryGrantNativeMsp(int amount, out long newBalance) => Inner.TryGrantNativeMsp(amount, out newBalance);
    public bool TryGetNativeItemStock(uint itemId, out int owned, out int maxCount) =>
        Inner.TryGetNativeItemStock(itemId, out owned, out maxCount);
    public bool TryGrantNativeItem(uint itemId, int quantity, out int newOwned, out int maxCount) =>
        Inner.TryGrantNativeItem(itemId, quantity, out newOwned, out maxCount);
    public bool TrySpendNativeItem(uint itemId, int quantity, out int newOwned) =>
        Inner.TrySpendNativeItem(itemId, quantity, out newOwned);
    public bool HealPartyMember(int partySlot, float maxHpFraction) => Inner.HealPartyMember(partySlot, maxHpFraction);
    public void AddSummonGaugeFraction(float stockFraction) => Inner.AddSummonGaugeFraction(stockFraction);
    public int DrainCombatEvents(Span<CombatEvent> buffer) => Inner.DrainCombatEvents(buffer);
    public void SyncPartyMemberMods(ReadOnlySpan<PartyMemberRuntimeMods> mods, int currentTick) =>
        Inner.SyncPartyMemberMods(mods, currentTick);
    public void BindRolanDefense(RolanDefenseLedger defense) => Inner.BindRolanDefense(defense);
    public bool TryConsumeTweyenMultilockCast(int partySlot) => Inner.TryConsumeTweyenMultilockCast(partySlot);
    public bool TryConsumeIoMaxChargeHit(int partySlot) => Inner.TryConsumeIoMaxChargeHit(partySlot);
    public int DrainBulwarkGuardProcs(Span<int> partySlots) => Inner.DrainBulwarkGuardProcs(partySlots);
    public bool SetTrainingSandboxActive(bool active) => Inner.SetTrainingSandboxActive(active);
    public void SetTrainingCameraZoom(bool enabled) => Inner.SetTrainingCameraZoom(enabled);
    public bool TryGetTrainingDummy(out ActorKey key, out Vector3 position) => Inner.TryGetTrainingDummy(out key, out position);
    public void InjectSandboxCombatEvent(int partySlot, CombatEventKind kind, bool isCrit, uint attackFlags = 0) =>
        Inner.InjectSandboxCombatEvent(partySlot, kind, isCrit, attackFlags);
    public bool SetPartyMemberHpFraction(int partySlot, float fraction) => Inner.SetPartyMemberHpFraction(partySlot, fraction);
    public void ApplyPartyPassives(PartyPassiveStats stats, double dtSeconds) => Inner.ApplyPartyPassives(stats, dtSeconds);
    public void PlayUiSound(string soundName) => Inner.PlayUiSound(soundName);
    public void SetStageBgmOverride(string? eventName) => Inner.SetStageBgmOverride(eventName);
    public bool PlayStageBgm(string eventName) => Inner.PlayStageBgm(eventName);
    public void RestoreTownBgm() => Inner.RestoreTownBgm();
    public bool TryOpenNativeConfluxOffer(int offerId, UpgradeCard[] cards, int rerolls) =>
        Inner.TryOpenNativeConfluxOffer(offerId, cards, rerolls);
    public bool TryPollNativeConfluxCommand(out HudCommand command) => Inner.TryPollNativeConfluxCommand(out command);
    public void CloseNativeConfluxOffer() => Inner.CloseNativeConfluxOffer();
    public bool TryClear() => Inner.TryClear();
    public bool TryProject(Vector3 position, out Vector2 normalized) => Inner.TryProject(position, out normalized);
    public void SyncQuestClock(double? remainingSeconds) => Inner.SyncQuestClock(remainingSeconds);
}
