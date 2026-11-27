// Edenward - the six classes as the combat manager and the tablet need them: name, weapon, resource and the
// starting action set (design document, section 9, the class table, and Tools/data/class_kits.py). The class
// numbers are the save's: 0 Gunslinger, 1 Vanguard, 2 Mender, 3 Weaver, 4 Shade, 5 Tinkerer.

public static class EwClassData
{
    public const int Count = 6;
    public const int GUNSLINGER = 0;
    public const int VANGUARD = 1;
    public const int MENDER = 2;
    public const int WEAVER = 3;
    public const int SHADE = 4;
    public const int TINKERER = 5;

    public static string[] Name()
    {
        return new string[] { "GUNSLINGER", "VANGUARD", "MENDER", "WEAVER", "SHADE", "TINKERER" };
    }

    public static string[] Weapon()
    {
        return new string[] { "Twin spell pistols", "Chain-greatsword and arm cannon", "Twin emitters", "A focus, worn on the hands", "Twin claws", "Rifle and bots" };
    }

    /// <summary>
    /// Each class's own jump in the air, after Destiny 2's class jumps (the movement pivot of
    /// 27 November 2026). EwMotion does them; the numbers are in the tuning table.
    /// </summary>
    public static string[] JumpName()
    {
        return new string[] { "Triple Jump", "Catapult Lift", "Burst Glide", "Thread Pull", "Shadow Blink", "Hover Jets" };
    }

    public static string[] JumpWords()
    {
        return new string[]
        {
            "Two more jumps in the air, about 4 m up in all, each one turning you toward the stick",
            "A rocket burst 4 m upward. Jump again high up to slam into the ground",
            "A burst up and forward, then a slow glide for up to 3 seconds. Jump again to drop",
            "A thread from the off hand pulls you to a surface up to 25 m away and flings you up over its edge. Every 5 seconds",
            "A blink 7 m that always angles upward, steeper as you look up: 4 to 6 m high",
            "Hold jump to climb on the jets, let go to hold still and aim, tap it to drop. Up to 3 seconds",
        };
    }

    /// <summary>The second role: true for a tank class, false for a healer class. Every class also deals damage.</summary>
    public static bool[] Tank()
    {
        return new bool[] { false, true, false, false, true, true };
    }

    public static string[] ResourceName()
    {
        return new string[] { "CHARGE", "MOMENTUM", "CELLS", "FOCUS", "EDGE", "HEAT" };
    }

    /// <summary>The resource's top: Charge, Momentum, Focus and Heat run to 100, Cells to 4, Edge to 5.</summary>
    public static float[] ResourceMax()
    {
        return new float[] { 100f, 100f, 4f, 100f, 5f, 100f };
    }

    /// <summary>The resource bar's colour, as red, green and blue in turn for each class.</summary>
    public static float[] ResourceColour()
    {
        return new float[]
        {
            1f, 0.769f, 0.18f,
            1f, 0.42f, 0.2f,
            0.38f, 0.92f, 0.86f,
            0.78f, 0.6f, 1f,
            0.86f, 0.3f, 0.42f,
            1f, 0.55f, 0.16f
        };
    }

    /// <summary>
    /// How the resource moves on its own, a share of its top each second: Cells refill always, as the Medic's
    /// actuators do; Heat vents always; Focus refills fast out of combat and not at all in it, so a long
    /// fight slowly wears it down; the others fade only out of combat.
    /// </summary>
    public static float[] ResourceDrift()
    {
        return new float[] { -0.05f, -0.05f, 0.0625f, 0.1f, -0.05f, -0.05f };
    }

    /// <summary>Whether the resource drifts in combat too, not only out of it.</summary>
    public static bool[] DriftInCombat()
    {
        return new bool[] { false, false, true, false, false, true };
    }

    /// <summary>Whether a class starts full: the Mender's Cells and the Weaver's Focus do.</summary>
    public static bool[] StartFull()
    {
        return new bool[] { false, false, true, true, false, false };
    }

    /// <summary>The weapon attack of each arm, main then off, class by class. The Tinkerer's off hand marks a foe for its bots; the rifle shoots straighter with that hand on it.</summary>
    public static int[] WeaponAttacks()
    {
        return new int[]
        {
            EwAbilityTable.QUICK_DRAW, EwAbilityTable.QUICK_DRAW,
            EwAbilityTable.CHAIN_SWING, EwAbilityTable.ARC_SHOT,
            EwAbilityTable.EMITTER_PULSE, EwAbilityTable.EMITTER_PULSE,
            EwAbilityTable.THREAD_BOLT, EwAbilityTable.THREAD_BOLT,
            EwAbilityTable.CLAW_STRIKE, EwAbilityTable.CLAW_STRIKE,
            EwAbilityTable.RIFLE_SHOT, EwAbilityTable.MARKING_DART
        };
    }

    public static int[] Mobility()
    {
        return new int[] { EwAbilityTable.QUICKSTEP, EwAbilityTable.RIPCORD, EwAbilityTable.PHASE_STEP, EwAbilityTable.UNRAVEL, EwAbilityTable.SHADOWSTEP, EwAbilityTable.ROCKET_HOP };
    }

    public static int[] Signature()
    {
        return new int[] { EwAbilityTable.OVERDRIVE, EwAbilityTable.REDLINE, EwAbilityTable.FULL_CHARGE, EwAbilityTable.TAPESTRY, EwAbilityTable.NIGHT_HUNT, EwAbilityTable.EXO_SURGE };
    }

    /// <summary>The proving ground's wheels: eight places a class, the main arm's four then the off arm's.</summary>
    public static int[] Wheels()
    {
        return new int[]
        {
            EwAbilityTable.SCATTER_SHOT, EwAbilityTable.BARRAGE, EwAbilityTable.FAN_FIRE, EwAbilityTable.DEADEYE,
            EwAbilityTable.LINE_SHOT, EwAbilityTable.JOLT_ROUND, EwAbilityTable.MENDING_ROUNDS, EwAbilityTable.FIELD_DRESSING,

            EwAbilityTable.TEETH_IN, EwAbilityTable.SAWTOOTH_ARC, EwAbilityTable.OVERHEAD_RIP, EwAbilityTable.BURY_THE_BLADE,
            EwAbilityTable.CONCUSSION_ROUND, EwAbilityTable.CHALLENGE_FLARE, EwAbilityTable.HOLD_THE_LINE, EwAbilityTable.BRACE,

            EwAbilityTable.ARC_DISCHARGE, EwAbilityTable.STATIC_LANCE, EwAbilityTable.FIELD_BURST, EwAbilityTable.COLLIDER,
            EwAbilityTable.MENDING_EMISSION, EwAbilityTable.RESTORATIVE_FIELD, EwAbilityTable.SURGE_HEAL, EwAbilityTable.PARALYZE_PULSE,

            EwAbilityTable.WARP_LANCE, EwAbilityTable.TWIN_WEAVE, EwAbilityTable.PHANTOM_BLADES, EwAbilityTable.MIND_BURST,
            EwAbilityTable.MENDING_LINE, EwAbilityTable.SOOTHING_LANE, EwAbilityTable.LIFE_WEAVE, EwAbilityTable.SNAP,

            EwAbilityTable.SHRED, EwAbilityTable.IMPALE, EwAbilityTable.EVISCERATE, EwAbilityTable.WHIRLING_CLAWS,
            EwAbilityTable.STAGGER, EwAbilityTable.PROVOKING_STRIKE, EwAbilityTable.FERAL_STANCE, EwAbilityTable.NANO_SKIN,

            EwAbilityTable.PULSE_SHOT, EwAbilityTable.BOLT_CASTER, EwAbilityTable.SHOCK_PULSE, EwAbilityTable.ZAP,
            EwAbilityTable.ARTILLERY_BOT, EwAbilityTable.CODE_RED, EwAbilityTable.BRUISER_BOT, EwAbilityTable.FLAK_BOT
        };
    }
}
