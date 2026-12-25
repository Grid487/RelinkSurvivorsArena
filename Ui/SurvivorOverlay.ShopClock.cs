using System.Numerics;
using ImGuiNET;

namespace ChaosSurvivors.Ui;

internal sealed partial class SurvivorOverlay
{
    // W and S also browse the shops, so a player walking away from one still holds them. They never confirm anything.
    private const Controls ShopBrowse = Controls.Left | Controls.Right | Controls.Up | Controls.Down;

    private bool _wasOwnedNpcShop;
    private Controls _shopExitHeld;

    // Keep only the keys that were already held at the close boundary. New presses cannot prolong quarantine.
    private bool UpdateShopRelease(bool closedThisFrame, Controls held, bool focused)
    {
        if (closedThisFrame) _pendingCommand = null;
        _shopExitHeld = !focused ? Controls.None : closedThisFrame ? held : _shopExitHeld & held;
        return _shopExitHeld != Controls.None;
    }

    // Only the offline UI preview selects the comparison prototype. The game uses the wallet grouping.
    internal bool PreviewShopClockAtTitle { get; set; }
    internal Vector4 PreviewShopClockBounds { get; private set; }
    internal Vector4 PreviewShopWalletBounds { get; private set; }
    internal float PreviewShopTitleRight { get; private set; }

    /// <summary>The shop clock is a read-only view of director time; rendering never advances time or plays audio.</summary>
    private void ShopClockHeader(ImDrawListPtr dl, Vector2 size, float s, string title, float remaining,
        float total, bool grace, IReadOnlyList<(string Label, string Value)> wallet, float titleStartX = -1f)
    {
        float right = size.X - 48f * s, y = 30f * s, h = 40f * s;
        float walletLeft = InfoCapsule(dl, right, y, s, wallet);
        float titleEnd = (titleStartX >= 0f ? titleStartX : 104f * s) + Measure(_title, Font.Screen48 * s, title).X
            + 16f * s + MeasureHexTag("CHAOS++", s);
        PreviewShopTitleRight = titleEnd;
        PreviewShopWalletBounds = new(walletLeft, y, right, y + h);
        PreviewShopClockBounds = default;
        if (!(total > 0f) || !float.IsFinite(remaining)) return; // Unlimited F5 sandbox: no urgency chrome.

        int seconds = Math.Clamp((int)MathF.Ceiling(remaining), 0, 5999);
        bool critical = grace || remaining <= 10f, warning = !critical && remaining <= 20f;
        float pulse = 0.5f + 0.5f * MathF.Cos(remaining * MathF.Tau * (critical ? 1f : 0.55f));
        uint fill = critical ? Tint(Rose34, 247) : warning ? Tint(Bronze32, 245) : Tint(Navy26, 237);
        uint rim = critical ? Rose74 : warning ? Amber87b : Slate81;
        string label = grace ? "DECIDE" : "SESSION";
        float w = 164f * s;
        float left = PreviewShopClockAtTitle ? titleEnd + 20f * s : walletLeft - w;
        if (left < titleEnd + 12f * s || left + w > walletLeft + 0.1f)
        {
            // Long titles and wallet values get independent rows, not smaller or clipped text.
            left = right - w;
            y = 73f * s;
            h = 30f * s;
        }
        float x1 = left + w, slant = 10f * s;
        Vector2 tl = new(left + slant, y), tr = new(x1, y), br = new(x1 - slant, y + h), bl = new(left, y + h);
        dl.AddQuadFilled(tl, tr, br, bl, fill);
        dl.AddQuad(tl, tr, br, bl, Fade(rim, warning || critical ? 0.65f + 0.35f * pulse : 0.75f), (critical ? 1.8f : 1.2f) * s);
        float cx = left + 20f * s;
        DrawDiamond(dl, new(cx, y + h * 0.5f), 3f * s, 3f * s, rim);
        TextSpaced(dl, _small, Font.Caption * s, new(cx + 8f * s, y + (h - 12.5f * s) * 0.5f), rim, label, 1f * s);
        // Draw decimal places in fixed cells even when the body face uses proportional numerals.
        string time = $"{seconds / 60:00}:{seconds % 60:00}";
        float glyph = Font.Value * s, cell = 12f * s, x = x1 - 18f * s - 4.45f * cell;
        foreach (char ch in time)
        {
            string digit = ch.ToString();
            float step = ch == ':' ? cell * 0.45f : cell;
            TextBold(dl, _body, glyph, new(x + (step - Measure(_body, glyph, digit).X) / 2, y + (h - glyph) / 2 - s), HudText, digit, 0.45f * s);
            x += step;
        }
        PreviewShopClockBounds = new(left, y, x1, y + h);
        if (critical)
        {
            // Secondary banner stays in the header's subtitle band, clear of combat controls and the modal footer.
            string hint = grace ? "DECIDE NOW  /  KEEP OR EQUIP" : "SHOP CLOSING";
            float hs = Font.Label * s, hw = Measure(_body, hs, hint).X;
            float hx = (y > 70f * s ? left - 16f * s : right) - hw;
            dl.AddRectFilled(new(hx - 12f * s, 76f * s), new(hx + hw + 12f * s, 102f * s), Tint(Red43, 235), 2f * s);
            TextBold(dl, _body, hs, new(hx, 80f * s), HudText, hint, 0.45f * s);
        }
    }
}
