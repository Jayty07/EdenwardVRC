using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The part of Edenward > Build proving ground that makes the tablet's Grid page: the passive grid
/// as a hexagon of six sections and three tiers, after WildStar's AMP grid, with the card that says
/// what the node under the pointer gives and the panels that add up the build.
/// </summary>
public static partial class EwProvingGroundBuilder
{
    /// <summary>What EwTablet needs from the Grid page.</summary>
    private class GridParts
    {
        public Image[] nodeRings = new Image[EwGridData.Count], nodeEdges = new Image[EwGridData.Count], nodeInners = new Image[EwGridData.Count];
        public Text[] nodeNumbers = new Text[EwGridData.Count];
        public Image[] wedges = new Image[EwGridData.Sections];
        public Text[] sectionNames = new Text[EwGridData.Sections], sectionCounts = new Text[EwGridData.Sections];
        public Image[] sectionTiers = new Image[EwGridData.Sections * 3];
        public Color[] sectionColours = new Color[EwGridData.Sections];
        public Text centre, centreSub;
        public Image pointsFrame, pointsBack;
        public Text pointsText, classText;
        public Image[] loadoutFrames = new Image[4], loadoutBacks = new Image[4];
        public Text[] loadoutTexts = new Text[4];
        public Text summary, amps, role, total, spent, levels, found;
        public Image[] foundPips = new Image[10];
        public Text tipTitle, tipKind, tipText, tipState;
    }

    // the hexagon: its middle on the page, its radius to a corner, and where each tier's nodes sit, as a share of the radius
    private const float HexX = 700f;
    private const float HexY = 556f;
    private const float HexR = 350f;

    private static Text Wrapped(string name, Transform parent, Font font, float x, float top, float w, float h, int size, TextAnchor alignment, Color colour)
    {
        Text text = Plain(name, parent, font, x, top, w, h, size, alignment, colour);
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }

    /// <summary>A box with a 2 pixel edge, as the canvas draws its chips and panels. Returns the edge; inside is the inner box.</summary>
    private static Image Edged(string name, Transform parent, Sprite white, float x, float top, float w, float h, Color edge, Color fill, out Image inside)
    {
        Image frame = Box(name, parent, white, x, top, w, h, edge);
        inside = Box("Back", frame.transform, white, 2f, 2f, w - 4f, h - 4f, fill);
        return frame;
    }

    private static void GridPanel(Transform page, Font font, Sprite white, float x, float top, float w, float h, string title)
    {
        Image inside;
        Edged("Panel", page, white, x, top, w, h, Ink3, Ink2, out inside);
        Plain("PanelTitle", page, font, x + 18f, top + 14f, w - 36f, 24f, 18, TextAnchor.UpperLeft, Mute).text = title;
    }

    /// <summary>Where a node sits on the page: its section's direction, its tier's distance, and its place among the tier's nodes.</summary>
    private static Vector2 NodeSpot(int section, int tier, int index, int count)
    {
        float radius;
        float spread;
        if (tier == 1 && count == 3)
        {
            // three stat nodes: one near the middle and two further out, so they do not crowd
            radius = index == 1 ? 88f : 128f;
            spread = index == 0 ? -13f : (index == 2 ? 13f : 0f);
        }
        else if (tier == 1)
        {
            radius = 108f;
            spread = index == 0 ? -12f : 12f;
        }
        else if (tier == 2)
        {
            radius = 192f;
            spread = (index - (count - 1) * 0.5f) * 16f;
        }
        else
        {
            radius = 268f;
            spread = (index - (count - 1) * 0.5f) * 20f;
        }
        float angle = (EwGridData.SectionAngle()[section] + spread) * Mathf.Deg2Rad;
        // page coordinates run down, so up on the hexagon is a smaller top
        return new Vector2(HexX + radius * Mathf.Cos(angle), HexY - radius * Mathf.Sin(angle));
    }

    /// <summary>
    /// The Grid page, laid out after WildStar's AMP grid: a hexagon of six sections round the points
    /// left, each in three tiers from the middle out, with the section's name, points and open tiers
    /// at its edge. Stat nodes are circles with their ranks; AMPs are diamonds with their cost. The
    /// card on the right says what the node under the pointer gives.
    /// </summary>
    private static void GridPage(Transform page, Font font, Font body, Sprite white, GridParts gp, TabletParts tp)
    {
        Sprite disc = UiSprite("EwUi_disc");
        Sprite diamond = UiSprite("EwUi_diamond");
        Sprite hex = UiSprite("EwUi_hexgrid");
        Sprite wedge = UiSprite("EwUi_wedge");
        string[] sectionNames = EwGridData.SectionName();
        int[] section = EwGridData.Section();
        int[] tier = EwGridData.Tier();
        gp.sectionColours[EwGridData.ASSAULT] = KindColour("line_shot");
        gp.sectionColours[EwGridData.HYBRID_AS] = ChargeGold;
        gp.sectionColours[EwGridData.SUPPORT] = KindColour("suture_spray");
        gp.sectionColours[EwGridData.HYBRID_SU] = KindColour("hold_the_line");
        gp.sectionColours[EwGridData.UTILITY] = KindColour("jolt_round");
        gp.sectionColours[EwGridData.HYBRID_AU] = new Color(1f, 0.62f, 0.36f, 1f);

        // along the top: the class and level, the points left, the reset, and the four loadouts
        Image inside;
        Edged("ClassChip", page, white, 390f, 50f, 280f, 44f, Ink3, Ink, out inside);
        gp.classText = Plain("Text", page, font, 390f, 50f, 280f, 46f, 22, TextAnchor.MiddleCenter, Cream);
        gp.classText.text = "GUNSLINGER";
        gp.pointsFrame = Edged("PointsChip", page, white, 680f, 50f, 330f, 44f, Ink3, Ink, out gp.pointsBack);
        gp.pointsText = Plain("Text", gp.pointsFrame.transform, font, 0f, 0f, 330f, 46f, 22, TextAnchor.MiddleCenter, Mute);
        Image reset = Edged("Reset", page, white, 1020f, 50f, 112f, 44f, Ink3, Ink, out inside);
        Plain("Text", reset.transform, font, 0f, 0f, 112f, 46f, 20, TextAnchor.MiddleCenter, Cream).text = "RESET";
        Hot(tp, reset, EwTablet.KindGridReset, 0, true);
        Plain("LoadoutWord", page, font, 1170f, 104f, 110f, 42f, 20, TextAnchor.MiddleRight, Mute).text = "LOADOUT";
        for (int b = 0; b < 4; b++)
        {
            Image frame = Edged("Loadout" + b, page, white, 1292f + b * 68f, 104f, 58f, 42f, Ink3, Ink, out gp.loadoutBacks[b]);
            gp.loadoutTexts[b] = Plain("Text", frame.transform, font, 0f, 0f, 58f, 44f, 26, TextAnchor.MiddleCenter, Mute);
            gp.loadoutTexts[b].text = (b + 1).ToString();
            gp.loadoutFrames[b] = frame;
            Hot(tp, frame, EwTablet.KindLoadout, b, true);
        }

        // the six sections, each a slice turned to its direction, then the hexagon's lines over them
        float apothem = HexR * 0.8660254f;
        for (int sec = 0; sec < EwGridData.Sections; sec++)
        {
            GameObject go = new GameObject("Section" + sec, typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(page, false);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(HexX, -HexY);
            rt.sizeDelta = new Vector2(HexR, apothem);
            rt.localRotation = Quaternion.Euler(0f, 0f, EwGridData.SectionAngle()[sec] - 90f);
            Image slice = go.AddComponent<Image>();
            slice.sprite = wedge;
            slice.raycastTarget = false;
            Color c = gp.sectionColours[sec];
            slice.color = new Color(c.r, c.g, c.b, 0.08f);
            gp.wedges[sec] = slice;
        }
        Box("Hexagon", page, hex, HexX - HexR, HexY - apothem, HexR * 2f, apothem * 2f, new Color(0.62f, 0.85f, 0.9f, 0.55f));

        // the points left, in the middle
        Box("CentreRing", page, disc, HexX - 62f, HexY - 62f, 124f, 124f, ChargeGold);
        Box("Centre", page, disc, HexX - 58f, HexY - 58f, 116f, 116f, InkDeep);
        gp.centre = Plain("Left", page, font, HexX - 58f, HexY - 44f, 116f, 56f, 50, TextAnchor.MiddleCenter, Cream);
        gp.centre.text = "0";
        gp.centreSub = Plain("Of", page, font, HexX - 58f, HexY + 10f, 116f, 24f, 16, TextAnchor.MiddleCenter, Mute);
        gp.centreSub.text = "OF 0";

        // the nodes
        int[] seen = new int[EwGridData.Sections * 4];
        int[] count = new int[EwGridData.Sections * 4];
        for (int n = 0; n < EwGridData.Count; n++) count[section[n] * 4 + tier[n]] += 1;
        for (int n = 0; n < EwGridData.Count; n++)
        {
            int key = section[n] * 4 + tier[n];
            Vector2 at = NodeSpot(section[n], tier[n], seen[key], count[key]);
            seen[key] += 1;
            bool amp = tier[n] > 1;
            Sprite shape = amp ? diamond : disc;
            float size = amp ? 52f : 44f;
            float ring = size + 10f;
            float gap = size + 4f;
            float inner = size - 8f;
            gp.nodeRings[n] = Box("Ring" + n, page, shape, at.x - ring * 0.5f, at.y - ring * 0.5f, ring, ring, Clear);
            Box("Gap" + n, page, shape, at.x - gap * 0.5f, at.y - gap * 0.5f, gap, gap, Ink);
            gp.nodeEdges[n] = Box("Node" + n, page, shape, at.x - size * 0.5f, at.y - size * 0.5f, size, size, Ink3);
            gp.nodeInners[n] = Box("Inner", gp.nodeEdges[n].transform, shape, (size - inner) * 0.5f, (size - inner) * 0.5f, inner, inner, InkDeep);
            gp.nodeNumbers[n] = Plain("Number", gp.nodeEdges[n].transform, font, 0f, 2f, size, size, amp ? 18 : 15, TextAnchor.MiddleCenter, Mute);
            gp.nodeNumbers[n].text = amp ? EwGridData.Cost(tier[n]).ToString() : "0/3";
            Hot(tp, gp.nodeEdges[n], EwTablet.KindNode, n, false);
        }

        // each section's name, points and tiers, outside the hexagon: above and below it for the top
        // and bottom sections, and in the free corners beside its slanted edges for the other four
        float[] chipX = { HexX - 300f, HexX, HexX + 300f, HexX + 300f, HexX, HexX - 300f };
        float[] chipY = { HexY - 256f, HexY - 356f, HexY - 256f, HexY + 256f, HexY + 356f, HexY + 256f };
        for (int sec = 0; sec < EwGridData.Sections; sec++)
        {
            float cx = chipX[sec];
            float cy = chipY[sec];
            Image chip = Edged("SectionChip" + sec, page, white, cx - 75f, cy - 32f, 150f, 64f, gp.sectionColours[sec], Ink, out inside);
            Transform ct = chip.transform;
            gp.sectionNames[sec] = Plain("Name", ct, font, 0f, 4f, 150f, 24f, 19, TextAnchor.UpperCenter, Cream);
            gp.sectionNames[sec].text = sectionNames[sec];
            for (int t = 0; t < 3; t++)
            {
                Image pip = Box("Tier" + (t + 1), ct, white, 8f + t * 32f, 36f, 28f, 18f, Ink3);
                Plain("Word", pip.transform, font, 0f, 0f, 28f, 19f, 13, TextAnchor.MiddleCenter, Ink).text = "T" + (t + 1).ToString();
                gp.sectionTiers[sec * 3 + t] = pip;
            }
            gp.sectionCounts[sec] = Plain("Points", ct, font, 102f, 35f, 42f, 20f, 13, TextAnchor.MiddleRight, Mute);
            gp.sectionCounts[sec].text = "0";
        }

        // on the right: what the node under the pointer gives
        GridPanel(page, font, white, 1120f, 170f, 440f, 300f, "NODE");
        gp.tipTitle = Plain("TipTitle", page, font, 1140f, 204f, 400f, 34f, 28, TextAnchor.UpperLeft, Cream);
        gp.tipKind = Wrapped("TipKind", page, font, 1140f, 244f, 400f, 40f, 15, TextAnchor.UpperLeft, Mute);
        gp.tipText = Wrapped("TipText", page, body, 1140f, 290f, 400f, 120f, 18, TextAnchor.UpperLeft, Cream);
        gp.tipState = Wrapped("TipState", page, font, 1140f, 420f, 400f, 44f, 16, TextAnchor.UpperLeft, ChargeGold);

        // what the build adds up to
        GridPanel(page, font, white, 1120f, 486f, 440f, 280f, "THIS BUILD GIVES");
        gp.summary = Wrapped("Summary", page, font, 1140f, 516f, 400f, 150f, 17, TextAnchor.UpperLeft, Cream);
        gp.summary.text = "NOTHING YET";
        Plain("AmpsWord", page, font, 1140f, 676f, 400f, 18f, 15, TextAnchor.UpperLeft, Mute).text = "AMPS";
        gp.amps = Wrapped("Amps", page, font, 1140f, 696f, 400f, 64f, 15, TextAnchor.UpperLeft, Cream);
        gp.amps.text = "NONE YET";

        // the role and the points
        GridPanel(page, font, white, 1120f, 782f, 440f, 194f, "ROLE AND POINTS");
        gp.role = Plain("Role", page, font, 1140f, 812f, 400f, 40f, 32, TextAnchor.UpperLeft, Cream);
        gp.role.text = "NONE YET";
        gp.total = Plain("Total", page, font, 1140f, 856f, 200f, 26f, 22, TextAnchor.UpperLeft, Cream);
        gp.spent = Plain("Spent", page, font, 1300f, 860f, 250f, 22f, 16, TextAnchor.UpperLeft, ChargeGold);
        gp.levels = Plain("Levels", page, font, 1140f, 888f, 400f, 20f, 15, TextAnchor.UpperLeft, Mute);
        gp.found = Plain("Found", page, font, 1140f, 910f, 400f, 20f, 15, TextAnchor.UpperLeft, Mute);
        for (int k = 0; k < 10; k++)
        {
            gp.foundPips[k] = Box("Pip" + k, page, diamond, 1142f + k * 28f, 938f, 22f, 22f, Ink3);
        }
    }

    private static void WireGrid(EwTablet tablet, GridParts gp)
    {
        tablet.nodeRings = gp.nodeRings;
        tablet.nodeEdges = gp.nodeEdges;
        tablet.nodeInners = gp.nodeInners;
        tablet.nodeNumbers = gp.nodeNumbers;
        tablet.wedges = gp.wedges;
        tablet.sectionNames = gp.sectionNames;
        tablet.sectionCounts = gp.sectionCounts;
        tablet.sectionTiers = gp.sectionTiers;
        tablet.sectionColours = gp.sectionColours;
        tablet.gridCentreText = gp.centre;
        tablet.gridCentreSub = gp.centreSub;
        tablet.gridPointsFrame = gp.pointsFrame;
        tablet.gridPointsBack = gp.pointsBack;
        tablet.gridPointsText = gp.pointsText;
        tablet.gridClassText = gp.classText;
        tablet.loadoutFrames = gp.loadoutFrames;
        tablet.loadoutBacks = gp.loadoutBacks;
        tablet.loadoutTexts = gp.loadoutTexts;
        tablet.gridSummaryText = gp.summary;
        tablet.gridAmpsText = gp.amps;
        tablet.gridRoleText = gp.role;
        tablet.gridTotalText = gp.total;
        tablet.gridSpentText = gp.spent;
        tablet.gridLevelsText = gp.levels;
        tablet.gridFoundText = gp.found;
        tablet.gridFoundPips = gp.foundPips;
        tablet.tipTitle = gp.tipTitle;
        tablet.tipKind = gp.tipKind;
        tablet.tipText = gp.tipText;
        tablet.tipState = gp.tipState;
    }
}
