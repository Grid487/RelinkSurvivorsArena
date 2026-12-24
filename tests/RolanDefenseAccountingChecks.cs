using ChaosSurvivors;

internal static class RolanDefenseAccountingChecks
{
    public static void Run()
    {
        foreach (int hits in new[] { 31, 32, 33, 64, 65, 96 })
        {
            var (state, game, progression) = Make(100);
            for (int i = 0; i < hits; i++) Equal(0, game.SimulateIncomingDamage(0, 1), "shielded hit");
            Tick(state, game, progression, 11);
            Equal(100 - hits, state.GetShieldHp(0), $"remaining after {hits} shield hits");
            Equal(1, game.SimulateIncomingDamage(0, 101 - hits), "exact spill after publication");
            Tick(state, game, progression, 12);
            Equal(0, state.GetShieldHp(0), "feedback must not debit twice");
        }
        foreach (int hits in new[] { 31, 32, 64, 65, 96 })
        {
            var (state, game, progression) = Make(hits, vitality: true);
            for (int i = 0; i < hits; i++) game.SimulateIncomingDamage(0, 1);
            Equal(0, game.SimulateIncomingDamage(0, 2000), "first lethal hit");
            Equal(2000, game.SimulateIncomingDamage(0, 2000), "no repeat before poll");
            Tick(state, game, progression, 11);
            Equal(1, state.SecondWindsTriggered, $"save behind {hits} shield hits");
            Equal(2000, game.SimulateIncomingDamage(0, 2000), "no repeat after publication");
            var mods = new PartyMemberRuntimeMods[1];
            state.PopulateMemberMods(mods, progression, 0, 11);
            if (mods[0].IncomingDamageReductionFraction != RolanCatalog.SecondWindDrFraction)
                throw new InvalidOperationException("Second Wind DR must survive the feedback backlog.");
            Tick(state, game, progression, 910);
            Equal(2000, game.SimulateIncomingDamage(0, 2000), "last tick before ICD");
            Tick(state, game, progression, 911);
            Equal(0, game.SimulateIncomingDamage(0, 2000), "rearm at the original 90s ICD");
            Tick(state, game, progression, 912);
            Equal(2, state.SecondWindsTriggered, "one credit per legal save");
        }

        // A grant between damage and the next director tick uses the actual balance, even at cap.
        var (s, f, p) = Make(500);
        Equal(0, f.SimulateIncomingDamage(0, 70), "absorb before capped grant");
        Equal(70, s.GrantShieldFraction(0, 0.1f, 11), "room for exactly 70 HP");
        Tick(s, f, p, 11);
        Equal(500, s.GetShieldHp(0), "damage before grant at cap");

        var (unspent, staleBridge, _) = Make(100, vitality: true);
        unspent.Reset();
        Equal(2000, staleBridge.SimulateIncomingDamage(0, 2000), "old unspent defenses disabled before rebinding");

        var (old, bridge, prog) = Make(100, vitality: true);
        Equal(0, bridge.SimulateIncomingDamage(0, 2000), "old generation saved");
        old.Reset();
        Equal(77, bridge.SimulateIncomingDamage(0, 77), "detached defense before next tick");
        old.SetMemberMaxHp(0, 1000);
        old.GrantShieldFraction(0, .1f, 1);
        Tick(old, bridge, prog, 1);
        Equal(100, old.GetShieldHp(0), "old debit must not cross reset");
        Equal(0, old.SecondWindsTriggered, "old save must not cross reset");
        CappedFeedback();
        ConcurrentPublication();
    }

    private static void CappedFeedback()
    {
        var ledger = new RolanDefenseLedger();
        var feedback = new RolanNativeEvent[RolanDefenseLedger.FeedbackCapacity];
        ledger.Advance(10, true, true, feedback);
        for (int slot = 0; slot < 4; slot++)
        {
            ledger.Grant(slot, 500);
            for (int i = 0; i < 100; i++)
                Equal(i == 0 ? 2 : 1, ledger.Absorb(slot, i == 0 ? 2 : 1, default(System.Numerics.Vector3)), "crowded shield debit");
            if (!ledger.TrySave(slot, 2000, default)) throw new InvalidOperationException("Missing per-slot save.");
            Equal(399, ledger.Shield(slot), "independent per-slot balance");
        }
        Equal(8, ledger.Advance(11, true, true, feedback), "400 hits, only two effects per slot");
        for (int slot = 0; slot < 4; slot++)
        {
            var records = feedback.Where(ev => ev.PartySlot == slot).ToArray();
            Equal(2, records.Single(ev => ev.Kind == RolanNativeEventKind.ShieldAbsorbed).Amount, "first eligible reflect preserved");
            Equal(2000, records.Single(ev => ev.Kind == RolanNativeEventKind.SecondWindTriggered).Amount, "per-slot save survives cap");
            if (ledger.TrySave(slot, 2000, default)) throw new InvalidOperationException("Repeat save during ICD.");
        }
        Equal(0, ledger.Advance(12, true, true, feedback), "no duplicate feedback");
    }

    private static void ConcurrentPublication()
    {
        var ledger = new RolanDefenseLedger();
        var feedback = new RolanNativeEvent[RolanDefenseLedger.FeedbackCapacity];
        ledger.Advance(10, false, true, feedback);
        ledger.Grant(0, 30_000);
        int saves = 0, delivered = 0;
        Parallel.Invoke(
            () => { for (int i = 0; i < 8000; i++) Equal(1, ledger.Absorb(0, 1, null), "concurrent debit"); },
            () => { for (int i = 0; i < 2000; i++) Equal(1, ledger.Grant(0, 1), "concurrent grant"); },
            () => { for (int i = 0; i < 4000; i++) ledger.Decay(0, 1); },
            () => { for (int i = 0; i < 2000; i++) delivered += ledger.Advance(10, false, true, feedback); },
            () => Parallel.For(0, 2000, i => { if (ledger.TrySave(0, 2000, default)) Interlocked.Increment(ref saves); }));
        delivered += ledger.Advance(11, false, true, feedback);
        Equal(20_000, ledger.Shield(0), "no debit or grant lost during publication");
        Equal(1, saves, "one winner for concurrent saves");
        Equal(1, delivered, "one delivered save during concurrent publication");

        // Simulates a callback that pinned the old ledger before the director replaced it.
        ledger.Retire();
        Equal(0, ledger.Absorb(0, 100, null), "late callback cannot debit a retired run");
        if (ledger.TrySave(1, 2000, default)) throw new InvalidOperationException("Late save on retired run.");
    }

    private static (RolanState, FakeBridge, Progression) Make(int shield, bool vitality = false)
    {
        var state = new RolanState();
        var game = new FakeBridge { PartyCount = 1, PartyMembers =
            [new(0, "Gran", Encounters.ArenaCenter, 1000, 1000, 1000, true)] };
        var progression = new Progression(new RunRandom(12), default) { Rolan = state };
        state.SetExSandbox(UpgradeId.Vitality, vitality);
        state.SetMemberMaxHp(0, 1000);
        state.GrantShieldFraction(0, shield / 1000f, 10);
        Tick(state, game, progression, 10);
        return (state, game, progression);
    }

    private static void Tick(RolanState state, FakeBridge game, Progression p, int tick) =>
        state.StepTick(game, game.Frame, p, [], [], [], 0, tick, 0.1);

    private static void Equal(long expected, long actual, string context)
    {
        if (actual != expected)
            throw new InvalidOperationException($"{context}: expected {expected}, got {actual}.");
    }
}
