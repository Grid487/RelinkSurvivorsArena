using ChaosSurvivors;

internal static class PendingPayoutChecks
{
    public static void Run()
    {
        // Keep the cases independent: a baseline run reports each failed invariant.
        var failures = new List<string>();
        foreach (string scenario in new[] { "short", "slow", "restart", "victory", "cleanup", "no-store", "bank-only", "invalid", "locked-primary", "bad-primary" })
        {
            using var directory = new TestDirectory();
            try { Check(directory.Path, scenario); }
            catch (Exception ex) { failures.Add(scenario + ": " + ex.Message); }
        }
        if (failures.Count != 0) throw new InvalidOperationException(string.Join("; ", failures));
    }

    private static void Check(string path, string scenario)
    {
        string journal = Path.Combine(path, "survivors.pending");
        string primary = Path.Combine(path, "survivors.profile.json");
        int initialRuns = 0, initialGold = 0;
        if (scenario == "locked-primary")
        {
            var original = new MetaProfileStore(path, _ => { });
            Require(original.TryGrant(Guid.NewGuid(), 7) && original.TryGrant(Guid.NewGuid(), 2), "bank seed failed");
            initialGold = 9;
            initialRuns = 2;
        }
        var options = scenario == "victory" ? new SurvivorSettings(30, 12, 1, 42, UseNativeConfluxUi: false)
            : new SurvivorSettings(50, 8, 1, 42, UseNativeConfluxUi: false);
        var bridge = new FakeBridge { GameDirectory = path };
        var log = new List<string>();
        var run = new RunDirector(path, options, log.Add);
        HudState Step(HudCommand? command = null)
        {
            bridge.Advance();
            return run.Tick(bridge, 0.1, command, command.HasValue);
        }
        HudState Frames(int n)
        {
            for (int i = 1; i < n; ++i) Step();
            return Step();
        }
        void Town()
        {
            bridge.InQuest = false;
            bridge.InTown = true;
            bridge.PermanentDefeat = false;
        }
        void Bank(long gold, int count)
        {
            gold += initialGold;
            count += initialRuns;
            var actual = new MetaProfileStore(path, _ => { });
            Require(actual.Snapshot.Currency == gold && actual.CompletedRunCount == count,
                $"disk bank {actual.Snapshot.Currency}/{actual.CompletedRunCount}, expected {gold}/{count}");
        }

        var state = Step();
        for (int i = 0; i < 200 && state.Gold < 4; i++) state = Step();
        long earned = state.Gold;
        Require(earned >= 4, "fixture did not earn Gold");
        if (scenario is "no-store" or "bank-only") File.WriteAllText(journal, "do not replace");
        var bankLock = Path.Combine(path, "survivors.profile.lock");
        using (var held = File.Open(bankLock, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            bridge.PermanentDefeat = scenario != "victory";
            var pending = Frames(scenario == "short" ? 3 : 60);
            if (scenario == "victory")
            {
                for (int i = 0; i < 850 && !log.Any(line => line.StartsWith("reward remains pending")); i++) pending = Step();
                Require(pending.Status.StartsWith("Survived") && pending.Gold > 0, "natural victory fixture failed");
                earned = pending.Gold;
            }
            Bank(0, 0);
            var expected = scenario is "bank-only" or "no-store" ? EarnedGoldPayoutState.Unsaved : EarnedGoldPayoutState.Queued;
            Require(pending.Payout == expected && pending.Status.Contains("Reward pending"), "wrong terminal payout state");

            if (scenario == "no-store")
            {
                Require(pending.Status.Contains("not saved", StringComparison.OrdinalIgnoreCase) &&
                    pending.Status.Contains("retry", StringComparison.OrdinalIgnoreCase), "no warning/retry action");
                Town();
                var hub = Step(new HudCommand(0, HudAction.OpenMeta, 0));
                Require(hub.Payout == EarnedGoldPayoutState.Unsaved && hub.Status.Contains("not saved", StringComparison.OrdinalIgnoreCase), "hub hid unsaved Gold");
            }
            if (scenario is "restart" or "victory")
            {
                Town();
                run.Release(bridge);
                run = new RunDirector(path, options, log.Add);
                Frames(60);
                Bank(0, 0);
            }
            if (scenario == "invalid")
            {
                Require(Directory.Exists(journal), "missing receipt directory");
                string receipt = Directory.GetFiles(journal, "*.pending").Single();
                byte[] bytes = File.ReadAllBytes(receipt);
                string wrongName = Path.Combine(journal, Guid.NewGuid().ToString("N") + ".pending");
                File.WriteAllBytes(wrongName, bytes);
                byte[] malformed = Enumerable.Repeat((byte)31, 4096).ToArray();
                File.WriteAllBytes(receipt, malformed);
                File.WriteAllText(primary, "invalid existing primary");
                Town();
                run.Release(bridge);
                run = new RunDirector(path, options, log.Add);
                held.Dispose();
                Frames(180);
                Require(File.ReadAllBytes(receipt).SequenceEqual(malformed) && File.ReadAllBytes(wrongName).SequenceEqual(bytes)
                    && File.ReadAllText(primary) == "invalid existing primary", "invalid receipt/profile altered");
                File.Delete(primary);  // Only this fixture's known sentinel.
                Frames(180);
                Bank(0, 0);
                return;
            }
        }

        if (scenario == "locked-primary")
        {
            string backup = Path.Combine(path, "survivors.profile.backup.json");
            var before = File.ReadAllBytes(primary);
            var previous = File.ReadAllBytes(backup);
            using (File.Open(primary, FileMode.Open, FileAccess.Read, FileShare.None))
                Frames(180);
            Require(File.ReadAllBytes(primary).SequenceEqual(before) && File.ReadAllBytes(backup).SequenceEqual(previous),
                "replay replaced an unreadable primary or its backup");
        }
        if (scenario == "bad-primary")
        {
            File.WriteAllText(primary, "do not replace");
            Frames(180);
            Require(File.ReadAllText(primary) == "do not replace" && Directory.GetFiles(journal, "*.pending").Length == 1,
                "unrecoverable primary or pending receipt altered");
            File.Delete(primary);  // Remove this fixture's corrupt sentinel to simulate repair.
        }
        if (scenario == "slow")
        {
            Frames(20);
            Bank(0, 0);  // A slow retry, not another profile lock attempt every tick.
        }
        if (scenario == "cleanup")
        {
            Require(Directory.Exists(journal), "missing receipt directory");
            string receipt = Directory.GetFiles(journal, "*.pending").Single();
            using (File.Open(receipt, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var committed = Frames(180);
                Bank(earned, 1);
                Require(committed.Payout == EarnedGoldPayoutState.None && !committed.Status.Contains("Reward pending"), "cleanup failure still shown as unpaid");
                Require(File.Exists(receipt), "cleanup-failure fixture lost the receipt");
                byte[] paid = File.ReadAllBytes(primary);
                Town();
                run.Release(bridge);
                run = new RunDirector(path, options, log.Add);
                Frames(180);
                Bank(earned, 1);
                Require(File.ReadAllBytes(primary).SequenceEqual(paid), "replay rewrote an already-paid bank");
            }
            Frames(180);
            Require(!File.Exists(receipt), "cleanup did not recover after release");
        }
        else
        {
            if (scenario == "no-store") Step(new HudCommand(0, HudAction.OpenMeta, 0));
            Frames(scenario == "short" ? 20 : 180);
            Bank(earned, 1);
            if (scenario is "no-store" or "bank-only")
                Require(File.ReadAllText(journal) == "do not replace", "journal blocker was overwritten");
        }
        Town();
        run.Release(bridge);
        run = new RunDirector(path, options, log.Add);
        Frames(180);
        Bank(earned, 1);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
