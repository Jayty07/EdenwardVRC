using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.SDK3.Persistence;

/// <summary>
/// The character board and the kiosks (the design canvas's "Character board" and "Kiosks"; design
/// document, sections 8, 9 and 22).
///
/// The board shows the account's three slots, each with its crest, class and level, zone, item level,
/// grid points, time played and other classes, a Play button and a Delete button that is held for three
/// seconds. A deleted character can be brought back within seven days (a first answer). Under the slots
/// a line names what the account shares.
///
/// An empty slot opens the kiosks: one board for the three choices in order. Faction shows both crests
/// and what each stands for; origin shows the three origins of the chosen faction; class shows the
/// classes with their roles and weapons. A bar along the bottom names the three choices and offers
/// Create. The design shows the three Release 1 classes; the game has all six, so all six are offered.
///
/// Each slot's summary is kept in the save's character block layout (EwSave.CC_ offsets: flags,
/// faction, origin, class, created, minutes played) under one key for the proving ground, with the time
/// of a deletion after them. Playing another character tells every system that keeps something for a
/// character (the tablet's tiers, grid and wheels, the gear and Shards, supplies, quests, the postmaster
/// and the map) to save what it has and load that character's own. The first character keeps the keys
/// the proving ground has always used, so nothing saved before is lost.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwCharacters : UdonSharpBehaviour
{
    public EwCombat combat;
    public EwTablet tablet;
    public EwInventory inventory;
    public EwSupplies supplies;
    public EwStorage storage;
    public EwQuests quests;
    public EwMapPage map;
    [Tooltip("Levels and experience, a set for each character (code drop 46).")]
    public EwLevels levels;
    [Tooltip("The title area. With one in the scene nothing is played until a save is picked there.")]
    public EwTitle title;
    public Sprite[] crests;

    [Header("The board: three slots")]
    public Image[] slotFrames;
    public Image[] slotCrests;
    public Text[] slotTitles;
    public Text[] slotLines;
    public Text[] slotStates;
    [Tooltip("Four buttons a slot, slot by slot: Play, Delete, Restore and Create.")]
    public Image[] slotButtons;
    public Text[] slotButtonTexts;
    public Text sharedText;

    [Header("The kiosks")]
    public Text kioskStep;
    public Image[] cardFrames;
    public Image[] cardCrests;
    public Text[] cardTitles;
    public Text[] cardWords;
    public Text barText;
    public Image createFrame;

    [HideInInspector] public int slot;

    public const int SlotPlay = 0;
    public const int SlotDelete = 1;
    public const int SlotRestore = 2;
    public const int SlotCreate = 3;
    public const int KioskBack = 100;
    public const int KioskCreate = 101;
    public const int KioskCancel = 102;

    private const string KeyChars = "ew_pg_chars";
    private const string KeyLast = "ew_pg_lastslot";
    private const string KeyAccount = "ew_start_done";       // one bit for the account: the starting battlefield has been finished once
    private const int FlagFinished = 2;            // the starting battlefield is finished or was skipped
    private const int FlagArrival = 8;             // made at the title area, code drop 46 on: it has levels and starts on the battlefield
    private const int Bytes = 40;                  // EwSave's character block
    private const int DeletedAt = 16;              // 4 bytes after the block's own fields: when it was deleted, 0 if not

    private bool started;
    private bool restored;
    private VRCPlayerApi me;
    private byte[] chars;
    private float minuteAt;
    private float holdStart = -1f;
    private int holdSlot = -1;
    private int lastPlayed;
    private bool played;                           // a character has been picked since joining
    private int creating = -1;                     // the slot the kiosks are filling
    private int step;                              // 0 faction, 1 origin, 2 class
    private int faction;
    private int origin;
    private int chosenClass = -1;
    private string[] factionWords;
    private string[] originNames;
    private string[] originWords;

    private void Start()
    {
        Init();
    }

    private void Init()
    {
        if (started) return;
        started = true;
        me = Networking.LocalPlayer;
        chars = new byte[Bytes * 3];
        factionWords = new string[]
        {
            "",
            "Runaways from the old worlds, who carried their seed stock, their machines and their charts to Feronia to plant it and keep it free.",
            "The grey cloaks, who pulled the children of burned worlds from the ruins and hold that a world left free ends as theirs did."
        };
        originNames = new string[] { "", "Rootborn", "Driftborn", "Lanternborn", "Cinderborn", "Forgeborn", "Echoborn" };
        originWords = new string[]
        {
            "",
            "The foot soldier. Their families tended the living seed stock on the old ships and ran with it. To them Feronia is the garden they were raised to plant.",
            "The technician. Born on haulers between worlds with no home port and no papers, they build and fix everything the Outlaws own.",
            "The exotic origin. Their order of navigators found the lost road to the world the charts call Eden-6, refused to surrender it, and led the runaways here.",
            "The foot soldier. Children of worlds that burned, fed and given a line to stand in by the Ashcloak. They believe a world left free ends as theirs did.",
            "The technician. Raised in the foundry wards, where a good design earns a name. The Ashcloak pays for the biggest machines anyone has ever built.",
            "The exotic origin. Reprinted from damaged patterns, with pieces of themselves missing. The Ashcloak promises the vaults of Feronia can make them whole."
        };
    }

    public override void OnPlayerRestored(VRCPlayerApi player)
    {
        if (!Utilities.IsValid(player) || !player.isLocal) return;
        Init();
        byte[] saved;
        if (PlayerData.TryGetBytes(player, KeyChars, out saved) && saved != null && saved.Length == chars.Length)
        {
            for (int i = 0; i < chars.Length; i++) chars[i] = saved[i];
        }
        // What was saved before characters existed belongs to the proving ground's test character, in the first
        // slot. A player with nothing saved has no character until they make one at the title area.
        byte[] old;
        bool hadGear = PlayerData.TryGetBytes(player, "ew_pg_inventory", out old) && old != null && old.Length > 0;
        if (!InUse(0) && (hadGear || title == null))
        {
            MakeCharacter(0, EwSave.FACTION_OUTLAWS, EwSave.ORIGIN_ROOTBORN, combat != null ? combat.playerClass : 0, false);
            Save();
        }
        int last;
        if (!PlayerData.TryGetInt(player, KeyLast, out last) || last < 0 || last > 2 || !InUse(last) || Deleted(last)) last = 0;
        lastPlayed = last;
        restored = true;
        // with a title area the player picks; without one the last character played comes back as before
        if (title == null) Switch(last);
    }

    // =====================================================================================
    // for the title area and the starting battlefield
    // =====================================================================================

    /// <summary>Whether the saved characters have arrived.</summary>
    public bool _Ready()
    {
        return restored;
    }

    public int _Slot()
    {
        return slot;
    }

    public int _LastPlayed()
    {
        return lastPlayed;
    }

    public bool _InUse(int s)
    {
        Init();
        return s >= 0 && s < 3 && InUse(s);
    }

    public bool _Deleted(int s)
    {
        Init();
        return s >= 0 && s < 3 && InUse(s) && Deleted(s);
    }

    /// <summary>Whether a character has finished or skipped the starting battlefield. One from before the battlefield existed has.</summary>
    public bool _Finished(int s)
    {
        Init();
        if (s < 0 || s > 2 || !InUse(s)) return false;
        int flags = chars[At(s) + EwSave.CC_FLAGS];
        return (flags & FlagFinished) != 0 || (flags & FlagArrival) == 0;
    }

    public int _FactionOf(int s)
    {
        Init();
        return s >= 0 && s < 3 ? chars[At(s) + EwSave.CC_FACTION] : 0;
    }

    public int _ClassOf(int s)
    {
        Init();
        return s >= 0 && s < 3 ? chars[At(s) + EwSave.CC_ACTIVE_CLASS] : 0;
    }

    public string _Describe(int s)
    {
        Init();
        return s >= 0 && s < 3 ? Describe(s) : "";
    }

    /// <summary>The level of a character's class in play, read from its own saved levels.</summary>
    public int _LevelOf(int s)
    {
        Init();
        if (s < 0 || s > 2 || !InUse(s)) return 0;
        bool arrival = (chars[At(s) + EwSave.CC_FLAGS] & FlagArrival) != 0;
        int saved = levels != null ? levels._SavedLevel(s, chars[At(s) + EwSave.CC_ACTIVE_CLASS]) : 0;
        if (s == slot && played && combat != null) return combat.level;
        if (saved > 0) return saved;
        return arrival ? 1 : (levels != null ? levels.testLevel : (combat != null ? combat.level : 1));
    }

    /// <summary>The title area's Play: this character's gear, build, quests and levels come back, even when it was the last one played.</summary>
    public void _Play(int s)
    {
        Init();
        if (s < 0 || s > 2 || !InUse(s) || Deleted(s)) return;
        Switch(s);
    }

    /// <summary>The title area's creation screen: makes the character and plays it. Nothing an earlier character left in the slot is kept.</summary>
    public bool _Create(int s, int fac, int ori, int cls)
    {
        Init();
        if (s < 0 || s > 2 || InUse(s) || fac < 1 || fac > 2 || ori < 1 || ori > 6 || cls < 0 || cls >= EwClassData.Count) return false;
        MakeCharacter(s, fac, ori, cls, true);
        Save();
        Switch(s);
        if (inventory != null) inventory._NewArrival();
        if (quests != null) quests._NewArrival();
        if (levels != null) levels._NewArrival();
        return true;
    }

    /// <summary>The creation screen's words: a faction's, 1 or 2.</summary>
    public string _FactionWords(int f)
    {
        Init();
        return f >= 1 && f < factionWords.Length ? factionWords[f] : "";
    }

    public string _OriginName(int o)
    {
        Init();
        return o >= 1 && o < originNames.Length ? originNames[o] : "";
    }

    public string _OriginWords(int o)
    {
        Init();
        return o >= 1 && o < originWords.Length ? originWords[o] : "";
    }

    /// <summary>The character in play has finished or skipped the starting battlefield, and so has the account.</summary>
    public void _MarkFinished()
    {
        Init();
        int at = At(slot) + EwSave.CC_FLAGS;
        chars[at] = (byte)(chars[at] | FlagFinished);
        Save();
        PlayerData.SetBool(KeyAccount, true);
    }

    /// <summary>Whether any character of this account has finished the starting battlefield: the skip is offered only then.</summary>
    public bool _AccountFinished()
    {
        Init();
        bool done;
        if (Utilities.IsValid(me) && PlayerData.TryGetBool(me, KeyAccount, out done) && done) return true;
        for (int s = 0; s < 3; s++)
        {
            if (InUse(s) && (chars[At(s) + EwSave.CC_FLAGS] & FlagFinished) != 0) return true;
        }
        return false;
    }

    // =====================================================================================
    // a slot's bytes
    // =====================================================================================

    private int At(int s)
    {
        return s * Bytes;
    }

    private bool InUse(int s)
    {
        return (chars[At(s) + EwSave.CC_FLAGS] & 1) != 0;
    }

    private bool Deleted(int s)
    {
        return Read(At(s) + DeletedAt) != 0L;
    }

    // Udon exposes few operators on uint, so the four-byte numbers are read and written as long
    private long Read(int at)
    {
        int v = EwBytes.GetI32(chars, at);
        long r = v;
        if (v < 0) r += 4294967296L;           // the top bit set: past 2038 as seconds
        return r;
    }

    private void Write(int at, long v)
    {
        if (v < 0L) v = 0L;
        if (v > 4294967295L) v = 4294967295L;
        EwBytes.PutU32(chars, at, (uint)v);
    }

    /// <summary>Seconds since 1970 (UTC), from VRChat's network clock, as the save store counts them.</summary>
    private long Now()
    {
        System.DateTime now = Networking.GetNetworkDateTime();
        long seconds = (now.Ticks - 621355968000000000L) / 10000000L;
        if (seconds < 0L) seconds = 0L;
        if (seconds > 4294967295L) seconds = 4294967295L;
        return seconds;
    }

    private void MakeCharacter(int s, int fac, int ori, int cls, bool arrival)
    {
        EwBytes.Clear(chars, At(s), Bytes);
        chars[At(s) + EwSave.CC_FLAGS] = (byte)(arrival ? 1 + FlagArrival : 1 + FlagFinished);
        chars[At(s) + EwSave.CC_FACTION] = (byte)fac;
        chars[At(s) + EwSave.CC_ORIGIN] = (byte)ori;
        chars[At(s) + EwSave.CC_ACTIVE_CLASS] = (byte)cls;
        Write(At(s) + EwSave.CC_CREATED, Now());
    }

    private void Save()
    {
        PlayerData.SetBytes(KeyChars, chars);
    }

    private void Update()
    {
        if (!started || !restored) return;
        float now = Time.time;
        // minutes played, and the class in play, for the board
        if (now >= minuteAt)
        {
            bool first = minuteAt == 0f;
            minuteAt = now + 60f;
            if (!first)
            {
                int at = At(slot) + EwSave.CC_PLAY_MINUTES;
                Write(at, Read(at) + 1L);
                if (combat != null) chars[At(slot) + EwSave.CC_ACTIVE_CLASS] = (byte)combat.playerClass;
                Save();
            }
        }
        // Delete is held for three seconds
        if (holdSlot >= 0 && tablet != null)
        {
            if (!tablet._Holding(EwTablet.KindCharButton, holdSlot * 10 + SlotDelete))
            {
                holdSlot = -1;
                Show();
            }
            else if (now - holdStart >= EwTuning.CHAR_DELETE_HOLD)
            {
                int s = holdSlot;
                holdSlot = -1;
                Write(At(s) + DeletedAt, Now());
                Save();
                if (combat != null) combat._Say("Character " + (s + 1).ToString() + " deleted. It can be brought back for " + Mathf.RoundToInt(EwTuning.CHAR_RESTORE_DAYS).ToString() + " days");
                Show();
            }
            else if (slotStates != null && slotStates[holdSlot] != null)
            {
                slotStates[holdSlot].text = "KEEP HOLDING: " + Mathf.CeilToInt(EwTuning.CHAR_DELETE_HOLD - (now - holdStart)).ToString();
            }
        }
    }

    // =====================================================================================
    // switching characters
    // =====================================================================================

    private void Switch(int s)
    {
        if (s < 0 || s > 2) return;
        if (inventory != null) inventory._Flush();
        if (levels != null) levels._Flush();
        if (storage != null) storage._Flush();
        if (quests != null) quests._Flush();
        if (map != null) map._Flush();
        slot = s;
        if (tablet != null) tablet.slot = s;
        if (inventory != null) inventory.slot = s;
        if (supplies != null) supplies.slot = s;
        if (storage != null) storage.slot = s;
        if (quests != null) quests.slot = s;
        if (map != null) map.slot = s;
        // a character made at the title area has levels of its own and an Arrival's kit; an older one is the test character
        bool arrival = (chars[At(s) + EwSave.CC_FLAGS] & FlagArrival) != 0;
        played = true;
        if (levels != null)
        {
            levels.slot = s;
            levels.veteran = !arrival;
        }
        if (inventory != null) inventory.freshKit = arrival;
        if (quests != null) quests.faction = chars[At(s) + EwSave.CC_FACTION];
        // levels first: the tablet takes saved tiers only if they fit each class's own level
        if (levels != null) levels._LoadSlot();
        if (tablet != null) tablet._LoadSlot();
        if (inventory != null) inventory._LoadSlot();
        if (supplies != null) supplies._LoadSlot();
        if (storage != null) storage._LoadSlot();
        if (quests != null) quests._LoadSlot();
        if (map != null) map._LoadSlot();
        int cls = chars[At(s) + EwSave.CC_ACTIVE_CLASS];
        if (combat != null && cls < EwClassData.Count && cls != combat.playerClass) combat._SetClass(cls);
        // the class is in play and its wheels are loaded: fit them to its level
        if (levels != null) levels._Refresh();
        lastPlayed = s;
        PlayerData.SetInt(KeyLast, s);
    }

    // =====================================================================================
    // the pages
    // =====================================================================================

    public void _Opened(int page)
    {
        Init();
        if (page == EwTablet.PageKiosk && creating < 0) creating = FirstEmpty();
        Show();
    }

    private int FirstEmpty()
    {
        for (int s = 0; s < 3; s++)
        {
            if (!InUse(s)) return s;
        }
        return -1;
    }

    public void _Show()
    {
        Show();
    }

    public void _Hover(int kind, int value)
    {
    }

    public void _Click(int kind, int value)
    {
        Init();
        if (kind == EwTablet.KindChar)
        {
            Choose(value);
            return;
        }
        if (kind != EwTablet.KindCharButton) return;
        if (value == KioskBack)
        {
            if (step > 0) step--;
            else if (tablet != null) tablet._OpenPage(EwTablet.PageBoard);
        }
        else if (value == KioskCancel)
        {
            creating = -1;
            if (tablet != null) tablet._OpenPage(EwTablet.PageBoard);
        }
        else if (value == KioskCreate) Create();
        else
        {
            int s = value / 10;
            int what = value % 10;
            if (s < 0 || s > 2) return;
            if (what == SlotPlay && InUse(s) && !Deleted(s))
            {
                if (combat != null && combat._InFight())
                {
                    combat._Say("Characters change out of combat");
                    return;
                }
                if (s != slot || !played)
                {
                    Switch(s);
                    if (combat != null) combat._Say("Playing character " + (s + 1).ToString() + ": " + Describe(s));
                    // the title area puts the character where it belongs: the battlefield stop it had reached, or the Landing
                    if (title != null)
                    {
                        if (tablet != null) tablet._Close();
                        title._Arrive();
                        return;
                    }
                }
                if (tablet != null) tablet._OpenPage(EwTablet.PageCharacter);
                return;
            }
            if (what == SlotRestore && Deleted(s))
            {
                Write(At(s) + DeletedAt, 0L);
                Save();
                if (combat != null) combat._Say("Character " + (s + 1).ToString() + " is back");
            }
            else if (what == SlotCreate && !InUse(s))
            {
                creating = s;
                step = 0;
                faction = 0;
                origin = 0;
                chosenClass = -1;
                if (tablet != null) tablet._OpenPage(EwTablet.PageKiosk);
                return;
            }
        }
        Show();
    }

    /// <summary>Called by the tablet as a button goes down, so Delete can count how long it is held.</summary>
    public void _Pressed(int kind, int value)
    {
        if (kind != EwTablet.KindCharButton || value >= KioskBack || value % 10 != SlotDelete) return;
        int s = value / 10;
        if (!InUse(s) || Deleted(s)) return;
        if (s == slot)
        {
            if (combat != null) combat._Say("Play another character before deleting this one");
            return;
        }
        holdSlot = s;
        holdStart = Time.time;
    }

    private void Choose(int card)
    {
        if (step == 0 && card >= 0 && card < 2)
        {
            faction = card + 1;
            origin = 0;
            step = 1;
        }
        else if (step == 1 && card >= 0 && card < 3)
        {
            origin = (faction == EwSave.FACTION_ASHCLOAK ? 3 : 0) + card + 1;
            step = 2;
        }
        else if (step == 2 && card >= 0 && card < EwClassData.Count) chosenClass = card;
        Show();
    }

    private void Create()
    {
        if (creating < 0 || InUse(creating) || faction == 0 || origin == 0 || chosenClass < 0)
        {
            if (combat != null) combat._Say("Choose a faction, an origin and a class first");
            return;
        }
        int s = creating;
        creating = -1;
        step = 0;
        if (title != null)
        {
            // made as at the title area: an Arrival, who starts on the battlefield
            _Create(s, faction, origin, chosenClass);
            if (combat != null) combat._Say("Character " + (s + 1).ToString() + " made: " + Describe(s));
            if (tablet != null) tablet._Close();
            title._Arrive();
            return;
        }
        MakeCharacter(s, faction, origin, chosenClass, false);
        Save();
        if (combat != null) combat._Say("Character " + (s + 1).ToString() + " made: " + Describe(s));
        Switch(s);
        if (tablet != null) tablet._OpenPage(EwTablet.PageCharacter);
    }

    private string Describe(int s)
    {
        int ori = chars[At(s) + EwSave.CC_ORIGIN];
        int cls = chars[At(s) + EwSave.CC_ACTIVE_CLASS];
        string[] classNames = EwClassData.Name();
        return (ori > 0 && ori < originNames.Length ? originNames[ori] + " " : "") + (cls < classNames.Length ? classNames[cls] : "");
    }

    /// <summary>A character's item level: the average level of what it wears, read from its own saved gear.</summary>
    private int ItemLevel(int s)
    {
        byte[] b = null;
        if (s == slot && inventory != null) b = inventory._Block();
        else if (Utilities.IsValid(me))
        {
            string key = s == 0 ? "ew_pg_inventory" : "ew_pg" + s.ToString() + "_inventory";
            byte[] saved;
            if (PlayerData.TryGetBytes(me, key, out saved) && saved != null && saved.Length == EwSave.INVENTORY_SIZE) b = saved;
        }
        if (b == null) return 0;
        int sum = 0;
        int n = 0;
        for (int w = 0; w < EwSave.WORN; w++)
        {
            int at = EwSave.WornAt(w);
            if (EwSave.ItemId(b, at) == 0) continue;
            sum += EwSave.ItemLevel(b, at);
            n++;
        }
        return n > 0 ? Mathf.RoundToInt((float)sum / n) : 0;
    }

    private void Show()
    {
        if (!started || tablet == null) return;
        if (tablet._ShowingPage(EwTablet.PageBoard)) ShowBoard();
        else if (tablet._ShowingPage(EwTablet.PageKiosk)) ShowKiosk();
    }

    private void ShowBoard()
    {
        if (slotFrames == null) return;
        string[] classNames = EwClassData.Name();
        long now = Now();
        for (int s = 0; s < 3 && s < slotFrames.Length; s++)
        {
            bool used = InUse(s);
            bool gone = used && Deleted(s);
            int fac = chars[At(s) + EwSave.CC_FACTION];
            int cls = chars[At(s) + EwSave.CC_ACTIVE_CLASS];
            if (slotFrames[s] != null) slotFrames[s].color = s == slot ? new Color(1f, 0.77f, 0.18f, 1f) : new Color(0.271f, 0.243f, 0.302f, 1f);
            if (slotCrests != null && slotCrests[s] != null)
            {
                slotCrests[s].enabled = used && crests != null && fac >= 1 && fac <= crests.Length;
                if (slotCrests[s].enabled) slotCrests[s].sprite = crests[fac - 1];
                slotCrests[s].color = gone ? new Color(1f, 1f, 1f, 0.3f) : Color.white;
            }
            if (slotTitles != null && slotTitles[s] != null)
                slotTitles[s].text = !used ? "EMPTY SLOT" : (classNames[Mathf.Min(cls, classNames.Length - 1)].ToUpper() + "  LEVEL " + _LevelOf(s).ToString());
            if (slotLines != null && slotLines[s] != null)
            {
                if (!used) slotLines[s].text = "Make a character: choose a faction, an origin and a class at the kiosks.";
                else
                {
                    int minutes = (int)Read(At(s) + EwSave.CC_PLAY_MINUTES);
                    int ori = chars[At(s) + EwSave.CC_ORIGIN];
                    slotLines[s].text = (ori > 0 && ori < originNames.Length ? originNames[ori].ToUpper() + ", " + (fac == EwSave.FACTION_ASHCLOAK ? "ASHCLOAK" : "OUTLAWS") + "\n" : "")
                        + "Zone: the proving ground\nItem level " + ItemLevel(s).ToString()
                        + "\nGrid points " + (combat != null ? combat.level : 1).ToString()
                        + "\nTime played " + (minutes / 60).ToString() + " h " + (minutes % 60).ToString("00") + " min"
                        + "\nOther classes: all " + (EwClassData.Count - 1).ToString() + ", at the same level in the proving ground";
                }
            }
            if (slotStates != null && slotStates[s] != null)
            {
                string state = "";
                if (gone)
                {
                    long left = Mathf.RoundToInt(EwTuning.CHAR_RESTORE_DAYS * 86400f);
                    long since = now - Read(At(s) + DeletedAt);
                    int days = (int)((left - since) / 86400L) + 1;
                    state = since < left ? "DELETED: RESTORE WITHIN " + days.ToString() + " DAYS" : "DELETED";
                }
                else if (used && s == slot) state = "IN PLAY";
                slotStates[s].text = state;
            }
            // Play and Delete for a character, Restore for a deleted one, Create for an empty slot
            bool[] on = new bool[] { used && !gone, used && !gone && s != slot, gone, !used };
            for (int b = 0; b < 4; b++)
            {
                int i = s * 4 + b;
                if (slotButtons != null && i < slotButtons.Length && slotButtons[i] != null) slotButtons[i].gameObject.SetActive(on[b]);
            }
        }
        if (sharedText != null) sharedText.text = "THE ACCOUNT SHARES: settings, interface layouts, and the bank of " + Mathf.RoundToInt(EwTuning.BANK_PLACES).ToString()
            + " places. What is Soulbound stays with its character, even in the bank. Delete is held for " + Mathf.RoundToInt(EwTuning.CHAR_DELETE_HOLD).ToString() + " seconds.";
    }

    private void ShowKiosk()
    {
        if (cardFrames == null) return;
        string[] steps = new string[] { "1  FACTION", "2  ORIGIN", "3  CLASS" };
        if (kioskStep != null) kioskStep.text = creating < 0 ? "ALL THREE SLOTS ARE IN USE" : steps[step] + "   for slot " + (creating + 1).ToString();
        string[] classNames = EwClassData.Name();
        for (int c = 0; c < cardFrames.Length; c++)
        {
            bool on = creating >= 0 && ((step == 0 && c < 2) || (step == 1 && c < 3) || (step == 2 && c < EwClassData.Count));
            if (cardFrames[c] != null) cardFrames[c].gameObject.SetActive(on);
            if (!on) continue;
            string title = "";
            string words = "";
            bool chosen = false;
            Sprite crest = null;
            if (step == 0)
            {
                title = c == 0 ? "THE OUTLAWS" : "THE ASHCLOAK";
                words = factionWords[c + 1];
                chosen = faction == c + 1;
                if (crests != null && c < crests.Length) crest = crests[c];
            }
            else if (step == 1)
            {
                int ori = (faction == EwSave.FACTION_ASHCLOAK ? 3 : 0) + c + 1;
                title = originNames[ori].ToUpper();
                words = originWords[ori];
                chosen = origin == ori;
            }
            else
            {
                title = classNames[c].ToUpper();
                words = EwClassData.JumpName()[c] + ". " + ClassLine(c);
                chosen = chosenClass == c;
            }
            if (cardFrames[c] != null) cardFrames[c].color = chosen ? new Color(1f, 0.77f, 0.18f, 1f) : new Color(0.271f, 0.243f, 0.302f, 1f);
            if (cardTitles != null && c < cardTitles.Length && cardTitles[c] != null) cardTitles[c].text = title;
            if (cardWords != null && c < cardWords.Length && cardWords[c] != null) cardWords[c].text = words;
            if (cardCrests != null && c < cardCrests.Length && cardCrests[c] != null)
            {
                cardCrests[c].enabled = crest != null;
                if (crest != null) cardCrests[c].sprite = crest;
            }
        }
        if (barText != null)
        {
            string f = faction == 0 ? "FACTION ?" : (faction == EwSave.FACTION_ASHCLOAK ? "ASHCLOAK" : "OUTLAWS");
            string o = origin == 0 ? "ORIGIN ?" : originNames[origin].ToUpper();
            string k = chosenClass < 0 ? "CLASS ?" : classNames[chosenClass].ToUpper();
            barText.text = f + "   /   " + o + "   /   " + k;
        }
        if (createFrame != null) createFrame.color = faction > 0 && origin > 0 && chosenClass >= 0 ? new Color(1f, 0.77f, 0.18f, 1f) : new Color(0.271f, 0.243f, 0.302f, 1f);
    }

    private string ClassLine(int c)
    {
        if (c == EwClassData.GUNSLINGER) return "Twin revolvers. Damage, or healing with Mending Rounds.";
        if (c == EwClassData.VANGUARD) return "A chainsaw greatsword and a cannon. Damage, or a tank in Hold the Line.";
        if (c == EwClassData.MENDER) return "Emitters on both hands. Healing, or damage.";
        if (c == EwClassData.WEAVER) return "A focus that weaves threads. Damage, or healing.";
        if (c == EwClassData.SHADE) return "Claws and stealth. Damage, or a tank in Feral Stance.";
        return "A rifle and bots. Damage, or a tank in Bulwark Mode.";
    }
}
