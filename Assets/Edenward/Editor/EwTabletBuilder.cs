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
/// Abilities, Character and Settings work; the other five pages say what they will hold.
/// </summary>
public static partial class EwProvingGroundBuilder
{
    /// <summary>What EwTablet needs, gathered while the board is built, and every button with its kind and number.</summary>
    private class TabletParts
    {
        public GameObject canvas;
        public Text title;
        public GameObject[] pages = new GameObject[8];
        public Image[] tabFrames = new Image[8];
        public Text[] tabTexts = new Text[8];
        public int[] listAbility;
        public Image[] listFrames, placeFrames = new Image[10], placeIcons = new Image[10];
        public Text[] listTags, settingValues = new Text[4];
        public Text detail, note, characterText;
        public GameObject takeOff, card;
        public Image cardIcon, cardFill, dragGhost;
        public Text cardName, cardRole, cardWords, cardNumbers;
        public List<Button> buttons = new List<Button>();
        public List<int> kinds = new List<int>();
        public List<int> values = new List<int>();
        public List<bool> hovers = new List<bool>();        // whether the pointer coming and going is told to the tablet
    }

    private static readonly Color Ink3 = new Color(0.271f, 0.243f, 0.302f, 1f);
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

    /// <summary>Turns a picture into a button. Its kind and number are kept for the wiring, where each button gets its own small script.</summary>
    private static Button Press(TabletParts tp, Image frame, int kind, int value)
    {
        return Press(tp, frame, kind, value, false);
    }

    private static Button Press(TabletParts tp, Image frame, int kind, int value, bool hover)
    {
        frame.raycastTarget = true;
        Button button = frame.gameObject.AddComponent<Button>();
        button.targetGraphic = frame;
        // no keyboard navigation: in VRChat the movement keys would walk the selection about
        Navigation none = button.navigation;
        none.mode = Navigation.Mode.None;
        button.navigation = none;
        ColorBlock tint = button.colors;
        tint.normalColor = new Color(0.84f, 0.84f, 0.84f, 1f);
        tint.highlightedColor = Color.white;
        tint.pressedColor = new Color(0.68f, 0.68f, 0.68f, 1f);
        tint.selectedColor = tint.normalColor;
        tint.fadeDuration = 0.05f;
        button.colors = tint;
        tp.buttons.Add(button);
        tp.kinds.Add(kind);
        tp.values.Add(value);
        tp.hovers.Add(hover);
        return button;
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
        // VRChat points at a world canvas through this component and a collider the size of the board.
        // The collider is a trigger, so nobody walks into the tablet.
        System.Type shape = FindType("VRC.SDK3.Components.VRCUiShape");
        if (shape == null) shape = FindType("VRC.SDKBase.VRC_UiShape");
        if (shape != null) go.AddComponent(shape);
        else Debug.LogWarning("[Edenward] The VRC Ui Shape component was not found, so the tablet cannot be clicked. Add it to Tablet/Board by hand and tell Claude.");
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
        string[] names = { "CHARACTER", "ABILITIES", "GRID", "INVENTORY", "QUESTS", "MAP", "GROUP", "SETTINGS" };
        for (int i = 0; i < 8; i++)
        {
            Image tab = Box("Tab" + i, rect, white, 0f, 150f + i * 64f, 208f, 56f, InkDeep);
            Text tabText = Plain("Text", tab.transform, font, 28f, 0f, 180f, 58f, 24, TextAnchor.MiddleLeft, Cream);
            tabText.text = names[i];
            Press(tp, tab, EwTablet.KindTab, i);
            tp.tabFrames[i] = tab;
            tp.tabTexts[i] = tabText;
        }
        tp.title = Plain("Title", rect, font, 248f, 30f, 900f, 80f, 64, TextAnchor.UpperLeft, Cream);
        tp.title.text = "ABILITIES";
        Image close = Box("Close", rect, white, 1404f, 40f, 156f, 56f, Ink3);
        Box("Back", close.transform, white, 2f, 2f, 152f, 52f, Ink);
        Plain("Text", close.transform, font, 0f, 0f, 156f, 58f, 24, TextAnchor.MiddleCenter, Cream).text = "CLOSE  I";
        Press(tp, close, EwTablet.KindClose, 0);

        for (int i = 0; i < 8; i++)
        {
            RectTransform page = Group("Page" + i, rect, new Vector2(0f, 1f), Vector2.zero, new Vector2(1600f, 1000f));
            tp.pages[i] = page.gameObject;
        }
        CharacterPage(tp.pages[0].transform, font, white, tp);
        AbilitiesPage(tp.pages[1].transform, font, body, white, tp);
        Later(tp.pages[2].transform, font, "THE PASSIVE GRID", "Three paths of twelve nodes and their keystones. It comes with levels and grid points.");
        Later(tp.pages[3].transform, font, "GEAR AND SUPPLIES", "The six gear slots with their trays, and the supplies bag. It comes with items.");
        Later(tp.pages[4].transform, font, "THE QUEST LOG", "The story, tasks and zone events you are on. It comes with the first quests.");
        Later(tp.pages[5].transform, font, "THE MAP", "The zone as you have explored it, with discoveries and survey points. It comes with the first zone.");
        Later(tp.pages[6].transform, font, "PARTY AND RAID", "Your party of five, ready checks and invites. It comes with sync.");
        SettingsPage(tp.pages[7].transform, font, white, tp);

        // the icon that follows the reticle during a drag, over everything, measured from the board's middle
        RectTransform ghost = Group("DragGhost", rect, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64f, 64f));
        tp.dragGhost = ghost.gameObject.AddComponent<Image>();
        tp.dragGhost.raycastTarget = false;
        tp.dragGhost.preserveAspect = true;
        tp.dragGhost.enabled = false;
        return holder;
    }

    private static void Later(Transform page, Font font, string heading, string words)
    {
        Plain("Heading", page, font, 248f, 380f, 1312f, 50f, 44, TextAnchor.MiddleCenter, Mute).text = heading;
        Plain("Words", page, font, 448f, 450f, 912f, 80f, 24, TextAnchor.UpperCenter, Mute).text = words.ToUpper();
        Plain("NotYet", page, font, 248f, 560f, 1312f, 40f, 24, TextAnchor.MiddleCenter, ChargeGold).text = "NOT BUILT YET";
    }

    private static void CharacterPage(Transform page, Font font, Sprite white, TabletParts tp)
    {
        Head(page, font, white, 248f, 150f, 700f, "THE TEST CHARACTER");
        Box("Panel", page, white, 248f, 204f, 700f, 560f, Ink2);
        tp.characterText = Plain("Numbers", page, font, 276f, 228f, 650f, 520f, 28, TextAnchor.UpperLeft, Cream);
        tp.characterText.lineSpacing = 1.15f;
        Plain("Note", page, font, 248f, 790f, 700f, 80f, 20, TextAnchor.UpperLeft, Mute).text =
            "THESE NUMBERS ARE TYPED IN FOR THE PROVING GROUND. GEAR, LEVELS AND THE GRID WILL SET THEM.";
        Head(page, font, white, 1000f, 150f, 560f, "STILL TO COME ON THIS PAGE");
        Plain("Later", page, font, 1000f, 204f, 560f, 300f, 22, TextAnchor.UpperLeft, Mute).text =
            "NAME, CREST AND TITLE\nFACTION AND ORIGIN\nEXPERIENCE TO THE NEXT LEVEL\nSTANDING WITH YOUR FACTION\nOTHER CLASSES YOU HAVE TRAINED";
    }

    private static void AbilitiesPage(Transform page, Font font, Font body, Sprite white, TabletParts tp)
    {
        // every ability that belongs on a wheel, in the table's order
        int[] slots = EwAbilityTable.Slot();
        string[] names = EwAbilityTable.Name();
        List<int> wheel = new List<int>();
        for (int ab = 1; ab < slots.Length; ab++)
        {
            if (slots[ab] == EwAbilityTable.SLOT_WHEEL) wheel.Add(ab);
        }
        tp.listAbility = wheel.ToArray();
        tp.listFrames = new Image[wheel.Count];
        tp.listTags = new Text[wheel.Count];

        Head(page, font, white, 248f, 150f, 668f, "GUNSLINGER ABILITIES");
        int rows = (wheel.Count + 1) / 2;
        for (int k = 0; k < wheel.Count; k++)
        {
            int ab = wheel[k];
            float x = 248f + (k / rows) * 340f;
            float top = 200f + (k % rows) * 62f;
            Image frame = Box("Ability" + k, page, white, x, top, 328f, 54f, Ink3);
            Box("Back", frame.transform, white, 2f, 2f, 324f, 50f, Ink2);
            string key = names[ab].ToLower().Replace(' ', '_');
            Image icon = Box("Icon", frame.transform, UiSprite("EwIcon_" + key), 10f, 9f, 36f, 36f, KindColour(key));
            icon.preserveAspect = true;
            Plain("Name", frame.transform, font, 56f, 0f, 200f, 56f, 22, TextAnchor.MiddleLeft, Cream).text = names[ab].ToUpper();
            Text placed = Plain("Placed", frame.transform, font, 222f, 0f, 96f, 56f, 18, TextAnchor.MiddleRight, Mute);
            Press(tp, frame, EwTablet.KindAbility, k, true);
            tp.listFrames[k] = frame;
            tp.listTags[k] = placed;
        }
        Box("DetailPanel", page, white, 248f, 652f, 668f, 250f, Ink2);
        tp.detail = Plain("Detail", page, font, 272f, 672f, 440f, 220f, 22, TextAnchor.UpperLeft, Cream);
        tp.detail.horizontalOverflow = HorizontalWrapMode.Wrap;
        tp.detail.lineSpacing = 1.1f;
        Image takeOff = Box("TakeOff", page, white, 728f, 834f, 172f, 52f, Ink3);
        Box("Back", takeOff.transform, white, 2f, 2f, 168f, 48f, Ink);
        Plain("Text", takeOff.transform, font, 0f, 0f, 172f, 54f, 22, TextAnchor.MiddleCenter, Cream).text = "TAKE OFF";
        Press(tp, takeOff, EwTablet.KindTakeOff, 0);
        tp.takeOff = takeOff.gameObject;

        string[] keys = { "1", "3", "5", "7", "9", "2", "4", "6", "8", "0" };
        string[] places = { "UP", "RIGHT", "LEFT", "DOWN RIGHT", "DOWN LEFT" };
        for (int arm = 0; arm < 2; arm++)
        {
            float top = 150f + arm * 250f;
            Head(page, font, white, 980f, top, 580f, arm == 0 ? "MAIN ARM" : "OFF ARM");
            for (int place = 0; place < 5; place++)
            {
                int i = arm * 5 + place;
                float x = 980f + place * 116f;
                Image frame = Box("Place" + i, page, white, x, top + 52f, 100f, 100f, Ink3);
                Box("Back", frame.transform, white, 3f, 3f, 94f, 94f, InkDeep);
                Image icon = Box("Icon", frame.transform, null, 22f, 22f, 56f, 56f, Cream);
                icon.preserveAspect = true;
                icon.enabled = false;
                Image chip = Box("Key", frame.transform, white, -3f, -11f, 26f, 22f, Cream);
                Plain("KeyText", chip.transform, font, 0f, 0f, 26f, 24f, 17, TextAnchor.MiddleCenter, Ink).text = keys[i];
                Plain("PlaceName", page, font, x - 8f, top + 158f, 116f, 24f, 16, TextAnchor.UpperCenter, Mute).text = places[place];
                Press(tp, frame, EwTablet.KindPlace, i, true);
                tp.placeFrames[i] = frame;
                tp.placeIcons[i] = icon;
            }
        }
        tp.note = Plain("Note", page, font, 980f, 652f, 580f, 90f, 20, TextAnchor.UpperLeft, Mute);
        tp.note.horizontalOverflow = HorizontalWrapMode.Wrap;
        Plain("Fixed", page, font, 980f, 760f, 580f, 120f, 20, TextAnchor.UpperLeft, Mute).text =
            "AN ARM WITH NOTHING PICKED FIRES QUICK DRAW.\nMOBILITY: QUICKSTEP.  SIGNATURE: OVERDRIVE.\nTIERS COME WITH LEVELS.";

        // The hover card, made last so it draws over the page. Nothing on it takes the pointer,
        // or it would steal the hover from the row beneath and flicker.
        RectTransform card = Group("HoverCard", page, new Vector2(0f, 1f), new Vector2(600f, -200f), new Vector2(440f, 300f));
        Box("Edge", card, white, 0f, 0f, 440f, 300f, Cream);
        Box("Back", card, white, 3f, 3f, 434f, 294f, InkDeep);
        tp.cardName = Plain("Name", card, font, 22f, 18f, 280f, 36f, 32, TextAnchor.UpperLeft, Cream);
        tp.cardRole = Plain("Role", card, font, 22f, 58f, 280f, 24f, 18, TextAnchor.UpperLeft, Cream);
        // the placeholder animation: the ability's own shape, dim, with a bright copy filling over it
        Box("Stage", card, white, 318f, 18f, 100f, 100f, Ink2);
        tp.cardIcon = Box("Shape", card, null, 332f, 32f, 72f, 72f, Cream);
        tp.cardIcon.preserveAspect = true;
        tp.cardFill = Fill(Box("ShapeFill", card, null, 332f, 32f, 72f, 72f, Cream), Image.FillMethod.Vertical, 0);
        tp.cardFill.preserveAspect = true;
        Plain("Placeholder", card, font, 300f, 122f, 136f, 20f, 13, TextAnchor.UpperCenter, Mute).text = "PLACEHOLDER CLIP";
        tp.cardWords = Plain("Words", card, body, 22f, 104f, 280f, 130f, 20, TextAnchor.UpperLeft, Cream);
        tp.cardWords.horizontalOverflow = HorizontalWrapMode.Wrap;
        tp.cardWords.lineSpacing = 1.1f;
        Box("Rule", card, white, 22f, 248f, 396f, 2f, Ink3);
        tp.cardNumbers = Plain("Numbers", card, font, 22f, 258f, 396f, 24f, 16, TextAnchor.UpperLeft, Mute);
        tp.card = card.gameObject;
    }

    private static void SettingsPage(Transform page, Font font, Sprite white, TabletParts tp)
    {
        Head(page, font, white, 248f, 150f, 900f, "SETTINGS THAT WORK IN THE PROVING GROUND");
        string[] names = { "MAIN ARM", "PHOTOSENSITIVITY MODE", "COMBAT METER", "FLOATING COMBAT TEXT" };
        string[] helps =
        {
            "THE ARM ON THE LEFT MOUSE BUTTON AND THE ODD KEYS. IN VR, YOUR STRONGER HAND.",
            "NO FLASH WHEN A TELEGRAPH LANDS, NO MUZZLE FLASH, AND NO POP ON A CRITICAL HIT.",
            "THE PANEL ON THE RIGHT EDGE WITH YOUR DAMAGE, HEALING AND DAMAGE TAKEN.",
            "THE NUMBERS THAT RISE FROM A TARGET, AND THE DAMAGE YOU TAKE BY THE HEALTH BAR."
        };
        for (int i = 0; i < 4; i++)
        {
            float top = 204f + i * 110f;
            Box("Row" + i, page, white, 248f, top, 900f, 96f, Ink2);
            Plain("Name" + i, page, font, 272f, top + 14f, 560f, 36f, 28, TextAnchor.UpperLeft, Cream).text = names[i];
            Text help = Plain("Help" + i, page, font, 272f, top + 54f, 600f, 40f, 16, TextAnchor.UpperLeft, Mute);
            help.text = helps[i];
            Image value = Box("Value" + i, page, white, 908f, top + 20f, 220f, 56f, Cream);
            tp.settingValues[i] = Plain("Text", value.transform, font, 0f, 0f, 220f, 58f, 26, TextAnchor.MiddleCenter, Ink);
            Press(tp, value, EwTablet.KindSetting, i);
        }
        Plain("Note", page, font, 248f, 660f, 900f, 80f, 20, TextAnchor.UpperLeft, Mute).text =
            "EACH SETTING IS SAVED FOR YOUR NEXT VISIT. THE REST OF THE SETTINGS ON THE DESIGN CANVAS COME AS THEIR SYSTEMS ARE BUILT.";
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

    /// <summary>Adds the tablet's script and one small script to every button, and points each button's click at its script.</summary>
    private static void WireTablet(GameObject holder, GameObject post, TabletParts tp, EwCombat combat, EwHud ui, EwTelegraphs telegraphs,
        EwMainArmSwitch mainArm, GameObject meterPanel)
    {
        EwProgramAssets.Ensure(typeof(EwTablet));
        EwProgramAssets.Ensure(typeof(EwUiButton));
        EwTablet tablet = holder.AddUdonSharpComponent<EwTablet>();
        tablet.combat = combat;
        tablet.ui = ui;
        tablet.telegraphs = telegraphs;
        tablet.mainArmSwitch = mainArm;
        tablet.meterPanel = meterPanel;
        tablet.root = tp.canvas;
        tablet.title = tp.title;
        tablet.pages = tp.pages;
        tablet.tabFrames = tp.tabFrames;
        tablet.tabTexts = tp.tabTexts;
        tablet.listAbility = tp.listAbility;
        tablet.listFrames = tp.listFrames;
        tablet.listTags = tp.listTags;
        tablet.placeFrames = tp.placeFrames;
        tablet.placeIcons = tp.placeIcons;
        tablet.detail = tp.detail;
        tablet.note = tp.note;
        tablet.takeOff = tp.takeOff;
        tablet.card = tp.card;
        tablet.cardIcon = tp.cardIcon;
        tablet.cardFill = tp.cardFill;
        tablet.cardName = tp.cardName;
        tablet.cardRole = tp.cardRole;
        tablet.cardWords = tp.cardWords;
        tablet.cardNumbers = tp.cardNumbers;
        tablet.dragGhost = tp.dragGhost;
        tablet.characterText = tp.characterText;
        tablet.settingValues = tp.settingValues;
        EditorUtility.SetDirty(tablet);

        for (int i = 0; i < tp.buttons.Count; i++)
        {
            EwUiButton script = tp.buttons[i].gameObject.AddUdonSharpComponent<EwUiButton>();
            script.tablet = tablet;
            script.kind = tp.kinds[i];
            script.value = tp.values[i];
            EditorUtility.SetDirty(script);
            UdonBehaviour backing = UdonSharpEditorUtility.GetBackingUdonBehaviour(script);
            UnityEventTools.AddStringPersistentListener(tp.buttons[i].onClick, backing.SendCustomEvent, "Click");
            if (tp.hovers[i])
            {
                // the pointer coming onto and leaving the button, for the hover card
                EventTrigger trigger = tp.buttons[i].gameObject.AddComponent<EventTrigger>();
                EventTrigger.Entry enter = new EventTrigger.Entry();
                enter.eventID = EventTriggerType.PointerEnter;
                UnityEventTools.AddStringPersistentListener(enter.callback, backing.SendCustomEvent, "Enter");
                trigger.triggers.Add(enter);
                EventTrigger.Entry leave = new EventTrigger.Entry();
                leave.eventID = EventTriggerType.PointerExit;
                UnityEventTools.AddStringPersistentListener(leave.callback, backing.SendCustomEvent, "Leave");
                trigger.triggers.Add(leave);
                // and the start and end of a drag, for drag and drop
                EventTrigger.Entry dragStart = new EventTrigger.Entry();
                dragStart.eventID = EventTriggerType.BeginDrag;
                UnityEventTools.AddStringPersistentListener(dragStart.callback, backing.SendCustomEvent, "DragStart");
                trigger.triggers.Add(dragStart);
                EventTrigger.Entry dragEnd = new EventTrigger.Entry();
                dragEnd.eventID = EventTriggerType.EndDrag;
                UnityEventTools.AddStringPersistentListener(dragEnd.callback, backing.SendCustomEvent, "DragEnd");
                trigger.triggers.Add(dragEnd);
                EditorUtility.SetDirty(trigger);
            }
        }

        EwUiButton opener = post.AddUdonSharpComponent<EwUiButton>();
        opener.tablet = tablet;
        opener.kind = EwTablet.KindToggle;
        opener.useText = "Open or close the tablet";
        EditorUtility.SetDirty(opener);
    }
}
