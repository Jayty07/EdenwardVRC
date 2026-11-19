// Edenward - the passive grid (design document, section 11), one for every class, laid out as WildStar's
// AMP grid: a hexagon of six sections round a centre, each in three tiers from the centre out.
//
//   sections   Assault (damage), Hybrid A/S, Support (the class's second role: healing for the Gunslinger,
//              tanking for the Vanguard), Hybrid S/U, Utility (cooldowns, dashes, interrupts), Hybrid A/U.
//              Clockwise from the upper left, as the page draws them.
//   tier 1     stat nodes of 3 ranks, 1 point a rank. Open from the start.
//   tier 2     AMPs of 2 points. Open once 3 points are in that section's tier 1.
//   tier 3     AMPs of 3 points. Open once 9 points are in that section's tiers 1 and 2.
//   points     one a level and one for each grid node found in the world.
//
// Every node is written for any class: "your resource" is Charge or Momentum, "support abilities" are the
// class's support group (heals for one class, guards and taunts for another), so nothing on the grid is
// dead weight for a class that cannot heal. Each class still spends its own points.
// Change these and the design document together.

public static class EwGridData
{
    public const int Sections = 6;
    public const int Count = 45;            // nodes
    public const int TierTwoAt = 3;         // points in a section's tier 1 that open its tier 2
    public const int TierThreeAt = 9;       // points in a section's tiers 1 and 2 that open its tier 3
    public const int Classes = EwClassData.Count;

    // sections, clockwise from the upper left
    public const int ASSAULT = 0;
    public const int HYBRID_AS = 1;
    public const int SUPPORT = 2;
    public const int HYBRID_SU = 3;
    public const int UTILITY = 4;
    public const int HYBRID_AU = 5;

    public static string[] SectionName()
    {
        return new string[] { "ASSAULT", "HYBRID A/S", "SUPPORT", "HYBRID S/U", "UTILITY", "HYBRID A/U" };
    }

    /// <summary>What a section is for, in a few words.</summary>
    public static string[] SectionRole()
    {
        return new string[]
        {
            "DAMAGE", "DAMAGE THAT KEEPS YOU GOING", "YOUR SUPPORT ABILITIES AND STAYING ALIVE",
            "TAKING HITS", "COOLDOWNS, DASHES AND INTERRUPTS", "BREAKING CASTS AND PUNISHING THEM"
        };
    }

    /// <summary>The direction of each section's middle on the page, in degrees anticlockwise from the right.</summary>
    public static float[] SectionAngle()
    {
        return new float[] { 150f, 90f, 30f, -30f, -90f, -150f };
    }

    /// <summary>Each node's section.</summary>
    public static int[] Section()
    {
        return new int[]
        {
            0, 0, 0, 0, 0, 0, 0, 0,
            1, 1, 1, 1, 1, 1, 1,
            2, 2, 2, 2, 2, 2, 2, 2,
            3, 3, 3, 3, 3, 3, 3,
            4, 4, 4, 4, 4, 4, 4, 4,
            5, 5, 5, 5, 5, 5, 5
        };
    }

    /// <summary>Each node's tier: 1 a stat node, 2 or 3 an AMP.</summary>
    public static int[] Tier()
    {
        return new int[]
        {
            1, 1, 1, 2, 2, 2, 3, 3,
            1, 1, 2, 2, 2, 3, 3,
            1, 1, 1, 2, 2, 2, 3, 3,
            1, 1, 2, 2, 2, 3, 3,
            1, 1, 1, 2, 2, 2, 3, 3,
            1, 1, 2, 2, 2, 3, 3
        };
    }

    public static string[] Name()
    {
        return new string[]
        {
            "ASSAULT POWER", "CRITICAL HIT", "CRITICAL SEVERITY", "BUILDER'S RHYTHM", "SPENDER'S EDGE", "EXECUTIONER", "HEAVY HITTER", "CRITICAL MASS",
            "LIFESTEAL", "FLOW", "BATTLE TRANCE", "RESOURCEFUL", "SIPHON", "EQUILIBRIUM", "BLOODBOUND",
            "SUPPORT POWER", "DEFLECT", "VITALITY", "RESERVE", "SECOND LINE", "HOLDFAST", "RALLY", "GUARDIAN",
            "TOUGHNESS", "RECOVERY", "STAND FIRM", "STEADFAST", "SHRUG OFF", "UNYIELDING", "IRON WILL",
            "COOLDOWNS", "DASH REGEN", "EXPOSURE", "BREAKAWAY", "SLIP", "QUICK CAST", "LONG STEP", "CLEAN GETAWAY",
            "ARMOR PIERCE", "OPPORTUNIST", "OPENING", "HIT AND RUN", "PINPOINT", "EXPOSE WEAKNESS", "DISRUPTOR"
        };
    }

    /// <summary>What a node does: a stat node's words are for one rank.</summary>
    public static string[] Text()
    {
        return new string[]
        {
            // Assault
            "+2% damage a rank.",
            "+1.5% critical hit chance a rank.",
            "Critical hits deal 5% more a rank.",
            "Abilities that build your resource deal 10% more.",
            "Abilities that spend your resource deal 10% more.",
            "15% more damage to foes below 30% health.",
            "Abilities with a cooldown of 30 seconds or more deal 15% more.",
            "A critical hit gives 5 of your resource, once a second.",
            // Hybrid A/S
            "Heal for 1% of the damage you deal a rank.",
            "Your resource builds 3% faster a rank.",
            "An assault ability makes your support abilities 10% stronger for 6 seconds, and a support ability does the same for your assault abilities.",
            "Abilities that spend your resource give back 10% of what they cost.",
            "Critical hits heal you for 1% of your health.",
            "While your resource is between 30 and 70, deal 8% more and take 8% less.",
            "Lifesteal heals twice as much while you are below 50% health.",
            // Support
            "Your support abilities are 2% stronger a rank: their healing, their damage cuts and their damage.",
            "1.5% chance a rank that an enemy hit misses you.",
            "+2% health a rank.",
            "Using a support ability gives 8 of your resource.",
            "Your support abilities' cooldowns are 10% shorter.",
            "Below 40% health, your support abilities are 20% stronger.",
            "Using a support ability heals you for 3% of your health.",
            "Each support ability you use cuts the damage you take by 5% for 6 seconds, up to 3 times.",
            // Hybrid S/U
            "Take 1.5% less damage a rank.",
            "Regain health 15% faster out of combat a rank.",
            "Take 6% less damage while standing still.",
            "A hit taken below 50% health makes your mobility ability ready 2 seconds sooner, once every 6 seconds.",
            "The first hit after 6 seconds without being hit deals 20% less.",
            "Once a fight, a hit that would down you leaves you at 1 health.",
            "Your Deflect chance is doubled below 30% health.",
            // Utility
            "Cooldowns 3% shorter a rank.",
            "Dash charges return 6% faster a rank.",
            "Foes whose cast you break stay Exposed 8% longer a rank.",
            "Breaking a cast makes the interrupting ability's cooldown 30% shorter.",
            "A dodge, dashing out of an enemy telegraph, gives 10 more of your resource.",
            "Your telegraphs fill 15% faster.",
            "Dashes go 25% further.",
            "Breaking a cast gives back a dash charge.",
            // Hybrid A/U
            "Ignore 8% of a foe's Armor a rank.",
            "3% more damage to Exposed foes a rank.",
            "Breaking a cast gives you 15% more damage for 5 seconds.",
            "For 2 seconds after a dash, deal 15% more.",
            "Critical hits on Exposed foes deal 20% more.",
            "Foes whose cast you break stay Exposed 2 seconds longer.",
            "Abilities that interrupt have 20% shorter cooldowns."
        };
    }

    /// <summary>
    /// A stat node's line in the page's summary, after its total, such as "% DAMAGE" for +6% DAMAGE.
    /// Empty for an AMP.
    /// </summary>
    public static string[] StatLine()
    {
        return new string[]
        {
            "% DAMAGE", "% CRITICAL HIT CHANCE", "% CRITICAL DAMAGE", "", "", "", "", "",
            "% LIFESTEAL", "% RESOURCE GAIN", "", "", "", "", "",
            "% SUPPORT POWER", "% DEFLECT", "% HEALTH", "", "", "", "", "",
            "% LESS DAMAGE TAKEN", "% FASTER REGENERATION", "", "", "", "", "",
            "% SHORTER COOLDOWNS", "% FASTER DASH CHARGES", "% LONGER EXPOSED", "", "", "", "", "",
            "% ARMOR PIERCE", "% DAMAGE TO EXPOSED FOES", "", "", "", "", ""
        };
    }

    /// <summary>A stat node's number for one rank, in percent. 0 for an AMP.</summary>
    public static float[] PerRank()
    {
        return new float[]
        {
            2f, 1.5f, 5f, 0f, 0f, 0f, 0f, 0f,
            1f, 3f, 0f, 0f, 0f, 0f, 0f,
            2f, 1.5f, 2f, 0f, 0f, 0f, 0f, 0f,
            1.5f, 15f, 0f, 0f, 0f, 0f, 0f,
            3f, 6f, 8f, 0f, 0f, 0f, 0f, 0f,
            8f, 3f, 0f, 0f, 0f, 0f, 0f
        };
    }

    /// <summary>How many ranks a node has: 3 for a stat node, 1 for an AMP.</summary>
    public static int Ranks(int tier)
    {
        return tier == 1 ? 3 : 1;
    }

    /// <summary>Points for one rank: 1 in tier 1, 2 in tier 2, 3 in tier 3.</summary>
    public static int Cost(int tier)
    {
        return tier;
    }

    /// <summary>Whether the game does each node now. All of them do.</summary>
    public static bool[] Built()
    {
        bool[] built = new bool[Count];
        for (int i = 0; i < Count; i++) built[i] = true;
        return built;
    }

    /// <summary>The role the gate board shows from the heaviest of Assault, Support and Utility: the Support name depends on the class.</summary>
    public static string RoleName(int role, int cls)
    {
        if (role == 0) return "DAMAGE";
        if (role == 1) return EwClassData.Tank()[cls < 0 || cls >= EwClassData.Count ? 0 : cls] ? "TANK" : "HEALER";
        if (role == 2) return "UTILITY";
        return "ALL-ROUNDER";
    }

    // node numbers, for EwCombat
    public const int ASSAULT_POWER = 0;
    public const int CRITICAL_HIT = 1;
    public const int CRITICAL_SEVERITY = 2;
    public const int BUILDERS_RHYTHM = 3;
    public const int SPENDERS_EDGE = 4;
    public const int EXECUTIONER = 5;
    public const int HEAVY_HITTER = 6;
    public const int CRITICAL_MASS = 7;
    public const int LIFESTEAL = 8;
    public const int FLOW = 9;
    public const int BATTLE_TRANCE = 10;
    public const int RESOURCEFUL = 11;
    public const int SIPHON = 12;
    public const int EQUILIBRIUM = 13;
    public const int BLOODBOUND = 14;
    public const int SUPPORT_POWER = 15;
    public const int DEFLECT = 16;
    public const int VITALITY = 17;
    public const int RESERVE = 18;
    public const int SECOND_LINE = 19;
    public const int HOLDFAST = 20;
    public const int RALLY = 21;
    public const int GUARDIAN = 22;
    public const int TOUGHNESS = 23;
    public const int RECOVERY = 24;
    public const int STAND_FIRM = 25;
    public const int STEADFAST = 26;
    public const int SHRUG_OFF = 27;
    public const int UNYIELDING = 28;
    public const int IRON_WILL = 29;
    public const int COOLDOWNS = 30;
    public const int DASH_REGEN = 31;
    public const int EXPOSURE = 32;
    public const int BREAKAWAY = 33;
    public const int SLIP = 34;
    public const int QUICK_CAST = 35;
    public const int LONG_STEP = 36;
    public const int CLEAN_GETAWAY = 37;
    public const int ARMOR_PIERCE = 38;
    public const int OPPORTUNIST = 39;
    public const int OPENING = 40;
    public const int HIT_AND_RUN = 41;
    public const int PINPOINT = 42;
    public const int EXPOSE_WEAKNESS = 43;
    public const int DISRUPTOR = 44;
}
