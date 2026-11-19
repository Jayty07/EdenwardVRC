using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The part of Edenward > Build proving ground that makes each dummy's plate, as on the design
/// canvas's nameplate sheet. A plate says two things: how the dummy treats the player, by colour
/// and the shape of its mark, and how dangerous it is, by how much frame it wears.
///
///   0 minion     a thin bar and no level
///   1 standard   mark, level, name and a plain bar
///   2 elite      a pointed bar with wings and studs, and the level in a diamond; ELITE
///   3 champion   the same with a crown, a second gold line and double wings; CHAMPION
///   4 boss       horns, a crest, a gold frame, hazard stripes, a mark for each phase, the
///                interrupt armor and the health as a percentage
///
/// The frames are pictures drawn by Tools/ui/plate_art.py from the canvas's geometry. The health
/// on them is a white picture of the bar's track that EwDummy tints with the stance colour.
/// </summary>
public static partial class EwProvingGroundBuilder
{
    private static readonly Color CastAmber = new Color(1f, 0.69f, 0.19f, 1f);

    /// <summary>Words with no ink edge, for words on a cream chip.</summary>
    private static Text Bare(string name, Transform parent, Font font, float x, float top, float w, float h, int size, TextAnchor alignment, Color colour)
    {
        Text text = Words(name, parent, font, x, top, w, h, size, alignment, colour);
        Outline edge = text.GetComponent<Outline>();
        if (edge != null) Object.DestroyImmediate(edge);
        return text;
    }

    /// <summary>How wide some words come out, for laying a row out round them.</summary>
    private static float WidthOf(Text text)
    {
        float w = text.preferredWidth;
        if (w <= 1f) w = text.text.Length * text.fontSize * 0.55f;      // a fallback if Unity has not measured it yet
        return w;
    }

    private static void BuildPlate(GameObject go, EwDummy d, Font font)
    {
        Transform old = go.transform.Find("Plate");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        // a raid boss's big bar is on the screen, so over its head it wears a standard plate with a RAID BOSS chip
        bool raidBoss = d.rank >= 5;
        int rank = raidBoss ? 1 : Mathf.Clamp(d.rank, 0, 4);
        bool boss = rank == 4;
        int nameSize = rank == 0 ? 18 : rank == 1 ? 24 : rank == 2 ? 30 : rank == 3 ? 34 : 48;
        float markSize = rank == 0 ? 14f : rank == 1 ? 19f : rank == 2 ? 22f : rank == 3 ? 24f : 30f;
        // metres for each design pixel: the bigger the frame, the smaller the step, so a boss's bar is not 5 m wide
        float metres = rank == 0 ? 0.006f : rank == 1 ? 0.005f : rank == 2 ? 0.0045f : rank == 3 ? 0.0042f : 0.0034f;

        // the bar: its picture's size, and where the health sits on it
        float barW, barH, fillX, fillY, fillW, fillH;
        string art = null;
        if (rank == 0) { barW = 122f; barH = 18f; fillX = 6f; fillY = 5f; fillW = 110f; fillH = 8f; }
        else if (rank == 1) { barW = 232f; barH = 22f; fillX = 6f; fillY = 5f; fillW = 220f; fillH = 12f; }
        else if (rank == 2) { art = "EwPlate_elite"; barW = 404f; barH = 84f; fillX = 70f; fillY = 33f; fillW = 283f; fillH = 18f; }
        else if (rank == 3) { art = "EwPlate_champion"; barW = 484f; barH = 100f; fillX = 70f; fillY = 41f; fillW = 363f; fillH = 18f; }
        else { art = "EwPlate_boss"; barW = 1024f; barH = 140f; fillX = 82f; fillY = 64f; fillW = 860f; fillH = 34f; }

        GameObject plate = new GameObject("Plate", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        plate.transform.SetParent(go.transform, false);
        plate.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        plate.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
        RectTransform rect = plate.GetComponent<RectTransform>();

        // the top row: mark, level, name and rank, centred over the bar
        Sprite white = UiSprite("EwUi_white");
        Sprite lean = UiSprite("EwUi_bar");
        string markArt = d.disposition == EwDummy.Friendly ? "EwUi_mark_friendly" : d.disposition == EwDummy.Neutral ? "EwUi_mark_neutral" : "EwUi_mark_hostile";
        Image mark = Box("Mark", rect, UiSprite(markArt), 0f, 0f, markSize, markSize, HurtRed);
        mark.preserveAspect = true;
        Text name = Words("Name", rect, font, 0f, 0f, 10f, nameSize * 1.2f, nameSize, TextAnchor.MiddleLeft, HurtRed);
        name.text = d.title.ToUpper();
        float nameW = WidthOf(name);
        float tagW = 0f;
        Image levelTag = null;
        if (rank == 1)
        {
            tagW = 14f + d.level.ToString().Length * nameSize * 0.42f;
            levelTag = Box("LevelTag", rect, white, 0f, 0f, tagW, nameSize * 0.7f + 8f, Ink);
            Box("Back", levelTag.transform, white, 2f, 2f, tagW - 4f, nameSize * 0.7f + 4f, Cream);
            d.levelText = Bare("Level", levelTag.transform, font, 0f, 0f, tagW, nameSize * 0.7f + 10f, Mathf.RoundToInt(nameSize * 0.7f), TextAnchor.MiddleCenter, Ink);
        }
        Image rankTag = null;
        float rankW = 0f;
        if (rank == 2 || rank == 3 || raidBoss)
        {
            string word = raidBoss ? "RAID BOSS" : rank == 2 ? "ELITE" : "CHAMPION";
            rankW = 16f + word.Length * 10f;
            rankTag = Box("RankTag", rect, white, 0f, 0f, rankW, 24f, Ink);
            Box("Back", rankTag.transform, white, 2f, 2f, rankW - 4f, 20f, rank == 2 ? Cream : ChargeGold);
            Bare("Word", rankTag.transform, font, 0f, 0f, rankW, 26f, 16, TextAnchor.MiddleCenter, Ink).text = word;
        }
        float rowW = markSize + 8f + (tagW > 0f ? tagW + 8f : 0f) + nameW + (rankW > 0f ? 10f + rankW : 0f);
        float width = Mathf.Max(rowW, barW) + 40f;
        float rowH = nameSize * 1.2f;
        float y = 8f;
        float x = (width - rowW) * 0.5f;
        Place(mark.rectTransform, x, y + (rowH - markSize) * 0.5f);
        x += markSize + 8f;
        if (levelTag != null)
        {
            Place(levelTag.rectTransform, x, y + (rowH - levelTag.rectTransform.sizeDelta.y) * 0.5f);
            x += tagW + 8f;
        }
        name.rectTransform.sizeDelta = new Vector2(nameW + 4f, rowH);
        Place(name.rectTransform, x, y);
        x += nameW + 10f;
        if (rankTag != null) Place(rankTag.rectTransform, x, y + (rowH - 24f) * 0.5f);
        y += rowH + 4f;

        if (boss)
        {
            d.subtitleText = Words("Subtitle", rect, font, 0f, y, width, 24f, 18, TextAnchor.MiddleCenter, Cream);
            d.subtitleText.text = "BOSS, PHASE 1 OF " + d.phases;
            y += 26f;
        }

        // the bar, in its own object so it can be hidden when the dummy has no health
        float barX = (width - barW) * 0.5f;
        GameObject barObject = new GameObject("Bar", typeof(RectTransform));
        RectTransform bar = barObject.GetComponent<RectTransform>();
        bar.SetParent(rect, false);
        bar.anchorMin = new Vector2(0f, 1f);
        bar.anchorMax = new Vector2(0f, 1f);
        bar.pivot = new Vector2(0f, 1f);
        bar.anchoredPosition = new Vector2(barX, -y);
        bar.sizeDelta = new Vector2(barW, barH);
        Sprite fillArt;
        if (art == null)
        {
            Box("Frame", bar, lean, 0f, 0f, barW, barH, Ink);
            Box("Track", bar, lean, fillX, fillY, fillW, fillH, InkDeep);
            fillArt = lean;
        }
        else
        {
            Box("Frame", bar, UiSprite(art), 0f, 0f, barW, barH, Color.white);
            fillArt = UiSprite(art + "_fill");
        }
        d.healthLag = Fill(Box("Lag", bar, fillArt, fillX, fillY, fillW, fillH, Cream), Image.FillMethod.Horizontal, 0);
        d.healthFill = Fill(Box("Health", bar, fillArt, fillX, fillY, fillW, fillH, HurtRed), Image.FillMethod.Horizontal, 0);
        // a friendly dummy stands in for another player, whose bar has a notch every 100 health
        if (d.disposition == EwDummy.Friendly) d.ticks = HealthTicks(bar, fillX, fillY, fillW, fillH, 12, 2, 2f, 3f);
        if (rank == 2 || rank == 3)
        {
            // the level, in the frame's diamond
            float cy = rank == 2 ? 42f : 50f;
            d.levelText = Bare("Level", bar, font, 46f - 24f, cy - 22f, 48f, 46f, 22, TextAnchor.MiddleCenter, Ink);
        }
        if (boss)
        {
            Box("Over", bar, UiSprite("EwPlate_boss_over"), 0f, 0f, barW, barH, Color.white);
            d.crestInner = Box("CrestMiddle", bar, UiSprite("EwUi_pip"), 512f - 11f, 56f - 11f, 22f, 22f, HurtRed);
            // its health as numbers, current and largest, over the bar
            d.healthNumbers = Words("HealthNumbers", bar, font, fillX, fillY + 1f, fillW, fillH, 28, TextAnchor.MiddleCenter, Cream);
        }
        d.healthBar = barObject;
        y += barH + 2f;

        // the cast, and the name of the attack being cast
        float castW = Mathf.Min(barW * 0.6f, 420f);
        d.castTrack = Box("CastTrack", rect, lean, (width - castW) * 0.5f - 3f, y - 3f, castW + 6f, 16f, Ink);
        d.castTrack.enabled = false;
        d.castFill = Fill(Box("Cast", rect, lean, (width - castW) * 0.5f, y, castW, 10f, CastAmber), Image.FillMethod.Horizontal, 0);
        d.castFill.enabled = false;
        d.castName = Words("CastName", rect, font, 0f, y + 12f, width, 22f, 18, TextAnchor.MiddleCenter, CastAmber);
        y += 38f;

        // interrupt armor, and a boss's health as a percentage
        if (d.armorPips > 0 || boss)
        {
            string armorWord = boss ? "INTERRUPT ARMOR" : "ARMOR";
            float pipSize = boss ? 18f : 15f;
            float pipsW = d.armorPips * (pipSize + 8f);
            Text armor = Words("ArmorWord", rect, font, 0f, y, 10f, 24f, 16, TextAnchor.MiddleLeft, Cream);
            armor.text = d.armorPips > 0 ? armorWord : "";
            float armorW = d.armorPips > 0 ? WidthOf(armor) : 0f;
            float percentW = boss ? 80f : 0f;
            float total = armorW + 10f + pipsW + (boss ? 30f + percentW : 0f);
            float ax = (width - total) * 0.5f;
            armor.rectTransform.sizeDelta = new Vector2(armorW + 4f, 24f);
            Place(armor.rectTransform, ax, y);
            ax += armorW + 10f;
            d.pipImages = new Image[d.armorPips];
            for (int i = 0; i < d.armorPips; i++)
            {
                d.pipImages[i] = Box("Pip" + i, rect, UiSprite("EwUi_pip"), ax, y + (24f - pipSize) * 0.5f, pipSize, pipSize, Cream);
                ax += pipSize + 8f;
            }
            if (boss)
            {
                d.percentText = Words("Percent", rect, font, ax + 30f, y - 8f, percentW, 40f, 34, TextAnchor.MiddleLeft, Cream);
            }
            y += boss ? 40f : 30f;
        }

        // the small line of test words at the foot
        d.plate = Words("Words", rect, font, 0f, y, width, 64f, 16, TextAnchor.UpperCenter, Cream);
        d.plate.horizontalOverflow = HorizontalWrapMode.Wrap;
        y += 64f;

        rect.sizeDelta = new Vector2(width, y);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.localScale = new Vector3(metres, metres, metres);
        // the foot of the plate sits just over the dummy's head
        float head = raidBoss ? 5f : boss ? 3.4f : 2.1f;
        rect.localPosition = new Vector3(0f, head, 0f);
        d.plateRoot = rect;
        foreach (Transform child in plate.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = BodyLayer;
        EditorUtility.SetDirty(d);
    }

    /// <summary>
    /// A raid boss's bar for the top of the screen, as on the nameplate sheet: the name, a row with the
    /// mark, a RAID BOSS chip and the phase, the raid frame, then the interrupt armor, the cast and the
    /// health as a percentage. It is drawn 1600 wide and shown at 60%, and edit mode can move and size it.
    /// </summary>
    private static void BuildRaidBar(RectTransform layer, Font font, Sprite white, Sprite lean, HudParts parts)
    {
        RectTransform raid = Group("RaidBar", layer, new Vector2(0f, 1f), new Vector2(480f, -96f), new Vector2(1600f, 410f));
        raid.localScale = new Vector3(0.6f, 0.6f, 1f);
        parts.raidRoot = raid.gameObject;

        parts.raidName = Words("Name", raid, font, 0f, 0f, 1600f, 80f, 64, TextAnchor.MiddleCenter, HurtRed);
        parts.raidName.text = "RAID BOSS";
        // the second row: mark, chip and phase, centred
        Text probe = Words("Phase", raid, font, 0f, 84f, 10f, 32f, 22, TextAnchor.MiddleLeft, Cream);
        probe.text = "PHASE 1 OF 4";
        float phaseW = WidthOf(probe) + 8f;
        float chipW = 140f;
        float rowW = 28f + 10f + chipW + 12f + phaseW;
        float x = (1600f - rowW) * 0.5f;
        parts.raidMark = Box("Mark", raid, UiSprite("EwUi_mark_hostile"), x, 86f, 28f, 28f, HurtRed);
        parts.raidMark.preserveAspect = true;
        x += 38f;
        Image chip = Box("Chip", raid, white, x, 86f, chipW, 28f, Ink);
        Box("Back", chip.transform, white, 2f, 2f, chipW - 4f, 24f, ChargeGold);
        Bare("Word", chip.transform, font, 0f, 0f, chipW, 30f, 18, TextAnchor.MiddleCenter, Ink).text = "RAID BOSS";
        x += chipW + 12f;
        probe.rectTransform.sizeDelta = new Vector2(phaseW, 32f);
        Place(probe.rectTransform, x, 84f);
        parts.raidSubtitle = probe;

        // the raid frame, with the health tinted by how the boss treats the player
        Box("Frame", raid, UiSprite("EwPlate_raid"), 38f, 122f, 1524f, 230f, Color.white);
        Sprite fill = UiSprite("EwPlate_raid_fill");
        parts.raidLag = Fill(Box("Lag", raid, fill, 120f, 234f, 1360f, 48f, Cream), Image.FillMethod.Horizontal, 0);
        parts.raidFill = Fill(Box("Health", raid, fill, 120f, 234f, 1360f, 48f, HurtRed), Image.FillMethod.Horizontal, 0);
        Box("Over", raid, UiSprite("EwPlate_raid_over"), 38f, 122f, 1524f, 230f, Color.white);
        parts.raidCrest = Box("CrestMiddle", raid, UiSprite("EwUi_pip"), 785f, 211f, 30f, 30f, HurtRed);

        // under the bar: interrupt armor at the left, the cast in the middle, the percentage at the right
        Text armor = Words("ArmorWord", raid, font, 0f, 356f, 10f, 30f, 20, TextAnchor.MiddleLeft, Cream);
        armor.text = "INTERRUPT ARMOR";
        float armorW = WidthOf(armor) + 6f;
        float pipsW = 4f * 30f;
        float ax = 470f - armorW - 12f - pipsW;
        armor.rectTransform.sizeDelta = new Vector2(armorW, 30f);
        Place(armor.rectTransform, ax, 356f);
        ax += armorW + 12f;
        for (int i = 0; i < 4; i++)
        {
            parts.raidPips[i] = Box("Pip" + i, raid, UiSprite("EwUi_pip"), ax + i * 30f, 360f, 22f, 22f, Cream);
        }
        parts.raidCastTrack = Box("CastTrack", raid, lean, 497f, 357f, 606f, 20f, Ink);
        parts.raidCastTrack.enabled = false;
        parts.raidCastFill = Fill(Box("Cast", raid, lean, 500f, 360f, 600f, 14f, CastAmber), Image.FillMethod.Horizontal, 0);
        parts.raidCastFill.enabled = false;
        parts.raidCastName = Words("CastName", raid, font, 500f, 378f, 600f, 30f, 22, TextAnchor.MiddleCenter, CastAmber);
        parts.raidCastName.enabled = false;
        parts.raidPercent = Words("Percent", raid, font, 1140f, 348f, 240f, 50f, 44, TextAnchor.MiddleLeft, Cream);
        // current and largest health over the middle of the bar
        parts.raidHealth = Words("HealthNumbers", raid, font, 120f, 236f, 1360f, 48f, 34, TextAnchor.MiddleCenter, Cream);
        raid.gameObject.SetActive(false);
    }

    /// <summary>
    /// The party frames on the left edge, as on the canvas: four frames of crest, name, class line,
    /// shield bar and health bar. Under them, the raid grid: fifteen small cells for the rest of a
    /// raid, coloured by health, shown in a raid encounter.
    /// </summary>
    private static void BuildGroupFrames(RectTransform partyLayer, RectTransform gridLayer, Font font, Sprite white, Sprite lean, HudParts parts)
    {
        RectTransform party = Group("Frames", partyLayer, new Vector2(0f, 1f), Vector2.zero, partyLayer.sizeDelta);
        parts.partyRoot = party.gameObject;
        Color panel = new Color(0.122f, 0.106f, 0.133f, 0.88f);
        Color shield = new Color(0.749f, 0.902f, 1f, 1f);
        for (int i = 0; i < 4; i++)
        {
            float y = 300f + i * 72f;
            RectTransform frame = Group("Frame" + i, party, new Vector2(0f, 1f), Vector2.zero, partyLayer.sizeDelta);
            Box("Edge", frame, white, 28f, y, 292f, 64f, Ink);
            Box("Panel", frame, white, 30f, y + 2f, 288f, 60f, panel);
            parts.partyCrests[i] = Box("Crest", frame, UiSprite("EwUi_crest_outlaws"), 38f, y + 13f, 32f, 38f, Color.white);
            parts.partyCrests[i].preserveAspect = true;
            parts.partyNames[i] = Words("Name", frame, font, 80f, y + 6f, 150f, 26f, 21, TextAnchor.MiddleLeft, Cream);
            parts.partyClasses[i] = Words("Class", frame, font, 190f, y + 9f, 116f, 22f, 15, TextAnchor.MiddleRight, Mute);
            Box("ShieldTrack", frame, lean, 80f, y + 35f, 226f, 7f, InkDeep);
            parts.partyShield[i] = Fill(Box("Shield", frame, lean, 80f, y + 35f, 226f, 7f, shield), Image.FillMethod.Horizontal, 0);
            Box("HealthTrack", frame, lean, 80f, y + 45f, 226f, 12f, InkDeep);
            parts.partyHealth[i] = Fill(Box("Health", frame, lean, 80f, y + 45f, 226f, 12f, HealthGreen), Image.FillMethod.Horizontal, 0);
            parts.partyTicks[i] = HealthTicks(frame, 80f, y + 45f, 226f, 12f, 20, 2, 2f, 3f);
            parts.partyFrames[i] = frame.gameObject;
        }

        RectTransform grid = Group("Grid", gridLayer, new Vector2(0f, 1f), Vector2.zero, gridLayer.sizeDelta);
        parts.raidGridRoot = grid.gameObject;
        Words("Word", grid, font, 28f, 600f, 292f, 20f, 15, TextAnchor.MiddleLeft, Cream).text = "RAID";
        // three across and five down, wide enough for each member's name over their health
        for (int c = 0; c < 15; c++)
        {
            float x = 28f + (c % 3) * 99f;
            float y = 624f + (c / 3) * 30f;
            Box("Edge" + c, grid, white, x, y, 94f, 26f, Ink);
            parts.raidCellTracks[c] = Box("Track" + c, grid, white, x + 2f, y + 2f, 90f, 22f, InkDeep);
            parts.raidCells[c] = Fill(Box("Cell" + c, grid, white, x + 2f, y + 2f, 90f, 22f, HealthGreen), Image.FillMethod.Horizontal, 0);
            Text name = Words("Name" + c, grid, font, x + 6f, y + 2f, 84f, 24f, 15, TextAnchor.MiddleLeft, Cream);
            name.horizontalOverflow = HorizontalWrapMode.Wrap;
            name.verticalOverflow = VerticalWrapMode.Truncate;
            parts.raidCellNames[c] = name;
        }
        grid.gameObject.SetActive(false);
    }

    /// <summary>Moves a part placed by its top left corner to a new top left corner.</summary>
    private static void Place(RectTransform rt, float x, float top)
    {
        rt.anchoredPosition = new Vector2(x, -top);
    }

    /// <summary>
    /// Notches over a health bar's fill: a small one every 100 health across the top of the bar and a
    /// large one every 1000 down its whole height. EwHealthTicks places them in play.
    /// </summary>
    private static EwHealthTicks HealthTicks(Transform parent, float x, float top, float w, float h, int smallCount, int largeCount, float smallW, float largeW)
    {
        EwProgramAssets.Ensure(typeof(EwHealthTicks));
        Sprite white = UiSprite("EwUi_white");
        GameObject go = new GameObject("Ticks", typeof(RectTransform));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -top);
        rt.sizeDelta = new Vector2(w, h);
        Image[] small = new Image[smallCount];
        Image[] large = new Image[largeCount];
        Color soft = new Color(0.122f, 0.106f, 0.133f, 0.6f);
        Color hard = new Color(0.122f, 0.106f, 0.133f, 0.9f);
        for (int i = 0; i < smallCount; i++)
        {
            small[i] = Box("Small" + i, rt, white, 0f, 0f, smallW, Mathf.Round(h * 0.55f), soft);
            small[i].gameObject.SetActive(false);
        }
        for (int i = 0; i < largeCount; i++)
        {
            large[i] = Box("Large" + i, rt, white, 0f, 0f, largeW, h, hard);
            large[i].gameObject.SetActive(false);
        }
        EwHealthTicks ticks = go.AddUdonSharpComponent<EwHealthTicks>();
        ticks.small = small;
        ticks.large = large;
        ticks.width = w;
        ticks.closest = smallW + 2f;
        EditorUtility.SetDirty(ticks);
        return ticks;
    }
}
