// Edenward - what an item is and what it gives (design document, section 12).
//
// An item is four numbers: an id, an item level, a rarity and a roll. Everything on its tooltip is
// worked out from those, the same way on every client and in Tools/ew_reference.py, so the save
// holds nothing else. The rules:
//   - The fixed value is 10 plus 2 for each item level, times the rarity's multiplier. A weapon's
//     damage and Plating's Armor are that value, a Core's Health is ten times it and a shield
//     holds six times it.
//   - The stat budget is item level x the rarity's rate x the slot's weight, in whole points.
//     One point buys 1 Power, 1 point of a secondary stat or 15 Health.
//   - A Weapon and a Core put half in Power, and Plating puts half in Health. The rest, and all
//     of a Module's, goes to secondary stats: one on a Fine item and two on a Rare or Epic one.
//   - The manufacturer decides how: see EwItemTable's STYLE_ constants.
// The arithmetic is in whole numbers wherever a rounding could differ between two machines.

using UnityEngine;

public static class EwItem
{
    public const int COMMON = 0;
    public const int FINE = 1;
    public const int RARE = 2;
    public const int EPIC = 3;
    public const int RARITIES = 4;

    // the six slots a character wears, in the save's order
    public const int SLOT_WEAPON = 0;
    public const int SLOT_CORE = 1;
    public const int SLOT_PLATING = 2;
    public const int SLOT_SHIELD = 3;
    public const int SLOT_MODULE_A = 4;
    public const int SLOT_MODULE_B = 5;
    public const int SLOTS = 6;

    // the five trays: the two Module slots share one
    public const int TRAY_WEAPON = 0;
    public const int TRAY_CORE = 1;
    public const int TRAY_PLATING = 2;
    public const int TRAY_SHIELD = 3;
    public const int TRAY_MODULE = 4;
    public const int TRAYS = 5;

    // what Stats() returns, in order
    public const int ST_WEAPON = 0;
    public const int ST_HEALTH = 1;
    public const int ST_ARMOR = 2;
    public const int ST_SHIELD = 3;
    public const int ST_POWER = 4;
    public const int ST_PRECISION = 5;       // the four secondary stats, in points: Precision, Tempo, Guard, Flow
    public const int ST_TEMPO = 6;
    public const int ST_GUARD = 7;
    public const int ST_FLOW = 8;
    public const int STATS = 9;

    public const int NO_AUGMENT = 15;

    public static string[] RarityName()
    {
        return new string[] { "Common", "Fine", "Rare", "Epic" };
    }

    public static string[] SlotName()
    {
        return new string[] { "WEAPON", "CORE", "PLATING", "SHIELD", "MODULE A", "MODULE B" };
    }

    public static string[] TrayName()
    {
        return new string[] { "WEAPONS", "CORES", "PLATING", "SHIELDS", "MODULES" };
    }

    public static string[] StatName()
    {
        return new string[] { "Weapon damage", "Health", "Armor", "Shield", "Power", "Precision", "Tempo", "Guard", "Flow" };
    }

    /// <summary>Each rarity's colour as red, green and blue: cream, green, blue and purple, as World of Warcraft orders them.</summary>
    public static float[] RarityColour()
    {
        return new float[]
        {
            0.957f, 0.925f, 0.863f,
            0.36f, 0.82f, 0.36f,
            0.3f, 0.6f, 1f,
            0.72f, 0.42f, 1f
        };
    }

    /// <summary>Whether an id names an item: a kind and a manufacturer that both exist.</summary>
    public static bool Valid(int id)
    {
        return id >= 1 && Kind(id) < EwItemTable.KINDS && Maker(id) < EwItemTable.MAKERS;
    }

    public static int Id(int kind, int maker)
    {
        return 1 + kind * EwItemTable.MAKER_SPAN + maker;
    }

    public static int Kind(int id)
    {
        return (id - 1) / EwItemTable.MAKER_SPAN;
    }

    public static int Maker(int id)
    {
        return (id - 1) % EwItemTable.MAKER_SPAN;
    }

    public static bool IsWeapon(int id)
    {
        return Valid(id) && Kind(id) < EwItemTable.WEAPON_KINDS;
    }

    /// <summary>The tray a kind of item is kept in.</summary>
    public static int TrayOfKind(int kind)
    {
        if (kind < EwItemTable.WEAPON_KINDS) return TRAY_WEAPON;
        if (kind == EwItemTable.KIND_CORE) return TRAY_CORE;
        if (kind == EwItemTable.KIND_PLATING) return TRAY_PLATING;
        if (kind == EwItemTable.KIND_MODULE) return TRAY_MODULE;
        return TRAY_SHIELD;
    }

    /// <summary>The tray a worn slot draws from.</summary>
    public static int TrayOfSlot(int slot)
    {
        return slot >= SLOT_MODULE_A ? TRAY_MODULE : slot;
    }

    /// <summary>The stat budget in whole points: item level x the rarity's rate x the slot's weight, rounded.</summary>
    public static int Budget(int kind, int level, int rarity)
    {
        int rate = 0;                    // ten times the rate: 2, 2.5 and 3.1
        if (rarity == FINE) rate = 20;
        else if (rarity == RARE) rate = 25;
        else if (rarity >= EPIC) rate = 31;
        int weight = 10000;              // ten thousand times the weight: 1, 0.75 and 0.5625
        if (kind == EwItemTable.KIND_PLATING) weight = 7500;
        else if (kind == EwItemTable.KIND_MODULE) weight = 5625;
        else if (kind > EwItemTable.KIND_MODULE) weight = 0;      // a shield has no budget
        return (level * rate * weight + 50000) / 100000;
    }

    // ---- the roll ----

    /// <summary>One step of a 64-bit xorshift: the same numbers on every machine, with shifts and exclusive-ors only.</summary>
    public static ulong Step(ulong s)
    {
        s = s ^ (s << 13);
        s = s ^ (s >> 7);
        s = s ^ (s << 17);
        return s;
    }

    /// <summary>Where an item's roll starts: its four numbers side by side, stirred three times.</summary>
    public static ulong Seed(int id, int level, int rarity, int roll)
    {
        ulong s = 0x9E3779B97F4A7C15UL ^ (ulong)(roll & 0xFFFF) ^ (((ulong)(id & 0xFFFF)) << 20) ^ (((ulong)(level & 0xFF)) << 36) ^ (((ulong)(rarity & 3)) << 44);
        return Step(Step(Step(s)));
    }

    /// <summary>A whole number from 0 up to, and not including, n.</summary>
    public static int Take(ulong s, int n)
    {
        int v = (int)(s >> 33);
        return v % n;
    }

    /// <summary>
    /// The secondary stats an item's points go to: the first stat (0 Precision, 1 Tempo, 2 Guard,
    /// 3 Flow) and its points, then the second, or -1 and 0 when it has only one.
    /// </summary>
    public static int[] Secondaries(int id, int level, int rarity, int roll, int points)
    {
        int[] res = new int[] { -1, 0, -1, 0 };
        if (points <= 0 || rarity <= COMMON || !Valid(id)) return res;
        int maker = Maker(id);
        int style = EwItemTable.MakerStyle()[maker];
        ulong s = Step(Seed(id, level, rarity, roll));
        int r1 = Take(s, 4);
        s = Step(s);
        int r2 = Take(s, 3);
        s = Step(s);
        int r3 = Take(s, 201);
        int count = rarity >= RARE ? 2 : 1;
        if (style == EwItemTable.STYLE_SINGLE || points < 2) count = 1;
        int first = r1;
        if (style == EwItemTable.STYLE_SIGNATURE) first = EwItemTable.MakerStat()[maker];
        else if (style == EwItemTable.STYLE_CHOSEN) first = roll & 3;
        int second = -1;
        int a = points;
        if (count == 2)
        {
            second = (first + 1 + r2) & 3;
            if (style == EwItemTable.STYLE_CHOSEN)
            {
                second = (roll >> 2) & 3;
                if (second == first) second = (first + 1) & 3;
            }
            // a signature stat takes from half to seven tenths; the others split evenly
            int share = style == EwItemTable.STYLE_SIGNATURE ? 500 + r3 : 500;
            a = (points * share + 500) / 1000;
            if (a < 1) a = 1;
            if (a > points - 1) a = points - 1;
        }
        res[0] = first;
        res[1] = a;
        res[2] = second;
        res[3] = points - a;
        return res;
    }

    /// <summary>Everything an item gives, as the ST_ constants order it. The secondary stats are in points.</summary>
    public static float[] Stats(int id, int level, int rarity, int roll)
    {
        float[] st = new float[STATS];
        if (!Valid(id)) return st;
        int kind = Kind(id);
        float fixedValue = EwCombatMath.FixedValue(level, rarity);
        bool power = false;
        bool health = false;
        if (kind < EwItemTable.WEAPON_KINDS)
        {
            st[ST_WEAPON] = fixedValue;
            power = true;
        }
        else if (kind == EwItemTable.KIND_CORE)
        {
            st[ST_HEALTH] = fixedValue * EwTuning.CORE_HEALTH;
            power = true;
        }
        else if (kind == EwItemTable.KIND_PLATING)
        {
            st[ST_ARMOR] = fixedValue;
            health = true;
        }
        else if (kind != EwItemTable.KIND_MODULE)
        {
            st[ST_SHIELD] = fixedValue * EwTuning.SHIELD_CAPACITY;
            return st;
        }
        int budget = Budget(kind, level, rarity);
        if (budget <= 0) return st;
        int first = 0;
        if (power || health) first = budget * (EwItemTable.MakerStyle()[Maker(id)] == EwItemTable.STYLE_PRIMARY ? 6 : 5) / 10;
        if (power) st[ST_POWER] = first;
        if (health) st[ST_HEALTH] = st[ST_HEALTH] + first * EwTuning.HEALTH_PER_POINT;
        int[] sec = Secondaries(id, level, rarity, roll, budget - first);
        if (sec[0] >= 0) st[ST_PRECISION + sec[0]] = st[ST_PRECISION + sec[0]] + sec[1];
        if (sec[2] >= 0) st[ST_PRECISION + sec[2]] = st[ST_PRECISION + sec[2]] + sec[3];
        return st;
    }

    /// <summary>The largest secondary stat of a set of stats, 0 to 3, or -1 when it has none. The earlier one wins a tie.</summary>
    public static int TopSecondary(float[] st)
    {
        int top = -1;
        float most = 0f;
        for (int i = 0; i < 4; i++)
        {
            if (st[ST_PRECISION + i] > most)
            {
                most = st[ST_PRECISION + i];
                top = i;
            }
        }
        return top;
    }

    /// <summary>
    /// What players call it: the manufacturer's word for its largest secondary stat, then the model,
    /// as Borderlands builds a gun's name from a prefix and a title. A Common item is just the model.
    /// </summary>
    public static string Name(int id, int level, int rarity, int roll)
    {
        if (!Valid(id)) return "";
        string model = EwItemTable.ModelName()[Kind(id) * EwItemTable.MAKERS + Maker(id)];
        float[] st = Stats(id, level, rarity, roll);
        int top = TopSecondary(st);
        if (top < 0) return model;
        // a manufacturer's own stat names the item when it ties for the largest
        int own = EwItemTable.MakerStat()[Maker(id)];
        if (own >= 0 && st[ST_PRECISION + own] >= st[ST_PRECISION + top]) top = own;
        return EwItemTable.Prefix()[Maker(id) * 4 + top] + " " + model;
    }

    /// <summary>A Segmented shield's segments: three, four on a Rare one and five on an Epic one. 0 for anything else.</summary>
    public static int Segments(int id, int rarity)
    {
        if (!Valid(id) || Kind(id) != EwItemTable.KIND_SEGMENTED) return 0;
        if (rarity >= EPIC) return 5;
        if (rarity == RARE) return 4;
        return 3;
    }

    /// <summary>
    /// A shield's augments, packed: the first in the low four bits and the second in the next four,
    /// NO_AUGMENT where there is none. A Fine shield has its manufacturer's own augment; a Rare or
    /// Epic one has a second, picked by the roll. A crafted shield's are both the crafter's choice.
    /// </summary>
    public static int Augments(int id, int level, int rarity, int roll)
    {
        int none = NO_AUGMENT | (NO_AUGMENT << 4);
        if (!Valid(id) || Kind(id) <= EwItemTable.KIND_MODULE || rarity <= COMMON) return none;
        int maker = Maker(id);
        int first = maker % EwItemTable.AUGMENTS;
        ulong s = Step(Step(Seed(id, level, rarity, roll)));
        int other = Take(s, EwItemTable.AUGMENTS - 1);
        if (EwItemTable.MakerStyle()[maker] == EwItemTable.STYLE_CHOSEN)
        {
            first = (roll >> 4) % EwItemTable.AUGMENTS;
            other = (roll >> 8) % (EwItemTable.AUGMENTS - 1);
        }
        if (rarity < RARE) return first | (NO_AUGMENT << 4);
        int second = (first + 1 + other) % EwItemTable.AUGMENTS;
        return first | (second << 4);
    }

    public static bool HasAugment(int packed, int augment)
    {
        return (packed & 15) == augment || ((packed >> 4) & 15) == augment;
    }

    /// <summary>What a vendor gives for it, in Shards.</summary>
    public static int Price(int level, int rarity)
    {
        int step = 1;
        if (rarity == FINE) step = 3;
        else if (rarity == RARE) step = 8;
        else if (rarity >= EPIC) step = 20;
        return Mathf.RoundToInt((EwTuning.SELL_BASE + EwTuning.SELL_PER_LEVEL * level) * step);
    }

    /// <summary>Packs a crafted item's roll: the two secondary stats the crafter chose, and for a shield its two augments.</summary>
    public static int CraftedRoll(int firstStat, int secondStat, int firstAugment, int secondAugment)
    {
        int other = (secondAugment - firstAugment - 1 + EwItemTable.AUGMENTS * 2) % EwItemTable.AUGMENTS;
        return (firstStat & 3) | ((secondStat & 3) << 2) | ((firstAugment % EwItemTable.AUGMENTS) << 4) | ((other % (EwItemTable.AUGMENTS - 1)) << 8);
    }
}
