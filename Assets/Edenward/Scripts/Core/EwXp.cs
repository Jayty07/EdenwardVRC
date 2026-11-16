// Edenward - the experience curve and rested experience (design document, section 11).
//
// These are the baked defaults. The live balance table will be able to override
// the numbers once the table loader exists.

public static class EwXp
{
    public const int LEVEL_CAP = 30;

    // What each source is worth, in tenths of a minute of the level's target time.
    public const int SRC_STORY_STEP = 50;
    public const int SRC_TASK = 25;
    public const int SRC_DISCOVERY = 20;
    public const int SRC_STANDARD_ENEMY = 1;
    public const int SRC_EXPEDITION = 120;
    public const int SRC_DUNGEON = 250;
    public const int SRC_WORLD_BOSS = 80;
    public const int SRC_ZONE_EVENT = 50;

    // Rested pool, in thousandths of a level.
    public const int RESTED_CAP = 1500;          // 150% of a level
    public const int RESTED_GAIN = 50;           // 5% of a level ...
    public const int RESTED_GAIN_MINUTES = 480;  // ... for every 8 hours away

    // Minutes of target time to go from `level` to the next level.
    public static int MinutesForLevel(int level)
    {
        if (level < 1) return 0;
        if (level < 10) return 10 + 5 * (level - 1);
        if (level < 20) return 60;
        if (level < 30) return 78;
        return 0;
    }

    // Experience earned for each minute of target time at `level`.
    public static int RatePerMinute(int level)
    {
        return 40 + 10 * level;
    }

    // Experience needed to go from `level` to the next level. Zero at the cap.
    public static int XpForLevel(int level)
    {
        return MinutesForLevel(level) * RatePerMinute(level);
    }

    // Experience for one source at `level`. Pass one of the SRC_ constants.
    public static int XpForSource(int tenthsOfMinute, int level)
    {
        return tenthsOfMinute * RatePerMinute(level) / 10;
    }

    // Adds experience and levels up as far as it reaches, never past `cap`.
    // Returns the number of levels gained.
    public static int AddXp(ref int level, ref int xp, int gain, int cap)
    {
        int gained = 0;
        if (level < 1) level = 1;
        if (cap > LEVEL_CAP) cap = LEVEL_CAP;
        if (level >= cap)
        {
            xp = 0;
            return 0;
        }

        xp = xp + gain;
        int need = XpForLevel(level);
        while (level < cap && need > 0 && xp >= need)
        {
            xp = xp - need;
            level = level + 1;
            gained = gained + 1;
            need = XpForLevel(level);
        }
        if (level >= cap) xp = 0;
        return gained;
    }

    // Grows the rested pool for time spent away. Returns the new pool.
    public static int RestedAfterAway(int pool, int minutesAway)
    {
        if (minutesAway <= 0) return pool;
        // cap the input first so the multiplication cannot overflow
        int capMinutes = RESTED_CAP * RESTED_GAIN_MINUTES / RESTED_GAIN;
        if (minutesAway > capMinutes) minutesAway = capMinutes;
        pool = pool + minutesAway * RESTED_GAIN / RESTED_GAIN_MINUTES;
        if (pool > RESTED_CAP) pool = RESTED_CAP;
        return pool;
    }

    // Applies the rested bonus to a gain from a kill or a run (never to quest experience).
    // The bonus matches the gain until the pool runs out. Returns the total gain.
    public static int ApplyRested(int gain, int level, ref int pool)
    {
        int levelXp = XpForLevel(level);
        if (gain <= 0 || pool <= 0 || levelXp <= 0) return gain;

        int poolXp = pool * levelXp / 1000;
        int bonus = gain;
        if (bonus > poolXp) bonus = poolXp;
        if (bonus <= 0) return gain;

        // round the cost up, so a small bonus can never leave the pool untouched
        int cost = (bonus * 1000 + levelXp - 1) / levelXp;
        pool = pool - cost;
        if (pool < 0) pool = 0;
        return gain + bonus;
    }
}
