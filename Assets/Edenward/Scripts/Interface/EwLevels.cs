using UdonSharp;
using UnityEngine;
using VRC.SDK3.Persistence;
using VRC.SDKBase;

/// <summary>
/// Levels and experience (design document, section 11), added in code drop 46.
///
/// Each class of each character keeps its own level and its experience into that level: four bytes a
/// class, in the layout EwSave gives a class (level, then three bytes of experience). The curve is
/// EwXp's: a level costs its target minutes times (40 + 10 x level) experience, a story step is worth
/// 5 minutes, a task 2.5, a standard enemy 0.1. Enemies of other ranks give the rank's multiple, and an
/// enemy far below the player gives nothing.
///
/// A character made before this drop is the proving ground's test character and plays every class at
/// testLevel, as it always has. A character made at the title area starts each class at level 1.
///
/// Not here yet: rested experience, the level cap by release, and experience shared across a party.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwLevels : UdonSharpBehaviour
{
    public EwCombat combat;
    public EwInventory inventory;
    public EwTablet tablet;
    [Tooltip("The level a character from before code drop 46 plays at: the proving ground's test level.")]
    public int testLevel = 6;
    [Tooltip("No class rises past this. The design's cap is 30; Release 1 content stops lower.")]
    public int levelCap = 30;

    [HideInInspector] public int slot;
    [HideInInspector] public bool veteran = true;      // set by the character list before _LoadSlot

    private const string Key = "ew_pg_levels";
    private const int PerClass = 4;

    private bool started;
    private VRCPlayerApi me;
    private byte[] block;
    private int shownClass = -1;
    private float saveAt = -1f;

    private void Start()
    {
        Init();
    }

    private void Init()
    {
        if (started) return;
        started = true;
        me = Networking.LocalPlayer;
        block = new byte[EwClassData.Count * PerClass];
    }

    private string SlotKey()
    {
        return slot == 0 ? Key : Key.Replace("ew_pg_", "ew_pg" + slot.ToString() + "_");
    }

    public void _Flush()
    {
        Init();
        if (saveAt < 0f) return;
        saveAt = -1f;
        PlayerData.SetBytes(SlotKey(), block);
    }

    /// <summary>The character list picked a character: its classes' levels come back.</summary>
    public void _LoadSlot()
    {
        Init();
        EwBytes.Clear(block, 0, block.Length);
        byte[] saved;
        if (Utilities.IsValid(me) && PlayerData.TryGetBytes(me, SlotKey(), out saved) && saved != null && saved.Length == block.Length)
        {
            for (int i = 0; i < block.Length; i++) block[i] = saved[i];
        }
        saveAt = -1f;
        shownClass = -1;
        Apply();
    }

    /// <summary>A character has just been made in this slot: every class starts again.</summary>
    public void _NewArrival()
    {
        Init();
        EwBytes.Clear(block, 0, block.Length);
        PlayerData.SetBytes(SlotKey(), block);
        saveAt = -1f;
        shownClass = -1;
        Apply();
    }

    /// <summary>A saved class level of another slot, for the title board, or 0 when nothing is saved.</summary>
    public int _SavedLevel(int otherSlot, int cls)
    {
        Init();
        if (otherSlot == slot) return LevelOf(cls);
        if (!Utilities.IsValid(me) || cls < 0 || cls >= EwClassData.Count) return 0;
        string key = otherSlot == 0 ? Key : Key.Replace("ew_pg_", "ew_pg" + otherSlot.ToString() + "_");
        byte[] saved;
        if (!PlayerData.TryGetBytes(me, key, out saved) || saved == null || saved.Length != block.Length) return 0;
        return EwBytes.GetU8(saved, cls * PerClass);
    }

    private int LevelOf(int cls)
    {
        if (cls < 0 || cls >= EwClassData.Count) return 1;
        int level = EwBytes.GetU8(block, cls * PerClass);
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

    /// <summary>The level of the class in play.</summary>
    public int _Level()
    {
        Init();
        return LevelOf(combat != null ? combat.playerClass : 0);
    }

    private void Update()
    {
        if (!started || combat == null) return;
        if (combat.playerClass != shownClass) Apply();
        if (saveAt >= 0f && Time.time >= saveAt)
        {
            saveAt = -1f;
            PlayerData.SetBytes(SlotKey(), block);
        }
    }

    /// <summary>Gives combat and the display the level of the class in play.</summary>
    private void Apply()
    {
        if (combat == null) return;
        int cls = combat.playerClass;
        shownClass = cls;
        int level = LevelOf(cls);
        int need = XpForLevel(level);
        combat.xpShare = (level >= levelCap || need <= 0) ? 0f : Mathf.Clamp01((float)XpOf(cls) / need);
        if (combat.level == level) return;
        combat.level = level;
        if (inventory != null) inventory._Touched();           // gear percentages follow the level
    }

    /// <summary>A finished quest: experience in tenths of a minute of the level's target time. Quest experience is never doubled by rest.</summary>
    public void _Quest(int tenths)
    {
        Init();
        if (combat == null || tenths <= 0) return;
        Gain(XpForSource(tenths, LevelOf(combat.playerClass)), true);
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
        Gain(gain, false);
    }

    private void Gain(int gain, bool saveNow)
    {
        // the proving ground's test character stays at its test level: its fights were tuned there
        if (veteran) return;
        int cls = combat.playerClass;
        int level = LevelOf(cls);
        int xp = XpOf(cls);
        if (level >= levelCap)
        {
            Put(cls, level, 0);
            return;
        }
        xp += gain;
        int rose = 0;
        int need = XpForLevel(level);
        while (level < levelCap && need > 0 && xp >= need)
        {
            xp -= need;
            level++;
            rose++;
            need = XpForLevel(level);
        }
        if (level >= levelCap) xp = 0;
        Put(cls, level, xp);
        combat._Word(combat._Feet() + Vector3.up * 2.1f, "+" + gain.ToString() + " XP", false);
        if (rose > 0)
        {
            combat._Say("LEVEL " + level.ToString() + ": one more tier point");
            combat._Word(combat._Feet() + Vector3.up * 2.4f, "LEVEL " + level.ToString(), true);
            combat._Restore(1000000f);
            saveNow = true;                      // a level saves at once (design document, section 11)
        }
        saveAt = saveNow ? Time.time : Time.time + 5f;
        shownClass = -1;                         // the next frame gives combat the level and the bar its share
    }

    /// <summary>The skip: the class in play arrives at least at this level, with nothing into it.</summary>
    public void _AtLeast(int level)
    {
        Init();
        if (combat == null || veteran) return;
        int cls = combat.playerClass;
        if (LevelOf(cls) >= level) return;
        Put(cls, level, 0);
        saveAt = Time.time;
        shownClass = -1;
    }
}
