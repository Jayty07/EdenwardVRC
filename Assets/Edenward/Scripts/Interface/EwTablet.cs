using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.SDK3.Persistence;

/// <summary>
/// The tablet: the game's menu (design document, section 19). Eight pages on a board that opens
/// in front of the player and stays where it opened, so the player can look across it.
///
/// Three pages work. Abilities is laid out as on the design canvas: the twenty abilities as rows
/// in three columns, a hover card with a placeholder clip, and the two hands as dots at the
/// bottom. Dragging an ability onto a hand opens that hand's wheel, and dropping it on a place
/// puts it there. Character reads the test character's numbers. Settings has the four settings
/// that exist in the proving ground.
///
/// On desktop the pointer is the middle of the view, so this script works out for itself what
/// the pointer is on and reads the mouse button. That needs nothing from VRChat's interface
/// events. In VR, where the pointer is a laser from either hand, each button's Event Trigger
/// reports the pointer coming, going, pressing and letting go.
///
/// Desktop: I opens and closes it, P opens Abilities, M the map and L the quests. In VR a post in
/// the world opens it until the off-hand gesture is designed.
///
/// Everything it shows is built by Edenward > Build proving ground, which fills the lists below.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwTablet : UdonSharpBehaviour
{
    public EwCombat combat;
    public EwHud ui;
    public EwTelegraphs telegraphs;
    public EwMainArmSwitch mainArmSwitch;
    [Tooltip("The combat meter's panel on the display, for the setting that hides it.")]
    public GameObject meterPanel;
    [Tooltip("Edit mode for the display, which the Settings page opens.")]
    public EwHudEdit hudEdit;
    [Tooltip("Written by the builder. If it is not this script's own number, the proving ground was built by an older version.")]
    public int builtVersion;

    [Header("The board")]
    [Tooltip("The tablet's canvas. Shown while the tablet is open.")]
    public GameObject root;
    public Text title;
    [Tooltip("Health and Charge on the rail, since the display is put away while the tablet is open on desktop.")]
    public Text vitals;
    public GameObject[] pages;
    public Image[] tabFrames;
    public Text[] tabTexts;

    [Header("Everything that can be pointed at: its corner, its size, what it is and which one")]
    public Transform[] hotSpots;
    public Vector2[] hotSizes;
    public int[] hotKinds;
    public int[] hotValues;

    [Header("Abilities page: the twenty rows")]
    public Image[] rowFrames;
    [Tooltip("Each row's box, which lifts a little under the pointer to say it can be carried.")]
    public Transform[] rowLifts;
    public Image[] rowShadows;
    [Tooltip("What stays behind where a row was, while the row is carried.")]
    public Image[] rowHoles;
    [Tooltip("Four tier boxes for each row, row by row: the edge, the inside and the number.")]
    public Image[] tierFrames;
    public Image[] tierBacks;
    public Text[] tierNumbers;
    [Tooltip("Each row's button that buys its next tier.")]
    public Image[] buyFrames;
    public Image[] buyBacks;
    public Text[] buyTexts;
    [Tooltip("The chip at the top of the page that says how many tier points are left.")]
    public Image pointsFrame;
    public Image pointsBack;
    public Text pointsText;
    public Text classText;
    public GameObject[] rowKeyChips;
    public Text[] rowKeyTexts;
    public Sprite[] rowIcons;
    public Color[] rowColours;

    [Header("Abilities page: the two hands, the main arm first")]
    [Tooltip("A hand at rest: its dot, its five small dots and its words.")]
    public GameObject[] handRoots;
    [Tooltip("Five small dots for each hand, lit for each place that is filled.")]
    public Image[] handMinis;
    public Text[] handLetters;
    public Text[] handSides;
    public Text[] handHints;
    [Tooltip("A hand's wheel, open: a disc with the five places.")]
    public GameObject[] wheelRoots;
    public Text[] wheelTitles;
    public Text[] wheelLetters;
    [Tooltip("The ten places: five on the main arm, then five on the off arm.")]
    public Image[] placeFrames;
    public Transform[] placeLifts;
    public Image[] placeShadows;
    public Image[] placeIcons;
    public Text[] placeNames;
    public GameObject backdrop;
    public Image takeOffFrame;
    public Text takeOffText;

    [Header("The hover card")]
    public GameObject card;
    public Text cardName;
    public Text cardDoes;
    public Text cardRole;
    public Text cardWords;
    public Text cardCooldown;
    public Text cardCharge;
    public Text cardShape;
    public Text cardTier;
    [Tooltip("The line at the foot of the card: what the next tier does.")]
    public Text cardNext;
    [Tooltip("Six placeholder clips: line, cone, circle round the player, placed circle, ring, no shape.")]
    public GameObject[] clipRoots;
    public Image[] clipOutlines;
    public Image[] clipFills;
    [Header("The shrunk row that follows the pointer during a drag, on desktop: icon, name and what it does")]
    public GameObject dragRow;
    public Image dragIcon;
    public Text dragName;
    public Text dragDoes;

    [Header("The comparison: the carried ability beside the one in the place the pointer is on")]
    public GameObject compareCard;
    public Image[] compareIcons;
    public Text[] compareNames;
    public Text[] compareDoes;
    public Text[] compareRoles;
    public Text[] compareCooldowns;
    public Text[] compareCharges;
    public Text[] compareShapes;
    public Text[] compareWords;
    public Text compareAction;

    [Header("Character and Settings pages")]
    public Text characterText;
    public Text[] settingValues;

    [Header("Desktop keys")]
    public KeyCode openKey = KeyCode.I;
    public KeyCode abilitiesKey = KeyCode.P;
    public KeyCode mapKey = KeyCode.M;
    public KeyCode questsKey = KeyCode.L;

    // what can be pointed at
    public const int KindTab = 0;
    public const int KindRow = 1;
    public const int KindPlace = 2;
    public const int KindTakeOff = 3;
    public const int KindSetting = 4;
    public const int KindToggle = 5;
    public const int KindClose = 6;
    public const int KindHand = 7;
    public const int KindDisc = 8;
    public const int KindBuy = 9;
    public const int KindReset = 10;

    public const int PageCharacter = 0;
    public const int PageAbilities = 1;
    public const int PageQuests = 4;
    public const int PageMap = 5;
    public const int PageSettings = 7;

    /// <summary>Raised whenever the builder has to make the tablet differently.</summary>
    public const int Version = 6;

    private const string KeyMainArm = "ew_main_arm_right";
    private const string KeyPhoto = "ew_photosensitive";
    private const string KeyMeterHidden = "ew_meter_hidden";
    private const string KeyNumbersOff = "ew_numbers_off";
    private const string KeyPlace = "ew_pg_place_";     // the proving ground's loadout, one number for each place
    private const string KeyTier = "ew_pg_tier_";       // the proving ground's tiers, one number for each ability, by its key

    private VRCPlayerApi me;
    private bool inVR;
    private bool stale;                   // built by an older version: say so and do nothing else
    private bool open;
    private int page = PageAbilities;
    private float refreshAt;
    private Vector3 baseScale;

    // the pointer
    private int hoverKind = -1;
    private int hoverValue = -1;
    private float hoverSince;
    private bool pressed;
    private int pressKind = -1;
    private int pressValue = -1;
    private bool carrying;                // desktop: the pressed row has moved and is being carried
    private Vector3 pressPoint;
    private Vector3 grabOffset;           // where on the row it was taken, so the row moves with the pointer as it was held
    private float ghostScale = 1f;
    private float[] rowScale;
    private float[] placeScale;
    private float[] abCooldown;
    private Vector3[] hotAt;              // each hot spot's top left corner, measured on the board
    private Vector3 pointerAt;            // desktop: where the middle of the view meets the board

    // the Abilities page
    private int pick = -1;                // the row picked up, -1 for none
    private int pickBefore = -1;          // what was picked up when the press began
    private int openArm = -1;             // the hand whose wheel is open, -1 for none
    private float leftWheelAt;
    private int rows;
    private int[] rowAbility;             // each row's ability in EwAbilityTable, 0 when it is not in the game yet
    private int[] rowOfAbility;
    private string[] rowNames;
    private string[] rowDoes;
    private string[] rowRole;
    private string[] rowWords;
    private string[] rowCooldown;
    private string[] rowCharge;
    private string[] rowShape;
    private int[] rowLevel;
    private int[] rowClip;
    private int[] rowTier;                // each row's tier, 0 to 4
    private string[] rowKey;
    private string[] rowTier2;
    private string[] rowTier4;
    private int[] rowTierBuilt;
    private int[] rowGroup;
    private int clipShown = -1;

    private string[] names;
    private string[] pageNames;
    private string[] placeKeys;
    private Color cream;
    private Color ink;
    private Color inkDeep;
    private Color ink3;
    private Color mute;
    private Color gold;
    private Color green;

    private void Start()
    {
        me = Networking.LocalPlayer;
        inVR = Utilities.IsValid(me) && me.IsUserInVR();
        cream = new Color(0.957f, 0.925f, 0.863f, 1f);
        ink = new Color(0.122f, 0.106f, 0.133f, 1f);
        inkDeep = new Color(0.082f, 0.071f, 0.09f, 1f);
        ink3 = new Color(0.271f, 0.243f, 0.302f, 1f);
        mute = new Color(0.725f, 0.69f, 0.635f, 1f);
        gold = new Color(1f, 0.769f, 0.18f, 1f);
        green = new Color(0.482f, 0.894f, 0.541f, 1f);
        abCooldown = EwAbilityTable.Cooldown();
        names = EwAbilityTable.Name();
        pageNames = new string[] { "CHARACTER", "ABILITIES", "GRID", "INVENTORY", "QUESTS", "MAP", "GROUP", "SETTINGS" };
        placeKeys = new string[] { "1", "3", "5", "7", "9", "2", "4", "6", "8", "0" };

        rows = EwAbilityPage.COUNT;
        rowNames = EwAbilityPage.Name();
        rowDoes = EwAbilityPage.Does();
        rowRole = EwAbilityPage.Role();
        rowWords = EwAbilityPage.Describe();
        rowCooldown = EwAbilityPage.Cooldown();
        rowCharge = EwAbilityPage.Charge();
        rowShape = EwAbilityPage.Shape();
        rowLevel = EwAbilityPage.Level();
        rowClip = EwAbilityPage.Clip();
        rowKey = EwAbilityPage.Key();
        rowTier2 = EwAbilityPage.Tier2();
        rowTier4 = EwAbilityPage.Tier4();
        rowTierBuilt = EwAbilityPage.TierBuilt();
        rowGroup = EwAbilityPage.Group();
        rowTier = new int[rows];
        rowScale = new float[rows];
        for (int row = 0; row < rows; row++) rowScale[row] = 1f;
        placeScale = new float[10];
        for (int i = 0; i < 10; i++) placeScale[i] = 1f;
        // match the page's rows to the game's abilities by name
        int[] slots = EwAbilityTable.Slot();
        rowAbility = new int[rows];
        rowOfAbility = new int[names.Length];
        for (int ab = 0; ab < names.Length; ab++) rowOfAbility[ab] = -1;
        for (int row = 0; row < rows; row++)
        {
            for (int ab = 1; ab < names.Length; ab++)
            {
                if (slots[ab] == EwAbilityTable.SLOT_WHEEL && names[ab].ToUpper() == rowNames[row])
                {
                    rowAbility[row] = ab;
                    rowOfAbility[ab] = row;
                }
            }
        }

        stale = builtVersion != Version;
        if (stale)
        {
            Debug.LogWarning("[EwTablet] This proving ground was built by an older version of the tablet. Choose Edenward > Build proving ground to build it again.");
        }
        if (root != null)
        {
            // where each thing that can be pointed at sits on the board, read once while the board is still shown
            Transform board = root.transform;
            int count = hotSpots != null ? hotSpots.Length : 0;
            hotAt = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                if (hotSpots[i] != null) hotAt[i] = board.InverseTransformPoint(hotSpots[i].position);
            }
            baseScale = board.localScale;
            root.SetActive(false);
        }
        if (card != null) card.SetActive(false);
        if (dragRow != null) dragRow.SetActive(false);
        if (compareCard != null) compareCard.SetActive(false);
        // both hands at rest, no wheel open
        for (int arm = 0; arm < 2; arm++)
        {
            if (wheelRoots != null && arm < wheelRoots.Length && wheelRoots[arm] != null) wheelRoots[arm].SetActive(false);
            if (handRoots != null && arm < handRoots.Length && handRoots[arm] != null) handRoots[arm].SetActive(true);
        }
        if (backdrop != null) backdrop.SetActive(false);
    }

    private void Update()
    {
        if (!Utilities.IsValid(me) || root == null) return;
        if (hudEdit != null && hudEdit._IsEditing()) return;
        if (!inVR)
        {
            if (Input.GetKeyDown(openKey)) Toggle();
            else if (Input.GetKeyDown(abilitiesKey)) KeyPage(PageAbilities);
            else if (Input.GetKeyDown(mapKey)) KeyPage(PageMap);
            else if (Input.GetKeyDown(questsKey)) KeyPage(PageQuests);
        }
        if (!open) return;
        // walking away puts it down
        VRCPlayerApi.TrackingData head = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
        Vector3 away = root.transform.position - head.position;
        if (away.sqrMagnitude > 9f)
        {
            Close();
            return;
        }
        if (stale) return;
        if (!inVR)
        {
            FindPointer(head.position, head.rotation * Vector3.forward);
            if (Input.GetMouseButtonDown(0)) Down(hoverKind, hoverValue);
            // a press on a row or a place becomes a carry once the pointer moves off it, or 10 pixels
            if (pressed && !carrying && pick >= 0 && page == PageAbilities && (pressKind == KindRow || pressKind == KindPlace))
            {
                Vector3 moved = pointerAt - pressPoint;
                if (moved.sqrMagnitude > 100f || hoverKind != pressKind || hoverValue != pressValue) StartCarry();
            }
            if (Input.GetMouseButtonUp(0)) Up();
            if (carrying) MoveGhost();
        }
        if (page == PageAbilities) AnimateLifts();
        // a wheel closes a moment after the pointer leaves it
        if (openArm >= 0)
        {
            bool onWheel = (hoverKind == KindDisc || hoverKind == KindHand) && hoverValue == openArm;
            if (hoverKind == KindPlace && hoverValue / 5 == openArm) onWheel = true;
            if (onWheel) leftWheelAt = Time.time;
            else if (Time.time - leftWheelAt > 0.35f) SetWheel(-1);
        }
        if (Time.time >= refreshAt) Refresh();
        if (card != null && card.activeSelf) PlayClip();
    }

    // ---- opening and closing ----------------------------------------------------------------

    /// <summary>A page's own key: opens the tablet on that page, or closes it when that page is already showing.</summary>
    private void KeyPage(int which)
    {
        if (open && page == which) Close();
        else Open(which);
    }

    private void Toggle()
    {
        if (open) Close();
        else Open(page);
    }

    private void Open(int which)
    {
        if (root == null || !Utilities.IsValid(me)) return;
        if (!open)
        {
            // it opens in front of the eyes and then stays there, so the player can look across it
            VRCPlayerApi.TrackingData head = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
            Quaternion facing = Quaternion.Euler(0f, head.rotation.eulerAngles.y, 0f);
            float far = inVR ? 0.9f : 1.05f;
            float size = inVR ? 0.6f : 1f;
            root.transform.SetPositionAndRotation(head.position + facing * new Vector3(0f, inVR ? -0.15f : 0f, far), facing);
            root.transform.localScale = baseScale * size;
            root.SetActive(true);
            open = true;
            if (combat != null) combat.uiOpen = true;
            // on desktop the display would sit across the board, so it is put away until the tablet closes
            if (ui != null && !inVR) ui._Hide(true);
        }
        ShowPage(which);
    }

    private void Close()
    {
        open = false;
        pressed = false;
        EndCarry();
        pick = -1;
        hoverKind = -1;
        hoverValue = -1;
        SetWheel(-1);
        if (card != null) card.SetActive(false);
        if (compareCard != null) compareCard.SetActive(false);
        if (root != null) root.SetActive(false);
        if (combat != null) combat.uiOpen = false;
        if (ui != null && !inVR) ui._Hide(false);
    }

    private void ShowPage(int which)
    {
        if (which < 0 || which >= 8) return;
        page = which;
        pressed = false;
        EndCarry();
        pick = -1;
        SetWheel(-1);
        if (card != null) card.SetActive(false);
        if (compareCard != null) compareCard.SetActive(false);
        if (pages != null)
        {
            for (int i = 0; i < pages.Length; i++)
            {
                if (pages[i] != null) pages[i].SetActive(i == which && !stale);
            }
        }
        if (title != null) title.text = stale ? "REBUILD NEEDED" : pageNames[which];
        if (tabFrames != null)
        {
            for (int i = 0; i < tabFrames.Length; i++)
            {
                if (tabFrames[i] != null) tabFrames[i].color = i == which ? cream : inkDeep;
                if (tabTexts != null && i < tabTexts.Length && tabTexts[i] != null) tabTexts[i].color = i == which ? ink : cream;
            }
        }
        Refresh();
    }

    // ---- the pointer ------------------------------------------------------------------------

    /// <summary>
    /// Desktop: the pointer is the middle of the view. This finds where that meets the board and
    /// which thing it is on. Later things in the list lie over earlier ones, so the last match wins.
    /// </summary>
    private void FindPointer(Vector3 from, Vector3 look)
    {
        Transform board = root.transform;
        int kind = -1;
        int value = -1;
        float along = Vector3.Dot(look, board.forward);
        if (along > 0.001f && hotAt != null)
        {
            Vector3 hit = from + look * (Vector3.Dot(board.position - from, board.forward) / along);
            pointerAt = board.InverseTransformPoint(hit);
            for (int i = hotAt.Length - 1; i >= 0; i--)
            {
                if (hotSpots[i] == null || !hotSpots[i].gameObject.activeInHierarchy) continue;
                Vector3 corner = hotAt[i];
                Vector2 size = hotSizes[i];
                if (pointerAt.x < corner.x || pointerAt.x > corner.x + size.x) continue;
                if (pointerAt.y > corner.y || pointerAt.y < corner.y - size.y) continue;
                kind = hotKinds[i];
                value = hotValues[i];
                break;
            }
        }
        SetHover(kind, value);
    }

    private void SetHover(int kind, int value)
    {
        if (kind == hoverKind && value == hoverValue) return;
        hoverKind = kind;
        hoverValue = value;
        hoverSince = Time.time;
        // carrying an ability onto a hand opens that hand's wheel
        if (pressed && pick >= 0 && kind == KindHand) SetWheel(value);
        ShowCard();
        if (pick >= 0 && page == PageAbilities) ShowAbilities();      // the place under a carried ability lights at once
    }

    /// <summary>VR: the laser came onto, or left, a button. VRChat can send each twice; a repeat changes nothing.</summary>
    public void _Hover(int kind, int value, bool on)
    {
        if (!inVR || !open || stale) return;
        if (on) SetHover(kind, value);
        else if (hoverKind == kind && hoverValue == value) SetHover(-1, -1);
    }

    /// <summary>VR: the trigger was pulled with the laser on a button.</summary>
    public void _Down(int kind, int value)
    {
        if (!inVR || !open || stale) return;
        SetHover(kind, value);
        Down(kind, value);
    }

    /// <summary>VR: the trigger was let go.</summary>
    public void _Up()
    {
        if (!inVR || !open || stale) return;
        Up();
    }

    /// <summary>The post in the world, used with the hand or the mouse.</summary>
    public void _Clicked(int kind, int value)
    {
        if (kind == KindToggle) Toggle();
    }

    private bool Locked()
    {
        return combat == null || combat._InFight();
    }

    /// <summary>Which of the ten places holds an ability, -1 for none.</summary>
    private int PlaceOf(int ab)
    {
        if (combat == null || combat.wheels == null || ab <= 0) return -1;
        for (int i = 0; i < combat.wheels.Length; i++)
        {
            if (combat.wheels[i] == ab) return i;
        }
        return -1;
    }

    private int RowAt(int place)
    {
        if (combat == null || combat.wheels == null || place < 0 || place >= combat.wheels.Length) return -1;
        int ab = combat.wheels[place];
        if (ab <= 0 || ab >= rowOfAbility.Length) return -1;
        return rowOfAbility[ab];
    }

    /// <summary>The button went down. A row or a filled place is picked up, ready to carry.</summary>
    private void Down(int kind, int value)
    {
        pressed = true;
        carrying = false;
        pressKind = kind;
        pressValue = value;
        pickBefore = pick;
        pressPoint = pointerAt;
        grabOffset = Vector3.zero;
        if (page != PageAbilities) return;
        if (kind == KindRow && value >= 0 && value < rows && rowAbility[value] > 0)
        {
            pick = value;
            // where on the row it was taken, kept inside the shrunk row that is carried, which is 264 by 76
            grabOffset = pointerAt - (SpotOf(KindRow, value) + new Vector3(212f, -38f, 0f));
            grabOffset.x = Mathf.Clamp(grabOffset.x, -120f, 120f);
            grabOffset.y = Mathf.Clamp(grabOffset.y, -30f, 30f);
        }
        else if (kind == KindPlace && pick < 0)
        {
            pick = RowAt(value);
        }
        Refresh();
    }

    // ---- carrying a row, on desktop ---------------------------------------------------------

    /// <summary>The row leaves its place in the list and follows the pointer. A gap stays where it was.</summary>
    private void StartCarry()
    {
        carrying = true;
        if (pressKind == KindRow && pick >= 0)
        {
            if (rowLifts != null && pick < rowLifts.Length && rowLifts[pick] != null) rowLifts[pick].gameObject.SetActive(false);
            if (rowHoles != null && pick < rowHoles.Length && rowHoles[pick] != null) rowHoles[pick].color = inkDeep;
        }
        if (dragRow != null && !inVR)
        {
            dragIcon.sprite = rowIcons[pick];
            dragIcon.color = rowColours[pick];
            dragName.text = rowNames[pick];
            dragDoes.text = rowDoes[pick];
            dragDoes.color = rowColours[pick];
            ghostScale = 1.04f;
            dragRow.SetActive(true);
            MoveGhost();
        }
        ShowCard();
    }

    /// <summary>The carry is over, dropped or not: every row is back in the list.</summary>
    private void EndCarry()
    {
        carrying = false;
        if (dragRow != null) dragRow.SetActive(false);
        if (rowLifts == null) return;
        for (int row = 0; row < rowLifts.Length; row++)
        {
            if (rowLifts[row] != null && !rowLifts[row].gameObject.activeSelf) rowLifts[row].gameObject.SetActive(true);
            if (rowHoles != null && row < rowHoles.Length && rowHoles[row] != null) rowHoles[row].color = new Color(0f, 0f, 0f, 0f);
        }
    }

    /// <summary>The carried row keeps the spot it was held by under the pointer. Over a place it shrinks, to show it will drop in.</summary>
    private void MoveGhost()
    {
        if (dragRow == null || !dragRow.activeSelf) return;
        float target = hoverKind == KindPlace ? 0.6f : 1.04f;
        ghostScale = Mathf.Lerp(ghostScale, target, 1f - Mathf.Exp(-Time.deltaTime * 16f));
        Vector3 centre = pointerAt - grabOffset * ghostScale;
        dragRow.transform.localPosition = new Vector3(centre.x, centre.y, 0f);
        dragRow.transform.localScale = new Vector3(ghostScale, ghostScale, 1f);
    }

    /// <summary>
    /// The row under the pointer lifts a little, with a shadow under it, to say it can be carried.
    /// A place on an open wheel lifts the same way when it holds an ability or one is being carried to it.
    /// </summary>
    private void AnimateLifts()
    {
        float k = 1f - Mathf.Exp(-Time.deltaTime * 18f);
        if (rowLifts != null)
        {
            for (int row = 0; row < rows && row < rowLifts.Length; row++)
            {
                bool up = rowAbility[row] > 0 && !carrying
                    && (((hoverKind == KindRow || hoverKind == KindBuy) && hoverValue == row) || (pressed && pressKind == KindRow && pressValue == row));
                float target = up ? 1.04f : 1f;
                if (Mathf.Abs(rowScale[row] - target) < 0.0005f) continue;
                rowScale[row] = Mathf.Lerp(rowScale[row], target, k);
                if (Mathf.Abs(rowScale[row] - target) < 0.0005f) rowScale[row] = target;
                if (rowLifts[row] != null) rowLifts[row].localScale = new Vector3(rowScale[row], rowScale[row], 1f);
                if (rowShadows != null && row < rowShadows.Length && rowShadows[row] != null) rowShadows[row].enabled = rowScale[row] > 1.005f;
            }
        }
        if (placeLifts != null)
        {
            for (int i = 0; i < 10 && i < placeLifts.Length; i++)
            {
                bool up = openArm == i / 5 && hoverKind == KindPlace && hoverValue == i && (RowAt(i) >= 0 || pick >= 0);
                float target = up ? 1.12f : 1f;
                if (Mathf.Abs(placeScale[i] - target) < 0.0005f) continue;
                placeScale[i] = Mathf.Lerp(placeScale[i], target, k);
                if (Mathf.Abs(placeScale[i] - target) < 0.0005f) placeScale[i] = target;
                if (placeLifts[i] != null) placeLifts[i].localScale = new Vector3(placeScale[i], placeScale[i], 1f);
                if (placeShadows != null && i < placeShadows.Length && placeShadows[i] != null) placeShadows[i].enabled = placeScale[i] > 1.005f;
            }
        }
    }

    /// <summary>
    /// The button came up. What happens depends on where the press began and where the pointer is now:
    /// let go on the same thing, it was a click; let go somewhere else, it was a drag and this is the drop.
    /// </summary>
    private void Up()
    {
        if (!pressed) return;
        pressed = false;
        EndCarry();
        int kind = hoverKind;
        int value = hoverValue;
        bool same = kind == pressKind && value == pressValue;

        if (page == PageAbilities && pressKind == KindRow)
        {
            if (same)
            {
                if (pickBefore == pressValue) pick = -1;      // a second click puts it down
            }
            else if (kind == KindPlace) Assign(value);
            else if (kind == KindTakeOff) TakeOff();
            else if (kind == KindHand) SetWheel(value);        // carried to a hand: its wheel opens and the ability stays picked up
            else if (kind != KindDisc) pick = -1;              // let go over nothing: put back
        }
        else if (page == PageAbilities && pressKind == KindPlace)
        {
            if (kind == KindPlace)
            {
                // a click on a place with something picked up puts it there; a click with nothing picked up just picks up
                if (!same || pickBefore >= 0) Assign(value);
            }
            else if (kind == KindTakeOff) TakeOff();
            else if (kind != KindDisc && kind != KindHand) pick = -1;
        }
        else if (page == PageAbilities && pressKind == KindHand)
        {
            if (same) SetWheel(openArm == value ? -1 : value);
        }
        else if (page == PageAbilities && pressKind == KindTakeOff)
        {
            if (same) TakeOff();
        }
        else if (same)
        {
            if (kind == KindTab) ShowPage(value);
            else if (kind == KindClose) Close();
            else if (kind == KindSetting) SettingClicked(value);
            else if (kind == KindBuy) BuyTier(value);
            else if (kind == KindReset) ResetTiers();
        }
        if (open) Refresh();
    }

    // ---- the Abilities page -----------------------------------------------------------------

    private void SetWheel(int arm)
    {
        if (arm == openArm) return;
        openArm = arm;
        leftWheelAt = Time.time;
        for (int a = 0; a < 2; a++)
        {
            if (wheelRoots != null && a < wheelRoots.Length && wheelRoots[a] != null) wheelRoots[a].SetActive(a == arm);
            if (handRoots != null && a < handRoots.Length && handRoots[a] != null) handRoots[a].SetActive(a != arm);
        }
        if (backdrop != null) backdrop.SetActive(arm >= 0);
        if (open && page == PageAbilities) ShowAbilities();
    }

    /// <summary>
    /// The picked-up ability goes to a place. If it was in another place, the two swap. The
    /// wheel then closes, as on the design canvas.
    /// </summary>
    private void Assign(int place)
    {
        if (pick < 0 || combat == null || combat.wheels == null || place < 0 || place >= combat.wheels.Length) return;
        if (place % 5 >= combat.slotsPerArm) return;
        if (!Locked())
        {
            int ab = rowAbility[pick];
            int held = combat.wheels[place];
            int from = PlaceOf(ab);
            if (ab > 0 && from != place)
            {
                if (from >= 0) combat._SetPlace(from, held);
                combat._SetPlace(place, ab);
                SaveLoadout();
            }
        }
        pick = -1;
        SetWheel(-1);
    }

    private void TakeOff()
    {
        if (pick < 0) return;
        if (!Locked())
        {
            int from = PlaceOf(rowAbility[pick]);
            if (from >= 0)
            {
                combat._SetPlace(from, 0);
                SaveLoadout();
            }
        }
        pick = -1;
    }

    private void ShowAbilities()
    {
        if (combat == null || combat.wheels == null) return;
        bool locked = Locked();
        int pickAb = pick >= 0 ? rowAbility[pick] : 0;
        int pickPlace = PlaceOf(pickAb);

        int left = PointsLeft();
        if (classText != null) classText.text = "GUNSLINGER, LEVEL " + combat.level.ToString();
        if (pointsText != null)
        {
            pointsText.text = left.ToString() + (left == 1 ? " TIER POINT TO SPEND" : " TIER POINTS TO SPEND");
            pointsText.color = left > 0 ? ink : mute;
            if (pointsFrame != null) pointsFrame.color = left > 0 ? gold : ink3;
            if (pointsBack != null) pointsBack.color = left > 0 ? gold : ink;
        }
        for (int row = 0; row < rows; row++)
        {
            bool built = rowAbility[row] > 0;
            bool canBuy = CanBuy(row);
            for (int n = 1; n <= 4; n++)
            {
                int i = row * 4 + n - 1;
                if (tierFrames == null || i >= tierFrames.Length || tierFrames[i] == null) continue;
                bool bought = n <= rowTier[row];
                bool upNext = n == rowTier[row] + 1 && canBuy;
                tierFrames[i].color = bought ? cream : (upNext ? gold : ink3);
                tierBacks[i].color = bought ? cream : (built ? new Color(0.173f, 0.153f, 0.192f, 1f) : inkDeep);
                tierNumbers[i].color = bought ? ink : (upNext ? gold : mute);
            }
            if (buyFrames != null && row < buyFrames.Length && buyFrames[row] != null)
            {
                buyFrames[row].color = canBuy ? gold : ink3;
                buyBacks[row].color = canBuy ? gold : (built ? new Color(0.173f, 0.153f, 0.192f, 1f) : inkDeep);
                buyTexts[row].color = canBuy ? ink : new Color(0.725f, 0.69f, 0.635f, 0.45f);
            }
            int where = PlaceOf(rowAbility[row]);
            if (rowFrames != null && row < rowFrames.Length && rowFrames[row] != null) rowFrames[row].color = row == pick ? cream : ink3;
            if (rowKeyChips != null && row < rowKeyChips.Length && rowKeyChips[row] != null)
            {
                if (rowKeyChips[row].activeSelf != (where >= 0)) rowKeyChips[row].SetActive(where >= 0);
            }
            if (where >= 0 && rowKeyTexts != null && row < rowKeyTexts.Length && rowKeyTexts[row] != null) rowKeyTexts[row].text = placeKeys[where];
        }

        bool mainRight = combat._MainArmIsRight();
        for (int arm = 0; arm < 2; arm++)
        {
            bool right = (arm == 0) == mainRight;
            int filled = 0;
            for (int place = 0; place < 5; place++)
            {
                int i = arm * 5 + place;
                int row = RowAt(i);
                if (row >= 0) filled += 1;
                if (handMinis != null && i < handMinis.Length && handMinis[i] != null) handMinis[i].color = row >= 0 ? cream : ink;
                if (placeIcons != null && i < placeIcons.Length && placeIcons[i] != null)
                {
                    bool has = row >= 0 && rowIcons != null && rowIcons[row] != null;
                    placeIcons[i].enabled = has;
                    if (has)
                    {
                        placeIcons[i].sprite = rowIcons[row];
                        placeIcons[i].color = rowColours[row];
                    }
                }
                if (placeFrames != null && i < placeFrames.Length && placeFrames[i] != null)
                {
                    bool marked = (pick >= 0 && row == pick) || (hoverKind == KindPlace && hoverValue == i && pick >= 0);
                    placeFrames[i].color = marked ? cream : ink3;
                }
                if (placeNames != null && i < placeNames.Length && placeNames[i] != null)
                {
                    placeNames[i].text = row >= 0 ? rowNames[row].Replace(" ", "\n") : "EMPTY";
                    placeNames[i].color = row >= 0 ? cream : mute;
                }
            }
            string letter = right ? "R" : "L";
            string side = right ? "RIGHT HAND" : "LEFT HAND";
            if (handLetters != null && arm < handLetters.Length && handLetters[arm] != null) handLetters[arm].text = letter;
            if (wheelLetters != null && arm < wheelLetters.Length && wheelLetters[arm] != null) wheelLetters[arm].text = letter;
            if (handSides != null && arm < handSides.Length && handSides[arm] != null) handSides[arm].text = side;
            if (wheelTitles != null && arm < wheelTitles.Length && wheelTitles[arm] != null) wheelTitles[arm].text = (arm == 0 ? "MAIN ARM, " : "OFF ARM, ") + side;
            if (handHints != null && arm < handHints.Length && handHints[arm] != null)
            {
                if (locked) handHints[arm].text = "LOCKED IN COMBAT";
                else if (pick >= 0) handHints[arm].text = "DROP IT HERE";
                else handHints[arm].text = filled.ToString() + " OF 5 FILLED";
                handHints[arm].color = (locked || pick >= 0) ? gold : mute;
            }
        }

        if (takeOffText != null)
        {
            string words;
            Color colour = mute;
            Color edge = ink3;
            if (locked)
            {
                words = "IN COMBAT: THE ACTION SET IS LOCKED UNTIL THE FIGHT ENDS.";
                colour = gold;
                edge = gold;
            }
            else if (pick >= 0 && pickPlace >= 0)
            {
                words = "DROP HERE TO TAKE " + rowNames[pick] + " OFF ITS ARM.";
                colour = cream;
                edge = cream;
            }
            else if (pick >= 0)
            {
                words = rowNames[pick] + " IS PICKED UP.\nCARRY IT TO A HAND, THEN TO A PLACE ON ITS WHEEL.";
                colour = cream;
            }
            else
            {
                words = "DRAG AN ABILITY ONTO A HAND. ITS WHEEL OPENS: DROP THE ABILITY ON A PLACE.";
            }
            takeOffText.text = words;
            takeOffText.color = colour;
            if (takeOffFrame != null) takeOffFrame.color = edge;
        }
    }

    // ---- tiers (design document, section 9) --------------------------------------------------

    /// <summary>One tier point for each level. What is not spent is left to spend.</summary>
    private int PointsLeft()
    {
        int spent = 0;
        for (int row = 0; row < rows; row++) spent += rowTier[row];
        int level = combat != null ? combat.level : 0;
        return level - spent;
    }

    private bool CanBuy(int row)
    {
        return row >= 0 && row < rows && rowAbility[row] > 0 && rowTier[row] < 4 && PointsLeft() > 0 && !Locked();
    }

    private void BuyTier(int row)
    {
        if (!CanBuy(row)) return;
        SetRowTier(row, rowTier[row] + 1);
        ShowCard();
    }

    /// <summary>Respecs are free out of combat: every tier back to 0 and every point back to spend.</summary>
    private void ResetTiers()
    {
        if (Locked()) return;
        for (int row = 0; row < rows; row++)
        {
            if (rowTier[row] > 0) SetRowTier(row, 0);
        }
        ShowCard();
    }

    private void SetRowTier(int row, int tier)
    {
        rowTier[row] = tier;
        if (combat != null && rowAbility[row] > 0) combat._SetTier(rowAbility[row], tier);
        PlayerData.SetInt(KeyTier + rowKey[row], tier);
    }

    /// <summary>The foot of the hover card: what the next tier does, or that all four are bought.</summary>
    private string NextTierWords(int row)
    {
        if (rowAbility[row] <= 0) return "Tiers 1 and 3 raise its numbers. Tiers 2 and 4 change how it works.";
        int next = rowTier[row] + 1;
        if (next > 4) return "All four tiers bought.";
        string words;
        if (next == 1 || next == 3)
        {
            if (rowGroup[row] == 2) words = "10% shorter cooldown.";
            else if (rowDoes[row] == "HEALING") words = "10% more healing.";
            else words = "10% more damage.";
        }
        else
        {
            words = next == 2 ? rowTier2[row] : rowTier4[row];
            if (words.Length == 0) return "Next, tier " + next.ToString() + ": not designed yet, so it adds nothing for now.";
            bool built = (rowTierBuilt[row] & (next == 2 ? 1 : 2)) != 0;
            words = words + "." + (built ? "" : " Not built yet.");
        }
        return "Next, tier " + next.ToString() + ": " + words;
    }

    // ---- the hover card ---------------------------------------------------------------------

    private void ShowCard()
    {
        bool comparing = ShowCompare();
        if (card == null) return;
        int row = -1;
        Vector3 corner = Vector3.zero;
        if (open && !stale && page == PageAbilities && !carrying && !comparing)
        {
            if ((hoverKind == KindRow || hoverKind == KindBuy) && hoverValue >= 0 && hoverValue < rows) row = hoverValue;
            else if (hoverKind == KindPlace) row = RowAt(hoverValue);
            if (row >= 0) corner = hoverKind == KindPlace ? SpotOf(KindPlace, hoverValue) : SpotOf(KindRow, row);
        }
        bool show = row >= 0;
        if (card.activeSelf != show) card.SetActive(show);
        if (!show) return;

        // The card stands to the right of what it describes, or to the left when there is no room,
        // and keeps inside the board. The board is 1600 by 1000, measured here from its middle.
        float left = corner.x + (hoverKind == KindPlace ? 84f : 424f) + 12f;
        if (left + 356f > 788f) left = corner.x - 356f - 12f;
        float top = Mathf.Clamp(corner.y + 30f, -500f + 520f, 500f - 12f);
        card.transform.localPosition = new Vector3(left, top, 0f);

        Color colour = rowColours != null && row < rowColours.Length ? rowColours[row] : cream;
        if (cardName != null) cardName.text = rowNames[row];
        if (cardDoes != null)
        {
            cardDoes.text = rowDoes[row];
            cardDoes.color = colour;
        }
        if (cardRole != null) cardRole.text = rowRole[row] + ", LEVEL " + rowLevel[row].ToString();
        if (cardWords != null) cardWords.text = rowWords[row];
        if (cardCooldown != null) cardCooldown.text = rowCooldown[row];
        if (cardCharge != null) cardCharge.text = rowCharge[row];
        if (cardShape != null) cardShape.text = rowShape[row];
        if (cardTier != null) cardTier.text = rowAbility[row] > 0 ? rowTier[row].ToString() + " OF 4" : "NOT IN THE GAME YET";
        if (cardNext != null) cardNext.text = NextTierWords(row);

        int clip = rowClip[row];
        if (clipRoots != null)
        {
            for (int i = 0; i < clipRoots.Length; i++)
            {
                if (clipRoots[i] != null && clipRoots[i].activeSelf != (i == clip)) clipRoots[i].SetActive(i == clip);
            }
        }
        clipShown = clip;
        if (clipOutlines != null && clip < clipOutlines.Length && clipOutlines[clip] != null)
        {
            // no shape: the outline is the ability's own icon
            if (clip == 5 && rowIcons != null) clipOutlines[clip].sprite = rowIcons[row];
            clipOutlines[clip].color = new Color(colour.r, colour.g, colour.b, clip == 5 ? 1f : 0.22f);
        }
        if (clipFills != null && clip < clipFills.Length && clipFills[clip] != null) clipFills[clip].color = colour;
        PlayClip();
    }

    /// <summary>
    /// With an ability carried or picked up, the pointer on a place that holds a different one
    /// shows the two side by side, and what letting go will do. The card stands beside the wheel,
    /// away from the list, so it stays put as the pointer moves round the places.
    /// </summary>
    private bool ShowCompare()
    {
        if (compareCard == null || compareNames == null || compareNames.Length < 2) return false;
        int other = -1;
        if (open && !stale && page == PageAbilities && pick >= 0 && hoverKind == KindPlace) other = RowAt(hoverValue);
        bool show = other >= 0 && other != pick;
        if (compareCard.activeSelf != show) compareCard.SetActive(show);
        if (!show) return false;
        // the main arm's wheel is on the right, so its card goes to the wheel's left; the off arm's to its right
        compareCard.transform.localPosition = hoverValue / 5 == 0 ? new Vector3(-190f, -90f, 0f) : new Vector3(-154f, -90f, 0f);
        FillCompare(0, pick);
        FillCompare(1, other);
        float mine = abCooldown[rowAbility[pick]];
        float theirs = abCooldown[rowAbility[other]];
        compareCooldowns[0].color = mine < theirs ? green : cream;
        compareCooldowns[1].color = theirs < mine ? green : cream;
        int from = PlaceOf(rowAbility[pick]);
        if (compareAction != null)
        {
            if (Locked())
            {
                compareAction.text = "LOCKED IN COMBAT: NOTHING CHANGES UNTIL THE FIGHT ENDS.";
                compareAction.color = gold;
            }
            else
            {
                compareAction.text = from >= 0 ? "LET GO TO SWAP THEM: " + rowNames[other] + " MOVES TO KEY " + placeKeys[from] + "."
                    : "LET GO TO PUT IT HERE: " + rowNames[other] + " COMES OFF THE ARM.";
                compareAction.color = cream;
            }
        }
        return true;
    }

    private void FillCompare(int side, int row)
    {
        if (compareIcons != null && side < compareIcons.Length && compareIcons[side] != null)
        {
            compareIcons[side].sprite = rowIcons[row];
            compareIcons[side].color = rowColours[row];
        }
        compareNames[side].text = rowNames[row];
        compareDoes[side].text = rowDoes[row];
        compareDoes[side].color = rowColours[row];
        compareRoles[side].text = rowRole[row];
        compareCooldowns[side].text = rowCooldown[row];
        compareCharges[side].text = rowCharge[row];
        compareShapes[side].text = rowShape[row];
        compareWords[side].text = rowWords[row];
    }

    /// <summary>Where a thing that can be pointed at sits on the board: its top left corner.</summary>
    private Vector3 SpotOf(int kind, int value)
    {
        if (hotAt == null) return Vector3.zero;
        for (int i = 0; i < hotAt.Length; i++)
        {
            if (hotKinds[i] == kind && hotValues[i] == value) return hotAt[i];
        }
        return Vector3.zero;
    }

    /// <summary>
    /// The card's placeholder clip: the ability's shape grows from where the ability starts, holds,
    /// fades, and starts again, every 2.6 seconds. An ability with no shape pulses its icon. The
    /// recorded clip of the real ability, with its effects, goes here later.
    /// </summary>
    private void PlayClip()
    {
        int clip = clipShown;
        if (clip < 0) return;
        float t = ((Time.time - hoverSince) % 2.6f) / 2.6f;
        if (clip == 5)
        {
            if (clipOutlines == null || clip >= clipOutlines.Length || clipOutlines[clip] == null) return;
            float pulse = 0.98f + 0.08f * Mathf.Sin(t * 6.2832f);
            clipOutlines[clip].transform.localScale = new Vector3(pulse, pulse, 1f);
            return;
        }
        if (clipFills == null || clip >= clipFills.Length || clipFills[clip] == null) return;
        Image fill = clipFills[clip];
        float grown = t < 0.55f ? Mathf.Lerp(0.02f, 1f, t / 0.55f) : 1f;
        fill.transform.localScale = clip == 0 ? new Vector3(1f, grown, 1f) : new Vector3(grown, grown, 1f);
        Color colour = fill.color;
        colour.a = t < 0.78f ? 0.85f : 0.85f * (1f - (t - 0.78f) / 0.22f);
        fill.color = colour;
    }

    // ---- settings and saving ----------------------------------------------------------------

    private void SettingClicked(int which)
    {
        if (which == 0)
        {
            if (combat == null) return;
            bool right = !combat._MainArmIsRight();
            combat._SetMainArm(right);
            PlayerData.SetBool(KeyMainArm, right);
            if (mainArmSwitch != null) mainArmSwitch._Refresh();
        }
        else if (which == 1)
        {
            bool on = telegraphs != null && !telegraphs.photosensitive;
            SetPhoto(on);
            PlayerData.SetBool(KeyPhoto, on);
        }
        else if (which == 2)
        {
            if (meterPanel == null) return;
            bool hidden = meterPanel.activeSelf;
            meterPanel.SetActive(!hidden);
            PlayerData.SetBool(KeyMeterHidden, hidden);
        }
        else if (which == 3)
        {
            if (ui == null) return;
            ui.showNumbers = !ui.showNumbers;
            PlayerData.SetBool(KeyNumbersOff, !ui.showNumbers);
        }
        else if (which == 4)
        {
            // edit mode works over the game, so the tablet goes away first
            if (hudEdit == null || inVR) return;
            Close();
            hudEdit._Begin();
        }
    }

    private void SetPhoto(bool on)
    {
        if (telegraphs != null) telegraphs.photosensitive = on;
        if (ui != null) ui.photosensitive = on;
    }

    private void SaveLoadout()
    {
        if (combat == null || combat.wheels == null) return;
        for (int i = 0; i < combat.wheels.Length && i < 10; i++)
        {
            PlayerData.SetInt(KeyPlace + i.ToString(), combat.wheels[i]);
        }
    }

    /// <summary>VRChat has loaded this player's saved data: take their settings and their loadout from an earlier visit.</summary>
    public override void OnPlayerRestored(VRCPlayerApi player)
    {
        if (!Utilities.IsValid(player) || !player.isLocal) return;
        bool flag;
        if (PlayerData.TryGetBool(player, KeyPhoto, out flag)) SetPhoto(flag);
        if (meterPanel != null && PlayerData.TryGetBool(player, KeyMeterHidden, out flag)) meterPanel.SetActive(!flag);
        if (ui != null && PlayerData.TryGetBool(player, KeyNumbersOff, out flag)) ui.showNumbers = !flag;
        // tiers: taken only if the saved total fits the points this character has
        int[] saved = new int[rows];
        int total = 0;
        for (int row = 0; row < rows; row++)
        {
            int tier;
            if (rowAbility[row] > 0 && PlayerData.TryGetInt(player, KeyTier + rowKey[row], out tier)) saved[row] = Mathf.Clamp(tier, 0, 4);
            total += saved[row];
        }
        bool fits = combat != null && total <= combat.level;
        for (int row = 0; row < rows; row++)
        {
            rowTier[row] = fits ? saved[row] : 0;
            if (combat != null && rowAbility[row] > 0) combat._SetTier(rowAbility[row], rowTier[row]);
        }
        if (combat != null && combat.wheels != null)
        {
            int[] slots = EwAbilityTable.Slot();
            for (int i = 0; i < combat.wheels.Length && i < 10; i++)
            {
                int ab;
                if (!PlayerData.TryGetInt(player, KeyPlace + i.ToString(), out ab)) continue;
                // only an ability that belongs on a wheel, or nothing
                if (ab < 0 || ab >= slots.Length) continue;
                if (ab > 0 && slots[ab] != EwAbilityTable.SLOT_WHEEL) continue;
                combat._SetPlace(i, ab);
            }
        }
        if (open) Refresh();
    }

    // ---- what the pages show ----------------------------------------------------------------

    private void Refresh()
    {
        refreshAt = Time.time + 0.25f;
        if (stale) return;
        if (vitals != null && combat != null)
        {
            vitals.text = "HEALTH " + Mathf.CeilToInt(combat._Health()).ToString() + " / " + Mathf.RoundToInt(combat.maxHealth).ToString()
                + "\nCHARGE " + Mathf.FloorToInt(combat._Charge()).ToString();
        }
        if (page == PageAbilities)
        {
            ShowAbilities();
            ShowCard();
        }
        else if (page == PageCharacter) ShowCharacter();
        else if (page == PageSettings) ShowSettings();
    }

    private void ShowCharacter()
    {
        if (characterText == null || combat == null) return;
        string words = "GUNSLINGER, LEVEL " + combat.level.ToString();
        words += "\n\nHEALTH              " + Mathf.RoundToInt(combat.maxHealth).ToString();
        words += "\nWEAPON DAMAGE       " + Mathf.RoundToInt(combat.weaponDamage).ToString();
        words += "\nPOWER               " + Mathf.RoundToInt(combat.power).ToString();
        words += "\nPRECISION           " + Mathf.RoundToInt(combat.precision).ToString();
        words += "\nTEMPO               " + Mathf.RoundToInt(combat.tempo).ToString();
        words += "\nFLOW                " + Mathf.RoundToInt(combat.flow).ToString();
        words += "\nARMOR               " + Mathf.RoundToInt(combat.armor).ToString();
        words += "\n\nMAIN ARM            " + (combat._MainArmIsRight() ? "RIGHT" : "LEFT");
        words += "\nWEAPON ATTACK       QUICK DRAW";
        words += "\nMOBILITY            " + names[combat.mobility].ToUpper();
        words += "\nSIGNATURE           " + names[combat.signature].ToUpper();
        characterText.text = words;
    }

    private void ShowSettings()
    {
        if (settingValues == null || settingValues.Length < 4) return;
        if (settingValues[0] != null) settingValues[0].text = combat != null && !combat._MainArmIsRight() ? "LEFT" : "RIGHT";
        if (settingValues[1] != null) settingValues[1].text = telegraphs != null && telegraphs.photosensitive ? "ON" : "OFF";
        if (settingValues[2] != null) settingValues[2].text = meterPanel != null && !meterPanel.activeSelf ? "HIDDEN" : "SHOWN";
        if (settingValues[3] != null) settingValues[3].text = ui != null && !ui.showNumbers ? "OFF" : "ON";
        if (settingValues.Length > 4 && settingValues[4] != null) settingValues[4].text = inVR ? "DESKTOP ONLY" : "EDIT";
    }
}
