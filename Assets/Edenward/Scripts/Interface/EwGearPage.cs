using UdonSharp;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The tablet's Inventory page (design document, section 12, "Inventory"), after Destiny 2's
/// character screen: the six worn slots around the class, the tray of nine for the slot that is
/// picked, the overflow box, and a card for whatever is pointed at.
///
/// A click on a worn slot opens its tray. A click on a tray item wears it, and what was worn
/// takes its place. The card names the manufacturer first, then what the item gives, its house
/// trait, and a table of Worn, This and Change against what is worn. SELL MODE turns a click
/// into a sale; SELL COMMONS sells every Common at once.
///
/// EwTablet owns the pointer and tells this page what is under it and what was clicked.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwGearPage : UdonSharpBehaviour
{
    public EwInventory inventory;
    public EwCombat combat;

    [Header("The six worn slots")]
    public Image[] slotFrames;
    public Image[] slotBacks;
    public Image[] slotBands;
    public Text[] slotNames;
    public Text[] slotLines;

    [Header("The tray of nine")]
    public Image[] trayFrames;
    public Image[] trayBacks;
    public Image[] trayBands;
    public Text[] trayNames;
    public Text[] trayLines;
    public Text trayTitle;

    [Header("The overflow box of ten")]
    public Image[] boxFrames;
    public Image[] boxBands;
    public Text[] boxMarks;
    public Text boxTitle;

    [Header("The class, the totals and the buttons")]
    public Text className;
    public Text totals;
    public Text houses;
    public Text shards;
    public Image sellFrame;
    public Text sellText;

    [Header("The card")]
    public GameObject card;
    public Image[] cardSwatches;
    public Text cardMaker;
    public Text cardName;
    public Text cardLine;
    public Text cardMotto;
    public Text cardStats;
    public Text cardTrait;
    public Text cardCompare;
    public Text cardHint;

    public const int ButtonSellCommons = 0;
    public const int ButtonSellMode = 1;
    public const int ButtonResetKit = 2;
    public const int ButtonLoadout = 3;          // 3 to 6: the four gear loadouts
    public const int ButtonSaveLoadout = 7;
    public const int ButtonSupplies = 8;

    [Header("Loadouts (design section 12: a row of loadout buttons beside the gear)")]
    public Image[] loadoutFrames;
    public Text[] loadoutTexts;
    public Image saveFrame;
    public Text saveText;
    public EwTablet tablet;

    private bool started;
    private int picked;                    // the worn slot whose tray is open
    private bool sellMode;
    private bool saveMode;                 // SAVE is on: a click on a loadout keeps what is worn under it
    private bool dirty = true;
    private int hoverKind = -1;
    private int hoverValue = -1;
    private Color cream;
    private Color ink;
    private Color ink3;
    private Color mute;
    private string[] slotWords;
    private string[] trayWords;
    private string[] rarityWords;
    private string[] statWords;
    private float[] rarityColours;
    private string[] makerNames;
    private string[] makerMarks;
    private float[] makerColours;

    private void Start()
    {
        Init();
    }

    private void Init()
    {
        if (started) return;
        started = true;
        cream = new Color(0.957f, 0.925f, 0.863f, 1f);
        ink = new Color(0.118f, 0.102f, 0.133f, 1f);
        ink3 = new Color(0.271f, 0.243f, 0.302f, 1f);
        mute = new Color(0.725f, 0.69f, 0.635f, 1f);
        slotWords = EwItem.SlotName();
        trayWords = EwItem.TrayName();
        rarityWords = EwItem.RarityName();
        statWords = EwItem.StatName();
        rarityColours = EwItem.RarityColour();
        makerNames = EwItemTable.MakerName();
        makerMarks = EwItemTable.MakerMark();
        makerColours = EwItemTable.MakerColour();
    }

    /// <summary>From the inventory: something changed, so the tiles are drawn again at the next look.</summary>
    public void _Changed()
    {
        dirty = true;
    }

    // =====================================================================================
    // from the tablet
    // =====================================================================================

    /// <summary>The page is open: four times a second. The tiles are drawn again only when something changed.</summary>
    public void _Show()
    {
        Init();
        if (inventory == null) return;
        if (dirty)
        {
            dirty = false;
            DrawTiles();
            DrawCard();
        }
        DrawTotals();
        DrawLoadouts();
    }

    private void DrawLoadouts()
    {
        if (loadoutFrames == null) return;
        string[] names = EwClassData.Name();
        for (int n = 0; n < loadoutFrames.Length && n < 4; n++)
        {
            int cls = inventory._LoadoutClass(n);
            if (loadoutTexts != null && n < loadoutTexts.Length && loadoutTexts[n] != null)
                loadoutTexts[n].text = (n + 1).ToString() + "  " + (cls < 0 ? "EMPTY" : names[cls].ToUpper());
            if (loadoutFrames[n] != null) loadoutFrames[n].color = saveMode ? new Color(1f, 0.77f, 0.18f, 1f) : new Color(0.271f, 0.243f, 0.302f, 1f);
        }
        if (saveFrame != null) saveFrame.color = saveMode ? new Color(1f, 0.77f, 0.18f, 1f) : new Color(0.271f, 0.243f, 0.302f, 1f);
        if (saveText != null) saveText.text = saveMode ? "CLICK A LOADOUT TO SAVE" : "SAVE";
    }

    public void _Hover(int kind, int value)
    {
        Init();
        if (kind == hoverKind && value == hoverValue) return;
        hoverKind = kind;
        hoverValue = value;
        if (inventory != null) DrawCard();
    }

    public void _Click(int kind, int value)
    {
        Init();
        if (inventory == null) return;
        int tray = EwItem.TrayOfSlot(picked);
        if (kind == EwTablet.KindGearSlot)
        {
            if (value >= 0 && value < EwItem.SLOTS) picked = value;
        }
        else if (kind == EwTablet.KindGearTray)
        {
            if (sellMode) inventory._Sell(tray, value);
            else inventory._Equip(tray, value, picked);
        }
        else if (kind == EwTablet.KindGearBox)
        {
            if (sellMode) inventory._SellBox(value);
            else inventory._FromBox(value);
        }
        else if (kind == EwTablet.KindGearButton)
        {
            if (value == ButtonSellCommons) inventory._SellCommons();
            else if (value == ButtonSellMode) sellMode = !sellMode;
            else if (value == ButtonResetKit) inventory._ResetKit();
            else if (value >= ButtonLoadout && value < ButtonLoadout + 4)
            {
                if (saveMode)
                {
                    inventory._SaveLoadout(value - ButtonLoadout);
                    saveMode = false;
                }
                else inventory._UseLoadout(value - ButtonLoadout);
            }
            else if (value == ButtonSaveLoadout) saveMode = !saveMode;
            else if (value == ButtonSupplies && tablet != null)
            {
                tablet._OpenPage(EwTablet.PageSupplies);
                return;
            }
        }
        dirty = true;
        _Show();
    }

    // =====================================================================================
    // drawing
    // =====================================================================================

    private Color RarityColour(int rarity)
    {
        int r = Mathf.Clamp(rarity, 0, EwItem.RARITIES - 1) * 3;
        return new Color(rarityColours[r], rarityColours[r + 1], rarityColours[r + 2], 1f);
    }

    private Color MakerColour(int maker, int which)
    {
        int c = maker * 9 + which * 3;
        return new Color(makerColours[c], makerColours[c + 1], makerColours[c + 2], 1f);
    }

    /// <summary>The marks that say a rarity without colour: none, one, two or three.</summary>
    private string Notches(int rarity)
    {
        if (rarity == EwItem.FINE) return "I";
        if (rarity == EwItem.RARE) return "II";
        if (rarity >= EwItem.EPIC) return "III";
        return "";
    }

    private void Tile(byte[] block, int at, Image frame, Image back, Image band, Text name, Text line, string empty, bool lit)
    {
        int id = EwSave.ItemId(block, at);
        if (back != null) back.color = lit ? ink3 : ink;
        if (id == 0)
        {
            if (frame != null) frame.color = lit ? cream : ink3;
            if (band != null) band.enabled = false;
            if (name != null)
            {
                name.text = empty;
                name.color = mute;
            }
            if (line != null) line.text = "";
            return;
        }
        int level = EwSave.ItemLevel(block, at);
        int rarity = EwSave.ItemRarity(block, at);
        Color colour = RarityColour(rarity);
        if (frame != null) frame.color = colour;
        if (band != null)
        {
            band.enabled = true;
            band.color = MakerColour(EwItem.Maker(id), 1);
        }
        if (name != null)
        {
            name.text = EwItem.Name(id, level, rarity, EwSave.ItemRoll(block, at)).ToUpper();
            name.color = colour;
        }
        if (line != null)
        {
            string notch = Notches(rarity);
            line.text = makerMarks[EwItem.Maker(id)] + "  " + level.ToString() + (notch.Length > 0 ? "  " + notch : "");
            line.color = inventory._TooHigh(level) ? new Color(1f, 0.6f, 0.2f, 1f) : mute;
        }
    }

    private void DrawTiles()
    {
        byte[] block = inventory._Block();
        for (int slot = 0; slot < EwItem.SLOTS && slot < slotFrames.Length; slot++)
        {
            Tile(block, EwSave.WornAt(slot), slotFrames[slot], slotBacks[slot], slotBands[slot], slotNames[slot], slotLines[slot], "EMPTY", slot == picked);
        }
        int tray = EwItem.TrayOfSlot(picked);
        int held = 0;
        for (int place = 0; place < EwSave.TRAY_PLACES && place < trayFrames.Length; place++)
        {
            int at = EwSave.TrayAt(tray, place);
            if (EwSave.ItemId(block, at) != 0) held++;
            Tile(block, at, trayFrames[place], trayBacks[place], trayBands[place], trayNames[place], trayLines[place], "", false);
        }
        if (trayTitle != null) trayTitle.text = trayWords[tray] + "  " + held.ToString() + " / " + EwSave.TRAY_PLACES.ToString();
        int boxed = 0;
        for (int place = 0; place < EwSave.BOX_PLACES && place < boxFrames.Length; place++)
        {
            int at = EwSave.BoxAt(place);
            int id = EwSave.ItemId(block, at);
            if (id != 0) boxed++;
            if (boxFrames[place] != null) boxFrames[place].color = id != 0 ? RarityColour(EwSave.ItemRarity(block, at)) : ink3;
            if (boxBands[place] != null)
            {
                boxBands[place].enabled = id != 0;
                if (id != 0) boxBands[place].color = MakerColour(EwItem.Maker(id), 1);
            }
            if (boxMarks[place] != null) boxMarks[place].text = id != 0 ? makerMarks[EwItem.Maker(id)] : "";
        }
        if (boxTitle != null) boxTitle.text = "OVERFLOW BOX  " + boxed.ToString() + " / " + EwSave.BOX_PLACES.ToString();
        if (sellFrame != null) sellFrame.color = sellMode ? new Color(1f, 0.769f, 0.18f, 1f) : ink3;
        if (sellText != null) sellText.text = sellMode ? "SELL MODE: ON" : "SELL MODE: OFF";
    }

    private void DrawTotals()
    {
        if (combat == null) return;
        if (className != null) className.text = EwClassData.Name()[Mathf.Clamp(combat.playerClass, 0, EwClassData.Count - 1)] + "  LEVEL " + combat.level.ToString();
        float[] total = inventory._Total();
        if (totals != null)
        {
            totals.text = "WEAPON " + Mathf.RoundToInt(combat.weaponDamage).ToString() + "    POWER " + combat.power.ToString("0.#")
                + "\nHEALTH " + Mathf.RoundToInt(combat.maxHealth).ToString() + "    ARMOR " + Mathf.RoundToInt(combat.armor).ToString() + "    SHIELD " + Mathf.RoundToInt(combat._ShieldMax()).ToString()
                + "\nPRECISION " + combat.precision.ToString("0.#") + "%    TEMPO " + combat.tempo.ToString("0.#") + "%"
                + "\nGUARD " + EwCombatMath.SecondaryPercent(total[EwItem.ST_GUARD], combat.level).ToString("0.#") + "%    FLOW " + combat.flow.ToString("0.#") + "%";
        }
        if (shards != null) shards.text = inventory._Shards().ToString() + " SHARDS";
        if (houses != null)
        {
            string[] traits = EwItemTable.TraitName();
            string words = "";
            for (int m = 0; m < EwItemTable.MAKERS; m++)
            {
                int count = inventory._HouseCount(m);
                if (count <= 0 || m == EwItemTable.FREEHAND) continue;
                if (words.Length > 0) words += "\n";
                words += makerMarks[m] + " x" + count.ToString() + "  " + traits[m].ToUpper() + (inventory._HouseOn(m) ? "  ON" : "");
            }
            houses.text = words.Length > 0 ? words : "NO HOUSE TRAITS: THEY COME WITH FINE GEAR";
        }
    }

    /// <summary>Where the item under the pointer is in the block, or the picked slot's worn item when nothing is pointed at. -1 for none.</summary>
    private int ShownAt()
    {
        if (hoverKind == EwTablet.KindGearSlot && hoverValue >= 0 && hoverValue < EwItem.SLOTS) return EwSave.WornAt(hoverValue);
        if (hoverKind == EwTablet.KindGearTray && hoverValue >= 0 && hoverValue < EwSave.TRAY_PLACES) return EwSave.TrayAt(EwItem.TrayOfSlot(picked), hoverValue);
        if (hoverKind == EwTablet.KindGearBox && hoverValue >= 0 && hoverValue < EwSave.BOX_PLACES) return EwSave.BoxAt(hoverValue);
        return EwSave.WornAt(picked);
    }

    private string Signed(float change)
    {
        string number = Mathf.Abs(change).ToString("0.#");
        if (change > 0.049f) return "<color=#5CD15C>+" + number + "</color>";
        if (change < -0.049f) return "<color=#FF7A5C>-" + number + "</color>";
        return "<color=#B9B0A2>=</color>";
    }

    private void DrawCard()
    {
        if (card == null) return;
        byte[] block = inventory._Block();
        int at = ShownAt();
        int id = at >= 0 ? EwSave.ItemId(block, at) : 0;
        if (id == 0)
        {
            card.SetActive(false);
            return;
        }
        card.SetActive(true);
        int level = EwSave.ItemLevel(block, at);
        int rarity = EwSave.ItemRarity(block, at);
        int roll = EwSave.ItemRoll(block, at);
        int maker = EwItem.Maker(id);
        int kind = EwItem.Kind(id);
        float[] st = EwItem.Stats(id, level, rarity, roll);
        int wearer = combat != null ? combat.level : level;
        if (cardSwatches != null)
        {
            for (int s = 0; s < cardSwatches.Length && s < 3; s++)
            {
                if (cardSwatches[s] != null) cardSwatches[s].color = MakerColour(maker, s);
            }
        }
        if (cardMaker != null) cardMaker.text = makerNames[maker].ToUpper();
        if (cardName != null)
        {
            cardName.text = EwItem.Name(id, level, rarity, roll).ToUpper();
            cardName.color = RarityColour(rarity);
        }
        if (cardLine != null)
        {
            cardLine.text = rarityWords[rarity] + " " + EwItemTable.KindName()[kind] + "    Item level " + level.ToString()
                + (inventory._TooHigh(level) ? "    NEEDS LEVEL " + level.ToString() : "");
        }
        if (cardMotto != null) cardMotto.text = "\"" + EwItemTable.MakerMotto()[maker] + "\"";

        // what it gives
        string gives = "";
        for (int i = 0; i < EwItem.STATS; i++)
        {
            if (st[i] <= 0f) continue;
            if (gives.Length > 0) gives += "\n";
            bool isFixed = i <= EwItem.ST_SHIELD && !(i == EwItem.ST_HEALTH && kind == EwItemTable.KIND_PLATING);
            gives += (isFixed ? "" : "+") + Mathf.RoundToInt(st[i]).ToString() + " " + statWords[i];
            if (i >= EwItem.ST_PRECISION) gives += "  (" + EwCombatMath.SecondaryPercent(st[i], wearer).ToString("0.#") + "%)";
        }
        if (kind > EwItemTable.KIND_MODULE)
        {
            int segments = EwItem.Segments(id, rarity);
            gives += segments > 0
                ? "\n" + segments.ToString() + " segments. Refills all the time. A hit breaks one segment at most."
                : "\nRefills quickly after 4 seconds without damage.";
            int augments = EwItem.Augments(id, level, rarity, roll);
            string[] augmentNames = EwItemTable.AugmentName();
            string[] augmentWords = EwItemTable.AugmentWords();
            for (int k = 0; k < 2; k++)
            {
                int a = (augments >> (k * 4)) & 15;
                if (a < EwItemTable.AUGMENTS) gives += "\n" + augmentNames[a].ToUpper() + ": " + augmentWords[a];
            }
        }
        if (rarity == EwItem.COMMON && kind <= EwItemTable.KIND_MODULE) gives += "\nA Common item has its fixed value and nothing else.";
        if (rarity >= EwItem.EPIC) gives += "\nAn Epic perk comes later.";
        if (cardStats != null) cardStats.text = gives;

        // its house trait
        if (cardTrait != null)
        {
            if (rarity == EwItem.COMMON) cardTrait.text = "";
            else if (maker == EwItemTable.FREEHAND) cardTrait.text = EwItemTable.TraitName()[maker].ToUpper() + "\n" + EwItemTable.TraitWords()[maker];
            else if (maker == EwItemTable.DEEP) cardTrait.text = EwItemTable.TraitName()[maker].ToUpper() + "  (" + inventory._HouseCount(maker).ToString() + " worn)\n" + EwItemTable.TraitWords()[maker] + ".";
            else
            {
                cardTrait.text = EwItemTable.TraitName()[maker].ToUpper() + "  (" + inventory._HouseCount(maker).ToString() + " worn)\n" + EwItemTable.TraitWords()[maker]
                    + ". It grows with each Fine or better item worn from " + makerNames[maker] + ".";
            }
        }

        // Worn, This and Change, against the slot it would go to
        bool worn = at < EwSave.IV_TRAYS;
        string compare = "";
        if (!worn)
        {
            int slot = EwItem.TrayOfKind(kind);
            if (slot == EwItem.TRAY_MODULE) slot = picked == EwItem.SLOT_MODULE_B ? EwItem.SLOT_MODULE_B : EwItem.SLOT_MODULE_A;
            int other = EwSave.WornAt(slot);
            int otherId = EwSave.ItemId(block, other);
            float[] was = EwItem.Stats(otherId, EwSave.ItemLevel(block, other), EwSave.ItemRarity(block, other), EwSave.ItemRoll(block, other));
            compare = "WORN   THIS   CHANGE";
            for (int i = 0; i < EwItem.STATS; i++)
            {
                if (st[i] <= 0f && was[i] <= 0f) continue;
                compare += "\n" + Mathf.RoundToInt(was[i]).ToString() + "   >   " + Mathf.RoundToInt(st[i]).ToString() + "   " + Signed(st[i] - was[i]) + "   " + statWords[i];
            }
            if (EwItem.IsWeapon(id) && combat != null && kind != combat.playerClass) compare += "\nWearing it changes your class to " + EwClassData.Name()[kind] + ".";
        }
        if (cardCompare != null) cardCompare.text = compare;
        if (cardHint != null)
        {
            int price = EwItem.Price(level, rarity);
            if (worn) cardHint.text = "WORN. PICK FROM THE TRAY TO CHANGE IT.";
            else if (sellMode) cardHint.text = "CLICK TO SELL FOR " + price.ToString() + " SHARDS";
            else if (at >= EwSave.IV_BOX) cardHint.text = "CLICK TO MOVE IT TO ITS TRAY.  SELLS FOR " + price.ToString();
            else cardHint.text = "CLICK TO WEAR IT.  SELLS FOR " + price.ToString();
        }
    }
}
