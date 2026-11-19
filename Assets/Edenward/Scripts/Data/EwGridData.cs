// Edenward - each class's passive grid (design document, section 11 and "Vanguard kit"), as the design
// canvas's Grid page shows it (build_grid.py there). Three paths of twelve nodes; nodes 4, 8 and 12 of each
// are keystones. The first path is always Assault and the third always Versatile, which every class shares;
// the second is the class's own role: Remedy for the Gunslinger, Bulwark for the Vanguard. A class that
// cannot heal gets nothing from healing, so its Versatile path gives damage and health only.
// Change these and the canvas together. cls is 0 the Gunslinger, 1 the Vanguard.

public static class EwGridData
{
    public const int Paths = 3;
    public const int Nodes = 12;
    public const int Classes = 2;

    /// <summary>Whether a class heals at all. One that does not gets no healing from the grid.</summary>
    public static bool Heals(int cls)
    {
        return cls != 1;
    }

    public static string[] PathName(int cls)
    {
        if (cls == 1) return new string[] { "ASSAULT", "BULWARK", "VERSATILE" };
        return new string[] { "ASSAULT", "REMEDY", "VERSATILE" };
    }

    /// <summary>What each path is for, under its name.</summary>
    public static string[] PathRole(int cls)
    {
        if (cls == 1) return new string[] { "FOR DAMAGE", "FOR TANKING", "FOR ALL-ROUND PLAY" };
        return new string[] { "FOR DAMAGE", "FOR HEALING", "FOR ALL-ROUND PLAY" };
    }

    /// <summary>What a small node of each path gives, for the card over a node.</summary>
    public static string[] SmallText(int cls)
    {
        if (cls == 1) return new string[] { "+1.5% damage.", "+1.5% health.", "+0.75% damage and health." };
        return new string[] { "+1.5% damage.", "+1.5% healing.", "+0.75% damage, healing and health." };
    }

    /// <summary>The short rule under each path's name.</summary>
    public static string[] RuleText(int cls)
    {
        if (cls == 1) return new string[] { "+1.5% DAMAGE A SMALL NODE", "+1.5% HEALTH A SMALL NODE", "+0.75% OF EACH A SMALL NODE" };
        return new string[] { "+1.5% DAMAGE A SMALL NODE", "+1.5% HEALING A SMALL NODE", "+0.75% OF EACH A SMALL NODE" };
    }

    /// <summary>The role the gate board shows for each path when it is the heaviest.</summary>
    public static string[] RoleName(int cls)
    {
        if (cls == 1) return new string[] { "DAMAGE", "TANK", "ALL-ROUNDER" };
        return new string[] { "DAMAGE", "HEALER", "ALL-ROUNDER" };
    }

    /// <summary>The nine keystones, path by path: at 4, 8 and 12 points.</summary>
    public static string[] KeyName(int cls)
    {
        if (cls == 1)
        {
            return new string[]
            {
                "HEAVY TEETH", "RUNNING HOT", "HEADSMAN",
                "SET FEET", "GRUDGE", "LAST WORD",
                "QUICK REVIVE", "BROAD TRAINING", "COMBAT SWAP"
            };
        }
        return new string[]
        {
            "STEADY HANDS", "HOT BARRELS", "DEAD CENTRE",
            "LONG DRESSING", "TRIAGE", "GUARDIAN ROUNDS",
            "QUICK REVIVE", "BROAD TRAINING", "COMBAT SWAP"
        };
    }

    public static string[] KeyText(int cls)
    {
        if (cls == 1)
        {
            return new string[]
            {
                "Full swings build 4 more Momentum.",
                "Redline lasts 3 seconds longer.",
                "Bury the Blade deals double below 40% health, not 30%.",
                "A raised-blade guard turns 60% of damage from the front, not 50%.",
                "Taunted foes deal 10% less damage to you.",
                "Unbroken heals 25% of your health when it ends.",
                "Reviving an ally takes 2 seconds and restores 20% of your own health.",
                "+3% damage and health for each path with at least 4 points.",
                "Swap to one other loadout of this class in combat, once every 60 seconds. Only the build changes."
            };
        }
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

    /// <summary>Whether the game does each keystone now. Shields, revives, Unbroken and loadout swaps are not built yet.</summary>
    public static bool[] KeyBuilt(int cls)
    {
        if (cls == 1) return new bool[] { true, true, true, true, true, false, false, true, false };
        return new bool[] { true, true, true, true, true, false, false, true, false };
    }

    // keystone numbers, for EwCombat: the Gunslinger's
    public const int STEADY_HANDS = 0;
    public const int HOT_BARRELS = 1;
    public const int DEAD_CENTRE = 2;
    public const int LONG_DRESSING = 3;
    public const int TRIAGE = 4;
    public const int GUARDIAN_ROUNDS = 5;
    // the Vanguard's
    public const int HEAVY_TEETH = 0;
    public const int RUNNING_HOT = 1;
    public const int HEADSMAN = 2;
    public const int SET_FEET = 3;
    public const int GRUDGE = 4;
    public const int LAST_WORD = 5;
    // Versatile, every class's
    public const int QUICK_REVIVE = 6;
    public const int BROAD_TRAINING = 7;
    public const int COMBAT_SWAP = 8;
}
