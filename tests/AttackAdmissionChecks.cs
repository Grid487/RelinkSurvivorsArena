using ChaosSurvivors;

internal static class AttackAdmissionChecks
{
    private static FakeBridge Practice()
    {
        var game = new FakeBridge { InQuest = false, IsTraining = true, NaturalKills = false };
        game.TrainingDummyPosition = game.PlayerPosition + System.Numerics.Vector3.UnitX;
        Require(game.SetTrainingSandboxActive(true), "Practice did not start.");
        return game;
    }

    private static void Require(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }

    public static void QueuePressure()
    {
        // Hold one game tick and use the real F5 cooldown-reset API to fill each pending list.
        foreach (var (rune, kind, limit) in new[]
        {
            (RuneId.PrimalEcho, CombatEventKind.SbaHit, 24),
            (RuneId.AegisPulse, CombatEventKind.Damaged, 24),
            (RuneId.AstralOverdrive, CombatEventKind.Hit, 24),
            (RuneId.TempestSurge, CombatEventKind.SkillHit, 12),
            (RuneId.ChainLightning, CombatEventKind.Hit, 8)
        })
        {
            var game = Practice();
            var runes = new RuneLoadout();
            var progression = new Progression(new RunRandom(17), default);
            runes.SetRuneStarsSandbox(0, rune, 5);
            LiveEnemy[] live = [new(game.TrainingDummyKey, game.TrainingDummyPosition)];
            var hit = new CombatEvent(0, kind, game.PlayerPosition, game.TrainingDummyPosition, 10);
            var events = Enumerable.Repeat(hit, 40).ToArray();
            void Feed(int tick) => runes.ProcessCombatEvents(game, game.Frame, progression, live, [], events, tick, _ => { });
            for (int i = 1; i <= limit; i++)
            {
                runes.ResetAllCooldowns();
                Feed(1);
                Require(runes.TotalProcs == i && game.SpellEffects.Count == i, $"Failed to fill {rune} queue at {i}.");
            }
            runes.ResetAllCooldowns();
            float gauge = game.SummonGaugeBonusAdded;
            int heals = game.PartyHeals.Count;
            Feed(1);
            var view = runes.BuildPartyViews(game.Frame, 1)[0].Runes.Single();
            Require(game.SpellEffects.Count == limit && runes.TotalProcs == limit && view.ProcCount == limit &&
                view.CooldownRemaining == 0 && game.SummonGaugeBonusAdded == gauge && game.PartyHeals.Count == heals,
                $"{rune}: rejected attack spent a cooldown, proc, or free secondary effect.");
            Feed(26);
            Require(runes.TotalProcs == limit + 1 && game.SpellEffects.Count == limit + 1 && game.TrainingDummyDamageCount > 0,
                $"{rune}: next eligible event did not retry once space became available.");
        }
    }

    public static void CastNow()
    {
        var game = Practice();
        var pg = new Progression(new RunRandom(17), default);
        var spells = new SpellScheduler(4) { AutoCastEnabled = false, ForceMulticast = true };
        LiveEnemy[] Targets() => [new(game.TrainingDummyKey, game.TrainingDummyPosition)];
        game.TrainingDummyPosition = game.PlayerPosition + System.Numerics.Vector3.UnitX * 10;
        // Lapide is in range, Whirlwind is not. Never claim a manual cast based on other ready spells.
        Require(!spells.CastImmediate(game, game.Frame, pg, Targets(), UpgradeId.Whirlwind, 1)
            && !spells.AutoCastEnabled && spells.Casts == 0 && pg.Rank(UpgradeId.Whirlwind) == 0 && game.SpellEffects.Count == 0,
            "F5 CAST falsely reported success or fired a different spell.");
        game.TrainingDummyPosition = game.PlayerPosition + System.Numerics.Vector3.UnitX;
        for (int i = 0; i < Progression.MaxAttackSlots; i++)
            pg.SetSpellSandbox((UpgradeId)i, 1, false);
        Require(spells.CastImmediate(game, game.Frame, pg, Targets(), UpgradeId.Skyfall, 2)
            && game.SpellEffects.Single().Spell == MarkerKind.Skyfall && pg.Rank(UpgradeId.Skyfall) == 1,
            "F5 should still exercise a seventh spell without firing any of the six equipped spells.");
        float cd = spells.AttackSlotSummaries(pg, 6).Last().CooldownRemaining;
        Require(cd > 0 && !spells.CastImmediate(game, game.Frame, pg, [], UpgradeId.Skyfall, 6)
            && spells.AttackSlotSummaries(pg, 6).Last().CooldownRemaining == cd,
            "A rejected manual cast wiped the prior cooldown.");
        LiveEnemy[] stale = [new(new ActorKey(0x2700, 2), game.TrainingDummyPosition)];
        Require(!spells.CastImmediate(game, game.Frame, pg, stale, UpgradeId.Whirlwind, 6)
            && game.SpellEffects.Count == 1 && !spells.AutoCastEnabled,
            "A stale cached position allowed a self-centered attack without a live actor.");
        spells.Cast(game, game.Frame, pg, Targets(), 6);
        Require(spells.Multicasts == 1 && game.SpellEffects.Count == 2 && game.SpellEffects.All(e => e.Spell == MarkerKind.Skyfall),
            "An F5 command drained or misdirected the pending echo.");
    }

    public static void PlacementLifetime()
    {
        int loads = 0, creates = 0;
        var released = new List<nint>();
        bool ready = false;
        void Create(PendingEffect item, ref nint owned)
        {
            creates++;
            if (item.Spell == MarkerKind.Lapide) return; // declined before consuming the handle
            owned = 0; // native handoff; the queue must not release this again
            item.Ticket.State = SpellVisualState.Started;
        }
        var queue = new EffectPlacement(() => ++loads, _ => ready, _ => false, Create, released.Add, _ => { });
        var now = System.Diagnostics.Stopwatch.Frequency;
        SpellVisualTicket Enqueue(MarkerKind marker)
        {
            var ticket = new SpellVisualTicket();
            queue.Enqueue(new PendingEffect(marker, default, 1, 1, 1, now, false, ticket));
            return ticket;
        }
        var canceled = Enqueue(MarkerKind.Lapide);
        queue.Pump(1, now);
        queue.Pump(1, now + 1);
        Require(loads == 1 && creates == 0 && queue.Count == 1, "Cold anchor repeatedly loaded or used too early.");
        canceled.State = SpellVisualState.Unavailable;
        ready = true;
        queue.Pump(0, now + 2);
        Require(released.SequenceEqual([1]) && queue.Count == 0 && creates == 0, "Canceled effect leaked or fired late.");
        var declined = Enqueue(MarkerKind.Lapide);
        var accepted = Enqueue(MarkerKind.RuneChainLightning);
        queue.Pump(1, now);
        Require(declined.State == SpellVisualState.Unavailable && accepted.State == SpellVisualState.Pending && creates == 1,
            "Declined creation was replayed or exceeded the placement budget.");
        queue.ShiftTimers(now * 2);
        queue.Pump(1, now * 3);
        queue.Pump(1, now * 3 + 1);
        Require(accepted.State == SpellVisualState.Started && creates == 2 && released.SequenceEqual([1, 2]),
            "Pause canceled a live effect, accepted twice, or released a consumed input.");
        ready = false;
        var expired = Enqueue(MarkerKind.Lapide);
        queue.Pump(1, now);
        queue.Pump(0, now * 2 + 1);
        var stopped = Enqueue(MarkerKind.Lapide);
        queue.Pump(1, now);
        queue.Clear();
        queue.Clear();
        Require(creates == 2 && released.SequenceEqual([1, 2, 4, 5]) && queue.Count == 0 &&
            expired.State == SpellVisualState.Unavailable && stopped.State == SpellVisualState.Unavailable,
            "Expiry or teardown failed to cancel once and release outstanding ownership.");
    }

    public static void TrainingDispatch()
    {
        using var dir = new TestDirectory();
        var game = new FakeBridge { InQuest = false, IsTraining = true, HasTrainingDummy = false,
            Ready = true, NaturalKills = false, DelayVisualStart = true, Attack = 8000 };
        game.TrainingDummyPosition = game.PlayerPosition + System.Numerics.Vector3.UnitX;
        var director = new RunDirector(dir.Path, new SurvivorSettings(1800, 300, 12, 77), _ => { });
        int forwarded = 0;
        long clock = 0;
        bool swordBankCold = true, anchorCold = true;
        var launches = new List<MarkerKind>();
        void Create(PendingEffect item, ref nint owned)
        {
            Require(!anchorCold && owned != 0, "Started an unloaded anchor.");
            owned = 0;
            launches.Add(item.Spell);
            item.Ticket.State = SpellVisualState.Started;
        }
        var queue = new EffectPlacement(() => 1, _ => !anchorCold, e => swordBankCold && e.Spell == MarkerKind.Lapide,
            Create, _ => throw new InvalidOperationException("Double release."), _ => { });
        HudState Step(TrainingCommand? command = null)
        {
            clock += System.Diagnostics.Stopwatch.Frequency / 10;
            game.Advance();
            var hud = director.Tick(game, 0.1, null, upgradeUiAvailable: true, trainingCommand: command);
            // Use the actual scheduler tickets, not a second independent simulation of cooldowns.
            while (forwarded < game.VisualTickets.Count)
            {
                int i = forwarded++;
                var e = game.SpellEffects[i];
                queue.Enqueue(new PendingEffect(e.Spell, game.EffectPositions[i], e.Radius, e.AttackRate, e.Level,
                    clock, true, game.VisualTickets[i]));
            }
            queue.Pump(4, clock);
            return hud;
        }
        Step();
        Step(new(TrainingCommandKind.Enable));
        Step(new(TrainingCommandKind.ToggleAutoCast));
        game.HasTrainingDummy = true;
        Step(new(TrainingCommandKind.SetRuneStars, 0, (int)RuneId.ExplosiveCounter, 5));
        Step(new(TrainingCommandKind.CastSpellNow, (int)UpgradeId.Lapide));
        for (int i = 0; i < 40; i++) game.InjectSandboxCombatEvent(0, CombatEventKind.Damaged, false);
        var hud = Step();
        Require(hud.Sandbox!.TotalRuneProcs == 1 && queue.Count == 2 && launches.Count == 0 && game.DamageCalls == 0,
            $"Training queued {queue.Count} attacks, {hud.Sandbox.TotalRuneProcs} counters, damage {game.DamageCalls}.");
        anchorCold = false;
        Step();
        Require(launches.SequenceEqual([MarkerKind.RuneExplosiveCounter]), "Cold sword bank delayed an independent counter.");
        swordBankCold = false;
        Step();
        for (int i = 0; i < 25; i++) Step();
        Require(launches.SequenceEqual([MarkerKind.RuneExplosiveCounter, MarkerKind.Lapide]) &&
            queue.Count == 0 && game.TrainingDummyDamageCount == 3 && game.DamageAmounts.All(amount => amount > 0),
            $"Expected a blast and both sword impacts, got {game.TrainingDummyDamageCount} hits.");
        Step(new(TrainingCommandKind.Disable));
        Require(!game.TrainingSandboxActive, "Sandbox did not release its session.");
    }

    public static void Proximity()
    {
        var game = Practice();
        var pg = new Progression(new RunRandom(17), default);
        var runes = new RuneLoadout();
        runes.SetRuneStarsSandbox(0, RuneId.GlacialNova, 5);
        var cached = game.TrainingDummyPosition;
        void Step(ActorKey key, int tick) => runes.ProcessCombatEvents(game, game.Frame, pg, [new(key, cached)], [], [], tick, _ => { });
        Step(new ActorKey(0x2700, 2), 1);
        game.TrainingDummyPosition = cached + System.Numerics.Vector3.UnitX * 12;
        Step(game.TrainingDummyKey, 2);
        Require(runes.TotalProcs == 0 && game.SpellEffects.Count == 0, "Glacial Nova spent a cooldown on a stale position.");
        game.TrainingDummyPosition = cached;
        Step(game.TrainingDummyKey, 3);
        Require(runes.TotalProcs == 1 && game.SpellEffects.Single().Spell == MarkerKind.RuneGlacialNova,
            "Proximity did not fire on the next valid target.");
    }

    public static void RejectedImpact()
    {
        foreach (bool vanished in new[] { true, false })
        {
            var game = Practice();
            var progression = new Progression(new RunRandom(17), default);
            var spells = new SpellScheduler(4) { AutoCastEnabled = false };
            var runes = new RuneLoadout();
            runes.SetRuneStarsSandbox(0, RuneId.ChainLightning, 5);
            LiveEnemy[] live = [new(game.TrainingDummyKey, game.TrainingDummyPosition)];
            var hit = new CombatEvent(0, CombatEventKind.Hit, game.PlayerPosition, game.TrainingDummyPosition, 10);
            Require(spells.CastImmediate(game, game.Frame, progression, live, UpgradeId.Lapide, 1), "Admission failed.");
            runes.ProcessCombatEvents(game, game.Frame, progression, live, [], Enumerable.Repeat(hit, 40).ToArray(), 1, _ => { });
            game.HasTrainingDummy = !vanished;
            game.RefuseDamage = !vanished;
            for (int tick = 2; tick <= 32; tick++)
            {
                spells.Cast(game, game.Frame, progression, live, tick);
                runes.ProcessCombatEvents(game, game.Frame, progression, live, [], [], tick, _ => { });
            }
            Require(game.VisualTickets.Count == 2 && spells.Casts == 1 && runes.TotalProcs == 1 &&
                spells.Hits == 0 && game.DamageCalls == 0 && game.StatusCalls.Count == 0 &&
                game.RefusedDamageCalls == (vanished ? 0 : 3),
                $"Late target loss/refusal duplicated an impact or invented damage: {vanished}, attempts={game.RefusedDamageCalls}.");
        }
    }

    public static void Delivery()
    {
        foreach (var result in new[] { SpellVisualState.Started, SpellVisualState.Unavailable, SpellVisualState.Pending })
        {
            var game = Practice();
            game.DelayVisualStart = true;
            var runes = new RuneLoadout();
            runes.SetRuneStarsSandbox(0, RuneId.ChainLightning, 5);
            var progression = new Progression(new RunRandom(17), default);
            var spells = new SpellScheduler(4);
            LiveEnemy[] live = [new(game.TrainingDummyKey, game.TrainingDummyPosition)];
            LiveEnemy[] stale = [new(new ActorKey(0x2700, 2), game.TrainingDummyPosition)];
            var hit = new CombatEvent(0, CombatEventKind.Hit, game.PlayerPosition, game.TrainingDummyPosition, 10);
            var events = Enumerable.Repeat(hit, 40).ToArray();
            void Step(int tick, LiveEnemy[] targets, CombatEvent[] batch)
            {
                spells.Cast(game, game.Frame, progression, targets, tick);
                runes.ProcessCombatEvents(game, game.Frame, progression, targets, [], batch, tick, _ => { });
            }
            Step(1, stale, events);
            Require(game.VisualTickets.Count == 0 && runes.TotalProcs == 0 && spells.Casts == 0,
                "Stale actor generation should not consume either attack.");
            Step(2, live, events);
            Step(2, live, events);
            Require(game.VisualTickets.Count == 2 && runes.TotalProcs == 1 && spells.Casts == 1 && game.DamageCalls == 0,
                "Repeated same-tick callbacks must deliver only one intent per cooldown.");
            foreach (var ticket in game.VisualTickets) ticket.State = result;
            for (int tick = 3; tick <= 32; ++tick)
                Step(tick, live, []);
            Require(game.TrainingDummyDamageCount == 3 && game.DamageAmounts.All(n => n > 0) &&
                spells.Hits == 2 && spells.Refused == 0 && game.VisualTickets.All(t => t.State != SpellVisualState.Pending),
                $"Expected two Lapide hits and one Chain Lightning hit even with {result} presentation.");
        }
    }
}