using ChaosSurvivors;

internal sealed record BalanceModel(
    string Name, double LegacyCap = 3, double RunCap = 1.2, double HpMax = 11.5, double HpExponent = 1.85,
    double AttackMult = 1.0, double AttackCubic = .0000142, double PartyStep = .33,
    double SpellCooldown = 1, double Echo = .12, double RuneScale = .8, double MasteryScale = .5,
    double Defense = 0, double XpQuad = 2, int Centers = 4, double Gold = 1,
    bool Concave = false, bool AdditivePostCap = false, double Overflow = 0, int LargePartyShopCap = 3,
    double SpellFloor = 1, double TemplateHpMultiplier = 1,
    double BaseHealthBonus = 0, double MetaBossCompression = 0, double EarlyXpDiscount = 0,
    bool EnableRolan = true, double BossHpMult = 1.0, double BossAtkMult = 1.0, double RolanPowerScale = 1.0)
{
    public static readonly BalanceModel[] Suite =
    [
        new("M0_Live", EnableRolan: true),
        new("PreRolan", EnableRolan: false)
    ];

    public bool UsesLiveDamageCap => LegacyCap == 3 && RunCap == 1.2 && !Concave;

    public double CandidateDamageCap(Progression p, int legacyRank) =>
        1 + RunCap * p.Rank(UpgradeId.Might) + LegacyCap * (Concave ? Math.Sqrt(legacyRank) : legacyRank);

    public double HpScale(int sec, int party, bool boss, bool duo = false)
    {
        double time = sec / 1800d;
        double authored = boss ? (3.2 + 10.3 * time) * (duo ? .62 : 1) : 1.9 + 5.3 * time;
        double custom = HpMax == 11.5 && HpExponent == 1.85
            ? Encounters.CustomHpScaleAt(sec * 10) : 1 + (HpMax - 1) * Math.Pow(Math.Min(1, sec / 1740d), HpExponent);
        double partyScale = PartyStep == .33 ? Encounters.PartyHealthMultiplier(party) : 1 + PartyStep * (party - 1);
        return authored * (boss ? Encounters.BossHealthMultiplier * BossHpMult : 1d) * custom * partyScale;
    }

    public double EnemyAttack(int level, bool isBoss = true)
    {
        double raw;
        if (AttackCubic == .0000142) raw = Encounters.EnemyAttackScale(level, isBoss);
        else
        {
            int l = Math.Max(0, level - 200);
            raw = 0.82 * (3.2 + .032 * l + .00050 * l * l + AttackCubic * l * l * l) * (isBoss ? Encounters.BossAttackMultiplier : 1.0);
        }
        return raw * AttackMult * (isBoss ? BossAtkMult : 1.0);
    }
}

internal sealed record Bracket(string Name, int Meta, long Rupies, long Msp, int Party, int Style, bool EnforceUnlocks = false)
{
    public static readonly Bracket[] Suite =
    [
        new("FreshLockedSolo", 0, 500_000, 3_000, 1, 0, EnforceUnlocks: true),
        new("FreshSolo", 0, 1_000_000, 5_000, 1, 0),
        new("MidSolo", 1, 8_000_000, 35_000, 1, 0),
        new("MaxSolo", 2, 66_000_000, 150_000, 1, 0),
        new("Mid4p", 1, 8_000_000, 35_000, 4, 0),
        new("Max4p", 2, 66_000_000, 150_000, 4, 0),
        new("FastHitMidSolo", 1, 8_000_000, 35_000, 1, 1),
        new("SlowHeavyMidSolo", 1, 8_000_000, 35_000, 1, 2)
    ];

    public MetaProfile Profile => new(0, MetaCatalog.All.ToDictionary(d => d.Id, d => Meta * d.MaxRank / 2));
}

internal static class SpellMath
{
    public static int RawCenters(UpgradeId id, int rank, int amount, bool evo) => id switch
    {
        UpgradeId.Lapide => 1 + rank + amount + (evo ? 4 : 0),
        UpgradeId.SwordBarrage => 2 + rank + amount + (evo ? 4 : 0),
        UpgradeId.FlamePillar or UpgradeId.Skyfall => 1 + (rank + 1) / 2 + amount + (evo ? 2 : 0),
        UpgradeId.PhantomFlurry => 2 + rank + amount + (evo ? 3 : 0),
        UpgradeId.PrimalCall => 1 + (rank + 1) / 2 + amount + (evo ? 1 : 0),
        UpgradeId.WorldSphere or UpgradeId.EventHorizon => 1 + (rank - 1) / 2 + amount + (evo ? 1 : 0),
        UpgradeId.PrismFracture => 1 + rank + amount + (evo ? 2 : 0),
        UpgradeId.Stormcaller => 2 + rank + amount + (evo ? 3 : 0),
        _ => 1
    };

    public static double Pulses(UpgradeId id, bool evo) => id switch
    {
        UpgradeId.PhantomFlurry => evo ? 11.0 : 7.5,
        UpgradeId.WorldSphere => evo ? 13.0 : 9.5,
        UpgradeId.EventHorizon => evo ? 6.8 : 5.0,
        UpgradeId.PrismFracture => evo ? 1.2 : 1.0,
        UpgradeId.Stormcaller => evo ? 1.2 : 1.0,
        UpgradeId.ResonanceRing => 3.0,
        UpgradeId.ProtoBahamut => evo ? 12.5 : 12.0,
        _ => 1.0
    };

    public static double PostCrit(double critRate, double critDamage) =>
        (1 + Math.Clamp(critRate / 100, 0, 1) * (.20 + critDamage / 100)) *
        CritOverflow.PostCapMultiplier((float)critRate);
}
