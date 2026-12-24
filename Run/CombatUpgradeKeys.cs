namespace ChaosSurvivors;

// Separate the run input allowlist from the Folca shop controls.
// Bits 0..2 select the corresponding card; bit 3 rerolls.
internal static class CombatUpgradeKeys
{
    public static int Read(Func<int, bool> down)
    {
        int mask = 0;
        for (int i = 0; i < 4; i++)
            if (down(0x61 + i)) mask |= 1 << i;
        return mask;
    }
}
