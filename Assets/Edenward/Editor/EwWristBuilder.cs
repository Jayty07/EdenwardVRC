using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The part of Edenward > Build proving ground that makes the VR off-hand display: three small
/// canvases that EwWrist lays on the forearm. Laid out as the design canvas's "VR off-hand
/// display" artboard. Everything on them draws over everything else, so a sleeve or a thick
/// forearm cannot hide it.
/// </summary>
public static partial class EwProvingGroundBuilder
{
    private static RectTransform WristCanvas(string name, Transform parent, float w, float h)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        go.transform.SetParent(parent, false);
        go.layer = BodyLayer;
        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 60;
        go.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(w, h);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.localScale = new Vector3(0.0004f, 0.0004f, 0.0004f);
        return rt;
    }

    private static void OnTopAll(RectTransform canvas, Material onTop)
    {
        foreach (Transform child in canvas.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = BodyLayer;
        if (onTop == null) return;
        foreach (Graphic g in canvas.GetComponentsInChildren<Graphic>(true)) g.material = onTop;
    }

    private static void BuildWrist(Transform root, Font font, Font body, EwCombat combat, EwHud ui)
    {
        EwProgramAssets.Ensure(typeof(EwWrist));
        Sprite white = UiSprite("EwUi_white");
        Sprite lean = UiSprite("EwUi_bar");
        Sprite disc = UiSprite("EwUi_disc");
        Color panel = new Color(0.153f, 0.133f, 0.173f, 0.94f);
        Color shield = ShieldBlue;          // the display's own blue and red, so the wrist reads as the same projection
        Material onTop = OnTop();

        GameObject holder = new GameObject("Wrist");
        holder.transform.SetParent(root, false);

        // inner wrist: the party, and in a raid the grid of twenty beside it
        RectTransform inner = WristCanvas("InnerWrist", holder.transform, 632f, 260f);
        GameObject[] frames = new GameObject[4];
        Image[] crests = new Image[4];
        Text[] names = new Text[4];
        Image[] health = new Image[4];
        Image[] shields = new Image[4];
        EwHealthTicks[] ticks = new EwHealthTicks[4];
        for (int i = 0; i < 4; i++)
        {
            float y = 8f + i * 62f;
            RectTransform frame = Group("Frame" + i, inner, new Vector2(0f, 1f), Vector2.zero, inner.sizeDelta);
            Box("Edge", frame, white, 8f, y, 236f, 56f, Ink);
            Box("Panel", frame, white, 10f, y + 2f, 232f, 52f, panel);
            crests[i] = Box("Crest", frame, UiSprite("EwUi_crest_outlaws"), 16f, y + 12f, 26f, 32f, Color.white);
            crests[i].preserveAspect = true;
            names[i] = Words("Name", frame, font, 50f, y + 4f, 186f, 22f, 17, TextAnchor.MiddleLeft, Cream);
            Box("ShieldTrack", frame, lean, 50f, y + 28f, 186f, 6f, InkDeep);
            shields[i] = Fill(Box("Shield", frame, lean, 50f, y + 28f, 186f, 6f, shield), Image.FillMethod.Horizontal, 0);
            Box("HealthTrack", frame, lean, 50f, y + 37f, 186f, 12f, InkDeep);
            health[i] = Fill(Box("Health", frame, lean, 50f, y + 37f, 186f, 12f, HealthRed), Image.FillMethod.Horizontal, 0);
            ticks[i] = HealthTicks(frame, 50f, y + 37f, 186f, 12f, 12, 2, 2f, 3f);
            frames[i] = frame.gameObject;
        }
        RectTransform raid = Group("Raid", inner, new Vector2(0f, 1f), Vector2.zero, inner.sizeDelta);
        Box("Edge", raid, white, 256f, 0f, 368f, 242f, Ink);
        Box("Panel", raid, white, 258f, 2f, 364f, 238f, panel);
        Image[] cells = new Image[20];
        Image[] edges = new Image[20];
        Text[] numbers = new Text[20];
        for (int c = 0; c < 20; c++)
        {
            float x = 268f + (c % 5) * 70f;
            float y = 9f + (c / 5) * 56f;
            // the top row is your own group
            edges[c] = Box("CellEdge" + c, raid, white, x, y, 64f, 50f, c < 5 ? Cream : Ink);
            Box("CellTrack" + c, raid, white, x + 2f, y + 2f, 60f, 46f, InkDeep);
            cells[c] = Fill(Box("Cell" + c, raid, white, x + 2f, y + 2f, 60f, 46f, HealthGreen), Image.FillMethod.Vertical, 0);
            numbers[c] = Plain("Number" + c, raid, font, x, y + 28f, 64f, 20f, 15, TextAnchor.MiddleCenter, Ink);
        }
        raid.gameObject.SetActive(false);
        OnTopAll(inner, onTop);

        // outer wrist: the two quick slots, touched with the other hand's index finger (code drop 45)
        RectTransform outer = WristCanvas("OuterWrist", holder.transform, 240f, 136f);
        Menu().wristNames = new Text[2];
        Menu().wristCounts = new Text[2];
        Menu().wristFills = new Image[2];
        Menu().wristSpots = new Transform[2];
        for (int q = 0; q < 2; q++)
        {
            float x = 16f + q * 120f;
            Image edge = Box("SlotEdge" + q, outer, disc, x, 8f, 88f, 88f, Cream);
            Box("Slot" + q, outer, disc, x + 3f, 11f, 82f, 82f, Ink2);
            // the cooldown the Tonic and the Spark cell share, drawn as a shade that drains round the slot
            Image wait = Box("Wait" + q, outer, disc, x + 3f, 11f, 82f, 82f, new Color(0f, 0f, 0f, 0.55f));
            wait.type = Image.Type.Filled;
            wait.fillMethod = Image.FillMethod.Radial360;
            wait.fillOrigin = 2;
            wait.fillAmount = 0f;
            Menu().wristFills[q] = wait;
            Text n = Plain("Name" + q, outer, font, x + 4f, 26f, 80f, 40f, 14, TextAnchor.MiddleCenter, Cream);
            n.horizontalOverflow = HorizontalWrapMode.Wrap;
            n.text = q == 0 ? "TONIC" : "SPARK CELL";
            Menu().wristNames[q] = n;
            Text c = Plain("Count" + q, outer, font, x, 62f, 88f, 26f, 20, TextAnchor.MiddleCenter, ChargeGold);
            Menu().wristCounts[q] = c;
            // the point a finger touches: the slot's middle, since a box is placed by its top left corner
            GameObject touch = new GameObject("Touch", typeof(RectTransform));
            RectTransform touchRect = touch.GetComponent<RectTransform>();
            touchRect.SetParent(edge.transform, false);
            touchRect.anchorMin = new Vector2(0.5f, 0.5f);
            touchRect.anchorMax = new Vector2(0.5f, 0.5f);
            touchRect.anchoredPosition = Vector2.zero;
            touchRect.sizeDelta = Vector2.zero;
            Menu().wristSpots[q] = touchRect;
        }
        Plain("Help", outer, font, 0f, 104f, 240f, 24f, 15, TextAnchor.MiddleCenter, Cream).text = "TOUCH A SLOT TO USE IT";
        OnTopAll(outer, onTop);

        // palm up: the quest tracker (code drop 45)
        RectTransform palm = WristCanvas("Palm", holder.transform, 260f, 104f);
        Box("Edge", palm, white, 0f, 0f, 260f, 104f, Ink);
        Box("Panel", palm, white, 2f, 2f, 256f, 100f, panel);
        Text tracker = Plain("Tracker", palm, body, 12f, 8f, 236f, 90f, 13, TextAnchor.UpperLeft, Cream);
        tracker.horizontalOverflow = HorizontalWrapMode.Wrap;
        tracker.verticalOverflow = VerticalWrapMode.Truncate;
        tracker.text = "No tracked quests";
        Menu().wristTracker = tracker;
        OnTopAll(palm, onTop);

        EwWrist wrist = holder.AddUdonSharpComponent<EwWrist>();
        wrist.combat = combat;
        wrist.ui = ui;
        wrist.partyMembers = ui != null ? ui.partyMembers : null;
        wrist.raidMembers = ui != null ? ui.raidMembers : null;
        wrist.crests = new Sprite[] { UiSprite("EwUi_crest_outlaws"), UiSprite("EwUi_crest_ashcloak") };
        wrist.inner = inner;
        wrist.outer = outer;
        wrist.palm = palm;
        wrist.frames = frames;
        wrist.frameCrests = crests;
        wrist.frameNames = names;
        wrist.frameHealth = health;
        wrist.frameShield = shields;
        wrist.frameTicks = ticks;
        wrist.raidRoot = raid.gameObject;
        wrist.cells = cells;
        wrist.cellEdges = edges;
        wrist.cellNumbers = numbers;
        EditorUtility.SetDirty(wrist);
    }
}
