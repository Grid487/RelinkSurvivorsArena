using System.Diagnostics;
using System.Numerics;
using ImGuiNET;

namespace ChaosSurvivors.Ui;

/// <summary>
/// Training menu for Sir Barrold (Grandcypher Deck pe90 / Em2700), toggled with F5. A side window that leaves the deck in
/// view: Spells, Passives, Runes, Masteries and Events change only this practice session; Save is the one tab that writes the
/// real Survivors profile, and each of its actions asks first. Closing the window hands combat controls back and keeps the
/// session running.
/// </summary>
internal sealed unsafe partial class SurvivorOverlay
{
    private static readonly string[] TrainingTabs = ["Spells", "Passives", "Runes", "Masteries", "Events", "Save"];
    private const int TrainingMasteryTab = 3, TrainingSaveTab = 5;

    private bool _trainingDockOpen;
    private bool _lastF5Down;
    private int _trainingTab;
    private int _trainingRunePartySlot;
    private float _trainingMasteryScroll;
    private float _trainingMasteryScrollLimit;
    private Vector4 _trainingMasteryViewport;
    private string? _trainingHoveredBtn;
    private string? _trainingFocus; // keyboard/pad selection; the mouse clears it
    private Vector2 _trainingLastMouse;
    private TrainingCommandKind? _trainingSaveAsk; // the save-writing action waiting for a yes
    internal TrainingCommandKind? PreviewTrainingAsk { get; set; } // renderer previews only
    private readonly List<TrainingHitButton> _trainingButtons = new(128);

    private readonly record struct TrainingHitButton(string Id, Vector4 Rect, Action OnClick);

    internal bool TrainingDockOpen
    {
        get => _trainingDockOpen;
        set => _trainingDockOpen = value;
    }

    internal int TrainingTab
    {
        get => _trainingTab;
        set => _trainingTab = Math.Clamp(value, 0, TrainingTabs.Length - 1);
    }

    private void PostTraining(TrainingCommandKind kind, int a = 0, int b = 0, int c = 0) =>
        onTrainingCommand?.Invoke(new TrainingCommand(kind, a, b, c));

    private void CloseTrainingDock()
    {
        _trainingDockOpen = false;
        _trainingSaveAsk = null;
        _trainingFocus = null;
    }

    private void SelectTrainingTab(int tab)
    {
        tab = (tab + TrainingTabs.Length) % TrainingTabs.Length;
        if (tab == _trainingTab) return;
        _trainingTab = tab;
        _trainingSaveAsk = null;
        _trainingMasteryScroll = 0;
        PlaySfx(SfxTab);
    }

    private void PollTrainingDockInput(Vector2 mouse, Controls pressed, int wheelSteps)
    {
        if (Vector2.DistanceSquared(mouse, _trainingLastMouse) > 1f)
        {
            _trainingLastMouse = mouse;
            _trainingFocus = null;
        }
        if (_trainingTab == TrainingMasteryTab && wheelSteps != 0 && Inside(_trainingMasteryViewport, mouse))
        {
            ScrollTrainingMasteries(-wheelSteps * 54f);
            return;
        }
        string? before = _trainingFocus ?? _trainingHoveredBtn;
        TrainingHitButton? hit = null;
        foreach (var button in _trainingButtons)
            if (Inside(button.Rect, mouse)) { hit = button; break; }

        if ((pressed & Controls.TabPrev) != 0) StepTrainingTab(-1);
        else if ((pressed & Controls.TabNext) != 0) StepTrainingTab(1);
        else if ((pressed & Controls.Up) != 0) MoveTrainingFocus(new(0, -1), hit);
        else if ((pressed & Controls.Down) != 0) MoveTrainingFocus(new(0, 1), hit);
        else if ((pressed & Controls.Left) != 0) MoveTrainingFocus(new(-1, 0), hit);
        else if ((pressed & Controls.Right) != 0) MoveTrainingFocus(new(1, 0), hit);

        _trainingHoveredBtn = hit?.Id;
        string? hot = _trainingFocus ?? _trainingHoveredBtn;
        if (hot is not null && hot != before) PlayHoverSfx();

        if ((pressed & Controls.MouseLeft) != 0 && hit is { } clicked)
        {
            _trainingFocus = null;
            clicked.OnClick();
        }
        else if ((pressed & Controls.Confirm) != 0 && _trainingFocus is { } focus)
        {
            int index = _trainingButtons.FindIndex(b => b.Id == focus);
            if (index < 0) return;
            var ask = _trainingSaveAsk;
            _trainingButtons[index].OnClick();
            if (_trainingSaveAsk is not null && ask is null) _trainingFocus = "save:cancel"; // the safe answer comes first
        }
    }

    private void StepTrainingTab(int step)
    {
        SelectTrainingTab(_trainingTab + step);
        _trainingFocus = $"tab:{_trainingTab}";
    }

    private void ScrollTrainingMasteries(float by) =>
        _trainingMasteryScroll = Math.Clamp(_trainingMasteryScroll + by, 0, _trainingMasteryScrollLimit);

    /// <summary>Moves the selection to the nearest button that lies in the pressed direction.</summary>
    private void MoveTrainingFocus(Vector2 dir, TrainingHitButton? under)
    {
        int from = _trainingFocus is { } id ? _trainingButtons.FindIndex(b => b.Id == id) : -1;
        if (from < 0)
        {
            _trainingFocus = under?.Id ?? $"tab:{_trainingTab}";
            if (under is null) return;
            from = _trainingButtons.FindIndex(b => b.Id == _trainingFocus);
        }
        static Vector2 Mid(Vector4 r) => new((r.X + r.Z) * 0.5f, (r.Y + r.W) * 0.5f);
        var start = Mid(_trainingButtons[from].Rect);
        float best = float.MaxValue;
        string? next = null;
        foreach (var button in _trainingButtons)
        {
            var step = Mid(button.Rect) - start;
            float along = Vector2.Dot(step, dir);
            float across = MathF.Abs(step.X * dir.Y - step.Y * dir.X);
            // Left and right stay on the same line; up and down take the nearest line, then the nearest column.
            if (along < 2f || dir.X != 0 && across > 4f) continue;
            float score = dir.X != 0 ? along : along * 6f + across;
            if (score < best) { best = score; next = button.Id; }
        }
        if (next is not null) _trainingFocus = next;
        else if (_trainingTab == TrainingMasteryTab && dir.Y != 0) ScrollTrainingMasteries(dir.Y * 108f);
    }

    private void RenderTrainingHint(nint chain, Dx11.DXGI_SWAP_CHAIN_DESC desc)
    {
        if (_renderer is null || _chain != chain) return;
        var target = BackBufferTarget(chain, desc.SwapEffect);
        if (target == 0) return;
        var previous = ImGui.GetCurrentContext();
        try
        {
            ImGui.SetCurrentContext(_imgui);
            var io = ImGui.GetIO();
            var size = new Vector2(desc.BufferDesc.Width, desc.BufferDesc.Height);
            if (size.X <= 0 || size.Y <= 0) return;
            io.DisplaySize = size;
            io.DisplayFramebufferScale = Vector2.One;
            var now = Stopwatch.GetTimestamp();
            io.DeltaTime = _lastFrame == 0 ? 1f / 60 : Math.Clamp((float)Stopwatch.GetElapsedTime(_lastFrame, now).TotalSeconds, 0.001f, 0.1f);
            _lastFrame = now;
            _animTime += io.DeltaTime;
            _renderer.SetOpaqueTextures(0, 0);
            _ui?.Upload(_device);
            ImGui.NewFrame();
            try { DrawTrainingHint(ImGui.GetForegroundDrawList(), size, Math.Clamp(Math.Min(size.X / 1920f, size.Y / 1080f), 0.55f, 2f)); }
            finally { ImGui.Render(); }
            _renderer.RenderDrawData(ImGui.GetDrawData(), target);
        }
        finally { ImGui.SetCurrentContext(previous); }
    }

    private void DrawTrainingHint(ImDrawListPtr dl, Vector2 screen, float s)
    {
        var y = screen.Y * 0.60f;
        var x = 26f * s;
        var keyW = MeasureKeycap("F5", s);
        var label = "Survivors Training";
        var sub = "Try spells, passives, runes, masteries and foes";
        var w = keyW + 30f * s + Math.Max(Measure(_body, Font.Value * s, label).X, Measure(_small, Font.Caption * s, sub).X) + 40f * s;
        var h = 52f * s;
        FadePlate(dl, new Vector2(x - 26f * s, y), new Vector2(x + w, y + h), Tint(Navy18, 198), 0f, 0.35f, 12f * s);
        dl.AddRectFilled(new Vector2(x - 26f * s, y), new Vector2(x - 23f * s, y + h), CyanBright);
        Keycap(dl, new Vector2(x, y + h * 0.5f), "F5", s, 1f);
        HudLabel(dl, _body, Font.Value * s, new Vector2(x + keyW + 12f * s, y + 6f * s), GoldBright, label, s, bold: true);
        Text(dl, _small, Font.Caption * s, new Vector2(x + keyW + 12f * s, y + 30f * s), HudSoft, sub);
    }

    private void DrawTrainingCollapsedBadge(ImDrawListPtr dl, Vector2 screen, float s, TrainingSandboxState sandbox)
    {
        var label = sandbox.DummyFound
            ? "F5  Training menu  ·  F4  Briefing  ·  Sir Barrold ready"
            : "F5  Training menu  ·  F4  Briefing";
        var w = Measure(_small, Font.Caption * s, label).X + 28f * s;
        var h = 28f * s;
        var min = new Vector2(screen.X - w - 22f * s, 94f * s);
        var max = min + new Vector2(w, h);
        FadePlate(dl, min, max, Tint(Navy18, 196), 0.14f, 0f, 6f * s);
        dl.AddRectFilled(new Vector2(max.X - 3f * s, min.Y), max, GoldBright);
        Text(dl, _small, Font.Caption * s, new Vector2(min.X + 14f * s, min.Y + 6f * s), GoldBright, label);
    }

    private void DrawTrainingDock(ImDrawListPtr dl, Vector2 screen, float s, HudState hud, TrainingSandboxState sandbox)
    {
        _trainingButtons.Clear();
        _trainingMasteryViewport = default;

        float panelW = Math.Min(520f * s, screen.X * 0.42f);
        float margin = 16f * s;
        float topY = 92f * s;
        var min = new Vector2(screen.X - panelW - margin, topY);
        var max = new Vector2(screen.X - margin, Math.Max(topY + 420f * s, screen.Y - 22f * s));

        // The panel is as tall as its tab needs, so the deck stays in view: contents first, then the glass behind them.
        dl.ChannelsSplit(2);
        dl.ChannelsSetCurrent(1);
        float ix0 = min.X + 18f * s, ix1 = max.X - 18f * s, iw = ix1 - ix0;
        float y = min.Y + 14f * s;

        TextBold(dl, _title, Font.Head26 * s, new(ix0, y - 3f * s), HudText, "Training", 0.7f * s);
        float endW = 104f * s, hideW = 84f * s, headH = 26f * s;
        TrainButton(dl, "hdr:hide", new(ix1 - endW - hideW - 6f * s, y), new(ix1 - endW - 6f * s, y + headH), s, "Hide (F5)", DockTone.Plain, false,
            () => { CloseTrainingDock(); PlaySfx(UiCue.Close); });
        TrainButton(dl, "hdr:exit", new(ix1 - endW, y), new(ix1, y + headH), s, "End training", DockTone.Danger, false,
            () => { CloseTrainingDock(); PostTraining(TrainingCommandKind.Disable); });
        y += headH + 7f * s;

        Text(dl, _small, Font.Caption * s, new(ix0, y), sandbox.DummyFound ? Green : GoldBright,
            sandbox.DummyFound ? "Sir Barrold is ready" : "Looking for Sir Barrold");
        AlignRight(dl, _small, Font.Caption * s, new(ix1, y), HudSoft,
            $"Casts {sandbox.SpellCasts}  ·  Hits {sandbox.SpellHits}  ·  Procs {sandbox.TotalRuneProcs}  ·  Foes {sandbox.SpawnedMobCount}");
        y += 24f * s;

        float tabGap = 4f * s, tabH = 30f * s;
        float tabW = (iw - tabGap * (TrainingTabs.Length - 1)) / TrainingTabs.Length;
        for (int t = 0; t < TrainingTabs.Length; t++)
        {
            int tab = t;
            var p = new Vector2(ix0 + t * (tabW + tabGap), y);
            TrainButton(dl, $"tab:{t}", p, p + new Vector2(tabW, tabH), s, TrainingTabs[t],
                t == TrainingSaveTab ? DockTone.Danger : DockTone.Plain, t == _trainingTab, () => SelectTrainingTab(tab), Font.Label);
            if (t == _trainingTab) DrawDiamond(dl, new(p.X + tabW * 0.5f, p.Y + tabH + 3f * s), 4f * s, 3f * s, t == TrainingSaveTab ? CrimsonBright : CyanBright);
        }
        y += tabH + 11f * s;

        float bottom = max.Y - 62f * s;
        y = _trainingTab switch
        {
            0 => DrawTrainingSpellsTab(dl, ix0, ix1, y, bottom, s, sandbox),
            1 => DrawTrainingPassivesTab(dl, ix0, ix1, y, bottom, s, hud, sandbox),
            2 => DrawTrainingRunesTab(dl, ix0, ix1, y, bottom, s, hud),
            TrainingMasteryTab => DrawTrainingMasteriesTab(dl, ix0, ix1, y, bottom, s, hud),
            TrainingSaveTab => DrawTrainingSaveTab(dl, ix0, ix1, y, s),
            _ => DrawTrainingEventsTab(dl, ix0, ix1, y, s, hud, sandbox),
        };
        float footTop = Math.Min(y, bottom) + 6f * s;
        max.Y = footTop + 56f * s;

        // The last result, whether this tab touches the save, and the keys.
        dl.AddLine(new(ix0, footTop), new(ix1, footTop), Fade(HudSoft, 0.45f), s);
        Text(dl, _small, Font.Label * s, new(ix0, footTop + 5f * s), HudText, FitText(_small, Font.Label * s, sandbox.StatusNote, iw));
        bool writes = _trainingTab == TrainingSaveTab;
        Text(dl, _small, Font.Caption * s, new(ix0, footTop + 27f * s), writes ? CrimsonBright : Green,
            writes ? "This tab changes your Survivors save" : "Nothing on this tab is saved");
        AlignRight(dl, _small, Font.Caption * s, new(ix1, footTop + 27f * s), HudSoft, "Q E Tab  ·  Enter Use  ·  Esc Hide");

        dl.ChannelsSetCurrent(0);
        DockPanel(dl, min, max, s);
        dl.ChannelsMerge();

        var mouse = ReadMouseInDisplaySpace(screen);
        if (!SystemCursorVisible() && mouse.X >= 0 && mouse.Y >= 0 && mouse.X <= screen.X && mouse.Y <= screen.Y)
            Pointer(dl, mouse, s);
    }

    /// <summary>One row of equal buttons. Returns the y below it.</summary>
    private float TrainButtonRow(ImDrawListPtr dl, float x0, float x1, float y, float h, float s,
        params ReadOnlySpan<(string Id, string Label, DockTone Tone, bool Active, Action Click)> buttons)
    {
        float gap = 5f * s, w = (x1 - x0 - gap * (buttons.Length - 1)) / buttons.Length;
        for (int i = 0; i < buttons.Length; i++)
        {
            var p = new Vector2(x0 + i * (w + gap), y);
            TrainButton(dl, buttons[i].Id, p, p + new Vector2(w, h), s, buttons[i].Label, buttons[i].Tone, buttons[i].Active, buttons[i].Click);
        }
        return y + h + gap;
    }

    /// <summary>"3 / 5  [-] [+] [Max]" at the right end of a row. Returns the x left of it.</summary>
    private float TrainStepper(ImDrawListPtr dl, string id, float right, float midY, float s, string value, DockRowState state,
        Action minus, Action plus, string maxLabel, float maxW, Action max, Vector4? clip = null)
    {
        float h = 24f * s, w = 28f * s, gap = 3f * s, top = midY - h * 0.5f, x = right;
        void Button(string part, string label, float width, DockTone tone, bool active, Action click)
        {
            TrainButton(dl, $"{id}:{part}", new(x - width, top), new(x, top + h), s, label, tone, active, click, Font.Caption, clip);
            x -= width + gap;
        }
        Button("max", maxLabel, maxW, DockTone.Reward, state == DockRowState.Max, max);
        Button("plus", "+", w, DockTone.Plain, false, plus);
        Button("minus", "-", w, DockTone.Plain, false, minus);
        x -= 5f * s;
        AlignRight(dl, _body, Font.Label * s, new(x, midY - 9f * s), state == DockRowState.Off ? HudSoft : state == DockRowState.Max ? GoldBright : CyanBright, value);
        return x - 42f * s;
    }

    private float DrawTrainingSpellsTab(ImDrawListPtr dl, float ix0, float ix1, float y, float bottom, float s, TrainingSandboxState sandbox)
    {
        y = TrainButtonRow(dl, ix0, ix1, y, 28f * s, s,
            ("sp:auto", sandbox.AutoCastEnabled ? "Auto-cast: On" : "Auto-cast: Off", DockTone.Plain, sandbox.AutoCastEnabled, () => PostTraining(TrainingCommandKind.ToggleAutoCast)),
            ("sp:mc", sandbox.ForceMulticast ? "Echo: Always" : "Echo: Real", DockTone.Plain, sandbox.ForceMulticast, () => PostTraining(TrainingCommandKind.ToggleForceMulticast)),
            ("sp:rcd", "Reset cooldowns", DockTone.Plain, false, () => PostTraining(TrainingCommandKind.ResetAllSpellCooldowns)),
            ("sp:clr", "Remove all", DockTone.Danger, false, () => PostTraining(TrainingCommandKind.ClearSpells))) + 4f * s;

        float step = Math.Min(46f * s, (bottom - y) / Progression.SpellCount), rowH = step - 4f * s;
        for (int i = 0; i < Progression.SpellCount; i++, y += step)
        {
            int index = i;
            var id = (UpgradeId)i;
            int rank = i < sandbox.SpellRanks.Length ? sandbox.SpellRanks[i] : 0;
            bool evolved = i < sandbox.SpellEvolved.Length && sandbox.SpellEvolved[i];
            var state = evolved ? DockRowState.Max : rank > 0 ? DockRowState.On : DockRowState.Off;
            string name = evolved ? Progression.GetEvolutionName(id) : Progression.GetDisplayName(id);
            float mid = y + rowH * 0.5f, castW = 50f * s;
            DockRow(dl, new(ix0, y), new(ix1, y + rowH), s, state);
            TrainButton(dl, $"sp:cast:{i}", new(ix1 - 5f * s - castW, mid - 12f * s), new(ix1 - 5f * s, mid + 12f * s), s, "Cast", DockTone.Action, false,
                () => PostTraining(TrainingCommandKind.CastSpellNow, index));
            float left = TrainStepper(dl, $"sp:{i}", ix1 - 5f * s - castW - 3f * s, mid, s, evolved ? "Max" : rank > 0 ? $"Lv. {rank}" : "Off", state,
                () => PostTraining(TrainingCommandKind.SetSpellRank, index, evolved ? Progression.SpellMaxRank : Math.Max(0, rank - 1)),
                () => PostTraining(TrainingCommandKind.SetSpellRank, index, Math.Min(Progression.SpellMaxRank, rank + 1)),
                "Evolve", 54f * s, () => PostTraining(TrainingCommandKind.ToggleSpellEvolved, index));
            TrainRowName(dl, new(ix0, y), rowH, left, s, name, state);
        }
        return y;
    }

    private float DrawTrainingPassivesTab(ImDrawListPtr dl, float ix0, float ix1, float y, float bottom, float s, HudState hud, TrainingSandboxState sandbox)
    {
        y = TrainButtonRow(dl, ix0, ix1, y, 28f * s, s,
            ("pa:maxall", "Max all passives", DockTone.Reward, false, () => PostTraining(TrainingCommandKind.MaxAllPassives)),
            ("ev:rolanEx", "All passives EX", DockTone.Reward, false, () => PostTraining(TrainingCommandKind.ToggleAllPassivesEx)),
            ("pa:clrall", "Remove all", DockTone.Danger, false, () => PostTraining(TrainingCommandKind.ClearPassives))) + 2f * s;

        var ps = hud.PartyStats;
        Text(dl, _small, Font.Caption * s, new(ix0 + 2f * s, y), CyanBright, FitText(_small, Font.Caption * s,
            $"ATK +{ps.MightBonus * 100f:0}%  ·  Crit +{ps.CritRateBonus:0}%  ·  Cooldowns -{(1f - hud.SpellCooldownScale) * 100f:0}%  ·  Area +{(hud.SpellAreaScale - 1f) * 100f:0}%  ·  Echo {ps.MulticastChanceBonus:0}%", ix1 - ix0));
        y += 23f * s;

        float step = Math.Min(46f * s, (bottom - y) / Progression.PassiveCount), rowH = step - 4f * s;
        for (int p = 0; p < Progression.PassiveCount; p++, y += step)
        {
            var id = (UpgradeId)(Progression.SpellCount + p);
            int maxRank = Progression.MaxRank(id);
            int rank = p < sandbox.PassiveRanks.Length ? sandbox.PassiveRanks[p] : 0;
            bool maxed = rank >= maxRank;
            var state = maxed ? DockRowState.Max : rank > 0 ? DockRowState.On : DockRowState.Off;
            DockRow(dl, new(ix0, y), new(ix1, y + rowH), s, state);
            float left = TrainStepper(dl, $"pa:{p}", ix1 - 5f * s, y + rowH * 0.5f, s, $"{rank} / {maxRank}", state,
                () => PostTraining(TrainingCommandKind.SetPassiveRank, (int)id, Math.Max(0, rank - 1)),
                () => PostTraining(TrainingCommandKind.SetPassiveRank, (int)id, Math.Min(maxRank, rank + 1)),
                maxed ? "Off" : "Max", 48f * s, () => PostTraining(TrainingCommandKind.SetPassiveRank, (int)id, maxed ? 0 : maxRank));
            TrainRowName(dl, new(ix0, y), rowH, left, s, Progression.GetDisplayName(id), state);
        }
        return y;
    }

    private float DrawTrainingPartyTabs(ImDrawListPtr dl, string id, float ix0, float ix1, float y, float s, int count, Func<int, (string Name, int Equipped)> member, int slots)
    {
        _trainingRunePartySlot = Math.Clamp(_trainingRunePartySlot, 0, count - 1);
        float gap = 5f * s, w = (ix1 - ix0 - gap * (count - 1)) / count, h = 28f * s;
        for (int m = 0; m < count; m++)
        {
            int slot = m;
            var (name, equipped) = member(m);
            var p = new Vector2(ix0 + m * (w + gap), y);
            TrainButton(dl, $"{id}:slot:{m}", p, p + new Vector2(w, h), s, $"{name} {equipped}/{slots}", DockTone.Plain, m == _trainingRunePartySlot, () =>
            {
                if (_trainingRunePartySlot != slot) _trainingMasteryScroll = 0;
                _trainingRunePartySlot = slot;
                PlaySfx(SfxTab);
            });
        }
        return y + h + 9f * s;
    }

    private float DrawTrainingRunesTab(ImDrawListPtr dl, float ix0, float ix1, float y, float bottom, float s, HudState hud)
    {
        var party = hud.PartyRunes;
        int count = Math.Clamp(party?.Length ?? Math.Max(1, hud.PartyCount), 1, 4);
        y = DrawTrainingPartyTabs(dl, "rn", ix0, ix1, y, s, count,
            m => party is not null && m < party.Length ? (party[m].Name, party[m].EquippedCount) : ($"Slot {m + 1}", 0), RuneCatalog.MaxSlotsPerMember);
        int slot = _trainingRunePartySlot;
        Action Sim(CombatEventKind kind, int flags) => () => PostTraining(TrainingCommandKind.SimCombatEvent, slot, (int)kind, flags);

        y = DockSection(dl, ix0, ix1, y, s, "Trigger", "Fakes one event for this member");
        y = TrainButtonRow(dl, ix0, ix1, y, 26f * s, s,
            ("sim:hit", "Hit", DockTone.Plain, false, Sim(CombatEventKind.Hit, 0)),
            ("sim:crit", "Crit", DockTone.Plain, false, Sim(CombatEventKind.CritHit, 1)),
            ("sim:skill", "Skill", DockTone.Plain, false, Sim(CombatEventKind.SkillHit, 1)),
            ("sim:sba", "SBA", DockTone.Plain, false, Sim(CombatEventKind.SbaHit, 1)),
            ("sim:dmg", "Get hit", DockTone.Plain, false, Sim(CombatEventKind.Damaged, 0)));
        y = TrainButtonRow(dl, ix0, ix1, y, 26f * s, s,
            ("sim:hp40", "HP to 40%", DockTone.Plain, false, () => PostTraining(TrainingCommandKind.SimLowHp, slot, 40)),
            ("sim:hp100", "HP to 100%", DockTone.Plain, false, () => PostTraining(TrainingCommandKind.SimLowHp, slot, 100)),
            ("sim:rcd", "Reset cooldowns", DockTone.Plain, false, () => PostTraining(TrainingCommandKind.ResetAllRuneCooldowns)),
            ("sim:clr", "Remove all", DockTone.Danger, false, () => PostTraining(TrainingCommandKind.ClearRunes, slot))) + 4f * s;

        var equippedRunes = party is not null && slot < party.Length ? party[slot].Runes : [];
        float step = Math.Min(48f * s, (bottom - y) / RuneCatalog.All.Length), rowH = step - 3f * s;
        for (int r = 0; r < RuneCatalog.All.Length; r++, y += step)
        {
            var def = RuneCatalog.All[r];
            int rune = (int)def.Id;
            var view = Array.Find(equippedRunes, v => v.Id == def.Id);
            int stars = view?.Stars ?? 0;
            var state = stars >= RuneCatalog.MaxStars ? DockRowState.Max : stars > 0 ? DockRowState.On : DockRowState.Off;
            DockRow(dl, new(ix0, y), new(ix1, y + rowH), s, state);
            float left = TrainStepper(dl, $"rn:{r}", ix1 - 5f * s, y + rowH * 0.5f, s, $"{stars}★", state,
                () => PostTraining(TrainingCommandKind.SetRuneStars, slot, rune, Math.Max(0, stars - 1)),
                () => PostTraining(TrainingCommandKind.SetRuneStars, slot, rune, Math.Min(RuneCatalog.MaxStars, stars + 1)),
                stars >= RuneCatalog.MaxStars ? "Off" : "5★", 42f * s,
                () => PostTraining(TrainingCommandKind.SetRuneStars, slot, rune, stars >= RuneCatalog.MaxStars ? 0 : RuneCatalog.MaxStars));

            float iconSize = Math.Min(34f * s, rowH - 6f * s), x = ix0 + 11f * s + iconSize + 8f * s;
            DrawRuneIcon(dl, new(ix0 + 11f * s + iconSize * 0.5f, y + rowH * 0.5f), iconSize, view?.SigilSprite ?? RuneCatalog.SigilSpriteFor(def, 1), def.SkillSprite, def.Category, stars, s, stars > 0 ? 1f : 0.5f);
            float top = y + (rowH - 36f * s) * 0.5f;
            Text(dl, _body, Font.Label * s, new(x, top), DockRowText(state), FitText(_body, Font.Label * s, def.Name, left - x));
            bool cooling = view is { CooldownRemaining: > 0.05f };
            string line = view is null ? def.TriggerLabel : cooling ? $"Ready in {view.CooldownRemaining:0.0}s  ·  {view.ProcCount} procs" : $"Ready  ·  {view.ProcCount} procs";
            Text(dl, _small, Font.Caption * s, new(x, top + 20f * s), view is null || cooling ? HudSoft : Green, FitText(_small, Font.Caption * s, line, left - x));
        }
        return y;
    }

    private float DrawTrainingMasteriesTab(ImDrawListPtr dl, float ix0, float ix1, float y, float bottom, float s, HudState hud)
    {
        var party = hud.PartyMasteries;
        int count = Math.Clamp(party?.Length ?? Math.Max(1, hud.PartyCount), 1, 4);
        y = DrawTrainingPartyTabs(dl, "ms", ix0, ix1, y, s, count,
            m => party is not null && m < party.Length ? (party[m].Name, party[m].EquippedCount) : ($"Slot {m + 1}", 0), SkillMasteryCatalog.MaxSlotsPerMember);
        int slot = _trainingRunePartySlot;
        var member = party is not null && slot < party.Length ? party[slot] : null;
        var kit = member?.HeroKit ?? HeroMasteryKit.Skyfarer;
        var hero = SkillMasteryCatalog.GetHero(kit);
        string name = member?.Name ?? hero.Name, element = member?.Element ?? hero.Element;
        Action Sim(CombatEventKind kind, int flags) => () => PostTraining(TrainingCommandKind.SimCombatEvent, slot, (int)kind, flags);

        DrawHeroPortrait(dl, new(ix0 + 17f * s, y + 15f * s), 30f * s, member?.PortraitKey ?? hero.PortraitKey, element, s);
        Text(dl, _body, Font.Label * s, new(ix0 + 40f * s, y + 6f * s), HudText, string.Equals(name, hero.Name, StringComparison.OrdinalIgnoreCase)
            ? $"{name}  ·  {element}" : $"{name}  ·  {hero.Name}'s masteries  ·  {element}");
        AlignRight(dl, _body, Font.Label * s, new(ix1, y + 6f * s), CyanBright, $"{member?.TotalRank ?? 0} / {member?.MaxTotalRank ?? SkillMasteryCatalog.MaxTotalRankPerMember} tiers");
        y += 36f * s;

        y = DockSection(dl, ix0, ix1, y, s, "Trigger", "Fakes one event for this member");
        y = TrainButtonRow(dl, ix0, ix1, y, 26f * s, s,
            ("msim:hit", "Hit", DockTone.Plain, false, Sim(CombatEventKind.Hit, 0)),
            ("msim:crit", "Crit", DockTone.Plain, false, Sim(CombatEventKind.CritHit, 1)),
            ("msim:chg", "Charged", DockTone.Plain, false, Sim(CombatEventKind.Hit, (int)CritOverflow.HitChargedAttackFlag)),
            ("msim:fin", "Finisher", DockTone.Plain, false, Sim(CombatEventKind.Hit, (int)CritOverflow.HitComboFinisherFlag)),
            ("msim:rng", "Ranged", DockTone.Plain, false, Sim(CombatEventKind.Hit, (int)CritOverflow.HitRangedAttackFlag)));
        y = TrainButtonRow(dl, ix0, ix1, y, 26f * s, s,
            ("msim:skill", "Skill", DockTone.Plain, false, Sim(CombatEventKind.SkillHit, 1)),
            ("msim:link", "Link", DockTone.Plain, false, Sim(CombatEventKind.Hit, (int)CritOverflow.HitLinkAttackFlag)),
            ("msim:sba", "SBA", DockTone.Plain, false, Sim(CombatEventKind.SbaHit, 1)),
            ("msim:dmg", "Get hit", DockTone.Plain, false, Sim(CombatEventKind.Damaged, 0)),
            ("msim:clr", "Remove all", DockTone.Danger, false, () => PostTraining(TrainingCommandKind.ClearMasteries, slot))) + 4f * s;

        var defs = SkillMasteryCatalog.GetForHero(kit);
        float view = bottom - y;
        if (view <= 0) return bottom;
        float font = Font.Caption * s, line = 17f * s, cardGap = 7f * s, cardRight = ix1 - 11f * s;
        float textW = Math.Max(s, cardRight - ix0 - 24f * s);
        var tiers = defs.Select(d => new[]
        {
            Wrap(_small, font, $"1  {d.Tier1Title}: {d.Tier1Desc}", textW),
            Wrap(_small, font, $"2  {d.Tier2Title}: {d.Tier2Desc}", textW),
            Wrap(_small, font, $"3  {d.Tier3Title}: {d.Tier3Desc}", textW)
        }).ToArray();
        var heights = tiers.Select(card => 66f * s + card.Sum(lines => lines.Count) * line + 10f * s).ToArray();
        float contentH = heights.Sum() + (defs.Length - 1) * cardGap;
        _trainingMasteryViewport = new Vector4(ix0, y, ix1, bottom);
        _trainingMasteryScrollLimit = Math.Max(0, (contentH - view) / s);
        _trainingMasteryScroll = Math.Clamp(_trainingMasteryScroll, 0, _trainingMasteryScrollLimit);

        float top = y;
        dl.PushClipRect(new(ix0, top), new(ix1, bottom), true);
        y -= _trainingMasteryScroll * s;
        for (int i = 0; i < defs.Length; i++)
        {
            var def = defs[i];
            int style = (int)def.Style;
            var slotView = member?.Masteries is { Length: > 0 } arr && style < arr.Length ? arr[style] : null;
            int rank = slotView?.Rank ?? 0;
            var state = rank >= SkillMasteryCatalog.MaxRank ? DockRowState.Max : rank > 0 ? DockRowState.On : DockRowState.Off;
            DockRow(dl, new(ix0, y), new(cardRight, y + heights[i]), s, state);
            float left = TrainStepper(dl, $"ms:{style}", cardRight - 6f * s, y + 20f * s, s, rank == 0 ? "Off" : $"Tier {rank}", state,
                () => PostTraining(TrainingCommandKind.SetMasteryRank, slot, style, Math.Max(0, rank - 1)),
                () => PostTraining(TrainingCommandKind.SetMasteryRank, slot, style, Math.Min(SkillMasteryCatalog.MaxRank, rank + 1)),
                state == DockRowState.Max ? "Off" : "Max", 42f * s,
                () => PostTraining(TrainingCommandKind.SetMasteryRank, slot, style, state == DockRowState.Max ? 0 : SkillMasteryCatalog.MaxRank), _trainingMasteryViewport);
            float x = ix0 + 12f * s;
            uint styleCol = Lerp(MasteryStyleColor(def.Style), White, 0.25f);
            string label = SkillMasteryCatalog.StyleLabel(def.Style);
            Text(dl, _body, Font.Label * s, new(x, y + 11f * s), styleCol, label);
            float nameX = x + Measure(_body, Font.Label * s, label).X + 9f * s;
            Text(dl, _body, Font.Label * s, new(nameX, y + 11f * s), DockRowText(state), FitText(_body, Font.Label * s, def.Name, left - nameX));

            string live = rank == 0 ? "" : string.IsNullOrEmpty(slotView!.StatusText) ? "Ready  ·  " : $"{slotView.StatusText}  ·  ";
            string procs = $"{slotView?.TriggerCount ?? 0} procs";
            Text(dl, _small, font, new(x, y + 39f * s), rank > 0 ? CyanBright : HudSoft,
                FitText(_small, font, live + def.TriggerLabel, textW - Measure(_small, font, procs).X - 10f * s));
            AlignRight(dl, _small, font, new(cardRight - 10f * s, y + 39f * s), HudSoft, procs);
            float ty = y + 61f * s;
            for (int t = 0; t < tiers[i].Length; t++, ty += 4f * s)
                foreach (string text in tiers[i][t])
                {
                    Text(dl, _small, font, new(x, ty), rank > t ? HudText : HudSoft, text);
                    ty += line;
                }
            y += heights[i] + cardGap;
        }
        dl.PopClipRect();
        DockScrollbar(dl, ix1 - 5f * s, ix1, top, bottom, s, _trainingMasteryScroll, _trainingMasteryScrollLimit, contentH);
        return Math.Min(top + contentH, bottom);
    }

    private float DrawTrainingEventsTab(ImDrawListPtr dl, float ix0, float ix1, float y, float s, HudState hud, TrainingSandboxState sandbox)
    {
        float h = 34f * s;
        y = DockSection(dl, ix0, ix1, y, s, "Open a screen", "Everything is free here");
        y = TrainButtonRow(dl, ix0, ix1, y, h, s,
            ("ev:draft", "Level-up draft", DockTone.Action, false, () => PostTraining(TrainingCommandKind.OpenDraft)),
            ("ev:brief", "Run briefing (F4)", DockTone.Action, false, () =>
            {
                PlaySfx(SfxTab);
                post(new HudCommand(hud.OfferId, HudAction.ToggleBriefing, 0));
            }));
        y = TrainButtonRow(dl, ix0, ix1, y, h, s,
            ("ev:rolan1", "Rolan: EX only", DockTone.Action, false, () => PostTraining(TrainingCommandKind.OpenRolanPhase1)),
            ("ev:rolan2", "Rolan: full shop", DockTone.Action, false, () => PostTraining(TrainingCommandKind.OpenRolanPhase2))) + 8f * s;

        y = DockSection(dl, ix0, ix1, y, s, "Place on the deck");
        y = TrainButtonRow(dl, ix0, ix1, y, h, s,
            ("ev:chest", "Treasure chest", DockTone.Action, false, () => PostTraining(TrainingCommandKind.DropChest)),
            ("ev:xp", "8 XP shards", DockTone.Action, false, () => PostTraining(TrainingCommandKind.DropXpShards)));
        y = TrainButtonRow(dl, ix0, ix1, y, h, s,
            ("ev:siero", "Sierokarte", DockTone.Action, false, () => PostTraining(TrainingCommandKind.SummonSierokarte)),
            ("ev:hist", "Historiath", DockTone.Action, false, () => PostTraining(TrainingCommandKind.SummonHistoriath))) + 8f * s;

        y = DockSection(dl, ix0, ix1, y, s, "Foes, Lv. 200", $"{sandbox.SpawnedMobCount} alive");
        y = TrainButtonRow(dl, ix0, ix1, y, h, s,
            ("mob:gob5", "5 goblins", DockTone.Action, false, () => PostTraining(TrainingCommandKind.SpawnGoblins, 5)),
            ("mob:clr", "Remove all foes", DockTone.Danger, false, () => PostTraining(TrainingCommandKind.ClearSpawnedMobs)));
        var bosses = TrainingSandbox.TestBosses;
        const int cols = 3;
        float gap = 5f * s, colW = (ix1 - ix0 - gap * (cols - 1)) / cols;
        for (int b = 0; b < bosses.Length; b++)
        {
            var (model, name) = bosses[b];
            var p = new Vector2(ix0 + b % cols * (colW + gap), y + b / cols * (h + gap));
            TrainButton(dl, $"boss:{model:x4}", p, p + new Vector2(colW, h), s, name, DockTone.Action, false, () => PostTraining(TrainingCommandKind.SpawnBoss, model));
        }
        y += (bosses.Length + cols - 1) / cols * (h + gap) + 8f * s;

        y = DockSection(dl, ix0, ix1, y, s, "View");
        (string, string, DockTone, bool, Action) camera = ("ev:cam", sandbox.CameraZoomEnabled ? "Survivors camera: On" : "Survivors camera: Off", DockTone.Plain, sandbox.CameraZoomEnabled, () => PostTraining(TrainingCommandKind.ToggleCameraZoom));
        return DeveloperTools
            ? TrainButtonRow(dl, ix0, ix1, y, h, s, camera, ("ev:anim", "Animation Studio (F7)", DockTone.Plain, false, OpenAnimDebugStudio))
            : TrainButtonRow(dl, ix0, ix1, y, h, s, camera);
    }

    /// <summary>Set by "DeveloperTools" in survivors.config.json: F6, F7 and Max Progress. Players get none of them.</summary>
    public bool DeveloperTools { get; set; }

    /// <summary>The only actions in this window that write the player's profile. Each asks before it runs.</summary>
    private float DrawTrainingSaveTab(ImDrawListPtr dl, float ix0, float ix1, float y, float s)
    {
        y = Paragraph(dl, _body, Font.Label * s, new(ix0, y + 2f * s), ix1 - ix0, HudText,
            $"The other tabs are forgotten when you end training. {(DeveloperTools ? "These two actions change" : "This changes")} your real Survivors progress. Your Relink save is never touched.", 1.3f, 4) + 14f * s;
        if (DeveloperTools) y = SaveCard(TrainingCommandKind.MaxMetaProgress, "Max progress", "Buys every Shop rank, opens every unlock and raises your gold to at least 100,000.",
            "Max Progress", "Yes, Max Progress", DockTone.Reward);
        return SaveCard(TrainingCommandKind.ResetMetaProgress, "Reset progress", "Erases your gold, Shop ranks, unlocks, runs and records. You can't undo this.",
            "Reset Progress", "Yes, Erase It", DockTone.Danger);

        float SaveCard(TrainingCommandKind kind, string title, string text, string button, string confirm, DockTone tone)
        {
            string id = kind == TrainingCommandKind.MaxMetaProgress ? "save:max" : "save:reset";
            bool asking = (PreviewTrainingAsk ?? _trainingSaveAsk) == kind;
            float h = 146f * s;
            DockRow(dl, new(ix0, y), new(ix1, y + h), s, DockRowState.Off);
            if (asking) dl.AddRect(new(ix0, y), new(ix1, y + h), tone == DockTone.Danger ? CrimsonBright : GoldBright, 2f * s, ImDrawFlags.None, 1.8f * s);
            TextBold(dl, _body, Font.Body * s, new(ix0 + 14f * s, y + 12f * s), tone == DockTone.Danger ? CrimsonBright : GoldBright, title, 0.5f * s);
            Paragraph(dl, _body, Font.Label * s, new(ix0 + 14f * s, y + 40f * s), ix1 - ix0 - 28f * s, HudText, text, 1.25f, 3);
            float by = y + h - 46f * s;
            if (asking)
                TrainButtonRow(dl, ix0 + 14f * s, ix1 - 14f * s, by, 34f * s, s,
                    ("save:cancel", "Cancel", DockTone.Plain, false, () => { _trainingSaveAsk = null; _trainingFocus = null; PlaySfx(UiCue.Close); }),
                    (id, confirm, tone, true, () => { _trainingSaveAsk = null; _trainingFocus = null; PostTraining(kind); }));
            else
                TrainButton(dl, id + ":ask", new(ix0 + 14f * s, by), new(ix1 - 14f * s, by + 34f * s), s, button, tone, false,
                    () => { _trainingSaveAsk = kind; PlaySfx(SfxTab); });
            return y + h + 12f * s;
        }
    }

    /// <summary>Icon and name of a spell or passive row.</summary>
    private void TrainRowName(ImDrawListPtr dl, Vector2 p, float rowH, float right, float s, string name, DockRowState state)
    {
        float icon = Math.Min(34f * s, rowH - 6f * s), x = p.X + 11f * s;
        Icon(dl, name, new(x, p.Y + (rowH - icon) * 0.5f), icon, AccentFor(name), state == DockRowState.Off ? 0.5f : 1f);
        x += icon + 8f * s;
        Text(dl, _body, Font.Label * s, new(x, p.Y + (rowH - Font.Label * s) * 0.5f - 1.5f * s), DockRowText(state), FitText(_body, Font.Label * s, name, right - x));
    }

    private void TrainButton(ImDrawListPtr dl, string id, Vector2 min, Vector2 max, float s, string label, DockTone tone,
        bool active, Action onClick, float font = Font.Caption, Vector4? clip = null)
    {
        var hit = new Vector4(min.X, min.Y, max.X, max.Y);
        if (clip is { } c)
            hit = new Vector4(Math.Max(min.X, c.X), Math.Max(min.Y, c.Y), Math.Min(max.X, c.Z), Math.Min(max.Y, c.W));
        if (hit.X < hit.Z && hit.Y < hit.W)
            _trainingButtons.Add(new TrainingHitButton(id, hit, onClick));
        DockButton(dl, min, max, s, label, tone, active, (_trainingFocus ?? _trainingHoveredBtn) == id, font);
    }
}
