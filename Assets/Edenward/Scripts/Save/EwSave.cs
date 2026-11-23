// Edenward - the save record layout (design document, section 22).
//
// A player has four records, each a fixed-size byte array in its own PlayerData key:
//   one account record (1,024 bytes) and three character records (1,660 bytes each).
// Every record starts with a 12-byte header and ends with a 16-byte seal.
// Blocks that no system uses yet stay zero. Their sizes are fixed now, so adding
// fields inside them later needs no migration.

public static class EwSave
{
    public const int VERSION = 1;
    public const int MAGIC = 0x45;            // 'E'
    public const int KIND_CHARACTER = 1;
    public const int KIND_ACCOUNT = 2;

    public const int HEADER_SIZE = 12;
    public const int SEAL_SIZE = 16;

    // ---- header, the same in both kinds ----
    public const int H_MAGIC = 0;             // 1 byte
    public const int H_KIND = 1;              // 1 byte
    public const int H_VERSION = 2;           // 2 bytes
    public const int H_COUNTER = 4;           // 4 bytes, rises by one on every write
    public const int H_TIME = 8;              // 4 bytes, seconds since 1970 (UTC) at the last write

    // ---- character record ----
    public const int CHAR_SIZE = 1660;
    public const int C_CHARACTER = 12;        //  40 bytes
    public const int C_CLASSES = 52;          // 144 bytes: 6 classes x 24
    public const int C_LOADOUTS = 196;        // 280 bytes: 10 loadouts x 28
    public const int C_INVENTORY = 476;       // 602 bytes
    public const int C_BANK = 1078;           // 240 bytes
    public const int C_PROFESSIONS = 1318;    //  24 bytes
    public const int C_QUESTS = 1342;         // 110 bytes
    public const int C_WORLD = 1452;          //  64 bytes
    public const int C_LOCKOUTS = 1516;       //  64 bytes
    public const int C_COSMETICS = 1580;      //  64 bytes
    public const int C_SEAL = 1644;           //  16 bytes

    // character block, offsets from C_CHARACTER
    public const int CC_FLAGS = 0;            // bit 0 in use, bit 1 starting battlefield finished or skipped, bit 2 unverified
    public const int CC_FACTION = 1;
    public const int CC_ORIGIN = 2;
    public const int CC_ACTIVE_CLASS = 3;
    public const int CC_RESTED = 4;           // 2 bytes, thousandths of a level
    public const int CC_ACTIVE_LOADOUT = 6;
    public const int CC_CREATED = 8;          // 4 bytes, seconds since 1970
    public const int CC_PLAY_MINUTES = 12;    // 4 bytes
    // bytes 16 to 39 are reserved

    // class record, offsets from C_CLASSES + 24 * class
    public const int CLASS_SIZE = 24;
    public const int CL_LEVEL = 0;            // 0 means the class is not learned
    public const int CL_XP = 1;               // 3 bytes, experience into the current level
    public const int CL_ACTION_SET = 4;       // 8 bytes, one ability id per slot, 0 is empty
    public const int CL_TIERS = 12;           // 6 bytes, 16 abilities x 3 bits
    public const int CL_GRID = 18;            // 2 bytes, 3 paths x 4 bits
    // bytes 20 to 23 are reserved

    // ---- the inventory block, offsets from C_INVENTORY (design document, sections 12 and 22) ----
    // An item is 7 bytes: its id (2), its item level (1), a byte with the rarity in bits 0 and 1 and
    // Soulbound in bit 2, its roll (2), and the enchant byte that Release 2 fills. An id of 0 is an
    // empty place. A stack keeps its count where an item keeps its roll.
    public const int INVENTORY_SIZE = 602;
    public const int ITEM_SIZE = 7;
    public const int IT_ID = 0;               // 2 bytes
    public const int IT_LEVEL = 2;
    public const int IT_FLAGS = 3;
    public const int IT_ROLL = 4;             // 2 bytes
    public const int IT_ENCHANT = 6;
    public const int WORN = 6;                // Weapon, Core, Plating, Shield, Module A, Module B
    public const int TRAYS = 5;               // the two Module slots share a tray
    public const int TRAY_PLACES = 9;
    public const int SUPPLY_PLACES = 15;
    public const int BOX_PLACES = 10;
    public const int IV_WORN = 0;             //  42 bytes: 6 items
    public const int IV_TRAYS = 42;           // 315 bytes: 5 trays x 9 items
    public const int IV_SUPPLIES = 357;       // 105 bytes: 15 stacks
    public const int IV_BOX = 462;            //  70 bytes: the overflow box's 10 items
    public const int IV_SHARDS = 532;         //   4 bytes
    public const int IV_TOKENS = 536;         //   2 bytes
    public const int IV_POUCH = 538;          //  64 bytes: the materials pouch, from Release 2

    // ---- account record ----
    public const int ACCT_SIZE = 1024;
    public const int A_ACCOUNT = 12;          //  32 bytes
    public const int A_SETTINGS = 44;         //  64 bytes
    public const int A_PRESETS = 108;         // 800 bytes: 5 interface presets x 160
    public const int A_SKINS = 908;           //  64 bytes
    public const int A_RESERVED = 972;        //  36 bytes
    public const int A_SEAL = 1008;           //  16 bytes

    // account block, offsets from A_ACCOUNT
    public const int AA_FLAGS = 0;            // bit 0 the starting battlefield has been finished once, bit 1 unverified
    public const int AA_LAST_SLOT = 1;
    public const int AA_FIRST_SEEN = 4;       // 4 bytes, seconds since 1970

    // ---- ids ----
    public const int FACTION_NONE = 0;
    public const int FACTION_OUTLAWS = 1;
    public const int FACTION_ASHCLOAK = 2;

    public const int ORIGIN_NONE = 0;
    public const int ORIGIN_ROOTBORN = 1;     // Outlaws
    public const int ORIGIN_DRIFTBORN = 2;
    public const int ORIGIN_LANTERNBORN = 3;
    public const int ORIGIN_CINDERBORN = 4;   // Ashcloak
    public const int ORIGIN_FORGEBORN = 5;
    public const int ORIGIN_ECHOBORN = 6;

    public const int CLASS_COUNT = 6;
    public const int CLASS_GUNSLINGER = 0;
    public const int CLASS_VANGUARD = 1;
    public const int CLASS_MENDER = 2;
    public const int CLASS_WEAVER = 3;
    public const int CLASS_SHADE = 4;
    public const int CLASS_TINKERER = 5;

    // ---- record status, as EwSaveStore reports it ----
    public const int ST_OK = 0;
    public const int ST_NEW = 1;              // no saved data yet, a fresh record was made
    public const int ST_FROM_BACKUP = 2;      // the main copy failed and the backup passed
    public const int ST_BAD_SIZE = 3;
    public const int ST_BAD_HEADER = 4;
    public const int ST_NEWER = 5;            // written by a newer build than this one: never overwritten
    public const int ST_BAD_SEAL = 6;         // edited or corrupt: the character loads as unverified
    public const int ST_IMPLAUSIBLE = 7;      // the seal passed and the contents could not have been earned

    // =====================================================================
    // records
    // =====================================================================

    public static int SizeOf(int kind)
    {
        if (kind == KIND_ACCOUNT) return ACCT_SIZE;
        return CHAR_SIZE;
    }

    public static int SealOffset(int kind)
    {
        return SizeOf(kind) - SEAL_SIZE;
    }

    // A zeroed record with its header filled in. It is not sealed yet.
    public static byte[] NewRecord(int kind)
    {
        byte[] r = new byte[SizeOf(kind)];
        EwBytes.PutU8(r, H_MAGIC, MAGIC);
        EwBytes.PutU8(r, H_KIND, kind);
        EwBytes.PutU16(r, H_VERSION, VERSION);
        return r;
    }

    public static int Kind(byte[] r)
    {
        return EwBytes.GetU8(r, H_KIND);
    }

    public static int Version(byte[] r)
    {
        return EwBytes.GetU16(r, H_VERSION);
    }

    public static uint Counter(byte[] r)
    {
        return EwBytes.GetU32(r, H_COUNTER);
    }

    public static uint WriteTime(byte[] r)
    {
        return EwBytes.GetU32(r, H_TIME);
    }

    // Stamps a record just before it is sealed and written.
    public static void Stamp(byte[] r, uint counter, uint timeSeconds)
    {
        EwBytes.PutU32(r, H_COUNTER, counter);
        EwBytes.PutU32(r, H_TIME, timeSeconds);
    }

    // Checks everything except the seal. Returns ST_OK or the reason it failed.
    public static int CheckStructure(byte[] r, int kind)
    {
        if (r == null) return ST_BAD_SIZE;
        if (r.Length != SizeOf(kind)) return ST_BAD_SIZE;
        if (EwBytes.GetU8(r, H_MAGIC) != MAGIC) return ST_BAD_HEADER;
        if (EwBytes.GetU8(r, H_KIND) != kind) return ST_BAD_HEADER;
        int version = Version(r);
        if (version < 1) return ST_BAD_HEADER;
        if (version > VERSION) return ST_NEWER;
        return ST_OK;
    }

    // Brings an older record up to VERSION in place. Each version adds one step here.
    // Returns true when the record changed and must be sealed and written again.
    public static bool Migrate(byte[] r)
    {
        int version = Version(r);
        bool changed = false;

        // if (version == 1) { ...change the layout...; version = 2; changed = true; }

        if (changed)
        {
            EwBytes.PutU16(r, H_VERSION, version);
        }
        return changed;
    }

    // =====================================================================
    // seal
    // =====================================================================

    // The key ships inside the world, so it only stops casual edits.
    // It changes with the save version: add a case for each new version and keep the old ones.
    // DEVELOPMENT KEY. This repository is public, so these two values are public too.
    // Before the first build that real players use, generate new values and keep them
    // out of any public repository.
    public static ulong Key0(int version)
    {
        return 0xdc554045e1c36828UL;
    }

    public static ulong Key1(int version)
    {
        return 0xe9f30c322216fdeaUL;
    }

    // Computes the seal of a whole record in one call and writes it into the record.
    // EwSaveStore spreads the same work over several frames while the game runs.
    public static void SealNow(byte[] r)
    {
        int covered = r.Length - SEAL_SIZE;
        int version = Version(r);
        EwSipHash.Hash128(r, 0, covered, Key0(version), Key1(version), r, covered);
    }

    // True when the record's seal matches its contents. One call, not spread over frames.
    public static bool SealMatchesNow(byte[] r)
    {
        int covered = r.Length - SEAL_SIZE;
        int version = Version(r);
        byte[] tag = new byte[SEAL_SIZE];
        EwSipHash.Hash128(r, 0, covered, Key0(version), Key1(version), tag, 0);
        return EwBytes.RangeEquals(tag, 0, r, covered, SEAL_SIZE);
    }

    // =====================================================================
    // character fields
    // =====================================================================

    public static bool CharInUse(byte[] c)
    {
        return EwBytes.GetBit(c, C_CHARACTER + CC_FLAGS, 0);
    }

    public static void SetCharInUse(byte[] c, bool on)
    {
        EwBytes.SetBit(c, C_CHARACTER + CC_FLAGS, 0, on);
    }

    // True once this character has finished or skipped the starting battlefield.
    public static bool CharTutorialDone(byte[] c)
    {
        return EwBytes.GetBit(c, C_CHARACTER + CC_FLAGS, 1);
    }

    public static void SetCharTutorialDone(byte[] c, bool on)
    {
        EwBytes.SetBit(c, C_CHARACTER + CC_FLAGS, 1, on);
    }

    // Set when a record fails its seal or its plausibility rules, and it stays set.
    // An unverified character can still play and group, and cannot trade (section 22).
    public static bool CharUnverified(byte[] c)
    {
        return EwBytes.GetBit(c, C_CHARACTER + CC_FLAGS, 2);
    }

    public static void SetCharUnverified(byte[] c, bool on)
    {
        EwBytes.SetBit(c, C_CHARACTER + CC_FLAGS, 2, on);
    }

    public static int Faction(byte[] c)
    {
        return EwBytes.GetU8(c, C_CHARACTER + CC_FACTION);
    }

    public static void SetFaction(byte[] c, int faction)
    {
        EwBytes.PutU8(c, C_CHARACTER + CC_FACTION, faction);
    }

    public static int Origin(byte[] c)
    {
        return EwBytes.GetU8(c, C_CHARACTER + CC_ORIGIN);
    }

    public static void SetOrigin(byte[] c, int origin)
    {
        EwBytes.PutU8(c, C_CHARACTER + CC_ORIGIN, origin);
    }

    // The faction an origin belongs to (design document, section 8).
    public static int FactionOfOrigin(int origin)
    {
        if (origin >= ORIGIN_ROOTBORN && origin <= ORIGIN_LANTERNBORN) return FACTION_OUTLAWS;
        if (origin >= ORIGIN_CINDERBORN && origin <= ORIGIN_ECHOBORN) return FACTION_ASHCLOAK;
        return FACTION_NONE;
    }

    public static int ActiveClass(byte[] c)
    {
        return EwBytes.GetU8(c, C_CHARACTER + CC_ACTIVE_CLASS);
    }

    public static void SetActiveClass(byte[] c, int cls)
    {
        EwBytes.PutU8(c, C_CHARACTER + CC_ACTIVE_CLASS, cls);
    }

    public static int RestedPool(byte[] c)
    {
        return EwBytes.GetU16(c, C_CHARACTER + CC_RESTED);
    }

    public static void SetRestedPool(byte[] c, int pool)
    {
        EwBytes.PutU16(c, C_CHARACTER + CC_RESTED, pool);
    }

    // ---- classes ----

    private static int ClassOffset(int cls)
    {
        return C_CLASSES + CLASS_SIZE * cls;
    }

    // 0 means the class is not learned yet.
    public static int ClassLevel(byte[] c, int cls)
    {
        return EwBytes.GetU8(c, ClassOffset(cls) + CL_LEVEL);
    }

    public static void SetClassLevel(byte[] c, int cls, int level)
    {
        EwBytes.PutU8(c, ClassOffset(cls) + CL_LEVEL, level);
    }

    public static int ClassXp(byte[] c, int cls)
    {
        return EwBytes.GetU24(c, ClassOffset(cls) + CL_XP);
    }

    public static void SetClassXp(byte[] c, int cls, int xp)
    {
        EwBytes.PutU24(c, ClassOffset(cls) + CL_XP, xp);
    }

    // slot 0 to 7: two primaries, four wheel abilities, mobility, signature
    public static int ActionSlot(byte[] c, int cls, int slot)
    {
        return EwBytes.GetU8(c, ClassOffset(cls) + CL_ACTION_SET + slot);
    }

    public static void SetActionSlot(byte[] c, int cls, int slot, int abilityId)
    {
        EwBytes.PutU8(c, ClassOffset(cls) + CL_ACTION_SET + slot, abilityId);
    }

    // ability 0 to 15, tier 0 to 4
    public static int AbilityTier(byte[] c, int cls, int ability)
    {
        return EwBytes.GetBits(c, ClassOffset(cls) + CL_TIERS, ability * 3, 3);
    }

    public static void SetAbilityTier(byte[] c, int cls, int ability, int tier)
    {
        EwBytes.SetBits(c, ClassOffset(cls) + CL_TIERS, ability * 3, 3, tier);
    }

    // path 0 to 2, points 0 to 12
    public static int GridPoints(byte[] c, int cls, int path)
    {
        return EwBytes.GetBits(c, ClassOffset(cls) + CL_GRID, path * 4, 4);
    }

    public static void SetGridPoints(byte[] c, int cls, int path, int points)
    {
        EwBytes.SetBits(c, ClassOffset(cls) + CL_GRID, path * 4, 4, points);
    }

    // =====================================================================
    // items. `at` is where the item starts in the array: a character record's
    // C_INVENTORY plus one of the offsets below, or the offset alone in an
    // inventory block held on its own.
    // =====================================================================

    public static int WornAt(int slot)
    {
        return IV_WORN + slot * ITEM_SIZE;
    }

    public static int TrayAt(int tray, int place)
    {
        return IV_TRAYS + (tray * TRAY_PLACES + place) * ITEM_SIZE;
    }

    public static int BoxAt(int place)
    {
        return IV_BOX + place * ITEM_SIZE;
    }

    public static int ItemId(byte[] b, int at)
    {
        return EwBytes.GetU16(b, at + IT_ID);
    }

    public static int ItemLevel(byte[] b, int at)
    {
        return EwBytes.GetU8(b, at + IT_LEVEL);
    }

    public static int ItemRarity(byte[] b, int at)
    {
        return EwBytes.GetU8(b, at + IT_FLAGS) & 3;
    }

    public static bool ItemBound(byte[] b, int at)
    {
        return EwBytes.GetBit(b, at + IT_FLAGS, 2);
    }

    public static int ItemRoll(byte[] b, int at)
    {
        return EwBytes.GetU16(b, at + IT_ROLL);
    }

    public static void PutItem(byte[] b, int at, int id, int level, int rarity, bool bound, int roll)
    {
        EwBytes.PutU16(b, at + IT_ID, id);
        EwBytes.PutU8(b, at + IT_LEVEL, level);
        EwBytes.PutU8(b, at + IT_FLAGS, (rarity & 3) | (bound ? 4 : 0));
        EwBytes.PutU16(b, at + IT_ROLL, roll);
        EwBytes.PutU8(b, at + IT_ENCHANT, 0);
    }

    public static void ClearItem(byte[] b, int at)
    {
        EwBytes.Clear(b, at, ITEM_SIZE);
    }

    public static void SwapItems(byte[] b, int one, int other)
    {
        for (int i = 0; i < ITEM_SIZE; i++)
        {
            byte keep = b[one + i];
            b[one + i] = b[other + i];
            b[other + i] = keep;
        }
    }

    /// <summary>Whether an item could exist: a known id, a level within the cap, and in a place that takes its kind.</summary>
    public static bool ItemPlausible(byte[] b, int at, int tray)
    {
        int id = ItemId(b, at);
        if (id == 0) return true;
        if (!EwItem.Valid(id)) return false;
        int level = ItemLevel(b, at);
        if (level < 1 || level > EwXp.LEVEL_CAP) return false;
        if (tray >= 0 && EwItem.TrayOfKind(EwItem.Kind(id)) != tray) return false;
        if (EwItem.Kind(id) == EwItemTable.KIND_MODULE && ItemRarity(b, at) == EwItem.COMMON) return false;
        return true;
    }

    /// <summary>
    /// Clears every place of an inventory block that holds something that could not exist. `from`
    /// is where the block starts. Returns how many places it cleared.
    /// </summary>
    public static int CleanInventory(byte[] b, int from)
    {
        int cleared = 0;
        for (int slot = 0; slot < WORN; slot++)
        {
            int at = from + WornAt(slot);
            if (!ItemPlausible(b, at, EwItem.TrayOfSlot(slot)))
            {
                ClearItem(b, at);
                cleared++;
            }
        }
        for (int tray = 0; tray < TRAYS; tray++)
        {
            for (int place = 0; place < TRAY_PLACES; place++)
            {
                int at = from + TrayAt(tray, place);
                if (!ItemPlausible(b, at, tray))
                {
                    ClearItem(b, at);
                    cleared++;
                }
            }
        }
        for (int place = 0; place < BOX_PLACES; place++)
        {
            int at = from + BoxAt(place);
            if (!ItemPlausible(b, at, -1))
            {
                ClearItem(b, at);
                cleared++;
            }
        }
        return cleared;
    }

    // First plausibility rules: could this character have been earned at all?
    // More rules join these as items, quests and currencies get their fields.
    public static bool CharPlausible(byte[] c)
    {
        if (Faction(c) > FACTION_ASHCLOAK) return false;
        int origin = Origin(c);
        if (origin > ORIGIN_ECHOBORN) return false;
        if (origin != ORIGIN_NONE && FactionOfOrigin(origin) != Faction(c)) return false;
        if (ActiveClass(c) >= CLASS_COUNT) return false;
        if (RestedPool(c) > EwXp.RESTED_CAP) return false;

        for (int cls = 0; cls < CLASS_COUNT; cls++)
        {
            int level = ClassLevel(c, cls);
            if (level > EwXp.LEVEL_CAP) return false;
            if (level > 0 && level < EwXp.LEVEL_CAP && ClassXp(c, cls) >= EwXp.XpForLevel(level)) return false;

            int tierPoints = 0;
            for (int ability = 0; ability < 16; ability++)
            {
                int tier = AbilityTier(c, cls, ability);
                if (tier > 4) return false;
                tierPoints = tierPoints + tier;
            }
            if (tierPoints > level) return false;   // one tier point for each level

            int gridPoints = GridPoints(c, cls, 0) + GridPoints(c, cls, 1) + GridPoints(c, cls, 2);
            if (gridPoints > 25) return false;
            if (GridPoints(c, cls, 0) > 12 || GridPoints(c, cls, 1) > 12 || GridPoints(c, cls, 2) > 12) return false;
        }
        return true;
    }

    // =====================================================================
    // account fields
    // =====================================================================

    // True once the player has finished the starting battlefield on any character.
    // Later characters may then skip it (design document, section 14).
    public static bool TutorialPlayed(byte[] a)
    {
        return EwBytes.GetBit(a, A_ACCOUNT + AA_FLAGS, 0);
    }

    public static void SetTutorialPlayed(byte[] a, bool on)
    {
        EwBytes.SetBit(a, A_ACCOUNT + AA_FLAGS, 0, on);
    }

    public static bool AccountUnverified(byte[] a)
    {
        return EwBytes.GetBit(a, A_ACCOUNT + AA_FLAGS, 1);
    }

    public static void SetAccountUnverified(byte[] a, bool on)
    {
        EwBytes.SetBit(a, A_ACCOUNT + AA_FLAGS, 1, on);
    }

    public static int LastSlot(byte[] a)
    {
        return EwBytes.GetU8(a, A_ACCOUNT + AA_LAST_SLOT);
    }

    public static void SetLastSlot(byte[] a, int slot)
    {
        EwBytes.PutU8(a, A_ACCOUNT + AA_LAST_SLOT, slot);
    }
}
