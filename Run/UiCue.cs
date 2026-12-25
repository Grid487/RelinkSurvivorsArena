namespace ChaosSurvivors;

/// <summary>What each interface sound means. One role, one native event, so a sound never says two
/// different things. Every name was checked against the game's ui.bnk; levels and timings are in
/// research/UI_MOTION_AND_SOUND.md.</summary>
internal static class UiCue
{
    // Routine: constant, quiet, instant.
    public const string Move = "ui_system_cmn_cursor";
    public const string Tab = "ui_system_cmn_tab_lr";
    /// <summary>One prize lands on its card while a chest is open.</summary>
    public const string ItemTick = "ui_system_information_item02_other1";

    // Confirm: the player chose something.
    public const string Confirm = "ui_system_cmn_decide";
    public const string SoftConfirm = "ui_system_WinAssist02_decide";
    /// <summary>A small switch flipped: a substat lock, a music track.</summary>
    public const string Toggle = "ui_system_evaluation01_other3";
    /// <summary>The thing on offer is now yours: a draft card, a new roll.</summary>
    public const string Equip = "ui_system_skilltree_square_decide04";
    public const string Cancel = "ui_system_cmn_remove";
    public const string Open = "ui_system_PauseTop_window_open";
    public const string Close = "ui_system_PauseTop_window_close";
    /// <summary>The action was refused. Never use it for anything else.</summary>
    public const string Refused = "ui_system_cmn_error";

    // Reward: the player gained something, or the run changed.
    public const string Purchase = "ui_system_lb_menu_select_list01_decide";
    /// <summary>A skill mastery was learned. Relink plays this when a mastery node is filled.</summary>
    public const string Learn = "ui_system_skilltree_square_decide03";
    public const string LevelUp = "ui_battle_pl_levelup01_window_open";
    /// <summary>Something appeared or changed in the field: a merchant, an altar, a vault, a fever.</summary>
    public const string Event = "ui_system_Dialog_other4";
    /// <summary>A lasting achievement: an unlock or a new best.</summary>
    public const string Notice = "ui_system_information_item01_other3";
    public const string RewardSmall = "ui_system_reward01_other1";
    public const string RewardBig = "ui_system_reward01_other2";
    public const string BossArrival = "ui_battle_bossbattle01_window_open";
    public const string Loss = "ui_system_gameover01_window_open";

    // Jackpot: rare. Rolan's graded hits live in RollRevealPlan.
    public const string RewardGrand = "ui_system_upgrade_maxlevelup01_window_open";
    public const string Evolution = "ui_system_upgrade_success01_window_open";
    public const string Ascension = "ui_system_shop_gene_get01_other1";
    /// <summary>Seconds before <see cref="Ascension"/> reaches its loudest onset.</summary>
    public const float AscensionLatency = 0.33f;
    public const float EvolutionLatency = 0.24f;

    /// <summary>Opening a chest, graded by how many prizes it holds.</summary>
    public static string ChestHit(int tier) => tier >= 5 ? RewardGrand : tier >= 3 ? RewardBig : RewardSmall;
}
