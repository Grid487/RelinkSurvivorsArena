using System.Numerics;

namespace ChaosSurvivors;

internal sealed class SpellScheduler
{
    // The source spin opens a fresh hit list per loop and its hitbox closes at 0.35s.
    private const int GatekeeperSlashIntervalTicks = 4;
    private const int GatekeeperImpactDelayTicks = 1;
    private const float GatekeeperHeightTolerance = 3.5f;
    internal const float GatekeeperBaseRadius = 4.5f;

    private const int MaxDamage = int.MaxValue;
    private const int CueLifetime = 10;
    private const int GlaciateStatusId = 1004;
    private const float GlaciateDurationSeconds = 3.0f;
    private const int FrostbiteStatusId = 1005;
    private const float FrostbiteDurationSeconds = 4.0f;
    private const int FlurryTickInterval = 4; // 0.4s per DoT tick at 10 Hz
    private const int FlurryBaseDurationTicks = 28; // 2.8s (7 ticks: 6x 1.0x + 1.5x collapse)
    private const int FlurryEvolvedDurationTicks = 40; // 4.0s (10 ticks: 9x 1.0x + 2.0x collapse)
    private const int WorldSphereTickInterval = 5; // 0.5s per DoT tick at 10 Hz
    private const int WorldSphereBaseDurationTicks = 40; // 4.0s (8 ticks)
    private const int WorldSphereEvolvedDurationTicks = 55; // 5.5s (11 ticks)
    private const int EventHorizonTickInterval = 3; // 0.3s per gravity pulse at 10 Hz
    private const int EventHorizonBaseDurationTicks = 12; // 1.2s (3 pulses + 2.0x #4089 collapse)
    private const int EventHorizonEvolvedDurationTicks = 15; // 1.5s (4 pulses + 2.8x #4089 collapse + Glaciate)
    private const int PrismDropTicks = 2; // +0.2s primary glass shard burst (#2024 / #3034)
    private const int PrismAftershockTicks = 6; // +0.6s ground shatter (#2702)
    private const int StormEvolvedBoltTicks = 5; // +0.5s initial delayed strike on #8049
    private const int StormEvolvedClapTicks = 13; // +1.3s grand thunderclap peak on #8049
    private static readonly int[] ResonanceBasePulseTicks = [3, 8, 13];    // 0.3s / 0.8s / 1.3s (#4019)
    private static readonly int[] ResonanceEvolvedPulseTicks = [2, 5, 8];  // 0.2s / 0.5s / 0.8s (#4014)
    // Proto Bahamut summon FSMs (summon_so0300_fsm_ingame / summon_so0400_fsm_ingame):
    //   so0300: 0.7s startup, 7m -> 11m over 2.0s (9 ticks @ 0.25s), finishing 11m burst at +3.2s (3.0x).
    //   so0400: 0.8s startup, 9m -> 11m over 2.0s (9 ticks @ 0.25s), finishing 11m burst at +3.3s (3.5x).
    private const int ProtoBahamutBaseStartupTicks = 7;
    private const int ProtoBahamutEvoStartupTicks = 8;
    private const int ProtoBahamutGrowTicks = 20;
    private const int ProtoBahamutBaseBurstTicks = 32;
    private const int ProtoBahamutEvoBurstTicks = 33;
    private static readonly int[] ProtoBahamutBaseTickOffsets = [7, 10, 12, 15, 17, 20, 22, 25, 27];
    private static readonly int[] ProtoBahamutEvoTickOffsets = [8, 11, 13, 16, 18, 21, 23, 26, 28];
    private const int MulticastDelayTicks = 4; // 0.4s staggered echo cast
    private const int LapideDropTicks = 2; // +0.2s Phase 1 sword drop on #5500; #5520 explosion follows at +1.3s
    // Bound per-cast visuals and outstanding impacts to protect native and managed pools.
    private const int MaxCenters = 4;
    private const int MaxBaseChainHops = 5;
    private const int MaxEvolvedChainHops = 6;
    private const int MaxPendingCasts = 24;

    /// <summary>
    /// Modest, geometrically decaying probability of rolling an additional AoE chain explosion
    /// for <paramref name="hopIndex"/> (1 = first chain after the initial blast, 2 = second chain, ...).
    /// Prevents screen-blinding particle spam while rewarding lucky multi-chain cascades.
    /// </summary>
    internal static float ChainHopChance(bool evolved, int rank, int amount, int hopIndex)
    {
        if (hopIndex <= 0) return 1f;
        int maxHops = evolved ? MaxEvolvedChainHops : MaxBaseChainHops;
        if (hopIndex >= maxHops) return 0f;
        float firstHop = evolved
            ? Math.Clamp(0.45f + 0.05f * Math.Max(0, amount), 0.45f, 0.60f)
            : Math.Clamp(0.28f + 0.04f * Math.Max(0, rank - 1) + 0.06f * Math.Max(0, amount), 0.25f, 0.58f);
        float decay = evolved ? 0.55f : 0.50f;
        return firstHop * MathF.Pow(decay, hopIndex - 1);
    }

    internal readonly record struct SpellPreviewMetrics(
        double AttackMultiplier,
        double DamageCap,
        float CooldownSeconds,
        float RadiusMeters,
        int TargetCount,
        float ChainFirstHopPercent,
        float ChainEscalationPercent,
        bool AppliesGlaciate,
        bool AppliesFrostbite = false);

    /// <summary>
    /// Computes exact live spell numbers for a given <paramref name="rank"/> and <paramref name="evolved"/> state
    /// using the exact same table and scaling formulas as <see cref="Cast"/> and <see cref="PlanImpact"/>.
    /// </summary>

    private static int RawCenters(UpgradeId id, int rank, bool evolved, int amount) => id switch
    {
        UpgradeId.Lapide => 1 + rank + amount + (evolved ? 4 : 0),
        UpgradeId.SwordBarrage => 2 + rank + amount + (evolved ? 4 : 0),
        UpgradeId.FlamePillar or UpgradeId.Skyfall => 1 + (rank + 1) / 2 + amount + (evolved ? 2 : 0),
        UpgradeId.PhantomFlurry => 2 + rank + amount + (evolved ? 3 : 0),
        UpgradeId.PrimalCall => 1 + (rank + 1) / 2 + amount + (evolved ? 1 : 0),
        UpgradeId.WorldSphere => 1 + (rank - 1) / 2 + amount + (evolved ? 1 : 0),
        UpgradeId.EventHorizon => 1 + (rank - 1) / 2 + amount + (evolved ? 1 : 0),
        UpgradeId.PrismFracture => 1 + rank + amount + (evolved ? 2 : 0),
        UpgradeId.Stormcaller => 2 + rank + amount + (evolved ? 3 : 0),
        _ => 1
    };

    internal static double CenterOverflowMultiplier(UpgradeId id, int rank, bool evolved, int amount, bool duplicatorEx = false) =>
        1.0 + (duplicatorEx ? 0.22 : 0.12) * Math.Max(0, RawCenters(id, rank, evolved, amount) - MaxCenters);

    internal static SpellPreviewMetrics PreviewMetrics(UpgradeId id, int rank, bool evolved, Progression progression)
    {
        var spell = Spells[(int)id];
        int r = Math.Clamp(rank, 1, Progression.SpellMaxRank);
        int amount = progression.BonusAmount;
        float area = progression.AreaScale;
        bool duplicatorEx = progression.Rolan?.IsEx(UpgradeId.Amount) == true;
        double amountBonus = id is UpgradeId.Whirlwind or UpgradeId.EarthShatter or UpgradeId.ResonanceRing ? 1.0 + 0.10 * amount : 1.0;
        double synergy = SpellSynergy(id, progression);
        double overflowMult = CenterOverflowMultiplier(id, r, evolved, amount, duplicatorEx);
        double atkMult = spell.AttackFactor * (1.0 + (r - 1) * 0.25) * progression.Might * (evolved ? 1.55 : 1.0) * amountBonus * synergy * overflowMult;
        double cap = overflowMult * spell.BaseDamageCap * progression.DamageCapScale * synergy * (1.0 + (r - 1) * 0.75) * (evolved ? 1.6 : 1.0);
        float cd = BaseCooldownForRank(id, r, evolved) * progression.Cooldown;

        if (id == UpgradeId.AbyssalChain)
        {
            float blastRadius = (evolved ? 5.0f : 3.6f) * area;
            float firstHopPct = ChainHopChance(evolved, r, amount, 1) * 100f;
            float escalationPct = evolved ? 30f : 20f;
            return new SpellPreviewMetrics(atkMult, cap, cd, blastRadius, 1, firstHopPct, escalationPct, false);
        }

        if (id == UpgradeId.GatekeeperSpin)
            return new SpellPreviewMetrics(atkMult, cap, cd, GatekeeperRadius(r, evolved) * area,
                GatekeeperSlashCount(r, evolved, amount), 0f, 0f, false);

        float baseRadius = id switch
        {
            UpgradeId.Lapide => 3f + 0.35f * r + (evolved ? 1.5f : 0f),
            UpgradeId.SwordBarrage => 2.6f + 0.3f * r + (evolved ? 1.2f : 0f),
            UpgradeId.Whirlwind => 4.5f + 0.7f * r + (evolved ? 3.5f : 0f),
            UpgradeId.FlamePillar => 3.5f + 0.45f * r + (evolved ? 2f : 0f),
            UpgradeId.EarthShatter => 6f + 0.85f * r + (evolved ? 4f : 0f),
            UpgradeId.Skyfall => 4.2f + 0.55f * r + (evolved ? 2.5f : 0f),
            UpgradeId.PhantomFlurry => 3.2f + 0.4f * r + (evolved ? 2.0f : 0f),
            UpgradeId.PrimalCall => 4.5f + 0.55f * r + (evolved ? 2.5f : 0f),
            UpgradeId.WorldSphere => 5.0f + 0.45f * r + (evolved ? 2.5f : 0f),
            UpgradeId.EventHorizon => 4.2f + 0.40f * r + (evolved ? 2.0f : 0f),
            UpgradeId.PrismFracture => 3.5f + 0.35f * r + (evolved ? 1.8f : 0f),
            UpgradeId.Stormcaller => 3.0f + 0.30f * r + (evolved ? 1.8f : 0f),
            UpgradeId.ResonanceRing => 5.0f + 0.60f * r + (evolved ? 3.0f : 0f),
            UpgradeId.ProtoBahamut => 11.0f,
            _ => 3f
        };
        int targets = id == UpgradeId.ProtoBahamut ? ProtoBahamutBaseTickOffsets.Length : Math.Min(RawCenters(id, r, evolved, amount), MaxCenters);
        bool glaciate = id == UpgradeId.EarthShatter || (id == UpgradeId.SwordBarrage && evolved) || (id == UpgradeId.WorldSphere && evolved) || (id == UpgradeId.EventHorizon && evolved);
        bool frostbite = id == UpgradeId.WorldSphere;
        return new SpellPreviewMetrics(atkMult, cap, cd, baseRadius * area, targets, 0f, 0f, glaciate, frostbite);
    }

    private static float GatekeeperRadius(int rank, bool evolved) => GatekeeperBaseRadius + 0.35f * (rank - 1) + (evolved ? 0.6f : 0f);
    private static int GatekeeperSlashCount(int rank, bool evolved, int amount) => 1 + rank + amount + (evolved ? 3 : 0);

    /// <summary>
    /// Pre-evolution per-level cooldown scaling: Lv.1 is 1.18x base Lv.5 CD, stepping down -4.5% per rank so
    /// Lv.5 equals the exact base cooldown. Evolution grants a modest 12% cooldown cut on top of Lv.5.
    /// </summary>
    internal static float BaseCooldownForRank(UpgradeId id, int rank, bool evolved)
    {
        var spell = Spells[(int)id];
        if (evolved)
            return spell.EvolvedCooldownSeconds;
        int r = Math.Clamp(rank, 1, Progression.SpellMaxRank);
        return spell.CooldownSeconds * (1.0f + (Progression.SpellMaxRank - r) * 0.045f);
    }

    // Single-source synergy rates converting passive/meta bonus percentages into auto-cast spell power & cap multipliers.
    // SummonAttackSynergyRate is scaled down from 0.0025 (25%) to 0.0010 (10%) so Primal Pact + Primal Resonance buffs
    // make genuine native primal summons dramatically stronger without letting Primal Call / Proto Bahamut spiral out of control.
    internal const double SkyfallSbaSynergyRate = 0.0004;
    internal const double PhantomFlurrySkillSynergyRate = 0.0025;
    internal const double SummonAttackSynergyRate = 0.0010;

    internal static double SpellSynergy(UpgradeId id, Progression progression) => id switch
    {
        // Gentle Skyfall / Bahamut's Judgment SBA synergy (+8% per Skybound Surge rank -> +40% at Lv.5, +62% with Skybound 10/10)
        UpgradeId.Skyfall => 1.0 + progression.SbaDamageBonus * SkyfallSbaSynergyRate,
        // Phantom Flurry scales with Skill DMG bonus (+13.75% per Arcane Arts rank + Meta Skill DMG)
        UpgradeId.PhantomFlurry => 1.0 + progression.SkillDamageBonus * PhantomFlurrySkillSynergyRate,
        // Primal Call and Proto Bahamut receive a reduced share (0.10% power per 1% bonus, down from 0.25%) so native summons stay dominant.
        UpgradeId.PrimalCall or UpgradeId.ProtoBahamut => 1.0 + progression.SummonDamageBonus * SummonAttackSynergyRate,
        // World Sphere scales gently with Spell Echo Multicast Chance (+6% per Spell Echo rank -> +30% at Lv.5)
        UpgradeId.WorldSphere => 1.0 + progression.MulticastChance * 0.5,
        // Event Horizon scales with Magnetism (+8% per rank -> +40% at Lv.5)
        UpgradeId.EventHorizon => 1.0 + 0.08 * progression.Rank(UpgradeId.Magnetism),
        // Prism Fracture scales gently with Fortune / Luck (+12% per +100% Luck bonus)
        UpgradeId.PrismFracture => 1.0 + Math.Max(0f, progression.Luck - 1f) * 0.12,
        _ => 1.0
    };

    // Back-compat alias kept for existing tests.
    internal static double SkyfallSbaSynergy(UpgradeId id, Progression progression) =>
        id == UpgradeId.Skyfall ? SpellSynergy(id, progression) : 1.0;

    private static readonly Spell[] Spells =
    [
        // (Id, Marker, Lv5CooldownSeconds, EvolvedCooldownSeconds (~12% cut vs Lv.5), AttackFactor, BaseDamageCap)
        new(UpgradeId.Lapide, MarkerKind.Lapide, 64.125f, 56.475f, 60.75f, 4_556_250),
        new(UpgradeId.SwordBarrage, MarkerKind.SwordBarrage, 49.5f, 43.65f, 48.375f, 4_387_500),
        new(UpgradeId.Whirlwind, MarkerKind.Whirlwind, 35.55f, 31.275f, 50.45625f, 4_269_375),
        new(UpgradeId.AbyssalChain, MarkerKind.AbyssalChain, 43.2f, 38.025f, 58.05f, 4_374_000),
        new(UpgradeId.FlamePillar, MarkerKind.FlamePillar, 70.875f, 62.325f, 72.0f, 5_695_313),
        new(UpgradeId.EarthShatter, MarkerKind.EarthShatter, 72.0f, 63.45f, 97.2f, 7_695_000),
        new(UpgradeId.Skyfall, MarkerKind.Skyfall, 64.125f, 56.475f, 69.03f, 4_911_750),
        new(UpgradeId.PhantomFlurry, MarkerKind.PhantomFlurry, 49.5f, 43.65f, 7.3125f, 1_125_000),
        new(UpgradeId.PrimalCall, MarkerKind.PrimalCall, 66.375f, 58.5f, 76.95f, 5_805_000),
        new(UpgradeId.WorldSphere, MarkerKind.WorldSphere, 56.25f, 49.5f, 7.425f, 1_215_000),
        new(UpgradeId.GatekeeperSpin, MarkerKind.GatekeeperSpin, 42.75f, 37.575f, 10.125f, 1_260_000),
        new(UpgradeId.EventHorizon, MarkerKind.EventHorizon, 58.0f, 51.0f, 13.0f, 1_650_000),
        new(UpgradeId.PrismFracture, MarkerKind.PrismFracture, 54.0f, 47.5f, 52.0f, 4_200_000),
        new(UpgradeId.Stormcaller, MarkerKind.Stormcaller, 46.0f, 40.5f, 42.0f, 3_650_000),
        new(UpgradeId.ResonanceRing, MarkerKind.ResonanceRing, 48.0f, 42.2f, 23.6f, 2_478_000),
        new(UpgradeId.ProtoBahamut, MarkerKind.ProtoBahamut, 60.0f, 52.5f, 13.44f, 3_990_000)
    ];

    private readonly int[] _nextCast = new int[Spells.Length];
    private readonly int[] _castDuration = new int[Spells.Length];
    private Target[] _targets;
    private const int VisualWaitTicks = 10;
    private readonly List<Impact> _pending = new(MaxPendingCasts);
    private readonly List<PendingMulticast> _multicastQueue = new(MaxPendingCasts);
    private readonly Cue[] _cues;
    private int _nextCue;
    private uint _rollState = 0x9e3779b9u;

    public SpellScheduler(int maximumActors)
    {
        _targets = new Target[maximumActors];
        _cues = new Cue[Math.Max(48, maximumActors * 2)];
    }

    public int Casts { get; private set; }
    public int Multicasts { get; private set; }
    internal long DamageDealt { get; private set; }

    public int Hits { get; private set; }
    public int Refused { get; private set; }
    public bool AutoCastEnabled { get; set; } = true;
    public bool ForceMulticast { get; set; }
    public float ExternalCooldownMultiplier { get; set; } = 1f;

    public void ResetCooldown(UpgradeId id)
    {
        int idx = (int)id;
        if ((uint)idx < (uint)_nextCast.Length)
            _nextCast[idx] = 0;
    }

    public void ResetAllCooldowns() => Array.Clear(_nextCast);

    public void ShaveOtherCooldowns(UpgradeId excludeSpell, int shaveTicks)
    {
        if (shaveTicks <= 0) return;
        int exclude = (int)excludeSpell;
        for (int i = 0; i < _nextCast.Length; i++)
        {
            if (i == exclude || _nextCast[i] <= 0) continue;
            _nextCast[i] = Math.Max(0, _nextCast[i] - shaveTicks);
        }
    }

    public bool CastLowestCooldownAutoSpell(IGameBridge game, GameFrame frame, Progression progression, ReadOnlySpan<LiveEnemy> live, int tick)
    {
        if (!game.CanDamage || !frame.CombatAllowed || live.IsEmpty || frame.PlayerAttack <= 0 || !Encounters.ValidPosition(frame.PlayerPosition))
            return false;
        int bestIdx = -1;
        float bestCd = float.MaxValue;
        for (int i = 0; i < Spells.Length; i++)
        {
            int r = progression.Rank(Spells[i].Id);
            if (r <= 0) continue;
            float cd = BaseCooldownForRank(Spells[i].Id, r, progression.Evolved(Spells[i].Id));
            if (cd < bestCd) { bestCd = cd; bestIdx = i; }
        }
        if (bestIdx < 0 || _pending.Count >= MaxPendingCasts) return false;
        var spell = Spells[bestIdx];
        int rank = progression.Rank(spell.Id);
        bool evolved = progression.Evolved(spell.Id);
        int perHit = ComputeSpellHit(frame, progression, spell, rank, evolved, progression.BonusAmount, out int spellCap);
        int tier = evolved ? 3 : rank >= 4 ? 2 : 1;
        var targets = SortedTargets(frame, live);
        if (!PlanImpact(game, frame.PlayerPosition, spell, rank, evolved, progression.AreaScale, progression.BonusAmount, perHit, targets, tier, tick, out var impact, isEcho: false, isThirdEcho: false, spellCap: spellCap))
            return false;
        LaunchImpact(game, spell, impact, tier, tick);
        Casts++;
        progression.Rolan?.OnAutoCastFired(spell.Id, isEcho: false, game, frame, progression, this, tick, out _);
        return true;
    }

    public bool CastImmediate(IGameBridge game, GameFrame frame, Progression progression, ReadOnlySpan<LiveEnemy> live, UpgradeId id, int tick)
    {
        int idx = (int)id;
        if ((uint)idx >= (uint)Spells.Length || !game.CanDamage || !frame.CombatAllowed ||
            live.IsEmpty || frame.PlayerAttack <= 0 || !Encounters.ValidPosition(frame.PlayerPosition))
            return false;

        // F5 CAST is a request for just this spell. Don't run unrelated ready spells,
        // drain another spell's echo, or clear the old cooldown if admission fails.
        int rank = progression.Rank(id);
        if (!TryCastBase(game, frame, progression, SortedTargets(frame, live), idx, Math.Max(1, rank), tick))
            return false;
        if (rank == 0) progression.SetSpellSandbox(id, 1, false);
        return true;
    }

    private ReadOnlySpan<Target> SortedTargets(GameFrame frame, ReadOnlySpan<LiveEnemy> live)
    {
        if (_targets.Length < live.Length)
            _targets = new Target[live.Length];
        var targets = _targets.AsSpan(0, live.Length);
        for (int i = 0; i < live.Length; i++)
        {
            var offset = live[i].Position - frame.PlayerPosition;
            targets[i] = new Target(live[i].Key, offset.LengthSquared(), i);
        }
        targets.Sort(static (left, right) =>
        {
            int distance = left.DistanceSquared.CompareTo(right.DistanceSquared);
            return distance == 0 ? left.Order.CompareTo(right.Order) : distance;
        });
        return targets;
    }

    public void Cast(IGameBridge game, GameFrame frame, Progression progression, ReadOnlySpan<LiveEnemy> live, int tick)
    {
        if (!game.CanDamage || !frame.CombatAllowed) return;
        ResolveImpacts(game, frame.PlayerPosition, progression, live, tick);
        if (live.IsEmpty || !game.CanDamage || frame.PlayerAttack <= 0 || !Encounters.ValidPosition(frame.PlayerPosition))
            return;

        if (progression.Rolan?.TryConsumeConduitFreeCast() == true)
            CastLowestCooldownAutoSpell(game, frame, progression, live, tick);

        if (!AutoCastEnabled && _multicastQueue.Count == 0)
            return;
        bool ready = _multicastQueue.Count > 0;
        if (AutoCastEnabled && !ready)
        {
            for (int i = 0; i < Spells.Length; i++)
            {
                if (tick >= _nextCast[i] && progression.Rank(Spells[i].Id) > 0)
                {
                    ready = true;
                    break;
                }
            }
        }
        if (!ready)
        {
            for (int m = 0; m < _multicastQueue.Count; m++)
            {
                if (tick >= _multicastQueue[m].DueTick)
                {
                    ready = true;
                    break;
                }
            }
        }
        if (!ready)
            return;

        var targets = SortedTargets(frame, live);

        float area = progression.AreaScale;
        int amount = progression.BonusAmount;

        // 1. Fire any due staggered Multicast echoes first (re-evaluating live targets; never chains into further echoes).
        for (int m = 0; m < _multicastQueue.Count;)
        {
            var echo = _multicastQueue[m];
            if (tick < echo.DueTick)
            {
                m++;
                continue;
            }
            _multicastQueue.RemoveAt(m);
            var spell = Spells[echo.SpellIndex];
            int rank = progression.Rank(spell.Id);
            if (rank <= 0 || _pending.Count >= MaxPendingCasts)
                continue;
            bool evolved = progression.Evolved(spell.Id);
            int perHit = ComputeSpellHit(frame, progression, spell, rank, evolved, amount, out int spellCap);
            int tier = evolved ? 3 : rank >= 4 ? 2 : 1;
            if (!PlanImpact(game, frame.PlayerPosition, spell, rank, evolved, area, amount, perHit, targets, tier, tick, out var echoImpact, isEcho: true, isThirdEcho: echo.IsThirdEcho, spellCap: spellCap))
                continue;
            Casts++;
            Multicasts++;
            LaunchImpact(game, spell, echoImpact, tier, tick);
            progression.Rolan?.OnAutoCastFired(spell.Id, isEcho: true, game, frame, progression, this, tick, out _);
        }

        // 2. Fire ready base cooldown casts and roll Multicast Chance for staggered echoes.
        if (!AutoCastEnabled) return;
        for (int i = 0; i < Spells.Length; i++)
        {
            int rank = progression.Rank(Spells[i].Id);
            if (tick >= _nextCast[i] && rank > 0)
                TryCastBase(game, frame, progression, targets, i, rank, tick);
        }
    }

    private bool TryCastBase(IGameBridge game, GameFrame frame, Progression progression, ReadOnlySpan<Target> targets,
        int i, int rank, int tick)
    {
        if (_pending.Count >= MaxPendingCasts) return false;
        var spell = Spells[i];
        bool evolved = progression.Evolved(spell.Id);
        int amount = progression.BonusAmount;
        int perHit = ComputeSpellHit(frame, progression, spell, rank, evolved, amount, out int spellCap);
        int tier = evolved ? 3 : rank >= 4 ? 2 : 1;
        if (!PlanImpact(game, frame.PlayerPosition, spell, rank, evolved, progression.AreaScale, amount, perHit, targets, tier, tick, out var impact, isEcho: false, isThirdEcho: false, spellCap: spellCap))
            return false;

        LaunchImpact(game, spell, impact, tier, tick);
        float baseCooldown = BaseCooldownForRank(spell.Id, rank, evolved);
        float externalCooldown = float.IsFinite(ExternalCooldownMultiplier)
            ? Math.Clamp(ExternalCooldownMultiplier, 0.5f, 2.0f)
            : 1f;
        _castDuration[i] = Math.Max(2, (int)Math.Ceiling(baseCooldown * progression.Cooldown * externalCooldown * RunDirector.TicksPerSecond));
        _nextCast[i] = tick + _castDuration[i];
        Casts++;

        bool fireEchoVolley = false;
        progression.Rolan?.OnAutoCastFired(spell.Id, isEcho: false, game, frame, progression, this, tick, out fireEchoVolley);
        if (fireEchoVolley)
            TryFireEchoConvergenceVolley(game, frame.PlayerPosition, spell, perHit, spellCap, progression.AreaScale, targets, tier, tick);

        float multicastChance = ForceMulticast ? 1f : progression.MulticastChance;
        if (multicastChance > 0f && _multicastQueue.Count < MaxPendingCasts &&
            (multicastChance >= 1f || NextUnitFloat() < multicastChance))
        {
            _multicastQueue.Add(new PendingMulticast(i, tick + MulticastDelayTicks, IsThirdEcho: false));
            float thirdChance = progression.ThirdEchoChance;
            if (thirdChance > 0f && _multicastQueue.Count < MaxPendingCasts &&
                (thirdChance >= 1f || NextUnitFloat() < thirdChance))
                _multicastQueue.Add(new PendingMulticast(i, tick + MulticastDelayTicks * 2, IsThirdEcho: true));
        }
        return true;
    }

    private void TryFireEchoConvergenceVolley(
        IGameBridge game, Vector3 playerPosition, Spell spell, int damage, int spellCap,
        float area, ReadOnlySpan<Target> targets, int tier, int tick)
    {
        if (_pending.Count >= MaxPendingCasts) return;
        const float maxDistSq = 18f * 18f;
        long bestMaxHp = -1;
        Vector3 bestPos = default;
        bool found = false;
        for (int i = 0; i < targets.Length; i++)
        {
            if (targets[i].DistanceSquared > maxDistSq) break;
            if (!game.TryRead(targets[i].Key, out var s) || s.HitPoints <= 0 || !Encounters.ValidPosition(s.Position)) continue;
            if (s.MaxHitPoints > bestMaxHp)
            {
                bestMaxHp = s.MaxHitPoints;
                bestPos = s.Position;
                found = true;
            }
        }
        if (!found) return;
        var site = new ImpactSite(bestPos);
        var volley = new Impact(spell.Marker, [site], 4.2f * area, damage, ApplyGlaciate: false,
            tick, ImpactDelayTicks(spell.Marker, tier), TargetLimit: int.MaxValue,
            Evolved: tier >= 3, Tier: tier, AreaScale: area, SpellId: spell.Id, SpellDamageCap: spellCap);
        LaunchImpact(game, spell, volley, tier, tick);
    }

    private int ComputeSpellHit(GameFrame frame, Progression progression, Spell spell, int rank, bool evolved, int amount, out int computedCap)
    {
        double amountBonus = spell.Id is UpgradeId.Whirlwind or UpgradeId.EarthShatter or UpgradeId.ResonanceRing ? 1.0 + 0.10 * amount : 1.0;
        double synergy = SpellSynergy(spell.Id, progression);
        var build = frame.Build.Attack > 0 ? frame.Build : new PlayerBuildStats(frame.PlayerAttack, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
        double skillBonusMult = 1.0 + (build.SkillDamageBonus + build.OvermasteryBonus) / 100.0;
        double rawHit = build.Attack * (double)spell.AttackFactor * (1.0 + (rank - 1) * 0.25) *
            progression.Might * (evolved ? 1.55 : 1.0) * amountBonus * synergy * skillBonusMult;

        // Real Relink Crit Rate roll (Fortune/Luck grants +5% crit per +100% luck bonus; Prism Fracture adds +25%/+50%)
        float luckCritBonus = Math.Max(0f, progression.Luck - 1f) * 5f;
        float spellCritBonus = spell.Id == UpgradeId.PrismFracture ? (evolved ? 50f : 25f) : 0f;
        float totalCritRate = Math.Max(0f, build.CritRate) + luckCritBonus + spellCritBonus;
        float critChance = Math.Clamp(totalCritRate, 0f, 100f);
        bool didCrit = critChance >= 100f || (critChance > 0f && NextUnitFloat() * 100f < critChance);

        // Real Relink Damage Cap scaling (Skill Cap + Normal Cap + Survivor Might + Evolution)
        double capMult = 1.0 + (build.SkillCapBonus + build.NormalCapBonus * 0.5) / 100.0;
        double damageCap = spell.BaseDamageCap * capMult * progression.DamageCapScale * synergy * (1.0 + (rank - 1) * 0.75) * (evolved ? 1.6 : 1.0);
        computedCap = (int)Math.Clamp(Math.Round(damageCap), 1, MaxDamage);
        bool duplicatorEx = progression.Rolan?.IsEx(UpgradeId.Amount) == true;
        double cappedHit = Math.Min(rawHit, damageCap) * CenterOverflowMultiplier(spell.Id, rank, evolved, amount, duplicatorEx);

        // Uncapped Crit Damage applies post-cap in Chaos Survivors so Crit Dmg never gets swallowed by Damage Cap.
        if (didCrit)
            cappedHit *= 1.20 + Math.Max(0.0, build.CritDamage) / 100.0;

        // Excess Crit Rate above 100% becomes +% post-cap bonus damage that ignores the damage cap.
        double excessCritMult = CritOverflow.PostCapMultiplier(totalCritRate);
        if (excessCritMult > 1.0)
            cappedHit *= excessCritMult;

        // Real Relink Supplementary Damage proc (+20% bonus hit bypassing the main cap)
        if (build.SupplementaryChance > 0f && NextUnitFloat() < build.SupplementaryChance)
            cappedHit *= 1.20;

        return (int)Math.Clamp(Math.Round(cappedHit), 1, MaxDamage);
    }

    private void LaunchImpact(IGameBridge game, Spell spell, Impact impact, int tier, int tick)
    {
        if (impact.SlashCount > 0)
        {
            StartGatekeeperSlash(game, impact, impact.Sites[0], tick);
        }
        else if (impact.IsChain)
        {
            // Hop 0 spawns immediately with a crisp lower-glare tier (save huge Tier-3 burst for lucky deep chains).
            var first = impact.Sites[0];
            int firstTier = impact.Evolved ? 2 : 1;
            first.Visual = game.SpawnSpellEffect(spell.Marker, first.Position, impact.Radius, 1f, firstTier, playSound: true);
            if (first.Visual.State != SpellVisualState.Pending)
                first.DueTick = tick + impact.DelayTicks;
        }
        else
        {
            var marker = impact.IsProtoBahamut && impact.Evolved ? MarkerKind.ProtoBahamutEvo : spell.Marker;
            for (int c = 0; c < impact.Sites.Length; c++)
            {
                var site = impact.Sites[c];
                site.Visual = game.SpawnSpellEffect(marker, site.Position, impact.Radius, 1f, tier, playSound: c == 0);
                if (site.Visual.State != SpellVisualState.Pending)
                {
                    site.StartTick = tick;
                    site.DueTick = tick + impact.DelayTicks;
                }
            }
        }
        _pending.Add(impact);
    }

    // pl1500 #5003 starts its explosion at 55 frames, rounded to the 10 Hz damage scheduler.
    internal const int FlamePalmImpactTicks = 9;

    // Native chain-burst impact timing from SpecialArtsManager::Update, rounded to 10 Hz.
    // Lapide uses the configured landing cue, shared with the native presentation bridge.
    internal static int ImpactDelayTicks(MarkerKind kind, int tier) => kind switch
    {
        MarkerKind.Lapide => 13,
        MarkerKind.SwordBarrage or MarkerKind.Whirlwind => tier == 2 ? 11 : 10,
        MarkerKind.AbyssalChain => 10,
        MarkerKind.FlamePillar => tier == 1 ? 10 : 16,
        MarkerKind.EarthShatter => tier == 1 ? 10 : 17,
        MarkerKind.Skyfall => tier == 1 ? 10 : 16,
        MarkerKind.PhantomFlurry => tier >= 3 ? FlurryEvolvedDurationTicks : FlurryBaseDurationTicks,
        MarkerKind.PrimalCall => tier == 1 ? 10 : 15,
        MarkerKind.WorldSphere => tier >= 3 ? WorldSphereEvolvedDurationTicks : WorldSphereBaseDurationTicks,
        MarkerKind.EventHorizon => tier >= 3 ? EventHorizonEvolvedDurationTicks : EventHorizonBaseDurationTicks,
        MarkerKind.PrismFracture => PrismAftershockTicks,
        MarkerKind.Stormcaller => tier >= 3 ? StormEvolvedClapTicks : 2,
        MarkerKind.ResonanceRing => tier >= 3 ? ResonanceEvolvedPulseTicks[^1] : ResonanceBasePulseTicks[^1],
        MarkerKind.ProtoBahamut => ProtoBahamutBaseBurstTicks,
        MarkerKind.ProtoBahamutEvo => ProtoBahamutEvoBurstTicks,
        MarkerKind.GatekeeperSpin => GatekeeperImpactDelayTicks,
        // FSM-verified hit timing for all 13 dedicated character/boss skill Rune VFX (10 Hz ticks):
        MarkerKind.RuneExplosiveCounter or MarkerKind.RuneCrimsonRetribution or MarkerKind.RuneBerserkersHeart or MarkerKind.RuneAdamantBulwark => 1,
        MarkerKind.RuneTempestSurge or MarkerKind.RuneAegisPulse or MarkerKind.RuneGlacialNova or
            MarkerKind.RuneExecutionersMark or MarkerKind.RuneReapersHarvest or MarkerKind.RunePrimalEcho => 2,
        MarkerKind.RuneChainLightning => 10,   // pl0400 #5010 Io Lightning (deleySecond_=1.0s)
        MarkerKind.RuneSiphoningFang => 11,    // pl2900 #11 Fediel Malice Finish (deleySecond_=1.05s)
        MarkerKind.RuneAstralOverdrive => 12,  // pl0400 #512 Io Stargaze III (deleySecond_=1.15s)
        MarkerKind.RuneProc => tier == 1 ? 10 : 16,
        // Binary-verified Hero/Boss/Summon Skill Mastery VFX impact delays (10 Hz ticks):
        MarkerKind.MasteryGallanzaCataclysm => 3, // em2000 #8116 (0x1fb4) huge explosion peak at 15f (~0.25-0.30s)
        MarkerKind.MasteryGallanzaSpearSurge or MarkerKind.MasteryGallanzaSpinTremor or MarkerKind.MasteryEugenDemolition or
            MarkerKind.MasterySakuraFlash or MarkerKind.MasteryAlchemyCollapse or MarkerKind.MasterySpiritTempest or
            MarkerKind.MasteryParadiseJudgment or MarkerKind.MasteryChaosLegion => 2,
        MarkerKind.MasteryCrescentRend or MarkerKind.MasteryOuroborosSigil or MarkerKind.MasteryAstralEdge or
            MarkerKind.MasteryCrimsonFlare or MarkerKind.MasteryInfernoLances or MarkerKind.MasteryOrbitalVoid or
            MarkerKind.MasteryPlasmaSurge or MarkerKind.MasteryAetherBarrage or MarkerKind.MasteryAbyssalKarma or
            MarkerKind.MasteryGlacialHowl or MarkerKind.MasteryFrostFang or
            MarkerKind.MasteryCoreShockBlast or MarkerKind.MasteryEustaceThunderBurst or MarkerKind.MasteryEugenCausticHaze => 1,
        // 2026-11-28 hero-matched Mastery VFX (charge-ups skipped at spawn, so the hit lands with the visible strike):
        MarkerKind.MasterySiegfriedEbonQuake or MarkerKind.MasteryRackamOverpressure => 2,     // em0005 #3002 / pl0500 #1051 build over ~0.1-0.2s
        MarkerKind.MasterySiegfriedRockBurst or MarkerKind.MasterySiegfriedWyrmCleave or
            MarkerKind.MasteryKatalinaFrostSlash or MarkerKind.MasteryKatalinaGlacialBurst or
            MarkerKind.MasteryRackamPiercingRound or MarkerKind.MasteryRackamPowderkeg or
            MarkerKind.MasteryIoStarlightPulse or MarkerKind.MasteryIoFlameBurst or MarkerKind.MasteryIoStormBolt or
            MarkerKind.MasteryIoPrismaticVortex or MarkerKind.MasteryIoCelestialNova => 1,
        MarkerKind.MasteryGhandagozaFlamePalm => FlamePalmImpactTicks,
        MarkerKind.MasteryRosettaBriar or MarkerKind.MasteryCharlottaBeam or MarkerKind.MasteryVaneEruption => 2,
        MarkerKind.MasteryRosettaLash or MarkerKind.MasteryCharlottaPulse or MarkerKind.MasteryGhandagozaShockwave or
            MarkerKind.MasteryNarmayaCrescent or MarkerKind.MasteryLancelotIceBurst or MarkerKind.MasteryVaneCounter or
            MarkerKind.MasteryPercivalWave or MarkerKind.MasteryPercivalVortex => 1,
        _ when MasteryPresentation.TryGet(kind, out _) => 1,
        _ => 10
    };

    private bool PlanImpact(IGameBridge game, Vector3 playerPosition, Spell spell, int rank, bool evolved, float area, int amount, int damage,
        ReadOnlySpan<Target> targets, int tier, int tick, out Impact impact, bool isEcho = false, bool isThirdEcho = false, int spellCap = 0)
    {
        impact = null!;
        if (spell.Id == UpgradeId.AbyssalChain)
        {
            if (targets.Length == 0)
                return false;
            float hopRange = (evolved ? 15f : 12f) * area;
            float blastRadius = (evolved ? 5.0f : 3.6f) * area;
            int maxHops = evolved ? MaxEvolvedChainHops : MaxBaseChainHops;
            int hopDelayTicks = evolved ? 3 : 4; // 0.3s evolved / 0.4s base spacing to keep visuals readable
            float escalation = evolved ? 0.30f : 0.20f;

            // Roll a modest, geometrically decaying chance for each additional AoE chain hop
            // so most casts stay visually crisp (1-2 explosions) with exciting rarer multi-chain jackpots.
            int totalHops = 1;
            while (totalHops < maxHops && NextUnitFloat() < ChainHopChance(evolved, rank, amount, totalHops))
                totalHops++;

            // Lock Hop 0 onto the nearest living enemy with a valid position.
            ActorKey firstKey = default;
            Vector3 firstPos = default;
            bool foundFirst = false;
            for (int i = 0; i < targets.Length; i++)
            {
                if (!game.TryRead(targets[i].Key, out var s) || s.HitPoints <= 0 || !Encounters.ValidPosition(s.Position))
                    continue;
                firstKey = targets[i].Key;
                firstPos = s.Position;
                foundFirst = true;
                break;
            }
            if (!foundFirst) return false;

            var chainSites = new ImpactSite[totalHops];
            chainSites[0] = new ImpactSite(firstPos) { SpawnTick = tick, HopIndex = 0 };
            for (int h = 1; h < totalHops; h++)
                chainSites[h] = new ImpactSite(firstPos) { SpawnTick = tick + h * hopDelayTicks, HopIndex = h };

            impact = new Impact(spell.Marker, chainSites, blastRadius, damage, ApplyGlaciate: false,
                tick, ImpactDelayTicks(spell.Marker, tier), TargetLimit: int.MaxValue,
                IsChain: true, Evolved: evolved, Tier: tier, ChainHopRange: hopRange, ChainEscalation: escalation,
                SpellId: spell.Id, IsEcho: isEcho, IsThirdEcho: isThirdEcho, SpellDamageCap: spellCap)
            {
                SpawnedChainHops = 1,
                LastChainPos = firstPos
            };
            impact.VisitedChainKeys.Add(firstKey);
            return true;
        }

        if (spell.Id == UpgradeId.GatekeeperSpin)
        {
            float sweepRadius = GatekeeperRadius(rank, evolved) * area;
            float reachSquared = sweepRadius * sweepRadius + GatekeeperHeightTolerance * GatekeeperHeightTolerance;
            foreach (var target in targets)
            {
                if (target.DistanceSquared > reachSquared) break;
                if (!game.TryRead(target.Key, out var sample) || sample.HitPoints <= 0 ||
                    !WithinGatekeeperSweep(sample.Position, playerPosition, sweepRadius)) continue;
                impact = new Impact(spell.Marker, [new ImpactSite(playerPosition)], sweepRadius, damage,
                    ApplyGlaciate: false, tick, GatekeeperImpactDelayTicks, TargetLimit: int.MaxValue,
                    Evolved: evolved, SlashCount: GatekeeperSlashCount(rank, evolved, amount),
                    SpellId: spell.Id, IsEcho: isEcho, IsThirdEcho: isThirdEcho, SpellDamageCap: spellCap);
                return true;
            }
            return false;
        }

        // All other spells pick living enemies within their own reach, not a fixed map point.
        // Area spells use a wider radius; targeted spells use multiple separate centers.
        var (reach, radius, count) = spell.Id switch
        {
            UpgradeId.Lapide => (evolved ? 24f : 18f, 3f + 0.35f * rank + (evolved ? 1.5f : 0f), 1 + rank + amount + (evolved ? 4 : 0)),
            UpgradeId.SwordBarrage => (evolved ? 26f : 20f, 2.6f + 0.3f * rank + (evolved ? 1.2f : 0f), 2 + rank + amount + (evolved ? 4 : 0)),
            UpgradeId.Whirlwind => (4.5f + 0.7f * rank + (evolved ? 3.5f : 0f), 4.5f + 0.7f * rank + (evolved ? 3.5f : 0f), 1),
            UpgradeId.FlamePillar => (evolved ? 28f : 22f, 3.5f + 0.45f * rank + (evolved ? 2f : 0f), 1 + (rank + 1) / 2 + amount + (evolved ? 2 : 0)),
            UpgradeId.EarthShatter => (6f + 0.85f * rank + (evolved ? 4f : 0f), 6f + 0.85f * rank + (evolved ? 4f : 0f), 1),
            UpgradeId.Skyfall => (evolved ? 30f : 24f, 4.2f + 0.55f * rank + (evolved ? 2.5f : 0f), 1 + (rank + 1) / 2 + amount + (evolved ? 2 : 0)),
            UpgradeId.PhantomFlurry => (evolved ? 26f : 21f, 3.2f + 0.4f * rank + (evolved ? 2.0f : 0f), 2 + rank + amount + (evolved ? 3 : 0)),
            UpgradeId.PrimalCall => (evolved ? 30f : 24f, 4.5f + 0.55f * rank + (evolved ? 2.5f : 0f), 1 + (rank + 1) / 2 + amount + (evolved ? 1 : 0)),
            UpgradeId.WorldSphere => (evolved ? 28f : 22f, 5.0f + 0.45f * rank + (evolved ? 2.5f : 0f), 1 + (rank - 1) / 2 + amount + (evolved ? 1 : 0)),
            UpgradeId.EventHorizon => (evolved ? 28f : 22f, 4.2f + 0.40f * rank + (evolved ? 2.0f : 0f), 1 + (rank - 1) / 2 + amount + (evolved ? 1 : 0)),
            UpgradeId.PrismFracture => (evolved ? 28f : 22f, 3.5f + 0.35f * rank + (evolved ? 1.8f : 0f), 1 + rank + amount + (evolved ? 2 : 0)),
            UpgradeId.Stormcaller => (evolved ? 32f : 26f, 3.0f + 0.30f * rank + (evolved ? 1.8f : 0f), 2 + rank + amount + (evolved ? 3 : 0)),
            UpgradeId.ResonanceRing => (5.0f + 0.60f * rank + (evolved ? 3.0f : 0f), 5.0f + 0.60f * rank + (evolved ? 3.0f : 0f), 1),
            UpgradeId.ProtoBahamut => (evolved ? 34f : 30f, 11.0f, 1),
            _ => throw new ArgumentOutOfRangeException(nameof(spell))
        };
        reach *= area;
        radius *= area;
        int eligible = 0;
        while (eligible < targets.Length && targets[eligible].DistanceSquared <= reach * reach) eligible++;
        if (eligible == 0) return false;
        Span<int> indices = stackalloc int[eligible];
        for (int i = 0; i < eligible; i++) indices[i] = i;
        Span<Vector3> selected = stackalloc Vector3[MaxCenters];
        Span<ActorKey> selectedKeys = stackalloc ActorKey[MaxCenters];
        int used = 0;
        int want = Math.Min(count, MaxCenters);
        // Self-centered AoE spells (Whirlwind, Earth Shatter, Resonance Ring) detonate directly around the player when foes are in range.
        if (spell.Id is UpgradeId.Whirlwind or UpgradeId.EarthShatter or UpgradeId.ResonanceRing)
        {
            for (int i = 0; i < eligible; i++)
            {
                if (!game.TryRead(targets[i].Key, out var actor) || actor.HitPoints <= 0 ||
                    !Encounters.ValidPosition(actor.Position) || Vector3.DistanceSquared(actor.Position, playerPosition) > reach * reach)
                    continue;
                selected[0] = playerPosition;
                used = 1;
                break;
            }
        }
        else
        {
            // Skyfall, Primal Call, and Proto Bahamut prioritize the toughest (highest MaxHP) living enemy in range first.
            if (spell.Id is UpgradeId.Skyfall or UpgradeId.PrimalCall or UpgradeId.ProtoBahamut)
            {
                int bestIdx = -1;
                long bestMaxHp = -1;
                Vector3 bestSite = default;
                ActorKey bestKey = default;
                for (int i = 0; i < eligible; i++)
                {
                    if (!game.TryRead(targets[i].Key, out var s) || s.HitPoints <= 0) continue;
                    if (!Encounters.ValidPosition(s.Position) || Vector3.DistanceSquared(s.Position, playerPosition) > reach * reach) continue;
                    if (s.MaxHitPoints > bestMaxHp)
                    {
                        bestMaxHp = s.MaxHitPoints;
                        bestIdx = i;
                        bestSite = s.Position;
                        bestKey = targets[i].Key;
                    }
                }
                if (bestIdx >= 0)
                {
                    selected[used] = bestSite;
                    selectedKeys[used] = bestKey;
                    used++;
                    (indices[0], indices[bestIdx]) = (indices[bestIdx], indices[0]);
                }
            }
            int startIndex = used;
            for (int i = startIndex; i < eligible && used < want; i++)
            {
                int j = i + (int)(NextUnitFloat() * (eligible - i));
                (indices[i], indices[j]) = (indices[j], indices[i]);
                var key = targets[indices[i]].Key;
                if (!game.TryRead(key, out var sample) || sample.HitPoints <= 0) continue;
                var site = sample.Position;
                if (!Encounters.ValidPosition(site) || Vector3.DistanceSquared(site, playerPosition) > reach * reach) continue;
                bool overlap = false;
                for (int c = 0; c < used; c++)
                    if (Vector3.DistanceSquared(site, selected[c]) < radius * radius * 0.25f) { overlap = true; break; }
                if (!overlap)
                {
                    selected[used] = site;
                    selectedKeys[used] = key;
                    used++;
                }
            }
        }
        if (used == 0) return false;
        var sites = new ImpactSite[used];
        for (int i = 0; i < used; i++) sites[i] = new ImpactSite(selected[i]);
        // Uncapped enemy hit count: every living enemy inside an impact radius is damaged.
        bool isFlurry = spell.Id == UpgradeId.PhantomFlurry;
        bool isWorldSphere = spell.Id == UpgradeId.WorldSphere;
        bool isLapide = spell.Id == UpgradeId.Lapide;
        bool isEventHorizon = spell.Id == UpgradeId.EventHorizon;
        bool isPrismFracture = spell.Id == UpgradeId.PrismFracture;
        bool isStormTwoPhase = spell.Id == UpgradeId.Stormcaller && evolved;
        bool isResonanceRing = spell.Id == UpgradeId.ResonanceRing;
        bool isProtoBahamut = spell.Id == UpgradeId.ProtoBahamut;
        var marker = isProtoBahamut && evolved ? MarkerKind.ProtoBahamutEvo : spell.Marker;
        impact = new Impact(marker, sites, radius, damage,
            spell.Id == UpgradeId.EarthShatter || (spell.Id == UpgradeId.SwordBarrage && evolved) || (isWorldSphere && evolved) || (isEventHorizon && evolved),
            tick, ImpactDelayTicks(marker, tier), TargetLimit: int.MaxValue,
            Evolved: evolved, Tier: tier, IsFlurry: isFlurry, IsWorldSphere: isWorldSphere, IsLapide: isLapide,
            IsEventHorizon: isEventHorizon, IsPrismFracture: isPrismFracture, IsStormTwoPhase: isStormTwoPhase,
            IsResonanceRing: isResonanceRing, IsProtoBahamut: isProtoBahamut, AreaScale: area,
            SpellId: spell.Id, IsEcho: isEcho, IsThirdEcho: isThirdEcho, SpellDamageCap: spellCap);
        return true;
    }

    private void ResolveImpacts(IGameBridge game, Vector3 playerPosition, Progression progression, ReadOnlySpan<LiveEnemy> live, int tick)
    {
        Span<int> dueSites = stackalloc int[MaxCenters];
        Span<int> dropDueSites = stackalloc int[MaxCenters];
        Span<int> burstDueSites = stackalloc int[MaxCenters];
        for (int i = 0; i < _pending.Count;)
        {
            var impact = _pending[i];
            if (impact.SlashCount > 0)
            {
                if (ResolveGatekeeperSpin(game, playerPosition, progression, live, impact, tick)) _pending.RemoveAt(i);
                else i++;
                continue;
            }
            if (impact.IsChain)
            {
                bool chainOutstanding = false;
                float hopRangeSq = impact.ChainHopRange * impact.ChainHopRange;
                for (int h = 0; h < impact.Sites.Length; h++)
                {
                    var site = impact.Sites[h];
                    if (site.Resolved) continue;

                    // Spawn each staggered chain hop dynamically on the nearest live unvisited foe (or bounce onto a boss/survivor).
                    if (site.Visual is null)
                    {
                        if (tick < site.SpawnTick)
                        {
                            chainOutstanding = true;
                            continue;
                        }
                        if (!TryPickNextChainHop(game, live, impact.LastChainPos, hopRangeSq, impact.VisitedChainKeys, out var nextKey, out var nextPos))
                        {
                            site.Resolved = true;
                            continue;
                        }
                        site.Position = nextPos;
                        impact.LastChainPos = nextPos;
                        impact.VisitedChainKeys.Add(nextKey);
                        impact.SpawnedChainHops++;
                        bool isDeepSingularity = impact.Evolved && h >= 2 && h == impact.Sites.Length - 1;
                        float hopBlastRadius = isDeepSingularity ? impact.Radius * 1.35f : impact.Radius;
                        // Keep normal chain hops on crisp Tier 1/2 dark bursts; reserve huge Tier-3 burst for rare deep chains.
                        int hopTier = isDeepSingularity ? 3 : (impact.Evolved ? 2 : 1);
                        site.Visual = game.SpawnSpellEffect(impact.Kind, site.Position, hopBlastRadius, 1f, hopTier, playSound: isDeepSingularity);
                        if (site.Visual.State != SpellVisualState.Pending)
                            site.DueTick = tick + impact.DelayTicks;
                        chainOutstanding = true;
                        continue;
                    }

                    if (site.DueTick == 0)
                    {
                        if (site.Visual.State == SpellVisualState.Pending && tick - site.SpawnTick < VisualWaitTicks)
                        {
                            chainOutstanding = true;
                            continue;
                        }
                        if (site.Visual.State == SpellVisualState.Pending)
                            site.Visual.State = SpellVisualState.Unavailable;
                        site.DueTick = tick + impact.DelayTicks;
                    }

                    if (tick < site.DueTick)
                    {
                        chainOutstanding = true;
                        continue;
                    }

                    site.Resolved = true;
                    bool isFinisher = impact.Evolved && h >= 2 && h == impact.Sites.Length - 1;
                    float blastRad = isFinisher ? impact.Radius * 1.35f : impact.Radius;
                    float blastRadSq = blastRad * blastRad;
                    double hopMult = (1.0 + h * impact.ChainEscalation) * (isFinisher ? 1.5 : 1.0);
                    int hopDamage = (int)Math.Clamp(Math.Round(impact.Damage * hopMult), 1, MaxDamage);

                    foreach (var target in live)
                    {
                        if (Vector3.DistanceSquared(target.Position, site.Position) > blastRadSq)
                            continue;
                        if (!game.TryRead(target.Key, out var sample) || sample.HitPoints <= 0 || !Encounters.ValidPosition(sample.Position))
                            continue;
                        if (Vector3.DistanceSquared(sample.Position, site.Position) > blastRadSq)
                            continue;
                        if (!ApplySpellTargetDamage(game, progression, live, impact, site.Position, blastRad, target, sample, hopDamage, tick))
                            continue;
                    }
                }
                if (chainOutstanding) i++;
                else _pending.RemoveAt(i);
                continue;
            }
            if (impact.IsFlurry)
            {
                // Phantom Flurry (so4a00 #11 -> #12) and Evolved Aetherial Tempest (so4a00 #100 -> #101):
                // Sustained Nihilla wind gusts/tornadoes deal multi-tick DoT every 0.4s (4 ticks) until collapse:
                //   Base: 2.8s (6 ticks at 1.0x every 0.4s + final #12 gust-ending collapse at 1.5x).
                //   Evolved: 4.0s (9 ticks at 1.0x every 0.4s + final #101 tornado-ending collapse at 2.0x).
                bool flurryOutstanding = false;
                int dotTicksBeforeCollapse = (impact.DelayTicks / FlurryTickInterval) - 1;
                double collapseMult = impact.Evolved ? 2.0 : 1.5;
                int collapseDamage = (int)Math.Clamp(Math.Round(impact.Damage * collapseMult), 1, MaxDamage);

                for (int s = 0; s < impact.Sites.Length; s++)
                {
                    var site = impact.Sites[s];
                    if (site.Resolved) continue;
                    if (site.DueTick == 0)
                    {
                        if (site.Visual!.State == SpellVisualState.Pending && tick - impact.QueuedTick < VisualWaitTicks)
                        { flurryOutstanding = true; continue; }
                        if (site.Visual.State == SpellVisualState.Pending)
                            site.Visual.State = SpellVisualState.Unavailable;
                        site.StartTick = tick;
                        site.DueTick = tick + impact.DelayTicks;
                    }

                    // Deliver sustained 0.4s wind-slash DoT ticks while #11 / #100 is spinning.
                    while (site.PulsesDelivered < dotTicksBeforeCollapse)
                    {
                        int nextDotTick = site.StartTick + (site.PulsesDelivered + 1) * FlurryTickInterval;
                        if (tick < nextDotTick) break;
                        site.PulsesDelivered++;
                        ApplyFlurryAreaHit(game, progression, live, impact, site.Position, impact.Radius, impact.Damage, tick);
                    }

                    if (tick < site.DueTick) { flurryOutstanding = true; continue; }

                    // Final collapse burst: trigger #12 (gust ending) or #101 (tornado ending) + ending wind audio.
                    site.Resolved = true;
                    site.Visual!.ImpactRequested = true;
                    ApplyFlurryAreaHit(game, progression, live, impact, site.Position, impact.Radius, collapseDamage, tick);
                }

                if (flurryOutstanding) i++;
                else _pending.RemoveAt(i);
                continue;
            }
            if (impact.IsWorldSphere)
            {
                // World Sphere (em8300 #5211 -> #5217) & Evolved Arcarum Sphere (em8300 #5210 -> #5216):
                // Conjures a stationary sphere at the target site for its full duration.
                // Deals AoE multi-tick DoT to EVERY living enemy inside its bubble radius every 0.5s (5 ticks) with Frostbite (1005):
                //   Base: 4.0s (7 AoE ticks at 1.0x + final collapse tick at 1.5x triggering #5217).
                //   Evolved: 5.5s (10 AoE ticks at 1.0x + final collapse tick at 2.0x + 3.0s Glaciate triggering #5216).
                bool sphereOutstanding = false;
                int dotTicksBeforeCollapse = (impact.DelayTicks / WorldSphereTickInterval) - 1;
                double collapseMult = impact.Evolved ? 2.0 : 1.5;
                int collapseDamage = (int)Math.Clamp(Math.Round(impact.Damage * collapseMult), 1, MaxDamage);

                for (int s = 0; s < impact.Sites.Length; s++)
                {
                    var site = impact.Sites[s];
                    if (site.Resolved) continue;
                    if (site.DueTick == 0)
                    {
                        if (site.Visual!.State == SpellVisualState.Pending && tick - impact.QueuedTick < VisualWaitTicks)
                        { sphereOutstanding = true; continue; }
                        if (site.Visual.State == SpellVisualState.Pending)
                            site.Visual.State = SpellVisualState.Unavailable;
                        site.StartTick = tick;
                        site.DueTick = tick + impact.DelayTicks;
                    }

                    // Deliver 0.5s AoE multi-tick DoT hits to ALL living enemies inside the stationary bubble radius.
                    while (site.PulsesDelivered < dotTicksBeforeCollapse)
                    {
                        int nextOffset = (site.PulsesDelivered + 1) * WorldSphereTickInterval;
                        if (tick < site.StartTick + nextOffset) break;
                        site.PulsesDelivered++;
                        ApplyFlurryAreaHit(game, progression, live, impact, site.Position, impact.Radius, impact.Damage, tick,
                            applyFrostbite: true, applyGlaciate: false);
                    }

                    if (tick < site.DueTick) { sphereOutstanding = true; continue; }

                    // Final collapse tick: retire #5211/#5210 and trigger #5217/#5216 ending burst + SFX in place.
                    site.Resolved = true;
                    site.Visual!.ImpactRequested = true;
                    ApplyFlurryAreaHit(game, progression, live, impact, site.Position, impact.Radius, collapseDamage, tick,
                        applyFrostbite: true, applyGlaciate: impact.ApplyGlaciate);
                }

                if (sphereOutstanding) i++;
                else _pending.RemoveAt(i);
                continue;
            }
            if (impact.IsEventHorizon)
            {
                // Event Horizon (em8300 #4090 -> #4089):
                // Base: 1.2s (3 pulses every 0.3s at 1.0x + final #4089 collapse at 2.0x).
                // Evolved (Singularity Collapse): 1.5s (4 pulses every 0.3s at 1.0x + final #4089 collapse at 2.8x + Glaciate 3.0s).
                bool horizonOutstanding = false;
                int pulsesBeforeCollapse = (impact.DelayTicks / EventHorizonTickInterval) - 1;
                double collapseMult = impact.Evolved ? 2.8 : 2.0;
                int collapseDamage = (int)Math.Clamp(Math.Round(impact.Damage * collapseMult), 1, MaxDamage);

                for (int s = 0; s < impact.Sites.Length; s++)
                {
                    var site = impact.Sites[s];
                    if (site.Resolved) continue;
                    if (site.DueTick == 0)
                    {
                        if (site.Visual!.State == SpellVisualState.Pending && tick - impact.QueuedTick < VisualWaitTicks)
                        { horizonOutstanding = true; continue; }
                        if (site.Visual.State == SpellVisualState.Pending)
                            site.Visual.State = SpellVisualState.Unavailable;
                        site.StartTick = tick;
                        site.DueTick = tick + impact.DelayTicks;
                    }

                    while (site.PulsesDelivered < pulsesBeforeCollapse)
                    {
                        int nextOffset = (site.PulsesDelivered + 1) * EventHorizonTickInterval;
                        if (tick < site.StartTick + nextOffset) break;
                        site.PulsesDelivered++;
                        ApplyFlurryAreaHit(game, progression, live, impact, site.Position, impact.Radius, impact.Damage, tick);
                    }

                    if (tick < site.DueTick) { horizonOutstanding = true; continue; }

                    site.Resolved = true;
                    site.Visual!.ImpactRequested = true;
                    ApplyFlurryAreaHit(game, progression, live, impact, site.Position, impact.Radius, collapseDamage, tick,
                        applyFrostbite: false, applyGlaciate: impact.ApplyGlaciate);
                }

                if (horizonOutstanding) i++;
                else _pending.RemoveAt(i);
                continue;
            }
            if (impact.IsProtoBahamut)
            {
                var site = impact.Sites[0];
                if (site.DueTick == 0)
                {
                    if (site.Visual!.State == SpellVisualState.Pending && tick - impact.QueuedTick < VisualWaitTicks)
                    { i++; continue; }
                    if (site.Visual.State == SpellVisualState.Pending)
                        site.Visual.State = SpellVisualState.Unavailable;
                    site.StartTick = tick;
                    site.DueTick = tick + impact.DelayTicks;
                }
                int[] schedule = impact.Evolved ? ProtoBahamutEvoTickOffsets : ProtoBahamutBaseTickOffsets;
                int startup = impact.Evolved ? ProtoBahamutEvoStartupTicks : ProtoBahamutBaseStartupTicks;
                float startR = (impact.Evolved ? 9.0f : 7.0f) * impact.AreaScale;
                float endR = impact.Radius;
                while (site.PulsesDelivered < schedule.Length && tick >= site.StartTick + schedule[site.PulsesDelivered])
                {
                    float frac = Math.Clamp((schedule[site.PulsesDelivered] - startup) / (float)ProtoBahamutGrowTicks, 0f, 1f);
                    float r = startR + (endR - startR) * frac;
                    site.PulsesDelivered++;
                    ApplyFlurryAreaHit(game, progression, live, impact, site.Position, r, impact.Damage, tick);
                }
                if (impact.Evolved && !site.IoEchoSpawned && tick >= site.DueTick - 1)
                {
                    site.IoEchoSpawned = true;
                    game.SpawnSpellEffect(MarkerKind.MasteryIoLogosEcho, site.Position, endR, 1f, 3, playSound: true);
                }
                if (tick < site.DueTick) { i++; continue; }
                site.Resolved = true;
                site.Visual!.ImpactRequested = true;
                int burstDmg = Math.Max(1, (int)Math.Round(impact.Damage * (impact.Evolved ? 3.5 : 3.0)));
                ApplyFlurryAreaHit(game, progression, live, impact, site.Position, endR, burstDmg, tick);
                _pending.RemoveAt(i);
                continue;
            }
            if (impact.IsResonanceRing)
            {
                // Resonance Ring (em3100 #4019 base / #4014 evolved): player-following expanding shockwave ring.
                var site = impact.Sites[0];
                if (Encounters.ValidPosition(playerPosition)) site.Position = playerPosition;
                if (site.DueTick == 0)
                {
                    if (site.Visual!.State == SpellVisualState.Pending && tick - impact.QueuedTick < VisualWaitTicks)
                    { i++; continue; }
                    if (site.Visual.State == SpellVisualState.Pending)
                        site.Visual.State = SpellVisualState.Unavailable;
                    site.StartTick = tick;
                    site.DueTick = tick + impact.DelayTicks;
                }
                int[] schedule = impact.Evolved ? ResonanceEvolvedPulseTicks : ResonanceBasePulseTicks;
                while (site.PulsesDelivered < schedule.Length && tick >= site.StartTick + schedule[site.PulsesDelivered])
                {
                    site.PulsesDelivered++;
                    impact.HitKeys.Clear();
                    ApplyFlurryAreaHit(game, progression, live, impact, site.Position, impact.Radius, impact.Damage, tick);
                }
                if (site.PulsesDelivered < schedule.Length) i++;
                else _pending.RemoveAt(i);
                continue;
            }
            if (impact.IsPrismFracture || impact.IsStormTwoPhase)
            {
                // 2-phase split damage with overlap dedup per phase:
                //   Prism Fracture base: 60% #2024 (+0.2s) + 40% #2702 (+0.6s)
                //   Kaleidoscope Ruin evolved: 65% #3034 (+0.2s) + 55% #2702 (+0.6s) = 1.20x total
                //   Tempest Judgment (Stormcaller evolved #8049): 45% bolt (+0.5s) + 75% thunderclap (+1.3s) = 1.20x total
                bool twoPhaseOutstanding = false;
                int phase1Ticks = impact.IsPrismFracture ? PrismDropTicks : StormEvolvedBoltTicks;
                int phase1Damage = impact.IsPrismFracture
                    ? Math.Max(1, (int)Math.Round(impact.Damage * (impact.Evolved ? 0.65 : 0.60)))
                    : Math.Max(1, (int)Math.Round(impact.Damage * 0.45));
                int phase2Damage = impact.IsPrismFracture
                    ? Math.Max(1, (int)Math.Round(impact.Damage * (impact.Evolved ? 0.55 : 0.40)))
                    : Math.Max(1, (int)Math.Round(impact.Damage * 0.75));
                int p1Count = 0;
                int p2Count = 0;

                for (int s = 0; s < impact.Sites.Length; s++)
                {
                    var site = impact.Sites[s];
                    if (site.Resolved) continue;
                    if (site.DueTick == 0)
                    {
                        if (site.Visual!.State == SpellVisualState.Pending && tick - impact.QueuedTick < VisualWaitTicks)
                        { twoPhaseOutstanding = true; continue; }
                        if (site.Visual.State == SpellVisualState.Pending)
                            site.Visual.State = SpellVisualState.Unavailable;
                        site.StartTick = tick;
                        site.DueTick = tick + impact.DelayTicks;
                    }
                    if (!site.DropDelivered && tick >= site.StartTick + phase1Ticks)
                    {
                        site.DropDelivered = true;
                        dropDueSites[p1Count++] = s;
                    }
                    if (tick < site.DueTick)
                    {
                        twoPhaseOutstanding = true;
                        continue;
                    }
                    site.Resolved = true;
                    site.Visual!.ImpactRequested = true;
                    burstDueSites[p2Count++] = s;
                }

                if (p1Count > 0)
                    ApplyLapidePhaseHit(game, progression, live, impact, dropDueSites[..p1Count], phase1Damage, impact.DropHitKeys, tick);
                if (p2Count > 0)
                    ApplyLapidePhaseHit(game, progression, live, impact, burstDueSites[..p2Count], phase2Damage, impact.HitKeys, tick);

                if (twoPhaseOutstanding) i++;
                else _pending.RemoveAt(i);
                continue;
            }
            if (impact.IsLapide)
            {
                // Lapide (em8000 #5500 drop -> #5520 explosion):
                // Split total cast damage cleanly across its two visual hits without inflating total DPS:
                //   Phase 1 (Sword Drop #5500 at StartTick + 2 / +0.2s): 40% damage, deduped via DropHitKeys.
                //   Phase 2 (Delayed Burst #5520 at DueTick = StartTick + 13 / +1.3s): 60% remainder, sets ImpactRequested = true, deduped via HitKeys.
                bool lapideOutstanding = false;
                int dropDamage = Math.Max(1, (int)Math.Round(impact.Damage * 0.40));
                int detonateDamage = Math.Max(1, impact.Damage - dropDamage);
                int dropDueCount = 0;
                int burstDueCount = 0;

                for (int s = 0; s < impact.Sites.Length; s++)
                {
                    var site = impact.Sites[s];
                    if (site.Resolved) continue;
                    if (site.DueTick == 0)
                    {
                        if (site.Visual!.State == SpellVisualState.Pending && tick - impact.QueuedTick < VisualWaitTicks)
                        { lapideOutstanding = true; continue; }
                        if (site.Visual.State == SpellVisualState.Pending)
                            site.Visual.State = SpellVisualState.Unavailable;
                        site.StartTick = tick;
                        site.DueTick = tick + impact.DelayTicks;
                    }
                    if (!site.DropDelivered && tick >= site.StartTick + LapideDropTicks)
                    {
                        site.DropDelivered = true;
                        dropDueSites[dropDueCount++] = s;
                    }
                    if (tick < site.DueTick)
                    {
                        lapideOutstanding = true;
                        continue;
                    }
                    site.Resolved = true;
                    site.Visual!.ImpactRequested = true;
                    burstDueSites[burstDueCount++] = s;
                }

                if (dropDueCount > 0)
                    ApplyLapidePhaseHit(game, progression, live, impact, dropDueSites[..dropDueCount], dropDamage, impact.DropHitKeys, tick);
                if (burstDueCount > 0)
                    ApplyLapidePhaseHit(game, progression, live, impact, burstDueSites[..burstDueCount], detonateDamage, impact.HitKeys, tick);

                if (lapideOutstanding) i++;
                else _pending.RemoveAt(i);
                continue;
            }
            bool outstanding = false;
            // Collect simultaneously due centers so overlapping flame clusters behave as a
            // single capped damage intent per target, while other spells cannot double-hit.
            int dueCount = 0;
            for (int s = 0; s < impact.Sites.Length; s++)
            {
                var site = impact.Sites[s];
                if (site.Resolved) continue;
                if (site.DueTick == 0)
                {
                    if (site.Visual!.State == SpellVisualState.Pending && tick - impact.QueuedTick < VisualWaitTicks)
                    { outstanding = true; continue; }
                    if (site.Visual.State == SpellVisualState.Pending)
                        site.Visual.State = SpellVisualState.Unavailable; // Cancel an expired native request.
                    site.DueTick = tick + impact.DelayTicks;
                }
                if (tick < site.DueTick) { outstanding = true; continue; }
                site.Resolved = true;
                site.Visual!.ImpactRequested = true; // Native Lapide follow-up cue.
                dueSites[dueCount++] = s;
            }
            if (dueCount > 0)
            {
                foreach (var target in live)
                {
                    bool multi = impact.Kind == MarkerKind.FlamePillar;
                    if (!multi && (impact.HitKeys.Count >= impact.TargetLimit || impact.HitKeys.Contains(target.Key))) continue;
                    // Re-read only enemies close to a due site. Identity validation and actual
                    // HP are still performed by the bridge at the moment damage is applied.
                    int overlaps = 0;
                    for (int s = 0; s < dueCount; s++)
                        if (Vector3.DistanceSquared(target.Position, impact.Sites[dueSites[s]].Position) <= impact.Radius * impact.Radius) overlaps++;
                    if (overlaps == 0 || !game.TryRead(target.Key, out var sample) || sample.HitPoints <= 0 || !Encounters.ValidPosition(sample.Position)) continue;
                    overlaps = 0;
                    Vector3 hitSitePos = impact.Sites[dueSites[0]].Position;
                    for (int s = 0; s < dueCount; s++)
                    {
                        var sp = impact.Sites[dueSites[s]].Position;
                        if (Vector3.DistanceSquared(sample.Position, sp) <= impact.Radius * impact.Radius)
                        {
                            if (overlaps == 0) hitSitePos = sp;
                            overlaps++;
                        }
                    }
                    if (overlaps == 0) continue;
                    int damage = (int)Math.Min((long)impact.Damage * (multi ? overlaps : 1), MaxDamage);
                    if (!ApplySpellTargetDamage(game, progression, live, impact, hitSitePos, impact.Radius, target, sample, damage, tick,
                            applyGlaciateBase: impact.ApplyGlaciate))
                        continue;
                    if (!multi) impact.HitKeys.Add(target.Key);
                }
            }
            if (outstanding) i++;
            else _pending.RemoveAt(i);
        }
    }

    private static bool WithinGatekeeperSweep(Vector3 target, Vector3 center, float radius)
    {
        var delta = target - center;
        return MathF.Abs(delta.Y) <= GatekeeperHeightTolerance && delta.X * delta.X + delta.Z * delta.Z <= radius * radius;
    }

    private static void StartGatekeeperSlash(IGameBridge game, Impact impact, ImpactSite site, int tick)
    {
        // The native loop uses #29 and the last swing uses #30 in both forms.
        int tier = site.PulsesDelivered == impact.SlashCount - 1 ? 2 : 1;
        site.Visual = game.SpawnSpellEffect(impact.Kind, site.Position, impact.Radius, 1f, tier);
        site.SpawnTick = tick;
        site.StartTick = tick;
        site.DueTick = site.Visual.State == SpellVisualState.Pending ? 0 : tick + impact.DelayTicks;
    }

    private bool ResolveGatekeeperSpin(IGameBridge game, Vector3 playerPosition, Progression progression, ReadOnlySpan<LiveEnemy> live, Impact impact, int tick)
    {
        var site = impact.Sites[0];
        if (Encounters.ValidPosition(playerPosition)) site.Position = playerPosition;
        if (site.DueTick == 0)
        {
            if (site.Visual is null)
            {
                if (tick >= site.SpawnTick) StartGatekeeperSlash(game, impact, site, tick);
                return false;
            }
            if (site.Visual.State == SpellVisualState.Pending)
            {
                if (tick - site.SpawnTick < VisualWaitTicks) return false;
                site.Visual.State = SpellVisualState.Unavailable;
            }
            // Placement starts effects between simulation ticks. Preserve the normal cadence across that handoff.
            site.StartTick = site.Visual.State == SpellVisualState.Started ? tick - 1 : tick;
            site.DueTick = site.StartTick + impact.DelayTicks;
        }
        if (tick < site.DueTick) return false;

        // A foe can enter or leave between pulses. Each slash can hit a foe once, with a fresh hit list next time.
        impact.HitKeys.Clear();
        foreach (var target in live)
        {
            if (!WithinGatekeeperSweep(target.Position, site.Position, impact.Radius) ||
                !game.TryRead(target.Key, out var sample) || sample.HitPoints <= 0 ||
                !WithinGatekeeperSweep(sample.Position, site.Position, impact.Radius) || !impact.HitKeys.Add(target.Key)) continue;
            if (!ApplySpellTargetDamage(game, progression, live, impact, site.Position, impact.Radius, target, sample, impact.Damage, tick,
                    applyGatekeeperExposure: impact.Evolved))
                continue;
        }
        if (++site.PulsesDelivered >= impact.SlashCount) return true;
        site.SpawnTick = site.StartTick + GatekeeperSlashIntervalTicks;
        site.DueTick = 0;
        site.Visual = null;
        return false;
    }

    public void AppendMarkers(IGameBridge game, List<HudMarker> output, int tick)
    {
        foreach (var impact in _pending)
            foreach (var site in impact.Sites)
                if (!site.Resolved && site.Visual?.State == SpellVisualState.Unavailable && game.TryProject(site.Position, out var fallback))
                    output.Add(new HudMarker(fallback, impact.Kind, 0.65f));
        foreach (var cue in _cues)
        {
            int age = tick - cue.SpawnTick;
            if (cue.SpawnTick > 0 && age >= 0 && age < CueLifetime)
            {
                float strength = 1f - age / (float)CueLifetime;
                if (game.TryProject(cue.Position + new Vector3(0, 2.0f, 0), out var normalized))
                    output.Add(new HudMarker(normalized, cue.Kind, strength, cue.Damage));
            }
        }
    }

    public SlotSummary[] AttackSlotSummaries(Progression progression, int tick)
    {
        var slots = progression.AttackSlotSummaries();
        int index = 0;
        for (int i = 0; i < Spells.Length; i++)
        {
            if (progression.Rank(Spells[i].Id) == 0) continue;
            var remaining = Math.Max(0, _nextCast[i] - tick);
            var duration = Math.Max(1, _castDuration[i]);
            slots[index] = slots[index] with { CooldownRemaining = remaining / (float)RunDirector.TicksPerSecond, CooldownTotal = duration / (float)RunDirector.TicksPerSecond };
            index++;
        }
        return slots;
    }

    private float NextUnitFloat()
    {
        _rollState ^= _rollState << 13;
        _rollState ^= _rollState >> 17;
        _rollState ^= _rollState << 5;
        return (_rollState & 0x00FFFFFFu) / 16777216f;
    }

    private readonly record struct Spell(
        UpgradeId Id,
        MarkerKind Marker,
        float CooldownSeconds,
        float EvolvedCooldownSeconds,
        float AttackFactor,
        int BaseDamageCap);

    private static bool TryPickNextChainHop(IGameBridge game, ReadOnlySpan<LiveEnemy> live, Vector3 origin, float maxDistSq,
        HashSet<ActorKey> visited, out ActorKey chosenKey, out Vector3 chosenPos)
    {
        chosenKey = default;
        chosenPos = default;
        float bestUnvisitedSq = float.MaxValue;
        bool hasUnvisited = false;
        float bestAnySq = float.MaxValue;
        ActorKey fallbackKey = default;
        Vector3 fallbackPos = default;
        bool hasFallback = false;

        foreach (var enemy in live)
        {
            float distSq = Vector3.DistanceSquared(enemy.Position, origin);
            if (distSq > maxDistSq) continue;
            if (!game.TryRead(enemy.Key, out var sample) || sample.HitPoints <= 0 || !Encounters.ValidPosition(sample.Position))
                continue;
            float liveDistSq = Vector3.DistanceSquared(sample.Position, origin);
            if (!visited.Contains(enemy.Key))
            {
                if (liveDistSq < bestUnvisitedSq)
                {
                    bestUnvisitedSq = liveDistSq;
                    chosenKey = enemy.Key;
                    chosenPos = sample.Position;
                    hasUnvisited = true;
                }
            }
            else if (liveDistSq < bestAnySq)
            {
                bestAnySq = liveDistSq;
                fallbackKey = enemy.Key;
                fallbackPos = sample.Position;
                hasFallback = true;
            }
        }
        if (hasUnvisited) return true;
        if (hasFallback)
        {
            chosenKey = fallbackKey;
            chosenPos = fallbackPos;
            return true;
        }
        return false;
    }

    private bool ApplySpellTargetDamage(
        IGameBridge game,
        Progression progression,
        ReadOnlySpan<LiveEnemy> live,
        Impact impact,
        Vector3 sitePos,
        float radius,
        LiveEnemy target,
        ActorSample sample,
        int baseDamage,
        int tick,
        bool applyFrostbiteBase = false,
        bool applyGlaciateBase = false,
        bool applyGatekeeperExposure = false)
    {
        int finalDamage = baseDamage;
        bool rolanGlaciate = false;
        bool triggerResonanceEcho = false;
        var rolan = progression.Rolan;
        if (rolan is not null)
        {
            double mult = rolan.EvaluateAutoCastHitMultiplier(
                impact.SpellId, impact.IsEcho, impact.IsThirdEcho,
                target.Key, sample, sitePos, radius, target.IsBoss, game, tick,
                out rolanGlaciate, out triggerResonanceEcho);
            if (Math.Abs(mult - 1.0) > 1e-4)
                finalDamage = (int)Math.Clamp(Math.Round(baseDamage * mult), 1, MaxDamage);
        }

        if (!game.Damage(target.Key, finalDamage, out int dealt, out bool nativeNumber))
        {
            Refused++;
            return false;
        }
        Hits++;
        if (applyGatekeeperExposure && dealt > 0) game.AddGatekeeperExposure(target.Key);
        if (applyFrostbiteBase) game.ApplyStatus(target.Key, FrostbiteStatusId, FrostbiteDurationSeconds);
        if (applyGlaciateBase || rolanGlaciate) game.ApplyStatus(target.Key, GlaciateStatusId, GlaciateDurationSeconds);
        DamageDealt += Math.Max(0, dealt);
        if (!nativeNumber && dealt > 0)
        {
            _cues[_nextCue] = new Cue(sample.Position, impact.Kind, tick, dealt);
            _nextCue = (_nextCue + 1) % _cues.Length;
        }
        if (rolan is not null && dealt > 0)
        {
            if (triggerResonanceEcho)
                rolan.TriggerResonanceEchoBurst(game, live, sample.Position, dealt, tick);
            if (sample.HitPoints > 0 && dealt >= sample.HitPoints)
                rolan.OnAutoCastKill(impact.SpellId, sample.Position, sample.MaxHitPoints, impact.SpellDamageCap, game, live, tick);
        }
        return true;
    }

    private void ApplyLapidePhaseHit(IGameBridge game, Progression progression, ReadOnlySpan<LiveEnemy> live, Impact impact,
        ReadOnlySpan<int> dueSites, int damage, HashSet<ActorKey> hitKeys, int tick)
    {
        float radSq = impact.Radius * impact.Radius;
        float broadSq = (impact.Radius + 4f) * (impact.Radius + 4f);
        foreach (var target in live)
        {
            if (hitKeys.Count >= impact.TargetLimit || hitKeys.Contains(target.Key)) continue;
            bool broadHit = false;
            for (int s = 0; s < dueSites.Length; s++)
            {
                var pos = impact.Sites[dueSites[s]].Position;
                float cdx = target.Position.X - pos.X;
                float cdz = target.Position.Z - pos.Z;
                if (cdx * cdx + cdz * cdz <= broadSq) { broadHit = true; break; }
            }
            if (!broadHit || !game.TryRead(target.Key, out var sample) || sample.HitPoints <= 0 || !Encounters.ValidPosition(sample.Position))
                continue;
            bool inRadius = false;
            Vector3 hitSitePos = impact.Sites[dueSites[0]].Position;
            for (int s = 0; s < dueSites.Length; s++)
            {
                var pos = impact.Sites[dueSites[s]].Position;
                float dx = sample.Position.X - pos.X;
                float dz = sample.Position.Z - pos.Z;
                if (dx * dx + dz * dz <= radSq) { inRadius = true; hitSitePos = pos; break; }
            }
            if (!inRadius) continue;
            if (!ApplySpellTargetDamage(game, progression, live, impact, hitSitePos, impact.Radius, target, sample, damage, tick))
                continue;
            hitKeys.Add(target.Key);
        }
    }

    private void ApplyFlurryAreaHit(IGameBridge game, Progression progression, ReadOnlySpan<LiveEnemy> live, Impact impact, Vector3 center, float radius,
        int damage, int tick, bool applyFrostbite = false, bool applyGlaciate = false)
    {
        // Use horizontal XZ cylinder checks against live enemy positions so tall/flying foes and enemies
        // walking into the AoE between snapshot and tick are always hit across the full sphere/tornado radius.
        float radSq = radius * radius;
        float broadSq = (radius + 4f) * (radius + 4f);
        foreach (var target in live)
        {
            float cdx = target.Position.X - center.X;
            float cdz = target.Position.Z - center.Z;
            if (cdx * cdx + cdz * cdz > broadSq) continue;
            if (!game.TryRead(target.Key, out var sample) || sample.HitPoints <= 0 || !Encounters.ValidPosition(sample.Position)) continue;
            float dx = sample.Position.X - center.X;
            float dz = sample.Position.Z - center.Z;
            if (dx * dx + dz * dz > radSq) continue;
            ApplySpellTargetDamage(game, progression, live, impact, center, radius, target, sample, damage, tick,
                applyFrostbiteBase: applyFrostbite, applyGlaciateBase: applyGlaciate);
        }
    }

    private readonly record struct Target(ActorKey Key, float DistanceSquared, int Order);
    private readonly record struct PendingMulticast(int SpellIndex, int DueTick, bool IsThirdEcho = false);

    private sealed class ImpactSite(Vector3 position)
    {
        public Vector3 Position = position;
        public int SpawnTick;
        public int StartTick;
        public int HopIndex;
        public int PulsesDelivered;
        public SpellVisualTicket? Visual;
        public int DueTick;
        public bool DropDelivered;
        public bool Resolved;
        public bool IoEchoSpawned;
    }
    private sealed record Impact(MarkerKind Kind, ImpactSite[] Sites, float Radius, int Damage, bool ApplyGlaciate,
        int QueuedTick, int DelayTicks, int TargetLimit,
        bool IsChain = false, bool Evolved = false, int Tier = 1, float ChainHopRange = 0f, float ChainEscalation = 0f,
        bool IsFlurry = false, bool IsWorldSphere = false, bool IsLapide = false, int SlashCount = 0,
        bool IsEventHorizon = false, bool IsPrismFracture = false, bool IsStormTwoPhase = false,
        bool IsResonanceRing = false, bool IsProtoBahamut = false, float AreaScale = 1f,
        UpgradeId SpellId = default, bool IsEcho = false, bool IsThirdEcho = false, int SpellDamageCap = 0)
    {
        public HashSet<ActorKey> DropHitKeys { get; } = [];
        public HashSet<ActorKey> HitKeys { get; } = [];
        public HashSet<ActorKey> VisitedChainKeys { get; } = [];
        public int SpawnedChainHops { get; set; }
        public Vector3 LastChainPos { get; set; }
    }
    private readonly record struct Cue(Vector3 Position, MarkerKind Kind, int SpawnTick, int Damage);
}
