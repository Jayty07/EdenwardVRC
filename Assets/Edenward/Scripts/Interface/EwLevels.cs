using UdonSharp;
using UnityEngine;
using VRC.SDK3.Persistence;
using VRC.SDKBase;

/// <summary>
/// A character's level progression (design document, sections 9 and 11). Levels and experience came in
/// code drop 46; code drop 47 adds what a level gives.
///
/// Each class of each character keeps its own level and its experience into that level: four bytes a
/// class, in the layout EwSave gives a class (level, then three bytes of experience). After the six
/// classes come the minute the character was last played and its rested pool.
///
///   - The curve: a level costs its target minutes times (40 + 10 x level) experience. A story step is
///     worth 5 minutes, a task 2.5, a discovery 2, a standard enemy 0.1. Enemies of other ranks give the
///     rank's multiple, and an enemy far below the player gives nothing. The cap is 10 at Release 1.
///   - Rested experience: time away fills a pool, 5% of a level for every 8 hours up to 150%, and the
///     pool doubles experience from kills until it is used up. Quests and discoveries are not doubled.
///   - A level gives one tier point and one grid point (the tablet counts them from the level), the
///     abilities of that level, placed on a wheel by themselves when a place is free, and at set levels
///     another place on each arm's wheel.
///   - Classes: one character holds them all, each at its own level. Another class opens once any class
///     reaches level 5, and a starter class learned later begins at level 3 with a starter weapon. The
///     trainers are not built, so the Character page's class list teaches it.
///
/// A character made before code drop 46 is the proving ground's test character: every class at
/// testLevel, every ability and wheel place open, and no experience, as its fights were tuned.
///
/// Not here yet: experience shared across a party, runs, the daily first-run bonus and level sync.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwLevels : UdonSharpBehaviour
{
    public EwCombat combat;
    public EwInventory inventory;
    public EwTablet tablet;
    public EwCharacters characters;
    [Tooltip("Plays the level-up stinger to this player alone.")]
    public AudioSource stinger;
    public AudioClip levelUpClip;
    [Tooltip("The level a character from before code drop 46 plays at: the proving ground's test level.")]
    public int testLevel = 6;

    [HideInInspector] public int slot;
    [HideInInspector] public bool veteran = true;      // set by the character list before _LoadSlot

    private const string Key = "ew_pg_levels";
    private const int PerClass = 4;
    private const int SeenAt = 24;                     // 4 bytes: the minute it was last played, counted from 1970
    private const int RestedAt = 28;                   // 2 bytes: the rested pool, in thousandths of a level
    private const int BlockSize = 30;

    private bool started;
    private VRCPlayerApi me;
    private byte[] block;
    private int shownClass = -1;
    private float saveAt = -1f;
    private bool played;                               // a character has been picked since joining
    private bool fitHeld;                              // between _LoadSlot and _Refresh: the wheels are another character's
    private int grantFrom = -1;                        // abilities above this level are new to the class: -1 for none
    private bool announce;
    private float minuteAt;
    private int lastClass = -1;                        // the last class in play that the character has

    private void Start()
    {
        Init();
    }

    private void Init()
    {
        if (started) return;
        started = true;
        me = Networking.LocalPlayer;
        block = new byte[BlockSize];
    }

    private string KeyOf(int s)
    {
        return s == 0 ? Key : Key.Replace("ew_pg_", "ew_pg" + s.ToString() + "_");
    }

    /// <summary>Minutes since 1970, from VRChat's network clock.</summary>
    private int NowMinutes()
    {
        System.DateTime now = Networking.GetNetworkDateTime();
        long minutes = (now.Ticks - 621355968000000000L) / 600000000L;
        if (minutes < 0L) minutes = 0L;
        if (minutes > 2000000000L) minutes = 2000000000L;
        return (int)minutes;
    }

    private void Save()
    {
        if (!played) return;
        long minute = NowMinutes();
        EwBytes.PutU32(block, SeenAt, (uint)minute);
        PlayerData.SetBytes(KeyOf(slot), block);
        saveAt = -1f;
    }

    public void _Flush()
    {
        Init();
        if (played) Save();
    }

    /// <summary>
    /// The character list picked a character: its classes' levels come back, and its rested pool grows for
    /// the time it was away. The wheels still belong to the character before it, so nothing is fitted to
    /// the level until _Refresh.
    /// </summary>
    public void _LoadSlot()
    {
        Init();
        EwBytes.Clear(block, 0, BlockSize);
        byte[] saved;
        if (Utilities.IsValid(me) && PlayerData.TryGetBytes(me, KeyOf(slot), out saved) && saved != null)
        {
            // a save from code drop 46 holds the six classes alone
            for (int i = 0; i < BlockSize && i < saved.Length; i++) block[i] = saved[i];
        }
        played = true;
        saveAt = -1f;
        fitHeld = true;
        lastClass = -1;
        grantFrom = -1;
        if (!veteran) Rest();
        Apply();
    }

    /// <summary>The character's class is in play and its wheels are loaded: fit them to its level.</summary>
    public void _Refresh()
    {
        Init();
        fitHeld = false;
        Apply();
    }

    /// <summary>A character has just been made in this slot: every class starts again.</summary>
    public void _NewArrival()
    {
        Init();
        EwBytes.Clear(block, 0, BlockSize);
        played = true;
        fitHeld = false;
        grantFrom = -1;
        lastClass = -1;
        Apply();                 // learns the class it was made as, at level 1
        Save();
    }

    /// <summary>Time away fills the rested pool (section 11).</summary>
    private void Rest()
    {
        int last = EwBytes.GetI32(block, SeenAt);
        int now = NowMinutes();
        if (last <= 0 || now <= last) return;
        int away = now - last;
        int perStep = Mathf.RoundToInt(EwTuning.RESTED_HOURS * 60f);
        int gainStep = Mathf.RoundToInt(EwTuning.RESTED_GAIN);
        int cap = Mathf.RoundToInt(EwTuning.RESTED_CAP);
        // cap the time first, so the multiplication stays small
        int most = cap * perStep / Mathf.Max(1, gainStep);
        if (away > most) away = most;
        int pool = EwBytes.GetU16(block, RestedAt) + away * gainStep / Mathf.Max(1, perStep);
        if (pool > cap) pool = cap;
        EwBytes.PutU16(block, RestedAt, pool);
    }

    // =====================================================================================
    // what the block holds
    // =====================================================================================

    private int Raw(int cls)
    {
        if (cls < 0 || cls >= EwClassData.Count) return 0;
        return EwBytes.GetU8(block, cls * PerClass);
    }

    private int LevelOf(int cls)
    {
        int level = Raw(cls);
        if (level <= 0) return veteran ? testLevel : 1;
        return level;
    }

    private int XpOf(int cls)
    {
        int at = cls * PerClass + 1;
        return EwBytes.GetU8(block, at) + EwBytes.GetU8(block, at + 1) * 256 + EwBytes.GetU8(block, at + 2) * 65536;
    }

    private void Put(int cls, int level, int xp)
    {
        int at = cls * PerClass;
        if (xp < 0) xp = 0;
        if (xp > 16777215) xp = 16777215;
        EwBytes.PutU8(block, at, Mathf.Clamp(level, 1, 255));
        EwBytes.PutU8(block, at + 1, xp % 256);
        EwBytes.PutU8(block, at + 2, (xp / 256) % 256);
        EwBytes.PutU8(block, at + 3, (xp / 65536) % 256);
    }

    private int Cap()
    {
        return Mathf.RoundToInt(EwTuning.LEVEL_CAP_NOW);
    }

    // EwXp's curve, kept here as well because EwXp has methods Udon cannot call (ref parameters):
    // the numbers are section 11's, and a change to one must be made to the other.
    private int XpForLevel(int level)
    {
        int minutes = 0;
        if (level >= 1 && level < 10) minutes = 10 + 5 * (level - 1);
        else if (level >= 10 && level < 20) minutes = 60;
        else if (level >= 20 && level < 30) minutes = 78;
        return minutes * (40 + 10 * level);
    }

    private int XpForSource(int tenthsOfMinute, int level)
    {
        return tenthsOfMinute * (40 + 10 * level) / 10;
    }

    /// <summary>How many places each arm's wheel has at a level (section 19: places open with level).</summary>
    private int Places(int level)
    {
        int places = Mathf.RoundToInt(EwTuning.WHEEL_PLACES_START);
        if (level >= Mathf.RoundToInt(EwTuning.WHEEL_THIRD_LEVEL)) places = 3;
        if (level >= Mathf.RoundToInt(EwTuning.WHEEL_FOURTH_LEVEL)) places = 4;
        return places;
    }

    // =====================================================================================
    // for the tablet, the title board and the starting battlefield
    // =====================================================================================

    /// <summary>The level of the class in play.</summary>
    public int _Level()
    {
        Init();
        return LevelOf(combat != null ? combat.playerClass : 0);
    }

    /// <summary>A class's own level. For a class not yet learned, the level it would start at.</summary>
    public int _LevelOfClass(int cls)
    {
        Init();
        if (veteran || Raw(cls) > 0) return LevelOf(cls);
        return StartLevel();
    }

    /// <summary>Whether the character has this class.</summary>
    public bool _Learned(int cls)
    {
        Init();
        return veteran || Raw(cls) > 0;
    }

    /// <summary>Why a class cannot be taken up, or nothing when it can.</summary>
    public string _WhyLocked(int cls)
    {
        Init();
        if (veteran || Raw(cls) > 0) return "";
        // the later classes come only from trainers in zones that are not built (section 9)
        if (cls > EwClassData.MENDER) return "ITS TRAINER IS NOT IN THIS BUILD";
        int need = Mathf.RoundToInt(EwTuning.CLASS_UNLOCK_LEVEL);
        for (int c = 0; c < EwClassData.Count; c++)
        {
            if (Raw(c) >= need) return "";
        }
        return "OPENS WHEN A CLASS REACHES LEVEL " + need.ToString();
    }

    /// <summary>Whether every ability and wheel place is open whatever the level: the test character's rule.</summary>
    public bool _Open()
    {
        return veteran;
    }

    /// <summary>Experience into the level and what the level costs, for the Character page.</summary>
    public string _XpWords()
    {
        Init();
        if (combat == null) return "";
        int cls = combat.playerClass;
        int level = LevelOf(cls);
        if (veteran) return "THE TEST CHARACTER EARNS NO EXPERIENCE";
        if (level >= Cap()) return "LEVEL CAP";
        return XpOf(cls).ToString() + " / " + XpForLevel(level).ToString() + " XP TO LEVEL " + (level + 1).ToString();
    }

    /// <summary>The rested pool as the Character page says it, or nothing when it is empty.</summary>
    public string _RestedWords()
    {
        Init();
        if (veteran) return "";
        int pool = EwBytes.GetU16(block, RestedAt);
        if (pool <= 0) return "";
        return "RESTED " + (pool / 10).ToString() + "% OF A LEVEL: KILLS GIVE DOUBLE";
    }

    /// <summary>A saved class level of another slot, for the title board, or 0 when nothing is saved.</summary>
    public int _SavedLevel(int otherSlot, int cls)
    {
        Init();
        if (otherSlot == slot && played) return Raw(cls);
        if (!Utilities.IsValid(me) || cls < 0 || cls >= EwClassData.Count) return 0;
        byte[] saved;
        if (!PlayerData.TryGetBytes(me, KeyOf(otherSlot), out saved) || saved == null || saved.Length < EwClassData.Count * PerClass) return 0;
        return EwBytes.GetU8(saved, cls * PerClass);
    }

    // =====================================================================================
    // the class in play
    // =====================================================================================

    private void Update()
    {
        if (!started || combat == null) return;
        if (combat.playerClass != shownClass) Apply();
        float now = Time.time;
        if (saveAt >= 0f && now >= saveAt) Save();
        // the minute last played moves on while the character is played, so only time away rests it
        if (played && !veteran && now >= minuteAt)
        {
            bool first = minuteAt == 0f;
            minuteAt = now + 60f;
            if (!first) Save();
        }
    }

    /// <summary>The level a class starts at when this character takes it up.</summary>
    private int StartLevel()
    {
        bool finished = characters != null && characters._Finished(slot);
        return finished ? Mathf.RoundToInt(EwTuning.CLASS_LATER_LEVEL) : 1;
    }

    /// <summary>Gives combat, the display and the wheels the level of the class in play.</summary>
    private void Apply()
    {
        if (combat == null) return;
        int cls = combat.playerClass;
        shownClass = cls;
        if (!veteran && !fitHeld && played && Raw(cls) <= 0)
        {
            // a class that is not open yet cannot be taken up some other way, such as the sword's stand
            string why = _WhyLocked(cls);
            if (why.Length > 0 && lastClass >= 0 && lastClass != cls && Raw(lastClass) > 0)
            {
                combat._Say("That class is not open yet: " + why.Substring(0, 1) + why.Substring(1).ToLower());
                combat._SetClass(lastClass);
                shownClass = combat.playerClass;
                if (shownClass != lastClass) return;      // combat would not change back: leave it for the next frame
                cls = lastClass;
            }
            else Learn(cls);
        }
        lastClass = cls;
        int level = LevelOf(cls);
        int need = XpForLevel(level);
        combat.xpShare = (veteran || level >= Cap() || need <= 0) ? 0f : Mathf.Clamp01((float)XpOf(cls) / need);
        combat.unlockAll = veteran;
        if (combat.level != level)
        {
            combat.level = level;
            if (inventory != null) inventory._Touched();           // gear percentages follow the level
        }
        if (fitHeld || !played) return;
        if (veteran)
        {
            combat.slotsPerArm = 4;
        }
        else if (tablet != null)
        {
            // abilities above the level come off the wheels, and those new to the class go on where a place is free
            tablet._FitToLevel(level, Places(level), grantFrom < 0 ? level : grantFrom, announce);
        }
        grantFrom = -1;
        announce = false;
    }

    /// <summary>The character takes up a class it did not have.</summary>
    private void Learn(int cls)
    {
        int start = StartLevel();
        Put(cls, start, 0);
        grantFrom = 0;
        saveAt = Time.time;
        if (start <= 1) return;
        // a class learned later comes with a starter weapon (section 9)
        int faction = characters != null ? characters._FactionOf(slot) : EwSave.FACTION_OUTLAWS;
        if (inventory != null) inventory._GiveClassWeapon(start, faction);
        string[] names = EwClassData.Name();
        combat._Say(names[cls].Substring(0, 1) + names[cls].Substring(1).ToLower() + " learned at level " + start.ToString() + ", with a starter weapon: " + EwClassData.Weapon()[cls].ToLower());
    }

    /// <summary>A finished quest or a discovery: experience in tenths of a minute of the level's target time. Rest never doubles it.</summary>
    public void _Quest(int tenths)
    {
        Init();
        if (combat == null || tenths <= 0) return;
        Gain(XpForSource(tenths, LevelOf(combat.playerClass)), false, true);
    }

    /// <summary>An enemy this player earned has fallen.</summary>
    public void _Kill(int rank, int enemyLevel)
    {
        Init();
        if (combat == null) return;
        int level = LevelOf(combat.playerClass);
        if (enemyLevel + Mathf.RoundToInt(EwTuning.XP_GREY_LEVELS) <= level) return;
        float times = 1f;
        if (rank == EwEnemyTable.RANK_MINION) times = EwTuning.XP_RANK_MINION;
        else if (rank == EwEnemyTable.RANK_ELITE) times = EwTuning.XP_RANK_ELITE;
        else if (rank == EwEnemyTable.RANK_CHAMPION) times = EwTuning.XP_RANK_CHAMPION;
        else if (rank == EwEnemyTable.RANK_BOSS) times = EwTuning.XP_RANK_BOSS;
        // the enemy's own level sets what it is worth
        int gain = Mathf.RoundToInt(XpForSource(1, Mathf.Max(1, enemyLevel)) * times);
        if (gain < 1) gain = 1;
        Gain(gain, true, false);
    }

    private void Gain(int gain, bool rests, bool saveNow)
    {
        // the proving ground's test character stays at its test level: its fights were tuned there
        if (veteran || !played) return;
        int cls = combat.playerClass;
        int level = LevelOf(cls);
        int xp = XpOf(cls);
        int cap = Cap();
        if (level >= cap)
        {
            Put(cls, level, 0);
            return;
        }
        int need = XpForLevel(level);
        // the rested pool matches a kill's experience until it runs out
        int bonus = 0;
        int pool = EwBytes.GetU16(block, RestedAt);
        if (rests && pool > 0 && need > 0)
        {
            int poolXp = pool * need / 1000;
            bonus = gain < poolXp ? gain : poolXp;
            if (bonus > 0)
            {
                // the cost is rounded up, so a small bonus never leaves the pool untouched
                int cost = (bonus * 1000 + need - 1) / need;
                pool -= cost;
                if (pool < 0) pool = 0;
                EwBytes.PutU16(block, RestedAt, pool);
            }
        }
        xp += gain + bonus;
        int was = level;
        while (level < cap && need > 0 && xp >= need)
        {
            xp -= need;
            level++;
            need = XpForLevel(level);
        }
        if (level >= cap) xp = 0;
        Put(cls, level, xp);
        string words = "+" + gain.ToString() + " XP";
        if (bonus > 0) words += "  +" + bonus.ToString() + " RESTED";
        combat._Word(combat._Feet() + Vector3.up * 2.1f, words, false);
        if (level > was)
        {
            LevelUp(was, level);
            saveNow = true;                      // a level saves at once
        }
        saveAt = saveNow ? Time.time : Time.time + 5f;
        shownClass = -1;                         // the next frame gives combat the level and the bar its share
    }

    /// <summary>The biggest reward cue there is (section 11): the stinger, the words, full health, and what the level gave.</summary>
    private void LevelUp(int was, int level)
    {
        grantFrom = was;
        announce = true;
        string gave = "Level " + level.ToString() + ": a tier point and a grid point";
        int third = Mathf.RoundToInt(EwTuning.WHEEL_THIRD_LEVEL);
        int fourth = Mathf.RoundToInt(EwTuning.WHEEL_FOURTH_LEVEL);
        if ((was < third && level >= third) || (was < fourth && level >= fourth)) gave += ", and another place on each wheel";
        int open = Mathf.RoundToInt(EwTuning.CLASS_UNLOCK_LEVEL);
        if (was < open && level >= open)
        {
            // only the first class to get there opens the others
            bool already = false;
            for (int c = 0; c < EwClassData.Count; c++)
            {
                if (c != combat.playerClass && Raw(c) >= open) already = true;
            }
            if (!already) gave += ". Other classes can now be learned on the Character page";
        }
        if (level >= Cap()) gave += ". The level cap";
        combat._Say(gave);
        combat._Word(combat._Feet() + Vector3.up * 2.4f, "LEVEL " + level.ToString(), true);
        combat._Restore(1000000f);
        if (stinger != null && levelUpClip != null) stinger.PlayOneShot(levelUpClip);
    }

    /// <summary>The skip: the class in play arrives at least at this level, with nothing into it.</summary>
    public void _AtLeast(int level)
    {
        Init();
        if (combat == null || veteran) return;
        int cls = combat.playerClass;
        int was = LevelOf(cls);
        if (was >= level) return;
        Put(cls, level, 0);
        grantFrom = was;
        saveAt = Time.time;
        shownClass = -1;
    }
}
