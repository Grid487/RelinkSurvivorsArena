using System.Numerics;

namespace ChaosSurvivors;

internal sealed partial class SkillMasteryLoadout
{
    // ---- Per-Tick Periodic / Decay / Enemy-KO Logic (All 29 Kits) ----

    private void StepHeroPeriodic(
        IGameBridge game,
        GameFrame frame,
        Progression? progression,
        ReadOnlySpan<LiveEnemy> live,
        ReadOnlySpan<DefeatedEnemy> deaths,
        int slot,
        int partyCount,
        in PartyMemberInfo member,
        HeroMasteryKit kit,
        MemberSlotData data,
        int tick)
    {
        int rI = data.Ranks[0], rE = data.Ranks[1], rC = data.Ranks[2];
        var stI = data.Styles[0];
        var stE = data.Styles[1];
        var stC = data.Styles[2];
        int memberAtk = Math.Max(1, member.Attack > 0 ? member.Attack : frame.PlayerAttack);

        switch (kit)
        {
            case HeroMasteryKit.Captain:
                if (rI >= 2 && stI.Stacks < 2) stI.Stacks = 2;
                if (rI > 0 && stI.TimerA > 0 && tick >= stI.TimerA)
                {
                    stI.Stacks = rI >= 2 ? 2 : 0;
                    stI.TimerA = 0;
                }
                if (rE > 0 && stE.TimerA > 0 && tick >= stE.TimerA) { stE.Stacks = 0; stE.TimerA = 0; }
                break;

            case HeroMasteryKit.Katalina:
                if (rI >= 3 && tick < stI.TimerA)
                {
                    if (stI.TimerB == 0) stI.TimerB = tick + 30;
                    else if (tick >= stI.TimerB)
                    {
                        stI.TimerB = tick + 30;
                        stI.Stacks = Math.Min(5, stI.Stacks + 1);
                    }
                }
                else if (stI.TimerA > 0 && tick >= stI.TimerA)
                {
                    stI.TimerA = 0;
                    stI.TimerB = 0;
                    stI.Stacks = 0;
                    stI.Mode = 0;
                }
                if (rE >= 2 && stE.TimerA > 0 && tick >= stE.TimerA) { stE.Stacks = 0; stE.TimerA = 0; }
                if (rC > 0 && stC.TimerB > 0 && tick >= stC.TimerB) { stC.Stacks = 0; stC.TimerB = 0; }
                break;

            case HeroMasteryKit.Rackam:
                if (rI > 0 && stI.TimerA > 0 && tick >= stI.TimerA) { stI.Counter = 0; stI.TimerA = 0; }
                if (rE > 0 && stE.TimerA > 0 && tick >= stE.TimerA) { stE.Stacks = 0; stE.TimerA = 0; }
                break;

            case HeroMasteryKit.Io:
                if (rI > 0)
                {
                    if (data.StillTicks >= 10)
                    {
                        stI.FlagA = true;
                        if (rI >= 3 && stI.Stacks >= 4) stI.TimerC = tick + 40;
                    }
                    else if (!(rI >= 3 && stI.Stacks >= 4 && tick < stI.TimerC))
                    {
                        stI.FlagA = false;
                    }
                    if (stI.TimerA > 0 && tick >= stI.TimerA) { stI.Stacks = 0; stI.TimerA = 0; }
                }
                if (rC >= 2 && stC.TimerB > 0 && tick >= stC.TimerB) { stC.Counter = 0; stC.TimerB = 0; stC.FlagA = false; }
                break;

            case HeroMasteryKit.Eugen:
                if (rI > 0 && stI.TimerA > 0 && tick >= stI.TimerA) { stI.Stacks = 0; stI.TimerA = 0; }
                if (rE > 0 && stE.TimerA > 0 && tick >= stE.TimerA) { stE.Stacks = 0; stE.TimerA = 0; }
                break;

            case HeroMasteryKit.Rosetta:
                if (rI > 0 && stI.TimerA > 0 && tick >= stI.TimerA) { stI.Stacks = 0; stI.TimerA = 0; }
                if (rE > 0 && stE.TimerA > 0 && tick >= stE.TimerA) { stE.Stacks = 0; stE.TimerA = 0; }
                if (rC > 0 && stC.TimerA > 0 && tick >= stC.TimerA) { stC.Stacks = 0; stC.TimerA = 0; }
                break;

            case HeroMasteryKit.Ferry:
                if (rI > 0 && stI.Stacks > 0)
                {
                    if (tick >= stI.TimerA)
                    {
                        stI.Stacks = 0;
                        stI.Mode = 0;
                        stI.TimerA = 0;
                    }
                    else
                    {
                        if (tick >= stI.CooldownA && TryFindNearestEnemy(live, member.Position, 16f, out var target))
                        {
                            stI.CooldownA = tick + 12; // 1.2s autonomous pet volley
                            QueueBurst(game, MarkerKind.MasteryFerryWisp, target.Position, 4.5f, AtkDmg(frame, progression, memberAtk, 18f * stI.Stacks, rI), tick + 1, false, false);
                            RecordTrigger(data, SkillMasteryStyle.Insight);
                        }
                        if (rI >= 3 && stI.Stacks >= 3)
                        {
                            if (stI.TimerB == 0) stI.TimerB = tick + 20;
                            else if (tick >= stI.TimerB) { stI.TimerB = tick + 20; stI.Mode = Math.Min(5, stI.Mode + 1); }
                            if (stI.TimerC == 0) stI.TimerC = tick + 40;
                            else if (tick >= stI.TimerC) { stI.TimerC = tick + 40; game.AddSummonGaugeFraction(0.03f); }
                        }
                    }
                }
                if (rE > 0 && stE.TimerA > 0 && tick >= stE.TimerA) { stE.Stacks = 0; stE.TimerA = 0; }
                if (rC > 0 && stC.TimerA > 0 && tick >= stC.TimerA) { stC.Stacks = 0; stC.TimerA = 0; }
                break;

            case HeroMasteryKit.Lancelot:
                if (rI > 0 && stI.TimerA > 0 && tick >= stI.TimerA) { stI.Stacks = 0; stI.TimerA = 0; }
                if (rE > 0)
                {
                    if (data.MoveAccum >= 4.0f && tick >= stE.CooldownA && !stE.FlagA)
                    {
                        stE.CooldownA = tick + 50;
                        stE.FlagA = true;
                        RecordTrigger(data, SkillMasteryStyle.Essence);
                    }
                    if (rE >= 2 && stE.TimerA > 0 && tick >= stE.TimerA)
                    {
                        stE.TimerA = tick + 40;
                        if (stE.Stacks < 6) { stE.Stacks++; RecordTrigger(data, SkillMasteryStyle.Essence); }
                    }
                }
                if (rC > 0 && stC.TimerA > 0 && tick >= stC.TimerA) { stC.Stacks = 0; stC.TimerA = 0; }
                break;

            case HeroMasteryKit.Vane:
                if (rI > 0)
                {
                    if (!stI.FlagA && tick >= stI.CooldownA)
                    {
                        stI.FlagA = true;
                        stI.CooldownA = tick + 100; // 10s Valiant Shield recharge
                    }
                    if (stI.TimerA > 0 && tick >= stI.TimerA) { stI.Stacks = 0; stI.TimerA = 0; }
                    if (rI >= 3 && stI.Stacks >= 4 && HpFraction(member) >= 0.95f && tick >= stI.CooldownB)
                    {
                        stI.CooldownB = tick + 40;
                        stI.FlagA = true;
                        stI.TimerB = tick + 60;
                        QueueBurst(game, MarkerKind.MasteryVaneEruption, member.Position, 9f, AtkDmg(frame, progression, memberAtk, 50f, rI), tick + 1, false, false);
                        RecordTrigger(data, SkillMasteryStyle.Insight);
                    }
                }
                break;

            case HeroMasteryKit.Percival:
                if (rI > 0 && stI.TimerA > 0 && tick >= stI.TimerA) { stI.FlagA = false; stI.TimerA = 0; }
                if (rE > 0 && stE.TimerA > 0 && tick >= stE.TimerA) { stE.Stacks = 0; stE.TimerA = 0; }
                break;

            case HeroMasteryKit.Siegfried:
                if (rI == 1 && stI.TimerA > 0 && tick >= stI.TimerA) { stI.Stacks = 0; stI.TimerA = 0; }
                if (rI >= 3 && stI.TimerB > 0 && tick >= stI.TimerB)
                {
                    stI.TimerB = 0;
                    stI.Stacks = 4; // Settle back to 4 after 6s Perfect Execution Overdrive
                }
                break;

            case HeroMasteryKit.Charlotta:
                if (rI >= 3 && stI.Stacks < 1) stI.Stacks = 1;
                if (rI > 0 && stI.TimerA > 0 && tick >= stI.TimerA)
                {
                    stI.Stacks = rI >= 3 ? 1 : 0;
                    stI.TimerA = 0;
                }
                if (rE > 0 && stE.TimerA > 0 && tick >= stE.TimerA) { stE.Stacks = 0; stE.TimerA = 0; }
                if (rC >= 2 && stC.FlagA && tick >= stC.TimerA)
                {
                    stC.FlagA = false;
                    stC.Stacks = 0;
                    stC.Mode = 0;
                    stC.TimerB = tick + 60; // 6s Divine Justice after Aegis ends
                    RecordTrigger(data, SkillMasteryStyle.Crux);
                }
                break;

            case HeroMasteryKit.Yodarha:
                if (rI > 0 && stI.TimerA > 0 && tick >= stI.TimerA) { stI.Stacks = 0; stI.TimerA = 0; }
                if (rI >= 3 && stI.TimerB > 0 && tick >= stI.TimerB) { stI.Counter = 0; stI.TimerB = 0; }
                if (rE >= 3 && tick >= stE.CooldownA) stE.FlagB = true;
                break;

            case HeroMasteryKit.Narmaya:
                if (rI > 0 && stI.TimerA > 0 && tick >= stI.TimerA) { stI.Mode = 0; stI.TimerA = 0; stI.FlagA = false; }
                if (rE > 0 && stE.TimerA > 0 && tick >= stE.TimerA && tick >= stE.TimerB) { stE.Stacks = 0; stE.TimerA = 0; }
                break;

            case HeroMasteryKit.Ghandagoza:
                if (rI >= 2 && stI.Stacks < 3) stI.Stacks = 3;
                if (rI > 0 && stI.TimerA > 0 && tick >= stI.TimerA)
                {
                    stI.Stacks = rI >= 2 ? 3 : 0;
                    stI.FlagA = false;
                    stI.TimerA = 0;
                }
                break;

            case HeroMasteryKit.Zeta:
                if (rI > 0 && stI.TimerA > 0 && tick >= stI.TimerA)
                {
                    stI.Stacks = (rI >= 3 && stI.FlagA) ? 3 : 0;
                    stI.TimerA = stI.Stacks > 0 ? tick + 30 : 0;
                    if (stI.Stacks == 0) stI.FlagA = false;
                }
                if (rE > 0 && stE.TimerA > 0 && tick >= stE.TimerA) { stE.Stacks = 0; stE.TimerA = 0; }
                if (rC > 0 && stC.TimerA > 0 && tick >= stC.TimerA) { stC.MarkedActor = default; stC.TimerA = 0; }
                break;

            case HeroMasteryKit.Vaseraga:
                if (rE >= 2 && stE.TimerA > 0 && tick >= stE.TimerA) { stE.Stacks = 0; stE.TimerA = 0; }
                break;

            case HeroMasteryKit.Cagliostro:
                if (rE >= 2 && stE.TimerA > 0 && tick >= stE.TimerA) { stE.Stacks = 0; stE.TimerA = 0; }
                break;

            case HeroMasteryKit.Id:
                if (rI >= 2 && stI.Stacks < 3) stI.Stacks = 3;
                if (rI > 0 && stI.TimerA > 0 && tick >= stI.TimerA && tick >= stI.TimerB)
                {
                    stI.Stacks = rI >= 2 ? 3 : 0;
                    stI.TimerA = 0;
                }
                break;

            case HeroMasteryKit.Sandalphon:
                if (rI >= 3 && stI.FlagA && stI.TimerA > 0 && tick >= stI.TimerA)
                {
                    stI.FlagA = false;
                    stI.TimerA = 0;
                    stI.Aux = 0;
                    stI.TimerC = tick + 40; // +30% Skill CDR (4s) on Pinion end
                }
                else if (rI > 0 && stI.TimerA > 0 && tick >= stI.TimerA)
                {
                    stI.FlagA = false;
                    stI.TimerA = 0;
                    stI.Aux = 0;
                }
                if (rI > 0 && stI.TimerB > 0 && tick >= stI.TimerB) stI.TimerB = 0;
                if (rI >= 3 && stI.TimerC > 0 && tick >= stI.TimerC) stI.TimerC = 0;
                if (rE > 0 && stE.Stacks > 0)
                {
                    if (tick >= stE.TimerA) { stE.Stacks = 0; stE.TimerA = 0; }
                    else if (tick >= stE.CooldownA)
                    {
                        stE.CooldownA = tick + 30; // 3.0s heal pulse
                        bool shareParty = rE >= 2 && (tick < stI.TimerA || frame.SummonActive);
                        if (shareParty) HealParty(game, partyCount, 0.03f);
                        else game.HealPartyMember(slot, 0.03f);
                    }
                }
                if (rC > 0 && stC.TimerA > 0 && tick >= stC.TimerA) { stC.Stacks = 0; stC.TimerA = 0; }
                break;

            case HeroMasteryKit.Seofon:
                if (rI >= 3 && tick < stI.TimerB)
                {
                    if (stI.TimerC == 0) stI.TimerC = tick + 20;
                    else if (tick >= stI.TimerC) { stI.TimerC = tick + 20; stI.Mode = Math.Min(4, stI.Mode + 1); }
                }
                else if (stI.TimerB > 0 && tick >= stI.TimerB)
                {
                    stI.TimerB = 0;
                    stI.TimerC = 0;
                    stI.Mode = 0;
                    if (rI >= 3 && stI.FlagA) { stI.Stacks = Math.Max(stI.Stacks, 2); stI.TimerA = tick + 100; stI.FlagA = false; }
                }
                if (rI > 0 && stI.TimerA > 0 && tick >= stI.TimerA && tick >= stI.TimerB) { stI.Stacks = 0; stI.TimerA = 0; }
                if (rC >= 2 && stC.TimerC > 0 && tick >= stC.TimerC) { stC.Stacks = 0; stC.TimerC = 0; }
                if (rC >= 2 && stC.TimerD > 0 && tick >= stC.TimerD) { stC.Counter = 0; stC.TimerD = 0; }
                break;

            case HeroMasteryKit.Tweyen:
                if (rI > 0 && stI.TimerA > 0 && tick >= stI.TimerA) { stI.Stacks = 0; stI.TimerA = 0; }
                if (rI >= 2)
                {
                    if (game.TryConsumeTweyenMultilockCast(slot))
                    {
                        stI.TimerB = tick + 40;
                        stI.Aux = 6;
                        RecordTrigger(data, SkillMasteryStyle.Insight);
                    }
                    if (stI.TimerB > 0 && tick >= stI.TimerB) { stI.Aux = 0; stI.TimerB = 0; }
                }
                if (rI >= 3 && stI.TimerC > 0 && tick >= stI.TimerC) stI.TimerC = 0;
                if (rE > 0 && stE.TimerA > 0 && tick >= stE.TimerA) { stE.Stacks = 0; stE.TimerA = 0; }
                if (rC >= 2 && stC.TimerA > 0 && tick >= stC.TimerA) { stC.Stacks = 0; stC.TimerA = 0; }
                break;

            case HeroMasteryKit.Gallanza:
                if (rI > 0)
                {
                    if (stI.TimerB > 0 && tick >= stI.TimerB && tick >= stI.TimerA) { stI.Stacks = 0; stI.TimerB = 0; }
                    if (rI >= 3 && tick < stI.TimerA && !deaths.IsEmpty && stI.Aux < 80)
                    {
                        int add = Math.Min(20 * deaths.Length, 80 - stI.Aux);
                        if (add > 0) { stI.TimerA += add; stI.Aux += add; RecordTrigger(data, SkillMasteryStyle.Insight); }
                    }
                    if (stI.TimerA > 0 && tick >= stI.TimerA) { stI.TimerA = 0; stI.Aux = 0; stI.Mode = 0; stI.Stacks = 0; }
                }
                if (rE > 0)
                {
                    if (stE.TimerB > 0 && tick >= stE.TimerB) { stE.Counter = 0; stE.TimerB = 0; }
                    if (stE.TimerC > 0 && tick >= stE.TimerC) { stE.Stacks = 0; stE.TimerC = 0; }
                }
                if (rC > 0 && stC.TimerA > 0 && tick >= stC.TimerA) { stC.Stacks = 0; stC.TimerA = 0; }
                break;

            case HeroMasteryKit.Maglielle:
                if (rI > 0 && stI.TimerA > 0 && tick >= stI.TimerA) { stI.TimerA = 0; stI.Stacks = 0; }
                if (rE > 0 && stE.TimerA > 0 && tick >= stE.TimerA) { stE.Stacks = 0; stE.TimerA = 0; }
                break;

            case HeroMasteryKit.Beatrix:
                if (rI > 0 && stI.TimerA > 0 && tick >= stI.TimerA) { stI.TimerA = 0; stI.Stacks = 0; stI.Aux = 0; }
                if (rE > 0)
                {
                    int hand = (tick / 60) % 3; // 0=ATK, 1=DEF, 2=HEAL
                    bool healingHand = hand == 2 || (rE >= 3 && tick < stE.TimerB);
                    if (healingHand && tick >= stE.CooldownA)
                    {
                        stE.CooldownA = tick + 20; // 2.0s heal pulse
                        game.HealPartyMember(slot, 0.04f);
                    }
                    if (stE.TimerA > 0 && tick >= stE.TimerA) { stE.Mode = 0; stE.TimerA = 0; }
                }
                if (rC > 0 && stC.TimerA > 0 && tick >= stC.TimerA) { stC.Stacks = 0; stC.TimerA = 0; }
                break;

            case HeroMasteryKit.Eustace:
                if (rC >= 2 && stC.TimerA > 0 && tick >= stC.TimerA && tick >= stC.TimerB) { stC.Stacks = 0; stC.TimerA = 0; }
                break;

            case HeroMasteryKit.Fraux:
                if (rI > 0 && stI.TimerA > 0 && tick >= stI.TimerA) { stI.Mode = 0; stI.TimerA = 0; }
                break;

            case HeroMasteryKit.Fediel:
                if (rI > 0)
                {
                    if (data.MoveAccum >= 3.0f && tick >= stI.CooldownA && !stI.FlagA)
                    {
                        stI.FlagA = true;
                        stI.TimerC = tick + 60;
                    }
                    if (stI.TimerC > 0 && tick >= stI.TimerC) { stI.FlagA = false; stI.TimerC = 0; }
                    if (stI.TimerA > 0 && tick >= stI.TimerA) { stI.Stacks = 0; stI.TimerA = 0; }
                }
                if (rC >= 3 && stC.TimerD > 0 && tick >= stC.TimerD) { stC.Stacks = 0; stC.TimerD = 0; }
                break;

            case HeroMasteryKit.Skyfarer:
                if (rI >= 3 && stI.TimerC > 0 && tick >= stI.TimerC && tick >= stI.TimerD) { stI.Stacks = 0; stI.TimerC = 0; }
                if (rC >= 3)
                {
                    if (stC.Stacks < 4 && tick - stC.TimerC >= 20)
                    {
                        stC.Stacks++;
                        stC.TimerC = tick;
                    }
                }
                break;
        }
    }

    // ---- Per-Combat-Event Logic (All 29 Kits) ----

    private void HandleHeroCombatEvent(
        IGameBridge game,
        GameFrame frame,
        Progression? progression,
        ReadOnlySpan<LiveEnemy> live,
        int slot,
        int partyCount,
        in PartyMemberInfo member,
        HeroMasteryKit kit,
        MemberSlotData data,
        in CombatEvent ev,
        Vector3 site,
        int tick)
    {
        int memberAtk = Math.Max(1, member.Attack > 0 ? member.Attack : frame.PlayerAttack);
        bool isDamaged = ev.Kind == CombatEventKind.Damaged;
        bool isAttack = !isDamaged;
        bool isCrit = isAttack && (ev.Kind == CombatEventKind.CritHit || ev.IsCrit);
        bool isSba = isAttack && (ev.Kind == CombatEventKind.SbaHit || (ev.AttackFlags & CritOverflow.HitSbaAttackFlag) != 0);
        bool isSkill = isAttack && !isSba && (ev.Kind == CombatEventKind.SkillHit || (ev.AttackFlags & CritOverflow.HitSkillAttackFlag) != 0);
        bool isLink = isAttack && (ev.AttackFlags & CritOverflow.HitLinkAttackFlag) != 0;
        bool isCharged = isAttack && (ev.AttackFlags & CritOverflow.HitChargedAttackFlag) != 0;
        bool isFinisher = isAttack && (ev.AttackFlags & CritOverflow.HitComboFinisherFlag) != 0;
        bool isRanged = isAttack && (ev.AttackFlags & CritOverflow.HitRangedAttackFlag) != 0;
        bool isNormalOrCrit = ev.Kind is CombatEventKind.Hit or CombatEventKind.CritHit;
        var primary = isAttack ? ClassifyPrimaryAttack(ev) : PrimaryAttackClass.PlainNormal;
        float dist = HorizontalDist(member.Position, site);

        // Consume Cagliostro Alchemical Shield if present on Damaged
        if (isDamaged && data.AlchemicalShieldExpiresTick > tick)
            data.AlchemicalShieldExpiresTick = 0;

        int rI = data.Ranks[0], rE = data.Ranks[1], rC = data.Ranks[2];
        var stI = data.Styles[0];
        var stE = data.Styles[1];
        var stC = data.Styles[2];

        switch (kit)
        {
            case HeroMasteryKit.Captain:
                if (rI > 0)
                {
                    if (isFinisher || isCharged)
                    {
                        if (rI >= 3 && isCharged && stI.Stacks >= 4)
                        {
                            stI.TimerA = Math.Max(stI.TimerA, tick + 100) + 40;
                            stI.TimerB = tick + 60; // 6s Overdrive Arts
                            RecordTrigger(data, SkillMasteryStyle.Insight);
                        }
                        else
                        {
                            stI.Stacks = Math.Min(4, Math.Max(rI >= 2 ? 2 : 0, stI.Stacks) + 1);
                            stI.TimerA = tick + 100;
                            RecordTrigger(data, SkillMasteryStyle.Insight);
                        }
                    }
                    else if (isSkill && rI >= 2 && stI.Stacks >= 4 && tick >= stI.CooldownA)
                    {
                        stI.CooldownA = tick + 15;
                        stI.Stacks = 2;
                        stI.TimerA = tick + 100;
                        QueueBurst(game, MarkerKind.MasteryCrescentRend, site, 6.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.45f, rI), tick + 1, false, false);
                        RecordTrigger(data, SkillMasteryStyle.Insight);
                    }
                    else if (isDamaged && rI >= 3 && IsHeavyHit(member, ev.Amount, 15))
                    {
                        stI.Stacks = 2;
                        stI.TimerB = 0;
                    }
                }
                if (rE > 0 && isSkill)
                {
                    int maxStacks = rE >= 3 ? 5 : 3;
                    if (tick >= stE.CooldownA)
                    {
                        stE.CooldownA = tick + 25;
                        bool wounded = rE >= 2 && AnyAllyBelowHp(frame, partyCount, 0.70f);
                        HealParty(game, partyCount, 0.035f);
                        if (wounded) stE.TimerB = tick + 80; // 8s Panacea Aura
                        RecordTrigger(data, SkillMasteryStyle.Essence);
                    }
                    stE.Stacks = Math.Min(maxStacks, stE.Stacks + 1);
                    stE.TimerA = tick + 120;
                    if (rE >= 3 && stE.Stacks >= 5)
                    {
                        stE.TimerC = tick + 40; // +20% CDR 4s
                        if (tick >= stE.CooldownB)
                        {
                            stE.CooldownB = tick + 30;
                            HealLowestAlly(game, frame, partyCount, 0.05f);
                            RecordTrigger(data, SkillMasteryStyle.Essence);
                        }
                    }
                }
                if (rC > 0)
                {
                    if (isSkill)
                    {
                        if (stC.FlagA) { stC.FlagA = false; RecordTrigger(data, SkillMasteryStyle.Crux); }
                        stC.TimerA = tick + 40; // 4s Phalanx Guard
                    }
                    else if (isDamaged && tick < stC.TimerA)
                    {
                        int maxCh = rC >= 2 ? 8 : 5;
                        stC.Stacks = Math.Min(maxCh, stC.Stacks + 1);
                        RecordTrigger(data, SkillMasteryStyle.Crux);
                        if (rC >= 2 && stC.Stacks >= 8 && tick >= stC.CooldownA)
                        {
                            stC.CooldownA = tick + 20;
                            stC.TimerC = tick + 60; // party +10% DEF 6s
                            QueueBurst(game, MarkerKind.MasteryOuroborosSigil, member.Position, 5.5f, AtkDmg(frame, progression, memberAtk, 55f, rC), tick + 1, false, false);
                        }
                        if (rC >= 3)
                        {
                            stC.TimerB = tick + 50; // +40% CDR 5s
                            stC.FlagA = true;       // +110% next Skill
                        }
                    }
                }
                break;

            case HeroMasteryKit.Katalina:
                if (rI > 0)
                {
                    if (tick >= stI.TimerA && (isFinisher || isSkill))
                    {
                        stI.Counter += isFinisher ? 25 : 20;
                        if (stI.Counter >= 100)
                        {
                            stI.Counter = 0;
                            stI.TimerA = tick + 100;
                            stI.TimerB = tick + 30;
                            stI.Mode = 0;
                            stI.Stacks = 0;
                            RecordTrigger(data, SkillMasteryStyle.Insight);
                        }
                    }
                    else if (tick < stI.TimerA)
                    {
                        if (rI >= 2 && isSkill)
                        {
                            if (stI.Mode < 80) { stI.TimerA += 12; stI.Mode += 12; }
                            if (tick >= stI.CooldownA) { stI.CooldownA = tick + 20; ApplyFrostbiteAround(game, live, site, 5.0f); }
                        }
                        if (rI >= 3 && (isLink || isSba) && tick >= stI.CooldownB)
                        {
                            stI.CooldownB = tick + 40;
                            stI.TimerA += 25;
                            QueueBurst(game, MarkerKind.MasteryGlacialHowl, site, 5.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.40f, rI), tick + 1, false, true);
                            RecordTrigger(data, SkillMasteryStyle.Insight);
                        }
                    }
                }
                if (rE > 0)
                {
                    if (isNormalOrCrit && !isFinisher)
                    {
                        stE.Counter++;
                        if (stE.Counter >= 3 && tick >= stE.CooldownA)
                        {
                            stE.Counter = 0;
                            stE.CooldownA = tick + 12;
                            QueueBurst(game, MarkerKind.MasteryKatalinaFrostSlash, site, 4.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.35f, rE), tick + 1, false, false,
                                YawOf(AimDirection(data, member.Position, site)));
                            RecordTrigger(data, SkillMasteryStyle.Essence);
                        }
                    }
                    if (rE >= 2 && isSkill)
                    {
                        stE.Stacks = 3;
                        stE.TimerA = tick + 80;
                    }
                    else if (rE >= 2 && isFinisher && stE.Stacks > 0 && tick < stE.TimerA)
                    {
                        stE.Stacks--;
                        if (tick >= stE.CooldownB)
                        {
                            stE.CooldownB = tick + 10;
                            QueueBurst(game, MarkerKind.MasteryKatalinaGlacialBurst, site, 5.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.50f, rE), tick + 1, false, false,
                                YawOf(AimDirection(data, member.Position, site)));
                        }
                        RecordTrigger(data, SkillMasteryStyle.Essence);
                        if (rE >= 3 && stE.Stacks == 0)
                        {
                            stE.TimerB = tick + 60; // 6s Oathsworn Pactstrike
                            game.AddSummonGaugeFraction(0.03f);
                        }
                    }
                }
                if (rC > 0 && isSkill)
                {
                    stC.TimerA = tick + 40; // 4s Light Wall
                    stC.Stacks = Math.Min(rC >= 2 ? 5 : 3, stC.Stacks + 1);
                    stC.TimerB = tick + 100;
                    if (rC >= 2 && tick >= stC.CooldownA)
                    {
                        stC.CooldownA = tick + 30;
                        HealParty(game, partyCount, 0.03f);
                    }
                    RecordTrigger(data, SkillMasteryStyle.Crux);
                }
                break;

            case HeroMasteryKit.Rackam:
                if (rI > 0)
                {
                    if (isRanged || isCrit) { stI.Counter = Math.Min(100, stI.Counter + 12); stI.TimerA = tick + 80; }
                    if (rI >= 2 && (isSkill || isLink))
                    {
                        stI.Counter = Math.Min(100, stI.Counter + 30);
                        stI.TimerA = tick + 80;
                        stI.FlagA = true;
                        RecordTrigger(data, SkillMasteryStyle.Insight);
                    }
                    else if (isCharged && stI.FlagA)
                    {
                        stI.FlagA = false;
                        QueueBurst(game, MarkerKind.MasteryRackamOverpressure, site, 5.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.60f, rI), tick + 1, false, false,
                            YawOf(AimDirection(data, member.Position, site)));
                        RecordTrigger(data, SkillMasteryStyle.Insight);
                        if (rI >= 3)
                        {
                            stI.TimerB = tick + 50; // +50% CDR 5s
                            if (tick >= stI.CooldownA && RollChance(40f))
                            {
                                stI.CooldownA = tick + 30;
                                stI.Counter = Math.Max(stI.Counter, 50);
                                stI.FlagA = true;
                            }
                        }
                    }
                }
                if (rE > 0)
                {
                    if (isRanged)
                    {
                        stE.Stacks = Math.Min(10, stE.Stacks + 1);
                        stE.TimerA = tick + 60;
                        if (rE >= 3 && isCrit && tick < stE.TimerC && tick >= stE.CooldownB)
                        {
                            stE.CooldownB = tick + 8;
                            QueueBurst(game, MarkerKind.MasteryRackamSalvoBurst, site, 3.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.25f, rE), tick + 1, false, false);
                            RecordTrigger(data, SkillMasteryStyle.Essence);
                        }
                    }
                    if (rE >= 2 && isSkill && stE.Stacks >= 6 && tick >= stE.CooldownA)
                    {
                        stE.CooldownA = tick + 25;
                        stE.TimerB = tick + 50;
                        int shellDmg = BurstDmg(frame, progression, memberAtk, ev.Amount, 0.30f, rE);
                        // Mortar Volley: 3 Collateral shells (pl0300 #5510) fired 0.3s apart from Rackam's muzzle toward the hit,
                        // each flying 26 m/s for 0.8s and piercing every foe within 1.25m of its line.
                        var aim = AimDirection(data, member.Position, site);
                        var muzzle = member.Position + aim * 1.0f + new Vector3(0f, 1.2f, 0f);
                        for (int round = 0; round < MortarVolleyRounds; round++)
                            QueueProjectile(game, MarkerKind.MasteryRackamPiercingRound, muzzle, aim, PiercingRoundSpeed, PiercingRoundSeconds,
                                PiercingRoundHalfWidth, shellDmg, tick + round * 3);
                        RecordTrigger(data, SkillMasteryStyle.Essence);
                    }
                    if (rE >= 3 && isCharged && stE.Stacks >= 10)
                    {
                        stE.TimerC = tick + 60; // 6s Incendiary Overdrive
                        RecordTrigger(data, SkillMasteryStyle.Essence);
                    }
                }
                if (rC > 0)
                {
                    if (isSkill)
                    {
                        if (stC.FlagB) { stC.FlagB = false; RecordTrigger(data, SkillMasteryStyle.Crux); }
                        if (rC >= 3 && tick >= stC.CooldownB) { stC.CooldownB = tick + 60; stC.FlagA = true; }
                    }
                    else if (isDamaged)
                    {
                        if (rC >= 2 && tick >= stC.CooldownA)
                        {
                            stC.CooldownA = tick + 40;
                            stC.TimerA = tick + 50; // +35% CDR 5s
                            QueueBurst(game, MarkerKind.MasteryRackamPowderkeg, member.Position, 7.0f, AtkDmg(frame, progression, memberAtk, 65f, rC), tick + 1, false, false);
                            RecordTrigger(data, SkillMasteryStyle.Crux);
                        }
                        if (rC >= 3 && stC.FlagA)
                        {
                            stC.FlagA = false;
                            stC.FlagB = true;
                            game.HealPartyMember(slot, 0.08f);
                            RecordTrigger(data, SkillMasteryStyle.Crux);
                        }
                    }
                }
                break;

            case HeroMasteryKit.Io:
                if (rI > 0 && isCharged)
                {
                    if (rI >= 3 && game.TryConsumeIoMaxChargeHit(slot))
                    {
                        int echoDmg = BurstDmg(frame, progression, memberAtk, ev.Amount, 1.80f, rI);
                        QueueBurst(game, MarkerKind.MasteryIoLogosEcho, site, 12.0f, echoDmg, tick + 1, false, false);
                        _activeLog?.Invoke($"io logos echo: slot={slot} at ({site.X:0.0},{site.Z:0.0}) r=12.0m dmg={echoDmg}");
                        RecordTrigger(data, SkillMasteryStyle.Insight);
                    }
                    if (rI >= 2 && stI.FlagA)
                    {
                        stI.Stacks = Math.Min(4, stI.Stacks + 1);
                        stI.TimerA = tick + 140;
                        if (tick >= stI.CooldownA)
                        {
                            stI.CooldownA = tick + 20;
                            QueueBurst(game, MarkerKind.MasteryIoStarlightPulse, site, 6.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.40f, rI), tick + 1, false, false);
                        }
                        RecordTrigger(data, SkillMasteryStyle.Insight);
                    }
                    if (rI >= 3 && stI.Stacks >= 4)
                    {
                        stI.TimerB = tick + 60; // +40% SBA Gain 6s
                        if (tick >= stI.CooldownB)
                        {
                            stI.CooldownB = tick + 30;
                            game.AddSummonGaugeFraction(0.04f);
                            // Spawn 10 staggered Rolan light pillar explosions (so0200 #5100) on nearby enemies around the target.
                            int pillarDmg = BurstDmg(frame, progression, memberAtk, ev.Amount, 0.25f, rI);
                            var nearby = new List<(Vector3 Pos, float DistSq)>(10);
                            for (int e = 0; e < live.Length; e++)
                            {
                                var p = live[e].Position;
                                if (!Encounters.ValidPosition(p)) continue;
                                float ddx = p.X - site.X, ddz = p.Z - site.Z;
                                float dSq = ddx * ddx + ddz * ddz;
                                if (dSq <= 144f) nearby.Add((p, dSq));
                            }
                            nearby.Sort((a, b) => a.DistSq.CompareTo(b.DistSq));
                            for (int n = 0; n < 10; n++)
                            {
                                Vector3 targetPos = nearby.Count > 0 ? nearby[n % nearby.Count].Pos : site;
                                QueueBurst(game, MarkerKind.MasteryIoRolanPillar, targetPos, 3.5f, pillarDmg, tick + 1 + n, false, false, visualDelayTicks: n);
                            }
                            RecordTrigger(data, SkillMasteryStyle.Insight);
                        }
                    }
                }
                if (rE > 0 && isSkill && tick >= stE.CooldownA)
                {
                    stE.CooldownA = tick + 8;
                    int prev = stE.Mode;
                    stE.Mode = (stE.Mode + 1) % 3;
                    stE.TimerA = tick + 100;
                    if (rE >= 2 && prev == 0 && stE.Mode == 1)
                    {
                        QueueBurst(game, MarkerKind.MasteryIoFlameBurst, site, 6.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.55f, rE), tick + 1, true, false);
                        RecordTrigger(data, SkillMasteryStyle.Essence);
                    }
                    else if (rE >= 2 && prev == 1 && stE.Mode == 2 && tick >= stE.CooldownB)
                    {
                        stE.CooldownB = tick + 15;
                        QueueChainArc(game, MarkerKind.MasteryIoStormBolt, site, 9.0f, 4, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.40f, rE), tick);
                        RecordTrigger(data, SkillMasteryStyle.Essence);
                    }
                    else if (rE >= 3 && prev == 2 && stE.Mode == 0)
                    {
                        stE.TimerB = tick + 60; // +35% CDR 6s
                        QueueDotZone(game, slot, SkillMasteryStyle.Essence, MarkerKind.MasteryIoPrismaticVortex, site, 5.5f, DotDmg(frame, progression, memberAtk, ev.Amount, 0.25f, rE), 6, 5, tick, false, glaciateOnEnd: true);
                        RecordTrigger(data, SkillMasteryStyle.Essence);
                    }
                }
                if (rC > 0)
                {
                    if (isCharged)
                    {
                        stC.TimerA = tick + 50; // +25% CDR 5s
                        stC.Stacks = Math.Min(4, stC.Stacks + 1);
                        RecordTrigger(data, SkillMasteryStyle.Crux);
                    }
                    else if (isSkill && rC >= 2)
                    {
                        if (tick < stC.TimerB)
                        {
                            stC.Counter = Math.Min(7, stC.Counter + 1);
                            if (rC >= 3 && stC.Counter == 7 && !stC.FlagA)
                            {
                                stC.FlagA = true;
                                stC.TimerC = tick + 100; // +50% SBA DMG 10s
                                QueueBurst(game, MarkerKind.MasteryIoCelestialNova, site, 7.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.75f, rC), tick + 2, false, false);
                                HealParty(game, partyCount, 0.06f);
                                RecordTrigger(data, SkillMasteryStyle.Crux);
                            }
                        }
                        else if (stC.Stacks >= 4)
                        {
                            stC.Stacks = 0;
                            stC.TimerB = tick + 50;
                            stC.Counter = 1;
                            stC.FlagA = false;
                            RecordTrigger(data, SkillMasteryStyle.Crux);
                        }
                    }
                }
                break;

            case HeroMasteryKit.Eugen:
                if (rI > 0)
                {
                    if (rI >= 2 && isSkill && stI.Stacks >= 3)
                    {
                        QueueBurst(game, MarkerKind.MasteryCoreShockBlast, site, 5.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.50f, rI), tick + 1, false, false);
                        if (!(rI >= 3 && RollChance(50f))) stI.Stacks = 0;
                        RecordTrigger(data, SkillMasteryStyle.Insight);
                    }
                    else if (!isSkill && (isCharged || isRanged) && dist >= 9.0f)
                    {
                        stI.Stacks = Math.Min(3, stI.Stacks + 1);
                        stI.TimerA = tick + 100;
                        if (rI >= 3 && isCharged)
                            RecordTrigger(data, SkillMasteryStyle.Insight);
                    }
                }
                if (rE > 0)
                {
                    if (rE >= 2 && (isFinisher || (!isSkill && dist <= 5.5f)) && stE.Stacks > 0 && tick >= stE.CooldownB)
                    {
                        int nades = stE.Stacks;
                        stE.Stacks = 0;
                        stE.CooldownB = tick + 20;
                        stE.TimerB = tick + 60; // Shell Shock +40% Crit DMG
                        bool fullDemolition = rE >= 3 && nades >= 3;
                        float frac = 0.40f * nades * (fullDemolition ? 1.75f : 1f);
                        MarkerKind blastVfx = fullDemolition ? MarkerKind.MasteryEugenDemolition : MarkerKind.MasteryInfernoLances;
                        QueueBurst(game, blastVfx, site, 6.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, frac, rE), tick + (fullDemolition ? 2 : 1), false, false);
                        if (fullDemolition)
                        {
                            stE.TimerC = tick + 60; // +20% Crit Rate 6s
                            game.AddSummonGaugeFraction(0.025f);
                        }
                        RecordTrigger(data, SkillMasteryStyle.Essence);
                    }
                    else if ((isRanged || isSkill) && tick >= stE.CooldownA)
                    {
                        stE.CooldownA = tick + 8;
                        stE.Stacks = Math.Min(3, stE.Stacks + 1);
                        stE.TimerA = tick + 100;
                    }
                }
                if (rC > 0)
                {
                    if (isSkill)
                    {
                        if (tick >= stC.CooldownA)
                        {
                            stC.CooldownA = tick + 30;
                            stC.TimerA = tick + 40;
                            stC.Aux = 0;
                            QueueDotZone(game, slot, SkillMasteryStyle.Crux, MarkerKind.MasteryEugenCausticHaze, site, 5.5f, DotDmg(frame, progression, memberAtk, ev.Amount, 0.14f, rC), 5, 8, tick);
                            RecordTrigger(data, SkillMasteryStyle.Crux);
                        }
                        if (rC >= 3)
                        {
                            stC.Counter++;
                            if (stC.Counter >= 10)
                            {
                                stC.Counter = 0;
                                stC.TimerB = tick + 60;
                                QueueBurst(game, MarkerKind.MasteryGlacialHowl, site, 8.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.70f, rC), tick + 1, false, true);
                                RecordTrigger(data, SkillMasteryStyle.Crux);
                            }
                        }
                    }
                    else if (isSba && rC >= 3)
                    {
                        stC.TimerB = tick + 60;
                        QueueBurst(game, MarkerKind.MasteryGlacialHowl, site, 8.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.70f, rC), tick + 1, false, true);
                        RecordTrigger(data, SkillMasteryStyle.Crux);
                    }
                    else if (isRanged && rC >= 2 && tick < stC.TimerA && stC.Aux < 40)
                    {
                        stC.TimerA += 5;
                        stC.Aux += 5;
                        ExtendDotZone(slot, SkillMasteryStyle.Crux, 1, 8);
                    }
                }
                break;

            case HeroMasteryKit.Rosetta:
                if (rI > 0)
                {
                    if (isFinisher && rI >= 2) stI.FlagA = true;
                    else if (isSkill)
                    {
                        stI.Stacks = Math.Min(4, stI.Stacks + 1);
                        stI.TimerA = tick + 120;
                        if (tick >= stI.CooldownA)
                        {
                            stI.CooldownA = tick + 40;
                            QueueDotZone(game, slot, SkillMasteryStyle.Insight, MarkerKind.MasteryRosettaBriar, site, 6.5f, DotDmg(frame, progression, memberAtk, ev.Amount, 0.15f * stI.Stacks, rI), 8, 6, tick);
                            RecordTrigger(data, SkillMasteryStyle.Insight);
                        }
                        if (rI >= 2 && stI.FlagA)
                        {
                            stI.FlagA = false;
                            stI.TimerB = tick + 60; // Spiral Requiem
                            RecordTrigger(data, SkillMasteryStyle.Insight);
                        }
                        if (rI >= 3 && stI.Stacks >= 4 && tick >= stI.CooldownB)
                        {
                            stI.CooldownB = tick + 30;
                            stI.TimerC = tick + 50; // +45% CDR 5s
                            QueueBurst(game, MarkerKind.MasteryRosettaBriar, site, 7.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.75f, rI), tick + 2, false, false);
                            RecordTrigger(data, SkillMasteryStyle.Insight);
                        }
                    }
                    else if (isDamaged && rI >= 3 && IsHeavyHit(member, ev.Amount, 18))
                    {
                        stI.Stacks = Math.Max(0, stI.Stacks - 2);
                    }
                }
                if (rE > 0)
                {
                    if (isFinisher)
                    {
                        stE.Stacks = Math.Min(3, stE.Stacks + 1);
                        stE.TimerA = tick + 80;
                        RecordTrigger(data, SkillMasteryStyle.Essence);
                    }
                    else if (isSkill && rE >= 2 && stE.Stacks > 0 && tick < stE.TimerA)
                    {
                        if (tick >= stE.CooldownA)
                        {
                            stE.CooldownA = tick + 30;
                            ApplyFrostbiteAround(game, live, site, 6.0f);
                            for (int a = 0; a < partyCount; a++)
                            {
                                var ally = ResolveMemberInfo(frame, a);
                                if (ally.Alive && HorizontalDist(member.Position, ally.Position) <= 12.0f)
                                    game.HealPartyMember(a, 0.03f);
                            }
                            RecordTrigger(data, SkillMasteryStyle.Essence);
                        }
                    }
                }
                if (rC > 0 && isAttack)
                {
                    if (isSkill || isFinisher)
                    {
                        stC.Stacks = Math.Min(6, stC.Stacks + 1);
                        stC.TimerA = tick + 100;
                    }
                    if (rC >= 2 && stC.Stacks >= 4)
                    {
                        stC.Counter++;
                        if (stC.Counter >= 3 && tick >= stC.CooldownA)
                        {
                            stC.Counter = 0;
                            stC.CooldownA = tick + 12;
                            QueueBurst(game, MarkerKind.MasteryRosettaLash, site, 5.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.45f, rC), tick + 1, false, false);
                            game.HealPartyMember(slot, 0.025f);
                            RecordTrigger(data, SkillMasteryStyle.Crux);
                            if (rC >= 3)
                            {
                                stC.Mode++;
                                if (stC.Mode >= 6) { stC.Mode = 0; stC.TimerB = tick + 80; }
                            }
                        }
                    }
                }
                break;

            case HeroMasteryKit.Ferry:
                if (rI > 0)
                {
                    if (isLink) { stI.Stacks = 3; stI.TimerA = tick + 120; RecordTrigger(data, SkillMasteryStyle.Insight); }
                    else if (isCharged || isSkill) { stI.Stacks = Math.Min(3, stI.Stacks + 1); stI.TimerA = tick + 120; }
                    if (rI >= 2 && isFinisher && stI.Stacks >= 3 && tick >= stI.CooldownB)
                    {
                        stI.CooldownB = tick + 25;
                        QueueBurst(game, MarkerKind.MasteryFerryVolley, site, 6.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.55f, rI), tick + 1, false, false);
                        RecordTrigger(data, SkillMasteryStyle.Insight);
                    }
                }
                if (rE > 0 && isAttack)
                {
                    if (isNormalOrCrit)
                    {
                        stE.Stacks = Math.Min(9, stE.Stacks + 1);
                        stE.TimerA = tick + 80;
                        if (rE >= 3 && stE.Stacks >= 9) { stE.TimerC = tick + 60; RecordTrigger(data, SkillMasteryStyle.Essence); }
                    }
                    if (rE >= 3 && isLink) { stE.TimerC = tick + 60; RecordTrigger(data, SkillMasteryStyle.Essence); }
                    if (rE >= 2 && isSkill && stE.Stacks >= 2)
                    {
                        stE.Mode = stE.Stacks;
                        stE.Stacks = 0;
                        stE.TimerB = tick + 80;
                        if (tick >= stE.CooldownA)
                        {
                            stE.CooldownA = tick + 15;
                            QueueBurst(game, MarkerKind.MasteryFerryLash, site, 5.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.35f, rE), tick + 1, false, false);
                        }
                        RecordTrigger(data, SkillMasteryStyle.Essence);
                    }
                    if (rE >= 3 && tick < stE.TimerC)
                    {
                        stE.Counter++;
                        if (stE.Counter >= 2 && tick >= stE.CooldownB)
                        {
                            stE.Counter = 0;
                            stE.CooldownB = tick + 6;
                            QueueBurst(game, MarkerKind.MasteryFerryEcho, site, 4.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.30f, rE), tick + 1, false, false);
                        }
                    }
                }
                if (rC > 0)
                {
                    if (isSkill)
                    {
                        stC.Stacks = Math.Min(5, stC.Stacks + 1);
                        stC.TimerA = tick + 120;
                        if (rC >= 2 && stC.Stacks >= 5 && tick >= stC.CooldownA)
                        {
                            stC.CooldownA = tick + 40;
                            stC.TimerB = tick + 80; // party +20% Skill Cap
                            HealParty(game, partyCount, 0.06f);
                            RecordTrigger(data, SkillMasteryStyle.Crux);
                        }
                    }
                    else if (rC >= 3 && (isSba || isLink) && stC.Stacks >= 5)
                    {
                        stC.TimerC = tick + 60;  // party -30% DMG cut 6s
                        stC.TimerD = tick + 100; // party +55% SBA DMG 10s
                        RecordTrigger(data, SkillMasteryStyle.Crux);
                    }
                }
                break;

            case HeroMasteryKit.Lancelot:
                if (rI > 0)
                {
                    if (isNormalOrCrit && !isFinisher) { stI.Stacks = Math.Min(5, stI.Stacks + 1); stI.TimerA = tick + 50; }
                    else if (isFinisher && stI.Stacks >= 5)
                    {
                        stI.Stacks = 0;
                        QueueBurst(game, MarkerKind.MasteryLancelotIceBurst, site, 5.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.45f, rI), tick + 1, false, false);
                        if (rI >= 2) stI.TimerB = tick + 60;
                        RecordTrigger(data, SkillMasteryStyle.Insight);
                    }
                    else if (rI >= 3 && isSkill && tick < stI.TimerB && tick >= stI.CooldownA)
                    {
                        stI.CooldownA = tick + 40;
                        stI.Stacks = Math.Max(stI.Stacks, 3);
                        stI.TimerA = tick + 50;
                        QueueBurst(game, MarkerKind.MasteryLancelotIceBurst, site, 5.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.40f, rI), tick + 1, true, true);
                        RecordTrigger(data, SkillMasteryStyle.Insight);
                    }
                }
                if (rE > 0)
                {
                    if (isAttack && rE >= 2 && stE.TimerA == 0) stE.TimerA = tick + 40;
                    if (isLink && rE >= 2) { stE.Stacks = Math.Min(6, stE.Stacks + 1); RecordTrigger(data, SkillMasteryStyle.Essence); }
                    if (isFinisher && rE >= 3 && stE.Stacks >= 6 && tick >= stE.CooldownB)
                    {
                        stE.CooldownB = tick + 15;
                        QueueBurst(game, MarkerKind.MasteryLancelotIceBurst, site, 4.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.60f, rE), tick + 2, false, false);
                        game.HealPartyMember(slot, 0.03f);
                        RecordTrigger(data, SkillMasteryStyle.Essence);
                    }
                    if (isDamaged)
                    {
                        stE.FlagA = false;
                        stE.TimerA = tick + 40;
                        if (rE >= 2 && IsHeavyHit(member, ev.Amount, 12)) stE.Stacks = Math.Max(0, stE.Stacks - 2);
                    }
                }
                if (rC > 0)
                {
                    if (isNormalOrCrit)
                    {
                        stC.Stacks = Math.Min(8, stC.Stacks + 1);
                        stC.TimerA = Math.Max(stC.TimerA, tick + 50);
                    }
                    if (rC >= 2 && isSkill)
                    {
                        stC.TimerA = tick + 70;
                        if (tick >= stC.CooldownA)
                        {
                            stC.CooldownA = tick + 20;
                            QueueBurst(game, MarkerKind.MasteryFrostFang, site, 5.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.30f, rC), tick + 1, true, false);
                            RecordTrigger(data, SkillMasteryStyle.Crux);
                        }
                    }
                    if (rC >= 3 && isCrit)
                    {
                        if (stC.Stacks >= 8) { stC.TimerB = tick + 40; RecordTrigger(data, SkillMasteryStyle.Crux); }
                        if (RollChance(4f))
                        {
                            QueueBurst(game, MarkerKind.MasteryFrostFang, site, 5.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.30f, rC), tick + 1, true, false);
                            RecordTrigger(data, SkillMasteryStyle.Crux);
                        }
                    }
                    if (rC >= 3 && isDamaged) { stC.Stacks = 0; stC.TimerB = 0; }
                }
                break;

            case HeroMasteryKit.Vane:
                if (rI > 0)
                {
                    if (isDamaged && stI.FlagA) { stI.FlagA = false; stI.CooldownA = tick + 100; RecordTrigger(data, SkillMasteryStyle.Insight); }
                    if (rI >= 2 && isFinisher)
                    {
                        stI.Stacks = Math.Min(6, stI.Stacks + 1);
                        stI.TimerA = tick + 140;
                        if (tick >= stI.CooldownB) { stI.CooldownB = tick + 20; game.HealPartyMember(slot, 0.04f); }
                        RecordTrigger(data, SkillMasteryStyle.Insight);
                    }
                }
                if (rE > 0 && isSkill)
                {
                    stE.TimerA = tick + 70; // party Drachenstolz
                    if (rE >= 3)
                    {
                        stE.Counter++;
                        if (stE.Counter >= 3 && tick >= stE.CooldownA)
                        {
                            stE.Counter = 0;
                            stE.CooldownA = tick + 120;
                            stE.TimerB = tick + 60; // party Rampart Sanctum
                            RecordTrigger(data, SkillMasteryStyle.Essence);
                        }
                    }
                }
                if (rC > 0)
                {
                    if (isDamaged || isLink)
                    {
                        stC.Stacks = Math.Min(8, stC.Stacks + 1);
                        RecordTrigger(data, SkillMasteryStyle.Crux);
                        if (isDamaged && rC >= 2 && stC.Stacks >= 4 && tick >= stC.CooldownA)
                        {
                            stC.CooldownA = tick + 25;
                            QueueBurst(game, MarkerKind.MasteryVaneCounter, member.Position, 5.5f, AtkDmg(frame, progression, memberAtk, 65f, rC), tick + 1, false, false);
                        }
                    }
                    else if (isFinisher && rC >= 3 && stC.Stacks >= 8 && tick >= stC.CooldownB)
                    {
                        stC.CooldownB = tick + 30;
                        game.HealPartyMember(slot, 0.05f);
                        game.AddSummonGaugeFraction(0.035f);
                        RecordTrigger(data, SkillMasteryStyle.Crux);
                    }
                }
                break;

            case HeroMasteryKit.Percival:
                if (rI > 0)
                {
                    if (isSkill)
                    {
                        if (rI >= 3 && tick < stI.TimerB && tick >= stI.CooldownA)
                        {
                            stI.CooldownA = tick + 20;
                            stI.TimerC = tick + 100; // +50% SBA DMG 10s
                            QueueBurst(game, MarkerKind.MasteryPercivalWave, site, 6.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.75f, rI), tick + 1, false, false);
                            RecordTrigger(data, SkillMasteryStyle.Insight);
                        }
                        stI.FlagA = true;
                        stI.TimerA = tick + 80;
                    }
                    else if (isCharged)
                    {
                        if (stI.FlagA) { stI.FlagA = false; RecordTrigger(data, SkillMasteryStyle.Insight); }
                        if (rI >= 2) stI.TimerB = tick + 60;
                    }
                }
                if (rE > 0)
                {
                    int maxM = rE >= 2 ? 8 : 5;
                    if (isCharged || isLink) { stE.Stacks = Math.Min(maxM, stE.Stacks + 1); stE.TimerA = tick + 120; }
                    else if (rE >= 2 && isDamaged && tick >= stE.CooldownA)
                    {
                        stE.CooldownA = tick + 30;
                        stE.Stacks = Math.Min(maxM, stE.Stacks + 2);
                        stE.TimerA = tick + 120;
                    }
                    else if (isSkill && stE.Stacks > 0)
                    {
                        if (rE >= 3 && stE.Stacks >= 8)
                        {
                            stE.Stacks = 0;
                            QueueBurst(game, MarkerKind.MasteryCrimsonFlare, site, 7.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.95f, rE), tick + 1, false, false);
                            RecordTrigger(data, SkillMasteryStyle.Essence);
                        }
                        else if (rE < 3)
                        {
                            stE.Stacks--;
                            RecordTrigger(data, SkillMasteryStyle.Essence);
                        }
                    }
                }
                if (rC > 0)
                {
                    if (isFinisher || isCharged) stC.TimerA = tick + 40;
                    if (rC >= 2 && ((isDamaged && tick < stC.TimerA) || isLink))
                    {
                        stC.Stacks = Math.Min(6, stC.Stacks + 1);
                        RecordTrigger(data, SkillMasteryStyle.Crux);
                    }
                    if (rC >= 3 && isCharged && stC.Stacks >= 6 && tick >= stC.CooldownA)
                    {
                        stC.CooldownA = tick + 40;
                        stC.TimerB = tick + 60;
                        QueueDotZone(game, slot, SkillMasteryStyle.Crux, MarkerKind.MasteryPercivalVortex, site, 6.0f, DotDmg(frame, progression, memberAtk, ev.Amount, 0.28f, rC), 6, 4, tick);
                        RecordTrigger(data, SkillMasteryStyle.Crux);
                    }
                }
                break;

            case HeroMasteryKit.Siegfried:
                if (rI > 0)
                {
                    if (isFinisher)
                    {
                        int maxP = rI >= 2 ? 7 : 5;
                        if (tick >= stI.TimerB)
                        {
                            stI.Stacks = Math.Min(maxP, stI.Stacks + 1);
                            stI.TimerA = tick + 120;
                            if (rI >= 3 && stI.Stacks >= 7) { stI.TimerB = tick + 60; RecordTrigger(data, SkillMasteryStyle.Insight); }
                        }
                        else if (rI >= 3 && tick >= stI.CooldownA)
                        {
                            stI.CooldownA = tick + 15;
                            QueueBurst(game, MarkerKind.MasterySiegfriedRockBurst, site, 5.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.50f, rI), tick + 2, false, false,
                                YawOf(AimDirection(data, member.Position, site)));
                            RecordTrigger(data, SkillMasteryStyle.Insight);
                        }
                    }
                    else if (isDamaged && rI >= 2 && IsHeavyHit(member, ev.Amount, 15))
                    {
                        stI.Stacks = Math.Max(0, stI.Stacks - 3);
                    }
                }
                if (rE > 0)
                {
                    if (isFinisher)
                    {
                        stE.Stacks = rE >= 3 ? Math.Min(3, stE.Stacks + 1) : 1;
                        if (rE >= 2)
                        {
                            stE.TimerA = tick + 50;
                            if (tick >= stE.CooldownA)
                            {
                                stE.CooldownA = tick + 15;
                                // Wyrm Cleave: Id's rush-slash wave (em2200 #2090), fired like Id's own shot from 1.5m ahead at
                                // 1m height and flying straight at 14 m/s; it pierces every foe within 2m of its path.
                                var aim = AimDirection(data, member.Position, site);
                                QueueProjectile(game, MarkerKind.MasterySiegfriedWyrmCleave, member.Position + aim * 1.5f + new Vector3(0f, 1f, 0f), aim,
                                    WyrmCleaveSpeed, WyrmCleaveSeconds, WyrmCleaveHalfWidth, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.35f, rE), tick);
                            }
                        }
                        RecordTrigger(data, SkillMasteryStyle.Essence);
                    }
                    else if (isSkill && rE < 3 && stE.Stacks > 0)
                    {
                        stE.Stacks = 0;
                        RecordTrigger(data, SkillMasteryStyle.Essence);
                    }
                    else if (isDamaged && rE >= 3 && IsHeavyHit(member, ev.Amount, 15))
                    {
                        stE.Stacks = 0;
                    }
                }
                if (rC > 0)
                {
                    if (rC >= 2 && (isDamaged || isLink))
                    {
                        stC.Stacks = Math.Min(6, stC.Stacks + 1);
                        if (tick >= stC.CooldownA) { stC.CooldownA = tick + 25; game.HealPartyMember(slot, 0.03f); }
                        RecordTrigger(data, SkillMasteryStyle.Crux);
                    }
                    if (rC >= 3 && isSkill && stC.Stacks >= 6) stC.TimerA = tick + 40;
                    if (rC >= 3 && isDamaged && tick < stC.TimerA && tick >= stC.CooldownB)
                    {
                        stC.CooldownB = tick + 30;
                        stC.TimerB = tick + 50;
                        QueueBurst(game, MarkerKind.MasterySiegfriedEbonQuake, member.Position, 6.0f, AtkDmg(frame, progression, memberAtk, 80f, rC), tick + 2, false, false);
                        RecordTrigger(data, SkillMasteryStyle.Crux);
                    }
                }
                break;

            case HeroMasteryKit.Charlotta:
                if (rI > 0)
                {
                    if (isSkill) { stI.Stacks = Math.Max(1, stI.Stacks); stI.TimerA = tick + 80; }
                    else if (isNormalOrCrit && stI.Stacks > 0)
                    {
                        stI.TimerA = tick + 80;
                        if (rI >= 2)
                        {
                            stI.Counter++;
                            if (stI.Counter >= 5) { stI.Counter = 0; stI.Stacks = Math.Min(4, stI.Stacks + 1); RecordTrigger(data, SkillMasteryStyle.Insight); }
                        }
                        if (rI >= 3 && stI.Stacks >= 4)
                        {
                            stI.Mode++;
                            if (stI.Mode >= 4 && tick >= stI.CooldownA)
                            {
                                stI.Mode = 0;
                                stI.CooldownA = tick + 15;
                                QueueBurst(game, MarkerKind.MasteryCharlottaBeam, site, 5.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.45f, rI), tick + 2, false, false);
                                RecordTrigger(data, SkillMasteryStyle.Insight);
                            }
                        }
                    }
                    else if (isDamaged && rI >= 2 && IsHeavyHit(member, ev.Amount, 15))
                    {
                        stI.Stacks = rI >= 3 ? 1 : 0;
                    }
                }
                if (rE > 0)
                {
                    if ((isNormalOrCrit || isFinisher) && data.MoveAccum >= 2.0f)
                    {
                        stE.Stacks = Math.Min(6, stE.Stacks + 1);
                        stE.TimerA = tick + 100;
                    }
                    if (rE >= 2 && isSkill && stE.Stacks > 0)
                    {
                        stE.TimerB = tick + 30;
                        if (tick >= stE.CooldownA)
                        {
                            stE.CooldownA = tick + 20;
                            QueueBurst(game, MarkerKind.MasteryParadiseJudgment, site, 5.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.40f, rE), tick + 2, false, false);
                            RecordTrigger(data, SkillMasteryStyle.Essence);
                        }
                    }
                    if (rE >= 3 && isFinisher && stE.Stacks >= 6)
                    {
                        stE.TimerC = tick + 50;
                        if (tick >= stE.CooldownB) { stE.CooldownB = tick + 25; game.AddSummonGaugeFraction(0.03f); RecordTrigger(data, SkillMasteryStyle.Essence); }
                    }
                }
                if (rC > 0 && isSkill)
                {
                    stC.TimerC = tick + 60; // Lumiel Cadence
                    stC.Counter++;
                    if (stC.Counter >= 2 && tick >= stC.CooldownA)
                    {
                        stC.Counter = 0;
                        stC.CooldownA = tick + 20;
                        QueueBurst(game, MarkerKind.MasteryCharlottaPulse, site, 4.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.30f, rC), tick + 2, false, false);
                        RecordTrigger(data, SkillMasteryStyle.Crux);
                    }
                    if (rC >= 2)
                    {
                        if (stC.FlagA && rC >= 3)
                        {
                            if (stC.Mode < 4) { stC.TimerA += 10; stC.Mode++; }
                            stC.Stacks = Math.Min(4, stC.Stacks + 1);
                        }
                        else if (!stC.FlagA && tick >= stC.CooldownB)
                        {
                            stC.CooldownB = tick + 80;
                            stC.TimerA = tick + 40;
                            stC.FlagA = true;
                            stC.Mode = 0;
                            stC.Stacks = rC >= 3 ? 1 : 0;
                            RecordTrigger(data, SkillMasteryStyle.Crux);
                        }
                    }
                }
                break;

            case HeroMasteryKit.Yodarha:
                if (rI > 0)
                {
                    if (isFinisher)
                    {
                        if (rI >= 3 && stI.Counter > 0 && tick < stI.TimerB)
                        {
                            stI.Counter--;
                            QueueBurst(game, MarkerKind.MasteryYodarhaEcho, site, 4.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.50f, rI), tick + 2, false, false);
                            RecordTrigger(data, SkillMasteryStyle.Insight);
                        }
                        else
                        {
                            stI.Stacks = Math.Min(3, stI.Stacks + 1);
                            stI.TimerA = tick + 120;
                        }
                    }
                    else if (isSkill && rI >= 2 && stI.Stacks >= 3)
                    {
                        stI.Stacks = 0;
                        QueueBurst(game, MarkerKind.MasteryYodarhaSever, site, 6.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.65f, rI), tick + 2, false, false);
                        if (rI >= 3) { stI.Counter = 2; stI.TimerB = tick + 50; }
                        RecordTrigger(data, SkillMasteryStyle.Insight);
                    }
                    else if (isDamaged && rI >= 3 && IsHeavyHit(member, ev.Amount, 15))
                    {
                        stI.Stacks = Math.Max(0, stI.Stacks - 1);
                    }
                }
                if (rE > 0)
                {
                    if (isSkill && tick >= stE.CooldownA) { stE.TimerA = tick + 60; RecordTrigger(data, SkillMasteryStyle.Essence); }
                    else if (isFinisher && (tick < stE.TimerA || (rE >= 3 && stE.FlagB)))
                    {
                        if (rE >= 2) { stE.TimerA = Math.Max(stE.TimerA, tick) + 25; stE.FlagA = true; }
                        if (rE >= 3) { stE.TimerB = tick + 40; RecordTrigger(data, SkillMasteryStyle.Essence); }
                    }
                    else if (isDamaged && rE >= 3)
                    {
                        stE.FlagB = false;
                        stE.FlagA = false;
                        stE.TimerA = 0;
                        stE.TimerB = 0;
                        stE.CooldownA = tick + 40; // 4s break
                    }
                }
                if (rC > 0)
                {
                    if (isFinisher) stC.TimerA = tick + 30;
                    else if (isLink && rC >= 2) { stC.Stacks = Math.Min(6, stC.Stacks + 1); RecordTrigger(data, SkillMasteryStyle.Crux); }
                    else if (isDamaged && rC >= 2)
                    {
                        if (tick < stC.TimerA) { stC.Stacks = Math.Min(6, stC.Stacks + 1); RecordTrigger(data, SkillMasteryStyle.Crux); }
                        else stC.Stacks = Math.Max(0, stC.Stacks - 2);
                    }
                    else if (isSba && rC >= 3 && stC.Stacks >= 6)
                    {
                        QueueBurst(game, MarkerKind.MasteryYodarhaFlash, site, 7.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.90f, rC), tick + 2, false, false);
                        RecordTrigger(data, SkillMasteryStyle.Crux);
                    }
                }
                break;

            case HeroMasteryKit.Narmaya:
                if (rI > 0 && isAttack)
                {
                    int nextStance = primary is PrimaryAttackClass.Skill or PrimaryAttackClass.Charged ? 1
                        : primary is PrimaryAttackClass.Finisher or PrimaryAttackClass.PlainNormal ? 2
                        : 0;
                    if (nextStance != 0)
                    {
                        bool shifted = stI.Mode != 0 && stI.Mode != nextStance;
                        stI.Mode = nextStance;
                        stI.TimerA = tick + 80;
                        if (shifted)
                        {
                            stI.Counter = 0;
                            if (rI >= 2)
                            {
                                stI.TimerB = tick + 50; // +20% CDR
                                if (tick >= stI.CooldownA)
                                {
                                    stI.CooldownA = tick + 15;
                                    QueueBurst(game, MarkerKind.MasterySakuraFlash, site, 5.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.45f, rI), tick + 2, false, false);
                                }
                                RecordTrigger(data, SkillMasteryStyle.Insight);
                            }
                            if (rI >= 3) { stI.FlagA = true; stI.TimerC = tick + 60; }
                        }
                        else if (rI >= 3 && stI.FlagA)
                        {
                            stI.Counter++;
                            if (stI.Counter >= 6) stI.FlagA = false;
                        }
                    }
                }
                if (rE > 0)
                {
                    if ((isNormalOrCrit || isFinisher || isLink) && tick >= stE.CooldownA)
                    {
                        stE.CooldownA = tick + 5;
                        stE.Stacks = Math.Min(6, stE.Stacks + 1);
                        stE.TimerA = tick + 120;
                    }
                    if (rE >= 3 && (isLink || isSba)) { stE.TimerB = tick + 70; RecordTrigger(data, SkillMasteryStyle.Essence); }
                    if (rE >= 2 && isSkill && stE.Stacks >= 6)
                    {
                        QueueBurst(game, MarkerKind.MasteryNarmayaCrescent, site, 6.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.70f, rE), tick + 1, false, false);
                        if (!(rE >= 3 && tick < stE.TimerB)) stE.Stacks = 0;
                        RecordTrigger(data, SkillMasteryStyle.Essence);
                    }
                }
                if (rC > 0)
                {
                    if (isSkill) { stC.TimerA = tick + 60; stC.FlagA = true; }
                    else if (rC >= 2 && (isCharged || isFinisher) && tick < stC.TimerA && tick >= stC.CooldownA)
                    {
                        stC.CooldownA = tick + 20;
                        ApplyFrostbiteAround(game, live, site, 5.0f);
                    }
                    else if (isDamaged && tick < stC.TimerA)
                    {
                        stC.FlagA = false;
                        if (rC >= 3 && tick >= stC.CooldownB)
                        {
                            stC.CooldownB = tick + 30;
                            stC.Stacks = tick < stC.TimerB ? stC.Stacks + 1 : 1;
                            stC.TimerB = tick + 60;
                            game.HealPartyMember(slot, 0.05f);
                            RecordTrigger(data, SkillMasteryStyle.Crux);
                        }
                    }
                }
                break;

            case HeroMasteryKit.Ghandagoza:
                if (rI > 0)
                {
                    if (isCharged)
                    {
                        int consumed = stI.Stacks;
                        if (rI >= 3 && stI.FlagA)
                        {
                            stI.FlagA = false;
                            stI.Stacks = 5;
                            QueueBurst(game, MarkerKind.MasteryGhandagozaShockwave, site, 8.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 1.00f, rI), tick + 1, false, false);
                            RecordTrigger(data, SkillMasteryStyle.Insight);
                        }
                        else
                        {
                            if (rI >= 2 && consumed >= 7 && tick >= stI.CooldownA)
                            {
                                stI.CooldownA = tick + 20;
                                QueueBurst(game, MarkerKind.MasteryGhandagozaShockwave, site, 7.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.70f, rI), tick + 1, false, false);
                            }
                            stI.Stacks = rI >= 2 ? 3 : 0;
                            RecordTrigger(data, SkillMasteryStyle.Insight);
                        }
                    }
                    else if (isNormalOrCrit || isFinisher || isLink)
                    {
                        stI.Stacks = Math.Min(10, Math.Max(rI >= 2 ? 3 : 0, stI.Stacks) + 1);
                        stI.TimerA = tick + 140;
                        if (rI >= 3 && stI.Stacks >= 10) stI.FlagA = true;
                    }
                }
                if (rE > 0)
                {
                    if (rE >= 2 && isSkill) stE.TimerA = tick + 60;
                    if (rE >= 3 && isDamaged && tick < stE.TimerA && tick >= stE.CooldownA)
                    {
                        stE.CooldownA = tick + 25;
                        stE.TimerB = tick + 60;
                        QueueBurst(game, MarkerKind.MasteryGhandagozaShockwave, member.Position, 6.5f, AtkDmg(frame, progression, memberAtk, 80f, rE), tick + 1, false, false);
                        game.HealPartyMember(slot, 0.05f);
                        RecordTrigger(data, SkillMasteryStyle.Essence);
                    }
                }
                if (rC > 0)
                {
                    if (isCharged)
                    {
                        stC.Mode = Math.Max(1, stC.Counter);
                        stC.Counter = 0;
                        stC.TimerA = tick + 60;
                        RecordTrigger(data, SkillMasteryStyle.Crux);
                    }
                    else if (isNormalOrCrit || isFinisher) stC.Counter = Math.Min(4, stC.Counter + 1);
                    else if (isSkill)
                    {
                        if (rC >= 2)
                        {
                            if (rI > 0) { stI.Stacks = Math.Min(10, stI.Stacks + 2); stI.TimerA = tick + 140; if (rI >= 3 && stI.Stacks >= 10) stI.FlagA = true; }
                            else stC.TimerB = tick + 60;
                        }
                        if (rC >= 3 && tick >= stC.CooldownA)
                        {
                            stC.CooldownA = tick + 15;
                            stC.TimerC = tick + 60;
                            QueueBurst(game, MarkerKind.MasteryGhandagozaFlamePalm, site, 5.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.45f, rC), tick + SpellScheduler.FlamePalmImpactTicks, false, false);
                            game.AddSummonGaugeFraction(0.03f);
                            RecordTrigger(data, SkillMasteryStyle.Crux);
                        }
                    }
                }
                break;

            case HeroMasteryKit.Zeta:
                if (rI > 0)
                {
                    if (isNormalOrCrit && !isFinisher)
                    {
                        stI.Stacks = Math.Min(5, stI.Stacks + 1);
                        stI.TimerA = tick + 18;
                        if (rI >= 3 && stI.Stacks >= 5) stI.FlagA = true;
                    }
                    else if (isFinisher)
                    {
                        if (rI >= 2 && stI.Stacks >= 3 && tick >= stI.CooldownA)
                        {
                            stI.CooldownA = tick + 15;
                            stI.TimerB = tick + 60;
                            QueueBurst(game, MarkerKind.MasteryZetaDive, site, 5.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.55f, rI), tick + 1, false, false);
                            RecordTrigger(data, SkillMasteryStyle.Insight);
                        }
                        if (rI >= 3 && stI.FlagA) { stI.Stacks = Math.Max(3, stI.Stacks); stI.TimerA = tick + 30; }
                    }
                    else if (isDamaged && rI >= 3) { stI.Stacks = 0; stI.FlagA = false; }
                }
                if (rE > 0)
                {
                    if (isFinisher)
                    {
                        stE.Stacks = Math.Min(3, stE.Stacks + 1);
                        stE.TimerA = tick + 60;
                        if (rE >= 2 && stE.FlagA)
                        {
                            stE.FlagA = false;
                            if (tick >= stE.CooldownA)
                            {
                                stE.CooldownA = tick + 20;
                                QueueBurst(game, MarkerKind.MasteryZetaLance, site, 5.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.50f, rE), tick + 1, false, false);
                            }
                            RecordTrigger(data, SkillMasteryStyle.Essence);
                        }
                        if (rE >= 3) stE.FlagB = true;
                    }
                    else if (isSkill)
                    {
                        if (rE >= 3 && stE.FlagB) { stE.FlagB = false; RecordTrigger(data, SkillMasteryStyle.Essence); }
                        if (rE >= 2) stE.FlagA = true;
                    }
                }
                if (rC > 0)
                {
                    if (isFinisher || isSkill)
                    {
                        bool hadMark = tick < stC.TimerA && (stC.MarkedActor.Object == 0 || TryGetLiveActorPos(live, stC.MarkedActor, out _));
                        if (rC >= 3 && stC.Stacks >= 5 && hadMark && tick >= stC.CooldownB)
                        {
                            stC.CooldownB = tick + 30;
                            QueueBurst(game, MarkerKind.MasteryZetaVengeance, site, 7.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.90f, rC), tick + 1, false, false);
                            game.HealPartyMember(slot, 0.04f);
                            RecordTrigger(data, SkillMasteryStyle.Crux);
                        }
                        if (TryFindNearestEnemy(live, site, 8.0f, out var target)) stC.MarkedActor = target.Key;
                        stC.TimerA = tick + 100;
                    }
                    if (rC >= 2 && (isDamaged || isLink))
                    {
                        stC.Stacks = Math.Min(5, stC.Stacks + 1);
                        if (isDamaged && tick >= stC.CooldownA)
                        {
                            stC.CooldownA = tick + 30;
                            QueueBurst(game, MarkerKind.MasteryZetaVengeance, member.Position, 6.0f, AtkDmg(frame, progression, memberAtk, 65f, rC), tick + 1, false, false);
                        }
                        RecordTrigger(data, SkillMasteryStyle.Crux);
                    }
                }
                break;

            case HeroMasteryKit.Vaseraga:
                if (rI > 0)
                {
                    if (isCharged)
                    {
                        stI.Counter += 35;
                        if (stI.Counter >= 100)
                        {
                            stI.Counter = 0;
                            stI.TimerA = tick + 100;
                            stI.Aux = 0;
                            RecordTrigger(data, SkillMasteryStyle.Insight);
                        }
                    }
                    if (rI >= 2 && (isCharged || isSkill))
                    {
                        stI.Mode++;
                        stI.Stacks = Math.Min(10, stI.Mode / 3);
                    }
                    if (rI >= 3 && isFinisher && tick < stI.TimerA)
                    {
                        if (stI.Aux < 100) { stI.TimerA += 25; stI.Aux += 25; }
                        if (tick >= stI.CooldownA)
                        {
                            stI.CooldownA = tick + 20;
                            QueueBurst(game, MarkerKind.MasteryVaseragaCleave, site, 7.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.65f, rI), tick + 2, false, false);
                            RecordTrigger(data, SkillMasteryStyle.Insight);
                        }
                    }
                }
                if (rE > 0)
                {
                    if (primary is PrimaryAttackClass.PlainNormal or PrimaryAttackClass.Finisher)
                    {
                        stE.Counter++;
                        if (stE.Counter >= 3) { stE.Counter = 0; stE.FlagA = true; stE.TimerB = tick + 80; }
                    }
                    else if (isCharged)
                    {
                        if (stE.FlagA && tick < stE.TimerB)
                        {
                            stE.FlagA = false;
                            if (tick >= stE.CooldownA)
                            {
                                stE.CooldownA = tick + 15;
                                QueueBurst(game, MarkerKind.MasteryVaseragaReap, site, 5.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.35f, rE), tick + 1, false, false);
                            }
                            RecordTrigger(data, SkillMasteryStyle.Essence);
                        }
                        if (rE >= 2)
                        {
                            stE.Stacks = Math.Min(4, stE.Stacks + 1);
                            stE.TimerA = tick + 80;
                            if (rE >= 3 && stE.Stacks >= 4 && tick >= stE.CooldownB)
                            {
                                stE.CooldownB = tick + 20;
                                QueueBurst(game, MarkerKind.MasteryVaseragaWave, site, 7.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.75f, rE), tick + 2, true, false);
                                game.HealPartyMember(slot, 0.04f);
                                RecordTrigger(data, SkillMasteryStyle.Essence);
                            }
                        }
                    }
                }
                if (rC > 0)
                {
                    if (isCharged || isSkill) stC.TimerA = tick + 40;
                    if (rC >= 2 && ((isDamaged && tick < stC.TimerA) || isLink))
                    {
                        stC.Stacks = Math.Min(6, stC.Stacks + 1);
                        RecordTrigger(data, SkillMasteryStyle.Crux);
                    }
                    if (rC >= 3 && isDamaged && stC.Stacks >= 6 && tick >= stC.CooldownA)
                    {
                        stC.CooldownA = tick + 30;
                        stC.TimerB = tick + 100;
                        QueueBurst(game, MarkerKind.MasteryVaseragaNova, member.Position, 7.5f, AtkDmg(frame, progression, memberAtk, 90f, rC), tick + 1, false, false);
                        RecordTrigger(data, SkillMasteryStyle.Crux);
                    }
                }
                break;

            case HeroMasteryKit.Cagliostro:
                if (rI > 0)
                {
                    if (isFinisher) { stI.FlagA = true; stI.TimerA = tick + 80; }
                    if (isCharged)
                    {
                        if (stI.FlagA) { stI.FlagA = false; RecordTrigger(data, SkillMasteryStyle.Insight); }
                        if (rI >= 3 && tick < stI.TimerB && tick >= stI.CooldownB)
                        {
                            stI.CooldownB = tick + 40;
                            QueueBurst(game, MarkerKind.MasteryIceShatter, site, 5.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.35f, rI), tick + 1, false, true);
                            RecordTrigger(data, SkillMasteryStyle.Insight);
                        }
                    }
                    if (rI >= 2 && (isFinisher || isSkill) && tick >= stI.CooldownA)
                    {
                        stI.CooldownA = tick + 30;
                        QueueDotZone(game, slot, SkillMasteryStyle.Insight, MarkerKind.MasteryCagliostroTrap, site, 5.0f, DotDmg(frame, progression, memberAtk, ev.Amount, 0.22f, rI), 7, 4, tick, frostbite: true);
                        if (rI >= 3)
                        {
                            stI.Stacks++;
                            if (stI.Stacks >= 4) { stI.Stacks = 0; stI.TimerB = tick + 70; }
                        }
                        RecordTrigger(data, SkillMasteryStyle.Insight);
                    }
                }
                if (rE > 0)
                {
                    if (isSkill && rE >= 2) { stE.Stacks = Math.Min(4, stE.Stacks + 1); stE.TimerA = tick + 120; }
                    else if (isCharged)
                    {
                        stE.TimerC = tick + 60; // +35% Crit DMG 6s
                        if (tick >= stE.CooldownA)
                        {
                            stE.CooldownA = tick + 18;
                            QueueBurst(game, MarkerKind.MasteryAlchemyCollapse, site, 5.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.45f, rE), tick + 5, false, false);
                            RecordTrigger(data, SkillMasteryStyle.Essence);
                        }
                        if (rE >= 2 && stE.Stacks > 0)
                        {
                            int spent = stE.Stacks;
                            stE.Stacks = 0;
                            if (rE >= 3 && spent >= 3)
                            {
                                stE.TimerB = tick + 50;
                                QueueBurst(game, MarkerKind.MasteryAlchemyCollapse, site, 7.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.85f, rE), tick + 2, false, false);
                                game.AddSummonGaugeFraction(0.03f);
                                RecordTrigger(data, SkillMasteryStyle.Essence);
                            }
                        }
                    }
                }
                if (rC > 0)
                {
                    if (isSkill && tick >= stC.CooldownA)
                    {
                        stC.CooldownA = tick + 30;
                        for (int a = 0; a < partyCount; a++)
                        {
                            var ally = ResolveMemberInfo(frame, a);
                            if (!ally.Alive) continue;
                            if (HpFraction(ally) >= 0.90f) _slots[a].AlchemicalShieldExpiresTick = tick + 80;
                            else game.HealPartyMember(a, 0.04f);
                        }
                        RecordTrigger(data, SkillMasteryStyle.Crux);
                    }
                    if (rC >= 3 && isCharged && HpFraction(member) >= 0.80f)
                    {
                        stC.TimerA = tick + 50; // party +30% CDR 5s
                        if (tick >= stC.CooldownB)
                        {
                            stC.CooldownB = tick + 600; // 60s CD real Green Potion
                            game.TryGrantGreenPotion(1);
                            RecordTrigger(data, SkillMasteryStyle.Crux);
                        }
                    }
                }
                break;

            case HeroMasteryKit.Id:
                if (rI > 0)
                {
                    int maxH = rI >= 2 ? 10 : 6;
                    if (isSkill)
                    {
                        stI.Stacks = Math.Min(maxH, Math.Max(rI >= 2 ? 3 : 0, stI.Stacks) + 1);
                        stI.TimerA = tick + 140;
                        if (rI >= 2)
                        {
                            stI.Counter++;
                            if (stI.Counter >= 3 && tick >= stI.CooldownA)
                            {
                                stI.Counter = 0;
                                stI.CooldownA = tick + 20;
                                stI.Stacks = Math.Min(maxH, stI.Stacks + 2);
                                QueueBurst(game, MarkerKind.MasteryIdAether, site, 5.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.45f, rI), tick + 1, false, false);
                                game.HealPartyMember(slot, 0.03f);
                                RecordTrigger(data, SkillMasteryStyle.Insight);
                            }
                        }
                        if (rI >= 3 && stI.Stacks >= 10) { stI.TimerB = tick + 80; RecordTrigger(data, SkillMasteryStyle.Insight); }
                    }
                    else if (isLink && rI >= 2 && tick >= stI.CooldownA)
                    {
                        stI.CooldownA = tick + 20;
                        stI.Stacks = Math.Min(maxH, stI.Stacks + 2);
                        stI.TimerA = tick + 140;
                        QueueBurst(game, MarkerKind.MasteryIdAether, site, 5.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.45f, rI), tick + 1, false, false);
                        game.HealPartyMember(slot, 0.03f);
                        if (rI >= 3 && stI.Stacks >= 10) stI.TimerB = tick + 80;
                        RecordTrigger(data, SkillMasteryStyle.Insight);
                    }
                    else if (isFinisher && rI >= 3)
                    {
                        stI.Stacks = Math.Min(10, stI.Stacks + 1);
                        stI.TimerA = tick + 140;
                        if (stI.Stacks >= 10) stI.TimerB = tick + 80;
                        if (tick < stI.TimerB && tick >= stI.CooldownB)
                        {
                            stI.CooldownB = tick + 15;
                            QueueBurst(game, MarkerKind.MasteryIdApex, site, 6.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.65f, rI), tick + 2, false, false);
                            RecordTrigger(data, SkillMasteryStyle.Insight);
                        }
                    }
                }
                if (rE > 0)
                {
                    if (tick >= stE.TimerA)
                    {
                        int add = isLink ? 40 : isFinisher ? 20 : isNormalOrCrit ? 8 : 0;
                        if (add > 0)
                        {
                            stE.Counter += add;
                            if (stE.Counter >= 100) { stE.Counter = 0; stE.TimerA = tick + 120; RecordTrigger(data, SkillMasteryStyle.Essence); }
                        }
                    }
                    else
                    {
                        if (rE >= 2 && isFinisher)
                        {
                            stE.TimerB = tick + 40;
                            if (tick >= stE.CooldownA)
                            {
                                stE.CooldownA = tick + 15;
                                QueueBurst(game, MarkerKind.MasteryIdDrakeLash, site, 6.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.50f, rE), tick + 1, false, false);
                                RecordTrigger(data, SkillMasteryStyle.Essence);
                            }
                        }
                        if (rE >= 3 && (isSkill || isSba) && tick >= stE.CooldownB)
                        {
                            stE.CooldownB = tick + 40;
                            QueueBurst(game, MarkerKind.MasteryIdDragonNova, site, 8.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.95f, rE), tick + 2, false, false);
                            game.AddSummonGaugeFraction(0.04f);
                            RecordTrigger(data, SkillMasteryStyle.Essence);
                        }
                    }
                }
                if (rC > 0)
                {
                    if (isCharged || isSkill) stC.TimerA = tick + 60;
                    if (rC >= 2 && isDamaged && tick < stC.TimerA && tick >= stC.CooldownA)
                    {
                        stC.CooldownA = tick + 30;
                        stC.TimerB = tick + 40;
                        RecordTrigger(data, SkillMasteryStyle.Crux);
                    }
                    if (rC >= 3 && (isFinisher || isCharged))
                    {
                        stC.Counter++;
                        if (stC.Counter >= 3 && tick >= stC.CooldownB)
                        {
                            stC.Counter = 0;
                            stC.CooldownB = tick + 25;
                            QueueBurst(game, MarkerKind.MasteryIdSiphon, site, 6.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.70f, rC), tick + 1, true, false);
                            game.HealPartyMember(slot, 0.04f);
                            RecordTrigger(data, SkillMasteryStyle.Crux);
                        }
                    }
                }
                break;

            case HeroMasteryKit.Sandalphon:
                if (rI > 0)
                {
                    if (isFinisher)
                    {
                        stI.TimerB = tick + 50; // +20% CDR
                        if (tick >= stI.TimerA)
                        {
                            stI.TimerA = tick + 120;
                            stI.Aux = 0;
                            stI.FlagA = true;
                            RecordTrigger(data, SkillMasteryStyle.Insight);
                        }
                        else if (rI >= 2)
                        {
                            if (stI.Aux < 60) { stI.TimerA += 12; stI.Aux += 12; }
                            if (tick >= stI.CooldownA)
                            {
                                stI.CooldownA = tick + 15;
                                int rayDmg = BurstDmg(frame, progression, memberAtk, ev.Amount, 0.20f, rI);
                                for (int n = 0; n < 6; n++)
                                {
                                    Vector3 rayPos = site;
                                    if (n > 0)
                                    {
                                        float angle = NextUnitFloat() * MathF.Tau;
                                        float rayDist = 2.0f + NextUnitFloat() * 3.5f;
                                        rayPos = site + new Vector3(MathF.Cos(angle) * rayDist, 0f, MathF.Sin(angle) * rayDist);
                                    }
                                    int delay = n / 2;
                                    QueueBurst(game, MarkerKind.MasterySandalphonRay, rayPos, 4.0f, rayDmg, tick + 1 + delay, false, false,
                                        visualDelayTicks: delay, playSound: n is 0 or 3);
                                }
                                RecordTrigger(data, SkillMasteryStyle.Insight);
                            }
                        }
                        else
                        {
                            stI.TimerA = tick + 120;
                            stI.FlagA = true;
                        }
                    }
                    if (rI >= 3 && (isSkill || isSba) && tick < stI.TimerA && tick >= stI.CooldownB)
                    {
                        stI.CooldownB = tick + 40;
                        stI.FlagA = true;
                        QueueBurst(game, MarkerKind.MasterySandalphonDawn, site, 7.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.85f, rI), tick + 2, false, false);
                        RecordTrigger(data, SkillMasteryStyle.Insight);
                    }
                }
                if (rE > 0)
                {
                    if (isFinisher) { stE.Stacks = Math.Min(3, stE.Stacks + 1); stE.TimerA = tick + 140; RecordTrigger(data, SkillMasteryStyle.Essence); }
                    if (rE >= 3 && isSkill && stE.Stacks >= 3 && tick >= stE.CooldownB)
                    {
                        stE.CooldownB = tick + 25;
                        game.AddSummonGaugeFraction(0.04f);
                        RecordTrigger(data, SkillMasteryStyle.Essence);
                    }
                }
                if (rC > 0)
                {
                    bool finalTollFired = false;
                    bool justActivated = false;
                    if (rC >= 3 && (isSkill || isCharged) && stC.Stacks >= 5)
                    {
                        stC.Stacks = 0;
                        stC.Counter = 0;
                        stC.TimerA = 0;
                        finalTollFired = true;
                        QueueBurst(game, MarkerKind.MasterySandalphonFinalToll, site, 8.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 1.00f, rC), tick + 2, false, true);
                        RecordTrigger(data, SkillMasteryStyle.Crux);
                    }
                    else if (isSkill)
                    {
                        justActivated = stC.Stacks == 0;
                        stC.Stacks = Math.Max(1, stC.Stacks);
                        stC.TimerA = tick + 100;
                        if (tick >= stC.CooldownA) { stC.CooldownA = tick + 20; ApplyFrostbiteAround(game, live, site, 5.5f); }
                    }
                    if (!finalTollFired && !justActivated && rC >= 2 && isAttack && stC.Stacks > 0 && tick < stC.TimerA)
                    {
                        stC.Counter++;
                        if (stC.Counter >= 4)
                        {
                            stC.Counter = 0;
                            stC.Stacks = Math.Min(5, stC.Stacks + 1);
                            stC.TimerA += 20;
                            if (tick >= stC.CooldownB)
                            {
                                stC.CooldownB = tick + 15;
                                QueueExpandingRing(game, MarkerKind.MasterySandalphonToll, site, 5.0f, 30.0f, 5.0f, 35,
                                    BurstDmg(frame, progression, memberAtk, ev.Amount, 0.30f, rC), tick);
                            }
                            RecordTrigger(data, SkillMasteryStyle.Crux);
                        }
                    }
                }
                break;

            case HeroMasteryKit.Seofon:
                if (rI > 0)
                {
                    if (rI >= 2 && (isFinisher || isLink) && stI.Stacks >= 3 && tick >= stI.TimerB)
                    {
                        stI.TimerB = tick + 80;
                        stI.TimerC = tick + 20;
                        stI.Mode = 0;
                        game.AddSummonGaugeFraction(0.03f);
                        RecordTrigger(data, SkillMasteryStyle.Insight);
                    }
                    else if (rI >= 3 && isFinisher && tick < stI.TimerB && tick >= stI.CooldownA)
                    {
                        stI.CooldownA = tick + 30;
                        stI.FlagA = true;
                        QueueBurst(game, MarkerKind.MasterySeofonSwordfall, site, 7.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.90f, rI), tick + 2, false, false);
                        RecordTrigger(data, SkillMasteryStyle.Insight);
                    }
                    else if (isFinisher || isSkill)
                    {
                        stI.Stacks = Math.Min(3, stI.Stacks + 1);
                        stI.TimerA = tick + 100;
                    }
                }
                if (rE > 0)
                {
                    if (isSba && rE >= 3) stE.TimerB = tick + 100;
                    if (isSkill)
                    {
                        if (rE >= 2) stE.TimerA = tick + 50;
                        bool tempest = rE >= 3 && (tick < stE.TimerB || tick < stI.TimerB);
                        if (tick >= stE.CooldownA)
                        {
                            stE.CooldownA = tick + 15;
                            if (tempest)
                            {
                                int d = BurstDmg(frame, progression, memberAtk, ev.Amount, 0.35f, rE);
                                QueueBurst(game, MarkerKind.MasterySeofonPillar, site, 5.0f, d, tick + 2, false, false);
                                QueueBurst(game, MarkerKind.MasterySeofonPillar, site, 5.0f, d, tick + 5, false, false, visualDelayTicks: 3);
                            }
                            else
                            {
                                QueueBurst(game, MarkerKind.MasterySeofonBlade, site, 4.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.40f, rE), tick + 2, false, false);
                            }
                            RecordTrigger(data, SkillMasteryStyle.Essence);
                        }
                    }
                }
                if (rC > 0)
                {
                    int curType = isSkill ? 2 : (isNormalOrCrit || isFinisher) ? 1 : 0;
                    if (curType != 0)
                    {
                        if (stC.Mode != 0 && stC.Mode != curType)
                        {
                            stC.TimerA = tick + 40;
                            if (tick >= stC.CooldownA) { stC.CooldownA = tick + 25; game.HealPartyMember(slot, 0.03f); RecordTrigger(data, SkillMasteryStyle.Crux); }
                        }
                        stC.Mode = curType;
                    }
                    if (rC >= 2)
                    {
                        if (isFinisher) { stC.Stacks = Math.Min(4, stC.Stacks + 1); stC.TimerC = tick + 120; }
                        else if (isSkill) { stC.Counter = Math.Min(4, stC.Counter + 1); stC.TimerD = tick + 120; }
                        if (rC >= 3 && stC.Stacks >= 4 && stC.Counter >= 4)
                        {
                            stC.Stacks = 1;
                            stC.Counter = 1;
                            stC.TimerC = tick + 120;
                            stC.TimerD = tick + 120;
                            stC.TimerB = tick + 80; // Seven-Star Radiance
                            RecordTrigger(data, SkillMasteryStyle.Crux);
                        }
                    }
                }
                break;

            case HeroMasteryKit.Tweyen:
                if (rI > 0 && (isRanged || isCharged))
                {
                    stI.Stacks = Math.Min(5, stI.Stacks + 1);
                    stI.TimerA = tick + 100;
                    if (rI >= 2 && tick < stI.TimerB && stI.Aux > 0 && tick >= stI.CooldownA)
                    {
                        stI.Aux--;
                        stI.CooldownA = tick + 3;
                        bool starlight = rI >= 3;
                        float radius = starlight ? 6.0f : 4.5f;
                        float mult = starlight ? 0.525f : 0.35f;
                        QueueBurst(game,
                            starlight ? MarkerKind.MasteryTweyenCascade : MarkerKind.MasteryTweyenPrism,
                            site, radius, BurstDmg(frame, progression, memberAtk, ev.Amount, mult, rI),
                            tick + 1, starlight, false);
                        if (starlight) stI.TimerC = tick + 40;
                        if (stI.Aux == 0) stI.TimerB = 0;
                        RecordTrigger(data, SkillMasteryStyle.Insight);
                    }
                }
                if (rE > 0)
                {
                    int maxCl = rE >= 2 ? 8 : 5;
                    if (isSkill)
                    {
                        if (rE >= 3 && stE.Stacks >= 8)
                        {
                            stE.Stacks = 0;
                            stE.TimerB = tick + 50;
                            QueueBurst(game, MarkerKind.MasteryTweyenIceExplosion, site, 6.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.80f, rE), tick + 1, false, true);
                            RecordTrigger(data, SkillMasteryStyle.Essence);
                        }
                        else
                        {
                            stE.Stacks = Math.Min(maxCl, stE.Stacks + 1);
                            stE.TimerA = tick + 120;
                            if (tick >= stE.CooldownA) { stE.CooldownA = tick + 20; ApplyFrostbiteAround(game, live, site, 5.5f); }
                        }
                    }
                    else if (rE >= 2 && isRanged && isCrit && tick >= stE.CooldownB)
                    {
                        stE.CooldownB = tick + 10;
                        stE.Stacks = Math.Min(8, stE.Stacks + 1);
                        stE.TimerA = tick + 120;
                    }
                }
                if (rC > 0)
                {
                    if ((isRanged || isCharged) && tick >= stC.CooldownA)
                    {
                        stC.CooldownA = tick + 20;
                        game.HealPartyMember(slot, 0.02f);
                    }
                    if (rC >= 2 && isAttack)
                    {
                        stC.Counter++;
                        if (stC.Counter >= 8) { stC.Counter = 0; stC.Stacks = Math.Min(5, stC.Stacks + 1); stC.TimerA = tick + 150; }
                        if (isSba) { stC.TimerB = tick + 100; RecordTrigger(data, SkillMasteryStyle.Crux); }
                        if (isSkill && tick < stC.TimerB && tick >= stC.CooldownB)
                        {
                            stC.CooldownB = tick + 15;
                            QueueChainArc(game, MarkerKind.MasteryTweyenStormbow, site, 10.0f, 4, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.35f, rC), tick);
                            RecordTrigger(data, SkillMasteryStyle.Crux);
                        }
                    }
                    if (rC >= 3 && (isSkill || isSba) && stC.Stacks >= 5)
                    {
                        stC.Stacks = 0;
                        stC.TimerC = tick + 100; // party Blessing 10s
                        stC.TimerD = tick + 40;  // party -30% shield 4s
                        RecordTrigger(data, SkillMasteryStyle.Crux);
                    }
                }
                break;

            case HeroMasteryKit.Gallanza:
                // M1 (Insight): Silverblood Rampage — Bloodfury (1-10) -> em2000 #8114 Spearquake Surge & Rampage!
                if (rI > 0)
                {
                    if (tick < stI.TimerA)
                    {
                        if (rI >= 2 && isDamaged && IsHeavyHit(member, ev.Amount, 18))
                            stI.TimerA = Math.Max(tick, stI.TimerA - 25);
                        if (rI >= 3 && isAttack)
                        {
                            stI.Mode++;
                            if (stI.Mode >= 5 && tick >= stI.CooldownA)
                            {
                                stI.Mode = 0;
                                stI.CooldownA = tick + 18;
                                QueueBurst(game, MarkerKind.MasteryGallanzaSpearSurge, site, 6.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.45f, rI), tick + 2, false, false);
                                RecordTrigger(data, SkillMasteryStyle.Insight);
                            }
                            if (isLink && stI.Aux < 80) { stI.TimerA += 20; stI.Aux += 20; RecordTrigger(data, SkillMasteryStyle.Insight); }
                        }
                    }
                    else if (isNormalOrCrit || isFinisher)
                    {
                        int gain = isFinisher ? 2 : 1;
                        stI.Stacks = Math.Min(10, stI.Stacks + gain);
                        stI.TimerB = tick + 100; // 10s Bloodfury window
                        if (stI.Stacks == 10)
                        {
                            if (rI >= 2)
                            {
                                stI.TimerA = tick + 80; // 8s Rampage
                                stI.Aux = 0;
                                stI.Mode = 0;
                                if (tick >= stI.CooldownB)
                                {
                                    stI.CooldownB = tick + 25;
                                    QueueBurst(game, MarkerKind.MasteryGallanzaSpearSurge, site, 6.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.55f, rI), tick + 2, false, false);
                                }
                                RecordTrigger(data, SkillMasteryStyle.Insight);
                            }
                            else
                            {
                                RecordTrigger(data, SkillMasteryStyle.Insight);
                            }
                        }
                    }
                }
                // M2 (Essence): Cyclone Juggernaut — Rapid Multi-Hit Spin (12 hits / 10 hits), ZERO Charged Attacks!
                if (rE > 0 && isAttack)
                {
                    stE.Counter++;
                    stE.TimerB = tick + 60; // 6s sliding hit window
                    if (stE.Counter >= 12)
                    {
                        stE.Counter = 0;
                        stE.TimerA = tick + 40; // 4s -25% DMG cut
                        stE.Stacks = Math.Min(4, stE.Stacks + 1);
                        stE.TimerC = tick + 120; // 12s Torque
                        if (tick >= stE.CooldownA)
                        {
                            stE.CooldownA = tick + 25;
                            game.HealPartyMember(slot, 0.04f);
                        }
                        RecordTrigger(data, SkillMasteryStyle.Essence);
                    }
                    if (rE >= 2 && stE.Stacks >= 2)
                    {
                        stE.Aux++;
                        if (stE.Aux >= 10 && tick >= stE.CooldownB)
                        {
                            stE.Aux = 0;
                            stE.CooldownB = tick + 20;
                            stE.Mode = tick + 50; // 5s +25% Skill CDR
                            QueueBurst(game, MarkerKind.MasteryGallanzaSpinTremor, site, 6.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.45f, rE), tick + 2, false, false);
                            RecordTrigger(data, SkillMasteryStyle.Essence);
                        }
                    }
                    if (rE >= 3 && stE.Stacks >= 4 && (isFinisher || isSkill))
                    {
                        stE.TimerD = tick + 60; // 6s Overrev
                        stE.TimerC = tick + 120; // refresh Torque
                        RecordTrigger(data, SkillMasteryStyle.Essence);
                    }
                }
                // M3 (Crux): Curtain Call — Custom Encore (1-8, harder stacking, coexists with native Wild Showman) -> em2000 #8116 Cataclysm!
                if (rC > 0 && isAttack)
                {
                    int maxEncore = rC >= 2 ? 8 : 5;
                    if (isSkill)
                    {
                        if (rC >= 3 && stC.Stacks >= 8)
                        {
                            stC.Stacks = 0;
                            stC.TimerA = 0;
                            QueueBurst(game, MarkerKind.MasteryGallanzaCataclysm, site, 8.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 1.00f, rC), tick + 3, false, false);
                            game.AddSummonGaugeFraction(0.05f);
                            RecordTrigger(data, SkillMasteryStyle.Crux);
                        }
                        else if (tick >= stC.CooldownA)
                        {
                            stC.CooldownA = tick + 12; // 1.2s disciplined Skill stacking CD
                            stC.Stacks = Math.Min(maxEncore, stC.Stacks + 1);
                            stC.TimerA = tick + 140;
                            RecordTrigger(data, SkillMasteryStyle.Crux);
                        }
                    }
                    else
                    {
                        if (rC >= 2 && isFinisher)
                        {
                            stC.TimerB = tick + 50; // +20% Skill CDR 5s
                            if (tick >= stC.CooldownB)
                            {
                                stC.CooldownB = tick + 15; // 1.5s Finisher Encore CD
                                stC.Stacks = Math.Min(maxEncore, stC.Stacks + 1);
                                stC.TimerA = tick + 140;
                            }
                        }
                        stC.Counter++;
                        if (stC.Counter >= 6)
                        {
                            stC.Counter = 0;
                            stC.Stacks = Math.Min(maxEncore, stC.Stacks + 1);
                            stC.TimerA = tick + 140;
                        }
                    }
                }
                break;

            case HeroMasteryKit.Maglielle:
                if (rI > 0)
                {
                    if (isFinisher || isRanged)
                    {
                        if (tick >= stI.CooldownA)
                        {
                            stI.CooldownA = tick + 15;
                            QueueBurst(game, MarkerKind.MasteryMaglielleBlade, site, 5.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.35f, rI), tick + 1, false, false);
                            RecordTrigger(data, SkillMasteryStyle.Insight);
                        }
                        if (tick >= stI.TimerA)
                        {
                            stI.Counter += 20;
                            if (stI.Counter >= 100) { stI.Counter = 0; stI.TimerA = tick + 100; stI.Stacks = 0; RecordTrigger(data, SkillMasteryStyle.Insight); }
                        }
                        else if (rI >= 2 && isFinisher)
                        {
                            stI.Stacks = Math.Min(3, stI.Stacks + 1);
                            if (tick >= stI.CooldownB)
                            {
                                stI.CooldownB = tick + 15;
                                int dmg = BurstDmg(frame, progression, memberAtk, ev.Amount, 0.40f, rI);
                                Vector3 drop1 = site, drop2 = site, drop3 = site;
                                bool has2 = false;
                                ActorKey targetKey = TryFindNearestEnemy(live, site, 1.0f, out var primaryEnemy) ? primaryEnemy.Key : default;
                                ActorKey secondKey = default;
                                for (int e = 0; e < live.Length; e++)
                                {
                                    var enemy = live[e];
                                    if (enemy.Key.Equals(targetKey)) continue;
                                    if (Vector3.DistanceSquared(enemy.Position, site) > 64f) continue;
                                    if (!has2) { drop2 = enemy.Position; secondKey = enemy.Key; has2 = true; }
                                    else if (!enemy.Key.Equals(secondKey)) { drop3 = enemy.Position; break; }
                                }
                                QueueBurst(game, MarkerKind.MasteryMaglielleRefrain, drop1, 3.5f, dmg, tick + 1, false, false, visualDelayTicks: 0);
                                QueueBurst(game, MarkerKind.MasteryMaglielleRefrain, drop2, 3.5f, dmg, tick + 3, false, false, visualDelayTicks: 2);
                                QueueBurst(game, MarkerKind.MasteryMaglielleRefrain, drop3, 3.5f, dmg, tick + 5, false, false, visualDelayTicks: 4);
                                RecordTrigger(data, SkillMasteryStyle.Insight);
                            }
                        }
                    }
                    if (rI >= 3 && (isSkill || isFinisher) && tick < stI.TimerA && stI.TimerA - tick <= 40)
                    {
                        stI.TimerB = tick + 80; // party Symphony Superior
                        RecordTrigger(data, SkillMasteryStyle.Insight);
                    }
                }
                if (rE > 0)
                {
                    if (isSkill)
                    {
                        stE.Stacks = Math.Min(4, stE.Stacks + 1);
                        stE.TimerA = tick + 120;
                        if (rI > 0)
                        {
                            stI.Counter += 25;
                            if (tick >= stI.TimerA && stI.Counter >= 100) { stI.Counter = 0; stI.TimerA = tick + 100; stI.Stacks = 0; }
                        }
                        else stE.TimerC = tick + 60; // standalone +25% SBA Gain
                        if (rE >= 2 && stE.Stacks >= 2 && tick >= stE.CooldownA)
                        {
                            stE.CooldownA = tick + 25;
                            HealLowestAlly(game, frame, partyCount, 0.04f);
                            QueueBurst(game, MarkerKind.MasteryMaglielleBlade, site, 5.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.50f, rE), tick + 2, false, false);
                            RecordTrigger(data, SkillMasteryStyle.Essence);
                        }
                    }
                    else if (rE >= 3 && (isFinisher || isRanged))
                    {
                        stE.TimerB = tick + 50;
                        if (tick >= stE.CooldownB)
                        {
                            stE.CooldownB = tick + 40;
                            QueueDotZone(game, slot, SkillMasteryStyle.Essence, MarkerKind.MasteryMaglielleRain, site, 6.0f, DotDmg(frame, progression, memberAtk, ev.Amount, 0.25f, rE), 6, 5, tick);
                            RecordTrigger(data, SkillMasteryStyle.Essence);
                        }
                    }
                }
                if (rC > 0)
                {
                    if (isAttack && !stC.FlagA && tick >= stC.CooldownA)
                    {
                        stC.Counter++;
                        if (stC.Counter >= 6) { stC.Counter = 0; stC.FlagA = true; stC.CooldownA = tick + 60; RecordTrigger(data, SkillMasteryStyle.Crux); }
                    }
                    else if (isDamaged && stC.FlagA)
                    {
                        stC.FlagA = false;
                        if (rC >= 3)
                        {
                            stC.TimerA = tick + 50;
                            QueueBurst(game, MarkerKind.MasteryMaglielleChime, member.Position, 6.5f, AtkDmg(frame, progression, memberAtk, 75f, rC), tick + 2, false, true);
                            RecordTrigger(data, SkillMasteryStyle.Crux);
                        }
                    }
                }
                break;

            case HeroMasteryKit.Beatrix:
                if (rI > 0)
                {
                    if (isFinisher)
                    {
                        if (tick >= stI.TimerA)
                        {
                            stI.Counter += 25;
                            if (stI.Counter >= 100) { stI.Counter = 0; stI.TimerA = tick + 100; stI.Aux = 0; stI.Stacks = 0; RecordTrigger(data, SkillMasteryStyle.Insight); }
                        }
                        else if (rI >= 2 && tick >= stI.CooldownA)
                        {
                            stI.CooldownA = tick + 15;
                            QueueBurst(game, MarkerKind.MasteryFrostWave, site, 5.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.45f, rI), tick + 1, true, false);
                            RecordTrigger(data, SkillMasteryStyle.Insight);
                        }
                    }
                    else if (isSkill && rI >= 3 && tick < stI.TimerA)
                    {
                        if (stI.Aux < 80) { stI.TimerA += 15; stI.Aux += 15; }
                        stI.Stacks = Math.Min(5, stI.Stacks + 1);
                        RecordTrigger(data, SkillMasteryStyle.Insight);
                    }
                }
                if (rE >= 2 && isFinisher)
                {
                    int hand = (tick / 60) % 3;
                    stE.Mode |= 1 << hand;
                    stE.TimerA = tick + 120;
                    if (rE >= 3 && stE.Mode == 7)
                    {
                        stE.Mode = 0;
                        stE.TimerB = tick + 80; // Naed Nulli
                        RecordTrigger(data, SkillMasteryStyle.Essence);
                    }
                    if (rE >= 3 && tick < stE.TimerB && tick >= stE.CooldownB)
                    {
                        stE.CooldownB = tick + 15;
                        QueueBurst(game, MarkerKind.MasteryFrostWave, site, 6.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.55f, rE), tick + 1, false, false);
                        RecordTrigger(data, SkillMasteryStyle.Essence);
                    }
                }
                if (rC > 0 && isSkill)
                {
                    if (rC >= 3 && stC.FlagA && tick >= stC.CooldownB)
                    {
                        stC.FlagA = false;
                        stC.CooldownB = tick + 40;
                        QueueBurst(game, MarkerKind.MasteryBeatrixChill, site, 5.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.45f, rC), tick + 1, false, true);
                        RecordTrigger(data, SkillMasteryStyle.Crux);
                    }
                    if (rC >= 2 && tick < stC.TimerA)
                    {
                        stC.Stacks = Math.Min(3, stC.Stacks + 1);
                        stC.TimerA = tick + 40;
                        if (stC.Stacks >= 3)
                        {
                            if (tick >= stC.CooldownA)
                            {
                                stC.CooldownA = tick + 25;
                                QueueBurst(game, MarkerKind.MasteryBeatrixRelay, site, 6.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.65f, rC), tick + 1, false, false);
                            }
                            if (rC >= 3) { stC.TimerB = tick + 60; stC.FlagA = true; }
                            stC.Stacks = 0;
                            stC.TimerA = 0;
                            RecordTrigger(data, SkillMasteryStyle.Crux);
                        }
                    }
                    else
                    {
                        stC.Stacks = 1;
                        stC.TimerA = tick + 40;
                    }
                }
                break;

            case HeroMasteryKit.Eustace:
                if (rI > 0)
                {
                    if ((isRanged || isCharged) && dist <= 8.0f)
                    {
                        stI.TimerA = tick + 30;
                        if (rI >= 2 && isCharged)
                        {
                            if (tick >= stI.CooldownB) { stI.CooldownB = tick + 50; stI.FlagA = true; }
                            if (tick >= stI.CooldownA)
                            {
                                stI.CooldownA = tick + 15;
                                if (rI >= 3 && dist <= 7.0f)
                                {
                                    stI.TimerB = tick + 40;
                                    QueueChainArc(game, MarkerKind.MasteryAetherBarrage, site, 6.0f, 3, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.50f, rI), tick);
                                }
                                else
                                {
                                    QueueBurst(game, MarkerKind.MasteryAetherBarrage, site, 4.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.45f, rI), tick + 1, false, false);
                                }
                                RecordTrigger(data, SkillMasteryStyle.Insight);
                            }
                        }
                    }
                    else if (isDamaged && stI.FlagA) stI.FlagA = false;
                }
                if (rE > 0)
                {
                    if (rE >= 3 && (isCharged || isSkill) && tick < stE.TimerC && tick >= stE.CooldownB)
                    {
                        stE.CooldownB = tick + 25;
                        stE.TimerD = tick + 40;
                        Vector3 lockPos = TryGetLiveActorPos(live, stE.MarkedActor, out var lp) ? lp : site;
                        QueueBurst(game, MarkerKind.MasteryCoreShockBlast, lockPos, 6.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.85f, rE), tick + 1, false, false);
                        RecordTrigger(data, SkillMasteryStyle.Essence);
                    }
                    if (isCharged)
                    {
                        stE.TimerA = tick + 50;
                        stE.Stacks = Math.Min(3, stE.Stacks + 1);
                    }
                    else if (isSkill)
                    {
                        if (rE >= 2 && stE.Stacks > 0 && tick >= stE.CooldownA)
                        {
                            stE.Stacks--;
                            stE.CooldownA = tick + 20;
                            stE.TimerB = tick + 50;
                            QueueChainArc(game, MarkerKind.MasteryCoreShockBlast, site, 9.0f, 4, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.45f, rE), tick);
                            RecordTrigger(data, SkillMasteryStyle.Essence);
                        }
                        if (rE >= 3)
                        {
                            stE.TimerC = tick + 80;
                            if (TryFindNearestEnemy(live, site, 10.0f, out var lockTarget)) stE.MarkedActor = lockTarget.Key;
                        }
                    }
                }
                if (rC > 0)
                {
                    if (isRanged || isCharged)
                    {
                        stC.Counter++;
                        if (stC.Counter >= 4) { stC.Counter = 0; stC.FlagA = true; }
                        if (rC >= 3 && isRanged && tick < stC.TimerB && tick >= stC.CooldownB)
                        {
                            stC.CooldownB = tick + 8;
                            QueueBurst(game, MarkerKind.MasteryEustaceThunderBurst, site, 4.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.35f, rC), tick + 1, false, false);
                        }
                    }
                    if (isCharged)
                    {
                        if (stC.FlagA)
                        {
                            stC.FlagA = false;
                            stC.TimerC = tick + 50;
                            if (tick >= stC.CooldownA)
                            {
                                stC.CooldownA = tick + 15;
                                QueueBurst(game, MarkerKind.MasteryEustaceThunderBurst, site, 4.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.35f, rC), tick + 1, false, false);
                            }
                            RecordTrigger(data, SkillMasteryStyle.Crux);
                        }
                        if (rC >= 2)
                        {
                            stC.Stacks = Math.Min(5, stC.Stacks + 1);
                            stC.TimerA = tick + 120;
                            if (rC >= 3 && stC.Stacks >= 5) { stC.TimerB = tick + 70; RecordTrigger(data, SkillMasteryStyle.Crux); }
                        }
                    }
                    else if (isDamaged && rC >= 2 && tick >= stC.TimerB)
                    {
                        stC.Stacks = 0;
                    }
                }
                break;

            case HeroMasteryKit.Fraux:
                if (rI > 0 && isAttack)
                {
                    int nextStance = primary is PrimaryAttackClass.Skill or PrimaryAttackClass.Link ? 2
                        : primary is PrimaryAttackClass.Finisher or PrimaryAttackClass.PlainNormal ? 1
                        : 0;
                    if (nextStance != 0)
                    {
                        bool flipped = stI.Mode != 0 && stI.Mode != nextStance;
                        stI.Mode = nextStance;
                        stI.TimerA = tick + 80;
                        if (nextStance == 1) stI.Stacks = Math.Min(100, stI.Stacks + 12);
                        else stI.Counter = Math.Min(100, stI.Counter + 22);
                        if (rI >= 2 && flipped && tick >= stI.CooldownA)
                        {
                            stI.CooldownA = tick + 15;
                            stI.TimerB = tick + 50;
                            QueueBurst(game, MarkerKind.MasteryFrauxHeel, site, 5.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.55f, rI), tick + 1, false, false);
                            RecordTrigger(data, SkillMasteryStyle.Insight);
                        }
                        if (rI >= 3 && stI.Stacks >= 100 && stI.Counter >= 100)
                        {
                            stI.Stacks = 0;
                            stI.Counter = 0;
                            stI.TimerC = tick + 80; // Dual Threat Apex
                            RecordTrigger(data, SkillMasteryStyle.Insight);
                        }
                        if (rI >= 3 && nextStance == 1 && tick < stI.TimerC && tick >= stI.CooldownB)
                        {
                            stI.CooldownB = tick + 20;
                            QueueDotZone(game, slot, SkillMasteryStyle.Insight, MarkerKind.MasteryFrauxBurn, site, 5.0f, DotDmg(frame, progression, memberAtk, ev.Amount, 0.22f, rI), 7, 4, tick);
                        }
                    }
                }
                if (rE > 0 && isAttack)
                {
                    if (isSkill && stE.Stacks > 0)
                    {
                        stE.Stacks--;
                        if (rE >= 2 && tick >= stE.CooldownA) { stE.CooldownA = tick + 20; game.HealPartyMember(slot, 0.035f); }
                        if (rE >= 3)
                        {
                            stE.TimerA = tick + 80; // party Devil's Boon
                            ApplyFrostbiteAround(game, live, site, 6.0f);
                        }
                        RecordTrigger(data, SkillMasteryStyle.Essence);
                    }
                    else
                    {
                        stE.Counter++;
                        if (stE.Counter >= 6) { stE.Counter = 0; stE.Stacks = 3; }
                    }
                }
                if (rC > 0)
                {
                    if (isDamaged) stC.TimerA = tick + 50;
                    else if (isSkill && rC >= 2 && stC.FlagA)
                    {
                        stC.FlagA = false;
                        QueueBurst(game, MarkerKind.MasteryFrauxIgnition, site, 7.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.80f, rC), tick + 1, false, false);
                        if (rC >= 3)
                        {
                            stC.TimerB = tick + 70;
                            if (tick >= stC.CooldownA) { stC.CooldownA = tick + 40; game.AddSummonGaugeFraction(0.04f); }
                        }
                        RecordTrigger(data, SkillMasteryStyle.Crux);
                    }
                    else if (isAttack && rC >= 2)
                    {
                        stC.Counter++;
                        if (stC.Counter >= 8) { stC.Counter = 0; stC.FlagA = true; }
                    }
                }
                break;

            case HeroMasteryKit.Fediel:
                if (rI > 0)
                {
                    if (rI >= 2 && isNormalOrCrit && !isFinisher)
                    {
                        stI.Stacks = Math.Min(6, stI.Stacks + 1);
                        stI.TimerA = tick + 80;
                    }
                    else if (isFinisher)
                    {
                        if (stI.FlagA && tick < stI.TimerC)
                        {
                            stI.FlagA = false;
                            stI.TimerB = tick + 50;
                            if (tick >= stI.CooldownA)
                            {
                                stI.CooldownA = tick + 15;
                                QueueBurst(game, MarkerKind.MasteryFedielClaw, site, 4.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.35f, rI), tick + 1, false, false);
                            }
                            RecordTrigger(data, SkillMasteryStyle.Insight);
                        }
                        if (rI >= 2 && stI.Stacks > 0)
                        {
                            int spent = stI.Stacks;
                            stI.Stacks = 0;
                            if (rI >= 3 && spent >= 4 && tick >= stI.CooldownB)
                            {
                                stI.CooldownB = tick + 20;
                                int orb = BurstDmg(frame, progression, memberAtk, ev.Amount, 0.40f, rI);
                                QueueBurst(game, MarkerKind.MasteryFedielOrb, site + new Vector3(0f, 0f, -0.7f), 5.0f, orb, tick + 1, false, false);
                                QueueBurst(game, MarkerKind.MasteryFedielOrb, site + new Vector3(-1.05f, 0f, 0.55f), 5.0f, orb, tick + 3, false, false, visualDelayTicks: 2);
                                QueueBurst(game, MarkerKind.MasteryFedielOrb, site + new Vector3(1.05f, 0f, 0.55f), 5.0f, orb, tick + 5, false, false, visualDelayTicks: 4);
                                game.HealPartyMember(slot, 0.04f);
                                RecordTrigger(data, SkillMasteryStyle.Insight);
                            }
                        }
                    }
                }
                if (rE > 0)
                {
                    if (isSkill)
                    {
                        if (tick >= stE.CooldownA)
                        {
                            stE.CooldownA = tick + 40;
                            stE.AnchorPos = site;
                            stE.TimerA = tick + 50;
                            stE.Aux = 0;
                            QueueDotZone(game, slot, SkillMasteryStyle.Essence, MarkerKind.MasteryFedielMire, site, 6.5f, DotDmg(frame, progression, memberAtk, ev.Amount, 0.16f, rE), 5, 10, tick, frostbite: true);
                            RecordTrigger(data, SkillMasteryStyle.Essence);
                        }
                        if (rE >= 3 && tick < stE.TimerA && HorizontalDist(site, stE.AnchorPos) <= 7.0f && tick >= stE.CooldownB)
                        {
                            stE.CooldownB = tick + 25;
                            QueueBurst(game, MarkerKind.MasteryFedielEruption, site, 6.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.70f, rE), tick + 2, false, true);
                            RecordTrigger(data, SkillMasteryStyle.Essence);
                        }
                    }
                    else if (isFinisher && rE >= 3 && tick < stE.TimerA && HorizontalDist(site, stE.AnchorPos) <= 7.0f && tick >= stE.CooldownB)
                    {
                        stE.CooldownB = tick + 25;
                        QueueBurst(game, MarkerKind.MasteryFedielEruption, site, 6.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.70f, rE), tick + 2, false, true);
                        RecordTrigger(data, SkillMasteryStyle.Essence);
                    }
                    else if (isNormalOrCrit && rE >= 2 && tick < stE.TimerA)
                    {
                        stE.TimerB = tick + 40;
                        if (stE.Aux < 40) { stE.TimerA += 5; stE.Aux += 5; ExtendDotZone(slot, SkillMasteryStyle.Essence, 1, 8); }
                    }
                }
                if (rC > 0)
                {
                    if (isSkill)
                    {
                        stC.TimerC = tick + 60; // Calamity Veil
                        stC.TimerB = tick + 30; // 3s Claws of Reversal window
                        if (tick >= stC.CooldownA) { stC.CooldownA = tick + 25; ApplyFrostbiteAround(game, live, site, 5.5f); }
                    }
                    if (rC >= 2 && isFinisher) { stC.TimerA = tick + 60; RecordTrigger(data, SkillMasteryStyle.Crux); }
                    if (rC >= 3 && isAttack) { stC.Stacks = Math.Min(6, stC.Stacks + 1); stC.TimerD = tick + 60; }
                    if (rC >= 3 && isDamaged)
                    {
                        if (IsHeavyHit(member, ev.Amount, 15)) stC.Stacks = 0;
                        if (tick < stC.TimerB && tick >= stC.CooldownB)
                        {
                            stC.CooldownB = tick + 30;
                            QueueBurst(game, MarkerKind.MasteryFedielRetaliation, member.Position, 6.0f, AtkDmg(frame, progression, memberAtk, 80f, rC), tick + 1, false, false);
                            RecordTrigger(data, SkillMasteryStyle.Crux);
                        }
                    }
                }
                break;

            case HeroMasteryKit.Skyfarer:
                if (rI > 0)
                {
                    if (isSkill)
                    {
                        if (stI.FlagA)
                        {
                            stI.FlagA = false;
                            if (rI >= 2 && tick >= stI.CooldownA)
                            {
                                stI.CooldownA = tick + 15;
                                stI.TimerB = tick + 50;
                                QueueBurst(game, MarkerKind.MasterySkyfarerEcho, site, 6.0f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.55f, rI), tick + 2, false, false, visualDelayTicks: 1);
                            }
                            RecordTrigger(data, SkillMasteryStyle.Insight);
                        }
                        stI.TimerA = tick + 60;
                    }
                    else if (isNormalOrCrit && tick < stI.TimerA && !stI.FlagA)
                    {
                        stI.Counter++;
                        if (stI.Counter >= 5) { stI.Counter = 0; stI.FlagA = true; RecordTrigger(data, SkillMasteryStyle.Insight); }
                    }
                    if (rI >= 3 && (isSkill || isCrit))
                    {
                        stI.TimerC = tick + 80;
                        if (tick >= stI.TimerD)
                        {
                            stI.Stacks = Math.Min(10, stI.Stacks + 1);
                            if (stI.Stacks >= 10) { stI.TimerD = tick + 60; RecordTrigger(data, SkillMasteryStyle.Insight); }
                        }
                    }
                }
                if (rE > 0)
                {
                    if (isSkill)
                    {
                        stE.TimerA = tick + 60;
                        if (tick >= stE.CooldownA) { stE.CooldownA = tick + 20; game.AddSummonGaugeFraction(0.025f); RecordTrigger(data, SkillMasteryStyle.Essence); }
                        if (rE >= 3 && (frame.SummonActive || tick < stE.TimerB) && tick >= stE.CooldownB)
                        {
                            stE.CooldownB = tick + 10;
                            QueueBurst(game, MarkerKind.MasterySkyfarerSplash, site, 5.5f, BurstDmg(frame, progression, memberAtk, ev.Amount, 0.40f, rE), tick + 2, false, false);
                            RecordTrigger(data, SkillMasteryStyle.Essence);
                        }
                    }
                    else if (isSba && rE >= 2) { stE.TimerB = tick + 120; RecordTrigger(data, SkillMasteryStyle.Essence); }
                }
                if (rC > 0)
                {
                    if (isSkill)
                    {
                        if (stC.FlagA) { stC.FlagA = false; RecordTrigger(data, SkillMasteryStyle.Crux); }
                        if (tick >= stC.CooldownA) { stC.CooldownA = tick + 20; game.HealPartyMember(slot, 0.035f); }
                        stC.TimerA = tick + 40;
                        if (rC >= 3 && stC.Stacks < 4) { stC.Stacks++; stC.TimerC = tick; }
                    }
                    else if (isDamaged)
                    {
                        if (rC >= 2 && tick < stC.TimerA) { stC.FlagA = true; stC.TimerB = tick + 50; RecordTrigger(data, SkillMasteryStyle.Crux); }
                        if (rC >= 3 && IsHeavyHit(member, ev.Amount, 15)) { stC.Stacks = Math.Max(0, stC.Stacks - 2); stC.TimerC = tick; }
                    }
                }
                break;
        }
    }

    // ---- Per-Hero Runtime Stat Modifiers (Pass 1) ----

    private static void EvaluateHeroMods(
        GameFrame frame,
        int slot,
        int partyCount,
        in PartyMemberInfo member,
        HeroMasteryKit kit,
        MemberSlotData data,
        int tick,
        ref ModAccum self,
        ref ModAccum partyAura,
        ref float partyDmgCut,
        ref float partySummonBonus,
        ref bool hasCagliostroPhantasmagoria)
    {
        int rI = data.Ranks[0], rE = data.Ranks[1], rC = data.Ranks[2];
        var stI = data.Styles[0];
        var stE = data.Styles[1];
        var stC = data.Styles[2];

        switch (kit)
        {
            case HeroMasteryKit.Captain:
                if (rI > 0)
                {
                    int lv = Math.Max(rI >= 2 ? 2 : 0, stI.Stacks);
                    self.SkillPostCap += lv * 7.5f;
                    self.SkillCdr += lv * 6f;
                    if (rI >= 3 && tick < stI.TimerB) { self.SkillCap += 25f; self.NormalPostCap += 18f; self.FinisherPostCap += 18f; }
                }
                if (rE > 0)
                {
                    if (stE.Stacks > 0)
                    {
                        self.NormalPostCap += stE.Stacks * 9f;
                        self.SkillPostCap += stE.Stacks * 9f;
                        if (rE >= 3) self.SkillCap += stE.Stacks * 8f;
                    }
                    if (rE >= 2 && tick < stE.TimerB) { partyAura.CritRate += 20f; partyAura.SkillPostCap += 12.5f; }
                    if (rE >= 3 && tick < stE.TimerC) self.SkillCdr += 20f;
                }
                if (rC > 0)
                {
                    if (tick < stC.TimerA) self.AddCut(0.25f);
                    if (stC.Stacks > 0)
                    {
                        self.Def += stC.Stacks * 4f;
                        self.DefCeiling = Math.Max(self.DefCeiling, 75f);
                        if (rC >= 2) { self.NormalPostCap += stC.Stacks * 5f; self.SkillPostCap += stC.Stacks * 5f; }
                    }
                    if (rC >= 2 && tick < stC.TimerC) partyAura.Def += 10f;
                    if (rC >= 3 && tick < stC.TimerB) self.SkillCdr += 40f;
                    if (rC >= 3 && stC.FlagA) self.SkillPostCap += 55f;
                }
                break;

            case HeroMasteryKit.Katalina:
                if (rI > 0 && tick < stI.TimerA)
                {
                    self.SkillPostCap += 28f;
                    self.SkillCap += 25f;
                    if (rI >= 3 && stI.Stacks > 0)
                    {
                        float d = stI.Stacks * 9f;
                        self.NormalPostCap += d; self.FinisherPostCap += d; self.SkillPostCap += d;
                    }
                }
                if (rE >= 2 && stE.Stacks > 0 && tick < stE.TimerA) self.FinisherPostCap += 40f;
                if (rE >= 3 && tick < stE.TimerB) { self.CritRate += 25f; self.CritDmg += 25f; }
                if (rC > 0)
                {
                    if (tick < stC.TimerA) partyDmgCut = CombineDamageCut(partyDmgCut, 0.18f);
                    if (stC.Stacks > 0 && tick < stC.TimerB)
                    {
                        partyAura.SkillPostCap += stC.Stacks * 7.5f;
                        partyAura.Def += stC.Stacks * 6f;
                        if (rC >= 3 && stC.Stacks >= 5) self.SbaGain += 45f;
                    }
                }
                break;

            case HeroMasteryKit.Rackam:
                if (rI > 0)
                {
                    if (stI.Counter >= 50) { self.ChargedPostCap += 28f; self.CritRate += 25f; }
                    if (rI >= 2 && stI.FlagA) self.ChargedPostCap += 48f;
                    if (rI >= 3 && tick < stI.TimerB) self.SkillCdr += 45f;
                }
                if (rE > 0)
                {
                    if (stE.Stacks > 0) { self.RangedPostCap += stE.Stacks * 4f; self.SkillCdr += stE.Stacks * 3f; }
                    if (rE >= 2 && tick < stE.TimerB) self.SkillCap += 25f;
                    if (rE >= 3 && tick < stE.TimerC) { self.RangedPostCap += 32f; self.SkillPostCap += 32f; }
                }
                if (rC > 0)
                {
                    if (HpFraction(member) <= 0.65f) { self.SkillPostCap += 30f; self.ChargedPostCap += 30f; self.CritDmg += 18f; }
                    if (rC >= 2 && tick < stC.TimerA) self.SkillCdr += 35f;
                    if (rC >= 3 && stC.FlagA) self.AddCut(0.50f);
                    if (rC >= 3 && stC.FlagB) self.SkillPostCap += 65f;
                }
                break;

            case HeroMasteryKit.Io:
                if (rI > 0)
                {
                    if (stI.FlagA)
                    {
                        self.ChargedPostCap += 22f;
                        self.SkillCap += 20f;
                        if (rI >= 2) self.IoFastCharge = true;
                    }
                    if (rI >= 2 && stI.Stacks > 0)
                    {
                        self.ChargedPostCap += stI.Stacks * 12.5f;
                        self.SkillPostCap += stI.Stacks * 12.5f;
                        self.CritDmg += stI.Stacks * 8f;
                    }
                    if (rI >= 3 && tick < stI.TimerB) self.SbaGain += 40f;
                }
                if (rE > 0)
                {
                    if (tick < stE.TimerA) { self.SkillPostCap += 18f; self.SkillCap += 15f; }
                    if (rE >= 3 && tick < stE.TimerB) self.SkillCdr += 35f;
                }
                if (rC > 0)
                {
                    if (tick < stC.TimerA) self.SkillCdr += 25f;
                    if (rC >= 2 && tick < stC.TimerB && stC.Counter > 0) self.SkillPostCap += stC.Counter * 15f;
                    if (rC >= 3 && tick < stC.TimerC) self.SbaPostCap += 25f;
                }
                break;

            case HeroMasteryKit.Eugen:
                if (rI >= 3) self.EugenChargedTriShot = true;
                if (rI > 0 && stI.Stacks > 0)
                {
                    self.ChargedPostCap += stI.Stacks * 11f;
                    self.RangedPostCap += stI.Stacks * 11f;
                    self.SkillCdr += stI.Stacks * 10f;
                    if (rI >= 2 && stI.Stacks >= 3) { self.SkillPostCap += 50f; self.SkillCap += 25f; }
                }
                if (rE >= 2 && tick < stE.TimerB) self.CritDmg += 20f;
                if (rE >= 3 && tick < stE.TimerC) self.CritRate += 20f;
                if (rC >= 2 && tick < stC.TimerA) { self.RangedPostCap += 20f; self.SkillPostCap += 20f; }
                if (rC >= 3 && tick < stC.TimerB) { self.CritRate += 35f; self.SkillCdr += 40f; }
                break;

            case HeroMasteryKit.Rosetta:
                if (rI >= 2 && tick < stI.TimerB) { self.SkillPostCap += 42f; self.SkillCap += 25f; }
                if (rI >= 3 && tick < stI.TimerC) self.SkillCdr += 45f;
                if (rE > 0 && stE.Stacks > 0 && tick < stE.TimerA)
                {
                    partyAura.NormalPostCap += stE.Stacks * 6f;
                    partyAura.SkillPostCap += stE.Stacks * 6f;
                    partyAura.Def += stE.Stacks * 6f;
                    if (rE >= 3 && stE.Stacks >= 3)
                    {
                        partyAura.SkillCdr += 20f;
                        partyAura.CritRate += 20f;
                        partyDmgCut = CombineDamageCut(partyDmgCut, 0.15f);
                    }
                }
                if (rC > 0)
                {
                    if (stC.Stacks > 0) { self.SkillCdr += stC.Stacks * 5f; self.Def += stC.Stacks * 4f; }
                    if (rC >= 3 && tick < stC.TimerB) { self.CritDmg += 32f; self.SkillPostCap += 38f; self.AddCut(0.30f); }
                }
                break;

            case HeroMasteryKit.Ferry:
                if (rI >= 3 && stI.Stacks >= 3 && stI.Mode > 0)
                {
                    float d = stI.Mode * 9f;
                    self.NormalPostCap += d; self.ChargedPostCap += d; self.SkillPostCap += d;
                    self.CritDmg += stI.Mode * 6f;
                }
                if (rE > 0)
                {
                    if (stE.Stacks > 0) { self.NormalPostCap += stE.Stacks * 5f; self.RangedPostCap += stE.Stacks * 5f; self.Def += stE.Stacks * 3f; }
                    if (rE >= 2 && tick < stE.TimerB && stE.Mode >= 2)
                    {
                        int pairs = stE.Mode / 2;
                        self.CritRate += pairs * 7f;
                        self.SkillPostCap += pairs * 5f;
                    }
                    if (rE >= 3 && tick < stE.TimerC) { self.NormalPostCap += 48f; self.FinisherPostCap += 48f; self.CritDmg += 25f; }
                }
                if (rC > 0)
                {
                    if (stC.Stacks > 0 && tick < stC.TimerA)
                    {
                        partyAura.NormalPostCap += stC.Stacks * 4f;
                        partyAura.SkillPostCap += stC.Stacks * 4f;
                        partyAura.SbaGain += stC.Stacks * 8f;
                    }
                    if (rC >= 2 && tick < stC.TimerB) partyAura.SkillCap += 15f;
                    if (rC >= 3 && tick < stC.TimerC) partyDmgCut = CombineDamageCut(partyDmgCut, 0.30f);
                    if (rC >= 3 && tick < stC.TimerD) partyAura.SbaPostCap += 28f;
                }
                break;

            case HeroMasteryKit.Lancelot:
                if (rI > 0)
                {
                    if (stI.Stacks >= 5) self.FinisherPostCap += 38f;
                    if (rI >= 2 && tick < stI.TimerB) { self.SkillPostCap += 35f; self.SkillCap += 20f; }
                }
                if (rE > 0)
                {
                    if (stE.FlagA) self.AddCut(0.45f);
                    if (rE >= 2 && stE.Stacks > 0)
                    {
                        self.NormalPostCap += stE.Stacks * 6f;
                        self.FinisherPostCap += stE.Stacks * 6f;
                        self.CritRate += stE.Stacks * 5f;
                    }
                }
                if (rC > 0)
                {
                    if (stC.Stacks > 0) { self.SkillCdr += stC.Stacks * 4f; self.NormalPostCap += stC.Stacks * 3f; }
                    if (rC >= 3 && tick < stC.TimerB) { self.SkillCdr += 45f; self.SkillPostCap += 30f; }
                }
                break;

            case HeroMasteryKit.Vane:
                if (rI > 0)
                {
                    self.Def += 12f;
                    self.DefCeiling = Math.Max(self.DefCeiling, 80f);
                    if (stI.FlagA) self.AddCut(0.35f);
                    if (rI >= 2 && stI.Stacks > 0)
                    {
                        self.NormalPostCap += stI.Stacks * 7.5f;
                        self.FinisherPostCap += stI.Stacks * 7.5f;
                        self.SkillCap += stI.Stacks * 8f;
                    }
                    if (rI >= 3 && tick < stI.TimerB) self.SkillPostCap += 20f;
                }
                if (rE > 0)
                {
                    if (tick < stE.TimerA) { partyAura.Def += 12f; partyAura.NormalPostCap += 10f; partyAura.SkillPostCap += 10f; }
                    if (rE >= 2)
                    {
                        int mult = Math.Max(2, CountLivingParty(frame, partyCount));
                        self.SkillPostCap += 10f * mult;
                        self.FinisherPostCap += 10f * mult;
                        self.CritDmg += 7.5f * mult;
                    }
                    if (rE >= 3 && tick < stE.TimerB) { partyDmgCut = CombineDamageCut(partyDmgCut, 0.30f); partyAura.SkillCdr += 30f; }
                }
                if (rC > 0 && stC.Stacks > 0)
                {
                    self.NormalPostCap += stC.Stacks * 5f;
                    self.FinisherPostCap += stC.Stacks * 5f;
                    self.Def += stC.Stacks * 3f;
                    if (rC >= 2 && stC.Stacks >= 4) self.AddCut(0.25f);
                    if (rC >= 3 && stC.Stacks >= 8) self.FinisherPostCap += 45f;
                }
                break;

            case HeroMasteryKit.Percival:
                if (rI > 0)
                {
                    if (stI.FlagA && tick < stI.TimerA) { self.ChargedPostCap += 42f; self.CritRate += 30f; }
                    if (rI >= 2 && tick < stI.TimerB) { self.SkillPostCap += 30f; self.SkillCap += 25f; self.SkillCdr += 35f; }
                    if (rI >= 3 && tick < stI.TimerC) self.SbaPostCap += 25f;
                }
                if (rE > 0 && stE.Stacks > 0)
                {
                    // Capstone replacement rule: at 8 Cinder stacks T3, +110% replaces 10*Stacks!
                    if (rE >= 3 && stE.Stacks >= 8) self.SkillPostCap += 110f;
                    else self.SkillPostCap += stE.Stacks * 10f;
                    if (rE >= 2) self.SkillCap += stE.Stacks * 10f;
                }
                if (rC > 0)
                {
                    if (tick < stC.TimerA) { self.Def += 15f; self.AddCut(0.25f); }
                    if (rC >= 2 && stC.Stacks > 0)
                    {
                        self.ChargedPostCap += stC.Stacks * 6f;
                        self.SkillPostCap += stC.Stacks * 6f;
                        self.CritDmg += stC.Stacks * 5f;
                    }
                    if (rC >= 3 && tick < stC.TimerB) self.SbaGain += 30f;
                }
                break;

            case HeroMasteryKit.Siegfried:
                if (rI > 0)
                {
                    // Auto-Perfect Timing turns every combo input into a Just hit, including All-Just 5th & Final Execution.
                    self.AutoPerfectTiming = true;
                    if (stI.Stacks > 0)
                    {
                        self.NormalPostCap += stI.Stacks * 9f;
                        self.FinisherPostCap += stI.Stacks * 9f;
                        self.CritDmg += stI.Stacks * 6f;
                        if (rI >= 2) { self.NormalCap += stI.Stacks * 8f; self.Def += stI.Stacks * 4f; }
                        if (rI >= 3 && tick < stI.TimerB) { self.NormalPostCap += 50f; self.FinisherPostCap += 50f; self.CritRate += 40f; }
                    }
                }
                if (rE > 0)
                {
                    if (rE >= 3 && stE.Stacks > 0)
                    {
                        self.SkillPostCap += stE.Stacks * 22f;
                        self.SkillCap += stE.Stacks * 15f;
                        self.SkillCdr += stE.Stacks * 15f;
                    }
                    else if (stE.Stacks > 0)
                    {
                        self.SkillPostCap += 32f;
                        self.SkillCap += 20f;
                    }
                    if (rE >= 2 && tick < stE.TimerA) self.SkillCdr += 30f;
                }
                if (rC > 0)
                {
                    float missing = Math.Clamp((1f - HpFraction(member)) / 0.60f, 0f, 1f);
                    self.SkillPostCap += 35f * missing;
                    self.FinisherPostCap += 35f * missing;
                    self.Def += 20f * missing;
                    if (rC >= 2 && stC.Stacks > 0)
                    {
                        self.FinisherPostCap += stC.Stacks * 6f;
                        self.SkillPostCap += stC.Stacks * 6f;
                        self.CritDmg += stC.Stacks * 4f;
                    }
                    if (rC >= 3 && tick < stC.TimerA) self.AddCut(0.35f);
                    if (rC >= 3 && tick < stC.TimerB) self.SkillCdr += 40f;
                }
                break;

            case HeroMasteryKit.Charlotta:
                if (rI > 0)
                {
                    int lv = Math.Max(rI >= 3 ? 1 : 0, stI.Stacks);
                    if (lv > 0)
                    {
                        self.NormalPostCap += 22f;
                        self.NormalCap += 20f;
                        if (rI >= 2 && lv > 1)
                        {
                            self.NormalPostCap += (lv - 1) * 11f;
                            self.FinisherPostCap += (lv - 1) * 11f;
                            self.CritRate += (lv - 1) * 10f;
                        }
                    }
                }
                if (rE > 0)
                {
                    if (stE.Stacks > 0) { self.NormalPostCap += stE.Stacks * 7f; self.FinisherPostCap += stE.Stacks * 7f; self.Def += stE.Stacks * 4f; }
                    if (rE >= 2 && tick < stE.TimerB) self.AddCut(0.30f);
                    if (rE >= 3 && stE.Stacks >= 6) self.FinisherPostCap += 45f;
                    if (rE >= 3 && tick < stE.TimerC) self.CritDmg += 22f;
                }
                if (rC > 0)
                {
                    if (tick < stC.TimerC) { self.SkillCdr += 18f; self.SbaGain += 25f; }
                    if (rC >= 2 && stC.FlagA && tick < stC.TimerA) self.AddCut(0.45f);
                    if (rC >= 2 && tick < stC.TimerB) { self.NormalPostCap += 32f; self.SkillPostCap += 32f; self.CritRate += 25f; }
                    if (rC >= 3 && stC.FlagA && stC.Stacks > 0) self.SkillPostCap += stC.Stacks * 20f;
                }
                break;

            case HeroMasteryKit.Yodarha:
                if (rI > 0)
                {
                    if (stI.Stacks > 0)
                    {
                        self.NormalCap += stI.Stacks * 15f;
                        self.SkillCap += stI.Stacks * 15f;
                        // Capstone replacement rule: at 3 Mist Seals T2+, +60% replaces 10*3!
                        if (rI >= 2 && stI.Stacks >= 3) self.SkillPostCap += 60f;
                        else self.SkillPostCap += stI.Stacks * 10f;
                    }
                    if (rI >= 3 && stI.Counter > 0 && tick < stI.TimerB) self.FinisherPostCap += 50f;
                }
                if (rE > 0)
                {
                    bool stride = tick < stE.TimerA || (rE >= 3 && stE.FlagB);
                    if (stride)
                    {
                        self.SkillCdr += 28f;
                        self.NormalPostCap += 12.5f;
                        if (rE >= 2 && stE.FlagA) { self.CritRate += 30f; self.CritDmg += 20f; }
                    }
                    if (rE >= 3 && tick < stE.TimerB) { self.SkillCdr += 45f; self.SkillPostCap += 35f; }
                }
                if (rC > 0)
                {
                    if (tick < stC.TimerA) self.AddCut(0.35f);
                    if (rC >= 2 && stC.Stacks > 0)
                    {
                        float d = stC.Stacks * 7f;
                        self.NormalPostCap += d; self.SkillPostCap += d; self.SbaPostCap += d;
                        self.CritDmg += stC.Stacks * 4f;
                    }
                    if (rC >= 3 && stC.Stacks >= 6) self.SbaPostCap += 68f;
                }
                break;

            case HeroMasteryKit.Narmaya:
                if (rI > 0 && tick < stI.TimerA)
                {
                    bool harmony = rI >= 3 && stI.FlagA && tick < stI.TimerC;
                    if (stI.Mode == 1 || harmony) { self.ChargedPostCap += 28f; self.SkillPostCap += 28f; self.SkillCap += 20f; }
                    if (stI.Mode == 2 || harmony) { self.NormalPostCap += 22f; self.FinisherPostCap += 22f; self.CritRate += 25f; }
                    if (harmony) self.CritDmg += 15f;
                }
                if (rI >= 2 && tick < stI.TimerB) self.SkillCdr += 20f;
                if (rE > 0 && stE.Stacks > 0)
                {
                    self.SkillCap += stE.Stacks * 6f;
                    // Capstone replacement rule: at 6 Moths T2+, +75% replaces 6*6!
                    if (rE >= 2 && stE.Stacks >= 6) self.SkillPostCap += 75f;
                    else self.SkillPostCap += stE.Stacks * 6f;
                    if (rE >= 3 && stE.Stacks >= 6) self.SkillCdr += 35f;
                    if (rE >= 3 && tick < stE.TimerB) self.SkillPostCap += 42f;
                }
                if (rC > 0)
                {
                    if (tick < stC.TimerA)
                    {
                        self.Def += 15f;
                        self.CritRate += 20f;
                        if (stC.FlagA) self.AddCut(0.25f);
                        if (rC >= 2) self.CritDmg += 22f;
                    }
                    if (rC >= 3 && tick < stC.TimerB)
                    {
                        float bonus = stC.Stacks * 50f;
                        self.NormalPostCap += bonus;
                        self.SkillPostCap += bonus;
                        self.SbaPostCap += bonus;
                        self.SbaGain += 50f;
                    }
                }
                break;

            case HeroMasteryKit.Ghandagoza:
                if (rI > 0)
                {
                    // Auto-Perfect Timing turns every combo input into a Just hit to feed Inner Furnace effortlessly.
                    self.AutoPerfectTiming = true;
                    int rage = Math.Max(rI >= 2 ? 3 : 0, stI.Stacks);
                    if (rI >= 2) self.NormalCap += 20f;
                    // Capstone replacement rule: Titan Haymaker at 10 Furnace replaces 8*Stacks with +120%!
                    if (rI >= 3 && stI.FlagA) self.ChargedPostCap += 120f;
                    else self.ChargedPostCap += rage * 8f;
                }
                if (rE > 0)
                {
                    float hp = HpFraction(member);
                    if (hp < 0.80f)
                    {
                        float t = Math.Clamp((0.80f - hp) / 0.45f, 0f, 1f);
                        float bonus = 12.5f + 35.5f * t;
                        self.NormalPostCap += bonus; self.ChargedPostCap += bonus; self.SkillPostCap += bonus;
                    }
                    if (rE >= 2 && tick < stE.TimerA) { self.Def += 22f; self.DefCeiling = Math.Max(self.DefCeiling, 80f); self.AddCut(0.30f); }
                    if (rE >= 3 && tick < stE.TimerB) self.CritDmg += 22f;
                }
                if (rC > 0)
                {
                    if (tick < stC.TimerA && stC.Mode > 0) self.SkillCdr += stC.Mode * 10f;
                    if (rC >= 2) { self.SkillPostCap += 25f; self.SkillCap += 20f; if (tick < stC.TimerB) self.ChargedPostCap += 12.5f; }
                    if (rC >= 3 && tick < stC.TimerC) self.SbaGain += 40f;
                }
                break;

            case HeroMasteryKit.Zeta:
                if (rI > 0)
                {
                    if (stI.Stacks > 0) { self.NormalPostCap += stI.Stacks * 7f; self.FinisherPostCap += stI.Stacks * 7f; self.CritRate += stI.Stacks * 6f; }
                    if (rI >= 2 && tick < stI.TimerB) self.CritDmg += 18f;
                    if (rI >= 3 && stI.FlagA) { self.FinisherPostCap += 40f; self.NormalCap += 25f; }
                }
                if (rE > 0)
                {
                    if (stE.Stacks > 0) self.SkillCdr += stE.Stacks * 12f;
                    if (rE >= 2 && stE.FlagA) self.FinisherPostCap += 42f;
                    if (rE >= 3 && stE.FlagB) { self.SkillPostCap += 58f; self.SkillCap += 30f; }
                }
                if (rC > 0)
                {
                    if (tick < stC.TimerA) { self.CritDmg += 15f; self.FinisherPostCap += 12.5f; self.SkillPostCap += 12.5f; }
                    if (rC >= 2 && stC.Stacks > 0)
                    {
                        self.FinisherPostCap += stC.Stacks * 8f;
                        self.SkillPostCap += stC.Stacks * 8f;
                        self.Def += stC.Stacks * 4f;
                    }
                }
                break;

            case HeroMasteryKit.Vaseraga:
                if (rI > 0)
                {
                    if (tick < stI.TimerA) { self.NormalPostCap += 28f; self.ChargedPostCap += 28f; self.Def += 18f; self.DefCeiling = Math.Max(self.DefCeiling, 80f); }
                    if (rI >= 2 && stI.Stacks > 0) { self.ChargedPostCap += stI.Stacks * 3f; self.FinisherPostCap += stI.Stacks * 3f; self.NormalCap += stI.Stacks * 4f; }
                }
                if (rE > 0)
                {
                    if (stE.FlagA && tick < stE.TimerB) self.ChargedPostCap += 32f;
                    if (rE >= 2 && stE.Stacks > 0) { self.ChargedPostCap += stE.Stacks * 7.5f; self.SkillCdr += stE.Stacks * 12f; }
                }
                if (rC > 0)
                {
                    if (tick < stC.TimerA) self.AddCut(0.35f);
                    if (rC >= 2 && stC.Stacks > 0) { self.SkillPostCap += stC.Stacks * 7.5f; self.SkillCap += stC.Stacks * 8f; self.SkillCdr += stC.Stacks * 6f; }
                    if (rC >= 3 && tick < stC.TimerB) self.SbaPostCap += 32f;
                }
                break;

            case HeroMasteryKit.Cagliostro:
                if (rI > 0)
                {
                    if (stI.FlagA && tick < stI.TimerA) { self.ChargedPostCap += 38f; self.CritRate += 30f; }
                    if (rI >= 3 && tick < stI.TimerB) { self.ChargedPostCap += 42f; self.SkillPostCap += 42f; self.SkillCdr += 40f; }
                }
                if (rE > 0)
                {
                    if (tick < stE.TimerC) self.CritDmg += 18f;
                    if (rE >= 2 && stE.Stacks > 0) { self.ChargedPostCap += stE.Stacks * 18f; self.SkillCap += stE.Stacks * 12f; }
                    if (rE >= 3 && tick < stE.TimerB) self.SkillCdr += 35f;
                }
                if (rC >= 2) hasCagliostroPhantasmagoria = true;
                if (rC >= 3 && tick < stC.TimerA) partyAura.SkillCdr += 30f;
                break;

            case HeroMasteryKit.Id:
                if (rI > 0)
                {
                    int h = Math.Max(rI >= 2 ? 3 : 0, stI.Stacks);
                    if (h > 0)
                    {
                        float d = h * 6f;
                        self.NormalPostCap += d; self.FinisherPostCap += d; self.SkillPostCap += d;
                        if (rI >= 2) self.SkillCap += h * 6f;
                    }
                    if (rI >= 3 && tick < stI.TimerB) { self.NormalPostCap += 45f; self.FinisherPostCap += 45f; self.SkillPostCap += 45f; self.CritDmg += 20f; }
                }
                if (rE > 0 && tick < stE.TimerA)
                {
                    self.NormalPostCap += 32f; self.SkillPostCap += 32f; self.SkillCap += 25f;
                    if (rE >= 2 && tick < stE.TimerB) self.SkillCdr += 35f;
                    if (rE >= 3) self.SbaPostCap += 25f;
                }
                if (rC > 0)
                {
                    if (tick < stC.TimerA) { self.ChargedPostCap += 22f; self.SkillPostCap += 22f; self.CritRate += 20f; if (rC >= 2) self.AddCut(0.35f); }
                    if (rC >= 2 && tick < stC.TimerB) { self.SkillCdr += 45f; self.CritDmg += 28f; }
                }
                break;

            case HeroMasteryKit.Sandalphon:
                if (rI > 0)
                {
                    // Auto-Perfect Timing turns every combo input into a Just hit straight into Radiant Pinion Finishers.
                    self.AutoPerfectTiming = true;
                    if (tick < stI.TimerB || tick < stI.TimerC)
                        self.SkillCdr += tick < stI.TimerC ? 30f : 20f;
                    if (tick < stI.TimerA)
                    {
                        self.NormalPostCap += 30f; self.SkillPostCap += 30f;
                        if (rI >= 2) { self.SkillCap += 25f; self.CritRate += 30f; self.SbaGain += 45f; }
                    }
                }
                if (rE > 0 && stE.Stacks > 0)
                {
                    if (stE.Stacks >= 2) { self.NormalPostCap += 20f; self.SkillPostCap += 20f; }
                    if (stE.Stacks >= 3) self.CritDmg += 18f;
                    if (rE >= 2 && (tick < stI.TimerA || frame.SummonActive)) { partyAura.SkillPostCap += 10f; partyAura.CritRate += 15f; }
                    if (rE >= 3 && stE.Stacks >= 3) { partySummonBonus += 25f; self.SbaPostCap += 38f; }
                }
                if (rC > 0 && stC.Stacks > 0 && tick < stC.TimerA)
                {
                    // Capstone replacement rule: at Chime Lv.5 T3, +70% replaces +12.5%!
                    float chime = (rC >= 3 && stC.Stacks >= 5) ? 70f : 12.5f;
                    self.SkillPostCap += chime;
                    self.ChargedPostCap += chime;
                }
                break;

            case HeroMasteryKit.Seofon:
                if (rI > 0)
                {
                    if (stI.Stacks > 0) { self.FinisherPostCap += stI.Stacks * 11f; self.SkillPostCap += stI.Stacks * 11f; self.SbaGain += stI.Stacks * 15f; }
                    if (rI >= 2 && tick < stI.TimerB)
                    {
                        self.FinisherPostCap += 28f; self.SkillPostCap += 28f; self.SkillCap += 25f;
                        if (rI >= 3 && stI.Mode > 0)
                        {
                            float s = stI.Mode * 10f;
                            self.FinisherPostCap += s; self.SkillPostCap += s; self.SbaPostCap += s;
                        }
                    }
                }
                if (rE > 0)
                {
                    self.SkillPostCap += 20f;
                    if (rE >= 2 && tick < stE.TimerA) { self.SkillCap += 20f; self.AddCut(0.25f); self.CritRate += 25f; }
                    if (rE >= 3 && (tick < stE.TimerB || tick < stI.TimerB)) { self.SkillPostCap += 45f; self.SkillCdr += 40f; }
                }
                if (rC > 0)
                {
                    if (tick < stC.TimerA) self.AddCut(0.20f);
                    if (rC >= 2)
                    {
                        self.NormalCap += stC.Stacks * 10f; self.SkillCap += stC.Stacks * 10f;
                        self.NormalPostCap += stC.Counter * 9f; self.SkillPostCap += stC.Counter * 9f;
                    }
                    if (rC >= 3 && tick < stC.TimerB) { self.SkillCdr += 55f; self.SkillPostCap += 40f; partyAura.SbaPostCap += 50f; }
                }
                break;

            case HeroMasteryKit.Tweyen:
                if (rI > 0)
                {
                    self.TweyenMultilockExtraArrows = rI >= 3 ? 2 : 1;
                    if (stI.Stacks > 0) { self.ChargedPostCap += stI.Stacks * 6f; self.RangedPostCap += stI.Stacks * 6f; self.CritRate += stI.Stacks * 6f; }
                    if (rI >= 3 && tick < stI.TimerC) self.SkillCdr += 25f;
                }
                if (rE > 0)
                {
                    if (stE.Stacks > 0)
                    {
                        // Capstone replacement rule: at 8 Quiver T3, +90% replaces 10*8!
                        if (rE >= 3 && stE.Stacks >= 8) self.SkillPostCap += 90f;
                        else self.SkillPostCap += stE.Stacks * 10f;
                        if (rE >= 2) self.SkillCap += stE.Stacks * 8f;
                    }
                    if (rE >= 3 && tick < stE.TimerB) self.SkillCdr += 50f;
                }
                if (rC > 0)
                {
                    self.SkillCdr += 15f;
                    if (rC >= 2 && stC.Stacks > 0) { self.SkillPostCap += stC.Stacks * 9f; self.SbaPostCap += stC.Stacks * 9f; self.CritDmg += stC.Stacks * 6f; }
                    if (rC >= 2 && tick < stC.TimerB) self.SkillPostCap += 32f;
                    if (rC >= 3 && tick < stC.TimerC) { partyAura.Def += 15f; partyAura.CritRate += 25f; partyAura.NormalPostCap += 18f; partyAura.SkillPostCap += 18f; }
                    if (rC >= 3 && tick < stC.TimerD) partyDmgCut = CombineDamageCut(partyDmgCut, 0.30f);
                }
                break;

            case HeroMasteryKit.Gallanza:
                if (rI > 0)
                {
                    if (stI.Stacks > 0)
                    {
                        self.NormalPostCap += stI.Stacks * 3f;
                        self.FinisherPostCap += stI.Stacks * 3f;
                        self.CritRate += stI.Stacks * 3f;
                    }
                    if (rI >= 2 && tick < stI.TimerA) { self.NormalPostCap += 25f; self.SkillPostCap += 25f; self.CritDmg += 20f; }
                }
                if (rE > 0)
                {
                    if (tick < stE.TimerA) self.AddCut(0.25f);
                    if (stE.Stacks > 0)
                    {
                        self.NormalPostCap += stE.Stacks * 7.5f;
                        self.FinisherPostCap += stE.Stacks * 7.5f;
                        self.Def += stE.Stacks * 6f;
                    }
                    if (rE >= 2 && tick < stE.Mode) self.SkillCdr += 25f;
                    if (rE >= 3 && tick < stE.TimerD) { self.CritRate += 30f; self.NormalPostCap += 30f; self.SkillPostCap += 30f; self.SkillCap += 25f; }
                }
                if (rC > 0)
                {
                    if (stC.Stacks > 0)
                    {
                        // Capstone replacement rule: at 8 Encore T3, +105% replaces 8*8!
                        if (rC >= 3 && stC.Stacks >= 8) self.SkillPostCap += 105f;
                        else self.SkillPostCap += stC.Stacks * 8f;
                        if (rC >= 2) self.SkillCap += stC.Stacks * 7f;
                    }
                    if (rC >= 2 && tick < stC.TimerB) self.SkillCdr += 20f;
                }
                break;

            case HeroMasteryKit.Maglielle:
                if (rI > 0)
                {
                    if (tick < stI.TimerA)
                    {
                        self.RangedPostCap += 28f; self.FinisherPostCap += 28f; self.CritDmg += 15f;
                        if (rI >= 2 && stI.Stacks > 0) { self.FinisherPostCap += stI.Stacks * 10f; self.CritRate += stI.Stacks * 10f; }
                    }
                    if (rI >= 3 && tick < stI.TimerB) { partyAura.SkillPostCap += 22f; partyAura.SkillCap += 20f; partyAura.SbaGain += 25f; }
                }
                if (rE > 0)
                {
                    if (stE.Stacks > 0) { self.SkillPostCap += stE.Stacks * 10f; self.SkillCap += stE.Stacks * 10f; }
                    if (tick < stE.TimerC) self.SbaGain += 25f;
                    if (rE >= 3 && tick < stE.TimerB) self.SkillCdr += 38f;
                }
                if (rC > 0)
                {
                    self.Def += 12f;
                    if (stC.FlagA)
                    {
                        self.AddCut(0.35f);
                        if (rC >= 2) { self.RangedPostCap += 28f; self.SkillPostCap += 28f; self.FinisherPostCap += 28f; self.CritRate += 25f; }
                    }
                    if (rC >= 3 && tick < stC.TimerA) self.SkillCdr += 35f;
                }
                break;

            case HeroMasteryKit.Beatrix:
                if (rI > 0 && tick < stI.TimerA)
                {
                    self.NormalPostCap += 28f; self.FinisherPostCap += 28f; self.SkillCdr += 30f;
                    if (rI >= 2) { self.NormalCap += 30f; self.SkillCap += 30f; }
                    if (rI >= 3 && stI.Stacks > 0) self.CritDmg += stI.Stacks * 10f;
                }
                if (rE > 0)
                {
                    int hand = (tick / 60) % 3;
                    bool conv = rE >= 3 && tick < stE.TimerB;
                    if (hand == 0 || conv) { self.NormalPostCap += 28f; self.SkillPostCap += 28f; }
                    if (hand == 1 || conv) { self.Def += 20f; self.AddCut(0.25f); }
                    if (hand == 2 || conv) self.CritRate += 25f;
                    if (conv) self.FinisherPostCap += 40f;
                    if (rE >= 2 && tick < stE.TimerA)
                    {
                        if ((stE.Mode & 1) != 0) self.SbaPostCap += 30f;
                        if ((stE.Mode & 2) != 0) self.SkillCap += 25f;
                        if ((stE.Mode & 4) != 0) self.NormalPostCap += 22f;
                    }
                }
                if (rC > 0)
                {
                    float chainDmg = (rC >= 2 && tick < stC.TimerA) ? stC.Stacks switch { 1 => 18f, 2 => 38f, _ => 62f } : 18f;
                    self.SkillPostCap += chainDmg;
                    self.SkillCap += 18f;
                    if (rC >= 3 && tick < stC.TimerB) { self.SkillCdr += 45f; self.CritRate += 35f; }
                }
                break;

            case HeroMasteryKit.Eustace:
                if (rI > 0)
                {
                    if (tick < stI.TimerA) { self.RangedPostCap += 28f; self.ChargedPostCap += 28f; self.CritRate += 20f; }
                    if (rI >= 2 && stI.FlagA) self.AddCut(0.35f);
                    if (rI >= 3 && tick < stI.TimerB) self.CritDmg += 28f;
                }
                if (rE > 0)
                {
                    if (tick < stE.TimerA) self.SkillCdr += 25f;
                    if (rE >= 2 && tick < stE.TimerB) self.SkillCap += 25f;
                    if (rE >= 3 && tick < stE.TimerD) self.SkillCdr += 35f;
                }
                if (rC > 0)
                {
                    if (stC.FlagA) self.ChargedPostCap += 30f;
                    if (tick < stC.TimerC) self.NormalCap += 20f;
                    if (rC >= 2 && stC.Stacks > 0)
                    {
                        float d = stC.Stacks * 9f;
                        self.ChargedPostCap += d; self.RangedPostCap += d; self.SkillPostCap += d;
                        self.CritDmg += stC.Stacks * 4f;
                    }
                    if (rC >= 3 && tick < stC.TimerB) { self.CritRate += 40f; self.ChargedPostCap += 45f; self.RangedPostCap += 45f; }
                }
                break;

            case HeroMasteryKit.Fraux:
                if (rI > 0)
                {
                    if (tick < stI.TimerA)
                    {
                        if (stI.Mode == 1) { self.NormalPostCap += 22f; self.FinisherPostCap += 22f; }
                        else if (stI.Mode == 2) self.SkillPostCap += 22f;
                    }
                    if (rI >= 2 && tick < stI.TimerB) self.CritRate += 25f;
                    if (rI >= 3 && tick < stI.TimerC) self.SkillPostCap += 42f;
                }
                if (rE > 0)
                {
                    if (stE.Stacks > 0)
                    {
                        self.SkillPostCap += 32f; self.SkillCap += 20f;
                        if (rE >= 2) self.AddCut(0.38f);
                    }
                    if (rE >= 3 && tick < stE.TimerA) { partyAura.NormalPostCap += 12.5f; partyAura.SkillPostCap += 12.5f; partyAura.CritRate += 15f; }
                }
                if (rC > 0)
                {
                    if (HpFraction(member) <= 0.75f || tick < stC.TimerA) { self.SkillPostCap += 25f; self.SbaPostCap += 25f; self.Def += 15f; }
                    if (rC >= 2 && stC.FlagA) self.SkillPostCap += 75f;
                    if (rC >= 3 && tick < stC.TimerB) { self.CritDmg += 28f; self.SbaGain += 50f; self.SbaPostCap += 48f; }
                }
                break;

            case HeroMasteryKit.Fediel:
                if (rI > 0)
                {
                    if (stI.FlagA && tick < stI.TimerC) self.FinisherPostCap += 32f;
                    if (tick < stI.TimerB) self.NormalCap += 20f;
                    if (rI >= 2 && stI.Stacks > 0) { self.FinisherPostCap += stI.Stacks * 9f; self.CritRate += stI.Stacks * 6f; }
                }
                if (rE >= 2 && tick < stE.TimerB) self.SkillCdr += 30f;
                if (rC > 0)
                {
                    if (tick < stC.TimerC) { self.SkillPostCap += 18f; self.SkillCap += 20f; }
                    if (rC >= 2 && tick < stC.TimerA) { self.SkillPostCap += 32f; self.CritDmg += 20f; }
                    if (rC >= 3 && stC.Stacks > 0) { self.SkillCdr += stC.Stacks * 9f; self.SbaGain += stC.Stacks * 12f; }
                }
                break;

            case HeroMasteryKit.Skyfarer:
                if (rI > 0)
                {
                    if (tick < stI.TimerA) { self.NormalPostCap += 20f; self.SkillCap += 18f; }
                    if (stI.FlagA) self.SkillPostCap += 45f;
                    if (rI >= 2 && tick < stI.TimerB) self.SkillCdr += 30f;
                    if (rI >= 3 && stI.Stacks > 0) { self.SkillPostCap += stI.Stacks * 4f; self.CritDmg += stI.Stacks * 3f; }
                    if (rI >= 3 && tick < stI.TimerD) { self.SkillPostCap += 38f; self.CritRate += 30f; }
                }
                if (rE > 0)
                {
                    if (tick < stE.TimerA) self.SbaGain += 50f;
                    if (rE >= 2 && (frame.SummonActive || tick < stE.TimerB)) { self.SkillPostCap += 52f; self.SkillCap += 45f; self.SkillCdr += 45f; }
                    if (rE >= 3) self.SbaPostCap += 55f;
                }
                if (rC > 0)
                {
                    if (tick < stC.TimerA) self.AddCut(0.30f);
                    if (rC >= 2 && stC.FlagA) self.SkillPostCap += 72f;
                    if (rC >= 2 && tick < stC.TimerB) self.SkillCdr += 45f;
                    if (rC >= 3 && stC.Stacks > 0) { self.SkillPostCap += stC.Stacks * 10f; self.SbaPostCap += stC.Stacks * 10f; self.Def += stC.Stacks * 6f; }
                }
                break;
        }
    }

    // ---- Per-Hero Native Relink Player Status Effects (Universal Generic Buffs ONLY — ZERO native mspl* overrides) ----

    private static void EvaluateHeroNativeStatuses(
        GameFrame frame,
        int slot,
        int partyCount,
        in PartyMemberInfo member,
        HeroMasteryKit kit,
        MemberSlotData data,
        int tick,
        ref NativeStatusIntent self,
        ref NativeStatusIntent party)
    {
        int rI = data.Ranks[0], rE = data.Ranks[1], rC = data.Ranks[2];
        var stI = data.Styles[0];
        var stE = data.Styles[1];
        var stC = data.Styles[2];

        float Rem(int expires) => expires > tick
            ? Math.Clamp((expires - tick) / (float)RunDirector.TicksPerSecond, 3.5f, 15.0f)
            : 0f;
        const float Rolling = 4.5f;

        switch (kit)
        {
            case HeroMasteryKit.Captain:
                if (rI >= 3 && tick < stI.TimerB) self.SetDamageCap(0.25f, Rem(stI.TimerB));
                if (rE >= 2 && tick < stE.TimerB)
                {
                    float rem = Rem(stE.TimerB);
                    party.SetCritRate(0.20f, rem);
                    party.SetSkillDmg(0.125f, rem);
                }
                if (rC > 0)
                {
                    if (tick < stC.TimerA) self.SetDmgCut(0.25f, Rem(stC.TimerA));
                    if (rC >= 2 && tick < stC.TimerC) party.SetDef(0.10f, Rem(stC.TimerC));
                    if (rC >= 3 && stC.FlagA) self.SetSkillDmg(0.55f, Rolling);
                }
                break;

            case HeroMasteryKit.Katalina:
                if (rI > 0 && tick < stI.TimerA)
                {
                    float rem = Rem(stI.TimerA);
                    self.SetSkillDmg(0.28f, rem);
                    self.SetDamageCap(0.25f, rem);
                }
                if (rE >= 3 && tick < stE.TimerB)
                    self.SetCritRate(0.25f, Rem(stE.TimerB));
                if (rC > 0 && tick < stC.TimerA)
                    party.SetDmgCut(0.18f, Rem(stC.TimerA));
                break;

            case HeroMasteryKit.Rackam:
                if (rI > 0 && stI.Counter >= 50)
                    self.SetCritRate(0.25f, Rolling);
                if (rE >= 2 && tick < stE.TimerB)
                    self.SetDamageCap(0.25f, Rem(stE.TimerB));
                if (rC >= 3)
                {
                    if (stC.FlagA) self.SetDmgCut(0.50f, Rolling);
                    if (stC.FlagB) self.SetSkillDmg(0.65f, Rolling);
                }
                break;

            case HeroMasteryKit.Io:
                if (rE > 0 && tick < stE.TimerA)
                {
                    float rem = Rem(stE.TimerA);
                    self.SetSkillDmg(0.18f, rem);
                    self.SetDamageCap(0.15f, rem);
                }
                if (rC >= 2 && tick < stC.TimerB && stC.Counter > 0)
                    self.SetSkillDmg(0.15f * Math.Min(7, stC.Counter), Rem(stC.TimerB));
                if (rC >= 3 && tick < stC.TimerC)
                    self.SetAmplify(0.25f, Rem(stC.TimerC));
                break;

            case HeroMasteryKit.Eugen:
                if (rE >= 3 && tick < stE.TimerC) self.SetCritRate(0.20f, Rem(stE.TimerC));
                if (rC >= 2 && tick < stC.TimerA) self.SetSkillDmg(0.20f, Rem(stC.TimerA));
                if (rC >= 3 && tick < stC.TimerB) self.SetCritRate(0.35f, Rem(stC.TimerB));
                break;

            case HeroMasteryKit.Rosetta:
                if (rE >= 3 && stE.Stacks >= 3 && tick < stE.TimerA)
                {
                    float rem = Rem(stE.TimerA);
                    party.SetCritRate(0.20f, rem);
                    party.SetDmgCut(0.15f, rem);
                }
                if (rC >= 3 && tick < stC.TimerB)
                {
                    self.SetDmgCut(0.30f, Rem(stC.TimerB));
                    self.SetSkillDmg(0.38f, Rem(stC.TimerB));
                }
                break;

            case HeroMasteryKit.Ferry:
                if (rC >= 3 && tick < stC.TimerC)
                    party.SetDmgCut(0.30f, Rem(stC.TimerC));
                break;

            case HeroMasteryKit.Lancelot:
                if (rE > 0 && stE.FlagA)
                {
                    self.SetDmgCut(0.45f, Rolling);
                    self.SetMirrorImage(8.0f);
                }
                if (rC >= 3 && tick < stC.TimerB)
                    self.SetSkillDmg(0.30f, Rem(stC.TimerB));
                break;

            case HeroMasteryKit.Vane:
                if (rI > 0)
                {
                    self.SetDef(0.12f, Rolling);
                    if (stI.FlagA) { self.SetDmgCut(0.35f, Rolling); self.SetBarrier(0.18f); }
                }
                if (rE > 0)
                {
                    if (tick < stE.TimerA) { party.SetDef(0.12f, Rem(stE.TimerA)); party.SetAttack(0.10f, Rem(stE.TimerA)); }
                    if (rE >= 3 && tick < stE.TimerB) party.SetDmgCut(0.30f, Rem(stE.TimerB));
                }
                if (rC >= 2 && stC.Stacks >= 4)
                    self.SetDmgCut(0.25f, Rolling);
                break;

            case HeroMasteryKit.Percival:
                if (rI >= 2 && tick < stI.TimerB)
                {
                    float rem = Rem(stI.TimerB);
                    self.SetSkillDmg(0.30f, rem);
                    self.SetDamageCap(0.25f, rem);
                }
                if (rC > 0 && tick < stC.TimerA)
                {
                    float rem = Rem(stC.TimerA);
                    self.SetDef(0.15f, rem);
                    self.SetDmgCut(0.25f, rem);
                }
                break;

            case HeroMasteryKit.Siegfried:
                if (rC >= 3 && tick < stC.TimerA)
                    self.SetDmgCut(0.35f, Rem(stC.TimerA));
                break;

            case HeroMasteryKit.Charlotta:
                if (rE >= 2 && tick < stE.TimerB)
                    self.SetDmgCut(0.30f, Rem(stE.TimerB));
                if (rC >= 2 && stC.FlagA && tick < stC.TimerA)
                    self.SetDmgCut(0.45f, Rem(stC.TimerA));
                break;

            case HeroMasteryKit.Yodarha:
                if (rC > 0 && tick < stC.TimerA)
                    self.SetDmgCut(0.35f, Rem(stC.TimerA));
                break;

            case HeroMasteryKit.Narmaya:
                if (rC > 0 && tick < stC.TimerA)
                {
                    float rem = Rem(stC.TimerA);
                    self.SetDef(0.15f, rem);
                    self.SetCritRate(0.20f, rem);
                    if (stC.FlagA) self.SetDmgCut(0.25f, rem);
                }
                break;

            case HeroMasteryKit.Ghandagoza:
                if (rE >= 2 && tick < stE.TimerA)
                {
                    float rem = Rem(stE.TimerA);
                    self.SetDef(0.22f, rem);
                    self.SetDmgCut(0.30f, rem);
                }
                if (rC >= 2)
                {
                    self.SetSkillDmg(0.25f, Rolling);
                    self.SetDamageCap(0.20f, Rolling);
                }
                break;

            case HeroMasteryKit.Vaseraga:
                if (rI > 0 && tick < stI.TimerA)
                    self.SetDef(0.18f, Rem(stI.TimerA));
                if (rC > 0 && tick < stC.TimerA)
                    self.SetDmgCut(0.35f, Rem(stC.TimerA));
                break;

            case HeroMasteryKit.Cagliostro:
                if (rI > 0)
                {
                    if (stI.FlagA && tick < stI.TimerA) self.SetCritRate(0.30f, Rem(stI.TimerA));
                    if (rI >= 3 && tick < stI.TimerB) self.SetSkillDmg(0.42f, Rem(stI.TimerB));
                }
                break;

            case HeroMasteryKit.Id:
                if (rC > 0 && tick < stC.TimerA)
                {
                    float rem = Rem(stC.TimerA);
                    self.SetCritRate(0.20f, rem);
                    if (rC >= 2) self.SetDmgCut(0.35f, rem);
                }
                break;

            case HeroMasteryKit.Sandalphon:
                if (rE >= 2 && stE.Stacks > 0 && (tick < stI.TimerA || frame.SummonActive))
                {
                    party.SetSkillDmg(0.10f, Rolling);
                    party.SetCritRate(0.15f, Rolling);
                }
                break;

            case HeroMasteryKit.Seofon:
                if (rI >= 2 && tick < stI.TimerB)
                {
                    float rem = Rem(stI.TimerB);
                    self.SetSkillDmg(0.28f, rem);
                    self.SetDamageCap(0.25f, rem);
                }
                if (rE >= 2 && tick < stE.TimerA)
                {
                    float rem = Rem(stE.TimerA);
                    self.SetDamageCap(0.20f, rem);
                    self.SetDmgCut(0.25f, rem);
                    self.SetCritRate(0.25f, rem);
                }
                if (rC > 0)
                {
                    if (tick < stC.TimerA) self.SetDmgCut(0.20f, Rem(stC.TimerA));
                    if (rC >= 3 && tick < stC.TimerB) party.SetAmplify(0.25f, Rem(stC.TimerB));
                }
                break;

            case HeroMasteryKit.Tweyen:
                if (rC >= 3)
                {
                    if (tick < stC.TimerC)
                    {
                        float rem = Rem(stC.TimerC);
                        party.SetDef(0.15f, rem);
                        party.SetCritRate(0.25f, rem);
                        party.SetAttack(0.18f, rem);
                    }
                    if (tick < stC.TimerD) party.SetDmgCut(0.30f, Rem(stC.TimerD));
                }
                break;

            case HeroMasteryKit.Gallanza:
                if (rE > 0 && tick < stE.TimerA)
                    self.SetDmgCut(0.25f, Rem(stE.TimerA));
                if (rE >= 3 && tick < stE.TimerB)
                {
                    float rem = Rem(stE.TimerB);
                    self.SetCritRate(0.30f, rem);
                    self.SetDamageCap(0.25f, rem);
                }
                break;

            case HeroMasteryKit.Maglielle:
                if (rI >= 3 && tick < stI.TimerB)
                {
                    float rem = Rem(stI.TimerB);
                    party.SetSkillDmg(0.22f, rem);
                    party.SetDamageCap(0.20f, rem);
                }
                if (rC > 0)
                {
                    self.SetDef(0.12f, Rolling);
                    if (stC.FlagA)
                    {
                        self.SetDmgCut(0.35f, Rolling);
                        self.SetBarrier(0.16f);
                        if (rC >= 2) self.SetCritRate(0.25f, Rolling);
                    }
                }
                break;

            case HeroMasteryKit.Beatrix:
                if (rE > 0)
                {
                    int hand = (tick / 60) % 3;
                    bool conv = rE >= 3 && tick < stE.TimerB;
                    if (hand == 1 || conv) { self.SetDef(0.20f, Rolling); self.SetDmgCut(0.25f, Rolling); }
                    if (hand == 2 || conv) self.SetCritRate(0.25f, Rolling);
                }
                if (rC >= 3 && tick < stC.TimerB)
                    self.SetCritRate(0.35f, Rem(stC.TimerB));
                break;

            case HeroMasteryKit.Eustace:
                if (rI > 0)
                {
                    if (tick < stI.TimerA) self.SetCritRate(0.20f, Rem(stI.TimerA));
                    if (rI >= 2 && stI.FlagA) self.SetDmgCut(0.35f, Rolling);
                }
                if (rC >= 3 && tick < stC.TimerB)
                    self.SetCritRate(0.40f, Rem(stC.TimerB));
                break;

            case HeroMasteryKit.Fraux:
                if (rE > 0)
                {
                    if (rE >= 2 && stE.Stacks > 0) self.SetDmgCut(0.38f, Rolling);
                    if (rE >= 3 && tick < stE.TimerA)
                    {
                        float rem = Rem(stE.TimerA);
                        party.SetAttack(0.125f, rem);
                        party.SetCritRate(0.15f, rem);
                    }
                }
                if (rC > 0)
                {
                    if (HpFraction(member) <= 0.75f || tick < stC.TimerA) self.SetDef(0.15f, Rolling);
                    if (rC >= 2 && stC.FlagA) self.SetSkillDmg(0.75f, Rolling);
                }
                break;

            case HeroMasteryKit.Fediel:
                if (rC > 0 && tick < stC.TimerC)
                {
                    float rem = Rem(stC.TimerC);
                    self.SetSkillDmg(0.18f, rem);
                    self.SetDamageCap(0.20f, rem);
                }
                break;

            case HeroMasteryKit.Skyfarer:
                if (rI > 0)
                {
                    if (tick < stI.TimerA) { self.SetAttack(0.20f, Rem(stI.TimerA)); self.SetDamageCap(0.18f, Rem(stI.TimerA)); }
                    if (rI >= 3 && tick < stI.TimerD) self.SetCritRate(0.30f, Rem(stI.TimerD));
                }
                if (rE >= 2 && (frame.SummonActive || tick < stE.TimerB))
                {
                    float rem = tick < stE.TimerB ? Rem(stE.TimerB) : Rolling;
                    self.SetSkillDmg(0.52f, rem);
                    self.SetDamageCap(0.45f, rem);
                    if (rE >= 3) self.SetAmplify(0.30f, rem);
                }
                if (rC > 0 && tick < stC.TimerA)
                    self.SetDmgCut(0.30f, Rem(stC.TimerA));
                break;
        }
    }

    // ---- Custom Mastery HUD Status Badges (Unique Coexisting Stacks & Party Auras — Never Collides with Native mspl*) ----

    public CustomMasteryStatusView[] BuildCustomMasteryStatuses(GameFrame frame, int tick)
    {
        int partyCount = Math.Clamp(Math.Max(frame.PartyCount, frame.PartyMembers?.Length ?? 1), 1, MaxPartyMembers);
        var list = new List<CustomMasteryStatusView>(8);

        float Rem(int expires) => tick > 0 && expires > tick
            ? (expires - tick) / (float)RunDirector.TicksPerSecond
            : 0f;

        void Add(string name, string shortLabel, string sprite, int stacks, int maxStacks, float rem, float maxDur, int tone, bool isPartyAura = false)
        {
            if (list.Count >= 6) return;
            for (int i = 0; i < list.Count; i++)
                if (string.Equals(list[i].Name, name, StringComparison.Ordinal))
                    return;
            list.Add(new CustomMasteryStatusView(name, shortLabel, sprite, stacks, maxStacks, MathF.Max(0f, rem), MathF.Max(0f, maxDur), tone, isPartyAura));
        }

        // 1) Controlled hero (slot 0) bespoke custom Mastery stacks & active states.
        if (partyCount > 0)
        {
            var leader = ResolveMemberInfo(frame, 0);
            var kit = SkillMasteryCatalog.ResolveKit(leader.HeroObjectId);
            var hero = SkillMasteryCatalog.GetHero(kit);
            var data = _slots[0];
            int rI = data.Ranks[0], rE = data.Ranks[1], rC = data.Ranks[2];
            var stI = data.Styles[0];
            var stE = data.Styles[1];
            var stC = data.Styles[2];
            string spI = hero.Insight.SkillSprite;
            string spE = hero.Essence.SkillSprite;
            string spC = hero.Crux.SkillSprite;

            switch (kit)
            {
                case HeroMasteryKit.Captain:
                    if (rI > 0)
                    {
                        if (rI >= 3 && tick < stI.TimerB) Add("Skyline Surge", "SURGE", spI, 0, 0, Rem(stI.TimerB), 6f, 1);
                        if (stI.Stacks > 0) Add("Skycrest", "CREST", spI, stI.Stacks, 4, Rem(stI.TimerA), 10f, 0);
                    }
                    if (rE > 0 && stE.Stacks > 0) Add("Medicae", "MED", spE, stE.Stacks, rE >= 3 ? 5 : 3, Rem(stE.TimerA), 12f, 4);
                    if (rC > 0)
                    {
                        if (stC.Stacks > 0) Add("Oathguard", "OATH", spC, stC.Stacks, rC >= 2 ? 8 : 5, 0f, 0f, 1);
                        if (rC >= 3 && stC.FlagA) Add("Oathbreaker", "PRIMED", spC, 0, 0, 0f, 0f, 2);
                    }
                    break;

                case HeroMasteryKit.Katalina:
                    if (rI > 0)
                    {
                        if (tick < stI.TimerA) Add("Frostbound Vow", "VOW", spI, 0, 0, Rem(stI.TimerA), 10f, 5);
                        if (rI >= 3 && tick < stI.TimerA && stI.Stacks > 0) Add("Twinbrand", "TWIN", spI, stI.Stacks, 5, Rem(stI.TimerA), 10f, 0);
                    }
                    if (rE >= 2 && stE.Stacks > 0 && tick < stE.TimerA) Add("Frost Sigils", "SIGIL", spE, stE.Stacks, 3, Rem(stE.TimerA), 8f, 5);
                    if (rE >= 3 && tick < stE.TimerB) Add("Covenant Crest", "CREST", spE, 0, 0, Rem(stE.TimerB), 6f, 1);
                    break;

                case HeroMasteryKit.Rackam:
                    if (rI > 0)
                    {
                        if (stI.FlagA) Add("Overpressure", "PRIMED", spI, 0, 0, 0f, 0f, 2);
                        else if (stI.Counter >= 20) Add("Chamber Heat", "HEAT", spI, stI.Counter, 100, 0f, 0f, 1);
                    }
                    if (rE > 0)
                    {
                        if (rE >= 3 && tick < stE.TimerC) Add("Redline", "REDLINE", spE, 0, 0, Rem(stE.TimerC), 6f, 2);
                        if (stE.Stacks > 0) Add("Salvo Heat", "SALVO", spE, stE.Stacks, 10, Rem(stE.TimerA), 6f, 1);
                    }
                    if (rC > 0)
                    {
                        if (HpFraction(leader) <= 0.65f) Add("Under Fire", "GRIT", spC, 0, 0, 0f, 0f, 2);
                        if (rC >= 3 && stC.FlagA) Add("Powder Ward", "WARD", spC, 0, 0, 0f, 0f, 1);
                    }
                    break;

                case HeroMasteryKit.Io:
                    if (rI > 0)
                    {
                        if (stI.FlagA) Add("Astral Leyline", "LEYLINE", spI, 0, 0, 0f, 0f, 0);
                        if (rI >= 2 && stI.Stacks > 0) Add("Starlight", "STAR", spI, stI.Stacks, 4, Rem(stI.TimerA), 14f, 1);
                    }
                    if (rE > 0 && tick < stE.TimerA)
                        Add(stE.Mode switch { 0 => "Tri-Cycle: Frost", 1 => "Tri-Cycle: Flame", _ => "Tri-Cycle: Storm" }, "CYCLE", spE, 0, 0, Rem(stE.TimerA), 10f, stE.Mode == 0 ? 5 : stE.Mode == 1 ? 2 : 0);
                    if (rC > 0)
                    {
                        if (rC >= 2 && tick < stC.TimerB && stC.Counter > 0) Add("Crescendo", "CRESC", spC, Math.Min(7, stC.Counter), 7, Rem(stC.TimerB), 5f, 1);
                        else if (stC.Stacks > 0) Add("Choir Orbs", "ORBS", spC, stC.Stacks, 4, 0f, 0f, 3);
                    }
                    break;

                case HeroMasteryKit.Eugen:
                    if (rI > 0 && stI.Stacks > 0) Add("Sightline", "LOCK", spI, stI.Stacks, 3, Rem(stI.TimerA), 10f, 1);
                    if (rE > 0)
                    {
                        if (stE.Stacks > 0) Add("Sapper Charges", "CHARGE", spE, stE.Stacks, 3, Rem(stE.TimerA), 10f, 2);
                        if (rE >= 2 && tick < stE.TimerB) Add("Blast Shock", "SHOCK", spE, 0, 0, Rem(stE.TimerB), 6f, 1);
                    }
                    if (rC > 0 && tick < stC.TimerA) Add("Caustic Haze", "HAZE", spC, 0, 0, Rem(stC.TimerA), 4f, 4);
                    break;

                case HeroMasteryKit.Rosetta:
                    if (rI > 0)
                    {
                        if (stI.Stacks > 0) Add("Briar Tier", "BRIAR", spI, stI.Stacks, 4, Rem(stI.TimerA), 12f, 3);
                        if (rI >= 2 && tick < stI.TimerB) Add("Nightshade Waltz", "WALTZ", spI, 0, 0, Rem(stI.TimerB), 6f, 3);
                    }
                    if (rC > 0)
                    {
                        if (stC.Stacks > 0) Add("Bramble", "BRAMBLE", spC, stC.Stacks, 6, Rem(stC.TimerA), 10f, 4);
                        if (rC >= 3 && tick < stC.TimerB) Add("Thorn Empress", "EMPRESS", spC, 0, 0, Rem(stC.TimerB), 8f, 3);
                    }
                    break;

                case HeroMasteryKit.Ferry:
                    if (rI > 0)
                    {
                        if (stI.Stacks > 0) Add("Choir Wisps", "WISPS", spI, stI.Stacks, 3, Rem(stI.TimerA), 12f, 0);
                        if (rI >= 3 && stI.Counter > 0) Add("Wisp Chorus", "CHORUS", spI, stI.Counter, 5, 0f, 0f, 1);
                    }
                    if (rE > 0)
                    {
                        if (rE >= 3 && tick < stE.TimerC) Add("Ghostly Tempo", "TEMPO", spE, 0, 0, Rem(stE.TimerC), 6f, 3);
                        if (stE.Stacks > 0) Add("Lash Tempo", "LASH", spE, stE.Stacks, 9, Rem(stE.TimerA), 8f, 0);
                        if (rE >= 2 && tick < stE.TimerB && stE.Mode >= 2) Add("Soulbound", "SOUL", spE, Math.Clamp(stE.Mode / 2, 1, 4), 4, Rem(stE.TimerB), 8f, 1);
                    }
                    break;

                case HeroMasteryKit.Lancelot:
                    if (rI > 0)
                    {
                        if (stI.Stacks > 0) Add("Rime Edge", "RIME", spI, stI.Stacks, 5, Rem(stI.TimerA), 5f, 5);
                        if (rI >= 2 && tick < stI.TimerB) Add("Twin Frost", "FROST", spI, 0, 0, Rem(stI.TimerB), 6f, 0);
                    }
                    if (rE > 0)
                    {
                        if (stE.FlagA) Add("Mirage Step", "MIRAGE", spE, 0, 0, 0f, 0f, 5);
                        if (rE >= 2 && stE.Stacks > 0) Add("Blade Poise", "POISE", spE, stE.Stacks, 6, 0f, 0f, 0);
                    }
                    if (rC > 0)
                    {
                        if (rC >= 3 && tick < stC.TimerB) Add("Cryo Surge", "CRYO", spC, 0, 0, Rem(stC.TimerB), 4f, 5);
                        else if (stC.Stacks > 0) Add("Frost Tempo", "TEMPO", spC, stC.Stacks, 8, Rem(stC.TimerA), 7f, 0);
                    }
                    break;

                case HeroMasteryKit.Vane:
                    if (rI > 0)
                    {
                        if (stI.FlagA) Add("Bastion Ward", "WARD", spI, 0, 0, 0f, 0f, 0);
                        if (rI >= 2 && stI.Stacks > 0) Add("Stalwart", "STALW", spI, stI.Stacks, 6, Rem(stI.TimerA), 14f, 1);
                    }
                    if (rE >= 2) Add("Fellowship", "ALLY", spE, Math.Max(2, CountLivingParty(frame, partyCount)), 4, 0f, 0f, 4);
                    if (rC > 0 && stC.Stacks > 0) Add("Iron Grit", "GRIT", spC, stC.Stacks, 8, 0f, 0f, 1);
                    break;

                case HeroMasteryKit.Percival:
                    if (rI > 0)
                    {
                        if (stI.FlagA && tick < stI.TimerA) Add("Tempered Blade", "TEMPER", spI, 0, 0, Rem(stI.TimerA), 8f, 2);
                        if (rI >= 2 && tick < stI.TimerB) Add("Crown Ignition", "CROWN", spI, 0, 0, Rem(stI.TimerB), 6f, 1);
                    }
                    if (rE > 0 && stE.Stacks > 0) Add("Cinder", "CINDER", spE, stE.Stacks, rE >= 2 ? 8 : 5, Rem(stE.TimerA), 12f, 2);
                    if (rC > 0)
                    {
                        if (tick < stC.TimerA) Add("Ember Mail", "MAIL", spC, 0, 0, Rem(stC.TimerA), 4f, 2);
                        if (rC >= 2 && stC.Stacks > 0) Add("Pyre Crest", "PYRE", spC, stC.Stacks, 6, 0f, 0f, 1);
                    }
                    break;

                case HeroMasteryKit.Siegfried:
                    if (rI > 0)
                    {
                        if (rI >= 3 && tick < stI.TimerB) Add("Perfect Exec", "EXEC", spI, 0, 0, Rem(stI.TimerB), 6f, 2);
                        if (stI.Stacks > 0) Add("Wyrmbeat", "BEAT", spI, stI.Stacks, rI >= 2 ? 7 : 5, rI >= 2 ? 0f : Rem(stI.TimerA), 12f, 1);
                    }
                    if (rE > 0 && stE.Stacks > 0) Add("Obsidian Edge", "EDGE", spE, stE.Stacks, rE >= 3 ? 3 : 1, 0f, 0f, 3);
                    if (rC > 0)
                    {
                        if (rC >= 2 && stC.Stacks > 0) Add("Bloodsworn", "VOW", spC, stC.Stacks, 6, 0f, 0f, 2);
                        if (rC >= 3 && tick < stC.TimerA) Add("Ebon Stance", "STANCE", spC, 0, 0, Rem(stC.TimerA), 4f, 3);
                    }
                    break;

                case HeroMasteryKit.Charlotta:
                    if (rI > 0)
                    {
                        int lv = Math.Max(rI >= 3 ? 1 : 0, stI.Stacks);
                        if (lv > 0) Add("Crown Rank", "CROWN", spI, lv, 4, Rem(stI.TimerA), 8f, 1);
                    }
                    if (rE > 0 && stE.Stacks > 0) Add("Gallop", "GALLOP", spE, stE.Stacks, 6, Rem(stE.TimerA), 10f, 0);
                    if (rC >= 2)
                    {
                        if (stC.FlagA && tick < stC.TimerA) Add("Knight's Aegis", "AEGIS", spC, 0, 0, Rem(stC.TimerA), 4f, 1);
                        else if (tick < stC.TimerB) Add("Valor Peak", "VALOR", spC, 0, 0, Rem(stC.TimerB), 6f, 1);
                    }
                    break;

                case HeroMasteryKit.Yodarha:
                    if (rI > 0)
                    {
                        if (stI.Stacks > 0) Add("Mist Seals", "SEALS", spI, stI.Stacks, 3, Rem(stI.TimerA), 12f, 0);
                        if (rI >= 3 && tick < stI.TimerB && stI.Counter > 0) Add("Mirage Echo", "ECHO", spI, stI.Counter, 2, Rem(stI.TimerB), 5f, 1);
                    }
                    if (rE > 0 && (tick < stE.TimerA || (rE >= 3 && stE.FlagB)))
                        Add("Gale Stride", "STRIDE", spE, 0, 0, tick < stE.TimerA ? Rem(stE.TimerA) : 0f, 6f, 4);
                    if (rC >= 2 && stC.Stacks > 0) Add("Retort", "RETORT", spC, stC.Stacks, 6, 0f, 0f, 1);
                    break;

                case HeroMasteryKit.Narmaya:
                    if (rI > 0 && tick < stI.TimerA)
                    {
                        if (rI >= 3 && stI.FlagA && tick < stI.TimerC) Add("Twin Blossom", "TWIN", spI, 0, 0, Rem(stI.TimerC), 6f, 3);
                        else if (stI.Mode == 1) Add("Moonbloom", "MOON", spI, 0, 0, Rem(stI.TimerA), 8f, 3);
                        else if (stI.Mode == 2) Add("Windpetal", "PETAL", spI, 0, 0, Rem(stI.TimerA), 8f, 0);
                    }
                    if (rE > 0)
                    {
                        if (rE >= 3 && tick < stE.TimerB) Add("Prism Bloom", "PRISM", spE, 0, 0, Rem(stE.TimerB), 7f, 1);
                        if (stE.Stacks > 0) Add("Blossom Moths", "MOTHS", spE, stE.Stacks, 6, Rem(stE.TimerA), 12f, 3);
                    }
                    if (rC > 0 && tick < stC.TimerA) Add("Moonlit Veil", "VEIL", spC, 0, 0, Rem(stC.TimerA), 6f, 5);
                    if (rC >= 3 && tick < stC.TimerB) Add("Blossom Counter", "BLOSSOM", spC, stC.Stacks, 2, Rem(stC.TimerB), 6f, 3);
                    break;

                case HeroMasteryKit.Ghandagoza:
                    if (rI > 0)
                    {
                        if (rI >= 3 && stI.FlagA) Add("Titan Haymaker", "TITAN", spI, 10, 10, 0f, 0f, 2);
                        else if (stI.Stacks > 0) Add("Inner Furnace", "FURN", spI, stI.Stacks, 10, Rem(stI.TimerA), 14f, 2);
                    }
                    if (rE > 0)
                    {
                        if (HpFraction(leader) < 0.80f) Add("Brawler's Grit", "GRIT", spE, 0, 0, 0f, 0f, 2);
                        if (rE >= 2 && tick < stE.TimerA) Add("Iron Guard", "GUARD", spE, 0, 0, Rem(stE.TimerA), 6f, 1);
                    }
                    if (rC > 0 && tick < stC.TimerA && stC.Mode > 0) Add("Ki Flow", "KI", spC, stC.Mode, 4, Rem(stC.TimerA), 6f, 1);
                    break;

                case HeroMasteryKit.Zeta:
                    if (rI > 0)
                    {
                        if (rI >= 3 && stI.FlagA) Add("Apex Dive", "APEX", spI, 5, 5, 0f, 0f, 2);
                        else if (stI.Stacks > 0) Add("Skyward Spiral", "SPIRAL", spI, stI.Stacks, 5, Rem(stI.TimerA), 2f, 2);
                    }
                    if (rE > 0)
                    {
                        if (rE >= 3 && stE.FlagB) Add("Flare Apex", "FLARE", spE, 0, 0, 0f, 0f, 1);
                        else if (stE.Stacks > 0) Add("Lance Cadence", "LANCE", spE, stE.Stacks, 3, Rem(stE.TimerA), 6f, 2);
                    }
                    if (rC > 0)
                    {
                        if (tick < stC.TimerA) Add("Valkyrie Brand", "BRAND", spC, 0, 0, Rem(stC.TimerA), 10f, 2);
                        if (rC >= 2 && stC.Stacks > 0) Add("Vengeance", "VENG", spC, stC.Stacks, 5, 0f, 0f, 1);
                    }
                    break;

                case HeroMasteryKit.Vaseraga:
                    if (rI > 0)
                    {
                        if (tick < stI.TimerA) Add("Dread Surge", "DREAD", spI, 0, 0, Rem(stI.TimerA), 10f, 3);
                        if (rI >= 2 && stI.Stacks > 0) Add("Momentum", "MOMENT", spI, stI.Stacks, 10, 0f, 0f, 3);
                    }
                    if (rE > 0)
                    {
                        if (stE.FlagA && tick < stE.TimerB) Add("Soul Reap", "REAP", spE, 0, 0, Rem(stE.TimerB), 8f, 3);
                        if (rE >= 2 && stE.Stacks > 0) Add("Harvest Edge", "HARV", spE, stE.Stacks, 4, Rem(stE.TimerA), 8f, 3);
                    }
                    if (rC > 0)
                    {
                        if (tick < stC.TimerA) Add("Dreadplate", "PLATE", spC, 0, 0, Rem(stC.TimerA), 4f, 3);
                        if (rC >= 2 && stC.Stacks > 0) Add("Soulfang", "FANG", spC, stC.Stacks, 6, 0f, 0f, 2);
                    }
                    break;

                case HeroMasteryKit.Cagliostro:
                    if (rI > 0)
                    {
                        if (rI >= 3 && tick < stI.TimerB) Add("Magnum Opus", "OPUS", spI, 0, 0, Rem(stI.TimerB), 7f, 1);
                        else if (rI >= 3 && stI.Stacks > 0) Add("Formula", "FORM", spI, stI.Stacks, 4, 0f, 0f, 1);
                        else if (stI.FlagA && tick < stI.TimerA) Add("Prime Formula", "PRIME", spI, 0, 0, Rem(stI.TimerA), 8f, 1);
                    }
                    if (rE >= 2 && stE.Stacks > 0) Add("Alkahest", "ALKA", spE, stE.Stacks, 4, Rem(stE.TimerA), 12f, 1);
                    break;

                case HeroMasteryKit.Id:
                    if (rI > 0)
                    {
                        if (rI >= 3 && tick < stI.TimerB) Add("Aether Apex", "APEX", spI, 0, 0, Rem(stI.TimerB), 8f, 3);
                        int h = Math.Max(rI >= 2 ? 3 : 0, stI.Stacks);
                        if (h > 0) Add("Ascent", "ASCENT", spI, h, rI >= 2 ? 10 : 6, Rem(stI.TimerA), 14f, 3);
                    }
                    if (rE > 0 && tick < stE.TimerA) Add("Wyrmfire", "WYRM", spE, 0, 0, Rem(stE.TimerA), 12f, 2);
                    if (rC > 0 && tick < stC.TimerA) Add("Aether Guard", "GUARD", spC, 0, 0, Rem(stC.TimerA), 6f, 3);
                    break;

                case HeroMasteryKit.Sandalphon:
                    if (rI > 0 && tick < stI.TimerA) Add("Radiant Pinion", "PINION", spI, 0, 0, Rem(stI.TimerA), 12f, 1);
                    if (rE > 0 && stE.Stacks > 0) Add("Sanctuary Hymn", "HYMN", spE, stE.Stacks, 3, Rem(stE.TimerA), 14f, 1);
                    if (rC > 0 && stC.Stacks > 0) Add("Judgment Chime", "CHIME", spC, stC.Stacks, 5, Rem(stC.TimerA), 10f, 1);
                    break;

                case HeroMasteryKit.Seofon:
                    if (rI > 0)
                    {
                        if (rI >= 2 && tick < stI.TimerB) Add("Tempest Phantom", "PHANT", spI, 0, 0, Rem(stI.TimerB), 8f, 0);
                        if (rI >= 3 && tick < stI.TimerB && stI.Mode > 0) Add("Swordfall", "FALL", spI, stI.Mode, 4, Rem(stI.TimerB), 8f, 1);
                        else if (stI.Stacks > 0) Add("Blade Aura", "AURA", spI, stI.Stacks, 3, Rem(stI.TimerA), 10f, 0);
                    }
                    if (rE >= 2 && tick < stE.TimerA) Add("Arsenal Focus", "FOCUS", spE, 0, 0, Rem(stE.TimerA), 5f, 4);
                    if (rC > 0)
                    {
                        if (rC >= 3 && tick < stC.TimerB) Add("Horizon Zenith", "ZENITH", spC, 0, 0, Rem(stC.TimerB), 8f, 1);
                        if (rC >= 2 && stC.Stacks > 0) Add("Skyward", "SKY", spC, stC.Stacks, 4, Rem(stC.TimerC), 12f, 0);
                        if (rC >= 2 && stC.Counter > 0) Add("Starcrest", "STAR", spC, stC.Counter, 4, Rem(stC.TimerD), 12f, 1);
                    }
                    break;

                case HeroMasteryKit.Tweyen:
                    if (rI > 0)
                    {
                        if (stI.Stacks > 0) Add("Hail Focus", "HAIL", spI, stI.Stacks, 5, Rem(stI.TimerA), 10f, 1);
                        if (rI >= 2 && tick < stI.TimerB && stI.Aux > 0) Add("Explosive Hail", "BLAST", spI, stI.Aux, 6, Rem(stI.TimerB), 4f, 0);
                    }
                    if (rE > 0 && stE.Stacks > 0) Add("Quiver", "QUIVER", spE, stE.Stacks, rE >= 2 ? 8 : 5, Rem(stE.TimerA), 12f, 5);
                    if (rC >= 2)
                    {
                        if (tick < stC.TimerB) Add("Stormbow", "STORM", spC, 0, 0, Rem(stC.TimerB), 10f, 0);
                        if (stC.Stacks > 0) Add("Starbow", "STAR", spC, stC.Stacks, 5, Rem(stC.TimerA), 15f, 1);
                    }
                    break;

                case HeroMasteryKit.Gallanza:
                    if (rI > 0)
                    {
                        if (rI >= 2 && tick < stI.TimerA) Add("Rampage", "RAMPAGE", spI, 0, 0, Rem(stI.TimerA), 8f, 2);
                        else if (stI.Stacks > 0) Add("Bloodfury", "FURY", spI, stI.Stacks, 10, Rem(stI.TimerB), 10f, 2);
                    }
                    if (rE > 0)
                    {
                        if (rE >= 3 && tick < stE.TimerB) Add("Overrev", "OVERREV", spE, 0, 0, Rem(stE.TimerB), 6f, 1);
                        if (stE.Stacks > 0) Add("Torque", "TORQUE", spE, stE.Stacks, 4, Rem(stE.TimerC), 12f, 1);
                    }
                    if (rC > 0 && stC.Stacks > 0) Add("Encore", "ENCORE", spC, stC.Stacks, rC >= 2 ? 8 : 5, Rem(stC.TimerA), 14f, 2);
                    break;

                case HeroMasteryKit.Maglielle:
                    if (rI > 0)
                    {
                        if (tick < stI.TimerA) Add("Encore Waltz", "WALTZ", spI, 0, 0, Rem(stI.TimerA), 10f, 1);
                        if (rI >= 2 && tick < stI.TimerA && stI.Stacks > 0) Add("Refrain", "REFR", spI, stI.Stacks, 3, Rem(stI.TimerA), 10f, 0);
                    }
                    if (rE > 0 && stE.Stacks > 0) Add("Spellblade", "BLADE", spE, stE.Stacks, 4, Rem(stE.TimerA), 12f, 0);
                    if (rC > 0 && stC.FlagA) Add("Carillon Ward", "WARD", spC, 0, 0, 0f, 0f, 1);
                    break;

                case HeroMasteryKit.Beatrix:
                    if (rI > 0)
                    {
                        if (tick < stI.TimerA) Add("Frost Rift", "RIFT", spI, 0, 0, Rem(stI.TimerA), 10f, 5);
                        if (rI >= 3 && tick < stI.TimerA && stI.Stacks > 0) Add("Rift Edge", "EDGE", spI, stI.Stacks, 5, Rem(stI.TimerA), 10f, 0);
                    }
                    if (rE > 0)
                    {
                        if (rE >= 3 && tick < stE.TimerB) Add("Triad Convergence", "CONVERG", spE, 0, 0, Rem(stE.TimerB), 8f, 1);
                        else
                        {
                            int hand = (tick / 60) % 3;
                            Add(hand switch { 0 => "Triad: Offense", 1 => "Triad: Guard", _ => "Triad: Mending" }, "TRIAD", spE, 0, 0, (60 - (tick % 60)) / (float)RunDirector.TicksPerSecond, 6f, hand == 0 ? 2 : hand == 1 ? 0 : 4);
                        }
                    }
                    if (rC > 0)
                    {
                        if (rC >= 3 && tick < stC.TimerB) Add("Chill Surge", "CHILL", spC, 0, 0, Rem(stC.TimerB), 6f, 5);
                        else if (stC.Stacks > 0 && tick < stC.TimerA) Add("Relay Chain", "RELAY", spC, stC.Stacks, 3, Rem(stC.TimerA), 4f, 0);
                    }
                    break;

                case HeroMasteryKit.Eustace:
                    if (rI > 0)
                    {
                        if (tick < stI.TimerA) Add("Breach Fire", "BREACH", spI, 0, 0, Rem(stI.TimerA), 3f, 0);
                        if (rI >= 2 && stI.FlagA) Add("Breach Ward", "WARD", spI, 0, 0, 0f, 0f, 4);
                    }
                    if (rE > 0)
                    {
                        if (rE >= 3 && tick < stE.TimerC) Add("Static Lock", "LOCK", spE, 0, 0, Rem(stE.TimerC), 8f, 0);
                        if (stE.Stacks > 0) Add("Arc Cells", "CELLS", spE, stE.Stacks, 3, 0f, 0f, 1);
                    }
                    if (rC > 0)
                    {
                        if (rC >= 3 && tick < stC.TimerB) Add("Volt Magazine", "VOLT", spC, 0, 0, Rem(stC.TimerB), 7f, 1);
                        else if (rC >= 2 && stC.Stacks > 0) Add("Overvolt", "OVERV", spC, stC.Stacks, 5, Rem(stC.TimerA), 12f, 0);
                    }
                    break;

                case HeroMasteryKit.Fraux:
                    if (rI > 0 && tick < stI.TimerA)
                    {
                        if (rI >= 3 && tick < stI.TimerC) Add("Twin Flame", "TWIN", spI, 0, 0, Rem(stI.TimerC), 8f, 2);
                        else if (stI.Mode == 1) Add("Crimson Stance", "CRIM", spI, 0, 0, Rem(stI.TimerA), 8f, 2);
                        else if (stI.Mode == 2) Add("Obsidian Stance", "OBSID", spI, 0, 0, Rem(stI.TimerA), 8f, 3);
                    }
                    if (rE > 0 && stE.Stacks > 0) Add("Vigor Charges", "VIGOR", spE, stE.Stacks, 3, 0f, 0f, 4);
                    if (rC > 0)
                    {
                        if (rC >= 3 && tick < stC.TimerB) Add("Rumble Apex", "RUMBLE", spC, 0, 0, Rem(stC.TimerB), 7f, 2);
                        else if (rC >= 2 && stC.FlagA) Add("Ignition Strike", "IGNITE", spC, 0, 0, 0f, 0f, 1);
                        else if (HpFraction(leader) <= 0.75f || tick < stC.TimerA) Add("Inferno Wager", "WAGER", spC, 0, 0, Rem(stC.TimerA), 5f, 2);
                    }
                    break;

                case HeroMasteryKit.Fediel:
                    if (rI > 0)
                    {
                        if (stI.FlagA && tick < stI.TimerC) Add("Duskstep", "STEP", spI, 0, 0, Rem(stI.TimerC), 6f, 3);
                        if (rI >= 2 && stI.Stacks > 0) Add("Blight Claws", "CLAWS", spI, stI.Stacks, 6, Rem(stI.TimerA), 8f, 3);
                    }
                    if (rE > 0 && tick < stE.TimerA) Add("Ruin Mire", "MIRE", spE, 0, 0, Rem(stE.TimerA), 5f, 3);
                    if (rC > 0)
                    {
                        if (rC >= 3 && stC.Stacks > 0) Add("Dread", "DREAD", spC, stC.Stacks, 6, Rem(stC.TimerD), 6f, 3);
                        if (rC >= 2 && tick < stC.TimerB) Add("Shadow Grace", "GRACE", spC, 0, 0, Rem(stC.TimerB), 6f, 3);
                        else if (tick < stC.TimerC) Add("Abyss Veil", "VEIL", spC, 0, 0, Rem(stC.TimerC), 6f, 3);
                    }
                    break;

                case HeroMasteryKit.Skyfarer:
                    if (rI > 0)
                    {
                        if (rI >= 3 && tick < stI.TimerD) Add("Zenith Overdrive", "ZENITH", spI, 0, 0, Rem(stI.TimerD), 6f, 1);
                        else if (rI >= 3 && stI.Stacks > 0) Add("Zenith", "ZEN", spI, stI.Stacks, 10, Rem(stI.TimerC), 8f, 0);
                        else if (tick < stI.TimerA) Add("Astral Flow", "FLOW", spI, 0, 0, Rem(stI.TimerA), 6f, 0);
                    }
                    if (rE >= 2 && (frame.SummonActive || tick < stE.TimerB)) Add("Convergence", "CONV", spE, 0, 0, Rem(stE.TimerB), 12f, 1);
                    if (rC > 0)
                    {
                        if (rC >= 3 && stC.Stacks > 0) Add("Horizon Arts", "ARTS", spC, stC.Stacks, 4, 0f, 0f, 0);
                        else if (tick < stC.TimerA) Add("Horizon Guard", "GUARD", spC, 0, 0, Rem(stC.TimerA), 4f, 0);
                    }
                    break;
            }
        }

        // 2) Active party-wide custom Mastery auras contributed by ANY party member.
        var leaderMember = ResolveMemberInfo(frame, 0);
        for (int m = 0; m < partyCount && list.Count < 6; m++)
        {
            var member = ResolveMemberInfo(frame, m);
            var kit = SkillMasteryCatalog.ResolveKit(member.HeroObjectId);
            var hero = SkillMasteryCatalog.GetHero(kit);
            var d = _slots[m];
            int rI = d.Ranks[0], rE = d.Ranks[1], rC = d.Ranks[2];
            var stI = d.Styles[0];
            var stE = d.Styles[1];
            var stC = d.Styles[2];

            switch (kit)
            {
                case HeroMasteryKit.Captain when rE >= 2 && tick < stE.TimerB:
                    Add("Triage Light", "TRIAGE", hero.Essence.SkillSprite, 0, 0, Rem(stE.TimerB), 8f, 4, isPartyAura: true);
                    break;
                case HeroMasteryKit.Katalina when rC > 0 && stC.Stacks > 0 && tick < stC.TimerB:
                    Add("Azure Crest", "AZURE", hero.Crux.SkillSprite, stC.Stacks, rC >= 2 ? 5 : 3, Rem(stC.TimerB), 10f, 5, isPartyAura: true);
                    break;
                case HeroMasteryKit.Rosetta when rE > 0 && stE.Stacks > 0 && tick < stE.TimerA:
                    Add("Canopy", "CANOPY", hero.Essence.SkillSprite, stE.Stacks, 3, Rem(stE.TimerA), 8f, 4, isPartyAura: true);
                    break;
                case HeroMasteryKit.Ferry when rC > 0 && stC.Stacks > 0 && tick < stC.TimerA:
                    Add("Wraithweave", "WRAITH", hero.Crux.SkillSprite, stC.Stacks, 5, Rem(stC.TimerA), 12f, 3, isPartyAura: true);
                    break;
                case HeroMasteryKit.Vane when rE >= 3 && tick < stE.TimerB:
                    Add("Sanctum Wall", "SANCT", hero.Essence.SkillSprite, 0, 0, Rem(stE.TimerB), 6f, 0, isPartyAura: true);
                    break;
                case HeroMasteryKit.Vane when rE > 0 && tick < stE.TimerA:
                    Add("Vanguard Banner", "BANNER", hero.Essence.SkillSprite, 0, 0, Rem(stE.TimerA), 7f, 1, isPartyAura: true);
                    break;
                case HeroMasteryKit.Cagliostro when rC >= 2 && HpFraction(leaderMember) >= 0.80f:
                    Add("Golden Aura", "AURA", hero.Crux.SkillSprite, 0, 0, 0f, 0f, 1, isPartyAura: true);
                    break;
                case HeroMasteryKit.Sandalphon when rE >= 2 && stE.Stacks > 0 && (tick < stI.TimerA || frame.SummonActive):
                    Add("Sanctuary Chorus", "CHORUS", hero.Essence.SkillSprite, stE.Stacks, 3, Rem(stE.TimerA), 14f, 1, isPartyAura: true);
                    break;
                case HeroMasteryKit.Seofon when rC >= 3 && tick < stC.TimerB:
                    Add("Horizon Zenith", "ZENITH", hero.Crux.SkillSprite, 0, 0, Rem(stC.TimerB), 8f, 1, isPartyAura: true);
                    break;
                case HeroMasteryKit.Tweyen when rC >= 3 && tick < stC.TimerC:
                    Add("Astral Blessing", "BLESS", hero.Crux.SkillSprite, 0, 0, Rem(stC.TimerC), 10f, 1, isPartyAura: true);
                    break;
                case HeroMasteryKit.Maglielle when rI >= 3 && tick < stI.TimerB:
                    Add("Grand Finale", "FINALE", hero.Insight.SkillSprite, 0, 0, Rem(stI.TimerB), 8f, 1, isPartyAura: true);
                    break;
                case HeroMasteryKit.Fraux when rE >= 3 && tick < stE.TimerA:
                    Add("Vigor Boon", "VIGOR", hero.Essence.SkillSprite, 0, 0, Rem(stE.TimerA), 8f, 2, isPartyAura: true);
                    break;
            }
        }

        return list.Count == 0 ? [] : list.ToArray();
    }

    // ---- Live HUD / Briefing State Text Inspector (All 87 Coexisting Masteries) ----

    private static (int Stacks, float WindowRem, string StatusText) InspectLiveState(
        HeroMasteryKit kit,
        SkillMasteryStyle style,
        StyleState st,
        int tick)
    {
        float Rem(int expires) => tick > 0 && expires > tick ? (expires - tick) / (float)RunDirector.TicksPerSecond : 0f;
        float rA = Rem(st.TimerA), rB = Rem(st.TimerB), rC = Rem(st.TimerC);

        return (kit, style) switch
        {
            (HeroMasteryKit.Captain, SkillMasteryStyle.Insight) => (st.Stacks, rB > 0 ? rB : rA, rB > 0 ? $"SKYLINE {rB:0.0}s" : $"CREST Lv.{st.Stacks}"),
            (HeroMasteryKit.Captain, SkillMasteryStyle.Essence) => (st.Stacks, rB > 0 ? rB : rA, rB > 0 ? $"TRIAGE {rB:0.0}s" : st.Stacks > 0 ? $"MEDICAE x{st.Stacks}" : "READY"),
            (HeroMasteryKit.Captain, SkillMasteryStyle.Crux) => (st.Stacks, rA, st.FlagA ? "OATHBREAK" : rA > 0 ? $"WARD {rA:0.0}s" : $"OATH x{st.Stacks}"),

            (HeroMasteryKit.Katalina, SkillMasteryStyle.Insight) => (st.Stacks, rA, rA > 0 ? $"VOW {rA:0.0}s" : $"PACT {st.Counter}%"),
            (HeroMasteryKit.Katalina, SkillMasteryStyle.Essence) => (st.Stacks, rB > 0 ? rB : rA, rB > 0 ? $"CREST {rB:0.0}s" : st.Stacks > 0 ? $"SIGIL x{st.Stacks}" : "READY"),
            (HeroMasteryKit.Katalina, SkillMasteryStyle.Crux) => (st.Stacks, rB, rA > 0 ? $"WALL x{st.Stacks}" : st.Stacks > 0 ? $"AZURE x{st.Stacks}" : "READY"),

            (HeroMasteryKit.Rackam, SkillMasteryStyle.Insight) => (st.Counter, rB, st.FlagA ? "OVERPRESS" : $"HEAT {st.Counter}%"),
            (HeroMasteryKit.Rackam, SkillMasteryStyle.Essence) => (st.Stacks, rC > 0 ? rC : rA, rC > 0 ? $"REDLINE {rC:0.0}s" : $"SALVO x{st.Stacks}"),
            (HeroMasteryKit.Rackam, SkillMasteryStyle.Crux) => (st.FlagA ? 1 : 0, rA, st.FlagB ? "PRIMED" : st.FlagA ? "WARD UP" : "READY"),

            (HeroMasteryKit.Io, SkillMasteryStyle.Insight) => (st.Stacks, rA, st.FlagA ? $"LEYLINE x{st.Stacks}" : $"STAR x{st.Stacks}"),
            (HeroMasteryKit.Io, SkillMasteryStyle.Essence) => (st.Mode, rA, st.Mode switch { 0 => "FROST", 1 => "FLAME", _ => "STORM" }),
            (HeroMasteryKit.Io, SkillMasteryStyle.Crux) => (st.Stacks, rB, rB > 0 ? $"CRESC {st.Counter}/7" : $"ORBS {st.Stacks}/4"),

            (HeroMasteryKit.Eugen, SkillMasteryStyle.Insight) => (st.Stacks, rA, st.Stacks >= 3 ? "LOCK MAX" : $"LOCK x{st.Stacks}"),
            (HeroMasteryKit.Eugen, SkillMasteryStyle.Essence) => (st.Stacks, rB, rB > 0 ? $"SHOCK {rB:0.0}s" : $"CHARGES {st.Stacks}/3"),
            (HeroMasteryKit.Eugen, SkillMasteryStyle.Crux) => (st.Counter, rA, rA > 0 ? $"HAZE {rA:0.0}s" : "READY"),

            (HeroMasteryKit.Rosetta, SkillMasteryStyle.Insight) => (st.Stacks, rB > 0 ? rB : rA, rB > 0 ? $"WALTZ {rB:0.0}s" : $"BRIAR Lv.{st.Stacks}"),
            (HeroMasteryKit.Rosetta, SkillMasteryStyle.Essence) => (st.Stacks, rA, st.Stacks >= 3 ? "SHELTER" : st.Stacks > 0 ? $"CANOPY x{st.Stacks}" : "READY"),
            (HeroMasteryKit.Rosetta, SkillMasteryStyle.Crux) => (st.Stacks, rB > 0 ? rB : rA, rB > 0 ? $"EMPRESS {rB:0.0}s" : $"BRAMBLE x{st.Stacks}"),

            (HeroMasteryKit.Ferry, SkillMasteryStyle.Insight) => (st.Stacks, rA, st.Stacks > 0 ? $"WISPS {st.Stacks}/3" : "READY"),
            (HeroMasteryKit.Ferry, SkillMasteryStyle.Essence) => (st.Stacks, rC > 0 ? rC : rB, rC > 0 ? $"GHOST {rC:0.0}s" : $"LASH x{st.Stacks}"),
            (HeroMasteryKit.Ferry, SkillMasteryStyle.Crux) => (st.Stacks, rA, rC > 0 ? $"AEGIS {rC:0.0}s" : $"WRAITH x{st.Stacks}"),

            (HeroMasteryKit.Lancelot, SkillMasteryStyle.Insight) => (st.Stacks, rB > 0 ? rB : rA, rB > 0 ? $"TWINFROST {rB:0.0}s" : $"RIME {st.Stacks}/5"),
            (HeroMasteryKit.Lancelot, SkillMasteryStyle.Essence) => (st.Stacks, 0f, st.FlagA ? $"MIRAGE x{st.Stacks}" : $"POISE x{st.Stacks}"),
            (HeroMasteryKit.Lancelot, SkillMasteryStyle.Crux) => (st.Stacks, rB > 0 ? rB : rA, rB > 0 ? $"CRYO {rB:0.0}s" : $"TEMPO x{st.Stacks}"),

            (HeroMasteryKit.Vane, SkillMasteryStyle.Insight) => (st.Stacks, rA, st.FlagA ? $"WARD x{st.Stacks}" : $"STALW x{st.Stacks}"),
            (HeroMasteryKit.Vane, SkillMasteryStyle.Essence) => (st.Counter, rB > 0 ? rB : rA, rB > 0 ? $"SANCTUM {rB:0.0}s" : rA > 0 ? $"BANNER {rA:0.0}s" : "READY"),
            (HeroMasteryKit.Vane, SkillMasteryStyle.Crux) => (st.Stacks, 0f, st.Stacks >= 8 ? "GRIT MAX" : $"GRIT x{st.Stacks}"),

            (HeroMasteryKit.Percival, SkillMasteryStyle.Insight) => (st.FlagA ? 1 : 0, rB, st.FlagA ? "TEMPERED" : rB > 0 ? $"CROWN {rB:0.0}s" : "READY"),
            (HeroMasteryKit.Percival, SkillMasteryStyle.Essence) => (st.Stacks, rA, st.Stacks >= 8 ? "ASHFALL" : $"CINDER x{st.Stacks}"),
            (HeroMasteryKit.Percival, SkillMasteryStyle.Crux) => (st.Stacks, rA, rA > 0 ? $"MAIL x{st.Stacks}" : $"PYRE x{st.Stacks}"),

            (HeroMasteryKit.Siegfried, SkillMasteryStyle.Insight) => (st.Stacks, rB, rB > 0 ? $"EXEC {rB:0.0}s" : $"BEAT x{st.Stacks}"),
            (HeroMasteryKit.Siegfried, SkillMasteryStyle.Essence) => (st.Stacks, rA, st.Stacks > 0 ? $"EDGE x{st.Stacks}" : "READY"),
            (HeroMasteryKit.Siegfried, SkillMasteryStyle.Crux) => (st.Stacks, rA, rA > 0 ? "STANCE" : $"VOW x{st.Stacks}"),

            (HeroMasteryKit.Charlotta, SkillMasteryStyle.Insight) => (st.Stacks, rA, $"CROWN Lv.{st.Stacks}"),
            (HeroMasteryKit.Charlotta, SkillMasteryStyle.Essence) => (st.Stacks, rA, st.Stacks >= 6 ? "GALLOP MAX" : $"GALLOP x{st.Stacks}"),
            (HeroMasteryKit.Charlotta, SkillMasteryStyle.Crux) => (st.Stacks, rA > 0 ? rA : rB, st.FlagA ? $"AEGIS {rA:0.0}s" : rB > 0 ? $"VALOR {rB:0.0}s" : "READY"),

            (HeroMasteryKit.Yodarha, SkillMasteryStyle.Insight) => (st.Stacks, rB > 0 ? rB : rA, rB > 0 ? $"ECHO x{st.Counter}" : $"SEALS {st.Stacks}/3"),
            (HeroMasteryKit.Yodarha, SkillMasteryStyle.Essence) => (0, rA, rB > 0 ? $"BURST {rB:0.0}s" : (rA > 0 || st.FlagB) ? "GALE STRIDE" : "READY"),
            (HeroMasteryKit.Yodarha, SkillMasteryStyle.Crux) => (st.Stacks, rA, rA > 0 ? $"WARD x{st.Stacks}" : $"RETORT x{st.Stacks}"),

            (HeroMasteryKit.Narmaya, SkillMasteryStyle.Insight) => (st.Mode, rC > 0 ? rC : rA, (st.FlagA && rC > 0) ? $"TWIN {rC:0.0}s" : st.Mode == 1 ? "MOONBLOOM" : st.Mode == 2 ? "WINDPETAL" : "READY"),
            (HeroMasteryKit.Narmaya, SkillMasteryStyle.Essence) => (st.Stacks, rB > 0 ? rB : rA, rB > 0 ? $"PRISM {rB:0.0}s" : $"MOTHS {st.Stacks}/6"),
            (HeroMasteryKit.Narmaya, SkillMasteryStyle.Crux) => (st.FlagA ? 1 : 0, rA, rA > 0 ? $"VEIL {rA:0.0}s" : "READY"),

            (HeroMasteryKit.Ghandagoza, SkillMasteryStyle.Insight) => (st.Stacks, rA, st.FlagA ? "TITAN MAX" : $"FURN {st.Stacks}/10"),
            (HeroMasteryKit.Ghandagoza, SkillMasteryStyle.Essence) => (0, rA, rA > 0 ? $"GUARD {rA:0.0}s" : "GRIT"),
            (HeroMasteryKit.Ghandagoza, SkillMasteryStyle.Crux) => (st.Counter, rA, rA > 0 ? $"KI {st.Mode * 10}%" : "READY"),

            (HeroMasteryKit.Zeta, SkillMasteryStyle.Insight) => (st.Stacks, rA, st.FlagA ? "APEX DIVE" : $"SPIRAL x{st.Stacks}"),
            (HeroMasteryKit.Zeta, SkillMasteryStyle.Essence) => (st.Stacks, rA, st.FlagB ? "FLARE APEX" : st.FlagA ? "LANCE READY" : $"COOLDOWN x{st.Stacks}"),
            (HeroMasteryKit.Zeta, SkillMasteryStyle.Crux) => (st.Stacks, rA, rA > 0 ? $"BRAND x{st.Stacks}" : $"VENG x{st.Stacks}"),

            (HeroMasteryKit.Vaseraga, SkillMasteryStyle.Insight) => (st.Stacks, rA, rA > 0 ? $"DREAD {rA:0.0}s" : $"GAUGE {st.Counter}%"),
            (HeroMasteryKit.Vaseraga, SkillMasteryStyle.Essence) => (st.Stacks, rA, st.FlagA ? "SOUL REAP" : $"HARV x{st.Stacks}"),
            (HeroMasteryKit.Vaseraga, SkillMasteryStyle.Crux) => (st.Stacks, rA, rA > 0 ? $"PLATE x{st.Stacks}" : $"FANG x{st.Stacks}"),

            (HeroMasteryKit.Cagliostro, SkillMasteryStyle.Insight) => (st.Stacks, rB > 0 ? rB : rA, rB > 0 ? $"OPUS {rB:0.0}s" : $"FORM {st.Stacks}/4"),
            (HeroMasteryKit.Cagliostro, SkillMasteryStyle.Essence) => (st.Stacks, rA, st.Stacks > 0 ? $"ALKA x{st.Stacks}" : "READY"),
            (HeroMasteryKit.Cagliostro, SkillMasteryStyle.Crux) => (0, rA, rA > 0 ? $"HASTE {rA:0.0}s" : "AURA"),

            (HeroMasteryKit.Id, SkillMasteryStyle.Insight) => (st.Stacks, rB > 0 ? rB : rA, rB > 0 ? $"APEX {rB:0.0}s" : $"ASCENT {st.Stacks}/10"),
            (HeroMasteryKit.Id, SkillMasteryStyle.Essence) => (st.Counter, rA, rA > 0 ? $"WYRM {rA:0.0}s" : $"CONDUIT {st.Counter}%"),
            (HeroMasteryKit.Id, SkillMasteryStyle.Crux) => (st.Counter, rB > 0 ? rB : rA, rB > 0 ? $"COUNTER {rB:0.0}s" : rA > 0 ? $"GUARD {rA:0.0}s" : "READY"),

            (HeroMasteryKit.Sandalphon, SkillMasteryStyle.Insight) => (tick < st.TimerA ? 1 : 0, rA > 0 ? rA : rC, rA > 0 ? $"PINION {rA:0.0}s" : rC > 0 ? $"HASTE {rC:0.0}s" : "READY"),
            (HeroMasteryKit.Sandalphon, SkillMasteryStyle.Essence) => (st.Stacks, rA, st.Stacks > 0 ? $"HYMN Lv.{st.Stacks}" : "READY"),
            (HeroMasteryKit.Sandalphon, SkillMasteryStyle.Crux) => (st.Stacks, rA, st.Stacks >= 5 ? "FINAL TOLL" : st.Stacks > 0 ? $"CHIME Lv.{st.Stacks}" : "READY"),

            (HeroMasteryKit.Seofon, SkillMasteryStyle.Insight) => (st.Stacks, rB > 0 ? rB : rA, rB > 0 ? $"PHANTOM {rB:0.0}s" : $"AURA Lv.{st.Stacks}"),
            (HeroMasteryKit.Seofon, SkillMasteryStyle.Essence) => (0, rB > 0 ? rB : rA, rB > 0 ? $"PILLAR {rB:0.0}s" : rA > 0 ? $"FOCUS {rA:0.0}s" : "READY"),
            (HeroMasteryKit.Seofon, SkillMasteryStyle.Crux) => (st.Stacks, rB, rB > 0 ? $"ZENITH {rB:0.0}s" : $"SKY:{st.Stacks} / *:{st.Counter}"),

            (HeroMasteryKit.Tweyen, SkillMasteryStyle.Insight) => (st.Stacks, rB > 0 ? rB : rA, rB > 0 && st.Aux > 0 ? $"BLAST x{st.Aux}" : $"HAIL Lv.{st.Stacks}"),
            (HeroMasteryKit.Tweyen, SkillMasteryStyle.Essence) => (st.Stacks, rA, st.Stacks >= 8 ? "VOLLEY MAX" : $"QUIVER x{st.Stacks}"),
            (HeroMasteryKit.Tweyen, SkillMasteryStyle.Crux) => (st.Stacks, rB > 0 ? rB : rC, rB > 0 ? $"STORM {rB:0.0}s" : $"STAR Lv.{st.Stacks}"),

            (HeroMasteryKit.Gallanza, SkillMasteryStyle.Insight) => (st.Stacks, rA > 0 ? rA : rB, rA > 0 ? $"RAMPAGE {rA:0.0}s" : $"FURY {st.Stacks}/10"),
            (HeroMasteryKit.Gallanza, SkillMasteryStyle.Essence) => (st.Stacks, rB > 0 ? rB : rC, rB > 0 ? $"OVERREV {rB:0.0}s" : st.Stacks > 0 ? $"TORQUE {st.Stacks}/4" : $"{st.Counter}/12 HITS"),
            (HeroMasteryKit.Gallanza, SkillMasteryStyle.Crux) => (st.Stacks, rA, st.Stacks >= 8 ? "CATACLYSM" : $"ENCORE x{st.Stacks}"),

            (HeroMasteryKit.Maglielle, SkillMasteryStyle.Insight) => (st.Stacks, rA, rA > 0 ? $"WALTZ {rA:0.0}s" : $"TEMPO {st.Counter}%"),
            (HeroMasteryKit.Maglielle, SkillMasteryStyle.Essence) => (st.Stacks, rA, st.Stacks > 0 ? $"BLADE x{st.Stacks}" : "READY"),
            (HeroMasteryKit.Maglielle, SkillMasteryStyle.Crux) => (st.FlagA ? 1 : 0, rA, st.FlagA ? "CARILLON" : $"{st.Counter}/6 HITS"),

            (HeroMasteryKit.Beatrix, SkillMasteryStyle.Insight) => (st.Counter, rA, rA > 0 ? $"RIFT {rA:0.0}s" : $"CHRONO {st.Counter}%"),
            (HeroMasteryKit.Beatrix, SkillMasteryStyle.Essence) => (st.Mode, rB, rB > 0 ? $"CONVERG {rB:0.0}s" : ((tick / 60) % 3) switch { 0 => "TRI:ATK", 1 => "TRI:DEF", _ => "TRI:HEAL" }),
            (HeroMasteryKit.Beatrix, SkillMasteryStyle.Crux) => (st.Stacks, rB > 0 ? rB : rA, rB > 0 ? $"CHILL {rB:0.0}s" : st.Stacks > 0 ? $"RELAY {st.Stacks}/3" : "READY"),

            (HeroMasteryKit.Eustace, SkillMasteryStyle.Insight) => (st.FlagA ? 1 : 0, rA, st.FlagA ? "WARD UP" : rA > 0 ? "BREACH" : "READY"),
            (HeroMasteryKit.Eustace, SkillMasteryStyle.Essence) => (st.Stacks, rC, rC > 0 ? $"LOCK {rC:0.0}s" : $"CELLS {st.Stacks}/3"),
            (HeroMasteryKit.Eustace, SkillMasteryStyle.Crux) => (st.Stacks, rB, rB > 0 ? $"VOLT {rB:0.0}s" : st.FlagA ? "SHELL RDY" : $"OVERV x{st.Stacks}"),

            (HeroMasteryKit.Fraux, SkillMasteryStyle.Insight) => (st.Mode, rC > 0 ? rC : rA, rC > 0 ? $"TWIN {rC:0.0}s" : st.Mode == 1 ? $"CRIM {st.Stacks}%" : st.Mode == 2 ? $"OBS {st.Counter}%" : "READY"),
            (HeroMasteryKit.Fraux, SkillMasteryStyle.Essence) => (st.Stacks, rA, st.Stacks > 0 ? $"VIGOR x{st.Stacks}" : $"{st.Counter}/6 HITS"),
            (HeroMasteryKit.Fraux, SkillMasteryStyle.Crux) => (st.FlagA ? 1 : 0, rB, rB > 0 ? $"RUMBLE {rB:0.0}s" : st.FlagA ? "IGNITION" : $"{st.Counter}/8 HITS"),

            (HeroMasteryKit.Fediel, SkillMasteryStyle.Insight) => (st.Stacks, rC > 0 ? rC : rA, st.FlagA ? "DUSKSTEP" : st.Stacks > 0 ? $"CLAWS x{st.Stacks}" : "READY"),
            (HeroMasteryKit.Fediel, SkillMasteryStyle.Essence) => (0, rA, rA > 0 ? $"MIRE {rA:0.0}s" : "READY"),
            (HeroMasteryKit.Fediel, SkillMasteryStyle.Crux) => (st.Stacks, rA > 0 ? rA : rC, st.Stacks > 0 ? $"DREAD x{st.Stacks}" : rB > 0 ? "GRACE" : rC > 0 ? "VEIL" : "READY"),

            (HeroMasteryKit.Skyfarer, SkillMasteryStyle.Insight) => (st.Stacks, rA, st.FlagA ? "PRIMED" : rA > 0 ? $"FLOW {st.Counter}/5" : $"ZENITH x{st.Stacks}"),
            (HeroMasteryKit.Skyfarer, SkillMasteryStyle.Essence) => (0, rB, rB > 0 ? $"CONV {rB:0.0}s" : "READY"),
            (HeroMasteryKit.Skyfarer, SkillMasteryStyle.Crux) => (st.Stacks, rA, st.FlagA ? "VENGEANCE" : $"ARTS Lv.{st.Stacks}"),

            _ => (0, 0f, "READY")
        };
    }
}
