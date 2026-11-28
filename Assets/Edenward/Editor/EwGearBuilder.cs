using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The part of Edenward > Build proving ground that makes the gear: the tablet's Inventory page
/// (the six worn slots, the tray of nine, the overflow box and the item card), the pool of loot
/// beams, and the inventory itself with the proving ground's starting kit.
/// </summary>
public static partial class EwProvingGroundBuilder
{
    /// <summary>What EwGearPage needs from the Inventory page.</summary>
    private class GearParts
    {
        public Image[] slotFrames = new Image[EwItem.SLOTS], slotBacks = new Image[EwItem.SLOTS], slotBands = new Image[EwItem.SLOTS];
        public Text[] slotNames = new Text[EwItem.SLOTS], slotLines = new Text[EwItem.SLOTS];
        public Image[] trayFrames = new Image[EwSave.TRAY_PLACES], trayBacks = new Image[EwSave.TRAY_PLACES], trayBands = new Image[EwSave.TRAY_PLACES];
        public Text[] trayNames = new Text[EwSave.TRAY_PLACES], trayLines = new Text[EwSave.TRAY_PLACES];
        public Image[] boxFrames = new Image[EwSave.BOX_PLACES], boxBands = new Image[EwSave.BOX_PLACES];
        public Text[] boxMarks = new Text[EwSave.BOX_PLACES];
        public Text trayTitle, boxTitle, className, totals, houses, shards, sellText;
        public Image sellFrame;
        public GameObject card;
        public Image[] cardSwatches = new Image[3];
        public Text cardMaker, cardName, cardLine, cardMotto, cardStats, cardTrait, cardCompare, cardHint;
        public Image[] loadoutFrames = new Image[4];
        public Text[] loadoutTexts = new Text[4];
        public Image saveFrame;
        public Text saveText;
    }

    private const int LootBeams = 16;

    /// <summary>One item tile: a frame in the rarity's colour, a band in the manufacturer's, the name and a line under it.</summary>
    private static Image ItemTile(string name, Transform parent, Font font, Sprite white, float x, float top, float w, float h, string label,
        out Image back, out Image band, out Text itemName, out Text line)
    {
        Image frame = Edged(name, parent, white, x, top, w, h, Ink3, Ink, out back);
        band = Box("Band", frame.transform, white, 2f, 2f, 6f, h - 4f, Cream);
        band.enabled = false;
        if (label.Length > 0) Plain("Slot", frame.transform, font, 16f, 6f, w - 24f, 16f, 13, TextAnchor.UpperLeft, Mute).text = label;
        float nameTop = label.Length > 0 ? 24f : 8f;
        itemName = Plain("Name", frame.transform, font, 16f, nameTop, w - 24f, h - nameTop - 26f, 17, TextAnchor.UpperLeft, Cream);
        itemName.horizontalOverflow = HorizontalWrapMode.Wrap;
        itemName.verticalOverflow = VerticalWrapMode.Truncate;
        itemName.resizeTextForBestFit = true;
        itemName.resizeTextMinSize = 11;
        itemName.resizeTextMaxSize = 17;
        itemName.lineSpacing = 0.9f;
        line = Plain("Line", frame.transform, font, 16f, h - 24f, w - 24f, 18f, 14, TextAnchor.UpperLeft, Mute);
        return frame;
    }

    /// <summary>The Inventory page, on the tablet's 1600 by 1000 grid: worn on the left, the tray and box in the middle, the card on the right.</summary>
    private static void GearPage(Transform page, Font font, Font body, Sprite white, TabletParts tp)
    {
        GearParts g = tp.gear;
        const float c0 = 248f;
        const float c1 = 692f;
        const float c2 = 1136f;
        Image inside;

        // ---- worn: the six slots in two columns, as the weapon and the shield lead ----
        Head(page, font, white, c0, 150f, 420f, "WORN");
        g.className = Plain("Class", page, font, c0, 194f, 420f, 30f, 24, TextAnchor.UpperLeft, Cream);
        int[] order = { EwItem.SLOT_WEAPON, EwItem.SLOT_SHIELD, EwItem.SLOT_CORE, EwItem.SLOT_PLATING, EwItem.SLOT_MODULE_A, EwItem.SLOT_MODULE_B };
        string[] slotWords = EwItem.SlotName();
        for (int i = 0; i < order.Length; i++)
        {
            int slot = order[i];
            Image frame = ItemTile("Slot" + slot, page, font, white, c0 + (i % 2) * 216f, 236f + (i / 2) * 104f, 204f, 92f, slotWords[slot],
                out g.slotBacks[slot], out g.slotBands[slot], out g.slotNames[slot], out g.slotLines[slot]);
            g.slotFrames[slot] = frame;
            Hot(tp, frame, EwTablet.KindGearSlot, slot, true);
        }
        // four loadout buttons under the gear, and SAVE, which makes the next click on one keep what is worn (code drop 45)
        for (int n = 0; n < 4; n++)
        {
            g.loadoutFrames[n] = Edged("Loadout" + n, page, white, c0 + n * 82f, 548f, 76f, 44f, Ink3, Ink, out inside);
            g.loadoutTexts[n] = Plain("Text", g.loadoutFrames[n].transform, font, 4f, 0f, 68f, 46f, 12, TextAnchor.MiddleCenter, Cream);
            g.loadoutTexts[n].horizontalOverflow = HorizontalWrapMode.Wrap;
            g.loadoutTexts[n].text = (n + 1).ToString();
            Hot(tp, g.loadoutFrames[n], EwTablet.KindGearButton, EwGearPage.ButtonLoadout + n, true);
        }
        g.saveFrame = Edged("SaveLoadout", page, white, c0 + 328f, 548f, 92f, 44f, Ink3, Ink, out inside);
        g.saveText = Plain("Text", g.saveFrame.transform, font, 4f, 0f, 84f, 46f, 12, TextAnchor.MiddleCenter, Cream);
        g.saveText.horizontalOverflow = HorizontalWrapMode.Wrap;
        g.saveText.text = "SAVE";
        Hot(tp, g.saveFrame, EwTablet.KindGearButton, EwGearPage.ButtonSaveLoadout, true);
        Head(page, font, white, c0, 610f, 420f, "TOTALS");
        g.totals = Plain("Totals", page, font, c0, 654f, 420f, 100f, 18, TextAnchor.UpperLeft, Cream);
        g.totals.lineSpacing = 1.15f;
        g.shards = Plain("Shards", page, font, c0, 762f, 420f, 30f, 24, TextAnchor.UpperLeft, ChargeGold);
        Plain("HousesWord", page, font, c0, 806f, 420f, 18f, 15, TextAnchor.UpperLeft, Mute).text = "HOUSE TRAITS";
        g.houses = Plain("Houses", page, font, c0, 828f, 420f, 130f, 15, TextAnchor.UpperLeft, Cream);
        g.houses.lineSpacing = 1.15f;

        // ---- the tray of the picked slot, three by three ----
        g.trayTitle = Plain("TrayTitle", page, font, c1, 150f, 420f, 30f, 26, TextAnchor.UpperLeft, Cream);
        Box("TrayRule", page, white, c1, 182f, 420f, 2f, Ink3);
        for (int place = 0; place < EwSave.TRAY_PLACES; place++)
        {
            Image frame = ItemTile("Tray" + place, page, font, white, c1 + (place % 3) * 144f, 200f + (place / 3) * 116f, 132f, 104f, "",
                out g.trayBacks[place], out g.trayBands[place], out g.trayNames[place], out g.trayLines[place]);
            g.trayFrames[place] = frame;
            Hot(tp, frame, EwTablet.KindGearTray, place, true);
        }

        // ---- the overflow box: ten small places ----
        g.boxTitle = Plain("BoxTitle", page, font, c1, 560f, 420f, 22f, 18, TextAnchor.UpperLeft, Mute);
        for (int place = 0; place < EwSave.BOX_PLACES; place++)
        {
            Image frame = Edged("Box" + place, page, white, c1 + place * 42f, 590f, 36f, 36f, Ink3, Ink, out inside);
            g.boxFrames[place] = frame;
            g.boxBands[place] = Box("Band", frame.transform, white, 2f, 2f, 4f, 32f, Cream);
            g.boxBands[place].enabled = false;
            g.boxMarks[place] = Plain("Mark", frame.transform, font, 6f, 0f, 30f, 36f, 11, TextAnchor.MiddleCenter, Cream);
            Hot(tp, frame, EwTablet.KindGearBox, place, true);
        }

        // ---- the buttons ----
        Image commons = Edged("SellCommons", page, white, c1, 650f, 204f, 48f, Ink3, Ink, out inside);
        Plain("Text", commons.transform, font, 0f, 0f, 204f, 50f, 20, TextAnchor.MiddleCenter, Cream).text = "SELL COMMONS";
        Hot(tp, commons, EwTablet.KindGearButton, EwGearPage.ButtonSellCommons, true);
        g.sellFrame = Edged("SellMode", page, white, c1 + 216f, 650f, 204f, 48f, Ink3, Ink, out inside);
        g.sellText = Plain("Text", g.sellFrame.transform, font, 0f, 0f, 204f, 50f, 20, TextAnchor.MiddleCenter, Cream);
        g.sellText.text = "SELL MODE: OFF";
        Hot(tp, g.sellFrame, EwTablet.KindGearButton, EwGearPage.ButtonSellMode, true);
        Wrapped("Help", page, body, c1, 716f, 420f, 110f, 15, TextAnchor.UpperLeft, Mute).text =
            "Pick a worn slot to open its tray. Click a tray item to wear it; what you wore takes its place. "
            + "Loot falls as a beam that only you see: walk through it. What does not fit its tray goes to the box, and when the box is full it goes to the postmaster.";
        Image reset = Edged("ResetKit", page, white, c1, 846f, 204f, 40f, Ink3, Ink, out inside);
        Plain("Text", reset.transform, font, 0f, 0f, 204f, 42f, 16, TextAnchor.MiddleCenter, Mute).text = "RESET TEST KIT";
        Hot(tp, reset, EwTablet.KindGearButton, EwGearPage.ButtonResetKit, true);
        Plain("ResetNote", page, font, c1, 890f, 204f, 20f, 13, TextAnchor.MiddleLeft, Mute).text = "PROVING GROUND ONLY";
        Image suppliesButton = Edged("Supplies", page, white, c1 + 216f, 846f, 204f, 40f, Ink3, Ink, out inside);
        Plain("Text", suppliesButton.transform, font, 0f, 0f, 204f, 42f, 17, TextAnchor.MiddleCenter, Cream).text = "SUPPLIES";
        Hot(tp, suppliesButton, EwTablet.KindGearButton, EwGearPage.ButtonSupplies, true);

        // ---- the card ----
        Image cardFrame = Edged("Card", page, white, c2, 150f, 424f, 790f, Ink3, Ink2, out inside);
        g.card = cardFrame.gameObject;
        Transform c = cardFrame.transform;
        for (int s = 0; s < 3; s++) g.cardSwatches[s] = Box("Swatch" + s, c, white, 20f + s * 46f, 20f, 42f, 12f, Cream);
        g.cardMaker = Plain("Maker", c, font, 20f, 40f, 384f, 26f, 20, TextAnchor.UpperLeft, Mute);
        g.cardName = Plain("Name", c, font, 20f, 68f, 384f, 72f, 30, TextAnchor.UpperLeft, Cream);
        g.cardName.horizontalOverflow = HorizontalWrapMode.Wrap;
        g.cardName.resizeTextForBestFit = true;
        g.cardName.resizeTextMinSize = 18;
        g.cardName.resizeTextMaxSize = 30;
        g.cardLine = Wrapped("Line", c, body, 20f, 146f, 384f, 40f, 15, TextAnchor.UpperLeft, Cream);
        g.cardMotto = Wrapped("Motto", c, body, 20f, 188f, 384f, 22f, 15, TextAnchor.UpperLeft, Mute);
        g.cardMotto.fontStyle = FontStyle.Italic;
        Box("Rule0", c, white, 20f, 216f, 384f, 2f, Ink3);
        g.cardStats = Wrapped("Stats", c, body, 20f, 228f, 384f, 210f, 17, TextAnchor.UpperLeft, Cream);
        Box("Rule1", c, white, 20f, 446f, 384f, 2f, Ink3);
        g.cardTrait = Wrapped("Trait", c, body, 20f, 456f, 384f, 96f, 15, TextAnchor.UpperLeft, ChargeGold);
        Box("Rule2", c, white, 20f, 560f, 384f, 2f, Ink3);
        g.cardCompare = Wrapped("Compare", c, body, 20f, 570f, 384f, 176f, 16, TextAnchor.UpperLeft, Cream);
        g.cardCompare.supportRichText = true;
        g.cardHint = Wrapped("Hint", c, font, 20f, 752f, 384f, 30f, 15, TextAnchor.UpperLeft, ChargeGold);
    }

    /// <summary>
    /// The pool of loot beams: each a thin column of light with a label, on the layer no telegraph
    /// paints. A beam is local, so only the player it dropped for ever sees it.
    /// </summary>
    private static void BuildLoot(Transform root, Font font, out Transform[] beams, out MeshRenderer[] columns, out Text[] labels, out Material[] materials)
    {
        GameObject holder = new GameObject("Loot");
        holder.transform.SetParent(root, false);
        beams = new Transform[LootBeams];
        columns = new MeshRenderer[LootBeams];
        labels = new Text[LootBeams];
        float[] colours = EwItem.RarityColour();
        string[] rarities = EwItem.RarityName();
        materials = new Material[EwItem.RARITIES];
        for (int r = 0; r < EwItem.RARITIES; r++) materials[r] = Unlit("EwLoot_" + rarities[r], new Color(colours[r * 3], colours[r * 3 + 1], colours[r * 3 + 2], 1f));
        for (int i = 0; i < LootBeams; i++)
        {
            GameObject beam = new GameObject("Beam" + i);
            beam.transform.SetParent(holder.transform, false);
            GameObject column = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            column.name = "Column";
            Object.DestroyImmediate(column.GetComponent<Collider>());
            column.transform.SetParent(beam.transform, false);
            column.transform.localPosition = new Vector3(0f, 3f, 0f);
            column.transform.localScale = new Vector3(0.1f, 3f, 0.1f);
            column.layer = BodyLayer;
            MeshRenderer renderer = column.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = materials[0];
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            columns[i] = renderer;

            GameObject sign = new GameObject("Label", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            sign.transform.SetParent(beam.transform, false);
            sign.layer = BodyLayer;
            sign.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            sign.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
            RectTransform rect = sign.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(520f, 120f);
            rect.localScale = new Vector3(0.003f, 0.003f, 0.003f);
            rect.localPosition = new Vector3(0f, 1.55f, 0f);
            Text label = Words("Text", rect, font, 0f, 0f, 520f, 120f, 34, TextAnchor.MiddleCenter, Cream);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.gameObject.layer = BodyLayer;
            labels[i] = label;

            beams[i] = beam.transform;
            beam.SetActive(false);
        }
    }

    /// <summary>Adds the inventory and the gear page's script, and ties them to the combat manager, the enemies and the tablet.</summary>
    private static EwInventory WireGear(Transform root, Font font, TabletParts tp, EwCombat combat, EwEnemies yard, EwTablet tablet)
    {
        EwProgramAssets.Ensure(typeof(EwInventory));
        EwProgramAssets.Ensure(typeof(EwGearPage));
        GameObject holder = new GameObject("Inventory");
        holder.transform.SetParent(root, false);
        EwInventory inventory = holder.AddUdonSharpComponent<EwInventory>();
        EwGearPage page = holder.AddUdonSharpComponent<EwGearPage>();
        GearParts g = tp.gear;

        inventory.combat = combat;
        inventory.page = page;
        BuildLoot(root, font, out inventory.beams, out inventory.beamColumns, out inventory.beamLabels, out inventory.rarityMaterials);
        // the test character is level 6 and the yard's bosses drop level 7 and 8, so the proving ground lets anything be worn
        inventory.levelLock = false;
        inventory.starterKit = true;
        inventory.starterLevel = combat.level;

        page.inventory = inventory;
        page.combat = combat;
        page.slotFrames = g.slotFrames;
        page.slotBacks = g.slotBacks;
        page.slotBands = g.slotBands;
        page.slotNames = g.slotNames;
        page.slotLines = g.slotLines;
        page.trayFrames = g.trayFrames;
        page.trayBacks = g.trayBacks;
        page.trayBands = g.trayBands;
        page.trayNames = g.trayNames;
        page.trayLines = g.trayLines;
        page.trayTitle = g.trayTitle;
        page.boxFrames = g.boxFrames;
        page.boxBands = g.boxBands;
        page.boxMarks = g.boxMarks;
        page.boxTitle = g.boxTitle;
        page.className = g.className;
        page.totals = g.totals;
        page.houses = g.houses;
        page.shards = g.shards;
        page.sellFrame = g.sellFrame;
        page.sellText = g.sellText;
        page.card = g.card;
        page.cardSwatches = g.cardSwatches;
        page.cardMaker = g.cardMaker;
        page.cardName = g.cardName;
        page.cardLine = g.cardLine;
        page.cardMotto = g.cardMotto;
        page.cardStats = g.cardStats;
        page.cardTrait = g.cardTrait;
        page.cardCompare = g.cardCompare;
        page.cardHint = g.cardHint;

        if (tablet != null)
        {
            tablet.gear = page;
            EditorUtility.SetDirty(tablet);
        }
        if (yard != null)
        {
            yard.inventory = inventory;
            EditorUtility.SetDirty(yard);
        }
        EditorUtility.SetDirty(inventory);
        EditorUtility.SetDirty(page);
        return inventory;
    }
}
