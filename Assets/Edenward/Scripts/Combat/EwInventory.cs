using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.SDK3.Persistence;

/// <summary>
/// The local player's gear (design document, section 12): the six worn slots, the five trays of
/// nine, the overflow box of ten and the Shards, held in the save's own 602-byte inventory block.
///
/// It does four things. It turns what is worn into the numbers the combat manager fights with,
/// with each manufacturer's house trait and the shield's augments while their conditions hold.
/// It rolls this player's own loot when an enemy they earned falls, and stands each drop up as a
/// beam that only they see and that is collected by walking through it. It keeps the trays: an
/// item goes to its tray, then to the box, and a full box sells its lowest-rarity item. And it
/// saves the block, in the proving ground under one PlayerData key.
///
/// Nothing here is synced: gear changes only its wearer's own numbers.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwInventory : UdonSharpBehaviour
{
    public EwCombat combat;
    [Tooltip("The tablet's gear page, told when anything changes.")]
    public EwGearPage page;
    [Tooltip("The pool of loot beams. Each is a column with a label, off until a drop needs it.")]
    public Transform[] beams;
    public MeshRenderer[] beamColumns;
    public Text[] beamLabels;
    [Tooltip("One material for each rarity, for the beams.")]
    public Material[] rarityMaterials;
    [Tooltip("On: an item cannot be worn above the character's level, as the design has it. The proving ground turns it off, because its test character is level 6 and its bosses drop level 7 and 8.")]
    public bool levelLock = true;
    [Tooltip("Gives a new character the proving ground's kit: Rare gear at this level, a weapon for every class and a few things to compare.")]
    public bool starterKit = true;
    public int starterLevel = 6;
    [Tooltip("The postmaster, which takes what does not fit, and the vendor's Buy back, which keeps what is sold.")]
    public EwStorage storage;
    [Tooltip("The consumables, kept in this block's supplies places.")]
    public EwSupplies supplies;
    [Tooltip("The tablet, told when a gear loadout switches the grid's split.")]
    public EwTablet tablet;
    [HideInInspector] public int slot;           // the character in play, set by the character board
    [HideInInspector] public bool freshKit;      // a character made at the title area: no proving-ground kit, only what a new Arrival carries (code drop 46)

    private const string Key = "ew_pg_inventory";
    private const string KeyLoadout = "ew_pg_gearlo_";     // a gear loadout: the class, then each worn item's id, level and roll
    private const int LoadoutBytes = 1 + EwSave.WORN * 5;
    private const int ShardCap = 999999;

    private VRCPlayerApi me;
    private bool started;
    private byte[] block;
    private float[] total;                 // what the worn gear adds up to, as EwItem orders it
    private int[] houseCount;              // Fine or better items worn from each manufacturer
    private bool[] houseOn;                // whose house trait is running now
    private int shieldKind;                // 0 none, 1 Energy, 2 Segmented
    private int shieldAugments;
    private int shieldSegments;
    private float shieldCapacity;
    private int shieldShown = -1;          // the shield the combat manager was last told of: id, level, rarity and roll in one number
    private bool shieldFresh;              // it was just put on, so it starts empty
    private float nextCheck;
    private float saveAt = -1f;
    private int lastClass = -1;
    // the beams
    private bool[] beamOn;
    private int[] beamItem;                // four numbers a beam: id, level, rarity, roll
    private float[] beamUntil;
    private Vector3[] beamAt;

    private void Start()
    {
        Init();
    }

    private void Init()
    {
        if (started) return;
        started = true;
        me = Networking.LocalPlayer;
        block = new byte[EwSave.INVENTORY_SIZE];
        total = new float[EwItem.STATS];
        houseCount = new int[EwItemTable.MAKERS];
        houseOn = new bool[EwItemTable.MAKERS];
        int pool = beams != null ? beams.Length : 0;
        beamOn = new bool[pool];
        beamItem = new int[pool * 4];
        beamUntil = new float[pool];
        beamAt = new Vector3[pool];
        for (int i = 0; i < pool; i++)
        {
            if (beams[i] != null) beams[i].gameObject.SetActive(false);
        }
        if (starterKit) GiveStarter();
        Recount();
    }

    /// <summary>The saved block has arrived. Anything in it that could not exist is cleared, and an empty one gets the kit.</summary>
    public override void OnPlayerRestored(VRCPlayerApi player)
    {
        if (!Utilities.IsValid(player) || !player.isLocal) return;
        Init();
        byte[] saved;
        if (!PlayerData.TryGetBytes(player, SlotKey(Key), out saved) || saved == null || saved.Length != EwSave.INVENTORY_SIZE) return;
        for (int i = 0; i < EwSave.INVENTORY_SIZE; i++) block[i] = saved[i];
        EwSave.CleanInventory(block, 0);
        CleanSupplies();
        // a new Arrival's kit has a Core and no weapon, so only a block with neither is the old test character's
        if (starterKit && EwSave.ItemId(block, EwSave.WornAt(EwItem.SLOT_WEAPON)) == 0 && EwSave.ItemId(block, EwSave.WornAt(EwItem.SLOT_CORE)) == 0) GiveStarter();
        shieldShown = -1;
        Recount();
        if (page != null) page._Changed();
    }

    // =====================================================================================
    // what the gear page reads
    // =====================================================================================

    public byte[] _Block()
    {
        Init();
        return block;
    }

    public float[] _Total()
    {
        Init();
        return total;
    }

    public int _HouseCount(int maker)
    {
        Init();
        return maker >= 0 && maker < houseCount.Length ? houseCount[maker] : 0;
    }

    public bool _HouseOn(int maker)
    {
        Init();
        return maker >= 0 && maker < houseOn.Length && houseOn[maker];
    }

    public int _Shards()
    {
        Init();
        return EwBytes.GetI32(block, EwSave.IV_SHARDS);
    }

    /// <summary>Whether the level lock stops this character wearing an item of that level.</summary>
    public bool _TooHigh(int itemLevel)
    {
        return levelLock && combat != null && itemLevel > combat.level;
    }

    // =====================================================================================
    // every frame: the beams, and four times a second the traits
    // =====================================================================================

    private void Update()
    {
        if (!started || combat == null || !combat._IsReady()) return;
        float now = Time.time;
        if (beams != null && Utilities.IsValid(me))
        {
            Vector3 feet = combat._Feet();
            float reach = EwTuning.LOOT_PICKUP * EwTuning.LOOT_PICKUP;
            for (int i = 0; i < beamOn.Length; i++)
            {
                if (!beamOn[i]) continue;
                Vector3 off = beamAt[i] - feet;
                off.y = 0f;
                if (off.sqrMagnitude < reach || now >= beamUntil[i])
                {
                    Collect(i);
                    continue;
                }
                // its label turns to face its owner
                if (off.sqrMagnitude > 0.01f && beams[i] != null) beams[i].rotation = Quaternion.LookRotation(off);
            }
        }
        if (now >= nextCheck)
        {
            nextCheck = now + 0.25f;
            FollowClass();
            Push();
        }
        if (saveAt >= 0f && now >= saveAt)
        {
            saveAt = -1f;
            PlayerData.SetBytes(SlotKey(Key), block);
        }
    }

    /// <summary>
    /// The class changed some other way, by the tablet's class list or the sword's stand: the best
    /// weapon for it in the tray is put on, as equipping a weapon would have changed the class.
    /// </summary>
    private void FollowClass()
    {
        int cls = combat.playerClass;
        if (cls == lastClass) return;
        lastClass = cls;
        int worn = EwSave.ItemId(block, EwSave.WornAt(EwItem.SLOT_WEAPON));
        if (worn != 0 && EwItem.Kind(worn) == cls)
        {
            Recount();
            return;
        }
        int best = -1;
        float most = -1f;
        for (int place = 0; place < EwSave.TRAY_PLACES; place++)
        {
            int at = EwSave.TrayAt(EwItem.TRAY_WEAPON, place);
            int id = EwSave.ItemId(block, at);
            if (id == 0 || EwItem.Kind(id) != cls || _TooHigh(EwSave.ItemLevel(block, at))) continue;
            float value = EwCombatMath.FixedValue(EwSave.ItemLevel(block, at), EwSave.ItemRarity(block, at));
            if (value > most)
            {
                most = value;
                best = place;
            }
        }
        if (best < 0)
        {
            Recount();          // nothing for this class: the worn weapon gives it nothing, and the training value stands in
            return;
        }
        EwSave.SwapItems(block, EwSave.TrayAt(EwItem.TRAY_WEAPON, best), EwSave.WornAt(EwItem.SLOT_WEAPON));
        Touch();
    }

    /// <summary>Adds up what is worn. A weapon for another class gives nothing, and a character with no weapon hits like a Common one of their level.</summary>
    private void Recount()
    {
        for (int i = 0; i < EwItem.STATS; i++) total[i] = 0f;
        for (int m = 0; m < EwItemTable.MAKERS; m++) houseCount[m] = 0;
        shieldKind = 0;
        shieldCapacity = 0f;
        shieldSegments = 1;
        shieldAugments = EwItem.NO_AUGMENT | (EwItem.NO_AUGMENT << 4);
        int cls = combat != null ? combat.playerClass : 0;
        int level = combat != null ? combat.level : starterLevel;
        int shieldNow = 0;
        for (int slot = 0; slot < EwItem.SLOTS; slot++)
        {
            int at = EwSave.WornAt(slot);
            int id = EwSave.ItemId(block, at);
            if (id == 0) continue;
            int itemLevel = EwSave.ItemLevel(block, at);
            int rarity = EwSave.ItemRarity(block, at);
            int roll = EwSave.ItemRoll(block, at);
            if (slot == EwItem.SLOT_WEAPON && EwItem.Kind(id) != cls) continue;
            float[] st = EwItem.Stats(id, itemLevel, rarity, roll);
            for (int i = 0; i < EwItem.STATS; i++) total[i] += st[i];
            if (rarity >= EwItem.FINE) houseCount[EwItem.Maker(id)] = houseCount[EwItem.Maker(id)] + 1;
            if (slot == EwItem.SLOT_SHIELD)
            {
                shieldKind = EwItem.Kind(id) == EwItemTable.KIND_SEGMENTED ? 2 : 1;
                shieldAugments = EwItem.Augments(id, itemLevel, rarity, roll);
                shieldSegments = Mathf.Max(1, EwItem.Segments(id, rarity));
                shieldCapacity = st[EwItem.ST_SHIELD];
                if (EwItem.HasAugment(shieldAugments, EwItemTable.AUG_DEEP_CELL)) shieldCapacity *= 1f + EwTuning.DEEP_CELL;
                shieldNow = id + (itemLevel << 8) + (rarity << 16) + ((roll & 0x1FFF) << 18);
            }
        }
        if (total[EwItem.ST_WEAPON] <= 0f) total[EwItem.ST_WEAPON] = EwCombatMath.FixedValue(level, EwItem.COMMON);
        if (total[EwItem.ST_HEALTH] < 50f) total[EwItem.ST_HEALTH] = 50f;
        if (shieldNow != shieldShown && combat != null && combat._IsReady())
        {
            bool first = shieldShown < 0;
            shieldShown = shieldNow;
            combat._ShieldGear(shieldKind, shieldCapacity, shieldSegments, shieldAugments, shieldFresh);
            if (first && !shieldFresh) combat._ShieldRestore(1f, shieldSegments);      // a saved character arrives with it full
            shieldFresh = false;
        }
    }

    /// <summary>Tells the combat manager the totals, with every house trait and augment whose condition holds right now.</summary>
    private void Push()
    {
        if (shieldShown < 0) Recount();
        int level = combat.level;
        float gearPower = total[EwItem.ST_POWER];
        float precision = EwCombatMath.SecondaryPercent(total[EwItem.ST_PRECISION], level);
        float tempo = EwCombatMath.SecondaryPercent(total[EwItem.ST_TEMPO], level);
        float guard = EwCombatMath.SecondaryPercent(total[EwItem.ST_GUARD], level);
        float flow = EwCombatMath.SecondaryPercent(total[EwItem.ST_FLOW], level);
        float share = combat._HealthShare();
        float held = combat._Shield();
        float capacity = combat._ShieldMax();
        bool full = capacity > 0f && held >= capacity - 0.5f;
        bool empty = capacity > 0f && held <= 0.5f;
        int stacks = Mathf.Min(Mathf.RoundToInt(EwTuning.OVERGROWTH_MAX), Mathf.FloorToInt(combat._FightSeconds() / EwTuning.OVERGROWTH_SECONDS));

        houseOn[EwItemTable.HALLOWELL] = houseCount[EwItemTable.HALLOWELL] > 0 && share >= EwTuning.HOUSE_HEALTH_HIGH;
        houseOn[EwItemTable.KESTREL] = houseCount[EwItemTable.KESTREL] > 0 && combat._SinceDash() < EwTuning.HOUSE_DASH_SECONDS;
        houseOn[EwItemTable.STONEBRAKE] = houseCount[EwItemTable.STONEBRAKE] > 0 && share < EwTuning.HOUSE_HEALTH_LOW;
        houseOn[EwItemTable.TIDEWRIGHT] = houseCount[EwItemTable.TIDEWRIGHT] > 0 && full;
        houseOn[EwItemTable.INITIATIVE] = houseCount[EwItemTable.INITIATIVE] > 0 && stacks > 0;
        houseOn[EwItemTable.MAGPIE] = houseCount[EwItemTable.MAGPIE] > 0;
        // Deep Pattern, the Deep Lattice's own set, works by how many are worn: two, four and six
        int deep = houseCount[EwItemTable.DEEP];
        bool checksum = deep >= 2 && capacity > 0f && !empty;
        bool redundancy = deep >= 4 && share < EwTuning.SET_REDUNDANCY_HEALTH;
        bool overclock = deep >= 6 && combat._FightSeconds() >= EwTuning.SET_OVERCLOCK_SECONDS;
        houseOn[EwItemTable.DEEP] = checksum || redundancy || overclock;
        if (checksum)
        {
            precision += EwTuning.SET_CHECKSUM;
            tempo += EwTuning.SET_CHECKSUM;
        }
        if (redundancy) guard += EwTuning.SET_REDUNDANCY;
        if (overclock) gearPower += EwTuning.SET_OVERCLOCK;
        if (houseOn[EwItemTable.HALLOWELL]) precision += EwTuning.HOUSE_STEP * houseCount[EwItemTable.HALLOWELL];
        if (houseOn[EwItemTable.KESTREL]) tempo += EwTuning.HOUSE_STEP * houseCount[EwItemTable.KESTREL];
        if (houseOn[EwItemTable.STONEBRAKE]) guard += EwTuning.HOUSE_STEP * houseCount[EwItemTable.STONEBRAKE];
        if (houseOn[EwItemTable.TIDEWRIGHT]) flow += EwTuning.HOUSE_STEP * houseCount[EwItemTable.TIDEWRIGHT];
        if (houseOn[EwItemTable.INITIATIVE]) gearPower += EwTuning.OVERGROWTH_STEP * houseCount[EwItemTable.INITIATIVE] * stacks;

        if (full && EwItem.HasAugment(shieldAugments, EwItemTable.AUG_POISE)) precision += EwTuning.AUGMENT_STAT;
        if (full && EwItem.HasAugment(shieldAugments, EwItemTable.AUG_BRIMMING)) tempo += EwTuning.AUGMENT_STAT;
        if (empty && EwItem.HasAugment(shieldAugments, EwItemTable.AUG_LAST_STAND)) gearPower += EwTuning.AUGMENT_STAT;

        combat._Gear(total[EwItem.ST_WEAPON], gearPower, precision, tempo, flow, guard, total[EwItem.ST_HEALTH], total[EwItem.ST_ARMOR]);
    }

    /// <summary>Something changed: add it up again, save soon and redraw the page.</summary>
    private void Touch()
    {
        Recount();
        if (combat != null && combat._IsReady()) Push();
        saveAt = Time.time + 2f;
        if (page != null) page._Changed();
    }

    // =====================================================================================
    // loot
    // =====================================================================================

    /// <summary>
    /// From the enemy manager: an enemy this player earned has fallen. Rolls this player's own
    /// drops and Shards from the master's number, and gives a worn shield what a kill gives it.
    /// setMaker is -1, or the manufacturer of the raid set this enemy's first drop comes from.
    /// </summary>
    public void _Fallen(int enemy, int lootRank, int level, Vector3 at, int lootSeed, int setMaker)
    {
        Init();
        if (!Utilities.IsValid(me) || combat == null) return;
        int id = me.playerId;
        int rolls = lootRank >= 0 && lootRank < EwItemTable.RANKS ? EwItemTable.DropRolls()[lootRank] : 0;
        int dropped = 0;
        for (int d = 0; d < rolls; d++)
        {
            int[] it = EwLoot.Roll(lootSeed, enemy, id, d, lootRank, level, combat.playerClass, setMaker);
            if (it[0] == 0) continue;
            // side by side when a kill drops more than one
            Drop(it, at + new Vector3(dropped * 1.2f - (rolls - 1) * 0.6f, 0f, 0f));
            dropped++;
        }
        int shards = EwLoot.Shards(lootSeed, enemy, id, lootRank, level);
        shards = Mathf.RoundToInt(shards * (1f + EwTuning.FINDERS_STEP * houseCount[EwItemTable.MAGPIE]));
        AddShards(shards);
        combat._Word(at + Vector3.up * 1.2f, "+" + shards.ToString() + " SHARDS", false);
        // a Segmented shield takes a segment back from a kill, and Patchwork gives more
        bool patch = EwItem.HasAugment(shieldAugments, EwItemTable.AUG_PATCHWORK);
        if (shieldKind == 2) combat._ShieldRestore(0f, patch ? 2 : 1);
        else if (patch) combat._ShieldRestore(EwTuning.PATCHWORK, 0);
        saveAt = Time.time + 2f;
        if (page != null) page._Changed();
    }

    private void Drop(int[] it, Vector3 at)
    {
        int free = -1;
        for (int i = 0; i < beamOn.Length; i++)
        {
            if (!beamOn[i] && beams[i] != null)
            {
                free = i;
                break;
            }
        }
        if (free < 0)
        {
            // every beam is in use: it goes straight to its tray
            Take(it[0], it[1], it[2], it[3]);
            return;
        }
        beamOn[free] = true;
        for (int k = 0; k < 4; k++) beamItem[free * 4 + k] = it[k];
        beamUntil[free] = Time.time + EwTuning.LOOT_SECONDS;
        beamAt[free] = at;
        beams[free].position = at;
        if (beamColumns != null && free < beamColumns.Length && beamColumns[free] != null && rarityMaterials != null && it[2] < rarityMaterials.Length && rarityMaterials[it[2]] != null)
        {
            beamColumns[free].sharedMaterial = rarityMaterials[it[2]];
        }
        if (beamLabels != null && free < beamLabels.Length && beamLabels[free] != null)
        {
            beamLabels[free].text = EwItem.Name(it[0], it[1], it[2], it[3]).ToUpper() + "\n" + EwItem.RarityName()[it[2]] + "  level " + it[1].ToString();
        }
        beams[free].gameObject.SetActive(true);
    }

    private void Collect(int beam)
    {
        beamOn[beam] = false;
        if (beams[beam] != null) beams[beam].gameObject.SetActive(false);
        Take(beamItem[beam * 4], beamItem[beam * 4 + 1], beamItem[beam * 4 + 2], beamItem[beam * 4 + 3]);
    }

    /// <summary>An item becomes this character's: into its tray, or the box, and says which.</summary>
    private void Take(int id, int level, int rarity, int roll)
    {
        string name = EwItem.Name(id, level, rarity, roll);
        int went = _Add(id, level, rarity, roll);
        if (went == 0) combat._Say("Picked up " + name);
        else if (went == 1) combat._Say("Picked up " + name + ". Its tray is full, so it is in the box");
        else if (went == 2) combat._Say("Picked up " + name + ". The box was full, so its lowest item was sold");
        else if (went == 4) combat._Say(name + ": the box is full, so it went to the postmaster");
        else combat._Say(name + " was sold: the box is full of better things");
    }

    /// <summary>
    /// Puts an item in its tray. A weapon tray keeps two weapons for each class; past that, or with
    /// the tray full, the item goes to the box. A full box sells its lowest-rarity item, which may
    /// be the new one. Returns 0 for the tray, 1 for the box, 2 when something in the box was sold
    /// to make room and 3 when the new item was the one sold.
    /// </summary>
    public int _Add(int id, int level, int rarity, int roll)
    {
        Init();
        if (!EwItem.Valid(id)) return 3;
        int kind = EwItem.Kind(id);
        int tray = EwItem.TrayOfKind(kind);
        int free = -1;
        int same = 0;
        for (int place = 0; place < EwSave.TRAY_PLACES; place++)
        {
            int held = EwSave.ItemId(block, EwSave.TrayAt(tray, place));
            if (held == 0)
            {
                if (free < 0) free = place;
            }
            else if (EwItem.Kind(held) == kind) same++;
        }
        if (free >= 0 && !(tray == EwItem.TRAY_WEAPON && same >= 2))
        {
            EwSave.PutItem(block, EwSave.TrayAt(tray, free), id, level, rarity, true, roll);
            Touch();
            return 0;
        }
        int lowest = -1;
        int lowestValue = 1000000;
        for (int place = 0; place < EwSave.BOX_PLACES; place++)
        {
            int at = EwSave.BoxAt(place);
            if (EwSave.ItemId(block, at) == 0)
            {
                EwSave.PutItem(block, at, id, level, rarity, true, roll);
                Touch();
                return 1;
            }
            int value = EwSave.ItemRarity(block, at) * 1000 + EwSave.ItemLevel(block, at);
            if (value < lowestValue)
            {
                lowestValue = value;
                lowest = place;
            }
        }
        // the box is full: the new item waits at the postmaster, which sells only when it too is full
        if (storage != null)
        {
            byte[] one = new byte[EwSave.ITEM_SIZE];
            EwSave.PutItem(one, 0, id, level, rarity, true, roll);
            storage._PostFrom(one, 0);
            Touch();
            return 4;
        }
        if (lowest < 0 || rarity * 1000 + level <= lowestValue)
        {
            AddShards(EwItem.Price(level, rarity));
            Touch();
            return 3;
        }
        int spot = EwSave.BoxAt(lowest);
        AddShards(EwItem.Price(EwSave.ItemLevel(block, spot), EwSave.ItemRarity(block, spot)));
        EwSave.PutItem(block, spot, id, level, rarity, true, roll);
        Touch();
        return 2;
    }

    private void AddShards(int amount)
    {
        int now = EwBytes.GetI32(block, EwSave.IV_SHARDS) + amount;
        if (now > ShardCap) now = ShardCap;
        if (now < 0) now = 0;
        EwBytes.PutI32(block, EwSave.IV_SHARDS, now);
    }

    // =====================================================================================
    // what the gear page asks for
    // =====================================================================================

    /// <summary>
    /// Wears the item in a tray place, and what was worn takes its place. slot is the worn slot it
    /// goes to; for a Module, -1 picks Module A, or Module B when A is filled and B is empty.
    /// A weapon for another class changes the class. Nothing changes in a fight.
    /// </summary>
    public bool _Equip(int tray, int place, int slot)
    {
        Init();
        if (combat == null || tray < 0 || tray >= EwSave.TRAYS || place < 0 || place >= EwSave.TRAY_PLACES) return false;
        int at = EwSave.TrayAt(tray, place);
        int id = EwSave.ItemId(block, at);
        if (id == 0) return false;
        if (combat._InFight())
        {
            combat._Say("Gear cannot change in a fight");
            return false;
        }
        if (_TooHigh(EwSave.ItemLevel(block, at)))
        {
            combat._Say("That needs level " + EwSave.ItemLevel(block, at).ToString());
            return false;
        }
        int to = tray;
        if (tray == EwItem.TRAY_MODULE)
        {
            to = slot;
            if (to != EwItem.SLOT_MODULE_A && to != EwItem.SLOT_MODULE_B)
            {
                to = EwItem.SLOT_MODULE_A;
                if (EwSave.ItemId(block, EwSave.WornAt(EwItem.SLOT_MODULE_A)) != 0 && EwSave.ItemId(block, EwSave.WornAt(EwItem.SLOT_MODULE_B)) == 0) to = EwItem.SLOT_MODULE_B;
            }
        }
        EwSave.SwapItems(block, at, EwSave.WornAt(to));
        if (to == EwItem.SLOT_SHIELD) shieldFresh = true;
        if (to == EwItem.SLOT_WEAPON && EwItem.Kind(id) != combat.playerClass)
        {
            lastClass = EwItem.Kind(id);
            combat._SetClass(EwItem.Kind(id));
        }
        combat._Say("Equipped " + EwItem.Name(id, EwSave.ItemLevel(block, EwSave.WornAt(to)), EwSave.ItemRarity(block, EwSave.WornAt(to)), EwSave.ItemRoll(block, EwSave.WornAt(to))));
        Touch();
        return true;
    }

    /// <summary>Sells what is in a tray place for Shards.</summary>
    public void _Sell(int tray, int place)
    {
        Init();
        if (tray < 0 || tray >= EwSave.TRAYS || place < 0 || place >= EwSave.TRAY_PLACES) return;
        SellAt(EwSave.TrayAt(tray, place));
    }

    public void _SellBox(int place)
    {
        Init();
        if (place < 0 || place >= EwSave.BOX_PLACES) return;
        SellAt(EwSave.BoxAt(place));
    }

    private void SellAt(int at)
    {
        if (EwSave.ItemId(block, at) == 0) return;
        int price = EwItem.Price(EwSave.ItemLevel(block, at), EwSave.ItemRarity(block, at));
        AddShards(price);
        if (storage != null) storage._Sold(block, at, price);
        EwSave.ClearItem(block, at);
        if (combat != null) combat._Say("Sold for " + price.ToString() + " Shards");
        Touch();
    }

    /// <summary>The button that sells every Common in the trays and the box.</summary>
    public void _SellCommons()
    {
        Init();
        int sold = 0;
        int gained = 0;
        for (int i = 0; i < EwSave.TRAYS * EwSave.TRAY_PLACES + EwSave.BOX_PLACES; i++)
        {
            int at = i < EwSave.TRAYS * EwSave.TRAY_PLACES ? EwSave.IV_TRAYS + i * EwSave.ITEM_SIZE : EwSave.BoxAt(i - EwSave.TRAYS * EwSave.TRAY_PLACES);
            if (EwSave.ItemId(block, at) == 0 || EwSave.ItemRarity(block, at) != EwItem.COMMON) continue;
            gained += EwItem.Price(EwSave.ItemLevel(block, at), EwItem.COMMON);
            if (storage != null) storage._Sold(block, at, EwItem.Price(EwSave.ItemLevel(block, at), EwItem.COMMON));
            EwSave.ClearItem(block, at);
            sold++;
        }
        AddShards(gained);
        if (combat != null) combat._Say(sold == 0 ? "No Commons to sell" : "Sold " + sold.ToString() + " Commons for " + gained.ToString() + " Shards");
        Touch();
    }

    /// <summary>Moves an item from the box to its tray, when the tray has room for it.</summary>
    public void _FromBox(int place)
    {
        Init();
        if (place < 0 || place >= EwSave.BOX_PLACES) return;
        int at = EwSave.BoxAt(place);
        int id = EwSave.ItemId(block, at);
        if (id == 0) return;
        int kind = EwItem.Kind(id);
        int tray = EwItem.TrayOfKind(kind);
        int free = -1;
        int same = 0;
        for (int p = 0; p < EwSave.TRAY_PLACES; p++)
        {
            int held = EwSave.ItemId(block, EwSave.TrayAt(tray, p));
            if (held == 0)
            {
                if (free < 0) free = p;
            }
            else if (EwItem.Kind(held) == kind) same++;
        }
        if (free < 0 || (tray == EwItem.TRAY_WEAPON && same >= 2))
        {
            if (combat != null) combat._Say(free < 0 ? "Its tray is full" : "The tray already holds two weapons for that class");
            return;
        }
        EwSave.SwapItems(block, at, EwSave.TrayAt(tray, free));
        Touch();
    }

    // =====================================================================================
    // what the supplies, the stations and the character board ask for
    // =====================================================================================

    /// <summary>Something outside changed the block (supplies, the bank, the vendor): count again and save soon.</summary>
    public void _Touched()
    {
        Init();
        Touch();
    }

    /// <summary>Adds Shards, or takes them with a negative amount; never below 0 or above the cap.</summary>
    public void _AddShards(int amount)
    {
        Init();
        AddShards(amount);
        Touch();
    }

    /// <summary>Sells what is at a place of the block, as the vendor's Sell tab does.</summary>
    public void _SellAt(int at)
    {
        Init();
        if (at < 0 || at + EwSave.ITEM_SIZE > EwSave.INVENTORY_SIZE) return;
        SellAt(at);
    }

    /// <summary>
    /// Copies the item at a place of another block (the bank, the postmaster, the vendor) into its
    /// tray, or the box when the tray is full. Nothing is sold and nothing goes to the postmaster: it
    /// returns false when there is no room, and says so when say is on.
    /// </summary>
    public bool _Place(byte[] from, int at, bool say)
    {
        Init();
        int id = EwSave.ItemId(from, at);
        if (!EwItem.Valid(id)) return false;
        int kind = EwItem.Kind(id);
        int tray = EwItem.TrayOfKind(kind);
        int same = 0;
        int free = -1;
        for (int place = 0; place < EwSave.TRAY_PLACES; place++)
        {
            int held = EwSave.ItemId(block, EwSave.TrayAt(tray, place));
            if (held == 0)
            {
                if (free < 0) free = place;
            }
            else if (EwItem.Kind(held) == kind) same++;
        }
        int to = -1;
        if (free >= 0 && !(tray == EwItem.TRAY_WEAPON && same >= 2)) to = EwSave.TrayAt(tray, free);
        else
        {
            for (int place = 0; place < EwSave.BOX_PLACES; place++)
            {
                if (EwSave.ItemId(block, EwSave.BoxAt(place)) != 0) continue;
                to = EwSave.BoxAt(place);
                break;
            }
        }
        if (to < 0)
        {
            if (say && combat != null) combat._Say("No room: its tray and the box are full");
            return false;
        }
        for (int i = 0; i < EwSave.ITEM_SIZE; i++) block[to + i] = from[at + i];
        // in the bank an item carries its owner in bits 3 and 4 of its flags; carried, it does not
        EwBytes.PutU8(block, to + EwSave.IT_FLAGS, EwBytes.GetU8(block, to + EwSave.IT_FLAGS) & 7);
        Touch();
        return true;
    }

    /// <summary>A supplies place that holds anything but a known kind with a count of 1 to the stack size is emptied.</summary>
    private void CleanSupplies()
    {
        int stack = Mathf.RoundToInt(EwTuning.SUPPLY_STACK);
        for (int p = 0; p < EwSave.SUPPLY_PLACES; p++)
        {
            int at = EwSave.IV_SUPPLIES + p * EwSave.ITEM_SIZE;
            int kind = EwBytes.GetU16(block, at);
            int n = EwBytes.GetU8(block, at + EwSave.IT_LEVEL);
            if (kind == 0 && n == 0) continue;
            if (kind <= 0 || kind >= EwSupplies.KINDS || n < 1 || n > stack) EwBytes.Clear(block, at, EwSave.ITEM_SIZE);
        }
    }

    private string SlotKey(string key)
    {
        return slot == 0 ? key : key.Replace("ew_pg_", "ew_pg" + slot.ToString() + "_");
    }

    /// <summary>Before the character board switches characters: a save that is waiting is written now, under this character's key.</summary>
    public void _Flush()
    {
        Init();
        if (saveAt < 0f) return;
        saveAt = -1f;
        PlayerData.SetBytes(SlotKey(Key), block);
    }

    /// <summary>The character board picked another character: its own gear and Shards come back, or a new character's kit.</summary>
    public void _LoadSlot()
    {
        Init();
        EwBytes.Clear(block, 0, EwSave.INVENTORY_SIZE);
        byte[] saved = null;
        bool found = false;
        if (Utilities.IsValid(me) && PlayerData.TryGetBytes(me, SlotKey(Key), out saved)) found = saved != null && saved.Length == EwSave.INVENTORY_SIZE;
        if (found)
        {
            for (int i = 0; i < EwSave.INVENTORY_SIZE; i++) block[i] = saved[i];
            EwSave.CleanInventory(block, 0);
            CleanSupplies();
        }
        else if (freshKit) GiveArrival();
        else if (starterKit) GiveStarter();
        shieldShown = -1;
        lastClass = -1;
        saveAt = -1f;
        Recount();
        if (page != null) page._Changed();
    }

    /// <summary>
    /// A character has just been made in this slot at the title area. Whatever an earlier character left
    /// under the slot's key is thrown away, and the new one starts with an Arrival's kit, saved at once.
    /// </summary>
    public void _NewArrival()
    {
        Init();
        EwBytes.Clear(block, 0, EwSave.INVENTORY_SIZE);
        GiveArrival();
        shieldShown = -1;
        lastClass = -1;
        Recount();
        if (combat != null && combat._IsReady()) Push();
        PlayerData.SetBytes(SlotKey(Key), block);
        saveAt = -1f;
        if (page != null) page._Changed();
    }

    // ---- gear loadouts (design section 12: a row of loadout buttons beside the gear) ----

    /// <summary>Whether a loadout has been saved, and its class, or -1.</summary>
    public int _LoadoutClass(int n)
    {
        byte[] lo;
        if (!Utilities.IsValid(me) || !PlayerData.TryGetBytes(me, SlotKey(KeyLoadout) + n.ToString(), out lo) || lo == null || lo.Length != LoadoutBytes) return -1;
        return lo[0] < EwClassData.Count ? lo[0] : -1;
    }

    /// <summary>Keeps the class in play and every worn item under a loadout's number.</summary>
    public void _SaveLoadout(int n)
    {
        Init();
        if (combat == null || n < 0 || n > 3) return;
        byte[] lo = new byte[LoadoutBytes];
        lo[0] = (byte)combat.playerClass;
        for (int s = 0; s < EwSave.WORN; s++)
        {
            int at = EwSave.WornAt(s);
            EwBytes.PutU16(lo, 1 + s * 5, EwSave.ItemId(block, at));
            EwBytes.PutU8(lo, 3 + s * 5, EwSave.ItemLevel(block, at));
            EwBytes.PutU16(lo, 4 + s * 5, EwSave.ItemRoll(block, at));
        }
        PlayerData.SetBytes(SlotKey(KeyLoadout) + n.ToString(), lo);
        combat._Say("Loadout " + (n + 1).ToString() + " saved: " + EwClassData.Name()[combat.playerClass]);
    }

    /// <summary>
    /// Wears a loadout's items, found in the trays by id, level and roll, and switches to its class and
    /// to the grid's split of the same number. What cannot be found stays as it is, and is named.
    /// </summary>
    public bool _UseLoadout(int n)
    {
        Init();
        if (combat == null || n < 0 || n > 3) return false;
        if (combat._InFight())
        {
            combat._Say("Loadouts change out of combat");
            return false;
        }
        byte[] lo;
        if (!Utilities.IsValid(me) || !PlayerData.TryGetBytes(me, SlotKey(KeyLoadout) + n.ToString(), out lo) || lo == null || lo.Length != LoadoutBytes)
        {
            combat._Say("Loadout " + (n + 1).ToString() + " is empty: turn on SAVE and click it to keep what you wear");
            return false;
        }
        int missing = 0;
        for (int s = 0; s < EwSave.WORN; s++)
        {
            int id = EwBytes.GetU16(lo, 1 + s * 5);
            int level = EwBytes.GetU8(lo, 3 + s * 5);
            int roll = EwBytes.GetU16(lo, 4 + s * 5);
            int worn = EwSave.WornAt(s);
            if (id == 0) continue;
            if (EwSave.ItemId(block, worn) == id && EwSave.ItemLevel(block, worn) == level && EwSave.ItemRoll(block, worn) == roll) continue;
            int tray = EwItem.TrayOfSlot(s);
            int found = -1;
            for (int place = 0; place < EwSave.TRAY_PLACES; place++)
            {
                int at = EwSave.TrayAt(tray, place);
                if (EwSave.ItemId(block, at) == id && EwSave.ItemLevel(block, at) == level && EwSave.ItemRoll(block, at) == roll)
                {
                    found = at;
                    break;
                }
            }
            if (found < 0)
            {
                missing++;
                continue;
            }
            EwSave.SwapItems(block, found, worn);
            if (s == EwItem.SLOT_SHIELD) shieldFresh = true;
        }
        int cls = lo[0];
        if (cls != combat.playerClass && cls < EwClassData.Count)
        {
            lastClass = cls;
            combat._SetClass(cls);
        }
        if (tablet != null) tablet._SetGridLoadout(cls, n);
        Touch();
        combat._Say("Loadout " + (n + 1).ToString() + ": " + EwClassData.Name()[cls] + (missing > 0 ? ", " + missing.ToString() + " item(s) not found in the trays" : ""));
        return true;
    }

    /// <summary>The proving ground's kit again, for testing: everything else is thrown away.</summary>
    public void _ResetKit()
    {
        Init();
        EwBytes.Clear(block, 0, EwSave.INVENTORY_SIZE);
        GiveStarter();
        shieldFresh = false;
        shieldShown = -1;
        lastClass = -1;
        Touch();
    }

    /// <summary>
    /// The proving ground's kit: Rare gear at the test character's level with something from every
    /// manufacturer, a weapon for each of the six classes, and a few things in the trays to compare.
    /// </summary>
    /// <summary>
    /// What a new Arrival is printed with (design document, section 12: every new character starts with a
    /// Common Energy shield). A Common Core and Plating stand in with it so that it has health and Armor;
    /// the class weapon comes at the Rally Camp.
    /// </summary>
    private void GiveArrival()
    {
        EwSave.PutItem(block, EwSave.WornAt(EwItem.SLOT_CORE), EwItem.Id(EwItemTable.KIND_CORE, EwItemTable.INITIATIVE), 1, EwItem.COMMON, true, 4001);
        EwSave.PutItem(block, EwSave.WornAt(EwItem.SLOT_PLATING), EwItem.Id(EwItemTable.KIND_PLATING, EwItemTable.INITIATIVE), 1, EwItem.COMMON, true, 4002);
        EwSave.PutItem(block, EwSave.WornAt(EwItem.SLOT_SHIELD), EwItem.Id(EwItemTable.KIND_ENERGY, EwItemTable.INITIATIVE), 1, EwItem.COMMON, true, 4003);
        saveAt = Time.time + 1f;
    }

    /// <summary>Whether a weapon for the class in play is worn.</summary>
    public bool _HasWeapon()
    {
        Init();
        int id = EwSave.ItemId(block, EwSave.WornAt(EwItem.SLOT_WEAPON));
        return id != 0 && combat != null && EwItem.Kind(id) == combat.playerClass;
    }

    /// <summary>
    /// The Rally Camp, or the skip: the class in play's weapon, Common, at this item level, straight into the
    /// weapon slot. Each faction arms its Arrivals from its own stores, so the maker follows the faction.
    /// </summary>
    public void _GiveClassWeapon(int itemLevel, int faction)
    {
        Init();
        if (combat == null || _HasWeapon()) return;
        int cls = Mathf.Clamp(combat.playerClass, 0, EwItemTable.WEAPON_KINDS - 1);
        int maker = faction == EwSave.FACTION_ASHCLOAK ? EwItemTable.STONEBRAKE : EwItemTable.MAGPIE;
        // another class's weapon in the slot goes to the weapon tray first; with no room the new one is not given
        int wornAt = EwSave.WornAt(EwItem.SLOT_WEAPON);
        if (EwSave.ItemId(block, wornAt) != 0)
        {
            int free = -1;
            for (int place = 0; place < EwSave.TRAY_PLACES && free < 0; place++)
            {
                if (EwSave.ItemId(block, EwSave.TrayAt(EwItem.TRAY_WEAPON, place)) == 0) free = place;
            }
            if (free < 0)
            {
                combat._Say("The weapon tray is full: make room, then change class again for the starter weapon");
                return;
            }
            EwSave.SwapItems(block, EwSave.TrayAt(EwItem.TRAY_WEAPON, free), wornAt);
        }
        EwSave.PutItem(block, EwSave.WornAt(EwItem.SLOT_WEAPON), EwItem.Id(cls, maker), Mathf.Max(1, itemLevel), EwItem.COMMON, true, 4100 + cls);
        lastClass = -1;
        Touch();
    }

    private void GiveStarter()
    {
        int level = starterLevel;
        int cls = combat != null ? Mathf.Clamp(combat.playerClass, 0, EwItemTable.WEAPON_KINDS - 1) : 0;
        // each class's weapon from a different manufacturer
        int[] weaponMaker = new int[] { EwItemTable.HALLOWELL, EwItemTable.STONEBRAKE, EwItemTable.TIDEWRIGHT, EwItemTable.INITIATIVE, EwItemTable.KESTREL, EwItemTable.MAGPIE };
        int place = 0;
        for (int kind = 0; kind < EwItemTable.WEAPON_KINDS; kind++)
        {
            int at = EwSave.WornAt(EwItem.SLOT_WEAPON);
            if (kind != cls)
            {
                at = EwSave.TrayAt(EwItem.TRAY_WEAPON, place);
                place = place + 1;
            }
            EwSave.PutItem(block, at, EwItem.Id(kind, weaponMaker[kind]), level, EwItem.RARE, true, 1000 + kind);
        }
        EwSave.PutItem(block, EwSave.WornAt(EwItem.SLOT_CORE), EwItem.Id(EwItemTable.KIND_CORE, EwItemTable.INITIATIVE), level, EwItem.RARE, true, 2001);
        EwSave.PutItem(block, EwSave.WornAt(EwItem.SLOT_PLATING), EwItem.Id(EwItemTable.KIND_PLATING, EwItemTable.STONEBRAKE), level, EwItem.RARE, true, 2002);
        EwSave.PutItem(block, EwSave.WornAt(EwItem.SLOT_SHIELD), EwItem.Id(EwItemTable.KIND_ENERGY, EwItemTable.TIDEWRIGHT), level, EwItem.RARE, true, 2003);
        EwSave.PutItem(block, EwSave.WornAt(EwItem.SLOT_MODULE_A), EwItem.Id(EwItemTable.KIND_MODULE, EwItemTable.KESTREL), level, EwItem.RARE, true, 2004);
        EwSave.PutItem(block, EwSave.WornAt(EwItem.SLOT_MODULE_B), EwItem.Id(EwItemTable.KIND_MODULE, EwItemTable.HALLOWELL), level, EwItem.RARE, true, 2005);
        // things to compare
        EwSave.PutItem(block, EwSave.TrayAt(EwItem.TRAY_CORE, 0), EwItem.Id(EwItemTable.KIND_CORE, EwItemTable.MAGPIE), level, EwItem.FINE, true, 3001);
        EwSave.PutItem(block, EwSave.TrayAt(EwItem.TRAY_CORE, 1), EwItem.Id(EwItemTable.KIND_CORE, EwItemTable.HALLOWELL), level, EwItem.COMMON, true, 3002);
        EwSave.PutItem(block, EwSave.TrayAt(EwItem.TRAY_PLATING, 0), EwItem.Id(EwItemTable.KIND_PLATING, EwItemTable.KESTREL), level, EwItem.EPIC, true, 3003);
        EwSave.PutItem(block, EwSave.TrayAt(EwItem.TRAY_SHIELD, 0), EwItem.Id(EwItemTable.KIND_SEGMENTED, EwItemTable.STONEBRAKE), level, EwItem.RARE, true, 3004);
        EwSave.PutItem(block, EwSave.TrayAt(EwItem.TRAY_SHIELD, 1), EwItem.Id(EwItemTable.KIND_ENERGY, EwItemTable.MAGPIE), level, EwItem.FINE, true, 3005);
        EwSave.PutItem(block, EwSave.TrayAt(EwItem.TRAY_MODULE, 0), EwItem.Id(EwItemTable.KIND_MODULE, EwItemTable.TIDEWRIGHT), level, EwItem.FINE, true, 3006);
        EwSave.PutItem(block, EwSave.TrayAt(EwItem.TRAY_MODULE, 1), EwItem.Id(EwItemTable.KIND_MODULE, EwItemTable.MAGPIE), level, EwItem.EPIC, true, 3007);
        // and a few of each consumable, so the quick slots and the Supplies page can be tried at once (code drop 45)
        int[] kinds = new int[] { EwSupplies.TONIC, EwSupplies.SPARK, EwSupplies.RATION };
        int[] counts = new int[] { 5, 5, 3 };
        for (int k = 0; k < kinds.Length; k++)
        {
            int at = EwSave.IV_SUPPLIES + k * EwSave.ITEM_SIZE;
            EwBytes.Clear(block, at, EwSave.ITEM_SIZE);
            EwBytes.PutU16(block, at, kinds[k]);
            EwBytes.PutU8(block, at + EwSave.IT_LEVEL, counts[k]);
        }
    }
}
