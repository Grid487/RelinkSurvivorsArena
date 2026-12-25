using ChaosSurvivors;

internal static class BalancePassChecks
{
    private static void Require(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }

    public static void Run()
    {
        RuneLv5CooldownChecks();
        ShopAndPassiveBuffChecks();
        SummonAttackBalanceChecks();
        TooltipAndCodexSyncChecks();
    }

    private static void RuneLv5CooldownChecks()
    {
        var expectedLv5 = new Dictionary<RuneId, (float BaseCd, float Lv5Cd)>
        {
            [RuneId.ExplosiveCounter] = (4.5f, 3.2f),
            [RuneId.CrimsonRetribution] = (4.0f, 2.8f),
            [RuneId.TempestSurge] = (6.0f, 4.2f),
            [RuneId.AegisPulse] = (8.0f, 6.0f),
            [RuneId.SiphoningFang] = (3.5f, 2.5f),
            [RuneId.ChainLightning] = (4.5f, 3.2f),
            [RuneId.ExecutionersMark] = (5.0f, 3.5f),
            [RuneId.PrimalEcho] = (10.0f, 7.5f),
            [RuneId.BerserkersHeart] = (5.0f, 3.5f),
            [RuneId.ReapersHarvest] = (2.5f, 2.0f),
            [RuneId.AstralOverdrive] = (5.5f, 3.8f),
        };

        var perStarIds = new HashSet<RuneId> { RuneId.GlacialNova, RuneId.AdamantBulwark };
        Require(RuneCatalog.All.Length == expectedLv5.Count + perStarIds.Count,
            "RuneLv5CooldownChecks must account for every rune in RuneCatalog.All.");

        foreach (var def in RuneCatalog.All)
        {
            if (perStarIds.Contains(def.Id))
            {
                Require(def.CooldownDeltaPerStar < 0f && def.Lv5CooldownSeconds == 0f,
                    $"{def.Name} already reduces CD per star and should keep Lv5CooldownSeconds == 0.");
                continue;
            }

            Require(expectedLv5.TryGetValue(def.Id, out var exp), $"Missing Lv5 CD expectation for {def.Name}.");
            Require(def.CooldownDeltaPerStar == 0f, $"{def.Name} should keep CooldownDeltaPerStar == 0.");
            for (int star = 1; star <= 4; star++)
            {
                Require(MathF.Abs(RuneCatalog.CooldownAt(def, star) - exp.BaseCd) < 0.001f,
                    $"{def.Name} star {star} CD changed unexpectedly: {RuneCatalog.CooldownAt(def, star)}.");
            }

            float lv5 = RuneCatalog.CooldownAt(def, 5);
            Require(MathF.Abs(lv5 - exp.Lv5Cd) < 0.001f,
                $"{def.Name} Lv5 CD expected {exp.Lv5Cd}s, got {lv5}s.");
            Require(lv5 <= exp.BaseCd * 0.80f + 0.001f && exp.BaseCd - lv5 >= 0.5f && lv5 >= 1.0f,
                $"{def.Name} Lv5 CD reduction must be >=20%, >=0.5s, and >=1.0s.");

            // Description, shop effects, and Codex agree.
            string desc5 = RuneCatalog.FormatDescription(def, 5);
            Require(desc5.Contains($"{lv5:0.#}s", StringComparison.Ordinal),
                $"{def.Name} 5★ description did not reflect {lv5:0.#}s CD: '{desc5}'.");

            var fx12 = RuneCatalog.BuildEffects(def, 1, 2);
            var cd12 = fx12.Single(l => l.Label.Contains("Cooldown", StringComparison.Ordinal));
            Require(cd12.Current == cd12.Next,
                $"{def.Name} 1★->2★ BuildEffects must not falsely mark CD as upgraded ({cd12.Current} -> {cd12.Next}).");

            var fx45 = RuneCatalog.BuildEffects(def, 4, 5);
            var cd45 = fx45.Single(l => l.Label.Contains("Cooldown", StringComparison.Ordinal));
            Require(cd45.Current == $"{exp.BaseCd:0.#}s" && cd45.Next == $"{lv5:0.#}s",
                $"{def.Name} 4★->5★ BuildEffects mismatch: {cd45.Current} -> {cd45.Next}.");

            var entry = CodexCatalog.Runes.Single(r => r.Def.Id == def.Id);
            var snap1 = CodexCatalog.InspectRune(entry, 1);
            var cdRow1 = snap1.ScalingRows.Single(l => l.Label == "Cooldown");
            Require(cdRow1.Current == cdRow1.Next && cdRow1.Next.Contains($"5★: {lv5:0.#}s", StringComparison.Ordinal),
                $"{def.Name} Codex 1★ row must neutrally advertise 5★ CD: '{cdRow1.Current}' / '{cdRow1.Next}'.");

            var snap5 = CodexCatalog.InspectRune(entry, 5);
            var cdRow5 = snap5.ScalingRows.Single(l => l.Label == "Cooldown");
            Require(cdRow5.Current == $"{exp.BaseCd:0.#}s" && cdRow5.Next == $"{lv5:0.#}s",
                $"{def.Name} Codex 5★ row mismatch: {cdRow5.Current} -> {cdRow5.Next}.");
        }

        // Uptime & cadence safety guardrails.
        Require(RuneCatalog.CooldownAt(RuneCatalog.Get(RuneId.TempestSurge), 5) > 2.4f,
            "Tempest Surge Lv5 CD must stay strictly above its 2.4s cyclone duration.");
        Require(RuneCatalog.CooldownAt(RuneCatalog.Get(RuneId.AegisPulse), 5) >= 6.0f,
            "Aegis Pulse Lv5 CD must leave an un-Glaciated gap after 3.0s Glaciate.");
        Require(RuneCatalog.CooldownAt(RuneCatalog.Get(RuneId.ChainLightning), 5) > 2.2f,
            "Chain Lightning Lv5 CD must exceed its 2.2s hop+delay span.");
        Require(RuneCatalog.CooldownAt(RuneCatalog.Get(RuneId.PrimalEcho), 5) >= 7.0f,
            "Primal Echo Lv5 CD must prevent double-proccing Summon Gauge per SBA.");

        // Non-defense Lv5 Rune DPS spread stays <= 4.0x.
        var plain = new Progression(new RunRandom(1), default);
        var runeDps = RuneCatalog.All.Where(def => def.Category != "Defense").Select(def =>
            RuneLoadout.ComputeRuneDamageCore(default, 20_500, def, 5, plain, rollUnit: () => 0.99f) *
            (def.Id == RuneId.TempestSurge ? 6.0 : 1.0) / RuneCatalog.CooldownAt(def, 5)).ToArray();
        double spread = runeDps.Max() / runeDps.Min();
        Require(spread <= 4.0, $"Offensive Lv5 Rune DPS spread {spread:F2}x exceeded 4.0x.");
    }

    private static void ShopAndPassiveBuffChecks()
    {
        var skyboundShop = MetaCatalog.Find(MetaIds.Skybound)!;
        var primalPact = MetaCatalog.Find(MetaIds.SummonPower)!;
        Require(MathF.Abs(skyboundShop.Effects[0].At(10) - 550f) < 0.01f,
            $"Skybound 10/10 expected +550% SBA DMG, got +{skyboundShop.Effects[0].At(10)}%.");
        Require(MathF.Abs(primalPact.Effects[0].At(10) - 1300f) < 0.01f,
            $"Primal Pact 10/10 expected +1300% Summon DMG, got +{primalPact.Effects[0].At(10)}%.");

        Require(Progression.NormalAttackBonusPerRank == 130,
            $"Martial Force expected +130%/rk, got +{Progression.NormalAttackBonusPerRank}%.");
        Require(MathF.Abs(Progression.SbaDamageBonusPerRank - 200f) < 0.001f,
            $"Skybound Surge expected +200%/rk, got +{Progression.SbaDamageBonusPerRank}%.");
        Require(MathF.Abs(Progression.SkillDamageBonusPerRank - 55f) < 0.001f &&
                MathF.Abs(Progression.SkillCapBonusPerRank - 40f) < 0.001f,
            "Arcane Arts expected +55% Skill DMG / +40% Skill Cap per rank.");
        Require(MathF.Abs(Progression.SummonDamageBonusPerRank - 340f) < 0.001f,
            $"Primal Resonance expected +340%/rk, got +{Progression.SummonDamageBonusPerRank}%.");

        var maxMeta = new MetaProfile(0, new Dictionary<string, int>
        {
            [MetaIds.Skybound] = 10,
            [MetaIds.SummonPower] = 10,
            [MetaIds.SkillPower] = 10,
        });
        var p = new Progression(new RunRandom(7), maxMeta);
        p.SetPassiveSandbox(UpgradeId.Skybound, 5);
        p.SetPassiveSandbox(UpgradeId.PrimalResonance, 5);
        p.SetPassiveSandbox(UpgradeId.ArcaneArts, 5);
        p.SetPassiveSandbox(UpgradeId.MartialForce, 5);

        var stats = p.ComputePartyStats();
        Require(MathF.Abs(stats.SbaDamageBonus - 1550f) < 0.01f && stats.SbaDamageBonus < CritOverflow.MaxSbaBonusPercent,
            $"Max Skybound + Surge expected +1550% under {CritOverflow.MaxSbaBonusPercent}%, got {stats.SbaDamageBonus}%.");
        Require(MathF.Abs(stats.SkillDamageBonus - 335f) < 0.01f && MathF.Abs(stats.SkillCapBonus - 280f) < 0.01f,
            $"Max Arts Mastery + Arcane Arts mismatch: {stats.SkillDamageBonus}% / {stats.SkillCapBonus}%.");
        Require(MathF.Abs(stats.NormalAttackDamageBonus - 650f) < 0.01f,
            $"Lv5 Martial Force expected +650% Normal ATK DMG, got {stats.NormalAttackDamageBonus}%.");
        Require(CritOverflow.MaxSummonBonusPercent >= 4000f &&
                MathF.Abs(stats.SummonDamageBonus - 3000f) < 0.01f &&
                MathF.Abs(stats.MightBonus - 0f) < 0.001f,
            $"Max Primal Pact + Resonance must total +3000% with zero Might overflow (got Summon={stats.SummonDamageBonus}%, Might={stats.MightBonus}).");
    }

    private static void SummonAttackBalanceChecks()
    {
        Require(Math.Abs(SpellScheduler.SummonAttackSynergyRate - 0.0010) < 1e-6,
            $"SummonAttackSynergyRate expected 0.0010 (10%), got {SpellScheduler.SummonAttackSynergyRate}.");

        var maxMeta = new MetaProfile(0, new Dictionary<string, int>
        {
            [MetaIds.SummonPower] = 10,
            [MetaIds.Skybound] = 10,
        });
        var p = new Progression(new RunRandom(19), maxMeta);
        p.SetPassiveSandbox(UpgradeId.PrimalResonance, 5);
        p.SetPassiveSandbox(UpgradeId.Skybound, 5);

        float nativeSummonMult = CritOverflow.ComputeSummonPostCapMultiplier(1f, p.SummonDamageBonus);
        double primalCallSynergy = SpellScheduler.SpellSynergy(UpgradeId.PrimalCall, p);
        double protoBahamutSynergy = SpellScheduler.SpellSynergy(UpgradeId.ProtoBahamut, p);
        Require(MathF.Abs(nativeSummonMult - 31.0f) < 0.01f,
            $"Maxed native summon multiplier expected 31.0x, got {nativeSummonMult:F2}x.");
        Require(Math.Abs(primalCallSynergy - 4.0) < 0.001 && Math.Abs(protoBahamutSynergy - 4.0) < 0.001,
            $"Summon-affected attack skills expected 4.0x (10% share), got PrimalCall={primalCallSynergy:F3}x ProtoBahamut={protoBahamutSynergy:F3}x.");
        Require(nativeSummonMult > primalCallSynergy * 7.0,
            "Native primal summons must benefit dramatically more than summon-affected attack skills.");

        // Skyfall stays balanced next to Flame Pillar even with buffed Skybound Surge.
        var surgeOnly = new Progression(new RunRandom(23), default);
        surgeOnly.SetPassiveSandbox(UpgradeId.Skybound, 5);
        Require(Math.Abs(SpellScheduler.SpellSynergy(UpgradeId.Skyfall, surgeOnly) - 1.40) < 0.001,
            $"Lv5 Skybound Surge Skyfall synergy expected 1.40x, got {SpellScheduler.SpellSynergy(UpgradeId.Skyfall, surgeOnly):F4}x.");
        var skyfallEvo = SpellScheduler.PreviewMetrics(UpgradeId.Skyfall, 5, evolved: true, surgeOnly);
        var flameEvo = SpellScheduler.PreviewMetrics(UpgradeId.FlamePillar, 5, evolved: true, surgeOnly);
        Require(skyfallEvo.DamageCap <= flameEvo.DamageCap * 1.25,
            $"Bahamut's Judgment cap ({skyfallEvo.DamageCap:N0}) exceeded 1.25x Flame Pillar ({flameEvo.DamageCap:N0}).");
    }

    private static void TooltipAndCodexSyncChecks()
    {
        var prPassive = CodexCatalog.Passives.Single(p => p.Id == UpgradeId.PrimalResonance);
        Require(prPassive.PerRankHeadline.Contains("340%", StringComparison.Ordinal) &&
                prPassive.MechanicsDetails.Contains("4,000%", StringComparison.Ordinal) &&
                prPassive.MechanicsDetails.Contains("10%", StringComparison.Ordinal),
            $"Primal Resonance Codex text out of sync: '{prPassive.PerRankHeadline}' / '{prPassive.MechanicsDetails}'.");

        var prCall = CodexCatalog.Attacks.Single(a => a.Id == UpgradeId.PrimalCall);
        var pbAtk = CodexCatalog.Attacks.Single(a => a.Id == UpgradeId.ProtoBahamut);
        var skyAtk = CodexCatalog.Attacks.Single(a => a.Id == UpgradeId.Skyfall);
        Require(prCall.MechanicsDetails.Contains("10%", StringComparison.Ordinal) &&
                pbAtk.MechanicsDetails.Contains("10%", StringComparison.Ordinal) &&
                skyAtk.MechanicsDetails.Contains("8%", StringComparison.Ordinal),
            $"Attack Codex synergy text out of sync: PrimalCall='{prCall.MechanicsDetails}', ProtoBahamut='{pbAtk.MechanicsDetails}', Skyfall='{skyAtk.MechanicsDetails}'.");

        var skyPassive = CodexCatalog.Passives.Single(p => p.Id == UpgradeId.Skybound);
        var arcPassive = CodexCatalog.Passives.Single(p => p.Id == UpgradeId.ArcaneArts);
        var marPassive = CodexCatalog.Passives.Single(p => p.Id == UpgradeId.MartialForce);
        Require(skyPassive.PerRankHeadline.Contains("200%", StringComparison.Ordinal) &&
                arcPassive.PerRankHeadline.Contains("55%", StringComparison.Ordinal) &&
                arcPassive.PerRankHeadline.Contains("40%", StringComparison.Ordinal) &&
                arcPassive.MechanicsDetails.Contains("25%", StringComparison.Ordinal) &&
                marPassive.PerRankHeadline.Contains("130%", StringComparison.Ordinal),
            "Passive Codex headlines out of sync with buffed constants.");

        var prKey = RolanCatalog.ExKeystones.Single(k => k.PassiveId == UpgradeId.PrimalResonance);
        var skyKey = RolanCatalog.ExKeystones.Single(k => k.PassiveId == UpgradeId.Skybound);
        var arcKey = RolanCatalog.ExKeystones.Single(k => k.PassiveId == UpgradeId.ArcaneArts);
        var marKey = RolanCatalog.ExKeystones.Single(k => k.PassiveId == UpgradeId.MartialForce);
        Require(prKey.ExStatStep.Contains("340%", StringComparison.Ordinal) &&
                prKey.ExStatStep.Contains("4,000%", StringComparison.Ordinal) &&
                skyKey.ExStatStep.Contains("200%", StringComparison.Ordinal) &&
                arcKey.ExStatStep.Contains("55%", StringComparison.Ordinal) &&
                arcKey.ExStatStep.Contains("40%", StringComparison.Ordinal) &&
                marKey.ExStatStep.Contains("130%", StringComparison.Ordinal),
            "RolanCatalog EX base-rank labels out of sync with buffed constants.");

        var prog = new Progression(new RunRandom(1), default);
        var prRow = prog.BuildPassiveStatsPreview(UpgradeId.PrimalResonance, 0, 5)
            .Single(l => l.Label == "Primal Call / Bahamut");
        Require(prRow.Next == "+170%",
            $"Primal Resonance Lv5 Primal Call / Bahamut preview expected +170%, got '{prRow.Next}'.");
    }
}
