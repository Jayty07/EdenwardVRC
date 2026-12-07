using UdonSharp;
using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using VRC.Udon;

/// <summary>
/// The part of Edenward > Build proving ground that makes the menus of code drop 45: the Supplies page
/// with its quick slots, the vendor, bank and postmaster with their posts in the world, the Quests page
/// with the quest giver, the task board and the supply crates, the Map page, and the character board
/// with its kiosks. It also draws the display's quick slots and quest tracker as two more parts for edit
/// mode, and wires every script together.
/// </summary>
public static partial class EwProvingGroundBuilder
{
    /// <summary>Everything the menus' scripts need from what the builder draws, gathered as it goes.</summary>
    private class MenuParts
    {
        // Supplies
        public Image[] supplyFrames = new Image[EwSave.SUPPLY_PLACES], supplyBacks = new Image[EwSave.SUPPLY_PLACES];
        public Text[] supplyNames = new Text[EwSave.SUPPLY_PLACES], supplyCounts = new Text[EwSave.SUPPLY_PLACES];
        public Text running, supplyCardName, supplyCardWords, supplyCardHint, supplyShards;
        public Image[] quickFrames = new Image[2], supplyButtons = new Image[5];
        public Text[] quickNames = new Text[2], quickCounts = new Text[2];
        public GameObject supplyCard;
        // the display and the wrist
        public Text[] hudNames, hudCounts, wristNames, wristCounts;
        public Image[] hudFills, wristFills;
        public Transform[] wristSpots;
        public Text hudTracker, wristTracker;
        // Vendor
        public Image[] vendorTabFrames = new Image[3], rowFrames = new Image[10], rowBands = new Image[10];
        public Text[] vendorTabTexts = new Text[3], rowNames = new Text[10], rowLines = new Text[10], rowPrices = new Text[10];
        public Text countText, vendorShards, vendorNote;
        // Bank
        public Image[] bankFrames = new Image[50], bankBands = new Image[50], bankTabFrames = new Image[14];
        public Text[] bankMarks = new Text[50], bankTabTexts = new Text[14];
        public Image[] carriedFrames = new Image[70], carriedBands = new Image[70];
        public Text[] carriedMarks = new Text[70];
        public Text bankLine, bankCount;
        // Postmaster
        public Image[] postFrames = new Image[21], postBands = new Image[21];
        public Text[] postNames = new Text[21], postLines = new Text[21];
        public Text postCount;
        // Quests
        public Image[] questRows = new Image[10], questButtons = new Image[6], barFills = new Image[5];
        public Text[] questNames = new Text[10], questTags = new Text[10], questCounts = new Text[10], questButtonTexts = new Text[6], barTexts = new Text[5];
        public Text detailTitle, detailText, detailPage, detailObjective, detailReward, questEmpty;
        // Map
        public Image[] mapCells, mapTabFrames = new Image[5];
        public Text[] mapTabTexts = new Text[5];
        public GameObject[] mapMarks = new GameObject[EwQuestTable.PLACES];
        public RectTransform playerMark;
        public GameObject provingRoot;
        public Text mapNotBuilt, mapCounts;
        public Vector2 mapCorner;
        // the character board and the kiosks
        public Image[] slotFrames = new Image[3], slotCrests = new Image[3], slotButtons = new Image[12];
        public Text[] slotTitles = new Text[3], slotLines = new Text[3], slotStates = new Text[3], slotButtonTexts = new Text[12];
        public Text sharedText, kioskStep, barText;
        public Image[] cardFrames = new Image[6], cardCrests = new Image[6];
        public Text[] cardTitles = new Text[6], cardWords = new Text[6];
        public Image createFrame;
    }

    private static MenuParts menu;

    private static MenuParts Menu()
    {
        if (menu == null) menu = new MenuParts();
        return menu;
    }

    private const float MapScale = 2.7f;        // pixels a metre on the Map page

    /// <summary>A button: an edged box with centred words, pointed at as kind and value.</summary>
    private static Image MenuButton(string name, Transform parent, Font font, Sprite white, float x, float top, float w, float h, string words, int size,
        TabletParts tp, int kind, int value, out Text text)
    {
        Image inside;
        Image frame = Edged(name, parent, white, x, top, w, h, Ink3, Ink, out inside);
        text = Plain("Text", frame.transform, font, 0f, 0f, w, h + 2f, size, TextAnchor.MiddleCenter, Cream);
        text.text = words;
        Hot(tp, frame, kind, value, true);
        return frame;
    }

    // =====================================================================================
    // the tablet's pages
    // =====================================================================================

    private static void SuppliesPage(Transform page, Font font, Font body, Sprite white, TabletParts tp)
    {
        MenuParts m = Menu();
        Text t;
        Head(page, font, white, 248f, 150f, 640f, "SUPPLIES");
        for (int p = 0; p < EwSave.SUPPLY_PLACES; p++)
        {
            Image frame = Edged("Place" + p, page, white, 248f + (p % 5) * 128f, 196f + (p / 5) * 108f, 120f, 100f, Ink3, Ink, out m.supplyBacks[p]);
            m.supplyFrames[p] = frame;
            Text n = Plain("Name", frame.transform, font, 10f, 8f, 100f, 50f, 16, TextAnchor.UpperLeft, Cream);
            n.horizontalOverflow = HorizontalWrapMode.Wrap;
            m.supplyNames[p] = n;
            m.supplyCounts[p] = Plain("Count", frame.transform, font, 10f, 60f, 100f, 34f, 26, TextAnchor.LowerRight, ChargeGold);
            Hot(tp, frame, EwTablet.KindSupply, p, true);
        }
        Head(page, font, white, 248f, 540f, 640f, "RUNNING");
        m.running = Wrapped("Running", page, body, 248f, 584f, 640f, 96f, 17, TextAnchor.UpperLeft, Cream);
        Head(page, font, white, 248f, 690f, 640f, "QUICK SLOTS");
        for (int q = 0; q < 2; q++)
        {
            Image inside;
            Image frame = Edged("Quick" + q, page, white, 248f + q * 320f, 736f, 300f, 76f, Ink3, Ink, out inside);
            m.quickFrames[q] = frame;
            Plain("Key", frame.transform, font, 12f, 6f, 60f, 20f, 14, TextAnchor.UpperLeft, Mute).text = q == 0 ? "9" : "0";
            m.quickNames[q] = Plain("Name", frame.transform, font, 12f, 30f, 200f, 36f, 22, TextAnchor.UpperLeft, Cream);
            m.quickCounts[q] = Plain("Count", frame.transform, font, 200f, 20f, 88f, 46f, 28, TextAnchor.MiddleRight, ChargeGold);
            Hot(tp, frame, EwTablet.KindSupply, EwSupplies.QuickBase + q, true);
        }
        Wrapped("QuickHelp", page, body, 248f, 824f, 640f, 70f, 15, TextAnchor.UpperLeft, Mute).text =
            "Desktop: 9 and 0 use the quick slots. VR: touch a slot on your outer wrist with the other hand. Pick a stack, then click a quick slot to put that kind there.";
        m.supplyShards = Plain("Shards", page, font, 248f, 900f, 640f, 30f, 24, TextAnchor.UpperLeft, ChargeGold);

        Image cardInside;
        Image card = Edged("Card", page, white, 940f, 150f, 620f, 560f, Ink3, Ink2, out cardInside);
        m.supplyCard = card.gameObject;
        m.supplyCardName = Plain("Name", card.transform, font, 24f, 24f, 572f, 40f, 32, TextAnchor.UpperLeft, Cream);
        m.supplyCardWords = Wrapped("Words", card.transform, body, 24f, 84f, 572f, 360f, 18, TextAnchor.UpperLeft, Cream);
        m.supplyCardHint = Plain("Hint", card.transform, font, 24f, 500f, 572f, 30f, 15, TextAnchor.UpperLeft, Mute);
        string[] words = { "USE", "QUICK 1", "QUICK 2", "SELL" };
        for (int b = 0; b < 4; b++) m.supplyButtons[b] = MenuButton("Button" + b, page, font, white, 940f + b * 156f, 730f, 146f, 52f, words[b], 20, tp, EwTablet.KindSupplyButton, b, out t);
        m.supplyButtons[4] = MenuButton("Gear", page, font, white, 940f, 800f, 300f, 52f, "BACK TO GEAR", 20, tp, EwTablet.KindSupplyButton, EwSupplies.ButtonGear, out t);
    }

    private static void VendorPage(Transform page, Font font, Font body, Sprite white, TabletParts tp)
    {
        MenuParts m = Menu();
        Text t;
        string[] tabs = { "BUY", "SELL", "BUY BACK" };
        for (int i = 0; i < 3; i++)
        {
            m.vendorTabFrames[i] = MenuButton("Tab" + i, page, font, white, 248f + i * 212f, 150f, 200f, 48f, tabs[i], 22, tp, EwTablet.KindStoreButton, i, out t);
            m.vendorTabTexts[i] = t;
        }
        for (int r = 0; r < 10; r++)
        {
            Image inside;
            Image frame = Edged("Row" + r, page, white, 248f, 214f + r * 64f, 1000f, 58f, Ink3, Ink, out inside);
            m.rowFrames[r] = frame;
            m.rowBands[r] = Box("Band", frame.transform, white, 2f, 2f, 8f, 54f, Cream);
            m.rowNames[r] = Plain("Name", frame.transform, font, 22f, 4f, 660f, 26f, 20, TextAnchor.UpperLeft, Cream);
            m.rowLines[r] = Plain("Line", frame.transform, font, 22f, 32f, 660f, 22f, 14, TextAnchor.UpperLeft, Mute);
            m.rowPrices[r] = Plain("Price", frame.transform, font, 690f, 0f, 290f, 58f, 22, TextAnchor.MiddleRight, ChargeGold);
            Hot(tp, frame, EwTablet.KindStore, EwStorage.RowBase + r, true);
        }
        m.countText = Plain("Count", page, font, 1280f, 150f, 280f, 40f, 26, TextAnchor.UpperLeft, Cream);
        MenuButton("Less", page, font, white, 1280f, 200f, 130f, 52f, "LESS", 20, tp, EwTablet.KindStoreButton, EwStorage.ButtonLess, out t);
        MenuButton("More", page, font, white, 1420f, 200f, 130f, 52f, "MORE", 20, tp, EwTablet.KindStoreButton, EwStorage.ButtonMore, out t);
        MenuButton("Fill", page, font, white, 1280f, 262f, 270f, 52f, "FILL A STACK", 20, tp, EwTablet.KindStoreButton, EwStorage.ButtonFill, out t);
        MenuButton("Prev", page, font, white, 1280f, 344f, 130f, 52f, "PREVIOUS", 18, tp, EwTablet.KindStoreButton, EwStorage.ButtonPrev, out t);
        MenuButton("Next", page, font, white, 1420f, 344f, 130f, 52f, "NEXT", 18, tp, EwTablet.KindStoreButton, EwStorage.ButtonNext, out t);
        m.vendorShards = Plain("Shards", page, font, 1280f, 424f, 280f, 30f, 24, TextAnchor.UpperLeft, ChargeGold);
        m.vendorNote = Wrapped("Note", page, body, 1280f, 470f, 280f, 300f, 16, TextAnchor.UpperLeft, Mute);
    }

    private static void BankPage(Transform page, Font font, Font body, Sprite white, TabletParts tp)
    {
        MenuParts m = Menu();
        Text t;
        for (int i = 0; i < 14; i++)
        {
            m.bankTabFrames[i] = MenuButton("Tab" + i, page, font, white, 248f + i * 47f, 150f, 43f, 40f, (i + 1).ToString(), 16, tp, EwTablet.KindStoreButton, EwStorage.ButtonBankTab + i, out t);
            m.bankTabTexts[i] = t;
        }
        for (int i = 0; i < 50; i++)
        {
            Image inside;
            Image frame = Edged("Place" + i, page, white, 248f + (i % 10) * 66f, 204f + (i / 10) * 66f, 60f, 60f, Ink3, Ink, out inside);
            m.bankFrames[i] = frame;
            m.bankBands[i] = Box("Band", frame.transform, white, 2f, 2f, 56f, 6f, Ink3);
            m.bankMarks[i] = Plain("Mark", frame.transform, font, 0f, 8f, 60f, 50f, 13, TextAnchor.MiddleCenter, Cream);
            Hot(tp, frame, EwTablet.KindStore, EwStorage.BankBase + i, true);
        }
        Head(page, font, white, 960f, 150f, 600f, "CARRIED");
        Plain("TraysWord", page, font, 960f, 190f, 600f, 18f, 13, TextAnchor.UpperLeft, Mute).text = "TRAYS, THEN THE BOX";
        Plain("SuppliesWord", page, font, 960f, 470f, 600f, 18f, 13, TextAnchor.UpperLeft, Mute).text = "SUPPLIES";
        int trays = EwSave.TRAYS * EwSave.TRAY_PLACES + EwSave.BOX_PLACES;
        for (int i = 0; i < 70; i++)
        {
            float x, y;
            if (i < trays)
            {
                x = 960f + (i % 11) * 52f;
                y = 210f + (i / 11) * 52f;
            }
            else
            {
                int s = i - trays;
                x = 960f + (s % 11) * 52f;
                y = 490f + (s / 11) * 52f;
            }
            Image inside;
            Image frame = Edged("Carried" + i, page, white, x, y, 48f, 48f, Ink3, Ink, out inside);
            m.carriedFrames[i] = frame;
            m.carriedBands[i] = Box("Band", frame.transform, white, 2f, 2f, 44f, 5f, Ink3);
            m.carriedMarks[i] = Plain("Mark", frame.transform, font, 0f, 6f, 48f, 40f, 11, TextAnchor.MiddleCenter, Cream);
            Hot(tp, frame, EwTablet.KindStore, EwStorage.CarriedBase + i, true);
        }
        m.bankLine = Wrapped("Line", page, body, 248f, 560f, 660f, 80f, 16, TextAnchor.UpperLeft, Cream);
        m.bankCount = Plain("Count", page, font, 248f, 650f, 1300f, 30f, 22, TextAnchor.UpperLeft, ChargeGold);
        Wrapped("Note", page, body, 248f, 700f, 1300f, 120f, 15, TextAnchor.UpperLeft, Mute).text =
            "The bank belongs to the account: every character sees it. Everything that drops, or comes from a quest or a vendor, is Soulbound, so it stays with the character who put it in. "
            + "Fourteen tabs of fifty places: " + Mathf.RoundToInt(EwTuning.BANK_PLACES).ToString() + " in all, Destiny 2's vault size.";
    }

    private static void PostPage(Transform page, Font font, Font body, Sprite white, TabletParts tp)
    {
        MenuParts m = Menu();
        Text t;
        for (int i = 0; i < 21; i++)
        {
            Image inside;
            Image frame = Edged("Lost" + i, page, white, 248f, 150f + i * 38f, 900f, 34f, Ink3, Ink, out inside);
            m.postFrames[i] = frame;
            m.postBands[i] = Box("Band", frame.transform, white, 2f, 2f, 6f, 30f, Ink3);
            m.postNames[i] = Plain("Name", frame.transform, font, 18f, 0f, 560f, 34f, 17, TextAnchor.MiddleLeft, Cream);
            m.postLines[i] = Plain("Line", frame.transform, font, 580f, 0f, 310f, 34f, 13, TextAnchor.MiddleRight, Mute);
            Hot(tp, frame, EwTablet.KindStore, EwStorage.PostBase + i, true);
        }
        MenuButton("CollectAll", page, font, white, 1200f, 150f, 340f, 60f, "COLLECT ALL", 24, tp, EwTablet.KindStoreButton, EwStorage.ButtonCollectAll, out t);
        m.postCount = Wrapped("Count", page, body, 1200f, 236f, 340f, 140f, 17, TextAnchor.UpperLeft, Cream);
        Wrapped("Note", page, body, 1200f, 400f, 340f, 400f, 15, TextAnchor.UpperLeft, Mute).text =
            "When an item's tray and the overflow box are both full, it waits here instead of being sold, as do consumables and rewards that do not fit. "
            + "Each character has its own. Like Destiny 2's postmaster it holds 21, first in, first out; when it is full the oldest is sold for its Shards.";
    }

    private static void QuestsPage(Transform page, Font font, Font body, Sprite white, TabletParts tp)
    {
        MenuParts m = Menu();
        Text t;
        for (int r = 0; r < 10; r++)
        {
            Image inside;
            Image frame = Edged("Row" + r, page, white, 248f, 150f + r * 56f, 580f, 50f, Ink3, Ink, out inside);
            m.questRows[r] = frame;
            m.questNames[r] = Plain("Name", frame.transform, font, 14f, 4f, 552f, 24f, 19, TextAnchor.UpperLeft, Cream);
            m.questTags[r] = Plain("Tag", frame.transform, font, 14f, 28f, 190f, 18f, 12, TextAnchor.UpperLeft, ChargeGold);
            m.questCounts[r] = Plain("Count", frame.transform, font, 200f, 28f, 370f, 18f, 12, TextAnchor.UpperRight, Mute);
            Hot(tp, frame, EwTablet.KindQuest, r, true);
        }
        m.questEmpty = Wrapped("Empty", page, body, 248f, 160f, 580f, 100f, 18, TextAnchor.UpperLeft, Mute);
        string[] names = { "STORY", "TASKS", "CHALLENGES", "DISCOVERIES", "ZONE EVENTS" };
        for (int i = 0; i < 5; i++)
        {
            float y = 730f + i * 46f;
            m.barTexts[i] = Plain("BarText" + i, page, font, 248f, y, 580f, 20f, 14, TextAnchor.UpperLeft, Cream);
            m.barTexts[i].text = names[i];
            Box("BarTrack" + i, page, white, 248f, y + 22f, 580f, 14f, Ink3);
            m.barFills[i] = Fill(Box("BarFill" + i, page, white, 248f, y + 22f, 580f, 14f, ChargeGold), Image.FillMethod.Horizontal, 0);
        }
        m.detailTitle = Plain("Title", page, font, 870f, 150f, 690f, 40f, 30, TextAnchor.UpperLeft, Cream);
        m.detailPage = Plain("Page", page, font, 870f, 196f, 690f, 20f, 14, TextAnchor.UpperLeft, Mute);
        m.detailText = Wrapped("Text", page, body, 870f, 222f, 690f, 200f, 20, TextAnchor.UpperLeft, Cream);
        m.detailObjective = Wrapped("Objective", page, font, 870f, 440f, 690f, 66f, 20, TextAnchor.UpperLeft, ChargeGold);
        m.detailReward = Wrapped("Reward", page, font, 870f, 520f, 690f, 66f, 17, TextAnchor.UpperLeft, Cream);
        string[] words = { "NEXT PAGE", "SKIP", "TRACK", "ABANDON", "ACCEPT", "DECLINE" };
        for (int b = 0; b < 6; b++)
        {
            float x = b < 4 ? 870f + b * 172f : 870f + (b - 4) * 260f;
            float y = b < 4 ? 610f : 680f;
            float w = b < 4 ? 162f : 250f;
            m.questButtons[b] = MenuButton("Button" + b, page, font, white, x, y, w, 52f, words[b], 19, tp, EwTablet.KindQuestButton, b, out t);
            m.questButtonTexts[b] = t;
        }
        Wrapped("Help", page, body, 870f, 760f, 690f, 120f, 15, TextAnchor.UpperLeft, Mute).text =
            "Story quests are taken from Drillmaster Oro and handed in to her. Tasks come from the task board and complete where you are. A challenge is offered as you walk into its place and runs against a clock once you accept it. Up to ten at once; tracked quests show on the display and, in VR, on your palm.";
    }

    private static void MapPage(Transform page, Font font, Font body, Sprite white, TabletParts tp)
    {
        MenuParts m = Menu();
        Text t;
        for (int i = 0; i < 5; i++)
        {
            m.mapTabFrames[i] = MenuButton("Tab" + i, page, font, white, 248f + i * 210f, 150f, 200f, 44f, "", 17, tp, EwTablet.KindMap, i, out t);
            m.mapTabTexts[i] = t;
        }
        m.mapNotBuilt = Wrapped("NotBuilt", page, body, 248f, 230f, 1000f, 100f, 20, TextAnchor.UpperLeft, Mute);
        RectTransform root = Group("ProvingGround", page, new Vector2(0f, 1f), Vector2.zero, new Vector2(1600f, 1000f));
        m.provingRoot = root.gameObject;
        Vector2 corner = new Vector2(268f, 222f);
        m.mapCorner = corner;
        float w = (EwMapPage.X1 - EwMapPage.X0) * MapScale;
        float h = (EwMapPage.Z1 - EwMapPage.Z0) * MapScale;
        // the wall of mountains round the field, then the cells
        Box("Wall", root, white, corner.x - 14f, corner.y - 14f, w + 28f, h + 28f, new Color(0.38f, 0.33f, 0.3f, 1f));
        int across = Mathf.CeilToInt((EwMapPage.X1 - EwMapPage.X0) / EwTuning.MAP_CELL);
        int down = Mathf.CeilToInt((EwMapPage.Z1 - EwMapPage.Z0) / EwTuning.MAP_CELL);
        m.mapCells = new Image[across * down];
        float cell = EwTuning.MAP_CELL * MapScale;
        for (int cz = 0; cz < down; cz++)
        {
            for (int cx = 0; cx < across; cx++)
            {
                float top = corner.y + h - (cz + 1) * cell;
                float ch = cell;
                if (top < corner.y)
                {
                    ch -= corner.y - top;
                    top = corner.y;
                }
                m.mapCells[cz * across + cx] = Box("Cell" + cx + "_" + cz, root, white, corner.x + cx * cell, top, cell - 1f, ch - 1f, InkDeep);
            }
        }
        // marks: stations gold, the giver and the board green, gates violet, discoveries cream
        float[] px = EwQuestTable.PlaceX();
        float[] pz = EwQuestTable.PlaceZ();
        int[] kind = EwQuestTable.PlaceKind();
        string[] pname = EwQuestTable.PlaceName();
        for (int p = 0; p < EwQuestTable.PLACES; p++)
        {
            if (kind[p] == EwQuestTable.PK_CRATE) continue;
            if (EwQuestTable.PlaceZone()[p] != 0) continue;       // the starting battlefield is not on the proving ground's map
            Color c = kind[p] == EwQuestTable.PK_STATION ? ChargeGold : (kind[p] == EwQuestTable.PK_GATE ? new Color(0.62f, 0.45f, 0.95f, 1f)
                : (kind[p] == EwQuestTable.PK_PLACE ? Cream : HealthGreen));
            float x = corner.x + (px[p] - EwMapPage.X0) * MapScale;
            float y = corner.y + (EwMapPage.Z1 - pz[p]) * MapScale;
            RectTransform mark = Group("Mark_" + EwQuestTable.PlaceKey()[p], root, new Vector2(0f, 1f), new Vector2(x, -y), new Vector2(10f, 10f));
            Image dot = Box("Dot", mark, white, -5f, -5f, 10f, 10f, c);
            if (kind[p] == EwQuestTable.PK_PLACE) dot.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Plain("Name", mark, font, 9f, -6f, 200f, 16f, 11, TextAnchor.UpperLeft, c).text = pname[p].ToUpper();
            m.mapMarks[p] = mark.gameObject;
        }
        Image player = Box("Player", root, white, corner.x, corner.y, 10f, 16f, new Color(0.94f, 0.33f, 0.33f, 1f));
        Repivot(player.rectTransform, new Vector2(0.5f, 0.5f));
        m.playerMark = player.rectTransform;
        // the legend, the counts and travel
        float lx = 560f;
        Head(root, font, white, lx, 222f, 600f, "LEGEND");
        string[] legend = { "YOU", "STATIONS: VENDOR, BANK, POSTMASTER, CHARACTERS", "QUEST GIVER AND TASK BOARD", "RAID GATES", "DISCOVERIES FOUND", "GROUND YOU HAVE WALKED" };
        Color[] colours = { new Color(0.94f, 0.33f, 0.33f, 1f), ChargeGold, HealthGreen, new Color(0.62f, 0.45f, 0.95f, 1f), Cream, new Color(0.36f, 0.42f, 0.33f, 1f) };
        for (int i = 0; i < legend.Length; i++)
        {
            Box("Chip" + i, root, white, lx, 270f + i * 30f, 16f, 16f, colours[i]);
            Plain("Legend" + i, root, font, lx + 26f, 268f + i * 30f, 560f, 20f, 15, TextAnchor.UpperLeft, Cream).text = legend[i];
        }
        m.mapCounts = Wrapped("Counts", root, body, lx, 470f, 600f, 260f, 17, TextAnchor.UpperLeft, Cream);
        Wrapped("Placeholder", root, body, lx, 760f, 600f, 120f, 15, TextAnchor.UpperLeft, Mute).text =
            "The proving ground's field, from the stations at the north end to the raid gates at the end of the Warden yard, drawn to scale. The zones' maps come with the zones.";
    }

    private static void BoardPage(Transform page, Font font, Font body, Sprite white, TabletParts tp)
    {
        MenuParts m = Menu();
        Text t;
        Sprite[] crests = { UiSprite("EwUi_crest_outlaws"), UiSprite("EwUi_crest_ashcloak") };
        string[] words = { "PLAY", "DELETE (HOLD)", "RESTORE", "CREATE" };
        for (int s = 0; s < 3; s++)
        {
            float x = 248f + s * 440f;
            Image inside;
            Image frame = Edged("Slot" + s, page, white, x, 150f, 420f, 600f, Ink3, Ink2, out inside);
            m.slotFrames[s] = frame;
            m.slotCrests[s] = Box("Crest", frame.transform, white, 20f, 20f, 60f, 60f, Color.white);
            m.slotCrests[s].sprite = crests[0];
            m.slotCrests[s].preserveAspect = true;
            m.slotTitles[s] = Wrapped("Title", frame.transform, font, 92f, 22f, 310f, 60f, 22, TextAnchor.UpperLeft, Cream);
            m.slotStates[s] = Plain("State", frame.transform, font, 20f, 94f, 380f, 24f, 16, TextAnchor.UpperLeft, ChargeGold);
            m.slotLines[s] = Wrapped("Lines", frame.transform, body, 20f, 130f, 380f, 320f, 17, TextAnchor.UpperLeft, Cream);
            for (int b = 0; b < 4; b++)
            {
                float bx = b == 1 ? x + 220f : x + 20f;
                float bw = b == 0 || b == 1 ? 180f : 380f;
                m.slotButtons[s * 4 + b] = MenuButton("Button" + b, page, font, white, bx, 150f + 520f, bw, 56f, words[b], 19, tp, EwTablet.KindCharButton, s * 10 + b, out t);
                m.slotButtonTexts[s * 4 + b] = t;
            }
        }
        m.sharedText = Wrapped("Shared", page, body, 248f, 780f, 1300f, 80f, 17, TextAnchor.UpperLeft, Mute);
    }

    private static void KioskPage(Transform page, Font font, Font body, Sprite white, TabletParts tp)
    {
        MenuParts m = Menu();
        Text t;
        m.kioskStep = Plain("Step", page, font, 248f, 150f, 1300f, 40f, 28, TextAnchor.UpperLeft, ChargeGold);
        for (int c = 0; c < 6; c++)
        {
            Image inside;
            Image frame = Edged("Card" + c, page, white, 248f + (c % 3) * 440f, 206f + (c / 3) * 284f, 420f, 268f, Ink3, Ink2, out inside);
            m.cardFrames[c] = frame;
            m.cardCrests[c] = Box("Crest", frame.transform, white, 20f, 20f, 56f, 56f, Color.white);
            m.cardCrests[c].preserveAspect = true;
            m.cardCrests[c].enabled = false;
            m.cardTitles[c] = Plain("Title", frame.transform, font, 90f, 30f, 310f, 40f, 24, TextAnchor.UpperLeft, Cream);
            m.cardWords[c] = Wrapped("Words", frame.transform, body, 20f, 90f, 380f, 168f, 16, TextAnchor.UpperLeft, Cream);
            Hot(tp, frame, EwTablet.KindChar, c, true);
        }
        Box("Bar", page, white, 248f, 790f, 1312f, 70f, InkDeep);
        m.barText = Plain("Choices", page, font, 268f, 790f, 840f, 70f, 22, TextAnchor.MiddleLeft, Cream);
        MenuButton("Back", page, font, white, 1110f, 798f, 120f, 54f, "BACK", 19, tp, EwTablet.KindCharButton, EwCharacters.KioskBack, out t);
        MenuButton("Cancel", page, font, white, 1240f, 798f, 140f, 54f, "CANCEL", 19, tp, EwTablet.KindCharButton, EwCharacters.KioskCancel, out t);
        m.createFrame = MenuButton("Create", page, font, white, 1390f, 798f, 160f, 54f, "CREATE", 21, tp, EwTablet.KindCharButton, EwCharacters.KioskCreate, out t);
        Wrapped("Note", page, body, 248f, 876f, 1312f, 60f, 14, TextAnchor.UpperLeft, Mute).text =
            "In the game the bar offers the gate to the starting battlefield or the skip; in the proving ground CREATE makes the character and plays it at once. The design shows the three Release 1 classes; all six are here.";
    }

    // =====================================================================================
    // the display: quick slots and the quest tracker, two more parts for edit mode
    // =====================================================================================

    private static void MenuHud(RectTransform quickLayer, RectTransform questLayer, Font font, Sprite white)
    {
        MenuParts m = Menu();
        m.hudNames = new Text[2];
        m.hudCounts = new Text[2];
        m.hudFills = new Image[2];
        for (int q = 0; q < 2; q++)
        {
            float x = 1296f + q * 116f;
            Box("QuickEdge" + q, quickLayer, white, x, 836f, 108f, 96f, new Color(0.271f, 0.243f, 0.302f, 1f));
            Box("Quick" + q, quickLayer, white, x + 2f, 838f, 104f, 92f, new Color(0.122f, 0.106f, 0.133f, 0.88f));
            Image wait = Fill(Box("Wait" + q, quickLayer, white, x + 2f, 838f, 104f, 92f, new Color(0f, 0f, 0f, 0.55f)), Image.FillMethod.Vertical, 0);
            wait.fillAmount = 0f;
            m.hudFills[q] = wait;
            Words("Key" + q, quickLayer, font, x + 8f, 840f, 30f, 22f, 16, TextAnchor.UpperLeft, ChargeGold).text = q == 0 ? "9" : "0";
            Text n = Words("Name" + q, quickLayer, font, x + 6f, 862f, 96f, 40f, 15, TextAnchor.UpperCenter, Cream);
            n.horizontalOverflow = HorizontalWrapMode.Wrap;
            m.hudNames[q] = n;
            m.hudCounts[q] = Words("Count" + q, quickLayer, font, x + 6f, 900f, 96f, 28f, 22, TextAnchor.LowerRight, ChargeGold);
        }
        Box("TrackerPanel", questLayer, white, 1584f, 250f, 312f, 170f, new Color(0.122f, 0.106f, 0.133f, 0.7f));
        Words("TrackerHead", questLayer, font, 1598f, 256f, 290f, 22f, 16, TextAnchor.UpperLeft, ChargeGold).text = "QUESTS";
        Text tracker = Words("Tracker", questLayer, font, 1598f, 282f, 290f, 132f, 14, TextAnchor.UpperLeft, Cream);
        tracker.horizontalOverflow = HorizontalWrapMode.Wrap;
        tracker.verticalOverflow = VerticalWrapMode.Truncate;
        tracker.text = "No tracked quests";
        m.hudTracker = tracker;
    }

    // =====================================================================================
    // the world: the stations, the quest giver, the task board and the crates
    // =====================================================================================

    private static void Sign(Transform under, Font font, string words, float y, bool facesNorth)
    {
        GameObject go = new GameObject("Sign", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        go.transform.SetParent(under, false);
        go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(600f, 120f);
        rect.localScale = new Vector3(0.0025f, 0.0025f, 0.0025f);
        rect.localPosition = new Vector3(0f, y, 0f);
        // a canvas reads from behind its forward: one that faces north turns round to be read from the north
        if (facesNorth) rect.localRotation = Quaternion.Euler(0f, 180f, 0f);
        Text text = Words("Words", rect, font, 0f, 0f, 600f, 120f, 56, TextAnchor.MiddleCenter, Cream);
        text.text = words;
    }

    /// <summary>Makes each place's object in the world. Returns them by place, for the quests and the stations' posts.</summary>
    private static GameObject[] BuildStations(Transform root, Font font)
    {
        GameObject holder = new GameObject("Stations");
        holder.transform.SetParent(root, false);
        GameObject[] made = new GameObject[EwQuestTable.PLACES];
        float[] px = EwQuestTable.PlaceX();
        float[] pz = EwQuestTable.PlaceZ();
        int[] kind = EwQuestTable.PlaceKind();
        string[] names = EwQuestTable.PlaceName();
        Material post = Flat("Station_Post", new Color(0.2f, 0.2f, 0.24f));
        Material gold = Unlit("Station_Cap", new Color(1f, 0.77f, 0.18f));
        Material giver = Flat("Station_Giver", new Color(0.36f, 0.62f, 0.4f));
        Material crate = Flat("Station_Crate", new Color(0.55f, 0.42f, 0.26f));
        for (int p = 0; p < EwQuestTable.PLACES; p++)
        {
            int k = kind[p];
            if (EwQuestTable.PlaceZone()[p] != 0) continue;       // the starting battlefield's builder makes its own
            if (k != EwQuestTable.PK_STATION && k != EwQuestTable.PK_GIVER && k != EwQuestTable.PK_BOARD && k != EwQuestTable.PK_CRATE) continue;
            GameObject go = new GameObject("Place_" + EwQuestTable.PlaceKey()[p]);
            go.transform.SetParent(holder.transform, false);
            go.transform.localPosition = new Vector3(px[p], Height(px[p], pz[p]), pz[p]);
            BoxCollider box = go.AddComponent<BoxCollider>();
            if (k == EwQuestTable.PK_STATION)
            {
                box.center = new Vector3(0f, 0.7f, 0f);
                box.size = new Vector3(0.9f, 1.4f, 0.5f);
                GameObject body = Body(PrimitiveType.Cube, "Post", go.transform, post);
                body.transform.localPosition = new Vector3(0f, 0.65f, 0f);
                body.transform.localScale = new Vector3(0.8f, 1.3f, 0.4f);
                GameObject cap = Body(PrimitiveType.Cube, "Cap", go.transform, gold);
                cap.transform.localPosition = new Vector3(0f, 1.32f, 0f);
                cap.transform.localScale = new Vector3(0.84f, 0.04f, 0.44f);
                Sign(go.transform, font, names[p].ToUpper(), 1.75f, true);
            }
            else if (k == EwQuestTable.PK_GIVER)
            {
                box.center = new Vector3(0f, 0.9f, 0f);
                box.size = new Vector3(0.8f, 1.8f, 0.8f);
                GameObject body = Body(PrimitiveType.Capsule, "Body", go.transform, giver);
                body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
                body.transform.localScale = new Vector3(0.6f, 0.9f, 0.6f);
                Sign(go.transform, font, names[p].ToUpper() + "\nQUESTS", 2.2f, false);
            }
            else if (k == EwQuestTable.PK_BOARD)
            {
                box.center = new Vector3(0f, 1f, 0f);
                box.size = new Vector3(1.4f, 1.4f, 0.3f);
                GameObject board = Body(PrimitiveType.Cube, "Board", go.transform, crate);
                board.transform.localPosition = new Vector3(0f, 1.1f, 0f);
                board.transform.localScale = new Vector3(1.3f, 0.9f, 0.08f);
                GameObject leg = Body(PrimitiveType.Cube, "Leg", go.transform, post);
                leg.transform.localPosition = new Vector3(0f, 0.35f, 0f);
                leg.transform.localScale = new Vector3(0.1f, 0.7f, 0.1f);
                Sign(go.transform, font, "TASK BOARD", 1.85f, false);
            }
            else
            {
                box.center = new Vector3(0f, 0.3f, 0f);
                box.size = new Vector3(0.6f, 0.6f, 0.6f);
                GameObject body = Body(PrimitiveType.Cube, "Crate", go.transform, crate);
                body.transform.localPosition = new Vector3(0f, 0.3f, 0f);
                body.transform.localScale = new Vector3(0.6f, 0.6f, 0.6f);
            }
            made[p] = go;
        }
        return made;
    }

    // =====================================================================================
    // wiring
    // =====================================================================================

    private static void WireMenus(Transform root, Font font, TabletParts tp, EwTablet tablet, EwCombat combat, EwInventory inventory, EwEnemies yard, EwEnemies[] deep)
    {
        MenuParts m = Menu();
        EwProgramAssets.Ensure(typeof(EwSupplies));
        EwProgramAssets.Ensure(typeof(EwStorage));
        EwProgramAssets.Ensure(typeof(EwQuests));
        EwProgramAssets.Ensure(typeof(EwQuestPost));
        EwProgramAssets.Ensure(typeof(EwMapPage));
        EwProgramAssets.Ensure(typeof(EwCharacters));
        GameObject holder = new GameObject("Menus");
        holder.transform.SetParent(root, false);
        EwSupplies supplies = holder.AddUdonSharpComponent<EwSupplies>();
        EwStorage storage = holder.AddUdonSharpComponent<EwStorage>();
        EwQuests quests = holder.AddUdonSharpComponent<EwQuests>();
        EwMapPage map = holder.AddUdonSharpComponent<EwMapPage>();
        EwCharacters characters = holder.AddUdonSharpComponent<EwCharacters>();

        supplies.inventory = inventory;
        supplies.combat = combat;
        supplies.storage = storage;
        supplies.tablet = tablet;
        supplies.placeFrames = m.supplyFrames;
        supplies.placeBacks = m.supplyBacks;
        supplies.placeNames = m.supplyNames;
        supplies.placeCounts = m.supplyCounts;
        supplies.runningText = m.running;
        supplies.quickFrames = m.quickFrames;
        supplies.quickNames = m.quickNames;
        supplies.quickCounts = m.quickCounts;
        supplies.card = m.supplyCard;
        supplies.cardName = m.supplyCardName;
        supplies.cardWords = m.supplyCardWords;
        supplies.cardHint = m.supplyCardHint;
        supplies.cardButtons = m.supplyButtons;
        supplies.shardsText = m.supplyShards;
        supplies.hudNames = m.hudNames;
        supplies.hudCounts = m.hudCounts;
        supplies.hudFills = m.hudFills;
        supplies.wristNames = m.wristNames;
        supplies.wristCounts = m.wristCounts;
        supplies.wristFills = m.wristFills;
        supplies.wristSpots = m.wristSpots;

        storage.inventory = inventory;
        storage.supplies = supplies;
        storage.combat = combat;
        storage.tablet = tablet;
        storage.vendorTabFrames = m.vendorTabFrames;
        storage.vendorTabTexts = m.vendorTabTexts;
        storage.rowFrames = m.rowFrames;
        storage.rowBands = m.rowBands;
        storage.rowNames = m.rowNames;
        storage.rowLines = m.rowLines;
        storage.rowPrices = m.rowPrices;
        storage.countText = m.countText;
        storage.vendorShards = m.vendorShards;
        storage.vendorNote = m.vendorNote;
        storage.bankFrames = m.bankFrames;
        storage.bankBands = m.bankBands;
        storage.bankMarks = m.bankMarks;
        storage.bankTabFrames = m.bankTabFrames;
        storage.bankTabTexts = m.bankTabTexts;
        storage.carriedFrames = m.carriedFrames;
        storage.carriedBands = m.carriedBands;
        storage.carriedMarks = m.carriedMarks;
        storage.bankLine = m.bankLine;
        storage.bankCount = m.bankCount;
        storage.postFrames = m.postFrames;
        storage.postBands = m.postBands;
        storage.postNames = m.postNames;
        storage.postLines = m.postLines;
        storage.postCount = m.postCount;

        GameObject[] places = BuildStations(root, font);
        quests.combat = combat;
        quests.inventory = inventory;
        quests.supplies = supplies;
        quests.tablet = tablet;
        quests.placeObjects = places;
        quests.rowFrames = m.questRows;
        quests.rowNames = m.questNames;
        quests.rowTags = m.questTags;
        quests.rowCounts = m.questCounts;
        quests.detailTitle = m.detailTitle;
        quests.detailText = m.detailText;
        quests.detailPage = m.detailPage;
        quests.detailObjective = m.detailObjective;
        quests.detailReward = m.detailReward;
        quests.buttonFrames = m.questButtons;
        quests.buttonTexts = m.questButtonTexts;
        quests.barFills = m.barFills;
        quests.barTexts = m.barTexts;
        quests.emptyText = m.questEmpty;
        quests.hudTracker = m.hudTracker;
        quests.wristTracker = m.wristTracker;

        map.quests = quests;
        map.tablet = tablet;
        map.cells = m.mapCells;
        map.placeMarks = m.mapMarks;
        map.playerMark = m.playerMark;
        map.provingRoot = m.provingRoot;
        map.tabFrames = m.mapTabFrames;
        map.tabTexts = m.mapTabTexts;
        map.notBuilt = m.mapNotBuilt;
        map.countsText = m.mapCounts;
        map.mapCorner = m.mapCorner;
        map.pixelsPerMetre = MapScale;

        characters.combat = combat;
        characters.tablet = tablet;
        characters.inventory = inventory;
        characters.supplies = supplies;
        characters.storage = storage;
        characters.quests = quests;
        characters.map = map;
        characters.crests = new Sprite[] { UiSprite("EwUi_crest_outlaws"), UiSprite("EwUi_crest_ashcloak") };
        characters.slotFrames = m.slotFrames;
        characters.slotCrests = m.slotCrests;
        characters.slotTitles = m.slotTitles;
        characters.slotLines = m.slotLines;
        characters.slotStates = m.slotStates;
        characters.slotButtons = m.slotButtons;
        characters.slotButtonTexts = m.slotButtonTexts;
        characters.sharedText = m.sharedText;
        characters.kioskStep = m.kioskStep;
        characters.cardFrames = m.cardFrames;
        characters.cardCrests = m.cardCrests;
        characters.cardTitles = m.cardTitles;
        characters.cardWords = m.cardWords;
        characters.barText = m.barText;
        characters.createFrame = m.createFrame;

        // the posts: a station opens its page on the tablet, a giver, the board or a crate tells the quests
        string[] keys = EwQuestTable.PlaceKey();
        int[] kind = EwQuestTable.PlaceKind();
        for (int p = 0; p < places.Length; p++)
        {
            if (places[p] == null) continue;
            if (kind[p] == EwQuestTable.PK_STATION)
            {
                EwUiButton opener = places[p].AddUdonSharpComponent<EwUiButton>();
                opener.tablet = tablet;
                opener.kind = EwTablet.KindStation;
                int pageNumber = keys[p] == "vendor" ? EwTablet.PageVendor : keys[p] == "bank" ? EwTablet.PageBank : keys[p] == "postmaster" ? EwTablet.PagePost : EwTablet.PageBoard;
                opener.value = pageNumber;
                opener.useText = "Open the " + EwQuestTable.PlaceName()[p].ToLower();
                EditorUtility.SetDirty(opener);
            }
            else
            {
                EwQuestPost qp = places[p].AddUdonSharpComponent<EwQuestPost>();
                qp.quests = quests;
                qp.place = p;
                qp.useText = kind[p] == EwQuestTable.PK_CRATE ? "Take the supply crate" : "Talk to " + EwQuestTable.PlaceName()[p];
                EditorUtility.SetDirty(qp);
            }
        }

        inventory.storage = storage;
        inventory.supplies = supplies;
        inventory.tablet = tablet;
        combat.quests = quests;
        if (yard != null)
        {
            yard.quests = quests;
            EditorUtility.SetDirty(yard);
        }
        for (int i = 0; deep != null && i < deep.Length; i++)
        {
            deep[i].quests = quests;
            EditorUtility.SetDirty(deep[i]);
        }
        tablet.supplies = supplies;
        tablet.storage = storage;
        tablet.quests = quests;
        tablet.map = map;
        tablet.characters = characters;
        if (tablet.gear != null)
        {
            tablet.gear.tablet = tablet;
            tablet.gear.loadoutFrames = tp.gear.loadoutFrames;
            tablet.gear.loadoutTexts = tp.gear.loadoutTexts;
            tablet.gear.saveFrame = tp.gear.saveFrame;
            tablet.gear.saveText = tp.gear.saveText;
            EditorUtility.SetDirty(tablet.gear);
        }
        EditorUtility.SetDirty(supplies);
        EditorUtility.SetDirty(storage);
        EditorUtility.SetDirty(quests);
        EditorUtility.SetDirty(map);
        EditorUtility.SetDirty(characters);
        EditorUtility.SetDirty(inventory);
        EditorUtility.SetDirty(combat);
        EditorUtility.SetDirty(tablet);
    }
}
