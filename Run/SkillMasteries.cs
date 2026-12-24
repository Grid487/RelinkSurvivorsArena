using System.Numerics;

namespace ChaosSurvivors;

/// <summary>
/// Runtime engine for Historiath's Hero-Specific Skill Mastery Atelier.
/// Every party member slot resolves its live Relink 2.0.6 hero via <see cref="PartyMemberInfo.HeroObjectId"/>
/// (Gran/Djeeta -> Captain, Id Dragonform 0x12000 -> Id, modded playable bosses -> Skyfarer fallback)
/// and unlocks/upgrades that hero's 3 bespoke Masteries (Insight, Essence, Crux) across 3 progressive Tiers
/// using native MSP (or free in the Training Sandbox).
/// </summary>
internal sealed partial class SkillMasteryLoadout
{
    private const int MaxPartyMembers = 4;
    private const int FrostbiteStatusId = 1005;
    private const int GlaciateStatusId = 1004;
    private const int MaxPendingBursts = 48;
    private const int MaxPendingDotZones = 16;
    private const int MaxPendingChains = 12;
    private const int MaxPendingProjectiles = 16;
    private const int MaxPendingRings = 12;
    // Siegfried M2 T2 Wyrm Cleave = Id's rush slash (em2200_rush_slash_fsm): ShotPosAction offset (0, 1, 1.5),
    // ShotMoveStraightAction velocityBegin_ 14 m/s, ShotAttackAction box 4 x 0.3 x 2 m. Range trimmed to the arena (16.8 m).
    internal const float WyrmCleaveSpeed = 14f;
    internal const float WyrmCleaveSeconds = 1.2f;
    internal const float WyrmCleaveHalfWidth = 2.0f;
    // Rackam M2 T2 Mortar Volley: three piercing Collateral shells.
    internal const int MortarVolleyRounds = 3;
    internal const float PiercingRoundSpeed = 26f;
    internal const float PiercingRoundSeconds = 0.8f;
    internal const float PiercingRoundHalfWidth = 1.25f;
    private const int CueLifetime = 10;
    private const int VisualWaitTicks = 10;

    private readonly MemberSlotData[] _slots = [new(), new(), new(), new()];
    private readonly List<PendingBurst> _pendingBursts = new(MaxPendingBursts);
    private readonly List<PendingDotZone> _pendingDots = new(MaxPendingDotZones);
    private readonly List<PendingChain> _pendingChains = new(MaxPendingChains);
    private readonly List<PendingProjectile> _pendingProjectiles = new(MaxPendingProjectiles);
    private readonly List<PendingExpandingRing> _pendingRings = new(MaxPendingRings);
    private readonly MasteryCue[] _cues = new MasteryCue[32];
    private int _nextCue;
    private uint _rng = 0x6D2B79F5u;
    private int _totalTriggers;
    private int _visitPurchasesUsed;
    private int _visitPurchaseLimit;
    private int _currentTick;
    private bool _firstProcLogged;
    private bool _firstDamageLogged;
    private Action<string>? _activeLog;

    public int TotalTriggers => _totalTriggers;
    public bool FreeSandboxShop { get; set; }
    public int VisitPurchasesUsed => _visitPurchasesUsed;
    public int VisitPurchaseLimit => FreeSandboxShop ? 0 : _visitPurchaseLimit;

    internal long DamageDealt { get; private set; }

    public void Reset()
    {
        DamageDealt = 0;
        for (int i = 0; i < MaxPartyMembers; i++)
            _slots[i].Reset();
        _pendingBursts.Clear();
        _pendingDots.Clear();
        _pendingChains.Clear();
        _pendingProjectiles.Clear();
        _pendingRings.Clear();
        Array.Clear(_cues);
        _nextCue = 0;
        _totalTriggers = 0;
        _visitPurchasesUsed = 0;
        _visitPurchaseLimit = 0;
        _currentTick = 0;
        _firstProcLogged = false;
        _firstDamageLogged = false;
        _activeLog = null;
    }

    /// <summary>Resets per-meetup Mastery purchase tracking for a new Historiath visit.</summary>
    public void BeginVisit(int partyCount, int bonusVisitPurchases = 0)
    {
        _visitPurchasesUsed = 0;
        _visitPurchaseLimit = FreeSandboxShop ? 0 : SkillMasteryCatalog.VisitPurchaseLimitForParty(partyCount) + Math.Max(0, bonusVisitPurchases);
    }

    public int EquippedCount(int partySlot)
    {
        if ((uint)partySlot >= MaxPartyMembers) return 0;
        var ranks = _slots[partySlot].Ranks;
        return (ranks[0] > 0 ? 1 : 0) + (ranks[1] > 0 ? 1 : 0) + (ranks[2] > 0 ? 1 : 0);
    }

    public int TotalRank(int partySlot)
    {
        if ((uint)partySlot >= MaxPartyMembers) return 0;
        var ranks = _slots[partySlot].Ranks;
        return ranks[0] + ranks[1] + ranks[2];
    }

    public int GetRank(int partySlot, SkillMasteryStyle style) =>
        (uint)partySlot < MaxPartyMembers && (uint)style < 3u
            ? _slots[partySlot].Ranks[(int)style]
            : 0;

    public int GetTriggerCount(int partySlot, SkillMasteryStyle style) =>
        (uint)partySlot < MaxPartyMembers && (uint)style < 3u
            ? _slots[partySlot].Triggers[(int)style]
            : 0;

    public void SetMasteryRankSandbox(int partySlot, SkillMasteryStyle style, int rank)
    {
        if ((uint)partySlot >= MaxPartyMembers || (uint)style >= 3u) return;
        int clamped = Math.Clamp(rank, 0, SkillMasteryCatalog.MaxRank);
        int idx = (int)style;
        _slots[partySlot].Ranks[idx] = clamped;
        if (clamped == 0)
            _slots[partySlot].Styles[idx].Reset();
    }

    public void ClearPartySlot(int partySlot, IGameBridge? game = null)
    {
        if ((uint)partySlot >= MaxPartyMembers) return;
        var data = _slots[partySlot];
        if (game is not null)
            ClearSlotTrackedNativeStatuses(game, partySlot, data);
        Array.Clear(data.Ranks);
        Array.Clear(data.Triggers);
        for (int i = 0; i < 3; i++) data.Styles[i].Reset();
        data.LastPos = default;
        data.StillAnchor = default;
        data.HasLastPos = false;
        data.StillTicks = 0;
        data.MoveWindowStartTick = 0;
        data.MoveAccum = 0f;
        data.AlchemicalShieldExpiresTick = 0;
        data.KatalinaEmeraldNextReadyTick = 0;
    }

    /// <summary>
    /// Purchases or upgrades one of the selected party member's 3 hero-specific Masteries (styleIndex 0..2)
    /// using native MSP (or free and unlimited in Training Sandbox), enforcing the balanced per-meetup
    /// upgrade limit shared across the party (2 for 1-2p, 3 for 3-4p).
    /// </summary>
    public bool TryPurchaseStyle(
        int partySlot,
        int styleIndex,
        GameFrame frame,
        IGameBridge game,
        out string message,
        out int messageKind)
    {
        messageKind = 2;
        if ((uint)partySlot >= MaxPartyMembers) { message = "Invalid party member."; return false; }
        if ((uint)styleIndex >= 3u) { message = "Invalid Mastery style."; return false; }

        int partyCount = Math.Clamp(Math.Max(frame.PartyCount, frame.PartyMembers?.Length ?? 1), 1, MaxPartyMembers);
        int effectiveLimit = ResolveVisitLimit(partyCount);
        if (effectiveLimit > 0 && _visitPurchasesUsed >= effectiveLimit)
        {
            message = $"Visit limit reached ({_visitPurchasesUsed}/{effectiveLimit} upgrades this meetup).";
            return false;
        }

        var member = ResolveMemberInfo(frame, partySlot);
        var kit = SkillMasteryCatalog.ResolveKit(member.HeroObjectId);
        var style = (SkillMasteryStyle)styleIndex;
        var def = SkillMasteryCatalog.Get(kit, style);

        int currentRank = _slots[partySlot].Ranks[styleIndex];
        if (currentRank >= SkillMasteryCatalog.MaxRank)
        {
            message = $"{def.Name} is already Tier III (MAX) on {member.Name}.";
            return false;
        }

        int nextRank = currentRank + 1;
        long price = FreeSandboxShop ? 0 : SkillMasteryCatalog.PriceForRank(nextRank);
        if (!FreeSandboxShop)
        {
            long msp = game.GetNativeMsp();
            if (msp < price)
            {
                message = $"Not enough MSP ({price:N0} MSP required).";
                return false;
            }
            if (!game.TrySpendNativeMsp(price))
            {
                message = "MSP wallet unavailable.";
                return false;
            }
        }

        _slots[partySlot].Ranks[styleIndex] = nextRank;
        _visitPurchasesUsed++;
        messageKind = 1;
        string tierRoman = nextRank switch { 1 => "I", 2 => "II", _ => "III" };
        string tierTitle = nextRank switch { 1 => def.Tier1Title, 2 => def.Tier2Title, _ => def.Tier3Title };
        message = FreeSandboxShop
            ? $"Awakened {def.Name} Tier {tierRoman} ({tierTitle}) on {member.Name} [Sandbox Free]!"
            : currentRank == 0
                ? $"Awakened {def.Name} Tier I ({tierTitle}) on {member.Name} for {price:N0} MSP!"
                : $"Mastered {def.Name} to Tier {tierRoman} ({tierTitle}) on {member.Name} for {price:N0} MSP!";
        return true;
    }

    private int ResolveVisitLimit(int partyCount)
    {
        if (FreeSandboxShop) return 0;
        return _visitPurchaseLimit > 0 ? _visitPurchaseLimit : SkillMasteryCatalog.VisitPurchaseLimitForParty(partyCount);
    }

    public PartyMemberMasteriesView[] BuildPartyViews(GameFrame frame, int currentTick = 0)
    {
        int count = Math.Clamp(Math.Max(frame.PartyCount, frame.PartyMembers?.Length ?? 1), 1, MaxPartyMembers);
        var views = new PartyMemberMasteriesView[count];
        for (int i = 0; i < count; i++)
        {
            var member = ResolveMemberInfo(frame, i);
            var kit = SkillMasteryCatalog.ResolveKit(member.HeroObjectId);
            var hero = SkillMasteryCatalog.GetHero(kit);
            string portraitKey = SkillMasteryCatalog.ResolvePortraitKey(member.HeroObjectId, kit);
            var slotData = _slots[i];

            var items = new SkillMasterySlotView[3];
            int equipped = 0;
            int totalRank = 0;
            for (int stIdx = 0; stIdx < 3; stIdx++)
            {
                var style = (SkillMasteryStyle)stIdx;
                var def = hero.GetStyle(style);
                int rank = slotData.Ranks[stIdx];
                if (rank > 0) equipped++;
                totalRank += rank;

                var (stacks, winRem, statusText) = rank > 0
                    ? InspectLiveState(kit, style, slotData.Styles[stIdx], currentTick)
                    : (0, 0f, "LOCKED");

                items[stIdx] = new SkillMasterySlotView(
                    HeroKit: kit,
                    Style: style,
                    Name: def.Name,
                    SigilSprite: SkillMasteryCatalog.SigilSpriteFor(def, Math.Max(1, rank)),
                    SkillSprite: def.SkillSprite,
                    Rank: rank,
                    MaxRank: SkillMasteryCatalog.MaxRank,
                    Summary: rank > 0 ? SkillMasteryCatalog.FormatDescription(def, rank) : def.ShortRule,
                    TriggerLabel: def.TriggerLabel,
                    StatusText: statusText,
                    Tiers: SkillMasteryCatalog.BuildTiers(def),
                    Effects: SkillMasteryCatalog.BuildEffects(def, rank, Math.Clamp(rank + 1, 1, SkillMasteryCatalog.MaxRank)),
                    ActiveStacks: stacks,
                    ActiveWindowRemaining: winRem,
                    TriggerCount: slotData.Triggers[stIdx]);
            }

            views[i] = new PartyMemberMasteriesView(
                Slot: i,
                Name: member.Name,
                HeroObjectId: member.HeroObjectId,
                HeroKit: kit,
                HeroTitle: hero.Name,
                Element: hero.Element,
                PortraitKey: portraitKey,
                EquippedCount: equipped,
                MaxSlots: SkillMasteryCatalog.MaxSlotsPerMember,
                TotalRank: totalRank,
                MaxTotalRank: SkillMasteryCatalog.MaxTotalRankPerMember,
                Masteries: items);
        }
        return views;
    }

    public HistoriathShopState BuildShopState(int shopId, GameFrame frame, int selectedPartySlot, string message, int messageKind)
    {
        var party = BuildPartyViews(frame);
        int slot = Math.Clamp(selectedPartySlot, 0, Math.Max(0, party.Length - 1));
        var activeMember = party[slot];
        var hero = SkillMasteryCatalog.GetHero(activeMember.HeroKit);
        long msp = frame.NativeMsp;
        int effectiveLimit = ResolveVisitLimit(party.Length);
        bool visitLimitReached = effectiveLimit > 0 && _visitPurchasesUsed >= effectiveLimit;

        var offers = new SkillMasteryOfferView[3];
        for (int i = 0; i < 3; i++)
        {
            var style = (SkillMasteryStyle)i;
            var def = hero.GetStyle(style);
            int curRank = _slots[slot].Ranks[i];
            bool maxed = curRank >= SkillMasteryCatalog.MaxRank;
            int nextRank = maxed ? SkillMasteryCatalog.MaxRank : curRank + 1;
            long price = maxed || FreeSandboxShop ? 0 : SkillMasteryCatalog.PriceForRank(nextRank);
            bool affordable = !maxed && (FreeSandboxShop || msp >= price);
            bool canInstall = !maxed && !visitLimitReached && affordable;
            string? blockReason = maxed ? "Max Tier III"
                : visitLimitReached ? "Visit Limit Reached"
                : !affordable ? "Not Enough MSP"
                : null;

            offers[i] = new SkillMasteryOfferView(
                OfferIndex: i,
                HeroKit: activeMember.HeroKit,
                Style: style,
                Name: def.Name,
                SigilSprite: SkillMasteryCatalog.SigilSpriteFor(def, nextRank),
                SkillSprite: def.SkillSprite,
                CurrentRank: curRank,
                NextRank: nextRank,
                MaxRank: SkillMasteryCatalog.MaxRank,
                PriceMsp: price,
                Affordable: affordable,
                CanInstall: canInstall,
                BlockReason: blockReason,
                TriggerLabel: def.TriggerLabel,
                Description: def.ShortRule,
                Tiers: SkillMasteryCatalog.BuildTiers(def),
                Effects: SkillMasteryCatalog.BuildEffects(def, curRank, nextRank));
        }

        return new HistoriathShopState(
            ShopId: shopId,
            NativeMsp: msp,
            UsingRealMsp: !FreeSandboxShop && frame.HasNativeMsp,
            SelectedPartySlot: slot,
            Party: party,
            Offers: offers,
            Message: message,
            MessageKind: messageKind,
            VisitPurchasesUsed: _visitPurchasesUsed,
            VisitPurchaseLimit: effectiveLimit);
    }

    public void ProcessCombatEvents(
        IGameBridge game,
        GameFrame frame,
        ReadOnlySpan<LiveEnemy> live,
        ReadOnlySpan<DefeatedEnemy> deaths,
        ReadOnlySpan<CombatEvent> events,
        int tick) =>
        ProcessCombatEvents(game, frame, progression: null, live, deaths, events, tick, log: null);

    public void ProcessCombatEvents(
        IGameBridge game,
        GameFrame frame,
        Progression? progression,
        ReadOnlySpan<LiveEnemy> live,
        ReadOnlySpan<DefeatedEnemy> deaths,
        ReadOnlySpan<CombatEvent> events,
        int tick,
        Action<string>? log = null)
    {
        if (!game.CanDamage || !frame.CombatAllowed)
            return;

        _currentTick = tick;
        _activeLog = log;
        try
        {
            // 1. Resolve scheduled delayed bursts, DoT zones, and chain arcs.
            ResolvePendingBursts(game, live, tick);
            ResolvePendingDots(game, live, tick);
            ResolvePendingChains(game, live, tick);
            ResolvePendingProjectiles(game, live, tick);
            ResolvePendingExpandingRings(game, live, tick);

            int partyCount = Math.Clamp(Math.Max(frame.PartyCount, frame.PartyMembers?.Length ?? 1), 1, MaxPartyMembers);

            // 2. Step per-tick movement tracking, periodic effects, expirations, and enemy KO hooks.
            for (int slot = 0; slot < partyCount; slot++)
            {
                var data = _slots[slot];
                var member = ResolveMemberInfo(frame, slot);
                UpdateMovementTracking(data, member.Position, tick);
                if (!member.Alive) continue;

                var kit = SkillMasteryCatalog.ResolveKit(member.HeroObjectId);
                StepHeroPeriodic(game, frame, progression, live, deaths, slot, partyCount, member, kit, data, tick);
            }

            // 3. Process combat events per party member + cross-ally hooks (e.g., Katalina Crux T3).
            for (int e = 0; e < events.Length; e++)
            {
                var ev = events[e];
                if ((uint)ev.PartySlot >= (uint)partyCount) continue;

                var member = ResolveMemberInfo(frame, ev.PartySlot);
                var kit = SkillMasteryCatalog.ResolveKit(member.HeroObjectId);
                var data = _slots[ev.PartySlot];
                bool hasExplicitTarget = Encounters.ValidPosition(ev.TargetPosition) && ev.TargetPosition.LengthSquared() > 0.001f;
                Vector3 site = hasExplicitTarget ? ev.TargetPosition
                    : Encounters.ValidPosition(ev.MemberPosition) ? ev.MemberPosition
                    : member.Position;
                if (ev.Kind != CombatEventKind.Damaged && !live.IsEmpty)
                {
                    // Snap surface-hitbox / memberPos-fallback hits onto the struck enemy's pivot so VFX & AoE damage
                    // never miss large bosses or Sir Barrold, while preserving explicit far ranged sites (>= 9m).
                    bool usedMemberFallback = !hasExplicitTarget || Vector3.DistanceSquared(site, member.Position) < 0.04f;
                    float snapRadius = usedMemberFallback ? 14.0f : 5.5f;
                    if (!TryFindNearestEnemy(live, site, 1.0f, out _) && TryFindNearestEnemy(live, site, snapRadius, out var snapped))
                        site = snapped.Position;
                }

                // Cross-ally hook: Katalina Crux T3 (Emerald Frost on any party member's Skill hit at 5 Blade Blue stacks)
                bool isSkillEv = ev.Kind == CombatEventKind.SkillHit ||
                    (ev.Kind != CombatEventKind.Damaged && (ev.AttackFlags & CritOverflow.HitSkillAttackFlag) != 0);
                if (isSkillEv)
                {
                    for (int kSlot = 0; kSlot < partyCount; kSlot++)
                    {
                        if (_slots[kSlot].Ranks[(int)SkillMasteryStyle.Crux] < 3) continue;
                        var kMember = ResolveMemberInfo(frame, kSlot);
                        if (!kMember.Alive || SkillMasteryCatalog.ResolveKit(kMember.HeroObjectId) != HeroMasteryKit.Katalina) continue;
                        var kSt = _slots[kSlot].Styles[(int)SkillMasteryStyle.Crux];
                        if (kSt.Stacks >= 5 && tick < kSt.TimerB && tick >= data.KatalinaEmeraldNextReadyTick)
                        {
                            data.KatalinaEmeraldNextReadyTick = tick + 20; // 2.0s CD per ally
                            int kAtk = Math.Max(1, kMember.Attack > 0 ? kMember.Attack : frame.PlayerAttack);
                            QueueBurst(game, MarkerKind.MasteryFrostFang, site, 4.5f, BurstDmg(frame, progression, kAtk, ev.Amount, 0.30f, 3), tick + 1, false, false);
                            RecordTrigger(_slots[kSlot], SkillMasteryStyle.Crux);
                        }
                    }
                }

                if (data.Ranks[0] == 0 && data.Ranks[1] == 0 && data.Ranks[2] == 0)
                    continue;

                HandleHeroCombatEvent(game, frame, progression, live, ev.PartySlot, partyCount, member, kit, data, ev, site, tick);
            }
        }
        finally
        {
            _activeLog = null;
        }
    }

    public void PopulateMemberMods(GameFrame frame, Span<PartyMemberRuntimeMods> mods, int tick, bool offloadNativeStatuses = false)
    {
        int n = Math.Min(mods.Length, MaxPartyMembers);
        int partyCount = Math.Clamp(Math.Max(frame.PartyCount, frame.PartyMembers?.Length ?? 1), 1, n);

        Span<ModAccum> selfMods = stackalloc ModAccum[MaxPartyMembers];
        Span<NativeStatusIntent> selfStatuses = stackalloc NativeStatusIntent[MaxPartyMembers];
        ModAccum globalPartyAura = default;
        NativeStatusIntent globalPartyStatus = default;
        float globalPartyDmgCut = 0f;
        float partySummonBonus = 0f;
        bool hasCagliostroPhantasmagoria = false;

        // Pass 1: Evaluate each party member's self modifiers and party-wide aura contributions.
        for (int slot = 0; slot < partyCount; slot++)
        {
            var data = _slots[slot];
            if (data.Ranks[0] == 0 && data.Ranks[1] == 0 && data.Ranks[2] == 0) continue;
            var member = ResolveMemberInfo(frame, slot);
            if (!member.Alive) continue;
            var kit = SkillMasteryCatalog.ResolveKit(member.HeroObjectId);

            EvaluateHeroMods(
                frame, slot, partyCount, member, kit, data, tick,
                ref selfMods[slot],
                ref globalPartyAura,
                ref globalPartyDmgCut,
                ref partySummonBonus,
                ref hasCagliostroPhantasmagoria);

            if (offloadNativeStatuses)
            {
                EvaluateHeroNativeStatuses(
                    frame, slot, partyCount, member, kit, data, tick,
                    ref selfStatuses[slot],
                    ref globalPartyStatus);
            }
        }

        // Pass 2: Merge self mods + party auras + conditional shields/auras and apply hard safety clamps.
        for (int slot = 0; slot < partyCount; slot++)
        {
            var member = ResolveMemberInfo(frame, slot);
            var data = _slots[slot];
            var acc = selfMods[slot];
            acc.AddFrom(globalPartyAura);

            float dmgCut = CombineDamageCut(acc.DmgCut, globalPartyDmgCut);

            // Cagliostro Crux T1 per-ally Alchemical Shield (-25% next hit, 8s)
            if (data.AlchemicalShieldExpiresTick > tick)
                dmgCut = CombineDamageCut(dmgCut, 0.25f);

            // Cagliostro Crux T2 Golden Aura (>=80% HP party bonus)
            if (hasCagliostroPhantasmagoria && member.Alive && HpFraction(member) >= 0.80f)
            {
                acc.CritRate += 25f;
                acc.CritDmg += 18f;
                acc.Def += 12f;
            }

            // Skip empty write if nothing active on this slot
            if (!acc.HasAny && dmgCut <= 0f && partySummonBonus <= 0f)
                continue;

            // Offload ONLY the exact generic DEF UP (1), Crit Rate UP (23), and DMG Cut (4) amounts actively
            // delivered by Relink's native ExStatus on this slot, while keeping all hero-unique Mastery stats
            // (which display via value=0 hero-unique mspl* status icons) intact with zero double-dipping!
            float statDef = Math.Clamp(acc.Def, 0f, 50f);
            float statCritRate = Math.Clamp(acc.CritRate, 0f, 100f);
            float modDmgCut = dmgCut;
            if (offloadNativeStatuses)
            {
                var intent = selfStatuses[slot];
                intent.MergeFrom(globalPartyStatus);
                if (data.AlchemicalShieldExpiresTick > tick)
                    intent.SetDmgCut(0.25f, 3.5f);
                if (hasCagliostroPhantasmagoria && member.Alive && HpFraction(member) >= 0.80f)
                {
                    intent.SetDef(0.12f, 4.5f);
                    intent.SetCritRate(0.25f, 4.5f);
                }

                float nativeDefPct = intent.DefVal >= 0.05f && intent.DefDur > 0f ? Math.Clamp(intent.DefVal, 0.05f, 0.50f) * 100f : 0f;
                float nativeCritPct = intent.CritRateVal >= 0.10f && intent.CritRateDur > 0f ? Math.Clamp(intent.CritRateVal, 0.10f, 0.40f) * 100f : 0f;
                float nativeDmgCut = intent.DmgCutVal >= 0.05f && intent.DmgCutDur > 0f ? Math.Clamp(intent.DmgCutVal, 0.05f, 0.70f) : 0f;
                statDef = Math.Clamp(Math.Max(0f, acc.Def - nativeDefPct), 0f, 50f);
                statCritRate = Math.Clamp(Math.Max(0f, acc.CritRate - nativeCritPct), 0f, 100f);
                modDmgCut = ResidualDamageCut(dmgCut, nativeDmgCut);
            }

            var cur = mods[slot];
            float ceiling = Math.Max(cur.DefCapCeiling, acc.DefCeiling > DefenseScaling.BaselineCeiling ? acc.DefCeiling : DefenseScaling.BaselineCeiling);
            mods[slot] = cur with
            {
                DefBonus = cur.DefBonus + statDef,
                DefCapCeiling = Math.Clamp(ceiling, DefenseScaling.BaselineCeiling, 68f),
                SkillCdrBonus = cur.SkillCdrBonus + Math.Clamp(acc.SkillCdr, 0f, 75f),
                SkillCapBonus = cur.SkillCapBonus + Math.Clamp(acc.SkillCap, 0f, 300f),
                NormalCapBonus = cur.NormalCapBonus + Math.Clamp(acc.NormalCap, 0f, 250f),
                SbaCapBonus = cur.SbaCapBonus + Math.Clamp(acc.SbaCap, 0f, 250f),
                SbaGainBonus = cur.SbaGainBonus + Math.Clamp(acc.SbaGain, 0f, 200f),
                CritRateBonus = cur.CritRateBonus + statCritRate,
                CritDamageBonus = cur.CritDamageBonus + Math.Clamp(acc.CritDmg, 0f, 180f),
                NormalPostCapBonusPercent = cur.NormalPostCapBonusPercent + Math.Clamp(acc.NormalPostCap, 0f, 350f),
                ChargedPostCapBonusPercent = cur.ChargedPostCapBonusPercent + Math.Clamp(acc.ChargedPostCap, 0f, 350f),
                FinisherPostCapBonusPercent = cur.FinisherPostCapBonusPercent + Math.Clamp(acc.FinisherPostCap, 0f, 350f),
                RangedPostCapBonusPercent = cur.RangedPostCapBonusPercent + Math.Clamp(acc.RangedPostCap, 0f, 300f),
                LinkPostCapBonusPercent = cur.LinkPostCapBonusPercent + Math.Clamp(acc.LinkPostCap, 0f, 350f),
                SkillPostCapBonusPercent = cur.SkillPostCapBonusPercent + Math.Clamp(acc.SkillPostCap, 0f, 550f),
                SbaPostCapBonusPercent = cur.SbaPostCapBonusPercent + Math.Clamp(acc.SbaPostCap, 0f, 400f),
                SummonDamageBonusPercent = cur.SummonDamageBonusPercent + Math.Clamp(partySummonBonus, 0f, 150f),
                IncomingDamageReductionFraction = Math.Clamp(CombineDamageCut(cur.IncomingDamageReductionFraction, modDmgCut), 0f, 0.45f),
                EugenChargedTriShot = cur.EugenChargedTriShot || acc.EugenChargedTriShot,
                TweyenMultilockExtraArrows = Math.Max(cur.TweyenMultilockExtraArrows, acc.TweyenMultilockExtraArrows),
                AutoPerfectTiming = cur.AutoPerfectTiming || acc.AutoPerfectTiming,
                IoFastCharge = cur.IoFastCharge || acc.IoFastCharge,
            };
        }
    }

    private static readonly NativePlayerStatusKind[] AllNativeStatuses =
    [
        NativePlayerStatusKind.StoutHeart,
        NativePlayerStatusKind.DmgCut,
        NativePlayerStatusKind.DefUp,
        NativePlayerStatusKind.Veil,
        NativePlayerStatusKind.Barrier,
        NativePlayerStatusKind.MirrorImage,
        NativePlayerStatusKind.Regen,
        NativePlayerStatusKind.Drain,
        NativePlayerStatusKind.SuppDmg,
        NativePlayerStatusKind.Phantasmagoria,
        NativePlayerStatusKind.AttackUp,
        NativePlayerStatusKind.SkillDmgUp,
        NativePlayerStatusKind.CritRateUp,
        NativePlayerStatusKind.DamageCapUp,
        NativePlayerStatusKind.AmplifyDmg,
    ];

    /// <summary>
    /// Synchronizes every party member's active Skill Mastery buffs directly onto Relink's native
    /// <c>BehaviorPlayerBase+0xae0 ExStatus</c> so hero-unique stackable statuses (e.g. Seofon's
    /// Sovereign &amp; Star Sea, Siegfried's Dragonsbane Pulse / Dark Zeal / Daybreak, Katalina's Blade Blue, etc.)
    /// render with their exact live stack counts and authentic icons, while generic stat-up icons ONLY appear
    /// for Masteries that explicitly advertise generic buffs.
    /// </summary>
    public void SyncNativeStatuses(IGameBridge game, GameFrame frame, int tick)
    {
        if (!game.SupportsNativePlayerStatuses)
            return;

        int partyCount = Math.Clamp(Math.Max(frame.PartyCount, frame.PartyMembers?.Length ?? 1), 1, MaxPartyMembers);
        if (!frame.CombatAllowed)
            return;

        Span<NativeStatusIntent> selfStatuses = stackalloc NativeStatusIntent[MaxPartyMembers];
        NativeStatusIntent globalPartyStatus = default;
        bool hasCagliostroPhantasmagoria = false;

        // Pass 1: Evaluate each hero's explicit hero-unique & advertised generic native status intents.
        for (int slot = 0; slot < partyCount; slot++)
        {
            var data = _slots[slot];
            if (data.Ranks[0] == 0 && data.Ranks[1] == 0 && data.Ranks[2] == 0) continue;
            var member = ResolveMemberInfo(frame, slot);
            if (!member.Alive) continue;
            var kit = SkillMasteryCatalog.ResolveKit(member.HeroObjectId);
            if (kit == HeroMasteryKit.Cagliostro && data.Ranks[(int)SkillMasteryStyle.Crux] >= 2)
                hasCagliostroPhantasmagoria = true;

            EvaluateHeroNativeStatuses(
                frame, slot, partyCount, member, kit, data, tick,
                ref selfStatuses[slot],
                ref globalPartyStatus);
        }

        // Pass 2: Merge self + party intents and diff-sync both generic and hero-unique stackable statuses!
        for (int slot = 0; slot < MaxPartyMembers; slot++)
        {
            var data = _slots[slot];
            if (slot >= partyCount)
            {
                ClearSlotTrackedNativeStatuses(game, slot, data);
                continue;
            }
            var member = ResolveMemberInfo(frame, slot);
            if (!member.Alive)
            {
                ClearSlotTrackedNativeStatuses(game, slot, data);
                continue;
            }

            var intent = selfStatuses[slot];
            intent.MergeFrom(globalPartyStatus);

            if (data.AlchemicalShieldExpiresTick > tick)
            {
                float rem = (data.AlchemicalShieldExpiresTick - tick) / (float)RunDirector.TicksPerSecond;
                intent.SetDmgCut(0.25f, Math.Max(3.5f, rem));
                intent.SetBarrier(0.14f);
            }

            if (hasCagliostroPhantasmagoria && HpFraction(member) >= 0.80f)
            {
                // Generic advertised DEF UP and Crit Rate UP only (never touch Cagliostro's native Phantasmagoria #33!).
                intent.SetDef(0.12f, 4.5f);
                intent.SetCritRate(0.25f, 4.5f);
            }

            long maxHp = Math.Max(10_000L, member.MaxHitPoints);
            ApplySlotNativeStatusDiff(game, slot, data, intent, maxHp, tick);
        }
    }

    public void ClearAllNativeStatuses(IGameBridge game)
    {
        if (!game.SupportsNativePlayerStatuses) return;
        for (int slot = 0; slot < MaxPartyMembers; slot++)
            ClearSlotTrackedNativeStatuses(game, slot, _slots[slot]);
    }

    private static void ClearSlotTrackedNativeStatuses(IGameBridge game, int slot, MemberSlotData data)
    {
        for (int i = 0; i < AllNativeStatuses.Length; i++)
        {
            if (data.NativeActive[i])
            {
                data.NativeActive[i] = false;
                data.NativeLastValue[i] = 0f;
                data.NativeNextRefreshTick[i] = 0;
                game.ClearPartyStatus(slot, AllNativeStatuses[i]);
            }
        }
        if (data.ActiveUniqueStatuses.Count > 0)
        {
            foreach (int statusId in data.ActiveUniqueStatuses.Keys)
                game.ClearPartyUniqueStatus(slot, statusId);
            data.ActiveUniqueStatuses.Clear();
        }
    }

    private static void ApplySlotNativeStatusDiff(
        IGameBridge game,
        int slot,
        MemberSlotData data,
        in NativeStatusIntent intent,
        long memberMaxHp,
        int tick)
    {
        for (int i = 0; i < AllNativeStatuses.Length; i++)
        {
            var kind = AllNativeStatuses[i];
            bool desired = intent.TryGet(kind, memberMaxHp, out float dur, out float val);
            bool wasActive = data.NativeActive[i];

            if (!desired)
            {
                if (wasActive)
                {
                    data.NativeActive[i] = false;
                    data.NativeLastValue[i] = 0f;
                    data.NativeNextRefreshTick[i] = 0;
                    game.ClearPartyStatus(slot, kind);
                }
                continue;
            }

            // Consumable charge/shield buffs (Barrier, Mirror Image) use an 8.0s re-application cooldown
            // so broken shields or spent dodge charges never spam-refresh into invincibility.
            bool isConsumable = kind is NativePlayerStatusKind.Barrier or NativePlayerStatusKind.MirrorImage;
            if (isConsumable)
            {
                if (!wasActive || tick >= data.NativeNextRefreshTick[i])
                {
                    data.NativeActive[i] = true;
                    data.NativeLastValue[i] = val;
                    data.NativeNextRefreshTick[i] = tick + 80; // 8.0s cooldown between refreshes
                    game.ApplyPartyStatus(slot, kind, dur, val);
                }
                continue;
            }

            bool valueChanged = MathF.Abs(val - data.NativeLastValue[i]) >= 0.04f;
            if (!wasActive || valueChanged || tick >= data.NativeNextRefreshTick[i])
            {
                data.NativeActive[i] = true;
                data.NativeLastValue[i] = val;
                data.NativeNextRefreshTick[i] = tick + 20; // smooth 2.0s rolling refresh for 4.5s+ timers
                game.ApplyPartyStatus(slot, kind, dur, val);
            }
        }

        // Diff-sync hero-unique & stackable native Relink statuses (e.g. Seofon Sovereign / Star Sea, Siegfried Dragonsbane Pulse / Daybreak).
        if (data.ActiveUniqueStatuses.Count > 0)
        {
            Span<int> toRemove = stackalloc int[12];
            int removeCount = 0;
            foreach (int existingId in data.ActiveUniqueStatuses.Keys)
            {
                if (!intent.ContainsUnique(existingId) && removeCount < toRemove.Length)
                    toRemove[removeCount++] = existingId;
            }
            for (int r = 0; r < removeCount; r++)
            {
                int id = toRemove[r];
                data.ActiveUniqueStatuses.Remove(id);
                game.ClearPartyUniqueStatus(slot, id);
            }
        }

        for (int u = 0; u < intent.UniqueCount; u++)
        {
            var entry = intent.GetUnique(u);
            bool hadPrev = data.ActiveUniqueStatuses.TryGetValue(entry.StatusId, out var prev);
            bool stacksChanged = !hadPrev || prev.Stacks != entry.Stacks || prev.MaxStacks != entry.MaxStacks;
            if (stacksChanged || tick >= prev.NextRefreshTick)
            {
                data.ActiveUniqueStatuses[entry.StatusId] = new UniqueStatusTracker(
                    entry.Stacks,
                    entry.MaxStacks,
                    entry.IsStackable,
                    tick + 20);
                game.ApplyPartyUniqueStatus(
                    slot,
                    entry.StatusId,
                    entry.Duration,
                    entry.Stacks,
                    entry.MaxStacks,
                    entry.IsStackable,
                    value: 0f);
            }
        }
    }

    public void AppendMarkers(IGameBridge game, List<HudMarker> output, int tick)
    {
        for (int i = 0; i < _pendingBursts.Count; i++)
        {
            var b = _pendingBursts[i];
            if (b.Visual?.State == SpellVisualState.Unavailable && game.TryProject(b.Center, out var norm))
                output.Add(new HudMarker(norm, b.Kind, 0.65f));
        }
        for (int i = 0; i < _pendingDots.Count; i++)
        {
            var z = _pendingDots[i];
            if (z.Visual.State == SpellVisualState.Unavailable && game.TryProject(z.Center, out var norm))
                output.Add(new HudMarker(norm, z.Kind, 0.65f));
        }
        for (int i = 0; i < _cues.Length; i++)
        {
            var cue = _cues[i];
            int age = tick - cue.SpawnTick;
            if (cue.SpawnTick > 0 && age >= 0 && age < CueLifetime)
            {
                float strength = 1f - age / (float)CueLifetime;
                if (game.TryProject(cue.Position + new Vector3(0, 2.2f, 0), out var normalized))
                    output.Add(new HudMarker(normalized, cue.Kind, strength, cue.Damage));
            }
        }
    }

    // ---- Shared Combat & Scheduling Helpers ----

    private void RecordTrigger(MemberSlotData data, SkillMasteryStyle style)
    {
        data.Triggers[(int)style]++;
        _totalTriggers++;
    }

    private static float CombineDamageCut(float a, float b)
    {
        float ca = Math.Clamp(a, 0f, 0.80f);
        float cb = Math.Clamp(b, 0f, 0.80f);
        return 1f - (1f - ca) * (1f - cb);
    }

    private static float ResidualDamageCut(float total, float nativeApplied)
    {
        float t = Math.Clamp(total, 0f, 0.80f);
        float n = Math.Clamp(nativeApplied, 0f, 0.70f);
        if (t <= n || n >= 0.99f) return 0f;
        return Math.Clamp((t - n) / (1f - n), 0f, 0.80f);
    }

    private static void UpdateMovementTracking(MemberSlotData data, Vector3 pos, int tick)
    {
        if (!Encounters.ValidPosition(pos)) return;
        if (!data.HasLastPos)
        {
            data.LastPos = pos;
            data.StillAnchor = pos;
            data.HasLastPos = true;
            data.MoveWindowStartTick = tick;
            return;
        }
        float dx = pos.X - data.LastPos.X;
        float dz = pos.Z - data.LastPos.Z;
        float stepDist = MathF.Sqrt(dx * dx + dz * dz);
        data.LastPos = pos;
        if (stepDist > 0.05f && float.IsFinite(stepDist))
            data.LastMoveDir = new Vector3(dx / stepDist, 0f, dz / stepDist);

        if (tick - data.MoveWindowStartTick >= 20)
        {
            data.MoveWindowStartTick = tick;
            data.MoveAccum = stepDist;
        }
        else
        {
            data.MoveAccum += stepDist;
        }

        // Standing in place increments regardless of world position (Io Astral Leyline).
        if (dx * dx + dz * dz <= 0.18f * 0.18f)
        {
            data.StillTicks = Math.Min(600, data.StillTicks + 1);
        }
        else
        {
            data.StillAnchor = pos;
            data.StillTicks = 0;
        }
    }

    private void QueueBurst(IGameBridge game, MarkerKind kind, Vector3 center, float radius, int damage, int dueTick, bool frostbite, bool glaciate,
        float yawRadians = float.NaN, int visualDelayTicks = 0, bool playSound = true)
    {
        if (!Encounters.ValidPosition(center) || _pendingBursts.Count >= MaxPendingBursts || damage <= 0)
            return;
        int requestedDelay = Math.Max(1, dueTick - _currentTick);
        int delayTicks = Math.Max(requestedDelay - visualDelayTicks, SpellScheduler.ImpactDelayTicks(kind, 1));
        var burst = new PendingBurst(kind, center, radius, damage, _currentTick + visualDelayTicks, delayTicks,
            yawRadians, frostbite, glaciate, playSound);
        if (visualDelayTicks == 0)
            StartBurstVisual(game, burst, _currentTick);
        _pendingBursts.Add(burst);
        if (!_firstProcLogged)
        {
            _firstProcLogged = true;
            _activeLog?.Invoke($"mastery proc: burst vfx={kind} at ({center.X:0.0},{center.Z:0.0}) r={radius:0.0}m dmg={damage} delay={(visualDelayTicks + delayTicks) / 10f:0.0}s");
        }
    }

    private static void StartBurstVisual(IGameBridge game, PendingBurst burst, int tick)
    {
        burst.Visual = float.IsFinite(burst.YawRadians)
            ? game.SpawnSpellEffectFacing(burst.Kind, burst.Center, burst.YawRadians, burst.Radius, 1)
            : game.SpawnSpellEffect(burst.Kind, burst.Center, burst.Radius, 1f, 1, burst.PlaySound);
        burst.VisualTick = tick;
        if (burst.Visual.State != SpellVisualState.Pending)
            burst.DueTick = tick + burst.DelayTicks;
    }

    private void QueueDotZone(
        IGameBridge game,
        int ownerSlot,
        SkillMasteryStyle ownerStyle,
        MarkerKind kind,
        Vector3 center,
        float radius,
        int tickDamage,
        int intervalTicks,
        int totalTicks,
        int startTick,
        bool frostbite = false,
        bool glaciateOnEnd = false)
    {
        if (!Encounters.ValidPosition(center) || _pendingDots.Count >= MaxPendingDotZones || tickDamage <= 0 || totalTicks <= 0)
            return;
        int step = Math.Max(2, intervalTicks);
        var visual = game.SpawnSpellEffect(kind, center, radius, 1f, 2, playSound: true);
        int nextTick = visual.State != SpellVisualState.Pending ? startTick + step : 0;
        _pendingDots.Add(new PendingDotZone(
            ownerSlot, ownerStyle, kind, center, radius, tickDamage,
            step, startTick, totalTicks, visual, frostbite, glaciateOnEnd)
        {
            NextTick = nextTick
        });
        if (!_firstProcLogged)
        {
            _firstProcLogged = true;
            _activeLog?.Invoke($"mastery proc: zone vfx={kind} at ({center.X:0.0},{center.Z:0.0}) r={radius:0.0}m dmg/tick={tickDamage} ticks={totalTicks}");
        }
    }

    private void ExtendDotZone(int ownerSlot, SkillMasteryStyle ownerStyle, int extraTicks, int maxBonusTicks)
    {
        for (int i = _pendingDots.Count - 1; i >= 0; i--)
        {
            var z = _pendingDots[i];
            if (z.OwnerSlot == ownerSlot && z.OwnerStyle == ownerStyle)
            {
                if (z.BonusTicksAdded < maxBonusTicks)
                {
                    int add = Math.Min(extraTicks, maxBonusTicks - z.BonusTicksAdded);
                    z.RemainingTicks += add;
                    z.BonusTicksAdded += add;
                }
                return;
            }
        }
    }

    private void QueueChainArc(IGameBridge game, MarkerKind kind, Vector3 origin, float radius, int maxHops, int damage, int tick)
    {
        if (!Encounters.ValidPosition(origin) || _pendingChains.Count >= MaxPendingChains || maxHops <= 0 || damage <= 0)
            return;
        _pendingChains.Add(new PendingChain(kind, origin, radius, maxHops, damage, tick + 1, new HashSet<ActorKey>(maxHops)));
        if (!_firstProcLogged)
        {
            _firstProcLogged = true;
            _activeLog?.Invoke($"mastery proc: chain vfx={kind} hops<={maxHops} at ({origin.X:0.0},{origin.Z:0.0}) dmg={damage}");
        }
    }

    /// <summary>
    /// A straight-flying, piercing projectile (the Mastery version of a native ShotMoveStraightAction shot): the visual travels
    /// from <paramref name="origin"/> along <paramref name="direction"/> and every enemy within <paramref name="halfWidth"/> of
    /// its path is hit once. <paramref name="launchTick"/> staggers volleys; the visual spawns at launch.
    /// </summary>
    private void QueueProjectile(IGameBridge game, MarkerKind kind, Vector3 origin, Vector3 direction, float speed, float travelSeconds,
        float halfWidth, int damage, int launchTick, bool frostbite = false)
    {
        var dir = new Vector3(direction.X, 0f, direction.Z);
        float len = dir.Length();
        if (!Encounters.ValidPosition(origin) || _pendingProjectiles.Count >= MaxPendingProjectiles || damage <= 0 ||
            !float.IsFinite(len) || len < 0.001f || speed <= 0f || travelSeconds <= 0f)
            return;
        int travelTicks = Math.Max(1, (int)MathF.Round(travelSeconds * RunDirector.TicksPerSecond));
        _pendingProjectiles.Add(new PendingProjectile(kind, origin, dir / len, speed, travelTicks, halfWidth, damage, launchTick, frostbite));
        if (!_firstProcLogged)
        {
            _firstProcLogged = true;
            _activeLog?.Invoke($"mastery proc: projectile vfx={kind} from ({origin.X:0.0},{origin.Z:0.0}) {speed:0}m/s x {travelSeconds:0.0}s width {halfWidth * 2f:0.0}m dmg={damage}");
        }
    }

    private void ResolvePendingProjectiles(IGameBridge game, ReadOnlySpan<LiveEnemy> live, int tick)
    {
        for (int i = 0; i < _pendingProjectiles.Count;)
        {
            var p = _pendingProjectiles[i];
            if (p.Visual is null)
            {
                if (tick < p.LaunchTick) { i++; continue; }
                p.Visual = game.SpawnSpellProjectile(p.Kind, p.Origin, p.Direction, p.Speed, p.TravelTicks / (float)RunDirector.TicksPerSecond);
                p.QueuedTick = tick;
            }
            if (p.StartTick < 0)
            {
                // Hold damage until the visual is actually flying, so the hits line up with the shot (bounded wait).
                if (p.Visual.State == SpellVisualState.Pending && tick - p.QueuedTick < VisualWaitTicks) { i++; continue; }
                if (p.Visual.State == SpellVisualState.Pending) p.Visual.State = SpellVisualState.Unavailable;
                p.StartTick = tick;
            }
            int elapsed = Math.Min(tick - p.StartTick, p.TravelTicks);
            float reach = p.Speed * elapsed / RunDirector.TicksPerSecond;
            SweepProjectile(game, live, p, p.Traveled, reach, tick);
            p.Traveled = reach;
            if (elapsed >= p.TravelTicks)
                _pendingProjectiles.RemoveAt(i);
            else
                i++;
        }
    }

    private void SweepProjectile(IGameBridge game, ReadOnlySpan<LiveEnemy> live, PendingProjectile p, float from, float to, int tick)
    {
        const float Forgiveness = 1.0f; // same hitbox-pivot forgiveness as ApplyAoEDamage
        float lateralMax = p.HalfWidth + Forgiveness;
        float lo = from - Forgiveness, hi = to + Forgiveness;
        for (int e = 0; e < live.Length; e++)
        {
            if (p.HitKeys.Contains(live[e].Key)) continue;
            float rx = live[e].Position.X - p.Origin.X;
            float rz = live[e].Position.Z - p.Origin.Z;
            float along = rx * p.Direction.X + rz * p.Direction.Z;
            if (along < lo || along > hi) continue;
            if (MathF.Abs(rx * p.Direction.Z - rz * p.Direction.X) > lateralMax) continue;
            if (!game.TryRead(live[e].Key, out var sample) || sample.HitPoints <= 0 || !Encounters.ValidPosition(sample.Position)) continue;
            p.HitKeys.Add(live[e].Key);
            if (game.Damage(live[e].Key, p.Damage, out int dealt, out bool nativeNumber))
            {
                if (!_firstDamageLogged && dealt > 0)
                {
                    _firstDamageLogged = true;
                    _activeLog?.Invoke($"mastery damage: {p.Kind} projectile pierced for {dealt} at ({sample.Position.X:0.0},{sample.Position.Z:0.0}) nativePopup={nativeNumber}");
                }
                if (p.Frostbite) game.ApplyStatus(live[e].Key, FrostbiteStatusId, 6.0f);
                DamageDealt += Math.Max(0, dealt);
                if (!nativeNumber && dealt > 0)
                    RecordCue(sample.Position, p.Kind, tick, dealt);
            }
        }
    }

    /// <summary>Horizontal unit direction from <paramref name="from"/> to <paramref name="to"/>; falls back to the member's last move direction.</summary>
    private static Vector3 AimDirection(MemberSlotData data, Vector3 from, Vector3 to)
    {
        var d = new Vector3(to.X - from.X, 0f, to.Z - from.Z);
        float len = d.Length();
        if (float.IsFinite(len) && len > 0.5f) return d / len;
        return data.LastMoveDir != Vector3.Zero ? data.LastMoveDir : Vector3.UnitZ;
    }

    private static float YawOf(Vector3 dir) => MathF.Atan2(dir.X, dir.Z);

    /// <summary>
    /// Expanding hollow ring matching em7300 ground-wave attacks (5m -> 30m over 3.5s, 5m band width).
    /// Hits each living enemy at most once per wave as the wavefront sweeps past.
    /// </summary>
    private void QueueExpandingRing(IGameBridge game, MarkerKind kind, Vector3 center, float startRadius, float endRadius,
        float bandWidth, int durationTicks, int damage, int tick)
    {
        if (!Encounters.ValidPosition(center) || _pendingRings.Count >= MaxPendingRings || damage <= 0 || durationTicks <= 0)
            return;
        var visual = game.SpawnSpellEffect(kind, center, endRadius, 1f, 1, playSound: true);
        int startTick = visual.State != SpellVisualState.Pending ? tick : -1;
        _pendingRings.Add(new PendingExpandingRing(kind, center, startRadius, endRadius, bandWidth, durationTicks, damage, tick, startTick, visual));
        if (!_firstProcLogged)
        {
            _firstProcLogged = true;
            _activeLog?.Invoke($"mastery proc: ring vfx={kind} at ({center.X:0.0},{center.Z:0.0}) {startRadius:0.0}->{endRadius:0.0}m band={bandWidth:0.0}m dmg={damage}");
        }
    }

    private void ResolvePendingExpandingRings(IGameBridge game, ReadOnlySpan<LiveEnemy> live, int tick)
    {
        const float Forgiveness = 1.0f;
        for (int i = 0; i < _pendingRings.Count;)
        {
            var r = _pendingRings[i];
            if (r.StartTick < 0)
            {
                if (r.Visual.State == SpellVisualState.Pending && tick - r.QueuedTick < VisualWaitTicks) { i++; continue; }
                if (r.Visual.State == SpellVisualState.Pending) r.Visual.State = SpellVisualState.Unavailable;
                r.StartTick = tick;
            }
            int elapsed = Math.Clamp(tick - r.StartTick, 0, r.DurationTicks);
            float frac = elapsed / (float)r.DurationTicks;
            float outer = r.StartRadius + (r.EndRadius - r.StartRadius) * frac;
            float inner = Math.Max(0f, outer - r.BandWidth);
            float hiSq = (outer + Forgiveness) * (outer + Forgiveness);
            float lo = Math.Max(0f, inner - Forgiveness);
            float loSq = lo * lo;
            float broadSq = (outer + Forgiveness + 4f) * (outer + Forgiveness + 4f);
            for (int e = 0; e < live.Length; e++)
            {
                if (r.HitKeys.Contains(live[e].Key)) continue;
                float cdx = live[e].Position.X - r.Center.X;
                float cdz = live[e].Position.Z - r.Center.Z;
                if (cdx * cdx + cdz * cdz > broadSq) continue;
                if (!game.TryRead(live[e].Key, out var sample) || sample.HitPoints <= 0 || !Encounters.ValidPosition(sample.Position)) continue;
                float dx = sample.Position.X - r.Center.X;
                float dz = sample.Position.Z - r.Center.Z;
                float dSq = dx * dx + dz * dz;
                if (dSq < loSq || dSq > hiSq) continue;
                r.HitKeys.Add(live[e].Key);
                if (game.Damage(live[e].Key, r.Damage, out int dealt, out bool nativeNumber))
                {
                    if (!_firstDamageLogged && dealt > 0)
                    {
                        _firstDamageLogged = true;
                        _activeLog?.Invoke($"mastery damage: {r.Kind} ring dealt {dealt} at ({sample.Position.X:0.0},{sample.Position.Z:0.0}) nativePopup={nativeNumber}");
                    }
                    DamageDealt += Math.Max(0, dealt);
                    if (!nativeNumber && dealt > 0)
                        RecordCue(sample.Position, r.Kind, tick, dealt);
                }
            }
            if (elapsed >= r.DurationTicks) _pendingRings.RemoveAt(i);
            else i++;
        }
    }

    private void ResolvePendingBursts(IGameBridge game, ReadOnlySpan<LiveEnemy> live, int tick)
    {
        // Rain of Fury's native hitbox starts at 0.13 s and repeats at 0.25 s intervals for 1.5 s.
        ReadOnlySpan<int> rainTicks = [1, 4, 6, 9, 11, 14];
        for (int i = 0; i < _pendingBursts.Count;)
        {
            var b = _pendingBursts[i];
            if (b.Visual is null)
            {
                if (tick < b.VisualTick) { i++; continue; }
                StartBurstVisual(game, b, tick);
                i++;
                continue;
            }
            if (b.DueTick == 0)
            {
                if (b.Visual.State == SpellVisualState.Pending && tick - b.VisualTick < VisualWaitTicks)
                {
                    i++;
                    continue;
                }
                if (b.Visual.State == SpellVisualState.Pending)
                    b.Visual.State = SpellVisualState.Unavailable;
                b.DueTick = tick + b.DelayTicks;
            }
            if (tick < b.DueTick) { i++; continue; }
            int damage = b.Damage;
            bool continues = false;
            if (b.Kind == MarkerKind.MasteryZetaDive)
            {
                int pulse = b.PulsesApplied++;
                damage = (int)(((long)damage * (pulse + 1) / rainTicks.Length) - ((long)damage * pulse / rainTicks.Length));
                continues = b.PulsesApplied < rainTicks.Length;
                if (continues)
                    b.DueTick = tick + rainTicks[pulse + 1] - rainTicks[pulse];
            }
            if (continues) i++;
            else _pendingBursts.RemoveAt(i);
            if (damage > 0)
                ApplyAoEDamage(game, live, b.Kind, b.Center, b.Radius, damage, tick, b.ApplyFrostbite, b.ApplyGlaciate);
        }
    }

    private void ResolvePendingDots(IGameBridge game, ReadOnlySpan<LiveEnemy> live, int tick)
    {
        for (int i = 0; i < _pendingDots.Count;)
        {
            var z = _pendingDots[i];
            if (z.NextTick == 0)
            {
                if (z.Visual.State == SpellVisualState.Pending && tick - z.QueuedTick < VisualWaitTicks)
                {
                    i++;
                    continue;
                }
                if (z.Visual.State == SpellVisualState.Pending)
                    z.Visual.State = SpellVisualState.Unavailable;
                z.NextTick = tick + z.IntervalTicks;
            }
            if (tick < z.NextTick) { i++; continue; }
            z.RemainingTicks--;
            bool finalTick = z.RemainingTicks <= 0;
            ApplyAoEDamage(game, live, z.Kind, z.Center, z.Radius, z.TickDamage, tick, z.ApplyFrostbite, finalTick && z.GlaciateOnEnd);
            if (finalTick)
            {
                _pendingDots.RemoveAt(i);
            }
            else
            {
                z.NextTick = tick + z.IntervalTicks;
                i++;
            }
        }
    }

    private void ResolvePendingChains(IGameBridge game, ReadOnlySpan<LiveEnemy> live, int tick)
    {
        for (int i = 0; i < _pendingChains.Count;)
        {
            var c = _pendingChains[i];
            if (tick < c.NextTick) { i++; continue; }

            // Find nearest unhit living target (or fallback to any living target if fewer mobs than hops, e.g. boss/dummy).
            int bestIdx = -1;
            float bestDistSq = c.Radius * c.Radius;
            Vector3 bestPos = default;
            int fallbackIdx = -1;
            float fallbackDistSq = c.Radius * c.Radius;
            Vector3 fallbackPos = default;

            for (int e = 0; e < live.Length; e++)
            {
                if (!game.TryRead(live[e].Key, out var sample) || sample.HitPoints <= 0 || !Encounters.ValidPosition(sample.Position)) continue;
                float dx = sample.Position.X - c.Origin.X;
                float dz = sample.Position.Z - c.Origin.Z;
                float dSq = dx * dx + dz * dz;
                if (dSq > c.Radius * c.Radius) continue;
                if (!c.HitKeys.Contains(live[e].Key) && dSq <= bestDistSq)
                {
                    bestDistSq = dSq;
                    bestIdx = e;
                    bestPos = sample.Position;
                }
                if (dSq <= fallbackDistSq)
                {
                    fallbackDistSq = dSq;
                    fallbackIdx = e;
                    fallbackPos = sample.Position;
                }
            }

            int pick = bestIdx >= 0 ? bestIdx : fallbackIdx;
            if (pick < 0)
            {
                _pendingChains.RemoveAt(i);
                continue;
            }

            var target = live[pick];
            var targetPos = bestIdx >= 0 ? bestPos : fallbackPos;
            c.HitKeys.Add(target.Key);
            c.Origin = targetPos;
            game.SpawnSpellEffect(c.Kind, targetPos, 3.5f, 1f, 1, playSound: true);
            if (game.Damage(target.Key, c.Damage, out int dealt, out bool nativeNumber))
            {
                if (!_firstDamageLogged && dealt > 0)
                {
                    _firstDamageLogged = true;
                    _activeLog?.Invoke($"mastery damage: {c.Kind} chain dealt {dealt} at ({targetPos.X:0.0},{targetPos.Z:0.0}) nativePopup={nativeNumber}");
                }
                DamageDealt += Math.Max(0, dealt);
                if (!nativeNumber && dealt > 0)
                    RecordCue(targetPos, c.Kind, tick, dealt);
            }

            c.HopsRemaining--;
            if (c.HopsRemaining <= 0)
            {
                _pendingChains.RemoveAt(i);
            }
            else
            {
                c.NextTick = tick + 2; // 0.2s stagger between hops
                i++;
            }
        }
    }

    private void ApplyAoEDamage(
        IGameBridge game,
        ReadOnlySpan<LiveEnemy> live,
        MarkerKind kind,
        Vector3 center,
        float radius,
        int damage,
        int tick,
        bool frostbite,
        bool glaciate)
    {
        float effectiveRadius = radius + 1.0f; // +1.0m hitbox-pivot forgiveness for large bosses & Sir Barrold
        float radSq = effectiveRadius * effectiveRadius;
        float broadSq = (effectiveRadius + 4f) * (effectiveRadius + 4f);
        for (int e = 0; e < live.Length; e++)
        {
            float cdx = live[e].Position.X - center.X;
            float cdz = live[e].Position.Z - center.Z;
            if (cdx * cdx + cdz * cdz > broadSq) continue;
            if (!game.TryRead(live[e].Key, out var sample) || sample.HitPoints <= 0 || !Encounters.ValidPosition(sample.Position)) continue;
            float dx = sample.Position.X - center.X;
            float dz = sample.Position.Z - center.Z;
            if (dx * dx + dz * dz > radSq) continue;
            if (game.Damage(live[e].Key, damage, out int dealt, out bool nativeNumber))
            {
                if (!_firstDamageLogged && dealt > 0)
                {
                    _firstDamageLogged = true;
                    _activeLog?.Invoke($"mastery damage: {kind} dealt {dealt} at ({sample.Position.X:0.0},{sample.Position.Z:0.0}) nativePopup={nativeNumber}");
                }
                if (frostbite) game.ApplyStatus(live[e].Key, FrostbiteStatusId, 6.0f);
                if (glaciate) game.ApplyStatus(live[e].Key, GlaciateStatusId, 2.5f);
                DamageDealt += Math.Max(0, dealt);
                if (!nativeNumber && dealt > 0)
                    RecordCue(sample.Position, kind, tick, dealt);
            }
        }
    }

    private void RecordCue(Vector3 pos, MarkerKind kind, int tick, int dealt)
    {
        _cues[_nextCue] = new MasteryCue(pos, kind, tick, dealt);
        _nextCue = (_nextCue + 1) % _cues.Length;
    }

    private static void ApplyFrostbiteAround(IGameBridge game, ReadOnlySpan<LiveEnemy> live, Vector3 center, float radius)
    {
        float radSq = (radius + 1.0f) * (radius + 1.0f);
        for (int i = 0; i < live.Length; i++)
        {
            if (!game.TryRead(live[i].Key, out var sample) || sample.HitPoints <= 0 || !Encounters.ValidPosition(sample.Position)) continue;
            float dx = sample.Position.X - center.X;
            float dz = sample.Position.Z - center.Z;
            if (dx * dx + dz * dz <= radSq)
                game.ApplyStatus(live[i].Key, FrostbiteStatusId, 6.0f);
        }
    }

    private static void HealParty(IGameBridge game, int partyCount, float maxHpFraction)
    {
        for (int s = 0; s < partyCount; s++)
            game.HealPartyMember(s, maxHpFraction);
    }

    private static bool HealLowestAlly(IGameBridge game, GameFrame frame, int partyCount, float maxHpFraction)
    {
        int lowestSlot = 0;
        float lowestRatio = 2f;
        for (int s = 0; s < partyCount; s++)
        {
            var m = ResolveMemberInfo(frame, s);
            if (!m.Alive) continue;
            float ratio = HpFraction(m);
            if (ratio < lowestRatio)
            {
                lowestRatio = ratio;
                lowestSlot = s;
            }
        }
        return lowestRatio < 2f && game.HealPartyMember(lowestSlot, maxHpFraction);
    }

    private static bool AnyAllyBelowHp(GameFrame frame, int partyCount, float threshold)
    {
        for (int s = 0; s < partyCount; s++)
        {
            var m = ResolveMemberInfo(frame, s);
            if (m.Alive && HpFraction(m) < threshold)
                return true;
        }
        return false;
    }

    private static int CountLivingParty(GameFrame frame, int partyCount)
    {
        int alive = 0;
        for (int s = 0; s < partyCount; s++)
            if (ResolveMemberInfo(frame, s).Alive) alive++;
        return Math.Max(1, alive);
    }

    private static bool TryFindNearestEnemy(ReadOnlySpan<LiveEnemy> live, Vector3 center, float maxRadius, out LiveEnemy nearest)
    {
        nearest = default;
        float bestSq = maxRadius * maxRadius;
        bool found = false;
        for (int i = 0; i < live.Length; i++)
        {
            float dx = live[i].Position.X - center.X;
            float dz = live[i].Position.Z - center.Z;
            float dSq = dx * dx + dz * dz;
            if (dSq <= bestSq)
            {
                bestSq = dSq;
                nearest = live[i];
                found = true;
            }
        }
        return found;
    }

    private static bool TryGetLiveActorPos(ReadOnlySpan<LiveEnemy> live, ActorKey key, out Vector3 pos)
    {
        pos = default;
        if (key.Object == 0) return false;
        for (int i = 0; i < live.Length; i++)
        {
            if (live[i].Key == key)
            {
                pos = live[i].Position;
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Global Mastery active-proc damage output scale (halved to 0.50x so Masteries enhance character kits
    /// meaningfully without overshadowing core combat, Attack Spells, or Runes).
    /// </summary>
    internal const double MasteryDamageOutputScale = 0.45;

    /// <summary>
    /// Computes Survivors-scaled damage for hit-triggered Mastery active procs (echoes, shockwaves, chains, shatters).
    /// Blends an ATK-scaled Survivors baseline (Might, Skill DMG/Overmastery, Damage Cap, Crit/CritOverflow, Supplementary)
    /// with the triggering hit's echo power, scaled cleanly by <see cref="MasteryDamageOutputScale"/> (0.45x).
    /// </summary>
    internal static int ComputeMasteryBurstDamage(
        GameFrame frame,
        Progression? progression,
        int memberAtk,
        int triggerHitAmount,
        float powerFraction,
        int masteryRank,
        Func<float>? rollUnit = null)
    {
        int rank = Math.Clamp(masteryRank, 1, SkillMasteryCatalog.MaxRank);
        double tierAtkScale = rank switch { 1 => 1.00, 2 => 1.30, _ => 1.65 };
        double tierCapScale = rank switch { 1 => 1.00, 2 => 2.20, _ => 3.50 };
        double tierEchoScale = rank switch { 1 => 1.00, 2 => 1.25, _ => 1.50 };
        double atkMult = Math.Max(0.05, powerFraction) * 72.0 * tierAtkScale;
        return ComputeMasteryScaledCore(
            frame.Build, progression, memberAtk, atkMult, triggerHitAmount,
            Math.Max(0.05, powerFraction) * tierEchoScale,
            baseCap: 3_200_000.0 * tierCapScale, rollUnit);
    }

    /// <summary>
    /// Computes Survivors-scaled per-tick damage for Mastery DoT zones (scaled via <see cref="MasteryDamageOutputScale"/>).
    /// </summary>
    internal static int ComputeMasteryDotDamage(
        GameFrame frame,
        Progression? progression,
        int memberAtk,
        int triggerHitAmount,
        float powerFraction,
        int masteryRank,
        Func<float>? rollUnit = null)
    {
        int rank = Math.Clamp(masteryRank, 1, SkillMasteryCatalog.MaxRank);
        double tierAtkScale = rank switch { 1 => 1.00, 2 => 1.25, _ => 1.50 };
        double tierCapScale = rank switch { 1 => 1.00, 2 => 2.20, _ => 3.50 };
        double tierEchoScale = rank switch { 1 => 1.00, 2 => 1.20, _ => 1.40 };
        double atkMult = Math.Max(0.05, powerFraction) * 48.0 * tierAtkScale;
        return ComputeMasteryScaledCore(
            frame.Build, progression, memberAtk, atkMult, triggerHitAmount,
            Math.Max(0.05, powerFraction) * tierEchoScale,
            baseCap: 3_200_000.0 * 0.30 * tierCapScale, rollUnit);
    }

    /// <summary>
    /// Computes Survivors-scaled damage for ATK-multiplier Mastery procs (retaliation blasts, autonomous pet bolts).
    /// </summary>
    internal static int ComputeMasteryAtkDamage(
        GameFrame frame,
        Progression? progression,
        int memberAtk,
        float atkMult,
        int masteryRank,
        Func<float>? rollUnit = null)
    {
        int rank = Math.Clamp(masteryRank, 1, SkillMasteryCatalog.MaxRank);
        double tierCapScale = rank switch { 1 => 1.00, 2 => 2.20, _ => 3.50 };
        return ComputeMasteryScaledCore(
            frame.Build, progression, memberAtk, Math.Max(1.0, atkMult),
            triggerHitAmount: 0, echoMult: 0.0,
            baseCap: 3_200_000.0 * tierCapScale, rollUnit);
    }

    private static int ComputeMasteryScaledCore(
        PlayerBuildStats build,
        Progression? progression,
        int memberAtk,
        double atkMult,
        int triggerHitAmount,
        double echoMult,
        double baseCap,
        Func<float>? rollUnit)
    {
        double might = progression?.Might ?? 1.0;
        double capScale = progression?.DamageCapScale ?? 1.0;
        float luck = progression?.Luck ?? 1.0f;

        int atk = Math.Max(100, memberAtk > 0 ? memberAtk : build.Attack);
        double skillBonusMult = 1.0 + (Math.Max(0f, build.SkillDamageBonus) + Math.Max(0f, build.OvermasteryBonus)) / 100.0;
        double rawAtk = atk * atkMult * might * skillBonusMult * MasteryDamageOutputScale;

        double capMult = 1.0 + (Math.Max(0f, build.SkillCapBonus) + Math.Max(0f, build.NormalCapBonus) * 0.5) / 100.0;
        double cap = baseCap * capMult * capScale * MasteryDamageOutputScale;
        double atkHit = Math.Min(rawAtk, cap);

        float luckCritBonus = Math.Max(0f, luck - 1f) * 5f;
        float totalCritRate = Math.Max(0f, build.CritRate) + luckCritBonus;
        float critChance = Math.Clamp(totalCritRate, 0f, 100f);
        bool didCrit = critChance >= 100f || (critChance > 0f && rollUnit is not null && rollUnit() * 100f < critChance);
        if (didCrit)
            atkHit *= 1.20 + Math.Max(0.0, build.CritDamage) / 100.0;

        double excessCritMult = CritOverflow.PostCapMultiplier(totalCritRate);
        if (excessCritMult > 1.0)
            atkHit *= excessCritMult;

        if (build.SupplementaryChance > 0f && rollUnit is not null && rollUnit() < build.SupplementaryChance)
            atkHit *= 1.20;

        double combined = atkHit;
        if (triggerHitAmount > 0 && echoMult > 0.0)
        {
            double echoCap = cap * (didCrit ? 2.5 : 1.5) * excessCritMult;
            double echoHit = Math.Min(Math.Max(1, triggerHitAmount) * echoMult * MasteryDamageOutputScale, echoCap);
            combined = Math.Max(atkHit, echoHit) + Math.Min(atkHit, echoHit) * 0.25;
        }

        return (int)Math.Clamp(Math.Round(combined), 1, CritOverflow.MaxSafeNativeDamage);
    }

    private int BurstDmg(GameFrame frame, Progression? progression, int memberAtk, int evAmount, float fraction, int rank) =>
        ComputeMasteryBurstDamage(frame, progression, memberAtk, evAmount, fraction, rank, NextUnitFloat);

    private int DotDmg(GameFrame frame, Progression? progression, int memberAtk, int evAmount, float fraction, int rank) =>
        ComputeMasteryDotDamage(frame, progression, memberAtk, evAmount, fraction, rank, NextUnitFloat);

    private int AtkDmg(GameFrame frame, Progression? progression, int memberAtk, float mult, int rank) =>
        ComputeMasteryAtkDamage(frame, progression, memberAtk, mult, rank, NextUnitFloat);

    private float NextUnitFloat()
    {
        _rng ^= _rng << 13;
        _rng ^= _rng >> 17;
        _rng ^= _rng << 5;
        return (_rng & 0x00FFFFFFu) / 16777216f;
    }

    private static bool IsHeavyHit(in PartyMemberInfo member, int dmg, int percentThreshold) =>
        member.MaxHitPoints > 0 && dmg * 100L >= member.MaxHitPoints * percentThreshold;

    private static float HpFraction(in PartyMemberInfo member) =>
        member.MaxHitPoints > 0 ? Math.Clamp((float)((double)member.HitPoints / member.MaxHitPoints), 0f, 1f) : 1f;

    private static float HorizontalDist(Vector3 a, Vector3 b)
    {
        float dx = a.X - b.X;
        float dz = a.Z - b.Z;
        return MathF.Sqrt(dx * dx + dz * dz);
    }

    private static PartyMemberInfo ResolveMemberInfo(GameFrame frame, int slot)
    {
        if (frame.PartyMembers is { } members)
        {
            for (int i = 0; i < members.Length; i++)
                if (members[i].Slot == slot) return members[i];
        }
        return new PartyMemberInfo(slot, ResolveMemberName(frame, slot), frame.PlayerPosition, frame.PlayerAttack, 100, 100, true, HeroObjectId: 0);
    }

    private static string ResolveMemberName(GameFrame frame, int slot)
    {
        if (frame.PartyMembers is { } members)
        {
            for (int i = 0; i < members.Length; i++)
                if (members[i].Slot == slot && !string.IsNullOrWhiteSpace(members[i].Name))
                    return members[i].Name;
        }
        return slot == 0 ? "Leader (You)" : $"Ally {slot + 1}";
    }

    private bool RollChance(float percent)
    {
        if (percent >= 100f) return true;
        if (percent <= 0f) return false;
        _rng ^= _rng << 13;
        _rng ^= _rng >> 17;
        _rng ^= _rng << 5;
        float roll = (_rng & 0x00FFFFFFu) / 16777216f * 100f;
        return roll < percent;
    }

    // ---- Internal State Types ----

    private enum PrimaryAttackClass { PlainNormal, Finisher, Charged, Link, Skill, Sba }

    private static PrimaryAttackClass ClassifyPrimaryAttack(in CombatEvent ev)
    {
        if (ev.Kind == CombatEventKind.SbaHit || (ev.AttackFlags & CritOverflow.HitSbaAttackFlag) != 0)
            return PrimaryAttackClass.Sba;
        if (ev.Kind == CombatEventKind.SkillHit || (ev.AttackFlags & CritOverflow.HitSkillAttackFlag) != 0)
            return PrimaryAttackClass.Skill;
        if ((ev.AttackFlags & CritOverflow.HitLinkAttackFlag) != 0)
            return PrimaryAttackClass.Link;
        if ((ev.AttackFlags & CritOverflow.HitChargedAttackFlag) != 0)
            return PrimaryAttackClass.Charged;
        if ((ev.AttackFlags & CritOverflow.HitComboFinisherFlag) != 0)
            return PrimaryAttackClass.Finisher;
        return PrimaryAttackClass.PlainNormal;
    }

    private sealed class StyleState
    {
        public int Stacks;
        public int Counter;
        public int Mode;
        public int Aux;
        public int TimerA;
        public int TimerB;
        public int TimerC;
        public int TimerD;
        public int CooldownA;
        public int CooldownB;
        public bool FlagA;
        public bool FlagB;
        public float Accumulator;
        public Vector3 AnchorPos;
        public ActorKey MarkedActor;

        public void Reset()
        {
            Stacks = 0;
            Counter = 0;
            Mode = 0;
            Aux = 0;
            TimerA = 0;
            TimerB = 0;
            TimerC = 0;
            TimerD = 0;
            CooldownA = 0;
            CooldownB = 0;
            FlagA = false;
            FlagB = false;
            Accumulator = 0f;
            AnchorPos = default;
            MarkedActor = default;
        }
    }

    private readonly record struct UniqueStatusTracker(int Stacks, int MaxStacks, bool IsStackable, int NextRefreshTick);

    private readonly record struct UniqueStatusEntry(int StatusId, int Stacks, int MaxStacks, float Duration, bool IsStackable);

    private sealed class MemberSlotData
    {
        public readonly int[] Ranks = new int[3];
        public readonly int[] Triggers = new int[3];
        public readonly StyleState[] Styles = [new(), new(), new()];
        public Vector3 LastPos;
        public Vector3 StillAnchor;
        public Vector3 LastMoveDir;
        public bool HasLastPos;
        public int StillTicks;
        public int MoveWindowStartTick;
        public float MoveAccum;
        public int AlchemicalShieldExpiresTick;
        public int KatalinaEmeraldNextReadyTick;
        public readonly bool[] NativeActive = new bool[15];
        public readonly float[] NativeLastValue = new float[15];
        public readonly int[] NativeNextRefreshTick = new int[15];
        public readonly Dictionary<int, UniqueStatusTracker> ActiveUniqueStatuses = new();

        public void Reset()
        {
            Array.Clear(Ranks);
            Array.Clear(Triggers);
            for (int i = 0; i < 3; i++) Styles[i].Reset();
            LastPos = default;
            StillAnchor = default;
            LastMoveDir = default;
            HasLastPos = false;
            StillTicks = 0;
            MoveWindowStartTick = 0;
            MoveAccum = 0f;
            AlchemicalShieldExpiresTick = 0;
            KatalinaEmeraldNextReadyTick = 0;
            Array.Clear(NativeActive);
            Array.Clear(NativeLastValue);
            Array.Clear(NativeNextRefreshTick);
            ActiveUniqueStatuses.Clear();
        }
    }

    private struct NativeStatusIntent
    {
        public float StoutHeartDur;
        public float DmgCutVal, DmgCutDur;
        public float DefVal, DefDur;
        public float VeilDur;
        public float BarrierFrac;
        public float MirrorImageDur;
        public float RegenVal, RegenDur;
        public float DrainVal, DrainDur;
        public float SuppDmgVal, SuppDmgDur;
        public float PhantasmagoriaVal, PhantasmagoriaDur;
        public float AtkVal, AtkDur;
        public float SkillDmgVal, SkillDmgDur;
        public float CritRateVal, CritRateDur;
        public float DamageCapVal, DamageCapDur;
        public float AmplifyVal, AmplifyDur;

        // Fixed inline buffer of up to 8 hero-unique / stackable native statuses per slot (zero heap alloc).
        private UniqueStatusEntry _u0, _u1, _u2, _u3, _u4, _u5, _u6, _u7;
        public int UniqueCount;

        public void SetStoutHeart(float dur) { if (dur > StoutHeartDur) StoutHeartDur = dur; }
        public void SetDmgCut(float val, float dur) { DmgCutVal = CombineDamageCut(DmgCutVal, val); if (dur > DmgCutDur) DmgCutDur = dur; }
        public void SetDef(float val, float dur) { if (val > DefVal) DefVal = val; if (dur > DefDur) DefDur = dur; }
        public void SetVeil(float dur) { if (dur > VeilDur) VeilDur = dur; }
        public void SetBarrier(float frac) { if (frac > BarrierFrac) BarrierFrac = frac; }
        public void SetMirrorImage(float dur) { if (dur > MirrorImageDur) MirrorImageDur = dur; }
        public void SetRegen(float val, float dur) { if (val > RegenVal) RegenVal = val; if (dur > RegenDur) RegenDur = dur; }
        public void SetDrain(float val, float dur) { if (val > DrainVal) DrainVal = val; if (dur > DrainDur) DrainDur = dur; }
        public void SetSuppDmg(float val, float dur) { if (val > SuppDmgVal) SuppDmgVal = val; if (dur > SuppDmgDur) SuppDmgDur = dur; }
        public void SetPhantasmagoria(float val, float dur) { if (val > PhantasmagoriaVal) PhantasmagoriaVal = val; if (dur > PhantasmagoriaDur) PhantasmagoriaDur = dur; }
        public void SetAttack(float val, float dur) { if (val > AtkVal) AtkVal = val; if (dur > AtkDur) AtkDur = dur; }
        public void SetSkillDmg(float val, float dur) { if (val > SkillDmgVal) SkillDmgVal = val; if (dur > SkillDmgDur) SkillDmgDur = dur; }
        public void SetCritRate(float val, float dur) { if (val > CritRateVal) CritRateVal = val; if (dur > CritRateDur) CritRateDur = dur; }
        public void SetDamageCap(float val, float dur) { if (val > DamageCapVal) DamageCapVal = val; if (dur > DamageCapDur) DamageCapDur = dur; }
        public void SetAmplify(float val, float dur) { if (val > AmplifyVal) AmplifyVal = val; if (dur > AmplifyDur) AmplifyDur = dur; }

        public void SetUnique(int statusId, float dur, int stacks = 1, int maxStacks = 1, bool isStackable = false)
        {
            if (statusId < 0 || dur <= 0f || stacks <= 0) return;
            int clampedMax = Math.Clamp(maxStacks, 1, 99);
            int clampedStacks = isStackable ? Math.Clamp(stacks, 1, clampedMax) : 1;
            var next = new UniqueStatusEntry(statusId, clampedStacks, clampedMax, Math.Clamp(dur, 0.5f, 120f), isStackable);
            for (int i = 0; i < UniqueCount; i++)
            {
                var cur = GetUnique(i);
                if (cur.StatusId == statusId)
                {
                    SetUniqueAt(i, new UniqueStatusEntry(
                        statusId,
                        Math.Max(cur.Stacks, next.Stacks),
                        Math.Max(cur.MaxStacks, next.MaxStacks),
                        MathF.Max(cur.Duration, next.Duration),
                        cur.IsStackable || next.IsStackable));
                    return;
                }
            }
            if (UniqueCount < 8)
                SetUniqueAt(UniqueCount++, next);
        }

        public readonly bool ContainsUnique(int statusId)
        {
            for (int i = 0; i < UniqueCount; i++)
                if (GetUnique(i).StatusId == statusId) return true;
            return false;
        }

        public readonly UniqueStatusEntry GetUnique(int index) => index switch
        {
            0 => _u0, 1 => _u1, 2 => _u2, 3 => _u3,
            4 => _u4, 5 => _u5, 6 => _u6, _ => _u7
        };

        private void SetUniqueAt(int index, in UniqueStatusEntry entry)
        {
            switch (index)
            {
                case 0: _u0 = entry; break;
                case 1: _u1 = entry; break;
                case 2: _u2 = entry; break;
                case 3: _u3 = entry; break;
                case 4: _u4 = entry; break;
                case 5: _u5 = entry; break;
                case 6: _u6 = entry; break;
                default: _u7 = entry; break;
            }
        }

        public void MergeFrom(in NativeStatusIntent other)
        {
            if (other.StoutHeartDur > StoutHeartDur) StoutHeartDur = other.StoutHeartDur;
            if (other.DmgCutVal > 0f) SetDmgCut(other.DmgCutVal, other.DmgCutDur);
            if (other.DefVal > 0f) SetDef(other.DefVal, other.DefDur);
            if (other.VeilDur > VeilDur) VeilDur = other.VeilDur;
            if (other.BarrierFrac > BarrierFrac) BarrierFrac = other.BarrierFrac;
            if (other.MirrorImageDur > MirrorImageDur) MirrorImageDur = other.MirrorImageDur;
            if (other.RegenVal > 0f) SetRegen(other.RegenVal, other.RegenDur);
            if (other.DrainVal > 0f) SetDrain(other.DrainVal, other.DrainDur);
            if (other.SuppDmgVal > 0f) SetSuppDmg(other.SuppDmgVal, other.SuppDmgDur);
            if (other.PhantasmagoriaVal > 0f) SetPhantasmagoria(other.PhantasmagoriaVal, other.PhantasmagoriaDur);
            if (other.AtkVal > 0f) SetAttack(other.AtkVal, other.AtkDur);
            if (other.SkillDmgVal > 0f) SetSkillDmg(other.SkillDmgVal, other.SkillDmgDur);
            if (other.CritRateVal > 0f) SetCritRate(other.CritRateVal, other.CritRateDur);
            if (other.DamageCapVal > 0f) SetDamageCap(other.DamageCapVal, other.DamageCapDur);
            if (other.AmplifyVal > 0f) SetAmplify(other.AmplifyVal, other.AmplifyDur);
            for (int i = 0; i < other.UniqueCount; i++)
            {
                var u = other.GetUnique(i);
                SetUnique(u.StatusId, u.Duration, u.Stacks, u.MaxStacks, u.IsStackable);
            }
        }

        public readonly bool TryGet(NativePlayerStatusKind kind, long memberMaxHp, out float duration, out float value)
        {
            switch (kind)
            {
                case NativePlayerStatusKind.StoutHeart:
                    duration = StoutHeartDur; value = 0f; return duration > 0f;
                case NativePlayerStatusKind.DmgCut:
                    duration = DmgCutDur; value = Math.Clamp(DmgCutVal, 0.05f, 0.70f); return DmgCutVal >= 0.05f && duration > 0f;
                case NativePlayerStatusKind.DefUp:
                    duration = DefDur; value = Math.Clamp(DefVal, 0.05f, 0.50f); return DefVal >= 0.05f && duration > 0f;
                case NativePlayerStatusKind.Veil:
                    duration = VeilDur; value = 0f; return duration > 0f;
                case NativePlayerStatusKind.Barrier:
                    duration = 30f;
                    value = Math.Clamp(MathF.Floor(memberMaxHp * BarrierFrac), 1500f, 150_000f);
                    return BarrierFrac > 0f;
                case NativePlayerStatusKind.MirrorImage:
                    duration = MirrorImageDur; value = 0f; return duration > 0f;
                case NativePlayerStatusKind.Regen:
                    duration = RegenDur; value = Math.Clamp(RegenVal, 0.02f, 0.08f); return RegenVal > 0f && duration > 0f;
                case NativePlayerStatusKind.Drain:
                    duration = DrainDur; value = Math.Clamp(DrainVal, 0.02f, 0.08f); return DrainVal > 0f && duration > 0f;
                case NativePlayerStatusKind.SuppDmg:
                    duration = SuppDmgDur; value = Math.Clamp(SuppDmgVal, 0.10f, 0.30f); return SuppDmgVal > 0f && duration > 0f;
                case NativePlayerStatusKind.Phantasmagoria:
                    duration = PhantasmagoriaDur; value = Math.Clamp(PhantasmagoriaVal, 0.15f, 0.35f); return PhantasmagoriaVal > 0f && duration > 0f;
                case NativePlayerStatusKind.AttackUp:
                    duration = AtkDur; value = Math.Clamp(AtkVal, 0.10f, 0.35f); return AtkVal > 0f && duration > 0f;
                case NativePlayerStatusKind.SkillDmgUp:
                    duration = SkillDmgDur; value = Math.Clamp(SkillDmgVal, 0.12f, 0.50f); return SkillDmgVal > 0f && duration > 0f;
                case NativePlayerStatusKind.CritRateUp:
                    duration = CritRateDur; value = Math.Clamp(CritRateVal, 0.10f, 0.40f); return CritRateVal > 0f && duration > 0f;
                case NativePlayerStatusKind.DamageCapUp:
                    duration = DamageCapDur; value = Math.Clamp(DamageCapVal, 0.10f, 0.35f); return DamageCapVal > 0f && duration > 0f;
                case NativePlayerStatusKind.AmplifyDmg:
                    duration = AmplifyDur; value = Math.Clamp(AmplifyVal, 0.10f, 0.30f); return AmplifyVal > 0f && duration > 0f;
                default:
                    duration = 0f; value = 0f; return false;
            }
        }
    }

    private struct ModAccum
    {
        public float Def;
        public float DefCeiling;
        public float SkillCdr;
        public float SkillCap;
        public float NormalCap;
        public float SbaCap;
        public float SbaGain;
        public float CritRate;
        public float CritDmg;
        public float NormalPostCap;
        public float ChargedPostCap;
        public float FinisherPostCap;
        public float RangedPostCap;
        public float LinkPostCap;
        public float SkillPostCap;
        public float SbaPostCap;
        public float DmgCut;
        public bool EugenChargedTriShot;
        public int TweyenMultilockExtraArrows;
        public bool AutoPerfectTiming;
        public bool IoFastCharge;

        public bool HasAny =>
            Def > 0f || SkillCdr > 0f || SkillCap > 0f || NormalCap > 0f || SbaCap > 0f ||
            SbaGain > 0f || CritRate > 0f || CritDmg > 0f || NormalPostCap > 0f || ChargedPostCap > 0f ||
            FinisherPostCap > 0f || RangedPostCap > 0f || LinkPostCap > 0f || SkillPostCap > 0f ||
            SbaPostCap > 0f || DmgCut > 0f || EugenChargedTriShot || TweyenMultilockExtraArrows > 0 ||
            AutoPerfectTiming || IoFastCharge;

        public void AddCut(float cut) => DmgCut = CombineDamageCut(DmgCut, cut);

        public void AddFrom(in ModAccum other)
        {
            Def += other.Def;
            if (other.DefCeiling > DefCeiling) DefCeiling = other.DefCeiling;
            SkillCdr += other.SkillCdr;
            SkillCap += other.SkillCap;
            NormalCap += other.NormalCap;
            SbaCap += other.SbaCap;
            SbaGain += other.SbaGain;
            CritRate += other.CritRate;
            CritDmg += other.CritDmg;
            NormalPostCap += other.NormalPostCap;
            ChargedPostCap += other.ChargedPostCap;
            FinisherPostCap += other.FinisherPostCap;
            RangedPostCap += other.RangedPostCap;
            LinkPostCap += other.LinkPostCap;
            SkillPostCap += other.SkillPostCap;
            SbaPostCap += other.SbaPostCap;
            DmgCut = CombineDamageCut(DmgCut, other.DmgCut);
            if (other.EugenChargedTriShot) EugenChargedTriShot = true;
            if (other.TweyenMultilockExtraArrows > TweyenMultilockExtraArrows) TweyenMultilockExtraArrows = other.TweyenMultilockExtraArrows;
            if (other.AutoPerfectTiming) AutoPerfectTiming = true;
            if (other.IoFastCharge) IoFastCharge = true;
        }
    }

    private sealed class PendingBurst(
        MarkerKind kind,
        Vector3 center,
        float radius,
        int damage,
        int visualTick,
        int delayTicks,
        float yawRadians,
        bool applyFrostbite,
        bool applyGlaciate,
        bool playSound)
    {
        public readonly MarkerKind Kind = kind;
        public readonly Vector3 Center = center;
        public readonly float Radius = radius;
        public readonly int Damage = damage;
        public readonly int DelayTicks = delayTicks;
        public readonly float YawRadians = yawRadians;
        public readonly bool PlaySound = playSound;
        public SpellVisualTicket? Visual;
        public int VisualTick = visualTick;
        public readonly bool ApplyFrostbite = applyFrostbite;
        public readonly bool ApplyGlaciate = applyGlaciate;
        public int DueTick;
        public int PulsesApplied;
    }

    private sealed class PendingDotZone(
        int ownerSlot,
        SkillMasteryStyle ownerStyle,
        MarkerKind kind,
        Vector3 center,
        float radius,
        int tickDamage,
        int intervalTicks,
        int queuedTick,
        int remainingTicks,
        SpellVisualTicket visual,
        bool applyFrostbite,
        bool glaciateOnEnd)
    {
        public readonly int OwnerSlot = ownerSlot;
        public readonly SkillMasteryStyle OwnerStyle = ownerStyle;
        public readonly MarkerKind Kind = kind;
        public readonly Vector3 Center = center;
        public readonly float Radius = radius;
        public readonly int TickDamage = tickDamage;
        public readonly int IntervalTicks = intervalTicks;
        public readonly int QueuedTick = queuedTick;
        public readonly SpellVisualTicket Visual = visual;
        public int NextTick;
        public int RemainingTicks = remainingTicks;
        public int BonusTicksAdded;
        public readonly bool ApplyFrostbite = applyFrostbite;
        public readonly bool GlaciateOnEnd = glaciateOnEnd;
    }

    private sealed class PendingChain(
        MarkerKind kind,
        Vector3 origin,
        float radius,
        int hopsRemaining,
        int damage,
        int nextTick,
        HashSet<ActorKey> hitKeys)
    {
        public readonly MarkerKind Kind = kind;
        public Vector3 Origin = origin;
        public readonly float Radius = radius;
        public int HopsRemaining = hopsRemaining;
        public readonly int Damage = damage;
        public int NextTick = nextTick;
        public readonly HashSet<ActorKey> HitKeys = hitKeys;
    }

    private sealed class PendingProjectile(
        MarkerKind kind,
        Vector3 origin,
        Vector3 direction,
        float speed,
        int travelTicks,
        float halfWidth,
        int damage,
        int launchTick,
        bool frostbite)
    {
        public readonly MarkerKind Kind = kind;
        public readonly Vector3 Origin = origin;
        public readonly Vector3 Direction = direction;
        public readonly float Speed = speed;
        public readonly int TravelTicks = travelTicks;
        public readonly float HalfWidth = halfWidth;
        public readonly int Damage = damage;
        public readonly int LaunchTick = launchTick;
        public readonly bool Frostbite = frostbite;
        public readonly HashSet<ActorKey> HitKeys = new();
        public SpellVisualTicket? Visual;
        public int QueuedTick;
        public int StartTick = -1;
        public float Traveled;
    }

    private sealed class PendingExpandingRing(
        MarkerKind kind,
        Vector3 center,
        float startRadius,
        float endRadius,
        float bandWidth,
        int durationTicks,
        int damage,
        int queuedTick,
        int startTick,
        SpellVisualTicket visual)
    {
        public readonly MarkerKind Kind = kind;
        public readonly Vector3 Center = center;
        public readonly float StartRadius = startRadius;
        public readonly float EndRadius = endRadius;
        public readonly float BandWidth = bandWidth;
        public readonly int DurationTicks = durationTicks;
        public readonly int Damage = damage;
        public readonly int QueuedTick = queuedTick;
        public int StartTick = startTick;
        public readonly SpellVisualTicket Visual = visual;
        public readonly HashSet<ActorKey> HitKeys = new();
    }

    private readonly record struct MasteryCue(Vector3 Position, MarkerKind Kind, int SpawnTick, int Damage);
}
