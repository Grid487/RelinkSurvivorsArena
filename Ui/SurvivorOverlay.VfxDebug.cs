using System.Numerics;
using System.Runtime.InteropServices;
using ImGuiNET;

namespace ChaosSurvivors.Ui;

/// <summary>
/// Non-blocking in-game VFX / Effect Picker Debug Menu (toggled with F6 in any game state: Folca, Training,
/// any mission, or Survivors) with a docked right-side Scouting Notepad that saves directly to the game directory.
/// Leaves the center 3D viewport unobstructed so live effects remain crisp while browsing and writing notes.
/// </summary>
internal sealed unsafe partial class SurvivorOverlay
{
    private const int VfxOwnersPerPage = 6;
    private const int VfxEffectsCols = 4;
    private const int VfxEffectsRows = 6;
    private const int VfxEffectsPerPage = VfxEffectsCols * VfxEffectsRows;
    private const float VfxRepeatIntervalSeconds = 2.5f;
    private const float VfxTourIntervalSeconds = 2.0f;
    private const float NoteKeyRepeatDelay = 0.38f;
    private const float NoteKeyRepeatRate = 0.042f;

    private static readonly float[] VfxDistances = [3.5f, 6.5f, 10.0f, 14.0f];
    private static readonly float[] VfxHeights = [0.0f, 1.5f, 3.0f];

    // 0 = Off, 1 = Repeat current, 2 = Auto-Tour (steps next every 2s)
    private int _vfxLoopMode;
    private bool _vfxDebugOpen;
    private bool _lastF6Down;
    private int _vfxCategoryIdx;
    private int _vfxTierFilterIdx;
    private int _vfxOwnerIdx;
    private int _vfxOwnerPage;
    private int _vfxEffectIdx;
    private int _vfxEffectPage;
    private int _vfxDistIdx = 1; // 6.5m default
    private int _vfxHeightIdx;   // 0.0m default
    private bool _vfxAutoRepeat; // kept for back-compat field access (mirrored with _vfxLoopMode != 0)
    private float _vfxRepeatTimer;
    private int _vfxBookmarkCount;
    private string _vfxBookmarkFeedback = string.Empty;
    private float _vfxBookmarkFeedbackAge = 99f;
    private string? _vfxHoveredBtn;
    private Vector2 _vfxMousePos = new(-1f, -1f);
    private readonly List<VfxHitButton> _vfxButtons = new(96);

    // Docked Right-Side Scouting Notepad state
    private VfxScoutingNotepad? _vfxNotepad;
    private bool _vfxNotepadOpen;
    private bool _vfxNotepadFocused;
    private bool _vfxNotepadDragging;
    private bool _vfxNotepadClearArmed;
    private int _vfxNotepadScrollLine;
    private Vector4 _vfxNotepadEditorRect;
    private float _vfxNotepadTextTop;
    private float _vfxNotepadLineHeight = 18f;
    private float _vfxNotepadTextStartX;
    private float _vfxNotepadTextWidth = 440f;
    private float _vfxNotepadFontSize = 14f;
    private int _vfxNotepadVisibleLines = 18;
    private readonly List<VisualNoteLine> _vfxWrappedLines = new(64);
    private readonly bool[] _vfxPrevKeys = new bool[256];
    private bool _vfxCtrlDown;
    private bool _vfxCtrlHadCombo;
    private int _vfxRepeatVk;
    private float _vfxRepeatKeyTimer;
    private float _vfxCaretBlink;
    private float _vfxLastNoteClickTime = -10f;
    private Vector2 _vfxLastNoteClickPos;

    private readonly record struct VfxHitButton(string Id, Vector4 Rect, Action OnClick);
    private readonly record struct VisualNoteLine(int LogicalLine, int StartCol, int EndCol, string Text, bool IsFirstWrap, bool IsTagLine);

    private VfxScoutingNotepad Notepad
    {
        get
        {
            if (_vfxNotepad is null)
            {
                _vfxNotepad = new VfxScoutingNotepad(
                    VfxScoutingNotepad.ResolveDefaultPath(Environment.ProcessPath, modDirectory));
                _vfxNotepad.EnsureLoaded();
            }
            return _vfxNotepad;
        }
    }

    private VfxBankEntry? CurrentVfxBank(out VfxBankEntry[] banks)
    {
        _vfxCategoryIdx = Math.Clamp(_vfxCategoryIdx, 0, VfxCatalog.Categories.Length - 1);
        banks = VfxCatalog.ByCategory(VfxCatalog.Categories[_vfxCategoryIdx]);
        if (banks.Length == 0) return null;
        _vfxOwnerIdx = Math.Clamp(_vfxOwnerIdx, 0, banks.Length - 1);
        return banks[_vfxOwnerIdx];
    }

    private int[] CurrentFilteredEffects(VfxBankEntry? bank) =>
        VfxCatalog.FilterEffectIds(bank, _vfxTierFilterIdx);

    private void TriggerCurrentVfxPreview()
    {
        var bank = CurrentVfxBank(out _);
        var effIds = CurrentFilteredEffects(bank);
        if (bank is null || effIds.Length == 0) return;
        _vfxEffectIdx = Math.Clamp(_vfxEffectIdx, 0, effIds.Length - 1);
        int estId = effIds[_vfxEffectIdx];
        onVfxPreview?.Invoke(new VfxPreviewRequest(
            bank.ObjectId,
            bank.BankCode,
            bank.OwnerName,
            estId,
            VfxDistances[_vfxDistIdx],
            VfxHeights[_vfxHeightIdx]));
        _vfxRepeatTimer = 0f;
    }

    private void BookmarkCurrentVfx()
    {
        var bank = CurrentVfxBank(out _);
        var effIds = CurrentFilteredEffects(bank);
        if (bank is null || effIds.Length == 0) return;
        _vfxEffectIdx = Math.Clamp(_vfxEffectIdx, 0, effIds.Length - 1);
        int estId = effIds[_vfxEffectIdx];
        string line = VfxCatalog.FormatPickLine(bank, estId, VfxDistances[_vfxDistIdx], VfxHeights[_vfxHeightIdx]);
        Log.Info(line);
        try
        {
            if (!string.IsNullOrWhiteSpace(modDirectory))
                File.AppendAllText(Path.Combine(modDirectory, "vfx_picks.txt"), line + Environment.NewLine);
        }
        catch { /* survivors.log already captured the pick line. */ }
        _vfxBookmarkCount++;
        _vfxBookmarkFeedback = $"Logged #{_vfxBookmarkCount}: {bank.BankCode} #{estId} - {VfxCatalog.DescribeEffect(bank, estId)}";
        _vfxBookmarkFeedbackAge = 0f;
        PlaySfx(SfxDecide);
    }

    private void StampCurrentVfxToNotepad()
    {
        var bank = CurrentVfxBank(out _);
        var effIds = CurrentFilteredEffects(bank);
        if (bank is null || effIds.Length == 0) return;
        _vfxEffectIdx = Math.Clamp(_vfxEffectIdx, 0, effIds.Length - 1);
        int estId = effIds[_vfxEffectIdx];

        // Pause Auto-Tour so the effect you're writing about stays selected.
        if (_vfxLoopMode == 2)
        {
            _vfxLoopMode = 0;
            _vfxAutoRepeat = false;
        }
        _vfxNotepadOpen = true;
        _vfxNotepadFocused = true;
        _vfxNotepadClearArmed = false;
        Notepad.StampVfx(bank, estId, VfxDistances[_vfxDistIdx], VfxHeights[_vfxHeightIdx]);
        EnsureCaretVisible();
        _vfxCaretBlink = 0f;
        PlaySfx(SfxDecide);
    }

    private void StepVfxEffect(int delta, bool playImmediately)
    {
        var bank = CurrentVfxBank(out _);
        var effIds = CurrentFilteredEffects(bank);
        if (bank is null || effIds.Length == 0) return;
        _vfxEffectIdx = (_vfxEffectIdx + delta % effIds.Length + effIds.Length) % effIds.Length;
        _vfxEffectPage = _vfxEffectIdx / VfxEffectsPerPage;
        if (playImmediately) TriggerCurrentVfxPreview();
    }

    private void ToggleVfxNotepad(bool focusWhenOpening = true)
    {
        _vfxNotepadOpen = !_vfxNotepadOpen;
        _vfxNotepadClearArmed = false;
        if (_vfxNotepadOpen)
        {
            _ = Notepad;
            _vfxNotepadFocused = focusWhenOpening;
            EnsureCaretVisible();
            _vfxCaretBlink = 0f;
            if (_vfxLoopMode == 2)
            {
                _vfxLoopMode = 0;
                _vfxAutoRepeat = false;
            }
        }
        else
        {
            _vfxNotepadFocused = false;
        }
        PlaySfx(SfxTab);
    }

    /// <summary>Handles Esc while the F6 VFX dock is active: unfocus Notepad -> close Notepad -> close F6 dock.</summary>
    private bool HandleVfxEscape()
    {
        if (_vfxNotepadOpen && _vfxNotepadFocused)
        {
            _vfxNotepadFocused = false;
            _vfxNotepadClearArmed = false;
            PlaySfx(SfxHover);
            return true;
        }
        if (_vfxNotepadOpen)
        {
            _vfxNotepadOpen = false;
            _vfxNotepadFocused = false;
            _vfxNotepadClearArmed = false;
            PlaySfx(SfxHover);
            return true;
        }
        return false;
    }

    private void PollVfxDebugInput(Vector2 displaySize, float dt)
    {
        if (_vfxBookmarkFeedbackAge < 10f && dt > 0f)
            _vfxBookmarkFeedbackAge += dt;
        if (dt > 0f)
            _vfxCaretBlink += dt;

        _vfxAutoRepeat = _vfxLoopMode != 0;
        if (_vfxLoopMode != 0 && dt > 0f)
        {
            float interval = _vfxLoopMode == 2 ? VfxTourIntervalSeconds : VfxRepeatIntervalSeconds;
            _vfxRepeatTimer += dt;
            if (_vfxRepeatTimer >= interval)
            {
                if (_vfxLoopMode == 2)
                    StepVfxEffect(+1, playImmediately: true);
                else
                    TriggerCurrentVfxPreview();
            }
        }

        var mouse = ReadMouseInDisplaySpace(displaySize);
        _vfxMousePos = mouse;

        string? hovered = null;
        VfxHitButton? hoveredBtn = null;
        foreach (var btn in _vfxButtons)
        {
            if (Inside(btn.Rect, mouse))
            {
                hovered = btn.Id;
                hoveredBtn = btn;
                break;
            }
        }
        if (hovered is not null && hovered != _vfxHoveredBtn)
            PlayHoverSfx();
        _vfxHoveredBtn = hovered;

        bool lmbDown = Down(0x01);
        bool lmbPressed = lmbDown && (_lastControls & Controls.MouseLeft) == 0;
        if (!lmbDown)
            _vfxNotepadDragging = false;

        if (lmbPressed)
        {
            if (_vfxNotepadOpen && Inside(_vfxNotepadEditorRect, mouse))
            {
                _vfxNotepadFocused = true;
                _vfxNotepadClearArmed = false;
                _vfxCaretBlink = 0f;
                bool isDoubleClick = (_animTime - _vfxLastNoteClickTime) <= 0.36f &&
                    Vector2.DistanceSquared(mouse, _vfxLastNoteClickPos) <= 64f;
                _vfxLastNoteClickTime = _animTime;
                _vfxLastNoteClickPos = mouse;

                if (isDoubleClick)
                {
                    PlaceCaretFromClick(mouse, extendSelection: false);
                    Notepad.SelectWordAtCaret();
                    _vfxNotepadDragging = false;
                }
                else
                {
                    bool shiftHeld = Down(0x10);
                    PlaceCaretFromClick(mouse, extendSelection: shiftHeld);
                    _vfxNotepadDragging = true;
                }
            }
            else if (hoveredBtn is { } hit)
            {
                _vfxNotepadDragging = false;
                if (!hit.Id.StartsWith("note:", StringComparison.Ordinal))
                    _vfxNotepadFocused = false;
                if (hit.Id != "note:clear")
                    _vfxNotepadClearArmed = false;
                hit.OnClick();
            }
            else
            {
                _vfxNotepadDragging = false;
                _vfxNotepadFocused = false;
                _vfxNotepadClearArmed = false;
            }
        }
        else if (lmbDown && _vfxNotepadDragging && _vfxNotepadOpen && _vfxNotepadFocused)
        {
            PlaceCaretFromClick(mouse, extendSelection: true);
            _vfxCaretBlink = 0f;
        }

        // Sync text-input window property immediately so Free Cam's 120Hz thread never reads a stale focus state.
        SyncTextInputProperty(_window, _vfxDebugOpen && _vfxNotepadOpen && _vfxNotepadFocused);

        PollVfxKeyboard(dt);
        SyncTextInputProperty(_window, _vfxDebugOpen && _vfxNotepadOpen && _vfxNotepadFocused);
    }

    private void PlaceCaretFromClick(Vector2 mouse, bool extendSelection)
    {
        var pad = Notepad;
        float topY = _vfxNotepadTextTop > 0f ? _vfxNotepadTextTop : _vfxNotepadEditorRect.Y + 22f;
        float relY = mouse.Y - topY;
        int clickedVisual = _vfxNotepadScrollLine + Math.Max(0, (int)(relY / Math.Max(1f, _vfxNotepadLineHeight)));
        if (_vfxWrappedLines.Count == 0)
            RebuildWrappedNoteLines(pad.GetLines(), _vfxNotepadTextWidth, _vfxNotepadFontSize);
        if (_vfxWrappedLines.Count == 0) { pad.SetCaretFromLineCol(0, 0, extendSelection); return; }

        int vIdx = Math.Clamp(clickedVisual, 0, _vfxWrappedLines.Count - 1);
        var v = _vfxWrappedLines[vIdx];
        string seg = v.Text;
        float targetX = mouse.X - _vfxNotepadTextStartX;
        int bestOffset = seg.Length;
        float fsz = Math.Max(11f, _vfxNotepadFontSize);
        for (int c = 0; c <= seg.Length; c++)
        {
            float w = Measure(_small, fsz, seg[..c]).X;
            if (w >= targetX)
            {
                bestOffset = c;
                if (c > 0)
                {
                    float prevW = Measure(_small, fsz, seg[..(c - 1)]).X;
                    if (targetX - prevW < w - targetX) bestOffset = c - 1;
                }
                break;
            }
        }
        pad.SetCaretFromLineCol(v.LogicalLine, v.StartCol + bestOffset, extendSelection);
    }

    private void RebuildWrappedNoteLines(string[] logicalLines, float maxW, float fsz)
    {
        _vfxWrappedLines.Clear();
        float width = Math.Max(80f, maxW);
        for (int li = 0; li < logicalLines.Length; li++)
        {
            string line = logicalLines[li];
            bool isTag = line.StartsWith('[');
            if (line.Length == 0)
            {
                _vfxWrappedLines.Add(new VisualNoteLine(li, 0, 0, string.Empty, IsFirstWrap: true, isTag));
                continue;
            }
            int pos = 0;
            bool first = true;
            while (pos < line.Length)
            {
                int rem = line.Length - pos;
                if (Measure(_small, fsz, line[pos..]).X <= width)
                {
                    _vfxWrappedLines.Add(new VisualNoteLine(li, pos, line.Length, line[pos..], first, isTag));
                    break;
                }
                // Find largest prefix fitting inside width, preferring a space break.
                int lo = 1, hi = rem;
                while (lo < hi)
                {
                    int mid = (lo + hi + 1) / 2;
                    if (Measure(_small, fsz, line.Substring(pos, mid)).X <= width) lo = mid;
                    else hi = mid - 1;
                }
                int take = Math.Max(1, lo);
                int breakAt = -1;
                for (int k = pos + take; k > pos; k--)
                {
                    if (line[k - 1] == ' ') { breakAt = k - pos; break; }
                }
                if (breakAt > 0 && breakAt >= take / 2)
                    take = breakAt;
                _vfxWrappedLines.Add(new VisualNoteLine(li, pos, pos + take, line.Substring(pos, take), first, isTag));
                pos += take;
                first = false;
            }
        }
    }

    private int FindCaretVisualRow(int caretLine, int caretCol)
    {
        int fallback = 0;
        for (int i = 0; i < _vfxWrappedLines.Count; i++)
        {
            var v = _vfxWrappedLines[i];
            if (v.LogicalLine != caretLine) continue;
            fallback = i;
            bool isLastWrapOfLine = i + 1 >= _vfxWrappedLines.Count || _vfxWrappedLines[i + 1].LogicalLine != caretLine;
            if (caretCol >= v.StartCol && (caretCol < v.EndCol || (isLastWrapOfLine && caretCol <= v.EndCol)))
                return i;
        }
        return fallback;
    }

    private void PollVfxKeyboard(float dt)
    {
        bool shift = Down(0x10);
        bool ctrl = Down(0x11);
        bool alt = Down(0x12);

        if (_vfxNotepadOpen && _vfxNotepadFocused)
        {
            PollNotepadTyping(dt, shift, ctrl, alt);
            return;
        }

        // Non-typing scouting shortcuts while F6 dock is open (only trigger on fresh key edge).
        bool Edge(int vk)
        {
            bool now = Down(vk);
            bool fired = now && !_vfxPrevKeys[vk];
            _vfxPrevKeys[vk] = now;
            return fired;
        }

        // Sync typing keys so focusing Notepad later never emits stale held edges.
        for (int vk = 0x08; vk <= 0xDE; vk++)
        {
            if (vk is 0x20 or 0x25 or 0x27 or 0x4E or 0x42 or 0x53) continue;
            _vfxPrevKeys[vk] = Down(vk);
        }

        if (ctrl && Edge(0x53) && _vfxNotepadOpen) // Ctrl+S even when unfocused
        {
            _vfxCtrlHadCombo = true;
            if (Notepad.SaveToDisk()) PlaySfx(SfxDecide);
            else PlaySfx(SfxError);
            return;
        }
        // Pressing Ctrl alone (without Ctrl+S) clears active preview VFX in F6.
        if (ctrl)
        {
            if (!_vfxCtrlDown)
            {
                _vfxCtrlDown = true;
                _vfxCtrlHadCombo = false;
            }
            if (Down(0x53) || alt) _vfxCtrlHadCombo = true;
            return;
        }
        if (_vfxCtrlDown)
        {
            bool clear = !_vfxCtrlHadCombo;
            _vfxCtrlDown = false;
            _vfxCtrlHadCombo = false;
            if (clear)
            {
                onVfxClear?.Invoke();
                PlaySfx(SfxHover);
                return;
            }
        }
        if (alt) return;

        if (Edge(0x25)) { StepVfxEffect(-1, playImmediately: true); PlaySfx(SfxHover); } // Left
        else if (Edge(0x27)) { StepVfxEffect(+1, playImmediately: true); PlaySfx(SfxHover); } // Right
        else if (Edge(0x20)) { TriggerCurrentVfxPreview(); PlaySfx(SfxDecide); } // Space
        else if (Edge(0x4E)) { ToggleVfxNotepad(focusWhenOpening: true); } // N
        else if (Edge(0x42)) { StampCurrentVfxToNotepad(); } // B = quick stamp into notepad
    }

    private static bool IsNonTypingModifierOrSystemVk(int vk) =>
        vk is (>= 0x10 and <= 0x15) // Shift, Ctrl, Alt, Pause, CapsLock, IME
            or 0x1B                 // Escape (handled by PollInputCore)
            or (>= 0x5B and <= 0x5D)// LWin, RWin, Apps
            or (>= 0x70 and <= 0x87)// F1..F24
            or 0x90 or 0x91         // NumLock, ScrollLock
            or (>= 0xA0 and <= 0xA5);// LShift..RAlt

    private static bool IsRepeatableNotepadKey(int vk, bool ctrl, bool alt)
    {
        if (alt) return false;
        // Navigation and deletion keys repeat smoothly even while Ctrl/Shift are held (e.g. Ctrl+Shift+Left/Right).
        if (vk is 0x08 or 0x2E or 0x21 or 0x22 or 0x23 or 0x24 or 0x25 or 0x26 or 0x27 or 0x28)
            return true;
        // Printable keys repeat only without Ctrl so Ctrl+A/C/X/V/S/Z/Y stay one-shot.
        return !ctrl;
    }

    private void PollNotepadTyping(float dt, bool shift, bool ctrl, bool alt)
    {
        var pad = Notepad;
        int lastPressedVk = 0;

        for (int vk = 0x08; vk <= 0xDE; vk++)
        {
            if (IsNonTypingModifierOrSystemVk(vk))
            {
                _vfxPrevKeys[vk] = Down(vk);
                continue;
            }
            bool now = Down(vk);
            bool prev = _vfxPrevKeys[vk];
            _vfxPrevKeys[vk] = now;
            if (now && !prev)
            {
                lastPressedVk = vk;
                DispatchNotepadKey(pad, vk, shift, ctrl, alt);
            }
        }

        if (lastPressedVk != 0)
        {
            _vfxRepeatVk = IsRepeatableNotepadKey(lastPressedVk, ctrl, alt) ? lastPressedVk : 0;
            _vfxRepeatKeyTimer = -NoteKeyRepeatDelay;
            return;
        }

        if (_vfxRepeatVk != 0)
        {
            if (!Down(_vfxRepeatVk) || !IsRepeatableNotepadKey(_vfxRepeatVk, ctrl, alt))
            {
                _vfxRepeatVk = 0;
                _vfxRepeatKeyTimer = 0f;
            }
            else if (dt > 0f)
            {
                _vfxRepeatKeyTimer += dt;
                while (_vfxRepeatKeyTimer >= NoteKeyRepeatRate)
                {
                    _vfxRepeatKeyTimer -= NoteKeyRepeatRate;
                    DispatchNotepadKey(pad, _vfxRepeatVk, shift, ctrl, alt);
                }
            }
        }
    }

    private void DispatchNotepadKey(VfxScoutingNotepad pad, int vk, bool shift, bool ctrl, bool alt)
    {
        _vfxCaretBlink = 0f;
        if (ctrl && !alt)
        {
            switch (vk)
            {
                case 0x41: // Ctrl+A -> Select All
                    pad.SelectAll();
                    return;
                case 0x43: // Ctrl+C -> Copy selection (or entire note if no selection)
                {
                    string copy = pad.HasSelection ? pad.SelectedText : pad.Text;
                    if (!string.IsNullOrEmpty(copy) && SetClipboardText(copy))
                    {
                        pad.SetStatus(pad.HasSelection ? $"Copied {copy.Length} char(s)" : $"Copied entire note ({copy.Length} ch)");
                        PlaySfx(SfxHover);
                    }
                    return;
                }
                case 0x58: // Ctrl+X -> Cut selection
                    if (pad.HasSelection)
                    {
                        string cut = pad.CutSelection();
                        SetClipboardText(cut);
                        EnsureCaretVisible();
                        PlaySfx(SfxHover);
                    }
                    return;
                case 0x56: // Ctrl+V -> Paste clipboard text (replaces active selection)
                {
                    string clip = ReadClipboardText();
                    if (!string.IsNullOrEmpty(clip))
                    {
                        pad.InsertText(clip);
                        EnsureCaretVisible();
                    }
                    return;
                }
                case 0x53: // Ctrl+S -> Save
                    if (pad.SaveToDisk()) PlaySfx(SfxDecide);
                    else PlaySfx(SfxError);
                    return;
                case 0x5A: // Ctrl+Z -> Undo (Ctrl+Shift+Z -> Redo)
                    if (shift ? pad.Redo() : pad.Undo())
                        EnsureCaretVisible();
                    return;
                case 0x59: // Ctrl+Y -> Redo
                    if (pad.Redo())
                        EnsureCaretVisible();
                    return;
                case 0x08: // Ctrl+Backspace -> delete previous word / selection
                    pad.BackspaceWord();
                    EnsureCaretVisible();
                    return;
                case 0x2E: // Ctrl+Delete -> delete next word / selection
                    pad.DeleteWord();
                    EnsureCaretVisible();
                    return;
                case 0x25: // Ctrl+Left / Ctrl+Shift+Left -> word jump / word block select
                    pad.MoveWordLeft(select: shift);
                    EnsureCaretVisible();
                    return;
                case 0x27: // Ctrl+Right / Ctrl+Shift+Right -> word jump / word block select
                    pad.MoveWordRight(select: shift);
                    EnsureCaretVisible();
                    return;
                case 0x24: // Ctrl+Home / Ctrl+Shift+Home -> document start
                    pad.MoveDocHome(select: shift);
                    EnsureCaretVisible();
                    return;
                case 0x23: // Ctrl+End / Ctrl+Shift+End -> document end
                    pad.MoveDocEnd(select: shift);
                    EnsureCaretVisible();
                    return;
            }
            return;
        }
        if (alt) return;

        switch (vk)
        {
            case 0x08: pad.Backspace(); EnsureCaretVisible(); return;
            case 0x2E: pad.Delete(); EnsureCaretVisible(); return;
            case 0x0D: pad.InsertNewLine(); EnsureCaretVisible(); return;
            case 0x09: pad.InsertText("  "); EnsureCaretVisible(); return;
            case 0x25: pad.MoveCaretLeft(select: shift); EnsureCaretVisible(); return;
            case 0x27: pad.MoveCaretRight(select: shift); EnsureCaretVisible(); return;
            case 0x26: pad.MoveCaretUp(select: shift); EnsureCaretVisible(); return;
            case 0x28: pad.MoveCaretDown(select: shift); EnsureCaretVisible(); return;
            case 0x24: pad.MoveCaretHome(select: shift); EnsureCaretVisible(); return;
            case 0x23: pad.MoveCaretEnd(select: shift); EnsureCaretVisible(); return;
            case 0x21: pad.MoveCaretPage(-Math.Max(1, _vfxNotepadVisibleLines - 2), select: shift); EnsureCaretVisible(); return; // PgUp
            case 0x22: pad.MoveCaretPage(+Math.Max(1, _vfxNotepadVisibleLines - 2), select: shift); EnsureCaretVisible(); return; // PgDn
        }

        if (TryTranslateVkToChar(vk, shift, out char ch))
        {
            pad.InsertChar(ch);
            EnsureCaretVisible();
        }
    }

    private void EnsureCaretVisible()
    {
        var pad = Notepad;
        RebuildWrappedNoteLines(pad.GetLines(), _vfxNotepadTextWidth, _vfxNotepadFontSize);
        pad.GetLineCol(out int line, out int col);
        int visRow = FindCaretVisualRow(line, col);
        int vis = Math.Max(1, _vfxNotepadVisibleLines);
        if (visRow < _vfxNotepadScrollLine) _vfxNotepadScrollLine = visRow;
        else if (visRow >= _vfxNotepadScrollLine + vis) _vfxNotepadScrollLine = visRow - vis + 1;
        _vfxNotepadScrollLine = Math.Clamp(_vfxNotepadScrollLine, 0, Math.Max(0, _vfxWrappedLines.Count - vis));
    }

    private static bool TryTranslateVkToChar(int vk, bool shift, out char ch)
    {
        ch = '\0';
        byte* state = stackalloc byte[256];
        NativeMemory.Clear(state, 256);
        if (shift) { state[0x10] = 0x80; state[0xA0] = 0x80; }
        if ((GetKeyState(0x14) & 1) != 0) state[0x14] = 0x01; // Caps Lock

        uint scan = MapVirtualKeyW((uint)vk, 0);
        char* outChars = stackalloc char[4];
        int count = ToUnicode((uint)vk, scan, state, outChars, 4, 0);
        if (count >= 1)
        {
            char c = outChars[0];
            if (c >= 0x20 && c != 0x7f && c <= 0x00ff)
            {
                ch = c;
                return true;
            }
        }
        return false;
    }

    private static string ReadClipboardText()
    {
        try
        {
            if (!OpenClipboard(0)) return string.Empty;
            try
            {
                nint handle = GetClipboardData(13); // CF_UNICODETEXT
                if (handle == 0) return string.Empty;
                nint ptr = GlobalLock(handle);
                if (ptr == 0) return string.Empty;
                try { return Marshal.PtrToStringUni(ptr) ?? string.Empty; }
                finally { GlobalUnlock(handle); }
            }
            finally { CloseClipboard(); }
        }
        catch { return string.Empty; }
    }

    private static bool SetClipboardText(string text)
    {
        try
        {
            string winText = text.Replace("\r\n", "\n").Replace("\n", "\r\n");
            if (!OpenClipboard(0)) return false;
            try
            {
                if (!EmptyClipboard()) return false;
                nuint byteLen = (nuint)((winText.Length + 1) * sizeof(char));
                nint hMem = GlobalAlloc(0x0042, byteLen); // GHND (GMEM_MOVEABLE | GMEM_ZEROINIT)
                if (hMem == 0) return false;
                nint ptr = GlobalLock(hMem);
                if (ptr == 0) { GlobalFree(hMem); return false; }
                try
                {
                    fixed (char* src = winText)
                        Buffer.MemoryCopy(src, (void*)ptr, (long)byteLen, (long)(winText.Length * sizeof(char)));
                    ((char*)ptr)[winText.Length] = '\0';
                }
                finally { GlobalUnlock(hMem); }
                if (SetClipboardData(13, hMem) == 0)
                {
                    GlobalFree(hMem);
                    return false;
                }
                return true;
            }
            finally { CloseClipboard(); }
        }
        catch { return false; }
    }

    private void DrawVfxDebugPanel(ImDrawListPtr dl, Vector2 screen, float s)
    {
        _vfxButtons.Clear();

        float panelW = Math.Min(488f * s, screen.X * 0.34f);
        float panelX = 22f * s;
        float panelTop = 94f * s;
        float panelBot = Math.Min(screen.Y - 94f * s, panelTop + 900f * s);
        var pMin = new Vector2(panelX, panelTop);
        var pMax = new Vector2(panelX + panelW, panelBot);

        // Dark translucent Relink debug card (no screen dim so live 3D VFX in front of player stay crisp).
        DockPanel(dl, pMin, pMax, s);

        float ix0 = pMin.X + 14f * s;
        float ix1 = pMax.X - 14f * s;
        float iw = ix1 - ix0;
        float y = pMin.Y + 12f * s;

        // Header + Notepad toggle + Close button
        TextBold(dl, _body, Font.Value * s, new Vector2(ix0, y), HudText, "Effect Picker", s * 0.7f);
        float closeW = 80f * s;
        float noteW = 104f * s;
        bool hasUnsaved = _vfxNotepad is { Dirty: true };
        string noteLbl = hasUnsaved ? "Notepad *" : "Notepad (N)";
        DrawVfxButton(dl, "notepad_toggle", new Vector2(ix1 - closeW - noteW - 6f * s, y - 2f * s), new Vector2(ix1 - closeW - 6f * s, y + 24f * s), s,
            noteLbl, accent: true, active: _vfxNotepadOpen, () => ToggleVfxNotepad(focusWhenOpening: true));
        DrawVfxButton(dl, "close", new Vector2(ix1 - closeW, y - 2f * s), new Vector2(ix1, y + 24f * s), s, "Close (F6)", accent: false, active: false,
            () => { _vfxDebugOpen = false; _vfxLoopMode = 0; _vfxAutoRepeat = false; _vfxNotepadFocused = false; PlaySfx(SfxHover); });
        y += 26f * s;
        Text(dl, _small, Font.Caption * s, new Vector2(ix0, y), HudMuted, "Left/Right step · Space replay · Ctrl clear · N notepad · B stamp");
        y += 17f * s;
        string catalogLine = $"Catalog: {VfxCatalog.All.Length} banks · {VfxCatalog.TotalEffectCount:N0} IDs · owner/bank exact, tiers heuristic";
        Text(dl, _small, Font.Caption * s, new Vector2(ix0, y), Fade(CyanBright, 0.72f), FitText(_small, Font.Caption * s, catalogLine, iw));
        y += 17f * s;
        dl.AddLine(new Vector2(ix0, y), new Vector2(ix1, y), Fade(Cyan, 0.35f), 1f * s);
        y += 8f * s;

        // 1. Category tabs
        float catGap = 6f * s;
        float catW = (iw - catGap * (VfxCatalog.Categories.Length - 1)) / VfxCatalog.Categories.Length;
        float catH = 26f * s;
        for (int c = 0; c < VfxCatalog.Categories.Length; c++)
        {
            int catIdx = c;
            var cMin = new Vector2(ix0 + c * (catW + catGap), y);
            var cMax = cMin + new Vector2(catW, catH);
            DrawVfxButton(dl, $"cat:{c}", cMin, cMax, s, VfxCatalog.Categories[c], accent: true, active: c == _vfxCategoryIdx,
                () =>
                {
                    if (_vfxCategoryIdx != catIdx)
                    {
                        _vfxCategoryIdx = catIdx;
                        _vfxOwnerIdx = 0;
                        _vfxOwnerPage = 0;
                        _vfxEffectIdx = 0;
                        _vfxEffectPage = 0;
                        PlaySfx(SfxTab);
                    }
                });
        }
        y += catH + 6f * s;
        Text(dl, _small, Font.Caption * s, new Vector2(ix0, y), Fade(HudMuted, 0.95f),
            FitText(_small, Font.Caption * s, VfxCatalog.CategoryHint(VfxCatalog.Categories[_vfxCategoryIdx]), iw));
        y += 16f * s;

        // 2. Owner / Bank list (paged)
        var bank = CurrentVfxBank(out var banks);
        int totalOwnerPages = Math.Max(1, (banks.Length + VfxOwnersPerPage - 1) / VfxOwnersPerPage);
        _vfxOwnerPage = Math.Clamp(_vfxOwnerPage, 0, totalOwnerPages - 1);

        TextSpaced(dl, _small, Font.Caption * s, new Vector2(ix0, y + 4f * s), CyanBright, $"OWNER BANK ({banks.Length})", 1.6f * s);
        if (totalOwnerPages > 1)
        {
            var pageLbl = $"{_vfxOwnerPage + 1}/{totalOwnerPages}";
            float navW = 30f * s;
            DrawVfxButton(dl, "oprev", new Vector2(ix1 - navW * 2f - 48f * s, y), new Vector2(ix1 - navW - 48f * s, y + 22f * s), s, "<", false, false,
                () => { _vfxOwnerPage = (_vfxOwnerPage + totalOwnerPages - 1) % totalOwnerPages; PlaySfx(SfxHover); });
            Center(dl, _small, Font.Caption * s, new Vector2(ix1 - navW - 24f * s, y + 4f * s), HudSoft, pageLbl);
            DrawVfxButton(dl, "onext", new Vector2(ix1 - navW, y), new Vector2(ix1, y + 22f * s), s, ">", false, false,
                () => { _vfxOwnerPage = (_vfxOwnerPage + 1) % totalOwnerPages; PlaySfx(SfxHover); });
        }
        y += 25f * s;

        float ownerRowH = 25f * s;
        int ownerStart = _vfxOwnerPage * VfxOwnersPerPage;
        int shownOwners = Math.Min(VfxOwnersPerPage, Math.Max(0, banks.Length - ownerStart));
        for (int i = 0; i < VfxOwnersPerPage; i++)
        {
            var rMin = new Vector2(ix0, y);
            var rMax = new Vector2(ix1, y + ownerRowH - 2f * s);
            if (i < shownOwners)
            {
                int bankIndex = ownerStart + i;
                var b = banks[bankIndex];
                bool selected = bankIndex == _vfxOwnerIdx;
                string lbl = $"{b.OwnerName}   [{b.BankCode} · {b.EffectIds.Length}]";
                DrawVfxListRow(dl, $"bank:{bankIndex}", rMin, rMax, s, lbl, selected,
                    () =>
                    {
                        _vfxOwnerIdx = bankIndex;
                        _vfxEffectIdx = 0;
                        _vfxEffectPage = 0;
                        PlaySfx(SfxDecide);
                    });
            }
            else
            {
                dl.AddRectFilled(rMin, rMax, Tint(Navy18, 70), 2f * s);
            }
            y += ownerRowH;
        }
        y += 6f * s;

        // 2b. Fast Scouting Tier Filter row (skip footsteps/dust to jump straight to Big 5k+, Skill, SBA/Finisher)
        float tfGap = 4f * s;
        float tfW = (iw - tfGap * (VfxCatalog.TierFilters.Length - 1)) / VfxCatalog.TierFilters.Length;
        float tfH = 22f * s;
        for (int f = 0; f < VfxCatalog.TierFilters.Length; f++)
        {
            int fi = f;
            var fMin = new Vector2(ix0 + f * (tfW + tfGap), y);
            var fMax = fMin + new Vector2(tfW, tfH);
            DrawVfxButton(dl, $"tier:{f}", fMin, fMax, s, VfxCatalog.TierFilters[f], accent: false, active: f == _vfxTierFilterIdx,
                () =>
                {
                    if (_vfxTierFilterIdx != fi)
                    {
                        _vfxTierFilterIdx = fi;
                        _vfxEffectIdx = 0;
                        _vfxEffectPage = 0;
                        PlaySfx(SfxTab);
                    }
                });
        }
        y += tfH + 7f * s;

        // 3. Effect IDs grid for the selected bank (filtered & paged)
        int[] effIds = CurrentFilteredEffects(bank);
        if (effIds.Length > 0) _vfxEffectIdx = Math.Clamp(_vfxEffectIdx, 0, effIds.Length - 1);
        else _vfxEffectIdx = 0;
        int totalEffPages = Math.Max(1, (effIds.Length + VfxEffectsPerPage - 1) / VfxEffectsPerPage);
        _vfxEffectPage = Math.Clamp(_vfxEffectPage, 0, totalEffPages - 1);

        string selectedTag = bank is not null && effIds.Length > 0
            ? $"EFFECT ID  ({effIds[_vfxEffectIdx]} / 0x{effIds[_vfxEffectIdx]:x})  ·  {_vfxEffectIdx + 1}/{effIds.Length}"
            : $"EFFECT ID  (0 matching {VfxCatalog.TierFilters[_vfxTierFilterIdx]})";
        TextSpaced(dl, _small, Font.Caption * s, new Vector2(ix0, y + 4f * s), GoldBright, selectedTag, 1.3f * s);
        if (totalEffPages > 1)
        {
            var pageLbl = $"{_vfxEffectPage + 1}/{totalEffPages}";
            float navW = 30f * s;
            DrawVfxButton(dl, "eprev", new Vector2(ix1 - navW * 2f - 54f * s, y), new Vector2(ix1 - navW - 54f * s, y + 22f * s), s, "<", false, false,
                () => { _vfxEffectPage = (_vfxEffectPage + totalEffPages - 1) % totalEffPages; PlaySfx(SfxHover); });
            Center(dl, _small, Font.Caption * s, new Vector2(ix1 - navW - 27f * s, y + 4f * s), HudSoft, pageLbl);
            DrawVfxButton(dl, "enext", new Vector2(ix1 - navW, y), new Vector2(ix1, y + 22f * s), s, ">", false, false,
                () => { _vfxEffectPage = (_vfxEffectPage + 1) % totalEffPages; PlaySfx(SfxHover); });
        }
        y += 25f * s;

        float cellGap = 5f * s;
        float cellW = (iw - cellGap * (VfxEffectsCols - 1)) / VfxEffectsCols;
        float cellH = 33f * s;
        string bankCode = bank?.BankCode ?? "core";
        int effStart = _vfxEffectPage * VfxEffectsPerPage;
        for (int row = 0; row < VfxEffectsRows; row++)
        {
            for (int col = 0; col < VfxEffectsCols; col++)
            {
                int local = row * VfxEffectsCols + col;
                int effIdx = effStart + local;
                var cMin = new Vector2(ix0 + col * (cellW + cellGap), y + row * (cellH + cellGap));
                var cMax = cMin + new Vector2(cellW, cellH);
                if (effIdx < effIds.Length)
                {
                    int eid = effIds[effIdx];
                    bool sel = effIdx == _vfxEffectIdx;
                    string label = $"{eid}";
                    // Hand labels first, then the data-derived name, then the tier tag. DrawVfxButton
                    // routes the sub-label through FitText(cellW - 8*s), so a 28-char name is clipped
                    // inside its own cell instead of overlapping the neighbouring cells.
                    string sub = VfxCatalog.KnownLabel(bankCode, eid) ?? VfxCatalog.DataLabel(bankCode, eid) ?? VfxCatalog.ShortTier(bankCode, eid);
                    int captured = effIdx;
                    DrawVfxButton(dl, $"eff:{effIdx}", cMin, cMax, s, label, accent: true, active: sel,
                        () =>
                        {
                            _vfxEffectIdx = captured;
                            PlaySfx(SfxHover);
                            TriggerCurrentVfxPreview();
                        }, sub);
                }
                else
                {
                    dl.AddRectFilled(cMin, cMax, Tint(Navy18, 55), 2f * s);
                }
            }
        }
        y += VfxEffectsRows * (cellH + cellGap) + 5f * s;

        // Selected effect readout box
        if (bank is not null && effIds.Length > 0)
        {
            int curId = effIds[_vfxEffectIdx];
            string desc = VfxCatalog.DescribeEffect(bank, curId);
            var infoMin = new Vector2(ix0, y);
            var infoMax = new Vector2(ix1, y + 44f * s);
            dl.AddRectFilled(infoMin, infoMax, Tint(Blue27, 210), 3f * s);
            dl.AddRect(infoMin, infoMax, Fade(Gold, 0.55f), 3f * s, ImDrawFlags.None, 1f * s);
            string topInfo = $"{bank.OwnerName}  ·  {bank.BankCode} (0x{bank.ObjectId:x})";
            TextBold(dl, _small, Font.Caption * s, new Vector2(ix0 + 10f * s, y + 5f * s), GoldBright, FitText(_small, Font.Caption * s, topInfo, iw - 20f * s), s * 0.5f);
            string botInfo = $"EST #{curId} (0x{curId:x})  ·  {desc}";
            Text(dl, _small, Font.Caption * s, new Vector2(ix0 + 10f * s, y + 23f * s), HudText, FitText(_small, Font.Caption * s, botInfo, iw - 20f * s));
            y += 50f * s;
        }
        else
        {
            var infoMin = new Vector2(ix0, y);
            var infoMax = new Vector2(ix1, y + 44f * s);
            dl.AddRectFilled(infoMin, infoMax, Tint(Blue27, 160), 3f * s);
            Center(dl, _small, Font.Caption * s, new Vector2((ix0 + ix1) * 0.5f, y + 14f * s), HudMuted, "No effects in this tier filter - click 'All' above.");
            y += 50f * s;
        }

        // 4. Primary playback action bar: [< Prev] [PLAY IN FRONT] [Next >]
        float actH = 32f * s;
        float sideW = 86f * s;
        float playW = iw - sideW * 2f - 12f * s;
        DrawVfxButton(dl, "prev_play", new Vector2(ix0, y), new Vector2(ix0 + sideW, y + actH), s, "< Prev", false, false,
            () => { StepVfxEffect(-1, playImmediately: true); PlaySfx(SfxHover); });
        DrawVfxButton(dl, "play", new Vector2(ix0 + sideW + 6f * s, y), new Vector2(ix0 + sideW + 6f * s + playW, y + actH), s, "PLAY IN FRONT", accent: true, active: true,
            () => { TriggerCurrentVfxPreview(); PlaySfx(SfxDecide); });
        DrawVfxButton(dl, "next_play", new Vector2(ix1 - sideW, y), new Vector2(ix1, y + actH), s, "Next >", false, false,
            () => { StepVfxEffect(+1, playImmediately: true); PlaySfx(SfxHover); });
        y += actH + 7f * s;

        // 5. Distance / Height / Loop+Auto-Tour controls
        float ctrlH = 27f * s;
        float thirdW = (iw - 12f * s) / 3f;
        DrawVfxButton(dl, "dist", new Vector2(ix0, y), new Vector2(ix0 + thirdW, y + ctrlH), s, $"Dist: {VfxDistances[_vfxDistIdx]:0.#}m", false, false,
            () => { _vfxDistIdx = (_vfxDistIdx + 1) % VfxDistances.Length; PlaySfx(SfxHover); });
        DrawVfxButton(dl, "height", new Vector2(ix0 + thirdW + 6f * s, y), new Vector2(ix0 + thirdW * 2f + 6f * s, y + ctrlH), s, $"Height: {VfxHeights[_vfxHeightIdx]:0.#}m", false, false,
            () => { _vfxHeightIdx = (_vfxHeightIdx + 1) % VfxHeights.Length; PlaySfx(SfxHover); });
        string modeLbl = _vfxLoopMode switch
        {
            1 => "Repeat: 1",
            2 => "Auto-Tour: ON",
            _ => "Mode: Manual"
        };
        DrawVfxButton(dl, "repeat", new Vector2(ix1 - thirdW, y), new Vector2(ix1, y + ctrlH), s, modeLbl, accent: true, active: _vfxLoopMode != 0,
            () =>
            {
                _vfxLoopMode = (_vfxLoopMode + 1) % 3;
                _vfxAutoRepeat = _vfxLoopMode != 0;
                _vfxRepeatTimer = 0f;
                if (_vfxLoopMode != 0) TriggerCurrentVfxPreview();
                PlaySfx(SfxTab);
            });
        y += ctrlH + 7f * s;

        // 6. Stamp to Note / Bookmark Log / Clear VFX
        DrawVfxButton(dl, "stamp_note", new Vector2(ix0, y), new Vector2(ix0 + thirdW, y + ctrlH + 2f * s), s,
            "+ Stamp to Note", accent: true, active: _vfxNotepadOpen, StampCurrentVfxToNotepad);
        DrawVfxButton(dl, "bookmark", new Vector2(ix0 + thirdW + 6f * s, y), new Vector2(ix0 + thirdW * 2f + 6f * s, y + ctrlH + 2f * s), s,
            _vfxBookmarkCount > 0 ? $"Log Pick ({_vfxBookmarkCount})" : "Log Pick", accent: false, active: false, BookmarkCurrentVfx);
        DrawVfxButton(dl, "clear", new Vector2(ix1 - thirdW, y), new Vector2(ix1, y + ctrlH + 2f * s), s, "Clear VFX", false, false,
            () => { onVfxClear?.Invoke(); PlaySfx(SfxHover); });
        y += ctrlH + 10f * s;

        // Live native status bar at bottom
        var st = readVfxState?.Invoke() ?? new VfxDebugState("Preview ready (F6)", 0, 0, "core");
        string statusText = _vfxBookmarkFeedbackAge < 4f && !string.IsNullOrEmpty(_vfxBookmarkFeedback)
            ? _vfxBookmarkFeedback
            : st.StatusText;
        uint statusCol = _vfxBookmarkFeedbackAge < 4f ? Green
            : st.StatusKind == 1 ? CyanBright
            : st.StatusKind == 2 ? CrimsonBright
            : HudSoft;
        dl.AddLine(new Vector2(ix0, y), new Vector2(ix1, y), Fade(Cyan, 0.3f), 1f * s);
        Text(dl, _small, Font.Caption * s, new Vector2(ix0, y + 6f * s), statusCol, FitText(_small, Font.Caption * s, statusText, iw));
        string footRight = $"Active: {st.ActivePreviewCount}  ·  Bank: {st.LoadedBankCode}";
        AlignRight(dl, _small, Font.Caption * s, new Vector2(ix1, pMax.Y - 18f * s), HudMuted, footRight);

        // Draw Docked Right-Side Scouting Notepad when toggled open
        if (_vfxNotepadOpen)
            DrawVfxNotepadPanel(dl, screen, s);

        var mouse = _vfxMousePos.X >= 0 ? _vfxMousePos : ReadMouseInDisplaySpace(screen);
        if (!SystemCursorVisible() && mouse.X >= 0 && mouse.Y >= 0 && mouse.X <= screen.X && mouse.Y <= screen.Y)
            Pointer(dl, mouse, s);
    }

    private void DrawVfxNotepadPanel(ImDrawListPtr dl, Vector2 screen, float s)
    {
        var pad = Notepad;
        float panelW = Math.Min(520f * s, screen.X * 0.34f);
        float panelX = screen.X - panelW - 22f * s;
        float panelTop = 94f * s;
        float panelBot = Math.Min(screen.Y - 94f * s, panelTop + 760f * s);
        var pMin = new Vector2(panelX, panelTop);
        var pMax = new Vector2(panelX + panelW, panelBot);

        // Dark translucent Relink dock matching the left VFX picker so the center 3D viewport stays wide open.
        DockPanel(dl, pMin, pMax, s);
        if (_vfxNotepadFocused) dl.AddRect(pMin, pMax, GoldBright, 2f * s, ImDrawFlags.None, 1.8f * s);

        float ix0 = pMin.X + 14f * s;
        float ix1 = pMax.X - 14f * s;
        float iw = ix1 - ix0;
        float y = pMin.Y + 12f * s;

        // Header + Save + Hide
        string title = pad.Dirty ? "Notepad *" : "Notepad";
        TextBold(dl, _body, Font.Value * s, new Vector2(ix0, y), HudText, title, s * 0.7f);
        float hideW = 60f * s;
        float saveW = 112f * s;
        DrawVfxButton(dl, "note:save", new Vector2(ix1 - hideW - saveW - 6f * s, y - 2f * s), new Vector2(ix1 - hideW - 6f * s, y + 24f * s), s,
            pad.Dirty ? "Save (Ctrl+S)" : "Saved", accent: true, active: pad.Dirty,
            () => { if (pad.SaveToDisk()) PlaySfx(SfxDecide); else PlaySfx(SfxError); });
        DrawVfxButton(dl, "note:hide", new Vector2(ix1 - hideW, y - 2f * s), new Vector2(ix1, y + 24f * s), s, "Hide", false, false,
            () => { _vfxNotepadOpen = false; _vfxNotepadFocused = false; _vfxNotepadClearArmed = false; PlaySfx(SfxHover); });
        y += 26f * s;
        Text(dl, _small, Font.Caption * s, new Vector2(ix0, y), HudMuted, FitText(_small, Font.Caption * s, $"File: {pad.SavePath}", iw));
        y += 18f * s;
        dl.AddLine(new Vector2(ix0, y), new Vector2(ix1, y), Fade(Cyan, 0.35f), 1f * s);
        y += 8f * s;

        // Target Spell / Rune Tag Bar + One-Click Stamp VFX button
        TextSpaced(dl, _small, Font.Caption * s, new Vector2(ix0, y + 6f * s), CyanBright, "TAG:", 1.4f * s);
        float tagLabelW = 40f * s;
        float navBtnW = 24f * s;
        float stampW = 104f * s;
        float tagBoxX0 = ix0 + tagLabelW + navBtnW + 4f * s;
        float tagBoxX1 = ix1 - stampW - navBtnW - 10f * s;
        float rowH = 26f * s;

        DrawVfxButton(dl, "note:tag_prev", new Vector2(ix0 + tagLabelW, y), new Vector2(ix0 + tagLabelW + navBtnW, y + rowH), s, "<", false, false,
            () => { pad.StepTargetTag(-1); PlaySfx(SfxHover); });
        dl.AddRectFilled(new Vector2(tagBoxX0, y), new Vector2(tagBoxX1, y + rowH), Tint(Blue27, 220), 3f * s);
        dl.AddRect(new Vector2(tagBoxX0, y), new Vector2(tagBoxX1, y + rowH), Fade(Gold, 0.55f), 3f * s, ImDrawFlags.None, 1f * s);
        string tagFit = FitText(_small, Font.Caption * s, pad.CurrentTargetTag, (tagBoxX1 - tagBoxX0) - 10f * s);
        Center(dl, _small, Font.Caption * s, new Vector2((tagBoxX0 + tagBoxX1) * 0.5f, y + (rowH - 12.5f * s) * 0.5f - 0.5f * s), GoldBright, tagFit);
        DrawVfxButton(dl, "note:tag_next", new Vector2(tagBoxX1 + 4f * s, y), new Vector2(tagBoxX1 + 4f * s + navBtnW, y + rowH), s, ">", false, false,
            () => { pad.StepTargetTag(+1); PlaySfx(SfxHover); });
        DrawVfxButton(dl, "note:stamp", new Vector2(ix1 - stampW, y), new Vector2(ix1, y + rowH), s, "+ Stamp VFX", accent: true, active: true,
            StampCurrentVfxToNotepad);
        y += rowH + 8f * s;

        // Multi-line editor well
        float footReserve = 76f * s;
        var edMin = new Vector2(ix0, y);
        var edMax = new Vector2(ix1, pMax.Y - footReserve);
        _vfxNotepadEditorRect = new Vector4(edMin.X, edMin.Y, edMax.X, edMax.Y);

        dl.AddRectFilled(edMin, edMax, Tint(Navy18, 244), 3f * s);
        dl.AddRect(edMin, edMax, _vfxNotepadFocused ? CyanBright : Fade(Slate75, 0.55f), 3f * s, ImDrawFlags.None, (_vfxNotepadFocused ? 1.5f : 1f) * s);

        // Focus indicator strip inside top-right of editor well
        string focusHint = _vfxNotepadFocused
            ? "TYPING ACTIVE (FreeCam paused) · Ctrl+A/C/X/V/Z/S · Shift+Arrows · Esc pauses"
            : "Click inside to type · Ctrl+A/C/X/V/Z/S · Shift/Ctrl+Arrows select";
        AlignRight(dl, _small, Font.Caption * s, new Vector2(edMax.X - 10f * s, edMin.Y + 4f * s), _vfxNotepadFocused ? CyanBright : HudMuted,
            FitText(_small, Font.Caption * s, focusHint, (edMax.X - edMin.X) - 18f * s));

        float textTop = edMin.Y + 22f * s;
        float textBot = edMax.Y - 8f * s;
        float fsz = Font.Caption * s;
        float lineH = 19f * s;
        _vfxNotepadTextTop = textTop;
        _vfxNotepadLineHeight = lineH;
        _vfxNotepadFontSize = fsz;
        float gutterW = 30f * s;
        _vfxNotepadTextStartX = edMin.X + gutterW + 8f * s;
        float availTextW = Math.Max(80f * s, (edMax.X - 14f * s) - _vfxNotepadTextStartX);
        _vfxNotepadTextWidth = availTextW;
        _vfxNotepadVisibleLines = Math.Max(1, (int)((textBot - textTop) / lineH));

        var logicalLines = pad.GetLines();
        RebuildWrappedNoteLines(logicalLines, availTextW, fsz);
        pad.GetLineCol(out int caretLine, out int caretCol);
        int caretVisualRow = FindCaretVisualRow(caretLine, caretCol);
        int maxScroll = Math.Max(0, _vfxWrappedLines.Count - _vfxNotepadVisibleLines);
        _vfxNotepadScrollLine = Math.Clamp(_vfxNotepadScrollLine, 0, maxScroll);

        dl.AddLine(new Vector2(edMin.X + gutterW, edMin.Y + 20f * s), new Vector2(edMin.X + gutterW, edMax.Y - 4f * s), Tint(Blue49, 90), 1f * s);

        if (pad.Length == 0 && !_vfxNotepadFocused)
        {
            Paragraph(dl, _small, Font.Caption * s, new Vector2(_vfxNotepadTextStartX, textTop + 4f * s), availTextW,
                Fade(HudMuted, 0.85f),
                "Write your VFX scouting thoughts here.\nClick '+ Stamp VFX' (or press B) to insert the active effect with its Spell/Rune tag, then press Ctrl+S or click Save to write to the game folder.",
                1.32f, 6);
        }
        else
        {
            for (int r = 0; r < _vfxNotepadVisibleLines && _vfxNotepadScrollLine + r < _vfxWrappedLines.Count; r++)
            {
                int vi = _vfxNotepadScrollLine + r;
                var v = _vfxWrappedLines[vi];
                float ly = textTop + r * lineH;

                if (v.LogicalLine == caretLine && _vfxNotepadFocused)
                    dl.AddRectFilled(new Vector2(edMin.X + gutterW + 1f, ly - 1f), new Vector2(edMax.X - 10f * s, ly + lineH - 1f), Tint(Blue43, 85));

                if (v.IsFirstWrap)
                {
                    AlignRight(dl, _small, Font.Caption * s, new Vector2(edMin.X + gutterW - 5f * s, ly + 2f * s),
                        v.LogicalLine == caretLine && _vfxNotepadFocused ? CyanBright : Fade(HudMuted, 0.7f), $"{v.LogicalLine + 1:00}");
                }
            }

            bool hasSel = pad.HasSelection;
            int selStartLine = 0, selStartCol = 0, selEndLine = 0, selEndCol = 0;
            if (hasSel)
            {
                pad.IndexToLineCol(pad.SelectionStart, out selStartLine, out selStartCol);
                pad.IndexToLineCol(pad.SelectionEnd, out selEndLine, out selEndCol);
            }

            // Strictly clip text body to the right of the line-number gutter so text can never overlap line numbers.
            dl.PushClipRect(new Vector2(edMin.X + gutterW + 2f, textTop - 2f), new Vector2(edMax.X - 10f * s, textBot + 2f), true);
            for (int r = 0; r < _vfxNotepadVisibleLines && _vfxNotepadScrollLine + r < _vfxWrappedLines.Count; r++)
            {
                int vi = _vfxNotepadScrollLine + r;
                var v = _vfxWrappedLines[vi];
                float ly = textTop + r * lineH;

                if (hasSel && v.LogicalLine >= selStartLine && v.LogicalLine <= selEndLine)
                {
                    int lineSelStart = v.LogicalLine == selStartLine ? selStartCol : 0;
                    int lineSelEnd = v.LogicalLine == selEndLine ? selEndCol : int.MaxValue;
                    int segStart = Math.Clamp(lineSelStart - v.StartCol, 0, v.Text.Length);
                    int segEnd = Math.Clamp(lineSelEnd - v.StartCol, 0, v.Text.Length);
                    bool includesNewline = v.LogicalLine < selEndLine &&
                        (vi + 1 >= _vfxWrappedLines.Count || _vfxWrappedLines[vi + 1].LogicalLine != v.LogicalLine);
                    if (segEnd > segStart || includesNewline)
                    {
                        float x0 = _vfxNotepadTextStartX + (segStart > 0 ? Measure(_small, fsz, v.Text[..segStart]).X : 0f);
                        float x1 = _vfxNotepadTextStartX + (segEnd > 0 ? Measure(_small, fsz, v.Text[..segEnd]).X : 0f);
                        if (includesNewline) x1 += 7f * s;
                        if (x1 > x0 + 0.5f)
                            dl.AddRectFilled(new Vector2(x0, ly - 1f), new Vector2(x1, ly + lineH - 2f),
                                _vfxNotepadFocused ? Tint(Blue63, 138) : Tint(Blue54, 96), 2f * s);
                    }
                }

                uint lineCol = v.IsTagLine ? GoldBright : HudText;
                Text(dl, _small, fsz, new Vector2(_vfxNotepadTextStartX, ly), lineCol, v.Text);

                if (vi == caretVisualRow && _vfxNotepadFocused && ((int)(_vfxCaretBlink * 2.2f) % 2 == 0))
                {
                    int localCol = Math.Clamp(caretCol - v.StartCol, 0, v.Text.Length);
                    float cx = _vfxNotepadTextStartX + Measure(_small, fsz, v.Text[..localCol]).X;
                    dl.AddLine(new Vector2(cx, ly), new Vector2(cx, ly + fsz + 2f * s), CyanBright, 1.8f * s);
                }
            }
            dl.PopClipRect();
        }

        // Scrollbar inside editor well
        if (_vfxWrappedLines.Count > _vfxNotepadVisibleLines)
            DrawListScrollbar(dl, edMax.X - 7f * s, textTop, textBot, s, _vfxWrappedLines.Count, _vfxNotepadVisibleLines, _vfxNotepadScrollLine);

        // Bottom utility toolbar
        float utilY = edMax.Y + 8f * s;
        float btnH = 26f * s;
        float scrollBtnW = 34f * s;
        DrawVfxButton(dl, "note:up", new Vector2(ix0, utilY), new Vector2(ix0 + scrollBtnW, utilY + btnH), s, "^", false, false,
            () => { _vfxNotepadScrollLine = Math.Max(0, _vfxNotepadScrollLine - 5); PlaySfx(SfxHover); });
        DrawVfxButton(dl, "note:dn", new Vector2(ix0 + scrollBtnW + 4f * s, utilY), new Vector2(ix0 + scrollBtnW * 2f + 4f * s, utilY + btnH), s, "v", false, false,
            () => { _vfxNotepadScrollLine = Math.Min(maxScroll, _vfxNotepadScrollLine + 5); PlaySfx(SfxHover); });

        float pasteX = ix0 + scrollBtnW * 2f + 10f * s;
        float pasteW = 92f * s;
        DrawVfxButton(dl, "note:paste", new Vector2(pasteX, utilY), new Vector2(pasteX + pasteW, utilY + btnH), s, "Paste", false, false,
            () => { string c = ReadClipboardText(); if (!string.IsNullOrEmpty(c)) { pad.InsertText(c); EnsureCaretVisible(); PlaySfx(SfxHover); } });

        float reloadX = pasteX + pasteW + 6f * s;
        float reloadW = 76f * s;
        DrawVfxButton(dl, "note:reload", new Vector2(reloadX, utilY), new Vector2(reloadX + reloadW, utilY + btnH), s, "Reload", false, false,
            () => { pad.LoadFromDisk(); EnsureCaretVisible(); PlaySfx(SfxHover); });

        float clearW = 112f * s;
        DrawVfxButton(dl, "note:clear", new Vector2(ix1 - clearW, utilY), new Vector2(ix1, utilY + btnH), s,
            _vfxNotepadClearArmed ? "Confirm Clear?" : "Clear Note", accent: _vfxNotepadClearArmed, active: _vfxNotepadClearArmed,
            () =>
            {
                if (_vfxNotepadClearArmed)
                {
                    pad.Clear();
                    _vfxNotepadClearArmed = false;
                    _vfxNotepadScrollLine = 0;
                    PlaySfx(SfxDecide);
                }
                else
                {
                    _vfxNotepadClearArmed = true;
                    PlaySfx(SfxHover);
                }
            });

        // Footer status & line/char/selection count
        float footY = utilY + btnH + 8f * s;
        uint stCol = pad.StatusKind == 1 ? Green : pad.StatusKind == 2 ? CrimsonBright : HudSoft;
        string selPart = pad.HasSelection ? $"Sel {pad.SelectionLength:N0} · " : string.Empty;
        string countTxt = $"{selPart}Ln {caretLine + 1}/{logicalLines.Length} · {pad.Length:N0} ch";
        float countW = Measure(_small, Font.Caption * s, countTxt).X + 12f * s;
        Text(dl, _small, Font.Caption * s, new Vector2(ix0, footY), stCol, FitText(_small, Font.Caption * s, pad.StatusMessage, iw - countW));
        AlignRight(dl, _small, Font.Caption * s, new Vector2(ix1, footY + 0.5f * s), pad.HasSelection ? CyanBright : HudMuted, countTxt);
    }

    private void DrawVfxButton(ImDrawListPtr dl, string id, Vector2 min, Vector2 max, float s, string label, bool accent, bool active, Action onClick, string? subLabel = null)
    {
        bool hovered = _vfxHoveredBtn == id;
        _vfxButtons.Add(new VfxHitButton(id, new Vector4(min.X, min.Y, max.X, max.Y), onClick));
        var tone = accent ? DockTone.Action : DockTone.Plain;
        if (string.IsNullOrEmpty(subLabel))
        {
            DockButton(dl, min, max, s, label, tone, active, hovered);
            return;
        }
        DockButton(dl, min, max, s, "", tone, active, hovered);
        float w = (max.X - min.X) - 8f * s;
        float cx = (min.X + max.X) * 0.5f;
        float fsz = Font.Caption * s;
        Center(dl, _small, fsz, new Vector2(cx, min.Y + 3f * s), HudText, FitText(_small, fsz, label, w));
        Center(dl, _small, fsz, new Vector2(cx, max.Y - fsz - 3f * s), active || hovered ? HudText : HudSoft, FitText(_small, fsz, subLabel, w));
    }

    private void DrawVfxListRow(ImDrawListPtr dl, string id, Vector2 min, Vector2 max, float s, string label, bool selected, Action onClick)
    {
        bool hovered = _vfxHoveredBtn == id;
        _vfxButtons.Add(new VfxHitButton(id, new Vector4(min.X, min.Y, max.X, max.Y), onClick));
        if (hovered && !selected) SelectionBar(dl, min, max, s);
        else DockRow(dl, min, max, s, selected ? DockRowState.On : DockRowState.Off);
        if (selected) dl.AddRect(min, max, Fade(CyanBright, 0.6f), 2f * s, ImDrawFlags.None, s);
        float fsz = Font.Caption * s;
        var fit = FitText(_small, fsz, label, (max.X - min.X) - 16f * s);
        Text(dl, _small, fsz, new Vector2(min.X + 8f * s, min.Y + (max.Y - min.Y - fsz) * 0.5f - 0.5f * s),
            selected ? GoldBright : hovered ? White : HudText, fit);
    }

    [LibraryImport("user32.dll")] private static partial short GetKeyState(int key);
    [LibraryImport("user32.dll")] private static partial uint MapVirtualKeyW(uint code, uint mapType);
    [LibraryImport("user32.dll")] private static partial int ToUnicode(uint wVirtKey, uint wScanCode, byte* lpKeyState, char* pwszBuff, int cchBuff, uint wFlags);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool OpenClipboard(nint hWndNewOwner);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool CloseClipboard();
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool EmptyClipboard();
    [LibraryImport("user32.dll")] private static partial nint GetClipboardData(uint uFormat);
    [LibraryImport("user32.dll")] private static partial nint SetClipboardData(uint uFormat, nint hMem);
    [LibraryImport("kernel32.dll")] private static partial nint GlobalAlloc(uint uFlags, nuint dwBytes);
    [LibraryImport("kernel32.dll")] private static partial nint GlobalFree(nint hMem);
    [LibraryImport("kernel32.dll")] private static partial nint GlobalLock(nint hMem);
    [LibraryImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GlobalUnlock(nint hMem);
}
