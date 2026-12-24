using System.Text;

namespace ChaosSurvivors;

/// <summary>
/// Pure managed text-editor &amp; persistence engine for the F6 VFX Scouting Notepad.
/// Supports full text selection (Ctrl+A, Shift/Ctrl+Shift+Arrows, Home/End, drag &amp; double-click),
/// Undo/Redo (Ctrl+Z / Ctrl+Y), clipboard copy/cut/paste, word deletion, one-click VFX stamping,
/// and plain UTF-8 persistence directly to the game's install directory (<c>vfx_scouting_notes.txt</c>).
/// </summary>
internal sealed class VfxScoutingNotepad
{
    public const string DefaultFileName = "vfx_scouting_notes.txt";
    public const int MaxLength = 65_536;
    private const int MaxUndoDepth = 80;

    public static readonly string[] TargetTags = BuildTargetTags();

    private readonly record struct Snapshot(string Text, int Caret, int Anchor);

    private readonly StringBuilder _buf = new(1024);
    private readonly List<Snapshot> _undo = new(32);
    private readonly List<Snapshot> _redo = new(32);
    private int _caret;
    private int _anchor;
    private bool _loaded;

    public VfxScoutingNotepad(string savePath)
    {
        SavePath = savePath;
        StatusMessage = $"Ready  ·  {Path.GetFileName(savePath)}";
    }

    public string SavePath { get; }
    public string Text => _buf.ToString();
    public int Length => _buf.Length;
    public int Caret => _caret;
    public int SelectionAnchor => _anchor;
    public bool HasSelection => _anchor != _caret;
    public int SelectionStart => Math.Min(_caret, _anchor);
    public int SelectionEnd => Math.Max(_caret, _anchor);
    public int SelectionLength => Math.Abs(_caret - _anchor);
    public string SelectedText => HasSelection ? _buf.ToString(SelectionStart, SelectionLength) : string.Empty;
    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;
    public bool Dirty { get; private set; }
    public int TargetTagIndex { get; set; }
    public string CurrentTargetTag => TargetTags[Math.Clamp(TargetTagIndex, 0, TargetTags.Length - 1)];
    public string StatusMessage { get; private set; }
    public int StatusKind { get; private set; } // 0 = info, 1 = ok, 2 = warn/error

    /// <summary>
    /// Resolves <c>&lt;GameDir&gt;\vfx_scouting_notes.txt</c> by walking up from the executable or mod folder
    /// until <c>granblue_fantasy_relink.exe</c> or <c>data.i</c> is found; falls back to <paramref name="modDirectory"/>.
    /// </summary>
    public static string ResolveDefaultPath(string? processPath, string? modDirectory)
    {
        string? gameDir = FindGameDirectory(
            string.IsNullOrWhiteSpace(processPath) ? null : Path.GetDirectoryName(processPath),
            modDirectory);
        string dir = !string.IsNullOrWhiteSpace(gameDir)
            ? gameDir
            : (!string.IsNullOrWhiteSpace(modDirectory) ? modDirectory : AppContext.BaseDirectory);
        return Path.Combine(dir, DefaultFileName);
    }

    internal static string? FindGameDirectory(params string?[] starts)
    {
        foreach (var start in starts)
        {
            if (string.IsNullOrWhiteSpace(start)) continue;
            try
            {
                var dir = new DirectoryInfo(Path.GetFullPath(start));
                for (int depth = 0; depth < 8 && dir is not null; depth++, dir = dir.Parent)
                {
                    if (File.Exists(Path.Combine(dir.FullName, "granblue_fantasy_relink.exe")) ||
                        File.Exists(Path.Combine(dir.FullName, "data.i")))
                        return dir.FullName;
                }
            }
            catch { /* ignore invalid start path */ }
        }
        return null;
    }

    public void EnsureLoaded()
    {
        if (_loaded) return;
        _loaded = true;
        LoadFromDisk();
    }

    public bool LoadFromDisk()
    {
        try
        {
            if (!File.Exists(SavePath))
            {
                StatusMessage = $"New note  ·  will save to {DisplaySaveLocation()}";
                StatusKind = 0;
                return false;
            }
            string raw = File.ReadAllText(SavePath, Encoding.UTF8);
            string normalized = NormalizeInput(raw);
            if (normalized.Length > MaxLength)
                normalized = normalized[..MaxLength];
            _buf.Clear();
            _buf.Append(normalized);
            _caret = _anchor = _buf.Length;
            _undo.Clear();
            _redo.Clear();
            Dirty = false;
            StatusMessage = $"Loaded {LineCount()} line(s) from {DisplaySaveLocation()}";
            StatusKind = 0;
            return true;
        }
        catch (Exception ex)
        {
            StatusMessage = $"Load error: {ex.Message}";
            StatusKind = 2;
            return false;
        }
    }

    public bool SaveToDisk()
    {
        try
        {
            string? dir = Path.GetDirectoryName(SavePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            string winText = _buf.ToString().Replace("\n", Environment.NewLine);
            File.WriteAllText(SavePath, winText, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            Dirty = false;
            StatusMessage = $"Saved ({DateTime.Now:HH:mm:ss}) -> {DisplaySaveLocation()}";
            StatusKind = 1;
            return true;
        }
        catch (Exception ex)
        {
            StatusMessage = $"Save failed: {ex.Message}";
            StatusKind = 2;
            return false;
        }
    }

    public string DisplaySaveLocation()
    {
        try
        {
            string? parent = Path.GetDirectoryName(SavePath);
            string folder = string.IsNullOrEmpty(parent) ? string.Empty : Path.GetFileName(parent);
            return string.IsNullOrEmpty(folder)
                ? Path.GetFileName(SavePath)
                : $"{folder}\\{Path.GetFileName(SavePath)}";
        }
        catch { return DefaultFileName; }
    }

    public void StepTargetTag(int delta)
    {
        int n = TargetTags.Length;
        TargetTagIndex = ((TargetTagIndex + delta) % n + n) % n;
    }

    public void SetStatus(string message, int kind = 0)
    {
        StatusMessage = message;
        StatusKind = kind;
    }

    public void ClearSelection() => _anchor = _caret;

    public void SelectAll()
    {
        _anchor = 0;
        _caret = _buf.Length;
    }

    public void SelectWordAtCaret()
    {
        if (_buf.Length == 0) { _caret = _anchor = 0; return; }
        int pos = Math.Clamp(_caret, 0, _buf.Length);
        int probe = pos < _buf.Length && _buf[pos] != '\n' ? pos : Math.Max(0, pos - 1);
        if (_buf[probe] == '\n') { _anchor = _caret = pos; return; }
        int cls = CharClass(_buf[probe]);
        int start = probe;
        while (start > 0 && CharClass(_buf[start - 1]) == cls) start--;
        int end = probe + 1;
        while (end < _buf.Length && CharClass(_buf[end]) == cls) end++;
        _anchor = start;
        _caret = end;
    }

    public bool Undo()
    {
        if (_undo.Count == 0) return false;
        _redo.Add(new Snapshot(_buf.ToString(), _caret, _anchor));
        var snap = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        RestoreSnapshot(snap);
        Dirty = true;
        StatusMessage = "Undid last edit (unsaved)";
        StatusKind = 0;
        return true;
    }

    public bool Redo()
    {
        if (_redo.Count == 0) return false;
        _undo.Add(new Snapshot(_buf.ToString(), _caret, _anchor));
        var snap = _redo[^1];
        _redo.RemoveAt(_redo.Count - 1);
        RestoreSnapshot(snap);
        Dirty = true;
        StatusMessage = "Redid edit (unsaved)";
        StatusKind = 0;
        return true;
    }

    public void Clear()
    {
        if (_buf.Length == 0) return;
        PushUndo();
        _buf.Clear();
        _caret = _anchor = 0;
        Dirty = true;
        StatusMessage = "Cleared (unsaved)";
        StatusKind = 0;
    }

    public bool DeleteSelection()
    {
        if (!HasSelection) return false;
        PushUndo();
        RemoveSelectionCore();
        Dirty = true;
        return true;
    }

    public string CutSelection()
    {
        if (!HasSelection) return string.Empty;
        string cut = SelectedText;
        DeleteSelection();
        StatusMessage = $"Cut {cut.Length} char(s) (unsaved)";
        StatusKind = 0;
        return cut;
    }

    public void InsertChar(char ch)
    {
        if (ch == '\r') ch = '\n';
        if (ch == '\t') { InsertText("  "); return; }
        if (ch != '\n' && (ch < 0x20 || ch == 0x7f || ch > 0x00ff)) return;
        if (!HasSelection && _buf.Length >= MaxLength) return;
        PushUndo();
        RemoveSelectionCore();
        if (_buf.Length >= MaxLength) return;
        _buf.Insert(_caret, ch);
        _caret++;
        _anchor = _caret;
        Dirty = true;
    }

    public void InsertText(string? raw)
    {
        if (string.IsNullOrEmpty(raw)) return;
        string clean = NormalizeInput(raw);
        if (clean.Length == 0) return;
        int space = MaxLength - (_buf.Length - SelectionLength);
        if (space <= 0) return;
        if (clean.Length > space) clean = clean[..space];
        PushUndo();
        RemoveSelectionCore();
        _buf.Insert(_caret, clean);
        _caret += clean.Length;
        _anchor = _caret;
        Dirty = true;
    }

    public void InsertNewLine() => InsertChar('\n');

    public void Backspace()
    {
        if (DeleteSelection()) return;
        if (_caret <= 0) return;
        PushUndo();
        _buf.Remove(_caret - 1, 1);
        _caret--;
        _anchor = _caret;
        Dirty = true;
    }

    public void BackspaceWord()
    {
        if (DeleteSelection()) return;
        if (_caret <= 0) return;
        int start = FindPrevWordBoundary(_caret);
        if (start >= _caret) return;
        PushUndo();
        _buf.Remove(start, _caret - start);
        _caret = _anchor = start;
        Dirty = true;
    }

    public void Delete()
    {
        if (DeleteSelection()) return;
        if (_caret >= _buf.Length) return;
        PushUndo();
        _buf.Remove(_caret, 1);
        _anchor = _caret;
        Dirty = true;
    }

    public void DeleteWord()
    {
        if (DeleteSelection()) return;
        if (_caret >= _buf.Length) return;
        int end = FindNextWordBoundary(_caret);
        if (end <= _caret) return;
        PushUndo();
        _buf.Remove(_caret, end - _caret);
        _anchor = _caret;
        Dirty = true;
    }

    public void MoveCaretLeft(bool select = false)
    {
        if (!select && HasSelection)
        {
            _caret = _anchor = SelectionStart;
            return;
        }
        if (_caret > 0) _caret--;
        if (!select) _anchor = _caret;
    }

    public void MoveCaretRight(bool select = false)
    {
        if (!select && HasSelection)
        {
            _caret = _anchor = SelectionEnd;
            return;
        }
        if (_caret < _buf.Length) _caret++;
        if (!select) _anchor = _caret;
    }

    public void MoveWordLeft(bool select = false)
    {
        _caret = FindPrevWordBoundary(_caret);
        if (!select) _anchor = _caret;
    }

    public void MoveWordRight(bool select = false)
    {
        _caret = FindNextWordBoundary(_caret);
        if (!select) _anchor = _caret;
    }

    public void MoveCaretHome(bool select = false)
    {
        while (_caret > 0 && _buf[_caret - 1] != '\n') _caret--;
        if (!select) _anchor = _caret;
    }

    public void MoveCaretEnd(bool select = false)
    {
        while (_caret < _buf.Length && _buf[_caret] != '\n') _caret++;
        if (!select) _anchor = _caret;
    }

    public void MoveDocHome(bool select = false)
    {
        _caret = 0;
        if (!select) _anchor = _caret;
    }

    public void MoveDocEnd(bool select = false)
    {
        _caret = _buf.Length;
        if (!select) _anchor = _caret;
    }

    public void MoveCaretUp(bool select = false)
    {
        GetLineCol(out int line, out int col);
        if (line > 0) SetCaretFromLineCol(line - 1, col, select);
        else
        {
            _caret = 0;
            if (!select) _anchor = _caret;
        }
    }

    public void MoveCaretDown(bool select = false)
    {
        GetLineCol(out int line, out int col);
        int total = LineCount();
        if (line + 1 < total) SetCaretFromLineCol(line + 1, col, select);
        else
        {
            _caret = _buf.Length;
            if (!select) _anchor = _caret;
        }
    }

    public void MoveCaretPage(int lineDelta, bool select = false)
    {
        GetLineCol(out int line, out int col);
        int total = LineCount();
        int target = Math.Clamp(line + lineDelta, 0, Math.Max(0, total - 1));
        SetCaretFromLineCol(target, col, select);
    }

    public int LineCount()
    {
        int lines = 1;
        for (int i = 0; i < _buf.Length; i++)
            if (_buf[i] == '\n') lines++;
        return lines;
    }

    public void GetLineCol(out int line, out int col) => IndexToLineCol(_caret, out line, out col);

    public void IndexToLineCol(int index, out int line, out int col)
    {
        line = 0;
        col = 0;
        int limit = Math.Clamp(index, 0, _buf.Length);
        for (int i = 0; i < limit; i++)
        {
            if (_buf[i] == '\n') { line++; col = 0; }
            else col++;
        }
    }

    public void SetCaretFromLineCol(int targetLine, int targetCol, bool select = false)
    {
        targetLine = Math.Max(0, targetLine);
        targetCol = Math.Max(0, targetCol);
        int line = 0;
        int i = 0;
        while (i < _buf.Length && line < targetLine)
        {
            if (_buf[i] == '\n') line++;
            i++;
        }
        int col = 0;
        while (i < _buf.Length && _buf[i] != '\n' && col < targetCol)
        {
            i++;
            col++;
        }
        _caret = i;
        if (!select) _anchor = _caret;
    }

    /// <summary>
    /// Stamps a concise, ready-to-annotate reference for the currently previewed VFX on a clean line
    /// and places the caret right after <c>-> </c> so the player can immediately write their notes.
    /// </summary>
    public void StampVfx(VfxBankEntry bank, int estId, float distMeters, float heightMeters)
    {
        EnsureLoaded();
        string tag = CurrentTargetTag;
        string? known = VfxCatalog.KnownLabel(bank.BankCode, estId);
        // Hand labels win; otherwise stamp the data-derived name and its confidence so the note says
        // what the effect is even when nobody has labelled it by hand.
        string? dataName = string.IsNullOrEmpty(known) ? VfxCatalog.DataLabel(bank.BankCode, estId) : null;
        string knownSuffix = !string.IsNullOrEmpty(known)
            ? $" ({known})"
            : string.IsNullOrEmpty(dataName)
                ? string.Empty
                : $" (data: {dataName}, {VfxCatalog.DataConfidence(bank.BankCode, estId) ?? "none"})";
        string heightSuffix = heightMeters > 0.05f ? $" h+{heightMeters:0.#}m" : string.Empty;
        string prefix = TargetTagIndex > 0 ? $"[{tag}] " : string.Empty;
        string lead = _buf.Length > 0 && _buf[_buf.Length - 1] != '\n' ? "\n" : string.Empty;
        string stamp = $"{lead}{prefix}{bank.BankCode} ({bank.OwnerName}) #{estId} (0x{estId:x}){knownSuffix} @ {distMeters:0.#}m{heightSuffix} -> ";

        _caret = _anchor = _buf.Length;
        InsertText(stamp);
        StatusMessage = $"Stamped {bank.BankCode} #{estId} (unsaved)";
        StatusKind = 0;
    }

    public string[] GetLines() => _buf.ToString().Split('\n');

    private void PushUndo()
    {
        _undo.Add(new Snapshot(_buf.ToString(), _caret, _anchor));
        if (_undo.Count > MaxUndoDepth)
            _undo.RemoveAt(0);
        _redo.Clear();
    }

    private void RestoreSnapshot(Snapshot snap)
    {
        _buf.Clear();
        _buf.Append(snap.Text);
        _caret = Math.Clamp(snap.Caret, 0, _buf.Length);
        _anchor = Math.Clamp(snap.Anchor, 0, _buf.Length);
    }

    private void RemoveSelectionCore()
    {
        if (!HasSelection) return;
        int start = SelectionStart;
        int len = SelectionLength;
        _buf.Remove(start, len);
        _caret = _anchor = start;
    }

    private static int CharClass(char c)
    {
        if (c == '\n') return 0;
        if (c == ' ' || c == '\t') return 1;
        if (char.IsLetterOrDigit(c) || c == '_') return 2;
        return 3;
    }

    private int FindPrevWordBoundary(int pos)
    {
        if (pos <= 0) return 0;
        int i = Math.Min(pos, _buf.Length) - 1;
        if (_buf[i] == '\n') return i;
        while (i > 0 && CharClass(_buf[i]) == 1) i--;
        if (_buf[i] == '\n') return i + 1;
        int cls = CharClass(_buf[i]);
        while (i > 0 && CharClass(_buf[i - 1]) == cls) i--;
        return i;
    }

    private int FindNextWordBoundary(int pos)
    {
        if (pos >= _buf.Length) return _buf.Length;
        int i = Math.Max(0, pos);
        if (_buf[i] == '\n') return i + 1;
        int cls = CharClass(_buf[i]);
        if (cls == 1)
        {
            while (i < _buf.Length && CharClass(_buf[i]) == 1) i++;
            if (i < _buf.Length && _buf[i] != '\n')
            {
                int nextCls = CharClass(_buf[i]);
                while (i < _buf.Length && CharClass(_buf[i]) == nextCls) i++;
            }
            return i;
        }
        while (i < _buf.Length && CharClass(_buf[i]) == cls) i++;
        return i;
    }

    private static string NormalizeInput(string raw)
    {
        var sb = new StringBuilder(raw.Length);
        for (int i = 0; i < raw.Length; i++)
        {
            char c = raw[i];
            if (c == '\r')
            {
                if (i + 1 < raw.Length && raw[i + 1] == '\n') i++;
                sb.Append('\n');
            }
            else if (c == '\n')
            {
                sb.Append('\n');
            }
            else if (c == '\t')
            {
                sb.Append("  ");
            }
            else if (c >= 0x20 && c != 0x7f && c <= 0x00ff)
            {
                sb.Append(c);
            }
        }
        return sb.ToString();
    }

    private static string[] BuildTargetTags()
    {
        var list = new List<string>(24) { "General" };
        foreach (var atk in CodexCatalog.Attacks)
            list.Add($"Spell: {atk.Name} / {atk.EvolvedName}");
        foreach (var rune in RuneCatalog.All)
            list.Add($"Rune: {rune.Name}");
        return list.ToArray();
    }
}
