using System.Numerics;

namespace ChaosSurvivors;

internal readonly record struct CollectOutcome(
    long Gold,
    bool PickedUpXp,
    bool LeveledUp,
    bool CollectedTreasure,
    string? Evolution,
    TreasureBoxResult? Treasure = null,
    bool StartedOpeningTreasure = false,
    int GemsCollected = 0);

internal sealed class PickupField
{
    public const float PhysicalChestTriggerRadius = 4.0f;
    public const int PhysicalChestAppearGraceTicks = 5;
    public const int PhysicalChestOpenAnimTicks = 10;
    private const int PhysicalChestLoadFallbackTicks = 25;
    private const int GemLimit = 48;
    private const int TreasureLimit = 32;
    private const int PickupCueLifetime = 4;
    private const float MergeRadiusSquared = 9f;
    private readonly List<Gem> _gems = new(GemLimit);
    private readonly List<Treasure> _treasure = new(TreasureLimit);
    private readonly PickupCue[] _pickupCues = new PickupCue[24];
    private int _nextPickupCue;

    public void DropGem(Vector3 position, int experience, IGameBridge? game = null, int tick = 0)
    {
        int nearest = -1;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < _gems.Count; i++)
        {
            float distance = Vector3.DistanceSquared(position, _gems[i].Position);
            if (distance < bestDistance)
            {
                nearest = i;
                bestDistance = distance;
            }
        }
        if (nearest >= 0 && (bestDistance <= MergeRadiusSquared || _gems.Count == GemLimit))
        {
            var gem = _gems[nearest];
            int mergedXp = (int)Math.Min((long)gem.Experience + experience, int.MaxValue);
            _gems[nearest] = gem with { Experience = mergedXp };
            if (gem.PhysicalShardId != 0)
                game?.UpdateXpShard(gem.PhysicalShardId, gem.Position, mergedXp);
            return;
        }
        int shardId = game is { HasPhysicalXpShards: true } ? game.SpawnXpShard(position, experience) : 0;
        _gems.Add(new Gem(position, experience, shardId, tick));
    }

    public void DropTreasure(Vector3 position, int gold, IGameBridge? game = null, int tick = 0, bool guaranteeTriple = false)
    {
        if (_treasure.Count >= TreasureLimit)
        {
            for (int i = _treasure.Count - 1; i >= 0; i--)
            {
                if (_treasure[i].OpeningUntilTick > 0) continue;
                var existing = _treasure[i];
                _treasure[i] = existing with
                {
                    Gold = (int)Math.Min((long)existing.Gold + gold, int.MaxValue),
                    GuaranteeTriple = existing.GuaranteeTriple || guaranteeTriple
                };
                return;
            }
            var last = _treasure[^1];
            _treasure[^1] = last with
            {
                Gold = (int)Math.Min((long)last.Gold + gold, int.MaxValue),
                GuaranteeTriple = last.GuaranteeTriple || guaranteeTriple
            };
            return;
        }
        int physicalId = game is { HasPhysicalTreasureChests: true } ? game.SpawnTreasureChest(position) : 0;
        var storedPos = physicalId != 0 && game!.TryGetTreasureChestPosition(physicalId, out var spawnedPos)
            ? spawnedPos
            : position;
        _treasure.Add(new Treasure(storedPos, gold, physicalId, tick, OpeningUntilTick: 0, GuaranteeTriple: guaranteeTriple));
    }

    public CollectOutcome Collect(Vector3 playerPosition, Progression progression, int tick, Action<string> log, IGameBridge? game = null)
    {
        float radiusSquared = progression.PickupRadius * progression.PickupRadius;
        float physicalTriggerSq = PhysicalChestTriggerRadius * PhysicalChestTriggerRadius;
        int levelBefore = progression.Level;
        int experience = 0;
        int gemsCollected = 0;
        long gold = 0;
        bool pickedUpXp = false;
        bool collectedTreasure = false;
        bool startedOpeningTreasure = false;
        string? latestEvolution = null;
        TreasureBoxResult? latestTreasure = null;

        for (int i = _gems.Count - 1; i >= 0; i--)
        {
            if (Vector3.DistanceSquared(playerPosition, _gems[i].Position) > radiusSquared)
                continue;
            var gem = _gems[i];
            experience = (int)Math.Min((long)experience + gem.Experience, int.MaxValue);
            gemsCollected++;
            pickedUpXp = true;
            _pickupCues[_nextPickupCue] = new PickupCue(gem.Position, tick);
            _nextPickupCue = (_nextPickupCue + 1) % _pickupCues.Length;
            if (gem.PhysicalShardId != 0)
                game?.RetireXpShard(gem.PhysicalShardId);
            _gems.RemoveAt(i);
        }
        if (experience > 0)
            progression.AddExperience(experience);

        for (int i = _treasure.Count - 1; i >= 0; i--)
        {
            var treasure = _treasure[i];
            if (treasure.OpeningUntilTick > 0)
            {
                if (tick < treasure.OpeningUntilTick)
                    continue;
                _treasure.RemoveAt(i);
                if (treasure.PhysicalChestId != 0)
                    game?.RetireTreasureChest(treasure.PhysicalChestId);
                CollectTreasureEntry(treasure, progression, log, game, ref collectedTreasure, ref latestTreasure, ref latestEvolution, ref gold);
                continue;
            }

            bool physicalMode = treasure.PhysicalChestId != 0 && game is { HasPhysicalTreasureChests: true };
            if (physicalMode)
            {
                var chestPos = game!.TryGetTreasureChestPosition(treasure.PhysicalChestId, out var livePos)
                    ? livePos
                    : treasure.Position;
                if (HorizontalDistanceSquared(playerPosition, chestPos) > physicalTriggerSq)
                    continue;
                var state = game.GetTreasureChestState(treasure.PhysicalChestId);
                if (state == TreasureChestVisualState.Ready)
                {
                    if (tick - treasure.DroppedTick < PhysicalChestAppearGraceTicks)
                        continue;
                    if (game.OpenTreasureChest(treasure.PhysicalChestId))
                    {
                        _treasure[i] = treasure with { OpeningUntilTick = tick + PhysicalChestOpenAnimTicks };
                        startedOpeningTreasure = true;
                        continue;
                    }
                }
                else if (state == TreasureChestVisualState.Pending && tick - treasure.DroppedTick < PhysicalChestLoadFallbackTicks)
                {
                    continue;
                }
                // Fallback if the native physical chest failed to load or vanished: never strand loot.
                _treasure.RemoveAt(i);
                game.RetireTreasureChest(treasure.PhysicalChestId);
                CollectTreasureEntry(treasure, progression, log, game, ref collectedTreasure, ref latestTreasure, ref latestEvolution, ref gold);
                continue;
            }

            if (Vector3.DistanceSquared(playerPosition, treasure.Position) > radiusSquared)
                continue;
            _treasure.RemoveAt(i);
            CollectTreasureEntry(treasure, progression, log, game, ref collectedTreasure, ref latestTreasure, ref latestEvolution, ref gold);
        }
        return new CollectOutcome(gold, pickedUpXp, progression.Level > levelBefore, collectedTreasure, latestEvolution, latestTreasure, startedOpeningTreasure, gemsCollected);
    }

    /// <summary>Magnetism EX (Graviton Harvest): vacuums all XP gems within <paramref name="radiusMeters"/> immediately.</summary>
    public int VacuumGemsWithin(Vector3 playerPosition, float radiusMeters, Progression progression, int tick, IGameBridge? game = null)
    {
        float radSq = radiusMeters * radiusMeters;
        int experience = 0;
        int collected = 0;
        for (int i = _gems.Count - 1; i >= 0; i--)
        {
            if (Vector3.DistanceSquared(playerPosition, _gems[i].Position) > radSq)
                continue;
            var gem = _gems[i];
            experience = (int)Math.Min((long)experience + gem.Experience, int.MaxValue);
            collected++;
            _pickupCues[_nextPickupCue] = new PickupCue(gem.Position, tick);
            _nextPickupCue = (_nextPickupCue + 1) % _pickupCues.Length;
            if (gem.PhysicalShardId != 0)
                game?.RetireXpShard(gem.PhysicalShardId);
            _gems.RemoveAt(i);
        }
        if (experience > 0)
            progression.AddExperience(experience);
        return collected;
    }

    private static void CollectTreasureEntry(
        Treasure treasure,
        Progression progression,
        Action<string> log,
        IGameBridge? game,
        ref bool collectedTreasure,
        ref TreasureBoxResult? latestTreasure,
        ref string? latestEvolution,
        ref long gold)
    {
        collectedTreasure = true;
        var result = progression.CollectTreasureBox(treasure.Gold, treasure.GuaranteeTriple);
        if (result.GreenPotionsRolled > 0)
        {
            int added = 0;
            int overflow = 0;
            for (int p = 0; p < result.GreenPotionsRolled; p++)
            {
                if (game?.TryGrantGreenPotion(1) == true)
                    added++;
                else
                    overflow++;
            }
            int overflowGold = overflow * 50;
            result = result with
            {
                BonusGold = result.BonusGold + overflowGold,
                GreenPotionsAdded = added,
                GreenPotionsOverflow = overflow
            };
        }
        latestTreasure = latestTreasure is { } prev
            ? new TreasureBoxResult(
                Math.Max(prev.RollCount, result.RollCount),
                prev.Evolutions.Concat(result.Evolutions).ToArray(),
                prev.InstantUpgrades.Concat(result.InstantUpgrades).ToArray(),
                prev.BonusGold + result.BonusGold,
                prev.OpenedChoice || result.OpenedChoice,
                prev.RerollsAdded + result.RerollsAdded,
                prev.GreenPotionsRolled + result.GreenPotionsRolled,
                prev.GreenPotionsAdded + result.GreenPotionsAdded,
                prev.GreenPotionsOverflow + result.GreenPotionsOverflow)
            : result;
        gold += progression.GoldReward(treasure.Gold + result.BonusGold);
        foreach (var evolution in result.Evolutions)
        {
            latestEvolution = evolution;
            log($"evolution acquired: {evolution}");
        }
        if (result.RollCount > 1)
            log($"treasure jackpot x{result.RollCount}: evos={result.Evolutions.Length} upgrades={result.InstantUpgrades.Length} bonusGold={result.BonusGold}");
    }

    public void AppendMarkers(IGameBridge game, List<HudMarker> output, int tick)
    {
        foreach (var gem in _gems)
        {
            if (gem.PhysicalShardId != 0 && game.HasPhysicalXpShards && game.IsXpShardReady(gem.PhysicalShardId))
                continue;
            AddMarker(game, output, gem.Position, MarkerKind.Experience);
        }
        foreach (var treasure in _treasure)
        {
            if (treasure.PhysicalChestId != 0 && game.HasPhysicalTreasureChests &&
                game.GetTreasureChestState(treasure.PhysicalChestId) is TreasureChestVisualState.Ready or TreasureChestVisualState.Opening)
                continue;
            var markerPos = treasure.PhysicalChestId != 0 && game.HasPhysicalTreasureChests &&
                game.TryGetTreasureChestPosition(treasure.PhysicalChestId, out var livePos)
                ? livePos
                : treasure.Position;
            AddMarker(game, output, markerPos, MarkerKind.Treasure);
        }
        foreach (var cue in _pickupCues)
        {
            int age = tick - cue.SpawnTick;
            if (cue.SpawnTick > 0 && age is >= 0 and < PickupCueLifetime)
                AddMarker(game, output, cue.Position, MarkerKind.ExperiencePickup, 1f - age / (float)PickupCueLifetime);
        }
    }

    public void Cleanup(IGameBridge game)
    {
        foreach (var gem in _gems)
            if (gem.PhysicalShardId != 0)
                game.RetireXpShard(gem.PhysicalShardId);
        foreach (var treasure in _treasure)
            if (treasure.PhysicalChestId != 0)
                game.RetireTreasureChest(treasure.PhysicalChestId);
        _gems.Clear();
        _treasure.Clear();
    }

    public static void AddMarker(IGameBridge game, List<HudMarker> output, Vector3 position, MarkerKind kind,
        float strength = 1)
    {
        if (game.TryProject(position, out var normalized) && normalized.X is >= 0 and <= 1 &&
            normalized.Y is >= 0 and <= 1)
            output.Add(new HudMarker(normalized, kind, strength));
    }

    private static float HorizontalDistanceSquared(Vector3 a, Vector3 b)
    {
        float dx = a.X - b.X;
        float dz = a.Z - b.Z;
        return dx * dx + dz * dz;
    }

    private readonly record struct Gem(Vector3 Position, int Experience, int PhysicalShardId = 0, int DroppedTick = 0);
    private readonly record struct Treasure(Vector3 Position, int Gold, int PhysicalChestId, int DroppedTick, int OpeningUntilTick, bool GuaranteeTriple = false);
    private readonly record struct PickupCue(Vector3 Position, int SpawnTick);
}
