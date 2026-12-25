using System.Numerics;
using ChaosSurvivors;

/// <summary>
/// Random play against the real run logic: any command at any moment, refused natives, lost overlay, pauses, deaths of the
/// whole field, quest exits and re-entries. A managed exception on this path switches the whole mod off in the game, so none may
/// escape; nothing may stay paused without a menu to close, and leaving a quest must hand everything back.
/// </summary>
internal static class StressChecks
{
    private static readonly HudAction[] Actions = Enum.GetValues<HudAction>();
    private static readonly TrainingCommandKind[] Training = Enum.GetValues<TrainingCommandKind>();

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, int> Seen = new();

    public static void Run()
    {
        Parallel.For(1, 31, seed => Soak(seed, 1, 30_000));
        // A clean result means nothing if the random player never got anywhere.
        string[] needed = ["Combat", "Survived", "Defeated", "draft", "chest", "Sierokarte", "Historiath", "Rolan", "wager", "wheel", "practice", "hyper"];
        var missing = needed.Where(name => !Seen.ContainsKey(name)).ToArray();
        if (missing.Length > 0) throw new InvalidOperationException($"Random play never reached: {string.Join(", ", missing)} (saw {Coverage()}).");
    }

    private static string Coverage() => string.Join(", ", Seen.OrderByDescending(p => p.Value).Select(p => $"{p.Key} {p.Value}"));

    public static int Long(int first, int count)
    {
        int failed = 0;
        Parallel.For(first, first + count, seed =>
        {
            try { Soak(seed, 1, 30_000); }
            catch (Exception e) { Interlocked.Increment(ref failed); Console.Error.WriteLine(e.Message + "\n" + e.InnerException); }
        });
        Console.WriteLine($"stress: {count - failed}/{count} seeds clean from {first}; frames: {Coverage()}");
        return failed == 0 ? 0 : 1;
    }

    private static void Soak(int first, int count, int stepsPerSeed)
    {
        for (int seed = first; seed < first + count; seed++)
        {
            using var dir = new TestDirectory();
            var world = new World(seed, dir.Path);
            int step = 0;
            try
            {
                for (; step < stepsPerSeed; step++) world.Step();
                world.Leave();
            }
            catch (Exception e)
            {
                throw new InvalidOperationException($"Stress seed {seed} failed at step {step}: {e.Message} [{world.Describe()}]", e);
            }
        }
    }

    private sealed class World
    {
        private readonly Random _rng;
        private readonly FakeBridge _game;
        private readonly RunDirector _run;
        private readonly bool _nativeCards;
        private HudState? _hud;
        private HudCommand? _lastCommand;
        private int _pausedAlone;
        private bool _overlay = true;

        public World(int seed, string path)
        {
            _rng = new Random(seed);
            _nativeCards = seed % 5 == 0;
            _game = new FakeBridge
            {
                InQuest = false, InTown = true, Attack = 20_000, CanUseNativeConfluxUi = _nativeCards,
                HasPhysicalTreasureChests = seed % 2 == 0, HasPhysicalXpShards = seed % 3 != 0, HasPhysicalSierokarte = seed % 2 == 0,
                HasPhysicalHistoriath = seed % 2 == 0, HasPhysicalRolan = seed % 2 == 0,
            };
            _game.PartyCount = 1 + seed % 4;
            _run = new RunDirector(path, new SurvivorSettings(seed % 3 != 0 ? 1800 : 400, seed % 4 == 0 ? 300 : 40, 1 + seed % 3, seed,
                UseNativeConfluxUi: _nativeCards, EnforceUnlocks: seed % 2 == 1), _ => { });
            NewParty();
        }

        public string Describe() => $"paused={_game.Paused} quest={_game.InQuest} training={_game.IsTraining} status={_hud?.Status} " +
            $"t={_hud?.ActiveSeconds:F1} cards={_hud?.Cards.Length} last={_lastCommand}";

        private bool Chance(double p) => _rng.NextDouble() < p;

        private void NewParty() => _game.PartyMembers = Enumerable.Range(0, _game.PartyCount).Select(slot => new PartyMemberInfo(
            slot, $"Hero {slot}", _game.PlayerPosition, 20_000, 60_000, 60_000, true, 0x10000u + (uint)_rng.Next(0, 42) * 0x100u)).ToArray();

        public void Step()
        {
            Disturb();
            _overlay = Chance(0.0008) ? false : _overlay || Chance(0.2);
            HudCommand? command = Chance(0.35) ? Command() : null;
            _lastCommand = command ?? _lastCommand;
            var training = _game.IsTraining && Chance(0.25)
                ? new TrainingCommand(Training[_rng.Next(Training.Length)], _rng.Next(-2, 30), _rng.Next(-2, 8), _rng.Next(-2, 8)) : (TrainingCommand?)null;
            _game.Advance();
            double dt = _rng.Next(200) switch { 0 => 0, 1 => 3.0, 2 => double.NaN, 3 => -1, < 40 => 0.016, _ => 0.1 };
            _hud = _run.Tick(_game, dt, command, _overlay, training);
            Verify(_hud);
            Record(_hud);
            Trim();
        }

        /// <summary>Leaving from any state must release the pause, the native card screen, every actor and every pending request.</summary>
        public void Leave()
        {
            _game.InQuest = _game.IsTraining = false;
            _game.InTown = false; // the title screen: no menu may survive here
            _game.Ready = true;
            for (int i = 0; i < 40; i++) { _game.Advance(); _hud = _run.Tick(_game, 0.1, null); }
            Require(!_game.Paused, "The quest ended with the game still paused.");
            Require(!_game.NativeConfluxOpen, "The quest ended with the native card screen open.");
            Require(!_game.TrainingSandboxActive && !_game.TrainingCameraZoom, "The deck was left with practice still running.");
            Require(_game.Pending == 0, $"{_game.Pending} spawn requests outlived the quest.");
            Require(_game.Actors == 0, $"{_game.Actors} enemies outlived the quest.");
            Require(!_hud!.Visible, "A menu stayed open after leaving.");
        }

        private void Disturb()
        {
            if (Chance(0.02)) _game.NativeMenuOpen = _game.BlockCombat = Chance(0.2);
            if (Chance(0.01)) _game.CanPause = Chance(0.9);
            if (Chance(0.01)) _game.CanDamage = Chance(0.9);
            if (Chance(0.01)) _game.RefuseDamage = Chance(0.1);
            if (Chance(0.01)) _game.FailNativeGrants = Chance(0.2);
            if (Chance(0.01)) _game.EffectLimitReached = Chance(0.2);
            if (Chance(0.01)) _game.WaitForever = Chance(0.05);
            if (Chance(0.01)) _game.FailPhysicalChestSpawn = Chance(0.2);
            if (Chance(0.01)) _game.GreenPotionsFull = Chance(0.5);
            if (Chance(0.01)) _game.HoldBosses = Chance(0.3);
            if (Chance(0.01)) _game.NativeConfluxAcceptOpen = Chance(0.8);
            if (Chance(0.01)) _game.ClearAccepted = Chance(0.8);
            if (Chance(0.003)) _game.KillAll();
            if (Chance(0.05)) _game.PlayerPosition = new Vector3(_rng.Next(-55, 55), 0, _rng.Next(-55, 55));
            if (Chance(0.02)) _game.PlayerPosition = _game.ActiveSierokartePosition ?? _game.ActiveHistoriathPosition ?? _game.ActiveRolanPosition ?? _game.PlayerPosition;
            if (_game.WagerAltarsSpawned > _game.WagerAltarsRetired && Chance(0.5)) _game.PlayerPosition = _game.LastWagerAltarPosition ?? default;
            if (Chance(0.002)) _game.PlayerPosition = new Vector3(float.NaN, 0, 0);
            else if (!float.IsFinite(_game.PlayerPosition.X)) _game.PlayerPosition = default;
            _game.SummonsRefreshed = Chance(0.002);
            _game.SummonActive = Chance(0.05);
            if (Chance(0.002)) { _game.PartyCount = _rng.Next(1, 5); NewParty(); }
            if (Chance(0.002)) _game.PartyMembers = null; else if (_game.PartyMembers is null) NewParty();
            if (Chance(0.01) && _game.PartyMembers is { } party)
            {
                int slot = _rng.Next(party.Length);
                party[slot] = party[slot] with { Alive = Chance(0.7), HitPoints = Chance(0.5) ? 0 : _rng.Next(1, 60_000) };
            }
            for (int n = _rng.Next(-6, 6); n > 0; n--)
                _game.QueueCombatEvent(new CombatEvent(_rng.Next(-1, 5), (CombatEventKind)_rng.Next(5), _game.PlayerPosition,
                    _game.PlayerPosition + new Vector3(_rng.Next(-5, 5), 0, 3), _rng.Next(0, 5_000_000), Chance(0.5), (uint)_rng.Next()));

            // Scene changes: town, quest, loading, death, practice deck.
            if (_game.InQuest)
            {
                _game.Ready = !Chance(0.0003) && (_game.Ready || Chance(0.2));
                _game.PermanentDefeat = _game.PermanentDefeat || Chance(0.0002);
                if (Chance(0.0002) || ((_game.PermanentDefeat || _hud?.Status == "Survived") && Chance(0.02)))
                {
                    _game.InQuest = _game.PermanentDefeat = false;
                    _game.InTown = _game.Ready = true;
                }
            }
            else if (_game.IsTraining)
            {
                if (Chance(0.003)) { _game.IsTraining = false; _game.InTown = true; }
                if (Chance(0.005)) _game.HasTrainingDummy = Chance(0.8);
            }
            else if (Chance(0.02))
            {
                _game.InTown = false;
                if (Chance(0.25)) _game.IsTraining = true;
                else { _game.InQuest = true; _game.Ready = Chance(0.7); }
            }
        }

        private HudCommand Command()
        {
            var action = Chance(0.35) && _hud is { } hud ? Likely(hud) : Actions[_rng.Next(Actions.Length)];
            int id = Chance(0.05) ? _rng.Next(-1, 50) : action switch
            {
                _ when _hud?.ActiveRuneShop is { } shop => shop.ShopId,
                _ when _hud?.ActiveMasteryShop is { } shop => shop.ShopId,
                _ when _hud?.ActiveRolanShop is { } shop => shop.ShopId,
                _ when _hud?.ActiveWager is { } wager => wager.AltarId,
                _ when _hud?.ActiveWagerCeremony is { } wheel => wheel.CeremonyId,
                _ when _hud?.ActiveTreasure is { } chest => chest.CeremonyId,
                _ => _hud?.OfferId ?? 0,
            };
            int choice = _rng.Next(20) switch { 0 => -1, 1 => int.MaxValue, 2 => int.MinValue, < 8 => _rng.Next(0, 90), _ => _rng.Next(0, 6) };
            uint item = _hud?.ExchangeShop is { Offers.Length: > 0 } ex ? ex.Offers[_rng.Next(ex.Offers.Length)].Item.ItemId : (uint)_rng.Next(5);
            var command = new HudCommand(id, action, choice, item, _rng.Next(12) == 0 ? _rng.Next(-5, 2_000_000_000) : _rng.Next(1, 20), Chance(0.3));
            if (_game.NativeConfluxOpen && Chance(0.5)) _game.QueueNativeConfluxCommand(command);
            return command;
        }

        private HudAction Likely(HudState hud) =>
            hud.ActiveRuneShop is not null ? (Chance(0.7) ? HudAction.BuyRune : HudAction.CloseRuneShop)
            : hud.ActiveMasteryShop is not null ? (Chance(0.7) ? HudAction.BuyMastery : HudAction.CloseMasteryShop)
            : hud.ActiveRolanShop is not null ? (HudAction)_rng.Next((int)HudAction.RolanPromoteEx, (int)HudAction.SkipRolanRollReveal + 1)
            : hud.ActiveWager is not null ? (Chance(0.6) ? HudAction.AcceptWager : HudAction.DeclineWager)
            : hud.ActiveWagerCeremony is not null ? HudAction.DismissWagerCeremony
            : hud.ActiveTreasure is not null ? HudAction.DismissTreasure
            : hud.VictorySummary is not null ? HudAction.DismissVictorySummary
            : hud.ActiveDifficultySelect is not null ? HudAction.ConfirmDifficulty
            : hud.BriefingOpen ? HudAction.ToggleBriefing
            : hud.Cards.Length > 0 ? HudAction.Select
            : HudAction.OpenMeta;

        private void Verify(HudState hud)
        {
            Require(double.IsFinite(hud.ActiveSeconds) && hud.ActiveSeconds >= 0 && hud.ActiveSeconds <= hud.DurationSeconds + 1, $"Run clock {hud.ActiveSeconds}.");
            Require(hud.Gold >= 0 && hud.BankedGold >= 0, $"Negative gold {hud.Gold}/{hud.BankedGold}.");
            Require(_game.NativeRupies >= 0 && _game.NativeMsp >= 0, "A real wallet went negative.");
            Require(_game.ItemStock.Values.All(n => n is >= 0 and <= 999), "An item stack left 0..999.");
            Require(!_game.InQuest || hud.AttackSlots.Length <= Progression.MaxAttackSlots && hud.PassiveSlots.Length <= Progression.MaxPassiveSlots, "Slot cap broken.");
            Require(float.IsFinite(hud.Luck) && float.IsFinite(hud.PickupRadius) && float.IsFinite(hud.SpellCooldownScale) &&
                float.IsFinite(hud.SpellAreaScale) && float.IsFinite(hud.LeaderShieldFraction), "A stat is not a number.");
            Require(hud.Markers.Length < 2_000, $"{hud.Markers.Length} markers.");
            // The pause belongs to a menu. Give a closing menu a second of ticks to hand it back.
            bool menu = hud.Cards.Length > 0 || hud.BriefingOpen || hud.ActiveRuneShop is not null || hud.ActiveMasteryShop is not null ||
                hud.ActiveRolanShop is not null || hud.ActiveWager is not null || hud.ActiveWagerCeremony is not null ||
                hud.ActiveTreasure is not null || hud.VictorySummary is not null;
            _pausedAlone = _game.Paused && !menu ? _pausedAlone + 1 : 0;
            Require(_pausedAlone < 10, "The game stayed paused without a menu to close.");
        }

        private void Record(HudState hud)
        {
            void Saw(string name, bool yes) { if (yes) Seen.AddOrUpdate(name, 1, static (_, n) => n + 1); }
            Saw(string.IsNullOrEmpty(hud.Status) ? "town" : hud.Status.Split('·')[0].Trim(), _game.InQuest);
            Saw("draft", _game.InQuest && hud.Cards.Length > 0);
            Saw("chest", _game.InQuest && hud.ActiveTreasure is not null);
            Saw("Sierokarte", _game.InQuest && hud.ActiveRuneShop is not null);
            Saw("Historiath", _game.InQuest && hud.ActiveMasteryShop is not null);
            Saw("Rolan", _game.InQuest && hud.ActiveRolanShop is not null);
            Saw("wager", hud.ActiveWager is not null);
            Saw("wheel", hud.ActiveWagerCeremony is not null);
            Saw("practice", hud.Sandbox?.Active == true);
            Saw("hyper", _game.InQuest && hud.HyperMode);
            Saw("summary", hud.VictorySummary is not null);
        }

        private void Trim()
        {
            if (_game.DamageAmounts.Count < 20_000) return;
            _game.DamageAmounts.Clear(); _game.SpellEffects.Clear(); _game.EffectPositions.Clear(); _game.VisualTickets.Clear();
            _game.SpellSounds.Clear(); _game.UiSounds.Clear(); _game.StatusCalls.Clear(); _game.PartyHeals.Clear();
            _game.Spawned.Clear(); _game.SpawnCalls.Clear(); _game.QuestClockSyncs.Clear(); _game.PartyStatusCalls.Clear();
            _game.UniquePartyStatusCalls.Clear(); _game.UniquePartyStatusClears.Clear(); _game.PartyStatusClears.Clear();
        }

        private static void Require(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }
    }
}
