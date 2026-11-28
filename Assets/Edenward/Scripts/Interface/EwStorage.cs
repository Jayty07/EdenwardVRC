using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.SDK3.Persistence;

/// <summary>
/// The three stations where things are kept or traded: the vendor, the bank and the postmaster. Each
/// opens its own tablet page from a post in the world, and closes when the player walks away.
///
/// Vendor (design canvas, "Vendor"): Buy, Sell and Buy back tabs. It sells the three consumables and
/// starter gear for the class in play at the level band, with prices in Shards; a price is red when it
/// is more than the player carries, and a count stepper with Fill a stack sets how many consumables to
/// buy. Buy back holds the last ten things sold, from anywhere, until the player leaves the instance.
///
/// Bank (section 12, "Bank"; the owner asked on 27 November 2026 for it to be as big as is reasonable):
/// 700 places, Destiny 2's vault size, in fourteen tabs of fifty. It belongs to the account, so every
/// character sees it, but what is Soulbound stays with its character: each deposit is marked with its
/// owner, and only that character can take it out. 700 places of 7 bytes are 4.9 KB of VRChat's 100 KB
/// of PlayerData; it is written only when it changes.
///
/// Postmaster (owner's request of the same day, after Destiny 2): when a tray and the overflow box are
/// both full, a new item goes to the postmaster rather than being sold, as do consumables and rewards
/// that do not fit. It holds 21 for each character, first in, first out; when it is full the oldest is
/// sold for its Shards, where Destiny 2 deletes it.
///
/// A place holds 7 bytes, as in the save. An item: id, level, flags (rarity, Soulbound, and in the bank
/// the owner's slot plus one in bits 3 and 4), roll and enchantment. A consumable stack sets flag bit 7,
/// with its kind as the id and its count as the level.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwStorage : UdonSharpBehaviour
{
    public EwInventory inventory;
    public EwSupplies supplies;
    public EwCombat combat;
    public EwTablet tablet;

    [Header("Vendor")]
    public Image[] vendorTabFrames;
    public Text[] vendorTabTexts;
    public Image[] rowFrames;
    public Image[] rowBands;
    public Text[] rowNames;
    public Text[] rowLines;
    public Text[] rowPrices;
    public Text countText;
    public Text vendorShards;
    public Text vendorNote;

    [Header("Bank")]
    public Image[] bankFrames;
    public Image[] bankBands;
    public Text[] bankMarks;
    public Image[] bankTabFrames;
    public Text[] bankTabTexts;
    public Image[] carriedFrames;
    public Image[] carriedBands;
    public Text[] carriedMarks;
    public Text bankLine;
    public Text bankCount;

    [Header("Postmaster")]
    public Image[] postFrames;
    public Image[] postBands;
    public Text[] postNames;
    public Text[] postLines;
    public Text postCount;

    [HideInInspector] public int slot;

    // the values on KindStore: what a place or a row is
    public const int BankBase = 0;                // 0 to 49: the bank tab's places
    public const int CarriedBase = 100;           // 100 to 154: tray places then the box; 155 to 169: supplies
    public const int PostBase = 200;              // 200 to 220
    public const int RowBase = 300;               // 300 to 309: the vendor's rows
    // the values on KindStoreButton
    public const int ButtonBuy = 0;
    public const int ButtonSell = 1;
    public const int ButtonBuyBack = 2;
    public const int ButtonLess = 3;
    public const int ButtonMore = 4;
    public const int ButtonFill = 5;
    public const int ButtonPrev = 6;
    public const int ButtonNext = 7;
    public const int ButtonBankTab = 10;          // 10 to 23
    public const int ButtonCollectAll = 30;

    private const string KeyBank = "ew_bank";
    private const string KeyPost = "ew_pg_post";
    private const int Rows = 10;
    private const int Size = 7;                   // EwSave.ITEM_SIZE
    private const int SupplyFlag = 128;

    private bool started;
    private VRCPlayerApi me;
    private byte[] bank;
    private byte[] post;
    private byte[] buyback;
    private int[] buybackPrice;
    private int buybackCount;
    private float bankSaveAt = -1f;
    private float postSaveAt = -1f;
    private int vendorTab;
    private int vendorOffset;
    private int buyCount = 1;
    private int bankTab;
    private int hoverValue = -1;
    // the vendor's Buy list, made when the page opens: a consumable kind, or an item
    private int[] stockSupply;
    private int[] stockId;
    private int[] stockLevel;
    private int[] stockRarity;
    private int[] stockRoll;
    private int stockCount;
    // the vendor's Sell list: where each carried thing is
    private int[] sellAt;
    private int sellCount;

    private void Start()
    {
        Init();
    }

    private void Init()
    {
        if (started) return;
        started = true;
        me = Networking.LocalPlayer;
        bank = new byte[Mathf.RoundToInt(EwTuning.BANK_PLACES) * Size];
        post = new byte[Mathf.RoundToInt(EwTuning.POST_PLACES) * Size];
        int bb = Mathf.RoundToInt(EwTuning.BUYBACK_PLACES);
        buyback = new byte[bb * Size];
        buybackPrice = new int[bb];
        stockSupply = new int[Rows];
        stockId = new int[Rows];
        stockLevel = new int[Rows];
        stockRarity = new int[Rows];
        stockRoll = new int[Rows];
        sellAt = new int[EwSave.TRAYS * EwSave.TRAY_PLACES + EwSave.BOX_PLACES + EwSave.SUPPLY_PLACES];
    }

    public override void OnPlayerRestored(VRCPlayerApi player)
    {
        if (!Utilities.IsValid(player) || !player.isLocal) return;
        Init();
        byte[] saved;
        if (PlayerData.TryGetBytes(player, KeyBank, out saved) && saved != null)
        {
            // a bank saved smaller, before it grew, keeps what it held
            int n = Mathf.Min(saved.Length, bank.Length);
            for (int i = 0; i < n; i++) bank[i] = saved[i];
        }
        LoadPost(player);
    }

    /// <summary>Before the character board switches characters: waiting saves are written now.</summary>
    public void _Flush()
    {
        Init();
        if (postSaveAt >= 0f)
        {
            postSaveAt = -1f;
            PlayerData.SetBytes(SlotKey(KeyPost), post);
        }
        if (bankSaveAt >= 0f)
        {
            bankSaveAt = -1f;
            PlayerData.SetBytes(KeyBank, bank);
        }
    }

    /// <summary>The character board picked another character: its postmaster comes back. The bank is the account's and stays.</summary>
    public void _LoadSlot()
    {
        Init();
        if (Utilities.IsValid(me)) LoadPost(me);
        buybackCount = 0;
    }

    private void LoadPost(VRCPlayerApi player)
    {
        EwBytes.Clear(post, 0, post.Length);
        byte[] saved;
        if (PlayerData.TryGetBytes(player, SlotKey(KeyPost), out saved) && saved != null)
        {
            int n = Mathf.Min(saved.Length, post.Length);
            for (int i = 0; i < n; i++) post[i] = saved[i];
        }
    }

    private string SlotKey(string key)
    {
        return slot == 0 ? key : key.Replace("ew_pg_", "ew_pg" + slot.ToString() + "_");
    }

    private void Update()
    {
        if (!started) return;
        float now = Time.time;
        if (bankSaveAt >= 0f && now >= bankSaveAt)
        {
            bankSaveAt = -1f;
            PlayerData.SetBytes(KeyBank, bank);
        }
        if (postSaveAt >= 0f && now >= postSaveAt)
        {
            postSaveAt = -1f;
            PlayerData.SetBytes(SlotKey(KeyPost), post);
        }
    }

    // =====================================================================================
    // a place's bytes
    // =====================================================================================

    private bool IsSupply(byte[] b, int at)
    {
        return (EwBytes.GetU8(b, at + EwSave.IT_FLAGS) & SupplyFlag) != 0;
    }

    private bool Empty(byte[] b, int at)
    {
        return EwBytes.GetU16(b, at) == 0;
    }

    private void Copy(byte[] from, int fromAt, byte[] to, int toAt)
    {
        for (int i = 0; i < Size; i++) to[toAt + i] = from[fromAt + i];
    }

    private int Owner(byte[] b, int at)
    {
        return (EwBytes.GetU8(b, at + EwSave.IT_FLAGS) >> 3) & 3;
    }

    private void SetOwner(byte[] b, int at, int owner)
    {
        int f = EwBytes.GetU8(b, at + EwSave.IT_FLAGS) & 0xE7;      // every bit but the owner's two
        EwBytes.PutU8(b, at + EwSave.IT_FLAGS, f | ((owner & 3) << 3));
    }

    /// <summary>What a place is worth sold: an item's price, or a stack's.</summary>
    private int Worth(byte[] b, int at)
    {
        if (Empty(b, at)) return 0;
        if (IsSupply(b, at)) return supplies != null ? supplies._SellPrice(EwBytes.GetU16(b, at)) * EwBytes.GetU8(b, at + EwSave.IT_LEVEL) : 0;
        return EwItem.Price(EwSave.ItemLevel(b, at), EwSave.ItemRarity(b, at));
    }

    private string NameOf(byte[] b, int at)
    {
        if (Empty(b, at)) return "";
        if (IsSupply(b, at)) return (supplies != null ? supplies._Name(EwBytes.GetU16(b, at)) : "Supply") + " x" + EwBytes.GetU8(b, at + EwSave.IT_LEVEL).ToString();
        return EwItem.Name(EwSave.ItemId(b, at), EwSave.ItemLevel(b, at), EwSave.ItemRarity(b, at), EwSave.ItemRoll(b, at));
    }

    private string LineOf(byte[] b, int at)
    {
        if (Empty(b, at)) return "";
        if (IsSupply(b, at)) return "CONSUMABLE";
        string[] rarity = EwItem.RarityName();
        return "LEVEL " + EwSave.ItemLevel(b, at).ToString() + "  " + rarity[EwSave.ItemRarity(b, at)].ToUpper();
    }

    /// <summary>Two or three letters for a small place: the kind of item, or the consumable.</summary>
    private string MarkOf(byte[] b, int at)
    {
        if (Empty(b, at)) return "";
        if (IsSupply(b, at))
        {
            int k = EwBytes.GetU16(b, at);
            string c = EwBytes.GetU8(b, at + EwSave.IT_LEVEL).ToString();
            if (k == EwSupplies.TONIC) return "TN\n" + c;
            if (k == EwSupplies.SPARK) return "SC\n" + c;
            return "TR\n" + c;
        }
        int kind = EwItem.Kind(EwSave.ItemId(b, at));
        string lv = EwSave.ItemLevel(b, at).ToString();
        if (kind < EwItemTable.WEAPON_KINDS) return "WPN\n" + lv;
        if (kind == EwItemTable.KIND_CORE) return "COR\n" + lv;
        if (kind == EwItemTable.KIND_PLATING) return "PLT\n" + lv;
        if (kind == EwItemTable.KIND_MODULE) return "MOD\n" + lv;
        return "SHD\n" + lv;
    }

    private Color ColourOf(byte[] b, int at)
    {
        if (Empty(b, at)) return new Color(0.271f, 0.243f, 0.302f, 1f);
        if (IsSupply(b, at)) return new Color(0.31f, 0.816f, 0.416f, 1f);
        float[] c = EwItem.RarityColour();
        int r = EwSave.ItemRarity(b, at);
        return new Color(c[r * 3], c[r * 3 + 1], c[r * 3 + 2], 1f);
    }

    // =====================================================================================
    // the postmaster
    // =====================================================================================

    /// <summary>
    /// Takes the item at a place of a block into the postmaster. When it is full the oldest is sold
    /// for its Shards. Called by the inventory when a tray and the box are both full.
    /// </summary>
    public void _PostFrom(byte[] b, int at)
    {
        Init();
        if (Empty(b, at)) return;
        int end = MakePostRoom();
        Copy(b, at, post, end);
        Posted(NameOf(post, end));
    }

    /// <summary>Consumables that did not fit, in stacks of up to 20.</summary>
    public void _PostSupply(int kind, int count)
    {
        Init();
        int stack = Mathf.RoundToInt(EwTuning.SUPPLY_STACK);
        while (count > 0)
        {
            int n = Mathf.Min(stack, count);
            count -= n;
            int end = MakePostRoom();
            EwBytes.Clear(post, end, Size);
            EwBytes.PutU16(post, end, kind);
            EwBytes.PutU8(post, end + EwSave.IT_LEVEL, n);
            EwBytes.PutU8(post, end + EwSave.IT_FLAGS, SupplyFlag | 4);
            Posted(NameOf(post, end));
        }
    }

    /// <summary>The first empty place, after selling the oldest and moving everything up when it is full.</summary>
    private int MakePostRoom()
    {
        int places = post.Length / Size;
        for (int i = 0; i < places; i++)
        {
            if (Empty(post, i * Size)) return i * Size;
        }
        int gained = Worth(post, 0);
        string lost = NameOf(post, 0);
        for (int i = 0; i < places - 1; i++) Copy(post, (i + 1) * Size, post, i * Size);
        EwBytes.Clear(post, (places - 1) * Size, Size);
        if (inventory != null) inventory._AddShards(gained);
        if (combat != null) combat._Say("The postmaster was full: " + lost + " sold for " + gained.ToString() + " Shards");
        return (places - 1) * Size;
    }

    private void Posted(string what)
    {
        postSaveAt = Time.time + 1f;
        if (combat != null) combat._Say(what + " went to the postmaster");
        Show();
    }

    /// <summary>Takes one place out of the postmaster into the trays, the box or the supplies, if there is room.</summary>
    private bool Collect(int place)
    {
        int at = place * Size;
        if (Empty(post, at) || inventory == null) return false;
        if (IsSupply(post, at))
        {
            int kind = EwBytes.GetU16(post, at);
            int n = EwBytes.GetU8(post, at + EwSave.IT_LEVEL);
            int left = supplies != null ? supplies._Add(kind, n, false) : n;
            if (left == n) return false;
            if (left > 0)
            {
                EwBytes.PutU8(post, at + EwSave.IT_LEVEL, left);
                return false;
            }
        }
        else if (!inventory._Place(post, at, false)) return false;
        // close the gap, so the oldest stays first
        int places = post.Length / Size;
        for (int i = place; i < places - 1; i++) Copy(post, (i + 1) * Size, post, i * Size);
        EwBytes.Clear(post, (places - 1) * Size, Size);
        postSaveAt = Time.time + 1f;
        return true;
    }

    public int _PostCount()
    {
        Init();
        int n = 0;
        for (int i = 0; i < post.Length / Size; i++)
        {
            if (!Empty(post, i * Size)) n++;
        }
        return n;
    }

    // =====================================================================================
    // the bank
    // =====================================================================================

    private void Deposit(int carried)
    {
        if (inventory == null) return;
        int free = -1;
        int places = bank.Length / Size;
        if (carried >= CarriedBase + EwSave.TRAYS * EwSave.TRAY_PLACES + EwSave.BOX_PLACES)
        {
            // a consumable stack: onto one of its kind of this character's first, then a free place
            int sp = carried - CarriedBase - EwSave.TRAYS * EwSave.TRAY_PLACES - EwSave.BOX_PLACES;
            int kind = supplies != null ? supplies._KindAt(sp) : 0;
            if (kind == 0) return;
            int n = supplies._CountAt(sp);
            int stack = Mathf.RoundToInt(EwTuning.SUPPLY_STACK);
            for (int i = 0; i < places && n > 0; i++)
            {
                int at = i * Size;
                if (Empty(bank, at))
                {
                    if (free < 0) free = at;
                    continue;
                }
                if (!IsSupply(bank, at) || EwBytes.GetU16(bank, at) != kind || Owner(bank, at) != slot + 1) continue;
                int has = EwBytes.GetU8(bank, at + EwSave.IT_LEVEL);
                int put = Mathf.Min(stack - has, n);
                if (put <= 0) continue;
                EwBytes.PutU8(bank, at + EwSave.IT_LEVEL, has + put);
                n -= put;
            }
            if (n > 0)
            {
                if (free < 0) free = FreeBank();
                if (free < 0)
                {
                    if (combat != null) combat._Say("The bank is full");
                    if (n < supplies._CountAt(sp)) SetSupplyCount(sp, n);
                    BankChanged();
                    return;
                }
                EwBytes.Clear(bank, free, Size);
                EwBytes.PutU16(bank, free, kind);
                EwBytes.PutU8(bank, free + EwSave.IT_LEVEL, n);
                EwBytes.PutU8(bank, free + EwSave.IT_FLAGS, SupplyFlag | 4);
                SetOwner(bank, free, slot + 1);
            }
            supplies._TakeStack(sp);
            BankChanged();
            return;
        }
        int from = CarriedAt(carried);
        if (from < 0) return;
        byte[] block = inventory._Block();
        if (Empty(block, from)) return;
        free = FreeBank();
        if (free < 0)
        {
            if (combat != null) combat._Say("The bank is full");
            return;
        }
        Copy(block, from, bank, free);
        // everything in Release 1 is Soulbound, so it stays with the character who put it in
        SetOwner(bank, free, EwSave.ItemBound(bank, free) ? slot + 1 : 0);
        EwSave.ClearItem(block, from);
        inventory._Touched();
        BankChanged();
    }

    private void SetSupplyCount(int sp, int n)
    {
        int kind = supplies._KindAt(sp);
        supplies._TakeStack(sp);
        supplies._Add(kind, n, false);
    }

    private int FreeBank()
    {
        int places = bank.Length / Size;
        for (int i = 0; i < places; i++)
        {
            if (Empty(bank, i * Size)) return i * Size;
        }
        return -1;
    }

    private void Withdraw(int place)
    {
        int at = (bankTab * Mathf.RoundToInt(EwTuning.BANK_TAB) + place) * Size;
        if (at < 0 || at + Size > bank.Length || Empty(bank, at) || inventory == null) return;
        int owner = Owner(bank, at);
        if (owner != 0 && owner != slot + 1)
        {
            if (combat != null) combat._Say("That is Soulbound to another of your characters");
            return;
        }
        if (IsSupply(bank, at))
        {
            int kind = EwBytes.GetU16(bank, at);
            int n = EwBytes.GetU8(bank, at + EwSave.IT_LEVEL);
            int left = supplies != null ? supplies._Add(kind, n, false) : n;
            if (left == n)
            {
                if (combat != null) combat._Say("No room in the supplies");
                return;
            }
            if (left > 0) EwBytes.PutU8(bank, at + EwSave.IT_LEVEL, left);
            else EwBytes.Clear(bank, at, Size);
            BankChanged();
            return;
        }
        SetOwner(bank, at, 0);
        if (!inventory._Place(bank, at, true))
        {
            SetOwner(bank, at, owner);
            return;
        }
        EwBytes.Clear(bank, at, Size);
        BankChanged();
    }

    private void BankChanged()
    {
        bankSaveAt = Time.time + 1f;
        Show();
    }

    /// <summary>Where a carried place's item is in the inventory block: tray places, then the box. -1 for a supplies place.</summary>
    private int CarriedAt(int value)
    {
        int i = value - CarriedBase;
        int trays = EwSave.TRAYS * EwSave.TRAY_PLACES;
        if (i < 0) return -1;
        if (i < trays) return EwSave.IV_TRAYS + i * Size;
        if (i < trays + EwSave.BOX_PLACES) return EwSave.BoxAt(i - trays);
        return -1;
    }

    public int _BankUsed()
    {
        Init();
        int n = 0;
        for (int i = 0; i < bank.Length / Size; i++)
        {
            if (!Empty(bank, i * Size)) n++;
        }
        return n;
    }

    // =====================================================================================
    // the vendor
    // =====================================================================================

    /// <summary>Anything sold anywhere: kept for Buy back, the newest first.</summary>
    public void _Sold(byte[] b, int at, int price)
    {
        Init();
        int places = buybackPrice.Length;
        for (int i = places - 1; i > 0; i--)
        {
            Copy(buyback, (i - 1) * Size, buyback, i * Size);
            buybackPrice[i] = buybackPrice[i - 1];
        }
        Copy(b, at, buyback, 0);
        buybackPrice[0] = price;
        if (buybackCount < places) buybackCount++;
    }

    public void _SoldSupply(int kind, int count)
    {
        Init();
        byte[] one = new byte[Size];
        EwBytes.PutU16(one, 0, kind);
        EwBytes.PutU8(one, EwSave.IT_LEVEL, count);
        EwBytes.PutU8(one, EwSave.IT_FLAGS, SupplyFlag | 4);
        _Sold(one, 0, supplies != null ? supplies._SellPrice(kind) * count : 0);
    }

    /// <summary>The Buy list: the three consumables, then starter gear for the class in play at the level band.</summary>
    private void MakeStock()
    {
        stockCount = 0;
        for (int k = 1; k < EwSupplies.KINDS; k++) AddStock(k, 0, 0, 0, 0);
        if (combat == null) return;
        int level = combat.level;
        int band = ((level - 1) / 5) * 5 + 1;
        if (band < 1) band = 1;
        int cls = combat.playerClass;
        // one manufacturer each, turning with the level band so the stock changes as the player levels
        int maker = (band / 5) % EwItemTable.MAKERS;
        AddStock(0, EwItem.Id(cls, maker), band, EwItem.COMMON, 0);
        AddStock(0, EwItem.Id(EwItemTable.KIND_CORE, (maker + 1) % EwItemTable.MAKERS), band, EwItem.COMMON, 0);
        AddStock(0, EwItem.Id(EwItemTable.KIND_PLATING, (maker + 2) % EwItemTable.MAKERS), band, EwItem.COMMON, 0);
        AddStock(0, EwItem.Id(EwItemTable.KIND_ENERGY, (maker + 3) % EwItemTable.MAKERS), band, EwItem.COMMON, 0);
        AddStock(0, EwItem.Id(EwItemTable.KIND_MODULE, (maker + 4) % EwItemTable.MAKERS), band, EwItem.FINE, 0);
    }

    private void AddStock(int supply, int id, int level, int rarity, int roll)
    {
        if (stockCount >= Rows) return;
        stockSupply[stockCount] = supply;
        stockId[stockCount] = id;
        stockLevel[stockCount] = level;
        stockRarity[stockCount] = rarity;
        // a vendor's roll is fixed for its row, so the same item is offered each visit
        stockRoll[stockCount] = (id * 7919 + level * 31 + rarity * 3) & 0xFFFF;
        stockCount++;
    }

    private int StockPrice(int row)
    {
        if (stockSupply[row] > 0) return supplies != null ? supplies._Price(stockSupply[row]) * buyCount : 0;
        return Mathf.RoundToInt(EwItem.Price(stockLevel[row], stockRarity[row]) * EwTuning.VENDOR_MARKUP);
    }

    private void MakeSellList()
    {
        sellCount = 0;
        if (inventory == null) return;
        byte[] b = inventory._Block();
        int trays = EwSave.TRAYS * EwSave.TRAY_PLACES;
        for (int i = 0; i < trays + EwSave.BOX_PLACES; i++)
        {
            int at = i < trays ? EwSave.IV_TRAYS + i * Size : EwSave.BoxAt(i - trays);
            if (Empty(b, at)) continue;
            sellAt[sellCount] = at;
            sellCount++;
        }
        for (int p = 0; p < EwSave.SUPPLY_PLACES; p++)
        {
            if (supplies == null || supplies._KindAt(p) == 0) continue;
            sellAt[sellCount] = -1 - p;
            sellCount++;
        }
    }

    private void ClickRow(int row)
    {
        if (inventory == null || combat == null) return;
        if (vendorTab == ButtonBuy)
        {
            if (row >= stockCount) return;
            int price = StockPrice(row);
            if (inventory._Shards() < price)
            {
                combat._Say("Not enough Shards: " + price.ToString() + " needed");
                return;
            }
            if (stockSupply[row] > 0)
            {
                if (supplies == null) return;
                if (supplies._Room(stockSupply[row]) < buyCount)
                {
                    combat._Say("No room in the supplies for " + buyCount.ToString());
                    return;
                }
                inventory._AddShards(-price);
                supplies._Add(stockSupply[row], buyCount, true);
                combat._Say("Bought " + buyCount.ToString() + " " + supplies._Name(stockSupply[row]) + " for " + price.ToString() + " Shards");
            }
            else
            {
                byte[] one = new byte[Size];
                EwSave.PutItem(one, 0, stockId[row], stockLevel[row], stockRarity[row], true, stockRoll[row]);
                if (!inventory._Place(one, 0, true)) return;
                inventory._AddShards(-price);
                combat._Say("Bought " + EwItem.Name(stockId[row], stockLevel[row], stockRarity[row], stockRoll[row]) + " for " + price.ToString() + " Shards");
            }
        }
        else if (vendorTab == ButtonSell)
        {
            int i = vendorOffset + row;
            if (i >= sellCount) return;
            int at = sellAt[i];
            if (at < 0) supplies._SellPlace(-1 - at);
            else inventory._SellAt(at);
            MakeSellList();
        }
        else
        {
            if (row >= buybackCount) return;
            int at = row * Size;
            int price = buybackPrice[row];
            if (inventory._Shards() < price)
            {
                combat._Say("Not enough Shards: " + price.ToString() + " needed");
                return;
            }
            if (IsSupply(buyback, at))
            {
                int kind = EwBytes.GetU16(buyback, at);
                int n = EwBytes.GetU8(buyback, at + EwSave.IT_LEVEL);
                if (supplies == null || supplies._Room(kind) < n)
                {
                    combat._Say("No room in the supplies");
                    return;
                }
                supplies._Add(kind, n, false);
            }
            else if (!inventory._Place(buyback, at, true)) return;
            inventory._AddShards(-price);
            for (int i = row; i < buybackCount - 1; i++)
            {
                Copy(buyback, (i + 1) * Size, buyback, i * Size);
                buybackPrice[i] = buybackPrice[i + 1];
            }
            buybackCount--;
            combat._Say("Bought back for " + price.ToString() + " Shards");
        }
        Show();
    }

    // =====================================================================================
    // what the tablet tells it
    // =====================================================================================

    /// <summary>A page opened from its post.</summary>
    public void _Opened(int page)
    {
        Init();
        vendorOffset = 0;
        buyCount = 1;
        if (page == EwTablet.PageVendor)
        {
            vendorTab = ButtonBuy;
            MakeStock();
        }
        Show();
    }

    public void _Show()
    {
        Show();
    }

    public void _Hover(int kind, int value)
    {
        hoverValue = kind == EwTablet.KindStore ? value : -1;
        ShowLine();
    }

    public void _Click(int kind, int value)
    {
        Init();
        if (kind == EwTablet.KindStore)
        {
            if (value >= RowBase) ClickRow(value - RowBase);
            else if (value >= PostBase)
            {
                if (!Collect(value - PostBase) && combat != null) combat._Say("No room for it: make room in its tray, the box or the supplies");
            }
            else if (value >= CarriedBase) Deposit(value);
            else Withdraw(value - BankBase);
            Show();
            return;
        }
        if (kind != EwTablet.KindStoreButton) return;
        if (value <= ButtonBuyBack)
        {
            vendorTab = value;
            vendorOffset = 0;
            if (value == ButtonBuy) MakeStock();
            if (value == ButtonSell) MakeSellList();
        }
        else if (value == ButtonLess) buyCount = Mathf.Max(1, buyCount - 1);
        else if (value == ButtonMore) buyCount = Mathf.Min(Mathf.RoundToInt(EwTuning.SUPPLY_STACK), buyCount + 1);
        else if (value == ButtonFill) buyCount = Mathf.RoundToInt(EwTuning.SUPPLY_STACK);
        else if (value == ButtonPrev) vendorOffset = Mathf.Max(0, vendorOffset - Rows);
        else if (value == ButtonNext)
        {
            if (vendorOffset + Rows < sellCount) vendorOffset += Rows;
        }
        else if (value >= ButtonBankTab && value < ButtonBankTab + 14) bankTab = value - ButtonBankTab;
        else if (value == ButtonCollectAll)
        {
            int got = 0;
            for (int guard = 0; guard < post.Length / Size; guard++)
            {
                if (!Collect(0)) break;
                got++;
            }
            if (combat != null) combat._Say(got == 0 ? "Nothing could be collected" : "Collected " + got.ToString());
        }
        Show();
    }

    private void Show()
    {
        if (!started || tablet == null) return;
        if (tablet._ShowingPage(EwTablet.PageVendor)) ShowVendor();
        else if (tablet._ShowingPage(EwTablet.PageBank)) ShowBank();
        else if (tablet._ShowingPage(EwTablet.PagePost)) ShowPost();
    }

    private void ShowVendor()
    {
        if (rowFrames == null || inventory == null) return;
        int shards = inventory._Shards();
        string[] tabs = new string[] { "BUY", "SELL", "BUY BACK" };
        for (int i = 0; i < 3 && vendorTabFrames != null && i < vendorTabFrames.Length; i++)
        {
            if (vendorTabFrames[i] != null) vendorTabFrames[i].color = i == vendorTab ? new Color(0.957f, 0.925f, 0.863f, 1f) : new Color(0.271f, 0.243f, 0.302f, 1f);
            if (vendorTabTexts != null && vendorTabTexts[i] != null)
            {
                vendorTabTexts[i].text = tabs[i];
                vendorTabTexts[i].color = i == vendorTab ? new Color(0.122f, 0.106f, 0.133f, 1f) : new Color(0.957f, 0.925f, 0.863f, 1f);
            }
        }
        if (vendorTab == ButtonSell) MakeSellList();
        byte[] block = inventory._Block();
        for (int r = 0; r < rowFrames.Length; r++)
        {
            string n = "";
            string line = "";
            string price = "";
            Color band = new Color(0.271f, 0.243f, 0.302f, 1f);
            bool red = false;
            if (vendorTab == ButtonBuy && r < stockCount)
            {
                int p = StockPrice(r);
                if (stockSupply[r] > 0)
                {
                    n = supplies != null ? supplies._Name(stockSupply[r]) + "  x" + buyCount.ToString() : "";
                    line = supplies != null ? supplies._Words(stockSupply[r]) : "";
                    band = new Color(0.31f, 0.816f, 0.416f, 1f);
                }
                else
                {
                    n = EwItem.Name(stockId[r], stockLevel[r], stockRarity[r], stockRoll[r]);
                    line = "LEVEL " + stockLevel[r].ToString() + "  " + EwItem.RarityName()[stockRarity[r]].ToUpper() + "  STARTER GEAR";
                    float[] c = EwItem.RarityColour();
                    band = new Color(c[stockRarity[r] * 3], c[stockRarity[r] * 3 + 1], c[stockRarity[r] * 3 + 2], 1f);
                }
                price = p.ToString();
                red = p > shards;
            }
            else if (vendorTab == ButtonSell && vendorOffset + r < sellCount)
            {
                int at = sellAt[vendorOffset + r];
                if (at < 0)
                {
                    int sp = -1 - at;
                    int k = supplies._KindAt(sp);
                    n = supplies._Name(k) + "  x" + supplies._CountAt(sp).ToString();
                    line = "CONSUMABLE";
                    price = (supplies._SellPrice(k) * supplies._CountAt(sp)).ToString();
                    band = new Color(0.31f, 0.816f, 0.416f, 1f);
                }
                else
                {
                    n = NameOf(block, at);
                    line = LineOf(block, at);
                    price = Worth(block, at).ToString();
                    band = ColourOf(block, at);
                }
            }
            else if (vendorTab == ButtonBuyBack && r < buybackCount)
            {
                n = NameOf(buyback, r * Size);
                line = LineOf(buyback, r * Size);
                price = buybackPrice[r].ToString();
                band = ColourOf(buyback, r * Size);
                red = buybackPrice[r] > shards;
            }
            bool on = n.Length > 0;
            if (rowFrames[r] != null) rowFrames[r].gameObject.SetActive(on);
            if (!on) continue;
            if (rowBands != null && rowBands[r] != null) rowBands[r].color = band;
            if (rowNames != null && rowNames[r] != null) rowNames[r].text = n;
            if (rowLines != null && rowLines[r] != null) rowLines[r].text = line;
            if (rowPrices != null && rowPrices[r] != null)
            {
                rowPrices[r].text = price + " SHARDS";
                rowPrices[r].color = red ? new Color(0.94f, 0.33f, 0.33f, 1f) : new Color(1f, 0.77f, 0.18f, 1f);
            }
        }
        if (countText != null) countText.text = "COUNT " + buyCount.ToString();
        if (vendorShards != null) vendorShards.text = shards.ToString() + " SHARDS";
        if (vendorNote != null)
        {
            if (vendorTab == ButtonBuy) vendorNote.text = "Click a row to buy it. The count sets how many consumables; FILL A STACK makes it " + Mathf.RoundToInt(EwTuning.SUPPLY_STACK).ToString() + ".";
            else if (vendorTab == ButtonSell) vendorNote.text = "Click a row to sell it. Showing " + Mathf.Min(sellCount, vendorOffset + 1).ToString() + " to " + Mathf.Min(sellCount, vendorOffset + Rows).ToString() + " of " + sellCount.ToString() + ".";
            else vendorNote.text = "The last " + Mathf.RoundToInt(EwTuning.BUYBACK_PLACES).ToString() + " things sold, from anywhere, for what they sold for. They are gone when you leave the instance.";
        }
    }

    private void ShowBank()
    {
        if (bankFrames == null || inventory == null) return;
        int per = Mathf.RoundToInt(EwTuning.BANK_TAB);
        for (int i = 0; i < bankFrames.Length && i < per; i++)
        {
            int at = (bankTab * per + i) * Size;
            bool mine = Empty(bank, at) || Owner(bank, at) == 0 || Owner(bank, at) == slot + 1;
            if (bankBands != null && bankBands[i] != null) bankBands[i].color = ColourOf(bank, at);
            if (bankMarks != null && bankMarks[i] != null)
            {
                bankMarks[i].text = MarkOf(bank, at);
                bankMarks[i].color = mine ? new Color(0.957f, 0.925f, 0.863f, 1f) : new Color(0.5f, 0.47f, 0.43f, 1f);
            }
        }
        if (bankTabFrames != null)
        {
            for (int t = 0; t < bankTabFrames.Length; t++)
            {
                if (bankTabFrames[t] != null) bankTabFrames[t].color = t == bankTab ? new Color(0.957f, 0.925f, 0.863f, 1f) : new Color(0.271f, 0.243f, 0.302f, 1f);
                if (bankTabTexts != null && t < bankTabTexts.Length && bankTabTexts[t] != null) bankTabTexts[t].color = t == bankTab ? new Color(0.122f, 0.106f, 0.133f, 1f) : new Color(0.957f, 0.925f, 0.863f, 1f);
            }
        }
        byte[] block = inventory._Block();
        int trays = EwSave.TRAYS * EwSave.TRAY_PLACES;
        for (int i = 0; carriedFrames != null && i < carriedFrames.Length; i++)
        {
            string mark = "";
            Color c = new Color(0.271f, 0.243f, 0.302f, 1f);
            if (i < trays + EwSave.BOX_PLACES)
            {
                int at = CarriedAt(CarriedBase + i);
                mark = MarkOf(block, at);
                c = ColourOf(block, at);
            }
            else if (supplies != null)
            {
                int sp = i - trays - EwSave.BOX_PLACES;
                int k = supplies._KindAt(sp);
                if (k != 0)
                {
                    mark = (k == EwSupplies.TONIC ? "TN" : (k == EwSupplies.SPARK ? "SC" : "TR")) + "\n" + supplies._CountAt(sp).ToString();
                    c = new Color(0.31f, 0.816f, 0.416f, 1f);
                }
            }
            if (carriedBands != null && carriedBands[i] != null) carriedBands[i].color = c;
            if (carriedMarks != null && carriedMarks[i] != null) carriedMarks[i].text = mark;
        }
        if (bankCount != null) bankCount.text = _BankUsed().ToString() + " / " + (bank.Length / Size).ToString() + " PLACES   " + inventory._Shards().ToString() + " SHARDS";
        ShowLine();
    }

    private void ShowPost()
    {
        if (postFrames == null) return;
        for (int i = 0; i < postFrames.Length; i++)
        {
            int at = i * Size;
            bool on = at + Size <= post.Length && !Empty(post, at);
            if (postBands != null && postBands[i] != null) postBands[i].color = on ? ColourOf(post, at) : new Color(0.271f, 0.243f, 0.302f, 1f);
            if (postNames != null && postNames[i] != null) postNames[i].text = on ? NameOf(post, at) : "";
            if (postLines != null && postLines[i] != null) postLines[i].text = on ? LineOf(post, at) + (i == 0 ? "   OLDEST" : "") : "";
        }
        if (postCount != null)
        {
            int n = _PostCount();
            postCount.text = n.ToString() + " / " + (post.Length / Size).ToString() + " LOST ITEMS. When full, the oldest is sold for its Shards. Click one to collect it.";
        }
    }

    private void ShowLine()
    {
        if (bankLine == null || inventory == null || !tablet._ShowingPage(EwTablet.PageBank)) return;
        string s = "Click something you carry to put it in the bank, and something in the bank to take it out. Greyed things belong to another of your characters.";
        if (hoverValue >= BankBase && hoverValue < CarriedBase)
        {
            int at = (bankTab * Mathf.RoundToInt(EwTuning.BANK_TAB) + hoverValue) * Size;
            if (at + Size <= bank.Length && !Empty(bank, at))
            {
                int o = Owner(bank, at);
                s = NameOf(bank, at) + "   " + LineOf(bank, at) + (o != 0 && o != slot + 1 ? "   SOULBOUND TO CHARACTER " + o.ToString() : "");
            }
        }
        else if (hoverValue >= CarriedBase && hoverValue < PostBase)
        {
            int at = CarriedAt(hoverValue);
            if (at >= 0 && !Empty(inventory._Block(), at)) s = NameOf(inventory._Block(), at) + "   " + LineOf(inventory._Block(), at);
            else if (at < 0 && supplies != null)
            {
                int sp = hoverValue - CarriedBase - EwSave.TRAYS * EwSave.TRAY_PLACES - EwSave.BOX_PLACES;
                int k = supplies._KindAt(sp);
                if (k != 0) s = supplies._Name(k) + " x" + supplies._CountAt(sp).ToString();
            }
        }
        bankLine.text = s;
    }
}
