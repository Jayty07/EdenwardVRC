// Edenward - the Gunslinger's passive grid (design document, section 11), as the design canvas's Grid page
// shows it (build_grid.py there). Three paths of twelve nodes; nodes 4, 8 and 12 of each are keystones.
// Change these and the canvas together.

public static class EwGridData
{
    public const int Paths = 3;
    public const int Nodes = 12;

    public static string[] PathName()
    {
        return new string[] { "ASSAULT", "REMEDY", "VERSATILE" };
    }

    /// <summary>What each path is for, under its name.</summary>
    public static string[] PathRole()
    {
        return new string[] { "FOR DAMAGE", "FOR HEALING", "FOR ALL-ROUND PLAY" };
    }

    /// <summary>What a small node of each path gives.</summary>
    public static string[] SmallText()
    {
        return new string[] { "+1.5% damage.", "+1.5% healing.", "+0.75% damage, healing and health." };
    }

    /// <summary>The nine keystones, path by path: at 4, 8 and 12 points.</summary>
    public static string[] KeyName()
    {
        return new string[]
        {
            "STEADY HANDS", "HOT BARRELS", "DEAD CENTRE",
            "LONG DRESSING", "TRIAGE", "GUARDIAN ROUNDS",
            "QUICK REVIVE", "BROAD TRAINING", "COMBAT SWAP"
        };
    }

    public static string[] KeyText()
    {
        return new string[]
        {
            "Line Shot holds fill 15% faster.",
            "Overdrive drains 25% slower while Mending Rounds is off.",
            "A full-hold Line Shot always lands a critical hit.",
            "Field Dressing lasts 2 seconds longer.",
            "Mending shots heal 25% more on allies below 40% health.",
            "A full-hold mending Line Shot also shields each ally for half the heal.",
            "Reviving an ally takes 2 seconds and restores 20% of your own health.",
            "+3% damage, healing and health for each path with at least 4 points.",
            "Swap to one other loadout of this class in combat, once every 60 seconds. Only the build changes."
        };
    }

    /// <summary>Whether the game does each keystone now. Shields, revives and loadouts are not built yet.</summary>
    public static bool[] KeyBuilt()
    {
        return new bool[] { true, true, true, true, true, false, false, true, false };
    }

    // keystone numbers, for EwCombat
    public const int STEADY_HANDS = 0;
    public const int HOT_BARRELS = 1;
    public const int DEAD_CENTRE = 2;
    public const int LONG_DRESSING = 3;
    public const int TRIAGE = 4;
    public const int GUARDIAN_ROUNDS = 5;
    public const int QUICK_REVIVE = 6;
    public const int BROAD_TRAINING = 7;
    public const int COMBAT_SWAP = 8;
}
