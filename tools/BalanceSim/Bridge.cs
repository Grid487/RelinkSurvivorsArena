using System.Numerics;
using ChaosSurvivors;

internal sealed class Bridge(long rupies, long msp) : IGameBridge
{
    internal static readonly LiveEnemy[] Targets = Enumerable.Range(0, 8).Select(i =>
        new LiveEnemy(new ActorKey(i + 1, 1), new Vector3(i % 3 * 2, 0, i / 3 * 3 + 2))).ToArray();
    public GameFrame Frame { get; set; }
    public int Second { get; set; }
    public double? TargetHealthFraction { get; set; }
    public double BossDamage, HordeDamage, Healing, Control;
    private readonly EnemyVulnerabilityBucket _vuln = new();
    internal const int StartingVouchers = 200;
    private int _vouchers = StartingVouchers;
    public int InitialVouchers => StartingVouchers;
    public int VouchersRemaining => _vouchers;
    public int VouchersSpent { get; private set; }
    public int VoucherSpendAttempts { get; private set; }
    public int VoucherSpendRefusals { get; private set; }
    private readonly List<int> _guards = new(4);
    public void Guard(int slot) => _guards.Add(slot);
    public int DrainBulwarkGuardProcs(Span<int> partySlots)
    {
        int count = Math.Min(partySlots.Length, _guards.Count);
        for (int i = 0; i < count; i++) partySlots[i] = _guards[i];
        _guards.Clear();
        return count;
    }
    public int Stacks => _vuln.GatekeeperStacksAt(Second);
    public int VulnerabilityPercent => _vuln.TotalVulnerabilityPercentAt(Second);
    public void AddGatekeeperExposure(ActorKey actor) => _vuln.AddGatekeeperHit(Second, 1);
    public void AddEnemyVulnerability(ActorKey actor, int sourceId, int percentPerStack, int maxStacks, float durationSeconds, float icdSeconds) =>
        _vuln.AddVulnerabilityHit(sourceId, percentPerStack, maxStacks, durationSeconds, icdSeconds, Second, 1);
    public bool TryGetNativeItemStock(uint itemId, out int owned, out int maxCount) { owned = _vouchers; maxCount = 99_999; return true; }
    public bool TrySpendNativeItem(uint itemId, int quantity, out int newOwned)
    {
        newOwned = _vouchers;
        if (quantity <= 0) return false;
        VoucherSpendAttempts++;
        if (_vouchers < quantity)
        {
            VoucherSpendRefusals++;
            return false;
        }
        _vouchers -= quantity;
        VouchersSpent += quantity;
        newOwned = _vouchers;
        return true;
    }
    public bool CanPause => false;
    public bool CanDamage => true;
    public bool CanUseNativeConfluxUi => false;
    public long GetNativeRupies() => rupies;
    public long GetNativeMsp() => msp;
    public bool TrySpendNativeRupies(long cost) { if (cost > rupies) return false; rupies -= cost; return true; }
    public bool TrySpendNativeMsp(long cost) { if (cost > msp) return false; msp -= cost; return true; }
    public bool HealPartyMember(int partySlot, float fraction) { if (partySlot == 0) Healing += fraction; return true; }
    public SpawnStatus Spawn(int requestId, int modelId, Vector3 position, int level, float healthScale, out ActorKey actor)
    { actor = default; return SpawnStatus.Rejected; }
    public void CancelSpawn(int requestId) { }
    public bool TryRead(ActorKey actor, out ActorSample sample)
    {
        int index = (int)actor.Object - 1;
        if ((uint)index >= Targets.Length) { sample = default; return false; }
        int maxHp = index == 0 ? 100_000_000 : 600_000;
        long hp = TargetHealthFraction is double fraction ? (long)(maxHp * fraction) : index == 0 ? 80_000_000 : 250_000;
        sample = new(Targets[index].Position, hp, maxHp);
        return true;
    }
    public void Retire(ActorKey actor) { }
    public bool SetUpgradePause(bool paused) => false;
    public bool Damage(ActorKey actor, int amount, out int dealt, out bool nativeNumber)
    {
        dealt = amount;
        nativeNumber = false;
        if (actor.Object == 1) BossDamage += amount;
        else HordeDamage += amount;
        return true;
    }
    public void ApplyStatus(ActorKey actor, int statusId, float seconds) => Control += seconds;
    public SpellVisualTicket SpawnSpellEffect(MarkerKind spell, Vector3 position, float radius, float attackRate, int level, bool playSound = true) => new() { State = SpellVisualState.Started };
    public void ApplyPartyPassives(PartyPassiveStats stats, double dtSeconds) { }
    public void PlayUiSound(string soundName) { }
    public bool TryOpenNativeConfluxOffer(int offerId, UpgradeCard[] cards, int rerolls) => false;
    public bool TryPollNativeConfluxCommand(out HudCommand command) { command = default; return false; }
    public void CloseNativeConfluxOffer() { }
    public bool TryClear() => false;
    public bool TryProject(Vector3 position, out Vector2 normalized) { normalized = default; return false; }
    public void SyncQuestClock(double? remainingSeconds) { }
}



