using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.SDK3.Persistence;

/// <summary>
/// Consumables and the Supplies page (design document, section 12, "Consumables", and the design
/// canvas's "Supplies page", the second page of Inventory).
///
/// Three kinds ship in Release 1. A Tonic restores 30% of health over 5 seconds and a Spark cell adds
/// 30% of the class resource; the two share a 60-second cooldown. A Trail ration gives 5% more Power
/// for 30 minutes, eaten out of combat, one at a time. Each kind stacks to 20 in one of the fifteen
/// supplies places, which live in the inventory block (EwSave.IV_SUPPLIES): an id in the item's id
/// bytes and the count in its level byte.
///
/// Two quick slots hold a kind each. On desktop 9 and 0 use them; in VR they sit on the outer wrist and
/// the other hand's index finger touches one. The page shows what is running, the quick slots, and a
/// card for the picked stack with Use, its quick slot buttons and Sell.
///
/// Nothing here is synced: a consumable changes only its user's own numbers (section 12, Network).
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwSupplies : UdonSharpBehaviour
{
    public EwInventory inventory;
    public EwCombat combat;
    [Tooltip("The postmaster, for a stack that does not fit.")]
    public EwStorage storage;
    public EwTablet tablet;

    [Header("The page")]
    public Image[] placeFrames;
    public Image[] placeBacks;
    public Text[] placeNames;
    public Text[] placeCounts;
    public Text runningText;
    public Image[] quickFrames;
    public Text[] quickNames;
    public Text[] quickCounts;
    public GameObject card;
    public Text cardName;
    public Text cardWords;
    public Text cardHint;
    public Image[] cardButtons;
    public Text shardsText;

    [Header("The quick slots on the display and the wrist")]
    public Text[] hudNames;
    public Text[] hudCounts;
    public Image[] hudFills;
    public Text[] wristNames;
    public Text[] wristCounts;
    public Image[] wristFills;
    [Tooltip("The two round slots on the outer wrist: the other hand's index finger touches one to use it.")]
    public Transform[] wristSpots;

    [HideInInspector] public int slot;           // the character in play, set by the character board

    public const int NONE = 0;
    public const int TONIC = 1;
    public const int SPARK = 2;
    public const int RATION = 3;
    public const int KINDS = 4;

    public const int ButtonUse = 0;
    public const int ButtonQuick1 = 1;
    public const int ButtonQuick2 = 2;
    public const int ButtonSell = 3;
    public const int ButtonGear = 4;
    public const int QuickBase = 100;            // a place's value from this on is a quick slot

    private const string KeyQuick = "ew_pg_quick_";

    private bool started;
    private VRCPlayerApi me;
    private bool inVR;
    private string[] names;
    private string[] words;
    private int[] quick;
    private int picked = -1;
    private int hoverPlace = -1;
    private float sharedReadyAt;
    private float rationUntil;
    private int tonicTicks;
    private float tonicNext;
    private float tonicEach;
    private float[] touchedAt;
    private float refreshAt;

    private void Start()
    {
        Init();
    }

    private void Init()
    {
        if (started) return;
        started = true;
        me = Networking.LocalPlayer;
        inVR = Utilities.IsValid(me) && me.IsUserInVR();
        names = new string[] { "", "Tonic", "Spark cell", "Trail ration" };
        words = new string[]
        {
            "",
            "Restores " + Mathf.RoundToInt(EwTuning.TONIC_HEAL * 100f).ToString() + "% of health over " + Mathf.RoundToInt(EwTuning.TONIC_SECONDS).ToString()
                + " seconds. Shares a " + Mathf.RoundToInt(EwTuning.SUPPLY_COOLDOWN).ToString() + "-second cooldown with the Spark cell.",
            "Adds " + Mathf.RoundToInt(EwTuning.SPARK_SHARE * 100f).ToString() + "% of your class resource at once. Shares the Tonic's cooldown.",
            "Eaten out of combat: " + Mathf.RoundToInt(EwTuning.RATION_POWER * 100f).ToString() + "% more Power for " + Mathf.RoundToInt(EwTuning.RATION_MINUTES).ToString()
                + " minutes. One ration at a time; eating another starts its time again."
        };
        quick = new int[] { TONIC, SPARK };
        touchedAt = new float[] { -10f, -10f };
    }

    public override void OnPlayerRestored(VRCPlayerApi player)
    {
        if (!Utilities.IsValid(player) || !player.isLocal) return;
        Init();
        LoadQuick(player);
    }

    /// <summary>The character board picked another character: its quick slots come back.</summary>
    public void _LoadSlot()
    {
        Init();
        rationUntil = 0f;
        tonicTicks = 0;
        if (combat != null) combat._SetPowerBoost(1f);
        if (Utilities.IsValid(me)) LoadQuick(me);
    }

    private void LoadQuick(VRCPlayerApi player)
    {
        for (int i = 0; i < 2; i++)
        {
            int k;
            if (PlayerData.TryGetInt(player, SlotKey(KeyQuick) + i.ToString(), out k) && k >= 0 && k < KINDS) quick[i] = k;
            else quick[i] = i == 0 ? TONIC : SPARK;
        }
    }

    private string SlotKey(string key)
    {
        return slot == 0 ? key : key.Replace("ew_pg_", "ew_pg" + slot.ToString() + "_");
    }

    // =====================================================================================
    // the fifteen places
    // =====================================================================================

    private int At(int place)
    {
        return EwSave.IV_SUPPLIES + place * EwSave.ITEM_SIZE;
    }

    public int _KindAt(int place)
    {
        if (inventory == null || place < 0 || place >= EwSave.SUPPLY_PLACES) return NONE;
        byte[] b = inventory._Block();
        int k = EwBytes.GetU16(b, At(place));
        return k > 0 && k < KINDS && EwBytes.GetU8(b, At(place) + EwSave.IT_LEVEL) > 0 ? k : NONE;
    }

    public int _CountAt(int place)
    {
        if (_KindAt(place) == NONE) return 0;
        return EwBytes.GetU8(inventory._Block(), At(place) + EwSave.IT_LEVEL);
    }

    public string _Name(int kind)
    {
        Init();
        return kind > 0 && kind < KINDS ? names[kind] : "";
    }

    public string _Words(int kind)
    {
        Init();
        return kind > 0 && kind < KINDS ? words[kind] : "";
    }

    /// <summary>What a vendor asks for one.</summary>
    public int _Price(int kind)
    {
        if (kind == TONIC) return Mathf.RoundToInt(EwTuning.TONIC_PRICE);
        if (kind == SPARK) return Mathf.RoundToInt(EwTuning.SPARK_PRICE);
        if (kind == RATION) return Mathf.RoundToInt(EwTuning.RATION_PRICE);
        return 0;
    }

    /// <summary>What one sells back for.</summary>
    public int _SellPrice(int kind)
    {
        return Mathf.Max(1, Mathf.RoundToInt(_Price(kind) * EwTuning.SUPPLY_SELL_SHARE));
    }

    /// <summary>How many of a kind are carried, across every stack.</summary>
    public int _Have(int kind)
    {
        int n = 0;
        for (int p = 0; p < EwSave.SUPPLY_PLACES; p++)
        {
            if (_KindAt(p) == kind) n += _CountAt(p);
        }
        return n;
    }

    /// <summary>How many of a kind would fit: room in its stacks and in empty places.</summary>
    public int _Room(int kind)
    {
        int stack = Mathf.RoundToInt(EwTuning.SUPPLY_STACK);
        int n = 0;
        for (int p = 0; p < EwSave.SUPPLY_PLACES; p++)
        {
            int k = _KindAt(p);
            if (k == NONE) n += stack;
            else if (k == kind) n += stack - _CountAt(p);
        }
        return n;
    }

    /// <summary>
    /// Adds consumables: first to stacks of their kind, then to empty places. What does not fit goes
    /// to the postmaster when send is on. Returns how many did not fit.
    /// </summary>
    public int _Add(int kind, int count, bool send)
    {
        Init();
        if (inventory == null || kind <= NONE || kind >= KINDS || count <= 0) return 0;
        byte[] b = inventory._Block();
        int stack = Mathf.RoundToInt(EwTuning.SUPPLY_STACK);
        for (int pass = 0; pass < 2 && count > 0; pass++)
        {
            for (int p = 0; p < EwSave.SUPPLY_PLACES && count > 0; p++)
            {
                int k = _KindAt(p);
                if (pass == 0 && k != kind) continue;
                if (pass == 1 && k != NONE) continue;
                int has = k == NONE ? 0 : _CountAt(p);
                int put = Mathf.Min(stack - has, count);
                if (put <= 0) continue;
                EwBytes.Clear(b, At(p), EwSave.ITEM_SIZE);
                EwBytes.PutU16(b, At(p), kind);
                EwBytes.PutU8(b, At(p) + EwSave.IT_LEVEL, has + put);
                count -= put;
            }
        }
        if (count > 0 && send && storage != null)
        {
            storage._PostSupply(kind, count);
            count = 0;
        }
        inventory._Touched();
        Show();
        return count;
    }

    /// <summary>Takes one of a kind from its last stack. False when none is carried.</summary>
    private bool TakeOne(int kind)
    {
        byte[] b = inventory._Block();
        for (int p = EwSave.SUPPLY_PLACES - 1; p >= 0; p--)
        {
            if (_KindAt(p) != kind) continue;
            int left = _CountAt(p) - 1;
            if (left <= 0) EwBytes.Clear(b, At(p), EwSave.ITEM_SIZE);
            else EwBytes.PutU8(b, At(p) + EwSave.IT_LEVEL, left);
            inventory._Touched();
            return true;
        }
        return false;
    }

    /// <summary>Takes a whole stack out of a place, for the bank: returns its count. Read its kind with _KindAt first.</summary>
    public int _TakeStack(int place)
    {
        int n = _CountAt(place);
        if (n <= 0) return 0;
        EwBytes.Clear(inventory._Block(), At(place), EwSave.ITEM_SIZE);
        inventory._Touched();
        Show();
        return n;
    }

    /// <summary>Sells a whole stack for Shards.</summary>
    public void _SellPlace(int place)
    {
        int kind = _KindAt(place);
        if (kind == NONE) return;
        int n = _CountAt(place);
        int gained = n * _SellPrice(kind);
        if (storage != null) storage._SoldSupply(kind, n);
        EwBytes.Clear(inventory._Block(), At(place), EwSave.ITEM_SIZE);
        inventory._AddShards(gained);
        if (combat != null) combat._Say("Sold " + n.ToString() + " " + names[kind] + " for " + gained.ToString() + " Shards");
        if (picked == place) picked = -1;
        Show();
    }

    // =====================================================================================
    // using them
    // =====================================================================================

    public void _UseQuick(int i)
    {
        Init();
        if (i < 0 || i > 1) return;
        _Use(quick[i]);
    }

    /// <summary>Uses one of a kind, if one is carried and its rule allows it now.</summary>
    public void _Use(int kind)
    {
        Init();
        if (combat == null || inventory == null || kind <= NONE || kind >= KINDS) return;
        float now = Time.time;
        if (_Have(kind) <= 0)
        {
            combat._Say("No " + names[kind] + " left");
            return;
        }
        if (kind == TONIC || kind == SPARK)
        {
            if (now < sharedReadyAt)
            {
                combat._Say(names[kind] + " is ready in " + Mathf.CeilToInt(sharedReadyAt - now).ToString() + " s");
                return;
            }
            sharedReadyAt = now + EwTuning.SUPPLY_COOLDOWN;
            if (kind == TONIC)
            {
                // five ticks a second apart, so the heal comes over the five seconds
                tonicTicks = Mathf.Max(1, Mathf.RoundToInt(EwTuning.TONIC_SECONDS));
                tonicEach = combat.maxHealth * EwTuning.TONIC_HEAL / tonicTicks;
                tonicNext = now;
            }
            else combat._AddResourceShare(EwTuning.SPARK_SHARE);
        }
        else if (kind == RATION)
        {
            if (combat._InFight())
            {
                combat._Say("A ration is eaten out of combat");
                return;
            }
            rationUntil = now + EwTuning.RATION_MINUTES * 60f;
            combat._SetPowerBoost(1f + EwTuning.RATION_POWER);
        }
        TakeOne(kind);
        combat._Say("Used a " + names[kind]);
        Show();
    }

    private void Update()
    {
        if (!started || combat == null) return;
        float now = Time.time;
        if (tonicTicks > 0 && now >= tonicNext)
        {
            tonicTicks--;
            tonicNext = now + 1f;
            combat._Restore(tonicEach);
        }
        if (rationUntil > 0f && now >= rationUntil)
        {
            rationUntil = 0f;
            combat._SetPowerBoost(1f);
            combat._Say("The Trail ration has worn off");
        }
        // desktop: 9 and 0 are the two quick slots, beside the action bar's 1 to 8
        if (!inVR && !combat.uiOpen)
        {
            if (Input.GetKeyDown(KeyCode.Alpha9)) _UseQuick(0);
            if (Input.GetKeyDown(KeyCode.Alpha0)) _UseQuick(1);
        }
        if (inVR) TouchWrist(now);
        if (now >= refreshAt)
        {
            refreshAt = now + 0.25f;
            ShowQuick();
            if (tablet != null && tablet._ShowingPage(EwTablet.PageSupplies)) ShowRunning();
        }
    }

    /// <summary>VR: the main hand's index finger touching one of the wrist's two slots uses it, once a second at most.</summary>
    private void TouchWrist(float now)
    {
        if (wristSpots == null || !Utilities.IsValid(me)) return;
        bool rightMain = combat._MainArmIsRight();
        Vector3 tip = me.GetBonePosition(rightMain ? HumanBodyBones.RightIndexDistal : HumanBodyBones.LeftIndexDistal);
        if (tip == Vector3.zero) return;
        float reach = 0.035f * Mathf.Clamp(me.GetAvatarEyeHeightAsMeters() / 1.6f, 0.3f, 3f);
        for (int i = 0; i < wristSpots.Length && i < 2; i++)
        {
            Transform s = wristSpots[i];
            if (s == null || !s.gameObject.activeInHierarchy) continue;
            if ((s.position - tip).sqrMagnitude > reach * reach) continue;
            if (now - touchedAt[i] < 1f) continue;
            touchedAt[i] = now;
            _UseQuick(i);
        }
    }

    // =====================================================================================
    // the page
    // =====================================================================================

    public void _Show()
    {
        Show();
    }

    public void _Hover(int kind, int value)
    {
        hoverPlace = kind == EwTablet.KindSupply ? value : -1;
        ShowCard();
    }

    public void _Click(int kind, int value)
    {
        Init();
        if (kind == EwTablet.KindSupply)
        {
            if (value >= QuickBase)
            {
                // a click on a quick slot with a stack picked puts that kind there
                int q = value - QuickBase;
                if (picked >= 0 && _KindAt(picked) != NONE) SetQuick(q, _KindAt(picked));
                else _UseQuick(q);
            }
            else picked = _KindAt(value) != NONE ? value : -1;
            Show();
            return;
        }
        if (kind != EwTablet.KindSupplyButton) return;
        if (value == ButtonGear)
        {
            if (tablet != null) tablet._OpenPage(EwTablet.PageInventory);
            return;
        }
        if (picked < 0 || _KindAt(picked) == NONE) return;
        if (value == ButtonUse) _Use(_KindAt(picked));
        else if (value == ButtonQuick1) SetQuick(0, _KindAt(picked));
        else if (value == ButtonQuick2) SetQuick(1, _KindAt(picked));
        else if (value == ButtonSell) _SellPlace(picked);
        Show();
    }

    private void SetQuick(int q, int kind)
    {
        quick[q] = kind;
        PlayerData.SetInt(SlotKey(KeyQuick) + q.ToString(), kind);
        if (combat != null) combat._Say(names[kind] + " is in quick slot " + (q + 1).ToString());
    }

    private void Show()
    {
        if (placeFrames == null || inventory == null) return;
        Init();
        for (int p = 0; p < placeFrames.Length && p < EwSave.SUPPLY_PLACES; p++)
        {
            int k = _KindAt(p);
            if (placeNames != null && p < placeNames.Length && placeNames[p] != null) placeNames[p].text = k == NONE ? "" : names[k];
            if (placeCounts != null && p < placeCounts.Length && placeCounts[p] != null) placeCounts[p].text = k == NONE ? "" : _CountAt(p).ToString();
            if (placeFrames[p] != null) placeFrames[p].color = p == picked ? new Color(0.957f, 0.925f, 0.863f, 1f) : (k == NONE ? new Color(0.271f, 0.243f, 0.302f, 1f) : KindColour(k));
        }
        if (shardsText != null) shardsText.text = inventory._Shards().ToString() + " SHARDS";
        ShowQuick();
        ShowRunning();
        ShowCard();
    }

    private Color KindColour(int kind)
    {
        if (kind == TONIC) return new Color(0.31f, 0.816f, 0.416f, 1f);
        if (kind == SPARK) return new Color(1f, 0.77f, 0.18f, 1f);
        return new Color(0.957f, 0.925f, 0.863f, 1f);
    }

    private void ShowQuick()
    {
        float now = Time.time;
        for (int q = 0; q < 2; q++)
        {
            int k = quick[q];
            string n = k == NONE ? "EMPTY" : names[k].ToUpper();
            string c = k == NONE ? "" : _Have(k).ToString();
            float wait = (k == TONIC || k == SPARK) && now < sharedReadyAt ? (sharedReadyAt - now) / EwTuning.SUPPLY_COOLDOWN : 0f;
            if (quickNames != null && q < quickNames.Length && quickNames[q] != null) quickNames[q].text = n;
            if (quickCounts != null && q < quickCounts.Length && quickCounts[q] != null) quickCounts[q].text = c;
            if (hudNames != null && q < hudNames.Length && hudNames[q] != null) hudNames[q].text = n;
            if (hudCounts != null && q < hudCounts.Length && hudCounts[q] != null) hudCounts[q].text = c;
            if (hudFills != null && q < hudFills.Length && hudFills[q] != null) hudFills[q].fillAmount = wait;
            if (wristNames != null && q < wristNames.Length && wristNames[q] != null) wristNames[q].text = n;
            if (wristCounts != null && q < wristCounts.Length && wristCounts[q] != null) wristCounts[q].text = c;
            if (wristFills != null && q < wristFills.Length && wristFills[q] != null) wristFills[q].fillAmount = wait;
        }
    }

    private void ShowRunning()
    {
        if (runningText == null) return;
        float now = Time.time;
        string s = "";
        if (rationUntil > now)
        {
            int left = Mathf.CeilToInt(rationUntil - now);
            s += "TRAIL RATION   " + (left / 60).ToString() + ":" + (left % 60).ToString("00") + " left, " + Mathf.RoundToInt(EwTuning.RATION_POWER * 100f).ToString() + "% more Power\n";
        }
        if (tonicTicks > 0) s += "TONIC   restoring health, " + tonicTicks.ToString() + " s\n";
        if (now < sharedReadyAt) s += "TONIC AND SPARK CELL   ready in " + Mathf.CeilToInt(sharedReadyAt - now).ToString() + " s\n";
        runningText.text = s.Length == 0 ? "Nothing is running." : s;
    }

    private void ShowCard()
    {
        if (card == null) return;
        int place = hoverPlace >= 0 && hoverPlace < QuickBase ? hoverPlace : picked;
        int k = hoverPlace >= QuickBase ? quick[hoverPlace - QuickBase] : _KindAt(place);
        card.SetActive(k != NONE);
        if (k == NONE) return;
        if (cardName != null) cardName.text = names[k].ToUpper();
        if (cardWords != null)
        {
            string cd = k == RATION ? "Out of combat only" : "Cooldown " + Mathf.RoundToInt(EwTuning.SUPPLY_COOLDOWN).ToString() + " s, shared";
            cardWords.text = words[k] + "\n\n" + cd + "\nCarried: " + _Have(k).ToString() + "   Sells for " + _SellPrice(k).ToString() + " Shards each";
        }
        if (cardHint != null) cardHint.text = picked >= 0 ? "USE, put it in a quick slot, or SELL the stack" : "Click a stack to pick it";
    }
}
