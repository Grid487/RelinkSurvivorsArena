using System.Numerics;
using ImGuiNET;

namespace ChaosSurvivors.Ui;

/// <summary>Short answers to what the player just did: a bought row lights up and its value pops, a picked card
/// leaves with a small push, an equipped roll settles. None of them delays input.</summary>
internal sealed partial class SurvivorOverlay
{
    private enum Watched { ShopRank, ExchangeOwned, RuneStars, MasteryRank }

    private readonly Dictionary<(Watched, int), (long Value, float Seen, float Rose, float Lit)> _watched = [];
    private float _rolanEquipAt = -99f;
    private UpgradeCard[] _draftCards = [];
    private bool _draftCompact;
    private (UpgradeCard Card, int Index, Vector4 Rect, bool Compact, float At)? _pickedCard;

    /// <summary>How long ago a value on screen went up. The first sight of a row is never a gain, so scrolling,
    /// switching tabs or changing party member stays quiet.</summary>
    private (float Pop, float Light) SinceGain(Watched kind, int id, long value)
    {
        var key = (kind, id);
        float now = _animTime;
        if (!_watched.TryGetValue(key, out var w) || now - w.Seen > 0.5f || now < w.Seen) w = (value, now, -99f, -99f);
        if (value > w.Value)
        {
            w.Rose = now;
            if (now - w.Lit > 0.5f) w.Lit = now; // quick repeat purchases pop the number without strobing the row
        }
        _watched[key] = (value, now, w.Rose, w.Lit);
        return (now - w.Rose, now - w.Lit);
    }

    /// <summary>Relink's own pop: 1.2 at the hit, back to 1.0 within 0.13 s.</summary>
    private static float GainPop(float since, float amount = Motion.PopSize) =>
        since is >= 0f and < Motion.Pop ? 1f + amount * (1f - since / Motion.Pop) : 1f;

    /// <summary>A light that peaks at once, crosses the row and is gone in a third of a second. Always rectangular.</summary>
    private static void DrawGainLight(ImDrawListPtr dl, Vector2 p, Vector2 q, float s, float since, bool gold = true)
    {
        if (since is < 0f or >= Motion.Gain) return;
        float u = since / Motion.Gain, fade = (1f - u) * (1f - u);
        uint tint = gold ? GoldBright : CyanBright;
        dl.AddRectFilled(p, q, Fade(tint, 0.34f * fade));
        dl.PushClipRect(p, q, true);
        float h = q.Y - p.Y, band = (q.X - p.X) * 0.14f;
        var peak = new Vector2(float.Lerp(p.X - band, q.X + band + h * 0.5f, EaseOutCubic(u)), p.Y);
        var foot = peak + new Vector2(-h * 0.5f, h);
        var dx = new Vector2(band, 0);
        uint hot = Fade(Ivory, 0.55f * (1f - u)), clear = Fade(Ivory, 0f);
        QuadGradient(dl, peak - dx, peak, foot, foot - dx, clear, hot, hot, clear);
        QuadGradient(dl, peak, peak + dx, foot + dx, foot, hot, clear, clear, hot);
        dl.PopClipRect();
        dl.AddRect(p, q, Fade(tint, 0.95f * (1f - u)), 0, ImDrawFlags.None, 2f * s);
    }

    private void NotePickedCard(int index)
    {
        if ((uint)index >= (uint)_draftCards.Length || index >= _cardRects.Length) return;
        _pickedCard = (_draftCards[index], index, _cardRects[index], _draftCompact, _animTime);
    }

    /// <summary>The chosen card stays for a moment over the running game, so the pick is seen to land. An evolution
    /// holds until its sound hits, then bursts.</summary>
    private void DrawPickedCard(ImDrawListPtr dl, float s)
    {
        if (_pickedCard is not { } pick) return;
        bool evolved = pick.Card.IsEvolution;
        float hit = evolved ? UiCue.EvolutionLatency : 0f, life = hit + 0.18f, age = _animTime - pick.At;
        if (age < 0f || age >= life) { _pickedCard = null; return; }
        var p = new Vector2(pick.Rect.X, pick.Rect.Y);
        var q = new Vector2(pick.Rect.Z, pick.Rect.W);
        var c = (p + q) * 0.5f;
        float since = age - hit;
        float gather = hit > 0f ? Math.Clamp(age / hit, 0f, 1f) : 1f;
        float leave = Math.Clamp(since / 0.18f, 0f, 1f);
        float scale = since < 0f ? 1f - 0.03f * gather * gather : 1f + 0.06f * EaseOutCubic(leave);
        int from = dl.VtxBuffer.Size;
        DrawDraftCard(dl, p, q, s, pick.Index, pick.Card, true, pick.Compact);
        if (evolved && since < 0f)
            dl.AddRect(p, q, Fade(GoldBright, gather), 0, ImDrawFlags.None, (1f + 3f * gather) * s);
        if (since >= 0f)
            dl.AddRectFilled(p, q, Fade(evolved ? GoldBright : Ivory, (evolved ? 0.5f : 0.3f) * (1f - leave)));
        WarpVertices(dl, from, c, scale, 1f - leave * leave);
        if (evolved && since >= 0f)
        {
            float r = (q.X - p.X) * (0.45f + 0.65f * EaseOutCubic(leave));
            _ui?.Fit(dl, "shop_gene_circle01_add", c - new Vector2(r), c + new Vector2(r), Fade(GoldBright, 1f - leave));
        }
    }

    private void SkipTreasure(TreasureCeremony chest)
    {
        _treasureAnimElapsed = TreasureRevealTiming.FullRevealSeconds(chest.Tier, chest.Items.Length);
        _treasureCues.Skip();
    }

    private void SkipVictory()
    {
        _victoryAnimElapsed = VictoryRevealTiming.FullRevealSeconds;
        _victoryCues.Skip();
    }

    private void SkipWager()
    {
        _wagerCeremonyAnimElapsed = WagerRevealTiming.FullRevealSeconds;
        _wagerCues.Skip();
    }

    /// <summary>Plays a ceremony's sounds as its picture reaches them, once each.</summary>
    private void PlayCeremonyCues(ref CeremonyClock clock, float elapsed)
    {
        float speed = IsAnimPreviewActive ? _animPreviewSpeed : 1f;
        while (clock.TryTakeCue(elapsed, out var sound, speed)) PlaySfx(sound);
    }
}
