using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The part of Edenward > Build proving ground that makes the tablet's Grid page, laid out as the
/// design canvas's Grid page: three lines of twelve nodes, the panels under them, and the card
/// that says what the node under the pointer gives.
/// </summary>
public static partial class EwProvingGroundBuilder
{
    /// <summary>What EwTablet needs from the Grid page.</summary>
    private class GridParts
    {
        public Image[] nodeRings = new Image[36], nodeEdges = new Image[36], nodeInners = new Image[36];
        public Text[] nodeNumbers = new Text[36], keyNames = new Text[9], pathCounts = new Text[3];
        public Image[] trackFills = new Image[3];
        public Color[] pathColours = new Color[6];
        public Text[] pathNames = new Text[3], pathRoles = new Text[3], pathRules = new Text[3], statNames = new Text[3];
        public Image pointsFrame, pointsBack;
        public Text pointsText, classText;
        public Image[] loadoutFrames = new Image[4], loadoutBacks = new Image[4];
        public Text[] loadoutTexts = new Text[4];
        public Text damage, healing, health, keystones, role, total, spent, levels, found;
        public Image[] foundPips = new Image[10];
        public RectTransform tip;
        public Text tipTitle, tipKind, tipText, tipState;
    }

    // the canvas's numbers: each path's top, how far below it the line runs, and where the nodes sit along it
    private static readonly float[] GridRowY = { 160f, 346f, 532f };
    private const float GridTrackDy = 78f;
    private const float GridNodeX = 520f;
    private const float GridNodeStep = 90f;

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
        Plain("PanelTitle", page, font, x + 22f, top + 18f, w - 44f, 24f, 20, TextAnchor.UpperLeft, Mute).text = title;
    }

    private static void GridPage(Transform page, Font font, Font body, Sprite white, GridParts gp, TabletParts tp)
    {
        Sprite disc = UiSprite("EwUi_disc");
        Sprite diamond = UiSprite("EwUi_diamond");
        // drawn with the Gunslinger's words; EwTablet rewrites them for the class in play
        string[] pathNames = EwGridData.PathName(0);
        string[] roles = EwGridData.PathRole(0);
        string[] keyNames = EwGridData.KeyName(0);
        string[] rules = EwGridData.RuleText(0);
        gp.pathColours[0] = KindColour("line_shot");
        gp.pathColours[1] = KindColour("suture_spray");
        gp.pathColours[2] = Cream;
        // the Vanguard's: Assault in rose, Bulwark in the guards' blue, Versatile in cream
        gp.pathColours[3] = KindColour("teeth_in");
        gp.pathColours[4] = KindColour("hold_the_line");
        gp.pathColours[5] = Cream;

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

        // the three paths: words on the left, the line, and twelve nodes along it
        for (int p = 0; p < 3; p++)
        {
            float y0 = GridRowY[p];
            float cy = y0 + GridTrackDy;
            gp.pathNames[p] = Plain("Path" + p, page, font, 248f, y0 + 22f, 240f, 40f, 36, TextAnchor.UpperLeft, gp.pathColours[p]);
            gp.pathNames[p].text = pathNames[p];
            gp.pathRoles[p] = Plain("Role" + p, page, font, 248f, y0 + 66f, 240f, 20f, 17, TextAnchor.UpperLeft, Mute);
            gp.pathRoles[p].text = roles[p];
            gp.pathCounts[p] = Plain("Count" + p, page, font, 248f, y0 + 92f, 240f, 30f, 26, TextAnchor.UpperLeft, Cream);
            gp.pathRules[p] = Wrapped("Rule" + p, page, font, 248f, y0 + 128f, 236f, 40f, 15, TextAnchor.UpperLeft, Mute);
            gp.pathRules[p].text = rules[p];

            Box("Track" + p, page, white, GridNodeX, cy - 3f, 11f * GridNodeStep, 6f, Ink3);
            gp.trackFills[p] = Fill(Box("Bought" + p, page, white, GridNodeX, cy - 3f, 11f * GridNodeStep, 6f, gp.pathColours[p]), Image.FillMethod.Horizontal, 0);
            gp.trackFills[p].fillAmount = 0f;

            for (int i = 0; i < 12; i++)
            {
                int n = p * 12 + i;
                bool key = (i + 1) % 4 == 0;
                float x = GridNodeX + i * GridNodeStep;
                // a keystone is a 62 pixel square turned on its point, so it reaches 88 pixels across
                float size = key ? 62f : 46f;
                float turn = key ? 1.4142f : 1f;
                Sprite shape = key ? diamond : disc;
                float ring = (size + 10f) * turn;
                float gap = (size + 6f) * turn;
                float edge = size * turn;
                float inner = (size - 6f) * turn;
                gp.nodeRings[n] = Box("Ring" + n, page, shape, x - ring * 0.5f, cy - ring * 0.5f, ring, ring, Clear);
                Box("Gap" + n, page, shape, x - gap * 0.5f, cy - gap * 0.5f, gap, gap, Ink);
                gp.nodeEdges[n] = Box("Node" + n, page, shape, x - edge * 0.5f, cy - edge * 0.5f, edge, edge, Ink3);
                gp.nodeInners[n] = Box("Inner", gp.nodeEdges[n].transform, shape, (edge - inner) * 0.5f, (edge - inner) * 0.5f, inner, inner, InkDeep);
                gp.nodeNumbers[n] = Plain("Number", gp.nodeEdges[n].transform, font, 0f, 2f, edge, edge, 19, TextAnchor.MiddleCenter, Mute);
                gp.nodeNumbers[n].text = (i + 1).ToString();
                Hot(tp, gp.nodeEdges[n], EwTablet.KindNode, n, false);
                if (key)
                {
                    int k = p * 3 + (i + 1) / 4 - 1;
                    string name = keyNames[k];
                    int space = name.IndexOf(' ');
                    gp.keyNames[k] = Plain("KeyName" + k, page, font, x - 60f, cy + 46f, 120f, 40f, 15, TextAnchor.UpperCenter, Mute);
                    gp.keyNames[k].text = space > 0 ? name.Substring(0, space) + "\n" + name.Substring(space + 1) : name;
                    gp.keyNames[k].lineSpacing = 0.95f;
                }
            }
        }

        // what the split adds up to
        GridPanel(page, font, white, 248f, 724f, 600f, 240f, "THIS BUILD GIVES");
        string[] statNames = { "DAMAGE", "HEALING", "HEALTH" };
        Color[] statColours = { gp.pathColours[0], gp.pathColours[1], Cream };
        Text[] stats = new Text[3];
        for (int s = 0; s < 3; s++)
        {
            float x = 270f + s * 188f;
            stats[s] = Plain("Stat" + s, page, font, x, 760f, 180f, 50f, 44, TextAnchor.UpperLeft, statColours[s]);
            stats[s].text = "+0%";
            gp.statNames[s] = Plain("StatName" + s, page, font, x, 812f, 180f, 20f, 17, TextAnchor.UpperLeft, Mute);
            gp.statNames[s].text = statNames[s];
        }
        gp.damage = stats[0];
        gp.healing = stats[1];
        gp.health = stats[2];
        Plain("KeysWord", page, font, 270f, 846f, 400f, 18f, 15, TextAnchor.UpperLeft, Mute).text = "KEYSTONES";
        gp.keystones = Wrapped("Keys", page, font, 270f, 868f, 556f, 90f, 18, TextAnchor.UpperLeft, Cream);
        gp.keystones.text = "NONE YET";

        GridPanel(page, font, white, 868f, 724f, 290f, 240f, "ROLE");
        gp.role = Plain("Role", page, font, 890f, 760f, 250f, 50f, 40, TextAnchor.UpperLeft, Cream);
        gp.role.text = "NONE YET";
        Wrapped("RoleWords", page, body, 890f, 818f, 246f, 120f, 16, TextAnchor.UpperLeft, Mute).text =
            "The gate board shows this role beside your name. It comes from your heaviest path.";

        GridPanel(page, font, white, 1178f, 724f, 382f, 240f, "POINTS");
        gp.total = Plain("Total", page, font, 1200f, 760f, 340f, 50f, 44, TextAnchor.UpperLeft, Cream);
        gp.spent = Plain("Spent", page, font, 1200f, 812f, 340f, 22f, 18, TextAnchor.UpperLeft, ChargeGold);
        gp.levels = Plain("Levels", page, font, 1200f, 846f, 340f, 20f, 16, TextAnchor.UpperLeft, Mute);
        gp.found = Plain("Found", page, font, 1200f, 872f, 340f, 20f, 16, TextAnchor.UpperLeft, Mute);
        for (int k = 0; k < 10; k++)
        {
            gp.foundPips[k] = Box("Pip" + k, page, diamond, 1202f + k * 28f, 904f, 22f, 22f, Ink3);
        }

        // what the node under the pointer gives; drawn last, so it lies over the page
        gp.tip = Group("Tip", page, new Vector2(0f, 1f), new Vector2(248f, -300f), new Vector2(340f, 200f));
        Box("Shadow", gp.tip, white, 8f, 8f, 340f, 200f, ShadowColour);
        Edged("Card", gp.tip, white, 0f, 0f, 340f, 200f, Cream, Ink2, out inside);
        gp.tipTitle = Plain("Title", gp.tip, font, 16f, 16f, 308f, 32f, 28, TextAnchor.UpperLeft, Cream);
        gp.tipKind = Plain("Kind", gp.tip, font, 16f, 52f, 308f, 20f, 16, TextAnchor.UpperLeft, Mute);
        gp.tipText = Wrapped("Text", gp.tip, body, 16f, 80f, 308f, 70f, 17, TextAnchor.UpperLeft, Cream);
        gp.tipState = Wrapped("State", gp.tip, font, 16f, 152f, 308f, 40f, 16, TextAnchor.UpperLeft, ChargeGold);
        gp.tip.gameObject.SetActive(false);
    }

    private static void WireGrid(EwTablet tablet, GridParts gp)
    {
        tablet.nodeRings = gp.nodeRings;
        tablet.nodeEdges = gp.nodeEdges;
        tablet.nodeInners = gp.nodeInners;
        tablet.nodeNumbers = gp.nodeNumbers;
        tablet.keyNames = gp.keyNames;
        tablet.pathCounts = gp.pathCounts;
        tablet.trackFills = gp.trackFills;
        tablet.pathColours = gp.pathColours;
        tablet.pathNameTexts = gp.pathNames;
        tablet.pathRoleTexts = gp.pathRoles;
        tablet.pathRuleTexts = gp.pathRules;
        tablet.statNameTexts = gp.statNames;
        tablet.gridPointsFrame = gp.pointsFrame;
        tablet.gridPointsBack = gp.pointsBack;
        tablet.gridPointsText = gp.pointsText;
        tablet.gridClassText = gp.classText;
        tablet.loadoutFrames = gp.loadoutFrames;
        tablet.loadoutBacks = gp.loadoutBacks;
        tablet.loadoutTexts = gp.loadoutTexts;
        tablet.gridDamageText = gp.damage;
        tablet.gridHealingText = gp.healing;
        tablet.gridHealthText = gp.health;
        tablet.gridKeysText = gp.keystones;
        tablet.gridRoleText = gp.role;
        tablet.gridTotalText = gp.total;
        tablet.gridSpentText = gp.spent;
        tablet.gridLevelsText = gp.levels;
        tablet.gridFoundText = gp.found;
        tablet.gridFoundPips = gp.foundPips;
        tablet.gridTip = gp.tip;
        tablet.tipTitle = gp.tipTitle;
        tablet.tipKind = gp.tipKind;
        tablet.tipText = gp.tipText;
        tablet.tipState = gp.tipState;
    }
}
