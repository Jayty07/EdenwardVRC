using System.Collections.Generic;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VRC.Udon;

/// <summary>
/// The part of Edenward > Build proving ground that makes the tablet: a board of 1.6 m by 1 m
/// with the rail of eight pages, laid out on the same 1600 by 1000 grid as the design canvas.
/// Character, Abilities, Grid, Inventory and Settings work; the other pages say what they will hold.
/// </summary>
public static partial class EwProvingGroundBuilder
{
    /// <summary>What EwTablet needs, gathered while the board is built, and everything that can be pointed at with its kind and number.</summary>
    private class TabletParts
    {
        public GameObject canvas, backdrop, card;
        public Text title, vitals;
        public GameObject[] pages = new GameObject[15];
        public Image[] tabFrames = new Image[9];
        public Text[] tabTexts = new Text[9];
        // the Effects page
        public GameObject[] effectRows = new GameObject[10];
        public Image[] effectFrames = new Image[10], effectIcons = new Image[10];
        public Text[] effectNames = new Text[10], effectTimes = new Text[10], effectWords = new Text[10], effectKinds = new Text[10];
        public Text effectsEmpty;
        public Sprite[] abilityIcons;
        public Sprite effectBlank;
        // the Abilities page
        public Image[] rowFrames = new Image[EwAbilityPage.COUNT], rowShadows = new Image[EwAbilityPage.COUNT], rowHoles = new Image[EwAbilityPage.COUNT];
        public Transform[] rowLifts = new Transform[EwAbilityPage.COUNT], placeLifts = new Transform[8];
        public Image[] placeShadows = new Image[8];
        public Image[] tierFrames = new Image[EwAbilityPage.COUNT * 4], tierBacks = new Image[EwAbilityPage.COUNT * 4];
        public Text[] tierNumbers = new Text[EwAbilityPage.COUNT * 4];
        public Image[] buyFrames = new Image[EwAbilityPage.COUNT], buyBacks = new Image[EwAbilityPage.COUNT];
        public Text[] buyTexts = new Text[EwAbilityPage.COUNT];
        public Image pointsFrame, pointsBack;
        public Text pointsText, cardNext, classText;
        public GameObject[] rowKeyChips = new GameObject[EwAbilityPage.COUNT];
        public GameObject[] classRows = new GameObject[EwClassData.Count];
        public Image[] classRowFrames = new Image[EwClassData.Count], classRowBacks = new Image[EwClassData.Count];
        public Text[] classRowNames = new Text[EwClassData.Count], classRowLevels = new Text[EwClassData.Count];
        public GameObject[] classRowChips = new GameObject[EwClassData.Count];
        public Text charClassName;
        public Image charClassIcon;
        public Text[] rowKeyTexts = new Text[EwAbilityPage.COUNT];
        public Sprite[] rowIcons = new Sprite[EwAbilityPage.COUNT];
        public Color[] rowColours = new Color[EwAbilityPage.COUNT];
        public GameObject[] handRoots = new GameObject[2], wheelRoots = new GameObject[2];
        public Image[] handMinis = new Image[8], placeFrames = new Image[8], placeIcons = new Image[8];
        public Text[] handLetters = new Text[2], handSides = new Text[2], handHints = new Text[2], wheelTitles = new Text[2], wheelLetters = new Text[2];
        public Text[] placeNames = new Text[8];
        public Image takeOffFrame;
        // the carried row and the comparison
        public GameObject dragRow, compareCard;
        public Image dragIcon;
        public Text dragName, dragDoes, compareAction;
        public Image[] compareIcons = new Image[2];
        public Text[] compareNames = new Text[2], compareDoes = new Text[2], compareRoles = new Text[2], compareCooldowns = new Text[2],
            compareCharges = new Text[2], compareShapes = new Text[2], compareWords = new Text[2];
        public Text takeOffText;
        // the hover card
        public Text cardName, cardDoes, cardRole, cardWords, cardCooldown, cardCharge, cardShape, cardTier;
        public GameObject[] clipRoots = new GameObject[6];
        public Image[] clipOutlines = new Image[6], clipFills = new Image[6];
        // the other pages
        // the Character page
        public Text charName, charLevel, charToLevel, charClassLevel, charRowName, charRowLine, statGrid;
        public Text[] statValues = new Text[8];
        // the Settings page: every drawn choice with its setting and number, the two bars, and the previews
        public Image[] optionFrames, optionBacks;
        public Text[] optionTexts;
        public int[] optionSetting, optionChoice;
        public Image[] settingBars = new Image[EwSettingsData.COUNT];
        public Text[] settingBarTexts = new Text[EwSettingsData.COUNT];
        public Image[] telegraphChips = new Image[4];
        public Image[] reticlePreview = new Image[4];
        public RectTransform reticlePreviewScale;
        public Text editText, editNote;
        public GridParts grid = new GridParts();
        public GearParts gear = new GearParts();
        // the hologram: the glass the panels are drawn in, the text's own material, and the projector's light
        public Material holoPanel, holoText, holoBeam;
        // everything that can be pointed at
        public List<RectTransform> hotSpots = new List<RectTransform>();
        public List<int> hotKinds = new List<int>();
        public List<int> hotValues = new List<int>();
    }

    private static readonly Color Ink3 = new Color(0.271f, 0.243f, 0.302f, 1f);

    private static Color Hex(int rgb)
    {
        return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
    }
    private static readonly Color Mute = new Color(0.725f, 0.69f, 0.635f, 1f);

    /// <summary>A type by its full name, from whichever of the project's assemblies has it.</summary>
    private static System.Type FindType(string fullName)
    {
        foreach (System.Reflection.Assembly assembly in System.AppDomain.CurrentDomain.GetAssemblies())
        {
            System.Type found = assembly.GetType(fullName);
            if (found != null) return found;
        }
        return null;
    }

    /// <summary>Words on a flat panel: no ink edge, since nothing shows through behind them.</summary>
    private static Text Plain(string name, Transform parent, Font font, float x, float top, float w, float h, int size, TextAnchor alignment, Color colour)
    {
        Text text = Words(name, parent, font, x, top, w, h, size, alignment, colour);
        Outline edge = text.GetComponent<Outline>();
        if (edge != null) Object.DestroyImmediate(edge);
        return text;
    }

    /// <summary>
    /// Makes a picture something that can be pointed at, and keeps its kind and number for the
    /// wiring. The picture must be placed by its top left corner, as Box places it. With tint, it
    /// is also a Unity button, so VRChat lights its edge under the pointer.
    /// </summary>
    private static void Hot(TabletParts tp, Image frame, int kind, int value, bool tint)
    {
        frame.raycastTarget = true;
        if (tint)
        {
            Button button = frame.gameObject.AddComponent<Button>();
            button.targetGraphic = frame;
            // no keyboard navigation: in VRChat the movement keys would walk the selection about
            Navigation none = button.navigation;
            none.mode = Navigation.Mode.None;
            button.navigation = none;
            ColorBlock colours = button.colors;
            colours.normalColor = new Color(0.84f, 0.84f, 0.84f, 1f);
            colours.highlightedColor = Color.white;
            colours.pressedColor = new Color(0.68f, 0.68f, 0.68f, 1f);
            colours.selectedColor = colours.normalColor;
            colours.fadeDuration = 0.05f;
            button.colors = colours;
        }
        tp.hotSpots.Add(frame.rectTransform);
        tp.hotKinds.Add(kind);
        tp.hotValues.Add(value);
    }

    private static readonly Color Clear = new Color(0f, 0f, 0f, 0f);
    private static readonly Color ShadowColour = new Color(0.04f, 0.03f, 0.05f, 0.6f);

    /// <summary>
    /// An empty box inside another, the same size and turning about its middle, so what is drawn
    /// in it can lift and grow without the thing that is pointed at moving. Things drawn in it are
    /// placed from its top left corner, as Box places them.
    /// </summary>
    private static RectTransform Lift(RectTransform parent, float w, float h)
    {
        GameObject go = new GameObject("Lift", typeof(RectTransform));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    /// <summary>Moves a picture's pivot without moving the picture, so it can grow from that point.</summary>
    private static void Repivot(RectTransform rt, Vector2 pivot)
    {
        Vector2 size = rt.sizeDelta;
        Vector2 moved = pivot - rt.pivot;
        rt.pivot = pivot;
        rt.anchoredPosition += new Vector2(moved.x * size.x, moved.y * size.y);
    }

    /// <summary>A round thing with an edge: a disc in the edge's colour and a smaller disc on it.</summary>
    private static Image Round(string name, Transform parent, Sprite disc, float cx, float cy, float size, float edge, Color edgeColour, Color fill, out Image inner)
    {
        Image frame = Box(name, parent, disc, cx - size * 0.5f, cy - size * 0.5f, size, size, edgeColour);
        inner = Box("Inner", frame.transform, disc, edge, edge, size - 2f * edge, size - 2f * edge, fill);
        return frame;
    }

    /// <summary>A small cream chip with a key's name on it.</summary>
    private static Text KeyChip(Transform parent, Font font, Sprite white, float x, float top, string key, out GameObject chipObject)
    {
        float w = 16f + key.Length * 9f;
        Image chip = Box("Key", parent, white, x, top, w, 20f, Cream);
        Text text = Plain("KeyText", chip.transform, font, 0f, 0f, w, 22f, 15, TextAnchor.MiddleCenter, Ink);
        text.text = key;
        chipObject = chip.gameObject;
        return text;
    }

    /// <summary>A heading with its rule, as on the design canvas.</summary>
    private static void Head(Transform parent, Font font, Sprite white, float x, float top, float w, string words)
    {
        Plain("Head", parent, font, x, top, w, 30f, 26, TextAnchor.UpperLeft, Cream).text = words;
        Box("Rule", parent, white, x, top + 32f, w, 2f, Ink3);
    }

    private static GameObject BuildTablet(Transform root, Font font, Font body, TabletParts tp)
    {
        GameObject holder = new GameObject("Tablet");
        holder.transform.SetParent(root, false);

        GameObject go = new GameObject("Board", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(holder.transform, false);
        go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        go.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(1600f, 1000f);
        rect.localScale = new Vector3(0.001f, 0.001f, 0.001f);
        rect.localPosition = new Vector3(0f, 1.5f, 2f);
        // In VR the laser reaches a world canvas through this component and a collider the size of
        // the board. The collider is a trigger, so nobody walks into the tablet.
        System.Type shape = FindType("VRC.SDK3.Components.VRCUiShape");
        if (shape == null) shape = FindType("VRC.SDKBase.VRC_UiShape");
        if (shape != null) go.AddComponent(shape);
        else Debug.LogWarning("[Edenward] The VRC Ui Shape component was not found, so the tablet cannot be used in VR. Add it to Tablet/Board by hand and tell Claude.");
        // Unity's interface needs one event system in the scene; VRChat brings its own in the game
        if (Object.FindObjectOfType<EventSystem>() == null)
        {
            GameObject events = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            events.transform.SetParent(holder.transform, false);
        }
        BoxCollider hit = go.AddComponent<BoxCollider>();
        hit.isTrigger = true;
        hit.size = new Vector3(1600f, 1000f, 1f);
        tp.canvas = go;

        Sprite white = UiSprite("EwUi_white");
        Box("Back", rect, white, 0f, 0f, 1600f, 1000f, Ink);
        Box("Rail", rect, white, 0f, 0f, 208f, 1000f, InkDeep);
        Plain("Mark", rect, font, 28f, 44f, 180f, 40f, 30, TextAnchor.UpperLeft, Mute).text = "EDENWARD";
        tp.vitals = Plain("Vitals", rect, font, 28f, 900f, 176f, 60f, 18, TextAnchor.UpperLeft, Mute);
        tp.vitals.lineSpacing = 1.2f;
        string[] names = { "CHARACTER", "ABILITIES", "GRID", "INVENTORY", "QUESTS", "MAP", "GROUP", "SETTINGS", "EFFECTS" };
        for (int i = 0; i < names.Length; i++)
        {
            Image tab = Box("Tab" + i, rect, white, 0f, 150f + i * 64f, 208f, 56f, InkDeep);
            Text tabText = Plain("Text", tab.transform, font, 28f, 0f, 180f, 58f, 24, TextAnchor.MiddleLeft, Cream);
            tabText.text = names[i];
            Hot(tp, tab, EwTablet.KindTab, i, true);
            tp.tabFrames[i] = tab;
            tp.tabTexts[i] = tabText;
        }
        tp.title = Plain("Title", rect, font, 248f, 30f, 900f, 80f, 64, TextAnchor.UpperLeft, Cream);
        tp.title.text = "ABILITIES";
        Image close = Box("Close", rect, white, 1404f, 40f, 156f, 56f, Ink3);
        Box("Back", close.transform, white, 2f, 2f, 152f, 52f, Ink);
        Plain("Text", close.transform, font, 0f, 0f, 156f, 58f, 24, TextAnchor.MiddleCenter, Cream).text = "CLOSE  I";
        Hot(tp, close, EwTablet.KindClose, 0, true);

        for (int i = 0; i < tp.pages.Length; i++)
        {
            RectTransform page = Group("Page" + i, rect, new Vector2(0f, 1f), Vector2.zero, new Vector2(1600f, 1000f));
            tp.pages[i] = page.gameObject;
        }
        CharacterPage(tp.pages[0].transform, font, body, white, tp);
        AbilitiesPage(tp.pages[1].transform, font, white, tp);
        GridPage(tp.pages[2].transform, font, body, white, tp.grid, tp);
        GearPage(tp.pages[3].transform, font, body, white, tp);
        QuestsPage(tp.pages[EwTablet.PageQuests].transform, font, body, white, tp);
        MapPage(tp.pages[EwTablet.PageMap].transform, font, body, white, tp);
        Later(tp.pages[6].transform, font, "PARTY AND RAID", "Your party of five, ready checks and invites. It comes with sync.");
        SettingsPage(tp.pages[7].transform, font, body, white, tp);
        EffectsPage(tp.pages[8].transform, font, body, white, tp);
        // code drop 45: the Supplies page, then the pages the stations in the world open
        SuppliesPage(tp.pages[EwTablet.PageSupplies].transform, font, body, white, tp);
        VendorPage(tp.pages[EwTablet.PageVendor].transform, font, body, white, tp);
        BankPage(tp.pages[EwTablet.PageBank].transform, font, body, white, tp);
        PostPage(tp.pages[EwTablet.PagePost].transform, font, body, white, tp);
        BoardPage(tp.pages[EwTablet.PageBoard].transform, font, body, white, tp);
        KioskPage(tp.pages[EwTablet.PageKiosk].transform, font, body, white, tp);

        // over every page: the hover card, then the icon that follows the pointer during a drag.
        // Both are measured from the board's middle, and nothing on them takes the pointer.
        HoverCard(rect, font, body, white, tp);
        DragRow(rect, font, white, tp);
        CompareCard(rect, font, body, white, tp);
        HologramFrame(rect, white, tp);
        return holder;
    }

    private static readonly Color HoloLine = new Color(0.56f, 0.85f, 1f, 1f);

    private static Material HoloMaterial(string name, string shaderName)
    {
        Shader shader = Shader.Find(shaderName);
        if (shader == null) return null;
        string path = Folder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        EditorUtility.SetDirty(material);
        return material;
    }

    /// <summary>
    /// What makes the board a projection, after Borderlands 2's menus (the owner's direction of
    /// 22 November 2026): a second panel a little behind and to one side of the first, so the board
    /// has depth as the head moves; a lit edge with corner brackets; and under it the emitter and
    /// the fan of light that throws the board into the air. Nothing here can be pointed at.
    /// </summary>
    private static void HologramFrame(RectTransform rect, Sprite white, TabletParts tp)
    {
        tp.holoPanel = HoloMaterial("EwUiHologram", "Edenward/UI Hologram");
        tp.holoText = HoloMaterial("EwUiHologramText", "Edenward/UI Hologram");
        tp.holoBeam = HoloMaterial("EwUiHoloBeam", "Edenward/UI Holo Beam");
        if (tp.holoPanel == null || tp.holoText == null)
        {
            Debug.LogWarning("[Edenward] The Edenward/UI Hologram shader was not found, so the tablet is drawn solid. Check Assets/Edenward/Shaders/EwUiHologram.shader for an error and tell Claude.");
            return;
        }
        tp.holoPanel.SetFloat("_Solid", 0f);
        tp.holoText.SetFloat("_Solid", 1f);
        tp.holoText.SetVector("_Lines", new Vector4(6f, 0.1f, 0f, 0f));
        tp.holoText.SetVector("_Sweep", new Vector4(700f, 0.12f, 0.012f, 0f));

        // the panel behind: drawn first, 3 cm back, so it slides against the board as the head moves
        Image ghost = Box("Ghost", rect, white, 26f, 22f, 1600f, 1000f, InkDeep);
        ghost.transform.SetAsFirstSibling();
        ghost.rectTransform.localPosition += new Vector3(0f, 0f, 30f);
        Image rail = Box("GhostRail", rect, white, -34f, 90f, 22f, 820f, Ink3);
        rail.transform.SetAsFirstSibling();
        rail.rectTransform.localPosition += new Vector3(0f, 0f, 30f);

        // the lit edge and its corner brackets
        Box("EdgeTop", rect, white, 0f, -5f, 1600f, 3f, HoloLine);
        Box("EdgeBottom", rect, white, 0f, 1002f, 1600f, 3f, HoloLine);
        Box("EdgeLeft", rect, white, -5f, 0f, 3f, 1000f, HoloLine);
        Box("EdgeRight", rect, white, 1602f, 0f, 3f, 1000f, HoloLine);
        float[] cornerX = { -16f, 1616f, -16f, 1616f };
        float[] cornerY = { -16f, -16f, 1016f, 1016f };
        for (int i = 0; i < 4; i++)
        {
            bool right = i % 2 == 1;
            bool low = i >= 2;
            Box("Corner" + i + "a", rect, white, right ? cornerX[i] - 64f : cornerX[i], low ? cornerY[i] - 8f : cornerY[i], 64f, 8f, Cream);
            Box("Corner" + i + "b", rect, white, right ? cornerX[i] - 8f : cornerX[i], low ? cornerY[i] - 64f : cornerY[i], 8f, 64f, Cream);
        }
        // a few ticks along the top, as a readout has
        for (int i = 0; i < 12; i++) Box("Tick" + i, rect, white, 1120f + i * 22f, -14f, i % 4 == 0 ? 12f : 6f, 5f, HoloLine);

        // the emitter under the board and the light it throws
        if (tp.holoBeam != null)
        {
            // the shader shapes the fan from the picture's own corners: the board's width at the top, the emitter's at the bottom
            tp.holoBeam.SetColor("_Color", Color.white);
            Image beam = Box("Beam", rect, white, 0f, 1006f, 1600f, 210f, new Color(0.45f, 0.8f, 1f, 0.55f));
            beam.material = tp.holoBeam;
        }
        Box("Emitter", rect, white, 716f, 1212f, 168f, 14f, Cream);
        Box("EmitterLensL", rect, white, 742f, 1204f, 30f, 8f, HoloLine);
        Box("EmitterLensR", rect, white, 828f, 1204f, 30f, 8f, HoloLine);
    }

    /// <summary>
    /// Gives every picture and every piece of text on the board the hologram's material. Pictures
    /// drawn dark turn to glass; text never does. Called last, once everything is on the board.
    /// </summary>
    private static void HologramPaint(TabletParts tp)
    {
        if (tp.canvas == null || tp.holoPanel == null || tp.holoText == null) return;
        Graphic[] all = tp.canvas.GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < all.Length; i++)
        {
            Graphic g = all[i];
            if (g.name == "Beam") continue;
            g.material = g is Text ? tp.holoText : tp.holoPanel;
        }
    }

    /// <summary>
    /// The Abilities page as on the design canvas: the twenty abilities as rows in three columns,
    /// and along the bottom the two hands as dots, what is always on, and where an ability is
    /// taken off. A hand's wheel is a disc over the page that EwTablet shows while an ability is
    /// carried onto that hand.
    /// </summary>
    private static void AbilitiesPage(Transform page, Font font, Sprite white, TabletParts tp)
    {
        Sprite disc = UiSprite("EwUi_disc");
        string[] keys = EwAbilityPage.Key();
        string[] names = EwAbilityPage.Name();
        string[] does = EwAbilityPage.Does();
        string[] role = EwAbilityPage.Role();
        int[] group = EwAbilityPage.Group();
        int[] classOf = EwAbilityPage.ClassOf();
        string[] tableNames = EwAbilityTable.Name();
        int[] tableSlots = EwAbilityTable.Slot();

        // along the top: the class and level, the tier points left, the button that resets tiers, and what each colour means
        Image classChip = Box("ClassChip", page, white, 508f, 50f, 240f, 44f, Ink3);
        Box("Back", classChip.transform, white, 2f, 2f, 236f, 40f, Ink);
        tp.classText = Plain("Text", classChip.transform, font, 0f, 0f, 240f, 46f, 22, TextAnchor.MiddleCenter, Cream);
        tp.classText.text = "GUNSLINGER";
        tp.pointsFrame = Box("PointsChip", page, white, 758f, 50f, 300f, 44f, Ink3);
        tp.pointsBack = Box("Back", tp.pointsFrame.transform, white, 2f, 2f, 296f, 40f, Ink);
        tp.pointsText = Plain("Text", tp.pointsFrame.transform, font, 0f, 0f, 300f, 46f, 22, TextAnchor.MiddleCenter, Mute);
        Image reset = Box("ResetTiers", page, white, 1068f, 50f, 172f, 44f, Ink3);
        Box("Back", reset.transform, white, 2f, 2f, 168f, 40f, Ink);
        Plain("Text", reset.transform, font, 0f, 0f, 172f, 46f, 20, TextAnchor.MiddleCenter, Cream).text = "RESET TIERS";
        Hot(tp, reset, EwTablet.KindReset, 0, true);
        string[] legend = { "DAMAGE", "HEALING", "PROTECTION", "CONTROL", "CHARGE", "MOVEMENT" };
        string[] legendKey = { "line_shot", "suture_spray", "kevlar_mist", "jolt_round", "hot_reload", "quickstep" };
        float legendX = 248f;
        for (int i = 0; i < legend.Length; i++)
        {
            Box("Legend" + i, page, white, legendX, 104f, 12f, 12f, KindColour(legendKey[i]));
            Plain("LegendText" + i, page, font, legendX + 18f, 101f, 120f, 18f, 15, TextAnchor.UpperLeft, Mute).text = legend[i];
            legendX += 30f + legend[i].Length * 9f;
        }

        // each class's twenty, by group, in a box of its own over the whole page: the tablet shows the class in play
        Transform[] classParent = new Transform[EwClassData.Count];
        string[] classNames = EwClassData.Name();
        for (int c = 0; c < EwClassData.Count; c++)
        {
            GameObject holder = new GameObject(classNames[c].Substring(0, 1) + classNames[c].Substring(1).ToLower() + "Rows", typeof(RectTransform));
            RectTransform hr = holder.GetComponent<RectTransform>();
            hr.SetParent(page, false);
            hr.anchorMin = Vector2.zero;
            hr.anchorMax = Vector2.one;
            hr.pivot = new Vector2(0f, 1f);
            hr.offsetMin = Vector2.zero;
            hr.offsetMax = Vector2.zero;
            classParent[c] = hr;
            tp.classRows[c] = holder;
        }
        float[] columnX = { 248f, 696f, 1144f };
        string[] groupNames = { "ASSAULT", "SUPPORT", "UTILITY" };
        int[] inGroup = new int[EwClassData.Count * 3];
        for (int i = 0; i < EwAbilityPage.COUNT; i++)
        {
            int cls = Mathf.Clamp(classOf[i], 0, EwClassData.Count - 1);
            int g = group[i];
            float x = columnX[g];
            float top = 166f + inGroup[cls * 3 + g] * 84f;
            inGroup[cls * 3 + g] += 1;
            bool built = false;
            for (int ab = 1; ab < tableNames.Length; ab++)
            {
                if (tableSlots[ab] == EwAbilityTable.SLOT_WHEEL && tableNames[ab].ToUpper() == names[i]) built = true;
            }
            Color colour = KindColour(keys[i]);
            Sprite picture = UiSprite("EwIcon_" + keys[i]);

            // what is pointed at stays still; the row is drawn in a box inside it that lifts under the pointer
            Image hole = Box("Row" + i, classParent[cls], white, x, top, 424f, 76f, Clear);
            RectTransform lift = Lift(hole.rectTransform, 424f, 76f);
            Image shadow = Box("Shadow", lift, white, 6f, 6f, 424f, 76f, ShadowColour);
            shadow.enabled = false;
            Image frame = Box("Frame", lift, white, 0f, 0f, 424f, 76f, Ink3);
            Transform r = frame.transform;
            Box("Back", r, white, 2f, 2f, 420f, 72f, built ? Ink2 : InkDeep);
            Image slot = Box("Slot", r, white, 8f, 9f, 58f, 58f, Ink);
            Box("SlotBack", slot.transform, white, 3f, 3f, 52f, 52f, InkDeep);
            Image icon = Box("Icon", slot.transform, picture, 11f, 11f, 36f, 36f, built ? colour : new Color(colour.r, colour.g, colour.b, 0.4f));
            icon.preserveAspect = true;
            GameObject chipObject;
            tp.rowKeyTexts[i] = KeyChip(r, font, white, 5f, -3f, "0", out chipObject);
            chipObject.SetActive(false);
            tp.rowKeyChips[i] = chipObject;
            Plain("Name", r, font, 78f, 14f, 176f, 24f, 20, TextAnchor.UpperLeft, built ? Cream : Mute).text = names[i];
            if (built)
            {
                Plain("Does", r, font, 78f, 44f, 100f, 18f, 15, TextAnchor.UpperLeft, colour).text = does[i];
                Plain("Role", r, font, 78f + does[i].Length * 9f + 10f, 44f, 120f, 18f, 15, TextAnchor.UpperLeft, Mute).text = role[i];
            }
            else
            {
                Plain("Role", r, font, 78f, 44f, 176f, 18f, 15, TextAnchor.UpperLeft, Mute).text = "NOT IN THE GAME YET";
            }
            for (int k = 0; k < 4; k++)
            {
                Image tier = Box("Tier" + (k + 1), r, white, 255f + k * 27f, 26f, 24f, 24f, Ink3);
                tp.tierBacks[i * 4 + k] = Box("Back", tier.transform, white, 2f, 2f, 20f, 20f, built ? Ink2 : InkDeep);
                tp.tierNumbers[i * 4 + k] = Plain("Number", tier.transform, font, 0f, 0f, 24f, 26f, 15, TextAnchor.MiddleCenter, Mute);
                tp.tierNumbers[i * 4 + k].text = (k + 1).ToString();
                tp.tierFrames[i * 4 + k] = tier;
            }
            // the button that buys the next tier, gold while a point can be spent on it
            Image buy = Box("Buy", r, white, 372f, 16f, 44f, 44f, Ink3);
            tp.buyBacks[i] = Box("Back", buy.transform, white, 2f, 2f, 40f, 40f, built ? Ink2 : InkDeep);
            tp.buyTexts[i] = Plain("Plus", buy.transform, font, 0f, 0f, 44f, 46f, 30, TextAnchor.MiddleCenter, new Color(0.725f, 0.69f, 0.635f, 0.45f));
            tp.buyTexts[i].text = "+";
            tp.buyFrames[i] = buy;

            Hot(tp, hole, EwTablet.KindRow, i, false);
            // the buy button's own spot, made after the row's so it lies over it and wins
            Image buyHit = Box("BuyHit", hole.rectTransform, white, 372f, 16f, 44f, 44f, Clear);
            Hot(tp, buyHit, EwTablet.KindBuy, i, false);
            tp.rowFrames[i] = frame;
            tp.rowLifts[i] = lift;
            tp.rowShadows[i] = shadow;
            tp.rowHoles[i] = hole;
            tp.rowIcons[i] = picture;
            tp.rowColours[i] = colour;
        }
        for (int c = 0; c < EwClassData.Count; c++)
        {
            for (int g = 0; g < 3; g++)
            {
                Plain("Group" + g, classParent[c], font, columnX[g], 126f, 300f, 28f, 24, TextAnchor.UpperLeft, Cream).text = groupNames[g] + "  " + inGroup[c * 3 + g];
            }
        }
        for (int c = 1; c < EwClassData.Count; c++) tp.classRows[c].SetActive(false);

        // the bottom of the page
        Box("Rule", page, white, 248f, 848f, 1320f, 2f, Ink3);
        Plain("AlwaysOn", page, font, 560f, 860f, 300f, 18f, 15, TextAnchor.UpperCenter, Mute).text = "ALWAYS ON";
        string[] fixedKeys = { "quick_draw", "quickstep", "overdrive" };
        string[] fixedNames = { "QUICK DRAW", "QUICKSTEP", "OVERDRIVE" };
        string[] fixedChips = { null, "SHIFT", "R" };
        for (int j = 0; j < 3; j++)
        {
            float x = 560f + j * 102f;
            Image slot = Box("Fixed" + j, page, white, x + 20f, 886f, 56f, 56f, Ink3);
            Box("Back", slot.transform, white, 3f, 3f, 50f, 50f, InkDeep);
            Image icon = Box("Icon", slot.transform, UiSprite("EwIcon_" + fixedKeys[j]), 11f, 11f, 34f, 34f, KindColour(fixedKeys[j]));
            icon.preserveAspect = true;
            if (fixedChips[j] != null)
            {
                GameObject unused;
                KeyChip(slot.transform, font, white, -3f, -11f, fixedChips[j], out unused);
            }
            Plain("FixedName" + j, page, font, x, 948f, 96f, 18f, 15, TextAnchor.UpperCenter, Cream).text = fixedNames[j];
        }
        tp.takeOffFrame = Box("TakeOff", page, white, 900f, 870f, 356f, 96f, Ink3);
        Box("Back", tp.takeOffFrame.transform, white, 2f, 2f, 352f, 92f, InkDeep);
        tp.takeOffText = Plain("Text", tp.takeOffFrame.transform, font, 16f, 8f, 324f, 80f, 17, TextAnchor.MiddleCenter, Mute);
        tp.takeOffText.horizontalOverflow = HorizontalWrapMode.Wrap;
        Hot(tp, tp.takeOffFrame, EwTablet.KindTakeOff, 0, false);

        // a wheel that is open sits over the page, which dims behind it
        Image dim = Box("Backdrop", page, white, 0f, 0f, 1600f, 1000f, new Color(0.082f, 0.071f, 0.09f, 0.35f));
        tp.backdrop = dim.gameObject;
        dim.gameObject.SetActive(false);

        float[] degrees = { 0f, 90f, 270f, 180f };       // up, right, left, down
        string[] placeKeys = { "1", "2", "3", "4", "5", "6", "7", "8" };
        Color discColour = new Color(0.082f, 0.071f, 0.09f, 0.97f);

        // the hands at rest. The main arm is on the right of the page and the off arm on the left.
        for (int arm = 0; arm < 2; arm++)
        {
            float cx = arm == 0 ? 1378f : 438f;
            RectTransform hand = Group("Hand" + arm, page, new Vector2(0f, 1f), Vector2.zero, new Vector2(1600f, 1000f));
            for (int place = 0; place < 4; place++)
            {
                float a = degrees[place] * Mathf.Deg2Rad;
                Image lit;
                Round("Mini" + place, hand, disc, cx + 44f * Mathf.Sin(a), 912f - 44f * Mathf.Cos(a), 10f, 2f, Cream, Ink, out lit);
                tp.handMinis[arm * 4 + place] = lit;
            }
            Image inner;
            Image dot = Round("Dot", hand, disc, cx, 912f, 56f, 4f, Cream, arm == 0 ? Cream : Ink, out inner);
            tp.handLetters[arm] = Plain("Letter", dot.transform, font, 0f, 0f, 56f, 58f, 26, TextAnchor.MiddleCenter, arm == 0 ? Ink : Cream);
            tp.handLetters[arm].text = arm == 0 ? "R" : "L";
            Hot(tp, dot, EwTablet.KindHand, arm, true);
            float wordsX = arm == 0 ? cx + 66f : cx - 66f - 160f;
            TextAnchor align = arm == 0 ? TextAnchor.UpperLeft : TextAnchor.UpperRight;
            Plain("Title", hand, font, wordsX, 872f, 150f, 30f, 26, align, Cream).text = arm == 0 ? "MAIN ARM" : "OFF ARM";
            tp.handSides[arm] = Plain("Side", hand, font, wordsX, 906f, 160f, 20f, 16, align, Mute);
            tp.handHints[arm] = Plain("Hint", hand, font, wordsX, 929f, 160f, 20f, 16, align, Mute);
            tp.handRoots[arm] = hand.gameObject;
        }

        // the wheels, made after the hands so they lie over everything else on the page
        for (int arm = 0; arm < 2; arm++)
        {
            float cx = arm == 0 ? 1378f : 438f;
            RectTransform wheel = Group("Wheel" + arm, page, new Vector2(0f, 1f), Vector2.zero, new Vector2(1600f, 1000f));
            Image discInner;
            Image discFrame = Round("Disc", wheel, disc, cx, 760f, 384f, 2f, Cream, discColour, out discInner);
            Hot(tp, discFrame, EwTablet.KindDisc, arm, false);
            Image ringInner;
            Round("Ring", wheel, disc, cx, 760f, 258f, 2f, Ink3, discColour, out ringInner);
            Image title = Box("Title", wheel, white, cx - 120f, 555f, 240f, 28f, Cream);
            tp.wheelTitles[arm] = Plain("Text", title.transform, font, 0f, 0f, 240f, 30f, 18, TextAnchor.MiddleCenter, Ink);
            Image middleInner;
            Image middle = Round("Middle", wheel, disc, cx, 760f, 48f, 4f, Cream, arm == 0 ? Cream : Ink, out middleInner);
            tp.wheelLetters[arm] = Plain("Letter", middle.transform, font, 0f, 0f, 48f, 50f, 24, TextAnchor.MiddleCenter, arm == 0 ? Ink : Cream);
            for (int place = 0; place < 4; place++)
            {
                int i = arm * 4 + place;
                float a = degrees[place] * Mathf.Deg2Rad;
                float px = cx + 128f * Mathf.Sin(a);
                float py = 760f - 128f * Mathf.Cos(a);
                Image hole = Box("Place" + i, wheel, white, px - 42f, py - 42f, 84f, 84f, Clear);
                RectTransform lift = Lift(hole.rectTransform, 84f, 84f);
                Image shadow = Box("Shadow", lift, disc, 5f, 5f, 84f, 84f, ShadowColour);
                shadow.enabled = false;
                Image frame = Box("Frame", lift, disc, 0f, 0f, 84f, 84f, Ink3);
                Box("Inner", frame.transform, disc, 3f, 3f, 78f, 78f, Ink2);
                Image icon = Box("Icon", frame.transform, null, 17f, 17f, 50f, 50f, Cream);
                icon.preserveAspect = true;
                icon.enabled = false;
                GameObject unused;
                KeyChip(frame.transform, font, white, -3f, -8f, placeKeys[i], out unused);
                Text name = Plain("Name" + i, wheel, font, px - 60f, py + 45f, 120f, 34f, 15, TextAnchor.UpperCenter, Cream);
                name.lineSpacing = 0.9f;
                Hot(tp, hole, EwTablet.KindPlace, i, false);
                tp.placeFrames[i] = frame;
                tp.placeLifts[i] = lift;
                tp.placeShadows[i] = shadow;
                tp.placeIcons[i] = icon;
                tp.placeNames[i] = name;
            }
            tp.wheelRoots[arm] = wheel.gameObject;
        }
    }

    /// <summary>
    /// What follows the pointer while an ability is carried: the row shrunk to its icon, name and
    /// what it does, 264 by 76, without the tiers and the buy button, tipped a little, with a
    /// shadow. EwTablet fills it with the carried ability.
    /// </summary>
    private static void DragRow(RectTransform board, Font font, Sprite white, TabletParts tp)
    {
        RectTransform row = Group("DragRow", board, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(264f, 76f));
        row.localRotation = Quaternion.Euler(0f, 0f, 1.5f);
        Box("Shadow", row, white, 8f, 8f, 264f, 76f, ShadowColour);
        Image frame = Box("Frame", row, white, 0f, 0f, 264f, 76f, Cream);
        Transform r = frame.transform;
        Box("Back", r, white, 2f, 2f, 260f, 72f, Ink2);
        Image slot = Box("Slot", r, white, 8f, 9f, 58f, 58f, Ink);
        Box("SlotBack", slot.transform, white, 3f, 3f, 52f, 52f, InkDeep);
        tp.dragIcon = Box("Icon", slot.transform, null, 11f, 11f, 36f, 36f, Cream);
        tp.dragIcon.preserveAspect = true;
        tp.dragName = Plain("Name", r, font, 78f, 14f, 176f, 24f, 20, TextAnchor.UpperLeft, Cream);
        tp.dragDoes = Plain("Does", r, font, 78f, 44f, 176f, 18f, 15, TextAnchor.UpperLeft, Cream);
        tp.dragRow = row.gameObject;
        row.gameObject.SetActive(false);
    }

    /// <summary>
    /// The comparison, 560 by 352: the carried ability and the one in the place under the pointer,
    /// side by side, with the stats in rows between them, and a line that says what letting go
    /// will do. The shorter cooldown shows in green.
    /// </summary>
    private static void CompareCard(RectTransform board, Font font, Font body, Sprite white, TabletParts tp)
    {
        RectTransform card = Group("CompareCard", board, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 352f));
        card.pivot = new Vector2(0f, 1f);
        Box("Shadow", card, white, 8f, 8f, 560f, 352f, ShadowColour);
        Box("Edge", card, white, 0f, 0f, 560f, 352f, Cream);
        Box("Back", card, white, 2f, 2f, 556f, 348f, Ink2);
        Plain("Title", card, font, 20f, 16f, 100f, 24f, 22, TextAnchor.UpperLeft, Cream).text = "COMPARE";
        string[] heads = { "CARRYING", "IN THIS PLACE" };
        for (int side = 0; side < 2; side++)
        {
            float x = 130f + side * 215f;
            Plain("Head" + side, card, font, x, 18f, 205f, 18f, 15, TextAnchor.UpperLeft, Mute).text = heads[side];
            Image slot = Box("Slot" + side, card, white, x, 42f, 52f, 52f, Ink);
            Box("Back", slot.transform, white, 3f, 3f, 46f, 46f, InkDeep);
            tp.compareIcons[side] = Box("Icon", slot.transform, null, 9f, 9f, 34f, 34f, Cream);
            tp.compareIcons[side].preserveAspect = true;
            tp.compareNames[side] = Plain("Name" + side, card, font, x + 62f, 46f, 150f, 22f, 18, TextAnchor.UpperLeft, Cream);
            tp.compareDoes[side] = Plain("Does" + side, card, font, x + 62f, 72f, 150f, 18f, 15, TextAnchor.UpperLeft, Cream);
        }
        Box("Rule", card, white, 20f, 106f, 520f, 2f, Ink3);
        string[] stats = { "ROLE", "COOLDOWN", "CHARGE", "SHAPE" };
        for (int s = 0; s < 4; s++)
        {
            float top = 118f + s * 26f;
            Plain("Stat" + s, card, font, 20f, top, 105f, 20f, 16, TextAnchor.UpperLeft, Mute).text = stats[s];
            for (int side = 0; side < 2; side++)
            {
                Text value = Plain("Value" + s + side, card, font, 130f + side * 215f, top, 205f, 20f, 16, TextAnchor.UpperLeft, Cream);
                if (s == 0) tp.compareRoles[side] = value;
                else if (s == 1) tp.compareCooldowns[side] = value;
                else if (s == 2) tp.compareCharges[side] = value;
                else tp.compareShapes[side] = value;
            }
        }
        Box("Rule2", card, white, 20f, 226f, 520f, 2f, Ink3);
        Plain("DoesLabel", card, font, 20f, 236f, 105f, 20f, 16, TextAnchor.UpperLeft, Mute).text = "WHAT IT DOES";
        for (int side = 0; side < 2; side++)
        {
            Text words = Plain("Words" + side, card, body, 130f + side * 215f, 236f, 200f, 72f, 14, TextAnchor.UpperLeft, Cream);
            words.horizontalOverflow = HorizontalWrapMode.Wrap;
            words.lineSpacing = 1.05f;
            tp.compareWords[side] = words;
        }
        Image foot = Box("Foot", card, white, 2f, 312f, 556f, 38f, Ink);
        tp.compareAction = Plain("Action", foot.transform, font, 18f, 0f, 520f, 40f, 16, TextAnchor.MiddleLeft, Cream);
        tp.compareCard = card.gameObject;
        card.gameObject.SetActive(false);
    }

    /// <summary>
    /// The hover card: a placeholder clip, the ability's name, what it does, and its numbers.
    /// The clip is the ability's shape growing from where the ability starts, one object for each
    /// kind of shape. The recorded clip of the real ability goes on the stage later.
    /// </summary>
    private static void HoverCard(RectTransform board, Font font, Font body, Sprite white, TabletParts tp)
    {
        Sprite disc = UiSprite("EwUi_disc");
        RectTransform card = Group("HoverCard", board, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(356f, 508f));
        card.pivot = new Vector2(0f, 1f);
        Box("Edge", card, white, 0f, 0f, 356f, 508f, Cream);
        Box("Back", card, white, 2f, 2f, 352f, 504f, Ink2);

        Image stage = Box("Stage", card, white, 14f, 14f, 328f, 180f, new Color(0.365f, 0.439f, 0.333f, 1f));
        stage.gameObject.AddComponent<RectMask2D>();
        Sprite[] shapes = { white, UiSprite("EwUi_cone"), disc, disc, UiSprite("EwUi_ring"), null };
        // each clip: the shape's left, top, width and height on the stage, then where the player's dot is
        float[] shapeX = { 152f, 89f, 99f, 124f, 94f, 116f };
        float[] shapeTop = { 22f, 28f, 25f, 22f, 20f, 42f };
        float[] shapeW = { 24f, 150f, 130f, 80f, 140f, 96f };
        float[] shapeH = { 136f, 130f, 130f, 80f, 140f, 96f };
        float[] dotTop = { 153f, 153f, 85f, 153f, 85f, -40f };
        for (int i = 0; i < 6; i++)
        {
            RectTransform clip = Group("Clip" + i, stage.transform, new Vector2(0f, 1f), Vector2.zero, new Vector2(328f, 180f));
            Image outline = Box("Outline", clip, shapes[i], shapeX[i], shapeTop[i], shapeW[i], shapeH[i], new Color(1f, 1f, 1f, 0.22f));
            outline.preserveAspect = i == 5;
            tp.clipOutlines[i] = outline;
            if (i == 5)
            {
                Repivot(outline.rectTransform, new Vector2(0.5f, 0.5f));       // the icon pulses about its middle
            }
            else
            {
                Image fill = Box("Fill", clip, shapes[i], shapeX[i], shapeTop[i], shapeW[i], shapeH[i], Cream);
                // a line and a cone grow from the player at the bottom; a circle and a ring grow from their middle
                Repivot(fill.rectTransform, i <= 1 ? new Vector2(0.5f, 0f) : new Vector2(0.5f, 0.5f));
                tp.clipFills[i] = fill;
                Image dotInner;
                Round("Player", clip, disc, 164f, dotTop[i] + 5f, 10f, 2f, Ink, Cream, out dotInner);
            }
            tp.clipRoots[i] = clip.gameObject;
            clip.gameObject.SetActive(false);
        }
        Image tag = Box("Tag", stage.transform, white, 0f, 0f, 196f, 22f, Ink);
        Plain("Text", tag.transform, font, 8f, 0f, 188f, 24f, 15, TextAnchor.MiddleLeft, Cream).text = "PLACEHOLDER ANIMATION";

        tp.cardName = Plain("Name", card, font, 14f, 204f, 328f, 36f, 32, TextAnchor.UpperLeft, Cream);
        tp.cardDoes = Plain("Does", card, font, 14f, 244f, 150f, 20f, 17, TextAnchor.UpperLeft, Cream);
        tp.cardRole = Plain("Role", card, font, 14f, 244f, 328f, 20f, 17, TextAnchor.UpperRight, Mute);
        tp.cardWords = Plain("Words", card, body, 14f, 272f, 328f, 70f, 16, TextAnchor.UpperLeft, Cream);
        tp.cardWords.horizontalOverflow = HorizontalWrapMode.Wrap;
        tp.cardWords.lineSpacing = 1.1f;
        string[] stats = { "COOLDOWN", "CHARGE", "SHAPE", "TIER" };
        Text[] values = new Text[4];
        for (int i = 0; i < 4; i++)
        {
            Plain("Stat" + i, card, font, 14f, 348f + i * 24f, 100f, 20f, 17, TextAnchor.UpperLeft, Mute).text = stats[i];
            values[i] = Plain("Value" + i, card, font, 118f, 348f + i * 24f, 224f, 20f, 17, TextAnchor.UpperLeft, Cream);
        }
        tp.cardCooldown = values[0];
        tp.cardCharge = values[1];
        tp.cardShape = values[2];
        tp.cardTier = values[3];
        tp.cardNext = Plain("Next", card, body, 14f, 448f, 328f, 56f, 15, TextAnchor.UpperLeft, ChargeGold);
        tp.cardNext.horizontalOverflow = HorizontalWrapMode.Wrap;
        tp.cardNext.lineSpacing = 1.05f;
        tp.card = card.gameObject;
    }

    /// <summary>
    /// The Effects page: what is on the player now, as a list, the way Destiny 2 lists buffs and
    /// debuffs: an icon, the time left before the name, the name, BUFF or DEBUFF, and a line on what
    /// it does. EwTablet fills the rows from the combat manager and hides the ones not in use.
    /// </summary>
    private static void EffectsPage(Transform page, Font font, Font body, Sprite white, TabletParts tp)
    {
        Head(page, font, white, 248f, 120f, 1312f, "WHAT IS ON YOU");
        Plain("Hint", page, font, 760f, 124f, 800f, 30f, 18, TextAnchor.UpperRight, Mute).text = "DEBUFFS FIRST, THEN BUFFS. TIMES COUNT DOWN.";
        tp.effectsEmpty = Plain("Empty", page, font, 248f, 420f, 1312f, 50f, 30, TextAnchor.MiddleCenter, Mute);
        tp.effectsEmpty.text = "NO BUFFS OR DEBUFFS RIGHT NOW";
        tp.effectBlank = UiSprite("EwUi_diamond");
        for (int i = 0; i < 10; i++)
        {
            float top = 172f + i * 80f;
            Image frame = Box("Effect" + i, page, white, 248f, top, 1312f, 72f, Ink3);
            Transform r = frame.transform;
            Box("Back", r, white, 2f, 2f, 1308f, 68f, Ink);
            Image slot = Box("Slot", r, white, 8f, 8f, 56f, 56f, InkDeep);
            Image icon = Box("Icon", slot.transform, white, 10f, 10f, 36f, 36f, Cream);
            icon.preserveAspect = true;
            tp.effectIcons[i] = icon;
            tp.effectTimes[i] = Plain("Time", r, font, 76f, 8f, 96f, 30f, 22, TextAnchor.UpperLeft, ChargeGold);
            tp.effectNames[i] = Plain("Name", r, font, 176f, 8f, 760f, 30f, 22, TextAnchor.UpperLeft, Cream);
            tp.effectKinds[i] = Plain("Kind", r, font, 1150f, 8f, 150f, 30f, 18, TextAnchor.UpperRight, Mute);
            tp.effectWords[i] = Plain("Words", r, body, 76f, 38f, 1224f, 30f, 18, TextAnchor.UpperLeft, Mute);
            tp.effectFrames[i] = frame;
            tp.effectRows[i] = frame.gameObject;
            frame.gameObject.SetActive(false);
        }
        string[] keys = AbilityKeys();
        tp.abilityIcons = new Sprite[keys.Length];
        for (int ab = 1; ab < keys.Length; ab++) tp.abilityIcons[ab] = UiSprite("EwIcon_" + keys[ab]);
    }

    private static void Later(Transform page, Font font, string heading, string words)
    {
        Plain("Heading", page, font, 248f, 380f, 1312f, 50f, 44, TextAnchor.MiddleCenter, Mute).text = heading;
        Plain("Words", page, font, 448f, 450f, 912f, 80f, 24, TextAnchor.UpperCenter, Mute).text = words.ToUpper();
        Plain("NotYet", page, font, 248f, 560f, 1312f, 40f, 24, TextAnchor.MiddleCenter, ChargeGold).text = "NOT BUILT YET";
    }

    /// <summary>
    /// The Character page as on the design canvas: who you are, the class in play and the others,
    /// and the stats with the account's characters. Names, level and stats are read in play;
    /// what waits for its system is drawn dim and says so.
    /// </summary>
    private static void CharacterPage(Transform page, Font font, Font body, Sprite white, TabletParts tp)
    {
        const float W = 424f;
        float c0 = 248f;
        float c1 = 696f;
        float c2 = 1144f;
        Image inside;

        // who you are
        Head(page, font, white, c0, 150f, W, "WHO YOU ARE");
        Box("Crest", page, UiSprite("EwUi_crest_outlaws"), c0, 200f, 84f, 84f, Color.white);
        tp.charName = Plain("Name", page, font, c0 + 102f, 206f, W - 102f, 50f, 44, TextAnchor.UpperLeft, Cream);
        tp.charName.horizontalOverflow = HorizontalWrapMode.Wrap;
        tp.charName.resizeTextForBestFit = true;
        tp.charName.resizeTextMinSize = 22;
        tp.charName.resizeTextMaxSize = 44;
        tp.charName.text = "PLAYER ONE";
        Plain("Title", page, font, c0 + 102f, 258f, W - 102f, 24f, 20, TextAnchor.UpperLeft, Mute).text = "NO TITLE CHOSEN";
        string[] keys = { "FACTION", "ORIGIN", "ITS PLACE" };
        string[] values = { "OUTLAWS", "DRIFTBORN", "THE TECHNICIAN" };
        for (int i = 0; i < 3; i++)
        {
            Plain("Key" + i, page, font, c0, 326f + i * 32f, 150f, 24f, 20, TextAnchor.UpperLeft, Mute).text = keys[i];
            Plain("Value" + i, page, font, c0 + 160f, 326f + i * 32f, W - 160f, 24f, 20, TextAnchor.UpperLeft, Cream).text = values[i];
        }
        Edged("Kit", page, white, c0, 440f, W, 236f, Ink3, Ink2, out inside);
        Plain("KitName", page, font, c0 + 20f, 458f, 300f, 26f, 22, TextAnchor.UpperLeft, Cream).text = "ORIGIN KIT: FLEET";
        Plain("KitLater", page, font, c0 + 230f, 462f, W - 250f, 20f, 15, TextAnchor.UpperRight, ChargeGold).text = "NOT BUILT YET";
        Plain("PassiveWord", page, font, c0 + 20f, 494f, W - 40f, 18f, 15, TextAnchor.UpperLeft, Mute).text = "PASSIVE, OUT OF COMBAT";
        Wrapped("Passive", page, body, c0 + 20f, 514f, W - 40f, 24f, 17, TextAnchor.UpperLeft, Cream).text = "Sprint starts at once.";
        Plain("AbilityWord", page, font, c0 + 20f, 548f, W - 40f, 18f, 15, TextAnchor.UpperLeft, Mute).text = "ABILITY, 3 MINUTE COOLDOWN";
        Wrapped("Ability", page, body, c0 + 20f, 568f, W - 40f, 24f, 17, TextAnchor.UpperLeft, Cream).text = "Both dash charges refill at once.";
        Wrapped("KitNote", page, body, c0 + 20f, 604f, W - 40f, 60f, 15, TextAnchor.UpperLeft, Mute).text =
            "An origin gives no power in a fight. Change it for free at the kiosk in the Landing.";
        string[] buttons = { "CHOOSE A TITLE", "HIDE MY TOKEN" };
        for (int b = 0; b < 2; b++)
        {
            Image button = Edged("Button" + b, page, white, c0 + b * 212f, 700f, 200f, 48f, Ink3, Ink, out inside);
            Plain("Text", button.transform, font, 0f, 0f, 200f, 50f, 20, TextAnchor.MiddleCenter, Mute).text = buttons[b];
        }
        Wrapped("CrestNote", page, body, c0, 766f, W, 60f, 15, TextAnchor.UpperLeft, Mute).text =
            "Your crest and token show your faction and origin to everyone. No skin or effect can hide a crest. Titles and tokens are not built yet.";

        // the class in play, and the others
        Head(page, font, white, c1, 150f, W, "CLASS IN PLAY");
        Image icon = Edged("ClassIcon", page, white, c1, 200f, 72f, 72f, Cream, Ink, out inside);
        tp.charClassIcon = Box("Icon", icon.transform, UiSprite("EwIcon_quick_draw"), 6f, 6f, 60f, 60f, KindColour("line_shot"));
        tp.charClassIcon.preserveAspect = true;
        tp.charClassName = Plain("Class", page, font, c1 + 88f, 206f, W - 88f, 44f, 40, TextAnchor.UpperLeft, Cream);
        tp.charClassName.text = "GUNSLINGER";
        tp.charLevel = Plain("Level", page, font, c1 + 88f, 254f, W - 88f, 26f, 22, TextAnchor.UpperLeft, Mute);
        tp.charToLevel = Plain("ToLevel", page, font, c1, 296f, 220f, 20f, 17, TextAnchor.UpperLeft, Mute);
        Plain("XpLater", page, font, c1 + 200f, 296f, W - 200f, 20f, 17, TextAnchor.UpperRight, ChargeGold).text = "NOT BUILT YET";
        Edged("XpBar", page, white, c1, 320f, W, 18f, Ink3, InkDeep, out inside);
        Plain("RestedWord", page, font, c1, 354f, 220f, 20f, 17, TextAnchor.UpperLeft, Mute).text = "RESTED";
        Plain("RestedLater", page, font, c1 + 200f, 354f, W - 200f, 20f, 17, TextAnchor.UpperRight, ChargeGold).text = "NOT BUILT YET";
        Edged("RestedBar", page, white, c1, 378f, W, 10f, Ink3, InkDeep, out inside);
        Wrapped("RestedNote", page, body, c1, 398f, W, 40f, 15, TextAnchor.UpperLeft, Mute).text = "Kills and runs give double experience until it is used up.";

        // every class, as Final Fantasy XIV's gear set list: a click on a row changes to that class
        Head(page, font, white, c1, 470f, W, "CLASSES");
        string[] weapons = EwClassData.Weapon();
        bool[] tank = EwClassData.Tank();
        for (int i = 0; i < EwClassData.Count; i++)
        {
            float top = 516f + i * 66f;
            Image row = Edged("ClassRow" + i, page, white, c1, top, W, 58f, Ink3, Ink, out inside);
            tp.classRowFrames[i] = row;
            tp.classRowBacks[i] = inside;
            tp.classRowNames[i] = Plain("ClassName" + i, row.transform, font, 14f, 8f, 260f, 26f, 22, TextAnchor.UpperLeft, Cream);
            tp.classRowNames[i].text = EwClassData.Name()[i];
            Plain("Weapon" + i, row.transform, body, 14f, 34f, 270f, 20f, 15, TextAnchor.UpperLeft, Mute).text = weapons[i] + (tank[i] ? ". Damage, tank" : ". Damage, healer");
            Image chip = Box("InPlay", row.transform, white, W - 90f, 19f, 76f, 20f, Cream);
            Plain("Text", chip.transform, font, 0f, 0f, 76f, 22f, 15, TextAnchor.MiddleCenter, Ink).text = "IN PLAY";
            chip.gameObject.SetActive(i == 0);
            tp.classRowChips[i] = chip.gameObject;
            tp.classRowLevels[i] = Plain("ClassLevel" + i, row.transform, font, W - 170f, 18f, 156f, 24f, 18, TextAnchor.UpperRight, Cream);
            if (i == 0) tp.charClassLevel = Plain("Level" + i, row.transform, font, 0f, 0f, 1f, 1f, 1, TextAnchor.UpperLeft, Clear);
            Hot(tp, row, EwTablet.KindClass, i, true);
        }
        Wrapped("ClassNote", page, body, c1, 920f, W, 40f, 15, TextAnchor.UpperLeft, Mute).text = "Pick a class to take up its weapon, out of combat. Each keeps its own action set, tiers and grid.";

        // what gear, tiers and the grid add up to
        Head(page, font, white, c2, 150f, W, "STATS");
        string[] stats = { "POWER", "PRECISION", "TEMPO", "FLOW", "GUARD", "HEALTH", "ARMOR", "SHIELD" };
        for (int i = 0; i < stats.Length; i++)
        {
            float top = 200f + i * 38f;
            Plain("Stat" + i, page, font, c2, top + 6f, 200f, 24f, 20, TextAnchor.UpperLeft, Mute).text = stats[i];
            tp.statValues[i] = Plain("StatValue" + i, page, font, c2 + 200f, top, W - 200f, 34f, 28, TextAnchor.UpperRight, Cream);
        }
        tp.statGrid = Wrapped("FromGrid", page, font, c2, 506f, W, 20f, 15, TextAnchor.UpperLeft, Mute);

        Head(page, font, white, c2, 540f, W, "CHARACTERS");
        for (int i = 0; i < 3; i++)
        {
            float top = 586f + i * 84f;
            if (i == 0)
            {
                Edged("Character" + i, page, white, c2, top, W, 76f, Cream, Ink2, out inside);
                Box("Crest", page, UiSprite("EwUi_crest_outlaws"), c2 + 12f, top + 18f, 40f, 40f, Color.white);
                tp.charRowName = Plain("Name", page, font, c2 + 66f, top + 14f, 260f, 26f, 22, TextAnchor.UpperLeft, Cream);
                tp.charRowLine = Plain("Line", page, body, c2 + 66f, top + 42f, 260f, 20f, 15, TextAnchor.UpperLeft, Mute);
                Image chip = Box("InPlay", page, white, c2 + W - 92f, top + 28f, 76f, 20f, Cream);
                Plain("Text", chip.transform, font, 0f, 0f, 76f, 22f, 15, TextAnchor.MiddleCenter, Ink).text = "IN PLAY";
            }
            else
            {
                Image slot = Edged("Character" + i, page, white, c2, top, W, 76f, Ink3, Ink, out inside);
                Plain("Text", slot.transform, font, 0f, 0f, W, 78f, 20, TextAnchor.MiddleCenter, Mute).text = "EMPTY SLOT";
            }
        }
        Wrapped("CharactersNote", page, body, c2, 844f, W, 40f, 15, TextAnchor.UpperLeft, Mute).text = "Three characters on an account. Switch between them in the Landing.";
    }

    /// <summary>
    /// The Settings page as on the design canvas: Comfort and Effects, Accessibility, and Interface
    /// in three columns. Every setting is a row with its name and its choices, or a bar with less and
    /// more. A setting that waits for its system says what it waits for in place of its choices.
    /// </summary>
    private static void SettingsPage(Transform page, Font font, Font body, Sprite white, TabletParts tp)
    {
        float[] columnX = { 248f, 696f, 1144f };
        const float W = 424f;
        string[] groupNames = { "COMFORT", "EFFECTS", "ACCESSIBILITY", "INTERFACE" };
        int[] groupColumn = { 0, 0, 1, 2 };
        string[] labels = EwSettingsData.Label();
        string[] options = EwSettingsData.Options();
        string[] hints = EwSettingsData.Hint();
        string[] waits = EwSettingsData.Waits();
        int[] groups = EwSettingsData.Group();
        bool[] bars = EwSettingsData.Bar();
        bool[] built = EwSettingsData.Built();
        int[] unbuilt = EwSettingsData.Unbuilt();
        Sprite disc = UiSprite("EwUi_disc");

        Wrapped("Shared", page, body, 620f, 62f, 560f, 30f, 17, TextAnchor.UpperLeft, Mute).text = "Saved for your account, so every character shares them.";
        Image inside;
        Image resetAll = Edged("ResetAll", page, white, 1240f, 48f, 150f, 48f, Ink3, Ink, out inside);
        Plain("Text", resetAll.transform, font, 0f, 0f, 150f, 50f, 20, TextAnchor.MiddleCenter, Cream).text = "RESET ALL";
        Hot(tp, resetAll, EwTablet.KindSettingsReset, 0, true);

        float[] columnY = { 150f, 150f, 150f };
        List<Image> frames = new List<Image>();
        List<Image> backs = new List<Image>();
        List<Text> texts = new List<Text>();
        List<int> optionSetting = new List<int>();
        List<int> optionChoice = new List<int>();
        for (int g = 0; g < 4; g++)
        {
            int c = groupColumn[g];
            float x = columnX[c];
            float y = columnY[c];
            Plain("Group" + g, page, font, x, y, W, 30f, 26, TextAnchor.UpperLeft, Cream).text = groupNames[g];
            Box("Rule" + g, page, white, x, y + 30f, W, 2f, Ink3);
            y += 42f;
            if (g == 3)
            {
                // where the display is rearranged
                Image edit = Box("Edit", page, white, x, y + 4f, W, 56f, ChargeGold);
                tp.editText = Plain("Text", edit.transform, font, 0f, 0f, W, 58f, 26, TextAnchor.MiddleCenter, Ink);
                tp.editText.text = "EDIT INTERFACE";
                Hot(tp, edit, EwTablet.KindEdit, 0, true);
                tp.editNote = Wrapped("EditNote", page, body, x, y + 68f, W, 50f, 15, TextAnchor.UpperLeft, Mute);
                tp.editNote.text = "Move and resize every part of the display.";
                y += 132f;
            }
            for (int k = 0; k < EwSettingsData.COUNT; k++)
            {
                if (groups[k] != g) continue;
                Plain("Name" + k, page, font, x, y, W, 24f, 20, TextAnchor.UpperLeft, built[k] ? Cream : Mute).text = labels[k];
                float top = y + 26f;
                string[] choices = options[k].Split('|');
                if (k == EwSettingsData.TELEGRAPH_SET)
                {
                    // the four colours of the chosen set: enemy, yours, ally, healing
                    for (int t = 0; t < 4; t++) tp.telegraphChips[t] = Box("Chip" + t, page, white, x + W - 76f + t * 20f, y + 2f, 16f, 16f, Cream);
                }
                else if (k == EwSettingsData.RETICLE_SHAPE)
                {
                    // the reticle as it will look, on a patch of grass
                    Image patch = Edged("Preview", page, white, x + W - 40f, y - 8f, 40f, 40f, InkDeep, new Color(0.365f, 0.439f, 0.333f, 1f), out inside);
                    RectTransform scale = Group("Scale", patch.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 26f));
                    tp.reticlePreviewScale = scale;
                    tp.reticlePreview[0] = Box("Dot", scale, disc, 9f, 9f, 8f, 8f, Cream);
                    tp.reticlePreview[1] = Box("Ring", scale, UiSprite("EwUi_reticle_ring"), 2f, 2f, 22f, 22f, Cream);
                    tp.reticlePreview[2] = Box("CrossAcross", scale, white, 2f, 11f, 22f, 4f, Cream);
                    tp.reticlePreview[3] = Box("CrossDown", scale, white, 11f, 2f, 4f, 22f, Cream);
                }
                else if (built[k] && hints[k].Length > 0)
                {
                    Plain("Hint" + k, page, body, x + 150f, y + 3f, W - 150f, 20f, 14, TextAnchor.UpperRight, Mute).text = hints[k];
                }

                if (!built[k])
                {
                    // what it waits for, in place of its choices
                    Image wait = Edged("Waits" + k, page, white, x, top, W, 44f, Ink3, Ink, out inside);
                    Plain("Text", wait.transform, font, 0f, 0f, W, 46f, 16, TextAnchor.MiddleCenter, Mute).text = waits[k];
                }
                else if (bars[k])
                {
                    Image less = Edged("Less" + k, page, white, x, top, 52f, 44f, Ink3, Ink2, out inside);
                    Plain("Text", less.transform, font, 0f, 0f, 52f, 46f, 24, TextAnchor.MiddleCenter, Cream).text = "-";
                    Hot(tp, less, EwTablet.KindSetting, k * 16 + 14, true);
                    Image more = Edged("More" + k, page, white, x + W - 52f, top, 52f, 44f, Ink3, Ink2, out inside);
                    Plain("Text", more.transform, font, 0f, 0f, 52f, 46f, 24, TextAnchor.MiddleCenter, Cream).text = "+";
                    Hot(tp, more, EwTablet.KindSetting, k * 16 + 15, true);
                    float bw = W - 2f * 52f - 2f * 6f;
                    Edged("Bar" + k, page, white, x + 58f, top, bw, 44f, Ink3, InkDeep, out inside);
                    tp.settingBars[k] = Fill(Box("Fill" + k, page, white, x + 60f, top + 2f, bw - 4f, 40f, Ink3), Image.FillMethod.Horizontal, 0);
                    tp.settingBarTexts[k] = Words("Value" + k, page, font, x + 58f, top, bw, 46f, 20, TextAnchor.MiddleCenter, Cream);
                }
                else
                {
                    int n = choices.Length;
                    float bw = (W - 6f * (n - 1)) / n;
                    for (int j = 0; j < n; j++)
                    {
                        Image back;
                        Image frame = Edged("Choice" + k + "_" + j, page, white, x + j * (bw + 6f), top, bw, 44f, Ink3, Ink2, out back);
                        Text words = Plain("Text", frame.transform, font, 0f, 0f, bw, 46f, choices[j].Length > 12 ? 16 : 18, TextAnchor.MiddleCenter, Cream);
                        words.text = choices[j];
                        bool waiting = false;
                        for (int u = 0; u < unbuilt.Length; u++) if (unbuilt[u] == k * 8 + j) waiting = true;
                        if (!waiting) Hot(tp, frame, EwTablet.KindSetting, k * 16 + j, true);
                        frames.Add(frame);
                        backs.Add(back);
                        texts.Add(words);
                        optionSetting.Add(k);
                        optionChoice.Add(j);
                    }
                }
                y += 80f;
            }
            columnY[c] = y + 18f;
        }
        tp.optionFrames = frames.ToArray();
        tp.optionBacks = backs.ToArray();
        tp.optionTexts = texts.ToArray();
        tp.optionSetting = optionSetting.ToArray();
        tp.optionChoice = optionChoice.ToArray();
    }

    /// <summary>A post that opens the tablet when used. It stands in for the off-hand gesture of VR.</summary>
    private static GameObject TabletPost(Transform under)
    {
        const float x = 4.2f;
        const float z = 0f;
        GameObject go = new GameObject("TabletPost");
        go.transform.SetParent(under, false);
        go.transform.localPosition = new Vector3(x, Height(x, z), z);
        BoxCollider box = go.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.55f, 0f);
        box.size = new Vector3(0.36f, 1.1f, 0.36f);
        GameObject post = Body(PrimitiveType.Cube, "Post", go.transform, Flat("Tablet_Post", new Color(0.2f, 0.2f, 0.24f)));
        post.transform.localPosition = new Vector3(0f, 0.5f, 0f);
        post.transform.localScale = new Vector3(0.3f, 1.0f, 0.3f);
        GameObject cap = Body(PrimitiveType.Cube, "Cap", go.transform, Unlit("Tablet_Cap", new Color(1f, 0.77f, 0.18f)));
        cap.transform.localPosition = new Vector3(0f, 1.06f, 0f);
        cap.transform.localRotation = Quaternion.Euler(20f, 0f, 0f);
        cap.transform.localScale = new Vector3(0.32f, 0.02f, 0.22f);
        return go;
    }

    /// <summary>
    /// Adds the tablet's script, and to everything that can be pointed at its own small script and
    /// an Event Trigger that tells that script when the pointer comes, goes, presses and lets go.
    /// </summary>
    private static void WireTablet(GameObject holder, GameObject post, TabletParts tp, EwCombat combat, EwHud ui, EwTelegraphs telegraphs,
        EwMainArmSwitch mainArm, GameObject meterPanel, EwHudEdit hudEdit)
    {
        EwProgramAssets.Ensure(typeof(EwTablet));
        EwProgramAssets.Ensure(typeof(EwUiButton));
        EwTablet tablet = holder.AddUdonSharpComponent<EwTablet>();
        tablet.builtVersion = EwTablet.Version;
        HologramPaint(tp);
        tablet.holoPanel = tp.holoPanel;
        tablet.holoText = tp.holoText;
        tablet.holoBeam = tp.holoBeam;
        tablet.combat = combat;
        tablet.ui = ui;
        tablet.telegraphs = telegraphs;
        tablet.mainArmSwitch = mainArm;
        tablet.meterPanel = meterPanel;
        tablet.hudEdit = hudEdit;
        tablet.root = tp.canvas;
        tablet.title = tp.title;
        tablet.vitals = tp.vitals;
        tablet.pages = tp.pages;
        tablet.tabFrames = tp.tabFrames;
        tablet.tabTexts = tp.tabTexts;
        tablet.effectRows = tp.effectRows;
        tablet.effectFrames = tp.effectFrames;
        tablet.effectIcons = tp.effectIcons;
        tablet.effectNames = tp.effectNames;
        tablet.effectTimes = tp.effectTimes;
        tablet.effectWords = tp.effectWords;
        tablet.effectKinds = tp.effectKinds;
        tablet.effectsEmpty = tp.effectsEmpty;
        tablet.abilityIcons = tp.abilityIcons;
        tablet.effectBlank = tp.effectBlank;
        tablet.rowFrames = tp.rowFrames;
        tablet.rowKeyChips = tp.rowKeyChips;
        tablet.classRows = tp.classRows;
        tablet.rowKeyTexts = tp.rowKeyTexts;
        tablet.rowIcons = tp.rowIcons;
        tablet.rowColours = tp.rowColours;
        tablet.handRoots = tp.handRoots;
        tablet.handMinis = tp.handMinis;
        tablet.handLetters = tp.handLetters;
        tablet.handSides = tp.handSides;
        tablet.handHints = tp.handHints;
        tablet.wheelRoots = tp.wheelRoots;
        tablet.wheelTitles = tp.wheelTitles;
        tablet.wheelLetters = tp.wheelLetters;
        tablet.placeFrames = tp.placeFrames;
        tablet.placeIcons = tp.placeIcons;
        tablet.placeNames = tp.placeNames;
        tablet.backdrop = tp.backdrop;
        tablet.takeOffFrame = tp.takeOffFrame;
        tablet.takeOffText = tp.takeOffText;
        tablet.card = tp.card;
        tablet.cardName = tp.cardName;
        tablet.cardDoes = tp.cardDoes;
        tablet.cardRole = tp.cardRole;
        tablet.cardWords = tp.cardWords;
        tablet.cardCooldown = tp.cardCooldown;
        tablet.cardCharge = tp.cardCharge;
        tablet.cardShape = tp.cardShape;
        tablet.cardTier = tp.cardTier;
        tablet.clipRoots = tp.clipRoots;
        tablet.clipOutlines = tp.clipOutlines;
        tablet.clipFills = tp.clipFills;
        tablet.rowLifts = tp.rowLifts;
        tablet.rowShadows = tp.rowShadows;
        tablet.rowHoles = tp.rowHoles;
        tablet.tierFrames = tp.tierFrames;
        tablet.tierBacks = tp.tierBacks;
        tablet.tierNumbers = tp.tierNumbers;
        tablet.buyFrames = tp.buyFrames;
        tablet.buyBacks = tp.buyBacks;
        tablet.buyTexts = tp.buyTexts;
        tablet.pointsFrame = tp.pointsFrame;
        tablet.pointsBack = tp.pointsBack;
        tablet.pointsText = tp.pointsText;
        tablet.cardNext = tp.cardNext;
        tablet.classText = tp.classText;
        tablet.placeLifts = tp.placeLifts;
        tablet.placeShadows = tp.placeShadows;
        tablet.dragRow = tp.dragRow;
        tablet.dragIcon = tp.dragIcon;
        tablet.dragName = tp.dragName;
        tablet.dragDoes = tp.dragDoes;
        tablet.compareCard = tp.compareCard;
        tablet.compareIcons = tp.compareIcons;
        tablet.compareNames = tp.compareNames;
        tablet.compareDoes = tp.compareDoes;
        tablet.compareRoles = tp.compareRoles;
        tablet.compareCooldowns = tp.compareCooldowns;
        tablet.compareCharges = tp.compareCharges;
        tablet.compareShapes = tp.compareShapes;
        tablet.compareWords = tp.compareWords;
        tablet.compareAction = tp.compareAction;
        tablet.charName = tp.charName;
        tablet.charLevel = tp.charLevel;
        tablet.charToLevel = tp.charToLevel;
        tablet.charClassLevel = tp.charClassLevel;
        tablet.classRowFrames = tp.classRowFrames;
        tablet.classRowBacks = tp.classRowBacks;
        tablet.classRowNames = tp.classRowNames;
        tablet.classRowLevels = tp.classRowLevels;
        tablet.classRowChips = tp.classRowChips;
        tablet.charClassName = tp.charClassName;
        tablet.charClassIcon = tp.charClassIcon;
        int[] attacks = EwClassData.WeaponAttacks();
        string[] tableKeys = AbilityKeys();
        Sprite[] classIcons = new Sprite[EwClassData.Count];
        Color[] classColours = new Color[EwClassData.Count];
        float[] resourceColours = EwClassData.ResourceColour();
        for (int c = 0; c < EwClassData.Count; c++)
        {
            int ab = attacks[c * 2];
            classIcons[c] = ab > 0 && ab < tableKeys.Length ? UiSprite("EwIcon_" + tableKeys[ab]) : null;
            classColours[c] = new Color(resourceColours[c * 3], resourceColours[c * 3 + 1], resourceColours[c * 3 + 2], 1f);
        }
        tablet.classIcons = classIcons;
        tablet.classColours = classColours;
        tablet.charRowName = tp.charRowName;
        tablet.charRowLine = tp.charRowLine;
        tablet.statValues = tp.statValues;
        tablet.statGrid = tp.statGrid;
        tablet.optionFrames = tp.optionFrames;
        tablet.optionBacks = tp.optionBacks;
        tablet.optionTexts = tp.optionTexts;
        tablet.optionSetting = tp.optionSetting;
        tablet.optionChoice = tp.optionChoice;
        tablet.settingBars = tp.settingBars;
        tablet.settingBarTexts = tp.settingBarTexts;
        tablet.telegraphChips = tp.telegraphChips;
        tablet.reticlePreview = tp.reticlePreview;
        tablet.reticlePreviewScale = tp.reticlePreviewScale;
        tablet.editText = tp.editText;
        tablet.editNote = tp.editNote;
        // the canvas's telegraph colours for the chips: standard, red-green, blue-yellow; enemy, yours, ally, healing
        tablet.telegraphPreview = new Color[]
        {
            Hex(0xf0541e), Hex(0xf4ecdc), Hex(0x6394d6), Hex(0x4fd06a),
            Hex(0xd55e00), Hex(0xf4ecdc), Hex(0xf0e442), Hex(0x56b4e9),
            Hex(0xe03030), Hex(0xf4ecdc), Hex(0xcc79a7), Hex(0x009e73)
        };
        WireGrid(tablet, tp.grid);

        int count = tp.hotSpots.Count;
        tablet.hotSpots = new Transform[count];
        tablet.hotSizes = new Vector2[count];
        tablet.hotKinds = tp.hotKinds.ToArray();
        tablet.hotValues = tp.hotValues.ToArray();
        string[] events = { "Enter", "Leave", "Down", "Up" };
        EventTriggerType[] types = { EventTriggerType.PointerEnter, EventTriggerType.PointerExit, EventTriggerType.PointerDown, EventTriggerType.PointerUp };
        for (int i = 0; i < count; i++)
        {
            RectTransform spot = tp.hotSpots[i];
            tablet.hotSpots[i] = spot;
            tablet.hotSizes[i] = spot.sizeDelta;

            EwUiButton script = spot.gameObject.AddUdonSharpComponent<EwUiButton>();
            script.tablet = tablet;
            script.kind = tp.hotKinds[i];
            script.value = tp.hotValues[i];
            EditorUtility.SetDirty(script);
            UdonBehaviour backing = UdonSharpEditorUtility.GetBackingUdonBehaviour(script);
            EventTrigger trigger = spot.gameObject.AddComponent<EventTrigger>();
            for (int e = 0; e < events.Length; e++)
            {
                EventTrigger.Entry entry = new EventTrigger.Entry();
                entry.eventID = types[e];
                UnityEventTools.AddStringPersistentListener(entry.callback, backing.SendCustomEvent, events[e]);
                trigger.triggers.Add(entry);
            }
            EditorUtility.SetDirty(trigger);
        }
        EditorUtility.SetDirty(tablet);

        EwUiButton opener = post.AddUdonSharpComponent<EwUiButton>();
        opener.tablet = tablet;
        opener.kind = EwTablet.KindToggle;
        opener.useText = "Open or close the tablet";
        EditorUtility.SetDirty(opener);
    }
}
