using System.Reflection;
using ChaosSurvivors;

internal static class ShopSessionChecks
{
    public static void Run()
    {
        foreach (var (npc, start, bonus, cap) in new[]
        {
            (NpcShop.Sierokarte, 45, 10, 75), (NpcShop.Historiath, 60, 10, 90), (NpcShop.Rolan, 75, 12, 120)
        })
        {
            var c = new ShopSession();
            c.Open(npc);
            Check(c.Remaining == start && c.Total == start, "Wrong initial " + npc + " budget.");
            for (int i = 0; i < 8; i++)
            {
                for (int t = 0; t < 50; t++) c.Advance(0.1, false);
                c.CompletePurchase();
                Check(c.Total == Math.Min(cap, start + (i + 1) * bonus), "Cumulative ceiling not enforced.");
            }
            Check(Math.Abs(c.Remaining - (cap - 40)) < 0.001f, "Ceiling must bound total time granted, not remaining.");
        }

        foreach (NpcShop npc in new[] { NpcShop.Sierokarte, NpcShop.Historiath, NpcShop.Rolan })
            Live(npc, roll: null, equipInGrace: false);
        Live(NpcShop.Rolan, HudAction.RolanRollSubstats, equipInGrace: false);
        Live(NpcShop.Rolan, HudAction.RolanRollSpellMod, equipInGrace: false);
        Live(NpcShop.Rolan, HudAction.RolanRollSpellMod, equipInGrace: true);
        Sandbox();
    }

    static FieldInfo Field(string name) => typeof(RunDirector).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException("Shop fixture field missing: " + name);

    static void Live(NpcShop npc, HudAction? roll, bool equipInGrace)
    {
        using var dir = new TestDirectory();
        var log = new List<string>();
        var director = new RunDirector(dir.Path, new SurvivorSettings(1200, 8, 1, 5, UseNativeConfluxUi: false), log.Add);
        var game = new FakeBridge { HasPhysicalSierokarte = true, HasPhysicalHistoriath = true, HasPhysicalRolan = true,
            CanDamage = false, NaturalKills = false, NativeRupies = 900_000, NativeMsp = 900_000, PartyCount = 1,
            PartyMembers = [new(0, "Seofon", Encounters.ArenaCenter, 1000, 100_000, 100_000, true, 0x12200u)] };
        var voucher = ExchangeCatalog.TransmarvelVoucherFallbackId;
        game.ItemStock[voucher] = 50;
        game.ItemMaxStock[voucher] = 99_999;
        HudState Frame(double dt = 0.1, HudCommand? cmd = null)
        {
            game.Advance();
            return director.Tick(game, dt, cmd);
        }
        HudState h = Frame();
        for (int i = 0; h.ActiveSeconds <= 0 && i < 60; i++) h = Frame();
        Check(h.ActiveSeconds > 0, "Failed to stage encounter.");
        // Fast forward ONLY the empty pre-visit combat interval. All arrival, purchase,
        // reveal, pause, expiry and HUD behavior below go through the public frame entry point.
        int startTick = npc switch
        {
            NpcShop.Sierokarte => RunDirector.SierokarteIntervalTicks,
            NpcShop.Historiath => RunDirector.HistoriathFirstTick,
            _ => RolanCatalog.AnchorTick
        };
        Field("_activeTicks").SetValue(director, startTick-1);
        Field("_sieroMisses").SetValue(director, 2);
        Field("_historiathMisses").SetValue(director, 2);
        var progression = (Progression)Field("_progression").GetValue(director)!;
        progression.SetPassiveSandbox(UpgradeId.Might, 5);
        progression.SetSpellSandbox(UpgradeId.Lapide, 5, evolved:true);
        h = Frame();
        game.PlayerPosition = (npc switch
        {
            NpcShop.Sierokarte => game.ActiveSierokartePosition,
            NpcShop.Historiath => game.ActiveHistoriathPosition,
            _ => game.ActiveRolanPosition
        }) ?? throw new InvalidOperationException("NPC did not arrive: " + npc);
        h = Frame();
        int id = h.ActiveRuneShop?.ShopId ?? h.ActiveMasteryShop?.ShopId ?? h.ActiveRolanShop?.ShopId ?? -1;
        float Left() => h.ActiveRuneShop?.ShopSessionRemainingSeconds ?? h.ActiveMasteryShop?.ShopSessionRemainingSeconds
            ?? h.ActiveRolanShop?.ShopSessionRemainingSeconds ?? -1;
        float Total() => h.ActiveRuneShop?.ShopSessionTotalSeconds ?? h.ActiveMasteryShop?.ShopSessionTotalSeconds
            ?? h.ActiveRolanShop?.ShopSessionTotalSeconds ?? -1;
        int initial = npc == NpcShop.Sierokarte ? 45 : npc == NpcShop.Historiath ? 60 : 75;
        Check(id >= 0 && game.Paused && Total() == initial && Left() == initial, "Missing paused shop or incorrect HUD: " + npc);
        double activeAtOpen = h.ActiveSeconds;
        h = Frame(1000);
        Check(Math.Abs(Left() - (initial - 0.1f)) < .001 && h.ActiveSeconds == activeAtOpen && game.Paused,
            "Hitch skipped the clock or used frozen combat time: " + npc);
        h = Frame(0, new(id, HudAction.SelectRunePartySlot, 0));
        Check(Total() == initial, "Non-purchase earned time.");
        if (npc != NpcShop.Rolan)
        {
            var action = npc == NpcShop.Sierokarte ? HudAction.BuyRune : HudAction.BuyMastery;
            h = Frame(0, new(id, action, 0));
            Check(Total() == initial + 10, "Successful purchase did not extend time: " + npc);
            game.NativeRupies = 0; game.NativeMsp = 0;
            h = Frame(0, new(id, action, 1));
            Check(Total() == initial + 10, "Rejected purchase extended time.");
        }
        if (roll is HudAction buy)
        {
            int choice = buy == HudAction.RolanRollSpellMod ? (int)UpgradeId.Lapide : 0;
            h = Frame(0, new(id, buy, choice));
            Check(h.ActiveRolanShop is { ShopRollRevealProgress: 0 } && Total() == initial + 12, "Roll did not grant time/start reveal.");
            var chargeLeft = game.ItemStock[voucher];
            float decisionTime = Left();
            h = Frame(.1, new(id, buy, choice));
            Check(Left() == decisionTime && game.ItemStock[voucher] == chargeLeft &&
                h.ActiveRolanShop is { ShopRollRevealProgress: > 0 and < 1 }, "Reveal consumed budget/duplicate spend.");
            if (buy != HudAction.RolanRollSubstats)
            {
                // A skip lands just before the hit, then the choice opens after the hit and its guard.
                h = Frame(0, new(id, HudAction.SkipRolanRollReveal, 0));
                h = Frame(0, new(id, HudAction.RolanResolveSpellModRoll, 1));
                Check(h.ActiveRolanShop is { ShopRollRevealProgress: < 1, PendingSpellModRoll: not null }, "A double click equipped an unread roll.");
            }
            // Step to the exact end of this grade's reveal, so no decision time can pass unnoticed.
            for (int i = 0; i < 30 && h.ActiveRolanShop is { ShopRollRevealProgress: < 1 and var done, ShopRollReveal: { } plan }; i++)
                h = Frame(Math.Min(.1, plan.UnlockAt * (1d - done)));
            Check(Left() == decisionTime && h.ActiveRolanShop is { ShopRollRevealProgress: 1 }, "Skip/natural reveal not exactly fair.");
            for (int i=0; i<1300 && h.ActiveRolanShop is { ShopSessionResolutionGrace:false }; i++) h=Frame();
            Check(h.ActiveRolanShop is { ShopSessionResolutionGrace:true, ShopSessionRemainingSeconds:10 } && game.Paused,
                "Paid pending roll lost without ten-second grace.");
            h = Frame(.1,new(id,HudAction.RolanLeave,0));
            h = Frame(.1,new(id,buy,choice));
            Check(h.ActiveRolanShop is { ShopSessionResolutionGrace:true } && game.ItemStock[voucher] == chargeLeft,
                "Grace accepted a normal shop control.");
            if (equipInGrace) h=Frame(.1,new(id,HudAction.RolanResolveSpellModRoll,1));
        }
        var criticalStart = game.UiSounds.Count(x => x == "ui_system_cmn_cursor");
        for (int i=0; i<1300 && Left() > 0; i++)
        {
            // A real input arriving exactly at timeout cannot toggle an underlying combat panel.
            h=Frame(.1, Left() <= .10001f ? new HudCommand(0,HudAction.ToggleBriefing,0) : null);
        }
        Check(Left() < 0 && !game.Paused && !h.BriefingOpen && h.ActiveSeconds == activeAtOpen,
            "Expiry leaked input, pause or combat ticks: " + npc);
        Check((game.SierokarteRetired + game.HistoriathRetired + game.RolanRetired) == 1,
            "Timed-out visit did not retire exactly one NPC.");
        if (roll is null) Check(game.UiSounds.Count(x => x == "ui_system_cmn_cursor") - criticalStart == 10,
            "Expected exactly ten critical ticks.");
        if (roll.HasValue)
        {
            var rolan = (RolanState)Field("_rolan").GetValue(director)!;
            Check(!rolan.HasPendingRoll && rolan.GetSubstats(0).All(s=>s.Value == 0f)
                && (rolan.GetSpellMod(UpgradeId.Lapide) is not null) == equipInGrace, "Resolution lost or incorrectly equipped pending roll.");
            if (!equipInGrace) Check(h.Banner.Contains("Kept",StringComparison.OrdinalIgnoreCase) && log.Any(l=>l.Contains("Kept the old roll.")),
                "Grace fallback not reported to player and log.");
        }
        director.Release(game);
    }

    static void Sandbox()
    {
        foreach(var (kind,npc) in new[] {
            (TrainingCommandKind.SummonSierokarte,NpcShop.Sierokarte), (TrainingCommandKind.SummonHistoriath,NpcShop.Historiath),
            (TrainingCommandKind.OpenRolanPhase2,NpcShop.Rolan) })
        {
            using var dir=new TestDirectory();
            var sb=new TrainingSandbox(new MetaProfileStore(dir.Path,_=>{}),()=>1,_=>{});
            var game=new FakeBridge { InQuest=false, IsTraining=true, HasPhysicalSierokarte=true, HasPhysicalHistoriath=true };
            HudState Step(TrainingCommand? cmd=null) { game.Advance(); return sb.Tick(game,game.Frame,.1,null,cmd,true); }
            Step(new(TrainingCommandKind.Enable));
            var h=Step(new(kind));
            if (npc != NpcShop.Rolan) game.PlayerPosition=(game.ActiveSierokartePosition??game.ActiveHistoriathPosition)!.Value;
            for(int i=0;i<1250;i++) h=Step();
            Check((npc switch { NpcShop.Sierokarte => h.ActiveRuneShop?.ShopSessionTotalSeconds,
                NpcShop.Historiath => h.ActiveMasteryShop?.ShopSessionTotalSeconds, _=>h.ActiveRolanShop?.ShopSessionTotalSeconds }) == 0,
                "Sandbox shop should remain open without a deadline: " + npc);
            sb.Leave(game);
        }
    }
    static void Check(bool condition,string message)
    {
        if(!condition) throw new InvalidOperationException(message);
    }
}
